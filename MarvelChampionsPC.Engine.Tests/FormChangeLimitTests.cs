using System;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 폼 전환 횟수 (RRG v1.8 FORM) — 카드 능력이 형태를 바꾸게 하면
    /// 라운드 기본 자발적 전환 1회를 소모하지 않는다.
    /// 이중 인격(01025) 제보(2026-12-18) 회귀 + SP//dr 카드 효과 전환.
    /// </summary>
    public static partial class Program
    {
        private static void FormChangeLimit(StubUi ui)
        {
            Game g;
            ui.Chooser = p => 0;

            // ── 이중 인격 먼저 → 기본 전환이 남아 있다
            Section("폼 전환 횟수 — 01025 이중 인격 뒤 기본 전환");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            Check(g.Form == Form.AlterEgo && !g.FormChangedThisRound, "일상 형태로 시작, 기본 전환 미사용");
            Card split = g.NewCard("01025");
            split.Zone = Zone.Hand;
            g.Hand.Add(split);
            g.PlayCardFree(split);
            Check(g.Form == Form.Hero, "이중 인격: 히어로 형태로 전환");
            Check(!g.FormChangedThisRound, "이중 인격: 기본 전환을 소모하지 않는다");
            g.FlipForm();
            Check(g.Form == Form.AlterEgo && g.FormChangedThisRound, "이후 기본 전환 사용 가능");
            g.FlipForm();
            Check(g.Form == Form.AlterEgo, "기본 전환은 라운드당 1회");

            // ── 기본 전환 먼저 → 이중 인격으로 또 전환할 수 있다
            Section("폼 전환 횟수 — 기본 전환 뒤 01025 이중 인격");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.FlipForm();
            Check(g.Form == Form.Hero && g.FormChangedThisRound, "기본 전환으로 히어로 형태");
            split = g.NewCard("01025");
            split.Zone = Zone.Hand;
            g.Hand.Add(split);
            g.PlayCardFree(split);
            Check(g.Form == Form.AlterEgo, "기본 전환을 썼어도 이중 인격으로 전환 가능");
            Check(g.FormChangedThisRound, "기본 전환 사용 기록은 그대로");

            // ── SP//dr 카드 효과 전환도 기본 전환을 소모하지 않는다
            Section("폼 전환 횟수 — SP//dr 카드 효과 전환");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spdr");
            Form before = g.Form;
            Check(g.ChangeFormByEffect(), "SP//dr 카드 효과 전환 성공");
            Check(g.Form != before && !g.FormChangedThisRound, "SP//dr 카드 효과 전환은 기본 전환 미소모");
            g.FlipForm();
            Check(g.Form == before && g.FormChangedThisRound, "SP//dr 이후 기본 전환 사용 가능");
        }
    }
}
