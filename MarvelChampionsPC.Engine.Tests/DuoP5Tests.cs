using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.0 Phase 5 — 캠페인(레드 스컬 2인 · 1P 기준 저장) · 캉 시간대 분리 · 렉킹 크루 2인 세부.
    ///
    ///  · D-1: 2인 캠페인 진행을 1P 슬롯 하나에 저장/불러오기/적용하고, 1P·2P 양쪽이
    ///         캠페인 셋업·보상 규칙을 정상 적용받는지.
    ///  · D-3: 캉 (II)의 시간대 분리 · 다른 시간대 상호작용 차단 · 먼저 깬 플레이어 합류 · 캉 (III) 전환.
    ///  · 11029 과거의 음모 — 각자 자기 의무 카드 · 렉킹 크루 강타자(07004·07019)의 "각 플레이어".
    /// </summary>
    public static partial class Program
    {
        private static void RunDuoP5Tests()
        {
            DuoP5CampaignTests();
            DuoP5KangTests();
            DuoP5CrewTests();
        }

        // ══════════════════════════════════════════════════════════ D-1 레드 스컬 2인 캠페인

        /// <summary>캠페인이 열린 진행도 — 크로스본즈(1번) 해금 + 코어 영웅.</summary>
        private static Progress P5CampaignProgress()
        {
            Progress p = Progress.CreateNew();
            p.AutoSave = false;
            foreach (string sc in new[] { "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull" })
                if (!p.Data.UnlockedScenarios.Contains(sc)) p.Data.UnlockedScenarios.Add(sc);
            return p;
        }

        private static Game DuoP5Campaign(StubUi ui, Progress progress, string scenario, Difficulty diff,
                                          string h1, string h2, int seed = 5150)
        {
            var setup = new GameSetup(scenario, diff, "", h1) { PlayerCount = 2, HeroKey2 = h2 };
            var g = new Game(ui, seed) { Progress = progress };
            ui.Chooser = DefaultDuoChoice;
            g.NewGame(setup);
            return g;
        }

        private static void DuoP5CampaignTests()
        {
            var ui = new StubUi();
            ui.Chooser = DefaultDuoChoice;
            Section("v2.0 P5 — D-1 레드 스컬 2인 캠페인 (1P 기준 저장)");

            // 1) 1P 슬롯의 캠페인 카드가 P1 플레이 영역에만 놓인다 · 2P 는 자기 덱 그대로
            {
                Progress p = P5CampaignProgress();
                CampaignSave save = p.CampaignOf("spider-man");
                save.Duo = true;
                save.Upgrades.Add("04155");     // 기술 업그레이드(캠페인 전용)
                Game g = DuoP5Campaign(ui, p, "crossbones", Difficulty.Normal, "spider-man", "captain-marvel");
                Check(g.Players[0].Play.Any(c => c.Def.Code == "04155"),
                    "P5-D1 셋업: 1P 슬롯의 캠페인 카드가 P1 플레이 영역에 놓인다",
                    g.Players[0].Play.Count.ToString());
                Check(!g.Players[1].Play.Any(c => c.Def.Code == "04155"),
                    "P5-D1 셋업: 같은 캠페인 카드가 P2 플레이 영역에 새지 않는다");
                Check(g.Players[0].Hand.Count == 6 && g.Players[1].Hand.Count == 6,
                    "P5-D1 셋업: 두 플레이어 모두 손패 6장",
                    g.Players[0].Hand.Count + " / " + g.Players[1].Hand.Count);
                Check(g.Players[0].Deck.Count > 25 && g.Players[1].Deck.Count > 25,
                    "P5-D1 셋업: 두 플레이어 덱이 정상",
                    g.Players[0].Deck.Count + " / " + g.Players[1].Deck.Count);
                Check(g.MainScheme != null && g.Villain != null && g.Villain.MaxHp == g.Villain.Def.Hp * 2,
                    "P5-D1 셋업: 빌런 체력은 2인 스케일(×2)", g.Villain.MaxHp.ToString());
            }

            // 2) 익스퍼트 캠페인 — 플레이어별 체력 이월(PartyHp) + 의무 카드 1장
            {
                Progress p = P5CampaignProgress();
                CampaignSave save = p.CampaignOf("spider-man");
                save.Duo = true;
                save.PartyHp = new List<int> { 4, 2 };
                int encBefore = 0;
                // v3.11 — 각 플레이어가 의무 1장을 받아 전체 회복(기본 선택 0).
                Game g = DuoP5Campaign(ui, p, "crossbones", Difficulty.Expert, "spider-man", "captain-marvel");
                int hp1 = g.Players[0].Identity.MaxHp - g.Players[0].Identity.Damage;
                int hp2 = g.Players[1].Identity.MaxHp - g.Players[1].Identity.Damage;
                Check(hp1 == g.Players[0].Identity.MaxHp && hp2 == g.Players[1].Identity.MaxHp,
                    "P5-D1 익스퍼트: 의무를 받아 두 플레이어 모두 전체 회복", hp1 + " / " + hp2);
                // 의무 카드는 각자 덱에 들어가지만, 세이브 기록은 승리 기록 때 반영된다
                // (치료하고 끄고 재시작하면 의무가 쌓이지 않고 선택부터 다시 받는다).
                Check(g.Players.All(pl => pl.Deck.Concat(pl.Hand).Concat(pl.Play).Any(c => Progress.CampaignObligations.Contains(c.Def.Code))),
                    "P5-D1 익스퍼트: 의무 카드가 각 플레이어 덱에 들어간다");
                g.CommitPendingRsHealObligations(save);
                int obligationTotal = save.Players.Values.Sum(r => r.Obligations.Count);
                Check(obligationTotal == 2,
                    "P5-D1 익스퍼트: 의무 기록은 승리 기록 때 플레이어별로 남는다", obligationTotal.ToString());
                encBefore = g.EncounterDeck.Count;
                Check(encBefore > 0, "P5-D1 익스퍼트: 조우 덱 구성 정상", encBefore.ToString());
            }

            // 3) 2인 승리 → 1P 슬롯에 단계·파티 체력·Duo 표시가 기록된다
            {
                Progress p = P5CampaignProgress();
                p.MarkCampaignDuo("spider-man");
                Game g = DuoP5Campaign(ui, p, "crossbones", Difficulty.Normal, "spider-man", "captain-marvel");
                g.Win("테스트 승리");
                CampaignSave save = p.FindCampaign("spider-man");
                Check(save != null && save.Stage == 1,
                    "P5-D1 승리: 1P(스파이더맨) 슬롯에 1단계로 기록", save == null ? "null" : save.Stage.ToString());
                Check(save.Duo, "P5-D1 승리: 그 슬롯이 듀오 캠페인으로 표시된다");
                Check(save.PartyHp != null && save.PartyHp.Count == 2,
                    "P5-D1 승리: 플레이어별 남은 체력 2개가 기록",
                    save.PartyHp == null ? "null" : string.Join("/", save.PartyHp));
                Check(save.Upgrades.Count == 1 && Progress.CampaignTechPool.Contains(save.Upgrades[0]),
                    "P5-D1 보상: 1번 클리어 보상(기술 업그레이드)이 1P 슬롯에 기록",
                    string.Join(",", save.Upgrades));
                Check(save.Hp == save.PartyHp[0], "P5-D1 승리: 대표 체력(Hp) = 1P 남은 체력",
                    save.Hp + " / " + save.PartyHp[0]);
                CampaignSnapshot snap = null;
                save.Snapshots.TryGetValue(1, out snap);
                Check(snap != null && snap.PartyHp.Count == 2,
                    "P5-D1 스냅샷: 1단계 클리어 스냅샷에 파티 체력이 함께 남는다");
                ScenarioClearRecord rec2 = p.FindRecord("captain-marvel", "crossbones");
                Check(rec2 != null && rec2.Normal,
                    "P5-D1 승리: 2P 영웅의 클리어 기록도 남는다(해금·보상은 1P에서 한 번만)");
            }

            // 4) 1P 가 쓰러져도 저장은 1P 슬롯(듀오)으로 이어진다
            {
                Progress p = P5CampaignProgress();
                p.MarkCampaignDuo("spider-man");
                Game g = DuoP5Campaign(ui, p, "crossbones", Difficulty.Normal, "spider-man", "captain-marvel");
                g.DefeatPlayer(g.Players[0], "테스트 탈락");
                g.Win("테스트 승리");
                CampaignSave save = p.FindCampaign("spider-man");
                Check(save != null && save.Stage == 1 && save.Duo,
                    "P5-D1 탈락: 1P 가 쓰러져도 1P 듀오 슬롯에 기록", save == null ? "null" : save.Stage.ToString());
                Check(save.Hp == 0 && save.PartyHp[0] == 0 && save.PartyHp[1] > 0,
                    "P5-D1 탈락: 1P 체력 0 · 2P 체력은 남는다",
                    save.Hp + " · " + string.Join("/", save.PartyHp));
            }

            // 5) 2번째 시나리오로 이어서 — 1P 슬롯 단계 + 캠페인 카드가 다음 판 셋업에 적용된다
            {
                Progress p = P5CampaignProgress();
                CampaignSave save = p.CampaignOf("spider-man");
                save.Duo = true;
                save.Stage = 1;
                save.Upgrades.Add("04155");
                save.PartyHp = new List<int> { 6, 6 };
                Game g = DuoP5Campaign(ui, p, "absorbing_man", Difficulty.Normal, "spider-man", "captain-marvel");
                Check(g.Scenario != null && g.Scenario.CampaignOrder == 2,
                    "P5-D1 이어하기: 2번째 캠페인 시나리오 시작", g.Scenario == null ? "null" : g.Scenario.CampaignOrder.ToString());
                Check(g.Players[0].Play.Any(c => c.Def.Code == "04155"),
                    "P5-D1 이어하기: 저장된 캠페인 카드가 P1 에 다시 적용된다");
                Check(!g.GameEnded, "P5-D1 이어하기: 셋업이 예외 없이 끝난다");
            }

            // 6) 잠금 규칙 — 1P 가 솔로로 진행 중이면 2인 캠페인 불가 / 2P 만 진행 중이면 가능
            {
                Progress p = P5CampaignProgress();
                CampaignSave solo = p.CampaignOf("spider-man");
                solo.Stage = 2;              // 1P 솔로 진행 중(Duo=false)
                solo.Duo = false;
                bool blocked = false;
                try
                {
                    DuoP5Campaign(ui, p, "crossbones", Difficulty.Normal, "spider-man", "captain-marvel");
                }
                catch (InvalidOperationException)
                {
                    blocked = true;
                }
                Check(blocked, "P5-D1 잠금: 1P 가 솔로로 진행 중이면 2인 캠페인 시작 불가");

                Progress p2 = P5CampaignProgress();
                p2.CampaignOf("captain-marvel").Stage = 3;   // 2P 만 진행 중
                Game g2 = DuoP5Campaign(ui, p2, "crossbones", Difficulty.Normal, "spider-man", "captain-marvel");
                Check(!g2.GameEnded && p2.FindCampaign("spider-man") != null && p2.FindCampaign("spider-man").Duo,
                    "P5-D1 잠금: 2P 만 진행 중이면 2인 캠페인을 시작하고 1P 슬롯을 새 듀오로 연다");
            }

            // 7) 부분 초기화 — 1단계로 되돌리면 파티 체력 스냅샷도 함께 복원된다
            {
                Progress p = P5CampaignProgress();
                CampaignSave save = p.CampaignOf("spider-man");
                save.Duo = true;
                save.Stage = 2;
                save.Hp = 3;
                save.PartyHp = new List<int> { 3, 1 };
                save.Snapshots[1] = new CampaignSnapshot
                {
                    Stage = 1, Hp = 8, DelayCounters = 1,
                    Upgrades = new List<string> { "04155" }, Obligations = new List<string>(),
                    Allies = new List<string>(), PartyHp = new List<int> { 8, 7 }
                };
                CampaignRollback rb = p.RollbackCampaign("spider-man", 2);
                Check(rb.Applied && rb.Stage == 1 && rb.SnapshotRestored,
                    "P5-D1 초기화: 2단계 → 1단계로 되돌린다", rb.Stage.ToString());
                Check(save.Hp == 8 && save.PartyHp.Count == 2 && save.PartyHp[0] == 8 && save.PartyHp[1] == 7,
                    "P5-D1 초기화: 1단계 스냅샷의 파티 체력(8/7)이 복원된다",
                    save.Hp + " · " + string.Join("/", save.PartyHp));
                Check(save.Stage == 1 && save.Upgrades.Count == 1,
                    "P5-D1 초기화: 단계·캠페인 카드도 그 시점으로", save.Stage + " · " + save.Upgrades.Count);
            }
        }

        // ══════════════════════════════════════════════════════════ D-3 캉 시간대 분리

        private static void DuoP5KangTests()
        {
            var ui = new StubUi();
            ui.Chooser = DefaultDuoChoice;
            Section("v2.0 P5 — D-3 과거와 미래의 캉 (시간대 분리 · 합류 · 캉 III)");

            // 1) 셋업 — 캉 (I)는 2인 스케일, 시간대는 플레이어마다 따로 뽑는다
            Game g = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
            Check(g.IsKang, "P5-D3 캉 시나리오로 시작");
            Check(g.Villain != null && g.Villain.Def.Code == "11001" && g.Villain.MaxHp == 12 * 2,
                "P5-D3 캉 (I) 체력 2인 스케일(24)", g.Villain == null ? "null" : g.Villain.MaxHp.ToString());
            Check(g.KangZoneRegion[0] != g.KangZoneRegion[1],
                "P5-D3 셋업: 시간대(지역)를 플레이어마다 다르게 뽑는다",
                g.KangZoneRegion[0] + " / " + g.KangZoneRegion[1]);
            Check(!g.KangTimeSplit, "P5-D3 캉 (I) 단계는 시간대 분리 전");

            // 2) 캉 (I) 격파 → 시간대 분리
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();
            g.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
            Check(g.KangTimeSplit, "P5-D3 캉 (I) 격파 → 시간대 분리");
            Check(g.VillainStage == 1 && g.MainStageIndex == 1,
                "P5-D3 분리: 캉 (II) 단계 · 지역 음모 단계", g.VillainStage + "/" + g.MainStageIndex);
            Check(g.KangZones[0] != null && g.KangZones[1] != null,
                "P5-D3 분리: 시간대 2개가 동시에 존재");
            Check(g.KangZones[0].Villain != null && g.KangZones[1].Villain != null &&
                  !ReferenceEquals(g.KangZones[0].Villain, g.KangZones[1].Villain),
                "P5-D3 분리: 플레이어마다 자기 캉 (II)를 따로 갖는다");
            Check(g.KangZones[0].Villain.MaxHp == g.KangZones[0].Villain.Def.Hp &&
                  g.KangZones[1].Villain.MaxHp == g.KangZones[1].Villain.Def.Hp,
                "P5-D3 분리: 시간대는 1인 스케일(캉 (II) 인쇄 체력 그대로)",
                g.KangZones[0].Villain.MaxHp + " / " + g.KangZones[1].Villain.MaxHp);
            Check(g.MainSchemeMax == 9, "P5-D3 분리: 시간대 음모 임계치 9(1인 스케일)", g.MainSchemeMax.ToString());
            Check(g.MainScheme.Def.Code == g.KangZones[g.KangZoneOf(g.ActiveIndex)].Scheme.Def.Code,
                "P5-D3 분리: 지금 플레이어의 시간대 음모가 화면 기준", SafeCode(g.MainScheme));
            {
                Card v0 = g.Villain;
                Card v1;
                using (g.As(g.Players[1])) { v1 = g.Villain; }
                Check(v0 != null && v1 != null && !ReferenceEquals(v0, v1),
                    "P5-D3 분리: P1/P2 가 각자 자기 시간대의 캉 (II)를 본다");
            }

            // 3) 다른 시간대 상호작용 차단 — 교차 방어 선택지가 사라진다
            {
                var ui2 = new StubUi();
                ui2.Chooser = DefaultDuoChoice;
                Game gg = NewDuo(ui2, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                gg.Villain.Damage = gg.Villain.MaxHp;
                gg.VillainDefeated();
                gg.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
                gg.Form = Form.Hero;
                gg.Identity.Exhausted = false;
                List<string> defenseLabels = null;
                ui2.Chooser = p =>
                {
                    if (p.Title == "방어 선택") defenseLabels = p.Options.Select(o => o.Label).ToList();
                    for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Tag as string == "none") return i;
                    for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                    return -1;
                };
                using (gg.As(gg.Players[0])) gg.AttackPlayerCore(2, false, false, "테스트 공격");
                bool cross = defenseLabels != null && defenseLabels.Any(l => l.StartsWith("P2"));
                Check(defenseLabels != null && !cross,
                    "P5-D3 차단: 분리 중에는 다른 시간대(P2)의 교차 방어 선택지가 없다",
                    defenseLabels == null ? "no prompt" : string.Join(" | ", defenseLabels));
                Check(gg.KangCrossZoneBlocked(gg.Players[0], gg.Players[1]) && !gg.KangSameZone(gg.Players[0], gg.Players[1]),
                    "P5-D3 차단: 두 플레이어가 다른 시간대로 판정된다");
                Check(ReferenceEquals(gg.OtherPlayer(gg.Players[0]), gg.Players[0]),
                    "P5-D3 차단: OtherPlayer 가 다른 시간대 플레이어를 돌려주지 않는다");
                PlayerState chosen = gg.ChooseOnePlayer("플레이어 선택");
                Check(chosen == gg.Players[0], "P5-D3 차단: 플레이어 선택에서도 다른 시간대는 후보가 아니다",
                    chosen == null ? "null" : chosen.Label);
            }

            // 4) 먼저 깬 플레이어는 남은 시간대로 합류 — 그 뒤에는 교차 방어가 다시 가능
            {
                var ui3 = new StubUi();
                ui3.Chooser = DefaultDuoChoice;
                Game gg = NewDuo(ui3, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                gg.Villain.Damage = gg.Villain.MaxHp;
                gg.VillainDefeated();
                gg.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
                gg.Villain.Damage = gg.Villain.MaxHp;    // P1 시간대의 캉 (II) 격파
                gg.VillainDefeated();
                gg.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
                Check(gg.KangTimeSplit && gg.KangZones[0].Cleared,
                    "P5-D3 합류: P1 시간대가 무너진다(캉 II 격파)");
                Check(gg.KangPlayerZone[0] == 1 && gg.KangPlayerZone[1] == 1,
                    "P5-D3 합류: P1 이 P2 시간대로 합류", gg.KangPlayerZone[0] + " / " + gg.KangPlayerZone[1]);
                Check(!gg.KangCrossZoneBlocked(gg.Players[0], gg.Players[1]),
                    "P5-D3 합류: 같은 시간대가 되어 상호작용이 다시 열린다");
                Check(gg.Villain == gg.KangZones[1].Villain,
                    "P5-D3 합류: 남은 캉 (II)를 함께 상대한다", SafeCode(gg.Villain));
                Check(gg.KangZones[1].Villain != null && !gg.KangZones[1].Cleared,
                    "P5-D3 합류: 남은 시간대는 아직 격파 전");

                // 5) 남은 캉 (II)까지 격파 → 캉 (III) 최종 결전
                using (gg.As(gg.Players[1]))
                {
                    gg.Villain.Damage = gg.Villain.MaxHp;
                    gg.VillainDefeated();
                    gg.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
                }
                Check(!gg.KangTimeSplit, "P5-D3 캉 III: 모든 시간대가 무너지면 분리가 끝난다");
                Check(gg.VillainStage == 2 && gg.Villain != null && gg.Villain.Def.Code == "11006",
                    "P5-D3 캉 III: 캉 (III) 등장", SafeCode(gg.Villain));
                Check(gg.Villain.MaxHp == 20 * 2, "P5-D3 캉 III: 체력 2인 스케일(40)", gg.Villain.MaxHp.ToString());
                Check(gg.MainScheme != null && gg.MainScheme.Def.Code == "11013",
                    "P5-D3 캉 III: 메인 음모 캉의 분노(4B)", SafeCode(gg.MainScheme));
                // 원작 3B(11009 등): '캉의 지배'는 지역 음모가 완료될 때만 4A 아래에 뒷면으로 놓이고,
                // 4A(11013a)는 그 뒷면 카드만 공개한다. 두 시간대 모두 캉 (II) 격파로 끝났으므로 놓이지 않는다.
                Check(!gg.SideSchemes.Any(s => s.Def.Code == "11023"), "P5-D3 캉 III: 캉 (II) 격파만으로는 '캉의 지배'가 놓이지 않는다");
                Check(!gg.V192KangDamageImmune(gg.Villain), "P5-D3 캉 III: 캉의 지배가 없으면 피해 면역도 없다");
                gg.SideSchemes.RemoveAll(s => s.Def.Code == "11023");
                gg.Villain.Damage = gg.Villain.MaxHp;
                gg.VillainDefeated();
                gg.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
                Check(gg.GameEnded && gg.PlayerWon, "P5-D3 캉 III 격파 = 승리", gg.EndReason);
            }

            // 6) 지역 음모(3B) 완료도 그 시간대만 무너뜨린다
            {
                var ui4 = new StubUi();
                ui4.Chooser = DefaultDuoChoice;
                Game gg = NewDuo(ui4, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                gg.Villain.Damage = gg.Villain.MaxHp;
                gg.VillainDefeated();
                gg.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
                gg.Threat = gg.MainSchemeMax - 1;
                gg.PlaceThreat(gg.MainScheme, 1, "테스트");
                gg.KangProcessPendingPhaseEnd(); // 구간11 재검수 B — 3B 완료 합류는 단계 끝
                Check(gg.KangTimeSplit && gg.KangZones[0].Cleared && !gg.GameEnded,
                    "P5-D3 3B 완료: 그 시간대만 무너지고 게임은 계속",
                    gg.KangZones[0].Cleared + " / ended=" + gg.GameEnded);
                Check(gg.KangPlayerZone[0] == 1, "P5-D3 3B 완료: P1 이 남은 시간대로 합류");
            }

            // 7) 빌런 페이즈 — 시간대마다 자기 음모에 위협이 놓인다
            {
                var ui5 = new StubUi();
                ui5.Chooser = DefaultDuoChoice;
                Game gg = NewDuo(ui5, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                gg.Villain.Damage = gg.Villain.MaxHp;
                gg.VillainDefeated();
                gg.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
                // 구간11 근사6 — 3B 카드 위협이 시간대 위협과 동기화되므로 시작값은 먼저 읽는다.
                int k0Start = gg.KangZones[0].Scheme.Threat;
                int k1Start = gg.KangZones[1].Scheme.Threat;
                gg.KangPlaceThreatOnEachZone(2, "테스트");
                Check(gg.KangZones[0].Threat == k0Start + 2 && gg.KangZones[1].Threat == k1Start + 2,
                    "P5-D3 위협: 시간대마다 자기 음모에 위협이 따로 쌓인다",
                    gg.KangZones[0].Threat + " / " + gg.KangZones[1].Threat + " (시작 " + k0Start + "/" + k1Start + ")");
                Check(k0Start >= 1 && k1Start >= 1 && gg.KangZones[0].Scheme.Threat == k0Start + 2 && gg.KangZones[1].Scheme.Threat == k1Start + 2,
                    "P5-D3 위협: 3B 카드 위협이 시간대 위협과 동기화된다");
            }

            // 7-1) 분리 중 한 명이 쓰러지면 그 시간대도 정리된다(아무도 상대할 수 없는 캉 (II) 방지)
            {
                var ui6 = new StubUi();
                ui6.Chooser = DefaultDuoChoice;
                Game gg = NewDuo(ui6, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                gg.Villain.Damage = gg.Villain.MaxHp;
                gg.VillainDefeated();
                gg.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
                gg.DefeatPlayer(gg.Players[0], "테스트 탈락");
                gg.KangProcessPendingPhaseEnd(); // 구간11 재검수 B — 전원 패배 정리는 단계 끝
                Check(gg.KangTimeSplit && gg.KangZones[0].Cleared && !gg.GameEnded,
                    "P5-D3 탈락: P1 이 쓰러지면 P1 시간대도 무너지고 게임은 계속",
                    gg.KangZones[0].Cleared + " / ended=" + gg.GameEnded);
                Check(gg.KangPlayerZone[0] == 1,
                    "P5-D3 탈락: 남은 플레이어의 시간대로 표시가 모인다", gg.KangPlayerZone[0].ToString());
                using (gg.As(gg.Players[1]))
                {
                    gg.Villain.Damage = gg.Villain.MaxHp;
                    gg.VillainDefeated();
                    gg.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
                }
                Check(!gg.KangTimeSplit && gg.VillainStage == 2 && gg.Villain != null && gg.Villain.Def.Code == "11006",
                    "P5-D3 탈락: 남은 시간대를 깨면 캉 (III)로 넘어간다", SafeCode(gg.Villain));
            }

            // 8) 1인 캉은 그대로(회귀) — 시간대 하나
            {
                var soloUi = new StubUi();
                Game solo = NewSetup(soloUi, "kang", Difficulty.Normal, "temporal", "spider-man");
                solo.Villain.Damage = solo.Villain.MaxHp;
                solo.VillainDefeated();
                solo.KangProcessPendingPhaseEnd(); // 구간11 단계 끝 진행
                Check(!solo.KangTimeSplit && solo.VillainStage == 1 && solo.Villain.Def.Code == solo.CurrentVillainStages()[1],
                    "P5-D3 1인 회귀: 시간대 하나(기존 동작 그대로)", SafeCode(solo.Villain));
                Check(solo.MainSchemeMax == 9 && solo.MainStageIndex == 1,
                    "P5-D3 1인 회귀: 지역 3B 임계치 9", solo.MainSchemeMax.ToString());
            }
        }

        // ══════════════════════════════════════════════════════════ 렉킹 크루 · 11029

        private static void DuoP5CrewTests()
        {
            var ui = new StubUi();
            ui.Chooser = DefaultDuoChoice;
            Section("v2.0 P5 — 렉킹 크루 2인 세부 · 11029 의무 카드");

            // 1) 강타자 07004 심판의 날 — 양쪽 플레이어의 아군 캐릭터가 피해 2
            {
                Game g = NewDuo(ui, "wrecking_crew", Difficulty.Normal, "", "thor", "she-hulk");
                int idx = g.CrewSchemes.FindIndex(s => s.Def.Code == "07004");
                Check(idx >= 0, "P5-크루: 심판의 날(07004) 부가 음모가 플레이 중", idx.ToString());
                if (idx >= 0)
                {
                    int d0 = g.Players[0].Identity.Damage;
                    int d1 = g.Players[1].Identity.Damage;
                    g.AddCrewThreat(idx, 10, "테스트");
                    Check(g.Players[0].Identity.Damage == Math.Min(g.Players[0].Identity.MaxHp, d0 + 2) &&
                          g.Players[1].Identity.Damage == Math.Min(g.Players[1].Identity.MaxHp, d1 + 2),
                        "P5-크루 심판의 날: 두 플레이어 히어로가 각각 피해 2",
                        (g.Players[0].Identity.Damage - d0) + " / " + (g.Players[1].Identity.Damage - d1));
                    Check(g.CrewSchemes[idx].Threat == Game.CrewHardHitterRemainder,
                        "P5-크루 심판의 날: 강타자 발동 후 위협 3만 남는다", g.CrewSchemes[idx].Threat.ToString());
                }
            }

            // 2) 강타자 07019 천둥벼락 — 양쪽 히어로가 기절
            {
                Game g = NewDuo(ui, "wrecking_crew", Difficulty.Normal, "", "thor", "she-hulk");
                int idx = g.CrewSchemes.FindIndex(s => s.Def.Code == "07019");
                if (idx >= 0)
                {
                    g.AddCrewThreat(idx, 10, "테스트");
                    Check(g.Players[0].Identity.Stunned && g.Players[1].Identity.Stunned,
                        "P5-크루 천둥벼락: 두 플레이어 히어로가 모두 기절",
                        g.Players[0].Identity.Stunned + " / " + g.Players[1].Identity.Stunned);
                }
                else Check(false, "P5-크루: 천둥벼락(07019) 부가 음모가 플레이 중", idx.ToString());
            }

            // 3) 강타자 07048 길을 치워라 — 각자 덱 10장(플레이어별)
            {
                Game g = NewDuo(ui, "wrecking_crew", Difficulty.Normal, "", "thor", "she-hulk");
                int idx = g.CrewSchemes.FindIndex(s => s.Def.Code == "07048");
                if (idx >= 0)
                {
                    int d0 = g.Players[0].Deck.Count;
                    int d1 = g.Players[1].Deck.Count;
                    g.AddCrewThreat(idx, 10, "테스트");
                    Check(g.Players[0].Deck.Count == Math.Max(0, d0 - 10) && g.Players[1].Deck.Count == Math.Max(0, d1 - 10),
                        "P5-크루 길을 치워라: 두 플레이어가 각각 덱 10장을 버린다",
                        (d0 - g.Players[0].Deck.Count) + " / " + (d1 - g.Players[1].Deck.Count));
                }
                else Check(false, "P5-크루: 길을 치워라(07048) 부가 음모가 플레이 중", idx.ToString());
            }

            // 4) 크루 빌런 체력 ×2 · 활성 빌런이 플레이어마다 한 번 활성화
            {
                Game g = NewDuo(ui, "wrecking_crew", Difficulty.Normal, "", "thor", "she-hulk");
                Check(g.CrewVillains.Count == 4 && g.CrewVillains.All(v => v.MaxHp == v.Def.Hp * 2),
                    "P5-크루: 빌런 4명 체력 ×2",
                    string.Join(",", g.CrewVillains.Select(v => v.MaxHp)));
                Check(g.CrewSchemes.Count == 4 && g.CrewSchemes.All(s => s.Threat == s.Def.BaseThreat),
                    "P5-크루: 부가 음모 4장이 시작 위협으로 등장");
                int before = g.Log.Count;
                g.BothHeroesForP5();
                g.RunVillainPhase();
                int activations = g.Log.Skip(before).Count(l => l.Contains("2)") && l.Contains("활성화"));
                Check(activations >= 2, "P5-크루: 빌런 페이즈에 활성 빌런이 플레이어 수만큼 활성화",
                    activations.ToString());
            }

            // 5) 11029 과거의 음모 — 각자 **자기** 의무 카드를 공개한다
            {
                Game g = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                string ob0 = g.Players[0].HeroDeck.Obligation;
                string ob1 = g.Players[1].HeroDeck.Obligation;
                SetDuoEncounterDeck(g, "11023", ob0, ob1);
                Card card = g.NewCard("11029");
                card.Zone = Zone.EncounterDeck;
                bool handled = g.DuoEachPlayerTreachery(card);
                bool log0 = g.Log.Any(l => l.Contains("과거의 음모") && l.Contains(CardDatabase.Get(ob0).Ko));
                bool log1 = g.Log.Any(l => l.Contains("과거의 음모") && l.Contains(CardDatabase.Get(ob1).Ko));
                Check(handled && log0 && log1,
                    "P5-11029: 두 플레이어가 각자 자기 의무 카드를 공개한다",
                    ob0 + "/" + ob1 + " → " + log0 + "/" + log1);
                Check(g.Log.Any(l => l.Contains("플레이어 1") && l.Contains(CardDatabase.Get(ob0).Ko)) &&
                      g.Log.Any(l => l.Contains("플레이어 2") && l.Contains(CardDatabase.Get(ob1).Ko)),
                    "P5-11029: P1 에게는 P1 의무, P2 에게는 P2 의무가 간다");
            }
        }

        /// <summary>두 히어로 형태로 만들어 빌런 페이즈를 돌리기 위한 준비.</summary>
        private static void BothHeroesForP5(this Game g)
        {
            foreach (PlayerState p in g.Players)
            {
                using (g.As(p))
                {
                    if (g.Form != Form.Hero) g.FlipForm();
                }
            }
        }
    }
}
