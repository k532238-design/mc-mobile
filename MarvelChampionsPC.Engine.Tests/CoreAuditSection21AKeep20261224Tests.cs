using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간 21 덩어리 A — E1-E3 수정, P1·P5 현행 유지 킵(2026-12-24).</summary>
    public static partial class Program
    {
        private static void CoreAuditSection21AKeep20261224(StubUi ui)
        {
            Section("전수조사 구간21 덩어리A E1-E3·P1/P5 유지 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // E1 — 로키 셋업: 건틀렛이 실제 로키에게 장착되고, 교체 뒤에도 승계되며,
            //      스톤이 없을 때 건틀렛 해결로 스톤 덱 맨 위가 놓인다.
            {
                Game g = NewSetup(ui, "loki", Difficulty.Normal, "enchantress", "spectrum");
                Check(g.MtsGauntlet != null && g.MtsGauntlet.Def.Code == "21129",
                    "E1 로키 — 건틀렛 참조 존재");
                Check(g.Villain.Attachments.Contains(g.MtsGauntlet) && g.MtsGauntlet.Host == g.Villain,
                    "E1 로키 — 건틀렛이 등장한 로키에게 장착", g.Villain.Def.Code);
                Card firstVillain = g.Villain;
                g.MtsSwapLoki("테스트");
                Check(g.Villain != firstVillain && g.Villain.Attachments.Contains(g.MtsGauntlet)
                        && g.MtsGauntlet.Host == g.Villain,
                    "E1 로키 — 분신 교체 뒤에도 건틀렛 승계", g.Villain.Def.Code);
                foreach (Card stone in g.AllPlay.Where(c => Game.IsInfinityStone(c)).ToList())
                    g.Play.Remove(stone);
                int deckBefore = g.MtsStoneDeck.Count;
                g.MtsResolveGauntlet();
                Check(g.AllPlay.Any(c => Game.IsInfinityStone(c)) && g.MtsStoneDeck.Count == deckBefore - 1,
                    "E1 로키 — 건틀렛 해결로 스톤 덱 맨 위 배치",
                    deckBefore + "→" + g.MtsStoneDeck.Count);
            }

            // E2 — 부자연스러운 폭풍(21159)은 부가 음모라 SideSchemes에서 찾아야 한다.
            //      플레이어 카드 효과 준비(TryReady)는 히어로·동료 모두 막고, 사라지면 풀린다.
            {
                Game g = NewSetup(ui, "hela", Difficulty.Normal, "frost_giants", "spectrum");
                Card ally = g.NewCard("01020"); ally.Zone = Zone.Play; g.Play.Add(ally);
                Card storm = g.NewCard("21159");
                g.PutSideScheme(storm, "테스트");
                Check(g.SideSchemes.Contains(storm), "E2 폭풍 — 부가 음모로 플레이 영역에 있음");
                Check(ally.Exhausted, "E2 폭풍 — 공개될 때 동료 소진(기존 동작)");
                g.Form = Form.Hero;   // 구간21 재검수 — 원문 "Heroes"라 히어로 형태만 차단
                g.Identity.Exhausted = true;
                Check(!g.TryReady(g.Identity, "테스트") && g.Identity.Exhausted,
                    "E2 폭풍 — 히어로 카드 효과 준비 차단");
                Check(!g.TryReady(ally, "테스트") && ally.Exhausted,
                    "E2 폭풍 — 동료 카드 효과 준비 차단");
                g.SideSchemes.Remove(storm);
                Check(g.TryReady(g.Identity, "테스트") && !g.Identity.Exhausted,
                    "E2 폭풍 — 사라지면 히어로 준비 가능");
                Check(g.TryReady(ally, "테스트") && !ally.Exhausted,
                    "E2 폭풍 — 사라지면 동료 준비 가능");
            }

            // E3 — 서리 거인(21157) ★부스트: 빌런 단계 일반 공격을 동료가 방어해
            //      피해를 받으면 그 동료가 기절한다(아이덴티티 무피해여도).
            {
                Game g = NewSetup(ui, "hela", Difficulty.Normal, "frost_giants", "spectrum");
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card ally = g.NewCard("04032"); ally.Zone = Zone.Play; g.Play.Add(ally);
                Card boost = g.NewCard("21157"); boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                int idBefore = g.Identity.Damage;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "ally" && o.Enabled);
                        if (i >= 0) return i;
                    }
                    int a = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ally));
                    if (a >= 0) return a;
                    return p.Cancelable ? -1 : 0;
                };
                g.VillainActivation();
                Check(ally.Damage > 0 && g.Identity.Damage == idBefore,
                    "E3 서리 거인 — 동료가 방어해 피해, 아이덴티티 무피해",
                    "ally=" + ally.Damage + " id=" + g.Identity.Damage);
                Check(ally.Stunned, "E3 서리 거인 — 피해받은 동료 기절");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // P1 유지 — 환영의 대가(21173): 강인함이 먼저 막으면 난입이 발동하지 않고
            //      (조우 덱 맨 위·환영의 대가 모두 유지), 강인함이 없으면 배반을 버리고
            //      공격 피해를 모두 방지하며 환영의 대가를 버린다.
            {
                Game g = NewSetup(ui, "loki", Difficulty.Normal, "enchantress", "spectrum");
                if (g.Villain.Def.Code == "21160") g.MtsSwapLoki("테스트");
                Card illusion = g.NewCard("21173"); illusion.Zone = Zone.Play;
                illusion.Host = g.Villain; g.Villain.Attachments.Add(illusion);
                Card top = g.NewCard("21174"); top.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, top);
                g.Villain.Status |= Status.Tough;
                int dmgBefore = g.Villain.Damage;
                g.DealDamage(g.Villain, 2, false, "기본 공격");
                Check(g.Villain.Damage == dmgBefore && !g.Villain.Tough,
                    "P1 환영의 대가 — 강인함이 먼저 피해를 막음");
                Check(g.EncounterDeck.Count > 0 && g.EncounterDeck[0] == top
                        && g.Villain.Attachments.Contains(illusion),
                    "P1 환영의 대가 — 강인함 중에는 난입 미발동(맨 위·장착 유지)");
                g.DealDamage(g.Villain, 2, false, "기본 공격");
                Check(g.Villain.Damage == dmgBefore && g.EncounterDiscard.Contains(top)
                        && !g.Villain.Attachments.Contains(illusion),
                    "P1 환영의 대가 — 강인함 없으면 배반으로 피해 방지 후 버림");
            }

            // P5 유지 — 기절로 취소된 활성화에서는 건틀렛을 처리하지 않는다
            //      (스톤 특수·새 스톤 배치 모두 없음).
            {
                Game g = NewSetup(ui, "loki", Difficulty.Normal, "enchantress", "spectrum");
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                int stonesBefore = g.AllPlay.Count(c => Game.IsInfinityStone(c));
                int deckBefore = g.MtsStoneDeck.Count;
                int discardBefore = g.MtsStoneDiscard.Count;
                g.Villain.Status |= Status.Stunned;
                g.VillainActivation();
                Check(!g.Villain.Stunned, "P5 건틀렛 — 기절 제거로 활성화 취소");
                Check(g.AllPlay.Count(c => Game.IsInfinityStone(c)) == stonesBefore
                        && g.MtsStoneDeck.Count == deckBefore
                        && g.MtsStoneDiscard.Count == discardBefore,
                    "P5 건틀렛 — 취소된 활성화에서는 스톤 미처리",
                    stonesBefore + "/" + deckBefore + "/" + discardBefore);
            }
        }
    }
}
