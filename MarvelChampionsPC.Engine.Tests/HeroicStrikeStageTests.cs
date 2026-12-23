using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 피해로 빌런 단계가 넘어간 뒤 이어지는 상태 부여(영웅적 일격 03004 기절 등)는
        // RRG v1.8 Villain Defeat p.47 — 새 단계와 제목이 같으면 같은 캐릭터라
        // 새 단계에 걸려야 한다(2026-12-23 보고). 하수인이 격파된 경우엔 걸리지 않는다.
        private static void HeroicStrikeStage(StubUi ui)
        {
            Section("피해 뒤 상태 부여 — 빌런 단계 전환 시 새 단계에 적용 (03004)");

            Card GivePhysicalEvent(Game g, string code)
            {
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card card = g.NewCard(code);
                card.Zone = Zone.Hand;
                g.Hand.Add(card);
                for (int i = 0; i < 3; i++)
                {
                    Card res = g.NewCard("01090");   // 힘 — [physical][physical]
                    res.Zone = Zone.Hand;
                    g.Hand.Add(res);
                }
                return card;
            }

            // 1) 영웅적 일격 피해 6으로 라이노 I → II 전환, 육체 지불 기절이 II에 걸린다.
            {
                ui.Chooser = p => 0;
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, null, "captain-america", 43004);
                g.Form = Form.Hero;
                g.Villain.Status = Status.None;
                g.Villain.Damage = g.Villain.MaxHp - 3;
                Card strike = GivePhysicalEvent(g, "03004");
                g.PlayCard(strike);
                Check(g.VillainStage == 1, "영웅적 일격: 피해로 빌런 단계 전환",
                    "stage " + g.VillainStage + " " + g.Villain.Def.Code);
                Check(g.Villain.Stunned, "영웅적 일격: 기절이 새 단계 빌런에게 걸린다",
                    g.Villain.Name + " status " + g.Villain.Status);
            }

            // 2) 하수인을 격파하면 기절은 어디에도 걸리지 않는다(빌런 무사).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, null, "captain-america", 43005);
                g.Form = Form.Hero;
                g.Villain.Status = Status.None;
                Card minion = g.NewCard("01101");   // 하이드라 용병 HP3
                minion.Zone = Zone.Play;
                g.PutMinion(minion);
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label != null && p.Options[i].Label.Contains(minion.Name)) return i;
                    return 0;
                };
                Card strike = GivePhysicalEvent(g, "03004");
                g.PlayCard(strike);
                Check(!g.Minions.Contains(minion), "영웅적 일격: 하수인 격파됨");
                Check(!g.Villain.Stunned, "영웅적 일격: 하수인 격파 시 빌런에게 기절이 새지 않는다");
            }

            // 3) 같은 패턴 핸들러 — 드롭 킥(10014) 전부 육체 지불 기절도 새 단계에 걸린다.
            {
                ui.Chooser = p => 0;
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, null, "captain-america", 43006);
                g.Form = Form.Hero;
                g.Villain.Status = Status.None;
                g.Villain.Damage = g.Villain.MaxHp - 2;
                Card kick = GivePhysicalEvent(g, "10014");
                g.PlayCard(kick);
                Check(g.VillainStage == 1 && g.Villain.Stunned,
                    "드롭 킥: 단계 전환 후 기절이 새 단계 빌런에게 걸린다",
                    "stage " + g.VillainStage + " status " + g.Villain.Status);
            }
        }
    }
}
