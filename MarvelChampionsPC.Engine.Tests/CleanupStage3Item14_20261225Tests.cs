using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 3단계 항목14(2026-12-25) — 근사2 교전 변경 훅.
    /// 블랙 스완 21182b "After Black Swan engages you, discard 1 card from
    /// your hand." 종전에는 등장 때만 처리돼, 효과로 교전 상대가 바뀌거나
    /// 교전 중이던 플레이어가 탈락해 승계할 때는 반응이 없었다.
    /// 교전 필드를 프로퍼티로 바꿔 전역 대입이 공용 훅을 거치게 하고,
    /// 등장 구간의 이중 대입(공개한 플레이어→첫 번째 플레이어)은 합쳐
    /// 한 번만, 임시 대입 후 되돌림·같은 플레이어 재대입·플레이 영역 밖
    /// 대입은 발동하지 않게 가드를 걸었다.
    /// </summary>
    public static partial class Program
    {
        private static void I14GiveHand(Game g, PlayerState p, int n, string code = "01088")
        {
            for (int i = 0; i < n; i++)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Hand;
                c.Owner = p;
                p.Hand.Add(c);
            }
        }

        /// <summary>블랙 스완을 p와 교전 중인 상태로 배열한다(배열 자체는 반응 없음).</summary>
        private static Card I14SwanEngaged(Game g, PlayerState p)
        {
            Card swan = g.NewCard("21182b");
            swan.MaxHp = 16;
            swan.EngagedWith = p;      // 아직 플레이 영역 밖 — 훅 가드로 발동하지 않는다
            swan.Zone = Zone.Play;
            g.Minions.Add(swan);
            return swan;
        }

        private static void CleanupStage3Item14_20261225(StubUi ui)
        {
            Section("정리 3단계 항목14 — 교전 변경 훅(블랙 스완) (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── 등장: 공개한 플레이어(p1)가 아니라 첫 번째 플레이어(p0)와 교전,
            //    버리기는 p0 한 번만(이중 대입 합침)
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                I14GiveHand(g, p0, 2); I14GiveHand(g, p1, 2);
                g.ActiveIndex = 1;
                Card swan = g.NewCard("21182b");
                g.PutMinion(swan, false);
                Check(swan.EngagedWith == p0 && p0.Hand.Count == 1 && p1.Hand.Count == 2,
                    "항목14 등장 — 첫 번째 플레이어와 교전하고 그 손패만 1장 버림",
                    $"engaged={swan.EngagedWith?.Index} p0={p0.Hand.Count} p1={p1.Hand.Count}");
            }

            // ── 효과로 교전 상대 변경: 새 상대가 버린다
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                I14GiveHand(g, p0, 2); I14GiveHand(g, p1, 2);
                Card swan = I14SwanEngaged(g, p0);
                Check(p0.Hand.Count == 2 && p1.Hand.Count == 2,
                    "항목14 배열 — 플레이 영역 밖 대입은 발동하지 않음");
                swan.EngagedWith = p1;
                Check(p1.Hand.Count == 1 && p0.Hand.Count == 2,
                    "항목14 교전 변경 — 새 교전 상대가 손에서 1장 버림");
                // 같은 플레이어 재대입은 새 교전이 아니다
                swan.EngagedWith = p1;
                Check(p1.Hand.Count == 1, "항목14 같은 플레이어 재교전 — 발동하지 않음");
                // 교전이 풀렸다 다시 교전하면 새 교전이다
                swan.EngagedWith = null;
                Check(p0.Hand.Count == 2 && p1.Hand.Count == 1,
                    "항목14 교전 해제 — 발동하지 않음");
                swan.EngagedWith = p0;
                Check(p0.Hand.Count == 1, "항목14 해제 뒤 재교전 — 다시 버림");
            }

            // ── 탈락 승계: 교전 중이던 플레이어가 쓰러지면 승계자가 버린다
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                I14GiveHand(g, p0, 2); I14GiveHand(g, p1, 2);
                Card swan = I14SwanEngaged(g, p0);
                g.DefeatPlayer(p0, "항목14 테스트");
                Check(swan.EngagedWith == p1 && p1.Hand.Count == 1,
                    "항목14 탈락 승계 — 승계한 플레이어가 손에서 1장 버림",
                    $"engaged={swan.EngagedWith?.Index} p1={p1.Hand.Count}");
            }

            // ── 본문 무효면 교전 변경에도 발동하지 않는다
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                I14GiveHand(g, p1, 2);
                Card swan = I14SwanEngaged(g, p0);
                g.VivianBlankedCards.Add(swan);
                swan.EngagedWith = p1;
                Check(p1.Hand.Count == 2, "항목14 본문 무효 — 교전 변경에도 버리지 않음");
            }

            // ── 공개 과정 중 격발: 공개가 끝난 뒤 해결
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                I14GiveHand(g, p1, 2);
                Card swan = I14SwanEngaged(g, p0);
                g.BeginRevealScope();
                swan.EngagedWith = p1;
                Check(p1.Hand.Count == 2, "항목14 공개 중 — 강제 반응 대기(아직 버리지 않음)");
                g.EndRevealScope();
                Check(p1.Hand.Count == 1, "항목14 공개 종료 뒤 — 대기한 강제 반응 해결");
            }

            // ── 임시 대입 후 되돌림(첨단 무장식 활성화 대상 교체)은 교전이 아니다
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                I14GiveHand(g, p0, 2); I14GiveHand(g, p1, 2);
                Card swan = I14SwanEngaged(g, p0);
                using (g.DeferEngagementHook())
                {
                    swan.EngagedWith = p1;
                    swan.EngagedWith = p0;
                }
                Check(p0.Hand.Count == 2 && p1.Hand.Count == 2 && swan.EngagedWith == p0,
                    "항목14 임시 대입 되돌림 — 합쳐져 취소, 아무도 버리지 않음");
            }

            // ── 셋업 단계 대입 가드
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                I14GiveHand(g, p1, 2);
                Card swan = I14SwanEngaged(g, p0);
                g.Phase = Phase.Setup;
                swan.EngagedWith = p1;
                g.Phase = Phase.Player;
                Check(p1.Hand.Count == 2, "항목14 셋업 단계 — 발동하지 않음");
            }

            // ── 시스템 충격(21185)만 있으면 버릴 수 없다(종전 등장 처리와 동일)
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                I14GiveHand(g, p1, 1, "21185");
                Card swan = I14SwanEngaged(g, p0);
                swan.EngagedWith = p1;
                Check(p1.Hand.Count == 1 && p1.Hand[0].Def.Code == "21185",
                    "항목14 시스템 충격만 있는 손패 — 버리지 않음");
            }

            // ── 떠났다 같은 플레이어와 재등장: 새 교전으로 다시 버린다
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0];
                I14GiveHand(g, p0, 3);
                g.ActiveIndex = 0;
                Card swan = g.NewCard("21182b");
                g.PutMinion(swan, false);
                Check(p0.Hand.Count == 2, "항목14 첫 등장 — 1장 버림");
                g.Minions.Remove(swan);
                g.ResetCard(swan);
                Check(swan.EngagedWith == null, "항목14 이탈 리셋 — 교전 상대가 끊김");
                g.PutMinion(swan, false);
                Check(swan.EngagedWith == p0 && p0.Hand.Count == 1,
                    "항목14 같은 플레이어와 재등장 — 새 교전으로 다시 1장 버림");
            }

            // ── 정신 지배에서 하수인으로 돌아오는 경로: 교전 대입이 Minions
            //    추가보다 먼저라 Zone 기준으로 발동해야 한다
            {
                Game g = CaDuo(ui);
                PlayerState p1 = g.Players[1];
                I14GiveHand(g, p1, 2);
                Card swan = g.NewCard("21182b");
                swan.Zone = Zone.Play;
                swan.MaxHp = 16;
                swan.EngagedWith = p1;
                g.Minions.Add(swan);
                Check(p1.Hand.Count == 1,
                    "항목14 하수인 복귀 — Minions 추가 전 대입도 교전으로 발동");
            }

            // ── 다른 하수인의 교전 변경은 이 훅으로 발동하지 않는다
            //    (바트록 등 다른 "교전하면" 카드는 종전 등장 경로 유지 — 남은 근사)
            {
                Game g = CaDuo(ui);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                I14GiveHand(g, p1, 2);
                Card m = g.NewCard("01182");
                m.Zone = Zone.Play; m.MaxHp = 10;
                m.EngagedWith = p0;
                g.Minions.Add(m);
                m.EngagedWith = p1;
                Check(p1.Hand.Count == 2, "항목14 다른 하수인 — 교전 변경 훅 무반응");
            }
        }
    }
}
