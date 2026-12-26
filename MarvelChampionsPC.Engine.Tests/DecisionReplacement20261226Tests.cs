using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 결정 사안 13 (2026-12-26) — 표준 II·전문가 II 대체 세트 토글.
    /// 모듈러 목록 맨 밑에서 따로 고르고(요구 개수 차지 없음), 켜면 조우 덱의
    /// 표준/전문가 세트 카드가 교체돼 들어간다. 일반 모듈러로 골라 얹는 방식은 제거.
    /// </summary>
    public static partial class Program
    {
        private static void DecisionReplacement20261226(StubUi ui)
        {
            Section("결정 사안 13 표준 II·전문가 II 대체 세트 (2026-12-26)");
            var prevChooser = ui.Chooser;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            ScenarioInfo rhino = CardDatabase.Scenario("rhino");
            ModuleInfo bomb = CardDatabase.Module("bomb_scare");

            // ── 일반 모듈러 풀에서 제외
            var ordered = ModuleCatalog.Order(rhino, CardDatabase.Modules);
            Check(!ordered.Any(e => e.Module.Key == "standard_ii" || e.Module.Key == "expert_ii"),
                "결정13 일반 모듈러 목록에 표준 II·전문가 II 없음");
            Check(ordered.Count == CardDatabase.Modules.Count - 7,
                "결정13 일반 풀 = 전체 - 캠페인 전용 3 - 개수 밖 2 - 대체 2",
                ordered.Count.ToString());

            // ── 기본값: 표준/전문가 세트 그대로
            var baseNormal = CardDatabase.BuildEncounter(rhino, bomb, (HeroDeckInfo)null, Difficulty.Normal);
            Check(baseNormal.Contains("01186") && !baseNormal.Contains("24050"),
                "결정13 토글 끄면 표준 세트 그대로");
            var baseExpert = CardDatabase.BuildEncounter(rhino, bomb, (HeroDeckInfo)null, Difficulty.Expert);
            Check(baseExpert.Contains("01191") && !baseExpert.Contains("24029"),
                "결정13 토글 끄면 전문가 세트 그대로");

            // ── 표준 II: 표준 세트만 교체, 모듈러는 그대로
            var stdII = CardDatabase.BuildEncounter(rhino, bomb, (HeroDeckInfo)null, Difficulty.Normal,
                standardII: true);
            Check(!stdII.Contains("01186") && !stdII.Contains("01187") && !stdII.Contains("01190"),
                "결정13 표준 II 켜면 표준 세트 카드가 빠짐");
            Check(stdII.Count(c => c == "24050") == 2 && stdII.Contains("24049a") && stdII.Contains("24054"),
                "결정13 표준 II 카드가 대신 들어감");
            Check(stdII.Count == baseNormal.Count + 3,
                "결정13 표준 7장 → 표준 II 10장(강적 양면 포함)",
                $"{baseNormal.Count}->{stdII.Count}");
            Check(bomb.Cards.All(c => stdII.Contains(c)),
                "결정13 요구 모듈러는 그대로 들어감(개수 차지 없음)");

            // ── 전문가 II: 전문가 세트만 교체
            var expII = CardDatabase.BuildEncounter(rhino, bomb, (HeroDeckInfo)null, Difficulty.Expert,
                expertII: true);
            Check(!expII.Contains("01191") && !expII.Contains("01192") && !expII.Contains("01193"),
                "결정13 전문가 II 켜면 전문가 세트 카드가 빠짐");
            Check(expII.Contains("24029") && expII.Contains("24032") && expII.Contains("01186"),
                "결정13 전문가 II 카드가 대신 들어가고 표준 세트는 유지");
            Check(expII.Count == baseExpert.Count + 1,
                "결정13 전문가 3장 → 전문가 II 4장",
                $"{baseExpert.Count}->{expII.Count}");

            // ── 둘 다 켜기
            var both = CardDatabase.BuildEncounter(rhino, bomb, (HeroDeckInfo)null, Difficulty.Expert,
                standardII: true, expertII: true);
            Check(!both.Contains("01186") && !both.Contains("01191") &&
                  both.Contains("24050") && both.Contains("24029"),
                "결정13 표준 II·전문가 II 동시 교체");

            // ── 표준 난이도에서는 전문가 II가 적용되지 않는다(전문가 세트 자체가 없음)
            var expIINormal = CardDatabase.BuildEncounter(rhino, bomb, (HeroDeckInfo)null, Difficulty.Normal,
                expertII: true);
            Check(!expIINormal.Contains("24029") && expIINormal.Count == baseNormal.Count,
                "결정13 표준 난이도에서는 전문가 II 미적용");

            // ── 스탠다드 III 시나리오는 III 우선, 전문가 II는 그대로 교체
            ScenarioInfo unus = CardDatabase.Scenario("unus");
            var unusDeck = CardDatabase.BuildEncounter(unus, null, (HeroDeckInfo)null, Difficulty.Expert,
                standardII: true, expertII: true);
            Check(unusDeck.Contains("45076") && !unusDeck.Contains("24050"),
                "결정13 스탠다드 III 시나리오는 표준 II 미적용(III 유지)");
            Check(unusDeck.Contains("24029") && !unusDeck.Contains("01191"),
                "결정13 스탠다드 III 시나리오에서도 전문가 II 교체");

            // ── 모듈러 사용 X(렉킹 크루)는 둘 다 미적용
            ScenarioInfo crew = CardDatabase.Scenario("wrecking_crew");
            var crewDeck = CardDatabase.BuildEncounter(crew, null, (HeroDeckInfo)null, Difficulty.Expert,
                standardII: true, expertII: true);
            Check(!crewDeck.Contains("24050") && !crewDeck.Contains("24029") &&
                  !crewDeck.Contains("01186") && !crewDeck.Contains("01191"),
                "결정13 모듈러 사용 X 시나리오는 대체 세트 미적용");

            // ── 실제 게임: 표준 난이도 + 표준 II → 강적 표준 면이 플레이 영역에
            var setupN = new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man")
            { StandardII = true };
            Game gN = new Game(ui, 4201);
            gN.NewGame(setupN);
            Check(gN.AllPlay.Any(c => c.Def != null && (c.Def.Code == "24049" || c.Def.Code == "24049a")),
                "결정13 강적 표준 면이 셋업으로 플레이 영역에 놓임");
            Check(!gN.EncounterDeck.Any(c => c.Def != null && c.Def.Set == "standard"),
                "결정13 조우 덱에 표준 세트 카드 없음");

            // ── 실제 게임: 전문가 + 둘 다 → 강적 전문가 면, 반대 면은 따로 놓기
            var setupE = new GameSetup("rhino", Difficulty.Expert, "bomb_scare", "spider-man")
            { StandardII = true, ExpertII = true };
            Game gE = new Game(ui, 4202);
            gE.NewGame(setupE);
            Check(gE.AllPlay.Any(c => c.Def != null && c.Def.Code == "24049b"),
                "결정13 강적 전문가 면이 셋업으로 플레이 영역에 놓임");
            Check(!gE.EncounterDeck.Any(c => c.Def != null &&
                      (c.Def.Set == "standard" || c.Def.Set == "expert")),
                "결정13 조우 덱에 표준·전문가 세트 카드 없음");

            // ── 예전 방식(일반 모듈러로 선택)이 남아 있으면 토글로 바꿔 중복 방지
            var oldSetup = new GameSetup("rhino", Difficulty.Normal, "standard_ii", "spider-man");
            Game gOld = new Game(ui, 4203);
            gOld.NewGame(oldSetup);
            Check(gOld.Setup.StandardII && gOld.Setup.ModuleKey == "bomb_scare",
                "결정13 예전 모듈러 선택은 표준 II 토글 + 추천 모듈러로 정규화",
                gOld.Setup.ModuleKey);
            Check(gOld.EncounterDeck.Count(c => c.Def != null && c.Def.Code == "24050") <= 2 &&
                  !gOld.EncounterDeck.Any(c => c.Def != null && c.Def.Set == "standard"),
                "결정13 정규화 뒤 표준 II 중복으로 들어가지 않음");

            // ── 킹핀은 표준 세트를 쓰지 않으므로 표준 II로 교체해도 제거된다
            var kingSetup = new GameSetup("kingpin", Difficulty.Normal, "tombstone", "spider-man")
            { StandardII = true };
            Game gKing = new Game(ui, 4204);
            gKing.NewGame(kingSetup);
            Check(!gKing.EncounterDeck.Any(c => c.Def != null && c.Def.Set == "standard_ii") &&
                  !gKing.AllPlay.Any(c => c.Def != null && c.Def.Code == "24049a"),
                "결정13 킹핀은 표준 II 카드도 셋업에서 제거");

            // ── 시작·재시작 복사 경로
            var copy = new GameSetup();
            setupE.CopySelectionTo(copy);
            Check(copy.StandardII && copy.ExpertII,
                "결정13 CopySelectionTo가 대체 세트 토글을 복사");

            ui.Chooser = prevChooser;
        }
    }
}
