using System.Collections.Generic;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Multi;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// W-12·W-13(2026-12-28) PC 캠페인 UI 복원 + stage:"deck" 헤드리스 테스트.
    /// 모바일 multi-lobby.js 의 setup.campaign·campStageText·help 정규화와 같은 규칙인지 본다.
    /// 실행: --multi-host (기존 묶음 뒤에 이어서 돈다)
    /// </summary>
    public static partial class Program
    {
        private static MultiCatalog CampaignPcCatalog()
        {
            var d = new MultiCatalog();
            d.Heroes.Add(new MultiHero { Key = "spider-man", Ko = "스파이더맨", Unlocked = true });
            d.Heroes.Add(new MultiHero { Key = "captain-marvel", Ko = "캡틴 마블", Unlocked = true });
            d.Modules.Add(new MultiModule { Key = "bomb_scare", Ko = "폭탄 소동", Unlocked = true });
            d.Scenarios.Add(new MultiScenario
            {
                Key = "rhino", Ko = "라이노", Pack = "core", PackName = "코어", Open = true,
                Recommend = "bomb_scare", Mods = new List<string> { "bomb_scare" },
                Difficulties = new List<string> { "normal", "expert" },
            });
            d.Scenarios.Add(new MultiScenario
            {
                Key = "crossbones", Ko = "크로스본즈", Pack = "redskull", PackName = "레드 스컬의 부상",
                Open = true, Campaign = true, Order = 1, CampKey = "redskull",
                Recommend = "bomb_scare", Mods = new List<string> { "bomb_scare" },
                CampHeroes = new List<string> { "spider-man", "captain-marvel" },
                Difficulties = new List<string> { "normal", "expert" },
            });
            d.Scenarios.Add(new MultiScenario
            {
                Key = "absorbing_man", Ko = "앱소빙맨", Pack = "redskull", PackName = "레드 스컬의 부상",
                Open = true, Campaign = true, Order = 2, CampKey = "redskull",
                Recommend = "bomb_scare", Mods = new List<string> { "bomb_scare" },
                Difficulties = new List<string> { "normal", "expert" },
            });
            return d;
        }

        private static void MultiCampaignPc_20261228()
        {
            Section("W-12·W-13 PC 캠페인 토글·stage deck·help 정규화");
            MultiCatalog d = CampaignPcCatalog();
            MultiSetup st = MultiSetupRules.CreateHostSetup(d, "spider-man");
            Check(st.ScenarioKey == "rhino" && !st.Campaign, "W-12 첫 셋업은 보통 시나리오·캠페인 꺼짐");
            Check(J.Str(st.ToJson(), "stage") == "deck", "W-13 PC 호스트 로비 스냅샷 stage:deck");
            Check(!J.Bool(st.ToJson(), "campaign"), "W-12 로비 스냅샷 campaign:false 실림");

            var hostCtx = new MultiSetupCtx { Seat = 0, Role = "host", Catalog = d };
            MultiSetupResult on = MultiSetupRules.Apply(st,
                new MultiSetupEvent { T = "setup.campaign", V = true }, hostCtx);
            Check(on.Ok && on.Setup.Campaign && on.Setup.ScenarioKey == "crossbones",
                "W-12 setup.campaign 켜면 캠페인 시나리오로 좁혀진다");
            Check(on.Setup.CampHeroAuto[0] == "spider-man" && on.Setup.CampHeroAuto[1] == "captain-marvel",
                "W-12 캠페인 자동 영웅 채움");
            Check(J.Bool(on.Setup.ToJson(), "campaign") && J.Str(on.Setup.ToJson(), "stage") == "deck",
                "W-12·W-13 캠페인 스냅샷 campaign:true · stage:deck");
            Check(MultiSetupRules.CampStageText(on.Setup, d.ScenarioOf("crossbones"), d) == "레드 스컬의 부상 · 1/2",
                "W-12 CampStageText 스테이지 문구",
                MultiSetupRules.CampStageText(on.Setup, d.ScenarioOf("crossbones"), d));

            MultiSetup round = MultiSetup.FromJson(on.Setup.ToJson());
            Check(round.Campaign && round.Stage == "deck", "W-12 campaign·stage 왕복 유지");

            MultiSetupResult same = MultiSetupRules.Apply(on.Setup,
                new MultiSetupEvent { T = "setup.campaign", V = true }, hostCtx);
            Check(!same.Ok && same.Error == "SAME", "W-12 같은 캠페인 상태 토글은 SAME");

            MultiSetupResult off = MultiSetupRules.Apply(on.Setup,
                new MultiSetupEvent { T = "setup.campaign", V = false }, hostCtx);
            Check(off.Ok && !off.Setup.Campaign && off.Setup.CampHeroAuto[0] == "" && off.Setup.CampHeroes.Count == 0,
                "W-12 setup.campaign 끄면 자동 영웅 잠금 해제");

            var guestCtx = new MultiSetupCtx { Seat = 1, Role = "guest", Catalog = d };
            MultiSetupResult guestTry = MultiSetupRules.Apply(st,
                new MultiSetupEvent { T = "setup.campaign", V = true }, guestCtx);
            Check(!guestTry.Ok && guestTry.Error == "NOT_ALLOWED", "W-12 캠페인 토글은 방장만");

            // 캠페인 시나리오를 직접 골라도 캠페인 모드가 켜진다(모바일 applyScenarioDefaults)
            MultiSetupResult pick = MultiSetupRules.Apply(st,
                new MultiSetupEvent { T = "setup.scenario", Key = "absorbing_man" }, hostCtx);
            Check(pick.Ok && pick.Setup.Campaign, "W-12 캠페인 시나리오 선택 시 캠페인 모드 켜짐");
            MultiSetupResult back = MultiSetupRules.Apply(pick.Setup,
                new MultiSetupEvent { T = "setup.scenario", Key = "rhino" }, hostCtx);
            Check(back.Ok && !back.Setup.Campaign, "W-12 보통 시나리오 선택 시 캠페인 모드 꺼짐");

            Check(MultiSetupRules.CampaignKeepLabel == "캠페인 추가 카드 유지"
                && MultiSetupRules.CampaignRestartLabel == "현재 스테이지 재시작"
                && MultiSetupRules.RestartLabel(true) == "현재 스테이지 재시작"
                && MultiSetupRules.RestartLabel(false) == "재시작",
                "W-12 유지·재시작 라벨 문구");
            Check(MultiSetupRules.HelpStageOf("returned") == "resolved"
                && MultiSetupRules.HelpStageOf("helperTurn") == "helperTurn"
                && MultiSetupRules.HelpStageOf("") == "idle"
                && MultiSetupRules.NormalizeHelpResult("some") == "some"
                && MultiSetupRules.NormalizeHelpResult("bogus") == "",
                "W-12 HelpStageOf·NormalizeHelpResult 정규화");
        }
    }
}
