using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>2026-12-24 구간 13 재검수에서 찾은 구멍 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection13Verify20261224(StubUi ui)
        {
            Section("구간13 재검수 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 1. 와스프 작지만 강하다 — 아이덴티티 본문 무효면 하수인·부가 음모 모두 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);   // 타이니
                g.VivianBlankedCards.Add(g.Identity);
                g.LastMinionDefeatCredit = g.Active;
                g.LastMinionDefeatByIdentityOrEvent = true;
                ui.Chooser = p => 0;
                g.V192AfterMinionDefeated(null);
                Check(g.Villain.Damage == 0, "13001a 본문 무효: 하수인 격파 뒤 피해 없음");
                g.LastSchemeDefeatCredit = g.Active;
                g.LastSchemeDefeatByIdentityOrEvent = true;
                g.V192AfterSideSchemeDefeated(null);
                Check(g.Villain.Damage == 0, "13001a 본문 무효: 부가 음모 격파 뒤 피해 없음");
            }

            // 2. 매복 (attack) — 살아남은 보복 하수인의 보복 발동
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                Card lie = g.NewCard("13017"); lie.Zone = Zone.Play; g.Play.Add(lie);
                Card m = g.NewCard("01172"); m.Zone = Zone.Play; m.MaxHp = m.Def.Hp;
                g.Minions.Add(m);
                int before = g.Identity.Damage;
                ui.Chooser = p => 0;
                m.EngagedWith = g.Active;   // 큰 변경 1 — 교전 훅이 매복을 제시한다
                g.V192OnMinionEnter(m);
                Check(m.Damage == 3, "13017: 매복 피해 3", "damage=" + m.Damage);
                Check(g.Identity.Damage == before + 1, "13017: 공격 능력이라 보복 1 발동",
                    "identity=" + g.Identity.Damage);
            }

            // 3. 매복 (attack) — 기절한 히어로가 발동하면 기절 대체, 피해 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                Card lie = g.NewCard("13017"); lie.Zone = Zone.Play; g.Play.Add(lie);
                Card m = g.NewCard("01121"); m.Zone = Zone.Play; m.MaxHp = 5;
                g.Minions.Add(m);
                g.Identity.Status |= Status.Stunned;
                ui.Chooser = p => 0;
                m.EngagedWith = g.Active;   // 큰 변경 1 — 교전 훅이 매복을 제시한다
                g.V192OnMinionEnter(m);
                Check(m.Damage == 0 && !g.Identity.Stunned && !g.Play.Contains(lie),
                    "13017: 기절 대체로 피해 없이 기절만 버림");
            }

            // 4. 마찰 저항 — 소진한 사본마다 각자 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                g.Form = Form.Hero;
                Card f1 = g.NewCard("14009"); f1.Zone = Zone.Play; f1.Exhausted = true; g.Play.Add(f1);
                Card f2 = g.NewCard("14009"); f2.Zone = Zone.Play; f2.Exhausted = true; g.Play.Add(f2);
                ui.Chooser = p => 0;
                g.OfferFrictionResistance(true);
                Check(!f1.Exhausted && !f2.Exhausted, "14009: 사본 2장 모두 준비 반응 제시");
            }

            // 5. 생체 합성 날개 — 다른 플레이어의 타이니 와스프 직접 피해에도 제시
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man", "wasp");
                using (g.As(g.Players[1])) g.ChangeHeroForm(false);
                Card wings = g.NewCard("13009"); wings.Zone = Zone.Play;
                g.Players[1].Play.Add(wings);
                ui.Chooser = p => 0;
                using (g.As(g.Players[0])) g.DealDamage(g.Players[1].Identity, 2, false, "테스트");
                Check(wings.Exhausted && g.Players[1].Identity.Damage == 1,
                    "13009: 다른 플레이어 와스프도 날개로 1점 방지",
                    "damage=" + g.Players[1].Identity.Damage);
            }

            // 6. 사이드 스텝 — 다른 플레이어 아이덴티티 직접 피해에도 소유자 손패에서 제시
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man", "quicksilver");
                g.Players[1].Form = Form.Hero;
                g.Players[1].Hand.Clear();
                Card step = g.NewCard("14015"); step.Zone = Zone.Hand; g.Players[1].Hand.Add(step);
                Card energy = g.NewCard("14019"); energy.Zone = Zone.Hand; g.Players[1].Hand.Add(energy);
                ui.Chooser = p => 0;
                using (g.As(g.Players[0])) g.DealDamage(g.Players[1].Identity, 3, false, "테스트");
                Check(g.Players[1].Identity.Damage == 0 && !g.Players[1].Hand.Contains(step),
                    "14015: 다른 플레이어 퀵실버도 사이드 스텝으로 3점 방지",
                    "damage=" + g.Players[1].Identity.Damage);
            }

            // 7. 아이덴티티 본문 무효 — G.I.R.L.·초능력 남매·초고속 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.Form = Form.AlterEgo;
                Card mental = g.NewCard("13022"); mental.Zone = Zone.Discard; g.Discard.Add(mental);
                g.VivianBlankedCards.Add(g.Identity);
                ui.Chooser = p => 0;
                g.AlterEgoSpecial();
                Check(g.Discard.Contains(mental), "13001b 본문 무효: G.I.R.L. 없음");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                g.Form = Form.AlterEgo;
                g.Hand.Clear();
                for (int i = 0; i < 4; i++)
                {
                    Card c = g.NewCard("14019"); c.Zone = Zone.Hand; g.Hand.Add(c);
                }
                g.VivianBlankedCards.Add(g.Identity);
                ui.Chooser = p => 0;
                g.AlterEgoSpecial();
                Check(g.Hand.Count == 4, "14001b 본문 무효: 초능력 남매 없음");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                g.Form = Form.Hero;
                g.VivianBlankedCards.Add(g.Identity);
                ui.Chooser = p => 0;
                g.HeroAttackTarget(g.Villain);
                Check(g.Identity.Exhausted, "14001a 본문 무효: 초고속 준비 없음");
            }

            // 8. 어머니의 명령 — 본문 무효면 기본 공격 추가 비용 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(true);
                Card scheme = g.NewCard("13027"); scheme.Zone = Zone.Play; scheme.Threat = 2;
                g.SideSchemes.Add(scheme);
                g.VivianBlankedCards.Add(scheme);
                ui.Pays.Clear();
                Check(g.V192PayMothersOrders() && ui.Pays.Count == 0,
                    "13027 본문 무효: 추가 비용 지불 창 없음");
            }
        }
    }
}
