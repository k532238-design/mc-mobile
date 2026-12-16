using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.14 (Wave 9-2) — 에이전트 오브 쉴드 구간 (b):
    /// 블랙 위도우·바트록 시나리오와 모듈러 A.I.M. 유괴/과학·바트록의 여단.
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 데이터 등록·수치만 확인한다.
    /// Program 등록 필요: V31614Wave92(ui); 한 줄 추가.
    /// </summary>
    public static partial class Program
    {
        private static void V31614Wave92(StubUi ui)
        {
            Section("v3.16.14 — AoS 블랙 위도우 · 바트록 · 모듈러 3종");

            // 등록 — 45면 전부 cards.json 에 있다.
            string[] must =
            {
                "50064", "50065", "50066", "50067a", "50067b", "50068", "50069", "50070",
                "50071", "50072", "50073", "50074", "50075", "50076", "50077", "50078", "50079",
                "50080", "50081", "50082", "50083", "50084", "50085",
                "50086a", "50086b", "50087a", "50087b", "50088a", "50088b",
                "50089a", "50089b", "50090a", "50090b", "50091", "50092", "50093", "50094",
                "50095", "50096", "50097", "50098", "50099", "50100", "50101", "50102",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "블랙 위도우·바트록·모듈러 45면 등록", "없는 코드 " + missing);

            // 시나리오 2종
            ScenarioInfo bw = CardDatabase.Scenario("black_widow_villain");
            Check(bw != null && bw.Normal.Count == 2 && bw.Expert.Count == 2 && bw.Main.Count == 1,
                "블랙 위도우: 빌런 2단계(일반/전문가) · 메인 음모 1장");
            Check(bw != null && bw.FixedModules.Contains("aim_abduction") &&
                  bw.FixedModules.Contains("aim_science"),
                "블랙 위도우: 고정 모듈러 A.I.M. 유괴·과학");
            ScenarioInfo ba = CardDatabase.Scenario("batroc");
            Check(ba != null && ba.Normal.Count == 1 && ba.Expert.Count == 1 && ba.Main.Count == 3,
                "바트록: 빌런 A/B 단일 단계 · 메인 음모 3단계");
            Check(ba != null && ba.FixedModules.Contains("aim_science") &&
                  ba.FixedModules.Contains("batrocs_brigade"),
                "바트록: 고정 모듈러 A.I.M. 과학·바트록의 여단");
            Check(CardDatabase.Module("aim_abduction") != null &&
                  CardDatabase.Module("aim_science") != null &&
                  CardDatabase.Module("batrocs_brigade") != null,
                "모듈러 3종 등록");

            // 수치 — 블랙 위도우
            Check(CardDatabase.Get("50064").Hp == 13 && CardDatabase.Get("50065").Hp == 16 &&
                  CardDatabase.Get("50066").Hp == 13 && CardDatabase.Get("50066").Sch == 3,
                "블랙 위도우 I/II/III 체력 13/16/13 · III 암약 3");
            Check(CardDatabase.Get("50067b").Threat == 10 && CardDatabase.Get("50067b").BaseThreat == 2 &&
                  CardDatabase.Get("50067b").Esc == -1,
                "위도우의 거미줄 (1B) 임계치 10 · 시작 위협 2 · 에스컬레이션 +X");
            Check(CardDatabase.Get("50068").Qty == 2 && CardDatabase.Get("50068").Retaliate == 1,
                "블랙 위도우의 건틀릿 2장 · 보복 1");
            Check(CardDatabase.Get("50072").Quickstrike && CardDatabase.Get("50073").Guard,
                "A.I.M. 특공대원 신속 · 말단 요원 경호");
            Check(CardDatabase.Get("50074").Amplify == 1 && CardDatabase.Get("50075").Crisis,
                "자동 방어 시설 증폭 · 증거 인멸 위기");

            // 수치 — 모듈러
            Check(CardDatabase.Get("50081").Surge && CardDatabase.Get("50081").BaseThreat == 2,
                "초인 유괴 쇄도 · 시작 위협 2[per_hero]");
            Check(CardDatabase.Get("50083").Hp == 2 && CardDatabase.Get("50083").Accel == 1 &&
                  CardDatabase.Get("50084").Qty == 3,
                "A.I.M. 과학자 체력 2 · 가속 아이콘 · 병사 3장");
            Check(CardDatabase.Get("50098").Unique && CardDatabase.Get("50099").Unique &&
                  CardDatabase.Get("50100").Unique && CardDatabase.Get("50101").BaseThreat == 6,
                "마체테·라피도·자란 고유 · 바트록의 여단 시작 위협 6 고정");

            // 수치 — 바트록
            Check(CardDatabase.Get("50086a").Hp == 8 && CardDatabase.Get("50086b").Hp == 12 &&
                  CardDatabase.Get("50086b").Sch == 2,
                "바트록 A/B 체력 8/12 (인원 무관) · B 암약 2");
            Check(CardDatabase.Get("50087b").Threat == 12 && CardDatabase.Get("50087b").BaseThreat == 6 &&
                  CardDatabase.Get("50088b").Threat == 10 && CardDatabase.Get("50088b").BaseThreat == 3 &&
                  CardDatabase.Get("50089b").Threat == 18 && CardDatabase.Get("50089b").BaseThreat == 12,
                "바트록 메인 음모 1B/2B/3B 임계치 12/10/18 · 시작 위협 6/3/12");
            Check(CardDatabase.Get("50091").Qty == 4 && CardDatabase.Get("50091").Hp == 5 &&
                  CardDatabase.Get("50091").VictoryValue == -1,
                "구출된 포로 4장 · 체력 5 · 승리 -1");
            Check(CardDatabase.Get("50092").DefaultCounters == 4,
                "강화된 반사신경 도약 카운터 4개");
            Check(CardDatabase.Get("50097").Qty == 4 && CardDatabase.Get("50095").Accel == 1,
                "보안 카메라 4장 · 경비실 장악 가속 아이콘");

            // 특성 한글명
            Check(Game.TraitNameKo("Low") == "낮음" && Game.TraitNameKo("High") == "높음" &&
                  Game.TraitNameKo("Batroc's Brigade") == "바트록의 여단",
                "특성 한글명 낮음/높음/바트록의 여단");
        }
    }
}
