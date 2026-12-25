using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간44 판단 P1~P5 · 근사 A1~A16 (2026-12-25).
    /// 보고서 v3.17.11 기준을 현재 코드에 대조해 룰 확정 가능한 것만 고친 회귀 테스트.
    /// P1(유전자 풀 셋업 +1/+2)은 룰북 권고(선택 규칙) 채택 여부라 결정 사안으로 남겨
    /// 여기서 수치를 고정하지 않는다.
    /// </summary>
    public static partial class Program
    {
        private static Card S44PAMinion(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = Math.Max(1, c.Def.Hp);
            c.EngagedWith = g.Active;
            g.Minions.Add(c);
            return c;
        }

        private static Card S44PAAttach(Game g, Card host, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Host = host;
            host.Attachments.Add(c);
            return c;
        }

        private static void CoreAuditSection44PA20261225(StubUi ui)
        {
            Section("전수조사 구간44 판단·근사 P/A (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // P2 45090 — 남은 체력 기준, 비행 빌런 제외(네 기사 밖 포함)
            {
                Game g = NewSetup(ui, "four_horsemen", Difficulty.Normal, "", "bishop", 44);
                Card death = g.CrewVillains.First(v => v.Def.En == "Death");
                Card other = g.CrewVillains.First(v => v.Def.En != "Death");
                foreach (Card v in g.CrewVillains) v.Damage = 0;
                death.Damage = death.MaxHp - 1;    // 남은 체력 1이지만 [[비행]]
                other.Damage = other.MaxHp - 2;    // 남은 체력 2
                Card horse = g.NewCard("45090");
                g.ResolveEncounter(horse);
                Check(other.Attachments.Contains(horse) && !death.Attachments.Contains(horse),
                    "P2 황금마: 비행인 죽음(남은1)을 빼고 남은 체력 최소 빌런에게 장착",
                    "host=" + (horse.Host != null ? horse.Host.Def.En : "null"));

                Game g2 = NewSetup(ui, "unus", Difficulty.Normal,
                    CardDatabase.Scenario("unus").Recommend, "bishop", 44);
                Card horse1 = g2.NewCard("45090");
                g2.ResolveEncounter(horse1);
                Check(g2.Villain.Attachments.Contains(horse1),
                    "P2 황금마: 네 기사 밖에서도 비행 없는 빌런에게 장착");
                Card horse2 = g2.NewCard("45090");
                g2.ResolveEncounter(horse2);
                Check(g2.Villain.Attachments.Count(a => a.Def.Code == "45090") == 1 &&
                      g2.EncounterDiscard.Contains(horse2),
                    "P2 황금마: 유일한 빌런이 이미 비행이면 장착하지 못하고 버려짐",
                    "attached=" + g2.Villain.Attachments.Count(a => a.Def.Code == "45090"));
            }

            // P3 45091 — (attack) 능력 경로(StrikeAndRetaliate)에서도 반응 창, 중복 제시 없음
            {
                Game g = NewSetup(ui, "four_horsemen", Difficulty.Normal, "", "bishop", 44);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card death = g.CrewVillains.First(v => v.Def.En == "Death");
                Card wing = S44PAAttach(g, death, "45091");
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title.Contains("금속 날개") ? 1 : 0;   // 거절
                g.StrikeAndRetaliate(g.Identity, death, 1, "테스트 (attack) 능력", false);
                int prompts = ui.Prompts.Count(p => p.Title.Contains("금속 날개"));
                Check(prompts == 1 && death.Attachments.Contains(wing),
                    "P3 금속 날개: (attack) 능력으로 공격한 뒤에도 히어로 반응 제시",
                    "prompts=" + prompts);
                // 같은 [[공격]] 이벤트 종료 시점에 거절한 반응을 다시 묻지 않는다
                g.LastAttackEventTargets.Clear();
                g.LastAttackEventTargets.Add(death);
                g.W83AfterAttackEvent();
                prompts = ui.Prompts.Count(p => p.Title.Contains("금속 날개"));
                Check(prompts == 1, "P3 금속 날개: 이벤트 종료 시 중복 제시 없음",
                    "prompts=" + prompts);
                // 수락하면 강제 반응 해결 후 버려진다
                ui.Chooser = p => 0;
                g.StrikeAndRetaliate(g.Identity, death, 1, "테스트 (attack) 능력", false);
                Check(!death.Attachments.Contains(wing) && g.EncounterDiscard.Contains(wing),
                    "P3 금속 날개: 수락 시 강제 반응 해결하고 버려짐");
            }

            // P4 45075b — find는 조우 버린 더미까지 뒤진다
            {
                Game g = NewSetup(ui, "unus", Difficulty.Normal,
                    CardDatabase.Scenario("unus").Recommend, "bishop", 44);
                string minionCode = g.Active.HeroDeck.NemesisMinion;   // 45026
                Card minion = g.SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == minionCode);
                Check(minion != null && g.W83PursuitEnv != null,
                    "P4 셋업: 네메시스 하수인이 따로 빼 둔 영역에 있음",
                    "minion=" + minionCode);
                g.SetAside.Remove(minion);
                minion.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(minion);
                g.W83PursuitEnv.Counters = g.PlayerCount + 2;
                g.W83AddPursuitCounter(1, "테스트");
                Check(g.Minions.Contains(minion),
                    "P4 과거의 추격: 버린 더미에 있는 네메시스 하수인도 찾아 공개",
                    "inPlay=" + g.Minions.Contains(minion));
                Check(g.W83PursuitEnv.Def.Code == "45075a" && g.W83PursuitEnv.Counters == 0,
                    "P4 과거의 추격: 해결 뒤 앞면·카운터 초기화");
            }

            // P5 45100 — each phase는 플레이어/빌런 단계를 따로 센다
            {
                Game g = NewSetup(ui, "four_horsemen", Difficulty.Normal, "", "bishop", 44);
                Card rel = g.NewCard("45100");
                rel.Zone = Zone.Play; rel.Threat = 5;
                g.SideSchemes.Add(rel);
                Card hound = g.NewCard("45098");
                g.Round = 1; g.Phase = Phase.Player;
                Check(g.W83HoundFirstSurge(hound), "P5 하운드: 플레이어 단계 첫 공개 쇄도");
                Check(!g.W83HoundFirstSurge(hound), "P5 하운드: 같은 단계 두 번째는 쇄도 없음");
                g.Phase = Phase.Villain;
                Check(g.W83HoundFirstSurge(hound), "P5 하운드: 빌런 단계 첫 공개도 쇄도(each phase)");
                g.Phase = Phase.Player;
                Check(!g.W83HoundFirstSurge(hound), "P5 하운드: 같은 라운드 플레이어 단계 재공개는 없음");
                g.Round = 2;
                g.VivianBlankedCards.Add(rel);
                Check(!g.W83HoundFirstSurge(hound), "P5 하운드: 45100 본문 무효면 쇄도 없음");
                g.VivianBlankedCards.Remove(rel);
                Check(g.W83HoundFirstSurge(hound), "P5 하운드: 무효 해제 후 그 단계 첫 공개로 쇄도");
            }

            // A1 45117 — 공개가 아닌 진입·본문 무효에서는 When Revealed 무발동
            {
                Game g = NewSetup(ui, "apocalypse", Difficulty.Normal,
                    CardDatabase.Scenario("apocalypse").Recommend, "bishop", 44);
                g.EncounterDeck.Clear();
                Card rider = g.NewCard("45112"); rider.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(rider);
                Card scheme = g.NewCard("45117");
                scheme.Zone = Zone.Play; scheme.Threat = 3;
                g.SideSchemes.Add(scheme);
                CardSystem.TrySideSchemeEnter(g, scheme, null, isRevealed: false);
                Check(g.EncounterDeck.Contains(rider) && !g.Minions.Contains(rider),
                    "A1 다크 라이더스: 공개가 아닌 진입에서는 하수인을 찾지 않음");
                g.VivianBlankedCards.Add(scheme);
                CardSystem.TrySideSchemeEnter(g, scheme, null, isRevealed: true);
                Check(g.EncounterDeck.Contains(rider) && !g.Minions.Contains(rider),
                    "A1 다크 라이더스: 본문 무효면 공개돼도 무발동");
                g.VivianBlankedCards.Remove(scheme);
                CardSystem.TrySideSchemeEnter(g, scheme, null, isRevealed: true);
                Check(g.Minions.Contains(rider),
                    "A1 다크 라이더스: 공개되면 하수인을 찾아 공개");
            }

            // A2 45109 — 체력 +5는 본문 무효 시 해제(동적 게터 현행 확인)
            {
                Game g = NewSetup(ui, "apocalypse", Difficulty.Normal,
                    CardDatabase.Scenario("apocalypse").Recommend, "bishop", 44);
                Card m = S44PAMinion(g, "45097");   // 인쇄 체력 5
                Card fittest = S44PAAttach(g, m, "45109");
                Check(m.MaxHp == m.Def.Hp + 5, "A2 가장 적합한 자: 장착 적 체력 +5",
                    "maxHp=" + m.MaxHp);
                g.VivianBlankedCards.Add(fittest);
                Check(m.MaxHp == m.Def.Hp, "A2 가장 적합한 자: 본문 무효면 +5 해제",
                    "maxHp=" + m.MaxHp);
            }

            // A4 45099 — 본문 무효면 공격 끝 버림도 없음
            {
                Game g = NewSetup(ui, "four_horsemen", Difficulty.Normal, "", "bishop", 44);
                Card m = S44PAMinion(g, "45098");
                Card spear = S44PAAttach(g, m, "45099");
                g.VivianBlankedCards.Add(spear);
                g.W83AfterMinionAttack(m, false);
                Check(m.Attachments.Contains(spear),
                    "A4 에너지 창: 본문 무효면 공격이 끝나도 버려지지 않음");
                g.VivianBlankedCards.Remove(spear);
                g.W83AfterMinionAttack(m, false);
                Check(!m.Attachments.Contains(spear) && g.EncounterDiscard.Contains(spear),
                    "A4 에너지 창: 공격이 끝나면 버려짐");
            }

            // A5 45080 — 본문 무효면 턴 시작 강제 반응 무발동
            {
                Game g = NewSetup(ui, "unus", Difficulty.Normal,
                    CardDatabase.Scenario("unus").Recommend, "bishop", 44);
                Card obl = g.NewCard("45080");
                obl.Zone = Zone.Play; obl.Owner = g.Active;
                g.Play.Add(obl);
                int deckBefore = g.Deck.Count;
                int countersBefore = g.W83PursuitEnv.Counters;
                g.VivianBlankedCards.Add(obl);
                g.W83OnTurnStart();
                Check(g.Deck.Count == deckBefore && g.W83PursuitEnv.Counters == countersBefore,
                    "A5 다가오는 것: 본문 무효면 덱을 버리지 않음");
                g.VivianBlankedCards.Remove(obl);
                g.W83OnTurnStart();
                Check(g.Deck.Count == deckBefore - 1,
                    "A5 다가오는 것: 턴 시작에 덱 맨 위 1장 버림",
                    "deck=" + g.Deck.Count + "/" + deckBefore);
            }

            // A6 45076 등 ★부스트 — 활성화 해결 뒤에 추격 카운터
            {
                Game g = NewSetup(ui, "unus", Difficulty.Normal,
                    CardDatabase.Scenario("unus").Recommend, "bishop", 44);
                g.W83PursuitEnv.Counters = 0;
                g.W83QueuePursuitBoost("어두운 계획 (부스트)");
                Check(g.W83PursuitEnv.Counters == 0,
                    "A6 추격 부스트: 활성화 도중에는 카운터를 놓지 않음");
                g.W83AfterVillainAttack(g.Villain);
                Check(g.W83PursuitEnv.Counters == 1,
                    "A6 추격 부스트: 활성화가 해결된 뒤 카운터 1개",
                    "counters=" + g.W83PursuitEnv.Counters);
            }

            // A7 45089 — 본문 무효면 격파 효과 없음
            {
                Game g = NewSetup(ui, "four_horsemen", Difficulty.Normal, "", "bishop", 44);
                Card scheme = g.NewCard("45089");
                scheme.Zone = Zone.Play;
                g.SideSchemes.Add(scheme);
                g.LastSchemeDefeatCredit = g.Active;
                int dmgBefore = g.Identity.Damage;
                g.VivianBlankedCards.Add(scheme);
                CardSystem.TrySideSchemeDefeat(g, scheme);
                Check(g.Identity.Damage == dmgBefore,
                    "A7 죽음의 유령: 본문 무효면 격파 피해 없음");
                g.VivianBlankedCards.Remove(scheme);
                CardSystem.TrySideSchemeDefeat(g, scheme);
                Check(g.Identity.Damage == dmgBefore + 1,
                    "A7 죽음의 유령: 격파한 플레이어 캐릭터에게 피해 1",
                    "dmg=" + g.Identity.Damage);
            }

            // A10·A11 — 옛 단계/성채가 제거 영역에 남음, 본문 무효 격파 가로채기 없음
            {
                Game g = NewSetup(ui, "apocalypse", Difficulty.Normal,
                    CardDatabase.Scenario("apocalypse").Recommend, "bishop", 44);
                Card oldStage = g.Villain;   // 45101b (II)
                g.Threat = 5;
                if (g.MainScheme != null) g.MainScheme.Threat = 5;
                bool done = g.W83ApocalypseMainCompleted();
                Check(done && g.Villain.Def.Code == "45102a" &&
                      g.RemovedFromGame.Contains(oldStage) && oldStage.Zone == Zone.Removed,
                    "A10 아포칼립스 (II)→(III): 옛 단계가 게임에서 제거됨",
                    "villain=" + g.Villain.Def.Code);

                Card citadel = g.NewCard("45104b");
                citadel.Zone = Zone.Play; citadel.Threat = 0;
                g.SideSchemes.Add(citadel);
                bool intercepted = g.W83EmpireSchemeDefeatIntercept(citadel);
                Check(intercepted && g.RemovedFromGame.Contains(citadel) &&
                      g.SideSchemes.Any(s => s.Def != null && s.Def.Code == "45105a"),
                    "A11 우뚝 솟은 성채: 제거 영역에 남고 폭군의 왕좌 공개");

                Card heart = g.NewCard("45104a");
                heart.Zone = Zone.Play;
                g.SideSchemes.Add(heart);
                g.VivianBlankedCards.Add(heart);
                Check(!g.W83EmpireSchemeDefeatIntercept(heart),
                    "A11 제국의 심장: 본문 무효면 격파 효과로 뒤집지 않음");
            }

            // A13 — 배경 환경 본문 무효면 특수 능력 무발동
            {
                Game g = NewSetup(ui, "dark_beast", Difficulty.Normal,
                    CardDatabase.Scenario("dark_beast").Recommend, "bishop", 44);
                Card env = g.W83SettingEnv;
                Check(env != null, "A13 다크 비스트 셋업: 배경 환경 공개됨");
                if (env != null)
                {
                    int deckBefore = g.Deck.Count;
                    int threatBefore = g.Threat;
                    int dmgBefore = g.Identity.Damage;
                    g.VivianBlankedCards.Add(env);
                    g.W83ResolveSettingSpecial("테스트");
                    Check(g.Deck.Count == deckBefore && g.Threat == threatBefore &&
                          g.Identity.Damage == dmgBefore,
                        "A13 배경 특수: 환경 본문 무효면 해결하지 않음",
                        "env=" + env.Def.Code);
                }
            }

            ui.Chooser = p => 0;
        }
    }
}
