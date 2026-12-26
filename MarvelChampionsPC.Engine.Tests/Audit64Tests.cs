using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간64(61001a~62031) 검수·수정 (2026-12-26).
    /// 보고서 전제를 믿지 않고 textEn·RRG v1.8·현재 코드에 대조한 결과만 고정한다.
    /// </summary>
    public static partial class Program
    {
        private static Card PutPlay64(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = p;
            c.MaxHp = c.Def.Hp;
            p.Play.Add(c);
            return c;
        }

        private static Card Attach64(Game g, Card host, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            c.Host = host;
            host.Attachments.Add(c);
            return c;
        }

        private static Card Minion64(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void Hand64(Game g, params string[] codes)
        {
            g.Hand.Clear();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Hand;
                c.Owner = g.Active;
                g.Hand.Add(c);
            }
        }

        private static Game Setup64(StubUi ui, string hero = "jessica-jones")
        {
            ui.Chooser = p => 0;
            ui.MultiChooser = null;
            ui.PayOverride = null;
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero, 64);
            ui.Chooser = p => 0;
            g.Form = Form.Hero;
            g.RecalcIdentity();
            g.Hand.Clear();
            g.Minions.Clear();
            return g;
        }

        private static void Audit64(StubUi ui)
        {
            Section("전수조사 구간64 E1~E7·P1~P3·A1·A2·A3·A4·A6·A7·A8·A10·T1~T7 (2026-12-26)");

            // E1 — 우리 도시를 지켜라(61029): 고정 3 + 방해 1[per_hero].
            {
                Game g = Setup64(ui);
                Check(CardDatabase.Get("61029").HinderPerHero == 1,
                    "E1 61029 방해 1[per_hero] 파싱",
                    CardDatabase.Get("61029").HinderPerHero.ToString());
                Card pss = g.NewCard("61029");
                pss.Zone = Zone.Hand;
                pss.Owner = g.Active;
                g.Hand.Add(pss);
                g.W71PlayPlayerSideScheme(pss);
                Check(pss.Threat == 4, "E1 1인 시작 위협 3+방해1=4", pss.Threat.ToString());
            }

            // E2/T1 — 강화된 턱(62031): [mental][mental]로 버린다.
            {
                Game g = Setup64(ui, "luke-cage");
                Check(CardDatabase.Get("62031").TextEn.Contains("[mental] [mental]") &&
                      CardDatabase.Get("62031").Text.Contains("[mental] [mental]"),
                    "E2/T1 62031 본문 비용 [mental][mental]");
                Card jaws = Attach64(g, g.Villain, "62031");
                Hand64(g, "62027"); // 육체 2개만
                g.ActivateCard(jaws);
                Check(g.Villain.Attachments.Contains(jaws),
                    "E2 육체 자원으로는 강화된 턱을 버릴 수 없음");
                Hand64(g, "62026"); // 정신 2개
                g.ActivateCard(jaws);
                Check(!g.Villain.Attachments.Contains(jaws),
                    "E2 정신 자원 2개로 강화된 턱 버림");
            }

            // E3 — 은혜 요청(61008)으로 꺼낸 스쿼럴 걸(61017)은 손에서 플레이한 것.
            {
                Game g = Setup64(ui);
                g.Form = Form.AlterEgo;
                g.RecalcIdentity();
                Card alias = g.W114Alias(g.Active);
                alias.Counters = 2;
                Card favors = PutPlay64(g, g.Active, "61008");
                g.Deck.Clear();
                Card squirrel = g.NewCard("61017");
                squirrel.Zone = Zone.Deck;
                squirrel.Owner = g.Active;
                g.Deck.Add(squirrel);
                Hand64(g, "01088", "01089", "01090");
                g.ActivateCard(favors);
                Check(g.Play.Contains(squirrel) && squirrel.Counters == 3,
                    "E3 은혜 요청→스쿼럴 걸 다람쥐 카운터 3(손패 3장)",
                    squirrel.Counters.ToString());
            }

            // A4 — 그냥 놓인(put into play) 스쿼럴 걸은 손 플레이 반응이 없다.
            {
                Game g = Setup64(ui);
                Hand64(g, "01088", "01089", "01090");
                Card squirrel = g.NewCard("61017");
                squirrel.Owner = g.Active;
                g.W114PutAllyIntoPlay(squirrel, "헬캣", false);
                Check(g.Play.Contains(squirrel) && squirrel.Counters == 0,
                    "A4 put into play는 손에서 플레이한 것이 아님");
            }

            // E4 — 스파이더우먼(61016): 저지 뒤 반응 창에서 버리기, 클릭 행동 아님.
            {
                Game g = Setup64(ui);
                Card spider = PutPlay64(g, g.Active, "61016");
                spider.Counters = 2;
                Check(!g.CanActivate(spider), "E4 스파이더우먼 클릭 행동 아님");
                ui.Chooser = p => 0; // 버리기 수락
                g.W114AfterCharacterThwarts(g.Identity);
                Check(!g.Play.Contains(spider) && g.Villain.Damage == 3,
                    "E4 저지 뒤 카운터 3개로 버려 피해 3",
                    g.Villain.Damage.ToString());
                // 카운터 최대 8개여도 버리기 선택지는 남는다.
                Game g2 = Setup64(ui);
                Card spider2 = PutPlay64(g2, g2.Active, "61016");
                spider2.Counters = 8;
                ui.Chooser = p => 0;
                g2.W114AfterCharacterThwarts(g2.Identity);
                Check(!g2.Play.Contains(spider2) && g2.Villain.Damage == 8,
                    "E4 카운터 8개 최대여도 반응으로 버려 피해 8",
                    g2.Villain.Damage.ToString());
            }

            // E5/E6/A3 — 퍼플 맨(61031) 표시값과 현재 수치 기준.
            {
                Game g = Setup64(ui, "luke-cage"); // 루크 공격2·저지2, 라이노 공격2·암약1
                Card purple = Minion64(g, "61031");
                Check(g.MinionAtk(purple) == 2, "E5 퍼플 맨 표시 공격력 2",
                    g.MinionAtk(purple).ToString());
                Attach64(g, g.Villain, "62031"); // 빌런 공격 +1 → 현재 3
                Check(g.MinionAtk(purple) == 3,
                    "E6 장착물로 오른 빌런 현재 공격 3 반영",
                    g.MinionAtk(purple).ToString());
                Attach64(g, g.Villain, "60165");
                Attach64(g, g.Villain, "60165"); // 빌런 암약 1+2=3
                Check(g.EnemySchemeValue(purple) == 3,
                    "E6 장착물로 오른 빌런 현재 암약 3 반영",
                    g.EnemySchemeValue(purple).ToString());
                Card purple2 = Minion64(g, "61031");
                Check(g.MinionAtk(purple) == 3 && g.MinionAtk(purple2) == 3,
                    "A3 퍼플 맨 2장이어도 서로를 기준으로 삼지 않음");
            }

            // E7 — 완화된 위협(61040)은 환경 카드에도 장착할 수 있다.
            {
                Game g = Setup64(ui);
                Card env = PutPlay64(g, g.Active, "39041"); // 증폭 1 환경
                Card ally = PutPlay64(g, g.Active, "61017");
                var targets = g.W114MitigatedTargets();
                Check(targets.Contains(env), "E7 장착 후보에 환경 카드 포함");
                Check(targets.Contains(ally), "E7 장착 후보에 동료 포함");
                Attach64(g, env, "61040");
                Check(g.AmplifyIconsInPlay() == 0,
                    "E7 환경에 붙으면 증폭 아이콘 상실",
                    g.AmplifyIconsInPlay().ToString());
            }

            // P1 — 잠복(61014) 증거는 그 저지로 격파된 경우만.
            {
                Game g = Setup64(ui);
                ui.Chooser = p => -1; // 앨리어스 반응 거절
                Card scheme = g.NewCard("61032");
                scheme.Zone = Zone.Play;
                scheme.Threat = 1;
                g.SideSchemes.Add(scheme);
                Attach64(g, scheme, "61014");
                g.RemoveThreat(scheme, 1, "테스트 직접 제거", ThreatRemovalSource.Direct);
                Check(g.W114Evidence(g.Active) == 0,
                    "P1 직접 위협 제거로 격파하면 잠복 증거 없음",
                    g.W114Evidence(g.Active).ToString());

                Game g2 = Setup64(ui);
                ui.Chooser = p => -1;
                Card scheme2 = g2.NewCard("61032");
                scheme2.Zone = Zone.Play;
                scheme2.Threat = 1;
                g2.SideSchemes.Add(scheme2);
                Attach64(g2, scheme2, "61014");
                g2.RemoveThreat(scheme2, 1, "기본 저지", ThreatRemovalSource.HeroThwart);
                Check(g2.W114Evidence(g2.Active) == 2,
                    "P1 저지로 격파하면 잠복 증거 2",
                    g2.W114Evidence(g2.Active).ToString());
            }

            // P2/A9 — 함정 수사(61024): 형태를 못 바꾸면 버리기·피해 없음.
            {
                Game g = Setup64(ui);
                g.Form = Form.AlterEgo;
                g.RecalcIdentity();
                Card trap = PutPlay64(g, g.Active, "61024");
                PutPlay64(g, g.Active, "61030"); // 워라밸: 형태 변경 추가 비용 손패 1장
                g.Hand.Clear(); // 버릴 손패 없음 → 형태 변경 불가
                ui.Chooser = p => 0;
                g.W114AfterVillainSchemes(3);
                Check(g.Play.Contains(trap) && g.Villain.Damage == 0 &&
                      g.Form == Form.AlterEgo,
                    "P2 형태 변경 실패 시 함정 수사 유지·피해 없음");

                Game g2 = Setup64(ui);
                g2.Form = Form.AlterEgo;
                g2.RecalcIdentity();
                Card trap2 = PutPlay64(g2, g2.Active, "61024");
                ui.Chooser = p => 0;
                g2.W114AfterVillainSchemes(3);
                Check(!g2.Play.Contains(trap2) && g2.Villain.Damage == 3 &&
                      g2.Form == Form.Hero,
                    "P2 정상 경로: 히어로 전환+버리기+피해 3");
            }

            // P3 — 코튼마우스(62029): 대상 동료가 격파되면 남은 공격은 향하지 않는다.
            {
                Game g = Setup64(ui, "luke-cage");
                Card cotton = Minion64(g, "62029");
                Card ally = PutPlay64(g, g.Active, "61017"); // HP2
                ally.Damage = 1; // 남은 체력 1, 코튼마우스 공격 1
                g.LastDefender = ally;
                ui.Chooser = p => 0;
                g.W115AfterMinionAttack(cotton);
                Check(!g.Play.Contains(ally), "P3 첫 추가 공격으로 동료 격파");
                Check(g.Identity.Damage == 0,
                    "P3 남은 추가 공격이 아이덴티티로 향하지 않음",
                    g.Identity.Damage.ToString());
            }

            // A1 — 마지못한 비행(61013): 1점은 별도 피해, 공격 피해는 0.
            {
                Game g = Setup64(ui);
                PutPlay64(g, g.Active, "61013");
                ui.Chooser = p => 0;
                int left = g.W114OfferReluctantFlier(4, g.Villain, g.Active);
                Check(left == 0 && g.Identity.Damage == 1,
                    "A1 공격 피해 전부 방지+별도 피해 1",
                    left + "/" + g.Identity.Damage);
            }

            // A2 — (저지) 라벨 능력·동료 저지도 캐릭터 저지다(RRG Thwart).
            {
                Game g = Setup64(ui);
                Card spider = PutPlay64(g, g.Active, "61016");
                g.Threat = 5;
                ui.Chooser = p => -1; // 버리기 거절
                g.RemoveThreat(g.MainScheme, 1, "염탐하기", ThreatRemovalSource.HeroThwart);
                Check(spider.Counters == 1, "A2 (저지) 능력으로 스파이더우먼 카운터 1",
                    spider.Counters.ToString());
                Card ally = PutPlay64(g, g.Active, "61003");
                g.RemoveThreat(g.MainScheme, 1, ally.Name,
                    ThreatRemovalSource.AllyThwart, ally);
                Check(spider.Counters == 2, "A2 동료 저지로도 카운터 누적",
                    spider.Counters.ToString());
            }

            // A6 — "이제 열받았어!"(61012): 카드 효과 활성화도 활성화다(RRG Activation).
            {
                Game g = Setup64(ui);
                g.Form = Form.AlterEgo;
                g.RecalcIdentity();
                Card ticked = PutPlay64(g, g.Active, "61012");
                g.W114AfterVillainActivates(g.Active);
                Check(!g.Play.Contains(ticked) && g.Form == Form.Hero &&
                      g.Villain.Damage == 5,
                    "A6 활성화 뒤 히어로 전환+피해 5+버리기");
            }

            // A7 — 매를 벌다(62009): 교전은 선택이 아니다.
            {
                Game g = Setup64(ui, "luke-cage");
                Card minion = Minion64(g, "01119");
                minion.EngagedWith = null;
                Card card = g.NewCard("62009");
                card.Owner = g.Active;
                ui.Chooser = p => -1; // 전부 거절해도 교전해야 한다
                Check(g.W115Attach(card) && minion.EngagedWith == g.Active,
                    "A7 매를 벌다 장착 뒤 강제 교전");
            }

            // A8 — 완화된 위협(61040) 라운드 끝 결제는 대납 불가.
            {
                ui.Chooser = p => 0;
                ui.MultiChooser = null;
                ui.PayOverride = null;
                var setup = new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "jessica-jones")
                {
                    PlayerCount = 2,
                    HeroKey2 = "luke-cage"
                };
                Game g = new Game(ui, 64);
                g.NewGame(setup);
                ui.Chooser = p => 0;
                g.Minions.Clear();
                Attach64(g, g.MainScheme, "61040");
                g.Players[0].Hand.Clear();
                g.Players[1].Hand.Clear();
                Card res = g.NewCard("62026");
                res.Zone = Zone.Hand;
                res.Owner = g.Players[1];
                g.Players[1].Hand.Add(res);
                int paysBefore = ui.Pays.Count;
                g.W114EndOfRound();
                bool anyHelp = ui.Pays.Skip(paysBefore)
                    .Any(r => r.Options.Any(o => o.Source == "help"));
                Check(!anyHelp, "A8 완화된 위협 결제에 대납 옵션 없음");
                Check(!g.MainScheme.Attachments.Any(a => a.Def.Code == "61040"),
                    "A8 자기 자원 못 낸 플레이어가 있으면 버림");
            }

            // A10 — 다이나믹 듀오(62022): 지명 동료가 없어도 팀업 카드는 찾는다.
            {
                Game g = Setup64(ui, "luke-cage");
                g.Deck.Clear();
                g.Discard.Clear();
                Card teamUp = g.NewCard("62024");
                teamUp.Zone = Zone.Deck;
                teamUp.Owner = g.Active;
                g.Deck.Add(teamUp);
                Card duo = g.NewCard("62022");
                g.W115ResolveEvent(duo);
                Check(g.Hand.Contains(teamUp),
                    "A10 지명 동료가 없어도 팀업 카드 1장은 손에 넣음");
            }

            // T2/T3/T4/T7 — 번역·데이터 문구.
            {
                Check(CardDatabase.Get("62029").Text.Contains("<b>부스트</b>"),
                    "T2 62029 한글 본문 ★부스트 문장");
                Check(CardDatabase.Get("62030").Text.Contains("<b>부스트</b>"),
                    "T3 62030 한글 본문 ★부스트 라벨");
                Check(CardDatabase.Get("62029").TextEn.Contains("nemesis minion"),
                    "T4 62029 영문 네메시스 하수인 줄");
                Check(CardDatabase.Get("61026").Text.StartsWith("연합."),
                    "T7 61026 키워드 연합으로 통일");
                Check(CardDatabase.Get("61027").TextEn.Contains("<b>Hero Action</b> <i>(thwart)</i>:") &&
                      CardDatabase.Get("62024").TextEn.Contains("<b>Hero Action</b> <i>(thwart)</i>:"),
                    "T5 61027·62024 (thwart) 라벨 표기");
            }
        }
    }
}
