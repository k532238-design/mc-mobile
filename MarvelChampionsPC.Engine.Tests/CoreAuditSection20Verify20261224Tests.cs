using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>구간 20 재검수(2026-12-24) — 수호 주문 최종 피해 시점·본문 무효 구멍 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection20Verify20261224(StubUi ui)
        {
            Section("구간20 재검수 구멍 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // E3 — 수호 주문은 방어 선언 전 창에서 제시되지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "adam-warlock");
                g.Form = Form.Hero;
                GiveCard(g, "21061");
                var offers = g.MtsAttackInterruptOffers(new int[] { 3 }, g.Villain, true);
                Check(!offers.Any(o => o.Code == "21061"), "E3 수호 주문 방어 선언 전 미제시");
            }
            // E3 — 최종 피해만큼 덱 위를 버리고 모두 방지한다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "adam-warlock");
                g.Form = Form.Hero;
                GiveCard(g, "21061");
                int deckBefore = g.Deck.Count;
                ui.Chooser = p => 0;
                int remaining = g.MtsOfferShieldSpell(4, g.Villain);
                Check(remaining == 0, "E3 수호 주문 최종 피해 모두 방지");
                Check(g.Deck.Count == deckBefore - 4, "E3 수호 주문 최종 피해만큼 버림", deckBefore + "→" + g.Deck.Count);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }
            // E3 — 덱이 모자라면 제시하지 않는다(재순환 뒤 더 버리지 않으므로)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "adam-warlock");
                g.Form = Form.Hero;
                GiveCard(g, "21061");
                while (g.Deck.Count > 2) { g.Discard.Add(g.Deck[0]); g.Deck.RemoveAt(0); }
                bool asked = false;
                ui.Chooser = p => { asked = true; return 0; };
                int remaining = g.MtsOfferShieldSpell(4, g.Villain);
                Check(remaining == 4 && !asked, "E3 수호 주문 덱 부족 시 미제시");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }
            // A7 — 주문 환경 본문이 무효면 마지막 카운터가 제거돼도 효과·버림이 없다
            {
                Game g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "adam-warlock");
                Card spell = g.Play.FirstOrDefault(c => c.Def.Code == "21076") ?? g.NewCard("21076");
                if (!g.Play.Contains(spell)) { spell.Zone = Zone.Play; g.Play.Add(spell); }
                spell.Counters = 1;
                g.VivianBlankedCards.Add(spell);
                int damageBefore = g.Identity.Damage;
                g.MtsRemoveInvocationCounter(spell, "검수");
                Check(g.Play.Contains(spell), "A7 주문 환경 본문 무효 시 버려지지 않음");
                Check(g.Identity.Damage == damageBefore, "A7 주문 환경 본문 무효 시 효과 없음");
            }
            // P2/A3 — 생크추어리 본문이 무효면 플레이어 카드 피해 차단이 꺼진다
            {
                Game g = NewSetup(ui, "thanos", Difficulty.Normal, "black_order", "spectrum");
                Card sanctuary = g.SideSchemes.FirstOrDefault(s => s.Def.Code == "21116");
                Check(sanctuary != null, "P2 생크추어리 셋업");
                if (sanctuary != null && g.Villain != null)
                {
                    int amount = 3;
                    Check(g.MtsInterceptDamage(g.Villain, ref amount, "기본 공격"), "P2 생크추어리 플레이어 피해 차단");
                    g.VivianBlankedCards.Add(sanctuary);
                    amount = 3;
                    Check(!g.MtsInterceptDamage(g.Villain, ref amount, "기본 공격") && amount >= 2,
                        "A3 생크추어리 본문 무효 시 차단 없음");
                }
            }
        }
    }
}
