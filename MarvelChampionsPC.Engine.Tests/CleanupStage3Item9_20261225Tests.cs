using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 3단계 항목9(2026-12-25) — 재판 소유/조종 분리(묶음7).
    /// A2 브라더 부두 09012/56042 · B1 에이전트 콜슨 08011/50047은 항목8에서
    /// 조종자 기준으로 처리돼 항목8 테스트가 고정한다(여기서는 확인만).
    /// C16 메이크 더 콜 01071·03016·21056/23020 · B2 어벤져스 본부 58034/59032.
    /// </summary>
    public static partial class Program
    {
        private static void CleanupStage3Item9_20261225(StubUi ui)
        {
            Section("정리 3단계 항목9 — 소유/조종 분리 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── C16 메이크 더 콜 4코드: 소유자는 원래 더미 플레이어, 조종만 이동,
            //    진입 카운터 초기화, 성향 자원 2배로 인쇄 비용 지불
            foreach (string code in new[] { "01071", "03016", "21056", "23020" })
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                p0.Play.Clear(); p1.Play.Clear();
                p0.Discard.Clear(); p1.Discard.Clear();
                Card hawk = g.NewCard("03012");   // 호크아이 지휘 비용3, 화살 카운터 4개로 등장
                hawk.Zone = Zone.Discard; hawk.Owner = p1;
                hawk.Counters = 1;   // 버린 더미에 남은 옛 카운터 — 진입 때 초기화돼야 한다
                p1.Discard.Add(hawk);
                // 지휘의 힘(2배면 2) + 자원 1장 = 3. 2배가 없으면 비용 3을 못 낸다.
                CaHand(g, p0, "01072");
                CaHand(g, p0, "01051");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, hawk));
                    return i >= 0 ? i : 0;
                };
                using (g.As(p0)) g.ResolveMakeTheCall(code);
                Check(p0.Play.Contains(hawk) && g.ControllerOf(hawk) == p0,
                    "C16 " + code + " 조종은 지금 플레이어에게 이동");
                Check(hawk.Owner == p1 && !p1.Discard.Contains(hawk),
                    "C16 " + code + " 소유자는 원래 버린 더미 플레이어 유지");
                Check(hawk.Counters == 4,
                    "C16 " + code + " 진입 카운터 초기화(화살 4개)",
                    "counters=" + hawk.Counters);
                Check(p0.Hand.Count == 0,
                    "C16 " + code + " 성향 자원 2배로 인쇄 비용 3 지불",
                    "hand=" + p0.Hand.Count);
                // 떠날 때는 소유자 버린 더미로
                using (g.As(p0)) g.DiscardFromPlay(hawk, "항목9 테스트");
                Check(p1.Discard.Contains(hawk) && !p0.Discard.Contains(hawk),
                    "C16 " + code + " 플레이를 떠나면 소유자 버린 더미로");
            }

            // ── C16 탈락한 플레이어의 버린 더미는 후보에서 제외(뒤군에서 가져옴)
            foreach (string code in new[] { "01071", "23020" })
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                p0.Discard.Clear(); p1.Discard.Clear();
                Card ally = g.NewCard("01020");
                ally.Zone = Zone.Discard; ally.Owner = p1;
                p1.Discard.Add(ally);
                p1.Defeated = true;
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p => 0;
                using (g.As(p0)) g.ResolveMakeTheCall(code);
                Check(ui.Prompts.Count == prompts0 && p1.Discard.Contains(ally) &&
                      !p0.Play.Contains(ally),
                    "C16 " + code + " 탈락자 버린 더미 동료는 후보 아님");
            }

            // ── C16 23020 취소 롤백: 대상 선택 취소·결제 취소 모두 이벤트가 손으로
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                p0.Play.Clear(); p0.Discard.Clear();
                Card ally = g.NewCard("01020");   // 헬캣 비용3
                ally.Zone = Zone.Discard; ally.Owner = p0;
                p0.Discard.Add(ally);
                Card ev = CaHand(g, p0, "23020");
                CaHand(g, p0, "01051"); CaHand(g, p0, "01051"); CaHand(g, p0, "01051");
                ui.Chooser = p => p.Title.Contains("메이크 더 콜") ? -1 : 0;
                bool played;
                using (g.As(p0)) played = g.PlayCard(ev);
                Check(!played && p0.Hand.Contains(ev) && p0.Discard.Contains(ally),
                    "C16 23020 대상 선택 취소 시 이벤트까지 롤백");

                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ally));
                    return i >= 0 ? i : 0;
                };
                ui.PayOverride = r => new PaymentResult { Cancelled = true };
                using (g.As(p0)) played = g.PlayCard(ev);
                ui.PayOverride = null;
                Check(!played && p0.Hand.Contains(ev) && p0.Discard.Contains(ally) &&
                      p0.Hand.Count == 4,
                    "C16 23020 결제 취소 시 이벤트·자원까지 롤백",
                    "hand=" + p0.Hand.Count);
            }

            // ── B2 어벤져스 본부 플레이 제한: 현재 특성(부여 포함) 판정
            foreach (string code in new[] { "58034", "59032" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card hq = CaHand(g, g.Active, code);
                g.Form = Form.AlterEgo;   // 피터 파커 — [[어벤져]] 없음
                Check(g.PlayBlockReason(hq) != null,
                    "B2 " + code + " 일상 형태(어벤져 특성 없음)에서는 플레이 불가");
                g.Form = Form.Hero;       // 스파이더맨 — [[어벤져]]
                Check(g.PlayBlockReason(hq) == null,
                    "B2 " + code + " 히어로 형태 어벤져 특성이면 플레이 가능");
                g.Form = Form.AlterEgo;
                g.Identity.GrantedTraits.Add("Avenger");   // 부여된 특성
                Check(g.PlayBlockReason(hq) == null,
                    "B2 " + code + " 부여된 어벤져 특성으로도 플레이 가능(현재 특성 판정)");
            }

            // ── B2 끼우기·플레이: 별도 보관 존, 비용 전 취소, 소유자 유지
            foreach (string code in new[] { "58034", "59032" })
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                p0.Play.Clear();
                Card hq = CaPlay(g, p0, code);
                Card cat = CaHand(g, p0, "01002");   // 블랙 캣 비용2, 플레이하면 덱 2장 버림
                cat.Owner = p1;   // 소유자는 다른 플레이어인 상황(조종/소유 분리 확인용)

                // 끼우기 취소(후보 1장이어도) — 본부 소진 없음
                ui.Chooser = p => -1;
                using (g.As(p0)) g.ActivateCard(hq);
                Check(!hq.Exhausted && p0.Hand.Contains(cat),
                    "B2 " + code + " 끼우기 취소 시 본부 소진·이동 없음");

                // 끼우기 — 별도 보관 존
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, cat));
                    return i >= 0 ? i : 0;
                };
                using (g.As(p0)) g.ActivateCard(hq);
                Check(hq.Exhausted && cat.Zone == Zone.SetAside && cat.Host == hq &&
                      hq.Attachments.Contains(cat) && !p0.Play.Contains(cat) &&
                      !p0.Hand.Contains(cat) && cat.Owner == p1,
                    "B2 " + code + " 끼운 동료는 별도 보관 존(SetAside), 소유자 유지",
                    "zone=" + cat.Zone);

                // 플레이 사전 질문 취소 — 비용 전 취소 가능
                hq.Exhausted = false;
                ui.Chooser = p => -1;
                using (g.As(p0)) g.ActivateCard(hq);
                Check(!hq.Exhausted && hq.Attachments.Contains(cat) && cat.Zone == Zone.SetAside,
                    "B2 " + code + " 끼운 동료 플레이 사전 질문 취소 시 소진 없음");

                // 결제 취소 — 본부 소진 되돌리고 다시 끼워짐
                CaHand(g, p0, "01051"); CaHand(g, p0, "01051");
                ui.Chooser = p => 0;
                ui.PayOverride = r => new PaymentResult { Cancelled = true };
                using (g.As(p0)) g.ActivateCard(hq);
                ui.PayOverride = null;
                Check(!hq.Exhausted && hq.Attachments.Contains(cat) &&
                      cat.Zone == Zone.SetAside && p0.Hand.Count == 2,
                    "B2 " + code + " 결제 취소 시 본부 소진 롤백·동료 재끼움",
                    "hand=" + p0.Hand.Count);

                // 플레이 성공 — 정식 플레이(블랙 캣: 플레이하면 덱 맨 위 2장 버림)
                int deck0 = p0.Deck.Count;
                ui.Chooser = p => 0;
                using (g.As(p0)) g.ActivateCard(hq);
                Check(hq.Exhausted && p0.Play.Contains(cat) && g.ControllerOf(cat) == p0 &&
                      cat.Owner == p1 && cat.Zone == Zone.Play,
                    "B2 " + code + " 끼운 동료 플레이 — 조종은 본부 조종자, 소유자 유지");
                Check(p0.Deck.Count == deck0 - 2,
                    "B2 " + code + " '놓기'가 아닌 플레이로 들어와 플레이 반응 발동(덱 -2)",
                    "deck " + deck0 + "→" + p0.Deck.Count);
            }

            // ── B2 본부가 플레이를 떠나면 끼운 동료는 소유자 버린 더미로
            foreach (string code in new[] { "58034", "59032" })
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                p0.Play.Clear(); p0.Discard.Clear(); p1.Discard.Clear();
                Card hq = CaPlay(g, p0, code);
                Card ally = CaHand(g, p0, "01020");
                ally.Owner = p1;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ally));
                    return i >= 0 ? i : 0;
                };
                using (g.As(p0)) g.ActivateCard(hq);
                using (g.As(p0)) g.DiscardFromPlay(hq, "항목9 테스트");
                Check(p1.Discard.Contains(ally) && ally.Zone == Zone.Discard &&
                      !hq.Attachments.Contains(ally),
                    "B2 " + code + " 본부 이탈 시 끼운 동료는 소유자 버린 더미로");
            }
        }
    }
}
