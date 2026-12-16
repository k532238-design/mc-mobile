using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.3 (Wave 7-4) — X-23 · 데드풀 영웅 팩 · 'Pool 성향 · 드레드풀.
    ///
    /// 확인하는 것(단언만 추가 — 실행은 사용자 몫, 12-10 고정 규칙):
    ///  1. 100면 카드 데이터(유형·세트·성향·수치·수량·영속·제한·플레이어당 비용)와 확정 카드명.
    ///  2. 영웅 덱 2종(X-23/공격 40 · 데드풀/'Pool 40) · 네메시스 · 해금(43/44 prefix · Wave 7 보상).
    ///  3. X-23 — 셋업 발톱(영속) · 피해를 받으면 준비(단계당 1회) · 발톱 행동 · 허니 배저 준비.
    ///  4. 데드풀 — 패배 대신 체력 1 · 일상 · 가속 토큰 / Git Gud.
    ///  5. 'Pool 성향 — 셋업의 무한 데드풀들의 위기 · 드레드풀 따로 빼기 · 동료 결과 피해 없음.
    ///  6. Pool 아이콘 수(crisis + acceleration + amplify + hazard)와 44024 의 네 아이콘.
    ///  7. 플레이어 부가 음모 4면(붙잡아 두기 · 특수 훈련 · 병력 결집 · 위험하게 살아라)과 돌격(43018·43020).
    /// </summary>
    public static partial class Program
    {
        private static void V3163Wave74(StubUi ui)
        {
            Section("v3.16.3 — X-23 · 데드풀 영웅 팩 (Wave 7-4)");

            // ① 데이터 — 100면
            string[] must =
            {
                "43001a", "43001b", "43002", "43003", "43004", "43005", "43006", "43007",
                "43008", "43009", "43010", "43011", "43012", "43013", "43014", "43015",
                "43016", "43017", "43018", "43019", "43020", "43021", "43022", "43023",
                "43024", "43025", "43026", "43027", "43028", "43029", "43030", "43031",
                "43032", "43033", "43034", "43035", "43036", "43037", "43038", "43039",
                "43040",
                "44001a", "44001b", "44002", "44003", "44004", "44005", "44006", "44007",
                "44008", "44009", "44010", "44011", "44012", "44013", "44014", "44015",
                "44016", "44017", "44018", "44019", "44020", "44021", "44022", "44023",
                "44024", "44025", "44026", "44027", "44028", "44029", "44030", "44031",
                "44032", "44033", "44034", "44035", "44036", "44037", "44038", "44039",
                "44040", "44041", "44042", "44043", "44044", "44045", "44046", "44047",
                "44048", "44049", "44050", "44051", "44052", "44053", "44054", "44055",
                "44056", "44057", "44058",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "Wave 7-4 카드 100면 등록", "없는 코드 " + missing);

            Check(CardDatabase.Get("43001a").Ko == "X-23" && CardDatabase.Get("43001b").Ko == "로라 키니",
                "X-23 / 로라 키니 이름(확정 번역)");
            Check(CardDatabase.Get("43002").Ko == "X-23의 발톱" && CardDatabase.Get("43003").Ko == "허니 배저",
                "발톱 · 허니 배저 이름");
            Check(CardDatabase.Get("44001a").Ko == "데드풀" && CardDatabase.Get("44001b").Ko == "웨이드 윌슨",
                "데드풀 / 웨이드 윌슨 이름");
            Check(CardDatabase.Get("44041").Ko == "'풀'화" && CardDatabase.Get("44023").Ko == "'풀' 점검" &&
                  CardDatabase.Get("44028").Ko == "Git Gud",
                "'Pool 표기 확정 — '풀'화 · '풀' 점검 · Git Gud");

            Check(CardDatabase.Get("43001a").Atk == 1 && CardDatabase.Get("43001a").Thw == 2 &&
                  CardDatabase.Get("43001a").Def == 2 && CardDatabase.Get("43001a").Hp == 10 &&
                  CardDatabase.Get("43001a").Hand == 5,
                "X-23 히어로 1/2/2 · HP 10 · 손패 5");
            Check(CardDatabase.Get("43001b").Hand == 6 && CardDatabase.Get("43001b").Rec == 6,
                "로라 키니 손패 6 · 회복 6");
            Check(CardDatabase.Get("44001a").Atk == 2 && CardDatabase.Get("44001a").Thw == 2 &&
                  CardDatabase.Get("44001a").Def == 1 && CardDatabase.Get("44001a").Hp == 9,
                "데드풀 히어로 2/2/1 · HP 9");
            Check(CardDatabase.Get("44001b").Hand == 6 && CardDatabase.Get("44001b").Rec == 8,
                "웨이드 윌슨 손패 6 · 회복 8");
            Check(CardDatabase.Get("43002").Permanent && CardDatabase.Get("43002").Unique,
                "X-23의 발톱 = 영속");
            Check(CardDatabase.Get("44010").Restricted && CardDatabase.Get("44052").Restricted &&
                  CardDatabase.Get("44055").Restricted,
                "제한: 카타나 · 바주카 · 레이저 소드");
            Check(CardDatabase.Get("44046").CostPerHero && CardDatabase.Get("44046").Cost == 3,
                "쉬는 시간 = 플레이어당 비용 3");
            Check(CardDatabase.Get("44024").Faction == Faction.Pool &&
                  CardDatabase.Get("44024").Crisis && CardDatabase.Get("44024").Accel == 1 &&
                  CardDatabase.Get("44024").Amplify == 1 && CardDatabase.Get("44024").Hazard == 1,
                "위험하게 살아라 = 위기·가속·증폭·수렁 네 아이콘");
            Check(CardDatabase.Get("43018").Kind == CardType.PlayerSideScheme &&
                  CardDatabase.Get("43021").Kind == CardType.PlayerSideScheme &&
                  CardDatabase.Get("43039").Kind == CardType.PlayerSideScheme &&
                  CardDatabase.Get("44024").Kind == CardType.PlayerSideScheme,
                "플레이어 부가 음모 4면");
            Check(CardDatabase.Get("44013").Faction == Faction.Pool && CardDatabase.Get("44013").Accel == 1 &&
                  CardDatabase.Get("44014").Amplify == 1,
                "'Pool 동료의 가속·증폭 아이콘");
            Check(CardDatabase.Get("44031").Kind == CardType.Event && CardDatabase.Get("44031").Text.Contains("팀업"),
                "프레너미 = 팀업(케이블·데드풀)");

            // ② 영웅 덱 · 해금
            Check(CardDatabase.HeroDeck("x23") != null && CardDatabase.HeroDeck("x23").Faction == "공격",
                "X-23 영웅 덱 성향 공격");
            Check(CardDatabase.HeroDeck("deadpool") != null && CardDatabase.HeroDeck("deadpool").Faction == "Pool",
                "데드풀 영웅 덱 성향 'Pool");
            var x23Deck = new DeckDefinition { HeroKey = "x23" };
            Check(x23Deck.SignatureTotal == 15, "X-23 고유 카드 15장(발톱 제외)", x23Deck.SignatureTotal.ToString());
            var dpDeck = new DeckDefinition { HeroKey = "deadpool" };
            Check(dpDeck.SignatureTotal == 15, "데드풀 고유 카드 15장", dpDeck.SignatureTotal.ToString());
            Check(Progress.HeroKeysInPack("x23").Contains("x23") && Progress.HeroKeysInPack("deadpool").Contains("deadpool"),
                "Wave 7 보상 후보에 X-23·데드풀");
            Check(Progress.Wave7ScenarioKeys.Contains("morlock_siege") && Progress.Wave7ScenarioKeys.Contains("stryfe"),
                "Wave 7 보상 시나리오 = 넥스트 에볼루션 5종");

            // ③ X-23 — 셋업 · 발톱 · 준비 반응
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "x23");
            ui.Chooser = p => 0;
            Check(g.Play.Any(c => c.Def != null && c.Def.Code == "43002"), "셋업: X-23의 발톱이 플레이 영역에");
            Check(g.SetAside.Count(c => c.Def != null && (c.Def.Code == "43034" || c.Def.Code == "43035" ||
                                                          c.Def.Code == "43036" || c.Def.Code == "43037")) == 4,
                "연결: 전문화 4장 따로 빼 두기");

            g.Form = Form.Hero;
            g.RecalcIdentity();
            Card claws = g.Play.First(c => c.Def != null && c.Def.Code == "43002");
            int atkBefore = g.HeroAtk;
            g.W74ClawsAction(claws);
            Check(claws.Exhausted, "발톱 행동: 발톱 소진");
            Check(g.HeroAtk == atkBefore + 2, "발톱 행동: 라운드 동안 공격 +2", $"{atkBefore} → {g.HeroAtk}");

            g.Identity.Exhausted = true;
            g.W74X23ReadyUsedThisPhase = false;
            g.DealDamage(g.Identity, 1, false, "테스트");
            Check(!g.Identity.Exhausted, "살아 있는 무기: 피해를 받으면 X-23 준비");
            Check(g.W74X23ReadyUsedThisPhase, "살아 있는 무기: 단계당 1회 사용 표시");

            Card badger = g.NewCard("43003");
            badger.Zone = Zone.Play;
            g.Play.Add(badger);
            g.Identity.Exhausted = true;
            g.DealDamage(badger, 1, false, "테스트");
            Check(!g.Identity.Exhausted, "허니 배저: 피해를 받으면 X-23 준비");

            // 아다만티움 도금 — 체력 +2 · 보복 1 · 기본 공격 관통
            Card lacing = g.NewCard("43009");
            lacing.Zone = Zone.Play;
            g.Play.Add(lacing);
            g.RecalcIdentity();
            Check(g.Identity.MaxHp >= CardDatabase.Get("43001a").Hp + 2 && g.HeroRetaliate >= 1 && g.W74BasicAttackPiercing,
                "아다만티움 도금: 체력 +2 · 보복 1 · 기본 공격 관통", g.Identity.MaxHp.ToString());

            // ④ 데드풀 — 패배 대신
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool");
            ui.Chooser = p => 0;
            g.Form = Form.Hero;
            g.RecalcIdentity();
            int accelBefore = g.MainAccel;
            g.Identity.Damage = g.Identity.MaxHp;
            g.W74TrySurviveDefeat();
            Check(g.Form == Form.AlterEgo, "재생하는 타락한 놈: 일상 형태로");
            Check(g.Identity.Damage == g.Identity.MaxHp - 1, "재생하는 타락한 놈: 체력 1");
            Check(g.MainAccel == accelBefore + 1, "재생하는 타락한 놈: 메인 음모에 가속 토큰 1");

            // Git Gud — 어떤 영웅이든
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            ui.Chooser = p => 0;
            g.Form = Form.Hero;
            g.RecalcIdentity();
            Card git = g.NewCard("44028");
            git.Zone = Zone.Play;
            g.Play.Add(git);
            g.Identity.Damage = g.Identity.MaxHp;
            g.W74TrySurviveDefeat();
            Check(g.Form == Form.AlterEgo && !g.Play.Contains(git), "Git Gud: 일상 형태 · 카드를 게임에서 제거");
            Check(g.Identity.Damage == g.Identity.MaxHp - 1, "Git Gud: 체력 1");

            // ⑤ 'Pool 성향 — 셋업 · 동료 결과 피해 · 아이콘 수
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "deadpool");
            ui.Chooser = p => 0;
            Check(g.W74PoolAspectInUse(), "'Pool 성향 덱 감지");
            Check(g.EncounterDeck.Any(c => c.Def != null && c.Def.Code == "44037") ||
                  g.SetAside.Any(c => c.Def != null && c.Def.Code == "44037"),
                "'Pool 셋업: 무한 데드풀들의 위기 조우 덱에");
            Check(g.SetAside.Any(c => c.Def != null && c.Def.Code == "44038") &&
                  g.SetAside.Any(c => c.Def != null && c.Def.Code == "44039"),
                "'Pool 셋업: 드레드풀 세트 따로 빼기");
            Card dogpool = g.NewCard("44013");
            Check(g.W74NoConsequentialDamage(dogpool), "'Pool 동료는 결과 피해 없음");

            Card live = g.NewCard("44024");
            live.Zone = Zone.Play;
            g.SideSchemes.Add(live);
            Check(g.W74IconCount >= 4, "Pool 아이콘 수 = 위기+가속+증폭+수렁", g.W74IconCount.ToString());

            // ⑥ 돌격(Assault) — 붙잡아 두기 · 정면 돌파
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "x23");
            ui.Chooser = p => 0;
            Card keep = g.NewCard("43018");
            keep.Zone = Zone.Play;
            keep.Threat = 3;
            g.SideSchemes.Add(keep);
            Check(g.W74SchemeHasAssault(keep), "붙잡아 두기 = 돌격");
            Card other = g.NewCard("40084");
            other.Zone = Zone.Play;
            g.SideSchemes.Add(other);
            Card direct = g.NewCard("43020");
            direct.Zone = Zone.Play;
            direct.Host = other;
            other.Attachments.Add(direct);
            Check(g.W74SchemeHasAssault(other), "정면 돌파: 장착된 음모가 돌격을 얻는다");

            // ⑦ 찔린 상처 · 드레드풀 · 메타 살의
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "x23");
            ui.Chooser = p => 0;
            Check(!g.W74AttackedThisTurn(g.Villain), "찔린 상처: 공격 기록 전에는 대상이 아니다");
            g.W74RecordAttacked(g.Villain);
            Check(g.W74AttackedThisTurn(g.Villain), "찔린 상처: 공격한 적 기록");
            Card wound = g.NewCard("43012");
            wound.Zone = Zone.Play;
            wound.Host = g.Villain;
            g.Villain.Attachments.Add(wound);
            Check(g.W74EnemyAtkPenalty(g.Villain) == 1, "찔린 상처: 장착된 적 공격 -1");
        }
    }
}
