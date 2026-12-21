using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // GMW 익스퍼트 셋업 순서(2026-12-17 지시서 6번): 캠페인 셋업(남은 체력 설정 →
        // 유닛 1개로 인쇄 체력까지 회복)이 시나리오/빌런 When Revealed 보다 먼저다.
        // 예전에는 콜렉터 (II) 공개 효과(덱 맨 위 수집품/피해 3)가 먼저 떠서,
        // 그 피해 3까지 유닛 회복으로 공짜로 메꿀 수 있었다.
        private static void GmwExpertSetupOrder()
        {
            Section("GMW 익스퍼트 셋업 순서 — 유닛 회복이 콜렉터 (II) 공개보다 먼저");

            // 회복을 고른 경우: 남은 체력 5/11 → 유닛 1개로 전체 회복 → 콜렉터 (II) 피해 3.
            var titles = new List<string>();
            string healMessage = null;
            string healButton = null;
            Game g = GmwExpertCollector1(titles, heal: true,
                onHeal: p => { healMessage = p.Message; healButton = p.Options[0].Label; });
            int healAt = titles.IndexOf("체력 회복 선택");
            int collectorAt = titles.IndexOf("컬렉터 (II)");
            Check(healAt >= 0 && collectorAt > healAt,
                "유닛 회복 창이 콜렉터 (II) 공개 창보다 먼저 뜬다",
                string.Join(" → ", titles));
            Check(healMessage != null && healMessage.Contains("유닛 비용: 2"),
                "회복 창에 보유 유닛이 '유닛 비용: 2' 로 표시된다", healMessage ?? "null");
            Check(healButton == "유닛 1개 써서 회복한다",
                "회복 버튼 문구", healButton ?? "null");
            Check(g.Identity.Damage == 3,
                "전체 회복 뒤 콜렉터 (II) 피해 3만 남는다(피해까지 메꿀 수 없음)",
                "피해 " + g.Identity.Damage + "/" + g.Identity.MaxHp);
            // 유닛 차감은 승리 기록 때 반영된다(치료하고 끄고 재시작하면 다시 묻기 위해).
            Check(g.Progress.FindGmw("spider-woman").RecordFor("spider-woman").Units == 2,
                "유닛 차감은 승리 기록 전까지 보류");

            // 회복을 거른 경우: 남은 체력 5/11(피해 6) + 콜렉터 (II) 피해 3 = 피해 9, 유닛 그대로.
            titles = new List<string>();
            g = GmwExpertCollector1(titles, heal: false, onHeal: null);
            Check(titles.IndexOf("체력 회복 선택") >= 0 &&
                  titles.IndexOf("컬렉터 (II)") > titles.IndexOf("체력 회복 선택"),
                "회복을 거를 때도 순서는 같다", string.Join(" → ", titles));
            Check(g.Identity.Damage == 9,
                "회복을 거르면 이월 피해 6 + 콜렉터 (II) 피해 3",
                "피해 " + g.Identity.Damage + "/" + g.Identity.MaxHp);
            Check(g.Progress.FindGmw("spider-woman").RecordFor("spider-woman").Units == 2,
                "회복을 거르면 유닛 차감 없음");
        }

        private static Game GmwExpertCollector1(List<string> titles, bool heal,
            System.Action<ChoicePrompt> onHeal)
        {
            Progress cp = Progress.CreateNew();
            cp.AutoSave = false;
            if (!cp.Data.UnlockedHeroes.Contains("spider-woman")) cp.Data.UnlockedHeroes.Add("spider-woman");
            foreach (string key in new[] { "rhino", "klaw", "ultron", "risky_business", "mutagen_formula",
                                           "wrecking_crew", "crossbones", "absorbing_man", "taskmaster",
                                           "zola", "red_skull", "kang", "drang" })
                if (!cp.Data.UnlockedScenarios.Contains(key)) cp.Data.UnlockedScenarios.Add(key);
            GmwCampaign save = cp.GmwOf("spider-woman");
            save.Stage = 1;                 // 드랭 클리어 → 박물관 잠입(2단계) 열림
            save.ExpertCampaign = true;     // 익스퍼트 캠페인 모드
            save.VillainExpert = true;      // 빌런 난이도 익스퍼트 고정 → 콜렉터 (II) 시작
            save.PartyHp = new List<int> { 5 };
            save.RecordFor("spider-woman").Units = 2;
            save.SyncLegacy("spider-woman");

            var ui = new StubUi();
            ui.Chooser = p =>
            {
                titles.Add(p.Title);
                if (p.Title == "체력 회복 선택")
                {
                    if (onHeal != null) onHeal(p);
                    return heal ? 0 : -1;
                }
                if (p.Title == "컬렉터 (II)") return 1;   // 피해 3점을 받는다
                return p.Cancelable ? -1 : 0;
            };
            var g = new Game(ui, 20261217);
            g.Progress = cp;
            g.NewGame(new GameSetup("collector1", Difficulty.Expert, null, "spider-woman"));
            return g;
        }
    }
}
