using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.9 — Hinder(방해) X는 RRG 1.6 기준 <b>카드가 플레이에 들어올 때</b> 시작 위협 위에 X×인원을 <b>더한다</b>.
    ///  · 1.4의 "is revealed" 문구가 1.6에서 "enters play"로 개정됐다 — 공개·놓기(put into play)·셋업을 가리지 않는다.
    ///  · 전에는 팩별 표(GMW·SM·뮤턴트 제네시스)가 시작 위협을 Hinder 값으로 덮어썼고, MTS·후드·모조 등은 빠져 있었다.
    ///  · 지금은 `PutSideScheme` → `SideSchemeHinderThreat` 한 곳에서 팩 구분 없이 계산한다.
    /// </summary>
    public static partial class Program
    {
        private static void V3159Hinder(StubUi ui)
        {
            Game g;
            Section("v3.15.9 — Hinder(방해) 위협 = 시작 위협 + X×인원 (RRG 1.6)");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");

            // 16066 봉쇄(GMW) — 시작 2 + 방해 2 = 4 (전에는 2로 덮여 있었다)
            Card c = g.NewCard("16066");
            g.PutSideScheme(c, "테스트");
            Check(c.Threat == 4, "16066 봉쇄 — 시작 2 + 방해 2×1 = 4", c.Threat.ToString());

            // 16178a 바둔의 맹공(표준) — 시작 2 + 방해 3 = 5
            Card b = g.NewCard("16178a");
            g.PutSideScheme(b, "테스트");
            Check(b.Threat == 5, "16178a 바둔의 맹공 — 시작 2 + 방해 3 = 5", b.Threat.ToString());

            // 39037 범죄 현장 수사(모조) — 시작 5 + 방해 1 = 6 (전에는 팩 게이트에 걸려 Hinder 미적용)
            Card m = g.NewCard("39037");
            g.PutSideScheme(m, "테스트");
            Check(m.Threat == 6, "39037 범죄 현장 수사 — 시작 5 + 방해 1 = 6", m.Threat.ToString());

            // 24011 억제되지 않은 야망(후드) — 시작 2 + 방해 2 = 4 (진입 처리기가 덮어쓰지 않는다)
            Card h = g.NewCard("24011");
            g.PutSideScheme(h, "테스트");
            Check(h.Threat == 4, "24011 억제되지 않은 야망 — 시작 2 + 방해 2 = 4", h.Threat.ToString());

            // 21110 공격받는 도시(MTS) — 시작 2 + 방해 1 = 3 (전에는 표가 뒤집기에만 걸려 있었다)
            Card t = g.NewCard("21110");
            g.PutSideScheme(t, "테스트");
            Check(t.Threat == 3, "21110 공격받는 도시 — 시작 2 + 방해 1 = 3", t.Threat.ToString());

            // Hinder 없는 카드는 시작 위협 그대로 — 16069 는 GMW 표에 0으로 적혀 있어 위협이 0이 되던 카드
            Card n = g.NewCard("16069");
            g.PutSideScheme(n, "테스트");
            Check(n.Threat == 3, "16069 공간 배치 — Hinder 없음: 시작 3 그대로", n.Threat.ToString());

            // '놓기'(put into play)에도 붙는다 — RRG 1.6 "enters play"
            Card p = g.NewCard("16066");
            g.PutSideScheme(p, "테스트(놓기)", false);
            Check(p.Threat == 4, "16066 — 놓기(put into play)에도 방해 2가 붙는다(RRG 1.6)", p.Threat.ToString());

            // 인쇄값(1인당)을 데이터 본문에서 읽는다
            Check(g.SideSchemeHinderPerHero("27102a") == 10, "27102a — 방해 10[per_hero]",
                g.SideSchemeHinderPerHero("27102a").ToString());
            Check(g.SideSchemeHinderPerHero("16178b") == 4, "16178b — 방해 4[per_hero]",
                g.SideSchemeHinderPerHero("16178b").ToString());
            Check(g.SideSchemeHinderPerHero("16069") == 0, "16069 — Hinder 없음",
                g.SideSchemeHinderPerHero("16069").ToString());
        }
    }
}
