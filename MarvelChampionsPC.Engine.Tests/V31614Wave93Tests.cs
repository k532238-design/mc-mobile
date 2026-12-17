using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.14 (Wave 9-3) — 에이전트 오브 쉴드 구간 (c):
    /// M.O.D.O.K. · 썬더볼츠 시나리오와 모듈러 7종(50103~50164).
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 등록·수치·헬퍼 판정만 확인한다.
    /// Program 등록 지점: Program.cs 메인 목록에 V31614Wave93(ui); 한 줄 추가.
    /// </summary>
    public static partial class Program
    {
        private static void V31614Wave93(StubUi ui)
        {
            Section("v3.16.14 — 에이전트 오브 쉴드 (M.O.D.O.K. · 썬더볼츠)");

            string[] must =
            {
                "50103a", "50103b", "50104a", "50104b",
                "50105a", "50105b", "50106a", "50106b", "50107a", "50107b", "50108a", "50108b",
                "50109", "50110", "50111", "50112", "50113", "50114", "50115", "50116",
                "50117", "50118", "50119", "50120", "50121", "50122", "50123", "50124",
                "50125", "50126", "50127", "50128",
                "50129a", "50129b", "50130a", "50130b", "50131a", "50131b",
                "50132", "50133", "50134", "50135", "50136", "50137", "50138",
                "50139", "50140", "50141", "50142",
                "50143", "50144", "50145", "50146", "50147",
                "50148", "50149", "50150", "50151",
                "50152", "50153", "50154", "50155",
                "50156", "50157", "50158", "50159", "50160",
                "50161", "50162", "50163", "50164",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "구간 (c) 카드 71면 등록", "없는 코드 " + missing);

            // 수치 — M.O.D.O.K. 체력은 인당 값이 아니다.
            var modokA = CardDatabase.Get("50103a");
            var modokB = CardDatabase.Get("50103b");
            Check(modokA.Sch == 2 && modokA.Atk == 1 && modokA.Hp == 10 && !modokA.HpPerHero,
                "M.O.D.O.K. (A) 암약 2 · 공격 1 · 체력 10 고정");
            Check(modokB.Sch == 3 && modokB.Atk == 1 && modokB.Hp == 14 && !modokB.HpPerHero,
                "M.O.D.O.K. (B) 암약 3 · 공격 1 · 체력 14 고정");
            Check(CardDatabase.Get("50113").Qty == 4 && CardDatabase.Get("50113").Hp == 5,
                "어댑토이드 4장 · 체력 5");

            // 수치 — 시티즌 V 체력은 인당 값이다.
            var citizenA = CardDatabase.Get("50129a");
            var citizenB = CardDatabase.Get("50129b");
            Check(citizenA.Sch == 2 && citizenA.Atk == 2 && citizenA.Hp == 12 && citizenA.HpPerHero,
                "시티즌 V (A) 암약 2 · 공격 2 · 체력 12[per_hero]");
            Check(citizenB.Sch == 3 && citizenB.Atk == 2 && citizenB.Hp == 16 && citizenB.HpPerHero,
                "시티즌 V (B) 암약 3 · 공격 2 · 체력 16[per_hero]");

            // 번역 확정 명칭
            Check(CardDatabase.Get("50108b").Ko == "힘센 인휴먼", "50108b = 힘센 인휴먼");
            Check(CardDatabase.Get("50125").Ko == "최고 과학자", "50125 = 최고 과학자");
            Check(CardDatabase.Get("50144").Ko == "고체 음파 구조물", "50144 = 고체 음파 구조물");
            Check(CardDatabase.Get("50119").Ko == "역공학", "50119 = 역공학");
            Check(CardDatabase.Get("50153").Ko == "방사선 피폭", "50153 = 방사선 피폭");

            // 키워드 본문 파싱 — 승리/악당/쇄도
            Check(CardDatabase.Get("50125").VictoryValue == -1, "최고 과학자 승리 -1");
            Check(CardDatabase.Get("50126").VictoryValue == -1, "모니카 라파치니 승리 -1");
            Check(!CardDatabase.Get("50126").Villainous, "모니카는 기본 악당이 아니다(조건부)");
            foreach (string elite in new[] { "50139", "50143", "50148", "50152", "50156", "50161" })
                Check(CardDatabase.Get(elite).VictoryValue == 1
                    && CardDatabase.Get(elite).Villainous,
                    elite + " 정예 썬더볼트 승리 1 · 악당");
            Check(CardDatabase.Get("50128").Surge && CardDatabase.Get("50164").Surge,
                "외교 제재·장애물 코스 쇄도");

            // 특성 파싱 — A.I.M.은 하나의 특성이다.
            Check(Game.TraitsContain(CardDatabase.Get("50125").Traits, "A.I.M."),
                "최고 과학자 [[A.I.M.]] 특성");
            Check(Game.TraitsContain(CardDatabase.Get("50139").Traits, "Thunderbolt"),
                "문스톤 [[썬더볼트]] 특성");
            Check(Game.TraitsContain(CardDatabase.Get("50105b").Traits, "Rescued"),
                "비행 인휴먼 [[구출됨]] 특성");

            // 시나리오·모듈러 등록
            var modok = CardDatabase.Scenario("modok");
            var thunder = CardDatabase.Scenario("thunderbolts");
            Check(modok != null && modok.Pack == "aos" && modok.Recommend == "scientist_supreme",
                "M.O.D.O.K. 시나리오 등록 · 권장 최고 과학자");
            Check(thunder != null && thunder.Pack == "aos" && thunder.ModulesPick > 0,
                "썬더볼츠 시나리오 등록 · 복수 모듈러");
            foreach (string key in new[]
            {
                "scientist_supreme", "gravitational_pull", "hard_sound",
                "pale_little_spider", "power_of_the_atom", "supersonic", "the_leaper"
            })
                Check(CardDatabase.Module(key) != null, "모듈러 등록: " + key);
            // 50103a는 M.O.D.O.K. 시나리오 세트 카드라 세트 소유(modok)가 접두(aos)보다 우선한다.
            Check(CardDatabase.PackOwner("50103a") == "modok", "M.O.D.O.K. 세트 팩 = modok",
                CardDatabase.PackOwner("50103a"));

            // 어댑토이드 개조 1B(50104b) — 패배는 조건부다(2026-12-17 감사 R005 재확인).
            // 원문: 완료되려 할 때 따로 빼 둔 환경을 1장 놓고, 그 뒤 따로 빼 둔 환경이
            // 없으면 패배, 아니면 위협을 모두 제거한다. 그래서 lose 플래그는 false 가 맞고
            // (true 면 난입 전에 무조건 패배), 판정은 W93ModokMainSchemeInterrupt 가 맡는다.
            Check(modok.Main.Count == 1 && modok.Main[0].Code == "50104b" && !modok.Main[0].Lose,
                "50104b 단계 lose=false — 조건부 패배라 무조건 패배 플래그가 아니다");
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };
            Game gm = NewSetup(ui, "modok", Difficulty.Normal, "scientist_supreme", "spider-man");
            gm.TestFreePlay = true;
            Check(gm.MainScheme != null && gm.MainScheme.Def.Code == "50104b"
                && gm.W93SetAsideAdaptoidEnvs.Count == 3,
                "M.O.D.O.K. 셋업 — 메인 음모 50104b · 따로 빼 둔 어댑토이드 환경 3장",
                gm.W93SetAsideAdaptoidEnvs.Count.ToString());
            gm.PlaceThreat(gm.MainScheme, 99, "테스트");
            Check(!gm.GameEnded && gm.Threat == 0 && gm.W93SetAsideAdaptoidEnvs.Count == 2,
                "50104b 1차 완료 — 환경 1장 공개·위협 제거, 패배 아님",
                $"ended={gm.GameEnded} threat={gm.Threat} aside={gm.W93SetAsideAdaptoidEnvs.Count}");
            gm.PlaceThreat(gm.MainScheme, 99, "테스트");
            Check(!gm.GameEnded && gm.Threat == 0 && gm.W93SetAsideAdaptoidEnvs.Count == 1,
                "50104b 2차 완료 — 환경 1장 공개·위협 제거, 패배 아님",
                $"ended={gm.GameEnded} threat={gm.Threat} aside={gm.W93SetAsideAdaptoidEnvs.Count}");
            gm.PlaceThreat(gm.MainScheme, 99, "테스트");
            Check(gm.GameEnded && gm.W93SetAsideAdaptoidEnvs.Count == 0,
                "50104b 3차 완료 — 마지막 환경을 놓고 따로 빼 둔 환경이 없어 패배",
                $"ended={gm.GameEnded} aside={gm.W93SetAsideAdaptoidEnvs.Count}");
        }
    }
}
