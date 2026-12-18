using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 조우 카드(하수인·음모·환경·빌런·장착·의무)의 히어로/일상/행동 능력은
    /// 카드 자체를 눌러(모바일 탭·PC 클릭) 발동할 수 있어야 한다(2026-12-18).
    /// 상세는 꾹 누르기. 전에는 모바일이 장착·음모에만 발동 표시를 실어
    /// 에디슨의 거대 로봇(05028) 같은 하수인을 눌러도 확대 창만 열렸다.
    /// </summary>
    public static partial class Program
    {
        private static void EncounterActionTap(StubUi ui)
        {
            Section("조우 카드 행동 탭 발동 — 하수인·음모·환경 전수");

            Game g = NewGame(ui);

            // 행동 머리말이 있는 조우 카드 전수 — 플레이에 있으면 CanActivate여야 한다.
            // 강제 행동만 있는 카드는 자동 발동이라 수동 탭 대상에서 제외한다.
            var missing = new List<string>();
            int total = 0;
            foreach (CardDef d in CardDatabase.All.Values.OrderBy(d => d.Code))
            {
                if (d.Kind != CardType.Minion && d.Kind != CardType.SideScheme &&
                    d.Kind != CardType.MainScheme && d.Kind != CardType.Environment &&
                    d.Kind != CardType.Villain && d.Kind != CardType.Attachment &&
                    d.Kind != CardType.Treachery && d.Kind != CardType.Obligation) continue;
                string t = d.Text ?? "";
                // 능력 머리말이 줄 맨 앞에 있을 때만 자기 행동이다
                // (오염된 시간의 흐름 11022처럼 남의 행동을 언급한 문구는 제외).
                bool manual = t.StartsWith("<b>히어로 행동</b>") || t.Contains("\n<b>히어로 행동</b>") ||
                              t.StartsWith("<b>일상 행동</b>") || t.Contains("\n<b>일상 행동</b>") ||
                              t.StartsWith("<b>행동</b>") || t.Contains("\n<b>행동</b>");
                if (!manual) continue;
                total++;
                Card c = g.NewCard(d.Code);
                c.Zone = Zone.Play;
                // 장착 카드는 붙은 대상이 있어야 해제 행동 판정이 선다.
                if (d.Kind == CardType.Attachment) c.Host = g.Villain;
                // 메인 음모 행동은 그 카드가 현재 메인 음모일 때만 판정이 선다.
                Card oldMain = g.MainScheme;
                if (d.Kind == CardType.MainScheme) g.MainScheme = c;
                bool ok = g.CanActivate(c);
                g.MainScheme = oldMain;
                if (!ok) missing.Add(d.Code + " " + d.Ko);
            }
            Check(missing.Count == 0,
                "행동 있는 조우 카드 " + total + "장 전부 눌러서 발동 가능",
                string.Join(", ", missing));

            // 에디슨의 거대 로봇(05028) — 히어로 행동으로 정신 자원 소비해 본문 무효.
            Game g2 = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "ms-marvel");
            // 히어로 형태로 전환하고 정신 자원 카드를 손에 쥔다.
            if (g2.Form != Form.Hero) g2.FlipForm();
            Card robot = g2.NewCard("05028");
            robot.Zone = Zone.Play;
            g2.Minions.Add(robot);
            foreach (Card c in g2.Hand.ToList()) g2.DiscardFromHand(c);
            Card mental = g2.NewCard("01089");   // 정신 자원 카드
            mental.Zone = Zone.Hand;
            g2.Hand.Add(mental);
            Check(g2.CanActivate(robot), "에디슨의 거대 로봇을 눌러 히어로 행동 발동 가능");
            Check(string.IsNullOrEmpty(g2.AbilityBlockReason(robot)),
                "정신 자원이 있으면 거대 로봇 행동 차단 이유 없음",
                g2.AbilityBlockReason(robot) ?? "");
            g2.ActivateCard(robot);
            Check(g2.Wave1IsBlankedThisPhase(robot),
                "거대 로봇 히어로 행동으로 이번 단계 본문이 무효가 된다");
            Check(!g2.Hand.Contains(mental), "거대 로봇 행동으로 정신 자원 카드가 소비된다");
        }
    }
}
