using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>경호 마크 단일 판정(MinionHasGuard) — 인쇄 경호와 동적 부여 전부.</summary>
    public static partial class Program
    {
        private static Card GuardAttach(Game g, string code, Card host)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static void GuardMark(StubUi ui)
        {
            Section("경호 마크 — 방어 프로그래밍 등 동적 부여");
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            Card m = g.NewCard("01102");   // 샌드맨 — 인쇄 경호 없는 하수인
            m.Zone = Zone.Play;
            m.EngagedWith = g.Active;
            m.MaxHp = m.Def.Hp > 0 ? m.Def.Hp : 3;
            g.Minions.Add(m);
            Check(!g.MinionHasGuard(m) && !g.GuardMinionInPlay, "부여 전에는 경호 없음");

            Card dp = GuardAttach(g, "04117", m);   // 방어 프로그래밍
            Check(g.MinionHasGuard(m), "방어 프로그래밍(04117) 장착 하수인은 경호");
            Check(g.GuardMinionInPlay, "방어 프로그래밍 경호가 빌런 공격을 막는다");
            Check(g.W6GuardMinions().Contains(m), "정밀 제어 대상 목록에도 포함");
            m.Attachments.Remove(dp);
            Check(!g.MinionHasGuard(m), "방어 프로그래밍이 떨어지면 경호 마크도 사라진다");

            // 아이스-테로이드 M(39059) 부가 음모 — 각 하수인 경호
            Card ice = g.NewCard("39059");
            ice.Zone = Zone.Play;
            g.SideSchemes.Add(ice);
            Check(g.MinionHasGuard(m), "아이스-테로이드 M(39059) 아래 각 하수인 경호");
            g.SideSchemes.Remove(ice);
            Check(!g.MinionHasGuard(m), "아이스-테로이드 M이 나가면 경호 해제");

            // 인쇄 경호
            Card printed = g.NewCard("01101");   // 하이드라 용병
            printed.Zone = Zone.Play;
            printed.EngagedWith = g.Active;
            printed.MaxHp = printed.Def.Hp;
            g.Minions.Add(printed);
            Check(g.MinionHasGuard(printed), "인쇄 경호 하수인은 경호");
        }
    }
}
