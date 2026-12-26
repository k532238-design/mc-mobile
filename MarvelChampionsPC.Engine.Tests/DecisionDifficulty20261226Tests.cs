using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 결정 사안 난이도 UI (2026-12-26) — 5 맨션 어택 스커미시(1명)·히로익(4명),
    /// 6 로키 루키(1명)·히로익(4명), 공통 클리어 기록 상위 2개만 표시.
    /// </summary>
    public static partial class Program
    {
        private static void DecisionDifficulty20261226(StubUi ui)
        {
            Section("결정 사안 난이도 5·6 (2026-12-26)");
            var prevChooser = ui.Chooser;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── 버튼 구성: 스탠/익스 양옆에 스커미시·루키 / 히로익
            Check(DifficultyRules.Available("mansion_attack").SequenceEqual(
                      new[] { Difficulty.Low, Difficulty.Normal, Difficulty.Expert, Difficulty.Heroic }) &&
                  DifficultyRules.LabelEn("mansion_attack", Difficulty.Low) == "SKIRMISH",
                "결정5 맨션 어택 난이도 순서 스커미시·표준·전문가·히로익");
            Check(DifficultyRules.Available("loki").SequenceEqual(
                      new[] { Difficulty.Low, Difficulty.Normal, Difficulty.Expert, Difficulty.Heroic }) &&
                  DifficultyRules.LabelEn("loki", Difficulty.Low) == "ROOKIE",
                "결정6 로키 난이도 순서 루키·표준·전문가·히로익");
            Check(DifficultyRules.Available("wrecking_crew").Count == 3 &&
                  DifficultyRules.Available("rhino").SequenceEqual(
                      new[] { Difficulty.Normal, Difficulty.Expert }),
                "결정5·6 렉킹 크루 3개·일반 시나리오 2개 유지");
            Check(DifficultyRules.Normalize("rhino", Difficulty.Low) == Difficulty.Normal &&
                  DifficultyRules.Normalize("rhino", Difficulty.Heroic) == Difficulty.Normal &&
                  DifficultyRules.Normalize("mansion_attack", Difficulty.Extreme) == Difficulty.Normal &&
                  DifficultyRules.Normalize("loki", Difficulty.Heroic) == Difficulty.Heroic,
                "결정5·6 전용 난이도는 해당 시나리오에서만 유지");

            // ── 맨션 어택 목표 수와 빌런 면(A=스커미시/표준, B=전문가/히로익)
            var mansionCases = new[]
            {
                (Difficulty.Low, 1, "a"), (Difficulty.Normal, 2, "a"),
                (Difficulty.Expert, 3, "b"), (Difficulty.Heroic, 4, "b")
            };
            foreach (var (diff, target, side) in mansionCases)
            {
                Game g = NewSetup(ui, "mansion_attack", diff, "mystique", "colossus", 5100 + target);
                Check(g.W6MansionVictoryTarget == target && g.Setup.Difficulty == diff,
                    $"결정5 맨션 어택 {DifficultyRules.LabelKo("mansion_attack", diff)} 목표 {target}명",
                    g.W6MansionVictoryTarget.ToString());
                Check(g.Villain != null && g.Villain.Def.Code.EndsWith(side) &&
                      g.W6MansionOrder.All(c => c.EndsWith(side)),
                    $"결정5 맨션 어택 {DifficultyRules.LabelKo("mansion_attack", diff)} 빌런 {side.ToUpper()}면",
                    g.Villain != null ? g.Villain.Def.Code : "null");
            }

            // ── 로키 목표 수와 조우 구성(루키=표준 세트, 히로익=전문가 세트)
            var lokiCases = new[]
            {
                (Difficulty.Low, 1), (Difficulty.Normal, 2),
                (Difficulty.Expert, 3), (Difficulty.Heroic, 4)
            };
            foreach (var (diff, target) in lokiCases)
            {
                Game g = NewSetup(ui, "loki", diff, "enchantress", "spider-man", 5200 + target);
                Check(g.MtsLokiWinTarget == target && g.Setup.Difficulty == diff,
                    $"결정6 로키 {DifficultyRules.LabelKo("loki", diff)} 목표 {target}명",
                    g.MtsLokiWinTarget.ToString());
            }
            ScenarioInfo lokiSc = CardDatabase.Scenario("loki");
            ModuleInfo ench = CardDatabase.Module("enchantress");
            var rookieDeck = CardDatabase.BuildEncounter(lokiSc, ench, (HeroDeckInfo)null, Difficulty.Low);
            var heroicDeck = CardDatabase.BuildEncounter(lokiSc, ench, (HeroDeckInfo)null, Difficulty.Heroic);
            Check(!CardDatabase.ExpertSet.Any(rookieDeck.Contains) &&
                  CardDatabase.ExpertSet.All(heroicDeck.Contains),
                "결정6 루키는 표준 세트·히로익은 전문가 세트");
            ScenarioInfo mansionSc = CardDatabase.Scenario("mansion_attack");
            Check(mansionSc.Villains(Difficulty.Low).SequenceEqual(mansionSc.Normal) &&
                  mansionSc.Villains(Difficulty.Heroic).SequenceEqual(mansionSc.Expert),
                "결정5 스커미시는 A면·히로익은 B면 빌런 목록");

            // ── 클리어 기록: 난이도별 따로, 표시는 상위 2개만
            var prog = new Progress(new ProgressData()) { AutoSave = false };
            prog.ApplyVictory("colossus", "mansion_attack", Difficulty.Low, 5);
            prog.ApplyVictory("colossus", "mansion_attack", Difficulty.Normal, 6);
            prog.ApplyVictory("colossus", "mansion_attack", Difficulty.Expert, 7);
            VictoryReport heroicRep = prog.ApplyVictory("colossus", "mansion_attack", Difficulty.Heroic, 8);
            ScenarioClearRecord rec = prog.FindRecord("colossus", "mansion_attack");
            Check(rec != null && rec.Low && rec.Normal && rec.Expert && rec.Heroic &&
                  rec.LowBestTurns == 5 && rec.HeroicBestTurns == 8,
                "결정5 난이도 4종 클리어 기록 따로 저장");
            Check(rec.TopTwoRecords().Select(x => x.Difficulty).SequenceEqual(
                      new[] { Difficulty.Expert, Difficulty.Heroic }),
                "결정5·6 공통 기록 표시는 상위 2개(익스·히로익)만");
            string badge = prog.ClearBadge("colossus", "mansion_attack");
            Check(badge.Contains("익스 7턴") && badge.Contains("히로익 8턴") &&
                  !badge.Contains("스탠") && !badge.Contains("스커미시"),
                "결정5·6 공통 배지에 하위 난이도 없음", badge);
            Check(heroicRep.RecordText.Contains("익스 7턴") &&
                  heroicRep.RecordText.Contains("히로익 8턴") &&
                  !heroicRep.RecordText.Contains("스탠"),
                "결정5·6 공통 승리 기록 요약도 상위 2개만", heroicRep.RecordText);
            Check(heroicRep.FirstHeroicClear && heroicRep.DifficultyName == "히로익",
                "결정5 히로익 첫 클리어·표기");
            Check(prog.ExpertClearRewards(new[] { "mansion_attack" }) >= 1 &&
                  prog.IsScenarioClearedExpertAnyHero("mansion_attack"),
                "결정5 히로익 클리어는 전문가 보상·해금에 포함");

            // 하위 난이도만 깬 경우 그 기록이 보인다(스커미시/루키 표기 구분).
            var progLow = new Progress(new ProgressData()) { AutoSave = false };
            progLow.ApplyVictory("spider-man", "loki", Difficulty.Low, 4);
            Check(progLow.ClearBadge("spider-man", "loki") == "루키 4턴",
                "결정6 루키만 깬 기록은 루키로 표시", progLow.ClearBadge("spider-man", "loki"));
            progLow.ApplyVictory("spider-man", "mansion_attack", Difficulty.Low, 3);
            Check(progLow.ClearBadge("spider-man", "mansion_attack") == "스커미시 3턴",
                "결정5 스커미시만 깬 기록은 스커미시로 표시",
                progLow.ClearBadge("spider-man", "mansion_attack"));

            // 기존 난이도 3개(렉킹 크루)도 표시 2개 이하 — 익스트림 기록 제외는 기존 결정 유지.
            var progCrew = new Progress(new ProgressData()) { AutoSave = false };
            progCrew.ApplyVictory("spider-man", "wrecking_crew", Difficulty.Normal, 6);
            progCrew.ApplyVictory("spider-man", "wrecking_crew", Difficulty.Expert, 7);
            progCrew.ApplyVictory("spider-man", "wrecking_crew", Difficulty.Extreme, 8);
            ScenarioClearRecord crewRec = progCrew.FindRecord("spider-man", "wrecking_crew");
            Check(crewRec.TopTwoRecords().Count == 2 &&
                  crewRec.TopTwoRecords().Select(x => x.Difficulty).SequenceEqual(
                      new[] { Difficulty.Normal, Difficulty.Expert }),
                "결정5·6 공통 난이도 3개 시나리오도 기록 상위 2개만 표시");

            // 2인 기록(RecordClearOnly)도 새 난이도를 남긴다.
            progCrew.RecordClearOnly("captain-marvel", "loki", Difficulty.Heroic, 9);
            ScenarioClearRecord duoRec = progCrew.FindRecord("captain-marvel", "loki");
            Check(duoRec != null && duoRec.Heroic && duoRec.HeroicBestTurns == 9,
                "결정6 2인 히로익 클리어 기록");

            // ── 캠페인 고정: 같은 구성 쪽(스커미시/루키=표준, 히로익=전문가)만 허용
            var progCamp = new Progress(new ProgressData()) { AutoSave = false };
            progCamp.LockCampaignVillainDifficulty("colossus", Progress.W6CampaignKey, Difficulty.Normal);
            Check(progCamp.LockCampaignVillainDifficulty("colossus", Progress.W6CampaignKey, Difficulty.Low) == Difficulty.Low &&
                  progCamp.LockCampaignVillainDifficulty("colossus", Progress.W6CampaignKey, Difficulty.Heroic) == Difficulty.Normal,
                "결정5 표준 캠페인에서는 스커미시 허용·히로익 차단");
            progCamp.LockCampaignVillainDifficulty("spider-man", Progress.MtsCampaignKey, Difficulty.Expert);
            Check(progCamp.LockCampaignVillainDifficulty("spider-man", Progress.MtsCampaignKey, Difficulty.Heroic) == Difficulty.Heroic &&
                  progCamp.LockCampaignVillainDifficulty("spider-man", Progress.MtsCampaignKey, Difficulty.Low) == Difficulty.Expert,
                "결정6 전문가 캠페인에서는 히로익 허용·루키 차단");

            // ── 저장·불러오기 왕복
            string tmp = Path.Combine(Path.GetTempPath(),
                "madak_decision_difficulty_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ProgressStore.Save(prog, tmp);
                Progress loaded = ProgressStore.Load(tmp);
                ScenarioClearRecord loadedRec = loaded.FindRecord("colossus", "mansion_attack");
                Check(loadedRec != null && loadedRec.Low && loadedRec.Heroic &&
                      loadedRec.LowBestTurns == 5 && loadedRec.HeroicBestTurns == 8,
                    "결정5·6 스커미시·히로익 기록 저장·불러오기");
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }

            ui.Chooser = prevChooser;
        }
    }
}
