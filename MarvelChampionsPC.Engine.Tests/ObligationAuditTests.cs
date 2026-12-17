using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 의무 카드 전수 감사 (2026-12-15) — 115장 대조에서 나온 확정 문제 회귀 테스트.
    /// </summary>
    public static partial class Program
    {
        private static Game OblSetup(StubUi ui, string hero, Form form)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero);
            g.Form = form;
            g.Play.Clear(); g.Discard.Clear(); g.Hand.Clear(); g.Minions.Clear();
            return g;
        }

        private static Card OblInPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            g.Play.Add(c);
            return c;
        }

        private static void ObligationAudit(StubUi ui)
        {
            Game g;
            ui.Chooser = p => 0;

            // ── 22027 열등감: 선택 흐름이 한 번만 뜬다 (종전 공용+전용 이중)
            Section("의무 감사 — 22027 열등감 단일 흐름");
            g = OblSetup(ui, "nebula", Form.Hero);
            int prompts = 0;
            ui.Chooser = p => { prompts++; return p.Options.Count - 1; };   // 전환 거부 → 두 번째 선택지
            g.ResolveObligation(g.NewCard("22027"));
            Check(prompts == 2, "22027: 전환 질문+선택지 각 1회만 뜸", "prompts=" + prompts);

            // ── 44032 입담 좋은 용병: 말을 하지 않았으면 버린다 (종전 반전)
            Section("의무 감사 — 44032 입담 좋은 용병 조건");
            g = OblSetup(ui, "deadpool", Form.Hero);
            Card merc = OblInPlay(g, "44032");
            ui.Chooser = p => 0;   // 말했다 — 그대로 둔다
            g.W74EndOfPlayerPhase();
            Check(g.Play.Contains(merc), "44032: 말을 했으면 그대로 남음");
            ui.Chooser = p => 1;   // 말하지 않았다 — 버린다
            g.W74EndOfPlayerPhase();
            Check(!g.Play.Contains(merc) && g.EncounterDiscard.Contains(merc),
                "44032: 말을 하지 않았으면 조우 버린 더미로 버림");

            // ── 의무 버림 더미: 플레이어 버린 더미가 아니라 조우 버린 더미
            Section("의무 감사 — 의무 버림 더미");
            g = OblSetup(ui, "spider-man", Form.Hero);
            Card obl = OblInPlay(g, "46024");
            g.DiscardPlayerCard(obl);
            Check(g.EncounterDiscard.Contains(obl) && !g.Discard.Contains(obl),
                "46024: 의무는 조우 버린 더미로 감(플레이어 덱에 섞이지 않음)");

            // ── 42024·40160·40161 클릭 발동 연결
            Section("의무 감사 — 일상 행동 클릭 연결");
            g = OblSetup(ui, "angel", Form.AlterEgo);
            Card influence = OblInPlay(g, "42024");
            Check(CardSystem.IsRegistered("42024", CardTrigger.Activate) && g.CanActivate(influence),
                "42024 아포칼립스의 영향: 일상 행동 핸들러 등록+클릭 가능");
            Card drama = OblInPlay(g, "40160");
            Card seeds = OblInPlay(g, "40161");
            Check(g.CanActivate(drama) && g.CanActivate(seeds),
                "40160 꾸며낸 드라마·40161 불화의 씨앗: 클릭 가능");

            // ── 40160·40161 의무 핸들러(ResolveSecondOption)도 조우 버린 더미로
            //    (종전 g.Discard 직접 투입 — 플레이어 덱에 섞여 재순환되던 문제)
            Section("의무 감사 — 40160·40161 핸들러 버림 더미");
            g = OblSetup(ui, "angel", Form.AlterEgo);
            ui.Chooser = p => 0;
            drama = OblInPlay(g, "40160");
            Check(CardSystem.TryObligation(g, drama)
                && g.EncounterDiscard.Contains(drama) && !g.Discard.Contains(drama)
                && !g.Play.Contains(drama) && drama.Zone == Zone.EncounterDiscard,
                "40160 꾸며낸 드라마: 핸들러로 버리면 조우 버린 더미로 감");
            g = OblSetup(ui, "angel", Form.AlterEgo);
            seeds = OblInPlay(g, "40161");
            Card genius = g.NewCard("01089");   // 천재 — [mental][mental]
            genius.Zone = Zone.Hand; genius.Owner = g.Active; g.Hand.Add(genius);
            Check(CardSystem.TryObligation(g, seeds)
                && g.EncounterDiscard.Contains(seeds) && !g.Discard.Contains(seeds)
                && !g.Play.Contains(seeds) && seeds.Zone == Zone.EncounterDiscard,
                "40161 불화의 씨앗: 핸들러로 버리면 조우 버린 더미로 감");

            // ── 56054 복잡한 혈통: 형태 변환 업그레이드 0장이어도 두 번째 선택지 가능
            Section("의무 감사 — 56054 복잡한 혈통 두 번째 선택지");
            g = OblSetup(ui, "hulkling", Form.Hero);
            prompts = 0;
            ui.Chooser = p => { prompts++; return p.Options.Count - 1; };   // 전환 거부 → 두 번째 선택지
            Card lineage = g.NewCard("56054");
            g.ResolveObligation(lineage);
            Check(g.Form == Form.Hero && g.EncounterDiscard.Contains(lineage),
                "56054: 업그레이드가 없어도 전환 강제 없이 두 번째 선택지로 버림",
                "form=" + g.Form + ", prompts=" + prompts);

            // ── 19025 부스트 아이콘 데이터
            Section("의무 감사 — 데이터");
            Check(CardDatabase.Get("19025").Boost == 2,
                "19025 다른 삶의 기억: 부스트 아이콘 2개",
                "boost=" + CardDatabase.Get("19025").Boost);

            // ── 60032 감각 과부하: 만피여도 기본 회복으로 버릴 수 있다
            Section("의무 감사 — 60032 만피 기본 회복 해제");
            g = OblSetup(ui, "daredevil", Form.AlterEgo);
            Card overload = OblInPlay(g, "60032");
            g.Identity.Damage = 0;
            g.Identity.Exhausted = false;
            ui.Chooser = p => 0;
            g.Recover();
            Check(!g.Play.Contains(overload) && g.EncounterDiscard.Contains(overload),
                "60032: 피해 0이어도 기본 회복 뒤 일상 반응으로 버림");
        }
    }
}
