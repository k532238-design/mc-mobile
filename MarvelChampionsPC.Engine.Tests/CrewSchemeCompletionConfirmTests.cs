using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-19 — 렉킹 크루 빌런 단계에서 개인 음모가 꽉 차 효과가 발동해
    /// 쓰러졌는데, 뭔지 보여 주지 않고 패배만 떠서 원인을 알 수 없다는 보고.
    /// 음모 완성 효과(강타자 계열·메인 음모 최종 완성)는 적용 전에 음모 카드를
    /// 확인 창으로 보여 주고 탭할 때까지 멈춰야 한다(ShowBigCard 경로).
    /// </summary>
    public static partial class Program
    {
        private static void CrewSchemeCompletionConfirm(StubUi ui)
        {
            Section("음모 완성 효과 확인 창 (2026-12-19)");
            ui.MultiChooser = null;
            ui.PayOverride = null;
            ui.Chooser = p => 0;

            // ① 심판의 날(07004) 위협 10 도달 — 피해가 들어가기 전에 확인 창이 뜬다.
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                ui.BigCards.Clear();
                int damageAtConfirm = -1;
                bool endedAtConfirm = true;
                ui.BigCardHook = (card, caption) =>
                {
                    damageAtConfirm = g.Identity.Damage;
                    endedAtConfirm = g.GameEnded;
                };
                int damageBefore = g.Identity.Damage;
                g.CrewSchemes[0].Threat = 9;
                g.AddCrewThreat(0, 1, "테스트");
                ui.BigCardHook = null;
                Check(ui.BigCards.Any(b => b == "07004|레커의 음모 완성!"),
                    "심판의 날 완성 시 음모 카드 확인 창이 뜬다", string.Join(",", ui.BigCards));
                Check(damageAtConfirm == damageBefore && !endedAtConfirm,
                    "확인 창 시점에는 아직 피해가 적용되지 않았다",
                    damageAtConfirm + " vs " + damageBefore);
                Check(g.Identity.Damage == damageBefore + 2,
                    "확인 뒤에 아군 캐릭터 피해 2점이 적용된다",
                    g.Identity.Damage + " vs " + (damageBefore + 2));
                Check(g.CrewSchemes[0].Threat == 3,
                    "효과 뒤 위협은 3만 남는다", g.CrewSchemes[0].Threat.ToString());
            }

            // ② 그 피해로 쓰러지는 경우에도 패배 전에 확인 창이 먼저 뜬다.
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                ui.BigCards.Clear();
                bool endedAtConfirm = true;
                ui.BigCardHook = (card, caption) => { endedAtConfirm = g.GameEnded; };
                g.Identity.Damage = g.Identity.MaxHp - 1;   // 피해 2점이면 쓰러진다
                g.CrewSchemes[0].Threat = 10;
                g.AddCrewThreat(0, 1, "테스트");
                ui.BigCardHook = null;
                Check(ui.BigCards.Any(b => b.StartsWith("07004|")),
                    "쓰러지는 경우에도 심판의 날 확인 창이 뜬다", string.Join(",", ui.BigCards));
                Check(!endedAtConfirm, "확인 창 시점에는 아직 패배가 아니다");
                Check(g.GameEnded && !g.PlayerWon, "확인 뒤 효과가 적용되어 패배한다");
            }

            // ③ 메인 음모(탈옥) 최종 완성 패배도 패배 전에 확인 창이 뜬다.
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                ui.BigCards.Clear();
                bool endedAtConfirm = true;
                ui.BigCardHook = (card, caption) => { endedAtConfirm = g.GameEnded; };
                g.PlaceThreat(g.MainScheme, 99, "테스트");
                ui.BigCardHook = null;
                Check(ui.BigCards.Any(b => b.EndsWith("|메인 음모 완성!")),
                    "메인 음모 완성 패배 전에 확인 창이 뜬다", string.Join(",", ui.BigCards));
                Check(!endedAtConfirm, "메인 음모 확인 창 시점에는 아직 패배가 아니다");
                Check(g.GameEnded && !g.PlayerWon, "확인 뒤 메인 음모 완성으로 패배한다");
            }
        }
    }
}
