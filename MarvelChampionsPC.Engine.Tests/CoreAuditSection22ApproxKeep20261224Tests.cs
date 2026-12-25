using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection22ApproxKeep20261224(StubUi ui)
        {
            Section("전수조사 구간22 근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // A1 Elite — 가모라 하수인은 다른 Elite와 공존 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", 22);
                Card a = g.NewCard("21125"); g.PutMinion(a);
                Card b = g.NewCard("22028"); g.PutMinion(b);
                Check(g.Minions.Contains(a) && g.Minions.Contains(b), "A1 가모라 이름 다른 Elite 공존(결정 2026-12-25)");
            }
            // A3 하나되어 — 준비된 가디언이 없으면 플레이 차단
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", 22);
                Card c = GiveCard(g, "23032");
                Check(g.PlayBlockReason(c) != null, "A3 하나되어 유효 캐릭터 없으면 차단");
            }
            // A5 자기 보존 본문 무효 — 네뷸라 페널티·가모라 보너스·관통 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                Card scheme = g.NewCard("22029"); scheme.Zone = Zone.Play; scheme.Threat = 2; g.SideSchemes.Add(scheme);
                Card gamora = g.NewCard("22028");
                int atkBefore = g.HeroAtk;
                Check(atkBefore == g.Identity.Def.Atk - 1 && g.AttackHasPiercing(gamora),
                    "A5 자기 보존 정상 적용");
                g.VivianBlankedCards.Add(scheme);
                Check(g.HeroAtk == atkBefore + 1 &&
                      !g.AttackHasPiercing(gamora), "A5 자기 보존 본문 무효면 보정 없음");
            }
            // A5 훈련 서포트 본문 무효 — 발동해도 소진·카운터 소모 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                Card train = g.NewCard("22034"); train.Zone = Zone.Play; train.Counters = 2; g.Play.Add(train);
                g.VivianBlankedCards.Add(train);
                g.ActivateCard(train);
                Check(!train.Exhausted && train.Counters == 2, "A5 본문 무효 훈련 서포트 발동 불가");
            }
            // A6 전투 프로토콜 — 본문 무효 기법은 버려지지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                Card tech = g.NewCard("22006"); tech.Zone = Zone.Play; g.Play.Add(tech);
                g.VivianBlankedCards.Add(tech);
                g.NebulaCombatProtocol();
                Check(g.Play.Contains(tech), "A6 본문 무효 기법은 전투 프로토콜로 버려지지 않는다");
            }
        }
    }
}
