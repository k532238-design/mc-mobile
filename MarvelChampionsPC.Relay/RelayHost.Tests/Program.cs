#nullable enable
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace MarvelChampionsPC.Relay.Host.Tests
{
    /// <summary>
    /// RelayHost(ASP.NET Core Kestrel) 실소켓 종단 테스트.
    /// 실행 중인 호스트가 필요하다: RELAY_TEST_HTTP(기본 http://127.0.0.1:5088), RELAY_TEST_WS(기본 ws://127.0.0.1:5088/ws).
    /// </summary>
    public static class Program
    {
        private static int _pass, _fail;

        public static async Task<int> Main(string[] args)
        {
            var http = Environment.GetEnvironmentVariable("RELAY_TEST_HTTP") ?? "http://127.0.0.1:5088";
            var ws = Environment.GetEnvironmentVariable("RELAY_TEST_WS") ?? "ws://127.0.0.1:5088/ws";
            Console.WriteLine($"E2E target: {http} / {ws}");

            using var httpClient = new HttpClient { BaseAddress = new Uri(http) };

            await Run("E01 GET /health → 200 ok", async () =>
            {
                var res = await httpClient.GetAsync("/health");
                if ((int)res.StatusCode != 200) throw new Exception("status " + res.StatusCode);
                var body = JsonNode.Parse(await res.Content.ReadAsStringAsync())!.AsObject();
                if (body["status"]!.GetValue<string>() != "ok") throw new Exception("status != ok");
            });

            var host = await ConnectAsync(ws);
            string roomId = "";
            string hostToken = "";

            await Run("E02 WS create → created(seq=1, seat=0, seats[2])", async () =>
            {
                await host.SendAsync(new JsonObject { ["type"] = "create", ["payload"] = new JsonObject { ["version"] = "3.17.20", ["protocol"] = 1 } });
                var created = await host.RecvAsync();
                Check(created != null, "created 수신");
                Check(created!["type"]!.GetValue<string>() == "created", "type=created");
                Check(created["seq"]!.GetValue<long>() == 1, "seq=1");
                roomId = created["payload"]!["roomId"]!.GetValue<string>();
                hostToken = created["payload"]!["seatToken"]!.GetValue<string>();
                Check(roomId.Length == 4, "방 코드 4자리");
                Check(created["payload"]!["seat"]!.GetValue<int>() == 0, "seat=0");
                Check(created["payload"]!["seats"]!.AsArray().Count == 2, "seats 2");
            });

            var guest = await ConnectAsync(ws);
            await Run("E03 WS guest join → welcome(seat=1, seats[] 양쪽 connected) + host seat 통지", async () =>
            {
                await guest.SendAsync(new JsonObject { ["type"] = "join", ["payload"] = new JsonObject { ["roomId"] = roomId, ["version"] = "3.17.20" } });
                var welcome = await guest.RecvAsync();
                Check(welcome != null && welcome["type"]!.GetValue<string>() == "welcome", "welcome");
                Check(welcome!["payload"]!["seat"]!.GetValue<int>() == 1, "seat=1");
                var seats = welcome["payload"]!["seats"]!.AsArray();
                Check(seats[0]!["connected"]!.GetValue<bool>() && seats[1]!["connected"]!.GetValue<bool>(), "양쪽 connected");
                var notice = await host.RecvAsync();
                Check(notice != null && notice["type"]!.GetValue<string>() == "seat", "host seat 통지");
                Check(notice!["payload"]!["reason"]!.GetValue<string>() == "joined", "reason=joined");
            });

            string guestToken = "";
            await Run("E04 guest action → host action (payload 원형, seq 증가, 로그 보관)", async () =>
            {
                await guest.SendAsync(new JsonObject { ["type"] = "action", ["payload"] = new JsonObject { ["actionId"] = "e1", ["kind"] = "answer", ["uid"] = "c-42" } });
                var act = await host.RecvAsync();
                Check(act != null && act["type"]!.GetValue<string>() == "action", "action");
                Check(act!["payload"]!["actionId"]!.GetValue<string>() == "e1", "actionId");
                Check(act["payload"]!["uid"]!.GetValue<string>() == "c-42", "uid");
                Check(act["seq"]!.GetValue<long>() > 1, "seq 증가");
            });

            await Run("E05 host snapshot(한글) → guest snapshot + seed 캡처", async () =>
            {
                await host.SendAsync(new JsonObject { ["type"] = "snapshot", ["payload"] = new JsonObject { ["stateVersion"] = 1, ["seed"] = "E2E-SEED", ["title"] = "쉬는 시간" } });
                var snap = await guest.RecvAsync();
                Check(snap != null && snap["type"]!.GetValue<string>() == "snapshot", "snapshot");
                Check(snap!["payload"]!["title"]!.GetValue<string>() == "쉬는 시간", "한글 payload");
            });

            await Run("E06 guest ping → pong nonce 되돌림", async () =>
            {
                await guest.SendAsync(new JsonObject { ["type"] = "ping", ["payload"] = new JsonObject { ["nonce"] = "p-1" } });
                var pong = await guest.RecvAsync();
                Check(pong != null && pong["type"]!.GetValue<string>() == "pong", "pong");
                Check(pong!["payload"]!["nonce"]!.GetValue<string>() == "p-1", "nonce");
            });

            await Run("E07 3번째 접속 → error ROOM_FULL + close 4002", async () =>
            {
                var third = await ConnectAsync(ws);
                await third.SendAsync(new JsonObject { ["type"] = "join", ["payload"] = new JsonObject { ["roomId"] = roomId, ["version"] = "3.17.20" } });
                var err = await third.RecvAsync();
                Check(err != null && err["type"]!.GetValue<string>() == "error", "error");
                Check(err!["payload"]!["code"]!.GetValue<string>() == "ROOM_FULL", "ROOM_FULL");
                Check(err["payload"]!["fatal"]!.GetValue<bool>(), "fatal");
                await third.WaitCloseAsync();
                Check((int?)third.CloseStatus == 4002, "close 4002 (실제: " + (int?)third.CloseStatus + ")");
            });

            await Run("E08 버전 불일치 join → error VERSION_MISMATCH(expected/actual) + close 4003", async () =>
            {
                var wrong = await ConnectAsync(ws);
                await wrong.SendAsync(new JsonObject { ["type"] = "join", ["payload"] = new JsonObject { ["roomId"] = roomId, ["version"] = "3.17.19" } });
                var err = await wrong.RecvAsync();
                Check(err != null && err["payload"]!["code"]!.GetValue<string>() == "VERSION_MISMATCH", "VERSION_MISMATCH");
                Check(err!["payload"]!["expected"]!.GetValue<string>() == "3.17.20", "expected");
                Check(err["payload"]!["actual"]!.GetValue<string>() == "3.17.19", "actual");
                await wrong.WaitCloseAsync();
                Check((int?)wrong.CloseStatus == 4003, "close 4003");
            });

            await Run("E09 호스트 재접속(같은 토큰) → 옛 호스트 REPLACED(4004), 새 welcome에 seed+log[]", async () =>
            {
                var host2 = await ConnectAsync(ws);
                await host2.SendAsync(new JsonObject { ["type"] = "join", ["payload"] = new JsonObject { ["roomId"] = roomId, ["version"] = "3.17.20", ["seatToken"] = hostToken } });
                var welcome = await host2.RecvAsync();
                Check(welcome != null && welcome["type"]!.GetValue<string>() == "welcome", "welcome");
                Check(welcome!["payload"]!["reconnected"]!.GetValue<bool>(), "reconnected=true");
                Check(welcome["payload"]!["seed"]!.GetValue<string>() == "E2E-SEED", "seed 반환");
                var log = welcome["payload"]!["log"]!.AsArray();
                Check(log.Count == 1, "log 1건(action e1), 실제 " + log.Count);
                Check(log[0]!["type"]!.GetValue<string>() == "action", "log[0].type=action");
                Check(log[0]!["payload"]!["actionId"]!.GetValue<string>() == "e1", "log[0].payload");

                var oldErr = await host.RecvAsync();
                Check(oldErr != null && oldErr["type"]!.GetValue<string>() == "error" && oldErr["payload"]!["code"]!.GetValue<string>() == "REPLACED", "옛 호스트 REPLACED");
                await host.WaitCloseAsync();
                Check((int?)host.CloseStatus == 4004, "옛 호스트 close 4004 (실제: " + (int?)host.CloseStatus + ")");

                // 게스트는 reconnected 통지
                var gnotice = await guest.RecvAsync();
                Check(gnotice != null && gnotice["type"]!.GetValue<string>() == "seat" && gnotice["payload"]!["reason"]!.GetValue<string>() == "reconnected", "guest에 reconnected");

                host = host2;
            });

            await Run("E10 게스트 비정상 종료 → 호스트 guestOffline → 토큰 재접속 welcome(reconnected)", async () =>
            {
                await guest.CloseAbortAsync();
                var notice = await host.RecvAsync();
                Check(notice != null && notice["type"]!.GetValue<string>() == "seat", "seat 통지");
                Check(notice!["payload"]!["reason"]!.GetValue<string>() == "guestOffline", "guestOffline");
                var guest2 = await ConnectAsync(ws);
                await guest2.SendAsync(new JsonObject { ["type"] = "join", ["payload"] = new JsonObject { ["roomId"] = roomId, ["version"] = "3.17.20", ["seatToken"] = guestTokenOr(guest, ref guestToken) } });
                var welcome = await guest2.RecvAsync();
                Check(welcome != null && welcome["type"]!.GetValue<string>() == "welcome", "welcome");
                Check(welcome!["payload"]!["reconnected"]!.GetValue<bool>(), "reconnected=true");
                var reNotice = await host.RecvAsync();
                Check(reNotice != null && reNotice["type"]!.GetValue<string>() == "seat" && reNotice["payload"]!["reason"]!.GetValue<string>() == "reconnected", "호스트에 guest reconnected 통지");
                guest = guest2;
            });

            await Run("E11 REST POST /room → 201, 호스트 늦은 join welcome.seats[] → DELETE 204/403/404", async () =>
            {
                var req = new HttpRequestMessage(HttpMethod.Post, "/room")
                {
                    Content = new StringContent("{\"version\":\"3.17.20\"}", Encoding.UTF8, "application/json")
                };
                var res = await httpClient.SendAsync(req);
                Check((int)res.StatusCode == 201, "POST /room 201 (실제 " + (int)res.StatusCode + ")");
                var body = JsonNode.Parse(await res.Content.ReadAsStringAsync())!.AsObject();
                var rid = body["roomId"]!.GetValue<string>();
                var rtoken = body["seatToken"]!.GetValue<string>();

                var g = await ConnectAsync(ws);
                await g.SendAsync(new JsonObject { ["type"] = "join", ["payload"] = new JsonObject { ["roomId"] = rid, ["version"] = "3.17.20" } });
                var gw = await g.RecvAsync();
                Check(gw != null && gw["payload"]!["seats"]![0]!["connected"]!.GetValue<bool>() == false, "게스트 선입장: host connected=false");

                var h = await ConnectAsync(ws);
                await h.SendAsync(new JsonObject { ["type"] = "join", ["payload"] = new JsonObject { ["roomId"] = rid, ["version"] = "3.17.20", ["seatToken"] = rtoken } });
                var hw = await h.RecvAsync();
                Check(hw != null && hw["type"]!.GetValue<string>() == "welcome", "호스트 늦은 join welcome");
                Check(hw!["payload"]!["seats"]![1]!["connected"]!.GetValue<bool>(), "welcome.seats[1].connected=true");

                var gSeat = await g.RecvAsync();
                Check(gSeat != null && gSeat["type"]!.GetValue<string>() == "seat" && gSeat["payload"]!["changedSeat"]!.GetValue<int>() == 0, "게스트에 호스트 입장 통지");

                // DELETE: 잘못된 토큰 403 → 호스트 토큰 204 → 두 번째 404
                var badDel = new HttpRequestMessage(HttpMethod.Delete, "/room/" + rid);
                badDel.Headers.Add("X-Seat-Token", "wrong-token");
                var badRes = await httpClient.SendAsync(badDel);
                Check((int)badRes.StatusCode == 403, "DELETE 잘못된 토큰 403 (실제 " + (int)badRes.StatusCode + ")");

                var del = new HttpRequestMessage(HttpMethod.Delete, "/room/" + rid);
                del.Headers.Add("X-Seat-Token", rtoken);
                var delRes = await httpClient.SendAsync(del);
                Check((int)delRes.StatusCode == 204, "DELETE 204 (실제 " + (int)delRes.StatusCode + ")");

                var del2 = new HttpRequestMessage(HttpMethod.Delete, "/room/" + rid);
                del2.Headers.Add("X-Seat-Token", rtoken);
                var del2Res = await httpClient.SendAsync(del2);
                Check((int)del2Res.StatusCode == 404, "DELETE 두 번째 404");

                var herr = await h.RecvAsync();
                Check(herr != null && herr["type"]!.GetValue<string>() == "error" && herr["payload"]!["code"]!.GetValue<string>() == "ROOM_EXPIRED", "삭제 통지 ROOM_EXPIRED");
            });

            await Run("E12 깨진 JSON → error BAD_MESSAGE (비fatal) → 이후 정상 메시지 처리", async () =>
            {
                await host.SendRawAsync("{broken json");
                var err = await host.RecvAsync();
                Check(err != null && err["type"]!.GetValue<string>() == "error" && err["payload"]!["code"]!.GetValue<string>() == "BAD_MESSAGE", "BAD_MESSAGE");
                Check(!err!["payload"]!["fatal"]!.GetValue<bool>(), "비fatal");
                await host.SendAsync(new JsonObject { ["type"] = "snapshot", ["payload"] = new JsonObject { ["stateVersion"] = 9 } });
                var snap = await guest.RecvAsync();
                Check(snap != null && snap["type"]!.GetValue<string>() == "snapshot", "이후 정상");
            });

            await Run("E13 정상 close(1000) → 상대에 guestOffline 통지", async () =>
            {
                await guest.CloseAsync();
                var notice = await host.RecvAsync();
                Check(notice != null && notice["type"]!.GetValue<string>() == "seat" && notice["payload"]!["reason"]!.GetValue<string>() == "guestOffline", "guestOffline");
                await host.CloseAsync();
            });

            Console.WriteLine();
            Console.WriteLine($"E2E TOTAL {_pass + _fail}  PASS {_pass}  FAIL {_fail}");
            return _fail == 0 ? 0 : 1;
        }

        private static string guestTokenOr(WsClient g, ref string token)
        {
            if (!string.IsNullOrEmpty(token)) return token;
            return token = g.SeatToken ?? "";
        }

        private static async Task Run(string name, Func<Task> body)
        {
            try
            {
                await body();
                _pass++;
                Console.WriteLine("PASS  " + name);
            }
            catch (Exception ex)
            {
                _fail++;
                Console.WriteLine("FAIL  " + name);
                Console.WriteLine("      " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static void Check(bool cond, string what)
        {
            if (!cond) throw new Exception("assert 실패: " + what);
        }

        private static async Task<WsClient> ConnectAsync(string url)
        {
            var c = new WsClient();
            await c.ConnectAsync(url);
            return c;
        }
    }

    internal sealed class WsClient : IDisposable
    {
        private readonly ClientWebSocket _ws = new();
        private readonly List<byte> _pending = new();
        public string? SeatToken { get; private set; }
        public WebSocketCloseStatus? CloseStatus => _ws.CloseStatus;
        public WebSocketState State => _ws.State;

        public Task ConnectAsync(string url)
        {
            _ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
            return _ws.ConnectAsync(new Uri(url), CancellationToken.None);
        }

        public async Task SendAsync(JsonObject message)
        {
            await SendRawAsync(message.ToJsonString());
        }

        public async Task SendRawAsync(string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            await _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
        }

        /// <summary>텍스트 메시지 1개 수신(JSON 객체). 닫히면 null.</summary>
        public async Task<JsonObject?> RecvAsync(int timeoutMs = 5000)
        {
            using var cts = new CancellationTokenSource(timeoutMs);
            var buf = new byte[16 * 1024];
            while (true)
            {
                using var ms = new System.IO.MemoryStream();
                // 이미 버퍼에 쌓인 바이트가 있으면 우선 사용하지 않고 단순 누적형으로 처리
                while (true)
                {
                    WebSocketReceiveResult r;
                    try { r = await _ws.ReceiveAsync(new ArraySegment<byte>(buf), cts.Token); }
                    catch (OperationCanceledException) { throw new Exception("수신 타임아웃"); }
                    if (r.MessageType == WebSocketMessageType.Close) return null;
                    ms.Write(buf, 0, r.Count);
                    if (r.EndOfMessage) break;
                }
                var text = Encoding.UTF8.GetString(ms.ToArray());
                if (string.IsNullOrWhiteSpace(text)) continue;
                var obj = JsonNode.Parse(text) as JsonObject;
                if (obj == null) continue;
                if (obj["type"]?.GetValue<string>() == "created" || obj["type"]?.GetValue<string>() == "welcome")
                    SeatToken = obj["payload"]?["seatToken"]?.GetValue<string>();
                return obj;
            }
        }

        /// <summary>서버가 닫을 때까지(Close 프레임 수신) 기다린다.</summary>
        public async Task WaitCloseAsync(int timeoutMs = 5000)
        {
            using var cts = new CancellationTokenSource(timeoutMs);
            var buf = new byte[1024];
            while (true)
            {
                try
                {
                    var r = await _ws.ReceiveAsync(new ArraySegment<byte>(buf), cts.Token);
                    if (r.MessageType == WebSocketMessageType.Close) return;
                }
                catch (OperationCanceledException) { throw new Exception("close 대기 타임아웃"); }
                catch (WebSocketException) { return; }
            }
        }

        public async Task CloseAsync()
        {
            try
            {
                if (_ws.State == WebSocketState.Open)
                    await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
            }
            catch { }
        }

        public Task CloseAbortAsync()
        {
            try { _ws.Abort(); } catch { }
            return Task.CompletedTask;
        }

        public void Dispose() => _ws.Dispose();
    }
}
