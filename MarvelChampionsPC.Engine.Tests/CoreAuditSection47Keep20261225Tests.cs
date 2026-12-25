using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간47 — 나이트크롤러·매그니토 1부 (2026-12-25).</summary>
    public static partial class Program
    {
        private static Game S47Game(StubUi ui, string hero)
        {
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", hero, 47);
            g.Form = Form.Hero;
            g.RecalcIdentity();
            return g;
        }

        private static Card S47Play(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            if (c.Def.Kind == CardType.Ally) c.MaxHp = Math.Max(1, c.Def.Hp);
            g.Play.Add(c);
            return c;
        }

        private static Card S47Minion(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = Math.Max(1, c.Def.Hp);
            c.EngagedWith = g.Active;
            g.Minions.Add(c);
            return c;
        }

        private static Card S47Hand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            g.Hand.Add(c);
            return c;
        }

        private static void CoreAuditSection47Keep20261225(StubUi ui)
        {
            Section("전수조사 구간47 (2026-12-25)");

            // E1 모바일 경로 — HeroSpecial/AlterEgoSpecial 로 48001a·48001b·49001a 동작
            {
                Game g = S47Game(ui, "ncrawler");
                g.Hand.Clear();
                S47Hand(g, "48023"); // 에너지 자원
                Card bamf = g.NewCard("48006"); bamf.Zone = Zone.Discard; g.Discard.Add(bamf);
                g.HeroSpecial();
                Check(g.Hand.Contains(bamf), "E1 48001a HeroSpecial 빠른 순간이동으로 밤프! 회수");
            }
            {
                Game g = S47Game(ui, "ncrawler");
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Hand.Clear();
                g.Deck.RemoveAll(c => c.Def.Code == "48006");
                Card bamf = g.NewCard("48006"); bamf.Zone = Zone.Deck; g.Deck.Insert(0, bamf);
                g.AlterEgoSpecial();
                Check(g.Hand.Contains(bamf), "E1 48001b AlterEgoSpecial 밤프! 찾기");
            }
            {
                Game g = S47Game(ui, "magneto");
                g.Hand.Clear();
                g.Deck.Clear(); g.Discard.Clear();
                Card plain = g.NewCard("49016"); plain.Zone = Zone.Deck; g.Deck.Add(plain);
                Card mag = g.NewCard("49008"); mag.Zone = Zone.Deck; g.Deck.Add(mag); // [[자성]]
                g.HeroSpecial();
                Check(g.Hand.Contains(mag) && g.Discard.Contains(plain),
                    "E1 49001a HeroSpecial 자기 끌어당기기");
            }

            // E2 꼬리·투구 자원 — 구간46 수정 회귀 고정(결제 시 소진)
            {
                Game g = S47Game(ui, "ncrawler");
                Card tail = S47Play(g, "48005");
                Card ev = g.NewCard("48008");
                var opts = new List<ResourceOption>();
                g.W84AddResourceOptions(opts, ev);
                ResourceOption opt = opts.FirstOrDefault(o => o.Source == "w84tail");
                Check(opt != null, "E2 꼬리 자원 옵션 제시");
                if (opt != null)
                {
                    var pay = new PaymentResult(); pay.Used.Add(opt);
                    g.ApplyPayment(pay, 1);
                    Check(tail.Exhausted, "E2 꼬리 자원 사용 시 소진(구간46 수정 유지)");
                }
            }
            {
                Game g = S47Game(ui, "magneto");
                Card helm = S47Play(g, "49003");
                Card mag = g.NewCard("49009"); // [[자성]]
                var opts = new List<ResourceOption>();
                g.W84AddResourceOptions(opts, mag);
                ResourceOption opt = opts.FirstOrDefault(o => o.Source == "w84helmet");
                Check(opt != null, "E2 투구 자원 옵션 제시");
                if (opt != null)
                {
                    var pay = new PaymentResult(); pay.Used.Add(opt);
                    g.ApplyPayment(pay, 1);
                    Check(helm.Exhausted, "E2 투구 자원 사용 시 소진(구간46 수정 유지)");
                }
            }

            // E3 밤프! 손에서 빌런에게 장착(적=빌런 포함, 경호 무관)
            {
                Game g = S47Game(ui, "ncrawler");
                g.Minions.Clear();
                g.Hand.Clear();
                Card bamf = S47Hand(g, "48006");
                ui.Chooser = p => 0;
                bool ok = g.PlayCard(bamf);
                Check(ok && g.Villain.Attachments.Contains(bamf),
                    "E3 48006 손에서 빌런에게 장착", "ok=" + ok);
            }
            {
                // 경호 하수인이 있어도 장착은 공격이 아니므로 빌런 선택 가능
                Game g = S47Game(ui, "ncrawler");
                S47Minion(g, "01101"); // 무장 경비원(경호)
                g.Hand.Clear();
                Card bamf = S47Hand(g, "48006");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == g.Villain);
                    return i >= 0 ? i : 0;
                };
                bool ok = g.PlayCard(bamf);
                Check(ok && g.Villain.Attachments.Contains(bamf),
                    "E3 경호 있어도 밤프! 빌런 장착 가능", "ok=" + ok);
            }

            // E4 탤리 호! — 자기 아이콘만으로는 낼 수 없어 창이 뜨지 않는다
            {
                Game g = S47Game(ui, "ncrawler");
                g.Hand.Clear();
                S47Hand(g, "48011");
                Card bamf = g.NewCard("48006"); bamf.Zone = Zone.Discard; g.Discard.Add(bamf);
                int prompts = ui.Prompts.Count(p => p.Title == "탤리 호!");
                g.W84OfferTallyHo(bamf, g.Villain);
                Check(ui.Prompts.Count(p => p.Title == "탤리 호!") == prompts,
                    "E4 48011 단독 손패면 반응 창 없음");
                // 다른 자원 1장이 있으면 정상 제시·해결
                S47Hand(g, "48023");
                int hp = g.Villain.MaxHp - g.Villain.Damage;
                ui.Chooser = p => 0;
                g.W84OfferTallyHo(bamf, g.Villain);
                Check(g.Hand.Contains(bamf) && hp - (g.Villain.MaxHp - g.Villain.Damage) == 3,
                    "E4 48011 지불 가능하면 밤프! 회수+3피해");
            }

            // E5 운명의 전환 — 빌런 단계에 빌런(단계) 격파해도 발동
            {
                Game g = S47Game(ui, "ncrawler");
                Card cof = S47Play(g, "48014");
                g.Hand.Clear();
                g.Phase = Phase.Villain;
                g.Villain.Damage = g.Villain.MaxHp;
                ui.Chooser = p => 0;
                g.VillainDefeated();
                Check(cof.Exhausted && g.Hand.Count == 2,
                    "E5 48014 빌런 단계 빌런 격파 시 소진+2장",
                    "exh=" + cof.Exhausted + " hand=" + g.Hand.Count);
            }

            // E6 덤벼, 버브! — 덱이 비면 멈추고 새 덱으로 이어 찾지 않는다
            {
                Game g = S47Game(ui, "ncrawler");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear(); g.Minions.Clear();
                // 비하수인 2장: 배반 카드 사용
                Card t1 = g.NewCard("01124"); t1.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(t1);
                Card t2 = g.NewCard("01124"); t2.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(t2);
                Card minion = g.NewCard("48034"); minion.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(minion);
                g.Identity.Damage = 3;
                g.W84ComeGetMe();
                Check(!g.Minions.Contains(minion), "E6 48016 덱 소진 시 버린 더미 하수인 등장 없음");
                Check(g.Identity.Damage == 3, "E6 48016 하수인 못 놓으면 치료 없음");
            }
            {
                // 정상 경로: 덱에 하수인이 있으면 교전+치료+강인함
                Game g = S47Game(ui, "ncrawler");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear(); g.Minions.Clear();
                Card t1 = g.NewCard("01124"); t1.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(t1);
                Card minion = g.NewCard("48034"); minion.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(minion);
                g.Identity.Damage = 3;
                g.W84ComeGetMe();
                Check(g.Minions.Contains(minion) && g.Identity.Damage == 0,
                    "E6 48016 정상 경로 하수인 교전+3치료");
            }

            // E7 크레이지 갱 — 뒷면 조우로 넘어간 하수인은 플레이를 떠난다
            {
                Game g = S47Game(ui, "ncrawler");
                Card scheme = g.NewCard("48033"); scheme.Zone = Zone.Play; g.SideSchemes.Add(scheme);
                Card minion = S47Minion(g, "48037");
                g.W84CrazyGangResponse(minion);
                Check(!g.Minions.Contains(minion), "E7 48033 하수인이 Minions에서 제거됨");
                Check(g.Active.FacedownEncounters.Contains(minion), "E7 48033 뒷면 조우로 지급");
            }

            // E8 키드 오메가 — [energy]/[mental] 선택이 실제로 해결된다
            {
                Game g = S47Game(ui, "magneto");
                Card ally = S47Play(g, "49013");
                g.Hand.Clear(); S47Hand(g, "49011"); // energy/mental
                int hp = g.Villain.MaxHp - g.Villain.Damage;
                ui.Chooser = p => 0; // [energy]
                g.W84KidOmegaEnter(ally);
                Check(hp - (g.Villain.MaxHp - g.Villain.Damage) == 1, "E8 49013 [energy] 적 각각 1피해");
                Check(g.Hand.Count == 0, "E8 49013 자원 1장 소비");
            }
            {
                Game g = S47Game(ui, "magneto");
                Card ally = S47Play(g, "49013");
                g.Hand.Clear(); S47Hand(g, "49011");
                g.Threat = 5;
                ui.Chooser = p => p.Options.FindIndex(o => (o.Tag as string) == "mental");
                g.W84KidOmegaEnter(ally);
                Check(g.Threat == 4, "E8 49013 [mental] 음모 위협 1 제거", "threat=" + g.Threat);
            }

            // E9 목을 쳐라! — 폴백 덱 버리기는 비면 멈춘다
            {
                Game g = S47Game(ui, "ncrawler");
                g.Minions.Clear();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card t1 = g.NewCard("01124"); t1.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(t1);
                Card minion = g.NewCard("48035"); minion.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(minion);
                g.W84OffWithHisHead();
                Check(!g.Minions.Contains(minion), "E9 48038 덱 소진 시 버린 더미 하수인 공개 없음");
            }
            {
                Game g = S47Game(ui, "ncrawler");
                g.Minions.Clear();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card t1 = g.NewCard("01124"); t1.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(t1);
                Card minion = g.NewCard("48035"); minion.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(minion);
                ui.Chooser = p => 0;
                g.W84OffWithHisHead();
                Check(g.Minions.Contains(minion), "E9 48038 정상 경로 하수인 찾아 공개");
            }

            // P1 사이클롭스 — 공격 라벨 이벤트 후반 피해(48007 밤프! 적)에도 +1
            {
                Game g = S47Game(ui, "ncrawler");
                g.W84CyclopsTargets.Add(g.Villain);
                Card bamf = g.NewCard("48006"); bamf.Zone = Zone.Play; bamf.Host = g.Villain;
                g.Villain.Attachments.Add(bamf);
                g.Hand.Clear();
                Card ev = S47Hand(g, "48007");
                S47Hand(g, "48023"); S47Hand(g, "48024");
                int hp = g.Villain.MaxHp - g.Villain.Damage;
                ui.Chooser = p => 0;
                bool ok = g.PlayCard(ev);
                Check(ok && hp - (g.Villain.MaxHp - g.Villain.Damage) == 8,
                    "P1 49015 48007 고른 대상 4+밤프! 후반 4=8",
                    "ok=" + ok + " dealt=" + (hp - (g.Villain.MaxHp - g.Villain.Damage)));
                // 비공격 직접 피해에는 붙지 않는다
                int hp2 = g.Villain.MaxHp - g.Villain.Damage;
                g.DealDamage(g.Villain, 1, false, "테스트");
                Check(hp2 - (g.Villain.MaxHp - g.Villain.Damage) == 1, "P1 비공격 피해 +1 없음");
            }

            // P2 자기 방울 vs 강인함 — 대신 효과는 강인함 먼저(기존 결정 유지)
            {
                Game g = S47Game(ui, "magneto");
                Card bubble = S47Play(g, "49006");
                g.AddStatus(g.Identity, Status.Tough, "강인함");
                g.DealDamage(g.Identity, 2, false, "테스트");
                Check(bubble.Damage == 0 && g.Identity.Damage == 0 && !g.Identity.Tough,
                    "P2 49006 강인함이 먼저 막아 방울 미적재");
                g.DealDamage(g.Identity, 2, false, "테스트");
                Check(bubble.Damage == 2 && g.Identity.Damage == 0, "P2 49006 강인함 없으면 방울 흡수");
            }

            // P3 Victory 0 파서 — 구간46 P4로 해소 확인
            Check(CardDatabase.Get("48020").HasVictory && CardDatabase.Get("48020").VictoryValue == 0,
                "P3 48020 승리 0 플래그");
            Check(CardDatabase.Get("49020").HasVictory && CardDatabase.Get("49020").VictoryValue == 0,
                "P3 49020 승리 0 플래그");

            // P4 로그 복사 특성 — 라운드 종료 즉시 제거
            {
                Game g = S47Game(ui, "ncrawler");
                Card rogue = S47Play(g, "48012");
                Card tripper = S47Play(g, "48002"); // [[신비]]
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == tripper);
                    return i >= 0 ? i : 0;
                };
                g.W84RogueAction(rogue);
                Check(g.HasTrait(rogue, "Mystic"), "P4 48012 특성 복사");
                g.W84EndOfRound();
                Check(!g.HasTrait(rogue, "Mystic"), "P4 48012 라운드 종료 즉시 특성 제거");
            }

            // P5 모이라 — 일상 형태([[뮤턴트]])에서만 플레이 가능(현행 확정)
            {
                Game g = S47Game(ui, "ncrawler");
                Card moira = g.NewCard("48022"); moira.Zone = Zone.Hand;
                Check(g.PlayBlockReason(moira) != null, "P5 48022 히어로 형태 차단");
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                Check(g.PlayBlockReason(moira) == null, "P5 48022 일상 형태 허용");
            }

            // A1 전자기 폭발 후보 — 능력 라벨 형태만, 인용 문맥 오탐 없음
            Check(Game.W84HasHeroActionOrResponseText(CardDatabase.Get("48029")),
                "A1 48029 Hero Response 라벨 인식");
            Check(!Game.W84HasHeroActionOrResponseText(CardDatabase.Get("48006")),
                "A1 48006 밤프! 부적격");
            Check(!Game.W84HasHeroActionOrResponseText(CardDatabase.Get("57076")),
                "A1 57076 인용 문구 오탐 없음");

            // A3 목을 쳐라! — 기절로 활성화가 취소되면 폴백이 뜬다
            {
                Game g = S47Game(ui, "ncrawler");
                Card minion = S47Minion(g, "48037");
                g.AddStatus(minion, Status.Stunned, "기절");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card found = g.NewCard("48035"); found.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(found);
                ui.Chooser = p => 0;
                g.W84OffWithHisHead();
                Check(g.Minions.Contains(found), "A3 48038 활성화 취소 시 폴백 하수인 공개");
            }

            // A2 금속 파편 — 빌런 단계 격파도 격파라 강인함(현행 확정)
            {
                Game g = S47Game(ui, "magneto");
                g.Villain.Damage = g.Villain.MaxHp - 5;
                ui.Chooser = p => 0;
                g.W84MetalShards();
                Check(g.Identity.Tough, "A2 49009 빌런 단계 격파 시 강인함");
            }

            // T/D 데이터 — 49011 덱 한도 표시 유지, 48033·49020 인당 위협 2
            {
                var d = CardDatabase.Get("49011");
                Check(d.DeckLimit == 2 && d.Res != null && d.Res.Count == 2,
                    "T2 49011 덱 한도 2·자원 2종 데이터");
                Game g = S47Game(ui, "ncrawler");
                Check(g.SideSchemeBaseThreat(g.NewCard("48033")) == 2, "T3 48033 시작 위협 인당 2(1P=2)");
                Check(g.SideSchemeBaseThreat(g.NewCard("49020")) == 2, "T3 49020 시작 위협 인당 2(1P=2)");
                Check(g.SideSchemeBaseThreat(g.NewCard("48028")) == 5, "T3 48028 시작 위협 고정 5");
            }
        }
    }
}
