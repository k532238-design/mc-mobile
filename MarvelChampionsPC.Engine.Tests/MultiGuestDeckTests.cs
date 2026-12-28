using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Mobile.Bridge;
using MarvelChampionsPC.Multi;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// W-4(2026-12-28) 게스트 저장 덱 적용 헤드리스 테스트.
    /// PC 게스트가 저장 덱 본문(deckJson)을 릴레이 setup action 으로 보내고,
    /// PC 호스트 셋업이 호스트 기기에 없는 경로도 본문으로 받아 시작 요청
    /// guestDeckJson 으로 넘기는지 본다. 실행: --multi-host
    /// </summary>
    public static partial class Program
    {
        private sealed class CaptureRelay : IMultiRelay
        {
            public readonly List<KeyValuePair<string, JsonObject>> Sent = new List<KeyValuePair<string, JsonObject>>();
            public event Action<string, JsonObject> OutboxSent;
            public MultiSendResult Send(string type, JsonObject payload)
            {
                Sent.Add(new KeyValuePair<string, JsonObject>(type, payload));
                OutboxSent?.Invoke(type, payload);
                return MultiSendResult.Sent;
            }
            public void FlushOutbox() { }
            public void OpenConn(string kind, string roomId, string version, string seatToken) { }
            public void AttachSession(string roomId, string version, string seatToken) { }
            public void CloseRelay() { }
            public void DeleteRoom(string code, string seatToken) { }
            public bool Ping() { return true; }
        }

        /// <summary>캡틴 마블 프리콘에서 고유 15장을 뺀 유효한 게스트 덱 JSON.</summary>
        private static JsonObject GuestDeckJsonObject(string name)
        {
            HeroDeckInfo info = CardDatabase.HeroDeck("captain-marvel");
            var cards = new JsonArray();
            foreach (var gr in CardDatabase.DeckCards(info.Deck)
                         .Where(c => CardDatabase.Get(c).Faction != Faction.Hero)
                         .GroupBy(c => c))
                cards.Add(new JsonObject { ["code"] = gr.Key, ["n"] = gr.Count() });
            return new JsonObject { ["name"] = name, ["hero"] = "captain-marvel", ["cards"] = cards };
        }

        private static void MultiGuestDeck_20261228()
        {
            Section("W-4 게스트 저장 덱 — 본문 전송·호스트 수신·시작 요청 주입");
            JsonObject deckJson = GuestDeckJsonObject("게스트 저장 덱");
            DeckCheck strict = DeckStore.ParseGuestDeckJson(deckJson.ToJsonString(), out _, "captain-marvel");
            Check(strict.Valid && strict.Total == 40, "W-4 시험 덱 JSON 엄격 검증 통과(40장)",
                string.Join(" / ", strict.Problems));

            // ── 순수 규칙: 호스트 카탈로그에 없는 게스트 덱 경로도 본문이 있으면 받는다
            MultiCatalog hostCat = PcHostCatalog();
            var setup = new MultiSetup { ScenarioKey = "rhino", Difficulty = "normal", Module = "bomb_scare" };
            setup.Seats[0].HeroKey = "spider-man";
            setup.Seats[1].HeroKey = "captain-marvel";
            var guestCtx = new MultiSetupCtx { Seat = 1, Role = "guest", Catalog = hostCat, SkipUnlock = true };

            MultiSetupResult noJson = MultiSetupRules.Apply(setup,
                new MultiSetupEvent { T = "setup.deck", Path = "guest-pc/deck.json" }, guestCtx);
            Check(!noJson.Ok, "W-4 본문 없는 남의 덱 경로는 거절(기존 동작)");

            MultiSetupResult withJson = MultiSetupRules.Apply(setup,
                new MultiSetupEvent { T = "setup.deck", Path = "guest-pc/deck.json", DeckJson = J.Clone(deckJson) }, guestCtx);
            Check(withJson.Ok && withJson.Setup.Seats[1].DeckPath == "guest-pc/deck.json"
                && withJson.Setup.Seats[1].DeckJson != null,
                "W-4 본문 있는 게스트 저장 덱은 호스트 셋업에 들어간다", withJson.Error);

            JsonObject wrongHero = J.Clone(deckJson);
            wrongHero["hero"] = "spider-man";
            MultiSetupResult mismatch = MultiSetupRules.Apply(setup,
                new MultiSetupEvent { T = "setup.deck", Path = "guest-pc/deck.json", DeckJson = wrongHero }, guestCtx);
            Check(!mismatch.Ok, "W-4 덱 영웅이 선택 영웅과 다르면 거절");

            // 추천 기본 덱으로 되돌리면 본문도 지워진다
            MultiSetupResult cleared = MultiSetupRules.Apply(withJson.Setup,
                new MultiSetupEvent { T = "setup.deck", Path = "" }, guestCtx);
            Check(cleared.Ok && cleared.Setup.Seats[1].DeckPath == "" && cleared.Setup.Seats[1].DeckJson == null,
                "W-4 추천 기본 덱 선택 시 게스트 덱 본문 초기화");

            // 영웅을 바꾸면 본문도 지워진다(다른 영웅 덱이 남지 않게)
            hostCat.Heroes.Add(new MultiHero { Key = "iron-man", Ko = "아이언맨", Unlocked = true });
            MultiSetupResult heroSwap = MultiSetupRules.Apply(withJson.Setup,
                new MultiSetupEvent { T = "setup.hero", Key = "iron-man" },
                new MultiSetupCtx { Seat = 1, Role = "guest", Catalog = hostCat, SkipUnlock = true });
            Check(heroSwap.Ok && heroSwap.Setup.Seats[1].DeckJson == null && heroSwap.Setup.Seats[1].DeckPath == "",
                "W-4 영웅 변경 시 게스트 덱 본문 초기화");

            // ── 시작 요청: guestDeckJson 으로 실려 엔진 엄격 검증·주입 경로를 탄다
            withJson.Setup.Seats[1].Ready = true;
            JsonObject req = MultiLobbyState.HostStartRequest(withJson.Setup.ToJson());
            JsonObject sentDeck = req != null ? req["guestDeckJson"] as JsonObject : null;
            Check(sentDeck != null && (sentDeck["name"]?.GetValue<string>() ?? "") == "게스트 저장 덱"
                && (sentDeck["cards"] as JsonArray) != null && (sentDeck["cards"] as JsonArray).Count > 0,
                "W-4 시작 요청에 guestDeckJson 본문이 실린다");
            Check(req != null && (req["decks"] as JsonArray) != null
                && (req["decks"] as JsonArray)[1].GetValue<string>() == "guest-pc/deck.json",
                "W-4 시작 요청 decks[1] 은 게스트 경로 그대로(본문이 우선)");

            // 로비 스냅샷 왕복(호스트 → 게스트)에서도 본문이 유지된다
            MultiSetup roundTrip = MultiSetup.FromJson(withJson.Setup.ToJson());
            Check(roundTrip != null && roundTrip.Seats[1].DeckJson != null
                && (roundTrip.Seats[1].DeckJson["hero"]?.GetValue<string>() ?? "") == "captain-marvel",
                "W-4 로비 스냅샷 왕복에서 게스트 덱 본문 유지");

            // ── PC 게스트 송신: 저장 덱을 고르면 setup action 에 deckJson 이 함께 간다
            MultiCatalog guestCat = PcHostCatalog();
            guestCat.Decks.Add(new MultiDeck
            {
                Path = "guest-pc/deck.json", HeroKey = "captain-marvel",
                Name = "게스트 저장 덱", DeckJson = J.Clone(deckJson),
            });
            var capture = new CaptureRelay();
            var guest = new MultiLobbyState(capture, guestCat);
            guest.UiOpenMulti();
            guest.UiJoinOpen();
            guest.UiJoinInput("ABCD");
            guest.UiJoin();
            guest.OnFrame(new RelayFrame
            {
                Type = MultiMsg.Welcome,
                Payload = new JsonObject { ["role"] = "guest", ["seat"] = 1, ["roomId"] = "ABCD", ["version"] = AppVersion.Display },
            });
            var lobbySetup = new MultiSetup { ScenarioKey = "rhino", Difficulty = "normal", Module = "bomb_scare" };
            lobbySetup.Seats[0].HeroKey = "spider-man";
            guest.OnFrame(new RelayFrame
            {
                Type = MultiMsg.Snapshot,
                Payload = new JsonObject { ["kind"] = "lobby", ["setup"] = lobbySetup.ToJson() },
            });
            MultiSetupResult heroRes = guest.SetupHero("captain-marvel");
            MultiSetupResult deckRes = guest.SetupDeck("guest-pc/deck.json");
            JsonObject deckAction = capture.Sent
                .Where(kv => kv.Key == MultiMsg.Action && (kv.Value["type"]?.GetValue<string>() ?? "") == "deck")
                .Select(kv => kv.Value).LastOrDefault();
            Check(heroRes.Ok && deckRes.Ok && deckAction != null
                && (deckAction["path"]?.GetValue<string>() ?? "") == "guest-pc/deck.json"
                && deckAction["deckJson"] is JsonObject sentJson
                && (sentJson["hero"]?.GetValue<string>() ?? "") == "captain-marvel"
                && (sentJson["cards"] as JsonArray) != null && (sentJson["cards"] as JsonArray).Count > 0,
                "W-4 PC 게스트가 저장 덱 본문을 릴레이 setup action 으로 보낸다",
                deckAction != null ? deckAction.ToJsonString() : "deck action 없음");

            // 추천 기본 덱으로 되돌리면 deckJson:null 을 보내 호스트 쪽 본문을 지운다
            guest.SetupDeck("");
            JsonObject clearAction = capture.Sent
                .Where(kv => kv.Key == MultiMsg.Action && (kv.Value["type"]?.GetValue<string>() ?? "") == "deck")
                .Select(kv => kv.Value).LastOrDefault();
            Check(clearAction != null && clearAction.ContainsKey("deckJson") && clearAction["deckJson"] == null,
                "W-4 PC 게스트 추천 기본 덱 선택 시 deckJson:null 전송");

            // ── 잘못된 게스트 덱은 시작 때 엄격 검증에서 거절된다(조용히 기본 덱으로 안 감)
            var web = new HostWeb();
            var bridge = new EngineBridge(web);
            JsonObject badReq = J.Clone(req);
            JsonObject badDeck = J.Clone(deckJson);
            (badDeck["cards"] as JsonArray).Add(new JsonObject { ["code"] = "99999", ["n"] = 1 });
            badReq["guestDeckJson"] = badDeck;
            bridge.SendCommand(badReq.ToJsonString());
            bool startFailed = WaitFor(() =>
            {
                lock (web.Msgs)
                    return web.Msgs.Any(m => (m["t"]?.GetValue<string>() ?? "") == "startFail");
            }, 15000);
            Check(startFailed, "W-4 알 수 없는 카드가 든 게스트 덱은 시작 거절(startFail)");
        }
    }
}
