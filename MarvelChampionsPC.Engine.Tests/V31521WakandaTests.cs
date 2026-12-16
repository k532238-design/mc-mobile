using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.21 — 와칸다 포에버! 보복을 단계마다 발동 (2026-12-12 사용자 결정).
    /// 팬서 클로·비브라늄 슈트는 Special (attack)이라 각 단계가 따로 해결되는 공격이다
    /// (RRG v1.8 p.10). 예전에는 연속 처리 전체를 한 번의 공격으로 보고 끝에 보복을
    /// 한 번만 줬고, 격파된 하수인의 보복도 들어갈 수 있었다.
    /// </summary>
    public static partial class Program
    {
        private static void V31521Wakanda(StubUi ui)
        {
            Game g;

            // ══════════ 클로 → 슈트 순서: 보복이 단계마다, 슈트가 보복 피해까지 옮긴다
            Section("v3.15.21 — 와칸다 포에버!: 공격 단계마다 보복");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            Card claw = V3121Play(g, "01047");
            Card suit = V3121Play(g, "01049");
            Card whip = V3121Minion(g, "01172", 10);   // 위플래시 — 보복 1
            g.Identity.Damage = 3;
            ui.Chooser = p =>
            {
                // 업그레이드 순서 선택: 클로 먼저, 그다음 슈트
                int i = p.Options.FindIndex(o => (o.Tag as Card) == claw);
                if (i >= 0) return i;
                i = p.Options.FindIndex(o => (o.Tag as Card) == suit);
                if (i >= 0) return i;
                // 공격 대상 선택: 위플래시
                i = p.Options.FindIndex(o => (o.Tag as Card) == whip);
                return i >= 0 ? i : 0;
            };
            g.ResolveWakandaForever();
            // 클로 피해 2 → 보복 1 (히어로 3→4) → 슈트(마지막 단계) 피해 2 이동 (히어로 4→2)
            // → 보복 1 (히어로 2→3). 위플래시 총 피해 4.
            Check(whip.Damage == 4, "위플래시가 클로 2 + 슈트 2 = 피해 4를 받는다",
                "damage=" + whip.Damage);
            Check(g.Identity.Damage == 3,
                "보복이 단계마다 발동하고 슈트가 보복으로 늘어난 피해까지 옮긴다 (3→4→2→3)",
                "heroDamage=" + g.Identity.Damage);

            // ══════════ 클로로 격파한 하수인은 보복하지 않는다
            Section("v3.15.21 — 와칸다 포에버!: 격파된 하수인은 보복 없음");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            V3121Play(g, "01047");
            Card whip2 = V3121Minion(g, "01172", 2);   // 체력 2 — 마지막 단계 클로 피해 4로 격파
            g.Identity.Damage = 0;
            ui.Chooser = p =>
            {
                int i = p.Options.FindIndex(o => (o.Tag as Card) == whip2);
                return i >= 0 ? i : 0;
            };
            g.ResolveWakandaForever();
            Check(!g.Minions.Contains(whip2), "위플래시가 클로로 격파된다");
            Check(g.Identity.Damage == 0, "격파된 하수인은 보복하지 않는다",
                "heroDamage=" + g.Identity.Damage);
        }
    }
}
