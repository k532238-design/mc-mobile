using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>2026-12-24 구간 6 재검수에서 찾은 구멍 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection6Verify20261224(StubUi ui)
        {
            Section("구간6 재검수 (2026-12-24)");

            // 1. 몰린 직원들(04071) — 조우 덱이 비면 멈추고 재섞은 덱에서 이어 버리지 않는다
            {
                Game g = NewDuo(ui);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card top = g.NewCard("01189"); top.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(top);
                for (int i = 0; i < 3; i++)
                {
                    Card d = g.NewCard("01189"); d.Zone = Zone.EncounterDiscard;
                    g.EncounterDiscard.Add(d);
                }
                Card s = g.NewCard("04071"); s.Zone = Zone.EncounterDeck;
                g.PutSideScheme(s, "테스트");
                Check(s.Threat == s.Def.BaseThreat + top.Def.Boost && g.EncounterDeck.Count == 4,
                    "04071 재검수: 덱 1장만 버리고 재섞은 뒤 이어 버리지 않음",
                    "threat=" + s.Threat + " deck=" + g.EncounterDeck.Count);
            }

            // 2. 제시카 드류(04031b)·스파이더우먼(04031a) — 아이덴티티 본문 무효면 능력 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-woman");
                g.Form = Form.AlterEgo;
                g.VivianBlankedCards.Add(g.Identity);
                int promptsBefore = ui.Prompts.Count;
                g.Wave2AlterEgoSpecial();
                Check(ui.Prompts.Count == promptsBefore && g.Log.Any(l => l.Contains("이중 요원: 본문이 무효")),
                    "04031b 재검수: 본문 무효면 이중 요원 발동 없음");
                g.Form = Form.Hero;
                int atkBefore = g.Identity.TempAtk;
                g.Wave2OnAspectCardPlayed(g.NewCard("04049"));
                Check(g.Identity.TempAtk == atkBefore,
                    "04031a 재검수: 본문 무효면 초인적 민첩 없음");
            }

            // 3. 환경 카드(04080) 본문 무효 — 방어되지 않은 공격 뒤 강제 반응 없음
            {
                Game g = NewSetup(ui, "absorbing_man", Difficulty.Normal, "hydra_patrol", "hawkeye");
                foreach (Card e in g.AllPlay.Where(c => c.Def.Kind == CardType.Environment).ToList())
                    foreach (PlayerState p in g.Players) p.Play.Remove(e);
                Card env = g.NewCard("04080"); env.Zone = Zone.Play; g.Play.Add(env);
                g.VivianBlankedCards.Add(env);
                int promptsBefore = ui.Prompts.Count;
                ui.Chooser = p => 0;
                g.Wave2AfterUndefendedAttack();
                Check(ui.Prompts.Count == promptsBefore && g.Identity.Damage == 0,
                    "04080 재검수: 환경 본문 무효면 강제 반응 없음");
            }

            // 4. 업소빙 맨 본문 무효면 환경 특성 없음 · 초흡수 능력(04092) 본문 무효면 4특성 없음
            {
                Game g = NewSetup(ui, "absorbing_man", Difficulty.Normal, "hydra_patrol", "hawkeye");
                g.VivianBlankedCards.Add(g.Villain);
                g.RefreshEnvironmentTraits();
                Check(!g.Villain.GrantedTraits.Any(t => t == "Ice" || t == "Metal" || t == "Stone" || t == "Wood"),
                    "04076 재검수: 빌런 본문 무효면 환경 특성 획득 없음",
                    string.Join(",", g.Villain.GrantedTraits));
                g.VivianBlankedCards.Remove(g.Villain);
                foreach (Card e in g.AllPlay.Where(c => c.Def.Kind == CardType.Environment).ToList())
                    foreach (PlayerState p in g.Players) p.Play.Remove(e);
                Card ss = g.NewCard("04092"); ss.Zone = Zone.Play; ss.Threat = 3;
                g.SideSchemes.Add(ss);
                g.VivianBlankedCards.Add(ss);
                g.RefreshEnvironmentTraits();
                Check(!g.Villain.GrantedTraits.Any(t => t == "Ice" || t == "Metal" || t == "Stone" || t == "Wood"),
                    "04092 재검수: 본문 무효면 4특성 부여 없음",
                    string.Join(",", g.Villain.GrantedTraits));
            }

            // 5. 아무도 지나갈 수 없다(04079) 본문 무효 — 새 환경이 옛 환경을 버리지 않음
            {
                Game g = NewSetup(ui, "absorbing_man", Difficulty.Normal, "hydra_patrol", "hawkeye");
                Card old = g.AllPlay.FirstOrDefault(c => c.Def.Kind == CardType.Environment);
                Check(old != null && g.MainScheme != null && g.MainScheme.Def.Code == "04079",
                    "04079 재검수: 셋업 환경·메인 음모 확인");
                if (old != null)
                {
                    g.VivianBlankedCards.Add(g.MainScheme);
                    Card env2 = g.NewCard(old.Def.Code == "04080" ? "04081" : "04080");
                    g.PutEnvironment(env2);
                    Check(g.AllPlay.Count(c => c.Def.Kind == CardType.Environment) == 2
                          && g.AllPlay.Contains(old),
                        "04079 재검수: 본문 무효면 다른 환경 버리기 없음");
                }
            }
        }
    }
}
