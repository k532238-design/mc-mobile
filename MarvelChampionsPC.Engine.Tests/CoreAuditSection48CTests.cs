using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Mobile.Bridge;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간48 부분작업 C — E10·P1~P5·A1~A8·T1~T5·D1~D4 (2026-12-25).
    /// PC 능력 버튼(MainWindow)은 WPF라 여기서 못 보고 엔진 경로·모바일 스냅샷으로 검증한다.</summary>
    public static partial class Program
    {
        private static Game S48CGame(StubUi ui, string hero)
        {
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero, 48);
            g.Form = Form.Hero;
            g.RecalcIdentity();
            return g;
        }

        private static Game S48CDuo(StubUi ui, string hero1, string hero2)
        {
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;
            var g = new Game(ui, 48);
            g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", hero1)
                { PlayerCount = 2, HeroKey2 = hero2 });
            foreach (PlayerState p in g.Players)
            {
                p.Form = Form.Hero;
                p.Identity.Exhausted = false;
                p.Hand.Clear();
            }
            g.ActiveIndex = 0;
            g.RecalcIdentity();
            return g;
        }

        private static Card S48CPlay(Game g, PlayerState owner, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = owner;
            if (c.Def.Kind == CardType.Ally) c.MaxHp = Math.Max(1, c.Def.Hp);
            owner.Play.Add(c);
            return c;
        }

        private static Card S48CMinion(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = Math.Max(1, c.Def.Hp);
            c.EngagedWith = g.Active;
            g.Minions.Add(c);
            return c;
        }

        private static string S48CPowerName(Game g)
        {
            JsonObject snap = BoardSnapshot.Build(g, 0, false);
            return snap["heroPowerName"]?.GetValue<string>();
        }

        private static bool S48CPowerUsed(Game g)
        {
            JsonObject snap = BoardSnapshot.Build(g, 0, false);
            return snap["powerUsed"] != null && snap["powerUsed"].GetValue<bool>();
        }

        private static void CoreAuditSection48C20261225(StubUi ui)
        {
            Section("전수조사 구간48 C (E10·P·A·T·D)");

            // ── E10+P1 마리아 힐 재배치: 타 플레이어 서포트의 카운터도 옮긴다
            {
                Game g = S48CDuo(ui, "maria-hill", "captain-marvel");
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                Card mine = S48CPlay(g, p1, "50009");       // 일리아드
                Card theirs = S48CPlay(g, p2, "50016");     // 지휘 팀 (P2 조종)
                g.W91PlaceAllPurpose(theirs, 1, "테스트");
                Check(S48CPowerName(g) == "재배치", "E10 모바일 50001a 버튼 이름 재배치",
                    S48CPowerName(g));
                g.HeroSpecial();
                Check(g.W91AllPurposeCount(theirs) == 0 && g.W91AllPurposeCount(mine) == 1,
                    "P1 재배치: 다른 플레이어 서포트에서 내 서포트로 카운터 이동");
                Check(S48CPowerUsed(g), "E10 모바일 재배치 사용 완료 표시");
                // 라운드당 1회 — 두 번째는 막힌다
                g.W91PlaceAllPurpose(theirs, 1, "테스트");
                g.HeroSpecial();
                Check(g.W91AllPurposeCount(theirs) == 1, "E10 재배치 라운드당 1회 제한");
            }
            // 본문 무효면 재배치 불가
            {
                Game g = S48CGame(ui, "maria-hill");
                Card a = S48CPlay(g, g.Active, "50009");
                Card b = S48CPlay(g, g.Active, "50016");
                g.W91PlaceAllPurpose(a, 1, "테스트");
                g.VivianBlankedCards.Add(g.Identity);
                g.HeroSpecial();
                Check(g.W91AllPurposeCount(a) == 1 && g.W91AllPurposeCount(b) == 0,
                    "E10 본문 무효 아이덴티티는 재배치 불가");
            }
            // ── E10 마리아 힐 일상 탐색 + 모바일 이름
            {
                Game g = S48CGame(ui, "maria-hill");
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Deck.Clear();
                Card sup = g.NewCard("50016"); sup.Zone = Zone.Deck; g.Deck.Add(sup);
                Check(S48CPowerName(g) == "탐색", "E10 모바일 50001b 버튼 이름 탐색(빈 이름 아님)",
                    S48CPowerName(g));
                g.AlterEgoSpecial();
                Check(g.Hand.Contains(sup) && g.Identity.Exhausted,
                    "E10 50001b AlterEgoSpecial 탐색·소진");
            }
            // ── E10 닉 퓨리 잠입
            {
                Game g = S48CGame(ui, "nick-fury");
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                Check(S48CPowerName(g) == "잠입", "E10 모바일 50034b 버튼 이름 잠입",
                    S48CPowerName(g));
                g.AlterEgoSpecial();
                Check(g.W91InStealth(g.Active), "E10 50034b AlterEgoSpecial 은신 전환");
                Check(S48CPowerUsed(g), "E10 모바일 잠입 사용 완료 표시(이미 은신)");
            }

            // ── P2 "you reveal": 공개자 본인의 카드만 발동
            {
                Game g = S48CDuo(ui, "maria-hill", "nick-fury");
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                Card team = S48CPlay(g, p2, "50015");       // S.H.I.E.L.D. 요원들 (P2)
                Card revealed = g.NewCard("49032");
                bool fired = g.W91OfferAgentsCancel(revealed, p1);
                Check(!fired && !team.Exhausted,
                    "P2 50015: P1 공개에 P2의 요원들은 발동하지 않음");
                fired = g.W91OfferAgentsCancel(revealed, p2);
                Check(fired && team.Exhausted,
                    "P2 50015: 공개자 본인(P2)이면 발동·소진");
            }
            {
                Game g = S48CDuo(ui, "maria-hill", "nick-fury");
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                Card prep = S48CPlay(g, p2, "50045");       // 첩보 분석 (P2)
                g.W91SuitOf(p2).Threat = 1;
                Card treachery = g.NewCard("49032");
                bool fired = g.W91OfferIntelligenceAnalysisCancel(treachery, p1);
                Check(!fired && p2.Play.Contains(prep),
                    "P2 50045: P1 공개에 P2의 첩보 분석은 발동하지 않음");
                fired = g.W91OfferIntelligenceAnalysisCancel(treachery, p2);
                Check(fired && !p2.Play.Contains(prep) && g.W91SuitOf(p2).Threat == 0,
                    "P2 50045: 공개자 본인(P2)이면 발동·버림·슈트 위협 -1");
            }

            // ── P3 취소된 배반에도 그랜트 워드 강제 반응
            {
                Game g = S48CGame(ui, "nick-fury");
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                Card ward = S48CPlay(g, g.Active, "50022");
                Card prep = S48CPlay(g, g.Active, "50045");
                g.W91SuitOf(g.Active).Threat = 1;
                g.Hand.Clear();
                Card mental = g.NewCard("50026"); mental.Zone = Zone.Hand; g.Hand.Add(mental);
                int dmgBefore = g.Identity.Damage;
                int promptsBefore = ui.Prompts.Count(p => p.Title == "그랜트 워드");
                g.EncounterDeck.Clear();
                Card treachery = g.NewCard("01122"); treachery.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(treachery);
                g.RevealEncounterCard("테스트", null);   // 첩보 분석으로 취소(Chooser=0)
                Check(!g.Play.Contains(prep), "P3 전제: 첩보 분석으로 배반 취소됨");
                Check(ui.Prompts.Count(p => p.Title == "그랜트 워드") == promptsBefore + 1,
                    "P3 취소된 배반에도 그랜트 워드 강제 반응 발동");
                Check(g.Play.Contains(ward) && g.Identity.Damage == dmgBefore &&
                      g.Discard.Contains(mental),
                    "P3 워드 유지·[mental] 소비·피해 없음");
            }
            // 정상 해결 배반은 한 번만 발동(이중 발동 없음)
            {
                Game g = S48CGame(ui, "nick-fury");
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                S48CPlay(g, g.Active, "50022");
                g.Hand.Clear();
                for (int i = 0; i < 2; i++)
                {
                    Card m = g.NewCard("50026"); m.Zone = Zone.Hand; g.Hand.Add(m);
                }
                int promptsBefore = ui.Prompts.Count(p => p.Title == "그랜트 워드");
                g.EncounterDeck.Clear();
                Card treachery = g.NewCard("01122"); treachery.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(treachery);
                g.RevealEncounterCard("테스트", null);
                Check(ui.Prompts.Count(p => p.Title == "그랜트 워드") == promptsBefore + 1,
                    "P3 정상 해결 배반은 워드 반응 1회만");
            }

            // ── P4 기절 아콜라이트는 활성화로 세지 않아 폴백
            {
                Game g = S48CGame(ui, "magneto");
                Card stunned = S48CMinion(g, "49030");      // 파비안 코르테스
                stunned.Status |= Status.Stunned;
                g.EncounterDeck.Clear();
                Card fallback = g.NewCard("49039"); fallback.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(fallback);              // 셀린 (아콜라이트 아님 → 탐색 계속)
                Card acolyte = g.NewCard("49031"); acolyte.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(acolyte);               // 프렌지 (아콜라이트)
                // 프렌지는 신속이라 공개 즉시 공격한다 — 방어 창은 Chooser=0으로 넘긴다.
                g.W84AngryAcolyte();
                Check(!stunned.Stunned, "P4 기절 제거됨");
                Check(g.Minions.Contains(acolyte),
                    "P4 기절로 취소된 활성화 뒤 폴백으로 아콜라이트 공개");
            }
            {
                Game g = S48CGame(ui, "magneto");
                S48CMinion(g, "49030");                     // 기절 아님 → 정상 활성화
                g.EncounterDeck.Clear();
                Card acolyte = g.NewCard("49031"); acolyte.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(acolyte);
                int dmgBefore = g.Identity.Damage;
                g.W84AngryAcolyte();
                Check(g.Identity.Damage > dmgBefore && g.EncounterDeck.Contains(acolyte),
                    "P4 정상 활성화하면 폴백 없음");
            }

            // ── P5 순찰 문구 통일
            {
                Game g = S48CGame(ui, "maria-hill");
                S48CMinion(g, "49040");                     // 헬파이어 졸병 (순찰)
                g.Threat = 3;
                g.RemoveThreat(g.MainScheme, 2, "테스트 저지", ThreatRemovalSource.HeroThwart);
                Check(g.Threat == 3, "P5 순찰 중 메인 음모 저지 차단");
                Check(g.Log.Any(l => l == "순찰: 교전 중인 하수인이 있어 메인 음모를 저지할 수 없습니다."),
                    "P5 순찰 로그 문구 기본 저지 경로와 통일");
            }

            // ── A1 조직 지원: 후보별 옵션·종류·선택 제한
            {
                Game g = S48CGame(ui, "maria-hill");
                g.Hand.Clear();
                Card org = g.NewCard("50014"); org.Zone = Zone.Hand; g.Hand.Add(org);
                Card sling = S48CPlay(g, g.Active, "50013");    // [energy]
                Card dum = S48CPlay(g, g.Active, "50021");      // [physical]
                Card victoria = S48CPlay(g, g.Active, "50012"); // [mental]
                Card team = S48CPlay(g, g.Active, "50016");     // [energy] 서포트
                var opts = g.BuildPaymentOptions(null);
                var orgOpts = opts.Where(o => o.Source == "w91org").ToList();
                Check(orgOpts.Count == 4 &&
                      orgOpts.Any(o => o.Card == sling && o.Type == "energy") &&
                      orgOpts.Any(o => o.Card == dum && o.Type == "physical") &&
                      orgOpts.Any(o => o.Card == victoria && o.Type == "mental"),
                    "A1 50014 후보마다 인쇄 자원 종류 그대로 옵션 제시",
                    string.Join(",", orgOpts.Select(o => o.Label)));
                ResourceOption orgHand = opts.First(o => o.Source == "hand" && o.Card == org);
                Check(orgHand.Value == 1 && orgHand.Type == "mental",
                    "A1 50014 본체는 [mental] 1");
                // 선택 검증: 본체 없이 소진만 / 4장 소진은 무효, 본체+3장은 유효
                Check(!Game.W91OrgSelectionValid(orgOpts.Take(1).ToList()),
                    "A1 본체 없이 소진 옵션만 고르면 무효");
                var four = new List<ResourceOption> { orgHand };
                four.AddRange(orgOpts);
                Check(!Game.W91OrgSelectionValid(four), "A1 4장 소진은 무효(최대 3장)");
                var three = new List<ResourceOption> { orgHand };
                three.AddRange(orgOpts.Take(3));
                Check(Game.W91OrgSelectionValid(three), "A1 본체+3장 소진은 유효");
                // 고른 2장만 소진된다
                var pay = new PaymentResult();
                pay.Used.Add(orgHand);
                pay.Used.Add(orgOpts.First(o => o.Card == sling));
                pay.Used.Add(orgOpts.First(o => o.Card == dum));
                g.ApplyPayment(pay, 3);
                Check(sling.Exhausted && dum.Exhausted && !victoria.Exhausted && !team.Exhausted,
                    "A1 고른 동료/서포트만 소진");
                Check(g.Discard.Contains(org), "A1 조직 지원 본체 버려짐");
            }

            // ── A2 퓨리의 시계 up to 2 선택
            {
                Game g = S48CGame(ui, "nick-fury");
                Card watch = S48CPlay(g, g.Active, "50044");
                g.W91SuitOf(g.Active).Threat = 2;
                var opts = g.BuildPaymentOptions(null);
                ResourceOption watchOpt = opts.FirstOrDefault(o => o.Source == "w91watch");
                Check(watchOpt != null && watchOpt.Value == 2 && watchOpt.Label.Contains("최대 2"),
                    "A2 50044 옵션은 최대 2 표기");
                ui.Chooser = p => p.Title == "퓨리의 시계" ? 1 : 0;   // 1개만 제거
                var pay = new PaymentResult();
                pay.Used.Add(watchOpt);
                pay.Used.Add(new ResourceOption { Type = "wild", Value = 1, Source = "hand" });
                g.ApplyPayment(pay, 2);   // 총 3, 비용 2 → 1개만 제거해도 채워짐
                Check(watch.Exhausted && g.W91SuitOf(g.Active).Threat == 1,
                    "A2 슈트 위협 1개만 제거하는 선택 가능");
            }
            {
                Game g = S48CGame(ui, "nick-fury");
                Card watch = S48CPlay(g, g.Active, "50044");
                g.W91SuitOf(g.Active).Threat = 2;
                ResourceOption watchOpt = g.BuildPaymentOptions(null)
                    .First(o => o.Source == "w91watch");
                ui.Chooser = p => p.Title == "퓨리의 시계" ? 1 : 0;
                var pay = new PaymentResult();
                pay.Used.Add(watchOpt);
                g.ApplyPayment(pay, 2);   // 총 2 = 비용 2 → 1개 선택지 없음
                Check(g.W91SuitOf(g.Active).Threat == 0,
                    "A2 비용을 채우려면 위협 2개 제거 강제");
            }

            // ── A3 전 세계 물류: 맨 아래 순서 선택 + 로그에 카드 이름 없음
            {
                Game g = S48CGame(ui, "maria-hill");
                g.Deck.Clear();
                string[] codes = { "50002", "50012", "50013", "50021", "50022" };
                var cards = new List<Card>();
                foreach (string code in codes)
                {
                    Card c = g.NewCard(code); c.Zone = Zone.Deck; g.Deck.Add(c); cards.Add(c);
                }
                // 앞 2장(닉 퓨리·빅토리아 핸드)은 맨 아래, 다음 2장은 버림.
                // 맨 아래 순서 창에서는 빅토리아 핸드를 먼저 골라 맨 아래로.
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("맨 아래 순서"))
                    {
                        for (int i = 0; i < p.Options.Count; i++)
                            if ((p.Options[i].Tag as Card)?.Def.Code == "50012") return i;
                        return 0;
                    }
                    if (p.Title.StartsWith("전 세계 물류 — "))
                    {
                        string name = p.Title.Substring("전 세계 물류 — ".Length);
                        return (name == cards[0].Name || name == cards[1].Name) ? 2 : 0;
                    }
                    return 0;   // 덱 선택 = 내 덱
                };
                g.W91GlobalLogistics();
                Check(g.Deck.Count == 3 && g.Deck[0] == cards[4] &&
                      g.Deck[1] == cards[0] && g.Deck[2] == cards[1],
                    "A3 맨 아래 순서 선택 반영(먼저 고른 카드가 맨 아래)",
                    string.Join(",", g.Deck.Select(c => c.Def.Code)));
                Check(g.Log.Any(l => l == "전 세계 물류: 덱 맨 위 4장을 확인합니다."),
                    "A3 본 카드 이름을 전체 로그에 찍지 않음");
            }

            // ── A4 집중 사격 격파 선택 (현행 유지 회귀)
            {
                Game g = S48CGame(ui, "nick-fury");
                Card minion = S48CMinion(g, "49030");       // 암약 2, 체력 4
                minion.Damage = 1;
                int suitBefore = g.W91SuitOf(g.Active).Threat;
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if ((p.Options[i].Tag as Card)?.Def.Code == "49030") return i;
                    return 0;
                };
                g.W91ConcentratedFire();
                Check(!g.Minions.Contains(minion) &&
                      g.W91SuitOf(g.Active).Threat == suitBefore + 2,
                    "A4 50037 격파 시 인쇄 암약만큼 슈트 위협");
            }

            // ── A5 더글러스 각 음모 (현행 유지 회귀)
            {
                Game g = S48CGame(ui, "maria-hill");
                Card douglass = S48CPlay(g, g.Active, "50019");
                douglass.Counters = 2;
                Card side = g.NewCard("49029");
                side.Zone = Zone.Play; side.Threat = 5;
                g.SideSchemes.Add(side);
                g.Threat = 6;
                g.W91Douglass(douglass);
                Check(g.Threat == 4 && side.Threat == 3,
                    "A5 50019 메인·부가 음모 각각 위협 2 제거");
            }

            // ── A6 세바스찬 쇼 재공격 불가 (현행 유지 회귀)
            {
                Game g = S48CGame(ui, "magneto");
                Card shaw = S48CMinion(g, "49038");
                Check(!g.W84ShawCannotBeAttacked(shaw), "A6 공격받기 전에는 공격 가능");
                g.W84ShawAttackedThisPhase.Add(shaw);
                Check(g.W84ShawCannotBeAttacked(shaw), "A6 이번 단계 공격받은 쇼는 재공격 불가");
                g.VivianBlankedCards.Add(shaw);
                Check(!g.W84ShawCannotBeAttacked(shaw), "A6 본문 무효면 재공격 금지 해제");
            }

            // ── A7 "서포트 하나"는 전 플레이어 (현행 유지 회귀)
            {
                Game g = S48CDuo(ui, "maria-hill", "captain-marvel");
                Card theirs = S48CPlay(g, g.Players[1], "50016");
                Check(g.W91AllSupports().Contains(theirs),
                    "A7 W91AllSupports는 타 플레이어 서포트 포함");
            }

            // ── A8 정보원: 하수인 암약 전환 (현행 유지 회귀)
            {
                Game g = S48CGame(ui, "nick-fury");
                Card prep = S48CPlay(g, g.Active, "50050");
                Card minion = S48CMinion(g, "49030");
                int redirected = g.W91InformantRedirect(minion, 2);
                Check(redirected == -2 && !g.Play.Contains(prep),
                    "A8 50050 하수인 암약 위협을 제거로 전환");
            }

            // ── T1·T3·T4·D1 데이터
            {
                CardDef grievance = CardDatabase.Get("49027");
                Check(grievance.TextEn.Contains("Give to the Erik Lehnsherr player.") &&
                      grievance.TextEn.Contains("\"Magnetic Pull\""),
                    "T1 49027 textEn 귀속 줄·능력명 복원");
                foreach (string code in new[] { "49030", "49031", "49039", "49040", "49042" })
                {
                    CardDef d = CardDatabase.Get(code);
                    Check(!string.IsNullOrEmpty(d.BoostText) &&
                          !d.Text.Contains("<b>부스트</b>") &&
                          Game.HasBoostStarEffect(d),
                        "D1 " + code + " boostText 분리·★부스트 표시", d.BoostText);
                }
                CardDef pawn = CardDatabase.Get("49040");
                Check(pawn.Text.Contains("이 하수인과 교전하는 동안 메인 음모를 저지할 수 없습니다") &&
                      pawn.TextEn.Contains("cannot thwart the main scheme"),
                    "T3 49040 순찰 리마인더 한/영 표준 표기");
                foreach (string code in new[] { "50025", "50026", "50027" })
                    Check(CardDatabase.Get(code).Text == "덱마다 최대 1장.",
                        "T4 " + code + " 실물에 없는 자원 생성 문장 삭제");
                // T2 네메시스 괄호는 CARD_RULES 삭제 규칙대로 없음 / T5 50024 자원 아이콘 현행
                Check(!CardDatabase.Get("49028").Text.Contains("네메시스 하수인"),
                    "T2 49028 네메시스 괄호 없음(삭제 규칙)");
                Check(CardDatabase.Get("50024").Res.Contains("wild"),
                    "T5 50024 인쇄 [wild] 자원 아이콘 유지");
                // D2 엑소더스 ★는 강제 반응 리마인더라 ★부스트 아님
                Check(!Game.HasBoostStarEffect(CardDatabase.Get("49028")),
                    "D2 49028 ★부스트 효과 아님");
            }

            ui.Chooser = p => 0;
        }
    }
}
