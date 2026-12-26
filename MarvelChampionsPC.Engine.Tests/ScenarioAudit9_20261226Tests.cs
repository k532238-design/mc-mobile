using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 시나리오 구성 전수조사 구간9 (2026-12-26) — 스트라이프·우누스·아포칼립스의
    /// 네 기사·아포칼립스·다크 비스트와 모듈러 92~102(아케이드~원자의 힘).
    /// 확정 오류 수정분: 스트라이프 캠페인 손아귀 위협 환경당 1(고정, 인원 곱 제거),
    /// 캠페인 셋업 버린 더미를 조우 덱에 섞어 넣기, 아포칼립스 유전자 풀 모듈러
    /// 난이도 권고값(표준 +1·전문가 +2) 적용.
    /// </summary>
    public static partial class Program
    {
        private static void ScenarioAudit9_20261226(StubUi ui)
        {
            Section("시나리오 구성 전수조사 구간9 — 스트라이프~다크 비스트·모듈러 92~102");

            // ── 구성 장수 (실물 대조: 1A Contents·룰북 세트 번호 총장수)
            var scenTotals = new Dictionary<string, int>
            {
                { "stryfe", 15 }, { "unus", 10 }, { "four_horsemen", 15 },
                { "apocalypse", 10 }, { "dark_beast", 9 },
            };
            foreach (var kv in scenTotals)
                Check(CardDatabase.Scenario(kv.Key).Encounter.Count == kv.Value,
                    $"구간9 {kv.Key} 조우 세트 {kv.Value}장",
                    CardDatabase.Scenario(kv.Key).Encounter.Count.ToString());
            var modTotals = new Dictionary<string, int>
            {
                { "arcade", 5 }, { "crazy_gang", 6 }, { "hellfire", 5 },
                { "aim_abduction", 5 }, { "aim_science", 5 },
                { "batrocs_brigade", 5 }, { "scientist_supreme", 5 },
                { "gravitational_pull", 6 }, { "hard_sound", 6 },
                { "pale_little_spider", 6 }, { "power_of_the_atom", 6 },
            };
            foreach (var kv in modTotals)
                Check(CardDatabase.Module(kv.Key).Cards.Count == kv.Value,
                    $"구간9 모듈러 {kv.Key} {kv.Value}장",
                    CardDatabase.Module(kv.Key).Cards.Count.ToString());

            // ── 빌런 단계·메인 음모·고정 모듈러 (1A Contents 대조)
            Check(CardDatabase.Scenario("stryfe").Normal.SequenceEqual(
                      new[] { "40163", "40164" }) &&
                  CardDatabase.Scenario("stryfe").Expert.SequenceEqual(
                      new[] { "40164", "40165" }),
                "스트라이프 빌런 I·II / 전문가 II·III");
            Check(CardDatabase.Scenario("unus").Normal.SequenceEqual(
                      new[] { "45059", "45060" }) &&
                  CardDatabase.Scenario("dark_beast").Expert.SequenceEqual(
                      new[] { "45119", "45120" }),
                "우누스 I·II / 다크 비스트 전문가 II·III");
            var four = CardDatabase.Scenario("four_horsemen");
            Check(four.CrewVillains.Count == 4 && four.CrewExpert.Count == 4 &&
                  four.CrewExpert.All(c => c.EndsWith("b", StringComparison.Ordinal)),
                "네 기사 빌런 4명 A면 / 전문가 B면");
            Check(CardDatabase.Scenario("apocalypse").Normal.SequenceEqual(
                      new[] { "45101b", "45102a" }) &&
                  CardDatabase.Scenario("apocalypse").Expert.SequenceEqual(
                      new[] { "45102a", "45102b" }),
                "아포칼립스 II·III / 전문가 III부터(IV로 진행)");
            Check(CardDatabase.Scenario("dark_beast").FixedModules.SequenceEqual(
                      new[] { "savage_land", "genosha", "blue_moon", "dystopian_nightmare" }),
                "다크 비스트 고정 모듈러(배경 세트 3종+디스토피아 악몽)");

            // ── 셋업 프로브: 우누스 유전자 풀·네 기사·아포칼립스·다크 비스트
            Game unus = NewSetup(ui, "unus", Difficulty.Normal,
                "dystopian_nightmare", "bishop", 901);
            Check(unus.GenePool != null && unus.GenePool.Threat == 5,
                "우누스 셋업 유전자 풀 위협 5(인쇄 4+표준 권고 1)",
                unus.GenePool == null ? "null" : unus.GenePool.Threat.ToString());
            Check(!unus.EncounterDeck.Any(c => c.Def.Code == "45071"),
                "유전자 풀은 조우 덱에 섞이지 않음");

            Game fourG = NewSetup(ui, "four_horsemen", Difficulty.Normal,
                "hounds", "bishop", 902);
            Check(fourG.CrewVillains.Count == 4,
                "네 기사 셋업 빌런 4명 공개", fourG.CrewVillains.Count.ToString());
            Check(fourG.SideSchemes.Count(s => s.Def.Set == "four_horsemen") == 1,
                "네 기사 셋업 부가 음모 1장 공개(1인)",
                fourG.SideSchemes.Count(s => s.Def.Set == "four_horsemen").ToString());

            // 확정 3: 아포칼립스 유전자 풀도 모듈러 난이도 권고값 적용
            Game apoc = NewSetup(ui, "apocalypse", Difficulty.Normal,
                "dark_riders", "bishop", 903);
            Check(apoc.GenePool != null && apoc.GenePool.Threat == 5,
                "아포칼립스 셋업 유전자 풀 위협 5(인쇄 4+표준 권고 1)",
                apoc.GenePool == null ? "null" : apoc.GenePool.Threat.ToString());
            Game apocEx = NewSetup(ui, "apocalypse", Difficulty.Expert,
                "dark_riders", "bishop", 904);
            Check(apocEx.GenePool != null && apocEx.GenePool.Threat == 6,
                "아포칼립스 전문가 유전자 풀 위협 6(인쇄 4+전문가 권고 2)",
                apocEx.GenePool == null ? "null" : apocEx.GenePool.Threat.ToString());
            Check(apoc.SetAside.Count(c => c.Def.Set == "prelates") == 4 &&
                  apoc.Minions.Count(m => m.Def.Set == "prelates") == 1,
                "아포칼립스 셋업 프렐레이트 1명 공개·4명 따로 빼 둠",
                $"aside={apoc.SetAside.Count(c => c.Def.Set == "prelates")} " +
                $"play={apoc.Minions.Count(m => m.Def.Set == "prelates")}");

            Game beast = NewSetup(ui, "dark_beast", Difficulty.Normal,
                "dystopian_nightmare", "bishop", 905);
            Check(beast.W83SettingEnv != null,
                "다크 비스트 셋업 배경 환경 1장 공개");
            Check(beast.SetAside.Count(c => c.Def.Kind == CardType.Environment) == 2,
                "다크 비스트 남은 배경 환경 2장은 따로 빼 둠",
                beast.SetAside.Count(c => c.Def.Kind == CardType.Environment).ToString());
            Check(!beast.EncounterDeck.Any(c =>
                      c.Def.Set == "savage_land" || c.Def.Set == "genosha" ||
                      c.Def.Set == "blue_moon") ||
                  beast.EncounterDeck.Any(c => c.Def.Set == beast.W83SettingEnv.Def.Set),
                "다크 비스트 조우 덱에는 공개된 배경 세트만 섞임");

            // ── 확정 1·2: 스트라이프 캠페인 셋업 (2인)
            var duoSetup = new GameSetup("stryfe", Difficulty.Normal,
                "extreme_measures", "cable", "domino");
            duoSetup.PlayerCount = 2;
            duoSetup.HeroKey2 = "domino";
            Game stryfe = new Game(ui, 906);
            stryfe.NewGame(duoSetup);
            Card grasp = stryfe.SideSchemes.FirstOrDefault(s => s.Def.Code == "40168a");
            Check(grasp != null, "스트라이프 셋업 손아귀 공개");
            Check(stryfe.EncounterDiscard.Count == 0,
                "스트라이프 캠페인 셋업 뒤 조우 버린 더미 비어 있음(덱에 섞음)",
                stryfe.EncounterDiscard.Count.ToString());
            int before = grasp != null ? grasp.Threat : -1;
            stryfe.Progress = new Progress(new ProgressData()) { AutoSave = false };
            var camp = stryfe.Progress.NeOf("cable");
            camp.Earned.Add("40192b");
            camp.Earned.Add("40194b");
            stryfe.W72CampaignSetup();
            grasp = stryfe.SideSchemes.FirstOrDefault(s => s.Def.Code == "40168a");
            Check(grasp != null && grasp.Threat == before + 2,
                "캠페인 환경 2개 → 손아귀 위협 +2(환경당 1 고정, 2인전도 곱하지 않음)",
                grasp == null ? "null" : $"{before}->{grasp.Threat}");
            Check(stryfe.EncounterDiscard.Count == 0,
                "캠페인 셋업 재실행 뒤에도 버린 더미를 덱에 섞음",
                stryfe.EncounterDiscard.Count.ToString());
        }
    }
}
