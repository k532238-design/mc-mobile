using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 대기 3번 — 초인 유괴(50081) 동료 이탈 전 경로 통일 (2026-12-26).
    /// 공용 훅 AllyLeavesPlay + 임시 제거 억제 스코프 + 미연결 경로 연결.
    /// </summary>
    public static partial class Program
    {
        private static Game AbductSetup(StubUi ui, out Card scheme)
        {
            Game g = NewSetup(ui, "black_widow_villain", Difficulty.Normal, "aim_abduction", "spider-man");
            g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
            scheme = g.NewCard("50081"); scheme.Zone = Zone.Play; scheme.Threat = 2;
            g.SideSchemes.Add(scheme);
            ui.Chooser = p => 0;
            return g;
        }

        private static Card PutAlly(Game g, string code)
        {
            Card ally = g.NewCard(code); ally.Zone = Zone.Play;
            ally.Owner = g.Active; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
            return ally;
        }

        private static void AbductLeaveHook20261226(StubUi ui)
        {
            Section("대기 3번 초인 유괴 동료 이탈 전 경로 통일 (2026-12-26)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // 발키리(62014) 자기 버리기 — 끼워지고 치료는 그대로
            {
                Game g = AbductSetup(ui, out Card scheme);
                Card valkyrie = PutAlly(g, "62014");
                Card ally = PutAlly(g, "01002");
                ally.Damage = ally.MaxHp;   // 격파 직전
                bool saved = g.W115ValkyrieSave(ally);
                Check(saved && scheme.Attachments.Contains(valkyrie) &&
                      !g.Discard.Contains(valkyrie) && ally.Damage == ally.MaxHp - 1,
                    "대기3 발키리 버리기: 초인 유괴 아래 끼워지고 치료 유지");
            }

            // 게임에서 제거 공용 경로 — 플레이 중 동료만 끼워지고 손패 동료는 정상 제거
            {
                Game g = AbductSetup(ui, out Card scheme);
                Card ally = PutAlly(g, "01002");
                g.W112RemoveFromGame(ally, "시험");
                Check(scheme.Attachments.Contains(ally) && ally.Zone != Zone.Removed,
                    "대기3 게임 제거: 플레이 중 동료는 초인 유괴 아래로");
                Card handAlly = g.NewCard("01002"); handAlly.Zone = Zone.Hand;
                handAlly.Owner = g.Active; g.Hand.Add(handAlly);
                g.W112RemoveFromGame(handAlly, "시험");
                Check(handAlly.Zone == Zone.Removed && !scheme.Attachments.Contains(handAlly),
                    "대기3 게임 제거: 손패 동료는 정상 제거(유괴 대상 아님)");
            }

            // 닉 퓨리 시니어 라운드 끝 버리기
            {
                Game g = AbductSetup(ui, out Card scheme);
                Card fury = PutAlly(g, "50054");
                g.W91EndOfRound();
                Check(scheme.Attachments.Contains(fury) && !g.Discard.Contains(fury),
                    "대기3 닉 퓨리 시니어 라운드 끝 버리기: 초인 유괴 아래로");
            }

            // 임시 제거 억제 스코프 — 스코프 안에서는 끼워 넣지 않는다
            {
                Game g = AbductSetup(ui, out Card scheme);
                Card ally = PutAlly(g, "01002");
                bool tucked;
                using (g.SuppressAbduction()) tucked = g.AllyLeavesPlay(ally, "임시 제거");
                Check(!tucked && g.Play.Contains(ally) && !scheme.Attachments.Contains(ally),
                    "대기3 억제 스코프: 임시 제거는 끼워 넣지 않음");
                Check(g.AllyLeavesPlay(ally, "버린 더미") && scheme.Attachments.Contains(ally),
                    "대기3 억제 해제 뒤에는 정상 끼워 넣음");
            }

            // 임무 지역 동료 이탈
            {
                Game g = AbductSetup(ui, out Card scheme);
                Card ally = g.NewCard("01002"); ally.Zone = Zone.Play;
                ally.Owner = g.Active; ally.MaxHp = ally.Def.Hp;
                g.W83MissionAllies.Add(ally);
                g.W83RemoveFromMission(ally);
                Check(scheme.Attachments.Contains(ally) && !g.W83MissionAllies.Contains(ally) &&
                      !g.Discard.Contains(ally),
                    "대기3 임무 지역 동료 이탈: 초인 유괴 아래로");
            }

            // 수집품행
            {
                Game g = AbductSetup(ui, out Card scheme);
                Card ally = PutAlly(g, "01002");
                g.GmwPutIntoCollection(ally);
                Check(scheme.Attachments.Contains(ally) && !g.Collection.Contains(ally),
                    "대기3 수집품행 동료: 초인 유괴 아래로");
            }

            // 오딘 버리기 — 유괴가 패배보다 먼저
            {
                Game g = AbductSetup(ui, out Card scheme);
                Card odin = PutAlly(g, "21139b");
                g.DiscardFromPlay(odin);
                Check(scheme.Attachments.Contains(odin) && !g.GameEnded,
                    "대기3 오딘 버리기: 초인 유괴가 먼저 끼워 넣어 패배 없음");
            }
        }
    }
}
