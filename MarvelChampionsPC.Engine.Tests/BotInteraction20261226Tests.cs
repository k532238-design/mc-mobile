using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 봇 상호 영향 카드 사용(2026-12-26).
    /// 1) 팀업 교체 창은 봇이 항상 교체한다(무작위 '그대로 둔다' 제거).
    /// 2) 교차 방어 — 맞는 쪽이 못 막거나 죽을 위기면 건강한 상대가 대신 막고,
    ///    상대가 위험하면 봇이 기본 행동을 아껴 교차 방어용으로 서 있어 둔다.
    /// 3) 팀업 카드는 만능 자원 결제 재료로 먼저 버려지지 않고(다른 카드로 낼 수
    ///    있으면 그쪽 우선, 팀업으로만 낼 수 있으면 그때만 재료),
    ///    어린 사랑·탐사 보도처럼 둘 다 일상 형태여야 쓰는 팀업은
    ///    들고 있는 쪽과 상대 모두 일상 형태로 맞춘다.
    /// </summary>
    public static partial class Program
    {
        private static void BotInteraction20261226(StubUi ui)
        {
            Section("봇 상호 영향 카드 2026-12-26 — 팀업 교체·교차 방어·팀업 보호/형태");
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;
            ui.ProtectTeamUpCards = false;

            // ── 1a) 팀업 교체 창 — 시드가 무엇이든 항상 '교체한다'
            {
                var prompt = new ChoicePrompt { Title = "팀업 교체 — 네뷸라를 타노스의 딸들로 바꿀까요?" };
                prompt.Add("그대로 둔다", "keep");
                prompt.Add("교체한다 — 타노스의 딸들", "swap");
                bool alwaysSwap = true;
                for (int seed = 0; seed < 20; seed++)
                    if (BotSim.Choose(ui, null, new Random(seed), prompt) != 1) alwaysSwap = false;
                Check(alwaysSwap, "팀업 교체 창 — 봇은 시드와 무관하게 항상 교체한다");
            }

            // ── 1b) 실제 2인 셋업(가모라+네뷸라) — 봇 선택으로 팀업 카드가 덱에 들어간다
            {
                var ub = new StubUi { ProtectTeamUpCards = true };
                var rng = new Random(61226);
                var g = new Game(ub, 61226);
                ub.Chooser = p => BotSim.Choose(ub, g, rng, p);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "gamora")
                    { PlayerCount = 2, HeroKey2 = "nebula" });
                PlayerState gp = g.Players[0];
                Check(gp.Deck.Concat(gp.Hand).Any(c => c.Def.Code == "22022") &&
                      !gp.Deck.Concat(gp.Hand).Any(c => c.Def.Code == "18002"),
                    "봇 셋업 — 가모라 덱의 네뷸라 동료가 타노스의 딸들로 교체됨",
                    string.Join(",", gp.Deck.Concat(gp.Hand).Select(c => c.Def.Code).Where(c => c == "22022" || c == "18002")));
            }

            // ── 2a) 교차 방어 — 일상 형태·체력 3인 P1을 건강한 P2 히어로가 대신 막는다
            {
                Game g = NewDuo(ui);
                var rng = new Random(61227);
                foreach (PlayerState q in g.Players) { q.Hand.Clear(); q.Play.Clear(); }
                g.Minions.Clear();
                PlayerState target = g.Players[0], helper = g.Players[1];
                target.Form = Form.AlterEgo;
                target.Identity.Damage = target.Identity.MaxHp - 3;
                helper.Form = Form.Hero;
                helper.Identity.Exhausted = false;
                helper.Identity.Damage = 0;
                int targetDamage = target.Identity.Damage;
                g.ActiveIndex = 0;
                ui.Chooser = p => BotSim.Choose(ui, g, rng, p);
                g.AttackPlayerCore(4, false, false, "테스트");
                Check(g.LastDefenderPlayer != null && g.LastDefenderPlayer.Index == 1,
                    "교차 방어 — 못 막는 상대를 건강한 플레이어가 대신 막는다",
                    g.LastDefenderPlayer == null ? "none" : g.LastDefenderPlayer.Index.ToString());
                Check(target.Identity.Damage == targetDamage && helper.Identity.Exhausted,
                    "교차 방어 — 맞는 쪽은 피해 없고 대신 막은 히어로가 소진됨",
                    $"target={target.Identity.Damage}/{targetDamage} helperExhausted={helper.Identity.Exhausted}");
            }

            // ── 2b) 스스로 막을 수 있으면 교차 방어로 상대를 소진시키지 않는다
            {
                Game g = NewDuo(ui);
                var rng = new Random(61228);
                foreach (PlayerState q in g.Players) { q.Hand.Clear(); q.Play.Clear(); }
                g.Minions.Clear();
                g.Players[0].Form = Form.Hero;
                g.Players[0].Identity.Exhausted = false;
                g.Players[0].Identity.Damage = 0;
                g.Players[1].Form = Form.Hero;
                g.Players[1].Identity.Exhausted = false;
                g.Players[1].Identity.Damage = 0;
                g.ActiveIndex = 0;
                ui.Chooser = p => BotSim.Choose(ui, g, rng, p);
                g.AttackPlayerCore(3, false, false, "테스트");
                Check(g.LastDefenderPlayer != null && g.LastDefenderPlayer.Index == 0 &&
                      !g.Players[1].Identity.Exhausted,
                    "교차 방어 — 스스로 막을 수 있으면 상대는 서 있어 둔다",
                    g.LastDefenderPlayer == null ? "none" : g.LastDefenderPlayer.Index.ToString());
            }

            // ── 2c) 상대가 위험하면 기본 행동을 아껴 교차 방어용으로 서 있어 둔다
            {
                Game g = NewDuo(ui);
                var rng = new Random(61229);
                g.Players[0].Form = Form.AlterEgo;
                g.Players[0].Identity.Damage = g.Players[0].Identity.MaxHp - 3;
                PlayerState helper = g.Players[1];
                helper.Form = Form.Hero;
                helper.Identity.Exhausted = false;
                helper.Identity.Damage = 0;
                helper.Hand.Clear();
                helper.Play.Clear();
                g.ActiveIndex = 1;
                ui.Chooser = p => BotSim.Choose(ui, g, rng, p);
                Check(BotSim.PartnerNeedsCrossDefense(g, helper),
                    "교차 방어 대기 — 체력 3인 상대를 위험으로 본다");
                BotSim.RunTurn(g, rng);
                Check(!helper.Identity.Exhausted,
                    "교차 방어 대기 — 상대가 위험하면 기본 행동으로 소진하지 않는다");
            }

            // ── 3a) 결제 보호 — 팀업(만능)이 맨 앞이어도 다른 카드로 낸다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61230);
                var payUi = new StubUi { ProtectTeamUpCards = true };
                Card teamUp = g.NewCard("22022");   // 타노스의 딸들 — 만능 자원
                Card other1 = g.NewCard("01003");
                Card other2 = g.NewCard("01004");
                var req = new PaymentRequest { Title = "비용 지불", Cost = 2 };
                req.Options.Add(new ResourceOption { Card = teamUp, Type = "wild", Value = 1, Source = "hand" });
                req.Options.Add(new ResourceOption { Card = other1, Type = "physical", Value = 1, Source = "hand" });
                req.Options.Add(new ResourceOption { Card = other2, Type = "energy", Value = 1, Source = "hand" });
                PaymentResult res = payUi.Pay(req);
                Check(!res.Cancelled && res.Used.Count == 2 &&
                      res.Used.All(o => o.Card != teamUp),
                    "팀업 보호 — 일반 결제에서 팀업 카드를 재료로 버리지 않는다",
                    string.Join(",", res.Used.Select(o => o.Card.Def.Code)));
            }

            // ── 3b) 종류 지정 결제 — 만능이 필요해도 다른 만능 카드를 먼저 쓴다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61231);
                var payUi = new StubUi { ProtectTeamUpCards = true };
                Card teamUp = g.NewCard("27019");   // 어린 사랑 — 만능 자원
                Card otherWild = g.NewCard("01088");
                var req = new PaymentRequest { Title = "비용 지불", Cost = 1, RequireMix = "e" };
                req.Options.Add(new ResourceOption { Card = teamUp, Type = "wild", Value = 1, Source = "hand" });
                req.Options.Add(new ResourceOption { Card = otherWild, Type = "wild", Value = 1, Source = "hand" });
                PaymentResult res = payUi.Pay(req);
                Check(!res.Cancelled && res.Used.Count == 1 && res.Used[0].Card == otherWild,
                    "팀업 보호 — 종류 지정 결제에서도 다른 만능 카드를 먼저 쓴다",
                    string.Join(",", res.Used.Select(o => o.Card.Def.Code)));
            }

            // ── 3c) 팀업으로만 낼 수 있으면 그때는 재료로 써서 결제를 막지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61232);
                var payUi = new StubUi { ProtectTeamUpCards = true };
                Card teamUp = g.NewCard("22022");
                var req = new PaymentRequest { Title = "비용 지불", Cost = 1 };
                req.Options.Add(new ResourceOption { Card = teamUp, Type = "wild", Value = 1, Source = "hand" });
                PaymentResult res = payUi.Pay(req);
                Check(!res.Cancelled && res.Used.Count == 1 && res.Used[0].Card == teamUp,
                    "팀업 보호 — 다른 재료가 없으면 팀업으로 내 결제를 진행한다");
            }

            // ── 3d) 어린 사랑 — 들고 있는 쪽은 일상으로 남아 그 턴에 실제로 쓴다
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "ghost-spider", "miles-morales", 61233);
                var rng = new Random(61233);
                PlayerState gwen = g.Players[0], miles = g.Players[1];
                gwen.Form = Form.AlterEgo;
                miles.Form = Form.AlterEgo;
                gwen.Identity.Damage = 4;
                miles.Identity.Damage = 4;
                gwen.Hand.Clear();
                Card youngLove = g.NewCard("27019");
                youngLove.Zone = Zone.Hand;
                youngLove.Owner = gwen;
                gwen.Hand.Add(youngLove);
                for (int i = 0; i < 3; i++)
                {
                    Card res = g.NewCard("01088");
                    res.Zone = Zone.Hand;
                    res.Owner = gwen;
                    gwen.Hand.Add(res);
                }
                g.ActiveIndex = 0;
                ui.ProtectTeamUpCards = true;
                ui.Chooser = p => BotSim.Choose(ui, g, rng, p);
                Check(BotSim.WantsAlterEgoTeamUp(g, gwen),
                    "어린 사랑 — 들고 있는 쪽은 일상 형태를 맞춰야 한다");
                BotSim.RunTurn(g, rng);
                Check(gwen.Form == Form.AlterEgo && !gwen.Hand.Contains(youngLove) &&
                      miles.Identity.Damage == 1,
                    "어린 사랑 — 일상 형태로 남아 그 턴에 사용해 마일스를 치료한다",
                    $"form={gwen.Form} inHand={gwen.Hand.Contains(youngLove)} milesDamage={miles.Identity.Damage}");
                ui.ProtectTeamUpCards = false;
            }

            // ── 3e) 어린 사랑을 상대가 들고 있으면 이쪽도 일상으로 남아 형태를 맞춘다
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "ghost-spider", "miles-morales", 61234);
                var rng = new Random(61234);
                PlayerState gwen = g.Players[0], miles = g.Players[1];
                gwen.Form = Form.AlterEgo;
                gwen.Identity.Damage = 0;
                gwen.Hand.Clear();
                miles.Form = Form.AlterEgo;
                miles.Hand.Clear();
                Card youngLove = g.NewCard("27019");
                youngLove.Zone = Zone.Hand;
                youngLove.Owner = miles;
                miles.Hand.Add(youngLove);
                g.ActiveIndex = 0;
                ui.Chooser = p => BotSim.Choose(ui, g, rng, p);
                Check(BotSim.WantsAlterEgoTeamUp(g, gwen),
                    "어린 사랑 — 상대가 들고 있어도 이쪽이 일상 형태를 맞춰야 한다");
                BotSim.RunTurn(g, rng);
                Check(gwen.Form == Form.AlterEgo,
                    "어린 사랑 — 상대 차례를 위해 히어로로 뒤집지 않고 일상으로 남는다",
                    gwen.Form.ToString());
            }

            // ── 3f) 탐사 보도 — 일상 형태 유지 + 난입 창은 무작위 거절 없이 사용
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "silk", "spider-man", 61235);
                PlayerState silk = g.Players[0];
                silk.Form = Form.AlterEgo;
                silk.Hand.Clear();
                Card scoop = g.NewCard("52024");
                scoop.Zone = Zone.Hand;
                scoop.Owner = silk;
                silk.Hand.Add(scoop);
                g.Players[1].Form = Form.AlterEgo;
                Check(BotSim.WantsAlterEgoTeamUp(g, silk) &&
                      BotSim.WantsAlterEgoTeamUp(g, g.Players[1]),
                    "탐사 보도 — 양쪽 모두 일상 형태를 맞춰야 한다");

                var prompt = new ChoicePrompt { Title = "탐사 보도" };
                prompt.Add("사용한다 — 활성화 취소·혼란");
                bool alwaysUse = true;
                for (int seed = 0; seed < 20; seed++)
                    if (BotSim.Choose(ui, g, new Random(seed), prompt) != 0) alwaysUse = false;
                Check(alwaysUse, "탐사 보도 — 난입 창에서 봇은 항상 사용한다");
            }

            ui.Chooser = p => p.Cancelable ? -1 : 0;
            ui.ProtectTeamUpCards = false;
        }
    }
}
