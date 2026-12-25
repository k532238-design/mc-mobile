using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection23ApproxKeep20261224(StubUi ui)
        {
            Section("전수조사 구간23 근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // A1 Elite 중복 진입 차단(구간19 공용)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", 23);
                Card a = g.NewCard("24065"); g.PutMinion(a);
                Card b = g.NewCard("24066"); g.PutMinion(b);
                Check(g.Minions.Contains(a) && g.Minions.Contains(b), "A1 이름 다른 Elite 공존(결정 2026-12-25)");
            }
            // A2 본문 무효 — 배경 공격 보정·불도저 압살 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", 23);
                Card env = g.NewCard("24060"); env.Zone = Zone.Play; g.Play.Add(env);
                Check(g.HoodAtkBonus(g.Identity) == 1, "A2 뒷골목 아지트 공격 +1");
                g.VivianBlankedCards.Add(env);
                Check(g.HoodAtkBonus(g.Identity) == 0, "A2 본문 무효 배경은 공격 보정 없음");
                Card bull = g.NewCard("24066");
                Check(g.HoodAttackHasOverkill(bull), "A2 불도저 압살");
                g.VivianBlankedCards.Add(bull);
                Check(!g.HoodAttackHasOverkill(bull), "A2 본문 무효 불도저는 압살 없음");
            }
            // A4 망토를 다른 효과로 버리면 대기 기절 카드가 상태로 전환
            {
                Game g = NewSetup(ui, "hood", Difficulty.Normal, "wrecking_crew", "spectrum", 23);
                Card mantle = g.NewCard("24008"); mantle.Zone = Zone.Play; mantle.Host = g.Villain;
                g.Villain.Attachments.Add(mantle);
                g.Villain.StunCards = 1;
                g.DiscardFromPlay(mantle, "시험");
                Check(g.Villain.Stunned, "A4 망토 이탈 시 침착 상실로 기절");
            }
            // A6 잔혹한 의도 — 실제 뒷면 부스트 카드가 빌런에게 놓인다
            {
                Game g = NewSetup(ui, "hood", Difficulty.Normal, "wrecking_crew", "spectrum", 23);
                int before = g.Villain.FacedownBoosts.Count;
                g.ResolveEncounter(g.NewCard("24029"));
                Check(g.Villain.FacedownBoosts.Count == before + 1, "A6 뒷면 부스트 실제 카드");
            }
            // A7 혼란으로 암약 취소면 활성화 성립 아님
            {
                Game g = NewSetup(ui, "hood", Difficulty.Normal, "wrecking_crew", "spectrum", 23);
                g.Villain.Status |= Status.Confused;
                g.VillainScheming("우위");
                Check(!g.LastVillainSchemeMade, "A7 혼란 취소 암약은 활성화 아님");
                g.VillainScheming("우위");
                Check(g.LastVillainSchemeMade, "A7 정상 암약은 활성화 성립");
            }
        }
    }
}
