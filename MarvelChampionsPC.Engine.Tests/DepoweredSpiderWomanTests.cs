using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 캉 능력 상실(11020) × 스파이더우먼 고유 성향 이벤트.
    /// 04035 베놈 블라스트·04036 페로몬·04037 감염 면역·04038 눈에 띄지 않기는
    /// 스파이더우먼 고유 카드지만 각 성향으로 인쇄돼 있어, 성향(Faction.Hero)만으로
    /// 히어로 전용을 판정하면 능력 상실이 이 카드들을 막지 못했다.
    /// 공용 판정 DeckRules.IsHeroSpecific(hero 성향 ∪ 고유 세트)으로 통일한 회귀 테스트.
    /// </summary>
    public static partial class Program
    {
        private static void DepoweredSpiderWoman(StubUi ui)
        {
            Section("능력 상실(11020) — 스파이더우먼 고유 성향 이벤트도 히어로 전용");

            // 공용 판정 자체
            foreach (string code in new[] { "04035", "04036", "04037", "04038" })
                Check(DeckRules.IsHeroSpecific(CardDatabase.Get(code)),
                    $"{code} {CardDatabase.Get(code).Ko} — 성향 인쇄여도 히어로 전용");
            Check(DeckRules.IsHeroSpecific(CardDatabase.Get("04039")),
                "04039 자가 추진 활공 — hero 성향 고유 카드도 히어로 전용");
            Check(DeckRules.IsHeroSpecific(CardDatabase.Get("09032")),
                "09032 시토락의 크림슨 밴드 — 부속 덱 hero 성향 카드도 히어로 전용(기존 판정 유지)");
            Check(!DeckRules.IsHeroSpecific(CardDatabase.Get("01053")),
                "01053 거침없는 돌진 — 일반 공격 성향 카드는 히어로 전용 아님");
            Check(!DeckRules.IsHeroSpecific(null), "null 카드는 히어로 전용 아님");

            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-woman");
            g.Form = Form.Hero;
            g.Play.Clear(); g.Hand.Clear(); g.Minions.Clear(); g.SideSchemes.Clear();
            Card obl = g.NewCard("11020");   // 능력 상실
            obl.Zone = Zone.Play;
            g.Play.Add(obl);

            foreach (string code in new[] { "04035", "04036", "04037", "04038", "04039" })
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.Hand;
                g.Hand.Add(c);
                string reason = g.PlayBlockReason(c);
                Check(reason != null && reason.Contains("능력 상실"),
                    $"{code} {c.Name} — 능력 상실 아래 플레이 불가", reason ?? "(막히지 않음)");
                g.Hand.Remove(c);
            }

            // 일반 성향 카드는 능력 상실로 막히지 않는다
            Card rush = g.NewCard("01053");
            rush.Zone = Zone.Hand;
            g.Hand.Add(rush);
            string rushReason = g.PlayBlockReason(rush);
            Check(rushReason == null || !rushReason.Contains("능력 상실"),
                "01053 거침없는 돌진 — 능력 상실과 무관하게 플레이 가능", rushReason ?? "");
            g.Hand.Remove(rush);

            // 능력 상실이 없으면 고유 성향 이벤트도 막히지 않는다
            g.Play.Remove(obl);
            Card venom = g.NewCard("04035");
            venom.Zone = Zone.Hand;
            g.Hand.Add(venom);
            string freeReason = g.PlayBlockReason(venom);
            Check(freeReason == null || !freeReason.Contains("능력 상실"),
                "능력 상실 없으면 04035 베놈 블라스트 플레이 가능", freeReason ?? "");
            g.Hand.Clear();

            // 일상 행동: 손패의 고유 성향 이벤트를 버려 능력 상실을 해제할 수 있다
            g.Form = Form.AlterEgo;
            g.Play.Add(obl);
            Card pheromones = g.NewCard("04036");
            pheromones.Zone = Zone.Hand;
            g.Hand.Add(pheromones);
            g.ActivateCard(obl);
            Check(g.Discard.Any(c => c.Def.Code == "04036"),
                "04036 페로몬을 버려 능력 상실 해제 비용으로 인정");
            Check(!g.Play.Any(c => c.Def.Code == "11020"),
                "능력 상실 의무가 플레이 영역에서 버려짐");
        }
    }
}
