using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-16 제보 — 기습(44051) 작동 안 함 · 제한 카드 세 번째 선택 버리기 확인.
    /// 기습은 장착 대상 표에는 있었지만 needsHost 목록에 빠져 호스트 없이 놓였다.
    /// </summary>
    public static partial class Program
    {
        private static void AmbushRestricted(StubUi ui)
        {
            Section("기습(44051) 장착·난입 · 제한 카드 세 번째 선택 버리기");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.SideSchemes.Clear();
            g.Minions.Clear();
            Card scheme = g.NewCard("01180");   // 하이드라 군단
            scheme.Zone = Zone.Play;
            scheme.Threat = 1;
            g.SideSchemes.Add(scheme);
            Card minion = g.NewCard("01101");   // 하이드라 용병 (정예 아님)
            minion.Zone = Zone.Play;
            minion.EngagedWith = g.Active;
            minion.MaxHp = minion.Def.Hp;
            g.Minions.Add(minion);

            Card ambush = GiveCard(g, "44051");
            ui.Chooser = p => 0;
            g.PlayCard(ambush);
            Check(scheme.Attachments.Contains(ambush) && ambush.Host == scheme,
                "기습: 부가 음모에 장착된다", "host=" + (ambush.Host == null ? "null" : ambush.Host.Name));
            Check(!g.Play.Contains(ambush), "기습: 호스트 없이 플레이 영역에 놓이지 않는다");

            ui.Prompts.Clear();
            g.RemoveThreat(scheme, 1, "테스트");
            Check(ui.Prompts.Any(p => p.Title == "기습"),
                "기습: 장착된 음모가 격파될 때 난입 창이 뜬다");
            Check(!g.Minions.Contains(minion) && g.EncounterDiscard.Contains(minion),
                "기습: 정예가 아닌 하수인을 버린다(격파 아님)");

            // 같은 방식(장착 대상 표에만 있고 needsHost에 없던 카드)도 장착되는지 대표 확인.
            Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g2.Form = Form.Hero;
            g2.SideSchemes.Clear();
            g2.Minions.Clear();
            Card scheme2 = g2.NewCard("01180");
            scheme2.Zone = Zone.Play;
            scheme2.Threat = 3;
            g2.SideSchemes.Add(scheme2);
            Card blockade = GiveCard(g2, "42019");   // 봉쇄 전략
            ui.Chooser = p => 0;
            g2.PlayCard(blockade);
            Check(scheme2.Attachments.Contains(blockade),
                "봉쇄 전략(42019)도 부가 음모에 장착된다");

            // 제한 카드 — 세 번째를 내면 버릴 카드를 골라 2장만 남긴다(기존 구현 확인).
            Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g3.Form = Form.Hero;
            g3.Minions.Clear();
            Card r1 = MakeRestricted(g3, "제한 가");
            Card r2 = MakeRestricted(g3, "제한 나");
            g3.Play.Add(r1);
            g3.Play.Add(r2);
            Card r3 = MakeRestricted(g3, "제한 다");
            r3.Zone = Zone.Hand;
            g3.Hand.Add(r3);
            ui.Prompts.Clear();
            ui.Chooser = p => p.Title == "제한 초과" ? 1 : 0;
            g3.PlayCard(r3);
            Check(ui.Prompts.Any(p => p.Title == "제한 초과"),
                "제한: 세 번째를 내면 버릴 카드 선택 창이 뜬다");
            Check(g3.Play.Contains(r3) && g3.RestrictedInPlayCount == 2 && g3.Discard.Contains(r2),
                "제한: 고른 카드를 버리고 2장만 남는다",
                "count=" + g3.RestrictedInPlayCount);
        }

        /// <summary>
        /// 2026-12-16 히어로 반응 전수조사 — 형태 전환 반응 제시, 직접 플레이 차단, 되치기 창 통과.
        /// </summary>
        private static void HeroResponseAudit(StubUi ui)
        {
            Section("히어로 반응 전수조사(형태 전환·직접 플레이 차단·되치기)");

            // 반응 이벤트 38종은 트리거 없이 직접 낼 수 없어야 한다.
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            string[] responseEvents =
            {
                "01024","01052","01077","06013","10016","12016","12030","12031","13014","13033",
                "15015","16030","16041","18031","19007","19014","20028","21017","21062","22018",
                "27002","27004","28011","28012","28026","32016","41015","41032","43016","43017",
                "47014","48011","49019","52016","53005","61005","61018","62015"
            };
            var unblocked = responseEvents.Where(code =>
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Hand;
                g.Hand.Add(c);
                string reason = g.PlayBlockReason(c);
                g.Hand.Remove(c);
                return reason == null;
            }).ToList();
            Check(unblocked.Count == 0, "반응 이벤트 38종 전부 직접 플레이 차단",
                string.Join(",", unblocked));

            // 일반 히어로 형태 전환에서도 패기·기습·법을 집행하다·인내 창이 떠야 한다.
            Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g2.Form = Form.AlterEgo;
            foreach (string code in new[] { "12016", "13014", "12031", "13033" })
            {
                Card c = g2.NewCard(code);
                c.Zone = Zone.Hand;
                g2.Hand.Add(c);
            }
            for (int i = 0; i < 8; i++)
            {
                Card res = g2.NewCard("01088");
                res.Zone = Zone.Hand;
                g2.Hand.Add(res);
            }
            ui.Prompts.Clear();
            ui.Chooser = p => -1;   // 전부 넘어간다
            g2.ChangeFormByEffect();
            Check(g2.Form == Form.Hero, "형태 전환 자체는 된다");
            foreach (string title in new[] { "패기", "기습", "법을 집행하다", "인내" })
                Check(ui.Prompts.Any(p => p.Title == title ||
                        p.Options.Any(o => (o.Label ?? "").Contains(title) || (o.Detail ?? "").Contains(title))),
                    "일반 히어로 형태 전환 뒤 " + title + " 반응 창이 뜬다",
                    string.Join("/", ui.Prompts.Select(p => p.Title + ":" +
                        string.Join(",", p.Options.Select(o => o.Label + "|" + o.Detail)))));

            // 되치기(28012)는 반응 창에서 골랐을 때 실제로 플레이돼야 한다(차단 목록 통과).
            Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g3.Form = Form.Hero;
            g3.Active.AerialTemp = true;
            Card pitch = GiveCard(g3, "28012");
            int villainHpBefore = g3.Villain.Damage;
            ui.Chooser = p => 0;
            g3.W5FOfferPitchback();
            Check(!g3.Hand.Contains(pitch) && g3.Villain.Damage > villainHpBefore,
                "되치기: 반응 창에서 고르면 실제로 피해가 들어간다",
                "damage=" + g3.Villain.Damage);
        }
    }
}
