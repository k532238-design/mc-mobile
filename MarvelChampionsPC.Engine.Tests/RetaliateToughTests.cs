using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>보복 피해 × 강인함 — 강인함이 보복 피해를 막고 벗겨져야 한다.</summary>
    public static partial class Program
    {
        private static void RetaliateTough(StubUi ui)
        {
            Section("보복 × 강인함 — 스파이더우먼이 매크로봇(11017) 공격");
            Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-woman");
            g.Form = Form.Hero;
            g.Minions.Clear();
            Card m = g.NewCard("11017");   // 매크로봇 — 경호·보복 1
            m.Zone = Zone.Play;
            m.EngagedWith = g.Active;
            m.MaxHp = m.Def.Hp;
            g.Minions.Add(m);
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            int hpBefore = g.Identity.MaxHp - g.Identity.Damage;
            Check(g.Identity.Tough, "공격 전 스파이더우먼 강인함");
            g.HeroAttackTarget(m);
            Check(!g.Identity.Tough, "보복 1 피해로 강인함이 벗겨진다",
                $"Tough={g.Identity.Tough} ToughCards={g.Identity.ToughCards} Status={g.Identity.Status}");
            Check(g.Identity.MaxHp - g.Identity.Damage == hpBefore, "보복 피해는 강인함이 막아 체력 그대로");

            // 공격 이벤트(이점 극대화 04043)로 때려도 보복 피해에 강인함이 벗겨진다.
            Game g2 = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-woman");
            g2.Form = Form.Hero;
            g2.Minions.Clear();
            Card m2 = g2.NewCard("11017");
            m2.Zone = Zone.Play;
            m2.EngagedWith = g2.Active;
            m2.MaxHp = m2.Def.Hp;
            g2.Minions.Add(m2);
            g2.AddStatus(g2.Identity, Status.Tough, "강인함");
            Card press = GiveCard(g2, "04043");
            ui.Chooser = p =>
            {
                for (int i = 0; i < p.Options.Count; i++)
                    if (p.Options[i].Label != null && p.Options[i].Label.Contains("매크로봇")) return i;
                return 0;
            };
            g2.PlayCard(press);
            Check(m2.Damage == 2, "이점 극대화: 매크로봇 피해 2", m2.Damage.ToString());
            Check(!g2.Identity.Tough, "공격 이벤트 보복 1 피해로도 강인함이 벗겨진다",
                $"Tough={g2.Identity.Tough} ToughCards={g2.Identity.ToughCards}");
            ui.Chooser = p => 0;

            // 강인함이 있으면 피해 방지 난입(에너지 배리어 05017)보다 강인함이 먼저 막는다.
            Game g3 = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-woman");
            g3.Form = Form.Hero;
            Card barrier = g3.NewCard("05017");
            barrier.Zone = Zone.Play;
            barrier.Counters = 3;
            g3.Play.Add(barrier);
            g3.AddStatus(g3.Identity, Status.Tough, "강인함");
            int promptsBefore = ui.Prompts.Count;
            g3.HitIdentity(1, "약화");
            Check(!g3.Identity.Tough, "방지 난입이 있어도 강인함이 먼저 벗겨진다");
            Check(barrier.Counters == 3, "에너지 배리어 카운터는 소모되지 않는다", barrier.Counters.ToString());
            Check(ui.Prompts.Count == promptsBefore, "강인함 상태에서는 방지 창이 뜨지 않는다");
        }
    }
}
