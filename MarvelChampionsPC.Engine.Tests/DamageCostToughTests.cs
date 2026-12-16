using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 피해 비용 + 강인함 (2026-12-15 오상님 결정) — 강인함이 피해 비용을 막아도
    /// (강인함 상태 카드가 버려져도) 비용을 지불한 것으로 인정해 효과가 발동한다.
    /// 비용이 아닌 피해 트리거(예: X-23 "피해를 받으면 준비")는 현행 유지.
    /// + 크로스본즈 기관총(04064) 간접 피해와 동력 건틀릿(04074) 판정.
    /// </summary>
    public static partial class Program
    {
        private static Card DctPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            if (c.Def.Kind == CardType.Ally) c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static void DamageCostTough(StubUi ui)
        {
            Game g;
            ui.Chooser = p => 0;

            // ── 06018 전투의 분노: 강인함이 막아도 버리고 준비한다
            Section("피해 비용+강인함 — 06018 전투의 분노");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear();
            Card fury = DctPlay(g, "06018");
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            g.Identity.Exhausted = true;
            int dmg0 = g.Identity.Damage;
            ui.Chooser = p => 0;
            g.OfferWave1BAfterHeroAttack(null, true);
            Check(!g.Play.Contains(fury), "06018: 강인함이 막아도 비용 지불 인정 — 카드 버림");
            Check(!g.Identity.Exhausted, "06018: 히어로 준비");
            Check(g.Identity.Damage == dmg0 && !g.Identity.Tough,
                "06018: 피해는 강인함이 막고 강인함 카드만 버려짐");

            // ── 01027 집중된 분노: 강인함이 막아도 카드 1장 드로우
            Section("피해 비용+강인함 — 01027 집중된 분노");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
            Card rage = DctPlay(g, "01027");
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            ui.Chooser = p => 0;
            g.ActivateCard(rage);
            Check(g.Hand.Count == 1, "01027: 강인함이 막아도 카드 1장 뽑음", "hand=" + g.Hand.Count);
            Check(rage.Exhausted && !g.Identity.Tough, "01027: 소진 + 강인함 소모");

            // ── 01030 워 머신: 동료 강인함이 막아도 각 적 피해 1
            Section("피해 비용+강인함 — 01030 워 머신");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear();
            Card wm = DctPlay(g, "01030");
            g.AddStatus(wm, Status.Tough, "강인함");
            if (g.Villain != null) g.Villain.Status &= ~Status.Tough;
            int villainDmg0 = g.Villain.Damage;
            ui.Chooser = p => 0;
            g.ActivateCard(wm);
            Check(g.Villain.Damage == villainDmg0 + 1, "01030: 강인함이 막아도 적 피해 1",
                "villainDamage=" + g.Villain.Damage);
            Check(wm.Damage == 0 && !wm.Tough, "01030: 워 머신 피해 0 · 강인함 소모");

            // ── 18027 속박: 강인함이 막아도 버려진다
            Section("피해 비용+강인함 — 18027 속박");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora");
            g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
            Card bind = DctPlay(g, "18027");
            bind.Host = g.Identity;
            g.Identity.Attachments.Add(bind);
            Card atkEvent = g.NewCard("01053");   // 거침없는 돌진 [[공격]] 이벤트
            atkEvent.Zone = Zone.Hand;
            g.Hand.Add(atkEvent);
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            ui.Chooser = p => 0;
            g.ActivateCard(bind);
            Check(!g.Play.Contains(bind), "18027: 강인함이 막아도 속박 버림");
            Check(!g.Hand.Contains(atkEvent), "18027: 공격 이벤트도 버림");

            // ── 35002 울버린의 발톱: 강인함이 있어도 사용 가능
            Section("피해 비용+강인함 — 35002 울버린의 발톱");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero; g.Minions.Clear(); g.Hand.Clear();
            Card lunge = g.NewCard("35010");   // 도약 강타(인쇄 비용 3)
            lunge.Zone = Zone.Hand;
            g.Hand.Add(lunge);
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            if (g.Villain != null) g.Villain.Status &= ~Status.Tough;
            int vDmg0 = g.Villain.Damage;
            dmg0 = g.Identity.Damage;
            ui.Chooser = p => 0;
            g.W64ClawsAction();
            Check(!g.Hand.Contains(lunge), "35002: 강인함이 막아도 이벤트 플레이");
            Check(g.Villain.Damage > vDmg0, "35002: 도약 강타 피해 적용",
                "villainDamage=" + g.Villain.Damage);
            Check(g.Identity.Damage == dmg0 && !g.Identity.Tough,
                "35002: 비용 피해는 강인함이 막음");

            // ── 35008 광전사 난무: 반복 비용을 강인함이 막아도 반복
            Section("피해 비용+강인함 — 35008 광전사 난무 반복");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero; g.Minions.Clear();
            Card minion = g.NewCard("01120");
            minion.Zone = Zone.Play; minion.MaxHp = 4; minion.Damage = 0;
            minion.EngagedWith = g.Active;
            g.Minions.Add(minion);
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            if (g.Villain != null) g.Villain.Status &= ~Status.Tough;
            vDmg0 = g.Villain.Damage;
            dmg0 = g.Identity.Damage;
            ui.Chooser = p =>
            {
                for (int i = 0; i < p.Options.Count; i++)
                    if (p.Options[i].Label.Contains(minion.Name)) return i;
                return 0;
            };
            g.W64BerserkerBarrage();
            Check(!g.Minions.Contains(minion), "35008: 첫 공격으로 하수인 격파");
            Check(g.Villain.Damage == vDmg0 + 4, "35008: 강인함이 반복 비용을 막아도 반복 공격",
                "villainDamage=" + g.Villain.Damage);
            Check(g.Identity.Damage == dmg0 && !g.Identity.Tough,
                "35008: 반복 비용 피해는 강인함이 막음");

            // ── 35022 무기 X: 강인함이 막아도 탐색 진행
            Section("피해 비용+강인함 — 35022 무기 X");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.AlterEgo; g.Hand.Clear();
            Card weaponX = DctPlay(g, "35022");
            Card own = g.NewCard("35008");   // 울버린 고유 카드
            own.Zone = Zone.Deck;
            g.Deck.Insert(0, own);
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            ui.Chooser = p => 0;
            g.W64WeaponX(weaponX);
            Check(g.Hand.Contains(own), "35022: 강인함이 막아도 고유 카드 획득");
            Check(!g.Identity.Tough, "35022: 강인함 소모");

            // ── 43002 X-23의 발톱: 강인함이 막아도 공격 +2
            Section("피해 비용+강인함 — 43002 X-23의 발톱");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "x23");
            g.Form = Form.Hero;
            g.RecalcIdentity();
            Card xClaws = g.Play.First(c => c.Def != null && c.Def.Code == "43002");
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            int atk0 = g.HeroAtk;
            dmg0 = g.Identity.Damage;
            ui.Chooser = p => 0;
            g.W74ClawsAction(xClaws);
            Check(g.HeroAtk == atk0 + 2, "43002: 강인함이 막아도 공격 +2",
                atk0 + " → " + g.HeroAtk);
            Check(g.Identity.Damage == dmg0 && !g.Identity.Tough,
                "43002: 비용 피해는 강인함이 막음");

            // ── 45050 블러드젬: 강인함이 있어도 자원 옵션 제시
            Section("피해 비용+강인함 — 45050 블러드젬");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear();
            DctPlay(g, "45050");
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            var opts = new List<ResourceOption>();
            g.W82AddResourceOptions(opts, null);
            Check(opts.Any(o => o.Source == "w82gem"),
                "45050: 강인함이 있어도 [wild] 자원 옵션 제시");

            // ══════════════════ 크로스본즈 기관총 × 동력 건틀릿
            // 04074: "After the attached villain attacks and damages you, discard 1 card"
            // 04064 기관총 간접 피해는 강제 난입 효과 피해라 공격 피해가 아니다.

            // 기관총 피해만 받고 공격은 방어해 0 → 손패 버리지 않음
            Section("크로스본즈 — 기관총 피해만으로는 동력 건틀릿 미발동");
            g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "spider-man");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            foreach (string code in new[] { "01053", "01054" })
            {
                Card h = g.NewCard(code);
                h.Zone = Zone.Hand;
                g.Hand.Add(h);
            }
            g.Villain.Attachments.Clear();
            Card mg = g.NewCard("04064");
            mg.Zone = Zone.Play; mg.Counters = 2; mg.Host = g.Villain;
            g.Villain.Attachments.Add(mg);
            Card gauntlet = g.NewCard("04074");
            gauntlet.Zone = Zone.Play; gauntlet.Host = g.Villain;
            g.Villain.Attachments.Add(gauntlet);
            g.EncounterDeck.Clear();
            g.EncounterDeck.Add(g.NewCard("01104"));   // 부스트 0 (공격 부스트)
            g.EncounterDeck.Add(g.NewCard("01099"));   // 부스트 2 (기관총이 버림)
            g.Identity.Damage = 0;
            g.Identity.Exhausted = false;
            ui.Chooser = p =>
            {
                if (p.Title.Contains("스파이더센스")) return -1;
                if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("hero");
                return 0;
            };
            g.VillainAttacks("테스트");
            Check(g.Identity.Damage == 2, "기관총 간접 피해 2만 받음(공격은 방어)",
                "damage=" + g.Identity.Damage);
            Check(g.Hand.Count == 2, "04074: 기관총 피해만으로는 손패를 버리지 않음",
                "hand=" + g.Hand.Count);

            // 공격 피해까지 받으면 손패 1장 버림
            Section("크로스본즈 — 공격 피해를 받으면 동력 건틀릿 발동");
            g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "spider-man");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            foreach (string code in new[] { "01053", "01054" })
            {
                Card h = g.NewCard(code);
                h.Zone = Zone.Hand;
                g.Hand.Add(h);
            }
            g.Villain.Attachments.Clear();
            mg = g.NewCard("04064");
            mg.Zone = Zone.Play; mg.Counters = 2; mg.Host = g.Villain;
            g.Villain.Attachments.Add(mg);
            gauntlet = g.NewCard("04074");
            gauntlet.Zone = Zone.Play; gauntlet.Host = g.Villain;
            g.Villain.Attachments.Add(gauntlet);
            g.EncounterDeck.Clear();
            g.EncounterDeck.Add(g.NewCard("01104"));   // 부스트 0
            g.EncounterDeck.Add(g.NewCard("01099"));   // 부스트 2 (기관총)
            g.Identity.Damage = 0;
            ui.Chooser = p =>
            {
                if (p.Title.Contains("스파이더센스")) return -1;
                if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("none");
                return 0;
            };
            g.VillainAttacks("테스트");
            Check(g.Identity.Damage >= 3, "공격 피해 + 기관총 피해 받음",
                "damage=" + g.Identity.Damage);
            Check(g.Hand.Count == 1, "04074: 공격 피해를 받으면 손패 1장 버림",
                "hand=" + g.Hand.Count);
        }
    }
}
