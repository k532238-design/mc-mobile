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

        /// <summary>
        /// 강화 봇 이상(2026-12-26, maria-hill vs tower_defense expert seed 20757925) —
        /// 네메시스 환경 지배된 무고한 이들(50032)이 들어오며 어벤져스 타워(21100a)가
        /// 조우 버린 더미로 밀려났는데 TdTower 추적은 남아, 피해 9점에서 손상 면으로
        /// 뒤집힐 때 옛 면이 버린 더미와 게임제외 양쪽에 남는 인스턴스 중복이 됐다.
        /// 타워는 시나리오 패배 조건 환경이라 다른 환경에 밀려나지 않아야 하고,
        /// 옛 면 보존은 버린 더미 잔재도 함께 치워야 한다.
        /// </summary>
        private static void TowerDefenseEnv20261226(StubUi ui)
        {
            Section("타워 디펜스 — 다른 환경이 들어와도 어벤져스 타워는 밀려나지 않는다 (2026-12-26)");

            string module = CardDatabase.Scenario("tower_defense").Recommend;
            Game g = NewSetup(ui, "tower_defense", Difficulty.Expert, module, "maria-hill", 20757925);
            Card tower = g.TdTower;
            Check(tower != null && tower.Def.Code == "21100a" && g.AllPlay.Contains(tower),
                "셋업 — 어벤져스 타워 (요새)가 플레이 영역에 있다");

            // 네메시스 환경 진입 — 타워는 남고 새 환경도 들어온다
            Card env = g.NewCard("50032");
            g.PutEnvironment(env);
            Check(g.AllPlay.Contains(tower) && !g.EncounterDiscard.Contains(tower),
                "지배된 무고한 이들 진입 후에도 타워가 플레이 영역에 남는다");
            Check(g.AllPlay.Contains(env), "새 환경도 플레이 영역에 들어온다");

            // 피해가 차서 손상 면으로 뒤집혀도 옛 면은 게임제외 한 곳에만 있다
            g.TdDamageTower(g.TdTowerCap, "테스트");
            Check(g.TdTower != null && g.TdTower.Def.Code == "21100" && g.AllPlay.Contains(g.TdTower),
                "피해 상한 — 손상 면으로 뒤집혀 플레이 영역에 있다");
            Check(g.RemovedFromGame.Contains(tower) && !g.EncounterDiscard.Contains(tower)
                  && !g.AllPlay.Contains(tower),
                "옛 요새 면은 게임제외에만 있고 버린 더미·플레이 영역에 중복되지 않는다");

            // 손상 면도 다른 환경에 밀려나지 않는다(패배 조건 유지)
            Card damaged = g.TdTower;
            g.PutEnvironment(g.NewCard("50032"));
            Check(g.AllPlay.Contains(damaged) && !g.EncounterDiscard.Contains(damaged),
                "손상 면도 다른 환경 진입에 밀려나지 않는다");

            // 방어선 — 옛 면이 이미 버린 더미에 있어도 보존 시 그 잔재를 치운다
            Game g2 = NewSetup(ui, "tower_defense", Difficulty.Normal, module, "spider-man", 61237);
            Card old = g2.TdTower;
            foreach (PlayerState pl in g2.Players) pl.Play.Remove(old);
            old.Zone = Zone.EncounterDiscard;
            g2.EncounterDiscard.Add(old);
            g2.TdDamageTower(g2.TdTowerCap, "테스트");
            Check(g2.RemovedFromGame.Contains(old) && !g2.EncounterDiscard.Contains(old),
                "버린 더미에 있던 옛 면도 뒤집힐 때 게임제외 한 곳으로만 간다");
        }
    }
}
