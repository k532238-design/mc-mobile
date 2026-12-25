using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간44 확정 오류 E1~E5 (2026-12-25).
    /// 보고서 v3.17.11 기준을 현재 코드에 대조해 맞는 것만 고친 회귀 테스트.
    /// </summary>
    public static partial class Program
    {
        private static Card S44Minion(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = Math.Max(1, c.Def.Hp);
            c.EngagedWith = g.Active;
            g.Minions.Add(c);
            return c;
        }

        private static int S44CountEverywhere(Game g, string code)
        {
            int n = 0;
            n += g.EncounterDeck.Count(c => c.Def != null && c.Def.Code == code);
            n += g.EncounterDiscard.Count(c => c.Def != null && c.Def.Code == code);
            n += g.SetAside.Count(c => c.Def != null && c.Def.Code == code);
            if (g.Villain != null)
                n += g.Villain.Attachments.Count(c => c.Def != null && c.Def.Code == code);
            foreach (PlayerState p in g.Players)
                n += p.FacedownEncounters.Count(c => c.Def != null && c.Def.Code == code);
            return n;
        }

        private static void CoreAuditSection44E20261225(StubUi ui)
        {
            Section("전수조사 구간44 확정 오류 E1~E5 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 45069 — 유전자 풀 9→8로 내려가면 체력 +3 환원, 피해 4면 격파
            {
                Game g = NewSetup(ui, "unus", Difficulty.Normal,
                    CardDatabase.Scenario("unus").Recommend, "bishop", 44);
                g.Minions.Clear();
                Check(g.GenePool != null, "E1 우누스 셋업: 유전자 풀 플레이에 있음");
                g.GenePool.Threat = 9;
                Card soldier = S44Minion(g, "45069");   // 인쇄 체력 3
                g.W83InfiniteSoldierEntered(soldier);
                Check(soldier.MaxHp == 6, "E1 유전자 풀 9: 병사 체력 3+3=6",
                    "maxHp=" + soldier.MaxHp);
                soldier.Damage = 4;
                g.RemoveThreat(g.GenePool, 1, "테스트");
                Check(g.GenePoolThreat == 8 && !g.Minions.Contains(soldier),
                    "E1 유전자 풀 9→8: +3 환원돼 피해 4 병사 격파",
                    "threat=" + g.GenePoolThreat + " inPlay=" + g.Minions.Contains(soldier));

                // 피해가 줄어든 최대 체력 미만이면 살아남고 체력만 환원
                g.GenePool.Threat = 9;
                Card soldier2 = S44Minion(g, "45069");
                g.W83InfiniteSoldierEntered(soldier2);
                soldier2.Damage = 2;
                g.RemoveThreat(g.GenePool, 1, "테스트");
                Check(g.Minions.Contains(soldier2) && soldier2.MaxHp == 3,
                    "E1 유전자 풀 9→8: 피해 2 병사는 체력 3으로 환원돼 생존",
                    "maxHp=" + soldier2.MaxHp);

                // 본문 무효 병사는 9 이상이어도 +3 없음, 무효 해제 시 다시 +3
                g.GenePool.Threat = 9;
                g.W83RefreshInfinites();
                Check(soldier2.MaxHp == 6, "E1 유전자 풀 다시 9: 체력 +3 재적용",
                    "maxHp=" + soldier2.MaxHp);
                g.VivianBlankedCards.Add(soldier2);
                g.W83RefreshInfinites();
                Check(soldier2.MaxHp == 3, "E1 본문 무효 병사: 유전자 풀 9여도 +3 없음",
                    "maxHp=" + soldier2.MaxHp);
                g.VivianBlankedCards.Remove(soldier2);
                g.W83RefreshInfinites();
                Check(soldier2.MaxHp == 6, "E1 본문 무효 해제: 체력 +3 복귀",
                    "maxHp=" + soldier2.MaxHp);
            }

            // E2 45111 — 덱이 비면 멈추고 재셔플·가속 없음
            {
                Game g = NewSetup(ui, "apocalypse", Difficulty.Normal,
                    CardDatabase.Scenario("apocalypse").Recommend, "bishop", 44);
                Check(g.Villain != null && g.Villain.Def.Hp == 9,
                    "E2 아포칼립스 (II) 인쇄 체력 9 (X=9)",
                    g.Villain != null ? g.Villain.Def.Code : "null");
                g.EncounterDeck.Clear();
                g.EncounterDiscard.Clear();
                for (int i = 0; i < 2; i++)
                {
                    Card c = g.NewCard("45110"); c.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Add(c);
                }
                for (int i = 0; i < 10; i++)
                {
                    Card c = g.NewCard("45110"); c.Zone = Zone.EncounterDiscard;
                    g.EncounterDiscard.Add(c);
                }
                g.MainAccel = 0;
                g.W83ApocalypseSolution();
                Check(g.EncounterDeck.Count == 0 && g.EncounterDiscard.Count == 12 && g.MainAccel == 0,
                    "E2 덱 2장·X=9: 2장만 버리고 멈춤, 재셔플·가속 없음",
                    "deck=" + g.EncounterDeck.Count + " disc=" + g.EncounterDiscard.Count +
                    " accel=" + g.MainAccel);

                // 덱이 충분하면 정확히 X장
                g.EncounterDeck.Clear();
                g.EncounterDiscard.Clear();
                for (int i = 0; i < 15; i++)
                {
                    Card c = g.NewCard("45110"); c.Zone = Zone.EncounterDeck;
                    g.EncounterDeck.Add(c);
                }
                g.W83ApocalypseSolution();
                Check(g.EncounterDeck.Count == 6 && g.EncounterDiscard.Count == 9,
                    "E2 덱 15장·X=9: 정확히 9장 버림",
                    "deck=" + g.EncounterDeck.Count + " disc=" + g.EncounterDiscard.Count);
            }

            // E3 45109 — 하수인 없으면 쇄도 후 버림, 빌런 미장착
            {
                Game g = NewSetup(ui, "apocalypse", Difficulty.Normal,
                    CardDatabase.Scenario("apocalypse").Recommend, "bishop", 44);
                g.Minions.Clear();
                int villainAtkBefore = g.VillainAtk;
                int facedownBefore = g.Active.FacedownEncounters.Count;
                Card fittest = g.NewCard("45109");
                g.ResolveEncounter(fittest);
                Check(!g.Villain.Attachments.Contains(fittest) &&
                      g.EncounterDiscard.Contains(fittest) &&
                      g.Active.FacedownEncounters.Count == facedownBefore + 1 &&
                      g.VillainAtk == villainAtkBefore,
                    "E3 45109 하수인 없음: 쇄도 1장 후 버림, 빌런 장착·공격 +1 없음",
                    "att=" + g.Villain.Attachments.Contains(fittest) +
                    " disc=" + g.EncounterDiscard.Contains(fittest) +
                    " facedown=" + g.Active.FacedownEncounters.Count +
                    " atk " + villainAtkBefore + "->" + g.VillainAtk);

                // 하수인 있으면 장착 +5·강인함, 본문 무효면 +5 해제
                Card minion = S44Minion(g, "45112");   // 건틀릿 체력 5
                Card fittest2 = g.NewCard("45109");
                g.ResolveEncounter(fittest2);
                Check(minion.Attachments.Contains(fittest2) && minion.MaxHp == 10 && minion.Tough,
                    "E3 45109 하수인 있음: 장착해 체력 5+5=10·강인함",
                    "maxHp=" + minion.MaxHp + " tough=" + minion.Tough);
                g.VivianBlankedCards.Add(fittest2);
                Check(minion.MaxHp == 5, "E3 45109 본문 무효: 체력 +5 해제",
                    "maxHp=" + minion.MaxHp);
                g.VivianBlankedCards.Remove(fittest2);
                Check(minion.MaxHp == 10, "E3 45109 본문 무효 해제: 체력 +5 복귀",
                    "maxHp=" + minion.MaxHp);
            }

            // E3 같은 패턴 45124 — 하수인 없으면 버림, 빌런 미장착
            {
                Game g = NewSetup(ui, "dark_beast", Difficulty.Normal,
                    CardDatabase.Scenario("dark_beast").Recommend, "bishop", 44);
                g.Minions.Clear();
                g.EncounterDeck.Clear();
                g.EncounterDiscard.Clear();
                for (int i = 0; i < 3; i++)
                {
                    Card c = g.NewCard("45125"); c.Zone = Zone.EncounterDeck;   // 배반만
                    g.EncounterDeck.Add(c);
                }
                Card cruel = g.NewCard("45124");
                g.ResolveEncounter(cruel);
                Check(!g.Villain.Attachments.Contains(cruel) &&
                      g.EncounterDiscard.Contains(cruel),
                    "E3 45124 하수인 없음: 버려지고 빌런 장착 없음",
                    "att=" + g.Villain.Attachments.Contains(cruel) +
                    " disc=" + g.EncounterDiscard.Contains(cruel));

                // 하수인이 버려지면 공개해 장착 +2·경호, 본문 무효면 둘 다 해제
                g.EncounterDeck.Clear();
                Card gauntlet = g.NewCard("45112"); gauntlet.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(gauntlet);
                Card cruel2 = g.NewCard("45124");
                g.ResolveEncounter(cruel2);
                Check(g.Minions.Contains(gauntlet) && gauntlet.Attachments.Contains(cruel2) &&
                      gauntlet.MaxHp == 7 && g.W83HasGuard(gauntlet),
                    "E3 45124 하수인 공개·장착: 체력 5+2=7·경호",
                    "maxHp=" + gauntlet.MaxHp + " guard=" + g.W83HasGuard(gauntlet));
                g.VivianBlankedCards.Add(cruel2);
                Check(gauntlet.MaxHp == 5 && !g.W83HasGuard(gauntlet),
                    "E3 45124 본문 무효: 체력 +2·경호 해제",
                    "maxHp=" + gauntlet.MaxHp + " guard=" + g.W83HasGuard(gauntlet));
                g.VivianBlankedCards.Remove(cruel2);
            }

            // E3 같은 패턴 45145 — 하수인 없으면 쇄도 후 버림
            {
                Game g = NewSetup(ui, "apocalypse", Difficulty.Normal,
                    CardDatabase.Scenario("apocalypse").Recommend, "bishop", 44);
                g.Minions.Clear();
                int facedownBefore = g.Active.FacedownEncounters.Count;
                Card guardsman = g.NewCard("45145");
                g.ResolveEncounter(guardsman);
                Check(!g.Villain.Attachments.Contains(guardsman) &&
                      g.EncounterDiscard.Contains(guardsman) &&
                      g.Active.FacedownEncounters.Count == facedownBefore + 1,
                    "E3 45145 하수인 없음: 쇄도 후 버림, 빌런 장착 없음",
                    "att=" + g.Villain.Attachments.Contains(guardsman) +
                    " disc=" + g.EncounterDiscard.Contains(guardsman));
            }

            // E4·E5 전문가 다크 비스트 — 고글 1장만 장착, 뒷면 조우 각 1장
            {
                Game g = NewSetup(ui, "dark_beast", Difficulty.Expert,
                    CardDatabase.Scenario("dark_beast").Recommend, "bishop", 44);
                Check(g.Villain != null && g.Villain.Def.Code == "45119",
                    "E5 전문가 다크 비스트 (II)로 시작",
                    g.Villain != null ? g.Villain.Def.Code : "null");
                Check(g.Villain.Attachments.Count(c => c.Def.Code == "45122") == 1 &&
                      S44CountEverywhere(g, "45122") == 1,
                    "E4 전문가 첨단 고글: 세트 원본 1장만 장착, 중복 없음",
                    "att=" + g.Villain.Attachments.Count(c => c.Def.Code == "45122") +
                    " total=" + S44CountEverywhere(g, "45122"));
                Check(g.Active.FacedownEncounters.Count == 1,
                    "E5 전문가 다크 비스트 (II) 공개: 뒷면 조우 1장만",
                    "facedown=" + g.Active.FacedownEncounters.Count);

                // 일반 모드 — (I)는 조우 카드 지급 없음, 고글은 덱에 그대로
                Game g2 = NewSetup(ui, "dark_beast", Difficulty.Normal,
                    CardDatabase.Scenario("dark_beast").Recommend, "bishop", 44);
                Check(g2.Villain.Def.Code == "45118" &&
                      g2.Active.FacedownEncounters.Count == 0 &&
                      g2.Villain.Attachments.Count(c => c.Def.Code == "45122") == 0 &&
                      S44CountEverywhere(g2, "45122") == 1,
                    "E4·E5 일반 다크 비스트: 뒷면 0장, 고글 미장착 1장",
                    "facedown=" + g2.Active.FacedownEncounters.Count +
                    " total=" + S44CountEverywhere(g2, "45122"));

                // 2인 전문가 — 각 플레이어 1장씩 (플레이어별 반복 호출로 늘지 않음)
                var g3 = new Game(ui, 44);
                g3.NewGame(new GameSetup("dark_beast", Difficulty.Expert,
                    CardDatabase.Scenario("dark_beast").Recommend, "bishop")
                { PlayerCount = 2, HeroKey2 = "magik" });
                Check(g3.Players.All(p => p.FacedownEncounters.Count == 1) &&
                      S44CountEverywhere(g3, "45122") == 1,
                    "E5 2인 전문가 다크 비스트: 각 플레이어 뒷면 1장, 고글 1장",
                    string.Join(",", g3.Players.Select(p => p.FacedownEncounters.Count)));
            }
        }
    }
}
