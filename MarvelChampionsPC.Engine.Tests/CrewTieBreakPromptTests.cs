using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-19 — 기다리고 있었어!(부스트) 동률 선택 창 맨 아래에
    /// "첫 번째" 버튼이 떠서 버그로 보였다. 원인은 취소 버튼 문구에
    /// "첫 번째"(취소하면 동률 첫 후보)를 넣어 둔 것 — 동률이면 첫 번째
    /// 플레이어가 반드시 골라야 하므로 취소 자체가 없어야 한다.
    /// 같은 형태(활성 카운터 이동·광기의 천재)도 함께 null로 맞췄다.
    /// </summary>
    public static partial class Program
    {
        private static void CrewTieBreakPrompt(StubUi ui)
        {
            Section("렉킹 크루 동률 선택 창 취소 버튼 없음 (2026-12-19)");
            ui.MultiChooser = null;
            ui.PayOverride = null;

            Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
            // 부가 음모 위협: 가장 적은 쪽 0·1 동률, 가장 많은 쪽 2·3 동률.
            int[] threats = { 2, 2, 5, 5 };
            for (int i = 0; i < g.CrewSchemes.Count && i < threats.Length; i++)
                g.CrewSchemes[i].Threat = threats[i];

            // ① 가장 적은 쪽 동률(기다리고 있었어! 부스트 경로) — 두 번째를 고른다.
            ui.Prompts.Clear();
            ui.Chooser = p => 1;
            int least = g.CrewLeastThreatIndex("기다리고 있었어!(부스트)");
            ChoicePrompt p1 = ui.Prompts.LastOrDefault();
            Check(p1 != null && p1.Options.Count == 2,
                "동률 빌런 2명만 선택지로 뜬다", p1 == null ? "창 없음" : p1.Options.Count.ToString());
            Check(p1 != null && p1.CancelLabel == null && !p1.Cancelable,
                "\"첫 번째\" 취소 버튼이 없다");
            Check(least == 1, "고른 두 번째 빌런이 적용된다", least.ToString());

            // ② 가장 많은 쪽 동률(활성 카운터 이동 경로) — 첫 번째를 고른다.
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.V311CrewActiveToMostThreat("테스트");
            ChoicePrompt p2 = ui.Prompts.LastOrDefault();
            Check(p2 != null && p2.Options.Count == 2,
                "활성 카운터 동률도 빌런 2명만 뜬다", p2 == null ? "창 없음" : p2.Options.Count.ToString());
            Check(p2 != null && p2.CancelLabel == null && !p2.Cancelable,
                "활성 카운터 창에도 \"첫 번째\" 취소 버튼이 없다");
            Check(g.ActiveCrewIndex == 2, "고른 빌런으로 활성 카운터가 옮겨간다", g.ActiveCrewIndex.ToString());
            // 2026-12-22 — 선택지에 빌런 카드 코드가 실려야 모바일에서 카드 그림+
            // 롱프레스 상세로 뜬다(없으면 이름 버튼만 뜨고 창이 훨씬 컸다).
            Check(p1 != null && p1.Options.All(o => !string.IsNullOrEmpty(o.CardCode)),
                "동률 선택지마다 빌런 카드 코드가 있다");
            Check(p2 != null && p2.Options.All(o => !string.IsNullOrEmpty(o.CardCode)),
                "활성 카운터 선택지마다 빌런 카드 코드가 있다");

            ui.Chooser = p => 0;
        }
    }
}
