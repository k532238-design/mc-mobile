using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간58 — 신서조이드 스맥다운 쉬헐크·비전 리더 (2026-12-25).
    /// E1 모방 ★부스트 이번 활성화, E2 전략적 엄호 ★부스트 대상,
    /// E3 질서를 어겼어! 비용 1 종류 무관·자기 자신 결제 제외,
    /// E4 번개 같은 정의 악당 하수인 부스트 없음, A8 ★부스트 피해 전 해결.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection58_20261225(StubUi ui)
        {
            Section("전수조사 구간58 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p =>
            {
                int i = p.Options.FindIndex(o => (o.Label ?? "").Contains("그냥 맞는다"));
                return i >= 0 ? i : 0;
            };

            // E1 — 모방 ★부스트는 이번 활성화에 부스트 카드를 1장 더한다.
            {
                Game g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal,
                    "shield_ops", "spider-man", 58);
                g.Form = Form.Hero;
                g.Hand.Clear();
                g.Identity.Status = Status.None;
                g.Minions.Clear();
                g.Villain.Attachments.Clear();
                g.EncounterDeck.Insert(0, g.NewCard("57013"));   // 부스트 2 (추가분)
                g.EncounterDeck.Insert(0, g.NewCard("57025"));   // 부스트 1 + ★추가
                int damageBefore = g.Identity.Damage;
                g.VillainAttacks("구간58 테스트");
                Check(g.Identity.Damage == damageBefore + g.Villain.Def.Atk + 1 + 2,
                    "E1 이번 활성화에 부스트 2장(1+2)이 모두 반영",
                    $"damage {damageBefore}->{g.Identity.Damage}");
                Check(g.VillainExtraBoostCards == 0,
                    "E1 추가 부스트가 다음 활성화로 이월되지 않음");
            }

            // E2 — 전략적 엄호 ★부스트는 활성화 중인 적(악당 하수인)에게 강인함을 준다.
            {
                Game g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal,
                    "taskmaster_modular", "spider-man", 58);
                g.Form = Form.Hero;
                g.Hand.Clear();
                g.Identity.Status = Status.None;
                g.Minions.Clear();
                g.Villain.Status = Status.None;
                Card taskmaster = g.NewCard("57022");
                taskmaster.Zone = Zone.Play;
                taskmaster.EngagedWith = g.Active;
                taskmaster.Status = Status.None;
                g.Minions.Add(taskmaster);
                g.EncounterDeck.Insert(0, g.NewCard("57014"));   // ★ 활성화 중인 적 강인함
                g.MinionActivation(taskmaster);
                Check(taskmaster.Tough,
                    "E2 악당 하수인이 활성화하면 그 하수인이 강인함");
                Check(!g.Villain.Tough,
                    "E2 적 리더에게는 강인함이 가지 않음");
            }

            // E3 — 질서를 어겼어! 비용 1은 일반 자원으로도 지불되고, 자기 자신은 결제 후보가 아니다.
            {
                Game g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal,
                    "shield_ops", "spider-man", 58);
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card objection = g.NewCard("57032");
                g.Hand.Add(objection);
                g.Hand.Add(g.NewCard("56020"));   // [energy] 자원 카드
                bool selfInOptions = false;
                ui.PayOverride = r =>
                {
                    selfInOptions = r.Options.Any(o => o.Card == objection);
                    var res = new PaymentResult();
                    var energy = r.Options.FirstOrDefault(o => o.Type == "energy");
                    if (energy != null) res.Used.Add(energy);
                    return res;
                };
                int prevented = g.W104OfferThreatPrevention(g.MainScheme, 5);
                ui.PayOverride = null;
                Check(prevented == 3,
                    "E3 에너지 자원 1개로 비용을 내고 위협 3 방지",
                    $"prevented={prevented}");
                Check(!selfInOptions,
                    "E3 질서를 어겼어! 자신이 결제 후보에 없음");
                Check(!g.Hand.Contains(objection),
                    "E3 사용한 카드는 손에서 버려짐");
            }

            // E4 — 번개 같은 정의: 악당 하수인 활성화에도 부스트 카드가 없다.
            {
                Game g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal,
                    "taskmaster_modular", "spider-man", 58);
                g.Form = Form.Hero;
                g.Hand.Clear();
                g.Identity.Status = Status.None;
                g.Minions.Clear();
                Card taskmaster = g.NewCard("57022");   // 악당(Villainous)
                taskmaster.Zone = Zone.Play;
                taskmaster.EngagedWith = g.Active;
                taskmaster.Status = Status.None;
                g.Minions.Add(taskmaster);
                g.EncounterDeck.Insert(0, g.NewCard("57013"));   // 부스트 2
                int deckBefore = g.EncounterDeck.Count;
                int damageBefore = g.Identity.Damage;
                MarvelChampionsPC.Engine.Cards.CardSystem.TryTreachery(g, g.NewCard("57020"));
                Check(g.EncounterDeck.Count == deckBefore,
                    "E4 악당 하수인 활성화에 부스트 카드 미소비");
                Check(g.Identity.Damage == damageBefore + taskmaster.Def.Atk,
                    "E4 악당 하수인 공격 피해는 인쇄 공격력만",
                    $"damage {damageBefore}->{g.Identity.Damage}");
                Check(g.W84SkipMinionBoost == null,
                    "E4 부스트 금지 플래그가 다음 활성화로 새지 않음");
            }

            // A8 — 초인적 힘 ★부스트는 피해 전에 공개·장착돼 그 공격에 압살이 붙고 공격 뒤 버려진다.
            {
                Game g = NewSetup(ui, "she_hulk_leader", Difficulty.Normal,
                    "shield_ops", "spider-man", 58);
                g.Form = Form.Hero;
                g.Hand.Clear();
                g.Identity.Status = Status.None;
                g.Minions.Clear();
                g.Villain.Attachments.Clear();
                g.EncounterDeck.Insert(0, g.NewCard("57007"));   // ★ 이 카드를 공개
                int damageBefore = g.Identity.Damage;
                g.VillainAttacks("구간58 테스트");
                Check(g.Identity.Damage == damageBefore + g.Villain.Def.Atk + 2,
                    "A8 부스트로 장착된 초인적 힘의 공격 +2가 그 공격에 반영",
                    $"damage {damageBefore}->{g.Identity.Damage}");
                Check(!g.Villain.Attachments.Any(c => c.Def.Code == "57007"),
                    "A8 그 공격 뒤 초인적 힘이 버려짐");
            }

            // P2 — 쉬헐크·비전 리더 사전 구성 고정 모듈 4개씩.
            {
                var she = CardDatabase.Scenarios.First(s => s.Key == "she_hulk_leader");
                var vis = CardDatabase.Scenarios.First(s => s.Key == "vision_leader");
                Check(she.FixedModules.Count == 4 && she.FixedModules.Contains("shield_ops")
                      && she.FixedModules.Contains("deadly_duo"),
                    "P2 쉬헐크 리더 고정 모듈 4개");
                Check(vis.FixedModules.Count == 4 && vis.FixedModules.Contains("young_avengers")
                      && vis.FixedModules.Contains("royal_guard"),
                    "P2 비전 리더 고정 모듈 4개");
            }

            ui.Chooser = p => 0;
        }
    }
}
