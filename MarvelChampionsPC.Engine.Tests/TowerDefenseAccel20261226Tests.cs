using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 결정 사안 12 — 타워 디펜스 가속 토큰 음모별 추적(2026-12-26).
    /// 가속 토큰은 두 메인 음모 중 고른 쪽에만 놓이고, 빌런 페이즈 1단계
    /// 위협도 그 음모에만 더해진다. 전역 MainAccel 합산으로 양쪽에 더하던
    /// 옛 동작으로 돌아가지 않는지 확인한다.
    /// </summary>
    public static partial class Program
    {
        private static void TowerDefenseAccel20261226(StubUi ui)
        {
            Section("결정 사안 12 — 타워 디펜스 가속 토큰 음모별 추적 (2026-12-26)");

            string module = CardDatabase.Scenario("tower_defense").Recommend;
            Game g = NewSetup(ui, "tower_defense", Difficulty.Normal, module, "spider-man", 61235);
            Check(g.TdSchemes.Count == 2 && g.TdAccelTotal == 0,
                "타워 디펜스 시작 — 메인 음모 2장·가속 토큰 0");

            // ── 1) 토큰 놓기 — 고른 음모에만 쌓인다
            string promptTitle = "";
            int optionCount = 0;
            ui.Chooser = p =>
            {
                if (p.Title == "가속 토큰") { promptTitle = p.Title; optionCount = p.Options.Count; return 1; }
                return 0;
            };
            g.PlaceAccelerationTokenOnMain("테스트", null);
            Check(promptTitle == "가속 토큰" && optionCount == 2,
                "가속 토큰을 놓을 때 음모 선택 창이 뜬다");
            Check(g.TdAccel[0] == 0 && g.TdAccel[1] == 1 && g.MainAccel == 0,
                "고른 두 번째 음모에만 토큰이 놓인다(전역 합산 아님)",
                $"[{g.TdAccel[0]},{g.TdAccel[1]}] MainAccel={g.MainAccel}");

            ui.Chooser = p => p.Title == "가속 토큰" ? 0 : 0;
            g.PlaceAccelerationTokenOnMain("테스트", null);
            g.PlaceAccelerationTokenOnMain("테스트", null);
            Check(g.TdAccel[0] == 2 && g.TdAccel[1] == 1 && g.TdAccelTotal == 3,
                "음모별로 따로 쌓인다 [2,1]");
            Check(g.TdAccelOf(g.TdSchemes[0]) == 2 && g.TdAccelOf(g.TdSchemes[1]) == 1,
                "TdAccelOf가 음모별 개수를 돌려준다");
            Check(g.W74AccelTokens == 3, "가속 토큰 총개수 판정은 두 음모 합계다");

            // 공통 가속 합계에는 음모별 토큰이 들어가지 않는다(양쪽 중복 방지).
            int accelBefore = g.AccelTotal();
            g.TdAccel[0] += 5;
            Check(g.AccelTotal() == accelBefore,
                "음모별 토큰은 공통 가속 합계에 포함되지 않는다");
            g.TdAccel[0] -= 5;

            // ── 2) 빌런 페이즈 1단계 — 토큰이 놓인 음모에만 더해진다
            g.Threat = 1;
            g.TdSchemes[1].Threat = 1;
            int esc = g.CurrentMainStage != null ? g.CurrentMainStage.Esc : 1;
            int baseAmount = esc * g.PlayerCount + g.AccelTotal();
            ui.Chooser = p => 0;
            g.TdVillainPhaseStepOne();
            Check(g.Threat == 1 + baseAmount + 2,
                "첫 번째 음모 — 기본 위협 + 이 음모 토큰 2",
                $"위협 {g.Threat} / 기대 {1 + baseAmount + 2}");
            Check(g.TdSchemes[1].Threat == 1 + baseAmount + 1,
                "두 번째 음모 — 기본 위협 + 이 음모 토큰 1",
                $"위협 {g.TdSchemes[1].Threat} / 기대 {1 + baseAmount + 1}");
            Check(g.Log.Any(l => l.Contains("이 음모 가속 토큰 2"))
                  && g.Log.Any(l => l.Contains("이 음모 가속 토큰 1")),
                "로그에 음모별 토큰 위협이 따로 남는다");

            // ── 3) 토큰 제거 — 양쪽에 있으면 고른 쪽에서 뺀다
            ui.Chooser = p => p.Title == "가속 토큰 제거" ? 1 : 0;
            Check(g.TdRemoveAccelToken("테스트") && g.TdAccel[0] == 2 && g.TdAccel[1] == 0,
                "제거 선택 — 두 번째 음모 토큰만 빠진다");
            ui.Chooser = p => 0;
            Check(g.TdRemoveAccelToken("테스트") && g.TdAccel[0] == 1,
                "한쪽에만 있으면 선택 없이 그쪽에서 뺀다");
            g.TdAccel[0] = 0;
            Check(!g.TdRemoveAccelToken("테스트"), "토큰이 없으면 제거되지 않는다");

            // ── 4) 다른 시나리오에서는 기존 전역 동작 유지
            Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61236);
            bool prompted = false;
            ui.Chooser = p => { if (p.Title == "가속 토큰") prompted = true; return 0; };
            g2.PlaceAccelerationTokenOnMain("테스트", null);
            Check(!prompted && g2.MainAccel == 1 && g2.TdAccelTotal == 0,
                "일반 시나리오 — 선택 창 없이 메인 음모 가속 토큰 1개");
        }
    }
}
