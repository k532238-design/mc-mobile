using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection26DecisionApproxKeep20261224(StubUi ui)
        {
            Section("전수조사 구간26 판단 P1-P2·근사 A1-A5 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // P1 울림 카운터 정확히 2개에서 27083 — 즉시 고요로 뒤집혀 피해 1, 위협 제거 없음
            {
                Game g = NewSetup(ui, "venom", Difficulty.Normal, "bomb_scare", "ghost-spider", 26);
                g.TestFreePlay = true; g.Form = Form.Hero; g.Threat = 5;
                g.SmFlipBellTower("테스트");
                g.SmBellTower.Counters = 2;
                int dmg = g.Identity.Damage;
                g.ResolveEncounter(g.NewCard("27083"));
                Check(!g.SmBellRinging && g.Identity.Damage == dmg + 1 && g.Threat == 5,
                    "P1 울림 카운터 2개 제거 시 고요로 뒤집혀 피해 1");
                // 대조: 울림 카운터 4개면 울림 유지·위협 1 제거
                g.SmFlipBellTower("테스트");
                g.SmBellTower.Counters = 4;
                dmg = g.Identity.Damage;
                g.ResolveEncounter(g.NewCard("27083"));
                Check(g.SmBellRinging && g.SmBellTower.Counters == 2 &&
                      g.Identity.Damage == dmg && g.Threat == 4,
                    "P1 대조 울림 카운터 4개면 위협 1 제거");
            }

            // A2 본문 무효(27079) 중에는 카운터 0이어도 뒤집히지 않는다
            {
                Game g = NewSetup(ui, "venom", Difficulty.Normal, "bomb_scare", "ghost-spider", 26);
                g.TestFreePlay = true; g.Form = Form.Hero; g.Threat = 5;
                g.SmFlipBellTower("테스트");
                Card guard = g.NewCard("27079"); guard.Zone = Zone.Play; g.SideSchemes.Add(guard);
                g.SmBellTower.Counters = 2;
                int dmg = g.Identity.Damage;
                g.ResolveEncounter(g.NewCard("27083"));
                Check(g.SmBellRinging && g.SmBellTower.Counters == 0 &&
                      g.Identity.Damage == dmg && g.Threat == 4,
                    "A2 본문 무효 중 27083은 울림 면 판정 유지·뒤집힘 차단");
                Check(!g.SmBellTowerConstantFlip() && g.SmBellRinging,
                    "A2 본문 무효 중 상시 뒤집힘 차단");
                g.SideSchemes.Remove(guard);
                Check(g.SmBellTowerConstantFlip() && !g.SmBellRinging,
                    "A2 본문 무효가 풀리면 상시 뒤집힘 재개");
            }

            // A2 검수 후속 — 27079가 실제로 플레이를 떠나면 그 즉시 고요로 뒤집힌다
            {
                // 격파 경로 (CompleteSideScheme)
                Game g = NewSetup(ui, "venom", Difficulty.Normal, "bomb_scare", "ghost-spider", 26);
                g.TestFreePlay = true; g.Form = Form.Hero;
                g.SmFlipBellTower("테스트");
                Card guard = g.NewCard("27079"); guard.Zone = Zone.Play; guard.Threat = 1;
                g.SideSchemes.Add(guard);
                g.SmBellTower.Counters = 0;
                Check(g.SmBellRinging, "A2 격파 전 무효 중 울림 유지");
                g.CompleteSideSchemePublic(guard);
                Check(!g.SideSchemes.Contains(guard) && !g.SmBellRinging,
                    "A2 27079 격파 즉시 종탑 고요로 뒤집힘");
            }
            {
                // 버리기 경로 (DiscardFromPlay → 공용 구역 제거)
                Game g = NewSetup(ui, "venom", Difficulty.Normal, "bomb_scare", "ghost-spider", 26);
                g.TestFreePlay = true; g.Form = Form.Hero;
                g.SmFlipBellTower("테스트");
                Card guard = g.NewCard("27079"); guard.Zone = Zone.Play; guard.Threat = 1;
                g.SideSchemes.Add(guard);
                g.SmBellTower.Counters = 0;
                g.DiscardFromPlay(guard);
                Check(!g.SideSchemes.Contains(guard) && !g.SmBellRinging,
                    "A2 27079 버려짐 즉시 종탑 고요로 뒤집힘");
            }
            {
                // 대조: 27079가 두 장이면 한 장이 떠나도 무효 유지·뒤집힘 없음
                Game g = NewSetup(ui, "venom", Difficulty.Normal, "bomb_scare", "ghost-spider", 26);
                g.TestFreePlay = true; g.Form = Form.Hero;
                g.SmFlipBellTower("테스트");
                Card guard1 = g.NewCard("27079"); guard1.Zone = Zone.Play; guard1.Threat = 1;
                Card guard2 = g.NewCard("27079"); guard2.Zone = Zone.Play; guard2.Threat = 1;
                g.SideSchemes.Add(guard1); g.SideSchemes.Add(guard2);
                g.SmBellTower.Counters = 0;
                g.CompleteSideSchemePublic(guard1);
                Check(g.SmBellRinging, "A2 27079 한 장 남아 있으면 무효 유지");
                g.CompleteSideSchemePublic(guard2);
                Check(!g.SmBellRinging, "A2 27079 전부 떠나면 고요로 뒤집힘");
            }

            // P2 뒤집힘(2026-12-24) — 소진한 프라울러도 난도질(27060)로 공격하고 쇄도는 없다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider", 26);
                g.TestFreePlay = true; g.Form = Form.Hero;
                ui.Chooser = DefaultDuoChoice;
                Card prowler = g.NewCard("27058"); g.PutMinion(prowler);
                prowler.Exhausted = true;
                int dmg = g.Identity.Damage;
                int facedown = g.Active.FacedownEncounters.Count;
                g.ResolveEncounter(g.NewCard("27060"));
                Check(g.Identity.Damage > dmg && prowler.Exhausted &&
                      g.Active.FacedownEncounters.Count == facedown,
                    "P2 소진 프라울러도 공격·쇄도 없음·소진 유지");
                // 대조: 준비 상태면 공격한다
                prowler.Exhausted = false;
                g.ResolveEncounter(g.NewCard("27060"));
                Check(g.Identity.Damage > dmg, "P2 대조 준비 프라울러는 공격");
                ui.Chooser = p => 0;
            }

            // A1 환영 부스트는 미스테리오 활성화분만, 부스트 해결 직후 이동
            {
                Game g = NewSetup(ui, "mysterio", Difficulty.Normal, "bomb_scare", "ghost-spider", 26);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card illusion = g.NewCard("27089"); illusion.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, illusion);
                g.DrawBoostCards(1, "테스트", BoostKind.Attack, 2);
                g.ResolveBoostEffectsPreDamage();
                Check(g.Discard.Contains(illusion) && !g.EncounterDiscard.Contains(illusion),
                    "A1 미스테리오 활성화 환영 부스트는 해결 직후 내 버린 더미로(I단계)");
                g.ResolveBoostEffects(false);
                // 하수인 활성화 부스트의 환영은 이동하지 않는다
                Card minion = g.NewCard("27091"); g.PutMinion(minion);
                Card illusion2 = g.NewCard("27089"); illusion2.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, illusion2);
                g.DrawBoostCards(1, "테스트", BoostKind.Attack, 2, minion);
                g.ResolveBoostEffectsPreDamage();
                Check(!g.Discard.Contains(illusion2) && !g.Deck.Contains(illusion2),
                    "A1 하수인 활성화 환영 부스트는 이동하지 않음");
                g.ResolveBoostEffects(false);
                Check(g.EncounterDiscard.Contains(illusion2),
                    "A1 하수인 활성화 환영 부스트는 조우 버린 더미로");
            }

            // A3 장착된 업그레이드도 27097·27109 후보에 포함
            {
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "spider-man", 26);
                g.TestFreePlay = true; g.Form = Form.Hero;
                g.Play.Clear();
                Card up = g.NewCard("27009"); up.Zone = Zone.Play; up.Host = g.Identity;
                g.Identity.Attachments.Add(up);
                Card kraven = g.NewCard("27097"); kraven.Zone = Zone.Play; g.CrewVillains.Add(kraven);
                g.SmSinisterSixAfterAttack(kraven, true);
                Check(!g.Identity.Attachments.Contains(up) && g.Discard.Contains(up),
                    "A3 크레이븐이 장착된 업그레이드를 버린다");
            }
            {
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "spider-man", 26);
                g.TestFreePlay = true; g.Form = Form.Hero;
                g.Play.Clear();
                Card up = g.NewCard("27009"); up.Zone = Zone.Play; up.Host = g.Identity;
                g.Identity.Attachments.Add(up);
                Card support = g.NewCard("01006"); support.Zone = Zone.Play; g.Play.Add(support);
                Card electro = g.NewCard("27095"); electro.Zone = Zone.Play; g.CrewVillains.Add(electro);
                Card kraven = g.NewCard("27097"); kraven.Zone = Zone.Play; g.CrewVillains.Add(kraven);
                g.ResolveEncounter(g.NewCard("27109"));
                Check(!g.Identity.Attachments.Contains(up) && g.Discard.Contains(up) &&
                      !g.Play.Contains(support),
                    "A3 고급 패션이 장착 업그레이드(최고 비용)와 서포트(최저 비용)를 버린다",
                    $"attach={g.Identity.Attachments.Count} discardUp={g.Discard.Contains(up)} playSupport={g.Play.Contains(support)} crew={string.Join(",", g.CrewVillains.Select(v => v.Def.Code))} log={string.Join(" / ", g.Log.Skip(Math.Max(0, g.Log.Count - 6)))}");
            }

            // A4 모래 폭풍 분배는 한 창에서 고른다
            {
                Game g = NewDuo(ui, "sandman", Difficulty.Normal, "bomb_scare",
                                   "spider-man", "captain-marvel", 26);
                ui.Prompts.Clear();
                ui.Chooser = p => p.Message.Contains("분배를 고르세요") ? 3 : 0;
                int d1 = g.Players[0].Identity.Damage, d2 = g.Players[1].Identity.Damage;
                g.SmDealIndirectToPlayers(4, "모래 폭풍");
                Check(ui.Prompts.Count(p => p.Message.Contains("분배를 고르세요")) == 1,
                    "A4 간접 피해 분배 창 1개");
                Check(g.Players[0].Identity.Damage == d1 + 3 &&
                      g.Players[1].Identity.Damage == d2 + 1,
                    "A4 고른 분배대로 피해 적용");
                ui.Chooser = p => 0;
            }

            // A5 장착할 빌런이 없으면 버려지고, 엉뚱한 빌런에 붙지 않는다
            {
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "spider-man", 26);
                g.CrewVillains.Clear(); g.Villain = null;
                g.SetAside.RemoveAll(c => c.Def.Kind == CardType.Villain);
                Card att = g.NewCard("27103");
                g.AttachEncounter(att);
                Check(g.EncounterDiscard.Contains(att) && att.Host == null,
                    "A5 빌런 전원 부재 시 고양된 사기 버려짐");
                Card att2 = g.NewCard("27106");
                g.AttachEncounter(att2);
                Check(g.EncounterDiscard.Contains(att2) && att2.Host == null,
                    "A5 빌런 전원 부재 시 팀을 위한 희생 버려짐");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 26);
                Card att = g.NewCard("27103");
                g.AttachEncounter(att);
                Check(g.EncounterDiscard.Contains(att) && !g.Villain.Attachments.Contains(att),
                    "A5 시니스터 식스가 아니면 다른 빌런에 붙지 않고 버려짐");
            }
        }
    }
}
