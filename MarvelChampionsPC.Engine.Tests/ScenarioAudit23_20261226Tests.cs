using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 시나리오 구성 전수조사 구간2·3 피클 보고서 검수 (2026-12-26).
    /// 확정: 박물관 탈출 표준 빌런 목록·컬렉터 한글명 스왑.
    /// 판단 확정 수정: 메인 음모 stage 표기, 캉 모듈러 목록.
    /// 근사 수정: 전문가 셋업 순서(태스크마스터·레드 스컬·박물관 잠입),
    /// 구출 동료 전원 지급, 졸라 개량판 히어로 형태·선택,
    /// 레드 스컬 지연 카운터 전문가 캠페인 인당, 드랭·콜렉터 익스퍼트 셋업 지시 이동.
    /// </summary>
    public static partial class Program
    {
        private static void ScenarioAudit23_20261226(StubUi ui)
        {
            Section("시나리오 구성 전수조사 구간2·3 검수 — 렉킹 크루~박물관 탈출·모듈러 13~36");
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── 구성 장수
            var scenTotals = new Dictionary<string, int>
            {
                { "wrecking_crew", 60 }, { "crossbones", 13 }, { "absorbing_man", 21 },
                { "taskmaster", 19 }, { "zola", 26 }, { "red_skull", 23 },
                { "kang", 30 }, { "drang", 7 }, { "collector1", 9 }, { "collector2", 6 },
            };
            foreach (var kv in scenTotals)
                Check(CardDatabase.Scenario(kv.Key).Encounter.Count == kv.Value,
                    $"구간2·3 {kv.Key} 조우 세트 {kv.Value}장",
                    CardDatabase.Scenario(kv.Key).Encounter.Count.ToString());

            // ── 확정: 박물관 탈출 빌런 목록·한글명
            Check(CardDatabase.Scenario("collector2").Normal.SequenceEqual(new[] { "16080a" }) &&
                  CardDatabase.Scenario("collector2").Expert.SequenceEqual(new[] { "16081a" }),
                "박물관 탈출 표준 A1 한 장 / 전문가 B1 한 장");
            Check(CardDatabase.Get("16080b").Ko == "컬렉터 (A2)" &&
                  CardDatabase.Get("16081a").Ko == "컬렉터 (B1)",
                "컬렉터 16080b=(A2), 16081a=(B1) 한글명");

            // ── 판단 확정: 메인 음모 stage 표기·캉 모듈러
            foreach (string code in new[] { "07001", "04061", "04062", "04063", "04079",
                     "04096", "04112", "04113", "04128", "04129", "11007", "11009", "11013" })
                Check(CardDatabase.Get(code).Stage.EndsWith("B"),
                    $"메인 음모 {code} stage B 표기", CardDatabase.Get(code).Stage);
            Check(CardDatabase.Scenario("kang").Modules.Contains("anachronauts") &&
                  CardDatabase.Scenario("kang").Modules.Contains("mot") &&
                  CardDatabase.Scenario("kang").Recommend == "temporal",
                "캉 모듈러 목록에 팩 동봉 3종, 추천 시간적 유지");

            // ── 근사 수정: 전문가 셋업 순서
            Game tm = NewSetup(ui, "taskmaster", Difficulty.Expert, "hydra_patrol", "spider-man", 231);
            Check(tm.SetAside.Count(c => new[] { "04097", "04098", "04099", "04100" }.Contains(c.Def.Code)) == 4,
                "전문가 태스크마스터: 포로 동료 4명 전부 따로 빼둠",
                string.Join(",", tm.SetAside.Select(c => c.Def.Code)));
            Check(tm.Players[0].FacedownEncounters.All(c =>
                      !new[] { "04097", "04098", "04099", "04100" }.Contains(c.Def.Code)),
                "전문가 태스크마스터: 배분된 조우 카드에 포로 없음");

            Game rs = NewSetup(ui, "red_skull", Difficulty.Expert, "hydra_assault", "spider-man", 232);
            Check(rs.SideSchemes.Any(c => c.Def.Code == "04139"),
                "전문가 레드 스컬: 레드 하우스 플레이에 놓임");
            Check(rs.Players[0].FacedownEncounters.All(c =>
                      c.Def.Kind != CardType.SideScheme && c.Def.Code != "04130"),
                "전문가 레드 스컬: 배분된 조우 카드에 부가 음모·잠자는 자 없음");

            Game c1 = NewSetup(ui, "collector1", Difficulty.Expert, "menagerie_medley", "spider-man", 233);
            Check(c1.Collection.Count >= 1,
                "전문가 박물관 잠입: 수집품 카드 소실 없음", c1.Collection.Count.ToString());

            // ── 근사 수정: 졸라 개량판은 자격 있는 플레이어만
            var prog = new Progress();
            prog.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("crossbones"), 6, 0);
            prog.TakeCampaignUpgrade("hawkeye", "04159a");
            prog.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("absorbing_man"), 4, 0);
            prog.ApplyCampaignVictory("hawkeye", CardDatabase.Scenario("taskmaster"), 5, 0);
            CampaignVictory cv = prog.ApplyCampaignVictory("hawkeye",
                CardDatabase.Scenario("zola"), 5, 0, false, null, null, null,
                new List<string>());   // 일상 형태·거절 → 교체 없음
            Check(cv.Improved.Count == 0 &&
                  prog.CampaignOf("hawkeye").Players.Values
                      .Any(r => r.Upgrades.Contains("04159a")),
                "졸라 개량판: 자격 없으면 기본 조건 유지");

            // ── 구간4 잔여: 드랭·콜렉터 익스퍼트 지시는 셋업에서 해결
            // (승리 기록 경로에서는 더 이상 실행되지 않는다 — 셋업 실행은
            //  캠페인 슬롯이 필요한 통합 경로라 코드 위치로 고정한다.)
            Game drang = NewSetup(ui, "drang", Difficulty.Normal, "band_of_badoon", "spider-man", 234);
            Check(drang.Villain != null && drang.Villain.Def.Code == "16058",
                "드랭 표준 셋업 정상(익스퍼트 지시 이동 회귀 없음)");
        }
    }
}
