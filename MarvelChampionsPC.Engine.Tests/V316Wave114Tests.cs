using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// Wave 11 구간 D — 제시카 존스 영웅 팩(코드 61).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·셋업·핵심 헬퍼만 확인한다.
    /// Program 등록: V316Wave114(ui); 한 줄 추가 필요(중앙 병합 담당).
    /// 전제: tools/wave11_61_fragment.json이 cards.json에 병합되고
    ///       Wave114.cs 상단 공유 훅이 연결된 상태.
    /// </summary>
    public static partial class Program
    {
        private static void V316Wave114(StubUi ui)
        {
            Section("Wave 11 구간 D — 제시카 존스 (코드 61)");

            // 43면 등록(61001a/b + 61002~61032 + 61033a/b/c + 61034~61040)
            string[] must =
            {
                "61001a", "61001b", "61002", "61003", "61004", "61005", "61006", "61007",
                "61008", "61009", "61010", "61011", "61012", "61013", "61014", "61015",
                "61016", "61017", "61018", "61019", "61020", "61021", "61022", "61023",
                "61024", "61025", "61026", "61027", "61028", "61029", "61030", "61031",
                "61032", "61033a", "61033b", "61033c", "61034", "61035", "61036",
                "61037", "61038", "61039", "61040",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0 && must.Length == 43, "제시카 존스 43면 등록", "없는 코드 " + missing);

            // 히어로/일상 수치(이미지 대조)
            var hero = CardDatabase.Get("61001a");
            Check(hero.Thw == 3 && hero.Atk == 2 && hero.Def == 1 && hero.Hp == 11 && hero.Hand == 5,
                "제시카 존스 히어로 저지3/공격2/방어1 · HP 11 · 손패 5");
            Check(CardDatabase.Get("61001b").Hand == 6 && CardDatabase.Get("61001b").Rec == 4,
                "제시카 존스 일상 손패 6 · 회복 4");
            Check(CardDatabase.Get("61002").Permanent, "앨리어스 탐정사무소 = 영속");
            Check(CardDatabase.Get("61034").Res.Count == 0 &&
                  CardDatabase.Get("61036").Res.Count == 0 &&
                  CardDatabase.Get("61037").Res.Count == 0,
                "타고난 3종 = 자원 아이콘 없음(이미지 대조)");

            // 동료 결과 피해(attack_cost/thwart_cost 대조)
            Check(CardDatabase.Get("61003").ThwConseq == 2 && CardDatabase.Get("61003").AtkConseq == 2,
                "루크 케이지 결과 피해 저지2/공격2");
            Check(CardDatabase.Get("61015").ThwConseq == 1 && CardDatabase.Get("61015").AtkConseq == 2,
                "캡틴 마블 결과 피해 저지1/공격2");
            Check(CardDatabase.Get("61025").Traits.Contains("Martial Artist") &&
                  CardDatabase.Get("61038").Traits.Contains("Martial Artist"),
                "헬캣·에코 = 무술가 특성");

            // 플레이어 부가 음모 시작 위협(이미지 인당 아이콘 대조)
            Check(CardDatabase.Get("61007").BaseThreat == 6, "조각 모음 시작 위협 고정 6");
            Check(CardDatabase.Get("61020").BaseThreat == 4, "끝까지 추적하기 시작 위협 4[per_hero]");
            Check(CardDatabase.Get("61021").BaseThreat == 3, "함정 설치 시작 위협 3[per_hero]");
            Check(CardDatabase.Get("61028").BaseThreat == 3, "두 번째 기회 시작 위협 3[per_hero]");
            Check(CardDatabase.Get("61029").BaseThreat == 3, "우리 도시를 지켜라 시작 위협 고정 3 + 방해 1[per_hero]");
            Check(CardDatabase.Get("61039").BaseThreat == 3, "잠적 시작 위협 3[per_hero]");

            // 네메시스 수치
            Check(CardDatabase.Get("61031").Hp == 6 && CardDatabase.Get("61031").Boost == 3,
                "퍼플 맨 HP 6 · 부스트 3 (암약/공격은 ★동적)");
            Check(CardDatabase.Get("61032").BaseThreat == 2 && CardDatabase.Get("61032").Boost == 1,
                "불굴의 의지 시작 위협 고정 2 + 방해 3[per_hero] · 부스트 1");
            Check(CardDatabase.Get("61030").Boost == 2 &&
                  CardDatabase.Get("61033a").Boost == 2 &&
                  CardDatabase.Get("61033b").Boost == 2 &&
                  CardDatabase.Get("61033c").Boost == 2,
                "워라밸·암시 3종 부스트 2");
            Check(CardDatabase.Get("61033a").DefaultCounters == 3,
                "암시 = 페로몬 카운터 3");

            // 확정 번역명
            Check(CardDatabase.Get("61001a").Ko == "제시카 존스" &&
                  CardDatabase.Get("61002").Ko == "앨리어스 탐정사무소" &&
                  CardDatabase.Get("61007").Ko == "조각 모음" &&
                  CardDatabase.Get("61023").Ko == "갈고리 발사기" &&
                  CardDatabase.Get("61030").Ko == "워라밸" &&
                  CardDatabase.Get("61036").Ko == "타고난 통찰",
                "확정 번역명(제시카 존스·앨리어스 탐정사무소·조각 모음·갈고리 발사기·워라밸·타고난 통찰)");

            // 영웅 덱·프리콘
            HeroDeckInfo hd = CardDatabase.HeroDeck("jessica-jones");
            Check(hd != null && hd.Obligation == "61030" && hd.NemesisMinion == "61031" &&
                  hd.NemesisScheme == "61032", "영웅 덱 = 의무 61030 · 네메시스 61031/61032");
            Check(CardDatabase.DeckCards("jessica-jones-justice").Count == 40,
                "프리콘 40장", CardDatabase.DeckCards("jessica-jones-justice").Count.ToString());

            // 셋업 — 앨리어스 탐정사무소가 플레이 영역에 놓인다
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "jessica-jones");
            ui.Chooser = p => -1;
            Check(g.W114Alias(g.Active) != null, "셋업: 앨리어스 탐정사무소 플레이 영역");
            Check(g.Deck.Count + g.Hand.Count == 40, "셋업 덱+손패 40장",
                (g.Deck.Count + g.Hand.Count).ToString());

            // 증거 카운터 — 놓고 제거하기, 돌파 반응(준비 + 덱에 섞기)
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            g.W114AfterBasicPower(g.Active);
            Check(g.W114Evidence(g.Active) == 1, "증거 수집: 기본 능력 뒤 증거 1개");
            Card breakthrough = g.NewCard("61005");
            g.Hand.Add(breakthrough);
            g.Identity.Exhausted = true;
            g.W114PlaceEvidence(g.Active, 1, "테스트");
            Check(g.W114Evidence(g.Active) == 2, "증거 카운터 누적 2개");
            Check(!g.Identity.Exhausted && !g.Hand.Contains(breakthrough) &&
                  g.Deck.Contains(breakthrough),
                "돌파: 아이덴티티 준비 + 덱에 섞기");
            Check(g.W114RemoveEvidence(g.Active, 2, "테스트") &&
                  g.W114Evidence(g.Active) == 0,
                "증거 카운터 제거");
            Check(!g.W114RemoveEvidence(g.Active, 1, "테스트"),
                "증거 부족 시 제거 실패");

            // 수치 보정 — 타고난 3종 · 가죽 재킷
            Card aggression = g.NewCard("61034");
            Card perception = g.NewCard("61036");
            Card jacket = g.NewCard("61011");
            g.Play.Add(aggression);
            g.Play.Add(perception);
            g.Play.Add(jacket);
            Check(g.W114HeroAtkBonus(g.Active) == 1 && g.W114HeroThwBonus(g.Active) == 1 &&
                  g.W114HeroDefBonus(g.Active) == 2,
                "타고난 공격성 공격+1 · 타고난 통찰 저지+1 · 가죽 재킷 방어+2");
            g.Play.Remove(aggression);
            g.Play.Remove(perception);
            g.Play.Remove(jacket);

            // 퍼플 맨 동적 수치 — 히어로 저지 3이 최고면 암약 3
            Card purple = g.NewCard("61031");
            g.Minions.Add(purple);
            Check(g.W114MinionSchBonus(purple) >= 3, "퍼플 맨 암약 = 캐릭터 중 최고 저지/암약",
                g.W114MinionSchBonus(purple).ToString());
            Check(g.W114MinionAtkBonus(purple) >= 2, "퍼플 맨 공격 = 캐릭터 중 최고 공격",
                g.W114MinionAtkBonus(purple).ToString());
            g.Minions.Remove(purple);

            // 워라밸 — 의무 해결과 형태 변경 추가 비용
            Card obligation = g.NewCard("61030");
            Check(g.W114ResolveObligation(obligation) && g.Play.Contains(obligation),
                "워라밸: 제시카 존스 플레이어에게 감");
            int handBefore = g.Hand.Count;
            ui.Chooser = p => 0;
            Check(g.W114PayFormChangeCost() && g.Hand.Count == handBefore - 1,
                "워라밸: 형태 변경 추가 비용 손패 1장 버리기");
            g.Play.Remove(obligation);

            // 암시 — 페로몬 카운터와 불굴의 의지 추가 카운터
            Card suggestion = g.NewCard("61033a");
            Check(g.W114ResolveObligation(suggestion) && suggestion.Counters == 3,
                "암시 (에너지): 페로몬 카운터 3개로 들어옴");
            Card will = g.NewCard("61032");
            g.SideSchemes.Add(will);
            g.W114SideSchemeEnter(will, true);
            Check(suggestion.Counters == 5, "불굴의 의지: 암시에 페로몬 카운터 2개 추가");
            Card suggestion2 = g.NewCard("61033b");
            g.W114ResolveObligation(suggestion2);
            Check(suggestion2.Counters == 5,
                "불굴의 의지 강제 반응: 새로 들어온 암시에 카운터 2개 추가");
            g.SideSchemes.Remove(will);
            g.Play.Remove(suggestion);
            g.Play.Remove(suggestion2);

            // 끝까지 추적하기 — 빌런 단계 건너뛰기와 피해 불가 해제 순서
            g.W114SkipNextVillainPhase = true;
            g.W114VillainImmune = true;
            Check(g.W114VillainDamageImmune(g.Villain), "끝까지 추적하기: 빌런 피해 불가");
            Check(g.W114VillainPhaseStart() && g.W114VillainImmune,
                "끝까지 추적하기: 빌런 단계 건너뛰기(피해 불가는 유지)");
            Check(!g.W114VillainPhaseStart() && !g.W114VillainImmune,
                "끝까지 추적하기: 건너뛰지 않은 단계 시작에 피해 불가 해제");

            // 플레이 제한 — 반응 전용·전제 조건
            Check(g.W114PlayBlock(g.NewCard("61005")) != null, "돌파: 반응 전용 제한");
            Check(g.W114PlayBlock(g.NewCard("61018")) != null, "법을 집행하다: 반응 전용 제한");
            Check(g.W114PlayBlock(g.NewCard("61029")) == null,
                "우리 도시를 지켜라: 제시카는 디펜더 전제 조건 충족");
            // 깨지지 않는 유대 — 루크 케이지가 플레이 영역에 없으면 막히고, 있으면 열린다.
            Check(g.W114PlayBlock(g.NewCard("61027")) != null,
                "깨지지 않는 유대: 루크 케이지 없으면 팀업 조건으로 차단");
            Card lukeAlly = g.NewCard("61003");
            lukeAlly.Zone = Zone.Play;
            lukeAlly.Owner = g.Active;
            g.Play.Add(lukeAlly);
            Check(g.W114PlayBlock(g.NewCard("61027")) == null,
                "깨지지 않는 유대: 제시카·루크 모두 플레이 영역이면 사용 가능");
            g.Play.Remove(lukeAlly);
        }
    }
}
