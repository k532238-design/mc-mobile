using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.0 Phase 2 — 2인 스모크 러너(개발용 CLI). 테스트 개수에는 들어가지 않는다.
    ///
    ///   dotnet MarvelChampionsPC.Engine.Tests.dll --duo-smoke [최대라운드] [시드]
    ///
    /// 12개 시나리오를 두 영웅으로 최대 라운드까지 그리디 봇으로 굴려
    /// **예외·무한 루프가 없는지**만 본다(승패는 묻지 않는다 — DUO_SPEC 6.3 P4 조건의 씨앗).
    /// v2.0 Phase 4 — 시드 인자를 받을 수 있게 넓혔다(60라운드 × 3시드).
    /// </summary>
    public static class DuoSmoke
    {
        public static int Run(string[] args)
        {
            int maxRounds = 40;
            if (args.Length > 1 && int.TryParse(args[1], out int mr)) maxRounds = mr;
            int seedBase = 0;
            if (args.Length > 2 && int.TryParse(args[2], out int sb)) seedBase = sb;
            var specs = new (string scenario, string h1, string h2)[]
            {
                ("rhino", "spider-man", "captain-marvel"),
                ("klaw", "captain-america", "ms-marvel"),
                ("ultron", "iron-man", "thor"),
                ("risky_business", "bwid", "drs"),
                ("mutagen_formula", "hlk", "hawkeye"),
                ("wrecking_crew", "spider-woman", "ant-man"),
                ("crossbones", "ws", "black-widow"),
                ("absorbing_man", "she-hulk", "black-panther"),
                ("taskmaster", "captain-marvel", "thor"),
                ("zola", "hawkeye", "iron-man"),
                ("red_skull", "spider-man", "captain-america"),
                ("kang", "ant-man", "ws"),
                // v2.7 — 갤럭시의 수배자들 5종 (그루트 + 로켓)
                ("drang", "groot", "rocket"),
                ("collector1", "groot", "rocket"),
                ("collector2", "groot", "rocket"),
                ("nebula", "groot", "rocket"),
                ("ronan", "groot", "rocket"),
                // v2.8 — 영웅 팩 4종(스타로드·가모라·드랙스·베놈) 2인 스모크
                ("drang", "star-lord", "gamora"),
                ("collector1", "drax", "venom"),
                ("nebula", "venom", "star-lord"),
                ("ronan", "gamora", "drax"),
                // v3.2 — 사악한 동기(Wave 5) 5시나리오 + 영웅 팩 4종·동봉 영웅 2명
                ("sandman", "ghost-spider", "miles-morales"),
                ("venom", "ghost-spider", "nova"),
                ("mysterio", "miles-morales", "ironheart"),
                ("sinister_six", "nova", "spider-ham"),
                ("venom_goblin", "ironheart", "spdr"),
                // v2.9 — 매드 타이탄의 그림자(Wave 4) 6시나리오 + 영웅 팩 4종·동봉 영웅 2명
                ("ebony_maw", "spectrum", "adam-warlock"),
                ("tower_defense", "nebula", "war-machine"),
                ("thanos", "valkyrie", "vision"),
                ("hela", "spectrum", "nebula"),
                ("loki", "war-machine", "vision"),
                ("the_hood", "adam-warlock", "valkyrie"),
                // v3.9 — 뮤턴트 제네시스(Wave 6-1) 동봉 영웅 2명
                ("rhino", "colossus", "shadowcat"),
                ("klaw", "shadowcat", "colossus"),
                ("ultron", "colossus", "shadowcat"),
                ("crossbones", "shadowcat", "colossus"),
                // v3.12 — 사이클롭스 · 피닉스(Wave 6-3) 및 뮤턴트 제네시스 시나리오
                ("rhino", "cyclops", "phoenix"),
                ("klaw", "phoenix", "cyclops"),
                ("sabretooth", "cyclops", "phoenix"),
                ("master_mold", "phoenix", "colossus"),
                ("magneto", "cyclops", "shadowcat"),
                // v3.13 — 울버린 · 스톰(Wave 6-4) 및 뮤턴트 제네시스 시나리오
                ("rhino", "wolverine", "storm"),
                ("klaw", "storm", "wolverine"),
                ("sabretooth", "wolverine", "storm"),
                ("magneto", "storm", "wolverine"),
                ("venom_goblin", "wolverine", "storm"),
            };
            int errors = 0;
            foreach (var spec in specs)
            {
                string id = spec.scenario + "/" + spec.h1 + "+" + spec.h2;
                try
                {
                    int rounds = PlayOne(spec.scenario, spec.h1, spec.h2, maxRounds, seedBase, out string err, out bool ended, out bool won);
                    if (err != null)
                    {
                        errors++;
                        Console.WriteLine($"  ✗ {id}  round={rounds}  ERROR: {err}");
                    }
                    else
                    {
                        Console.WriteLine($"  · {id}  round={rounds}  ended={ended} won={won}");
                    }
                }
                catch (Exception ex)
                {
                    errors++;
                    Console.WriteLine($"  ✗ {id}  예외: {ex.GetType().Name}: {ex.Message}");
                }
            }
            Console.WriteLine($"\nduo_smoke — {specs.Length} runs / {errors} errors  (최대 {maxRounds}라운드 · 시드 {seedBase})");
            return errors == 0 ? 0 : 1;
        }

        private static int PlayOne(string scenario, string h1, string h2, int maxRounds, int seedBase,
                                   out string error, out bool ended, out bool won)
        {
            error = null; ended = false; won = false;
            var ui = new StubUi();
            var g = new Game(ui, 9090 + scenario.Length * 37 + seedBase * 977);
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                if (p.Title == "방어 선택")
                {
                    int dmg = p.Amount;
                    if (dmg >= 3)
                    {
                        for (int k = 0; k < p.Options.Count; k++)
                            if (p.Options[k].Enabled && (p.Options[k].Tag as string) == "hero") return k;
                    }
                    if (dmg >= 2)
                    {
                        for (int k = 0; k < p.Options.Count; k++)
                            if (p.Options[k].Enabled && (p.Options[k].Tag as string) == "ally") return k;
                    }
                    return 0;
                }
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return p.Options.Count > 0 ? 0 : -1;
            };

            try
            {
                g.NewGame(new GameSetup(scenario, Difficulty.Normal, null, h1) { PlayerCount = 2, HeroKey2 = h2 });
                // v2.0 P5 — 캉은 시간대 분리 구간까지 실제로 돌려 본다(캉 (I) 격파 → 분리 → 합류 → 캉 III).
                if (g.IsKang && g.Villain != null)
                {
                    g.Villain.Damage = g.Villain.MaxHp;
                    g.VillainDefeated();
                    Console.WriteLine($"    (캉 시간대 분리부터 — split={g.KangTimeSplit})");
                }
                int guard = 0;
                while (!g.GameEnded && guard++ < maxRounds * 4)
                {
                    if (g.Phase != Phase.Player) break;
                    PlayerState p = g.Active;
                    if (p.Defeated) { g.EndPlayerPhase(); continue; }

                    RunTurn(g);

                    if (!g.GameEnded && g.Phase == Phase.Player) g.EndPlayerPhase();
                }
                ended = g.GameEnded;
                won = g.PlayerWon;
                return g.Round;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                return g.Round;
            }
        }

        /// <summary>지금 플레이어의 턴 하나(형태·카드·동료·기본 행동).</summary>
        private static void RunTurn(Game g)
        {
            PlayerState p = g.Active;
            int saved = g.ActiveIndex;
            try
            {
                g.ActiveIndex = p.Index;
                if (g.Form == Form.AlterEgo && !p.FormChangedThisRound && p.Identity.Damage <= 2) g.FlipForm();
                if (g.Form == Form.Hero && !p.FormChangedThisRound && p.Identity.Damage >= 7) g.FlipForm();
                if (g.Form == Form.AlterEgo && !p.Identity.Exhausted && p.Identity.Damage > 0) g.Recover();

                foreach (Card c in p.Hand.ToList())
                {
                    if (g.GameEnded || g.Phase != Phase.Player) break;
                    if (c.Def.Kind == CardType.Resource) continue;
                    if (!p.Hand.Contains(c)) continue;
                    g.PlayCard(c);
                }
                foreach (Card a in p.Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted).ToList())
                {
                    if (g.GameEnded || g.Phase != Phase.Player) break;
                    if (g.Threat >= 4) g.AllyThwart(a); else g.AllyAttack(a);
                }
                if (!g.GameEnded && !p.Identity.Exhausted)
                {
                    if (g.Form == Form.Hero)
                    {
                        if (g.Threat >= 5) g.HeroBasicThwart();
                        else g.HeroBasicAttack();
                    }
                    else g.Recover();
                }
            }
            finally
            {
                if (g.ActiveIndex != saved) g.ActiveIndex = saved;
            }
        }
    }
}
