using System;
using System.IO;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.40 — 캠페인 빌런 난이도 고정.
    /// 캠페인 시나리오를 처음 시작할 때 고른 스탠다드/익스퍼트가 캠페인 내내 유지되고,
    /// 이후 단계에서 다른 난이도로 시작하려 해도 고정값으로 강제된다.
    /// 캠페인을 처음부터 초기화하면 다시 정할 수 있다.
    /// </summary>
    public static partial class Program
    {
        private static void V31640CampaignVillainDifficulty(StubUi ui)
        {
            Section("v3.16.40 — 캠페인 빌런 난이도 처음 정한 값으로 고정");

            // ── 모든 캠페인 슬롯: 처음 정한 값만 남고, 반대 요청은 무시된다
            string[] campaignKeys =
            {
                Progress.RedSkullCampaign, Progress.GmwCampaignKey, Progress.MtsCampaignKey,
                Progress.SmCampaignKey, Progress.W6CampaignKey, Progress.NeCampaignKey,
                Progress.AoACampaignKey, Progress.AoSCampaignKey, Progress.FneCampaignKey
            };
            foreach (string key in campaignKeys)
            {
                Progress p = CampaignProgress("crossbones");
                Check(p.CampaignVillainExpert("hawkeye", key) == null,
                    key + ": 처음에는 빌런 난이도 미정");
                Check(p.LockCampaignVillainDifficulty("hawkeye", key, Difficulty.Expert) == Difficulty.Expert,
                    key + ": 처음 고른 익스퍼트로 고정");
                Check(p.LockCampaignVillainDifficulty("hawkeye", key, Difficulty.Normal) == Difficulty.Expert,
                    key + ": 중간에 스탠다드로 바꿀 수 없다");
                Check(p.CampaignVillainExpert("hawkeye", key) == true,
                    key + ": 고정값 익스퍼트 저장");
                p.ClearCampaignVillainDifficulty("hawkeye", key);
                Check(p.LockCampaignVillainDifficulty("hawkeye", key, Difficulty.Normal) == Difficulty.Normal,
                    key + ": 초기화 뒤에는 스탠다드로 다시 정할 수 있다");
            }

            // ── 실제 게임: 익스퍼트로 시작한 캠페인은 다음 단계도 익스퍼트 강제
            ui.Chooser = prompt => 0;
            Progress prog = CampaignProgress("crossbones", "absorbing_man");
            var g1 = new Game(ui, 31640) { Progress = prog };
            g1.NewGame(new GameSetup("crossbones", Difficulty.Expert, "hydra_assault", "hawkeye"));
            Check(g1.Setup.Difficulty == Difficulty.Expert, "1단계 익스퍼트 시작");
            Check(prog.CampaignVillainExpert("hawkeye", Progress.RedSkullCampaign) == true,
                "1단계 시작 난이도가 캠페인 슬롯에 고정 저장");
            prog.FindCampaign("hawkeye").Stage = 1;
            var g2 = new Game(ui, 31641) { Progress = prog };
            g2.NewGame(new GameSetup("absorbing_man", Difficulty.Normal, "hydra_patrol", "hawkeye"));
            Check(g2.Setup.Difficulty == Difficulty.Expert,
                "2단계를 스탠다드로 골라도 익스퍼트로 강제", g2.Setup.Difficulty.ToString());
            Check(g2.Villain.Def.Code == g2.Scenario.Villains(Difficulty.Expert)[0],
                "강제된 난이도의 빌런 단계로 셋업", g2.Villain.Def.Code);

            // ── 반대 방향: 스탠다드로 시작한 캠페인은 익스퍼트로 바꿀 수 없다
            Progress prog2 = CampaignProgress("crossbones", "absorbing_man");
            var h1 = new Game(ui, 31642) { Progress = prog2 };
            h1.NewGame(new GameSetup("crossbones", Difficulty.Normal, "hydra_assault", "hawkeye"));
            Check(prog2.CampaignVillainExpert("hawkeye", Progress.RedSkullCampaign) == false,
                "스탠다드 시작도 고정 저장");
            prog2.FindCampaign("hawkeye").Stage = 1;
            var h2 = new Game(ui, 31643) { Progress = prog2 };
            h2.NewGame(new GameSetup("absorbing_man", Difficulty.Expert, "hydra_patrol", "hawkeye"));
            Check(h2.Setup.Difficulty == Difficulty.Normal,
                "2단계를 익스퍼트로 골라도 스탠다드로 강제", h2.Setup.Difficulty.ToString());
            Check(h2.Villain.Def.Code == h2.Scenario.Villains(Difficulty.Normal)[0],
                "스탠다드 빌런 단계로 셋업", h2.Villain.Def.Code);

            // ── 저장/불러오기에도 고정값이 남는다
            string tmp = Path.Combine(Path.GetTempPath(), "mc-v31640-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ProgressStore.Save(prog, tmp);
                Progress loaded = ProgressStore.Load(tmp);
                Check(loaded.CampaignVillainExpert("hawkeye", Progress.RedSkullCampaign) == true,
                    "저장/불러오기 뒤에도 빌런 난이도 고정 유지");
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
            }

            // ── 캠페인 초기화(1단계부터 되돌리기)하면 다시 정할 수 있다
            prog.RollbackCampaign("hawkeye", 1);
            Check(prog.CampaignVillainExpert("hawkeye", Progress.RedSkullCampaign) == null,
                "캠페인 초기화하면 빌런 난이도 고정 해제");
            Check(prog.LockCampaignVillainDifficulty("hawkeye", Progress.RedSkullCampaign, Difficulty.Normal)
                    == Difficulty.Normal,
                "초기화 뒤 다른 난이도로 다시 시작 가능");

            // ── 듀오 캠페인도 1P 슬롯 기준으로 고정된다
            Progress duoProg = CampaignProgress("crossbones", "absorbing_man");
            var d1 = new Game(ui, 31644) { Progress = duoProg };
            d1.NewGame(new GameSetup("crossbones", Difficulty.Expert, "hydra_assault", "hawkeye", "spider-woman"));
            Check(duoProg.CampaignVillainExpert("hawkeye", Progress.RedSkullCampaign) == true,
                "듀오 캠페인 빌런 난이도 1P 슬롯에 고정");
            duoProg.FindCampaign("hawkeye").Stage = 1;
            var d2 = new Game(ui, 31645) { Progress = duoProg };
            d2.NewGame(new GameSetup("absorbing_man", Difficulty.Normal, "hydra_patrol", "hawkeye", "spider-woman"));
            Check(d2.Setup.Difficulty == Difficulty.Expert,
                "듀오 다음 단계도 고정 난이도로 강제", d2.Setup.Difficulty.ToString());
        }
    }
}
