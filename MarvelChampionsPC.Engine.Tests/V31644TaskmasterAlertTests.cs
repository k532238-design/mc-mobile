using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>태스크마스터 강제 반응(히어로 전환) 알림창 — 내용 표시 후 피해 적용.</summary>
    public static partial class Program
    {
        private static void V31644TaskmasterAlert(StubUi ui)
        {
            Section("태스크마스터 강제 반응 알림창");

            Game g = NewSetup(ui, "taskmaster", Difficulty.Normal, "hydra_patrol", "hawkeye");
            g.Form = Form.Hero;
            // 조우 덱 맨 위를 부스트 아이콘 2개 카드로 고정한다.
            Card top = g.EncounterDeck.FirstOrDefault(c => c.Def.Boost == 2) ?? g.EncounterDeck[0];
            g.EncounterDeck.Remove(top);
            g.EncounterDeck.Insert(0, top);
            int icons = top.Def.Boost;
            int dmg0 = g.Identity.Damage;
            ui.Prompts.Clear();

            g.Wave2OnFormChanged();

            ChoicePrompt alert = ui.Prompts.LastOrDefault(p => p.Title.Contains("태스크마스터"));
            Check(alert != null, "태스크마스터 강제 반응 알림창이 뜬다");
            Check(alert != null && alert.Message.Contains(top.Name) && alert.Message.Contains("부스트 아이콘"),
                "알림창에 버린 카드와 부스트 아이콘 수가 표시된다",
                alert != null ? alert.Message : "프롬프트 없음");
            Check(alert != null && !alert.Cancelable && alert.Options.Count == 1,
                "알림창은 확인 버튼만 있다 (취소 불가)");
            Check(g.EncounterDiscard.Contains(top), "조우 덱 맨 위 카드가 버려진다");
            Check(g.Identity.Damage == dmg0 + icons,
                "확인 뒤 부스트 아이콘 수만큼 피해를 받는다",
                $"피해 {dmg0}→{g.Identity.Damage}, 아이콘 {icons}");
        }
    }
}
