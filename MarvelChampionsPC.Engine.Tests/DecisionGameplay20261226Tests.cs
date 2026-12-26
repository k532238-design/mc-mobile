using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 결정 사안 게임플레이 (2026-12-26) — 4 호프·롱샷 개수 밖 추가 ·
    /// 7 세이버투스/와이드어웨이크 난이도 권고 · 9 시니스터 식스 매복 위협 조건 ·
    /// 10 더 후드 전체 풀 7종·무작위 조우 덱행 · 11 타워 디펜스 셋업 피해 ·
    /// 19 스트라이프 익스퍼트 캠페인 체력 이월(회복 비용 뒷면 조우 카드 1장).
    /// </summary>
    public static partial class Program
    {
        private static Game DecisionSetup(StubUi ui, GameSetup setup, int seed)
        {
            var g = new Game(ui, seed);
            g.NewGame(setup);
            return g;
        }

        private static void DecisionGameplay20261226(StubUi ui)
        {
            Section("결정 사안 게임플레이 4·7·9·10·11·19 (2026-12-26)");
            var prevChooser = ui.Chooser;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── 4. 호프·롱샷 개수 밖 추가 (일반 시나리오: 요구 모듈러 1종 + 추가 2종)
            var extraSetup = new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            extraSetup.ExtraModules = new List<string> { "hope_summers", "longshot" };
            Game rhino = DecisionSetup(ui, extraSetup, 4101);
            Check(rhino.Setup.ModuleKey == "bomb_scare",
                "결정4 요구 모듈러는 그대로 폭탄 소동", rhino.Setup.ModuleKey);
            Check(rhino.AllPlay.Any(c => c.Def != null && c.Def.Code == "40130"),
                "결정4 호프 서머스 셋업으로 플레이 영역에 등장");
            Check(rhino.EncounterDeck.Any(c => c.Def != null && c.Def.Code == "39071"),
                "결정4 롱샷 카드가 조우 덱에 추가됨");
            Check(rhino.EncounterDeck.Any(c => c.Def != null && c.Def.Code == "40131"),
                "결정4 호프 세트 나머지 카드도 조우 덱에 추가됨");

            // ── 4. 마고그에서도 롱샷 추가 (장르 1종 요구 + 롱샷 개수 밖)
            var magogSetup = new GameSetup("magog", Difficulty.Normal, "", "spider-man");
            magogSetup.MultiModules = new List<string> { "crime" };
            magogSetup.ExtraModules = new List<string> { "longshot" };
            Game magog = DecisionSetup(ui, magogSetup, 4102);
            Check(magog.W66Modules.Count == 1 && magog.W66Modules[0] == "crime",
                "결정4 마고그 장르 모듈러 1종 유지", string.Join(",", magog.W66Modules));
            Check(magog.EncounterDeck.Any(c => c.Def != null && c.Def.Code == "39071"),
                "결정4 마고그 조우 덱에 롱샷 추가됨");

            // ── 4. 고정 구성 시나리오에서도 추가 가능, 이미 든 세트는 중복 없음
            var fixedSetup = new GameSetup("tower_defense", Difficulty.Normal, "armies_of_titan", "spider-man");
            fixedSetup.ExtraModules = new List<string> { "longshot", "hope_summers", "hope_summers" };
            Game towerExtra = DecisionSetup(ui, fixedSetup, 4103);
            Check(towerExtra.EncounterDeck.Count(c => c.Def != null && c.Def.Code == "39071") == 1,
                "결정4 고정 구성 + 롱샷 1장만 추가");
            Check(towerExtra.AllPlay.Count(c => c.Def != null && c.Def.Code == "40130") == 1,
                "결정4 호프 중복 입력에도 1명만 등장");

            // ── 7. 세이버투스 켈리 시작 피해 표준 1·전문가 2
            Game saberN = NewSetup(ui, "sabretooth", Difficulty.Normal, "brotherhood", "colossus", 4104);
            Check(saberN.W6RobertKelly != null && saberN.W6RobertKelly.Damage == 1,
                "결정7 표준 켈리 시작 피해 1",
                saberN.W6RobertKelly == null ? "null" : saberN.W6RobertKelly.Damage.ToString());
            Game saberE = NewSetup(ui, "sabretooth", Difficulty.Expert, "brotherhood", "colossus", 4105);
            Check(saberE.W6RobertKelly != null && saberE.W6RobertKelly.Damage == 2,
                "결정7 전문가 켈리 시작 피해 2",
                saberE.W6RobertKelly == null ? "null" : saberE.W6RobertKelly.Damage.ToString());

            // ── 7. 프로젝트 와이드어웨이크 무관용 작전 아래 뒷면 카드 표준 1·전문가 2
            Game wideN = NewSetup(ui, "project_wideawake", Difficulty.Normal, "sentinels", "colossus", 4106);
            Check(wideN.W6OperationZeroTolerance != null && wideN.W6OperationZeroTolerance.Counters == 1,
                "결정7 표준 무관용 작전 아래 뒷면 카드 1장",
                wideN.W6OperationZeroTolerance == null ? "null" : wideN.W6OperationZeroTolerance.Counters.ToString());
            Check(wideN.SetAside.Any(c => c.FaceDown),
                "결정7 뒷면 카드가 실제로 따로 놓임");
            Game wideE = NewSetup(ui, "project_wideawake", Difficulty.Expert, "sentinels", "colossus", 4107);
            Check(wideE.W6OperationZeroTolerance != null && wideE.W6OperationZeroTolerance.Counters == 2,
                "결정7 전문가 무관용 작전 아래 뒷면 카드 2장",
                wideE.W6OperationZeroTolerance == null ? "null" : wideE.W6OperationZeroTolerance.Counters.ToString());

            // ── 9. 시니스터 식스 전문가 매복 위협 2는 실제 배치 시에만
            Game six = NewSetup(ui, "sinister_six", Difficulty.Expert, "", "ironheart", 4108);
            Card light = six.SmLightAtTheEnd;
            int lightBefore = light != null ? light.Threat : -1;
            foreach (Card v in six.SetAside.Where(c => c.Def != null && c.Def.Kind == CardType.Villain).ToList())
                six.SetAside.Remove(v);
            Card placedNone = six.SmAmbush("결정9 테스트");
            Check(placedNone == null && light != null && light.Threat == lightBefore,
                "결정9 배치된 빌런이 없으면 끝의 빛 위협 그대로",
                $"{lightBefore}->{(light == null ? -1 : light.Threat)}");
            Game six2 = NewSetup(ui, "sinister_six", Difficulty.Expert, "", "ironheart", 4109);
            Card light2 = six2.SmLightAtTheEnd;
            int light2Before = light2 != null ? light2.Threat : -1;
            Card placed = six2.SmAmbush("결정9 테스트");
            Check(placed != null && light2 != null && light2.Threat == light2Before + 2,
                "결정9 빌런이 배치되면 끝의 빛 위협 +2",
                $"{light2Before}->{(light2 == null ? -1 : light2.Threat)}");

            // ── 10. 더 후드 전체 풀 7종 · 무작위 1종 조우 덱행 · 나머지 6종 따로 놓기
            var hoodPool = ModuleCatalog.HoodPool(CardDatabase.Modules);
            Check(hoodPool.All(m => ModuleCatalog.IsHoodEligible(m.Key)) &&
                  !hoodPool.Any(m => m.Key == "age_of_apocalypse" || m.Key == "prelates" ||
                                     m.Key == "overseer" || m.Key == "standard_ii" ||
                                     m.Key == "expert_ii" || m.Key == "hope_summers" ||
                                     m.Key == "longshot" || m.Key.StartsWith("standard_pvp")),
                "결정10 후드 풀에서 캠페인 전용·대체·추가 세트 제외",
                hoodPool.Count.ToString());
            Check(hoodPool.Count == CardDatabase.Modules.Count - 11,
                "결정10 후드 풀 = 전체 - 11종", hoodPool.Count.ToString());
            var hoodSetup = new GameSetup("the_hood", Difficulty.Normal, "", "spider-man");
            hoodSetup.HoodModules = new List<string>
            {
                "bomb_scare", "masters_of_evil", "hydra_patrol", "sinister_assault",
                "beasty_boys", "brothers_grimm", "crossfire_crew"
            };
            hoodSetup.ExtraModules = new List<string> { "longshot", "hope_summers" };
            Game hood = DecisionSetup(ui, hoodSetup, 4110);
            Check(hood.HoodChosenSets.Count == 7 && hood.HoodSetAsideSets.Count == 6,
                "결정10 고른 7종 중 6종 따로 놓기",
                $"{hood.HoodChosenSets.Count}/{hood.HoodSetAsideSets.Count}");
            Check(hood.HoodChosenSets.Contains(hood.Setup.ModuleKey) &&
                  !hood.HoodSetAsideSets.Contains(hood.Setup.ModuleKey),
                "결정10 조우 덱행 1종은 고른 7종 중 하나", hood.Setup.ModuleKey);
            Check(!hood.HoodChosenSets.Contains("longshot") && !hood.HoodChosenSets.Contains("hope_summers"),
                "결정10 호프·롱샷은 7종 안에 들어가지 않음");
            Check(hood.EncounterDeck.Any(c => c.Def != null && c.Def.Code == "39071") &&
                  hood.AllPlay.Any(c => c.Def != null && c.Def.Code == "40130"),
                "결정10 후드에서도 호프·롱샷은 개수 밖으로 추가됨");
            // 9종을 넣어도 7종만 쓴다
            var hood9 = new GameSetup("the_hood", Difficulty.Normal, "", "spider-man");
            hood9.HoodModules = new List<string>(Game.HoodModularSets);
            Game hoodNine = DecisionSetup(ui, hood9, 4111);
            Check(hoodNine.HoodChosenSets.Count == 7 && hoodNine.HoodSetAsideSets.Count == 6,
                "결정10 9종 전부 선택은 없고 7종만 사용",
                $"{hoodNine.HoodChosenSets.Count}/{hoodNine.HoodSetAsideSets.Count}");
            // 선택이 없으면 전체 풀에서 무작위 7종
            Game hoodRandom = NewSetup(ui, "the_hood", Difficulty.Normal, "", "spider-man", 4112);
            Check(hoodRandom.HoodChosenSets.Count == 7 &&
                  hoodRandom.HoodChosenSets.All(k => ModuleCatalog.IsHoodEligible(k)),
                "결정10 무선택 시 전체 풀에서 무작위 7종",
                string.Join(",", hoodRandom.HoodChosenSets));

            // ── 11. 타워 디펜스 셋업 피해 영웅당 표준 1·전문가 2·히로익 3
            Check(Game.TdSetupDamagePerHero(Difficulty.Normal) == 1 &&
                  Game.TdSetupDamagePerHero(Difficulty.Expert) == 2 &&
                  Game.TdSetupDamagePerHero(Difficulty.Extreme) == 3,
                "결정11 셋업 피해 표준 1·전문가 2·히로익 3");
            ui.Chooser = p => -1;   // 블랙 오더 포위병 교전 선택으로 타워 피해가 더 붙지 않게
            Game towerN = NewSetup(ui, "tower_defense", Difficulty.Normal, "armies_of_titan", "spider-man", 4113);
            Check(towerN.TdTower != null && towerN.TdTower.Damage == 1,
                "결정11 표준 타워 셋업 피해 1 (1인)",
                towerN.TdTower == null ? "null" : towerN.TdTower.Damage.ToString());
            Game towerE = NewSetup(ui, "tower_defense", Difficulty.Expert, "armies_of_titan", "spider-man", 4114);
            Check(towerE.TdTower != null && towerE.TdTower.Damage == 2,
                "결정11 전문가 타워 셋업 피해 2 (1인)",
                towerE.TdTower == null ? "null" : towerE.TdTower.Damage.ToString());

            // ── 19. 스트라이프 익스퍼트 캠페인 체력 이월 + 회복 비용 뒷면 조우 카드 1장
            Game StryfeExpert(bool heal)
            {
                ui.Chooser = p => p.Title == "체력 회복 선택" ? (heal ? 0 : -1) : (p.Cancelable ? -1 : 0);
                var setup = new GameSetup("stryfe", Difficulty.Normal, "extreme_measures", "cable");
                var g = new Game(ui, 4115);
                g.Progress = new Progress(new ProgressData()) { AutoSave = false };
                foreach (string k in Progress.NeScenarioKeys)
                    g.Progress.Data.UnlockedScenarios.Add(k);
                g.Progress.Data.UnlockedHeroes.Add("cable");
                var camp = g.Progress.NeOf("cable");
                camp.Stage = 4;
                camp.ExpertCampaign = true;
                camp.PartyHp = new List<int> { 5 };
                g.NewGame(setup);
                return g;
            }
            Game stryfeKeep = StryfeExpert(false);
            int keepHp = stryfeKeep.Players[0].Identity.MaxHp - stryfeKeep.Players[0].Identity.Damage;
            int keepFacedown = stryfeKeep.Players[0].FacedownEncounters.Count;
            Check(keepHp == 5, "결정19 스트라이프 남은 체력 5로 시작", keepHp.ToString());
            Game stryfeHeal = StryfeExpert(true);
            int healHp = stryfeHeal.Players[0].Identity.MaxHp - stryfeHeal.Players[0].Identity.Damage;
            Check(healHp == stryfeHeal.Players[0].Identity.MaxHp,
                "결정19 비용을 내면 최대 체력까지 회복", healHp.ToString());
            Check(stryfeHeal.Players[0].FacedownEncounters.Count == keepFacedown + 1,
                "결정19 회복 비용은 뒷면 조우 카드 1장",
                $"{keepFacedown}->{stryfeHeal.Players[0].FacedownEncounters.Count}");

            ui.Chooser = prevChooser;
        }
    }
}
