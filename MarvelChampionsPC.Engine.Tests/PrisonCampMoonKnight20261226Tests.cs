using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-26 보고 — 포로 수용소(04141) 격파 효과로 문 나이트(56002)가
    /// 나왔는데 개량 저지 업그레이드(04159b) 반응이 끼어들어 문 나이트의
    /// 강제 반응(들어온 뒤 하수인 탐색·기절·혼란)이 발동되지 않았다.
    /// 원문: 04141 When Defeated → 동료를 플레이에 놓음 /
    /// 56002 Forced Response: After Moon Knight enters play … /
    /// 04159b Response: After you defeat a side scheme, exhaust → draw 1.
    /// 강제 반응은 취소 불가이며, 선택 반응이 끼어들어도 사라지면 안 된다.
    /// </summary>
    public static partial class Program
    {
        private static Game PrisonCampSetup(StubUi ui, List<string> promptTitles,
            out Card prison, out Card improved, out Card moon)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", 61229);
            g.Form = Form.Hero; g.RecalcIdentity();
            g.Minions.Clear();
            g.SideSchemes.Clear();
            // 덱·버린 더미의 동료 후보는 문 나이트 하나만(탐색 선택 고정).
            // 덱에는 개량 저지 드로우용 비동료 카드만 남긴다.
            g.Deck.Clear(); g.Discard.Clear();
            for (int i = 0; i < 5; i++)
            {
                Card res = g.NewCard("01088");
                res.Zone = Zone.Deck;
                g.Deck.Add(res);
            }
            moon = g.NewCard("56002");
            moon.Zone = Zone.Discard;
            g.Discard.Add(moon);
            improved = g.NewCard("04159b");
            improved.Zone = Zone.Play;
            g.Play.Add(improved);
            prison = g.NewCard("04141");
            prison.Zone = Zone.Play;
            prison.Threat = 1;
            g.SideSchemes.Add(prison);
            ui.Prompts.Clear();
            ui.Chooser = p =>
            {
                promptTitles.Add(p.Title ?? "");
                return 0;   // 개량 저지 사용 · 하수인 첫 후보
            };
            return g;
        }

        private static void PrisonCampMoonKnight20261226(StubUi ui)
        {
            Section("포로 수용소 → 문 나이트 강제 반응 · 개량 저지 (2026-12-26)");

            // ── 1) 일반 격파(공개 밖)
            var titles = new List<string>();
            Card prison, improved, moon;
            Game g = PrisonCampSetup(ui, titles, out prison, out improved, out moon);
            int handBefore = g.Hand.Count;
            g.RemoveThreat(prison, 1, "테스트");
            Check(g.Play.Contains(moon), "포로 수용소 격파 → 문 나이트가 플레이에 들어온다");
            Check(g.Minions.Any(m => m.Stunned && m.Confused),
                "문 나이트 강제 반응 — 하수인을 불러 기절·혼란",
                "하수인 " + g.Minions.Count + "명, 창: " + string.Join(" / ", titles));
            Check(improved.Exhausted && g.Hand.Count == handBefore + 1,
                "개량 저지 반응도 해결된다(소진 → 1장)",
                "손패 " + handBefore + "→" + g.Hand.Count);
            int moonIdx = titles.FindIndex(t => t.Contains("문 나이트"));
            int impIdx = titles.FindIndex(t => t.Contains("개량 저지"));
            Check(moonIdx >= 0 && impIdx > moonIdx,
                "순서 — 문 나이트 강제 반응 창이 개량 저지 선택 창보다 먼저",
                string.Join(" / ", titles));

            // ── 2) 공개 과정 중 격파(조우 공개 도중 위협이 0이 되는 경우)
            // 포로 수용소 When Defeated(강제)·문 나이트 강제 반응은 공개 뒤로
            // 연기되는데, 개량 저지·노련한 수사관 선택 반응이 직접 Choose로
            // 끼어들어 강제 반응보다 먼저 해결되면 안 된다(RRG p.5 4a→4b).
            titles = new List<string>();
            g = PrisonCampSetup(ui, titles, out prison, out improved, out moon);
            g.Form = Form.Hero;
            Card investigator = g.NewCard("04047");
            investigator.Zone = Zone.Play;
            g.Play.Add(investigator);
            handBefore = g.Hand.Count;
            g.BeginRevealScope();
            g.RemoveThreat(prison, 1, "테스트");
            g.EndRevealScope();
            Check(g.Play.Contains(moon), "공개 중 격파 → 문 나이트가 플레이에 들어온다");
            Check(g.Minions.Any(m => m.Stunned && m.Confused),
                "공개 중 격파 — 문 나이트 강제 반응이 사라지지 않는다",
                "하수인 " + g.Minions.Count + "명, 창: " + string.Join(" / ", titles));
            Check(improved.Exhausted && investigator.Exhausted && g.Hand.Count == handBefore + 2,
                "공개 중 격파 — 개량 저지·노련한 수사관 반응도 해결된다",
                "손패 " + handBefore + "→" + g.Hand.Count + ", 창: " + string.Join(" / ", titles));
            moonIdx = titles.FindIndex(t => t.Contains("문 나이트"));
            impIdx = titles.FindIndex(t => t.Contains("개량 저지"));
            int invIdx = titles.FindIndex(t => t.Contains("노련한 수사관"));
            Check(moonIdx >= 0 && impIdx > moonIdx && invIdx > moonIdx,
                "공개 중 격파 순서 — 강제 반응(문 나이트)이 선택 반응보다 먼저",
                string.Join(" / ", titles));

            // ── 3) 강제 탐색 창에 취소(-1)가 새어 들어와도 강제 반응은 사라지지 않는다
            // (닉 퓨리 01084의 2026-12-24 취소 누수 가드와 같은 부류)
            titles = new List<string>();
            g = PrisonCampSetup(ui, titles, out prison, out improved, out moon);
            ui.Chooser = p =>
            {
                titles.Add(p.Title ?? "");
                return (p.Title ?? "").Contains("문 나이트") ? -1 : 0;
            };
            g.RemoveThreat(prison, 1, "테스트");
            Check(g.Minions.Any(m => m.Stunned && m.Confused),
                "문 나이트 강제 탐색 — 취소 누수에도 하수인을 불러 기절·혼란",
                "하수인 " + g.Minions.Count + "명, 창: " + string.Join(" / ", titles));

            // ── 4) 같은 패턴 — 안젤라(18011) 강제 반응 탐색 취소 누수
            titles = new List<string>();
            g = PrisonCampSetup(ui, titles, out prison, out improved, out moon);
            Card angela = g.NewCard("18011");
            angela.Zone = Zone.Play;
            angela.MaxHp = angela.Def.Hp;
            g.Play.Add(angela);
            ui.Chooser = p => { titles.Add(p.Title ?? ""); return -1; };
            g.OnAllyEnter(angela);
            Check(g.Minions.Count > 0 && g.Play.Contains(angela),
                "안젤라 강제 탐색 — 취소 누수에도 하수인을 놓고 안젤라가 남는다",
                "하수인 " + g.Minions.Count + "명, 창: " + string.Join(" / ", titles));

            // ── 5) 같은 패턴 — 프로페서 X(32019·37017)·닉 퓨리 시니어(50054)
            foreach (string code in new[] { "32019", "37017" })
            {
                titles = new List<string>();
                g = PrisonCampSetup(ui, titles, out prison, out improved, out moon);
                Card prof = g.NewCard(code);
                prof.Zone = Zone.Play;
                prof.MaxHp = prof.Def.Hp;
                g.Play.Add(prof);
                ui.Chooser = p => { titles.Add(p.Title ?? ""); return -1; };
                g.OnAllyEnter(prof);
                Check(g.Villain.Confused,
                    "프로페서 X(" + code + ") 강제 반응 — 취소 누수에도 빌런 혼란",
                    "창: " + string.Join(" / ", titles));
            }
            titles = new List<string>();
            g = PrisonCampSetup(ui, titles, out prison, out improved, out moon);
            Card nickSr = g.NewCard("50054");
            nickSr.Zone = Zone.Play;
            nickSr.MaxHp = nickSr.Def.Hp;
            g.Play.Add(nickSr);
            handBefore = g.Hand.Count;
            int nickAsks = 0;
            ui.Chooser = p =>
            {
                titles.Add(p.Title ?? "");
                if (nickAsks++ == 0) return -1;
                int draw = p.Options.FindIndex(o => o.Label.Contains("뽑기"));
                return draw >= 0 ? draw : 0;
            };
            g.OnAllyEnter(nickSr);
            Check(g.Hand.Count == handBefore + 2,
                "닉 퓨리 시니어 강제 반응 — 취소 누수면 다시 물어 카드 2장",
                "손패 " + handBefore + "→" + g.Hand.Count + ", 창: " + string.Join(" / ", titles));
        }
    }
}
