using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>첫 번째 플레이어 행동 — 행동이 적힌 카드 자체를 눌러도 발동해야 한다.</summary>
    public static partial class Program
    {
        private static void FirstPlayerAction(StubUi ui)
        {
            Section("첫 번째 플레이어 행동 — 압제의 함대(16068) 솔로");

            Game g = GmwGame(ui, "drang", "groot");
            Check(g.PlayerCount == 1 && g.Active == g.Players[g.FirstPlayerIndex],
                "솔로 플레이어는 첫 번째 플레이어다");
            Card scheme = g.NewCard("16068");
            g.PutSideScheme(scheme, "테스트");
            scheme.Threat = 5;
            Card milano = g.GmwMilano;
            Check(milano != null && !milano.Exhausted, "밀라노가 준비 상태로 플레이에 있다");
            Check(g.CanActivate(scheme), "압제의 함대 카드 자체를 눌러 첫 번째 플레이어 행동을 쓸 수 있다");

            g.ActivateCard(scheme);
            Check(milano.Exhausted, "압제의 함대 행동으로 밀라노가 소진된다");
            Check(scheme.Threat == 2, "압제의 함대에서 위협 3이 제거된다", scheme.Threat.ToString());

            // 밀라노가 이미 소진됐으면 같은 행동을 다시 쓸 수 없다.
            g.ActivateCard(scheme);
            Check(scheme.Threat == 2, "밀라노 소진 중에는 압제의 함대 행동을 다시 쓸 수 없다",
                scheme.Threat.ToString());

            // 기존처럼 밀라노를 눌러 행동 목록에서 고르는 경로도 유지한다.
            milano.Exhausted = false;
            ui.Chooser = p =>
            {
                for (int i = 0; i < p.Options.Count; i++)
                    if (p.Options[i].Label != null && p.Options[i].Label.Contains("압제의 함대")) return i;
                for (int i = 0; i < p.Options.Count; i++)
                    if (p.Options[i].Label != null && p.Options[i].Label.Contains("위협 3 제거")) return i;
                return 0;
            };
            g.ActivateCard(milano);
            Check(milano.Exhausted, "밀라노 클릭 행동으로도 밀라노가 소진된다");
            Check(!g.SideSchemes.Contains(scheme) || scheme.Threat == 0,
                "밀라노 클릭 행동으로 압제의 함대 위협이 제거된다",
                g.SideSchemes.Contains(scheme) ? scheme.Threat.ToString() : "격파");
            ui.Chooser = p => 0;

            // 메인 음모(지구 침공 1B) 자체를 눌러도 밀라노 행동으로 위협이 줄어든다(2026-12-18 모바일 연결).
            milano.Exhausted = false;
            g.Threat = 5;   // 메인 음모 위협은 Game.Threat에 있다
            Check(g.CanActivate(g.MainScheme), "지구 침공 (1B) 메인 음모 자체를 눌러 첫 번째 플레이어 행동을 쓸 수 있다");
            g.ActivateCard(g.MainScheme);
            Check(milano.Exhausted, "메인 음모 행동으로 밀라노가 소진된다");
            Check(g.Threat == 2, "메인 음모에서 위협 3이 제거된다", g.Threat.ToString());
            Check(g.AbilityBlockReason(g.MainScheme) != null &&
                  g.AbilityBlockReason(g.MainScheme).Contains("밀라노"),
                "밀라노 소진 중에는 메인 음모 행동 차단 이유가 밀라노 소진으로 표시된다",
                g.AbilityBlockReason(g.MainScheme) ?? "null");
        }
    }
}
