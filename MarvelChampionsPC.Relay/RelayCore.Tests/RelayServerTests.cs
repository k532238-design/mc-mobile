#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace MarvelChampionsPC.Relay.Tests
{
    /// <summary>2단계 릴레이 자체 테스트 (지시서 §필수 요건 1~7 + 오류 코드·경계값).</summary>
    public static class RelayServerTests
    {
        public static void Register()
        {
            TestRunner.Add("T01 RelayConfig 기본값·제약 검증 (IdleClose > HostGrace)", T01_Config);
            TestRunner.Add("T02 create → created: 방 코드·좌석·토큰·timers·seq=1", T02_Create);
            TestRunner.Add("T03 방 코드 충돌 재시도 (4자리 충돌 → 다음 코드)", T03_CodeCollisionRetry);
            TestRunner.Add("T04 방 코드 4자리 소진 → 6자리 확장 / 모두 충돌 시 ROOM_CODE_EXHAUSTED", T04_CodeExtension);
            TestRunner.Add("T05 신규 게스트 join → welcome(seat 1) + 호스트 seat 통지 + 좌석 상태", T05_JoinGuest);
            TestRunner.Add("T06 3번째 접속 거절 ROOM_FULL / 잘못된 토큰 INVALID_TOKEN", T06_ThirdRejected);
            TestRunner.Add("T07 없는 방 ROOM_NOT_FOUND / 만료 방 ROOM_EXPIRED / tombstone 정리", T07_NotFoundExpired);
            TestRunner.Add("T08 M-12 Display 완전 일치 차단 (VERSION_MISMATCH expected/actual)", T08_VersionMismatch);
            TestRunner.Add("T09 호스트 그레이스 재접속 → welcome.seed + welcome.log[] 리플레이 복구", T09_HostGraceReconnect);
            TestRunner.Add("T10 호스트 그레이스 만료 → 방·로그 삭제 + 게스트 ROOM_EXPIRED", T10_HostGraceExpiry);
            TestRunner.Add("T11 입력 로그 내용·순번·좌석 + 로그 제외 종류(snapshot/prompt/resync)", T11_LogContent);
            TestRunner.Add("T12 입력 로그 상한(MaxLogEntries) → logComplete=false, logDropped", T12_LogCap);
            TestRunner.Add("T13 순서 보장(순차): 200 action → 호스트가 보낸 순서 그대로 seq 연속", T13_OrderSequential);
            TestRunner.Add("T14 순서 보장(동시 2좌석): seq 전역 유일·단조, 좌석별 상대 순서 유지", T14_OrderConcurrent);
            TestRunner.Add("T15 메시지 종류 전달·방향 규칙(NOT_HOST/NOT_GUEST/BAD_MESSAGE)", T15_DirectionAndForwarding);
            TestRunner.Add("T16 REST 생성 → 게스트 선입장 → 호스트 늦은 접속 welcome.seats[]", T16_GuestFirstHostLate);
            TestRunner.Add("T17 호스트 첫 연결 유예 초과 → 방 만료 (HOST_FIRST_CONNECT_TIMEOUT)", T17_RestHostFirstConnectGrace);
            TestRunner.Add("T18 같은 좌석 재접속 REPLACED(4004) · 옛 소켓 정리 · 늦은 프레임 차단", T18_Replaced);
            TestRunner.Add("T19 대체된 옛 소켓의 Unregister는 무시된다", T19_ReplacedUnregisterIgnored);
            TestRunner.Add("T20 게스트 오프라인 → 좌석 예약 유지(ROOM_FULL) → 토큰 재접속 welcome", T20_GuestOfflineResume);
            TestRunner.Add("T21 ping/pong (nonce 되돌림·활동 갱신·seq 단조·로그 제외)", T21_PingPong);
            TestRunner.Add("T22 유휴 close(IdleClose) → IDLE_TIMEOUT / 호스트 유휴 뒤 그레이스 생존", T22_IdleClose);
            TestRunner.Add("T23 인증 제한(AUTH_TIMEOUT) · 미인증 메시지 NOT_AUTHENTICATED · 깨진 프레임", T23_AuthTimeout);
            TestRunner.Add("T24 방 TTL 만료 → 양쪽 ROOM_EXPIRED(TTL_EXPIRED) + 방·로그 삭제", T24_TtlExpiry);
            TestRunner.Add("T25 DELETE /room (호스트 토큰만) → ROOM_DELETED", T25_DeleteRoom);
            TestRunner.Add("T26 다중 방 격리 + 방별 독립 seq", T26_MultiRoomIsolation);
            TestRunner.Add("T27 봉투 JSON 계약: 키 5개(type,roomId,seq,ts,payload) · 인증 전 오류 seq=0", T27_EnvelopeContract);
            TestRunner.Add("T28 seed 캡처: create · snapshot · restart (게스트 snapshot은 거부)", T28_SeedCapture);
            TestRunner.Add("T29 REST CreateRoomFromRest 입력 검증", T29_RestValidation);
            TestRunner.Add("T30 tombstone 수명(TombstoneSeconds) 뒤 ROOM_NOT_FOUND로 복귀", T30_TombstoneLifetime);
            TestRunner.Add("T31 로그 없는 방(빈 로그) 호스트 재접속 welcome.log = []", T31_EmptyLogReconnect);
        }

        // ------------------------------------------------------------------ helpers

        private static async Task<Tuple<TestWorld, HostSession, GuestSession>> SetupRoom(string version = "3.17.20", string? seedJson = null, Action<RelayConfig>? configure = null, IRelayRandom? random = null)
        {
            var w = new TestWorld(configure, random);
            var host = await w.CreateHostAsync(version, seedJson);
            var guest = await w.JoinGuestAsync(host.RoomId, version);
            return Tuple.Create(w, host, guest);
        }

        private static string ActionJson(string id, int n)
        {
            return new JsonObject { ["actionId"] = id, ["kind"] = "answer", ["n"] = n }.ToJsonString();
        }

        // ------------------------------------------------------------------ T01

        private static Task T01_Config()
        {
            var c = new RelayConfig();
            c.Validate();
            Assert.Equal(300, c.HostGraceSeconds, "기본 HostGraceSeconds");
            Assert.Equal(600, c.IdleCloseSeconds, "기본 IdleCloseSeconds");
            Assert.Equal(20, c.PingIntervalSeconds, "기본 PingIntervalSeconds");
            Assert.True(c.IdleCloseSeconds > c.HostGraceSeconds, "IdleClose > HostGrace");
            Assert.Equal(4, c.RoomCodeLength, "기본 방 코드 자리수");
            Assert.Equal(6, c.RoomCodeExtendedLength, "확장 자리수");

            var bad = new RelayConfig { HostGraceSeconds = 300, IdleCloseSeconds = 300 };
            bool threw = false;
            try { bad.Validate(); } catch (ArgumentException ex) { threw = true; Assert.Contains("IdleCloseSeconds", ex.Message, "예외 메시지"); }
            Assert.True(threw, "IdleClose == HostGrace는 거부");

            threw = false;
            try { new RelayConfig { HostGraceSeconds = 300, IdleCloseSeconds = 120 }.Validate(); }
            catch (ArgumentException) { threw = true; }
            Assert.True(threw, "IdleClose < HostGrace는 거부");

            threw = false;
            try { new RelayConfig { PingIntervalSeconds = 0 }.Validate(); }
            catch (ArgumentException) { threw = true; }
            Assert.True(threw, "PingInterval 0 거부");

            threw = false;
            try { new RelayConfig { PingIntervalSeconds = 600 }.Validate(); }
            catch (ArgumentException) { threw = true; }
            Assert.True(threw, "PingInterval >= IdleClose 거부");

            threw = false;
            try { new RelayServer(new RelayConfig { HostGraceSeconds = 400, IdleCloseSeconds = 350 }); }
            catch (ArgumentException) { threw = true; }
            Assert.True(threw, "RelayServer 생성자에서도 검증");

            // 문자열 알파벳에 혼동 문자 없음
            foreach (var ch in "ILO01")
                Assert.True(RelayConfig.DefaultRoomCodeAlphabet.IndexOf(ch) < 0, $"알파벳에 {ch} 없음");
            return Task.CompletedTask;
        }

        // ------------------------------------------------------------------ T02

        private static async Task T02_Create()
        {
            var w = new TestWorld();
            var host = await w.CreateHostAsync();
            var created = host.Sink.Last("created");

            Assert.Equal("created", created.Type, "type");
            Assert.Equal(host.RoomId, created.RoomId, "봉투 roomId");
            Assert.Equal(1L, created.Seq, "created seq = 1");
            Assert.Equal(w.Clock.Now.ToUnixTimeMilliseconds(), created.Ts, "ts = 서버 시계");
            Assert.Equal(host.RoomId, created.Payload!["roomId"]!.GetValue<string>(), "payload.roomId");
            Assert.Equal(0L, J.Lng(created, "seat"), "seat 0");
            Assert.Equal("host", J.Str(created, "role"), "role");
            Assert.Equal(host.SeatToken, J.Str(created, "seatToken"), "seatToken");
            Assert.True(host.SeatToken.Length >= 32, "seatToken 길이 >= 32");
            Assert.Equal("3.17.20", J.Str(created, "version"), "version");
            Assert.Equal(false, J.Bool(created, "reconnected"), "reconnected false");
            Assert.Equal(4, host.RoomId.Length, "방 코드 4자리");
            foreach (var ch in host.RoomId)
                Assert.True(RelayConfig.DefaultRoomCodeAlphabet.IndexOf(ch) >= 0, $"방 코드 문자 {ch}");

            var seats = J.Arr(created, "seats");
            Assert.Equal(2, seats.Count, "seats 길이 2 (2인 고정)");
            var s0 = seats[0]!.AsObject();
            var s1 = seats[1]!.AsObject();
            Assert.Equal(0L, J.Lng(s0, "seat"), "seat0 index");
            Assert.Equal(true, J.Bool(s0, "connected"), "seat0 connected");
            Assert.Equal(true, J.Bool(s0, "occupied"), "seat0 occupied");
            Assert.Equal("3.17.20", J.Str(s0, "version"), "seat0 version");
            Assert.Equal(1L, J.Lng(s1, "seat"), "seat1 index");
            Assert.Equal(false, J.Bool(s1, "connected"), "seat1 connected false");
            Assert.Equal(false, J.Bool(s1, "occupied"), "seat1 occupied false");

            var timers = created.Payload!["timers"]!.AsObject();
            Assert.Equal(300L, J.Lng(timers, "hostGraceSeconds"), "timers.hostGraceSeconds");
            Assert.Equal(600L, J.Lng(timers, "idleCloseSeconds"), "timers.idleCloseSeconds");
            Assert.Equal(20L, J.Lng(timers, "pingIntervalSeconds"), "timers.pingIntervalSeconds");
            Assert.Equal(2L, J.Lng(timers, "seatCount"), "timers.seatCount");

            Assert.Equal(1, w.Server.RoomCount, "RoomCount 1");
            var info = w.Server.GetRoomInfo(host.RoomId);
            Assert.NotNull(info, "RoomInfo");
            Assert.Equal(true, info!.HostConnected, "HostConnected");
            Assert.Equal(false, info.GuestOccupied, "GuestOccupied false");
            Assert.Equal(0, info.LogCount, "초기 로그 0");
            Assert.Equal(1L, info.Seq, "room.Seq 1");
        }

        // ------------------------------------------------------------------ T03

        private static async Task T03_CodeCollisionRetry()
        {
            // 1st code: 4×0 → "AAAA"; 2nd code: first draw "AAAA"(충돌) → retry 4×1 → "BBBB"
            var script = new List<int>();
            script.AddRange(ScriptedRandom.Repeat(0, 4)); // host1 → AAAA
            script.AddRange(ScriptedRandom.Repeat(0, 4)); // host2 attempt1 → AAAA (충돌)
            script.AddRange(ScriptedRandom.Repeat(1, 4)); // host2 attempt2 → BBBB
            var w = new TestWorld(random: new ScriptedRandom(script));
            var h1 = await w.CreateHostAsync();
            var h2 = await w.CreateHostAsync();
            Assert.Equal("AAAA", h1.RoomId, "첫 방 코드");
            Assert.Equal("BBBB", h2.RoomId, "충돌 재시도 뒤 방 코드");
            Assert.Equal(2, w.Server.RoomCount, "방 2개");
            Assert.Equal(12, 4 + 4 + 4, "소비된 난수 수(개념 확인)");
        }

        // ------------------------------------------------------------------ T04

        private static async Task T04_CodeExtension()
        {
            // MaxAttempts=1: host1 → "DDDD"(index 3). host2: 4자리 충돌 → 확장 6자리 "DDDDDD".
            // host3: 4자리 충돌, 6자리 충돌 → ROOM_CODE_EXHAUSTED
            var script = new List<int>();
            script.AddRange(ScriptedRandom.Repeat(3, 4)); // host1 → DDDD
            script.AddRange(ScriptedRandom.Repeat(3, 4)); // host2 4자리 → DDDD 충돌
            script.AddRange(ScriptedRandom.Repeat(3, 6)); // host2 6자리 → DDDDDD 성공
            script.AddRange(ScriptedRandom.Repeat(3, 4)); // host3 4자리 충돌
            script.AddRange(ScriptedRandom.Repeat(3, 6)); // host3 6자리 충돌
            var w = new TestWorld(c => { c.RoomCodeMaxAttempts = 1; }, new ScriptedRandom(script));
            var h1 = await w.CreateHostAsync();
            var h2 = await w.CreateHostAsync();
            Assert.Equal("DDDD", h1.RoomId, "4자리");
            Assert.Equal("DDDDDD", h2.RoomId, "충돌 시 6자리 확장");
            Assert.Equal(6, h2.RoomId.Length, "확장 길이 6");

            var (h3Id, h3Sink) = w.Connect("host3");
            await w.SendAsync(h3Id, "create", "{\"version\":\"3.17.20\"}");
            var err = h3Sink.Last("error");
            Assert.Equal("ROOM_CODE_EXHAUSTED", J.Code(err), "코드 소진 오류");
            Assert.Equal(true, J.Fatal(err), "fatal");
            Assert.Equal(RelayCloseCodes.RoomCodeExhausted, h3Sink.FirstClose.Code, "close 4011");
            Assert.Equal(2, w.Server.RoomCount, "방 수 변화 없음");
        }

        // ------------------------------------------------------------------ T05

        private static async Task T05_JoinGuest()
        {
            var w = new TestWorld();
            var host = await w.CreateHostAsync();
            host.Sink.ClearTimeline();

            // 소문자+공백 방 코드 정규화 확인
            var messy = "  " + host.RoomId.ToLowerInvariant() + " ";
            var guest = await w.JoinGuestAsync(messy);
            var welcome = guest.Sink.Last("welcome");

            Assert.Equal("welcome", welcome.Type, "welcome");
            Assert.Equal(host.RoomId, welcome.RoomId, "roomId 정규화");
            Assert.Equal(1L, J.Lng(welcome, "seat"), "guest seat 1");
            Assert.Equal("guest", J.Str(welcome, "role"), "role guest");
            Assert.True(guest.SeatToken.Length >= 32, "guest seatToken");
            Assert.True(guest.SeatToken != host.SeatToken, "좌석 토큰 서로 다름");
            Assert.Equal(false, J.Bool(welcome, "reconnected"), "신규 참가는 reconnected=false");
            Assert.Equal(RelayMessageTypes.Error, RelayMessageTypes.Error, "type constants");
            Assert.True(welcome.Payload!.AsObject().ContainsKey("seats"), "welcome에 seats[] 포함");
            Assert.True(!welcome.Payload.AsObject().ContainsKey("log"), "guest welcome에는 log 없음");
            Assert.True(!welcome.Payload.AsObject().ContainsKey("seed"), "guest welcome에는 seed 없음");

            var seats = J.Arr(welcome, "seats");
            Assert.Equal(true, J.Bool(seats[0]!.AsObject(), "connected"), "seat0 connected");
            Assert.Equal(true, J.Bool(seats[1]!.AsObject(), "connected"), "seat1 connected");
            Assert.Equal("guest", J.Str(seats[1]!.AsObject(), "role"), "seat1 role");
            Assert.True(welcome.Seq > 1, "welcome seq > created seq");

            // 호스트가 받은 seat 통지 (joined)
            var notice = host.Sink.Last("seat");
            Assert.Equal(1L, J.Lng(notice, "changedSeat"), "changedSeat 1");
            Assert.Equal(true, J.Bool(notice, "connected"), "connected true");
            Assert.Equal("joined", J.Str(notice, "reason"), "reason joined");
            Assert.True(notice.Seq > 1, "seat 통지 seq > created seq(1)");
            var noticeSeats = J.Arr(notice, "seats");
            Assert.Equal(true, J.Bool(noticeSeats[1]!.AsObject(), "connected"), "통지 seats[1].connected");

            var info = w.Server.GetRoomInfo(host.RoomId)!;
            Assert.Equal(true, info.GuestOccupied, "GuestOccupied");
            Assert.Equal(true, info.GuestConnected, "GuestConnected");
            Assert.Equal(2, w.Server.ConnectionCount, "연결 2개");
            Assert.Equal(null, host.Sink.LastOrNull("welcome"), "호스트는 welcome을 받지 않음");
        }

        // ------------------------------------------------------------------ T06

        private static async Task T06_ThirdRejected()
        {
            var (w, host, guest) = await SetupRoom();
            long seqBefore = w.Server.GetRoomInfo(host.RoomId)!.Seq;

            // 3번째 접속 (토큰 없음) → ROOM_FULL
            var (t3Id, t3) = w.Connect("third");
            await w.SendAsync(t3Id, "join", new JsonObject { ["roomId"] = host.RoomId, ["version"] = "3.17.20" }.ToJsonString());
            var err = t3.Last("error");
            Assert.Equal("ROOM_FULL", J.Code(err), "3인 거절 코드");
            Assert.Equal(true, J.Fatal(err), "fatal");
            Assert.Equal(RelayCloseCodes.RoomFull, t3.FirstClose.Code, "close 4002");
            Assert.Equal(null, t3.LastOrNull("welcome"), "welcome 없음");
            Assert.Equal(seqBefore, w.Server.GetRoomInfo(host.RoomId)!.Seq, "방 seq 변하지 않음");
            Assert.Equal(2, w.Server.ConnectionCount, "거절된 연결 제거 → 2");

            // 잘못된 토큰 → INVALID_TOKEN
            var (badId, bad) = w.Connect("badtoken");
            await w.SendAsync(badId, "join", new JsonObject { ["roomId"] = host.RoomId, ["version"] = "3.17.20", ["seatToken"] = "not-a-real-token" }.ToJsonString());
            var err2 = bad.Last("error");
            Assert.Equal("INVALID_TOKEN", J.Code(err2), "잘못된 토큰 코드");
            Assert.Equal(true, J.Fatal(err2), "fatal");
            Assert.Equal(RelayCloseCodes.InvalidToken, bad.FirstClose.Code, "close 4005");
            Assert.Equal(2, w.Server.ConnectionCount, "연결 수 유지");

            // 원래 게스트는 영향 없음
            Assert.Equal(false, guest.Sink.Closed, "게스트 연결 유지");
            await w.SendAsync(guest.ConnId, "action", ActionJson("a1", 1));
            Assert.Equal(1, host.Sink.Of("action").Count, "기존 게스트 입력 정상 전달");
        }

        // ------------------------------------------------------------------ T07

        private static async Task T07_NotFoundExpired()
        {
            var w = new TestWorld();
            var (id, sink) = w.Connect("probe");
            await w.SendAsync(id, "join", new JsonObject { ["roomId"] = "ZZZZ", ["version"] = "3.17.20" }.ToJsonString());
            var err = sink.Last("error");
            Assert.Equal("ROOM_NOT_FOUND", J.Code(err), "없는 방");
            Assert.Equal(true, J.Fatal(err), "fatal");
            Assert.Equal("ZZZZ", err.RoomId, "오류 봉투 roomId = 요청 코드");
            Assert.Equal(0L, err.Seq, "인증 전 오류 seq=0");
            Assert.Equal(RelayCloseCodes.RoomNotFound, sink.FirstClose.Code, "close 4001");

            // 만료 방 → ROOM_EXPIRED
            var host = await w.CreateHostAsync();
            var guest = await w.JoinGuestAsync(host.RoomId);
            await w.Server.UnregisterConnectionAsync(host.ConnId);
            w.Clock.AdvanceSeconds(w.Config.HostGraceSeconds + 1);
            await w.Server.TickAsync();
            Assert.Equal(0, w.Server.RoomCount, "방 제거");

            var (id2, sink2) = w.Connect("probe2");
            await w.SendAsync(id2, "join", new JsonObject { ["roomId"] = host.RoomId, ["version"] = "3.17.20" }.ToJsonString());
            var err2 = sink2.Last("error");
            Assert.Equal("ROOM_EXPIRED", J.Code(err2), "만료 방");
            Assert.Equal(true, J.Fatal(err2), "fatal");
            Assert.Equal("HOST_GRACE_EXPIRED", J.Str(err2, "reason"), "reason");
            Assert.True(err2.Payload!.AsObject().ContainsKey("expiredAt"), "expiredAt 포함");
            Assert.Equal(RelayCloseCodes.RoomExpired, sink2.FirstClose.Code, "close 4010");
            // 옛 게스트도 ROOM_EXPIRED를 받았다
            Assert.Equal("ROOM_EXPIRED", J.Code(guest.Sink.Last("error")), "게스트 통지");
        }

        // ------------------------------------------------------------------ T08

        private static async Task T08_VersionMismatch()
        {
            var w = new TestWorld();
            var host = await w.CreateHostAsync("3.17.20");

            string[] badVersions = { "3.17.19", "3.17.2", "3.17.20 ", "3.17.20\n", "3.17.200", "v3.17.20" };
            foreach (var bad in badVersions)
            {
                var (id, sink) = w.Connect("vm");
                await w.SendAsync(id, "join", new JsonObject { ["roomId"] = host.RoomId, ["version"] = bad }.ToJsonString());
                var err = sink.Last("error");
                Assert.Equal("VERSION_MISMATCH", J.Code(err), $"버전 {bad}");
                Assert.Equal(true, J.Fatal(err), "fatal");
                Assert.Equal("3.17.20", J.Str(err, "expected"), "expected");
                Assert.Equal(bad, J.Str(err, "actual"), "actual");
                Assert.Equal(RelayCloseCodes.VersionMismatch, sink.FirstClose.Code, "close 4003");
                Assert.Equal(null, sink.LastOrNull("welcome"), "welcome 없음");
            }
            Assert.Equal(false, w.Server.GetRoomInfo(host.RoomId)!.GuestOccupied, "버전 차단 뒤 좌석 비어 있음");

            // protocol 불일치 (protocol을 함께 보낸 경우만)
            var h2 = await w.CreateHostAsync("3.17.20", protocol: 1);
            var (pid, psink) = w.Connect("pm");
            await w.SendAsync(pid, "join", new JsonObject { ["roomId"] = h2.RoomId, ["version"] = "3.17.20", ["protocol"] = 2 }.ToJsonString());
            var perr = psink.Last("error");
            Assert.Equal("PROTOCOL_MISMATCH", J.Code(perr), "프로토콜 불일치");
            Assert.Equal(1L, J.Lng(perr, "expected"), "expected 1");
            Assert.Equal(2L, J.Lng(perr, "actual"), "actual 2");
            Assert.Equal(RelayCloseCodes.ProtocolMismatch, psink.FirstClose.Code, "close 4006");

            // 완전 일치하면 통과
            var guest = await w.JoinGuestAsync(host.RoomId, "3.17.20");
            Assert.Equal(1L, J.Lng(guest.Sink.Last("welcome"), "seat"), "정확 일치 통과");

            // create에 version 없음 → BAD_MESSAGE
            var (cid, csink) = w.Connect("nover");
            await w.SendAsync(cid, "create", "{}");
            Assert.Equal("BAD_MESSAGE", J.Code(csink.Last("error")), "version 누락");
            Assert.Equal(RelayCloseCodes.BadMessage, csink.FirstClose.Code, "close 4007");
        }

        // ------------------------------------------------------------------ T09

        private static async Task T09_HostGraceReconnect()
        {
            var w = new TestWorld();
            var host = await w.CreateHostAsync();
            var guest = await w.JoinGuestAsync(host.RoomId);

            await w.SendAsync(guest.ConnId, "action", ActionJson("a1", 1));
            // seed는 호스트 스냅샷에서 캡처된다 (create에는 없었다)
            await w.SendAsync(host.ConnId, "snapshot", new JsonObject { ["stateVersion"] = 1, ["seed"] = "S-42", ["board"] = "snap1" }.ToJsonString());
            await w.SendAsync(guest.ConnId, "action", ActionJson("a2", 2));
            Assert.Equal(2, host.Sink.Of("action").Count, "호스트가 받은 게스트 action 2개");
            Assert.Equal(2, w.Server.GetLogSnapshot(host.RoomId).Count, "로그 2건");

            // 호스트 소켓 끊김
            var dropTime = w.Clock.Now;
            await w.Server.UnregisterConnectionAsync(host.ConnId);
            var offlineNotice = guest.Sink.Last("seat");
            Assert.Equal("hostOffline", J.Str(offlineNotice, "reason"), "게스트에 hostOffline 통지");
            Assert.Equal(false, J.Bool(offlineNotice, "connected"), "connected false");
            Assert.Equal(dropTime.AddSeconds(300).ToUnixTimeMilliseconds(), J.Lng(offlineNotice, "graceDeadline"), "graceDeadline");

            // 유예 1초 전: 아직 살아 있음
            w.Clock.AdvanceSeconds(w.Config.HostGraceSeconds - 1);
            await w.Server.TickAsync();
            Assert.Equal(1, w.Server.RoomCount, "그레이스 직전 방 유지");

            // 같은 토큰으로 호스트 재접속 → welcome에 seed + 누적 로그 전체
            var (newHostId, newHostSink) = await w.ReconnectAsync(host.RoomId, "3.17.20", host.SeatToken, "host2");
            var welcome = newHostSink.Last("welcome");
            Assert.Equal(true, J.Bool(welcome, "reconnected"), "reconnected true");
            Assert.Equal(0L, J.Lng(welcome, "seat"), "호스트 좌석 0 복원");
            Assert.Equal(host.SeatToken, J.Str(welcome, "seatToken"), "같은 seatToken");
            Assert.Equal("S-42", J.Str(welcome, "seed"), "seed 반환");
            Assert.Equal(2L, J.Lng(welcome, "logCount"), "logCount 2");
            Assert.Equal(true, J.Bool(welcome, "logComplete"), "logComplete");
            var log = J.Arr(welcome, "log");
            Assert.Equal(2, log.Count, "welcome.log 길이");
            Assert.Equal("a1", J.Str(log[0]!.AsObject()["payload"]!.AsObject(), "actionId"), "log[0] payload");
            Assert.Equal("a2", J.Str(log[1]!.AsObject()["payload"]!.AsObject(), "actionId"), "log[1] payload");
            Assert.Equal(1L, J.Lng(log[0]!.AsObject(), "seat"), "log[0].seat = guest");
            Assert.Equal("action", J.Str(log[0]!.AsObject(), "type"), "log[0].type");
            Assert.True(J.Lng(log[1]!.AsObject(), "seq") > J.Lng(log[0]!.AsObject(), "seq"), "log seq 단조");
            Assert.Equal(J.Lng(log[1]!.AsObject(), "seq"), J.Lng(welcome, "logLastSeq"), "logLastSeq");
            var seats = J.Arr(welcome, "seats");
            Assert.Equal(true, J.Bool(seats[0]!.AsObject(), "connected"), "host connected");
            Assert.Equal(true, J.Bool(seats[1]!.AsObject(), "connected"), "guest connected");
            Assert.Equal("reconnected", J.Str(guest.Sink.Last("seat"), "reason"), "게스트에 reconnected 통지");

            // 원래 그레이스 시각을 넘겨도 재접속했으므로 방 유지
            w.Clock.AdvanceSeconds(10);
            await w.Server.TickAsync();
            Assert.Equal(1, w.Server.RoomCount, "재접속 뒤 그레이스 무시");
            Assert.Equal(null, w.Server.GetRoomInfo(host.RoomId)!.HostOfflineSince, "HostOfflineSince 해제");

            // 새 호스트 소켓으로 스냅샷 전송 정상
            await w.SendAsync(newHostId, "snapshot", "{\"stateVersion\":2}");
            Assert.Equal(2, guest.Sink.Of("snapshot").Count, "새 호스트 스냅샷 도착");
        }

        // ------------------------------------------------------------------ T10

        private static async Task T10_HostGraceExpiry()
        {
            var w = new TestWorld();
            var host = await w.CreateHostAsync();
            var guest = await w.JoinGuestAsync(host.RoomId);
            await w.SendAsync(guest.ConnId, "action", ActionJson("a1", 1));
            Assert.Equal(1, w.Server.GetLogSnapshot(host.RoomId).Count, "로그 1건");

            await w.Server.UnregisterConnectionAsync(host.ConnId);
            w.Clock.AdvanceSeconds(w.Config.HostGraceSeconds - 1);
            await w.Server.TickAsync();
            Assert.Equal(1, w.Server.RoomCount, "299초: 유지");
            Assert.Equal(false, guest.Sink.Closed, "게스트 소켓 유지");

            w.Clock.AdvanceSeconds(2); // 301초
            await w.Server.TickAsync();
            Assert.Equal(0, w.Server.RoomCount, "301초: 방 만료");
            var gerr = guest.Sink.Last("error");
            Assert.Equal("ROOM_EXPIRED", J.Code(gerr), "게스트 ROOM_EXPIRED");
            Assert.Equal(true, J.Fatal(gerr), "fatal");
            Assert.Equal("HOST_GRACE_EXPIRED", J.Str(gerr, "reason"), "reason");
            Assert.Equal(RelayCloseCodes.RoomExpired, guest.Sink.FirstClose.Code, "close 4010");
            Assert.Equal(0, w.Server.GetLogSnapshot(host.RoomId).Count, "만료 시 로그 삭제");
            Assert.NotNull(w.Server.GetTombstone(host.RoomId), "tombstone 기록");
            Assert.Equal("HOST_GRACE_EXPIRED", w.Server.GetTombstone(host.RoomId)!.Reason, "tombstone reason");

            // 옛 호스트 토큰으로도 복구 불가
            var (_, sink2) = await w.ReconnectAsync(host.RoomId, "3.17.20", host.SeatToken, "host2");
            Assert.Equal("ROOM_EXPIRED", J.Code(sink2.Last("error")), "만료 뒤 재접속 거절");
            Assert.Equal(0, w.Server.ConnectionCount, "남은 연결 0");
        }

        // ------------------------------------------------------------------ T11

        private static async Task T11_LogContent()
        {
            var w = new TestWorld();
            var host = await w.CreateHostAsync("3.17.20", seedJson: "\"123456789\"");
            var guest = await w.JoinGuestAsync(host.RoomId);

            for (int i = 1; i <= 5; i++) await w.SendAsync(guest.ConnId, "action", ActionJson("a" + i, i));
            await w.SendAsync(host.ConnId, "action", ActionJson("h1", 100));
            await w.SendAsync(guest.ConnId, "breakTimer", "{\"action\":\"start\",\"by\":1}");
            await w.SendAsync(guest.ConnId, "restart", "{\"decision\":\"request\"}");
            await w.SendAsync(guest.ConnId, "help", "{\"phase\":\"requested\",\"requester\":1,\"helper\":0}");
            // 로그 제외 종류
            await w.SendAsync(host.ConnId, "snapshot", "{\"stateVersion\":3}");
            await w.SendAsync(host.ConnId, "prompt", "{\"kind\":\"choice\",\"owner\":1}");
            await w.SendAsync(guest.ConnId, "resync", "{\"reason\":\"reconnect\"}");

            var log = w.Server.GetLogSnapshot(host.RoomId);
            Assert.Equal(9, log.Count, "로그 9건 (action 6 + breakTimer + restart + help)");
            Assert.SeqEqual(new[] { "action", "action", "action", "action", "action", "action", "breakTimer", "restart", "help" },
                log.Select(e => e.Type), "로그 종류 순서");
            Assert.SeqEqual(new[] { 1, 1, 1, 1, 1, 0, 1, 1, 1 }, log.Select(e => e.Seat), "로그 좌석(호스트 action=0)");
            Assert.SeqStrictlyIncreasing(log.Select(e => e.Seq), "로그 seq 단조");
            for (int i = 1; i < log.Count; i++) Assert.Equal(log[i - 1].Seq + 1, log[i].Seq, "로그 seq 연속(다른 메시지 없음)");

            // 호스트가 받은 순서: a1..a5, breakTimer, restart, help, resync
            var hostActions = host.Sink.Of("action");
            Assert.Equal(5, hostActions.Count, "호스트 수신 action 5");
            for (int i = 0; i < 5; i++)
                Assert.Equal("a" + (i + 1), J.Str(hostActions[i].Payload!.AsObject(), "actionId"), $"action 순서 {i}");
            var hostAll = host.Sink.All();
            Assert.SeqStrictlyIncreasing(hostAll.Select(e => e.Seq), "호스트 수신 seq 단조");
            Assert.Equal("breakTimer", hostAll[hostAll.Count - 4].Type, "breakTimer 순서");
            Assert.Equal("restart", hostAll[hostAll.Count - 3].Type, "restart 순서");
            Assert.Equal("help", hostAll[hostAll.Count - 2].Type, "help 순서");
            Assert.Equal("resync", hostAll[hostAll.Count - 1].Type, "resync → 호스트 수신");

            // 게스트가 받은 것: 호스트 action(h1) → snapshot → prompt
            var guestAll = guest.Sink.All();
            var guestTail = guestAll.Skip(guestAll.Count - 3).ToList();
            Assert.Equal("action", guestTail[0].Type, "호스트 action 전달");
            Assert.Equal("h1", J.Str(guestTail[0].Payload!.AsObject(), "actionId"), "h1 payload");
            Assert.Equal("snapshot", guestTail[1].Type, "snapshot 전달");
            Assert.Equal("prompt", guestTail[2].Type, "prompt 전달");
            Assert.Equal("reconnect", J.Str(host.Sink.Last("resync"), "reason"), "resync payload 유지");

            // 로그에 snapshot/prompt/resync 없음
            Assert.True(log.All(e => e.Type != "snapshot" && e.Type != "prompt" && e.Type != "resync"), "비로그 종류가 로그에 없음");

            // 호스트 재접속 welcome.log == GetLogSnapshot
            await w.Server.UnregisterConnectionAsync(host.ConnId);
            var (_, newHost) = await w.ReconnectAsync(host.RoomId, "3.17.20", host.SeatToken, "host2");
            var welcome = newHost.Last("welcome");
            Assert.Equal("123456789", J.Str(welcome, "seed"), "create seed 반환");
            var wlog = J.Arr(welcome, "log");
            Assert.Equal(9, wlog.Count, "welcome.log 9건");
            for (int i = 0; i < 9; i++)
            {
                var e = wlog[i]!.AsObject();
                Assert.Equal(log[i].Seq, J.Lng(e, "seq"), $"welcome.log[{i}].seq");
                Assert.Equal(log[i].Type, J.Str(e, "type"), $"welcome.log[{i}].type");
                Assert.Equal(log[i].Seat, (int)J.Lng(e, "seat"), $"welcome.log[{i}].seat");
                Assert.Equal(log[i].Payload!.ToJsonString(), e["payload"]!.ToJsonString(), $"welcome.log[{i}].payload");
            }
        }

        // ------------------------------------------------------------------ T12

        private static async Task T12_LogCap()
        {
            var w = new TestWorld(c => { c.MaxLogEntries = 3; });
            var host = await w.CreateHostAsync();
            var guest = await w.JoinGuestAsync(host.RoomId);
            for (int i = 1; i <= 5; i++) await w.SendAsync(guest.ConnId, "action", ActionJson("a" + i, i));

            Assert.Equal(5, host.Sink.Of("action").Count, "전달은 5건 모두");
            var info = w.Server.GetRoomInfo(host.RoomId)!;
            Assert.Equal(3, info.LogCount, "로그는 상한 3건");
            Assert.Equal(false, info.LogComplete, "logComplete false");
            Assert.Equal(2, info.LogDropped, "logDropped 2");
            var log = w.Server.GetLogSnapshot(host.RoomId);
            Assert.SeqEqual(new[] { "a1", "a2", "a3" }, log.Select(e => J.Str(e.Payload!.AsObject(), "actionId")), "앞 3건 보존");

            await w.Server.UnregisterConnectionAsync(host.ConnId);
            var (_, newHost) = await w.ReconnectAsync(host.RoomId, "3.17.20", host.SeatToken);
            var welcome = newHost.Last("welcome");
            Assert.Equal(3L, J.Lng(welcome, "logCount"), "welcome logCount 3");
            Assert.Equal(false, J.Bool(welcome, "logComplete"), "welcome logComplete false");
            Assert.Equal(2L, J.Lng(welcome, "logDropped"), "welcome logDropped 2");
        }

        // ------------------------------------------------------------------ T13

        private static async Task T13_OrderSequential()
        {
            var (w, host, guest) = await SetupRoom();
            const int n = 200;
            for (int i = 0; i < n; i++)
                await w.SendAsync(guest.ConnId, "action", ActionJson("g" + i, i));

            var received = host.Sink.Of("action");
            Assert.Equal(n, received.Count, "호스트 수신 수");
            for (int i = 0; i < n; i++)
            {
                Assert.Equal("g" + i, J.Str(received[i].Payload!.AsObject(), "actionId"), $"순서 {i}");
                Assert.Equal(i, (int)J.Lng(received[i].Payload!.AsObject(), "n"), $"payload.n {i}");
            }
            var seqs = received.Select(e => e.Seq).ToList();
            Assert.SeqStrictlyIncreasing(seqs, "호스트 수신 seq");
            for (int i = 1; i < n; i++) Assert.Equal(seqs[i - 1] + 1, seqs[i], $"seq 연속 {i}");
            Assert.Equal(n, w.Server.GetLogSnapshot(host.RoomId).Count, "로그 200건");
            Assert.SeqStrictlyIncreasing(w.Server.GetLogSnapshot(host.RoomId).Select(e => e.Seq), "로그 seq");
        }

        // ------------------------------------------------------------------ T14

        private static async Task T14_OrderConcurrent()
        {
            var (w, host, guest) = await SetupRoom();
            const int n = 100;

            var hostTask = Task.Run(async () =>
            {
                for (int i = 0; i < n; i++) await w.SendAsync(host.ConnId, "snapshot", new JsonObject { ["n"] = i, ["from"] = "h" }.ToJsonString());
            });
            var guestTask = Task.Run(async () =>
            {
                for (int i = 0; i < n; i++) await w.SendAsync(guest.ConnId, "action", ActionJson("g" + i, i));
            });
            await Task.WhenAll(hostTask, guestTask);

            var hActions = host.Sink.Of("action");
            var gSnaps = guest.Sink.Of("snapshot");
            Assert.Equal(n, hActions.Count, "호스트 수신 action 수");
            Assert.Equal(n, gSnaps.Count, "게스트 수신 snapshot 수");
            for (int i = 0; i < n; i++)
            {
                Assert.Equal("g" + i, J.Str(hActions[i].Payload!.AsObject(), "actionId"), $"게스트 상대 순서 {i}");
                Assert.Equal(i, (int)J.Lng(gSnaps[i].Payload!.AsObject(), "n"), $"호스트 상대 순서 {i}");
            }
            Assert.SeqStrictlyIncreasing(host.Sink.All().Select(e => e.Seq), "호스트 수신 seq 단조(전체)");
            Assert.SeqStrictlyIncreasing(guest.Sink.All().Select(e => e.Seq), "게스트 수신 seq 단조(전체)");

            // 방 전역 seq 유일
            var allSeqs = host.Sink.All().Select(e => e.Seq).Concat(guest.Sink.All().Select(e => e.Seq)).ToList();
            Assert.Equal(allSeqs.Count, allSeqs.Distinct().Count(), "방 전역 seq 중복 없음");
            Assert.Equal(n, w.Server.GetLogSnapshot(host.RoomId).Count, "action 로그 100건(동시 snapshot은 로그 X)");
        }

        // ------------------------------------------------------------------ T15

        private static async Task T15_DirectionAndForwarding()
        {
            var (w, host, guest) = await SetupRoom();

            // host snapshot → guest (payload 원형 보존: 한국어·중첩·숫자)
            var snapJson = new JsonObject
            {
                ["stateVersion"] = 7,
                ["viewer"] = new JsonObject { ["mode"] = "GuestNet", ["index"] = 1 },
                ["log"] = new JsonArray("카드 이름: 수호자", "두 번째 줄"),
                ["stack"] = new JsonArray(1, 2, 3),
            }.ToJsonString();
            await w.SendAsync(host.ConnId, "snapshot", snapJson);
            var gsnap = guest.Sink.Last("snapshot");
            Assert.Equal(snapJson, gsnap.Payload!.ToJsonString(), "snapshot payload 원형 보존");
            Assert.Equal(host.RoomId, gsnap.RoomId, "roomId");

            // host prompt → guest
            await w.SendAsync(host.ConnId, "prompt", "{\"kind\":\"ack\",\"owner\":1,\"public\":true,\"title\":\"확인\"}");
            Assert.Equal("확인", J.Str(guest.Sink.Last("prompt"), "title"), "prompt 전달");

            // guest resync → host
            await w.SendAsync(guest.ConnId, "resync", "{\"reason\":\"reconnect\",\"stateVersion\":7}");
            Assert.Equal(7L, J.Lng(host.Sink.Last("resync"), "stateVersion"), "resync 전달");

            // 방향 위반: guest snapshot → error NOT_HOST, 호스트에 전달 없음
            int hostCountBefore = host.Sink.All().Count;
            await w.SendAsync(guest.ConnId, "snapshot", "{\"stateVersion\":99}");
            var e1 = guest.Sink.Last("error");
            Assert.Equal("NOT_HOST", J.Code(e1), "게스트 snapshot → NOT_HOST");
            Assert.Equal(false, J.Fatal(e1), "비fatal");
            Assert.Equal(hostCountBefore, host.Sink.All().Count, "호스트에 전달되지 않음");
            Assert.Equal(false, guest.Sink.Closed, "연결 유지");

            // 방향 위반: host resync → error NOT_GUEST
            await w.SendAsync(host.ConnId, "resync", "{}");
            var e2 = host.Sink.Last("error");
            Assert.Equal("NOT_GUEST", J.Code(e2), "호스트 resync → NOT_GUEST");
            Assert.Equal(false, J.Fatal(e2), "비fatal");

            // 양방향 종류
            await w.SendAsync(guest.ConnId, "restart", "{\"decision\":\"request\"}");
            await w.SendAsync(guest.ConnId, "breakTimer", "{\"action\":\"start\",\"by\":1}");
            await w.SendAsync(guest.ConnId, "help", "{\"phase\":\"requested\"}");
            await w.SendAsync(host.ConnId, "restart", "{\"decision\":\"accept\"}");
            await w.SendAsync(host.ConnId, "breakTimer", "{\"action\":\"stop\",\"by\":1}");
            await w.SendAsync(host.ConnId, "help", "{\"phase\":\"helperTurn\"}");
            Assert.Equal("request", J.Str(host.Sink.Last("restart"), "decision"), "guest restart → host");
            Assert.Equal("accept", J.Str(guest.Sink.Last("restart"), "decision"), "host restart → guest");
            Assert.Equal("start", J.Str(host.Sink.Last("breakTimer"), "action"), "guest breakTimer → host");
            Assert.Equal("stop", J.Str(guest.Sink.Last("breakTimer"), "action"), "host breakTimer → guest");
            Assert.Equal("requested", J.Str(host.Sink.Last("help"), "phase"), "guest help → host");
            Assert.Equal("helperTurn", J.Str(guest.Sink.Last("help"), "phase"), "host help → guest");

            // 게스트 action은 로그, 호스트 action도 로그(호스트 입력 기록)
            await w.SendAsync(host.ConnId, "action", ActionJson("h1", 0));
            Assert.Equal("h1", J.Str(guest.Sink.Last("action").Payload!.AsObject(), "actionId"), "host action → guest");
            Assert.Equal(1, w.Server.GetLogSnapshot(host.RoomId).Count(e => e.Type == "action" && e.Seat == 0), "host action 로그 seat 0");

            // 알 수 없는 종류 / 서버 전용 종류 / 깨진 JSON → BAD_MESSAGE 비fatal
            await w.SendAsync(guest.ConnId, "bogus", "{}");
            Assert.Equal("BAD_MESSAGE", J.Code(guest.Sink.Last("error")), "알 수 없는 종류");
            await w.SendAsync(guest.ConnId, "welcome", "{}");
            Assert.Equal("BAD_MESSAGE", J.Code(guest.Sink.Last("error")), "서버 전용 종류");
            int errsBefore = guest.Sink.Of("error").Count;
            await w.SendRawAsync(guest.ConnId, "{not-json");
            Assert.Equal(errsBefore + 1, guest.Sink.Of("error").Count, "깨진 JSON → error");
            Assert.Equal("BAD_MESSAGE", J.Code(guest.Sink.Last("error")), "깨진 JSON 코드");
            Assert.Equal(false, J.Fatal(guest.Sink.Last("error")), "깨진 JSON 비fatal(인증 뒤)");
            Assert.Equal(false, guest.Sink.Closed, "연결 유지");
        }

        // ------------------------------------------------------------------ T16

        private static async Task T16_GuestFirstHostLate()
        {
            var w = new TestWorld();
            var created = w.Server.CreateRoomFromRest("3.17.20", 1, JsonNode.Parse("777"));
            Assert.True(created.Ok, "REST 생성 성공");
            var cp = created.Payload!;
            var roomId = J.Str(cp, "roomId");
            var hostToken = J.Str(cp, "seatToken");
            Assert.Equal(0L, J.Lng(cp, "seat"), "REST seat 0");
            Assert.Equal(true, J.Bool(cp, "createdByRest"), "createdByRest");
            var cseats = cp["seats"]!.AsArray();
            Assert.Equal(false, J.Bool(cseats[0]!.AsObject(), "connected"), "호스트 아직 미접속");
            Assert.Equal(false, J.Bool(cseats[1]!.AsObject(), "occupied"), "게스트 비어 있음");

            // 게스트가 먼저 들어온다 (호스트 소켓 연결 전)
            var guest = await w.JoinGuestAsync(roomId, "3.17.20");
            var gw = guest.Sink.Last("welcome");
            Assert.Equal(1L, J.Lng(gw, "seat"), "게스트 seat 1");
            Assert.Equal(false, J.Bool(J.Arr(gw, "seats")[0]!.AsObject(), "connected"), "welcome.seats[0].connected=false");

            // 호스트가 늦게 접속 — welcome.seats[]에 게스트가 이미 connected로 실린다
            var (hostId, hostSink) = await w.ReconnectAsync(roomId, "3.17.20", hostToken, "host");
            var hw = hostSink.Last("welcome");
            Assert.Equal(0L, J.Lng(hw, "seat"), "호스트 seat 0");
            Assert.Equal(false, J.Bool(hw, "reconnected"), "첫 호스트 연결은 reconnected=false");
            Assert.Equal(true, J.Bool(J.Arr(hw, "seats")[1]!.AsObject(), "connected"), "welcome.seats[1].connected=true (게스트 선입장)");
            Assert.Equal("777", hw.Payload!["seed"]!.ToJsonString(), "REST seed 반환");
            Assert.Equal(0, J.Arr(hw, "log").Count, "초기 로그 비어 있음");
            Assert.Equal(0L, J.Lng(hw, "logCount"), "logCount 0");
            var gnotice = guest.Sink.Last("seat");
            Assert.Equal("joined", J.Str(gnotice, "reason"), "게스트가 받은 호스트 입장 통지");
            Assert.Equal(0L, J.Lng(gnotice, "changedSeat"), "changedSeat 0");
            Assert.Equal(true, J.Bool(gnotice, "connected"), "connected true");

            // 이제 정상 중계
            await w.SendAsync(guest.ConnId, "action", ActionJson("a1", 1));
            Assert.Equal(1, hostSink.Of("action").Count, "action → 호스트");
            await w.SendAsync(hostId, "prompt", "{\"kind\":\"choice\",\"owner\":1}");
            Assert.Equal(1, guest.Sink.Of("prompt").Count, "prompt → 게스트");
        }

        // ------------------------------------------------------------------ T17

        private static async Task T17_RestHostFirstConnectGrace()
        {
            var w = new TestWorld();
            var created = w.Server.CreateRoomFromRest("3.17.20", null, null);
            var roomId = J.Str(created.Payload!, "roomId");
            var guest = await w.JoinGuestAsync(roomId);

            w.Clock.AdvanceSeconds(w.Config.HostFirstConnectGraceSeconds - 1);
            await w.Server.TickAsync();
            Assert.Equal(1, w.Server.RoomCount, "179초: 유지");

            w.Clock.AdvanceSeconds(2);
            await w.Server.TickAsync();
            Assert.Equal(0, w.Server.RoomCount, "181초: 방 만료");
            var gerr = guest.Sink.Last("error");
            Assert.Equal("ROOM_EXPIRED", J.Code(gerr), "게스트 ROOM_EXPIRED");
            Assert.Equal("HOST_FIRST_CONNECT_TIMEOUT", J.Str(gerr, "reason"), "reason");
            Assert.Equal(RelayCloseCodes.RoomExpired, guest.Sink.FirstClose.Code, "close 4010");
        }

        // ------------------------------------------------------------------ T18

        private static async Task T18_Replaced()
        {
            var (w, host, guest) = await SetupRoom();

            // 호스트 새 소켓으로 같은 토큰 재접속 → 옛 호스트 소켓 REPLACED(4004)
            var (host2Id, host2Sink) = await w.ReconnectAsync(host.RoomId, "3.17.20", host.SeatToken, "host2");
            var oldErr = host.Sink.Last("error");
            Assert.Equal("REPLACED", J.Code(oldErr), "옛 호스트 소켓 REPLACED");
            Assert.Equal(true, J.Fatal(oldErr), "fatal");
            Assert.Equal(RelayCloseCodes.Replaced, host.Sink.FirstClose.Code, "close 4004");
            var hw = host2Sink.Last("welcome");
            Assert.Equal(true, J.Bool(hw, "reconnected"), "새 호스트 welcome reconnected");
            Assert.Equal("reconnected", J.Str(guest.Sink.Last("seat"), "reason"), "게스트에 reconnected 통지");

            // 옛 호스트 소켓의 늦은 프레임은 차단되고 게스트에 전달되지 않는다
            int guestSnaps = guest.Sink.Of("snapshot").Count;
            await w.SendAsync(host.ConnId, "snapshot", "{\"stateVersion\":50}");
            Assert.Equal(guestSnaps, guest.Sink.Of("snapshot").Count, "옛 소켓 snapshot 전달 차단");
            var staleErr = host.Sink.Last("error");
            Assert.Equal("UNAUTHORIZED_SENDER", J.Code(staleErr), "옛 소켓 늦은 프레임 UNAUTHORIZED_SENDER");
            Assert.Equal(2, host.Sink.Of("error").Count, "REPLACED + UNAUTHORIZED_SENDER");
            Assert.Equal(RelayCloseCodes.Replaced, host.Sink.FirstClose.Code, "close 4004");

            // 새 호스트 소켓은 정상
            await w.SendAsync(host2Id, "snapshot", "{\"stateVersion\":51}");
            Assert.Equal(guestSnaps + 1, guest.Sink.Of("snapshot").Count, "새 호스트 snapshot 정상");

            // 게스트도 대체 테스트
            var (guest2Id, guest2Sink) = await w.ReconnectAsync(host.RoomId, "3.17.20", guest.SeatToken, "guest2");
            var gOldErr = guest.Sink.Last("error");
            Assert.Equal("REPLACED", J.Code(gOldErr), "옛 게스트 소켓 REPLACED");
            Assert.Equal(RelayCloseCodes.Replaced, guest.Sink.FirstClose.Code, "close 4004");
            var gw = guest2Sink.Last("welcome");
            Assert.Equal(true, J.Bool(gw, "reconnected"), "새 게스트 reconnected");
            Assert.Equal(1L, J.Lng(gw, "seat"), "게스트 seat 1 유지");
            Assert.True(!gw.Payload!.AsObject().ContainsKey("log"), "게스트 welcome에 log 없음");
            Assert.Equal("reconnected", J.Str(host2Sink.Last("seat"), "reason"), "호스트에 reconnected 통지");

            await w.SendAsync(guest2Id, "action", ActionJson("a9", 9));
            Assert.Equal("a9", J.Str(host2Sink.Last("action").Payload!.AsObject(), "actionId"), "새 게스트 action 정상");
            Assert.Equal(1, w.Server.GetRoomInfo(host.RoomId)!.LogCount, "로그 1건(중복 없음)");
        }

        // ------------------------------------------------------------------ T19

        private static async Task T19_ReplacedUnregisterIgnored()
        {
            var (w, host, guest) = await SetupRoom();
            var (guest2Id, guest2Sink) = await w.ReconnectAsync(host.RoomId, "3.17.20", guest.SeatToken, "guest2");
            Assert.Equal(1, host.Sink.Of("seat").Count(n => J.Str(n, "reason") == "reconnected"), "reconnected 통지 1회");
            int noticesBefore = host.Sink.Of("seat").Count;

            // 대체된 옛 게스트 소켓의 Unregister → 호스트에 guestOffline이 또 가지 않는다
            await w.Server.UnregisterConnectionAsync(guest.ConnId);
            Assert.Equal(noticesBefore, host.Sink.Of("seat").Count, "옛 소켓 Unregister로 통지 없음");
            var info = w.Server.GetRoomInfo(host.RoomId)!;
            Assert.Equal(true, info.GuestConnected, "새 게스트 좌석은 여전히 연결");
            Assert.Equal(true, info.GuestOccupied, "좌석 유지");
            await w.SendAsync(guest2Id, "action", ActionJson("a1", 1));
            Assert.Equal(1, host.Sink.Of("action").Count, "새 게스트 여전히 정상");
        }

        // ------------------------------------------------------------------ T20

        private static async Task T20_GuestOfflineResume()
        {
            var (w, host, guest) = await SetupRoom();
            await w.Server.UnregisterConnectionAsync(guest.ConnId);

            var notice = host.Sink.Last("seat");
            Assert.Equal("guestOffline", J.Str(notice, "reason"), "guestOffline 통지");
            Assert.Equal(false, J.Bool(notice, "connected"), "connected false");
            Assert.Equal(1L, J.Lng(notice, "changedSeat"), "changedSeat 1");

            // 자리는 예약 유지 — 새 사람은 ROOM_FULL
            var (nId, nSink) = w.Connect("newbie");
            await w.SendAsync(nId, "join", new JsonObject { ["roomId"] = host.RoomId, ["version"] = "3.17.20" }.ToJsonString());
            Assert.Equal("ROOM_FULL", J.Code(nSink.Last("error")), "빈 자리지만 토큰 없이는 불가");

            w.Clock.AdvanceSeconds(30);
            var (g2Id, g2Sink) = await w.ReconnectAsync(host.RoomId, "3.17.20", guest.SeatToken, "guest2");
            var gw = g2Sink.Last("welcome");
            Assert.Equal(true, J.Bool(gw, "reconnected"), "게스트 reconnected true");
            Assert.Equal(1L, J.Lng(gw, "seat"), "seat 1");
            Assert.Equal(guest.SeatToken, J.Str(gw, "seatToken"), "토큰 동일 유지");
            Assert.True(!gw.Payload!.AsObject().ContainsKey("log"), "게스트에 log 없음");
            Assert.True(!gw.Payload!.AsObject().ContainsKey("seed"), "게스트에 seed 없음");
            Assert.Equal(true, J.Bool(J.Arr(gw, "seats")[0]!.AsObject(), "connected"), "seats[0].connected true");
            Assert.Equal("reconnected", J.Str(host.Sink.Last("seat"), "reason"), "호스트에 reconnected");

            // 재접속한 게스트 resync → 호스트
            await w.SendAsync(g2Id, "resync", "{\"reason\":\"reconnect\"}");
            Assert.Equal("reconnect", J.Str(host.Sink.Last("resync"), "reason"), "resync 전달");
        }

        // ------------------------------------------------------------------ T21

        private static async Task T21_PingPong()
        {
            var (w, host, guest) = await SetupRoom();
            int logsBefore = w.Server.GetLogSnapshot(host.RoomId).Count;
            var before = host.Sink.All().Count;
            await w.SendAsync(host.ConnId, "ping", "{\"nonce\":\"n-1\"}");
            var pong = host.Sink.Last("pong");
            Assert.Equal("n-1", J.Str(pong, "nonce"), "nonce 되돌림");
            Assert.Equal(w.Clock.Now.ToUnixTimeMilliseconds(), J.Lng(pong, "serverTs"), "serverTs");
            Assert.True(pong.Seq > 0, "pong에도 방 seq 부여");
            Assert.Equal(before + 1, host.Sink.All().Count, "pong 1건");
            Assert.Equal(logsBefore, w.Server.GetLogSnapshot(host.RoomId).Count, "ping/pong은 로그 X");
            Assert.SeqStrictlyIncreasing(host.Sink.All().Select(e => e.Seq), "pong 포함 seq 단조");

            // nonce 없이 ping
            await w.SendAsync(guest.ConnId, "ping", "{}");
            var pong2 = guest.Sink.Last("pong");
            Assert.Equal(null, pong2.Payload!["nonce"], "nonce null 유지");
            Assert.True(pong2.Seq > pong.Seq, "게스트 pong seq도 방 seq에서 증가");
        }

        // ------------------------------------------------------------------ T22

        private static async Task T22_IdleClose()
        {
            var (w, host, guest) = await SetupRoom();
            var t0 = w.Clock.Now;

            // 호스트는 590초에 ping해서 살아 있고, 게스트는 아무것도 안 보냈다
            w.Clock.AdvanceSeconds(590);
            await w.SendAsync(host.ConnId, "ping", "{\"nonce\":\"keep\"}");
            w.Clock.AdvanceSeconds(9); // t0+599
            await w.Server.TickAsync();
            Assert.Equal(false, guest.Sink.Closed, "599초: 게스트 아직 안 닫힘");
            Assert.Equal(false, host.Sink.Closed, "호스트 ping으로 살아 있음");

            w.Clock.AdvanceSeconds(1); // t0+600
            await w.Server.TickAsync();
            var gerr = guest.Sink.Last("error");
            Assert.Equal("IDLE_TIMEOUT", J.Code(gerr), "게스트 유휴 close 오류");
            Assert.Equal(true, J.Fatal(gerr), "fatal");
            Assert.Equal(RelayCloseCodes.IdleTimeout, guest.Sink.FirstClose.Code, "close 4009");
            Assert.True(guest.Sink.Closed, "유휴 close 호출됨");
            var notice = host.Sink.Last("seat");
            Assert.Equal("guestIdleTimeout", J.Str(notice, "reason"), "호스트에 guestIdleTimeout");
            Assert.Equal(false, J.Bool(notice, "connected"), "connected false");
            Assert.Equal(1, w.Server.RoomCount, "게스트 유휴 close로 방은 유지");

            // 게스트는 같은 토큰으로 복귀 가능
            var (g2Id, g2Sink) = await w.ReconnectAsync(host.RoomId, "3.17.20", guest.SeatToken, "guest2");
            Assert.Equal(true, J.Bool(g2Sink.Last("welcome"), "reconnected"), "유휴 close 뒤 재접속");

            // 이제 호스트가 ping을 멈춘다. 게스트는 20초마다 ping한다.
            var hostLast = w.Clock.Now;
            for (int i = 0; i < 30; i++)
            {
                w.Clock.AdvanceSeconds(20);
                await w.SendAsync(g2Id, "ping", "{\"nonce\":\"g\"}");
            }
            // now = hostLast + 600
            await w.Server.TickAsync();
            var herr = host.Sink.Last("error");
            Assert.Equal("IDLE_TIMEOUT", J.Code(herr), "호스트 유휴 close");
            Assert.Equal(RelayCloseCodes.IdleTimeout, host.Sink.FirstClose.Code, "close 4009");
            Assert.Equal("hostIdleTimeout", J.Str(g2Sink.Last("seat"), "reason"), "게스트에 hostIdleTimeout");
            Assert.Equal(1, w.Server.RoomCount, "호스트 유휴 close 직후에도 방은 그레이스 중");
            var info = w.Server.GetRoomInfo(host.RoomId)!;
            Assert.Equal(false, info.HostConnected, "호스트 오프라인");
            Assert.NotNull(info.HostOfflineSince, "HostOfflineSince 기록");
            Assert.Equal(hostLast.AddSeconds(600), info.HostOfflineSince!.Value, "유휴 close 시각 = HostOfflineSince");

            // 그레이스 안에 호스트 복귀 → 방 유지
            w.Clock.AdvanceSeconds(w.Config.HostGraceSeconds - 1);
            var (h2Id, h2Sink) = await w.ReconnectAsync(host.RoomId, "3.17.20", host.SeatToken, "host2");
            Assert.Equal(true, J.Bool(h2Sink.Last("welcome"), "reconnected"), "그레이스 안 호스트 복귀");
            w.Clock.AdvanceSeconds(5);
            await w.Server.TickAsync();
            Assert.Equal(1, w.Server.RoomCount, "복귀 뒤 방 유지");
        }

        // ------------------------------------------------------------------ T23

        private static async Task T23_AuthTimeout()
        {
            var w = new TestWorld();
            var (id, sink) = w.Connect("idle");
            await w.SendAsync(id, "ping", "{\"nonce\":1}");
            var e0 = sink.Last("error");
            Assert.Equal("NOT_AUTHENTICATED", J.Code(e0), "인증 전 ping → NOT_AUTHENTICATED");
            Assert.Equal(false, J.Fatal(e0), "비fatal");
            await w.SendAsync(id, "action", "{}");
            Assert.Equal("NOT_AUTHENTICATED", J.Code(sink.Last("error")), "인증 전 action → NOT_AUTHENTICATED");
            Assert.Equal(false, sink.Closed, "아직 안 닫힘");

            w.Clock.AdvanceSeconds(w.Config.AuthTimeoutSeconds - 1);
            await w.Server.TickAsync();
            Assert.Equal(false, sink.Closed, "9초: 유지");

            w.Clock.AdvanceSeconds(1);
            await w.Server.TickAsync();
            var e1 = sink.Last("error");
            Assert.Equal("AUTH_TIMEOUT", J.Code(e1), "10초 초과");
            Assert.Equal(true, J.Fatal(e1), "fatal");
            Assert.Equal(RelayCloseCodes.AuthTimeout, sink.FirstClose.Code, "close 4008");
            Assert.Equal(0, w.Server.ConnectionCount, "연결 제거");

            // 인증 전 깨진 JSON → BAD_MESSAGE fatal
            var (id2, sink2) = w.Connect("badjson");
            await w.SendRawAsync(id2, "not json at all");
            Assert.Equal("BAD_MESSAGE", J.Code(sink2.Last("error")), "인증 전 깨진 JSON");
            Assert.Equal(true, J.Fatal(sink2.Last("error")), "fatal");
            Assert.Equal(RelayCloseCodes.BadMessage, sink2.FirstClose.Code, "close 4007");
            Assert.Equal(0, w.Server.ConnectionCount, "연결 제거");
        }

        // ------------------------------------------------------------------ T24

        private static async Task T24_TtlExpiry()
        {
            var (w, host, guest) = await SetupRoom();
            await w.SendAsync(guest.ConnId, "action", ActionJson("a1", 1));

            // TTL 직전까지 두 소켓을 살려 둔다 (ping은 마지막 활동 시각을 갱신)
            w.Clock.AdvanceSeconds(w.Config.RoomTtlSeconds - 1);
            await w.SendAsync(host.ConnId, "ping", "{\"nonce\":\"keep\"}");
            await w.SendAsync(guest.ConnId, "ping", "{\"nonce\":\"keep\"}");
            await w.Server.TickAsync();
            Assert.Equal(1, w.Server.RoomCount, "TTL 직전 유지");
            Assert.Equal(false, host.Sink.Closed, "호스트 소켓 TTL 직전까지 유지");
            Assert.Equal(false, guest.Sink.Closed, "게스트 소켓 TTL 직전까지 유지");

            w.Clock.AdvanceSeconds(1);
            await w.Server.TickAsync();
            Assert.Equal(0, w.Server.RoomCount, "TTL 만료 제거");
            foreach (var s in new[] { host.Sink, guest.Sink })
            {
                var err = s.Last("error");
                Assert.Equal("ROOM_EXPIRED", J.Code(err), "TTL ROOM_EXPIRED");
                Assert.Equal(true, J.Fatal(err), "fatal");
                Assert.Equal("TTL_EXPIRED", J.Str(err, "reason"), "reason TTL_EXPIRED");
                Assert.Equal(RelayCloseCodes.RoomExpired, s.FirstClose.Code, "close 4010");
            }
            Assert.Equal(0, w.Server.GetLogSnapshot(host.RoomId).Count, "로그 삭제");
            Assert.Equal(0, w.Server.ConnectionCount, "연결 정리");
            Assert.Equal("TTL_EXPIRED", w.Server.GetTombstone(host.RoomId)!.Reason, "tombstone TTL_EXPIRED");
        }

        // ------------------------------------------------------------------ T25

        private static async Task T25_DeleteRoom()
        {
            var (w, host, guest) = await SetupRoom();
            Assert.Equal(DeleteRoomStatus.Forbidden, await w.Server.DeleteRoomAsync(host.RoomId, guest.SeatToken), "게스트 토큰 거부");
            Assert.Equal(DeleteRoomStatus.Forbidden, await w.Server.DeleteRoomAsync(host.RoomId, null), "토큰 없음 거부");
            Assert.Equal(DeleteRoomStatus.Forbidden, await w.Server.DeleteRoomAsync(host.RoomId, "wrong"), "틀린 토큰 거부");
            Assert.Equal(1, w.Server.RoomCount, "방 유지");

            Assert.Equal(DeleteRoomStatus.Deleted, await w.Server.DeleteRoomAsync(host.RoomId.ToLowerInvariant(), host.SeatToken), "호스트 토큰 삭제 성공(코드 정규화)");
            Assert.Equal(0, w.Server.RoomCount, "방 제거");
            Assert.Equal(null, w.Server.GetRoomInfo(host.RoomId), "RoomInfo null");
            foreach (var s in new[] { host.Sink, guest.Sink })
            {
                var err = s.Last("error");
                Assert.Equal("ROOM_EXPIRED", J.Code(err), "삭제 통지");
                Assert.Equal("ROOM_DELETED", J.Str(err, "reason"), "reason ROOM_DELETED");
                Assert.Equal(RelayCloseCodes.RoomExpired, s.FirstClose.Code, "close 4010");
            }
            Assert.Equal(DeleteRoomStatus.NotFound, await w.Server.DeleteRoomAsync(host.RoomId, host.SeatToken), "두 번째 삭제 NotFound");
        }

        // ------------------------------------------------------------------ T26

        private static async Task T26_MultiRoomIsolation()
        {
            var w = new TestWorld();
            var hostA = await w.CreateHostAsync(name: "hostA");
            var guestA = await w.JoinGuestAsync(hostA.RoomId, name: "guestA");
            var hostB = await w.CreateHostAsync(name: "hostB");
            var guestB = await w.JoinGuestAsync(hostB.RoomId, name: "guestB");
            Assert.True(hostA.RoomId != hostB.RoomId, "방 코드 서로 다름");
            Assert.Equal(2, w.Server.RoomCount, "방 2개");

            await w.SendAsync(guestA.ConnId, "action", ActionJson("onlyA", 1));
            Assert.Equal(1, hostA.Sink.Of("action").Count, "hostA 수신");
            Assert.Equal(0, hostB.Sink.Of("action").Count, "hostB 미수신");
            Assert.Equal(0, guestB.Sink.Of("action").Count, "guestB 미수신");

            // 방별 seq 독립: A의 첫 created=1, B의 첫 created=1
            Assert.Equal(1L, hostA.Sink.Last("created").Seq, "A created seq 1");
            Assert.Equal(1L, hostB.Sink.Last("created").Seq, "B created seq 1");
            // A: created(1) welcome(2) seat(3) action(4) → seq 4, B: created(1) welcome(2) seat(3) → seq 3
            Assert.Equal(4L, hostA.Sink.Last("action").Seq, "A action seq 4");
            Assert.Equal(4L, w.Server.GetRoomInfo(hostA.RoomId)!.Seq, "A room seq 4");
            Assert.Equal(3L, w.Server.GetRoomInfo(hostB.RoomId)!.Seq, "B room seq 3 (A와 독립)");
        }

        // ------------------------------------------------------------------ T27

        private static async Task T27_EnvelopeContract()
        {
            var w = new TestWorld();
            var host = await w.CreateHostAsync();
            var created = host.Sink.Last("created");
            var keys = J.Keys(created);
            Assert.SeqEqual(new[] { "type", "roomId", "seq", "ts", "payload" }, keys, "봉투 키 5개·순서");
            var json = created.ToJson();
            var parsed = JsonNode.Parse(json)!.AsObject();
            Assert.Equal("created", parsed["type"]!.GetValue<string>(), "json.type");
            Assert.Equal(host.RoomId, parsed["roomId"]!.GetValue<string>(), "json.roomId");
            Assert.Equal(1L, J.Lng(parsed, "seq"), "json.seq");
            Assert.Equal(w.Clock.Now.ToUnixTimeMilliseconds(), J.Lng(parsed, "ts"), "json.ts");
            Assert.True(parsed["payload"] is JsonObject, "json.payload 객체");

            // 인증 전 오류: roomId=요청 코드, seq=0, 키 5개
            var (id, sink) = w.Connect("probe");
            await w.SendAsync(id, "join", new JsonObject { ["roomId"] = "QQQQ", ["version"] = "3.17.20" }.ToJsonString());
            var err = sink.Last("error");
            Assert.SeqEqual(new[] { "type", "roomId", "seq", "ts", "payload" }, J.Keys(err), "오류 봉투 키 5개");
            Assert.Equal("QQQQ", err.RoomId, "오류 roomId");
            Assert.Equal(0L, err.Seq, "오류 seq=0");
            var ep = err.Payload!.AsObject();
            Assert.True(ep.ContainsKey("code") && ep.ContainsKey("message") && ep.ContainsKey("fatal"), "오류 payload code/message/fatal");

            // 한국어 payload가 이스케이프 없이 통과한다
            var guest = await w.JoinGuestAsync(host.RoomId);
            await w.SendAsync(host.ConnId, "snapshot", "{\"title\":\"쉬는 시간\"}");
            var raw = guest.Sink.Last("snapshot").ToJson();
            Assert.Contains("쉬는 시간", raw, "한국어 비이스케이프");
        }

        // ------------------------------------------------------------------ T28

        private static async Task T28_SeedCapture()
        {
            var (w, host, guest) = await SetupRoom();
            Assert.Equal(null, w.Server.GetRoomInfo(host.RoomId)!.SeedJson, "초기 seed null");

            await w.SendAsync(host.ConnId, "snapshot", "{\"stateVersion\":1,\"seed\":987654}");
            Assert.Equal("987654", w.Server.GetRoomInfo(host.RoomId)!.SeedJson, "snapshot.seed 캡처");

            await w.SendAsync(host.ConnId, "snapshot", "{\"stateVersion\":2}");
            Assert.Equal("987654", w.Server.GetRoomInfo(host.RoomId)!.SeedJson, "seed 없는 snapshot은 기존 seed 유지");

            await w.SendAsync(host.ConnId, "restart", "{\"decision\":\"request\",\"seed\":\"S-77\"}");
            Assert.Equal("\"S-77\"", w.Server.GetRoomInfo(host.RoomId)!.SeedJson, "restart.seed 갱신");

            // 게스트가 보낸 snapshot의 seed는 무시(방향 거부)
            await w.SendAsync(guest.ConnId, "snapshot", "{\"seed\":\"EVIL\"}");
            Assert.Equal("\"S-77\"", w.Server.GetRoomInfo(host.RoomId)!.SeedJson, "게스트 seed 무시");

            await w.Server.UnregisterConnectionAsync(host.ConnId);
            var (_, newHost) = await w.ReconnectAsync(host.RoomId, "3.17.20", host.SeatToken, "host2");
            Assert.Equal("S-77", J.Str(newHost.Last("welcome"), "seed"), "재접속 welcome.seed = 최신 seed");
        }

        // ------------------------------------------------------------------ T29

        private static async Task T29_RestValidation()
        {
            var w = new TestWorld();
            var bad = w.Server.CreateRoomFromRest(null, null, null);
            Assert.Equal(false, bad.Ok, "version 없음 실패");
            Assert.Equal("BAD_MESSAGE", bad.ErrorCode, "BAD_MESSAGE");
            var bad2 = w.Server.CreateRoomFromRest("", null, null);
            Assert.Equal(false, bad2.Ok, "빈 version 실패");
            Assert.Equal(0, w.Server.RoomCount, "방 생기지 않음");

            var ok = w.Server.CreateRoomFromRest("3.17.20", 1, null);
            Assert.True(ok.Ok, "정상 생성");
            var roomId = J.Str(ok.Payload!, "roomId");
            var token = J.Str(ok.Payload!, "seatToken");
            // 다른 버전으로는 호스트 join도 차단
            var (_, sink) = await w.ReconnectAsync(roomId, "3.17.19", token, "hostbad");
            Assert.Equal("VERSION_MISMATCH", J.Code(sink.Last("error")), "REST 방도 버전 차단");
            var (_, sink2) = await w.ReconnectAsync(roomId, "3.17.20", token, "hostok");
            var hw = sink2.Last("welcome");
            Assert.Equal(0L, J.Lng(hw, "seat"), "호스트 join 성공");
            Assert.Equal(false, J.Bool(hw, "reconnected"), "첫 연결 reconnected=false");
        }

        // ------------------------------------------------------------------ T30

        private static async Task T30_TombstoneLifetime()
        {
            var w = new TestWorld();
            var host = await w.CreateHostAsync();
            w.Server.DeleteRoomAsync(host.RoomId, host.SeatToken).GetAwaiter().GetResult();
            Assert.NotNull(w.Server.GetTombstone(host.RoomId), "삭제 직후 tombstone 있음");

            w.Clock.AdvanceSeconds(w.Config.TombstoneSeconds - 1);
            await w.Server.TickAsync();
            Assert.NotNull(w.Server.GetTombstone(host.RoomId), "수명 직전 유지");

            w.Clock.AdvanceSeconds(2);
            await w.Server.TickAsync();
            Assert.Equal(null, w.Server.GetTombstone(host.RoomId), "수명 지나 정리");
            var (id, sink) = w.Connect("probe");
            await w.SendAsync(id, "join", new JsonObject { ["roomId"] = host.RoomId, ["version"] = "3.17.20" }.ToJsonString());
            Assert.Equal("ROOM_NOT_FOUND", J.Code(sink.Last("error")), "tombstone 정리 뒤 ROOM_NOT_FOUND");
        }

        // ------------------------------------------------------------------ T31

        private static async Task T31_EmptyLogReconnect()
        {
            var (w, host, guest) = await SetupRoom();
            await w.Server.UnregisterConnectionAsync(host.ConnId);
            var (_, newHost) = await w.ReconnectAsync(host.RoomId, "3.17.20", host.SeatToken, "host2");
            var welcome = newHost.Last("welcome");
            Assert.Equal(true, J.Bool(welcome, "reconnected"), "reconnected");
            Assert.Equal(0, J.Arr(welcome, "log").Count, "빈 로그 []");
            Assert.Equal(0L, J.Lng(welcome, "logCount"), "logCount 0");
            Assert.Equal(0L, J.Lng(welcome, "logLastSeq"), "logLastSeq 0");
            Assert.Equal(true, J.Bool(welcome, "logComplete"), "logComplete true");
            Assert.Equal(null, welcome.Payload!["seed"], "seed null");
            Assert.True(J.Arr(welcome, "log") != null, "log는 빈 배열로 존재");
        }
    }
}
