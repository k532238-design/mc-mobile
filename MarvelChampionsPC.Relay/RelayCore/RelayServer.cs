#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace MarvelChampionsPC.Relay
{
    /// <summary>
    /// 마딱 멀티모드 2단계 릴레이 코어 (엔진 참조 0개).
    /// · 방 코드 Create/Join(2인 고정), AppVersion.Display 완전 일치 차단, 장기 유예(HostGrace)·유휴 close(IdleClose)·ping
    /// · seed + 순번 붙은 입력 로그 임시 보관, 호스트 재접속 시 seed + log[] 반환(리플레이 복구)
    /// · 방 단위 직렬 게이트(SemaphoreSlim) → 같은 방 메시지는 보낸 순서대로 seq 단조 증가로 도착
    /// · 좌석 토큰(seatToken) 재접속, 같은 좌석 새 연결 시 옛 소켓 REPLACED(4004)
    /// · welcome / created 에 좌석 상태 seats[]를 실어 조회로 복구(joined 통지 유실 대비)
    /// 시간은 전부 생성자로 주입한 TimeProvider에서 읽는다 — TickAsync()가 만료를 정리한다(Durable Object alarm 대응).
    /// </summary>
    public sealed class RelayServer
    {
        private readonly RelayConfig _config;
        private readonly TimeProvider _clock;
        private readonly RoomCodeGenerator _codeGenerator;
        private readonly object _sync = new();
        private readonly Dictionary<string, RelayRoom> _rooms = new(StringComparer.Ordinal);
        private readonly Dictionary<string, RoomTombstone> _tombstones = new(StringComparer.Ordinal);
        private readonly Dictionary<Guid, RelayConnection> _connections = new();

        public RelayServer(RelayConfig? config = null, TimeProvider? clock = null, IRelayRandom? random = null)
        {
            _config = config ?? new RelayConfig();
            _config.Validate();
            _clock = clock ?? TimeProvider.System;
            _codeGenerator = new RoomCodeGenerator(_config, random ?? CryptoRelayRandom.Instance);
        }

        public RelayConfig Config => _config;

        public int RoomCount
        {
            get { lock (_sync) return _rooms.Count; }
        }

        public int ConnectionCount
        {
            get { lock (_sync) return _connections.Count; }
        }

        // ------------------------------------------------------------------ 연결 수명주기

        /// <summary>소켓이 열리면 호출. 아직 인증 전(Pending) 연결로 등록된다.</summary>
        public RelayConnection RegisterConnection(IRelaySink sink)
        {
            if (sink == null) throw new ArgumentNullException(nameof(sink));
            var conn = new RelayConnection(Guid.NewGuid(), sink, Now());
            lock (_sync) _connections[conn.Id] = conn;
            return conn;
        }

        /// <summary>소켓이 닫히면(클라이언트 종료·네트워크 끊김) 호출. 좌석을 오프라인으로 돌려놓는다.</summary>
        public async Task UnregisterConnectionAsync(Guid connectionId)
        {
            RelayConnection? conn;
            lock (_sync) _connections.TryGetValue(connectionId, out conn);
            if (conn == null) return;

            var room = conn.Room;
            int seatIndex = conn.SeatIndex;
            var state = conn.State;
            if (state == RelayConnectionState.Active && room != null)
            {
                await WithGateAsync(room, async () =>
                {
                    if (room.Closed) return;
                    var seat = room.Seats[seatIndex];
                    if (seat.ConnectionId != conn.Id) return; // 이미 다른 연결로 대체됨
                    var now = Now();
                    seat.Connected = false;
                    seat.ConnectionId = null;
                    bool host = seatIndex == 0;
                    if (host) room.HostOfflineSince = now;
                    var other = room.Seats[1 - seatIndex];
                    var otherConn = FindActiveConnection(other);
                    if (otherConn != null)
                    {
                        await otherConn.Sink.SendAsync(MakeEnvelope(room, RelayMessageTypes.Seat,
                            BuildSeatPayload(room, seatIndex, connected: false, reason: host ? SeatNoticeReasons.HostOffline : SeatNoticeReasons.GuestOffline, now)));
                    }
                });
            }

            lock (_sync) _connections.Remove(connectionId);
            conn.State = RelayConnectionState.Closed;
            conn.Room = null;
            conn.SeatIndex = -1;
        }

        // ------------------------------------------------------------------ 프레임 처리

        /// <summary>클라이언트 텍스트 프레임 1개를 처리한다. 던지지 않고 오류는 error 메시지로 돌려준다.</summary>
        public async Task HandleTextAsync(Guid connectionId, string text)
        {
            RelayConnection? conn;
            lock (_sync) _connections.TryGetValue(connectionId, out conn);
            if (conn == null) return;

            if (conn.State == RelayConnectionState.Replaced)
            {
                await SendPreRoomErrorAsync(conn, conn.RoomId, RelayErrorCodes.UnauthorizedSender,
                    "이 연결은 같은 좌석의 새 연결로 대체되었습니다.", fatal: true, RelayCloseCodes.Replaced, "REPLACED");
                return;
            }
            if (conn.State == RelayConnectionState.Closed) return;

            if (!RelayEnvelope.TryParse(text, out var env, out var parseError))
            {
                if (conn.State == RelayConnectionState.Pending)
                {
                    await SendPreRoomErrorAsync(conn, null, RelayErrorCodes.BadMessage, parseError ?? "잘못된 프레임입니다.",
                        fatal: true, RelayCloseCodes.BadMessage, "BAD_MESSAGE");
                    RemoveConnectionEntry(conn, RelayConnectionState.Closed);
                }
                else if (conn.Room is { } r)
                {
                    await WithGateAsync(r, async () =>
                    {
                        if (IsCurrent(conn, r))
                            await SendRoomErrorAsync(r, conn, RelayErrorCodes.BadMessage, parseError ?? "잘못된 프레임입니다.", fatal: false);
                    });
                }
                return;
            }

            var message = env!;
            if (message.Type == RelayMessageTypes.Create)
            {
                await HandleCreateAsync(conn, message);
                return;
            }
            if (message.Type == RelayMessageTypes.Join)
            {
                await HandleJoinAsync(conn, message);
                return;
            }

            if (conn.State == RelayConnectionState.Pending)
            {
                if (message.Type == RelayMessageTypes.Ping)
                {
                    await SendPreRoomErrorAsync(conn, null, RelayErrorCodes.NotAuthenticated,
                        "인증(create/join) 전에는 ping을 처리하지 않습니다.", fatal: false);
                }
                else
                {
                    await SendPreRoomErrorAsync(conn, message.RoomId, RelayErrorCodes.NotAuthenticated,
                        "먼저 create 또는 join으로 방에 접속해야 합니다.", fatal: false);
                }
                return;
            }

            var room = conn.Room;
            if (room == null)
            {
                await SendPreRoomErrorAsync(conn, message.RoomId, RelayErrorCodes.UnauthorizedSender,
                    "방 좌석에 붙지 않은 연결입니다.", fatal: true, RelayCloseCodes.NotAuthenticated, "NOT_AUTHENTICATED");
                return;
            }

            await WithGateAsync(room, async () =>
            {
                if (!IsCurrent(conn, room))
                {
                    await SendRoomErrorAsync(room, conn, RelayErrorCodes.UnauthorizedSender,
                        "이 연결은 더 이상 방 좌석의 현재 연결이 아닙니다.", fatal: true,
                        closeCode: RelayCloseCodes.Replaced, closeReason: "REPLACED");
                    return;
                }
                await DispatchRoomMessageAsync(room, conn, message);
            });
        }

        private async Task HandleCreateAsync(RelayConnection conn, RelayEnvelope env)
        {
            if (conn.State != RelayConnectionState.Pending)
            {
                if (conn.Room is { } cur)
                {
                    await WithGateAsync(cur, async () =>
                    {
                        if (IsCurrent(conn, cur))
                            await SendRoomErrorAsync(cur, conn, RelayErrorCodes.BadMessage, "이미 방에 접속한 연결입니다.", fatal: false);
                    });
                }
                return;
            }

            if (env.Payload is not JsonObject p)
            {
                await FailPendingAsync(conn, null, RelayErrorCodes.BadMessage, "payload 객체가 필요합니다.", RelayCloseCodes.BadMessage, "BAD_MESSAGE");
                return;
            }
            string? version = TryGetString(p, "version");
            if (string.IsNullOrEmpty(version))
            {
                await FailPendingAsync(conn, null, RelayErrorCodes.BadMessage, "version(AppVersion.Display) 문자열이 필요합니다.", RelayCloseCodes.BadMessage, "BAD_MESSAGE");
                return;
            }
            if (p.ContainsKey("protocol") && p["protocol"] != null && TryGetInt(p, "protocol") == null)
            {
                await FailPendingAsync(conn, null, RelayErrorCodes.BadMessage, "protocol은 정수여야 합니다.", RelayCloseCodes.BadMessage, "BAD_MESSAGE");
                return;
            }
            int? protocol = TryGetInt(p, "protocol");
            JsonNode? seed = p.TryGetPropertyValue("seed", out var seedNode) ? seedNode?.DeepClone() : null;

            var now = Now();
            RelayRoom? room = null;
            bool exhausted = false;
            lock (_sync)
            {
                var code = AllocateRoomCodeLocked();
                if (code == null)
                {
                    exhausted = true;
                }
                else
                {
                    room = new RelayRoom(code, version!, protocol, now, now.Add(_config.RoomTtl));
                    var host = room.Seats[0];
                    host.Token = GenerateSeatToken();
                    host.Version = version;
                    host.Protocol = protocol;
                    host.JoinedAt = now;
                    host.Connected = true;
                    host.ConnectionId = conn.Id;
                    host.ConnectedAt = now;
                    host.LastSeenAt = now;
                    host.EverConnected = true;
                    room.HostEverConnected = true;
                    room.Seed = seed;
                    // created(seq 1)를 방의 첫 메시지로 고정하려면 방을 공개(_rooms 등록)하기 전에 게이트를 잡는다.
                    // 게이트는 동기 대기지만 새 방이라 즉시 잡힌다 — 이후 게스트 join은 이 게이트 뒤에 줄 선다.
                    room.Gate.Wait();
                    _rooms[code] = room;
                    conn.Room = room;
                    conn.SeatIndex = 0;
                    conn.State = RelayConnectionState.Active;
                }
            }

            if (exhausted || room == null)
            {
                await FailPendingAsync(conn, null, RelayErrorCodes.RoomCodeExhausted, "방 코드를 생성하지 못했습니다.", RelayCloseCodes.RoomCodeExhausted, "ROOM_CODE_EXHAUSTED");
                return;
            }

            // created를 방 게이트 안에서 먼저 보낸다 — 게스트 join이 먼저 welcome을 받아가는 순서 역전을 막는다.
            try
            {
                var payload = BuildWelcomePayload(room, room.Seats[0], reconnected: false, now);
                await conn.Sink.SendAsync(MakeEnvelope(room, RelayMessageTypes.Created, payload));
            }
            finally
            {
                room.Gate.Release();
            }
        }

        private async Task HandleJoinAsync(RelayConnection conn, RelayEnvelope env)
        {
            if (conn.State != RelayConnectionState.Pending)
            {
                if (conn.Room is { } cur)
                {
                    await WithGateAsync(cur, async () =>
                    {
                        if (IsCurrent(conn, cur))
                            await SendRoomErrorAsync(cur, conn, RelayErrorCodes.BadMessage, "이미 방에 접속한 연결입니다.", fatal: false);
                    });
                }
                return;
            }
            if (env.Payload is not JsonObject p)
            {
                await FailPendingAsync(conn, null, RelayErrorCodes.BadMessage, "payload 객체가 필요합니다.", RelayCloseCodes.BadMessage, "BAD_MESSAGE");
                return;
            }

            string? rawRoomId = TryGetString(p, "roomId") ?? env.RoomId;
            string code = NormalizeRoomCode(rawRoomId ?? "");
            if (code.Length == 0)
            {
                await FailPendingAsync(conn, null, RelayErrorCodes.BadMessage, "roomId가 필요합니다.", RelayCloseCodes.BadMessage, "BAD_MESSAGE");
                return;
            }
            string? version = TryGetString(p, "version");
            if (string.IsNullOrEmpty(version))
            {
                await FailPendingAsync(conn, code, RelayErrorCodes.BadMessage, "version(AppVersion.Display) 문자열이 필요합니다.", RelayCloseCodes.BadMessage, "BAD_MESSAGE");
                return;
            }
            if (p.ContainsKey("protocol") && p["protocol"] != null && TryGetInt(p, "protocol") == null)
            {
                await FailPendingAsync(conn, code, RelayErrorCodes.BadMessage, "protocol은 정수여야 합니다.", RelayCloseCodes.BadMessage, "BAD_MESSAGE");
                return;
            }
            int? protocol = TryGetInt(p, "protocol");
            string? token = TryGetString(p, "seatToken");

            RelayRoom? room;
            RoomTombstone? tomb;
            lock (_sync)
            {
                _rooms.TryGetValue(code, out room);
                _tombstones.TryGetValue(code, out tomb);
            }
            if (room == null)
            {
                if (tomb != null)
                {
                    var extra = new JsonObject
                    {
                        ["reason"] = tomb.Reason,
                        ["expiredAt"] = tomb.ExpiredAt.ToUnixTimeMilliseconds(),
                    };
                    await FailPendingAsync(conn, code, RelayErrorCodes.RoomExpired, "방이 만료되어 종료되었습니다.", RelayCloseCodes.RoomExpired, "ROOM_EXPIRED", extra);
                }
                else
                {
                    await FailPendingAsync(conn, code, RelayErrorCodes.RoomNotFound, "해당 방 코드를 찾을 수 없습니다.", RelayCloseCodes.RoomNotFound, "ROOM_NOT_FOUND");
                }
                return;
            }

            await WithGateAsync(room, async () =>
            {
                if (room.Closed)
                {
                    await FailPendingAsync(conn, code, RelayErrorCodes.RoomExpired, "방이 만료되어 종료되었습니다.", RelayCloseCodes.RoomExpired, "ROOM_EXPIRED",
                        new JsonObject { ["reason"] = room.CloseReason ?? RoomExpireReasons.RoomDeleted });
                    return;
                }
                var now = Now();

                // 1) 좌석 토큰(재접속) — 있으면 어느 좌석과도 맞아야 한다
                RelaySeat? seat = null;
                bool reconnecting = false;
                if (!string.IsNullOrEmpty(token))
                {
                    seat = FindSeatByToken(room, token!);
                    if (seat == null)
                    {
                        await FailPendingAsync(conn, code, RelayErrorCodes.InvalidToken,
                            "좌석 토큰(seatToken)이 이 방의 어느 좌석과도 일치하지 않습니다.", RelayCloseCodes.InvalidToken, "INVALID_TOKEN");
                        return;
                    }
                    reconnecting = true;
                }

                // 2) M-12: AppVersion.Display 완전 일치 (문자열 ordinal 비교)
                if (!string.Equals(version, room.Version, StringComparison.Ordinal))
                {
                    await FailPendingAsync(conn, code, RelayErrorCodes.VersionMismatch,
                        $"방 생성 버전({room.Version})과 접속 버전({version})이 다릅니다. 같은 버전끼리만 접속할 수 있습니다.",
                        RelayCloseCodes.VersionMismatch, "VERSION_MISMATCH",
                        new JsonObject { ["expected"] = room.Version, ["actual"] = version });
                    return;
                }

                // 3) protocol을 함께 보낸 경우의 불일치
                if (protocol.HasValue && room.Protocol.HasValue && protocol.Value != room.Protocol.Value)
                {
                    await FailPendingAsync(conn, code, RelayErrorCodes.ProtocolMismatch,
                        $"방 프로토콜({room.Protocol.Value})과 접속 프로토콜({protocol.Value})이 다릅니다.",
                        RelayCloseCodes.ProtocolMismatch, "PROTOCOL_MISMATCH",
                        new JsonObject { ["expected"] = room.Protocol.Value, ["actual"] = protocol.Value });
                    return;
                }

                // 4) 좌석 배정 — 신규 참가는 게스트(seat 1)만. 이미 좌석이 있으면(오프라인 포함) ROOM_FULL
                if (seat == null)
                {
                    seat = room.Seats[1];
                    if (seat.Occupied)
                    {
                        await FailPendingAsync(conn, code, RelayErrorCodes.RoomFull,
                            "방이 이미 2명으로 가득 찼습니다(정원 2명 고정).", RelayCloseCodes.RoomFull, "ROOM_FULL");
                        return;
                    }
                    seat.Token = GenerateSeatToken();
                    seat.Version = version;
                    seat.Protocol = protocol ?? room.Protocol;
                    seat.JoinedAt = now;
                    seat.EverConnected = false;
                }

                // 5) 같은 좌석에 살아 있는 옛 연결이 있으면 REPLACED로 정리
                if (seat.ConnectionId is Guid oldId && oldId != conn.Id)
                {
                    RelayConnection? oldConn;
                    lock (_sync) _connections.TryGetValue(oldId, out oldConn);
                    if (oldConn != null)
                    {
                        oldConn.State = RelayConnectionState.Replaced;
                        oldConn.Room = null;
                        oldConn.SeatIndex = -1;
                        var rep = MakeEnvelope(room, RelayMessageTypes.Error,
                            BuildErrorPayload(RelayErrorCodes.Replaced, "같은 좌석의 새 연결로 대체되었습니다.", fatal: true,
                                new JsonObject { ["seat"] = seat.SeatIndex }));
                        await oldConn.Sink.SendAsync(rep);
                        await oldConn.Sink.CloseAsync(RelayCloseCodes.Replaced, "REPLACED");
                    }
                }

                bool wasEverConnected = seat.EverConnected;
                seat.ConnectionId = conn.Id;
                seat.Connected = true;
                seat.ConnectedAt = now;
                seat.LastSeenAt = now;
                seat.EverConnected = true;
                if (seat.SeatIndex == 0)
                {
                    room.HostEverConnected = true;
                    room.HostOfflineSince = null;
                }
                conn.Room = room;
                conn.SeatIndex = seat.SeatIndex;
                conn.State = RelayConnectionState.Active;

                bool isReconnected = reconnecting && wasEverConnected;
                var welcomePayload = BuildWelcomePayload(room, seat, isReconnected, now);
                await conn.Sink.SendAsync(MakeEnvelope(room, RelayMessageTypes.Welcome, welcomePayload));

                // 상대 좌석에 상태 변화 푸시(놓쳐도 재접속 welcome.seats[]로 복구된다)
                var other = room.Seats[1 - seat.SeatIndex];
                var otherConn = FindActiveConnection(other);
                if (otherConn != null)
                {
                    await otherConn.Sink.SendAsync(MakeEnvelope(room, RelayMessageTypes.Seat,
                        BuildSeatPayload(room, seat.SeatIndex, connected: true,
                            reason: isReconnected ? SeatNoticeReasons.Reconnected : SeatNoticeReasons.Joined, now)));
                }
            });
        }

        private async Task DispatchRoomMessageAsync(RelayRoom room, RelayConnection conn, RelayEnvelope env)
        {
            int seatIdx = conn.SeatIndex;
            var seat = room.Seats[seatIdx];
            seat.LastSeenAt = Now();
            var payload = env.Payload ?? new JsonObject();

            switch (env.Type)
            {
                case RelayMessageTypes.Ping:
                    {
                        JsonNode? nonce = (env.Payload as JsonObject)?.TryGetPropertyValue("nonce", out var n) == true ? n?.DeepClone() : null;
                        var pong = new JsonObject { ["nonce"] = nonce, ["serverTs"] = NowMs() };
                        await conn.Sink.SendAsync(MakeEnvelope(room, RelayMessageTypes.Pong, pong));
                        return;
                    }
                case RelayMessageTypes.Action:
                case RelayMessageTypes.BreakTimer:
                case RelayMessageTypes.Help:
                    await ForwardLoggableAsync(room, seatIdx, env.Type, payload);
                    return;

                case RelayMessageTypes.Restart:
                    // 재시작 요청에 새 게임 seed가 실려 오면 호스트 것만 캐처한다 (M-6 리프레이용)
                    if (seatIdx == 0) CaptureSeed(room, payload);
                    await ForwardLoggableAsync(room, seatIdx, env.Type, payload);
                    return;

                case RelayMessageTypes.Snapshot:
                case RelayMessageTypes.Prompt:
                    if (seatIdx != 0)
                    {
                        await SendRoomErrorAsync(room, conn, RelayErrorCodes.NotHost,
                            $"'{env.Type}'는 호스트(좌석 0)만 보낼 수 있습니다.", fatal: false,
                            extra: new JsonObject { ["type"] = env.Type });
                        return;
                    }
                    if (env.Type == RelayMessageTypes.Snapshot) CaptureSeed(room, payload);
                    await ForwardUnloggedAsync(room, seatIdx, env.Type, payload, quietWhenOffline: true);
                    return;

                case RelayMessageTypes.Resync:
                    if (seatIdx != 1)
                    {
                        await SendRoomErrorAsync(room, conn, RelayErrorCodes.NotGuest,
                            "'resync'는 게스트(좌석 1)만 보낼 수 있습니다.", fatal: false,
                            extra: new JsonObject { ["type"] = env.Type });
                        return;
                    }
                    await ForwardUnloggedAsync(room, seatIdx, env.Type, payload, quietWhenOffline: false);
                    return;

                case RelayMessageTypes.Create:
                case RelayMessageTypes.Join:
                    await SendRoomErrorAsync(room, conn, RelayErrorCodes.BadMessage,
                        "이미 방에 접속한 연결에서는 create/join을 보낼 수 없습니다.", fatal: false);
                    return;

                case RelayMessageTypes.Created:
                case RelayMessageTypes.Welcome:
                case RelayMessageTypes.Seat:
                case RelayMessageTypes.Error:
                case RelayMessageTypes.Pong:
                    await SendRoomErrorAsync(room, conn, RelayErrorCodes.BadMessage,
                        $"'{env.Type}'는 릴레이가 보내는 메시지입니다.", fatal: false, extra: new JsonObject { ["type"] = env.Type });
                    return;

                default:
                    await SendRoomErrorAsync(room, conn, RelayErrorCodes.BadMessage,
                        $"알 수 없는 메시지 종류입니다: {env.Type}", fatal: false, extra: new JsonObject { ["type"] = env.Type });
                    return;
            }
        }

        private async Task ForwardLoggableAsync(RelayRoom room, int seatIdx, string type, JsonNode? payload)
        {
            long seq = room.Seq + 1;
            bool stored = false;
            if (_config.IsLoggable(type))
            {
                if (room.Log.Count < _config.MaxLogEntries)
                {
                    room.Log.Add(new InputLogEntry
                    {
                        Seq = seq,
                        Ts = NowMs(),
                        Seat = seatIdx,
                        Type = type,
                        Payload = payload?.DeepClone() ?? new JsonObject(),
                    });
                    stored = true;
                }
                else
                {
                    room.LogComplete = false;
                    room.LogDropped++;
                }
            }

            var env = MakeEnvelope(room, type, payload?.DeepClone());
            var peerSeat = room.Seats[1 - seatIdx];
            var peerConn = FindActiveConnection(peerSeat);
            if (peerConn != null)
            {
                await peerConn.Sink.SendAsync(env);
                return;
            }
            await NotifyPeerOfflineAsync(room, seatIdx, stored);
        }

        private async Task ForwardUnloggedAsync(RelayRoom room, int seatIdx, string type, JsonNode? payload, bool quietWhenOffline)
        {
            var env = MakeEnvelope(room, type, payload?.DeepClone());
            var peerSeat = room.Seats[1 - seatIdx];
            var peerConn = FindActiveConnection(peerSeat);
            if (peerConn != null)
            {
                await peerConn.Sink.SendAsync(env);
                return;
            }
            if (quietWhenOffline) return; // snapshot/prompt 스트림은 조용히 버린다 (호스트가 seats[]로 상대 상태를 안다)
            await NotifyPeerOfflineAsync(room, seatIdx, stored: false);
        }

        private async Task NotifyPeerOfflineAsync(RelayRoom room, int seatIdx, bool stored)
        {
            var senderConn = FindActiveConnection(room.Seats[seatIdx]);
            if (senderConn == null) return;
            await SendRoomErrorAsync(room, senderConn, RelayErrorCodes.PeerOffline,
                stored
                    ? "상대 좌석이 오프라인입니다. 입력은 로그에 보관되어 상대 재접속 시 복구됩니다."
                    : "상대 좌석이 오프라인이라 전달하지 못했습니다.",
                fatal: false,
                extra: new JsonObject { ["delivered"] = false, ["logged"] = stored });
        }

        private static void CaptureSeed(RelayRoom room, JsonNode? payload)
        {
            if (payload is JsonObject o && o.TryGetPropertyValue("seed", out var seed) && seed != null)
                room.Seed = seed.DeepClone();
        }

        // ------------------------------------------------------------------ 만료 정리 (alarm 대응)

        /// <summary>주기적으로 호출(예: 1초). 인증 제한·TTL·호스트 첫 연결 유예·호스트 오프라인 그레이스·소켓 유휴 close를 정리한다.</summary>
        public async Task TickAsync()
        {
            var now = Now();

            // 1) 인증 제한 시간 초과인 미인증 소켓
            List<RelayConnection> pending = new();
            lock (_sync)
            {
                foreach (var c in _connections.Values)
                {
                    if (c.State == RelayConnectionState.Pending && now - c.RegisteredAt >= _config.AuthTimeout) pending.Add(c);
                }
            }
            foreach (var c in pending)
            {
                await SendPreRoomErrorAsync(c, null, RelayErrorCodes.AuthTimeout,
                    "인증 제한 시간 안에 create/join을 받지 못해 연결을 닫습니다.", fatal: true, RelayCloseCodes.AuthTimeout, "AUTH_TIMEOUT");
                RemoveConnectionEntry(c, RelayConnectionState.Closed);
            }

            // 2) 방 만료·유휴 소켓
            RelayRoom[] rooms;
            lock (_sync) rooms = _rooms.Values.ToArray();
            foreach (var room in rooms)
            {
                await TickRoomAsync(room, now);
            }

            // 3) 오래된 tombstone 정리
            lock (_sync)
            {
                List<string>? gone = null;
                foreach (var kv in _tombstones)
                {
                    if (now - kv.Value.ExpiredAt >= TimeSpan.FromSeconds(_config.TombstoneSeconds))
                        (gone ??= new List<string>()).Add(kv.Key);
                }
                if (gone != null)
                {
                    foreach (var k in gone) _tombstones.Remove(k);
                }
            }
        }

        private async Task TickRoomAsync(RelayRoom room, DateTimeOffset now)
        {
            await WithGateAsync(room, async () =>
            {
                if (room.Closed) return;

                if (now >= room.ExpiresAt)
                {
                    await ExpireRoomLockedAsync(room, RoomExpireReasons.RoomTtlExpired);
                    return;
                }
                if (!room.HostEverConnected && now >= room.CreatedAt.Add(_config.HostFirstConnectGrace))
                {
                    await ExpireRoomLockedAsync(room, RoomExpireReasons.HostFirstConnectTimeout);
                    return;
                }
                if (!room.Seats[0].Connected && room.HostOfflineSince is DateTimeOffset off &&
                    now - off >= _config.HostGrace)
                {
                    await ExpireRoomLockedAsync(room, RoomExpireReasons.HostGraceExpired);
                    return;
                }

                for (int i = 0; i < room.Seats.Length; i++)
                {
                    var seat = room.Seats[i];
                    if (!seat.Connected || seat.ConnectionId is not Guid cid) continue;
                    var last = seat.LastSeenAt ?? seat.ConnectedAt ?? now;
                    if (now - last < _config.IdleClose) continue;

                    RelayConnection? c;
                    lock (_sync) _connections.TryGetValue(cid, out c);
                    if (c == null)
                    {
                        seat.Connected = false;
                        seat.ConnectionId = null;
                        if (i == 0) room.HostOfflineSince = now;
                        continue;
                    }
                    await SendRoomErrorAsync(room, c, RelayErrorCodes.IdleTimeout,
                        "유휴 시간이 지나 소켓을 닫습니다. 같은 좌석 토큰(seatToken)으로 재접속할 수 있습니다.",
                        fatal: true, closeCode: RelayCloseCodes.IdleTimeout, closeReason: "IDLE_TIMEOUT");

                    seat.Connected = false;
                    seat.ConnectionId = null;
                    if (i == 0) room.HostOfflineSince = now;
                    RemoveConnectionEntry(c, RelayConnectionState.Closed);

                    var other = room.Seats[1 - i];
                    var otherConn = FindActiveConnection(other);
                    if (otherConn != null)
                    {
                        await otherConn.Sink.SendAsync(MakeEnvelope(room, RelayMessageTypes.Seat,
                            BuildSeatPayload(room, i, connected: false,
                                reason: i == 0 ? SeatNoticeReasons.HostIdleTimeout : SeatNoticeReasons.GuestIdleTimeout, now)));
                    }
                }
            });
        }

        private async Task ExpireRoomLockedAsync(RelayRoom room, string reason)
        {
            if (room.Closed) return;
            room.Closed = true;
            room.CloseReason = reason;
            var now = Now();

            for (int i = 0; i < room.Seats.Length; i++)
            {
                var seat = room.Seats[i];
                if (seat.ConnectionId is Guid cid)
                {
                    RelayConnection? c;
                    lock (_sync) _connections.TryGetValue(cid, out c);
                    if (c != null && c.State == RelayConnectionState.Active)
                    {
                        await SendRoomErrorAsync(room, c, RelayErrorCodes.RoomExpired, "방이 만료되어 종료되었습니다.",
                            fatal: true,
                            extra: new JsonObject { ["reason"] = reason, ["roomId"] = room.RoomId },
                            closeCode: RelayCloseCodes.RoomExpired, closeReason: reason);
                        RemoveConnectionEntry(c, RelayConnectionState.Closed);
                    }
                }
                seat.Connected = false;
                seat.ConnectionId = null;
            }

            lock (_sync)
            {
                _rooms.Remove(room.RoomId);
                _tombstones[room.RoomId] = new RoomTombstone(room.RoomId, now, reason);
            }
            // 보관 기간 = 방 유예 만료 시 함께 삭제 (M-6)
            room.Log.Clear();
            room.LogComplete = true;
            room.LogDropped = 0;
            room.Seed = null;
        }

        // ------------------------------------------------------------------ REST 보조 (POST /room, DELETE /room/{code})

        /// <summary>REST로 방을 만든다(호스트 소켓 연결 전). 반환 payload는 created와 같은 구조.</summary>
        public CreateRoomOutcome CreateRoomFromRest(string? version, int? protocol, JsonNode? seed)
        {
            if (string.IsNullOrEmpty(version))
                return CreateRoomOutcome.Fail(RelayErrorCodes.BadMessage, "version(AppVersion.Display) 문자열이 필요합니다.");
            var now = Now();
            lock (_sync)
            {
                var code = AllocateRoomCodeLocked();
                if (code == null)
                    return CreateRoomOutcome.Fail(RelayErrorCodes.RoomCodeExhausted, "방 코드를 생성하지 못했습니다.");
                var room = new RelayRoom(code, version!, protocol, now, now.Add(_config.RoomTtl));
                var host = room.Seats[0];
                host.Token = GenerateSeatToken();
                host.Version = version;
                host.Protocol = protocol;
                host.JoinedAt = null;
                host.Connected = false;
                host.EverConnected = false;
                room.Seed = seed?.DeepClone();
                _rooms[code] = room;
                var payload = BuildWelcomePayload(room, host, reconnected: false, now);
                payload["createdByRest"] = true;
                return CreateRoomOutcome.Success(payload);
            }
        }

        public async Task<DeleteRoomStatus> DeleteRoomAsync(string roomId, string? hostSeatToken)
        {
            var code = NormalizeRoomCode(roomId ?? "");
            RelayRoom? room;
            lock (_sync) _rooms.TryGetValue(code, out room);
            if (room == null) return DeleteRoomStatus.NotFound;
            if (string.IsNullOrEmpty(hostSeatToken) || !FixedTimeEquals(room.Seats[0].Token, hostSeatToken!))
                return DeleteRoomStatus.Forbidden;
            await WithGateAsync(room, async () =>
            {
                if (room.Closed) return;
                await ExpireRoomLockedAsync(room, RoomExpireReasons.RoomDeleted);
            });
            return DeleteRoomStatus.Deleted;
        }

        // ------------------------------------------------------------------ 진단·조회

        public RelayRoomInfo? GetRoomInfo(string roomId)
        {
            var code = NormalizeRoomCode(roomId ?? "");
            RelayRoom? room;
            lock (_sync) _rooms.TryGetValue(code, out room);
            if (room == null) return null;
            room.Gate.Wait();
            try
            {
                return new RelayRoomInfo
                {
                    RoomId = room.RoomId,
                    Version = room.Version,
                    Protocol = room.Protocol,
                    CreatedAt = room.CreatedAt,
                    ExpiresAt = room.ExpiresAt,
                    HostConnected = room.Seats[0].Connected,
                    GuestConnected = room.Seats[1].Connected,
                    GuestOccupied = room.Seats[1].Occupied,
                    HostEverConnected = room.HostEverConnected,
                    HostOfflineSince = room.HostOfflineSince,
                    Closed = room.Closed,
                    CloseReason = room.CloseReason,
                    LogCount = room.Log.Count,
                    LogComplete = room.LogComplete,
                    LogDropped = room.LogDropped,
                    LogLastSeq = room.Log.Count > 0 ? room.Log[room.Log.Count - 1].Seq : 0,
                    Seq = room.Seq,
                    SeedJson = room.Seed?.ToJsonString(),
                };
            }
            finally
            {
                room.Gate.Release();
            }
        }

        public IReadOnlyList<InputLogEntry> GetLogSnapshot(string roomId)
        {
            var code = NormalizeRoomCode(roomId ?? "");
            RelayRoom? room;
            lock (_sync) _rooms.TryGetValue(code, out room);
            if (room == null) return Array.Empty<InputLogEntry>();
            room.Gate.Wait();
            try
            {
                return room.Log.Select(e => new InputLogEntry { Seq = e.Seq, Ts = e.Ts, Seat = e.Seat, Type = e.Type, Payload = e.Payload?.DeepClone() }).ToList();
            }
            finally
            {
                room.Gate.Release();
            }
        }

        public RoomTombstone? GetTombstone(string roomId)
        {
            lock (_sync)
            {
                _tombstones.TryGetValue(NormalizeRoomCode(roomId ?? ""), out var t);
                return t;
            }
        }

        public IReadOnlyCollection<string> RoomIds
        {
            get { lock (_sync) return _rooms.Keys.ToArray(); }
        }

        // ------------------------------------------------------------------ 내부 도우미

        private DateTimeOffset Now() => _clock.GetUtcNow();
        private long NowMs() => Now().ToUnixTimeMilliseconds();

        private async Task WithGateAsync(RelayRoom room, Func<Task> body)
        {
            await room.Gate.WaitAsync();
            try
            {
                await body();
            }
            finally
            {
                room.Gate.Release();
            }
        }

        private bool IsCurrent(RelayConnection conn, RelayRoom room)
        {
            if (conn.State != RelayConnectionState.Active || conn.Room != room) return false;
            var seat = room.Seats[conn.SeatIndex];
            return seat.ConnectionId == conn.Id;
        }

        private RelayConnection? FindActiveConnection(RelaySeat seat)
        {
            if (!seat.Connected || seat.ConnectionId is not Guid id) return null;
            RelayConnection? c;
            lock (_sync) _connections.TryGetValue(id, out c);
            if (c == null || c.State != RelayConnectionState.Active) return null;
            return c;
        }

        private void RemoveConnectionEntry(RelayConnection conn, RelayConnectionState state)
        {
            lock (_sync) _connections.Remove(conn.Id);
            conn.State = state;
            conn.Room = null;
            conn.SeatIndex = -1;
        }

        private RelayEnvelope MakeEnvelope(RelayRoom room, string type, JsonNode? payload)
        {
            room.Seq += 1;
            return new RelayEnvelope
            {
                Type = type,
                RoomId = room.RoomId,
                Seq = room.Seq,
                Ts = NowMs(),
                Payload = payload,
            };
        }

        private static JsonObject BuildErrorPayload(string code, string message, bool fatal, JsonObject? extra = null)
        {
            var o = new JsonObject
            {
                ["code"] = code,
                ["message"] = message,
                ["fatal"] = fatal,
            };
            if (extra != null)
            {
                foreach (var kv in extra)
                    o[kv.Key] = kv.Value?.DeepClone();
            }
            return o;
        }

        private async Task SendPreRoomErrorAsync(RelayConnection conn, string? roomId, string code, string message,
            bool fatal, int? closeCode = null, string? closeReason = null, JsonObject? extra = null)
        {
            var env = new RelayEnvelope
            {
                Type = RelayMessageTypes.Error,
                RoomId = roomId,
                Seq = 0,
                Ts = NowMs(),
                Payload = BuildErrorPayload(code, message, fatal, extra),
            };
            await conn.Sink.SendAsync(env);
            if (fatal && closeCode.HasValue)
                await conn.Sink.CloseAsync(closeCode.Value, closeReason ?? code);
        }

        private async Task SendRoomErrorAsync(RelayRoom room, RelayConnection? conn, string code, string message,
            bool fatal, JsonObject? extra = null, int? closeCode = null, string? closeReason = null)
        {
            var env = MakeEnvelope(room, RelayMessageTypes.Error, BuildErrorPayload(code, message, fatal, extra));
            if (conn != null)
            {
                if (conn.State != RelayConnectionState.Closed)
                    await conn.Sink.SendAsync(env);
                if (fatal && closeCode.HasValue)
                    await conn.Sink.CloseAsync(closeCode.Value, closeReason ?? code);
            }
        }

        private async Task FailPendingAsync(RelayConnection conn, string? roomId, string code, string message,
            int closeCode, string closeReason, JsonObject? extra = null)
        {
            await SendPreRoomErrorAsync(conn, roomId, code, message, fatal: true, closeCode, closeReason, extra);
            RemoveConnectionEntry(conn, RelayConnectionState.Closed);
        }

        private JsonObject BuildWelcomePayload(RelayRoom room, RelaySeat seat, bool reconnected, DateTimeOffset now)
        {
            var payload = new JsonObject
            {
                ["roomId"] = room.RoomId,
                ["seat"] = seat.SeatIndex,
                ["role"] = seat.Role,
                ["seatToken"] = seat.Token is null ? null : JsonValue.Create(seat.Token),
                ["version"] = room.Version,
                ["protocol"] = Num(room.Protocol),
                ["reconnected"] = reconnected,
                ["seats"] = BuildSeatsArray(room, now),
                ["timers"] = _config.BuildTimersJson(),
                ["roomExpiresAt"] = room.ExpiresAt.ToUnixTimeMilliseconds(),
                ["graceDeadline"] = room.HostOfflineSince is DateTimeOffset off && !room.Seats[0].Connected
                    ? Num(off.Add(_config.HostGrace).ToUnixTimeMilliseconds())
                    : null,
            };
            if (seat.SeatIndex == 0)
            {
                // 호스트에게만: seed + 누적 입력 로그 전체 (M-6 리플레이 복구)
                payload["seed"] = room.Seed?.DeepClone();
                var logArr = new JsonArray();
                foreach (var e in room.Log) logArr.Add(e.ToJson());
                payload["log"] = logArr;
                payload["logCount"] = room.Log.Count;
                payload["logLastSeq"] = room.Log.Count > 0 ? room.Log[room.Log.Count - 1].Seq : 0;
                payload["logComplete"] = room.LogComplete;
                payload["logDropped"] = room.LogDropped;
            }
            return payload;
        }

        private JsonArray BuildSeatsArray(RelayRoom room, DateTimeOffset now)
        {
            var arr = new JsonArray();
            foreach (var s in room.Seats)
            {
                arr.Add(new JsonObject
                {
                    ["seat"] = s.SeatIndex,
                    ["role"] = s.Role,
                    ["connected"] = s.Connected,
                    ["occupied"] = s.Occupied,
                    ["version"] = s.Version is null ? null : JsonValue.Create(s.Version),
                    ["protocol"] = Num(s.Protocol),
                    ["joinedAt"] = Num(s.JoinedAt?.ToUnixTimeMilliseconds()),
                    ["connectedAt"] = Num(s.ConnectedAt?.ToUnixTimeMilliseconds()),
                    ["lastSeenAt"] = Num(s.LastSeenAt?.ToUnixTimeMilliseconds()),
                });
            }
            return arr;
        }

        private JsonObject BuildSeatPayload(RelayRoom room, int changedSeat, bool connected, string reason, DateTimeOffset now)
        {
            var o = new JsonObject
            {
                ["changedSeat"] = changedSeat,
                ["connected"] = connected,
                ["reason"] = reason,
                ["seats"] = BuildSeatsArray(room, now),
                ["graceDeadline"] = room.HostOfflineSince is DateTimeOffset off && !room.Seats[0].Connected
                    ? Num(off.Add(_config.HostGrace).ToUnixTimeMilliseconds())
                    : null,
            };
            return o;
        }

        private static JsonNode? Num(int? value) => value is null ? null : JsonValue.Create(value.Value);
        private static JsonNode? Num(long? value) => value is null ? null : JsonValue.Create(value.Value);

        private static string? TryGetString(JsonObject obj, string name)
        {
            if (!obj.TryGetPropertyValue(name, out var node) || node == null) return null;
            if (node is JsonValue v && v.TryGetValue<string>(out var s)) return s;
            return null;
        }

        private static int? TryGetInt(JsonObject obj, string name)
        {
            if (!obj.TryGetPropertyValue(name, out var node) || node == null) return null;
            if (node is JsonValue v)
            {
                if (v.TryGetValue<int>(out var i)) return i;
                if (v.TryGetValue<long>(out var l) && l >= int.MinValue && l <= int.MaxValue) return (int)l;
                if (v.TryGetValue<double>(out var d) && d >= int.MinValue && d <= int.MaxValue && Math.Floor(d) == d) return (int)d;
            }
            return null;
        }

        private static string NormalizeRoomCode(string roomId) => roomId.Trim().ToUpperInvariant();

        private RelaySeat? FindSeatByToken(RelayRoom room, string token)
        {
            foreach (var s in room.Seats)
            {
                if (s.Token != null && FixedTimeEquals(s.Token, token)) return s;
            }
            return null;
        }

        private static bool FixedTimeEquals(string? a, string b)
        {
            if (a == null) return false;
            var ab = Encoding.UTF8.GetBytes(a);
            var bb = Encoding.UTF8.GetBytes(b);
            if (ab.Length != bb.Length) return false;
            return CryptographicOperations.FixedTimeEquals(ab, bb);
        }

        private static string GenerateSeatToken()
        {
            var bytes = RandomNumberGenerator.GetBytes(32);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private string? AllocateRoomCodeLocked()
        {
            for (int round = 0; round < 2; round++)
            {
                int length = round == 0 ? _config.RoomCodeLength : _config.RoomCodeExtendedLength;
                for (int attempt = 0; attempt < _config.RoomCodeMaxAttempts; attempt++)
                {
                    var code = _codeGenerator.Generate(length);
                    if (!_rooms.ContainsKey(code) && !_tombstones.ContainsKey(code)) return code;
                }
            }
            return null;
        }
    }

    public enum DeleteRoomStatus
    {
        Deleted,
        NotFound,
        Forbidden,
    }

    public sealed class CreateRoomOutcome
    {
        public bool Ok { get; private init; }
        public JsonObject? Payload { get; private init; }
        public string? ErrorCode { get; private init; }
        public string? ErrorMessage { get; private init; }

        public static CreateRoomOutcome Success(JsonObject payload) => new() { Ok = true, Payload = payload };
        public static CreateRoomOutcome Fail(string code, string message) => new() { Ok = false, ErrorCode = code, ErrorMessage = message };
    }
}
