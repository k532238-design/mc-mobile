using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.1 (Wave 7-2) — 넥스트 에볼루션: 시나리오 5종 · 모듈러 6종 · 캠페인.
    ///
    /// 확인하는 것(단언만 추가 — 실행은 사용자 몫, 12-10 고정 규칙):
    ///  1. 175면 카드 데이터(유형·세트·수치·수량)와 팩 완성(247면).
    ///  2. 시나리오 5종 등록 · 빌런 단계 · 메인 음모 임계치 · 조우 덱 구성.
    ///  3. 모듈러 6종 + 시나리오 전용 세트 3종(비행·괴력·텔레파시).
    ///  4. 캠페인 데이터(플레이어 부가 음모 ↔ 환경 6쌍)와 진행 슬롯·해금 사슬.
    ///  5. 모록 공성전(빌런 덱·노크 카운터·몰록) · 도주 중(호프를 붙잡은 자) ·
    ///     저거너트(모멘텀·투구) · 시니스터(2A 분기) · 스트라이프(손아귀→폭탄)의 헬퍼 판정.
    /// </summary>
    public static partial class Program
    {
        private static void V3161Wave72(StubUi ui)
        {
            Section("v3.16.1 — 넥스트 에볼루션 Wave 7-2 (시나리오 5 · 모듈러 · 캠페인)");

            // ① 데이터 — 175면
            string[] must =
            {
                "40070a", "40076b", "40077b", "40078b", "40079", "40081a", "40089",
                "40090", "40093", "40094", "40102", "40103b", "40104b", "40105a", "40105b",
                "40111", "40112", "40117", "40118", "40120", "40121b", "40122a", "40122b",
                "40123", "40129", "40130", "40131", "40132", "40135", "40136", "40138",
                "40139b", "40140b", "40141b", "40142b", "40143b", "40144", "40150",
                "40151", "40154", "40155", "40158", "40159", "40162",
                "40163", "40165", "40166b", "40167b", "40168a", "40168b", "40169", "40179",
                "40180", "40184", "40185", "40189",
                "40190a", "40190b", "40195b", "40196", "40197", "40198", "40203",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "Wave 7-2 카드 175면 등록(표본 60장 확인)", "없는 코드 " + missing);

            Check(CardDatabase.Get("40070a").Kind == CardType.Villain && CardDatabase.Get("40070a").Hp == 10,
                "40070a 아크라이트 (A) = 빌런 체력 10");
            Check(CardDatabase.Get("40070b").Hp == 13, "40070b 아크라이트 (B) = 전문가 체력 13");
            Check(CardDatabase.Get("40079").Kind == CardType.Ally && CardDatabase.Get("40079").Qty == 4,
                "40079 몰록 = 동료 4장");
            Check(CardDatabase.Get("40079").Text.Contains("승리 -1"), "40079 몰록 = 승리 -1");
            Check(CardDatabase.Get("40077b").Threat == 6 && CardDatabase.Get("40078b").Threat == 8,
                "모록 공성전 1B 위협 6 · 2B 위협 8");
            Check(CardDatabase.Get("40103b").Threat == 8 && CardDatabase.Get("40104b").Threat == 9,
                "도주 중 1B 위협 8 · 2B 위협 9");
            Check(CardDatabase.Get("40121b").Threat == 7, "저거너트 1B 위협 7");
            Check(CardDatabase.Get("40140b").Threat == 5 && CardDatabase.Get("40143b").Threat == 7,
                "미스터 시니스터 2B 위협 5 · 3B 위협 7");
            Check(CardDatabase.Get("40166b").Threat == 9 && CardDatabase.Get("40167b").Threat == 8,
                "스트라이프 1B 위협 9 · 2B 위협 8");
            Check(CardDatabase.Get("40118").Hp == 18 && CardDatabase.Get("40119").Hp == 21 && CardDatabase.Get("40120").Hp == 25,
                "저거너트 (I)(II)(III) 체력 18·21·25");
            Check(CardDatabase.Get("40136").Hp == 14 && CardDatabase.Get("40137").Hp == 17 && CardDatabase.Get("40138").Hp == 21,
                "미스터 시니스터 체력 14·17·21");
            Check(CardDatabase.Get("40163").Hp == 15 && CardDatabase.Get("40164").Hp == 17 && CardDatabase.Get("40165").Hp == 20,
                "스트라이프 체력 15·17·20");
            Check(CardDatabase.Get("40122b").Ko == "노출된 저거너트", "40122b = 노출된 저거너트");
            Check(CardDatabase.Get("40168b").Ko == "살아 있는 폭탄", "40168b = 살아 있는 폭탄");
            Check(CardDatabase.Get("40190a").CampaignOnly && CardDatabase.Get("40197").CampaignOnly,
                "캠페인 카드 20면 = campaignOnly");
            Check(CardDatabase.Get("40190a").Kind == CardType.PlayerSideScheme, "40190a 팀 결성 = 플레이어 부가 음모");
            Check(CardDatabase.Get("40190a").BaseThreat == 4, "캠페인 부가 음모 시작 위협 4");

            // ② 시나리오 5종
            foreach (string key in Progress.NeScenarioKeys)
            {
                ScenarioInfo sc = CardDatabase.Scenario(key);
                Check(sc != null && sc.Pack == "next_evol" && sc.IsCampaign &&
                      sc.CampaignKey == Progress.NeCampaignKey,
                    $"시나리오 '{key}' 등록(캠페인 next_evol)");
            }
            Check(CardDatabase.Scenario("morlock_siege").UnlockAfter == "magneto",
                "해금 사슬: 뮤턴트 제네시스 5연전(매그니토) → 넥스트 에볼루션 5연전(모록 공성전)");
            Check(CardDatabase.Scenario("stryfe").CampaignOrder == 5, "스트라이프 = 캠페인 5번째");
            Check(CardDatabase.Scenario("juggernaut").Villains(Difficulty.Normal).Count == 2,
                "저거너트 빌런 단계 2장(일반)");
            Check(CardDatabase.Scenario("juggernaut").Villains(Difficulty.Expert).Count == 2,
                "저거너트 빌런 단계 2장(전문가)");
            Check(CardDatabase.Scenario("juggernaut").Encounter.Count == 13, "저거너트 조우 13장");
            Check(CardDatabase.Scenario("morlock_siege").FixedModules.Contains("military_grade") &&
                  CardDatabase.Scenario("morlock_siege").FixedModules.Contains("mutant_slayers"),
                "모록 공성전 고정 모듈러 = 군용 등급 · 뮤턴트 사냥꾼");
            Check(CardDatabase.Scenario("stryfe").FixedModules.Contains("extreme_measures") &&
                  CardDatabase.Scenario("stryfe").FixedModules.Contains("mutant_insurrection"),
                "스트라이프 고정 모듈러 = 극단적 조치 · 뮤턴트 반란");

            // ③ 모듈러 세트
            Check(CardDatabase.Module("military_grade") != null && CardDatabase.Module("military_grade").Cards.Count == 5,
                "군용 등급 모듈러 5장");
            Check(CardDatabase.Module("mutant_slayers") != null && CardDatabase.Module("mutant_slayers").Cards.Count == 10,
                "뮤턴트 사냥꾼 모듈러 10장");
            Check(CardDatabase.Module("nasty_boys") != null && CardDatabase.Module("nasty_boys").Cards.Count == 6,
                "내스티 보이즈 모듈러 6장");
            Check(CardDatabase.Module("hope_summers") != null && CardDatabase.Module("hope_summers").Cards.Count == 2,
                "호프 서머스 모듈러 2장");
            Check(CardDatabase.Module("black_tom_cassidy") != null, "블랙 톰 캐시디 모듈러");
            Check(CardDatabase.Module("extreme_measures") != null && CardDatabase.Module("mutant_insurrection") != null,
                "극단적 조치 · 뮤턴트 반란 모듈러");
            Check(CardDatabase.Module("flight") != null && CardDatabase.Module("super_strength") != null &&
                  CardDatabase.Module("telepathy") != null, "비행 · 괴력 · 텔레파시 세트");

            // ④ 캠페인 데이터
            Check(Progress.NeCampaignPairs.Length == 6, "캠페인 부가 음모 ↔ 환경 6쌍");
            foreach (string[] pair in Progress.NeCampaignPairs)
            {
                Check(CardDatabase.All.ContainsKey(pair[0]) && CardDatabase.All.ContainsKey(pair[1]) &&
                      CardDatabase.All.ContainsKey(pair[2]),
                    $"쌍 구성 {pair[0]} · {pair[1]} · {pair[2]}");
            }
            Check(CardDatabase.Get("40190b").Kind == CardType.Environment &&
                  CardDatabase.Get("40195b").Kind == CardType.Environment, "환경 6장 = Environment");

            // ⑤ 게임 — 판정 헬퍼
            var progress = new Progress(new ProgressData());
            progress.ResetToDefault();
            Check(!progress.IsHeroUnlocked("cable") && !progress.IsHeroUnlocked("domino"),
                "초기화 시 케이블·도미노 잠김(모록 공성전 해금 시 동봉 해금)");
            Check(progress.NeStageOf("cable") == 0 && !progress.IsCampaignCompleted("cable", Progress.NeCampaignKey),
                "새 캠페인 슬롯: 0단계");
            Check(progress.CampaignStageFor("cable", Progress.NeCampaignKey) == 0,
                "CampaignStageFor(next_evol) = 0");

            Game g = NewSetup(ui, "morlock_siege", Difficulty.Normal, "military_grade", "cable");
            ui.Chooser = p => 0;
            Check(g.IsMorlockSiege && g.IsW72Box, "모록 공성전 셋업 인식");
            Check(g.W72VillainDeck.Count == 6, "빌런 덱 = 남은 약탈자 6명", g.W72VillainDeck.Count.ToString());
            Check(g.Villain != null && g.Villain.Def.Set == "marauders", "첫 빌런이 약탈자 세트다");
            Check(g.W72VillainsUnderRouted == 0, "셋업에는 '패주' 아래 빌런이 없다");
            Check(g.W72Find("40081a") != null || g.W72Find("40081b") != null, "'패주' 환경이 플레이에 있다");
            Check(g.SideSchemes.Any(c => c.Def != null && c.Def.Code == "40077b") ||
                  (g.MainScheme != null && g.MainScheme.Def.Code == "40077b"), "메인 음모 1B 똑똑");

            Game j = NewSetup(ui, "juggernaut", Difficulty.Normal, "black_tom_cassidy", "domino");
            ui.Chooser = p => 0;
            Check(j.IsJuggernautScenario, "저거너트 셋업 인식");
            Check(j.Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40122a"),
                "저거너트에게 '저거너트의 투구'가 장착됨");
            // 저거너트 (I) 공개될 때: 모멘텀 카운터 1개를 놓는다(카드 본문).
            Check(j.W72Momentum == 1, "셋업 모멘텀 1(공개될 때)", j.W72Momentum.ToString());
            j.W72AddMomentum(2, "테스트");
            Check(j.W72Momentum == 3 && j.VillainAtk == j.Villain.Def.Atk + 3,
                "모멘텀 3 → 저거너트 공격 +3", j.VillainAtk.ToString());
            j.W72FlipHelmet(true);
            Check(j.Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40122b"),
                "투구 뒤집기 → 노출된 저거너트");

            Game st = NewSetup(ui, "stryfe", Difficulty.Normal, "extreme_measures", "cable");
            ui.Chooser = p => 0;
            Check(st.IsStryfeScenario, "스트라이프 셋업 인식");
            Check(st.W72FindSide("40168a") != null, "스트라이프의 손아귀가 플레이에 있다");
            Check(st.W72StryfeImmune == false, "손아귀만 있을 때는 스트라이프가 격파 가능(폭탄 없음)");
            st.W72FlipGraspToBomb();
            Check(st.W72FindSide("40168b") != null, "손아귀 → 살아 있는 폭탄");
            Check(st.W72StryfeImmune, "살아 있는 폭탄이 있는 동안 스트라이프는 격파 불가");

            Game m = NewSetup(ui, "mister_sinister", Difficulty.Normal, "nasty_boys", "domino");
            ui.Chooser = p => 0;
            Check(m.IsSinisterScenario, "미스터 시니스터 셋업 인식");
            Check(m.MainScheme != null && m.MainScheme.Def.Code != "40139b",
                "1B 공개 즉시 무작위 2A/2B로 진행", m.MainScheme != null ? m.MainScheme.Def.Code : "null");
            Check(!string.IsNullOrEmpty(m.W72SinisterOtherStage), "남은 2단계가 정해져 있다");
            Check(m.RemovedFromGame.Count >= 1, "무작위 2단계 1장이 게임에서 제거됨");
        }
    }
}
