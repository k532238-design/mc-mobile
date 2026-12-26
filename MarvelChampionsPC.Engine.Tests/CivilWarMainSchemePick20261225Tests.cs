using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 시빌 워 메인 음모 선택(2026-12-25) — 같은 진영 1단계/2단계 각 4종에서 고른다.
    /// 선택이 없으면 리더별 사전 구성(추천) 그대로, 잘못된 진영·단계 코드는 무시한다.
    /// </summary>
    public static partial class Program
    {
        private static Game NewSetupMainScheme(StubUi ui, string scenario, string module,
            string stage1, string stage2, int seed = 56)
        {
            var g = new Game(ui, seed);
            var setup = new GameSetup(scenario, Difficulty.Normal, module, "spider-man")
            {
                MainSchemeStage1 = stage1,
                MainSchemeStage2 = stage2
            };
            g.NewGame(setup);
            return g;
        }

        private static void CivilWarMainSchemePick20261225(StubUi ui)
        {
            Section("시빌 워 메인 음모 선택 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => 0;

            // 변형 선택 — 아이언맨 + 국토 안보(56121b) + 돌이킬 수 없다(56124b).
            {
                Game g = NewSetupMainScheme(ui, "iron_man_leader", "mighty_avengers", "56121b", "56124b");
                Check(g.MainScheme.Def.Code == "56121b",
                    "아이언맨 변형 1단계 국토 안보로 시작", g.MainScheme.Def.Code);
                Check(g.MainStages.Count == 2 && g.MainStages[1].Code == "56124b"
                    && g.MainStages[1].Threat == 9 && g.MainStages[1].Esc == 1 && g.MainStages[1].Lose,
                    "아이언맨 변형 2단계 돌이킬 수 없다(위협 9·위험 증가 1·패배 단계)");
                Check(g.MainStages[0].Threat == 7 && g.MainStages[0].Esc == 1 && !g.MainStages[0].Lose,
                    "변형 1단계 위협 7·위험 증가 1");
            }

            // 변형 선택 — 캡틴 아메리카 + 잠적(56200b) + 게릴라전(56201b).
            {
                Game g = NewSetupMainScheme(ui, "captain_america_leader", "new_avengers", "56200b", "56201b");
                Check(g.MainScheme.Def.Code == "56200b",
                    "캡틴 아메리카 변형 1단계 잠적으로 시작", g.MainScheme.Def.Code);
                Check(g.MainStages.Count == 2 && g.MainStages[1].Code == "56201b"
                    && g.MainStages[1].Threat == 9 && g.MainStages[1].Lose,
                    "캡틴 아메리카 변형 2단계 게릴라전");
            }

            // 다른 리더의 추천 음모도 같은 진영이면 고를 수 있다(캡틴 마블 1단계 → 아이언맨).
            {
                Game g = NewSetupMainScheme(ui, "iron_man_leader", "mighty_avengers", "56096b", "56097b");
                Check(g.MainScheme.Def.Code == "56096b" && g.MainStages[1].Code == "56097b",
                    "같은 진영 다른 리더의 메인 음모 선택 가능");
            }

            // 선택 없음 — 기존 사전 구성 유지(리더 4명 전부).
            {
                Game g = NewSetup(ui, "iron_man_leader", Difficulty.Normal, "mighty_avengers", "spider-man", 56);
                Check(g.MainScheme.Def.Code == "56063b" && g.MainStages[1].Code == "56064b",
                    "선택 없으면 아이언맨 사전 구성 유지");
                Game g2 = NewSetup(ui, "captain_marvel_leader", Difficulty.Normal, "cape_killer", "spider-man", 56);
                Check(g2.MainScheme.Def.Code == "56096b" && g2.MainStages[1].Code == "56097b",
                    "선택 없으면 캡틴 마블 사전 구성 유지");
                Game g3 = NewSetup(ui, "captain_america_leader", Difficulty.Normal, "new_avengers", "spider-man", 56);
                Check(g3.MainScheme.Def.Code == "56141b" && g3.MainStages[1].Code == "56142b",
                    "선택 없으면 캡틴 아메리카 사전 구성 유지");
                Game g4 = NewSetup(ui, "spider_woman_leader", Difficulty.Normal, "spider_man_modular", "spider-man", 56);
                Check(g4.MainScheme.Def.Code == "56172b" && g4.MainStages[1].Code == "56173b",
                    "선택 없으면 스파이더우먼 사전 구성 유지");
            }

            // 잘못된 진영 코드 — 선택 전체 무시하고 사전 구성.
            {
                Game g = NewSetupMainScheme(ui, "iron_man_leader", "mighty_avengers", "56199b", "56124b");
                Check(g.MainScheme.Def.Code == "56063b" && g.MainStages[1].Code == "56064b",
                    "저항군 1단계를 등록찬성파 리더에 넣으면 무시하고 사전 구성");
            }

            // 잘못된 단계 코드(1단계 자리에 2단계) — 무시하고 사전 구성.
            {
                Game g = NewSetupMainScheme(ui, "captain_america_leader", "new_avengers", "56201b", "56200b");
                Check(g.MainScheme.Def.Code == "56141b" && g.MainStages[1].Code == "56142b",
                    "단계가 뒤바뀐 코드는 무시하고 사전 구성");
            }

            // 한쪽만 선택 — 고른 쪽만 바뀌고 나머지는 사전 구성.
            {
                Game g = NewSetupMainScheme(ui, "iron_man_leader", "mighty_avengers", "56122b", "");
                Check(g.MainScheme.Def.Code == "56122b" && g.MainStages[1].Code == "56064b",
                    "1단계만 고르면 2단계는 사전 구성 유지");
            }

            // 시나리오 원본 구성은 오염되지 않는다(다음 게임에 변형이 새지 않음).
            {
                var scenario = CardDatabase.Scenarios.First(s => s.Key == "iron_man_leader");
                Check(scenario.Main[0].Code == "56063b" && scenario.Main[1].Code == "56064b",
                    "변형 선택 뒤에도 시나리오 사전 구성 원본 유지");
            }

            // 카탈로그 — 진영별 목록과 유효성 판정.
            // 구간12 — 신서조이드 음모까지 진영마다 5종, 리더 6명 전부 선택 가능.
            {
                Check(CivilWarMainSchemes.Stage1Options("iron_man_leader").Length == 5
                    && CivilWarMainSchemes.Stage2Options("spider_woman_leader").Length == 5
                    && CivilWarMainSchemes.Stage1Options("she_hulk_leader").Length == 5
                    && CivilWarMainSchemes.Stage2Options("vision_leader").Length == 5
                    && CivilWarMainSchemes.Stage1Options("rhino").Length == 0,
                    "카탈로그 진영별 5종(리더 6명), 리더 아니면 빈 목록");
                Check(CivilWarMainSchemes.IsValidChoice("iron_man_leader", "", "")
                    && !CivilWarMainSchemes.IsValidChoice("rhino", "56121b", "56124b"),
                    "빈 선택은 유효, 리더 아닌 시나리오 선택은 무효");
            }

            // 구간12 — 쉬헐크가 시빌 워 등록찬성파 음모를 고른다.
            // 56096b 공개될 때: 조우 덱 하수인 1명을 뒷면 조우 카드로 받는다.
            {
                Game g = NewSetupMainScheme(ui, "she_hulk_leader", "shield_ops", "56096b", "56123b");
                Check(g.MainScheme.Def.Code == "56096b" && g.MainStages[1].Code == "56123b",
                    "쉬헐크 변형 1단계 S.H.I.E.L.D. 신병들 + 2단계 이니셔티브", g.MainScheme.Def.Code);
                Check(g.Players[0].FacedownEncounters.Count == 1,
                    "쉬헐크 56096b 공개될 때 뒷면 조우 카드 1장",
                    "facedown=" + g.Players[0].FacedownEncounters.Count);
            }

            // 구간12 — 비전이 시빌 워 저항군 음모를 고른다.
            {
                Game g = NewSetupMainScheme(ui, "vision_leader", "young_avengers", "56141b", "56201b");
                Check(g.MainScheme.Def.Code == "56141b" && g.MainStages[1].Code == "56201b",
                    "비전 변형 1단계 지지 세력 규합 + 2단계 게릴라전", g.MainScheme.Def.Code);
                Check(g.Players[0].FacedownEncounters.Count == 1,
                    "비전 56141b 공개될 때 뒷면 조우 카드 1장",
                    "facedown=" + g.Players[0].FacedownEncounters.Count);
            }

            // 구간12 — 시빌 워 리더가 신서조이드 음모를 고른다(팩 간 혼합).
            {
                Game g = NewSetupMainScheme(ui, "captain_america_leader", "new_avengers", "57044b", "57045b");
                Check(g.MainScheme.Def.Code == "57044b" && g.MainStages[1].Code == "57045b",
                    "캡틴 아메리카 변형 1단계 비밀 신원 보호 + 2단계 월권 폭로", g.MainScheme.Def.Code);
                Game g2 = NewSetupMainScheme(ui, "spider_woman_leader", "spider_man_modular", "57044b", "");
                Check(g2.MainScheme.Def.Code == "57044b" && g2.MainStages[1].Code == "56173b",
                    "스파이더우먼 1단계만 신서조이드 음모, 2단계는 사전 구성");
            }

            // 구간12 — 선택 없으면 쉬헐크·비전 사전 구성 유지, 반대 진영은 무시.
            {
                Game g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal, "shield_ops", "spider-man", 56);
                Check(g.MainScheme.Def.Code == "57005b" && g.MainStages[1].Code == "57006b",
                    "선택 없으면 쉬헐크 사전 구성 유지");
                Game g2 = NewSetup(ui, "vision_leader", Difficulty.Normal, "young_avengers", "spider-man", 56);
                Check(g2.MainScheme.Def.Code == "57044b" && g2.MainStages[1].Code == "57045b",
                    "선택 없으면 비전 사전 구성 유지");
                Game g3 = NewSetupMainScheme(ui, "vision_leader", "young_avengers", "57005b", "57006b");
                Check(g3.MainScheme.Def.Code == "57044b" && g3.MainStages[1].Code == "57045b",
                    "비전에 등록찬성파 음모를 넣으면 무시하고 사전 구성");
            }

            // 구간12 — 2인 방해 2[per_hero]: 고른 음모가 어느 팩이든 위협 4로 시작.
            {
                var setup = new GameSetup("vision_leader", Difficulty.Normal, "young_avengers", "spider-man")
                {
                    PlayerCount = 2, HeroKey2 = "captain-marvel",
                    MainSchemeStage1 = "56172b", MainSchemeStage2 = "56201b"
                };
                ui.Chooser = p => p.Mode == ChoiceMode.Interrupt && p.Cancelable ? -1 : 0;
                var g = new Game(ui, 12012);
                g.NewGame(setup);
                Check(g.PlayerCount == 2 && g.MainScheme.Def.Code == "56172b" && g.MainScheme.Threat == 4,
                    "비전 2인 공개반란 방해 위협 4", "threat=" + g.MainScheme.Threat);
                var setup2 = new GameSetup("captain_america_leader", Difficulty.Normal, "new_avengers", "spider-man")
                {
                    PlayerCount = 2, HeroKey2 = "captain-marvel",
                    MainSchemeStage1 = "57044b", MainSchemeStage2 = "57045b"
                };
                var g2 = new Game(ui, 12013);
                g2.NewGame(setup2);
                Check(g2.MainScheme.Def.Code == "57044b" && g2.MainScheme.Threat == 4,
                    "캡틴 아메리카 2인 비밀 신원 보호 방해 위협 4", "threat=" + g2.MainScheme.Threat);
            }
        }
    }
}
