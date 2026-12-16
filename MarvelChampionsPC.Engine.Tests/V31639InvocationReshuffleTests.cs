using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.39 — 닥터 스트레인지 인보케이션 덱 소실 제보 재현.
    /// 공식 인서트 규칙: 맨 위 카드는 항상 앞면으로 두고, 덱이 비면
    /// 버린 더미를 섞어 즉시 다시 만든다(조우 카드 페널티 없음).
    /// 기존 구현은 다음 사용/버리기 시도 때에야 섞는 지연 방식이라,
    /// 마지막 카드를 쓴 직후 덱이 빈 상태로 남아 화면에서 사라져 보였다.
    /// (09029 어둠의 차원을 열다로 1장이 음모 아래에 있으면 4장만 써도 빈다.)
    /// </summary>
    public static partial class Program
    {
        private static void V31639InvocationReshuffle(StubUi ui)
        {
            Section("v3.16.39 — 인보케이션 덱이 비면 즉시 재셔플");

            // ── 제보 재현: 1장이 음모 아래에 있는 상태에서 나머지 4장을 다 쓴 경우
            Game g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "drs");
            Check(g.InvocationDeck.Count == 5, "인보케이션 덱 5장", g.InvocationDeck.Count.ToString());
            Card dark = g.NewCard("09029");
            dark.Zone = Zone.Play;
            g.SideSchemes.Add(dark);
            Card held = g.InvocationDeck[0];
            g.InvocationDeck.RemoveAt(0);
            held.Zone = Zone.SetAside;
            held.Host = dark;
            dark.Attachments.Add(held);
            for (int i = 0; i < 4; i++) g.DiscardInvocation("테스트");
            Check(g.InvocationTop != null, "4장을 다 써도 인보케이션 맨 위 카드가 사라지지 않는다",
                $"덱 {g.InvocationDeck.Count} · 버림 {g.InvocationDiscard.Count}");
            Check(g.InvocationDeck.Count == 4 && g.InvocationDiscard.Count == 0,
                "덱이 비는 즉시 버린 더미 4장을 섞어 다시 만든다",
                $"덱 {g.InvocationDeck.Count} · 버림 {g.InvocationDiscard.Count}");
            Check(!g.InvocationDeck.Contains(held) && !g.InvocationDiscard.Contains(held)
                    && dark.Attachments.Contains(held),
                "음모 아래의 인보케이션 카드는 재셔플에 섞이지 않는다");

            // ── 5장을 다 버린 경우: 6번째 시도를 기다리지 않고 바로 다시 만든다
            g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "drs");
            int encBefore = g.EncounterDeck.Count;
            for (int i = 0; i < 5; i++) g.DiscardInvocation("테스트");
            Check(g.InvocationDeck.Count == 5 && g.InvocationDiscard.Count == 0 && g.InvocationTop != null,
                "5장을 다 버리면 즉시 5장 덱으로 재셔플된다",
                $"덱 {g.InvocationDeck.Count} · 버림 {g.InvocationDiscard.Count}");
            Check(g.EncounterDeck.Count == encBefore, "재셔플에 조우 카드 추가 페널티가 없다");

            // ── 주문 숙련으로 마지막 카드를 쓴 경우
            g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "drs");
            Card winds = g.InvocationDeck.First(c => c.Def.Code == "09036");
            g.InvocationDeck.Remove(winds);
            g.InvocationDiscard.AddRange(g.InvocationDeck);
            g.InvocationDeck.Clear();
            g.InvocationDeck.Add(winds);
            g.Form = Form.Hero;
            g.Identity.Exhausted = false;
            ui.Chooser = p => 0;
            g.HeroSpecial();
            Check(g.InvocationDeck.Count == 5 && g.InvocationDiscard.Count == 0 && g.InvocationTop != null,
                "주문 숙련으로 마지막 카드를 쓰면 즉시 재셔플된다",
                $"덱 {g.InvocationDeck.Count} · 버림 {g.InvocationDiscard.Count}");

            // ── 신비술의 대가로 마지막 카드를 쓴 경우: 재셔플 없이 맨 위로 되돌아온다
            //    (공식 판정: 처리와 되돌리기 사이에 재셔플 창이 없다. 중복 방지 확인)
            g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "drs");
            winds = g.InvocationDeck.First(c => c.Def.Code == "09036");
            g.InvocationDeck.Remove(winds);
            g.InvocationDiscard.AddRange(g.InvocationDeck);
            g.InvocationDeck.Clear();
            g.InvocationDeck.Add(winds);
            Card master = GiveCard(g, "09005");
            g.Form = Form.Hero;
            g.Identity.Exhausted = false;
            ui.Chooser = p => 0;
            g.PlayCard(master);
            Check(g.InvocationDeck.Count == 1 && g.InvocationTop == winds && g.InvocationDiscard.Count == 4,
                "신비술의 대가: 마지막 카드는 재셔플 없이 맨 위로 되돌아온다",
                $"덱 {g.InvocationDeck.Count} · 버림 {g.InvocationDiscard.Count} · 맨 위 {g.InvocationTop?.Def.Code}");
            Check(g.InvocationDeck.Concat(g.InvocationDiscard).Select(c => c.Def.Code).Distinct().Count() == 5,
                "신비술의 대가: 인보케이션 카드가 중복되지 않는다");

            // ── 어둠의 차원을 열다가 마지막 카드를 음모 아래에 놓는 경우
            g = NewSetup(ui, "crossbones", Difficulty.Normal, "hydra_assault", "drs");
            Card last = g.InvocationDeck[0];
            g.InvocationDeck.RemoveAt(0);
            g.InvocationDiscard.AddRange(g.InvocationDeck);
            g.InvocationDeck.Clear();
            g.InvocationDeck.Add(last);
            dark = g.NewCard("09029");
            dark.Zone = Zone.Play;
            g.SideSchemes.Add(dark);
            g.OnWave1BSideSchemeEnter(dark);
            Check(dark.Attachments.Contains(last), "어둠의 차원을 열다: 맨 위 카드를 음모 아래에 놓는다");
            Check(g.InvocationDeck.Count == 4 && g.InvocationDiscard.Count == 0 && g.InvocationTop != null,
                "어둠의 차원을 열다로 덱이 비면 버린 더미를 즉시 섞어 다시 만든다",
                $"덱 {g.InvocationDeck.Count} · 버림 {g.InvocationDiscard.Count}");
        }
    }
}
