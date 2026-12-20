using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-19 — 동료 호크아이(04011, 케이트 비숍) "카드 버리고 피해"가
    /// 발동 안 된다는 보고. 엔진 효과 자체는 정상이고, 모바일에서 버린 카드
    /// 확인 창을 탭한 클릭이 보드 빈 공간 탭으로 새어 피해 대상 선택을
    /// 취소하던 것이 원인이었다(app.js #reveal stopPropagation으로 수정).
    /// 여기서는 엔진 쪽 흐름(버릴 카드 선택 → 소진·버림 → 대상 선택 → 피해
    /// X=인쇄 자원 수)을 고정한다.
    /// </summary>
    public static partial class Program
    {
        private static void KateBishopDiscardDamage(StubUi ui)
        {
            Section("케이트 비숍(04011) 버리고 피해 (2026-12-19)");
            ui.MultiChooser = null;
            ui.PayOverride = null;

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card kate = g.NewCard("04011");
            kate.Zone = Zone.Play;
            kate.MaxHp = kate.Def.Hp;
            g.Play.Add(kate);
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card energy = g.NewCard("01088");   // 에너지 — 인쇄 자원 2개
            energy.Zone = Zone.Hand;
            g.Hand.Add(energy);
            ui.Prompts.Clear();
            int villainDmg0 = g.Villain.Damage;
            ui.Chooser = p => 0;   // 버릴 카드(손패 1장) → 대상(빌런이 첫 후보)
            g.ActivateCard(kate);
            Check(kate.Exhausted, "케이트 비숍 — 행동 비용으로 소진된다");
            Check(g.Discard.Contains(energy) && !g.Hand.Contains(energy),
                "케이트 비숍 — 고른 손패가 버려진다");
            Check(g.Villain.Damage == villainDmg0 + 2,
                "케이트 비숍 — 인쇄 자원 2개짜리 카드를 버리면 피해 2점",
                villainDmg0 + " → " + g.Villain.Damage);
            Check(ui.Prompts.Any(p => p.Title != null && p.Title.Contains("피해 2")),
                "케이트 비숍 — 버린 뒤 피해 대상 선택 창이 뜬다");
        }
    }
}
