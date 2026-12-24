using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection25Verify20261224(StubUi ui)
        {
            Section("전수조사 구간25 재검수 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E8 — 조지 장착 이벤트가 성공해 손으로 돌아오면 재장착하지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card george = g.NewCard("27007"); george.Zone = Zone.Play; g.Play.Add(george);
                // 강타(18012): 이번 라운드 첫 카드면 해결 뒤 자기 자신을 손으로 되돌린다.
                Card ev = g.NewCard("18012"); ev.Zone = Zone.Play; ev.FaceDown = true; ev.Host = george;
                george.Attachments.Add(ev);
                g.CardsPlayedThisRound = 0;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : 0;
                };
                g.SmPlayEventFromGeorgeStacy();
                Check(g.Hand.Contains(ev) && !george.Attachments.Contains(ev),
                    "E8 재검수 조지 — 성공해 손으로 돌아온 이벤트는 재장착하지 않는다");
                ui.Chooser = p => 0;
            }

            // E9 — 준비 금지로 막히면 어지러운 반사신경 제한을 소모하지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.Form = Form.Hero; g.Identity.Exhausted = true;
                Card block = g.NewCard("21158"); // 얼어붙음 — 아이덴티티 준비 금지 block.Zone = Zone.Play; block.Host = g.Identity;
                g.Identity.Attachments.Add(block);
                g.SmAfterEventPlayed(g.NewCard("27006"));
                Check(g.Identity.Exhausted && !g.Active.GhostSpiderReadyUsedThisPhase,
                    "E9 재검수 어지러운 반사신경 — 준비 금지면 제한 미소모");
                g.Identity.Attachments.Remove(block);
                g.SmAfterEventPlayed(g.NewCard("27006"));
                Check(!g.Identity.Exhausted && g.Active.GhostSpiderReadyUsedThisPhase,
                    "E9 재검수 어지러운 반사신경 — 금지 해제 뒤 준비+제한 소모");
            }

            // E11 — 카드 효과 빌런 암약도 거미줄 결박으로 취소된다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.Form = Form.Hero; g.Hand.Clear(); g.Threat = 3;
                Card bind = g.TestAddToHand("27006");
                g.TestAddToHand("27021"); // 정신 자원
                g.VillainScheming("시험");
                Check(g.Threat == 3 && g.Discard.Contains(bind),
                    "E11 재검수 카드 효과 암약 거미줄 결박 취소");
            }

            // 같은 패턴 — 완전 동결(46007)은 카드 효과 공격·암약·하수인 공격도 취소한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.Form = Form.Hero; g.Hand.Clear(); g.Threat = 3;
                Card solid = g.NewCard("46007"); solid.Zone = Zone.Play; solid.Host = g.Villain;
                g.Villain.Attachments.Add(solid);
                g.VillainScheming("시험");
                Check(g.Threat == 3 && !g.Villain.Attachments.Contains(solid),
                    "같은 패턴 완전 동결 — 카드 효과 암약 취소");

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g2.Form = Form.Hero; g2.Hand.Clear();
                Card solid2 = g2.NewCard("46007"); solid2.Zone = Zone.Play; solid2.Host = g2.Villain;
                g2.Villain.Attachments.Add(solid2);
                int dmg = g2.Identity.Damage;
                g2.VillainAttacks("시험");
                Check(g2.Identity.Damage == dmg && !g2.Villain.Attachments.Contains(solid2),
                    "같은 패턴 완전 동결 — 카드 효과 빌런 공격 취소");

                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g3.Form = Form.Hero; g3.Hand.Clear();
                Card minion = g3.NewCard("27027"); g3.PutMinion(minion);
                Card solid3 = g3.NewCard("46007"); solid3.Zone = Zone.Play; solid3.Host = minion;
                minion.Attachments.Add(solid3);
                int dmg3 = g3.Identity.Damage;
                g3.MinionAttack(minion, false, false);
                Check(g3.Identity.Damage == dmg3 && !minion.Attachments.Contains(solid3),
                    "같은 패턴 완전 동결 — 카드 효과 하수인 공격 취소");
            }

            // P4 — 멀티버스행 티켓: 고스트 스파이더 카드만, 장착분 포함.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.Form = Form.Hero; g.Identity.Exhausted = true;
                Card ticket = g.NewCard("27008"); ticket.Zone = Zone.Play; g.Play.Add(ticket);
                Card bracelet = g.NewCard("27009"); bracelet.Zone = Zone.Play; bracelet.Exhausted = true;
                bracelet.Host = g.Identity; g.Identity.Attachments.Add(bracelet);
                Card milesCard = g.NewCard("27037"); milesCard.Zone = Zone.Play; milesCard.Exhausted = true;
                g.Play.Add(milesCard);
                g.ActivateCard(ticket);
                Check(!bracelet.Exhausted && !g.Identity.Exhausted && milesCard.Exhausted,
                    "P4 재검수 멀티버스행 티켓 — 장착된 고스트 카드 준비, 마일즈 카드 제외");
            }

            // A1 — 스파이더버스 너머로 반복 불가면 자원 3개를 받지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card ally = g.NewCard("27010"); ally.Zone = Zone.Discard; g.Discard.Add(ally);
                int prompts = 0;
                ui.Chooser = p => { if (p.Title == "스파이더버스 너머로") prompts++; return 0; };
                Card ev = g.TestAddToHand("27018");
                g.PlayCard(ev);
                Check(g.Play.Contains(ally) && prompts == 0,
                    "A1 재검수 스파이더버스 너머로 — 반복 불가면 자원 창 없음");
                ui.Chooser = p => 0;
            }

            // A1 — 본토 개입은 위협 제거 후보가 없으면 플레이 차단.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "miles-morales", 25);
                g.Form = Form.Hero; g.Threat = 0;
                Card shield = g.NewCard("27045"); shield.Zone = Zone.Play; g.Play.Add(shield);
                Check(g.PlayBlockReason(g.NewCard("27042")) != null,
                    "A1 재검수 본토 개입 — 음모 후보 없으면 차단");
                g.Threat = 5;
                Check(g.PlayBlockReason(g.NewCard("27042")) == null,
                    "A1 재검수 본토 개입 — 후보 있으면 사용 가능");
            }

            // A3 — 전 세계 물류 맨 아래 순서: 먼저 고른 카드가 맨 아래.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "miles-morales", 25);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card shield = g.NewCard("27045"); shield.Zone = Zone.Play; g.Play.Add(shield);
                var top = new List<Card>();
                foreach (string code in new[] { "27021", "27022", "27023", "27024" })
                {
                    Card c = g.NewCard(code); c.Zone = Zone.Deck; top.Add(c);
                }
                g.Deck.Clear();
                g.Deck.AddRange(top);
                Card filler = g.NewCard("27025"); filler.Zone = Zone.Deck; g.Deck.Add(filler);
                // 전부 맨 아래로. 순서 선택: c2 → c1 → c4 → (c3 남음).
                var order = new Queue<Card>(new[] { top[1], top[0], top[3] });
                ui.Chooser = p =>
                {
                    if (p.Title != null && p.Title.Contains("맨 아래 순서"))
                    {
                        Card want = order.Dequeue();
                        int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, want));
                        return i >= 0 ? i : 0;
                    }
                    if (p.Title != null && p.Title.StartsWith("전 세계 물류 — ") && p.Options.Count == 3) return 2;
                    return 0;
                };
                Card ev = g.TestAddToHand("27043");
                g.PlayCard(ev);
                Check(g.Deck.Count == 5 && g.Deck[0] == filler && g.Deck[1] == top[2] &&
                      g.Deck[2] == top[3] && g.Deck[3] == top[0] && g.Deck[4] == top[1],
                    "A3 재검수 전 세계 물류 — 먼저 고른 카드가 맨 아래");
                ui.Chooser = p => 0;
            }

            // 같은 패턴 — 마일즈 내면의 힘 사본마다 제시.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "miles-morales", 25);
                g.Form = Form.Hero;
                Card u1 = g.NewCard("27037"); u1.Zone = Zone.Play; g.Play.Add(u1);
                Card u2 = g.NewCard("27037"); u2.Zone = Zone.Play; g.Play.Add(u2);
                g.SmOfferBasicPowerResponse("attack");
                Check(g.Discard.Contains(u1) && g.Discard.Contains(u2),
                    "같은 패턴 내면의 힘 — 사본 2장 모두 제시·사용");
            }

            // 강제 버리기 — 갱크 리 히어로 형태 버리기는 취소로 건너뛸 수 없다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "miles-morales", 25);
                g.Form = Form.Hero;
                Card ganke = g.NewCard("27035"); ganke.Zone = Zone.Play; g.Play.Add(ganke);
                g.Hand.Clear();
                g.TestAddToHand("27021"); g.TestAddToHand("27022");
                ui.Chooser = p => -1;
                g.ActivateCard(ganke);
                Check(g.Hand.Count == 2,
                    "강제 버리기 갱크 리 — 취소해도 1장 버린다(뽑은 뒤)");
                ui.Chooser = p => 0;
            }
        }
    }
}
