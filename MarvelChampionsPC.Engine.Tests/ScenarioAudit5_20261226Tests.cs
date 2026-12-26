using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 시나리오 구성 전수조사 구간5 (2026-12-26) — 헬라·로키·더 후드·
    /// 샌드맨·베놈과 모듈러 48~58(약탈의 거리~레이디 데스스트라이크).
    /// 확정 오류 수정분: 전문가 샌드맨 (II) '공개될 때'(밀려드는 모래)가
    /// 도시의 거리 배치 전에 해결돼 사라지던 것을 배치 뒤로 미룸.
    /// </summary>
    public static partial class Program
    {
        private static void ScenarioAudit5_20261226(StubUi ui)
        {
            Section("시나리오 구성 전수조사 구간5 — 헬라~베놈·모듈러 48~58");
            ui.Chooser = p => 0;

            // ── 구성 장수 (룰북 Encounter Deck 세트 대조)
            var scenTotals = new Dictionary<string, int>
            {
                { "hela", 16 }, { "loki", 15 }, { "the_hood", 10 },
                { "sandman", 18 }, { "venom", 18 },
            };
            foreach (var kv in scenTotals)
                Check(CardDatabase.Scenario(kv.Key).Encounter.Count == kv.Value,
                    $"구간5 {kv.Key} 조우 세트 {kv.Value}장",
                    CardDatabase.Scenario(kv.Key).Encounter.Count.ToString());
            var modTotals = new Dictionary<string, int>
            {
                { "streets_of_mayhem", 4 }, { "symbiotic_strength", 9 },
                { "temporal", 7 }, { "the_doomsday_chair", 6 },
                { "under_attack", 5 }, { "weap_master", 5 },
                { "whispers_of_paranoia", 5 }, { "wrecking_crew_modular", 7 },
                { "zero_tolerance", 7 }, { "zzzax", 7 }, { "deathstrike", 6 },
            };
            foreach (var kv in modTotals)
                Check(CardDatabase.Module(kv.Key).Cards.Count == kv.Value,
                    $"구간5 모듈러 {kv.Key} {kv.Value}장",
                    CardDatabase.Module(kv.Key).Cards.Count.ToString());

            // ── 빌런 단계·메인 음모·고정 모듈러 (룰북·1A Contents 대조)
            Check(CardDatabase.Scenario("hela").FixedModules.SequenceEqual(
                      new[] { "legions_of_hel", "frost_giants" }) &&
                  CardDatabase.Scenario("hela").Main.Select(m => m.Threat).SequenceEqual(new[] { 18 }),
                "헬라 고정 헬의 군단·서리 거인, 메인 목표 18");
            Check(CardDatabase.Scenario("loki").FixedModules.SequenceEqual(
                      new[] { "enchantress", "frost_giants" }) &&
                  CardDatabase.Scenario("loki").Main.Select(m => m.Threat).SequenceEqual(new[] { 12 }),
                "로키 고정 인챈트리스·서리 거인, 메인 목표 12");
            Check(CardDatabase.Scenario("the_hood").Normal.SequenceEqual(new[] { "24001", "24002" }) &&
                  CardDatabase.Scenario("the_hood").Expert.SequenceEqual(new[] { "24002", "24003" }) &&
                  CardDatabase.Scenario("the_hood").Main.Select(m => m.Threat).SequenceEqual(new[] { 5, 8, 10 }),
                "더 후드 빌런 I·II / 전문가 II·III, 메인 목표 5/8/10");
            Check(CardDatabase.Scenario("sandman").Normal.SequenceEqual(new[] { "27061", "27062" }) &&
                  CardDatabase.Scenario("sandman").Expert.SequenceEqual(new[] { "27062", "27063" }) &&
                  CardDatabase.Scenario("sandman").FixedModules.SequenceEqual(new[] { "down_to_earth" }) &&
                  CardDatabase.Scenario("sandman").Main.Select(m => m.Threat).SequenceEqual(new[] { 9 }),
                "샌드맨 빌런 I·II / 전문가 II·III, 고정 땅으로 내려오다, 메인 목표 9");
            Check(CardDatabase.Scenario("venom").Normal.SequenceEqual(new[] { "27073", "27074" }) &&
                  CardDatabase.Scenario("venom").Expert.SequenceEqual(new[] { "27074", "27075" }) &&
                  CardDatabase.Scenario("venom").FixedModules.SequenceEqual(new[] { "down_to_earth" }) &&
                  CardDatabase.Scenario("venom").Main.Select(m => m.Threat).SequenceEqual(new[] { 10 }),
                "베놈 빌런 I·II / 전문가 II·III, 고정 땅으로 내려오다, 메인 목표 10");

            // ── 헬라 셋업: 오딘 포로 부착, 그니파헬리르+가름 공개, 나머지 따로 놓음
            Game hela = NewSetup(ui, "hela", Difficulty.Normal, "legions_of_hel", "spider-man", 501);
            Check(hela.Villain.Def.Code == "21136a" &&
                  hela.MainScheme.Attachments.Any(c => c.Def.Code == "21139a") &&
                  hela.SideSchemes.Any(s => s.Def.Code == "21140") &&
                  hela.Minions.Any(m => m.Def.Code == "21143") &&
                  new[] { "21142", "21141", "21144", "21145", "21139b" }
                      .All(code => hela.SetAside.Any(c => c.Def.Code == code)),
                "헬라 셋업: A면 시작, 오딘(포로) 메인 부착, 그니파헬리르·가름 공개, 사슬 나머지 따로 놓음");
            Game helaEx = NewSetup(ui, "hela", Difficulty.Expert, "legions_of_hel", "spider-man", 502);
            Check(helaEx.Villain.Def.Code == "21137a",
                "헬라 전문가 셋업: B면(21137a)으로 시작");

            // ── 로키 셋업: 5종 중 무작위 1명, 나머지 따로, 건틀렛 장착, 스톤 덱, 아스가르드의 전쟁
            Game loki = NewSetup(ui, "loki", Difficulty.Normal, "enchantress", "spider-man", 503);
            Check(new[] { "21160", "21161", "21162", "21163", "21164" }.Contains(loki.Villain.Def.Code) &&
                  loki.MtsLokiSetAside.Count == 4 &&
                  loki.Villain.Attachments.Any(c => c.Def.Code == "21129") &&
                  loki.SideSchemes.Any(s => s.Def.Code == "21167"),
                "로키 셋업: 무작위 로키 1명 + 따로 놓은 4명, 인피니티 건틀렛 장착, 아스가르드의 전쟁 공개");
            Check(loki.MtsLokiWinTarget == 2,
                "로키 표준 승리 조건: 로키 2명 격파");
            Game lokiEx = NewSetup(ui, "loki", Difficulty.Expert, "enchantress", "spider-man", 504);
            Check(lokiEx.MtsLokiWinTarget == 3,
                "로키 전문가 승리 조건: 로키 3명 격파");

            // ── 더 후드 셋업: 모듈러 7종 중 1종 조우 덱, 6종 따로 놓음
            Game hood = NewSetup(ui, "the_hood", Difficulty.Normal, "", "spider-man", 505);
            Check(hood.Villain.Def.Code == "24001" && hood.HoodSetAsideSets.Count == 6,
                "더 후드 셋업: (I) 시작, 모듈러 6종 따로 놓음",
                hood.HoodSetAsideSets.Count.ToString());
            Game hoodEx = NewSetup(ui, "the_hood", Difficulty.Expert, "", "spider-man", 506);
            Check(hoodEx.Villain.Def.Code == "24002" && hoodEx.HoodSetAsideSets.Count == 5,
                "더 후드 전문가 셋업: (II) 공개로 따로 놓은 모듈러 1종이 조우 덱에 섞여 5종 남음",
                hoodEx.HoodSetAsideSets.Count.ToString());

            // ── 샌드맨 셋업: 도시의 거리 + 모래 카운터 4개
            Game sand = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider", 507);
            Check(sand.SmCityStreets != null && sand.SmCityStreets.Counters == 4,
                "샌드맨 셋업: 도시의 거리 모래 카운터 4개",
                sand.SmCityStreets != null ? sand.SmCityStreets.Counters.ToString() : "null");

            // ── 확정: 전문가 샌드맨 (II) '공개될 때' 밀려드는 모래가 셋업에서 해결됨
            Game sandEx = NewSetup(ui, "sandman", Difficulty.Expert, "down_to_earth", "ghost-spider", 508);
            Check(sandEx.Villain.Def.Code == "27062" &&
                  sandEx.SmCityStreets != null && sandEx.SmCityStreets.Counters == 5 &&
                  sandEx.EncounterDiscard.Count == 5,
                "전문가 샌드맨 셋업: (II) 공개 밀려드는 모래로 카운터 4→5, 조우 덱 5장 버림",
                $"counters={(sandEx.SmCityStreets != null ? sandEx.SmCityStreets.Counters : -1)} discard={sandEx.EncounterDiscard.Count}");

            // ── 베놈 셋업: 종탑 고요 면, 전문가 (II) 공개로 이빨과 손톱 공개
            Game venom = NewSetup(ui, "venom", Difficulty.Normal, "down_to_earth", "ghost-spider", 509);
            Check(venom.AllPlay.Any(c => c.Def.Code == "27077a"),
                "베놈 셋업: 종탑(고요 면)이 플레이 영역에 있음");
            Game venomEx = NewSetup(ui, "venom", Difficulty.Expert, "down_to_earth", "ghost-spider", 510);
            Check(venomEx.Villain.Def.Code == "27074" &&
                  venomEx.SideSchemes.Any(s => s.Def.Code == "27081"),
                "전문가 베놈 셋업: (II) 공개로 이빨과 손톱 부가 음모가 공개됨");
        }
    }
}
