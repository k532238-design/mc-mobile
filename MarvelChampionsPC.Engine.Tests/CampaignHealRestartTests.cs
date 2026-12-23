using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 캠페인 셋업 치료 후 판을 끄고 같은 시나리오를 다시 켜면 치료 선택지가
        // 다시 떠야 한다(2026-12-21 보고). 비용(유닛·의무)은 승리 기록 때만
        // 캠페인 세이브에 반영되므로, 버린 판에서는 비용이 사라지지 않는다.
        private static void CampaignHealRestart()
        {
            Section("캠페인 셋업 치료 — 끄고 같은 시나리오 재시작 시 선택지 재제시");

            // GMW: 유닛 1개로 치료 → 끄고 재시작 → 치료 선택지가 다시 뜨고 유닛도 그대로.
            var titles = new List<string>();
            Game g = GmwExpertCollector1(titles, heal: true, onHeal: null);
            // GmwExpertCollector1은 유닛 2개에서 시작한다. 승리 전에는 차감되지 않는다.
            Check(g.Progress.FindGmw("spider-woman").RecordFor("spider-woman").Units == 2,
                "GMW 치료 유닛은 승리 기록 전에는 차감되지 않는다");
            g.CommitPendingGmwHealUnits(g.Progress.FindGmw("spider-woman"));
            Check(g.Progress.FindGmw("spider-woman").RecordFor("spider-woman").Units == 1,
                "GMW 치료 유닛은 승리 기록 때 1개 차감된다");

            // 유닛이 딱 1개 남은 상태로 치료하고 끈 뒤 같은 시나리오 재시작.
            Progress cp = g.Progress;
            cp.FindGmw("spider-woman").PartyHp = new List<int> { 5 };
            var titles2 = new List<string>();
            var ui2 = new StubUi();
            ui2.Chooser = p =>
            {
                titles2.Add(p.Title);
                if (p.Title == "체력 회복 선택") return 0;
                if (p.Title == "컬렉터 (II)") return 1;
                return p.Cancelable ? -1 : 0;
            };
            var g2 = new Game(ui2, 20261221) { Progress = cp };
            g2.NewGame(new GameSetup("collector1", Difficulty.Expert, null, "spider-woman"));
            Check(titles2.Contains("체력 회복 선택"),
                "GMW 치료 후 재시작해도 치료 선택지가 다시 뜬다",
                string.Join(" → ", titles2));
            Check(cp.FindGmw("spider-woman").RecordFor("spider-woman").Units == 1,
                "GMW 재시작 치료도 승리 전에는 유닛이 그대로다");

            // 레드 스컬: 의무로 치료 → 끄고 재시작 → 의무가 한 장 더 쌓이지 않고
            // 치료 선택지가 다시 뜬다.
            var prog = CampaignProgress("crossbones");
            prog.CampaignOf("hawkeye");
            prog.SetCampaignExpert("hawkeye", Progress.RedSkullCampaign, true);
            prog.FindCampaign("hawkeye").Hp = 4;
            var rsTitles = new List<string>();
            var rsUi = new StubUi
            {
                Chooser = p =>
                {
                    rsTitles.Add(p.Title);
                    return p.Title == "체력 회복 선택" ? 0 : 0;
                }
            };
            var rs1 = new Game(rsUi, 11) { Progress = prog };
            rs1.NewGame(new GameSetup("crossbones", Difficulty.Expert, "hydra_assault", "hawkeye"));
            Check(rs1.Identity.Damage == 0, "레드 스컬 의무 치료로 전체 회복");
            Check(prog.FindCampaign("hawkeye").RecordFor("hawkeye").Obligations.Count == 0,
                "레드 스컬 의무는 승리 기록 전에는 세이브에 기록되지 않는다");

            prog.FindCampaign("hawkeye").Hp = 4;
            rsTitles.Clear();
            var rs2 = new Game(rsUi, 12) { Progress = prog };
            rs2.NewGame(new GameSetup("crossbones", Difficulty.Expert, "hydra_assault", "hawkeye"));
            Check(rsTitles.Contains("체력 회복 선택"),
                "레드 스컬 치료 후 재시작해도 치료 선택지가 다시 뜬다",
                string.Join(" → ", rsTitles));
            var rs2Obligations = rs2.Deck.Concat(rs2.Hand).Concat(rs2.Play).Concat(rs2.Discard)
                .Where(c => Progress.CampaignObligations.Contains(c.Def.Code)).ToList();
            Check(rs2Obligations.Count == 1,
                "레드 스컬 재시작에서 의무가 한 장 더 쌓이지 않는다",
                string.Join(",", rs2Obligations.Select(c => c.Def.Code)));
            rs2.CommitPendingRsHealObligations(prog.FindCampaign("hawkeye"));
            Check(prog.FindCampaign("hawkeye").RecordFor("hawkeye").Obligations.Count == 1,
                "레드 스컬 의무는 승리 기록 때 세이브에 기록된다");

            // 앱을 껐다 켠 경우 — progress.json 저장/불러오기를 거친 뒤에도
            // 같은 시나리오 재진입에서 치료 선택지가 다시 떠야 한다(2026-12-23 보고).
            var prog3 = CampaignProgress("crossbones");
            prog3.CampaignOf("hawkeye");
            prog3.SetCampaignExpert("hawkeye", Progress.RedSkullCampaign, true);
            prog3.FindCampaign("hawkeye").Hp = 4;
            var titles3 = new List<string>();
            var ui3 = new StubUi
            {
                Chooser = p =>
                {
                    titles3.Add(p.Title);
                    return p.Title == "체력 회복 선택" ? 0 : 0;
                }
            };
            var rsA = new Game(ui3, 21) { Progress = prog3 };
            rsA.NewGame(new GameSetup("crossbones", Difficulty.Expert, "hydra_assault", "hawkeye"));
            Check(titles3.Contains("체력 회복 선택"), "레드 스컬 첫 진입 치료 선택지");
            string tmpPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "mc-progress-heal-restart-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ProgressStore.Save(prog3, tmpPath);
                Progress loaded = ProgressStore.Load(tmpPath);
                loaded.AutoSave = false;
                titles3.Clear();
                var rsB = new Game(ui3, 22) { Progress = loaded };
                rsB.NewGame(new GameSetup("crossbones", Difficulty.Expert, "hydra_assault", "hawkeye"));
                Check(titles3.Contains("체력 회복 선택"),
                    "레드 스컬 치료 후 앱 재시작·재진입에도 치료 선택지가 다시 뜬다",
                    string.Join(" → ", titles3));
                Check(rsB.Identity.Damage == 0, "레드 스컬 재진입 치료로 전체 회복");
            }
            finally
            {
                try { System.IO.File.Delete(tmpPath); } catch { }
            }

            // 만피(첫 시나리오·피해 없음)에서는 의무를 넣는 치료 선택 자체가
            // 뜨면 안 된다 — 의무 4장이 만피 치료로 소모되면 뒤 시나리오에서
            // 치료 선택지가 사라진다(2026-12-23 보고).
            var prog4 = CampaignProgress("crossbones");
            prog4.CampaignOf("hawkeye");
            prog4.SetCampaignExpert("hawkeye", Progress.RedSkullCampaign, true);
            var titles4 = new List<string>();
            var ui4 = new StubUi
            {
                Chooser = p =>
                {
                    titles4.Add(p.Title);
                    return 0;
                }
            };
            var rsFull = new Game(ui4, 23) { Progress = prog4 };
            rsFull.NewGame(new GameSetup("crossbones", Difficulty.Expert, "hydra_assault", "hawkeye"));
            Check(!titles4.Contains("체력 회복 선택"),
                "레드 스컬 만피에서는 치료 선택지가 뜨지 않는다",
                string.Join(" → ", titles4));

            // 사용자 재현(2026-12-23): 치료받고 재도전을 반복하다가 메인 메뉴로
            // 나갔다 다시 들어오면 그때부터 치료 선택지가 안 뜬다.
            // 2단계 시나리오에서 치료 → 재도전 3회(매번 치료) → 저장/불러오기
            // (메인 메뉴 이탈·재진입 상당) → 재진입에서도 선택지가 떠야 한다.
            var prog5 = CampaignProgress("crossbones", "absorbing_man");
            prog5.CampaignOf("hawkeye");
            prog5.SetCampaignExpert("hawkeye", Progress.RedSkullCampaign, true);
            prog5.FindCampaign("hawkeye").Stage = 1;
            prog5.FindCampaign("hawkeye").Hp = 4;
            var titles5 = new List<string>();
            var ui5 = new StubUi
            {
                Chooser = p =>
                {
                    titles5.Add(p.Title);
                    return p.Title == "체력 회복 선택" ? 0 : 0;
                }
            };
            for (int attempt = 0; attempt < 4; attempt++)
            {
                titles5.Clear();
                var retry = new Game(ui5, 100 + attempt) { Progress = prog5 };
                retry.NewGame(new GameSetup("absorbing_man", Difficulty.Expert, null, "hawkeye"));
                Check(titles5.Contains("체력 회복 선택"),
                    $"레드 스컬 재도전 {attempt}회차에도 치료 선택지가 뜬다",
                    string.Join(" → ", titles5));
                Check(retry.Identity.Damage == 0,
                    $"레드 스컬 재도전 {attempt}회차 치료로 전체 회복");
            }
            string tmpPath5 = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "mc-progress-heal-menu-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ProgressStore.Save(prog5, tmpPath5);
                Progress loaded5 = ProgressStore.Load(tmpPath5);
                loaded5.AutoSave = false;
                titles5.Clear();
                var reenter = new Game(ui5, 200) { Progress = loaded5 };
                reenter.NewGame(new GameSetup("absorbing_man", Difficulty.Expert, null, "hawkeye"));
                Check(titles5.Contains("체력 회복 선택"),
                    "레드 스컬 메인 메뉴 이탈·재진입 후에도 치료 선택지가 뜬다",
                    string.Join(" → ", titles5));
                // 메뉴에서 난이도를 스탠다드로 골라 들어와도 캠페인 저장값
                // (익스퍼트 캠페인)이 치료 선택을 유지해야 한다.
                titles5.Clear();
                var reenterNormal = new Game(ui5, 201) { Progress = loaded5 };
                reenterNormal.NewGame(new GameSetup("absorbing_man", Difficulty.Normal, null, "hawkeye"));
                Check(titles5.Contains("체력 회복 선택"),
                    "레드 스컬 메뉴 재진입(스탠다드 선택)에도 치료 선택지가 뜬다",
                    string.Join(" → ", titles5));
            }
            finally
            {
                try { System.IO.File.Delete(tmpPath5); } catch { }
            }

            // 듀오 같은 순서: 두 플레이어 모두 치료 → 재도전 반복 →
            // 저장/불러오기(메인 메뉴 이탈·재진입 상당) → 두 명 모두 다시 떠야 한다.
            var prog6 = CampaignProgress("crossbones", "absorbing_man");
            prog6.CampaignOf("hawkeye");
            prog6.SetCampaignExpert("hawkeye", Progress.RedSkullCampaign, true);
            CampaignSave save6 = prog6.FindCampaign("hawkeye");
            save6.Stage = 1;
            save6.Duo = true;
            save6.Hp = 4;
            save6.PartyHp = new List<int> { 4, 3 };
            var titles6 = new List<string>();
            var ui6 = new StubUi
            {
                Chooser = p =>
                {
                    titles6.Add(p.Title);
                    return p.Title == "체력 회복 선택" ? 0 : 0;
                }
            };
            for (int attempt = 0; attempt < 4; attempt++)
            {
                titles6.Clear();
                var setup6 = new GameSetup("absorbing_man", Difficulty.Expert, null, "hawkeye")
                {
                    PlayerCount = 2,
                    HeroKey2 = "spider-woman"
                };
                var retry6 = new Game(ui6, 300 + attempt) { Progress = prog6 };
                retry6.NewGame(setup6);
                Check(titles6.Count(t => t == "체력 회복 선택") == 2,
                    $"레드 스컬 듀오 재도전 {attempt}회차 두 명 모두 치료 선택지가 뜬다",
                    string.Join(" → ", titles6));
            }
            string tmpPath6 = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "mc-progress-heal-duo-menu-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ProgressStore.Save(prog6, tmpPath6);
                Progress loaded6 = ProgressStore.Load(tmpPath6);
                loaded6.AutoSave = false;
                titles6.Clear();
                var setupRe = new GameSetup("absorbing_man", Difficulty.Normal, null, "hawkeye")
                {
                    PlayerCount = 2,
                    HeroKey2 = "spider-woman"
                };
                var reenter6 = new Game(ui6, 400) { Progress = loaded6 };
                reenter6.NewGame(setupRe);
                Check(titles6.Count(t => t == "체력 회복 선택") == 2,
                    "레드 스컬 듀오 메인 메뉴 이탈·재진입 후에도 두 명 모두 치료 선택지가 뜬다",
                    string.Join(" → ", titles6));
            }
            finally
            {
                try { System.IO.File.Delete(tmpPath6); } catch { }
            }

            // 구세이브 복구: 비용이 선택 즉시 기록되던 시절 치료하고 끄기를 반복해
            // 의무 4장이 다 기록된 세이브(1단계 클리어 상태라 확정 가능한 의무는 0장)는
            // 초과 기록이 덜어져 치료 선택지가 다시 떠야 한다(2026-12-23 재보고).
            var prog7 = CampaignProgress("crossbones", "absorbing_man");
            prog7.CampaignOf("hawkeye");
            prog7.SetCampaignExpert("hawkeye", Progress.RedSkullCampaign, true);
            CampaignSave save7 = prog7.FindCampaign("hawkeye");
            save7.Stage = 1;
            save7.Hp = 4;
            save7.Obligations.AddRange(Progress.CampaignObligations);
            save7.RecordFor("hawkeye").Obligations.AddRange(Progress.CampaignObligations);
            var titles7 = new List<string>();
            var ui7 = new StubUi
            {
                Chooser = p =>
                {
                    titles7.Add(p.Title);
                    return p.Title == "체력 회복 선택" ? 0 : 0;
                }
            };
            // 복구는 progress.json 불러오기 때 일어난다(앱 업데이트 후 첫 실행).
            string tmpPath7 = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "mc-progress-heal-repair-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ProgressStore.Save(prog7, tmpPath7);
                Progress loaded7 = ProgressStore.Load(tmpPath7);
                loaded7.AutoSave = false;
                Check(loaded7.FindCampaign("hawkeye").RecordFor("hawkeye").Obligations.Count == 0,
                    "레드 스컬 단계상 불가능한 의무 기록은 불러올 때 덜어진다",
                    string.Join(",", loaded7.FindCampaign("hawkeye").RecordFor("hawkeye").Obligations));
                var reenter7 = new Game(ui7, 500) { Progress = loaded7 };
                reenter7.NewGame(new GameSetup("absorbing_man", Difficulty.Expert, null, "hawkeye"));
                Check(titles7.Contains("체력 회복 선택"),
                    "레드 스컬 구세이브 의무 초과 기록 복구 후 치료 선택지가 다시 뜬다",
                    string.Join(" → ", titles7));
            }
            finally
            {
                try { System.IO.File.Delete(tmpPath7); } catch { }
            }
        }
    }
}
