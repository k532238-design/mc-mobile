using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection17DecisionKeep20261224(StubUi ui)
        {
            Section("전수조사 구간17 확정 불가·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // A4 영광의 불꽃 뒤 들어온 가디언
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 17);
                g.Wave3FlameActiveCount = 1;
                Card ally = g.NewCard("17013"); ally.Zone = Zone.Play; g.Play.Add(ally); // 욘두 — [[가디언]] 동료
                g.Wave3ApplyFlameTo(ally);
                Check(ally.TempAtk == 2 && ally.TempThw == 2 && g.Wave3FlameTargets.Contains(ally),
                    "A4 뒤늦게 들어온 가디언도 영광의 불꽃 +2/+2·페이즈 끝 대상");
            }

            // A5 자매의 경쟁 조우 측 제거 허용, 플레이어 제거 차단
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 17);
                Card s = g.NewCard("18025"); s.Zone = Zone.Play; s.Threat = 3; g.SideSchemes.Add(s);
                Check(g.Wave3BlocksThreatRemoval(s, ThreatRemovalSource.Direct),
                    "A5 가모라 아닌 플레이어 제거 차단");
                Check(!g.Wave3BlocksThreatRemoval(s, ThreatRemovalSource.Encounter),
                    "A5 조우 측 위협 제거는 허용");
            }

            // A3 준비하라 후보는 소진 동료만 (준비된 동료만 있으면 효과 없음)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 17);
                g.TestFreePlay = true; g.ChangeHeroForm(false);
                Card ally = g.NewCard("17002"); ally.Zone = Zone.Play; ally.Exhausted = false; g.Play.Add(ally);
                Card ev = g.TestAddToHand("17016");
                g.PlayCard(ev);
                Check(!ally.Exhausted, "A3 준비된 동료는 준비하라 후보에서 제외");
            }
        }
    }
}
