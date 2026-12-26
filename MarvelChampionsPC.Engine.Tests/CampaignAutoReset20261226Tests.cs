using System;
using System.IO;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-26 캠페인 완료 후 자동 초기화.
    /// 아이언맨으로 레드 스컬 캠페인을 다 깨면 완료 슬롯(Stage=5·Completed=true)에
    /// 다음 차례가 없어 시나리오 선택에서 전부 잠기던 보고. 완료 슬롯만 처음
    /// 상태로 되돌리고, 클리어 기록(스탠/익스·턴수)과 진행 중 캠페인의
    /// 순차 잠금은 그대로 둔다. 이미 완료로 저장된 세이브도 불러올 때 초기화된다.
    /// </summary>
    public static partial class Program
    {
        private static void CampaignAutoReset20261226(StubUi ui)
        {
            Section("캠페인 완료 자동 초기화 (2026-12-26)");

            // ── 1) 아이언맨 레드 스컬 완료 슬롯 초기화 + 기록 유지 + 순차 잠금 유지
            var prog = Progress.CreateNew();
            prog.AutoSave = false;
            foreach (string key in new[] { "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull" })
                if (!prog.Data.UnlockedScenarios.Contains(key)) prog.Data.UnlockedScenarios.Add(key);

            CampaignSave save = prog.CampaignOf("iron-man");
            save.Stage = 5;
            save.Completed = true;
            save.Duo = true;
            save.ExpertCampaign = true;
            save.VillainExpert = true;
            save.Upgrades.Add("04155");
            save.Obligations.Add("04163");
            save.Allies.Add("04004");
            save.RecordFor("iron-man").Upgrades.Add("04155");

            ScenarioClearRecord cross = prog.Record("iron-man", "crossbones");
            cross.Normal = true; cross.NormalBestTurns = 6; cross.NormalBestDeck = "아이언맨 공격";
            cross.Expert = true; cross.ExpertBestTurns = 8; cross.ExpertBestDeck = "아이언맨 공격";
            ScenarioClearRecord skull = prog.Record("iron-man", "red_skull");
            skull.Normal = true; skull.NormalBestTurns = 9;
            skull.Expert = true; skull.ExpertBestTurns = 11;

            // 다른 영웅의 진행 중 캠페인은 건드리지 않는다.
            CampaignSave other = prog.CampaignOf("spider-man");
            other.Stage = 2;
            other.Upgrades.Add("04156");

            Check(!prog.IsCampaignScenarioOpen("iron-man", CardDatabase.Scenario("crossbones")),
                "완료 상태에서는 1단계도 잠긴다(보고 재현)");
            int reset = prog.ResetCompletedCampaigns();
            Check(reset == 1, "완료 슬롯 1개만 초기화한다", reset.ToString());
            CampaignSave after = prog.FindCampaign("iron-man");
            Check(after != null && after.Stage == 0 && !after.Completed && !after.Duo
                  && after.ExpertCampaign == null && after.VillainExpert == null
                  && after.Upgrades.Count == 0 && after.Obligations.Count == 0 && after.Allies.Count == 0,
                "초기화 후 단계 0·완료 해제·난이도 고정 해제·캠페인 카드 제거");
            Check(prog.IsCampaignScenarioOpen("iron-man", CardDatabase.Scenario("crossbones")),
                "초기화 후 크로스본즈(1단계)를 다시 고를 수 있다");
            Check(!prog.IsCampaignScenarioOpen("iron-man", CardDatabase.Scenario("absorbing_man")),
                "순차 잠금 유지 — 2단계는 1단계 클리어 전에는 잠긴다");
            ScenarioClearRecord crossAfter = prog.FindRecord("iron-man", "crossbones");
            ScenarioClearRecord skullAfter = prog.FindRecord("iron-man", "red_skull");
            Check(crossAfter != null && crossAfter.Normal && crossAfter.NormalBestTurns == 6
                  && crossAfter.Expert && crossAfter.ExpertBestTurns == 8
                  && crossAfter.ExpertBestDeck == "아이언맨 공격"
                  && skullAfter != null && skullAfter.NormalBestTurns == 9 && skullAfter.ExpertBestTurns == 11,
                "클리어 기록(스탠/익스·최단 턴·덱 이름)은 초기화 뒤에도 남는다");
            Check(prog.CampaignStageOf("spider-man") == 2
                  && prog.FindCampaign("spider-man").Upgrades.Contains("04156"),
                "진행 중인 다른 영웅 캠페인은 그대로다");
            Check(prog.ResetCompletedCampaigns() == 0, "이미 초기화된 슬롯은 다시 초기화하지 않는다");

            // ── 2) 나머지 캠페인 8종도 완료 슬롯만 초기화된다
            var all = Progress.CreateNew();
            all.AutoSave = false;
            all.GmwOf("iron-man").Stage = 5; all.GmwOf("iron-man").Completed = true;
            all.MtsOf("iron-man").Stage = 5; all.MtsOf("iron-man").Completed = true;
            all.SmOf("iron-man").Stage = 5; all.SmOf("iron-man").Completed = true;
            all.W6Of("iron-man").Stage = 5; all.W6Of("iron-man").Completed = true;
            all.NeOf("iron-man").Stage = 5; all.NeOf("iron-man").Completed = true;
            all.AoAOf("iron-man").Stage = 5; all.AoAOf("iron-man").Completed = true;
            all.AoSOf("iron-man").Stage = 5; all.AoSOf("iron-man").Completed = true;
            all.FneOf("iron-man").Stage = 6; all.FneOf("iron-man").Completed = true;
            all.GmwOf("spider-man").Stage = 3;   // 진행 중 — 유지
            int resetAll = all.ResetCompletedCampaigns("iron-man");
            Check(resetAll == 8, "갤럭시~FNE 완료 슬롯 8개 초기화", resetAll.ToString());
            Check(all.GmwStageOf("iron-man") == 0 && all.MtsStageOf("iron-man") == 0
                  && all.SmStageOf("iron-man") == 0 && all.W6StageOf("iron-man") == 0
                  && all.NeStageOf("iron-man") == 0 && all.AoAStageOf("iron-man") == 0
                  && all.AoSStageOf("iron-man") == 0 && all.FneStageOf("iron-man") == 0,
                "8종 모두 단계 0으로 돌아간다");
            Check(all.GmwStageOf("spider-man") == 3, "진행 중인 갤럭시 캠페인은 유지된다");

            // ── 3) 이미 완료 상태로 저장된 세이브를 불러오면 초기화된다
            string path = Path.Combine(Path.GetTempPath(),
                "madak-campaign-autoreset-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var old = Progress.CreateNew();
                old.AutoSave = false;
                if (!old.Data.UnlockedScenarios.Contains("crossbones"))
                    old.Data.UnlockedScenarios.Add("crossbones");
                CampaignSave oldSave = old.CampaignOf("iron-man");
                oldSave.Stage = 5;
                oldSave.Completed = true;
                oldSave.VillainExpert = true;
                ScenarioClearRecord rec = old.Record("iron-man", "red_skull");
                rec.Normal = true; rec.NormalBestTurns = 7;
                ProgressStore.Save(old, path);

                Progress loaded = ProgressStore.Load(path);
                Check(loaded.CampaignStageOf("iron-man") == 0
                      && !loaded.IsCampaignCompleted("iron-man", Progress.RedSkullCampaign)
                      && loaded.CampaignVillainExpert("iron-man", Progress.RedSkullCampaign) == null,
                    "완료 세이브 불러오기 — 단계 0·완료 해제·난이도 고정 해제");
                Check(loaded.IsCampaignScenarioOpen("iron-man", CardDatabase.Scenario("crossbones")),
                    "완료 세이브 불러오기 — 크로스본즈를 다시 고를 수 있다");
                ScenarioClearRecord loadedRec = loaded.FindRecord("iron-man", "red_skull");
                Check(loadedRec != null && loadedRec.Normal && loadedRec.NormalBestTurns == 7,
                    "완료 세이브 불러오기 — 클리어 기록은 남는다");
                Check(loaded.ReconciledOnLoad, "불러올 때 초기화하면 다시 저장하도록 표시한다");
            }
            finally
            {
                try { if (File.Exists(path)) File.Delete(path); } catch { }
            }

            // ── 4) 실제 승리 흐름 — 마지막 단계를 깨면 그 자리에서 초기화된다
            var winProg = Progress.CreateNew();
            winProg.AutoSave = false;
            foreach (string key in new[] { "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull" })
                if (!winProg.Data.UnlockedScenarios.Contains(key)) winProg.Data.UnlockedScenarios.Add(key);
            CampaignSave winSave = winProg.CampaignOf("iron-man");
            winSave.Stage = 4;
            winSave.VillainExpert = true;
            winSave.Upgrades.Add("04155");

            string module = CardDatabase.Scenario("red_skull").Recommend;
            Game g = NewSetup(ui, "red_skull", Difficulty.Expert, module, "iron-man", 61226);
            g.Progress = winProg;
            g.Win("테스트 승리");
            Check(winProg.CampaignStageOf("iron-man") == 0
                  && !winProg.IsCampaignCompleted("iron-man", Progress.RedSkullCampaign),
                "레드 스컬 승리 직후 캠페인 진행이 초기화된다");
            Check(g.Log.Any(l => l.Contains("캠페인을 완료해 진행을 초기화했습니다")),
                "초기화 안내가 로그에 남는다");
            Check(winProg.IsCampaignScenarioOpen("iron-man", CardDatabase.Scenario("crossbones")),
                "승리 직후 크로스본즈를 다시 고를 수 있다");
            ScenarioClearRecord winRec = winProg.FindRecord("iron-man", "red_skull");
            Check(winRec != null && winRec.Expert && winRec.ExpertBestTurns == g.Round,
                "승리 기록(익스·턴수)은 초기화 뒤에도 남는다",
                winRec == null ? "기록 없음" : winRec.ExpertBestTurns + "턴");
        }
    }
}
