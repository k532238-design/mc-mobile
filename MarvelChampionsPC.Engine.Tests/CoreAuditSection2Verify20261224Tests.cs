using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>2026-12-24 구간 2 재검수에서 찾은 구멍 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection2Verify20261224(StubUi ui)
        {
            Section("구간2 재검수 (2026-12-24)");

            // 1. 티그라 본문 무효 — 하수인 격파해도 치료 반응 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Card tigra = g.NewCard("01051"); tigra.Zone = Zone.Play; tigra.MaxHp = tigra.Def.Hp; tigra.Damage = 1; g.Play.Add(tigra);
                g.VivianBlankedCards.Add(tigra);
                Card weak = g.NewCard("01101"); weak.Zone = Zone.Play; weak.MaxHp = 2; g.Minions.Add(weak);
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.AllyAttack(tigra, weak);
                Check(!ui.Prompts.Any(p => p.Title == "티그라"),
                    "티그라 본문 무효: 치료 반응 제시 없음");
            }

            // 2. 헬리캐리어 본문 무효 — 행동 발동 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                PutPlay(g, "01092");
                Card heli = g.Play.First(c => c.Def.Code == "01092");
                g.VivianBlankedCards.Add(heli);
                ui.Chooser = p => 0;
                g.ActivateCard(heli);
                Check(!heli.Exhausted && g.HelicarrierBonus == 0,
                    "헬리캐리어 본문 무효: 소진·할인 없음");
            }

            // 3. 선두 지휘 재판 45018 — 대상 선택 취소 불가(취소 시도해도 효과 적용)
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card lead = g.NewCard("45018"); lead.Zone = Zone.Hand; g.Players[0].Hand.Add(lead);
                ChoicePrompt pick = null;
                ui.Chooser = p => { if (p.Title == "선두 지휘") pick = p; return -1; };
                using (g.As(g.Players[0])) g.PlayCardFree(lead);
                Check(pick != null && !pick.Cancelable,
                    "선두 지휘 45018: 대상 선택 창 취소 불가");
                Check(g.Players[0].LeadFromTheFront == 1,
                    "선두 지휘 45018: 취소 시도에도 효과 적용(활성 플레이어)",
                    g.Players[0].LeadFromTheFront.ToString());
            }

            // 4. 큰 힘 — 일상 형태 소유자에게는 제시 없음(히어로 난입)
            {
                Game g = NewDuo(ui);
                g.Players[0].Form = Form.Hero; g.Players[1].Form = Form.AlterEgo;
                g.Players[0].Hand.Clear(); g.Players[1].Hand.Clear();
                Card big = g.NewCard("01061"); big.Zone = Zone.Hand; g.Players[1].Hand.Add(big);
                g.Threat = 1;
                ui.Chooser = p => 0;
                using (g.As(g.Players[0])) g.PlaceThreat(g.MainScheme, 2, "테스트");
                Check(g.Threat == 3 && g.Players[1].Hand.Contains(big),
                    "큰 힘: 일상 형태 소유자는 사용 불가", g.Threat.ToString());
            }

            // 5. 응급처치 — 다른 플레이어 피해 0 동료도 후보
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                Card ally2 = PutPlayFor(g, g.Players[1], "01050");
                ally2.Damage = 0;
                Card aid = g.NewCard("01086"); aid.Zone = Zone.Hand; g.Players[0].Hand.Add(aid);
                ChoicePrompt pick = null;
                ui.Chooser = p =>
                {
                    if (p.Options.Any(o => ReferenceEquals(o.Tag, ally2))) pick = p;
                    return 0;
                };
                using (g.As(g.Players[0])) g.PlayCardFree(aid);
                Check(pick != null && pick.Options.Any(o => ReferenceEquals(o.Tag, ally2)),
                    "응급처치: 다른 플레이어 피해 0 동료 후보 포함");
            }
        }
    }
}
