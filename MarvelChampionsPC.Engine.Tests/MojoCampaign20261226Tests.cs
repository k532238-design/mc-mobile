using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 결정 사안 3 — 모조매니아 미니 캠페인(2026-12-26).
    /// 마고그·스파이럴·모조는 무조건 캠페인으로만 진행한다. 롱샷 승계,
    /// 사용한 장르 세트 체크, 비용 제한 기록 카드의 다음 시나리오 배치+위협,
    /// 익스퍼트 지속 피해, 순차 잠금·완료 자동 초기화·롤백·저장까지 확인한다.
    /// </summary>
    public static partial class Program
    {
        private static Progress MojoProg()
        {
            var prog = Progress.CreateNew();
            prog.AutoSave = false;
            foreach (string key in new[] { "magog", "spiral", "mojo" })
                if (!prog.Data.UnlockedScenarios.Contains(key)) prog.Data.UnlockedScenarios.Add(key);
            MojoCampaign save = prog.MojoOf("spider-man");
            save.ExpertCampaign = false;
            save.VillainExpert = false;
            return prog;
        }

        private static List<string> MojoDeck()
        {
            var deck = new List<string> { "01006", "01092" };   // 메이 숙모(1)·헬리캐리어(3)
            for (int i = 0; i < 38; i++) deck.Add("01088");      // 자원 카드로 채움
            return deck;
        }

        private static Game MojoGame(StubUi ui, Progress prog, string scenario,
            List<string> modules, Difficulty diff = Difficulty.Normal, int seed = 61227)
        {
            var g = new Game(ui, seed);
            g.Progress = prog;
            g.NewGame(new GameSetup
            {
                ScenarioKey = scenario,
                Difficulty = diff,
                ModuleKey = modules != null && modules.Count > 0 ? modules[0] : "crime",
                HeroKey = "spider-man",
                CustomDeck = MojoDeck(),
                MultiModules = modules ?? new List<string>()
            });
            return g;
        }

        private static int PickContaining(ChoicePrompt p, string text, int fallback = 0)
        {
            for (int i = 0; i < p.Options.Count; i++)
                if (p.Options[i].Label != null && p.Options[i].Label.Contains(text)) return i;
            return fallback;
        }

        private static void MojoCampaign20261226(StubUi ui)
        {
            Section("결정 사안 3 — 모조매니아 미니 캠페인 (2026-12-26)");

            // ── 1) 시나리오 데이터·순차 잠금
            var magog = CardDatabase.Scenario("magog");
            var spiral = CardDatabase.Scenario("spiral");
            var mojo = CardDatabase.Scenario("mojo");
            Check(magog.CampaignKey == "mojo" && magog.CampaignOrder == 1
                  && spiral.CampaignKey == "mojo" && spiral.CampaignOrder == 2
                  && mojo.CampaignKey == "mojo" && mojo.CampaignOrder == 3,
                "마고그·스파이럴·모조가 캠페인 1·2·3단계다");
            var prog = MojoProg();
            Check(prog.IsCampaignScenarioOpen("spider-man", magog)
                  && !prog.IsCampaignScenarioOpen("spider-man", spiral)
                  && !prog.IsCampaignScenarioOpen("spider-man", mojo),
                "처음에는 마고그만 열린다");
            prog.MojoOf("spider-man").Stage = 1;
            Check(!prog.IsCampaignScenarioOpen("spider-man", magog)
                  && prog.IsCampaignScenarioOpen("spider-man", spiral)
                  && !prog.IsCampaignScenarioOpen("spider-man", mojo),
                "1단계 클리어 뒤에는 스파이럴만 열린다(깬 단계는 잠김)");
            prog.MojoOf("spider-man").Stage = 0;

            // ── 2) 마고그 셋업·승리 기록
            ui.Chooser = p => p.Title == "캠페인 기록" ? PickContaining(p, "메이 숙모") : 0;
            Game g1 = MojoGame(ui, prog, "magog", new List<string> { "crime" });
            Check(g1.W66Modules.SequenceEqual(new[] { "crime" }), "마고그는 고른 장르 1종으로 시작한다");
            Check(g1.EncounterDeck.Count(c => c.Def.Code == "39071") == 1,
                "마고그 셋업 — 롱샷 1장이 조우 덱에 섞인다");
            Check(g1.W66RecordCostLimit() == 3,
                "마고그 — 챔피언이 야유하는 관중 면이라 기록 비용 제한 3");
            // 롱샷을 플레이 영역으로, 기록 후보를 플레이 영역으로 옮긴다.
            Card longshot = g1.EncounterDeck.First(c => c.Def.Code == "39071");
            g1.EncounterDeck.Remove(longshot);
            longshot.Zone = Zone.Play;
            g1.Play.Add(longshot);
            PutPlay(g1, "01006");   // 메이 숙모(비용 1)
            PutPlay(g1, "01092");   // 헬리캐리어(비용 3)
            g1.Identity.Damage = 3; // 남은 체력 기록 확인용
            int hpLeft = g1.Identity.MaxHp - 3;
            g1.Win("테스트 승리");
            MojoCampaign save = prog.FindMojo("spider-man");
            Check(save != null && save.Stage == 1, "마고그 승리 — 캠페인 단계 1");
            Check(save.CheckedModules.SequenceEqual(new[] { "crime" }),
                "마고그 승리 — 사용한 장르(crime)가 체크된다");
            Check(save.LongshotInPlay, "마고그 승리 — 롱샷이 플레이 영역에 있었음이 기록된다");
            Check(save.RecordedCards.TryGetValue(0, out var rec1) && rec1.SequenceEqual(new[] { "01006" }),
                "마고그 승리 — 고른 메이 숙모가 기록된다");
            Check(save.PartyHp.SequenceEqual(new[] { hpLeft }), "마고그 승리 — 남은 체력이 기록된다");
            Check(save.Snapshots.Count == 1 && save.Snapshots[1].Stage == 1,
                "마고그 승리 — 롤백 스냅샷이 남는다");

            // ── 3) 스파이럴 셋업 — 체크 장르 교체·롱샷 공개·기록 카드 배치+위협
            ui.Chooser = p =>
                p.Title == "롱샷" ? PickContaining(p, "공개") :
                p.Title == "캠페인 기록 카드" ? PickContaining(p, "놓는다") :
                p.Title == "캠페인 기록" ? PickContaining(p, "헬리캐리어") : 0;
            Game g2 = MojoGame(ui, prog, "spiral",
                new List<string> { "crime", "horror", "fantasy" }, seed: 61228);
            Check(g2.W66Modules.Count == 3 && !g2.W66Modules.Contains("crime")
                  && g2.W66Modules.Contains("horror") && g2.W66Modules.Contains("fantasy"),
                "스파이럴 — 체크된 crime은 다른 장르로 교체된다",
                string.Join(",", g2.W66Modules));
            Check(g2.Play.Any(c => c.Def.Code == "39071"),
                "스파이럴 셋업 — 롱샷을 공개해 플레이 영역에 놓는다");
            Check(g2.Players[0].FacedownEncounters.Count == 1,
                "롱샷 공개 쇄도 — 뒷면 조우 카드 1장을 받는다");
            Check(g2.Play.Any(c => c.Def.Code == "01006"),
                "스파이럴 셋업 — 기록한 메이 숙모가 덱에서 나와 플레이 영역에 놓인다");
            Check(g2.Threat == 2,
                "스파이럴 셋업 — 시작 위협 1 + 기록 카드 비용 1 = 위협 2",
                "위협 " + g2.Threat);

            // 스파이럴 승리 — 위협이 플레이어당 10 미만이라 비용 3까지 기록
            Check(g2.W66RecordCostLimit() == 3, "스파이럴 — 위협 10 미만이라 기록 비용 제한 3");
            PutPlay(g2, "01092");   // 헬리캐리어(비용 3)
            g2.Win("테스트 승리");
            save = prog.FindMojo("spider-man");
            Check(save.Stage == 2 && save.CheckedModules.Count == 4
                  && save.CheckedModules.Contains("horror") && save.CheckedModules.Contains("fantasy"),
                "스파이럴 승리 — 단계 2·사용 장르 3종 추가 체크");
            Check(save.RecordedCards[0].SequenceEqual(new[] { "01006", "01092" }),
                "스파이럴 승리 — 헬리캐리어가 두 번째로 기록된다");
            Check(save.LongshotInPlay, "스파이럴 승리 — 롱샷 승계 기록 유지");

            // ── 4) 모조 셋업 — 기록 카드 2장 모두 배치+위협 합산, 롱샷 섞기 선택
            ui.Chooser = p =>
                p.Title == "롱샷" ? PickContaining(p, "섞는다") :
                p.Title == "캠페인 기록 카드" ? PickContaining(p, "놓는다") : 0;
            Game g3 = MojoGame(ui, prog, "mojo",
                new List<string> { "crime", "sci_fi" }, seed: 61229);
            Check(g3.W66Modules.Count == 2 && !g3.W66Modules.Contains("crime"),
                "모조 — 체크된 장르는 고를 수 없다", string.Join(",", g3.W66Modules));
            Check(g3.EncounterDeck.Any(c => c.Def.Code == "39071")
                  && !g3.Play.Any(c => c.Def.Code == "39071"),
                "모조 셋업 — 롱샷을 조우 덱에 섞는 선택");
            Check(g3.Play.Any(c => c.Def.Code == "01006") && g3.Play.Any(c => c.Def.Code == "01092"),
                "모조 셋업 — 기록 카드 2장이 모두 놓인다");
            int mojoBase = g3.MainScheme.Def.BaseThreat;
            Check(g3.Threat == mojoBase + 4,
                "모조 셋업 — 시작 위협 + 기록 카드 비용 합계(1+3)",
                "위협 " + g3.Threat + " / 시작 " + mojoBase);

            // 모조 승리 — 캠페인 완료 자동 초기화
            g3.Win("테스트 승리");
            save = prog.FindMojo("spider-man");
            Check(save.Stage == 0 && !save.Completed && save.CheckedModules.Count == 0
                  && save.RecordedCards.Count == 0 && !save.LongshotInPlay,
                "모조 승리 — 캠페인 완료 후 진행이 자동 초기화된다");
            Check(prog.IsCampaignScenarioOpen("spider-man", magog),
                "완료 초기화 뒤 마고그를 다시 고를 수 있다");
            ScenarioClearRecord mojoRec = prog.FindRecord("spider-man", "mojo");
            Check(mojoRec != null && mojoRec.Normal, "모조 클리어 기록은 초기화 뒤에도 남는다");

            // ── 5) 기록 비용 제한이 2로 떨어지는 경우
            var progLimit = MojoProg();
            MojoCampaign limitSave = progLimit.MojoOf("spider-man");
            limitSave.Stage = 1;
            limitSave.CheckedModules.Add("crime");
            ui.Chooser = p => 0;
            Game gLimit = MojoGame(ui, progLimit, "spiral",
                new List<string> { "horror", "fantasy", "western" }, seed: 61230);
            gLimit.Threat = 10;
            Check(gLimit.W66RecordCostLimit() == 2,
                "스파이럴 — 위협이 플레이어당 10 이상이면 기록 비용 제한 2");
            Check(gLimit.EncounterDeck.Any(c => c.Def.Code == "39071"),
                "롱샷이 지난 판에 없었으면 선택 없이 조우 덱에 섞인다");

            // ── 6) 익스퍼트 지속 피해 — 기록 체력으로 시작, 뒷면 조우로 회복 선택
            var progExp = MojoProg();
            MojoCampaign expSave = progExp.MojoOf("spider-man");
            expSave.Stage = 1;
            expSave.ExpertCampaign = true;
            expSave.VillainExpert = true;
            expSave.CheckedModules.Add("crime");
            expSave.PartyHp.Add(4);
            ui.Chooser = p => p.Title == "체력 회복 선택" ? -1 : 0;
            Game gExp = MojoGame(ui, progExp, "spiral",
                new List<string> { "horror", "fantasy", "western" }, Difficulty.Expert, 61231);
            Check(gExp.Identity.MaxHp - gExp.Identity.Damage == 4,
                "익스퍼트 — 기록한 남은 체력 4로 시작한다",
                "체력 " + (gExp.Identity.MaxHp - gExp.Identity.Damage));
            Check(gExp.Players[0].FacedownEncounters.Count == 0, "그대로 시작하면 뒷면 조우 카드를 받지 않는다");

            ui.Chooser = p => p.Title == "체력 회복 선택" ? 0 : 0;
            Game gExp2 = MojoGame(ui, progExp, "spiral",
                new List<string> { "horror", "fantasy", "western" }, Difficulty.Expert, 61232);
            Check(gExp2.Identity.Damage == 0 && gExp2.Players[0].FacedownEncounters.Count == 1,
                "익스퍼트 — 뒷면 조우 카드 1장을 받고 체력을 전부 회복한다");

            // 패배한 플레이어 재합류 — 기록 체력 0이면 뒷면 조우를 받고 만피로 시작
            expSave.PartyHp[0] = 0;
            ui.Chooser = p => 0;
            Game gExp3 = MojoGame(ui, progExp, "spiral",
                new List<string> { "horror", "fantasy", "western" }, Difficulty.Expert, 61233);
            Check(gExp3.Identity.Damage == 0 && gExp3.Players[0].FacedownEncounters.Count == 1,
                "익스퍼트 — 패배했던 플레이어는 뒷면 조우를 받고 만피로 재합류한다");

            // ── 7) 모조 2인 — 장르가 모자라면 체크된 장르를 마지막에 채운다
            var progDuo = MojoProg();
            MojoCampaign duoSave = progDuo.MojoOf("spider-man");
            duoSave.Stage = 2;
            duoSave.Duo = true;
            duoSave.CheckedModules.AddRange(new[] { "crime", "horror", "fantasy", "western" });
            ui.Chooser = p => 0;
            var gDuo = new Game(ui, 61234);
            gDuo.Progress = progDuo;
            gDuo.NewGame(new GameSetup
            {
                ScenarioKey = "mojo",
                Difficulty = Difficulty.Normal,
                ModuleKey = "sci_fi",
                HeroKey = "spider-man",
                CustomDeck = MojoDeck(),
                MultiModules = new List<string> { "sci_fi", "sitcom", "crime" },
                PlayerCount = 2,
                HeroKey2 = "iron-man"
            });
            Check(gDuo.W66Modules.Count == 3
                  && gDuo.W66Modules.Contains("sci_fi") && gDuo.W66Modules.Contains("sitcom")
                  && gDuo.W66Modules.Count(m => duoSave.CheckedModules.Contains(m)) == 1,
                "모조 2인 — 안 쓴 장르 2종을 먼저 고르고 모자란 1종만 체크된 장르로 채운다",
                string.Join(",", gDuo.W66Modules));

            // ── 8) 저장·불러오기·롤백
            var progSave = MojoProg();
            MojoCampaign s2 = progSave.MojoOf("spider-man");
            s2.Stage = 2;
            s2.LongshotInPlay = true;
            s2.CheckedModules.AddRange(new[] { "crime", "horror", "fantasy", "western" });
            s2.RecordedCards[0] = new List<string> { "01006", "01092" };
            s2.RecordedCards[1] = new List<string> { "01006" };
            s2.PartyHp.AddRange(new[] { 5, 7 });
            s2.Snapshots[1] = new MojoSnapshot
            {
                Stage = 1,
                LongshotInPlay = false,
                CheckedModules = new List<string> { "crime" },
                RecordedCards = new Dictionary<int, List<string>> { [0] = new List<string> { "01006" } },
                PartyHp = new List<int> { 6, 8 }
            };
            string path = Path.Combine(Path.GetTempPath(),
                "madak-mojo-campaign-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ProgressStore.Save(progSave, path);
                Progress loaded = ProgressStore.Load(path);
                MojoCampaign ls = loaded.FindMojo("spider-man");
                Check(ls != null && ls.Stage == 2 && ls.LongshotInPlay
                      && ls.CheckedModules.Count == 4
                      && ls.RecordedCards[0].SequenceEqual(new[] { "01006", "01092" })
                      && ls.RecordedCards[1].SequenceEqual(new[] { "01006" })
                      && ls.PartyHp.SequenceEqual(new[] { 5, 7 })
                      && ls.Snapshots.Count == 1,
                    "모조 캠페인 저장·불러오기 — 단계·롱샷·장르·기록 카드·체력·스냅샷 유지");
                loaded.RollbackMojo("spider-man", 2);
                Check(loaded.FindMojo("spider-man").Stage == 1,
                    "모조 캠페인 롤백이 된다");
                MojoCampaign rs = loaded.FindMojo("spider-man");
                Check(rs.Stage == 1 && !rs.LongshotInPlay
                      && rs.CheckedModules.SequenceEqual(new[] { "crime" })
                      && rs.RecordedCards[0].SequenceEqual(new[] { "01006" })
                      && rs.PartyHp.SequenceEqual(new[] { 6, 8 }),
                    "롤백 뒤 1단계 클리어 시점 기록으로 돌아간다");
            }
            finally
            {
                try { if (File.Exists(path)) File.Delete(path); } catch { }
            }
        }
    }
}
