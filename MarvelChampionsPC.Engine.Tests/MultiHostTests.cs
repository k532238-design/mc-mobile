using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Mobile.Bridge;
using MarvelChampionsPC.Relay;

namespace MarvelChampionsPC.EngineTests
{
    // 테스트 전용 CardImageCache 스텁(실물은 모바일 Pack 쪽).
    namespace Stub { }
}

namespace MarvelChampionsPC.Mobile.Bridge
{
    public static class CardImageCache
    {
        public sealed class DownloadAllProgress
        {
            public bool Running; public bool Canceled; public int Done; public int Total; public int Failed;
        }
        public static event Action<DownloadAllProgress> DownloadAllProgressChanged;
        public static void ClearCache() { }
        public static void StartDownloadAll() { }
        public static void CancelDownloadAll() { }
        public static DownloadAllProgress GetDownloadAllStatus() { return new DownloadAllProgress(); }
        internal static void Raise() { DownloadAllProgressChanged?.Invoke(new DownloadAllProgress()); }
    }
}

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 멀티 호스트 엔진 연계 헤드리스 테스트 — 릴레이 코어를 인메모리로 붙여
    /// 호스트 엔진 + 게스트 시뮬레이션으로 듀오가 진행되는지 본다. 실행: --multi-host
    /// </summary>
    public static partial class Program
    {
        private sealed class Sink : IRelaySink
        {
            public readonly List<RelayEnvelope> Got = new List<RelayEnvelope>();
            public Action<RelayEnvelope> OnFrame;
            public ValueTask SendAsync(RelayEnvelope e)
            {
                lock (Got) Got.Add(e);
                OnFrame?.Invoke(e);
                return default;
            }
            public ValueTask CloseAsync(int c, string r) { return default; }
        }

        private sealed class RelayTransport : IMultiTransport
        {
            public RelayServer Server; public Guid Conn;
            public void Send(string type, JsonObject payload)
            {
                var env = new JsonObject { ["type"] = type, ["payload"] = payload.DeepClone() };
                // 실제 WS 처럼 비동기 — 릴레이 방 게이트 재진입 교착 방지.
                Task.Run(() => Server.HandleTextAsync(Conn, env.ToJsonString()));
            }
        }

        private sealed class HostWeb : IWebPresenter
        {
            public EngineBridge Bridge;
            public readonly List<JsonObject> Msgs = new List<JsonObject>();
            public JsonObject LastSnapshot;
            public JsonObject HelperTurnHostSnapshot;
            public JsonObject ReturnedFrame;
            public bool HelpArmed;
            public void Post(string json)
            {
                JsonObject o = JsonNode.Parse(json) as JsonObject;
                if (o == null) return;
                lock (Msgs) Msgs.Add(o);
                string t = o["t"]?.GetValue<string>() ?? "";
                if (t == "snapshot")
                {
                    LastSnapshot = o;
                    var help = o["help"] as JsonObject;
                    if (help != null && (help["phase"]?.GetValue<string>() ?? "") == "helperTurn")
                        HelperTurnHostSnapshot = o;
                }
                else if (t == "prompt") AnswerPrompt(o, a => Bridge.SendCommand(a.ToJsonString()));
                else if (t == "pay")
                {
                    // W-3 — 무장된 첫 결제에서 [요청하기]를 눌러 대납 흐름을 탄다.
                    bool canHelp = o["helpRequestAllowed"] != null && o["helpRequestAllowed"].GetValue<bool>();
                    if (HelpArmed && canHelp)
                    {
                        HelpArmed = false;
                        Bridge.SendCommand(new JsonObject
                        {
                            ["cmd"] = "helpRequest", ["id"] = o["id"].DeepClone()
                        }.ToJsonString());
                    }
                    else AnswerPay(o, a => Bridge.SendCommand(a.ToJsonString()));
                }
                else if (o["boostId"] != null)
                    Bridge.SendCommand(new JsonObject { ["cmd"] = "boostAck", ["id"] = o["boostId"].DeepClone() }.ToJsonString());
                else if (t == "multi" && (o["kind"]?.GetValue<string>() ?? "") == "frame")
                {
                    var frame = o["frame"] as JsonObject;
                    var payload = frame?["payload"] as JsonObject;
                    if (payload != null && (payload["phase"]?.GetValue<string>() ?? "") == "returned")
                        ReturnedFrame = payload;
                }
            }
        }

        private static void AnswerPrompt(JsonObject o, Action<JsonObject> send)
        {
            int id = o["id"].GetValue<int>();
            string mode = o["mode"]?.GetValue<string>() ?? "";
            var opts = o["options"] as JsonArray;
            int pick = -1;
            if (opts != null)
                for (int i = 0; i < opts.Count; i++)
                {
                    var oo = opts[i] as JsonObject;
                    if (oo != null && (oo["enabled"] == null || oo["enabled"].GetValue<bool>())) { pick = i; break; }
                }
            // 난입 창은 넘어간다(취소 가능할 때).
            if (mode == "Interrupt" && o["cancelable"] != null && o["cancelable"].GetValue<bool>()) pick = -1;
            send(new JsonObject { ["cmd"] = "answer", ["id"] = id, ["index"] = pick });
        }

        private static void AnswerPay(JsonObject o, Action<JsonObject> send)
        {
            int id = o["id"].GetValue<int>();
            send(new JsonObject { ["cmd"] = "payAuto", ["id"] = id });
        }

        private static bool WaitFor(Func<bool> cond, int ms = 30000)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                if (cond()) return true;
                Thread.Sleep(50);
            }
            return cond();
        }

        private static void MultiHost_20261227()
        {
            Section("멀티 호스트 — 릴레이 인메모리 종단(호스트 엔진 + 게스트 시뮬레이션)");
            Environment.SetEnvironmentVariable("MC_DATA_DIR",
                System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mc-multi-host-test"));
            var server = new RelayServer();
            var hostSink = new Sink();
            var guestSink = new Sink();
            var hostConn = server.RegisterConnection(hostSink);
            var guestConn = server.RegisterConnection(guestSink);
            string version = AppVersion.Display;
            void Frame(Guid c, string type, JsonObject payload)
            {
                var env = new JsonObject { ["type"] = type, ["payload"] = payload };
                server.HandleTextAsync(c, env.ToJsonString()).GetAwaiter().GetResult();
            }
            Frame(hostConn.Id, "create", new JsonObject { ["version"] = version, ["protocol"] = AppVersion.Protocol });
            RelayEnvelope created;
            lock (hostSink.Got) created = hostSink.Got.FirstOrDefault(e => e.Type == "created");
            Check(created != null, "릴레이 방 생성(created 수신)");
            string roomId = created?.RoomId ?? "";
            Frame(guestConn.Id, "join", new JsonObject { ["roomId"] = roomId, ["version"] = version, ["protocol"] = AppVersion.Protocol });
            bool welcomed;
            lock (guestSink.Got) welcomed = guestSink.Got.Any(e => e.Type == "welcome");
            Check(welcomed, "게스트 참가(welcome 수신)");

            var web = new HostWeb();
            var bridge = new EngineBridge(web);
            web.Bridge = bridge;
            bridge.AttachMultiHost(new RelayTransport { Server = server, Conn = hostConn.Id });

            int guestSnapshots = 0, guestPrompts = 0, guestAcks = 0;
            JsonObject lastGuestState = null;
            JsonObject guestHelperTurnState = null, guestHelpFrame = null, guestReturnedFrame = null;
            bool guestHelpPayArmed = false;
            hostSink.OnFrame = e =>
            {
                if (e.Type != "action") return;
                var p = e.Payload as JsonObject;
                if (p != null && (p["kind"]?.GetValue<string>() ?? "") != "action_ack")
                    bridge.OnGuestAction((JsonObject)p.DeepClone());
            };
            guestSink.OnFrame = e =>
            {
                var p = e.Payload as JsonObject;
                if (e.Type == "snapshot" && p != null && p["state"] is JsonObject st)
                {
                    Interlocked.Increment(ref guestSnapshots);
                    lastGuestState = st;
                    var help = st["help"] as JsonObject;
                    if (help != null && (help["phase"]?.GetValue<string>() ?? "") == "helperTurn")
                        guestHelperTurnState = st;
                }
                else if (e.Type == "help" && p != null)
                {
                    string phase = p["phase"]?.GetValue<string>() ?? "";
                    if (phase == "helperTurn") guestHelpFrame = p;
                    else if (phase == "returned") guestReturnedFrame = p;
                }
                else if (e.Type == "prompt" && p != null)
                {
                    Interlocked.Increment(ref guestPrompts);
                    string t = p["t"]?.GetValue<string>() ?? "";
                    if (t == "prompt")
                        AnswerPrompt(p, a =>
                        {
                            var ap = new JsonObject
                            {
                                ["kind"] = "answer", ["actionId"] = "g" + Guid.NewGuid().ToString("N"),
                                ["id"] = a["id"].DeepClone(), ["index"] = a["index"].DeepClone(),
                                ["indexes"] = new JsonArray()
                            };
                            Task.Run(() => Frame(guestConn.Id, "action", ap));
                        });
                    else if ((t == "bigcard" || t == "reveal") && p["boostId"] != null)
                    {
                        // M-13 — 차례가 게스트인 확인 창은 게스트가 넘긴다.
                        var ap = new JsonObject
                        {
                            ["kind"] = "ack", ["actionId"] = "g" + Guid.NewGuid().ToString("N"),
                            ["id"] = p["boostId"].DeepClone()
                        };
                        Task.Run(() => Frame(guestConn.Id, "action", ap));
                    }
                    else if (t == "pay")
                    {
                        // W-3 — 지원 부분 결제에서는 후보 1장만 골라 [지원]한다(일부 대납).
                        var opts = p["options"] as JsonArray;
                        bool isHelpPay = opts != null && opts.Count > 0
                            && ((opts[0] as JsonObject)?["source"]?.GetValue<string>() ?? "") == "help";
                        JsonObject ap;
                        if (guestHelpPayArmed && isHelpPay)
                        {
                            guestHelpPayArmed = false;
                            int pick = (opts[0] as JsonObject)["i"].GetValue<int>();
                            ap = new JsonObject
                            {
                                ["kind"] = "pay", ["actionId"] = "g" + Guid.NewGuid().ToString("N"),
                                ["id"] = p["id"].DeepClone(), ["indexes"] = new JsonArray(pick)
                            };
                        }
                        else
                        {
                            ap = new JsonObject
                            {
                                ["kind"] = "pay", ["actionId"] = "g" + Guid.NewGuid().ToString("N"),
                                ["id"] = p["id"].DeepClone(), ["auto"] = true
                            };
                        }
                        Task.Run(() => Frame(guestConn.Id, "action", ap));
                    }
                }
                else if (e.Type == "action" && p != null && (p["kind"]?.GetValue<string>() ?? "") == "action_ack")
                    Interlocked.Increment(ref guestAcks);
            };

            bridge.SendCommand(new JsonObject
            {
                ["cmd"] = "start", ["scenario"] = "rhino", ["hero"] = "spider-man",
                ["hero2"] = "captain-marvel", ["players"] = 2, ["difficulty"] = "normal", ["module"] = "bomb_scare"
            }.ToJsonString());

            bool started = WaitFor(() => guestSnapshots > 0 && !bridge.WaitingForAnswer && bridge.QueueCount == 0);
            Check(started, "게임 시작 후 게스트 스냅샷 방송", "snapshots=" + guestSnapshots);
            Check(lastGuestState != null && lastGuestState["opponent"] != null, "게스트 스냅샷에 opponent 블록");
            bool oppHandHidden = lastGuestState != null && lastGuestState["opponent"] is JsonObject opp
                && opp["handCount"] != null && opp["hand"] == null;
            Check(oppHandHidden, "상대(호스트) 손패는 장수만(비공개)");

            // W-2 — 호스트 본인 스냅샷에 net{role:"host"}·viewer 0·help 블록이 실린다.
            JsonObject hostSnap = web.LastSnapshot;
            var hostNet = hostSnap?["net"] as JsonObject;
            var hostViewer = hostSnap?["viewer"] as JsonObject;
            var hostHelp = hostSnap?["help"] as JsonObject;
            Check(hostNet != null && (hostNet["role"]?.GetValue<string>() ?? "") == "host"
                && hostViewer != null && hostViewer["index"].GetValue<int>() == 0,
                "W-2 호스트 본인 스냅샷 net.role=host · viewer=0");
            Check(hostHelp != null && hostHelp["options"] is JsonArray && hostHelp["available"] != null
                && hostHelp["result"] != null && hostHelp["picked"] is JsonArray,
                "W-3 호스트 스냅샷 help.options/available/result/picked 존재");
            var guestNet = lastGuestState?["net"] as JsonObject;
            var guestViewer = lastGuestState?["viewer"] as JsonObject;
            Check(guestNet != null && (guestNet["role"]?.GetValue<string>() ?? "") == "guest"
                && guestViewer != null && guestViewer["index"].GetValue<int>() == 1,
                "W-1 게스트 스냅샷 net.role=guest · viewer=1");

            // 멀리건 좌석별 확정 — 호스트가 먼저 확정해도 게스트 멀리건은 열려 있다.
            bridge.SendCommand(new JsonObject
            {
                ["cmd"] = "mulligan",
                ["picks"] = new JsonArray(new JsonObject { ["player"] = 0, ["uids"] = new JsonArray() })
            }.ToJsonString());
            bool hostMullDone = WaitFor(() =>
                web.LastSnapshot != null && web.LastSnapshot["mulligan"] != null
                && !web.LastSnapshot["mulligan"].GetValue<bool>()
                && lastGuestState != null && lastGuestState["mulligan"] != null
                && lastGuestState["mulligan"].GetValue<bool>()
                && !bridge.WaitingForAnswer && bridge.QueueCount == 0);
            Check(hostMullDone, "멀리건 호스트 확정 후에도 게스트 멀리건 유지");
            Frame(guestConn.Id, "action", new JsonObject
            {
                ["kind"] = "action", ["actionId"] = "g-mull-1", ["cmd"] = "mulligan",
                ["picks"] = new JsonArray(new JsonObject { ["player"] = 1, ["uids"] = new JsonArray() })
            });
            bool mullClosed = WaitFor(() =>
                lastGuestState != null && lastGuestState["mulligan"] != null
                && !lastGuestState["mulligan"].GetValue<bool>()
                && !bridge.WaitingForAnswer && bridge.QueueCount == 0);
            Check(mullClosed, "멀리건 양쪽 확정 후 종료");

            // W-3 대납 실흐름 — 호스트가 카드 플레이 → [요청하기] → 게스트 후보 1장 [지원].
            bridge.SendCommand(new JsonObject { ["cmd"] = "flip" }.ToJsonString());
            WaitFor(() => !bridge.WaitingForAnswer && bridge.QueueCount == 0);
            string playUid = null;
            var hostHand = web.LastSnapshot?["hand"] as JsonArray;
            if (hostHand != null)
            {
                JsonObject best = null;
                foreach (JsonNode n in hostHand)
                {
                    var c = n as JsonObject;
                    if (c == null || c["playable"] == null || !c["playable"].GetValue<bool>()) continue;
                    int cost = c["cost"]?.GetValue<int>() ?? 0;
                    if (cost < 1) continue;
                    if (best == null || cost > (best["cost"]?.GetValue<int>() ?? 0)) best = c;
                }
                if (best != null) playUid = best["uid"]?.GetValue<string>();
            }
            Check(!string.IsNullOrEmpty(playUid), "W-3 대납 시험용 플레이 가능 카드 확보", playUid ?? "없음");
            if (!string.IsNullOrEmpty(playUid))
            {
                web.HelpArmed = true;
                guestHelpPayArmed = true;
                bridge.SendCommand(new JsonObject { ["cmd"] = "play", ["uid"] = playUid }.ToJsonString());
                // 반환 프레임은 요청자(호스트) 화면으로 간다. 지원자는 스냅샷 help.result/picked 로 본다.
                bool helped = WaitFor(() => web.ReturnedFrame != null
                    && !bridge.WaitingForAnswer && bridge.QueueCount == 0, 60000);
                Check(helped, "W-3 대납 반환 프레임 수신 후 결제 완료");
                var frameOpts = guestHelpFrame?["options"] as JsonArray;
                bool frameOptsOk = frameOpts != null && frameOpts.Count > 0
                    && (frameOpts[0] as JsonObject)?["uid"] != null
                    && (frameOpts[0] as JsonObject)?["value"] != null;
                Check(frameOptsOk, "W-3 helperTurn 프레임에 options(i/uid/value)",
                    frameOpts != null ? frameOpts.Count + "건" : "없음");
                var snapOpts = (guestHelperTurnState?["help"] as JsonObject)?["options"] as JsonArray;
                Check(snapOpts != null && snapOpts.Count > 0,
                    "W-3 지원자(게스트) 스냅샷 help.options 후보 실림",
                    snapOpts != null ? snapOpts.Count + "건" : "없음");
                var hostOpts = (web.HelperTurnHostSnapshot?["help"] as JsonObject)?["options"] as JsonArray;
                Check(hostOpts != null && hostOpts.Count == 0,
                    "W-3 요청자(호스트) 스냅샷에는 지원 후보 비공개");
                string result = web.ReturnedFrame?["result"]?.GetValue<string>() ?? "";
                var picked = web.ReturnedFrame?["picked"] as JsonArray;
                Check((result == "some" || result == "all") && picked != null && picked.Count > 0,
                    "W-3 반환 result=" + result + " · picked 실림");
                var guestFinalHelp = lastGuestState?["help"] as JsonObject;
                var guestPicked = guestFinalHelp?["picked"] as JsonArray;
                Check(guestFinalHelp != null
                    && ((guestFinalHelp["result"]?.GetValue<string>() ?? "") == "some"
                        || (guestFinalHelp["result"]?.GetValue<string>() ?? "") == "all")
                    && guestPicked != null && guestPicked.Count > 0,
                    "W-3 지원자 스냅샷 help.result/picked 반영");
                var finalHelp = web.LastSnapshot?["help"] as JsonObject;
                Check(finalHelp != null && (finalHelp["phase"]?.GetValue<string>() ?? "") == "settled",
                    "W-3 대납 정산(settled) 스냅샷 반영");
            }

            // 호스트 턴 종료 → 게스트 차례 → 게스트가 릴레이로 턴 종료 → 빌런 페이즈 진행.
            int before = guestSnapshots;
            bridge.SendCommand(new JsonObject { ["cmd"] = "endTurn" }.ToJsonString());
            bool guestTurn = WaitFor(() =>
                lastGuestState != null && lastGuestState["activePlayer"] != null
                && lastGuestState["activePlayer"].GetValue<int>() == 1
                && !bridge.WaitingForAnswer && bridge.QueueCount == 0);
            Check(guestTurn, "호스트 턴 종료 후 게스트 차례 스냅샷", "snapshots=" + guestSnapshots);

            Frame(guestConn.Id, "action", new JsonObject
            {
                ["kind"] = "action", ["actionId"] = "g-end-1", ["cmd"] = "endTurn"
            });
            bool progressed = WaitFor(() =>
                guestSnapshots > before && !bridge.WaitingForAnswer && bridge.QueueCount == 0
                && lastGuestState != null && lastGuestState["round"] != null
                && lastGuestState["round"].GetValue<int>() >= 2, 60000);
            Check(progressed, "게스트 턴 종료(릴레이 action) 후 빌런 페이즈 거쳐 다음 라운드 진행",
                "snapshots=" + guestSnapshots + " prompts=" + guestPrompts + " acks=" + guestAcks);
            Check(guestAcks > 0, "게스트 action ack 수신", guestAcks + "건");

            // 대납 help 프레임 — 결제 대기 중이 아니면 ack 거절(엔진 연계 자리 확인).
            int acksBeforeHelp = guestAcks;
            Frame(guestConn.Id, "action", new JsonObject
            {
                ["kind"] = "help", ["actionId"] = "g-help-1", ["phase"] = "requested"
            });
            Check(WaitFor(() => guestAcks > acksBeforeHelp, 10000), "help 요청 프레임 ack 응답(결제 없으면 거절)");

            // 재시작 동의(M-14) — 게스트 요청 → 호스트 거절 → 게스트 재요청 → 호스트 동의 → 새 판.
            int guestRestarts = 0;
            var prevGuest = guestSink.OnFrame;
            guestSink.OnFrame = e =>
            {
                if (e.Type == "restart") Interlocked.Increment(ref guestRestarts);
                prevGuest?.Invoke(e);
            };
            Frame(guestConn.Id, "restart", new JsonObject { ["decision"] = "request", ["requestId"] = "r1" });
            // 호스트 JS 경유를 흉내 낸다(실제로는 multi-lobby.js가 multiGuestFrame으로 넘긴다).
            bridge.OnMultiFrame("restart", new JsonObject { ["decision"] = "request" }, 1);
            bridge.SendCommand(new JsonObject
            {
                ["cmd"] = "multiHostFrame", ["type"] = "restart",
                ["payload"] = new JsonObject { ["decision"] = "decline" }
            }.ToJsonString());
            Check(WaitFor(() => guestRestarts > 0, 10000), "재시작 거절 프레임 게스트 전달");
            int snapsBeforeRestart = guestSnapshots;
            bridge.OnMultiFrame("restart", new JsonObject { ["decision"] = "request" }, 1);
            bridge.SendCommand(new JsonObject
            {
                ["cmd"] = "multiHostFrame", ["type"] = "restart",
                ["payload"] = new JsonObject { ["decision"] = "accept" }
            }.ToJsonString());
            bool restarted = WaitFor(() =>
                guestSnapshots > snapsBeforeRestart
                && lastGuestState != null && lastGuestState["round"] != null
                && lastGuestState["round"].GetValue<int>() == 1, 60000);
            Check(restarted, "재시작 동의 후 새 판 스냅샷(라운드 1) 방송");
            Console.WriteLine("  게스트 스냅샷 " + guestSnapshots + "건 · 게스트 창 " + guestPrompts + "건 · ack " + guestAcks + "건");
        }
    }
}
