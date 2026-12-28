using System;
using System.Linq;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Mobile.Bridge;
using MarvelChampionsPC.Multi;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// W-1(2026-12-28) — PC 호스트 게임 시작 연결.
    ///  · 방 화면 [게임 시작] → MultiLobbyState.OnStart → 이 파일이 모바일과 같은
    ///    호스트 엔진 브리지(EngineBridge)를 붙이고 cmd:"start" 를 보낸다.
    ///  · 게스트에게는 GuestNet 스냅샷·창(prompt/pay/부스트 확인)이 릴레이로 방송되고,
    ///    PC 본인 화면은 HostLocal 스냅샷을 게스트 보드 화면(GuestBoardView)으로 그린다.
    ///  · 게스트 action/help/restart 는 브리지로, 본인 명령·대납·재시작은 로컬 엔진으로 간다.
    ///  · 진행도·저장 덱은 PC 쪽(progress.json·DeckStore)을 그대로 쓴다(브리지 주입 지점).
    /// </summary>
    public sealed partial class MainWindow
    {
        private EngineBridge _multiHostBridge;
        private bool _multiHostPeerOnline = true;

        /// <summary>릴레이 클라이언트로 직접 보내는 호스트 전송(모바일 JsMultiTransport 자리).</summary>
        private sealed class RelayMultiTransport : IMultiTransport
        {
            private readonly RelayWsClient _client;
            public RelayMultiTransport(RelayWsClient client) { _client = client; }
            public void Send(string type, JsonObject payload)
            {
                if (_client == null) return;
                try { _client.Send(type, payload ?? new JsonObject()); } catch { }
            }
        }

        /// <summary>브리지 → PC 본인 화면. 엔진 스레드에서 불리므로 전부 UI 스레드로 마샬링한다.</summary>
        private sealed class MultiHostPresenter : IWebPresenter
        {
            private readonly MainWindow _win;
            public MultiHostPresenter(MainWindow win) { _win = win; }

            public void Post(string json)
            {
                if (string.IsNullOrEmpty(json)) return;
                JsonObject o;
                try { o = JsonNode.Parse(json) as JsonObject; } catch { return; }
                if (o == null) return;
                _win.DispatchMulti(() => _win.OnMultiHostBridgeMessage(o));
            }
        }

        private void WireMultiHostHooks()
        {
            _multiState.OnStart = setup => StartMultiHostGame(setup);
            _multiState.OnGuestAction = p =>
            {
                EngineBridge b = _multiHostBridge;
                if (b != null) { try { b.OnGuestAction(p); } catch { } }
            };
            _multiState.OnGuestFrame = (type, payload) =>
            {
                EngineBridge b = _multiHostBridge;
                if (b != null) { try { b.OnMultiFrame(type, payload, MultiHostState.GuestSeat); } catch { } }
            };
            _multiState.OnResync = p => MultiHostBridgeCommand(new JsonObject { ["cmd"] = "multiResync" });
            _multiState.OnHostReconnected = p => MultiHostBridgeCommand(new JsonObject { ["cmd"] = "multiResync" });
            _multiState.OnLocalHostCommand = cmd => MultiHostBridgeCommand(cmd);
            _multiState.OnLocalHostFrame = (type, payload) =>
            {
                EngineBridge b = _multiHostBridge;
                if (b != null) { try { b.OnMultiFrame(type, payload, MultiHostState.HostSeat); } catch { } }
            };
        }

        private void MultiHostBridgeCommand(JsonObject cmd)
        {
            EngineBridge b = _multiHostBridge;
            if (b == null || cmd == null) return;
            try { b.SendCommand(cmd.ToJsonString()); } catch { }
        }

        /// <summary>[게임 시작] — 호스트 세션을 붙이고 엔진을 시작한다(모바일 onStart 와 같은 순서).</summary>
        private void StartMultiHostGame(JsonObject setup)
        {
            JsonObject req = MultiLobbyState.HostStartRequest(setup);
            if (req == null)
            {
                _multiState.StartFailed("게임을 시작할 수 없습니다.");
                return;
            }
            StopMultiHostSession();
            var bridge = new EngineBridge(new MultiHostPresenter(this));
            // PC 진행도·덱을 그대로 쓴다 — 모바일 저장 위치로 갈라지지 않게 주입한다.
            if (_progress != null) bridge.SetHostProgress(_progress);
            bridge.ProgressSaver = p => ProgressStore.Save(p);
            bridge.DeckFinder = path =>
            {
                try { return DeckStore.List().FirstOrDefault(sd => sd != null && sd.Path == path); }
                catch { return null; }
            };
            _multiHostBridge = bridge;
            _multiHostPeerOnline = true;
            _multiState.SetLocalHost(true);
            bridge.AttachMultiHost(new RelayMultiTransport(_multiClient));
            bridge.SendCommand(req.ToJsonString());
        }

        /// <summary>방을 나가거나 메인 메뉴로 갈 때 호스트 엔진 세션을 정리한다.</summary>
        private void StopMultiHostSession()
        {
            EngineBridge b = _multiHostBridge;
            _multiHostBridge = null;
            if (_multiState != null) _multiState.SetLocalHost(false);
            if (b == null) return;
            try { b.AttachMultiHost(null); } catch { }
            try { b.SendCommand(new JsonObject { ["cmd"] = "quit" }.ToJsonString()); } catch { }
        }

        /// <summary>게스트 접속 상태가 바뀌면 브리지에 알려 스냅샷 net.peerOnline 을 맞춘다.</summary>
        private void SyncMultiHostPeer()
        {
            if (_multiHostBridge == null || _multiState == null || _multiState.Seats == null) return;
            MultiSeatInfo guest = _multiState.Seats.FirstOrDefault(s => s.Seat == 1);
            if (guest == null) return;
            bool online = guest.Connected;
            if (online == _multiHostPeerOnline) return;
            _multiHostPeerOnline = online;
            MultiHostBridgeCommand(new JsonObject { ["cmd"] = "multiPeer", ["online"] = online });
            if (online) MultiHostBridgeCommand(new JsonObject { ["cmd"] = "multiResync" });
        }

        private void OnMultiHostBridgeMessage(JsonObject o)
        {
            if (_multiState == null || o == null) return;
            string t = J.Str(o, "t");
            if (t == "snapshot")
            {
                // 본인 시점(HostLocal) 스냅샷 — PhaseStarting → PhasePlaying 전이는 상태 기계가 한다.
                _multiState.ApplyLocalHostSnapshot(o);
                return;
            }
            if (t == "prompt" || t == "pay" || J.HasNumber(o, "boostId"))
            {
                _multiState.ApplyLocalHostPrompt(o);
                return;
            }
            if (t == "multi" && J.Str(o, "kind") == "frame")
            {
                JsonObject frame = J.Obj(o, "frame");
                if (frame != null) _multiState.ApplyLocalHostFrame(J.Str(frame, "type"), J.Obj(frame, "payload"));
                return;
            }
            if (t == "startFail")
            {
                string message = J.Str(o, "message");
                StopMultiHostSession();
                _multiState.StartFailed(string.IsNullOrEmpty(message) ? "게임을 시작할 수 없습니다." : message);
                return;
            }
            if (t == "error")
            {
                string message = J.Str(o, "message");
                if (!string.IsNullOrEmpty(message)) ShowMultiToast(message.Split('\n')[0]);
                return;
            }
            // anim·sfx·gameover·multiWaiting·menu 등은 스냅샷/오버레이가 이미 표현한다.
        }
    }
}
