using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 시나리오 구성 전수조사 구간1 피클 보고서 검수 (2026-12-26).
    /// 확정: 울트론 빌런 stage 필드. 근사 수정: 셋업 순서
    /// (1A 셋업 → 1B 공개 → 전문가 빌런 공개, RRG Appendix II 12a→12b→12c).
    /// 판단 2건(고블린 팩 modules 표기, baseThreatFixed 0 표기)은 현행 유지.
    /// </summary>
    public static partial class Program
    {
        private static int LogIndex(Game g, string needle) =>
            g.Log.FindIndex(l => l.Contains(needle));

        private static void ScenarioAudit1_20261226(StubUi ui)
        {
            Section("시나리오 구성 전수조사 구간1 검수 — 라이노~돌연변이 화학식·모듈러 1~12");
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── 구성 장수 (실물 세트 장수와 일치 확인)
            var scenTotals = new Dictionary<string, int>
            {
                { "rhino", 17 }, { "klaw", 16 }, { "ultron", 18 },
                { "risky_business", 18 }, { "mutagen_formula", 26 },
            };
            foreach (var kv in scenTotals)
                Check(CardDatabase.Scenario(kv.Key).Encounter.Count == kv.Value,
                    $"구간1 {kv.Key} 조우 세트 {kv.Value}장",
                    CardDatabase.Scenario(kv.Key).Encounter.Count.ToString());

            var moduleTotals = new Dictionary<string, int>
            {
                { "a_mess_of_things", 5 }, { "acolytes", 7 }, { "anachronauts", 9 },
                { "armadillo", 6 }, { "armies_of_titan", 6 }, { "band_of_badoon", 10 },
                { "beasty_boys", 4 }, { "black_order", 4 }, { "bomb_scare", 6 },
                { "brotherhood", 8 }, { "brothers_grimm", 5 }, { "children_of_thanos", 5 },
            };
            foreach (var kv in moduleTotals)
                Check(CardDatabase.Module(kv.Key).Cards.Count == kv.Value,
                    $"구간1 모듈러 {kv.Key} {kv.Value}장",
                    CardDatabase.Module(kv.Key).Cards.Count.ToString());

            // ── 확정: 울트론 빌런 stage 표기
            Check(CardDatabase.Get("01134").Stage == "I" &&
                  CardDatabase.Get("01135").Stage == "II" &&
                  CardDatabase.Get("01136").Stage == "III",
                "울트론 01134·01135·01136 stage I·II·III");

            // ── 판단 현행 유지: 고블린 팩 modules 표기·추천
            Check(CardDatabase.Scenario("risky_business").Recommend == "goblin_gimmicks" &&
                  CardDatabase.Scenario("mutagen_formula").Recommend == "goblin_gimmicks" &&
                  CardDatabase.Scenario("risky_business").Modules.Count == 4,
                "위험한 사업·돌연변이 화학식 추천 고블린 대소동, 팩 동봉 4종 표기 유지");

            // ── 근사 수정: 전문가 돌연변이 화학식 — 고블린 노예 배치(1A) 뒤 빌런 공개
            Game mut = NewSetup(ui, "mutagen_formula", Difficulty.Expert,
                "goblin_gimmicks", "spider-man", 101);
            int thrallIdx = LogIndex(mut, "고블린 노예가 당신과 교전");
            int goblinIdx = LogIndex(mut, "그린 고블린 (II) 공개");
            Check(thrallIdx >= 0 && goblinIdx > thrallIdx,
                "전문가 돌연변이 화학식: 1A 고블린 노예 뒤 빌런 공개",
                $"thrall={thrallIdx} goblin={goblinIdx}");
            Check(mut.Minions.Any(c => c.Def.Code == "02024") &&
                  mut.Players[0].FacedownEncounters.Count == 2,
                "전문가 돌연변이 화학식: 노예 교전 + 뒷면 조우 2장",
                mut.Players[0].FacedownEncounters.Count.ToString());

            // ── 근사 수정: 전문가 라이노 — 부수고 털고(01107) 공개가 셋업 뒤 1회
            Game rhino = NewSetup(ui, "rhino", Difficulty.Expert,
                "bomb_scare", "spider-man", 102);
            Check(rhino.SideSchemes.Count(c => c.Def.Code == "01107") == 1,
                "전문가 라이노: 부수고 털고 1장 공개",
                rhino.SideSchemes.Count(c => c.Def.Code == "01107").ToString());

            // ── 근사 수정: 2인 클로 — 방어 네트워크(1A)가 1B 하수인 탐색보다 먼저
            var klawSetup = new GameSetup("klaw", Difficulty.Normal,
                "masters_of_evil", "spider-man")
            { PlayerCount = 2, HeroKey2 = "captain-marvel" };
            Game klaw = new Game(ui, 103);
            klaw.NewGame(klawSetup);
            Check(klaw.SideSchemes.Any(c => c.Def.Code == "01125"),
                "2인 클로: 방어 네트워크 플레이에 놓임");
            Check(klaw.Minions.Count >= 1 &&
                  !klaw.EncounterDiscard.Any(c => c.Def.Code == "01125"),
                "2인 클로: 1B 하수인 탐색에서 방어 네트워크가 버려지지 않음");

            // ── 근사 수정: 2인 울트론 — 드론 환경(1A) 뒤 각 플레이어 드론(1B)
            var ultronSetup = new GameSetup("ultron", Difficulty.Normal,
                "under_attack", "spider-man")
            { PlayerCount = 2, HeroKey2 = "captain-marvel" };
            Game ultron = new Game(ui, 104);
            ultron.NewGame(ultronSetup);
            int envIdx = LogIndex(ultron, "울트론 드론 환경 카드를 플레이에 놓습니다");
            int droneIdx = LogIndex(ultron, "진홍색 두건 (1B): 각 플레이어");
            Check(envIdx >= 0 && droneIdx > envIdx,
                "2인 울트론: 1A 드론 환경 뒤 1B 드론 배치",
                $"env={envIdx} drone={droneIdx}");
            Check(ultron.Minions.Count(c => c.Def.Code == "drone") == 2,
                "2인 울트론: 뒷면 드론 2장",
                ultron.Minions.Count(c => c.Def.Code == "drone").ToString());

            // ── 근사 수정: 전문가 클로 — "불멸의" 클로 탐색이 셋업 뒤 1회
            Game klawEx = NewSetup(ui, "klaw", Difficulty.Expert,
                "masters_of_evil", "spider-man", 105);
            Check(klawEx.SideSchemes.Any(c => c.Def.Code == "01125") &&
                  klawEx.SideSchemes.Count(c => c.Def.Code == "01127") == 1,
                "전문가 클로: 방어 네트워크 + \"불멸의\" 클로 1장");
        }
    }
}
