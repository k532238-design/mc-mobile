using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 노바(05012) 무한 반복 제시(2026-12-24 제보) — 소진 비용이 없어 사용 뒤에도
        // Available이 살아 있어 같은 공격에 계속 다시 묻던 버그. RRG v1.8: 난입 능력은
        // 격발 조건 1회당 한 번만 발동할 수 있다.
        private static Game NovaRepeatSetup(StubUi ui)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she_hulk");
            g.Form = Form.Hero;
            g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            Card nova = g.NewCard("05012");
            nova.Zone = Zone.Play; nova.MaxHp = nova.Def.Hp;
            g.Play.Add(nova);
            for (int i = 0; i < 3; i++)
            {
                Card e = g.NewCard("01085");   // 긴급 상황 — [energy] 자원
                e.Zone = Zone.Hand;
                g.Hand.Add(e);
            }
            return g;
        }

        private static void NovaRepeat20261224(StubUi ui)
        {
            Section("노바 05012 같은 공격에 한 번만 제시 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 사용해도 같은 공격에서는 다시 묻지 않는다
            {
                Game g = NovaRepeatSetup(ui);
                int novaPrompts = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "노바") { novaPrompts++; return 0; }
                    return 0;   // 방어 선택 — 그냥 맞는다
                };
                int villainDmg0 = g.Villain.Damage;
                g.AttackPlayer(2, false, false, "테스트", true, g.Villain);
                Check(novaPrompts == 1, "05012: 사용 뒤 같은 공격에 다시 묻지 않는다",
                    "제시 " + novaPrompts + "회");
                Check(g.Villain.Damage - villainDmg0 == 2, "05012: 피해 2점 한 번만",
                    "피해 " + (g.Villain.Damage - villainDmg0));
            }

            // 넘어가도 같은 공격에서는 다시 묻지 않는다
            {
                Game g = NovaRepeatSetup(ui);
                int novaPrompts = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "노바") { novaPrompts++; return -1; }
                    return 0;
                };
                int villainDmg0 = g.Villain.Damage;
                g.AttackPlayer(2, false, false, "테스트", true, g.Villain);
                Check(novaPrompts == 1, "05012: 넘어간 뒤 같은 공격에 다시 묻지 않는다",
                    "제시 " + novaPrompts + "회");
                Check(g.Villain.Damage == villainDmg0, "05012: 넘어가면 피해 없음");
            }

            // 결제 취소해도 같은 공격에서는 다시 묻지 않는다
            {
                Game g = NovaRepeatSetup(ui);
                int novaPrompts = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "노바") { novaPrompts++; return 0; }
                    return 0;
                };
                ui.PayOverride = r => new PaymentResult { Cancelled = true };
                int villainDmg0 = g.Villain.Damage;
                g.AttackPlayer(2, false, false, "테스트", true, g.Villain);
                ui.PayOverride = null;
                Check(novaPrompts == 1, "05012: 결제 취소 뒤 같은 공격에 다시 묻지 않는다",
                    "제시 " + novaPrompts + "회");
                Check(g.Villain.Damage == villainDmg0, "05012: 결제 취소면 피해 없음");
            }
        }
    }
}
