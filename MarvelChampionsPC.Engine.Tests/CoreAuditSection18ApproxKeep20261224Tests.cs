using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection18ApproxKeep20261224(StubUi ui)
        {
            Section("전수조사 구간18 근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // A5 클린타르의 광란 후보 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "venom", 18);
                Card s = g.NewCard("20024"); s.Zone = Zone.Play; s.Threat = 3; g.SideSchemes.Add(s);
                Card m = g.NewCard("20025"); m.Zone = Zone.Play; g.Minions.Add(m); // 격노한 심비오트 — [[심비오트]] 하수인
                Check(g.ThreatRemovalBlockedForCandidate(s, ThreatRemovalSource.Direct),
                    "A5 공생체 하수인이 있으면 20024 후보 제외");
            }
            // A8 피해 없는 격파에서도 죽기엔 너무 고집스러워
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 18);
                g.ChangeHeroForm(false);
                Card c = g.NewCard("19011"); c.Zone = Zone.Play; g.Play.Add(c);
                g.Identity.Damage = 0;
                Check(g.Wave3DraxClingToLife() && c.Zone == Zone.Removed,
                    "A8 피해 0 격파에서도 19011 격발·제거 영역");
            }
            // A1 카드 효과 공격에도 제압 제시 (직접 AttackPlayer)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 18);
                g.ChangeHeroForm(false); g.TestFreePlay = true;
                g.TestAddToHand("19018");
                int before = g.Identity.Damage;
                g.AttackPlayer(5, false, false, "카드 효과 공격", true, g.Villain);
                Check(g.Identity.Damage - before <= 2, "A1 카드 효과 빌런 공격에 제압 -3 적용");
            }
        }
    }
}
