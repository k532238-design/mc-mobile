using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 10 구간 F — 헤라클레스 영웅 팩(코드 59, 과업 덱·선물 덱).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·셋업·핵심 헬퍼만 확인한다.
    /// Program 등록: V31629Wave106(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave10_59_fragment.json이 cards.json에 병합되고
    ///       Wave106.cs 상단 공유 훅이 연결된 상태.
    /// </summary>
    public static partial class Program
    {
        private static void V31629Wave106(StubUi ui)
        {
            Section("Wave 10 구간 F — 헤라클레스 (코드 59)");

            // 46면 등록(59001a/b + 59002~59045)
            string[] must =
            {
                "59001a", "59001b", "59002", "59003", "59004", "59005", "59006", "59007",
                "59008", "59009", "59010", "59011", "59012", "59013", "59014", "59015",
                "59016", "59017", "59018", "59019", "59020", "59021", "59022", "59023",
                "59024", "59025", "59026", "59027", "59028", "59029", "59030", "59031",
                "59032", "59033", "59034", "59035", "59036", "59037", "59038", "59039",
                "59040", "59041", "59042", "59043", "59044", "59045",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 46, "헤라클레스 46면 등록",
                "없는 코드 " + missing);

            // 히어로/일상 수치(이미지 대조)
            var hero = CardDatabase.Get("59001a");
            Check(hero.Thw == 1 && hero.Atk == 3 && hero.Def == 2 &&
                  hero.Hp == 14 && hero.Hand == 4,
                "헤라클레스 히어로 저지1/공격3/방어2 · HP 14 · 손패 4");
            Check(CardDatabase.Get("59001b").Hand == 6 &&
                  CardDatabase.Get("59001b").Rec == 4 &&
                  CardDatabase.Get("59001b").Hp == 14,
                "헤라클레스 일상 손패 6 · 회복 4 · HP 14");
            Check(CardDatabase.Get("59005").Permanent &&
                  CardDatabase.Get("59006").Permanent &&
                  CardDatabase.Get("59007").Permanent &&
                  CardDatabase.Get("59007").Restricted,
                "선물 3장 영속 · 펠레우스의 검 제한");
            Check(CardDatabase.Get("59004").DefaultCounters == 3,
                "인류를 보호하라 = 과업 카운터 3");
            Check(CardDatabase.Get("59016").Temporary,
                "올림푸스의 사자 = 임시");

            // 동료 결과 피해(attack_cost/thwart_cost 대조)
            Check(CardDatabase.Get("59018").AtkConseq == 2 &&
                  CardDatabase.Get("59018").ThwConseq == 1,
                "데스크라이 결과 피해 공격2/저지1");
            Check(CardDatabase.Get("59019").AtkConseq == 1 &&
                  CardDatabase.Get("59019").ThwConseq == 2,
                "나모라 결과 피해 공격1/저지2");
            Check(CardDatabase.Get("59020").AtkConseq == 2 &&
                  CardDatabase.Get("59020").ThwConseq == 1,
                "토르 결과 피해 공격2/저지1");

            // 플레이어 부가 음모 시작 위협(이미지 대조: 인당)
            Check(CardDatabase.Get("59022").BaseThreat == 3 &&
                  !CardDatabase.Get("59022").BaseThreatFixed,
                "지원군 호출 시작 위협 3[per_hero]");
            Check(CardDatabase.Get("59028").BaseThreat == 2 &&
                  !CardDatabase.Get("59028").BaseThreatFixed,
                "위협 평가 시작 위협 2[per_hero]");

            // 네메시스·모듈러 수치(이미지 대조)
            Check(CardDatabase.Get("59036").Sch == 0 &&
                  CardDatabase.Get("59036").Atk == 3 &&
                  CardDatabase.Get("59036").Hp == 5 &&
                  CardDatabase.Get("59036").Boost == 2,
                "아레스 암약0/공격3 · HP 5 · 부스트 2");
            Check(CardDatabase.Get("59039").Atk == 2,
                "아레스의 도끼 공격력 +2");
            Check(CardDatabase.Get("59038").BaseThreat == 2 &&
                  CardDatabase.Get("59038").BaseThreatFixed &&
                  CardDatabase.Get("59038").Hazard == 1,
                "올림푸스의 불화 시작 위협 2 고정 · 위험 1");
            Check(CardDatabase.Get("59041").BaseThreat == 2 &&
                  CardDatabase.Get("59041").BaseThreatFixed &&
                  CardDatabase.Get("59041").Hazard == 1,
                "만인 대 만인 시작 위협 2 고정 · 위험 1");
            Check(CardDatabase.Get("59045").BaseThreat == 3 &&
                  CardDatabase.Get("59045").Crisis,
                "떠도는 폭도들 시작 위협 3 고정 · 위기");

            // 확정 번역명
            Check(CardDatabase.Get("59002").Ko == "히드라를 처치하라" &&
                  CardDatabase.Get("59024").Ko == "\"내 복수를 해줘!\"" &&
                  CardDatabase.Get("59032").Ko == "어벤져스 본부" &&
                  CardDatabase.Get("59041").Ko == "만인 대 만인",
                "확정 번역명(히드라를 처치하라·내 복수를 해줘·어벤져스 본부·만인 대 만인)");

            // 영웅 덱·프리콘
            HeroDeckInfo hd = CardDatabase.HeroDeck("hercules");
            Check(hd != null && hd.Obligation == "59035" &&
                  hd.NemesisMinion == "59036" && hd.NemesisScheme == "59038",
                "영웅 덱 = 의무 59035 · 네메시스 59036/59038");
            Check(CardDatabase.DeckCards("hercules-leadership").Count == 40,
                "프리콘 40장",
                CardDatabase.DeckCards("hercules-leadership").Count.ToString());

            // 셋업 — 과업 덱·선물 덱 각 3장
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hercules");
            ui.Chooser = p => 0;
            g.W106HeroSetup(g.Active);   // 셋업 훅이 이미 돌았으면 멱등
            Check(g.W106LaborDeck(g.Active).Count == 3, "셋업: 과업 덱 3장",
                g.W106LaborDeck(g.Active).Count.ToString());
            Check(g.W106GiftDeck(g.Active).Count == 3, "셋업: 선물 덱 3장",
                g.W106GiftDeck(g.Active).Count.ToString());
            Check(g.W106LaborInPlay(g.Active) == null,
                "셋업: 시작 시 과업을 공개하지 않음");

            // 과업 공개 — 인류를 보호하라를 맨 위에 두고 일상 행동으로 공개
            var laborDeck = g.W106LaborDeck(g.Active);
            Card protect = laborDeck.First(c => c.Def.Code == "59004");
            laborDeck.Remove(protect);
            laborDeck.Insert(0, protect);
            g.Form = Form.AlterEgo;
            g.W106RevealLabor(g.Active);
            Card labor = g.W106LaborInPlay(g.Active);
            Check(labor != null && labor.Def.Code == "59004" && labor.Counters == 3,
                "과업 공개: 인류를 보호하라 · 과업 카운터 3");
            Check(g.Play.Any(c => c.Def.Code == "59008"),
                "인류를 보호하라: 아마데우스 조를 찾아 플레이 영역에 놓음");
            Check(g.W106LaborDeck(g.Active).Count == 2, "과업 공개 뒤 과업 덱 2장");

            // 과업 완료 → 속죄: 선물 등장 + 드로우 4 + 준비(일상 전환은 거절)
            g.Form = Form.Hero;
            g.Identity.Exhausted = true;
            int handBefore = g.Hand.Count;
            ui.Chooser = p => p.Message != null && p.Message.Contains("일상") ? -1 : 0;
            g.W106CompleteLabor(labor);
            Check(g.VictoryDisplay.Contains(labor), "과업 완료: 승리 영역행");
            Check(g.W106GiftDeck(g.Active).Count == 2, "속죄: 선물 덱 2장 남음");
            Check(g.W106GiftCount(g.Active) == 1, "속죄: 선물 1장 플레이 영역");
            Check(!g.Identity.Exhausted, "속죄: 헤라클레스 준비");
            Check(g.Hand.Count == handBefore + 4, "선물 등장: 카드 4장 드로우",
                g.Hand.Count + " vs " + (handBefore + 4));
            Check(g.W106CostReduction(CardDatabase.Get("59009")) == 1,
                "전투의 선물: 선물 1장만큼 비용 -1");

            // 아테나에게 호소 — 선물 수 세기만 0, 상시 보너스는 유지
            Card obligation = g.NewCard("59035");
            obligation.Owner = g.Active;
            obligation.Zone = Zone.Play;
            g.Play.Add(obligation);
            Check(g.W106GiftCount(g.Active) == 0,
                "아테나에게 호소: 선물 수 0으로 취급");
            Check(g.W106HeroHpBonus() > 0,
                "아테나에게 호소: 선물 체력 보너스는 유지");
            g.Play.Remove(obligation);

            // 과업 이탈(승리 영역행 아님) → 과업 덱 맨 아래
            Card stray = g.NewCard("59002");
            stray.Owner = g.Active;
            stray.Zone = Zone.Play;
            int laborBefore = g.W106LaborDeck(g.Active).Count;
            Check(g.W106TryDiscardLabor(stray) &&
                  g.W106LaborDeck(g.Active).Count == laborBefore + 1 &&
                  g.W106LaborDeck(g.Active)[g.W106LaborDeck(g.Active).Count - 1] == stray,
                "과업 이탈: 과업 덱 맨 아래로 복귀");

            // 나모라 체력 보정 — 다른 동료마다 +1
            Card namora = g.NewCard("59019");
            namora.Owner = g.Active;
            namora.Zone = Zone.Play;
            g.Play.Add(namora);
            Check(g.W106AllyHpBonus(namora) >= 1,
                "나모라: 다른 동료마다 체력 +1",
                g.W106AllyHpBonus(namora).ToString());
            g.Play.Remove(namora);

            // 만인 대 만인 — 격파 시 따로 빼 두고, 다시 찾아 공개
            ui.Chooser = p => 0;
            Card all = g.NewCard("59041");
            all.Zone = Zone.Play;
            all.Threat = 0;
            g.SideSchemes.Add(all);
            g.W106SideSchemeDefeat(all);
            Check(!g.SideSchemes.Contains(all) && g.SetAside.Contains(all),
                "만인 대 만인: 격파 시 따로 빼 둠");
            g.W106FindAllVersusAll("테스트");
            Check(g.SideSchemes.Contains(all),
                "만인 대 만인: 따로 빼 둔 곳에서 찾아 공개");
            Check(all.Threat == 4,
                "만인 대 만인: 시작 위협 2 + 방해 2[per_hero](1인)",
                all.Threat.ToString());
        }
    }
}
