using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection16DecisionKeep20261224(StubUi ui)
        {
            Section("전수조사 구간16 확정 불가·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return p.Cancelable ? -1 : 0;
            };

            // 할인 합산 — 플레이어별 이벤트 할인
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.GmwAddNextEventDiscount(0, 1);
                g.GmwAddNextEventDiscount(0, 2);
                g.GmwAddNextEventDiscount(1, 1);
                Check(g.GmwEventDiscountFor(0) == 3 && g.GmwEventDiscountFor(1) == 1,
                    "구간16 할인 — 플레이어별 합산");
            }
            // 경보 표시값
            {
                Game g = GmwGame(ui, "drang", "groot");
                Card m = g.NewCard("16118"); m.Zone = Zone.Play; m.EngagedWith = g.Active; g.Minions.Add(m);
                int before = g.MinionAtk(m);
                Card alarm = g.NewCard("16140"); alarm.Zone = Zone.Play; g.SideSchemes.Add(alarm);
                Check(g.MinionAtk(m) == before + 1, "구간16 근사 — 경보를 울려라 하수인 표시 공격 +1");
            }
            // 파워 스톤 잠금 — 버리기 경로 차단
            {
                Game g = GmwGame(ui, "ronan", "groot");
                Card scheme = g.NewCard("16113"); scheme.Zone = Zone.Play; g.SideSchemes.Add(scheme);
                Card stone = g.GmwPowerStoneCard() ?? g.NewCard("16149");
                if (stone.Host != null) stone.Host.Attachments.Remove(stone);
                stone.Host = g.Villain; stone.Zone = Zone.Play; g.Villain.Attachments.Add(stone);
                g.DiscardFromPlay(stone, "테스트");
                Check(g.Villain.Attachments.Contains(stone), "구간16 근사 — 우월한 전술 중 파워 스톤 버리기 차단");
            }
            // 부스트 키워드 — 활성화 주인에게만
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.BoostCards.Clear(); g.BoostCards.Add(g.NewCard("16117"));
                g.LastBoostKind = BoostKind.Attack;
                g.BoostActivatingEnemy = g.Villain;
                Card m = g.NewCard("16118"); m.Zone = Zone.Play; g.Minions.Add(m);
                Check(g.GmwBoostAttackKeyword(g.Villain, "16117") && !g.GmwBoostAttackKeyword(m, "16117"),
                    "구간16 근사 — 부스트 키워드는 활성화 주인 공격에만");
            }
        }
    }
}
