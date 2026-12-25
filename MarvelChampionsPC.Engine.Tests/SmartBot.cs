using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>간단한 전략 봇 — 시나리오가 실제로 공략 가능한지 균형을 확인한다.</summary>
    public static class SmartBot
    {
        public static (bool win, string reason, int round) Play(int seed, bool verbose = false)
        {
            var ui = new StubUi { Verbose = false };
            var g = new Game(ui, seed);
            g.NewGame();

            ui.Chooser = p =>
            {
                if (p.Title == "방어 선택")
                {
                    int dmg = g.VillainAtk + 2;
                    for (int k = 0; k < p.Options.Count; k++)
                        if (p.Options[k].Enabled && p.Options[k].Label.StartsWith("공중제비") && dmg >= 6) return k;
                    if (dmg >= 3 && g.Form == Form.Hero && !g.Identity.Exhausted)
                        for (int k = 0; k < p.Options.Count; k++)
                            if (p.Options[k].Enabled && (p.Options[k].Tag as string) == "hero") return k;
                    if (dmg >= 2)
                        for (int k = 0; k < p.Options.Count; k++)
                            if (p.Options[k].Enabled && p.Options[k].Label.StartsWith("동료가 방어")) return k;
                    return 0;
                }
                if (p.Title == "난입 기회") return p.Options.Count - 1;
                if (p.Title == "하이드라 폭파병") return g.Identity.Damage >= 6 ? 1 : 0;
                if (p.Title == "닉 퓨리") return (g.Hand.Count < 5 && g.Identity.Damage < 7) ? 1 : 2;
                if (p.Title.Contains("장착 대상")) return 0;
                // 정리1D — 39065 규칙 찾아보기 선언은 봇이 하지 않는다.
                for (int k = 0; k < p.Options.Count; k++)
                    if (p.Options[k].Enabled && (p.Options[k].Tag as string) != "ruleLookup39065" &&
                        (p.Options[k].Tag as string) != "ruleLookup39065Confirm") return k;
                return p.Options.Any(o => o.Enabled) ? -1 : 0;
            };

            int guard = 0;
            while (!g.GameEnded && guard++ < 90)
            {
                // 형태 선택
                if (g.Form == Form.AlterEgo && !g.FormChangedThisRound && g.Identity.Damage <= 3)
                    g.FlipForm();
                if (g.Form == Form.Hero && !g.FormChangedThisRound && g.Identity.Damage >= 8)
                    g.FlipForm();
                if (g.Form == Form.AlterEgo && !g.Identity.Exhausted && g.Identity.Damage > 0)
                    g.Recover();

                // 보드 구축 → 위협 제거 → 공격 카드 순
                foreach (string code in new[]
                {
                    "01091", "01092", "01008", "01083", "01002", "01065", "01064",
                    "01009", "01058", "01059", "01063", "01005", "01060", "01086"
                })
                {
                    if (g.GameEnded || g.Phase != Phase.Player) break;
                    Card c = g.Hand.FirstOrDefault(x => x.Def.Code == code);
                    if (c == null) continue;
                    if (code == "01009" && (g.Villain.Attachments.Any(a => a.Def.Code == "01009") || g.Villain.Stunned)) continue;
                    if (code == "01086" && g.Identity.Damage < 2) continue;
                    if (code == "01060" && g.Threat < 2 && g.SideSchemes.Count == 0) continue;
                    if (code == "01005" && g.Villain.Damage >= g.Villain.MaxHp - 6) continue;
                    g.PlayCard(c);
                }

                // 동료는 모두 공격 (막을 때만 수비)
                foreach (Card ally in g.Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted).ToList())
                {
                    if (g.GameEnded || g.Phase != Phase.Player) break;
                    if (g.Threat >= 6) g.AllyThwart(ally); else g.AllyAttack(ally);
                }

                foreach (Card sup in g.Play.Where(x => (x.Def.Code == "01091" || x.Def.Code == "01064") && !x.Exhausted).ToList())
                {
                    if (g.GameEnded) break;
                    if (sup.Def.Code == "01064" && g.Threat < 3) continue;
                    if (sup.Def.Code == "01091" && g.Hand.Count >= 5) continue;
                    g.ActivateCard(sup);
                }

                // 기본 행동: 빌런 공격력이 높으면 방어를 위해 히어로를 세워 둔다
                if (g.Form == Form.Hero && !g.Identity.Exhausted && !g.GameEnded)
                {
                    bool keepGuard = g.VillainAtk >= 4 && g.Identity.Damage >= 3;
                    if (g.Threat >= 6) g.HeroBasicThwart();
                    else if (!keepGuard) g.HeroBasicAttack();
                }
                if (g.Form == Form.AlterEgo && !g.Identity.Exhausted && g.Identity.Damage > 0 && !g.GameEnded)
                    g.Recover();

                if (g.GameEnded) break;
                g.EndPlayerPhase();
            }
            if (verbose) foreach (string l in g.Log) Console.WriteLine(l);
            return (g.PlayerWon, g.EndReason, g.Round);
        }
    }
}
