using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-19 — 렉킹 크루 도발(07035) 안 보임·반응 안 물어봄 보고 확인.
    /// 표시 쪽 원인은 모바일 CSS(.mv-atts .mini .art 높이 0)였고, 엔진 반응은
    /// 히어로가 파일드라이버를 공격한 뒤 육체 자원 2개를 낼 수 있을 때만
    /// 제시된다. 난투(05030) 공격 이벤트·기본 공격 양쪽과, 육체 자원이
    /// 1개만 남아 제시되지 않는 경우(보고 당시 손패)를 고정한다.
    /// </summary>
    public static partial class Program
    {
        private static Game CrewTauntSetup(StubUi ui, int physicalInHand, bool withMelee)
        {
            Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
            g.Form = Form.Hero;
            Card taunt = g.NewCard("07035");
            g.AttachWreckingCrew(taunt);
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            if (withMelee)
            {
                Card melee = g.NewCard("05030");
                melee.Zone = Zone.Hand;
                g.Hand.Add(melee);
            }
            for (int i = 0; i < physicalInHand; i++)
            {
                Card phys = g.NewCard("01083");   // 육체 자원 1개짜리 카드
                phys.Zone = Zone.Hand;
                g.Hand.Add(phys);
            }
            ui.Prompts.Clear();
            ui.Pays.Clear();
            return g;
        }

        private static Card PiledriverOf(Game g)
        {
            return g.CrewVillains.First(v => v.Attachments.Any(a => a.Def.Code == "07035"));
        }

        private static void CrewTaunt(StubUi ui)
        {
            Section("렉킹 크루 도발(07035) 반응 제시 (2026-12-19)");
            ui.MultiChooser = null;
            ui.PayOverride = null;
            ui.Chooser = p => 0;

            // ① 난투로 파일드라이버 공격 + 육체 2개 남음 → 반응 창이 뜨고 버려진다.
            {
                Game g = CrewTauntSetup(ui, 5, true);   // 난투 비용 3 지불 후 육체 2개 잔류
                Card pile = PiledriverOf(g);
                int maxBefore = pile.MaxHp;
                Card melee = g.Hand.First(c => c.Def.Code == "05030");
                g.PlayCard(melee);
                Check(ui.Prompts.Any(p => p.PreviewCode == "07035"),
                    "난투로 파일드라이버 공격 뒤 도발 반응 창이 뜬다");
                Check(!pile.Attachments.Any(a => a.Def.Code == "07035"),
                    "육체 2개를 내면 도발이 버려진다");
                Check(pile.MaxHp == maxBefore - 3,
                    "도발이 버려지면 체력 +3도 사라진다", pile.MaxHp + " vs " + (maxBefore - 3));
            }

            // ② 난투 뒤 육체 1개만 남으면 비용을 못 내므로 제시하지 않는다(보고 당시).
            {
                Game g = CrewTauntSetup(ui, 4, true);   // 난투 비용 3 지불 후 육체 1개 잔류
                Card pile = PiledriverOf(g);
                Card melee = g.Hand.First(c => c.Def.Code == "05030");
                g.PlayCard(melee);
                Check(!ui.Prompts.Any(p => p.PreviewCode == "07035"),
                    "육체 자원이 1개뿐이면 도발 반응을 제시하지 않는다");
                Check(pile.Attachments.Any(a => a.Def.Code == "07035"),
                    "제시되지 않으면 도발은 그대로 붙어 있다");
            }

            // ③ 기본 공격 뒤에도 육체 2개가 있으면 제시된다.
            {
                Game g = CrewTauntSetup(ui, 2, false);
                Card pile = PiledriverOf(g);
                g.HeroAttackTarget(pile);
                Check(ui.Prompts.Any(p => p.PreviewCode == "07035"),
                    "기본 공격으로 파일드라이버 공격 뒤 도발 반응 창이 뜬다");
                Check(!pile.Attachments.Any(a => a.Def.Code == "07035"),
                    "기본 공격 뒤에도 육체 2개로 도발을 버린다");
            }

            // ④ 도발은 다른 빌런만 막는다 — 하수인 공격은 가능(2026-12-22 제보).
            {
                Game g = CrewTauntSetup(ui, 0, false);
                Card pile = PiledriverOf(g);
                Card other = g.CrewVillains.First(v => v != pile);
                Card minion = g.NewCard("01101");   // 하이드라 용병
                minion.Zone = Zone.Play;
                minion.EngagedWith = g.Active;
                minion.MaxHp = minion.Def.Hp;
                g.Minions.Add(minion);
                Check(!g.CrewAttackBlocked(minion, true),
                    "도발이 있어도 하수인은 공격할 수 있다");
                Check(g.CrewAttackBlocked(other, true),
                    "도발이 있으면 다른 빌런은 공격할 수 없다");
                Check(!g.CrewAttackBlocked(pile, true),
                    "파일드라이버 본인은 공격할 수 있다");
                int dmgBefore = minion.Damage;
                g.HeroAttackTarget(minion);
                Check(minion.Damage > dmgBefore || !g.Minions.Contains(minion),
                    "기본 공격으로 하수인을 실제로 때릴 수 있다");
            }
        }
    }
}
