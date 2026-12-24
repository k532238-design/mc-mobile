using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection25Keep20261224(StubUi ui)
        {
            Section("전수조사 구간25 확정+판단+근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1·E3 순찰 중 저지 이벤트로 메인 음모 위협 제거 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.TestFreePlay = true; g.Form = Form.Hero; g.Threat = 5;
                Card patrol = g.NewCard("27160"); g.PutMinion(patrol);
                Card ev = g.TestAddToHand("27004"); g.PlayCard(ev);
                Check(g.Threat == 5, "E1 환상적인 공중제비 순찰 차단");
                Card bait = g.TestAddToHand("27013"); g.PlayCard(bait);
                Check(g.Threat == 5, "E3 미끼와 교체 순찰 차단");
            }
            // E2 순찰 중 거미줄을 타고
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "miles-morales", 25);
                g.TestFreePlay = true; g.Form = Form.Hero; g.Threat = 5;
                Card patrol = g.NewCard("27160"); g.PutMinion(patrol);
                Card ev = g.TestAddToHand("27033"); g.PlayCard(ev);
                Check(g.Threat == 5, "E2 거미줄을 타고 순찰 차단");
            }
            // E4 경호 중 은혜 갚기 빌런 피해 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card guard = g.NewCard("01101"); g.PutMinion(guard);
                g.EncounterDeck.Insert(0, g.NewCard("01122"));
                int dmg = g.Villain.Damage;
                Card ev = g.TestAddToHand("27015"); g.PlayCard(ev);
                Check(g.Villain.Damage == dmg, "E4 은혜 갚기 경호 차단");
            }
            // E5 에이전트 13 — 준비된 서포트는 후보 아님, 소진 서포트 준비
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "miles-morales", 25);
                g.Form = Form.Hero;
                Card agent = g.NewCard("27046"); agent.Zone = Zone.Play; g.Play.Add(agent);
                Card team = g.NewCard("27045"); team.Zone = Zone.Play; g.Play.Add(team);
                int prompts = 0; ui.Chooser = p => { prompts++; return 0; };
                g.SmAfterAllyAction(agent, "attack", g.Villain);
                Check(prompts == 0, "E5 준비된 서포트만 있으면 창 없음");
                team.Exhausted = true;
                g.SmAfterAllyAction(agent, "attack", g.Villain);
                Check(!team.Exhausted, "E5 소진 서포트 준비");
                ui.Chooser = p => 0;
            }
            // E6 모니카 챙 재판 감시팀
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "miles-morales", 25);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card team = g.NewCard("01064"); team.Zone = Zone.Deck; g.Deck.Insert(0, team);
                Card monica = g.TestAddToHand("27040"); g.PlayCard(monica);
                Check(g.Play.Contains(team) && team.Counters >= 4, "E6 모니카 챙 01064 찾아 놓고 카운터");
            }
            // E7 부모의 조언 자기 장착 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.TestFreePlay = true; g.Form = Form.AlterEgo;
                Card george = g.NewCard("27007"); george.Zone = Zone.Play; g.Play.Add(george);
                g.Hand.Clear(); g.Discard.Clear();
                Card ev = g.TestAddToHand("27003"); g.PlayCard(ev);
                Check(george.Attachments.Count == 0, "E7 부모의 조언 자기 자신 장착 불가");
            }
            // E8 조지 장착 이벤트 결제 취소 시 재장착
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.Form = Form.Hero;
                Card george = g.NewCard("27007"); george.Zone = Zone.Play; g.Play.Add(george);
                Card ev = g.NewCard("27013"); ev.Zone = Zone.Play; ev.FaceDown = true; ev.Host = george;
                george.Attachments.Add(ev);
                ui.PayOverride = r => new PaymentResult { Cancelled = true };
                g.SmPlayEventFromGeorgeStacy();
                ui.PayOverride = null;
                Check(george.Attachments.Contains(ev) && !g.Hand.Contains(ev), "E8 결제 취소 시 조지에게 재장착");
            }
            // E10 그웬 — 27170 준비 금지
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.Form = Form.AlterEgo;
                Card george = g.NewCard("27007"); george.Zone = Zone.Play; george.Exhausted = true; g.Play.Add(george);
                Card block = g.NewCard("27170"); block.Zone = Zone.Play; block.Host = g.Identity;
                g.Identity.Attachments.Add(block);
                g.SmGhostSpiderAlterAbility();
                Check(george.Exhausted, "E10 공모의 망상 중 조지 준비 불가");
            }
            // E11·P1 카드 효과 공격 거미줄 결박 / 소진 하수인도 카드 효과 공격(2026-12-24 뒤집힘)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card bind = g.TestAddToHand("27006");
                g.TestAddToHand("27021"); // 정신 자원
                int hp = g.Identity.Damage;
                g.VillainAttacks("시험");
                Check(g.Identity.Damage == hp && g.Discard.Contains(bind), "E11 카드 효과 빌런 공격 결박 취소");
                Card lizard = g.NewCard("27027"); g.PutMinion(lizard); lizard.Exhausted = true;
                g.MinionAttack(lizard, false, false);
                Check(g.Identity.Damage > hp && lizard.Exhausted,
                    "P1 소진 하수인도 카드 효과 공격, 소진 유지");
            }
            // P2 웹 브레이슬릿 이벤트당 1회
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                g.Form = Form.Hero; g.Identity.Exhausted = false;
                Card b1 = g.NewCard("27009"); b1.Zone = Zone.Play; g.Play.Add(b1);
                Card b2 = g.NewCard("27009"); b2.Zone = Zone.Play; g.Play.Add(b2);
                int hand = g.Hand.Count;
                g.SmAfterEventPlayed(g.NewCard("27004"));
                Check(g.Hand.Count == hand + 1 && b1.Exhausted != b2.Exhausted, "P2 웹 브레이슬릿 이벤트당 1회");
            }
            // A1 소진 비용 사전 차단 / A2 웹슈터 본문 무효
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "miles-morales", 25);
                g.Form = Form.Hero;
                g.Play.RemoveAll(c => g.HasTrait(c, "S.H.I.E.L.D."));
                Check(g.PlayBlockReason(g.NewCard("27042")) != null, "A1 본토 개입 소진할 실드 없으면 차단");
                Card shoe = g.NewCard("27039"); shoe.Zone = Zone.Play; shoe.Counters = 3; g.Play.Add(shoe);
                g.VivianBlankedCards.Add(shoe);
                Check(!g.BuildPaymentOptions(null).Any(o => o.Card == shoe),
                    "A2 본문 무효 웹슈터 자원 없음");
            }
            // A4 환경 공개될 때 취소 — 다른 환경이 버려지지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 25);
                Card old = g.NewCard("24060"); old.Zone = Zone.Play; g.Play.Add(old);
                Card env = g.NewCard("24061");
                g.PutEnvironment(env, true);
                Check(g.Play.Contains(old) && g.Play.Contains(env), "A4 공개될 때 취소된 환경은 다른 환경을 버리지 않음");
            }
        }
    }
}
