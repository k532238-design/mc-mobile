using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.11 (Wave 8-4) — 주빌리 영웅 팩(코드 47) 검수 케이스.
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — Program.cs 등록은 중앙에서 한다.
    /// </summary>
    public static partial class Program
    {
        private static void V31611Wave84Jubilee(StubUi ui)
        {
            Section("v3.16.11 — 주빌리 영웅 팩 (코드 47)");

            string[] must =
            {
                "47001a", "47001b", "47002", "47003", "47004", "47005", "47006",
                "47007a", "47007b", "47007c", "47008a", "47008b", "47008c", "47009",
                "47010a", "47010b", "47010c", "47011", "47012", "47013", "47014",
                "47015", "47016", "47017", "47018", "47019", "47020", "47021",
                "47022", "47023", "47024", "47025", "47026", "47027", "47028",
                "47029", "47030", "47031", "47032", "47033", "47034",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "주빌리 카드 41면 등록", "없는 코드 " + missing);

            Check(CardDatabase.Get("47001a").Thw == 1 && CardDatabase.Get("47001a").Atk == 1 &&
                  CardDatabase.Get("47001a").Def == 2 && CardDatabase.Get("47001a").Hp == 9 &&
                  CardDatabase.Get("47001a").Hand == 5,
                "주빌리 히어로 1/1/2 · HP 9 · 손패 5");
            Check(CardDatabase.Get("47001b").Hand == 6 && CardDatabase.Get("47001b").Rec == 3,
                "주빌레이션 리 손패 6 · 회복 3");
            Check(CardDatabase.Get("47002").Cost == 4 && CardDatabase.Get("47002").Atk == 3 &&
                  CardDatabase.Get("47002").Hp == 4,
                "울버린 동료 비용 4 · 공격 3 · HP 4");
            Check(CardDatabase.Get("47003").BaseThreat == 2, "쇼핑 삼매경 시작 위협 2");
            Check(CardDatabase.Get("47016").BaseThreat == 3 && CardDatabase.Get("47016").VictoryValue == 0,
                "제너레이션 X 시작 위협 3 · 승리 0");
            Check(CardDatabase.Get("47024").Hp == 4 && CardDatabase.Get("47024").Atk == 1,
                "내니 HP 4 · 공격 1");
            Check(CardDatabase.Get("47025").Crisis, "말 안 듣는 아이들 위기 아이콘");
            Check(CardDatabase.Get("47032").Amplify == 1 && CardDatabase.Get("47033").Crisis,
                "함정 음모 아이콘(놀이의 집 증폭 · 거울의 방 위기)");
            Check(CardDatabase.Get("47030").Hp == 3 && CardDatabase.Get("47030").Atk == 2,
                "아케이드 HP 3 · 공격 2");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "jubilee");
            ui.Chooser = p => 0;
            Check(g.Deck.Count + g.Hand.Count == 40, "주빌리 프리콘 덱 40장",
                (g.Deck.Count + g.Hand.Count).ToString());

            // 지불한 서로 다른 자원 종류 수 — 만능도 한 종류다.
            var pay = new PaymentResult();
            pay.Used.Add(new ResourceOption { Type = "energy", Value = 1 });
            pay.Used.Add(new ResourceOption { Type = "mental", Value = 1 });
            pay.Used.Add(new ResourceOption { Type = "wild", Value = 1 });
            Check(Game.W84DistinctTypes(pay) == 3, "서로 다른 자원 종류 3(만능 포함)");

            // 다재다능 — 만능 1개는 한 종류로만 센다(셋 다 발동하지 않는다).
            g.Form = Form.Hero;
            g.RecalcIdentity();
            int villainHp = g.Villain.MaxHp - g.Villain.Damage;
            var wildPay = new PaymentResult();
            wildPay.Used.Add(new ResourceOption { Type = "wild", Value = 1 });
            ui.Chooser = p => 0;   // [physical] 선택
            g.W84Multitalented(wildPay);
            Check(g.Villain.MaxHp - g.Villain.Damage == villainHp - 2,
                "다재다능 만능 1개 = 고른 한 효과(피해 2)만");

            // 제너레이션 X — [[엑스맨]] 캐릭터 기본 저지 +1(히어로·동료).
            Card genx = g.NewCard("47016");
            genx.Zone = Zone.Play;
            g.SideSchemes.Add(genx);
            Check(g.W84ThwartBonus(genx, g.Identity) == 1, "제너레이션 X: 주빌리 기본 저지 +1");

            // 쇼핑 삼매경 — 히어로 저지로는 위협을 제거할 수 없다.
            Card shop = g.NewCard("47003");
            shop.Zone = Zone.Play;
            shop.Threat = 2;
            g.SideSchemes.Add(shop);
            g.RemoveThreat(shop, 1, "테스트", ThreatRemovalSource.HeroThwart);
            Check(shop.Threat == 2, "쇼핑 삼매경: 히어로 저지 위협 제거 차단");
            g.RemoveThreat(shop, 1, "쇼핑 삼매경", ThreatRemovalSource.Direct);
            Check(shop.Threat == 1, "쇼핑 삼매경: 일상 행동으로는 위협 제거");

            // 뜻밖의 콤비 — 팀업: 주빌리와 울버린이 모두 플레이에 있어야 한다.
            Check(DeckRules.TeamUpHeroMatches("jubilee", "47022") &&
                  DeckRules.TeamUpHeroMatches("wolverine", "47022") &&
                  !DeckRules.TeamUpHeroMatches("iceman", "47022"),
                "뜻밖의 콤비 팀업 덱 제한(주빌리·울버린)");
            Check(g.W63TeamUpPlayBlock(CardDatabase.Get("47022")) != null,
                "뜻밖의 콤비: 울버린 없으면 플레이 불가");
            PutPlay(g, "47002");
            Check(g.W63TeamUpPlayBlock(CardDatabase.Get("47022")) == null,
                "뜻밖의 콤비: 울버린 동료가 있으면 플레이 가능");

            // 체임버 — 혼란 상태인 적 공격 시 결과 피해 -1.
            Card chamber = g.NewCard("47011");
            g.Villain.Status |= Status.Confused;
            Check(g.W84AllyConseqReduction(chamber, g.Villain) == 1,
                "체임버: 혼란 적 공격 결과 피해 -1");
        }
        private static void V31611Wave84Magneto(StubUi ui)
        {
            Section("v3.16.11 — 매그니토 영웅 팩 (코드 49)");

            string[] must =
            {
                "49001a", "49001b", "49002", "49003", "49004", "49005", "49006",
                "49007", "49008", "49009", "49010", "49011", "49012", "49013",
                "49014", "49015", "49016", "49017", "49018", "49019", "49020",
                "49021", "49022", "49023", "49024", "49025", "49026", "49027",
                "49028", "49029", "49030", "49031", "49032", "49033", "49034",
                "49035", "49036", "49037", "49038", "49039", "49040", "49041",
                "49042",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "매그니토 카드 43면 등록", "없는 코드 " + missing);

            Check(CardDatabase.Get("49001a").Thw == 2 && CardDatabase.Get("49001a").Atk == 2 &&
                  CardDatabase.Get("49001a").Def == 2 && CardDatabase.Get("49001a").Hp == 10 &&
                  CardDatabase.Get("49001a").Hand == 5,
                "매그니토 히어로 2/2/2 · HP 10 · 손패 5");
            Check(CardDatabase.Get("49001b").Hand == 6 && CardDatabase.Get("49001b").Rec == 3 &&
                  CardDatabase.Get("49001b").Hp == 10,
                "에릭 렌셔 손패 6 · 회복 3 · HP 10");
            Check(CardDatabase.Get("49012").Cost == 4 && CardDatabase.Get("49012").Hp == 4 &&
                  CardDatabase.Get("49012").Thw == 2 && CardDatabase.Get("49012").Atk == 3,
                "M 동료 비용 4 · HP 4 · 저지 2 · 공격 3");
            Check(CardDatabase.Get("49020").BaseThreat == 2 && CardDatabase.Get("49020").VictoryValue == 0,
                "신병 모집 시작 위협 2(인당) · 승리 0");
            Check(CardDatabase.Get("49029").BaseThreat == 3 && CardDatabase.Get("49029").Amplify == 1,
                "뮤턴트 순교자 시작 위협 3(인당) · 증폭 1");
            Check(CardDatabase.Get("49041").BaseThreat == 4 && CardDatabase.Get("49041").Amplify == 1,
                "이너 서클 시작 위협 4 · 증폭 1");
            Check(CardDatabase.Module("hellfire") != null, "헬파이어 모듈러 등록");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "hellfire", "magneto");
            ui.Chooser = p => 0;
            Check(g.Deck.Count + g.Hand.Count == 40, "매그니토 프리콘 덱 40장",
                (g.Deck.Count + g.Hand.Count).ToString());
            // 신병 모집 연결 동료 4명은 셋업 때 따로 빼 둔다.
            Check(new[] { "49033", "49034", "49035", "49036" }
                    .All(code => g.SetAside.Any(c => c.Def != null && c.Def.Code == code)),
                "신병 모집 연결 동료 4명 셋업 분리");

            // 자기 방울 — 6점을 넘는 피해도 전부 흡수하고 버려진다.
            g.Form = Form.Hero;
            g.RecalcIdentity();
            PutPlay(g, "49006");
            int hpBefore = g.Identity.MaxHp - g.Identity.Damage;
            g.DealDamage(g.Identity, 8, false, "테스트");
            Check(g.Identity.MaxHp - g.Identity.Damage == hpBefore,
                "자기 방울: 피해 8점 전부 흡수(초과분 없음)");
            Check(!g.Play.Any(c => c.Def != null && c.Def.Code == "49006"),
                "자기 방울: 6점 이상 쌓이면 버려짐");

            // 망토 — 히어로 형태에서만 비행.
            PutPlay(g, "49005");
            Check(g.Aerial, "매그니토의 망토: 히어로 형태 비행");
            g.Form = Form.AlterEgo;
            g.RecalcIdentity();
            Check(!g.Aerial, "매그니토의 망토: 일상 형태에서는 비행 없음");

            // 능숙한 집중 — 플레이어별 할인, 턴 종료 만료.
            g.Form = Form.Hero;
            g.RecalcIdentity();
            Card deft = g.NewCard("49023");
            deft.Zone = Zone.Play;
            g.Play.Add(deft);
            g.W84DeftFocusAction(deft);
            Check(g.W84DeftFocusCostReduction(CardDatabase.Get("49009")) == 1,
                "능숙한 집중: 초능력 카드 비용 -1");
            Check(g.W84DeftFocusCostReduction(CardDatabase.Get("49012")) == 0,
                "능숙한 집중: 초능력이 아닌 카드에는 할인 없음");
            g.W84EndOfTurn(g.Active);
            Check(g.W84DeftFocusCostReduction(CardDatabase.Get("49009")) == 0,
                "능숙한 집중: 턴이 끝나면 할인 만료");

            // 사이클롭스 표적은 단계 종료에 풀린다.
            g.W84CyclopsTargets.Add(g.Villain);
            Check(g.W84EnemyDamageBonus(g.Villain) == 1, "사이클롭스: 표적 공격 피해 +1");
            g.W84EndOfPhase();
            Check(g.W84EnemyDamageBonus(g.Villain) == 0, "사이클롭스: 단계 종료에 표적 해제");
        }

        private static void V31611Wave84Nightcrawler(StubUi ui)
        {
            Section("v3.16.11 — 나이트크롤러 영웅 팩 (코드 48)");

            string[] must =
            {
                "48001a", "48001b", "48002", "48003", "48004", "48005", "48006",
                "48007", "48008", "48009", "48010", "48011", "48012", "48013",
                "48014", "48015", "48016", "48017", "48018", "48019", "48020",
                "48021", "48022", "48023", "48024", "48025", "48026", "48027",
                "48028", "48029", "48030", "48031", "48032", "48033", "48034",
                "48035", "48036", "48037", "48038",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "나이트크롤러 카드 39면 등록", "없는 코드 " + missing);

            Check(CardDatabase.Get("48001a").Thw == 2 && CardDatabase.Get("48001a").Atk == 1 &&
                  CardDatabase.Get("48001a").Def == 3 && CardDatabase.Get("48001a").Hp == 9 &&
                  CardDatabase.Get("48001a").Hand == 5,
                "나이트크롤러 히어로 2/1/3 · HP 9 · 손패 5");
            Check(CardDatabase.Get("48001b").Hand == 6 && CardDatabase.Get("48001b").Rec == 3,
                "커트 바그너 손패 6 · 회복 3");
            Check(CardDatabase.Get("48020").BaseThreat == 5 && CardDatabase.Get("48020").VictoryValue == 0,
                "어스토니싱 엑스맨 시작 위협 5 고정 · 승리 0");
            Check(CardDatabase.Get("48028").BaseThreat == 5, "유황 차원 시작 위협 5 고정");
            Check(CardDatabase.Module("crazy_gang") != null, "크레이지 갱 모듈러 등록");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "crazy_gang", "ncrawler");
            ui.Chooser = p => 0;
            Check(g.Deck.Count + g.Hand.Count == 40, "나이트크롤러 프리콘 덱 40장",
                (g.Deck.Count + g.Hand.Count).ToString());

            // 크레이지 갱 — 실물 기준 시작 위협 인당 2.
            Card gang = g.NewCard("48033");
            Check(g.SideSchemeBaseThreat(gang) == 2 * g.PlayerCount,
                "크레이지 갱 시작 위협 인당 2");

            // 커트의 예배당 — REC +1.
            int recBefore = g.HeroRec;
            PutPlay(g, "48003");
            Check(g.HeroRec == recBefore + 1, "커트의 예배당: 회복 +1");

            // 커틀러스 — 공격·방어·보복 +1, 제한 2장.
            g.Form = Form.Hero;
            g.RecalcIdentity();
            int atkBefore = g.HeroAtk;
            int defBefore = g.HeroDef_;
            PutPlay(g, "48004");
            Check(g.HeroAtk == atkBefore + 1 && g.HeroDef_ == defBefore + 1,
                "커틀러스: 공격·방어 +1");
            Check(g.W84RetaliateBonus(g.Identity) == 1, "커틀러스: 보복 1");
            Check(g.RestrictedInPlayCount == 2, "커틀러스: 제한 카드 2장으로 셈");

            // 붙잡는 꼬리 — 제한 한도는 조종자에게만 +1.
            PutPlay(g, "48005");
            Check(g.W84ExtraRestricted, "붙잡는 꼬리: 조종자 제한 한도 +1");

            // 밤프! — 장착된 적이 공격할 때 방어자로 설 수 있고, 아자젤에게는 장착 불가.
            Card bamf = g.NewCard("48006");
            bamf.Host = g.Villain;
            g.Villain.Attachments.Add(bamf);
            Check(g.W84CanOfferBamf(g.Villain), "밤프!: 장착된 빌런 공격에 방어 선언 가능");
            Card azazel = g.NewCard("48027");
            g.Minions.Add(azazel);
            Check(g.W84AttachBamfFromDeck(azazel, "테스트") == null, "아자젤: 업그레이드 장착 불가");

            // 아자젤의 검 — 장착된 적의 공격은 관통.
            Card sword = g.NewCard("48029");
            sword.Host = g.Villain;
            g.Villain.Attachments.Add(sword);
            Check(g.AttackHasPiercing(g.Villain), "아자젤의 검: 장착된 적 공격 관통");

            // 갬빗 — 아래 카드 종류와 무관하게 부스트 아이콘 수가 X.
            Card gambit = g.NewCard("48021");
            gambit.Zone = Zone.Play;
            g.Play.Add(gambit);
            Card under = g.NewCard("48030");
            under.Host = gambit;
            gambit.Attachments.Add(under);
            Check(g.AllyAtk(gambit) == CardDatabase.Get("48030").Boost &&
                  g.AllyThw(gambit) == CardDatabase.Get("48030").Boost,
                "갬빗: 아래 카드 부스트 아이콘 수가 공격·저지 X");

            // 뒷면 조우 카드 지급 — 즉시 공개하지 않는다.
            int facedownBefore = g.Active.FacedownEncounters.Count;
            Card dealt = g.NewCard("48027");
            g.W84DealFacedown(dealt, g.Active, "테스트");
            Check(g.Active.FacedownEncounters.Count == facedownBefore + 1 &&
                  !g.Minions.Contains(dealt),
                "뒷면 조우 카드로 지급(즉시 공개 없음)");
        }

    }
}
