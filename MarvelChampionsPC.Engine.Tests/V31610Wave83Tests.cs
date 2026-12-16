using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.10 (Wave 8-3) — 에이지 오브 아포칼립스 시나리오 5종 · 스탠다드 III · 캠페인.
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 여기서는 데이터 등록·수치·정적 판정만 확인한다.
    /// </summary>
    public static partial class Program
    {
        private static void V31610Wave83(StubUi ui)
        {
            Section("v3.16.10 — 에이지 오브 아포칼립스 시나리오 · 스탠다드 III · 캠페인");

            // 등록 — 시나리오 5종의 카드가 모두 cards.json 에 있다.
            string[] must =
            {
                "45059", "45060", "45061", "45062a", "45062b", "45063", "45064", "45065", "45066", "45067", "45068",
                "45069", "45070", "45071", "45072", "45073", "45074",
                "45075a", "45075b", "45076", "45077", "45078", "45079", "45080",
                "45081a", "45081b", "45082a", "45082b", "45083a", "45083b", "45084a", "45084b",
                "45085a", "45085b", "45086", "45087", "45088", "45089", "45090", "45091", "45092", "45093",
                "45094", "45095", "45096", "45097", "45098", "45099", "45100",
                "45101a", "45101b", "45102a", "45102b", "45103a", "45103b", "45104a", "45105a", "45105b",
                "45104b", "45106", "45107", "45108", "45109", "45110", "45111",
                "45112", "45113", "45114", "45115", "45116", "45117",
                "45118", "45119", "45120", "45121a", "45121b", "45122", "45123", "45124", "45125", "45126",
                "45127", "45128", "45129", "45130", "45131", "45132", "45133", "45134", "45135", "45136",
                "45137", "45138", "45139", "45140", "45141", "45142", "45143", "45144", "45145", "45146",
                "45147a", "45147b", "45148a", "45148b", "45149", "45150", "45151", "45152", "45153", "45154",
                "45155", "45156", "45157", "45158", "45159", "45160", "45161", "45162", "45163", "45164",
                "45165", "45166a", "45166b", "45167a", "45168a", "45169a", "45170a", "45170b",
                "45171a", "45171b", "45172", "45173", "45174", "45175", "45176", "45177", "45178",
                "45179a", "45179b", "45180a", "45180b", "45181a", "45181b", "45182a", "45182b",
                "45183a", "45183b",
                "45184a", "45184b", "45184c", "45185a", "45185b", "45185c", "45186a", "45186b", "45186c",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "시나리오·캠페인 카드 160면 등록", "없는 코드 " + missing);
            Check(CardDatabase.All.Count >= 3259, "cards.json 총 면수 ≥ 3,259", CardDatabase.All.Count.ToString());

            // 시나리오 5종
            ScenarioInfo unus = CardDatabase.Scenario("unus");
            Check(unus != null && unus.Key == "unus" && unus.Normal.Count == 2 && unus.Main.Count == 1,
                "우누스 시나리오: 빌런 2단계 · 메인 음모 1장", unus != null ? unus.Key : "null");
            Check(unus != null && unus.Standard3, "우누스 = 스탠다드 III 사용");
            ScenarioInfo fh = CardDatabase.Scenario("four_horsemen");
            Check(fh != null && fh.CrewVillains.Count == 4 && fh.CrewExpert.Count == 4,
                "아포칼립스의 네 기사: 빌런 4명(일반/전문가)", fh != null ? fh.CrewVillains.Count.ToString() : "null");
            ScenarioInfo apo = CardDatabase.Scenario("apocalypse");
            Check(apo != null && apo.Normal.Count == 2 && apo.Main.Count == 1 && apo.CampaignOrder == 3,
                "아포칼립스: 빌런 2단계 · 캠페인 3번째");
            ScenarioInfo db = CardDatabase.Scenario("dark_beast");
            Check(db != null && db.FixedModules.Contains("savage_land") && db.FixedModules.Contains("genosha") &&
                  db.FixedModules.Contains("blue_moon"), "다크 비스트: 환경 3세트 고정");
            ScenarioInfo esn = CardDatabase.Scenario("en_sabah_nur");
            Check(esn != null && esn.Main.Count == 2 && esn.CampaignOrder == 5,
                "엔 사바 누르: 메인 음모 2단계 · 캠페인 5번째");

            // 수치 — 우누스 · 유전자 풀
            Check(CardDatabase.Get("45059").Hp == 12 && CardDatabase.Get("45060").Hp == 15 && CardDatabase.Get("45061").Hp == 18,
                "우누스 I/II/III 체력 12/15/18");
            Check(CardDatabase.Get("45071").Permanent && CardDatabase.Get("45071").BaseThreat == 4,
                "유전자 풀 = 영속 · 시작 위협 4");
            Check(CardDatabase.Get("45062b").Threat == 11 && CardDatabase.Get("45062b").BaseThreatFixed,
                "유전자 배신자 사냥 (1B) 목표 위협 11(고정 시작 0)");

            // 수치 — 아포칼립스의 네 기사
            Check(CardDatabase.Get("45081a").Atk == 2 && CardDatabase.Get("45081b").Atk == 3 &&
                  CardDatabase.Get("45082b").Hp == 12, "아포칼립스의 네 기사 A/B 면 공격·체력");
            Check(CardDatabase.Get("45085b").Threat == 12, "아포칼립스의 네 기사 (1B) 목표 위협 12");
            Check(CardDatabase.Get("45096").Kind == CardType.Treachery && CardDatabase.Get("45096").Qty == 3,
                "러프 라이더스 = 배반 3장");

            // 수치 — 아포칼립스
            Check(CardDatabase.Get("45101a").Hp == 8 && CardDatabase.Get("45102b").Hp == 11,
                "아포칼립스 I~IV 체력 8·9·10·11");
            Check(CardDatabase.Get("45105b").Kind == CardType.Attachment, "더는 자격이 없는 = 장착");
            Check(CardDatabase.Get("45104a").BaseThreat == 2 && CardDatabase.Get("45104b").BaseThreat == 3 &&
                  CardDatabase.Get("45105a").BaseThreat == 4,
                "제국의 심장 2 · 우뚝 솟은 성채 3 · 폭군의 왕좌 4");

            // 수치 — 다크 비스트 / 엔 사바 누르
            Check(CardDatabase.Get("45118").Hp == 15 && CardDatabase.Get("45120").Hp == 22,
                "다크 비스트 I/III 체력 15/22");
            Check(CardDatabase.Get("45121b").Threat == 10 && CardDatabase.Get("45121b").BaseThreat == 1,
                "다크 비스트의 별난 여행 (1B) 임계치 10 · 시작 위협 1");
            Check(CardDatabase.Get("45184a").Traits.Contains("Biomorph") &&
                  CardDatabase.Get("45184b").Traits.Contains("Cyberpath") &&
                  CardDatabase.Get("45184c").Traits.Contains("Giant"),
                "아포칼립스 (I) 3형태 특성 구분");
            Check(CardDatabase.Get("45185a").Hp == 20 && CardDatabase.Get("45186a").Hp == 24,
                "아포칼립스 (II)/(III) 체력 20/24");
            Check(CardDatabase.Get("45147b").Threat == 8 && CardDatabase.Get("45148b").Threat == 10,
                "엔 사바 누르 1B/2B 임계치 8/10");

            // 스탠다드 III · 모듈러
            Check(CardDatabase.Get("45075a").Permanent && CardDatabase.Get("45075a").Kind == CardType.Environment,
                "과거의 추격 = 영속 환경");
            Check(CardDatabase.Module("infinites") != null && CardDatabase.Module("overseer") != null &&
                  CardDatabase.Module("prelates") != null, "모듈러 인피니트 · 감독관 · 프렐레이트 등록");
            Check(CardDatabase.Module("savage_land") != null && CardDatabase.Module("blue_moon") != null,
                "모듈러 세비지 랜드 · 달의 푸른 지대 등록");

            // 캠페인 카드
            Check(CardDatabase.Get("45171a").Kind == CardType.Support && CardDatabase.Get("45171a").CampaignOnly,
                "임무 팀 = 캠페인 전용 서포트");
            Check(CardDatabase.Get("45166a").BaseThreat == 5 && CardDatabase.Get("45166a").CampaignOnly,
                "임무 부가 음모 시작 위협 5");
            Check(CardDatabase.Get("45179a").Traits.Contains("Overseer") &&
                  CardDatabase.Get("45179b").Traits.Contains("Prelate"),
                "감독관(앞면) ↔ 프렐레이트(뒷면) 특성");
            Check(CardDatabase.Get("45177").Surge && CardDatabase.Get("45177").BaseThreat == 2,
                "북미 방파제 = 쇄도 · 시작 위협 2");

            // 특성 한글명
            Check(Game.TraitNameKo("Horsemen") == "기사" && Game.TraitNameKo("Prelate") == "프렐레이트" &&
                  Game.TraitNameKo("Overseer") == "감독관" && Game.TraitNameKo("Biomorph") == "바이오모프" &&
                  Game.TraitNameKo("Finished") == "완료", "신규 특성 한글명");

            // 캠페인 진행 슬롯
            Progress pr = Progress.CreateNew();
            Check(pr.AoAStageOf("bishop") == 0 && pr.FindAoA("bishop") == null, "새 진행도: 아포칼립스 캠페인 기록 없음");
            pr.AoAOf("bishop").Stage = 2;
            pr.AoAOf("bishop").MissionResults.Add("45166a:defeated");
            Check(pr.AoAStageOf("bishop") == 2, "캠페인 단계 저장");
            Check(pr.AoARollback("bishop", 2) && pr.AoAStageOf("bishop") == 1, "캠페인 초기화 = 이전 단계로");
        }
    }
}
