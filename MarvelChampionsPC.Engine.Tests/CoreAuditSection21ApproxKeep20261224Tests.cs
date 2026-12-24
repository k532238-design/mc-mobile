using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection21ApproxKeep20261224(StubUi ui)
        {
            Section("전수조사 구간21 근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // A1 Elite — 다른 Elite 하수인이 있으면 진입 불가(구간19 공용 수정 확인)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", 21);
                Card a = g.NewCard("21125"); g.PutMinion(a);
                Card b = g.NewCard("21126"); g.PutMinion(b);
                Check(g.Minions.Contains(a) && !g.Minions.Contains(b) && g.EncounterDiscard.Contains(b),
                    "A1 Elite 중복 진입 차단");
            }
            // A2 본문 없는 하수인 — 인쇄 관통·보복·경호 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", 21);
                Card p = g.NewCard("21126"); p.Zone = Zone.Play; p.AsMinion = true; g.Minions.Add(p);
                Card r = g.NewCard("21125"); r.Zone = Zone.Play; r.AsMinion = true; g.Minions.Add(r);
                Card gd = g.NewCard("21152"); gd.Zone = Zone.Play; gd.AsMinion = true; g.Minions.Add(gd);
                Check(!g.AttackHasPiercing(p), "A2 본문 없는 하수인 인쇄 관통 없음");
                Check(g.RetaliateOf(r) == 0, "A2 본문 없는 하수인 인쇄 보복 없음");
                Check(!g.MinionHasGuard(gd), "A2 본문 없는 하수인 인쇄 경호 없음");
            }
            // A3 오딘 — 매혹(조우 장착) 후보 제외
            {
                Game g = NewSetup(ui, "hela", Difficulty.Normal, "legions_of_hel", "spectrum", 21);
                Card odin = g.NewCard("21139b"); odin.Zone = Zone.Play; odin.MaxHp = odin.Def.Hp;
                g.Play.Add(odin);
                Card beg = g.NewCard("21178");
                g.AttachEncounter(beg);
                Check(!odin.AsMinion && !g.Minions.Contains(odin) && g.EncounterDiscard.Contains(beg),
                    "A3 오딘에게 매혹이 붙지 않는다");
            }
            // A4 건틀렛 본문 무효 — 강제 반응 없음
            {
                Game g = NewSetup(ui, "thanos", Difficulty.Normal, "black_order", "spectrum", 21);
                int stonesBefore = g.AllPlay.Count(c => Game.IsInfinityStone(c));
                g.VivianBlankedCards.Add(g.MtsGauntlet);
                g.MtsResolveGauntlet();
                Check(g.AllPlay.Count(c => Game.IsInfinityStone(c)) == stonesBefore,
                    "A4 본문 무효 건틀렛은 스톤을 놓지 않는다");
            }
        }
    }
}
