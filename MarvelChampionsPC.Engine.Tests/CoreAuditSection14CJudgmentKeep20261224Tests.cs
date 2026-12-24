using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간 14 덩어리 C — 판단 필요 중 확정 가능 전반부 킵 수정(2026-12-24).
    /// 15015 보복·공격 경로 · 15010 TryReady · 16029a 선택 반응 확인 창/2인 ·
    /// 16040 피해 0 게이트 제거 · 16030 THW 조건 · 16032 피해 귀속.
    /// </summary>
    public static partial class Program
    {
        private static Card S14CMinion(Game g, string code, int hp)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card S14CPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static void CoreAuditSection14CJudgmentKeep20261224(StubUi ui)
        {
            Section("전수조사 구간14 덩어리C 판단 확정 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 1) 15015 전세 역전 — (attack)이라 보복 1 하수인을 때리면 보복 피해 1을 받는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                Card whiplash = S14CMinion(g, "01172", 4);   // 위플래시 보복 1
                GiveCard(g, "15015");
                g.Threat = 1;
                int heroDmg = g.Identity.Damage;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == whiplash);
                    if (i >= 0) return i;
                    return p.Title == "전세 역전" ? 0 : (p.Cancelable ? -1 : 0);
                };
                g.HeroBasicThwart();
                Check(whiplash.Damage == 3, "15015: 적 하나에게 피해 3", whiplash.Damage.ToString());
                Check(g.Identity.Damage == heroDmg + 1, "15015: (attack)이라 보복 1 발동",
                    heroDmg + "→" + g.Identity.Damage);
            }

            // 2) 15010 스피드 — 준비 불가(44032 입담 좋은 용병)면 TryReady가 막는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Play.Clear();
                Card speed = S14CPlay(g, "15010");
                S14CPlay(g, "44032");
                g.Threat = 5;
                ui.Chooser = p => p.Title == "스피드" ? 0 : (p.Cancelable ? -1 : 0);
                g.AllyThwart(speed, g.MainScheme);
                Check(speed.Exhausted, "15010: 준비 불가 효과 아래에서는 준비되지 않음");
            }

            // 3a) 16029a 죽였어! — 선택 반응이라 거절하면 뽑지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                Card m = S14CMinion(g, "01121", 2);
                int hand = g.Hand.Count;
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "죽였어!" ? -1 : (p.Cancelable ? -1 : 0);
                g.GmwCurrentStrikeAttacker = g.Identity;
                try { g.DealDamage(m, 5, false, "테스트 공격"); } finally { g.GmwCurrentStrikeAttacker = null; }
                Check(ui.Prompts.Any(p => p.Title == "죽였어!"), "16029a: 초과 피해 시 확인 창 제시");
                Check(g.Hand.Count == hand, "16029a: 거절하면 뽑지 않음",
                    hand + "→" + g.Hand.Count);
            }

            // 3b) 16029a — 수락하면 1장 뽑는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                Card m = S14CMinion(g, "01121", 2);
                int hand = g.Hand.Count;
                ui.Chooser = p => p.Title == "죽였어!" ? 0 : (p.Cancelable ? -1 : 0);
                g.GmwCurrentStrikeAttacker = g.Identity;
                try { g.DealDamage(m, 5, false, "테스트 공격"); } finally { g.GmwCurrentStrikeAttacker = null; }
                Check(g.Hand.Count == hand + 1, "16029a: 수락하면 1장 뽑음",
                    hand + "→" + g.Hand.Count);
            }

            // 3c) 16029a 2인 — 로켓 턴이 아니어도 로켓 본인의 초과 피해면 제시,
            //     다른 플레이어의 초과 피해에는 제시하지 않는다
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "rocket");
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                g.Minions.Clear();
                int hand2 = p2.Hand.Count;
                ui.Chooser = p => p.Title == "죽였어!" ? 0 : (p.Cancelable ? -1 : 0);
                Card m1 = g.NewCard("01121"); m1.Zone = Zone.Play; m1.MaxHp = 2; m1.EngagedWith = p1;
                g.Minions.Add(m1);
                g.GmwCurrentStrikeAttacker = p1.Identity;
                try { using (g.As(p1)) g.DealDamage(m1, 5, false, "테스트 공격"); } finally { g.GmwCurrentStrikeAttacker = null; }
                Check(p2.Hand.Count == hand2, "16029a 2인: 다른 플레이어 초과 피해에는 미발동",
                    hand2 + "→" + p2.Hand.Count);
                Card m2 = g.NewCard("01121"); m2.Zone = Zone.Play; m2.MaxHp = 2; m2.EngagedWith = p2;
                g.Minions.Add(m2);
                g.GmwCurrentStrikeAttacker = p2.Identity;
                try { using (g.As(p1)) g.DealDamage(m2, 5, false, "테스트 공격"); } finally { g.GmwCurrentStrikeAttacker = null; }
                Check(p2.Hand.Count == hand2 + 1, "16029a 2인: 로켓 턴이 아니어도 본인 초과 피해면 드로우",
                    hand2 + "→" + p2.Hand.Count);
            }

            // 4) 16040 버그 — 피해 0이어도 기본 공격 뒤 반응 창이 뜬다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
                g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear();
                Card bug = S14CPlay(g, "16040");
                bug.Damage = 0;
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.HeroBasicAttack();
                Check(ui.Prompts.Any(p => p.Title == "버그"), "16040: 피해 0이어도 치료 반응 제시");
            }

            // 5a) 16030 계획이 있어 — 돌격 음모에 ATK로 저지하면 제시하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.SideSchemes.Clear(); g.Threat = 0;
                Card assault = g.NewCard("40087");   // 영역 장악 — 돌격
                assault.Zone = Zone.Play; assault.Threat = 5;
                g.SideSchemes.Add(assault);
                Card ev = GiveCard(g, "16030");
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == assault);
                    if (i >= 0) return i;
                    return p.Cancelable ? -1 : 0;
                };
                g.Identity.Exhausted = false;
                g.HeroBasicThwart();
                Check(assault.Threat < 5, "16030: 돌격 음모 기본 저지 자체는 실행됨",
                    assault.Threat.ToString());
                Check(!ui.Prompts.Any(p => p.Title == "계획이 있어") && g.Hand.Contains(ev),
                    "16030: ATK 대체 저지(돌격)에는 제시 없음");
            }

            // 5b) 16030 — THW 기본 저지 뒤에는 제시되고 준비+단계 저지 +1
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.SideSchemes.Clear(); g.Threat = 5;
                g.Play.Clear(); g.Hand.Clear(); g.Minions.Clear();
                Card ev = GiveCard(g, "16030");   // GiveCard가 자원 카드도 함께 채운다
                int thwBefore = g.HeroThw;
                g.Identity.Exhausted = false;
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.HeroBasicThwart();
                Check(!g.Hand.Contains(ev) && !g.Identity.Exhausted,
                    "16030: THW 저지 뒤 사용해 로켓 준비",
                    $"hand={g.Hand.Contains(ev)} exh={g.Identity.Exhausted} threat={g.Threat} prompts={string.Join(",", ui.Prompts.Select(p => p.Title))}");
                Check(g.HeroThw == thwBefore + 1, "16030: 이번 단계 저지 +1",
                    thwBefore + "→" + g.HeroThw);
            }

            // 6) 16032 쾌재 — 조우 효과가 적에게 준 피해에는 치료하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                g.Identity.Damage = 3;
                g.GmwSchadenfreude = true;
                Card m = S14CMinion(g, "01121", 5);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.EncounterEffectDepth++;
                try { g.DealDamage(m, 2, false, "조우 효과 테스트"); }
                finally { g.EncounterEffectDepth--; }
                Check(g.Identity.Damage == 3, "16032: 조우 효과 피해에는 치료 없음",
                    g.Identity.Damage.ToString());
                g.GmwCurrentStrikeAttacker = g.Identity;
                try { g.DealDamage(m, 1, false, "테스트 공격"); } finally { g.GmwCurrentStrikeAttacker = null; }
                Check(g.Identity.Damage == 1, "16032: 로켓 본인 피해에는 치료 2",
                    g.Identity.Damage.ToString());
            }
        }
    }
}
