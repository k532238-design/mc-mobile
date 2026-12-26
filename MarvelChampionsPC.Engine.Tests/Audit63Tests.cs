using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간63(60143~60210b) 검수·수정 (2026-12-26).
    /// 보고서 전제를 믿지 않고 textEn·RRG v1.8·현재 코드에 대조한 결과만 고정한다.
    /// </summary>
    public static partial class Program
    {
        private static Card PutPlay63(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = p;
            c.MaxHp = c.Def.Hp;
            p.Play.Add(c);
            return c;
        }

        private static Card Attach63(Game g, Card host, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            c.Host = host;
            host.Attachments.Add(c);
            return c;
        }

        private static Card Minion63(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void Hand63(Game g, params string[] codes)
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

        private static Game Setup63(StubUi ui, string scenario = "kingpin",
            string module = "tracksuit_mafia", Difficulty diff = Difficulty.Normal)
        {
            ui.Chooser = p => 0;
            ui.MultiChooser = null;
            ui.PayOverride = null;
            Game g = NewSetup(ui, scenario, diff, module, "spider-man", 63);
            ui.Chooser = p => 0;
            g.Form = Form.Hero;
            g.RecalcIdentity();
            g.Hand.Clear();
            g.Minions.Clear();
            return g;
        }

        private static void Audit63(StubUi ui)
        {
            Section("전수조사 구간63 E1~E14·P1·P2·P4~P6·A2·A5·A6·A8 (2026-12-26)");

            // E1 — 업소빙 맨(60144): 공격할 때 덱 맨 위를 끼우고 자원 종류마다 공격력 +1.
            {
                Game g = Setup63(ui);
                Card man = Minion63(g, "60144");
                g.Deck.Clear();
                foreach (string code in new[] { "01055", "01090", "01089" }) // wild·physical·mental(맨 위)
                {
                    Card c = g.NewCard(code);
                    c.Zone = Zone.Deck;
                    c.Owner = g.Active;
                    g.Deck.Add(c);
                }
                int bonus1 = g.W113BeforeEnemyAttack(man);
                Check(bonus1 == 1 && man.Attachments.Count == 1,
                    "E1 정신 자원 끼우면 공격력 +1", bonus1.ToString());
                int bonus2 = g.W113BeforeEnemyAttack(man);
                Check(bonus2 == 2, "E1 육체까지 끼우면 서로 다른 종류 2가지 +2", bonus2.ToString());
                int bonus3 = g.W113BeforeEnemyAttack(man);
                Check(bonus3 == 3, "E1 만능도 별도 종류라 +3", bonus3.ToString());
            }

            // E2 — 투옥됨(60150): 만능이 아니라 종류 무관 자원 3개로 버린다.
            {
                Game g = Setup63(ui);
                Card imprisoned = PutPlay63(g, g.Active, "60150");
                Hand63(g, "01087", "01086", "01092"); // 에너지·정신·육체 각 1개(만능 없음)
                ui.Chooser = p => p.Title == "투옥됨" ? -1 : 0; // 소진 경로 거절
                g.W113CardAction(imprisoned);
                Check(!g.Play.Contains(imprisoned), "E2 종류 무관 자원 3개로 투옥됨 버림");
                ui.Chooser = p => 0;
            }

            // E3 — 킹핀 1면은 업그레이드를 장착할 수 없다(거미줄 포획 대상 없음).
            {
                Game g = Setup63(ui);
                Check(g.W113CannotAttachUpgrade(g.Villain), "E3 킹핀 1면 업그레이드 장착 불가 판정");
                Hand63(g, "01009", "01088", "01090");
                bool played = g.PlayCard(g.Hand[0]);
                Check(!played && g.Hand.Any(c => c.Def.Code == "01009"),
                    "E3 거미줄 포획을 킹핀 1면에게 붙일 수 없어 플레이 취소");
                g.Villain.Def = CardDatabase.Get("60159b");
                Check(!g.W113CannotAttachUpgrade(g.Villain), "E3 킹핀 2면은 장착 가능");
            }

            // E4 — 최종 국면(60162a) 공개 효과: 네메시스/부하 하수인이 공개된다.
            {
                Game g = Setup63(ui);
                int before = g.Minions.Count;
                g.AdvanceMainScheme();
                Check(g.MainScheme != null && g.MainScheme.Def.Code == "60162b",
                    "E4 메인 음모가 최종 국면 2B로 진행",
                    g.MainScheme != null ? g.MainScheme.Def.Code : "null");
                Check(g.Minions.Count > before, "E4 최종 국면 공개로 하수인 등장",
                    g.Minions.Count.ToString());
            }

            // E5 — 대중의 지지(60163b): 일반 활성화 부스트도 대체 제시.
            {
                Game g = Setup63(ui);
                g.Play.RemoveAll(c => c.Def.Code == "60163a" || c.Def.Code == "60163b");
                Card support = g.W113PutEnvironment(g.NewCard("60163b"), "테스트");
                support.Counters = 2;
                int threatBefore = g.MainScheme.Threat;
                g.VillainScheming("테스트"); // 암약 부스트 1장 대체 수락(Chooser=0)
                Check(support.Counters == 1, "E5 암약 부스트를 지지 카운터 1개로 대체",
                    support.Counters.ToString());
                Check(g.MainScheme.Threat - threatBefore == g.VillainScheme,
                    "E5 부스트 아이콘 없이 암약력만큼만 위협",
                    (g.MainScheme.Threat - threatBefore).ToString());
                // 공격 개시 시점 대체 — 지연 부스트가 남지 않는다.
                g.DeferAttackBoost(g.Villain, 1,
                    () => g.DrawBoostCards(1, "테스트", BoostKind.Attack, g.VillainAtk));
                Check(support.Counters == 0 && g.PendingAttackBoostCount(g.Villain) == 0,
                    "E5 공격 부스트도 개시 시점에 대체되어 뒷면 카드 없음");
                g.DiscardPendingAttackBoost(g.Villain);
                // 카운터 부족이면 대체 불가(A7).
                Check(!g.W113TryPublicSupportReplace(g.Villain),
                    "A7 지지 카운터가 모자라면 대체 불가");
            }

            // E6 — 킹핀의 지팡이(60166): 공격해 피해 준 히어로 기절 + 지팡이 버림.
            {
                Game g = Setup63(ui);
                g.Villain.Def = CardDatabase.Get("60159b");
                Card cane = Attach63(g, g.Villain, "60166");
                g.LastAttackDamagedCharacters.Clear();
                g.LastAttackDamagedCharacters.Add(g.Identity);
                g.W113AfterEnemyAttack(g.Villain);
                Check(g.Identity.Stunned, "E6 지팡이로 피해받은 히어로 기절");
                Check(!g.Villain.Attachments.Contains(cane), "E6 기절시키면 지팡이 버림");
            }

            // E7 — 근육 덩어리(60167): 킹핀 보복 1.
            {
                Game g = Setup63(ui);
                Attach63(g, g.Villain, "60167");
                Check(g.RetaliateOf(g.Villain) == 1, "E7 근육 덩어리 킹핀 보복 1",
                    g.RetaliateOf(g.Villain).ToString());
            }

            // E8 — 블랙 캣(60169): 동료가 되면 최대 체력 인쇄값 6.
            {
                Game g = Setup63(ui);
                Card cat = Minion63(g, "60169");
                cat.Threat = 3;
                Hand63(g, "01089"); // 정신 자원
                g.W113CardAction(cat);
                Check(g.Play.Contains(cat) && cat.MaxHp == 6,
                    "E8 블랙 캣 동료 최대 체력 6", cat.MaxHp.ToString());
            }

            // E9 — 스틸트맨(60172): 표시 공격력에 죽마 카운터 반영.
            {
                Game g = Setup63(ui);
                Card stilt = Minion63(g, "60172");
                stilt.Counters = 2;
                Check(g.MinionAtk(stilt) == 3, "E9 스틸트맨 표시 공격력 1+2=3",
                    g.MinionAtk(stilt).ToString());
            }

            // E10 — 차량이 아이덴티티에 붙으면 인쇄 수치 반영.
            {
                Game g = Setup63(ui);
                int atkBefore = g.Active.HeroAtk;
                int thwBefore = g.Active.HeroThw;
                Attach63(g, g.Identity, "60186"); // 스포츠카 공격 +1
                Attach63(g, g.Identity, "60187"); // 오토바이 저지 +1
                Check(g.Active.HeroAtk == atkBefore + 1, "E10 스포츠카 아이덴티티 공격 +1",
                    g.Active.HeroAtk.ToString());
                Check(g.Active.HeroThw == thwBefore + 1, "E10 오토바이 아이덴티티 저지 +1",
                    g.Active.HeroThw.ToString());
            }

            // E11 — 비행 혈청(60191): 새로고침 뒤에도 [[비행]] 유지(하수인·빌런).
            {
                Game g = Setup63(ui);
                Card minion = Minion63(g, "60182");
                Attach63(g, minion, "60191");
                Attach63(g, g.Villain, "60191");
                g.RefreshGrantedTraits();
                Check(g.HasTrait(minion, "Aerial"), "E11 하수인 비행 혈청 새로고침 뒤에도 비행");
                Check(g.HasTrait(g.Villain, "Aerial"), "E11 빌런 비행 혈청 새로고침 뒤에도 비행");
            }

            // E12 — 비틀(60197): 하수인 장착 가능 장착물만 찾고 강인함까지.
            {
                Game g = Setup63(ui);
                Card beetle = Minion63(g, "60197");
                g.EncounterDeck.Clear();
                g.EncounterDiscard.Clear();
                foreach (string code in new[] { "60165", "60195" }) // 킹핀 전용·하수인용
                {
                    Card c = g.NewCard(code);
                    c.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Add(c);
                }
                g.W113MinionRevealed(beetle);
                Check(beetle.Attachments.Any(a => a.Def.Code == "60195") &&
                      !beetle.Attachments.Any(a => a.Def.Code == "60165"),
                    "E12 비틀은 킹핀 전용 장착물을 가져오지 않음",
                    string.Join(",", beetle.Attachments.Select(a => a.Def.Code)));
                Check(beetle.Tough, "E12 얼음처럼 차가운 장착 시 강인함 부여");
            }

            // E13 — 로비 로버트슨(60156): 뒷면 조우 카드를 받은 뒤 반응으로 교체.
            {
                Game g = Setup63(ui, "stop_the_presses", "tombstone");
                g.Play.RemoveAll(c => new[] { "60153", "60154", "60155", "60156" }.Contains(c.Def.Code));
                Card robbie = PutPlay63(g, g.Active, "60156");
                robbie.Counters = 3;
                Card topBefore = g.EncounterDeck[0];
                g.Wave3GiveFacedownEncounter(g.Active, "테스트");
                Check(robbie.Exhausted && robbie.Counters == 2,
                    "E13 로비 반응으로 소진+체력 카운터 1개 제거");
                Check(g.Active.FacedownEncounters.Count == 1 &&
                      g.Active.FacedownEncounters[0] != topBefore &&
                      g.EncounterDiscard.Contains(topBefore),
                    "E13 본 카드를 버리고 다른 뒷면 조우 카드로 교체");
                Check(!g.W113IsActivatable(robbie), "E13 로비는 클릭 행동이 아님");
            }

            // E14·T1 — 데이터: 지명 수배 가속 없음, 투옥됨 위험 없음.
            Check(CardDatabase.Get("60184").Accel == 0, "E14 지명 수배(60184) 가속 아이콘 없음");
            Check(!CardDatabase.Get("60150").Peril, "T1 투옥됨(60150) 위험 키워드 없음");

            // P1 — 킹의 도박수(60161b): 위협이 부족해도 할 수 있는 만큼 제거하고 진행.
            {
                Game g = Setup63(ui);
                g.MainScheme.Threat = 2;
                g.Threat = 2;
                g.W113CardAction(g.MainScheme);
                Check(g.MainScheme.Threat == 0, "P1 위협 2개만 있어도 전부 제거하고 발동",
                    g.MainScheme.Threat.ToString());
            }

            // P2 — 킹핀의 영향력(60173): 네메시스 부가 음모를 찾아 공개한 뒤에도 위협 3.
            {
                Game g = Setup63(ui);
                Card scheme = g.NewCard("60173");
                scheme.Zone = Zone.Play;
                scheme.Threat = 1;
                g.SideSchemes.Add(scheme);
                string nemesisCode = g.Active.HeroDeck.NemesisScheme;
                g.RemoveThreat(scheme, 1, "기본 저지", ThreatRemovalSource.HeroThwart);
                Card nemesis = g.SideSchemes.FirstOrDefault(s => s.Def.Code == nemesisCode);
                Check(nemesis != null, "P2 네메시스 부가 음모 찾아 공개");
                if (nemesis != null)
                    Check(nemesis.Threat == nemesis.Def.BaseThreat * g.PlayerCount + 3,
                        "P2 찾아 공개한 뒤에도 위협 3개 놓음", nemesis.Threat.ToString());
            }

            // P4 — 차량 대상은 현재 수치 기준(스틸트맨 죽마 카운터 포함).
            {
                Game g = Setup63(ui);
                Card police = Minion63(g, "60182"); // 인쇄 공격 2
                Card stilt = Minion63(g, "60172");  // 인쇄 공격 1, 죽마 5개면 현재 6
                stilt.Counters = 5;
                Card car = g.NewCard("60186");
                g.W113Attach(car);
                Check(car.Host == stilt, "P4 스포츠카는 현재 공격력이 가장 높은 적에게",
                    car.Host != null ? car.Host.Def.Code : "null");
            }

            // P5 — 킹핀 1면: 직접 AttackPlayer 경로도 암약으로 대체.
            {
                Game g = Setup63(ui);
                int threatBefore = g.MainScheme.Threat;
                int damageBefore = g.Identity.Damage;
                g.AttackPlayer(3, false, false, "테스트", true, g.Villain);
                Check(g.Identity.Damage == damageBefore, "P5 킹핀 1면 직접 공격은 피해 없음");
                Check(g.MainScheme.Threat > threatBefore, "P5 대신 암약해 위협 증가",
                    g.MainScheme.Threat.ToString());
            }

            // P6 — 인쇄를 멈춰라!(60151b): 서포트가 버려져 떠나도 패배.
            {
                Game g = Setup63(ui, "stop_the_presses", "tombstone");
                Card support = g.Play.FirstOrDefault(c =>
                    new[] { "60153", "60154", "60155", "60156" }.Contains(c.Def.Code));
                Check(g.MainScheme != null && g.MainScheme.Def.Code == "60151b" && support != null,
                    "P6 인쇄를 멈춰라! 셋업 확인");
                if (support != null)
                {
                    g.DiscardFromPlay(support, "테스트");
                    Check(g.GameEnded, "P6 데일리 뷰글 서포트가 떠나면 패배");
                }
            }

            // A2 — 바론 제모(60145) 격파 직후 [[속은]] 동료 즉시 복귀.
            {
                Game g = Setup63(ui);
                Card zemo = Minion63(g, "60145");
                Card ally = PutPlay63(g, g.Active, "01002");
                ally.Threat = 1;
                g.Active.Play.Remove(ally);
                ally.AsMinion = true;
                ally.EngagedWith = g.Active;
                ally.GrantedTraits.Add("Deceived");
                g.Minions.Add(ally);
                g.Minions.Remove(zemo); // 격파되어 목록에서 빠진 상태
                g.W113AfterMinionDefeated(zemo);
                Check(!ally.AsMinion && g.Active.Play.Contains(ally),
                    "A2 제모 격파 직후 속은 동료 복귀");
            }

            // A5 — 캠페인 환경 탐색은 멀리건 뒤 큐에서 해결된다.
            {
                Game g = Setup63(ui);
                Hand63(g, "01087", "01086");
                Card env = g.NewCard("60206a");
                g.W113DeferredCampaignSearch.Add(env);
                int handBefore = g.Hand.Count;
                g.W113ResolveDeferredCampaignSearch();
                Check(g.Hand.Count == handBefore + 1 &&
                      g.Hand.Any(c => c.Def.Kind == CardType.Upgrade),
                    "A5 연기된 캠페인 탐색으로 업그레이드를 손에 더함",
                    g.Hand.Count.ToString());
            }

            // A6 — 캠페인에서 제거된 데일리 뷰글 서포트는 다시 놓지 않는다.
            {
                Game g = Setup63(ui, "stop_the_presses", "tombstone");
                g.Play.RemoveAll(c => new[] { "60153", "60154", "60155", "60156" }.Contains(c.Def.Code));
                if (g.Progress == null) g.Progress = new Progress(new ProgressData()) { AutoSave = false };
                var camp = g.Progress.FneOf(g.Setup.HeroKey);
                foreach (string code in new[] { "60153", "60154", "60155", "60156" })
                    if (!camp.RemovedTitles.Contains(CardDatabase.Get(code).En))
                        camp.RemovedTitles.Add(CardDatabase.Get(code).En);
                g.W113ResolveCampaignEnvSetup(g.NewCard("60209a"));
                Check(!g.Play.Any(c => new[] { "60153", "60154", "60155", "60156" }
                        .Contains(c.Def.Code)),
                    "A6 제거된 서포트는 캠페인 환경으로 다시 놓지 않음");
            }

            // A8 — 단독 인터뷰(60157): 카드 효과 준비도 막힌다.
            {
                Game g = Setup63(ui, "stop_the_presses", "tombstone");
                Card interview = g.NewCard("60157");
                interview.Zone = Zone.Play;
                interview.Threat = 6;
                g.SideSchemes.Add(interview);
                Card support = g.Play.First(c =>
                    new[] { "60153", "60154", "60155", "60156" }.Contains(c.Def.Code));
                support.Exhausted = true;
                bool readied = g.TryReady(support, "테스트");
                Check(!readied && support.Exhausted, "A8 단독 인터뷰 중 서포트 준비 불가");
            }
        }
    }
}
