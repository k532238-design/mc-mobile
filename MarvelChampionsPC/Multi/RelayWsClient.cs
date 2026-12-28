using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace MarvelChampionsPC.Multi
{
    /// <summary>
    /// PC 멀티 게스트용 릴레이 WebSocket 클라이언트.
    ///  · System.Net.WebSockets.ClientWebSocket 만 쓴다(외부 패키지 0 · 순수 C#)
    ///  · 첫 프레임은 create 또는 join (WS create 표준 · POST /room 은 보조 API)
    ///  · ping 은 timers.pingIntervalSeconds(기본 20초) 주기 · pong 2주기(≥45초) 무응답이면 소켓을 끊어 재접속
    ///  · 방 안에서 끊기면 지수 백오프(400ms × 2^n · 상한 15초)로 같은 seatToken join 재접속
    ///  · 재접속 중 게임 메시지(action·help·restart·breakTimer·resync)는 outbox 에 쌓았다가 welcome 뒤 보낸다
    ///  · fatal error(REPLACED 4004 · ROOM_EXPIRED 등)는 재접속하지 않고 Closed(code) 로 알린다
    ///
    /// 이벤트(Frame · Closed · ReconnectScheduled · OutboxSent)는 백그라운드 스레드에서 올라온다.
    /// WPF UI 는 Dispatcher.BeginInvoke 로 마샬링하고, 상태 기계(MultiLobbyState)는 자체 잠금으로 받는다.
    /// </summary>
    public sealed class RelayWsClient : IMultiRelay, IDisposable
    {
        private sealed class Conn
        {
            public int Id;
            public ClientWebSocket Ws;
            public CancellationTokenSource Cts;
            public CancellationTokenSource PingCts;
            public readonly Queue<string> Queue = new Queue<string>();
            public readonly SemaphoreSlim Signal = new SemaphoreSlim(0);
            public Task WriterTask;
            public bool Ended;
            public bool PingStarted;
        }

        private sealed class OutboxItem
        {
            public string Type = "";
            public JsonObject Payload;
        }

        private readonly object _sync = new object();
        private Conn _conn;
        private int _connSeq;
        private string _relayUrl = "";
        private string _kind = "";
        private string _roomId = "";
        private string _version = MultiRules.AppVersionDefault;
        private string _seatToken = "";
        private bool _authed;
        private bool _reconnecting;
        private bool _fatal;
        private bool _intentional;
        private bool _sawFatalError;
        private int _attempt;
        private long _lastPongAtMs;
        private int _pingIntervalSec = MultiRules.PingIntervalSec;
        private int _nonce;
        private long _sessionGen;
        private int _closeCode;
        private readonly Queue<OutboxItem> _outbox = new Queue<OutboxItem>();

        // ── 설정
        public int Protocol { get; set; } = MultiRules.Protocol;
        public int ReconnectBaseMs { get; set; } = MultiRules.ReconnectBaseMs;
        public int ReconnectMaxMs { get; set; } = MultiRules.ReconnectMaxMs;
        public string DefaultVersion { get; set; } = MultiRules.AppVersionDefault;

        public string RelayUrl
        {
            get { lock (_sync) { return _relayUrl; } }
            set { lock (_sync) { _relayUrl = MultiRules.NormalizeRelayUrl(value); } }
        }

        /// <summary>정규화하지 않은 원문 주소(로비 입력칸 표시용).</summary>
        public string RelayUrlRaw { get; set; } = "";

        // ── 상태 읽기
        public bool IsConnected { get { lock (_sync) { return _authed && _conn != null && _conn.Ws != null && _conn.Ws.State == WebSocketState.Open; } } }
        public bool IsAuthenticated { get { lock (_sync) { return _authed; } } }
        public bool IsReconnecting { get { lock (_sync) { return _reconnecting; } } }
        public bool IsFatal { get { lock (_sync) { return _fatal; } } }
        public int LastCloseCode { get { lock (_sync) { return _closeCode; } } }
        public long LastPongAtMs { get { lock (_sync) { return _lastPongAtMs; } } }
        public int PingIntervalSeconds { get { lock (_sync) { return _pingIntervalSec; } } }
        public int OutboxCount { get { lock (_sync) { return _outbox.Count; } } }
        public int Attempt { get { lock (_sync) { return _attempt; } } }
        public bool PingTimerActive
        {
            get { lock (_sync) { return _conn != null && _conn.PingStarted && _conn.PingCts != null && !_conn.PingCts.IsCancellationRequested; } }
        }

        // ── 이벤트 (백그라운드 스레드)
        public event Action<RelayFrame> Frame;
        public event Action<int> Closed;
        public event Action ReconnectScheduled;
        public event Action<string, JsonObject> OutboxSent;

        // ══════════════════════════════════════════════════════════════════════
        //  IMultiRelay
        // ══════════════════════════════════════════════════════════════════════

        /// <summary>새 연결을 연다 — 첫 프레임은 create 또는 join. 기존 연결·outbox 는 정리한다.</summary>
        public void OpenConn(string kind, string roomId, string version, string seatToken)
        {
            Conn old;
            bool noUrl;
            lock (_sync)
            {
                old = _conn; _conn = null;
                _intentional = true;
                _sessionGen++;
                _connSeq++;
                _kind = kind ?? "";
                _roomId = roomId ?? "";
                _version = string.IsNullOrEmpty(version) ? DefaultVersion : version;
                _seatToken = seatToken ?? "";
                _authed = false; _reconnecting = false; _fatal = false; _sawFatalError = false;
                _attempt = 0; _closeCode = 0; _lastPongAtMs = 0;
                _outbox.Clear();
                noUrl = string.IsNullOrEmpty(_relayUrl);
            }
            if (old != null) CloseConnQuietly(old);
            if (noUrl)
            {
                // 릴레이 주소가 없으면 접속 실패로 본다 (비동기 통지 — 상태 기계가 lobby.*.error 로 간다)
                Task.Run(() => { Action<int> h = Closed; if (h != null) { try { h(0); } catch { } } });
                return;
            }
            lock (_sync)
            {
                _intentional = false;
                StartConnLocked();
            }
        }

        /// <summary>좌석 토큰을 기억한다 — 재접속은 같은 roomId·version·seatToken 으로 join.</summary>
        public void AttachSession(string roomId, string version, string seatToken)
        {
            lock (_sync)
            {
                if (!string.IsNullOrEmpty(roomId)) _roomId = roomId;
                if (!string.IsNullOrEmpty(version)) _version = version;
                if (!string.IsNullOrEmpty(seatToken)) _seatToken = seatToken;
            }
        }

        /// <summary>프레임 전송. 연결돼 있으면 즉시 큐에 넣고 Sent, 재접속 중이면 outbox 에 Queued, 아니면 Failed.</summary>
        public MultiSendResult Send(string type, JsonObject payload)
        {
            lock (_sync)
            {
                if (_authed && _conn != null && _conn.Ws != null && _conn.Ws.State == WebSocketState.Open)
                {
                    EnqueueOnConnLocked(_conn, BuildEnvelope(type, payload));
                    return MultiSendResult.Sent;
                }
                if (_reconnecting && IsQueueable(type))
                {
                    _outbox.Enqueue(new OutboxItem { Type = type, Payload = payload == null ? new JsonObject() : (JsonObject)payload.DeepClone() });
                    return MultiSendResult.Queued;
                }
                return MultiSendResult.Failed;
            }
        }

        private static bool IsQueueable(string type)
        {
            return type == MultiMsg.Action || type == MultiMsg.Help || type == MultiMsg.Restart
                || type == MultiMsg.BreakTimer || type == MultiMsg.Resync;
        }

        /// <summary>재접속 welcome 뒤 outbox 를 순서대로 보낸다. 보낸 action 은 OutboxSent 로 알린다.</summary>
        public void FlushOutbox()
        {
            List<OutboxItem> items;
            lock (_sync)
            {
                if (_outbox.Count == 0 || !_authed) return;
                items = new List<OutboxItem>(_outbox);
                _outbox.Clear();
            }
            for (int i = 0; i < items.Count; i++)
            {
                OutboxItem item = items[i];
                MultiSendResult r = Send(item.Type, item.Payload);
                if (r == MultiSendResult.Sent)
                {
                    Action<string, JsonObject> h = OutboxSent;
                    if (h != null) { try { h(item.Type, item.Payload); } catch { } }
                    continue;
                }
                // 다시 끊겼다 — 남은 것을 outbox 앞으로 되돌린다(Queued 면 Send 가 이미 하나 넣었다)
                lock (_sync)
                {
                    var tail = _outbox.ToList();
                    _outbox.Clear();
                    if (r != MultiSendResult.Queued) _outbox.Enqueue(item);
                    for (int j = i + 1; j < items.Count; j++) _outbox.Enqueue(items[j]);
                    foreach (OutboxItem t in tail) _outbox.Enqueue(t);
                }
                break;
            }
        }

        public void CloseRelay()
        {
            Conn c;
            lock (_sync)
            {
                _intentional = true;
                _authed = false; _reconnecting = false; _attempt = 0; _fatal = false; _sawFatalError = false;
                _outbox.Clear();
                _sessionGen++;
                _connSeq++;
                c = _conn;
                _conn = null;
            }
            if (c != null) CloseConnQuietly(c);
        }

        public void DeleteRoom(string code, string seatToken)
        {
            string url = RelayUrl;
            if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(code)) return;
            _ = Task.Run(async () => { try { await DeleteRoomAsync(url, code, seatToken).ConfigureAwait(false); } catch { } });
        }

        public bool Ping()
        {
            lock (_sync)
            {
                return PingInternalLocked(_conn != null ? _conn.Id : -1);
            }
        }

        // ══════════════════════════════════════════════════════════════════════
        //  연결 관리
        // ══════════════════════════════════════════════════════════════════════

        private void StartConnLocked()
        {
            _intentional = false;
            _fatal = false; _sawFatalError = false; _authed = false; _closeCode = 0;
            _connSeq++;
            var c = new Conn { Id = _connSeq, Ws = new ClientWebSocket(), Cts = new CancellationTokenSource() };
            _conn = c;
            int connId = c.Id;
            _ = Task.Run(() => RunConnAsync(c, connId));
        }

        private string BuildFirstFrameLocked()
        {
            if (_kind == MultiMsg.Create)
            {
                var p = new JsonObject { ["version"] = _version, ["protocol"] = Protocol };
                if (!string.IsNullOrEmpty(_seatToken)) p["seatToken"] = _seatToken;
                return new JsonObject { ["type"] = MultiMsg.Create, ["payload"] = p }.ToJsonString();
            }
            var jp = new JsonObject { ["roomId"] = _roomId, ["version"] = _version, ["protocol"] = Protocol };
            if (!string.IsNullOrEmpty(_seatToken)) jp["seatToken"] = _seatToken;
            return new JsonObject { ["type"] = MultiMsg.Join, ["payload"] = jp }.ToJsonString();
        }

        private static string BuildEnvelope(string type, JsonObject payload)
        {
            return new JsonObject
            {
                ["type"] = type,
                ["payload"] = payload == null ? new JsonObject() : payload.DeepClone(),
            }.ToJsonString();
        }

        private void EnqueueOnConnLocked(Conn c, string text)
        {
            c.Queue.Enqueue(text);
            try { c.Signal.Release(); } catch { }
        }

        private async Task RunConnAsync(Conn c, int connId)
        {
            string url;
            lock (_sync) { url = _relayUrl; }
            try
            {
                await c.Ws.ConnectAsync(new Uri(url), c.Cts.Token).ConfigureAwait(false);
            }
            catch (Exception)
            {
                EndConn(c, connId, 0);
                return;
            }
            string first;
            lock (_sync)
            {
                if (connId != _connSeq || !ReferenceEquals(_conn, c)) return;
                first = BuildFirstFrameLocked();
            }
            bool sent = await SendTextAsync(c.Ws, first, c.Cts.Token).ConfigureAwait(false);
            if (!sent) { EndConn(c, connId, 0); return; }

            // 단일 쓰기 루프(소켓당 SendAsync 하나만 동시에 — 릴레이 어댑터의 단일 쓰기 루프와 같은 규칙)
            c.WriterTask = Task.Run(() => WriterLoopAsync(c, connId));

            int code = 0;
            try
            {
                byte[] buffer = new byte[64 * 1024];
                using (var ms = new MemoryStream())
                {
                    while (c.Ws.State == WebSocketState.Open && !c.Cts.IsCancellationRequested)
                    {
                        WebSocketReceiveResult res;
                        try { res = await c.Ws.ReceiveAsync(new ArraySegment<byte>(buffer), c.Cts.Token).ConfigureAwait(false); }
                        catch (OperationCanceledException) { break; }
                        catch (WebSocketException) { break; }
                        catch (ObjectDisposedException) { break; }

                        if (res.MessageType == WebSocketMessageType.Close) break;
                        if (res.MessageType != WebSocketMessageType.Text) continue;
                        ms.Write(buffer, 0, res.Count);
                        if (!res.EndOfMessage) continue;
                        string text = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
                        ms.SetLength(0);
                        if (ms.Capacity > 1024 * 1024) ms.Capacity = 64 * 1024;
                        RelayFrame frame;
                        if (!RelayFrame.TryParse(text, out frame)) continue;
                        HandleIncoming(c, connId, frame);
                    }
                }
                try { if (c.Ws.CloseStatus.HasValue) code = (int)c.Ws.CloseStatus.Value; } catch { }
            }
            finally
            {
                EndConn(c, connId, code);
            }
        }

        private async Task WriterLoopAsync(Conn c, int connId)
        {
            while (!c.Cts.IsCancellationRequested)
            {
                try { await c.Signal.WaitAsync(c.Cts.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
                catch (ObjectDisposedException) { break; }
                catch (WebSocketException) { break; }
                while (true)
                {
                    string text = null;
                    lock (_sync)
                    {
                        if (connId != _connSeq) return;
                        if (c.Queue.Count > 0) text = c.Queue.Dequeue();
                    }
                    if (text == null) break;
                    bool ok = await SendTextAsync(c.Ws, text, c.Cts.Token).ConfigureAwait(false);
                    if (!ok)
                    {
                        try { c.Ws.Abort(); } catch { }
                        return;
                    }
                }
            }
        }

        private static async Task<bool> SendTextAsync(ClientWebSocket ws, string text, CancellationToken ct)
        {
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void HandleIncoming(Conn c, int connId, RelayFrame frame)
        {
            bool authedNow = false;
            lock (_sync)
            {
                if (connId != _connSeq || !ReferenceEquals(_conn, c)) return;
                if (frame.Type == MultiMsg.Pong)
                {
                    _lastPongAtMs = MultiRules.NowMs();
                }
                else if (frame.Type == MultiMsg.Welcome || frame.Type == MultiMsg.Created)
                {
                    _authed = true; _reconnecting = false; _attempt = 0;
                    _lastPongAtMs = MultiRules.NowMs();
                    JsonObject tm = J.Obj(frame.Payload, "timers");
                    int pi = tm != null ? J.Int(tm, "pingIntervalSeconds", MultiRules.PingIntervalSec) : MultiRules.PingIntervalSec;
                    _pingIntervalSec = pi > 0 ? pi : MultiRules.PingIntervalSec;
                    authedNow = true;
                }
                else if (frame.Type == MultiMsg.Error)
                {
                    bool fatal = !(J.HasBool(frame.Payload, "fatal") && !J.Bool(frame.Payload, "fatal"));
                    if (fatal) { _fatal = true; _sawFatalError = true; }
                }
            }
            if (authedNow) StartPing(c, connId);
            Action<RelayFrame> h = Frame;
            if (h != null) { try { h(frame); } catch { } }
        }

        private void StartPing(Conn c, int connId)
        {
            lock (_sync)
            {
                if (connId != _connSeq || !ReferenceEquals(_conn, c)) return;
                try { if (c.PingCts != null) c.PingCts.Cancel(); } catch { }
                c.PingCts = CancellationTokenSource.CreateLinkedTokenSource(c.Cts.Token);
                c.PingStarted = true;
                CancellationToken ct = c.PingCts.Token;
                _ = Task.Run(() => PingLoopAsync(c, connId, ct));
            }
        }

        private async Task PingLoopAsync(Conn c, int connId, CancellationToken ct)
        {
            int everySec;
            lock (_sync) { everySec = Math.Max(5, _pingIntervalSec); }
            int everyMs = everySec * 1000;
            while (!ct.IsCancellationRequested)
            {
                try { await Task.Delay(everyMs, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
                long last; bool ok;
                lock (_sync)
                {
                    ok = connId == _connSeq && _authed && _conn != null && _conn.Id == connId;
                    last = _lastPongAtMs;
                }
                if (!ok) break;
                long limit = Math.Max(everyMs * 2, 45000);
                if (last > 0 && MultiRules.NowMs() - last > limit)
                {
                    // pong 가 오래 없으면 죽은 소켓으로 보고 닫는다 → 재접속
                    try { c.Ws.Abort(); } catch { }
                    break;
                }
                lock (_sync) { PingInternalLocked(connId); }
            }
        }

        private bool PingInternalLocked(int connId)
        {
            if (connId != _connSeq || _conn == null || !_authed) return false;
            if (_conn.Ws == null || _conn.Ws.State != WebSocketState.Open) return false;
            _nonce++;
            EnqueueOnConnLocked(_conn, BuildEnvelope(MultiMsg.Ping, new JsonObject { ["nonce"] = "p-" + _nonce }));
            return true;
        }

        private void EndConn(Conn c, int connId, int closeCode)
        {
            bool raiseClosed = false, raiseReconnect = false, synthReplaced = false;
            lock (_sync)
            {
                if (c.Ended) return;
                c.Ended = true;
                try { if (c.PingCts != null) c.PingCts.Cancel(); } catch { }
                if (connId != _connSeq || _intentional || !ReferenceEquals(_conn, c))
                {
                    // 의도적으로 닫았거나 이미 새 연결로 교체됐다 — 조용히 정리
                }
                else
                {
                    _conn = null;
                    _closeCode = closeCode;
                    if (_fatal)
                    {
                        _authed = false; _reconnecting = false;
                        if (closeCode == MultiClose.Replaced && !_sawFatalError) synthReplaced = true;
                        raiseClosed = true;
                    }
                    else if (_authed)
                    {
                        if (!_reconnecting) { _reconnecting = true; raiseReconnect = true; }
                        ScheduleReconnectLocked();
                    }
                    else
                    {
                        _authed = false;
                        raiseClosed = true;
                    }
                }
            }
            try { c.Cts.Cancel(); } catch { }
            if (synthReplaced)
            {
                var errFrame = new RelayFrame { Type = MultiMsg.Error, Payload = new JsonObject { ["code"] = MultiErr.Replaced, ["fatal"] = true } };
                Action<RelayFrame> fh = Frame;
                if (fh != null) { try { fh(errFrame); } catch { } }
            }
            if (raiseReconnect)
            {
                Action h = ReconnectScheduled;
                if (h != null) { try { h(); } catch { } }
            }
            if (raiseClosed)
            {
                Action<int> h = Closed;
                if (h != null) { try { h(closeCode); } catch { } }
            }
        }

        private void ScheduleReconnectLocked()
        {
            long gen = _sessionGen;
            int delay = MultiRules.ReconnectDelayMs(_attempt, ReconnectBaseMs, ReconnectMaxMs);
            _ = Task.Run(async () =>
            {
                try { await Task.Delay(delay).ConfigureAwait(false); } catch { return; }
                lock (_sync)
                {
                    if (gen != _sessionGen || !_reconnecting || _intentional) return;
                    if (string.IsNullOrEmpty(_relayUrl)) return;
                    _attempt++;
                    // 같은 좌석 토큰으로 join → welcome(reconnected:true, seats[])
                    _kind = MultiMsg.Join;
                    StartConnLocked();
                }
            });
        }

        private static void CloseConnQuietly(Conn c)
        {
            Task.Run(async () =>
            {
                try { c.Cts.Cancel(); } catch { }
                try
                {
                    if (c.Ws.State == WebSocketState.Open)
                    {
                        using (var t = new CancellationTokenSource(600))
                            await c.Ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", t.Token).ConfigureAwait(false);
                    }
                }
                catch { }
                try { c.Ws.Abort(); } catch { }
                try { c.Ws.Dispose(); } catch { }
                try { c.PingCts?.Dispose(); } catch { }
                try { c.Cts.Dispose(); } catch { }
            });
        }

        /// <summary>검증용 — 의도 플래그 없이 소켓을 끊어 네트워크 끊김을 재현한다(자동 재접속 경로).</summary>
        public bool DropSocketForTest()
        {
            Conn c;
            lock (_sync)
            {
                if (_conn == null || !_authed) return false;
                c = _conn;
            }
            try { c.Ws.Abort(); } catch { return false; }
            return true;
        }

        public void Dispose()
        {
            CloseRelay();
        }

        // ══════════════════════════════════════════════════════════════════════
        //  REST 보조 (POST /room · DELETE /room/{code}) — 표준 흐름은 WS create
        // ══════════════════════════════════════════════════════════════════════

        /// <summary>POST /room — 호스트 소켓을 먼저 열지 않고 방을 만든다(created 와 같은 payload 구조 + createdByRest).</summary>
        public static async Task<JsonObject> PostRoomAsync(string relayUrl, string version, int protocol = MultiRules.Protocol, JsonNode seed = null)
        {
            string baseUrl = MultiRules.ToHttpBase(MultiRules.NormalizeRelayUrl(relayUrl));
            if (baseUrl == "") throw new InvalidOperationException("릴레이 주소가 없습니다.");
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
            {
                var body = new JsonObject { ["version"] = version, ["protocol"] = protocol };
                if (seed != null) body["seed"] = seed.DeepClone();
                using (var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"))
                using (HttpResponseMessage resp = await http.PostAsync(baseUrl + "/room", content).ConfigureAwait(false))
                {
                    string text = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    JsonObject obj = null;
                    try { obj = JsonNode.Parse(text) as JsonObject; } catch { }
                    if (!resp.IsSuccessStatusCode || obj == null)
                        throw new InvalidOperationException("POST /room " + (int)resp.StatusCode + ": " + text);
                    return obj;
                }
            }
        }

        /// <summary>DELETE /room/{code} — 방 즉시 삭제(헤더 X-Seat-Token: 호스트 토큰). 204/403/404 HTTP 상태를 돌려준다.</summary>
        public static async Task<int> DeleteRoomAsync(string relayUrl, string code, string seatToken)
        {
            string baseUrl = MultiRules.ToHttpBase(MultiRules.NormalizeRelayUrl(relayUrl));
            if (baseUrl == "") return 0;
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
            {
                var req = new HttpRequestMessage(HttpMethod.Delete, baseUrl + "/room/" + Uri.EscapeDataString(code ?? ""));
                if (!string.IsNullOrEmpty(seatToken)) req.Headers.TryAddWithoutValidation("X-Seat-Token", seatToken);
                using (HttpResponseMessage resp = await http.SendAsync(req).ConfigureAwait(false))
                    return (int)resp.StatusCode;
            }
        }
    }
}
