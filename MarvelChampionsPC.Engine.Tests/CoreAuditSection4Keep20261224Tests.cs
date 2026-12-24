using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 전수조사 구간 4(그린 고블린 팩) 후속 킵 수정 회귀 테스트.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection4Keep20261224(StubUi ui)
        {
            Section("전수조사 구간4 후속 킵 (2026-12-24)");

            // 1. 적대적 인수 2인 — 덱 버리기가 손패를 늘리지 않는다
            {
                Game g = NewDuo(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man", "captain-marvel");
                int[] hand = g.Players.Select(p => p.Hand.Count).ToArray();
                int[] deck = g.Players.Select(p => p.Deck.Count).ToArray();
                int[] discard = g.Players.Select(p => p.Discard.Count).ToArray();
                ui.Chooser = p => 0;
                g.DuoEachPlayerMainSchemeCompleted("02004b");
                int infamy = g.Infamy;
                Check(infamy > 0 && g.Players.All(p => p.Hand.Count == hand[p.Index]),
                    "적대적 인수 2인: 버린 카드가 손패에 남지 않음",
                    string.Join("/", g.Players.Select(p => p.Hand.Count)));
                Check(g.Players.All(p => p.Deck.Count == deck[p.Index] - infamy
                                       && p.Discard.Count == discard[p.Index] + infamy),
                    "적대적 인수 2인: 각자 악명만큼 덱에서 버림", "infamy=" + infamy);
                Check(g.Players.All(p => !p.Hand.Intersect(p.Discard).Any()),
                    "적대적 인수 2인: 손패·버린 더미 중복 없음");
            }

            // 2. 뮤타젠 구름 — 에스컬레이션 +X는 고정 총량 (2인에서도 곱하지 않음)
            {
                Game g = NewDuo(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "spider-man", "captain-marvel");
                g.MainStageIndex = 1;   // 02018b
                int x = g.GoblinEnemyCount;
                Check(g.CurrentMainStage.Code == "02018b" && x > 0 && g.CurrentEscalationTotal == x,
                    "뮤타젠 구름: 에스컬레이션 총량 = 고블린 적 수 (인원 미곱)",
                    "x=" + x + " total=" + g.CurrentEscalationTotal);
                Check(g.VillainPhaseStepOneAmount() == x + g.AccelTotal(),
                    "뮤타젠 구름: 1단계 위협 = X + 가속", g.VillainPhaseStepOneAmount().ToString());
            }

            // 3. 부스트 피해 전 해결 — 고블린 네이션·재생 치료·꼬리 휘두르기
            {
                Game g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                g.Villain.Damage = 5;
                g.BoostCards.Clear();
                Card nation = g.NewCard("02027"); nation.Zone = Zone.EncounterDeck; g.BoostCards.Add(nation);
                Card heal = g.NewCard("02036"); heal.Zone = Zone.EncounterDeck; g.BoostCards.Add(heal);
                Card tail = g.NewCard("02040"); tail.Zone = Zone.EncounterDeck; g.BoostCards.Add(tail);
                ui.Chooser = p => 0;
                g.ResolveBoostEffectsPreDamage();
                Check(g.SideSchemes.Contains(nation), "고블린 네이션 부스트: 피해 전에 플레이에 놓임");
                Check(g.Villain.Damage == 3, "재생 치료 부스트: 피해 전에 빌런 치료 2", g.Villain.Damage.ToString());
                Check(g.Identity.Stunned, "꼬리 휘두르기 부스트: 피해 전에 기절");
            }

            // 4. 고블린 기사 — 활성화 종료 뒤(피해 전 아님)에 덱으로 섞인다
            {
                Game g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Card knight = g.NewCard("02022"); knight.Zone = Zone.EncounterDeck;
                g.BoostCards.Clear(); g.BoostCards.Add(knight);
                ui.Chooser = p => 0;
                g.ResolveBoostEffectsPreDamage();
                Check(!g.EncounterDeck.Contains(knight), "고블린 기사 부스트: 피해 전에는 섞이지 않음");
                g.ResolveBoostEffects(false);
                Check(g.EncounterDeck.Contains(knight), "고블린 기사 부스트: 활성화 뒤 조우 덱으로 섞임");
            }

            // 5. 꽁꽁 묶인 — 카드 효과 준비·직접 대입 준비·형태 전환 전부 차단, 벗어나면 해제
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "a_mess_of_things", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("02048"));
                Card tied = g.Play.FirstOrDefault(c => c.Def.Code == "02048");
                Check(tied != null && g.Identity.CannotReadyLocked, "꽁꽁 묶인: 장착 시 준비 잠금");
                g.Identity.Exhausted = true;
                Check(!g.TryReady(g.Identity, "테스트") && g.Identity.Exhausted,
                    "꽁꽁 묶인: 카드 효과 준비 차단");
                g.Identity.Exhausted = false;
                Check(g.Identity.Exhausted, "꽁꽁 묶인: 직접 대입 준비도 차단");
                Check(!g.ChangeFormByEffect() && g.Form == Form.Hero,
                    "꽁꽁 묶인: 카드 효과 형태 전환 차단");
                g.DiscardFromPlay(tied, "테스트");
                Check(!g.Identity.CannotReadyLocked, "꽁꽁 묶인: 벗어나면 준비 잠금 해제");
                g.Identity.Exhausted = false;
                Check(!g.Identity.Exhausted, "꽁꽁 묶인: 해제 뒤 준비 가능");
            }

            // 6. 네가 보인다 — 기절로 공격이 없으면 공격한 뒤 반응 없음
            {
                Game g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "spider-man");
                g.Form = Form.AlterEgo; g.Hand.Clear(); g.Minions.Clear();
                Card bomb = g.NewCard("02021"); bomb.Zone = Zone.Play; bomb.Host = g.Villain;
                g.Villain.Attachments.Add(bomb);
                g.Villain.Status |= Status.Stunned;
                int dmg = g.Identity.Damage;
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("02030"));
                Check(g.Villain.Attachments.Contains(bomb) && g.Identity.Damage == dmg,
                    "네가 보인다: 기절로 공격 없으면 호박 폭탄 반응 없음");
                Check(!g.Villain.Stunned, "네가 보인다: 기절은 제거됨");
            }

            // 7. 협공 — 당신과 교전 중인 하수인만 공격
            {
                Game g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "a_mess_of_things", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                g.Villain.Status |= Status.Stunned;   // 빌런 공격은 기절 제거로 대체
                PutMinionForTest(g, "02023");         // 고블린 병사 atk 2
                Card engaged = g.Minions.Last(); engaged.EngagedWith = g.Active;
                PutMinionForTest(g, "02023");
                Card notEngaged = g.Minions.Last(); notEngaged.EngagedWith = null;
                int dmg = g.Identity.Damage;
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
                g.ResolveEncounter(g.NewCard("02039"));
                Check(g.Identity.Damage == dmg + engaged.Def.Atk,
                    "협공: 교전 중인 하수인만 공격", (g.Identity.Damage - dmg).ToString());
                Check(g.Log.Any(l => l.Contains("협공:")), "협공: 로그 명칭 협공");
            }

            // 8. 엉망진창 — 일상 형태 기절도 캐릭터로 센다 (현행 유지)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "a_mess_of_things", "spider-man");
                g.Form = Form.AlterEgo; g.Hand.Clear();
                g.Identity.Status |= Status.Stunned;
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("02037"));
                Card scheme = g.SideSchemes.FirstOrDefault(c => c.Def.Code == "02037");
                Check(scheme != null && scheme.Threat >= 2,
                    "엉망진창: 일상 형태 기절도 세어 추가 위협 2",
                    scheme == null ? "없음" : scheme.Threat.ToString());
            }

            // 9. 광기의 천재 — 공격이 취소되면 쇄도
            {
                Game g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
                g.Form = Form.AlterEgo; g.Hand.Clear(); g.Minions.Clear();
                g.FlipGoblinForm(true);
                g.Form = Form.Hero;
                Card web = g.NewCard("01009"); web.Zone = Zone.Play; web.Host = g.Villain;
                g.Villain.Attachments.Add(web);
                int facedown = g.Active.FacedownEncounters.Count;
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("02013"));
                Check(g.Active.FacedownEncounters.Count == facedown + 1,
                    "광기의 천재: 공격 취소 시 쇄도 부여",
                    facedown + "→" + g.Active.FacedownEncounters.Count);
            }

            // 10. 툼스톤 — 만능 자원도 버리기 후보
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "running_interference", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card wild = g.NewCard("01055"); wild.Zone = Zone.Hand; g.Hand.Add(wild);   // 공격의 힘 [wild]
                PutMinionForTest(g, "02047");
                Card tomb = g.Minions.Last(); tomb.EngagedWith = g.Active;
                ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("none") : 0;
                g.MinionAttack(tomb, false, false);
                Check(!g.Hand.Contains(wild) && g.Discard.Contains(wild),
                    "툼스톤: 만능 자원 카드를 버림");
            }

            // 11. 플레이어 순서 — 선 플레이어부터
            {
                Game g = NewDuo(ui);
                g.FirstPlayerIndex = 1;
                var order = new List<int>();
                g.ForEachPlayer(p => order.Add(p.Index));
                Check(order.Count == 2 && order[0] == 1 && order[1] == 0,
                    "플레이어 순서: 선 플레이어(2P)부터 처리", string.Join(",", order));
            }

            // 12. 로그·데이터 — 협박 명칭, 스콜피온 신속 필드
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "running_interference", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                ui.Chooser = p => 0;
                ui.PayOverride = r => new PaymentResult { Cancelled = true };
                g.ResolveEncounter(g.NewCard("02035"));
                ui.PayOverride = null;
                Check(g.Log.Any(l => l.Contains("협박:")), "협박: 로그 명칭 협박");
                Check(CardDatabase.Get("02038").Quickstrike, "데이터: 02038 quickstrike 필드");
            }
        }
    }
}
