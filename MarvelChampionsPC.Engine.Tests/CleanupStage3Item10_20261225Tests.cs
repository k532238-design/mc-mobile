using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 3단계 항목10(2026-12-25) — 근사1 이탈 훅.
    /// 사이오닉 방패 37034: 장착 하수인이 플레이를 떠나려 할 때 대신 전부
    /// 치료하고 장착물을 버린다. 격파 경로뿐 아니라 버리기·섞기·제거·
    /// 뒷면 조우행 등 모든 leave play 경로에서 이탈이 취소돼야 한다.
    /// </summary>
    public static partial class Program
    {
        private static Card I10ShieldedMinion(Game g, string code, int damage = 1)
        {
            Card m = S35Minion(g, code);
            m.Damage = damage;
            Card shield = g.NewCard("37034");
            shield.Zone = Zone.Play;
            shield.Host = m;
            m.Attachments.Add(shield);
            return m;
        }

        private static void CleanupStage3Item10_20261225(StubUi ui)
        {
            Section("정리 3단계 항목10 — 이탈 훅(사이오닉 방패) (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── 버리기 공용 경로(DiscardFromPlay): 이탈 취소·전부 치료·방패만 버림
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card m = I10ShieldedMinion(g, "01182", 2);
                Card other = g.NewCard("01163");   // 다른 장착물은 남아야 한다
                other.Zone = Zone.Play; other.Host = m; m.Attachments.Add(other);
                Card shield = m.Attachments.First(a => a.Def.Code == "37034");
                g.DiscardFromPlay(m, "항목10 테스트");
                Check(g.Minions.Contains(m) && m.Damage == 0 && m.EngagedWith == g.Active,
                    "항목10 버리기 — 하수인이 남고 피해 전부 치료");
                Check(g.EncounterDiscard.Contains(shield) && !m.Attachments.Contains(shield) &&
                      m.Attachments.Contains(other),
                    "항목10 버리기 — 방패만 조우 버린 더미로, 다른 장착물은 유지");
                // 방패가 없으면 다음 버리기는 정상 이탈
                g.DiscardFromPlay(m, "항목10 테스트");
                Check(!g.Minions.Contains(m) && g.EncounterDiscard.Contains(m),
                    "항목10 버리기 — 방패 소모 뒤에는 정상적으로 떠남");
            }

            // ── 조우 버림 직접 경로(ToEncounterDiscard)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card m = I10ShieldedMinion(g, "01182", 1);
                g.ToEncounterDiscard(m);
                Check(g.Minions.Contains(m) && m.Damage == 0 && !g.EncounterDiscard.Contains(m),
                    "항목10 조우 버림 직접 — 이탈 취소·치료");
            }

            // ── 먼저 Minions에서 빼고 버리는 경로(W71·후드식): 되돌려 놓는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card m = I10ShieldedMinion(g, "01182", 1);
                g.W71DiscardMinionFromPlay(m);
                Check(g.Minions.Contains(m) && m.Damage == 0,
                    "항목10 W71 버림 — 먼저 빼도 Minions로 복원");
                Card m2 = I10ShieldedMinion(g, "01182", 1);
                g.Minions.Remove(m2);
                g.DiscardFromPlay(m2, "미스터 하이드");
                Check(g.Minions.Contains(m2) && m2.Damage == 0 && m2.EngagedWith == g.Active,
                    "항목10 후드식 버림 — Minions·교전 복원");
            }

            // ── 본문이 무효인 방패는 발동하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card m = I10ShieldedMinion(g, "01182", 1);
                g.VivianBlankedCards.Add(m.Attachments.First(a => a.Def.Code == "37034"));
                g.DiscardFromPlay(m, "항목10 테스트");
                Check(!g.Minions.Contains(m) && g.EncounterDiscard.Contains(m),
                    "항목10 본문 무효 방패 — 세이브 없이 떠남");
            }

            // ── 겹쳐 장착: 이탈 1회에 1장만 소모
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card m = I10ShieldedMinion(g, "01182", 1);
                Card s2 = g.NewCard("37034");
                s2.Zone = Zone.Play; s2.Host = m; m.Attachments.Add(s2);
                g.DiscardFromPlay(m, "항목10 테스트");
                Check(g.Minions.Contains(m) &&
                      m.Attachments.Count(a => a.Def.Code == "37034") == 1,
                    "항목10 겹침 — 한 번의 이탈에 방패 1장만 소모");
                m.Damage = 1;
                g.DiscardFromPlay(m, "항목10 테스트");
                Check(g.Minions.Contains(m) && m.Damage == 0 &&
                      m.Attachments.Count(a => a.Def.Code == "37034") == 0,
                    "항목10 겹침 — 두 번째 이탈에 남은 방패 소모");
            }

            // ── 취약 버림(50172): 상태가 돼 버려지는 대신 치료, 상태는 남는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card m = I10ShieldedMinion(g, "50172", 1);
                m.Status |= Status.Stunned;
                g.W94VulnerableCheck(m, Status.Stunned);
                Check(g.Minions.Contains(m) && m.Damage == 0 && m.Stunned,
                    "항목10 취약 버림 — 대신 치료하고 기절은 유지");
            }

            // ── 섞기(어댑토이드 부스트): 조우 덱행 대신 치료
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card m = I10ShieldedMinion(g, "50113", 1);
                g.BoostActivatingEnemy = m;
                Card boost = g.NewCard("50113");
                g.W93Boost(boost, false);
                Check(g.Minions.Contains(m) && m.Damage == 0 && !g.EncounterDeck.Contains(m),
                    "항목10 섞기 — 조우 덱에 섞이는 대신 치료");
            }

            // ── 게임에서 제거(W112RemoveFromGame)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card m = I10ShieldedMinion(g, "01182", 1);
                g.W112RemoveFromGame(m, "항목10 테스트");
                Check(g.Minions.Contains(m) && m.Damage == 0,
                    "항목10 게임 제거 — 제거 대신 치료");
            }

            // ── 뒷면 조우행(사이드와인더 62033): 부스트 카드가 버려져도 남는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card m = I10ShieldedMinion(g, "62033", 1);
                Card top = g.NewCard("01121");   // 별 부스트 능력문 카드
                top.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, top);
                {

                    int facedown = g.Active.FacedownEncounters.Count;
                    g.W115WhenAttacked(g.Identity, m);
                    Check(g.Minions.Contains(m) && m.Damage == 0 &&
                          g.Active.FacedownEncounters.Count == facedown,
                        "항목10 뒷면 조우행 — 대신 치료하고 교전 유지");
                }
            }

            // ── 기습(44051) 버림
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card scheme = g.NewCard("01180");
                scheme.Zone = Zone.Play; scheme.Threat = 1;
                g.SideSchemes.Add(scheme);
                {

                    Card amb = g.NewCard("44051");
                    amb.Zone = Zone.Play; amb.Host = scheme; scheme.Attachments.Add(amb);
                    Card m = I10ShieldedMinion(g, "01182", 1);
                    g.W74AmbushOnSchemeDefeated(scheme);
                    Check(g.Minions.Contains(m) && m.Damage == 0,
                        "항목10 기습 버림 — 대신 치료");
                }
            }

            // ── 임무 지역 이탈: 임무 자리에 그대로 남는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card m = g.NewCard("01182");
                m.Zone = Zone.Play; m.MaxHp = m.Def.Hp; m.Damage = 1;
                g.W83MissionMinions.Add(m);
                Card shield = g.NewCard("37034");
                shield.Zone = Zone.Play; shield.Host = m; m.Attachments.Add(shield);
                g.W83RemoveFromMission(m);
                Check(g.W83MissionMinions.Contains(m) && !g.Minions.Contains(m) && m.Damage == 0,
                    "항목10 임무 이탈 — 임무 지역에 남고 치료");
            }

            // ── 격파: 격파 반응보다 먼저 해결돼 격파로 취급하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                Card m = I10ShieldedMinion(g, "01182", 1);
                g.DefeatMinion(m);
                Check(g.Minions.Contains(m) && m.Damage == 0,
                    "항목10 직접 격파 — 대신 치료(기존 경로 유지)");
                // 피해 격파도 동일
                Card m2 = I10ShieldedMinion(g, "01182", 0);
                g.DealDamage(m2, m2.MaxHp + 3, false, "항목10 테스트");
                Check(g.Minions.Contains(m2) && m2.Damage == 0,
                    "항목10 피해 격파 — 초과 피해에도 대신 치료");
            }
        }
    }
}
