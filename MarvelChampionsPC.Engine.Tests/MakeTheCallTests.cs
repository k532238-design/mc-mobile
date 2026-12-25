using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-17 — 메이크 더 콜(01071) 동작 안 한다는 보고 확인.
    /// 원인: 버린 더미 동료 선택이 PickCharacter(TargetCharacter, 보드 탭 방식)라
    /// 모바일에서는 보드에 없는 동료를 탭할 수 없어 안내만 뜨고 멈췄다.
    /// 선택 창(카드 목록·인쇄 비용 표시)으로 고르게 고치고, 결제 취소·자원 부족
    /// 시 이벤트 카드가 손으로 돌아오는지, 진입 능력이 발동하는지 고정한다.
    /// </summary>
    public static partial class Program
    {
        private static void MakeTheCall(StubUi ui)
        {
            Section("메이크 더 콜 — 버린 더미 동료 선택·결제·진입 능력 (2026-12-17)");
            ui.MultiChooser = null;
            ui.PayOverride = null;

            // ① 버린 더미 닉 퓨리(비용 4) — 선택 창에서 골라 비용 지불 후 진입, 진입 능력(3장 뽑기) 발동.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear();
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                g.Discard.Clear();
                Card nick = g.NewCard("01084");   // 닉 퓨리 동료 비용 4
                nick.Zone = Zone.Discard; g.Discard.Add(nick);
                Card mtc = g.NewCard("01071");
                mtc.Zone = Zone.Hand; g.Hand.Add(mtc);
                foreach (string code in new[] { "01088", "01089" })   // 에너지 2 + 천재 2
                {
                    Card r = g.NewCard(code); r.Zone = Zone.Hand; g.Hand.Add(r);
                }
                ui.Chooser = p =>
                {
                    if (p.Title != null && p.Title.Contains("메이크 더 콜"))
                        for (int i = 0; i < p.Options.Count; i++)
                            if (p.Options[i].Enabled && p.Options[i].Label.Contains("닉 퓨리")) return i;
                    if (p.PreviewCode == "01084") return 1;   // 카드 3장 뽑기
                    return 0;
                };
                ui.Prompts.Clear(); ui.Pays.Clear();
                int handBefore = g.Hand.Count;
                g.PlayCard(mtc);
                ChoicePrompt pick = ui.Prompts.FirstOrDefault(p => p.Title != null && p.Title.Contains("메이크 더 콜"));
                Check(pick != null && pick.Mode != ChoiceMode.TargetCharacter,
                    "버린 더미 동료는 보드 탭이 아닌 선택 창으로 고른다",
                    pick == null ? "프롬프트 없음" : pick.Mode.ToString());
                Check(pick != null && pick.Options.Any(o => o.Label.Contains("닉 퓨리") && o.Label.Contains("비용 4")),
                    "선택지에 동료 이름과 인쇄 비용이 보인다",
                    pick == null ? "" : string.Join(",", pick.Options.Select(o => o.Label)));
                Check(g.Play.Contains(nick) && !g.Discard.Contains(nick),
                    "닉 퓨리가 버린 더미에서 플레이 영역으로 들어온다");
                Check(ui.Pays.Any(r => r.Cost == 4), "인쇄 비용 4를 지불한다");
                Check(g.Hand.Count == handBefore - 3 + 3,
                    "진입 능력(카드 3장 뽑기)이 발동한다", g.Hand.Count + " vs " + handBefore);
            }

            // ② 동료 비용 결제 취소 — 메이크 더 콜이 손으로 돌아오고 동료는 버린 더미에 남는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear();
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                g.Discard.Clear();
                Card mock = g.NewCard("01083");   // 모킹버드 동료 비용 3
                mock.Zone = Zone.Discard; g.Discard.Add(mock);
                Card mtc = g.NewCard("01071");
                mtc.Zone = Zone.Hand; g.Hand.Add(mtc);
                foreach (string code in new[] { "01088", "01089" })
                {
                    Card r = g.NewCard(code); r.Zone = Zone.Hand; g.Hand.Add(r);
                }
                ui.Chooser = p => 0;
                ui.PayOverride = r => new PaymentResult { Cancelled = true };
                g.PlayCard(mtc);
                ui.PayOverride = null;
                Check(g.Hand.Contains(mtc), "결제 취소 시 메이크 더 콜이 손으로 돌아온다");
                Check(g.Discard.Contains(mock) && !g.Play.Contains(mock),
                    "결제 취소 시 동료는 버린 더미에 남는다");
            }

            // ③ 자원 부족 — 카드를 잃지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear();
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                g.Discard.Clear();
                Card nick = g.NewCard("01084");
                nick.Zone = Zone.Discard; g.Discard.Add(nick);
                Card mtc = g.NewCard("01071");
                mtc.Zone = Zone.Hand; g.Hand.Add(mtc);
                ui.Chooser = p => 0;
                g.PlayCard(mtc);
                Check(g.Hand.Contains(mtc) && g.Discard.Contains(nick),
                    "자원 부족 시 메이크 더 콜을 잃지 않는다");
            }

            // ④ 모킹버드 진입 반응 — 출처는 메이크 더 콜이 아니라 모킹버드다.
            //    (2026-12-18: 바깥 이벤트 효과 범위가 동료 반응 창을 덮던 문제)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear();
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                g.Discard.Clear();
                Card mock = g.NewCard("01083");   // 모킹버드 동료 비용 3, 진입 반응: 적 기절
                mock.Zone = Zone.Discard; g.Discard.Add(mock);
                Card mtc = g.NewCard("01071");
                mtc.Zone = Zone.Hand; g.Hand.Add(mtc);
                foreach (string code in new[] { "01088", "01089" })
                {
                    Card r = g.NewCard(code); r.Zone = Zone.Hand; g.Hand.Add(r);
                }
                ui.Chooser = p => 0;   // 동료 선택 → 반응 사용 → 대상(빌런)
                ui.Prompts.Clear(); ui.Pays.Clear();
                g.PlayCard(mtc);
                ChoicePrompt react = ui.Prompts.FirstOrDefault(p => p.PreviewCode == "01083");
                Check(react != null && react.EffectSource == "모킹버드" && react.EffectSourceCode == "01083",
                    "모킹버드 진입 반응 창의 출처는 모킹버드다",
                    react == null ? "프롬프트 없음" : react.Title + "/" + react.EffectSource + "/" + react.EffectSourceCode);
                Check(g.Play.Contains(mock) && g.Villain != null && g.Villain.Stunned,
                    "모킹버드 반응으로 빌런이 기절한다");
            }

            // ⑤ 퀸젯으로 팔콘을 뽑으면 위협 제거 창의 출처는 퀸젯이 아니라 팔콘이다.
            //    (2026-12-18 보고) 정리2 묶음1 A5 — 배반 장수만큼 합산해 한 번에
            //    제거하므로 음모 선택은 1회, 문구는 "위협 2"다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Play.Clear(); g.Minions.Clear();
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card falcon = g.NewCard("03011");   // 팔콘 [[어벤져]] 비용 4
                falcon.Zone = Zone.Hand; g.Hand.Add(falcon);
                Card quin = g.NewCard("03019");
                quin.Zone = Zone.Play; quin.MaxHp = quin.Def.Hp; quin.Counters = 4;
                g.Play.Add(quin);
                // 조우 덱 맨 위 3장 중 배반 2장.
                g.EncounterDeck.Insert(0, g.NewCard("01102"));   // 하수인
                g.EncounterDeck.Insert(0, g.NewCard("01106"));   // 배반
                g.EncounterDeck.Insert(0, g.NewCard("01106"));   // 배반
                g.Threat = 5;
                ui.Chooser = p => 0;
                ui.Prompts.Clear();
                g.ActivateCard(quin);
                var picks = ui.Prompts.Where(p => p.Title == "음모 선택").ToList();
                Check(picks.Count == 1 && picks.All(p => p.EffectSource == "팔콘" && p.EffectSourceCode == "03011"),
                    "팔콘 위협 제거 창의 출처는 퀸젯이 아니라 팔콘이다",
                    string.Join(" | ", picks.Select(p => p.EffectSource + "/" + p.EffectSourceCode)));
                Check(picks.Count == 1 && picks[0].Message.Contains("위협 2를 제거할 음모"),
                    "배반 2장 합산 제거라 음모 선택 1회에 위협 2로 보인다",
                    string.Join(" | ", picks.Select(p => p.Message)));
                Check(g.Play.Contains(falcon) && g.Threat == 3,
                    "팔콘으로 위협 2가 제거된다", "threat=" + g.Threat);
            }
        }
    }
}
