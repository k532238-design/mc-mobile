using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-17 — 비상사태(01085) 안 써진다는 보고 확인.
    /// 난입(저지): 빌런이 암약할 때 그 음모에 놓이는 위협 1 감소.
    /// 정규 암약(라이노)뿐 아니라 카드 효과 암약·렉킹 크루 암약 경로에서도
    /// 제안되고, 모바일 즉시 실행(단일 답, MultiPicked 없음)으로도 써지는지 고정한다.
    /// </summary>
    public static partial class Program
    {
        private static Card EmergencyGive(Game g)
        {
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card em = g.NewCard("01085");
            em.Zone = Zone.Hand;
            g.Hand.Add(em);
            return em;
        }

        private static void EmergencyInterrupt(StubUi ui)
        {
            Section("비상사태 난입 — 암약 경로별 제안·즉시 실행 (2026-12-17)");
            // 모바일 새 창은 [사용한다]를 누르면 토글/확인 없이 단일 답(0)으로 온다.
            ui.MultiChooser = null;
            ui.Chooser = p => p.PreviewCode == "01085" ? 0 : -1;

            // ① 라이노 정규 암약(일상 형태) — 창이 뜨고 위협이 1 줄어든다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.AlterEgo;
                Card em = EmergencyGive(g);
                Card boost = g.NewCard("01104");   // 부스트 0
                boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                int before = g.Threat;
                int sch = g.VillainScheme;
                ui.Prompts.Clear();
                g.VillainActivation();
                Check(ui.Prompts.Any(p => p.PreviewCode == "01085" && p.Mode == ChoiceMode.Interrupt),
                    "라이노 암약 시 비상사태 난입 창이 뜬다");
                Check(!g.Hand.Contains(em), "비상사태 단일 답(즉시 실행)으로 손을 떠난다");
                Check(g.Threat == before + sch + g.BoostIcons - 1,
                    "비상사태로 놓이는 위협 1 감소", g.Threat + " vs " + (before + sch + g.BoostIcons - 1));
            }

            // ② 카드 효과 암약(W6 경로 — 세이버투스·마스터 몰드 등)도 제안한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.AlterEgo;
                Card em = EmergencyGive(g);
                Card boost = g.NewCard("01104");
                boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                int before = g.Threat;
                int sch = g.VillainScheme;
                ui.Prompts.Clear();
                g.W6VillainSchemesByEffect("테스트 효과", 0);
                Check(ui.Prompts.Any(p => p.PreviewCode == "01085"),
                    "카드 효과 암약에서도 비상사태 창이 뜬다");
                Check(!g.Hand.Contains(em) && g.Threat == before + sch + g.BoostIcons - 1,
                    "카드 효과 암약 위협도 1 감소", g.Threat.ToString());
            }

            // ③ 렉킹 크루 빌런 암약(자신의 부가 음모)도 제안한다.
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "spider-man");
                g.Form = Form.AlterEgo;
                Card em = EmergencyGive(g);
                ui.Prompts.Clear();
                g.CrewVillainActivation(g.ActiveCrewIndex);
                Check(ui.Prompts.Any(p => p.PreviewCode == "01085"),
                    "렉킹 크루 암약에서도 비상사태 창이 뜬다");
                Check(!g.Hand.Contains(em), "렉킹 크루 암약에서 비상사태를 쓴다");
                Check(g.Log.Any(l => l.Contains("비상사태! 위협 1 감소")),
                    "렉킹 크루 암약 위협 1 감소 로그");
            }

            // ④ 넘어간다(-1)면 쓰지 않고 위협이 그대로 놓인다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.AlterEgo;
                Card em = EmergencyGive(g);
                Card boost = g.NewCard("01104");
                boost.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, boost);
                int before = g.Threat;
                int sch = g.VillainScheme;
                ui.Chooser = p => -1;
                g.VillainActivation();
                Check(g.Hand.Contains(em), "넘어간다를 고르면 비상사태는 손에 남는다");
                Check(g.Threat == before + sch + g.BoostIcons,
                    "넘어간다를 고르면 위협이 그대로 놓인다", g.Threat.ToString());
            }
        }
    }
}
