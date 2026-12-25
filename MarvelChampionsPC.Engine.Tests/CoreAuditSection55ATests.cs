using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간55 묶음1 — 확정 E1~E4 (2026-12-25).
    /// 56001a 티그라 경호 상실은 히어로 형태만 · 56011 스파이더걸/56030 위칸은
    /// 손에서 플레이한 경우만 · 56016 일격 필살은 하수인 본인의 격파될 때 능력 무시.
    /// </summary>
    public static partial class Program
    {
        private static Card S55APlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static Card S55AMinion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card S55AAttach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Owner = g.Active;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static void CoreAuditSection55A20261225(StubUi ui)
        {
            Section("전수조사 구간55 묶음1 E1~E4 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => 0;

            // ── E1 — 56001a 경호 상실은 히어로 면 정적 능력: 일상 형태·본문 무효면 꺼진다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra", 55);
                g.Form = Form.Hero;
                Card minion = S55AMinion(g, "01182");   // 인쇄 경호 하수인
                Card hunted = S55AAttach(g, minion, "56007");
                Check(g.W101LosesGuard(minion) && !g.MinionHasGuard(minion),
                    "E1 히어로 형태에서는 사냥당함 장착 하수인이 경호 상실");

                g.Form = Form.AlterEgo;
                Check(!g.W101LosesGuard(minion) && g.MinionHasGuard(minion),
                    "E1 일상 형태(그리어 넬슨)에서는 경호 상실이 꺼져 경호 유지");

                g.Form = Form.Hero;
                g.VivianBlankedCards.Add(g.Identity);
                Check(!g.W101LosesGuard(minion) && g.MinionHasGuard(minion),
                    "E1 티그라 본문이 무효면 경호 상실 없음");
                g.VivianBlankedCards.Remove(g.Identity);

                g.VivianBlankedCards.Add(hunted);
                Check(!g.W101LosesGuard(minion) && g.MinionHasGuard(minion),
                    "E1 사냥당함 본문이 무효면 경호 상실 없음");
            }

            // ── E2 — 56011 스파이더걸: 손에서 플레이한 뒤만 기절·혼란 반응.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra", 55);
                g.Form = Form.Hero;
                Card minion = S55AMinion(g, "56028");
                Card ally = S55APlay(g, "56011");
                int promptsBefore = ui.Prompts.Count(p => p.Title == "스파이더걸");

                g.AllyEnteringFromHand = false;
                g.W101AllyEnter(ally);
                Check(!minion.Stunned && !minion.Confused &&
                      ui.Prompts.Count(p => p.Title == "스파이더걸") == promptsBefore,
                    "E2 손에서 플레이하지 않은 스파이더걸은 반응 없음");

                g.AllyEnteringFromHand = true;
                g.W101AllyEnter(ally);
                Check(minion.Stunned && minion.Confused,
                    "E2 손에서 플레이한 스파이더걸은 하수인 기절·혼란");

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra", 55);
                g2.Form = Form.Hero;
                Card minion2 = S55AMinion(g2, "56028");
                Card ally2 = S55APlay(g2, "56011");
                g2.VivianBlankedCards.Add(ally2);
                g2.AllyEnteringFromHand = true;
                g2.W101AllyEnter(ally2);
                Check(!minion2.Stunned && !minion2.Confused,
                    "E2 본문이 무효인 스파이더걸은 손에서 플레이해도 반응 없음");
            }

            // ── E3 — 56030 위칸: 손에서 플레이한 뒤만 아이덴티티 전용 이벤트 탐색.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.Hero;
                Card ally = S55APlay(g, "56030");
                int handBefore = g.Hand.Count;
                int promptsBefore = ui.Prompts.Count(p => p.Title == "위칸");

                g.AllyEnteringFromHand = false;
                g.W101AllyEnter(ally);
                Check(g.Hand.Count == handBefore &&
                      ui.Prompts.Count(p => p.Title == "위칸") == promptsBefore,
                    "E3 손에서 플레이하지 않은 위칸은 탐색 반응 없음");

                g.AllyEnteringFromHand = true;
                g.W101AllyEnter(ally);
                Check(g.Hand.Count == handBefore + 1,
                    "E3 손에서 플레이한 위칸은 아이덴티티 전용 이벤트 1장 탐색",
                    "손패 " + handBefore + "→" + g.Hand.Count);

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g2.Form = Form.Hero;
                Card ally2 = S55APlay(g2, "56030");
                g2.VivianBlankedCards.Add(ally2);
                int hand2 = g2.Hand.Count;
                g2.AllyEnteringFromHand = true;
                g2.W101AllyEnter(ally2);
                Check(g2.Hand.Count == hand2,
                    "E3 본문이 무효인 위칸은 손에서 플레이해도 탐색 없음");
            }

            // ── E4 — 56016 일격 필살: 하수인 본인의 격파될 때 능력만 무시한다.
            //    하드코드 경로(01182): 뒷면 조우 카드를 받지 않는다.
            //    장착물인 사냥당함(56007)의 준비 난입은 다른 카드 능력이라 그대로 발동한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra", 55);
                g.Form = Form.Hero;
                g.Active.FacedownEncounters.Clear();
                Card minion = S55AMinion(g, "01182");
                S55AAttach(g, minion, "56007");
                g.Identity.Exhausted = true;
                g.W101ResolveEvent(g.NewCard("56016"), null);
                Check(!g.Minions.Contains(minion), "E4 일격 필살로 하수인 격파");
                Check(g.Active.FacedownEncounters.Count == 0,
                    "E4 하이드라 병사(01182) 격파될 때 능력 무시 — 뒷면 조우 카드 없음",
                    "뒷면 " + g.Active.FacedownEncounters.Count);
                Check(!g.Identity.Exhausted,
                    "E4 사냥당함(장착물)의 준비 난입은 무시 대상이 아니라 그대로 발동");
            }

            // ── E4 — 등록 핸들러 디스패치 경로(03029)도 무시된다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra", 55);
                g.Form = Form.Hero;
                g.Active.FacedownEncounters.Clear();
                Card minion = S55AMinion(g, "03029");
                S55AAttach(g, minion, "56014");
                g.W101ResolveEvent(g.NewCard("56016"), null);
                Check(!g.Minions.Contains(minion) && g.Active.FacedownEncounters.Count == 0,
                    "E4 등록 핸들러 격파될 때(03029)도 무시 — 뒷면 조우 카드 없음",
                    "뒷면 " + g.Active.FacedownEncounters.Count);
            }

            // ── E4 대조 — 일반 격파에서는 격파될 때 능력이 정상 발동한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "tigra", 55);
                g.Form = Form.Hero;
                g.Active.FacedownEncounters.Clear();
                Card minion = S55AMinion(g, "01182");
                g.DefeatMinion(minion);
                Check(g.Active.FacedownEncounters.Count == 1,
                    "E4 대조: 일반 격파에서는 하이드라 병사 격파될 때로 뒷면 조우 카드 1장",
                    "뒷면 " + g.Active.FacedownEncounters.Count);
            }
        }
    }
}
