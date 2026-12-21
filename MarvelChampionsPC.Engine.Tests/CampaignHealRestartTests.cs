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
        }
    }
}
