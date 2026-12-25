using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection29Keep20261224(StubUi ui)
        {
            Section("전수조사 구간29 확정·판단·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 웹 워리어 플레이 제한 (구간28에서 수정됨 — 회귀 고정)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-ham", 29);
                g.Form = Form.Hero;
                Check(g.PlayBlockReason(g.NewCard("30020")) == null, "E1 스파이더햄은 스칼렛 스파이더 플레이 가능");
                Check(g.PlayBlockReason(g.NewCard("31022")) == null, "E1 스파이더맨 동료 플레이 가능");
            }

            // E2 캡틴 아메리캣 — 제목이 Spider-Ham인 카드만 덱에 섞는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-ham", 29);
                g.Form = Form.Hero;
                Card ev = g.NewCard("30007"); ev.Zone = Zone.Discard; g.Discard.Add(ev);
                int deck = g.Deck.Count;
                new CaptainAmericatHandler().OnEnterPlay(CardSystem.Runtime(g), g.NewCard("30002"));
                Check(g.Deck.Count == deck && g.Discard.Contains(ev), "E2 이벤트는 섞지 않음");
                Card ham = g.NewCard("31021"); ham.Zone = Zone.Discard; g.Discard.Add(ham);
                new CaptainAmericatHandler().OnEnterPlay(CardSystem.Runtime(g), g.NewCard("30002"));
                Check(g.Deck.Contains(ham), "E2 스파이더햄 동료는 덱에 섞음");
            }

            // E3 레이디 스파이더 — 저지가 막혀 0 제거면 반응 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "ironspider_sinister", "spider-ham", 29);
                g.Form = Form.Hero;
                Card scheme = g.NewCard("31030"); scheme.Threat = 4; scheme.Zone = Zone.Play;
                g.SideSchemes.Add(scheme);
                Card criminal = g.NewCard("31036"); g.PutMinion(criminal);
                Card lady = g.NewCard("30012"); lady.Zone = Zone.Play; g.Play.Add(lady);
                int main = g.Threat;
                g.AllyThwart(lady, scheme);
                Check(scheme.Threat == 4 && g.Threat == main, "E3 차단된 저지는 반응으로 위협 제거 없음",
                    scheme.Threat + "/" + g.Threat);
            }

            // E4 목적의 명확성 자원 선택지 (구간28에서 연결됨 — 회귀 고정)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spdr", 29);
                g.Form = Form.Hero;
                Card clarity = g.NewCard("31029"); clarity.Host = g.Identity; g.Identity.Attachments.Add(clarity);
                var opts = g.BuildPaymentOptions(null).Where(o => o.Source == "w5clarity").ToList();
                Check(opts.Count == 1, "E4 목적의 명확성 선택지 1개", opts.Count.ToString());
            }

            // E5 스팟 초과 피해
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "ironspider_sinister", "spdr", 29);
                g.Form = Form.Hero;
                Card spot = g.NewCard("31036"); g.PutMinion(spot);
                g.DealDamage(spot, spot.MaxHp + 5, false, "테스트");
                Check(g.EncounterDiscard.Contains(spot) && !g.EncounterDeck.Contains(spot),
                    "E5 초과 피해 격파는 조우 버림 더미");
                Card spot2 = g.NewCard("31036"); g.PutMinion(spot2);
                g.DealDamage(spot2, spot2.MaxHp, false, "테스트");
                Check(g.EncounterDeck.Contains(spot2), "E5 초과 없이 격파는 조우 덱에 섞음");
            }

            // E6 일렉트로 등장 장착 1장 + P4 아이콘 단위 체력
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "ironspider_sinister", "spdr", 29);
                g.Form = Form.Hero;
                g.Hand.Clear();
                g.Hand.Add(g.NewCard("01088")); g.Hand.Add(g.NewCard("01088"));   // [energy][energy]
                Card el = g.NewCard("31032"); g.PutMinion(el);
                Check(el.Attachments.Count == 1, "E6 등장 장착은 1장만", el.Attachments.Count.ToString());
                Check(el.MaxHp == el.Def.Hp + 2, "P4 에너지 아이콘 2개면 체력 +2", el.MaxHp.ToString());
            }

            // E7 트윕 트윕 두 번째 기절 후보에 이미 기절한 적 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spdr", 29);
                g.Form = Form.Hero;
                Card ally = g.NewCard("31021"); ally.Zone = Zone.Play; g.Play.Add(ally);
                Card m1 = g.NewCard("01006"); g.PutMinion(m1);
                // 첫 창은 빌런, 두 번째 창은 후보 목록에서 골라야 한다(빌런 재선택 불가).
                ui.Chooser = p => 0;
                new ThwipThwipHandler().ResolveEvent(CardSystem.Runtime(g), g.NewCard("31017"), null);
                int stunned = g.Enemies.Count(e => e.Stunned);
                Check(stunned == 2 && g.Villain.StunCards <= 1, "E7 서로 다른 적 2명 기절",
                    stunned + "/" + g.Villain.StunCards);
            }

            // E8 몰룬 부스트 데이터
            Check(CardDatabase.Get("30036").Boost == 3, "E8 몰룬 boost 3");

            // E9 웹 워리어 캐릭터 조건 — 서포트만으로는 안 셈
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "inheritors", "nova", 29);
                g.Form = Form.Hero;
                Card web = g.NewCard("30023"); web.Zone = Zone.Play; g.Play.Add(web);
                Check(!g.W5FWebWarriorInPlay(), "E9 웹 워리어 서포트만으로는 캐릭터 조건 불충족");
                g.Form = Form.AlterEgo;
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "inheritors", "spider-ham", 29);
                g2.Form = Form.AlterEgo;
                Check(!g2.W5FWebWarriorInPlay(), "E9 일상 형태 아이덴티티는 캐릭터 아님");
                g2.Form = Form.Hero;
                Check(g2.W5FWebWarriorInPlay(), "E9 히어로 형태는 웹 워리어 캐릭터");
            }

            // P1 사악한 함정 — 고블러 없으면 등장만, 공격 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "spiderham_nemesis", "spider-ham", 29);
                g.Form = Form.Hero;
                g.EncounterDeck.Insert(0, g.NewCard("30026"));
                int dmg = g.Identity.Damage;
                new NefariousTrapHandler().OnSideSchemeDefeated(CardSystem.Runtime(g), g.NewCard("30025"));
                Check(g.Minions.Any(m => m.Def.Code == "30026") && g.Identity.Damage == dmg,
                    "P1 등장한 고블러는 공격하지 않음");
            }

            // P2 카툰 카운터는 히어로 형태에서만 자원
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-ham", 29);
                g.Identity.Counters = 2;
                g.Form = Form.AlterEgo;
                Check(!g.BuildPaymentOptions(null).Any(o => o.Source == "toon"), "P2 일상 형태 카툰 자원 없음");
                g.Form = Form.Hero;
                Check(g.BuildPaymentOptions(null).Count(o => o.Source == "toon") == 2, "P2 히어로 형태 카툰 자원 2개");
            }

            // P3 카툰 반응은 선택
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-ham", 29);
                g.Form = Form.Hero; g.Identity.Counters = 0;
                ui.Chooser = p => -1;
                g.W5FAfterIdentityDamage(1);
                Check(g.Identity.Counters == 0, "P3 스파이더 넌센스 거절 가능");
                ui.Chooser = p => 0;
                g.W5FAfterIdentityDamage(1);
                Check(g.Identity.Counters == 1, "P3 스파이더 넌센스 수락 시 카운터 +1");
                g.Form = Form.AlterEgo;
                ui.Chooser = p => -1;
                g.W5FAfterBasicRecover();
                Check(g.Identity.Counters == 1, "P3 카툰 파워 거절 가능");
                ui.Chooser = p => 0;
            }

            // A3 스파이더맨 — 장착 업그레이드 준비 후보
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spdr", 29);
                g.Form = Form.Hero;
                Card up = g.NewCard("31010"); up.Host = g.Identity; up.Exhausted = true;
                g.Identity.Attachments.Add(up);
                g.AllyEnteringFromHand = true;
                new SpiderManAllyEnterHandler().OnEnterPlay(CardSystem.Runtime(g), g.NewCard("31022"));
                Check(!up.Exhausted, "A3 장착 업그레이드도 준비 후보");
            }

            // A5 정적 효과 본문 무효
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "ironspider_sinister", "spdr", 29);
                Card crime = g.NewCard("31037"); crime.Zone = Zone.Play; g.Play.Add(crime);
                Card criminal = g.NewCard("31036");
                Check(g.W5FCriminalSurge(criminal), "A5 범죄 급증 쇄도 부여");
                g.VivianBlankedCards.Add(crime);
                Check(!g.W5FCriminalSurge(criminal), "A5 본문 무효면 쇄도 부여 없음");
                g.VivianBlankedCards.Clear();
                Card scheme = g.NewCard("31030");
                Card crim2 = g.NewCard("31036"); g.PutMinion(crim2);
                Check(g.W5FBlocksThreatRemoval(scheme), "A5 대규모 절도 위협 제거 차단");
                g.VivianBlankedCards.Add(scheme);
                Check(!g.W5FBlocksThreatRemoval(scheme), "A5 본문 무효면 차단 없음");
            }

            // 덱 버리기 멈춤 — 샌드맨 7장
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "ironspider_sinister", "spdr", 29);
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("31031"));
                g.EncounterDeck.Add(g.NewCard("31033"));
                int logs = g.Log.Count(l => l.Contains("샌드맨: 조우 덱 맨 위"));
                g.W5FSandmanDiscard();
                Check(g.Log.Count(l => l.Contains("샌드맨: 조우 덱 맨 위")) == logs + 2,
                    "덱 버리기는 비면 멈춤(재섞어 계속 안 버림)");
            }

            ui.Chooser = p => 0;
        }
    }
}
