using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 시나리오 구성 전수조사 구간10 (2026-12-26) — 엔 사바 누르·블랙 위도우·바트록·
    /// M.O.D.O.K.·썬더볼츠와 모듈러 103~113.
    /// 확정 오류 수정분: 엔 사바 누르 단독 구성에서 캠페인 전용 모듈러 제거,
    /// 썬더볼츠 선택 풀에 영웅 팩 세트 4종 추가, AoS 캠페인 승계(경계 수준 위협·
    /// 구금실 잠금 카운터) 적용, 이사회 모듈러 캠페인 밖 사용 시 이사 환경 배치.
    /// </summary>
    public static partial class Program
    {
        private static void ScenarioAudit10_20261226(StubUi ui)
        {
            Section("시나리오 구성 전수조사 구간10 — 엔 사바 누르~썬더볼츠·모듈러 103~113");

            // ── 구성 장수 (실물 대조: 1A Contents·룰북·MarvelCDB 세트 번호)
            var scenTotals = new Dictionary<string, int>
            {
                { "en_sabah_nur", 11 }, { "black_widow_villain", 19 },
                { "batroc", 12 }, { "modok", 17 }, { "thunderbolts", 11 },
            };
            foreach (var kv in scenTotals)
                Check(CardDatabase.Scenario(kv.Key).Encounter.Count == kv.Value,
                    $"구간10 {kv.Key} 조우 세트 {kv.Value}장",
                    CardDatabase.Scenario(kv.Key).Encounter.Count.ToString());
            var modTotals = new Dictionary<string, int>
            {
                { "supersonic", 6 }, { "the_leaper", 6 }, { "shield", 5 },
                { "shield_executive_board", 3 }, { "extreme_risk", 6 },
                { "growing_strong", 6 }, { "techno", 6 }, { "whiteout", 6 },
                { "trickster_magic", 7 }, { "mighty_avengers", 5 },
                { "the_initiative", 5 },
            };
            foreach (var kv in modTotals)
                Check(CardDatabase.Module(kv.Key).Cards.Count == kv.Value,
                    $"구간10 모듈러 {kv.Key} {kv.Value}장",
                    CardDatabase.Module(kv.Key).Cards.Count.ToString());

            // ── 확정 1: 엔 사바 누르 단독 구성에 아포칼립스의 시대 모듈러 없음
            var enSabah = CardDatabase.Scenario("en_sabah_nur");
            Check(enSabah.FixedModules.SequenceEqual(new[] { "celestial_tech", "clan_akkaba" }),
                "엔 사바 누르 고정 모듈러 2종(셀레스티얼 기술·아카바 일족)",
                string.Join(",", enSabah.FixedModules));
            var enDeck = CardDatabase.BuildEncounter(enSabah,
                CardDatabase.Module(enSabah.Recommend));
            Check(!enDeck.Contains("45164") && !enDeck.Contains("45165"),
                "엔 사바 누르 단독 조우 덱에 캠페인 전용 카드(45164·45165) 없음");

            // ── 확정 2: 썬더볼츠 선택 풀 10종 (영웅 팩 세트 포함)
            Check(Game.W93ThunderboltModuleKeys.Length == 10,
                "썬더볼츠 모듈러 풀 10종", Game.W93ThunderboltModuleKeys.Length.ToString());
            Check(Game.W93ThunderboltElite["extreme_risk"] == "51039" &&
                  Game.W93ThunderboltElite["growing_strong"] == "52035" &&
                  Game.W93ThunderboltElite["techno"] == "53038" &&
                  Game.W93ThunderboltElite["whiteout"] == "54034",
                "영웅 팩 썬더볼트 정예 하수인 매핑(조이스틱·아틀라스·픽서·블리자드)");
            Check(CardDatabase.Scenario("thunderbolts").Modules.Count == 10,
                "썬더볼츠 시나리오 modules 목록 10종");
            var tbSetup = new GameSetup("thunderbolts", Difficulty.Normal,
                "gravitational_pull", "spider-man");
            tbSetup.MultiModules = new List<string> { "extreme_risk", "growing_strong" };
            Game tb = new Game(ui, 1010);
            tb.NewGame(tbSetup);
            Check(tb.W93Modules.SequenceEqual(new[] { "extreme_risk", "growing_strong" }),
                "영웅 팩 썬더볼트 세트 선택 유지", string.Join(",", tb.W93Modules));
            Check(tb.Minions.Any(m => m.Def.Code == "51039") ||
                  tb.Minions.Any(m => m.Def.Code == "52035"),
                "선택한 정예 하수인 1명이 공개되어 교전 중");
            Check(tb.EncounterDeck.Any(c => c.Def.Code == "51042") &&
                  tb.EncounterDeck.Any(c => c.Def.Code == "52038"),
                "영웅 팩 세트 나머지 카드가 조우 덱에 섞임");

            // ── 확정 3: 캠페인 바트록 — 경계 수준에 시나리오 1 기록만큼 위협
            Game batroc = NewSetup(ui, "batroc", Difficulty.Normal,
                "aim_science", "spider-man");
            Check(batroc.W92Alert != null && batroc.W92Alert.Threat == 0,
                "바트록 셋업 경계 수준 위협 0에서 시작");
            batroc.Progress = new Progress(new ProgressData()) { AutoSave = false };
            AoSCampaign campB = batroc.Progress.AoSOf("spider-man");
            campB.Scenario1Count = 3;
            batroc.W94CampaignSetup();
            Check(batroc.W92Alert.Threat == 3,
                "캠페인 승계: 경계 수준 위협 3(시나리오 1 하수인+부가 음모 수)",
                batroc.W92Alert.Threat.ToString());

            // ── 확정 4: 캠페인 M.O.D.O.K. — 잠금 카운터 +3 뒤 구출 포로 수만큼 제거
            Game modok = NewSetup(ui, "modok", Difficulty.Normal,
                "scientist_supreme", "spider-man");
            Check(modok.W93HoldingCell != null && modok.W93HoldingCell.Counters == 2,
                "M.O.D.O.K. 셋업 구금실 잠금 카운터 2개(1인)");
            modok.Progress = new Progress(new ProgressData()) { AutoSave = false };
            AoSCampaign campM = modok.Progress.AoSOf("spider-man");
            campM.Scenario2Rescued = 2;
            modok.W94CampaignSetup();
            Check(modok.W93HoldingCell != null && modok.W93HoldingCell.Counters == 3,
                "캠페인 승계: 잠금 카운터 2+3-2=3개",
                modok.W93HoldingCell == null ? "null" : modok.W93HoldingCell.Counters.ToString());

            // ── 확정 5: 이사회 모듈러 캠페인 밖 사용 — 이사 환경 3명·비밀 카운터 2개씩
            Game rhino = NewSetup(ui, "rhino", Difficulty.Normal,
                "shield_executive_board", "spider-man");
            Check(rhino.W94BoardEnvironments().Count == 3 &&
                  rhino.W94BoardEnvironments().All(c => c.Counters == 2),
                "이사회 모듈러: 이사 환경 3명 각 비밀 카운터 2개",
                rhino.W94BoardEnvironments().Count.ToString());
            Check(rhino.EncounterDeck.Count(c =>
                      c.Def.Code.StartsWith("50184", StringComparison.Ordinal)) == 3,
                "이사회 모듈러: A.I.M. 방해 3장이 조우 덱에");
        }
    }
}
