using System;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Mobile.Bridge;
using MarvelChampionsPC.Multi;
using MarvelChampionsPC.Relay;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// W-1(2026-12-28) PC 호스트 시작 연결 헤드리스 테스트.
    /// PC 방 화면 상태 기계(MultiLobbyState) + 호스트 엔진 브리지(EngineBridge)를
    /// MultiHostUi 와 같은 배선으로 붙이고, 릴레이 코어 인메모리로
    /// 방 생성 → 게스트 입장·준비 → [게임 시작] → 양쪽 보드 → 턴 왕복까지 본다.
    /// 실행: --multi-host (MultiHost_20261227 뒤에 이어서 돈다)
    /// </summary>
    public static partial class Program
    {
        /// <summary>MultiLobbyState 가 쓰는 릴레이 통로를 릴레이 코어에 직접 붙인다.</summary>
        private sealed class StateRelay : IMultiRelay
        {
            public RelayServer Server;
            public Guid Conn;
            public string Version = "";
            public event Action<string, JsonObject> OutboxSent;

            private void Frame(string type, JsonObject payload)
            {
                var env = new JsonObject { ["type"] = type, ["payload"] = payload.DeepClone() };
                Task.Run(() => Server.HandleTextAsync(Conn, env.ToJsonString()));
            }

            public MultiSendResult Send(string type, JsonObject payload)
            {
                Frame(type, payload ?? new JsonObject());
                OutboxSent?.Invoke(type, payload);
                return MultiSendResult.Sent;
            }
            public void FlushOutbox() { }
            public void OpenConn(string kind, string roomId, string version, string seatToken)
            {
                Version = version;
                var p = new JsonObject { ["version"] = version, ["protocol"] = AppVersion.Protocol };
                if (kind == MultiMsg.Join) p["roomId"] = roomId;
                Frame(kind, p);
            }
            public void AttachSession(string roomId, string version, string seatToken) { }
            public void CloseRelay() { }
            public void DeleteRoom(string code, string seatToken) { }
            public bool Ping() { return true; }
        }

        private static MultiCatalog PcHostCatalog()
        {
            var d = new MultiCatalog { AppVersion = AppVersion.Display };
            d.Heroes.Add(new MultiHero { Key = "spider-man", Ko = "스파이더맨", Unlocked = true });
            d.Heroes.Add(new MultiHero { Key = "captain-marvel", Ko = "캡틴 마블", Unlocked = true });
            d.Modules.Add(new MultiModule { Key = "bomb_scare", Ko = "폭탄 소동", Unlocked = true });
            d.Scenarios.Add(new MultiScenario
            {
                Key = "rhino", Ko = "라이노", Open = true, Recommend = "bomb_scare",
                Mods = new System.Collections.Generic.List<string> { "bomb_scare" },
                Difficulties = new System.Collections.Generic.List<string> { "normal", "expert" },
            });
            return d;
        }

        private static void MultiPcHost_20261228()
        {
            Section("W-1 PC 호스트 — 방 생성→게스트 준비→게임 시작→양쪽 보드→턴 왕복");
            Environment.SetEnvironmentVariable("MC_DATA_DIR",
                System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mc-multi-pc-host-test"));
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

            var relay = new StateRelay { Server = server, Conn = hostConn.Id };
            var state = new MultiLobbyState(relay, PcHostCatalog());
            EngineBridge bridge = null;

            // ── MultiHostUi 와 같은 배선 ──
            var presenter = new PcHostPresenter(state);
            state.OnStart = setup =>
            {
                JsonObject req = MultiLobbyState.HostStartRequest(setup);
                bridge = new EngineBridge(presenter);
                presenter.Bridge = bridge;
                state.SetLocalHost(true);
                bridge.AttachMultiHost(new RelayTransport { Server = server, Conn = hostConn.Id });
                bridge.SendCommand(req.ToJsonString());
            };
            state.OnGuestAction = p => bridge?.OnGuestAction(p);
            state.OnGuestFrame = (type, payload) => bridge?.OnMultiFrame(type, payload, MultiHostState.GuestSeat);
            state.OnResync = p => bridge?.SendCommand(new JsonObject { ["cmd"] = "multiResync" }.ToJsonString());
            state.OnHostReconnected = p => bridge?.SendCommand(new JsonObject { ["cmd"] = "multiResync" }.ToJsonString());
            state.OnLocalHostCommand = cmd => bridge?.SendCommand(cmd.ToJsonString());
            state.OnLocalHostFrame = (type, payload) => bridge?.OnMultiFrame(type, payload, MultiHostState.HostSeat);
            presenter.State = state;

            hostSink.OnFrame = e =>
            {
                var p = e.Payload as JsonObject;
                state.OnFrame(new RelayFrame { Type = e.Type, RoomId = e.RoomId, Payload = p != null ? (JsonObject)p.DeepClone() : new JsonObject() });
            };

            int guestSnapshots = 0;
            JsonObject lastGuestState = null;
            JsonObject lastGuestPrompt = null;
            guestSink.OnFrame = e =>
            {
                var p = e.Payload as JsonObject;
                if (e.Type == "snapshot" && p != null && p["state"] is JsonObject st)
                {
                    Interlocked.Increment(ref guestSnapshots);
                    lastGuestState = st;
                }
                else if (e.Type == "prompt" && p != null)
                {
                    lastGuestPrompt = p;
                    string t = p["t"]?.GetValue<string>() ?? "";
                    if (t == "prompt")
                        AnswerPrompt(p, a => Task.Run(() => Frame(guestConn.Id, "action", new JsonObject
                        {
                            ["kind"] = "answer", ["actionId"] = "g" + Guid.NewGuid().ToString("N"),
                            ["id"] = a["id"].DeepClone(), ["index"] = a["index"].DeepClone(), ["indexes"] = new JsonArray()
                        })));
                    else if (p["boostId"] != null)
                        Task.Run(() => Frame(guestConn.Id, "action", new JsonObject
                        {
                            ["kind"] = "ack", ["actionId"] = "g" + Guid.NewGuid().ToString("N"),
                            ["id"] = p["boostId"].DeepClone()
                        }));
                    else if (t == "pay")
                        Task.Run(() => Frame(guestConn.Id, "action", new JsonObject
                        {
                            ["kind"] = "pay", ["actionId"] = "g" + Guid.NewGuid().ToString("N"),
                            ["id"] = p["id"].DeepClone(), ["auto"] = true
                        }));
                }
            };

            // 방 생성 → 게스트 입장
            state.UiOpenMulti();
            state.UiCreate();
            bool created = WaitFor(() => state.Phase == MultiLobbyState.PhaseCreateWaiting && state.RoomId != "");
            Check(created, "PC 호스트 방 생성(코드 발급)", state.RoomId);
            Frame(guestConn.Id, "join", new JsonObject { ["roomId"] = state.RoomId, ["version"] = version, ["protocol"] = AppVersion.Protocol });
            bool inRoom = WaitFor(() => state.Phase == MultiLobbyState.PhaseRoom && state.Setup != null);
            Check(inRoom, "게스트 입장 후 방 화면(셋업 생성)");

            // 게스트 영웅 선택 + 준비 (릴레이 setup action)
            Frame(guestConn.Id, "action", new JsonObject
            {
                ["kind"] = "setup", ["actionId"] = "g-hero", ["type"] = "hero", ["key"] = "captain-marvel"
            });
            // W-4 — 게스트 저장 덱: 호스트 기기에 없는 경로 + 본문(deckJson)을 함께 보낸다
            Frame(guestConn.Id, "action", new JsonObject
            {
                ["kind"] = "setup", ["actionId"] = "g-deck", ["type"] = "deck",
                ["path"] = "guest-pc/deck.json", ["deckJson"] = GuestDeckJsonObject("게스트 저장 덱")
            });
            bool guestDeckIn = WaitFor(() =>
                state.Setup != null && state.Setup.Seats[1].DeckPath == "guest-pc/deck.json"
                && state.Setup.Seats[1].DeckJson != null);
            Check(guestDeckIn, "W-4 PC 호스트가 게스트 저장 덱 본문을 셋업에 받는다");
            JsonObject startReq = state.Setup != null ? MultiLobbyState.HostStartRequest(state.Setup.ToJson()) : null;
            Check(startReq != null && startReq["guestDeckJson"] is JsonObject,
                "W-4 PC 호스트 시작 요청에 guestDeckJson 포함");
            Frame(guestConn.Id, "action", new JsonObject
            {
                ["kind"] = "setup", ["actionId"] = "g-ready", ["type"] = "ready", ["value"] = true
            });
            bool canStart = WaitFor(() => state.CanStartNow());
            Check(canStart, "게스트 준비 완료 → 게임 시작 가능",
                state.Setup != null ? state.Setup.Seats[0].HeroKey + " vs " + state.Setup.Seats[1].HeroKey : "셋업 없음");

            // [게임 시작] — OnStart 구독이 엔진을 시작해야 한다(W-1 본체)
            state.UiStart();
            bool playing = WaitFor(() =>
                state.Phase == MultiLobbyState.PhasePlaying
                && state.Snapshot != null
                && guestSnapshots > 0
                && bridge != null && !bridge.WaitingForAnswer && bridge.QueueCount == 0, 25000);
            Check(playing, "W-1 게임 시작 → PC Phase=playing · 게스트 스냅샷 방송",
                "phase=" + state.Phase + " guestSnapshots=" + guestSnapshots);
            var hostNet = state.Snapshot?["net"] as JsonObject;
            var hostViewer = state.Snapshot?["viewer"] as JsonObject;
            Check(hostNet != null && (hostNet["role"]?.GetValue<string>() ?? "") == "host"
                && hostViewer != null && hostViewer["index"].GetValue<int>() == 0,
                "W-1 PC 본인 화면 HostLocal 스냅샷(net.role=host · viewer=0)");
            var guestNet = lastGuestState?["net"] as JsonObject;
            Check(guestNet != null && (guestNet["role"]?.GetValue<string>() ?? "") == "guest",
                "W-1 게스트 스냅샷 net.role=guest");
            Check(state.Overlay != null && state.Overlay.Multi,
                "W-1 PC 오버레이 멀티 인식(빈 화면 아님)");

            // 멀리건 양쪽 확정(본인 명령은 로컬 엔진으로)
            state.SendGuestCmd("mulligan", new JsonObject
            {
                ["picks"] = new JsonArray(new JsonObject { ["player"] = 0, ["uids"] = new JsonArray() })
            });
            Frame(guestConn.Id, "action", new JsonObject
            {
                ["kind"] = "action", ["actionId"] = "g-mull", ["cmd"] = "mulligan",
                ["picks"] = new JsonArray(new JsonObject { ["player"] = 1, ["uids"] = new JsonArray() })
            });
            bool mullDone = WaitFor(() =>
                state.Snapshot != null && state.Snapshot["mulligan"] != null
                && !state.Snapshot["mulligan"].GetValue<bool>()
                && bridge != null && !bridge.WaitingForAnswer && bridge.QueueCount == 0, 25000);
            Check(mullDone, "W-1 멀리건 양쪽 확정");

            // 호스트 턴 종료(로컬 명령) → 게스트 차례 → 게스트 턴 종료(릴레이) → 다음 라운드
            state.SendGuestCmd("endTurn");
            bool guestTurn = WaitFor(() =>
                lastGuestState != null && lastGuestState["activePlayer"] != null
                && lastGuestState["activePlayer"].GetValue<int>() == 1
                && bridge != null && !bridge.WaitingForAnswer && bridge.QueueCount == 0, 25000);
            Check(guestTurn, "W-1 호스트 턴 종료(로컬 명령) → 게스트 차례");
            Frame(guestConn.Id, "action", new JsonObject
            {
                ["kind"] = "action", ["actionId"] = "g-end", ["cmd"] = "endTurn"
            });
            bool nextRound = WaitFor(() =>
                state.Snapshot != null && state.Snapshot["round"] != null
                && state.Snapshot["round"].GetValue<int>() >= 2
                && bridge != null && !bridge.WaitingForAnswer && bridge.QueueCount == 0, 60000);
            Check(nextRound, "W-1 게스트 턴 종료 → 빌런 페이즈 거쳐 라운드 2",
                "round=" + (state.Snapshot?["round"]?.GetValue<int>() ?? -1)
                + " phase=" + (state.Snapshot?["phase"]?.GetValue<string>() ?? "?")
                + " active=" + (state.Snapshot?["activePlayer"]?.GetValue<int>() ?? -1)
                + " waiting=" + (bridge != null && bridge.WaitingForAnswer)
                + " queue=" + (bridge != null ? bridge.QueueCount : -1)
                + " pendingPrompt=" + (state.PendingPrompt?["t"]?.GetValue<string>() ?? "없음")
                + " guestPhase=" + (lastGuestState?["phase"]?.GetValue<string>() ?? "?")
                + " pending=" + (state.Snapshot?["pending"]?.ToJsonString() ?? "?")
                + " hostPrompt=" + (presenter.LastPrompt?.ToJsonString() ?? "없음")
                + " guestPrompt=" + (lastGuestPrompt?.ToJsonString() ?? "없음"));

            // 재시작 동의 — 게스트 요청(릴레이 restart) → PC 호스트 동의(로컬 프레임) → 새 판.
            Frame(guestConn.Id, "restart", new JsonObject { ["decision"] = "request", ["requestId"] = "r-pc-1" });
            bool restartAsked = WaitFor(() =>
                state.Overlay != null && state.Overlay.RestartState == "asked", 25000);
            Check(restartAsked, "W-1 게스트 재시작 요청이 PC 호스트 화면에 표시");
            state.AcceptRestart();
            bool restarted = WaitFor(() =>
                state.Snapshot != null && state.Snapshot["round"] != null
                && state.Snapshot["round"].GetValue<int>() == 1
                && lastGuestState != null && lastGuestState["round"] != null
                && lastGuestState["round"].GetValue<int>() == 1
                && bridge != null && !bridge.WaitingForAnswer && bridge.QueueCount == 0, 60000);
            Check(restarted, "W-1 재시작 동의 후 새 판(라운드 1) 양쪽 방송");
        }

        /// <summary>MultiHostUi.MultiHostPresenter 와 같은 분기(자동 응답 포함).</summary>
        private sealed class PcHostPresenter : IWebPresenter
        {
            public MultiLobbyState State;
            public EngineBridge Bridge;
            public JsonObject LastPrompt;
            public PcHostPresenter(MultiLobbyState state) { State = state; }

            public void Post(string json)
            {
                JsonObject o = JsonNode.Parse(json) as JsonObject;
                if (o == null || State == null) return;
                string t = o["t"]?.GetValue<string>() ?? "";
                if (t == "snapshot") { State.ApplyLocalHostSnapshot(o); return; }
                if (t == "prompt" || t == "pay" || o["boostId"] != null)
                {
                    LastPrompt = o;
                    State.ApplyLocalHostPrompt(o);
                    // 본인 창 자동 응답 — 실제 PC에서는 보드 화면 버튼이 이 명령을 보낸다.
                    if (t == "prompt")
                        AnswerPrompt(o, a => State.SendGuestCmd("answer",
                            new JsonObject { ["id"] = a["id"].DeepClone(), ["index"] = a["index"].DeepClone() }));
                    else if (t == "pay")
                        State.SendGuestCmd("payAuto", new JsonObject { ["id"] = o["id"].DeepClone() });
                    else
                        State.SendGuestCmd("boostAck", new JsonObject { ["id"] = o["boostId"].DeepClone() });
                    return;
                }
                if (t == "multi" && (o["kind"]?.GetValue<string>() ?? "") == "frame")
                {
                    var frame = o["frame"] as JsonObject;
                    if (frame != null)
                        State.ApplyLocalHostFrame(frame["type"]?.GetValue<string>() ?? "", frame["payload"] as JsonObject);
                }
            }
        }
    }
}
