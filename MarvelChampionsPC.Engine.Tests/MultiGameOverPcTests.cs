using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Multi;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-28 확정 — 멀티 종료 화면 [시나리오 선택]/[나가기] PC 반영 헤드리스 테스트.
    /// 게스트 종료 요약·배지는 삭제됐고, 시나리오 선택은 방 유지 + setup.stage:"scenario"
    /// 로비 스냅샷, 나가기는 타이틀로 간다. 실행: --multi-host
    /// </summary>
    public static partial class Program
    {
        private sealed class GameOverCaptureRelay : IMultiRelay
        {
            public List<KeyValuePair<string, JsonObject>> Sent = new List<KeyValuePair<string, JsonObject>>();
            public bool Closed;
            public string DeletedRoom = "";
            public event Action<string, JsonObject> OutboxSent;
            public MultiSendResult Send(string type, JsonObject payload)
            {
                Sent.Add(new KeyValuePair<string, JsonObject>(type, payload != null ? (JsonObject)payload.DeepClone() : new JsonObject()));
                OutboxSent?.Invoke(type, payload);
                return MultiSendResult.Sent;
            }
            public void FlushOutbox() { }
            public void OpenConn(string kind, string roomId, string version, string seatToken) { }
            public void AttachSession(string roomId, string version, string seatToken) { }
            public void CloseRelay() { Closed = true; }
            public void DeleteRoom(string code, string seatToken) { DeletedRoom = code; }
            public bool Ping() { return true; }
            public JsonObject LastLobbySetup()
            {
                for (int i = Sent.Count - 1; i >= 0; i--)
                    if (Sent[i].Key == MultiMsg.Snapshot && J.Str(Sent[i].Value, "kind") == "lobby")
                        return J.Obj(Sent[i].Value, "setup");
                return null;
            }
        }

        private static JsonObject GameOverSnap(string role, int viewer, bool over)
        {
            return new JsonObject
            {
                ["kind"] = "state",
                ["state"] = new JsonObject
                {
                    ["gameOver"] = over,
                    ["win"] = true,
                    ["net"] = new JsonObject { ["role"] = role, ["peerOnline"] = true },
                    ["viewer"] = new JsonObject { ["index"] = viewer },
                },
            };
        }

        private static void MultiGameOverPc_20261228()
        {
            Section("종료 화면 확정 — [시나리오 선택] 방 유지·stage scenario / [나가기] 타이틀");

            // ── PC 호스트: 종료 → 시나리오 선택 → 로비 스냅샷(stage scenario) → 다음(deck) → 새 판 → 나가기(타이틀)
            var relay = new GameOverCaptureRelay();
            var host = new MultiLobbyState(relay, PcHostCatalog());
            host.UiOpenMulti();
            host.UiCreate();
            host.OnFrame(new RelayFrame { Type = MultiMsg.Created, Payload = new JsonObject { ["roomId"] = "ABCD", ["seatToken"] = "tok" } });
            host.OnFrame(new RelayFrame
            {
                Type = MultiMsg.Seat,
                Payload = new JsonObject
                {
                    ["changedSeat"] = 1, ["connected"] = true,
                    ["seats"] = new JsonArray(
                        new JsonObject { ["seat"] = 0, ["role"] = "host", ["connected"] = true, ["occupied"] = true },
                        new JsonObject { ["seat"] = 1, ["role"] = "guest", ["connected"] = true, ["occupied"] = true }),
                },
            });
            Check(host.Phase == MultiLobbyState.PhaseRoom && host.Setup != null, "호스트 방 입장·셋업 생성", host.Phase);
            host.Setup.Seats[1].HeroKey = "captain-marvel";   // 게스트가 고른 영웅(실제 판 종료 시점 상태)
            host.OnFrame(new RelayFrame { Type = MultiMsg.Snapshot, Payload = GameOverSnap("host", 0, false) });
            host.OnFrame(new RelayFrame { Type = MultiMsg.Snapshot, Payload = GameOverSnap("host", 0, true) });
            Check(host.Phase == MultiLobbyState.PhaseEnded, "호스트 종료 화면(ended)", host.Phase);

            relay.Sent.Clear();
            host.UiSelectScenario();
            JsonObject lobby = relay.LastLobbySetup();
            Check(host.Phase == MultiLobbyState.PhaseRoom && host.RoomId == "ABCD", "시나리오 선택: 방 유지·room 복귀", host.Phase + "/" + host.RoomId);
            Check(host.Setup != null && host.Setup.Stage == "scenario", "시나리오 선택: setup.stage scenario");
            Check(lobby != null && J.Str(lobby, "stage") == "scenario", "시나리오 선택: 로비 스냅샷 stage scenario 전송");
            Check(host.AwaitStart && host.Snapshot == null, "시나리오 선택: 새 판 대기·옛 스냅샷 정리");

            host.OnFrame(new RelayFrame { Type = MultiMsg.Snapshot, Payload = GameOverSnap("host", 0, true) });
            Check(host.Phase == MultiLobbyState.PhaseRoom && host.Snapshot == null, "늦게 온 옛 판 종료 스냅샷 무시");

            relay.Sent.Clear();
            MultiSetupResult next = host.SetupStage("deck");
            lobby = relay.LastLobbySetup();
            Check(next.Ok && lobby != null && J.Str(lobby, "stage") == "deck", "다음: setup.stage deck 로비 스냅샷 전송");

            host.OnFrame(new RelayFrame { Type = MultiMsg.Snapshot, Payload = GameOverSnap("host", 0, false) });
            Check(host.Phase == MultiLobbyState.PhasePlaying && !host.AwaitStart, "새 판 스냅샷: playing 복귀");
            host.OnFrame(new RelayFrame { Type = MultiMsg.Snapshot, Payload = GameOverSnap("host", 0, true) });
            Check(host.Phase == MultiLobbyState.PhaseEnded, "새 판 종료: ended");
            host.UiLeaveRoomToTitle();
            Check(host.Phase == MultiLobbyState.PhaseTitle && relay.Closed && relay.DeletedRoom == "ABCD",
                "나가기: 방 나가기 → 타이틀", host.Phase);

            // ── PC 게스트: 호스트가 먼저 시나리오 선택 → 로비 스냅샷으로 종료 화면에서 합류
            var grelay = new GameOverCaptureRelay();
            var guest = new MultiLobbyState(grelay, PcHostCatalog());
            guest.UiOpenMulti();
            guest.UiJoinOpen();
            guest.UiJoinInput("ABCD");
            guest.UiJoin();
            guest.OnFrame(new RelayFrame
            {
                Type = MultiMsg.Welcome,
                Payload = new JsonObject { ["role"] = "guest", ["seat"] = 1, ["roomId"] = "ABCD", ["seatToken"] = "gtok" },
            });
            MultiSetup setup = MultiSetupRules.CreateHostSetup(PcHostCatalog(), "spider-man");
            guest.OnFrame(new RelayFrame
            {
                Type = MultiMsg.Snapshot,
                Payload = new JsonObject { ["kind"] = "lobby", ["setup"] = setup.ToJson() },
            });
            guest.OnFrame(new RelayFrame { Type = MultiMsg.Snapshot, Payload = GameOverSnap("guest", 1, false) });
            guest.OnFrame(new RelayFrame { Type = MultiMsg.Snapshot, Payload = GameOverSnap("guest", 1, true) });
            Check(guest.Phase == MultiLobbyState.PhaseEnded, "게스트 종료 화면(ended)", guest.Phase);

            setup.Stage = "scenario"; setup.Version++;
            guest.OnFrame(new RelayFrame
            {
                Type = MultiMsg.Snapshot,
                Payload = new JsonObject { ["kind"] = "lobby", ["setup"] = setup.ToJson() },
            });
            Check(guest.Phase == MultiLobbyState.PhaseRoom && guest.Setup != null && guest.Setup.Stage == "scenario"
                && guest.AwaitStart && guest.Snapshot == null,
                "게스트: 호스트 로비 스냅샷으로 셋업 합류", guest.Phase);
            guest.OnFrame(new RelayFrame { Type = MultiMsg.Snapshot, Payload = GameOverSnap("guest", 1, true) });
            Check(guest.Phase == MultiLobbyState.PhaseRoom, "게스트: 옛 판 종료 스냅샷 무시");

            // 게스트가 먼저 눌러도 방 유지 상태로 셋업 화면에 간다
            guest.OnFrame(new RelayFrame { Type = MultiMsg.Snapshot, Payload = GameOverSnap("guest", 1, false) });
            guest.OnFrame(new RelayFrame { Type = MultiMsg.Snapshot, Payload = GameOverSnap("guest", 1, true) });
            guest.UiSelectScenario();
            Check(guest.Phase == MultiLobbyState.PhaseRoom && guest.RoomId == "ABCD" && guest.Setup.Stage == "scenario",
                "게스트 먼저 시나리오 선택: 방 유지·셋업 화면", guest.Phase);
            guest.UiLeaveRoomToTitle();
            Check(guest.Phase == MultiLobbyState.PhaseTitle && grelay.Closed, "게스트 나가기: 타이틀", guest.Phase);
        }
    }
}
