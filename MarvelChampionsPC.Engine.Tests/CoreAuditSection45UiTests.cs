using System;
using System.Linq;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Mobile.Bridge;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간45 8절 UI 공백 (2026-12-25).
    /// 캠페인 임무 지역 동료·감독관·아포칼립스의 요원이 모바일 스냅샷에
    /// 실리는지, 임무 실패 로그 이름에 "(완료)"가 붙지 않는지 본다.
    /// PC 화면(MainWindow 추가 영역 줄)은 WPF라 여기서 못 보고 실화면 미실행.
    /// </summary>
    public static partial class Program
    {
        private static Game S45CampaignGame(StubUi ui, int seed)
        {
            var g = new Game(ui, seed);
            g.Progress = Progress.CreateNew();
            // 캠페인 잠금(단계 순서·영웅 해금)을 테스트 진행도에서 연다.
            if (!g.Progress.Data.UnlockedScenarios.Contains("unus"))
                g.Progress.Data.UnlockedScenarios.Add("unus");
            if (!g.Progress.Data.UnlockedHeroes.Contains("bishop"))
                g.Progress.Data.UnlockedHeroes.Add("bishop");
            g.NewGame(new GameSetup("unus", Difficulty.Normal,
                CardDatabase.Scenario("unus").Recommend, "bishop"));
            return g;
        }

        private static void CoreAuditSection45Ui20261225(StubUi ui)
        {
            Section("전수조사 구간45 8절 임무 지역 표시·실패 로그 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── 스냅샷: 임무 지역 동료·감독관·요원
            {
                Game g = S45CampaignGame(ui, 45);
                Check(g.W83MissionScheme != null, "캠페인 셋업: 임무 부가 음모 플레이에 있음");
                Check(g.W83MissionMinions.Count == 1,
                    "캠페인 셋업: 감독관 1명이 임무 지역에 있음",
                    "count=" + g.W83MissionMinions.Count);

                Card ally = g.NewCard("45172");   // 데스티니(캠페인 동료)
                ally.Zone = Zone.Play;
                ally.MaxHp = Math.Max(1, ally.Def.Hp);
                ally.Damage = 1;
                ally.Owner = g.Active;
                g.W83MissionAllies.Add(ally);

                Card agent = g.NewCard("45164");   // 아포칼립스의 요원(인쇄 경호)
                agent.Zone = Zone.Play;
                agent.MaxHp = Math.Max(1, agent.Def.Hp);
                g.W83MissionMinions.Add(agent);
                Check(agent.Def.Guard, "45164 인쇄 경호 있음(표시 억제 전제)");

                JsonObject snap = BoardSnapshot.Build(g, 0, false);
                var mAllies = snap["missionAllies"] as JsonArray;
                var mMinions = snap["missionMinions"] as JsonArray;
                Check(mAllies != null && mAllies.Count == 1 &&
                      mAllies[0]["code"].GetValue<string>() == "45172" &&
                      mAllies[0]["role"].GetValue<string>() == "missionAlly" &&
                      mAllies[0]["hp"].GetValue<int>() == ally.MaxHp - 1,
                    "스냅샷 missionAllies: 임무 동료 코드·역할·남은 체력",
                    mAllies == null ? "null" : mAllies.ToJsonString());
                Check(mMinions != null && mMinions.Count == 2 &&
                      mMinions.Any(n => n["code"].GetValue<string>() == "45164" &&
                                         n["role"].GetValue<string>() == "missionMinion" &&
                                         !n["guard"].GetValue<bool>()) &&
                      mMinions.Any(n => n["uid"].GetValue<string>() == g.W83MissionMinions[0].Uid),
                    "스냅샷 missionMinions: 감독관+요원, 요원 경호 표시 없음",
                    mMinions == null ? "null" : mMinions.ToJsonString());

                var minions = snap["minions"] as JsonArray;
                var allies = snap["allies"] as JsonArray;
                Check(minions != null && !minions.Any(n =>
                          n["uid"].GetValue<string>() == agent.Uid) &&
                      allies != null && !allies.Any(n =>
                          n["uid"].GetValue<string>() == ally.Uid),
                    "임무 지역 카드는 일반 하수인·동료 목록에 섞이지 않음");
            }

            // ── 임무 실패 로그: 완료 면 이름이 아니라 원래 이름
            {
                Game g = S45CampaignGame(ui, 46);
                string name = g.W83MissionScheme.Name;
                Check(!name.Contains("(완료)"), "실패 전 임무 이름에 (완료) 없음", name);
                g.W83FlipMission(false);
                Check(g.Log.Any(l => l == "임무 실패: '" + name + "'"),
                    "임무 실패 로그는 원래 이름으로 찍힘",
                    string.Join(" / ", g.Log.Where(l => l.Contains("임무 실패"))));
                Check(!g.Log.Any(l => l.StartsWith("임무 실패:") && l.Contains("(완료)")),
                    "임무 실패 로그에 (완료) 표기 없음",
                    string.Join(" / ", g.Log.Where(l => l.Contains("임무 실패"))));
            }

            // ── 임무 완료 로그도 원래 이름(성공·실패 표기 통일)
            {
                Game g = S45CampaignGame(ui, 47);
                string name = g.W83MissionScheme.Name;
                g.W83FlipMission(true);
                Check(g.Log.Any(l => l == "임무 완료: '" + name + "'"),
                    "임무 완료 로그는 원래 이름으로 찍힘",
                    string.Join(" / ", g.Log.Where(l => l.Contains("임무 완료"))));
            }
        }
    }
}
