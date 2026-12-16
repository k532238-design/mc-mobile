using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.8 — 하수인·부가 음모의 <b>When Revealed(공개될 때)</b> 와 <b>put into play(플레이에 놓기)</b> 구분.
    ///
    /// 원작 RRG: 카드의 "When Revealed" 능력과 '공개될 때' 키워드(쇄도·선동…)는 그 카드가 **공개**될 때만
    /// 실행한다. 다른 카드의 효과로 **플레이에 놓인** 경우에는 실행하지 않는다.
    /// (진입 자체의 동작 — 교전·신속·강인함·경호·강제 반응 "교전한 뒤" — 은 그대로 실행된다.)
    ///
    /// 잠그는 것:
    ///  ① <c>PutMinion(c, false)</c> → '공개될 때' 효과 없음 / <c>PutMinion(c)</c> → 실행
    ///  ② <c>PutSideScheme(c, src, false)</c> → '공개될 때' 효과 없음 / 생략 → 실행
    ///  ③ '공개될 때' 키워드(선동)도 놓기에는 발동하지 않는다
    ///  ④ 놓기라도 신속(Quickstrike) 같은 진입 동작은 그대로
    ///  ⑤ <c>CardSystem.TryMinionEnter(..., isRevealed:false)</c> 가 핸들러까지 전달된다
    /// </summary>
    public static partial class Program
    {
        private static void V3158WhenRevealed(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ ① 하수인 — 01103 쇼커
            // 인쇄: "<b>When Revealed</b>: Deal 1 damage to each hero."
            Section("v3.15.8 — 하수인 When Revealed 구분 (01103 쇼커)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            int dmg0 = g.Identity.Damage;
            g.PutMinion(g.NewCard("01103"), false);
            Check(g.Identity.Damage == dmg0,
                "01103 — 찾아서 놓기(put into play): '공개될 때' 피해 1이 없다", g.Identity.Damage.ToString());
            Check(g.Minions.Any(m => m.Def.Code == "01103" && m.EngagedWith == g.Active),
                "01103 — 놓기라도 필드에 나와 교전한다");

            // 쇼커는 고유(unique) 하수인이라 같은 카드가 필드에 있으면 두 번째 사본은
            // 진입이 차단된다(RRG Unique Icon). 공개 경로를 보려면 먼저 치워야 한다.
            g.Minions.Clear();
            g.PutMinion(g.NewCard("01103"));
            Check(g.Identity.Damage == dmg0 + 1,
                "01103 — 공개(reveal): '공개될 때' 피해 1이 실행된다", g.Identity.Damage.ToString());

            // ══════════════════════════════════════════ ② 부가 음모 — 01151 습격
            // 인쇄: "<b>When Revealed</b>: Each player chooses to either place 2 threat here or deal 3 damage…"
            Section("v3.15.8 — 부가 음모 When Revealed 구분 (01151 습격)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.SideSchemes.Clear();
            ui.Chooser = p => 0;   // 위협 2를 놓는다
            Card raid = g.NewCard("01151");
            g.PutSideScheme(raid, "테스트", false);
            Check(raid.Threat == raid.Def.BaseThreat,
                "01151 — 플레이에 놓기: '공개될 때' 위협 2가 없다",
                raid.Threat + " / 인쇄 " + raid.Def.BaseThreat);
            Check(g.SideSchemes.Contains(raid), "01151 — 놓기라도 필드에 나온다");

            Card raid2 = g.NewCard("01151");
            g.PutSideScheme(raid2, "테스트");
            Check(raid2.Threat == raid2.Def.BaseThreat + 2,
                "01151 — 공개: '공개될 때' 위협 2가 실행된다", raid2.Threat.ToString());

            // ══════════════════════════════════════════ ③ '공개될 때' 키워드 — 선동(Incite)
            // 04152 하이드라 병사 — 인쇄 "Incite 1 (When this card is revealed, place 1 threat on the main scheme.)"
            Section("v3.15.8 — 공개 키워드(선동)는 놓기에서 발동하지 않는다 (04152)");
            g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "hawkeye");
            g.Minions.Clear();
            // 메인 음모 위협의 권위값은 Game.Threat 다(MainScheme.Threat 카드 필드가 아님).
            int threat0 = g.Threat;
            g.PutMinion(g.NewCard("04152"), false);
            Check(g.Threat == threat0,
                "04152 — 놓기: 선동 1이 발동하지 않는다", g.Threat.ToString());

            g.PutMinion(g.NewCard("04152"));
            Check(g.Threat == threat0 + 1,
                "04152 — 공개: 선동 1이 발동한다", g.Threat.ToString());

            // ══════════════════════════════════════════ ④ 진입 동작은 그대로 — 신속(01167 벌처)
            Section("v3.15.8 — 놓기라도 신속(Quickstrike)은 그대로 (01167 벌처)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            int dmg1 = g.Identity.Damage;
            g.PutMinion(g.NewCard("01167"), false);
            Check(g.Identity.Damage > dmg1,
                "01167 — 놓기라도 신속으로 곧바로 공격한다", dmg1 + " → " + g.Identity.Damage);

            // ══════════════════════════════════════════ ⑤ 새 시스템 디스패치 경로
            // 01110 하이드라 폭파병 — "When Revealed: Choose to either take 2 damage or place 1 threat…"
            Section("v3.15.8 — 카드 시스템 MinionEnter 도 공개 여부를 받는다 (01110)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            int prompts0 = ui.Prompts.Count;
            int hp1 = g.Identity.Damage;
            bool handled = CardSystem.TryMinionEnter(g, g.NewCard("01110"), null, null, false);
            Check(handled, "01110 — 핸들러가 등록되어 있다");
            Check(ui.Prompts.Count == prompts0,
                "01110 — 놓기: '공개될 때' 선택 창이 뜨지 않는다", (ui.Prompts.Count - prompts0).ToString());
            Check(g.Identity.Damage == hp1,
                "01110 — 놓기: 피해 2/위협 1 어느 쪽도 실행되지 않는다", g.Identity.Damage.ToString());

            bool handled2 = CardSystem.TryMinionEnter(g, g.NewCard("01110"), null, null, true);
            Check(handled2, "01110 — 공개 경로도 핸들러로 간다");
            Check(ui.Prompts.Count == prompts0 + 1,
                "01110 — 공개: '공개될 때' 선택 창이 뜨다", (ui.Prompts.Count - prompts0).ToString());
            Check(g.Identity.Damage == hp1 + 2,
                "01110 — 공개: 고른 대로 피해 2가 적용된다", g.Identity.Damage.ToString());
        }
    }
}
