using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 2026-12-24 사용자 결정 — 소진은 기본 활성화만 막고 카드 효과 공격은 막지 않는다.
        private static void ExhaustedMinionCardEffectAttack(StubUi ui)
        {
            Section("소진 하수인 카드 효과 공격 (2026-12-24 결정)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // 1) 카드 효과 활성화(MinionActivation 기본값)는 소진 상태에서도 공격하고 소진은 유지된다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 31);
                g.Form = Form.Hero;
                Card m = g.NewCard("01129"); g.PutMinion(m); m.Exhausted = true;
                int dmg = g.Identity.Damage;
                g.MinionActivation(m);
                Check(g.Identity.Damage > dmg && m.Exhausted,
                    "카드 효과 활성화 — 소진 하수인 공격, 소진 유지",
                    dmg + " → " + g.Identity.Damage);
            }

            // 2) 빌런 단계 기본 활성화는 소진 하수인을 여전히 건너뛴다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 32);
                g.Form = Form.Hero;
                Card m = g.NewCard("01129"); g.PutMinion(m); m.Exhausted = true;
                int dmg = g.Identity.Damage;
                g.MinionActivation(m, basicActivation: true);
                Check(g.Identity.Damage == dmg && m.Exhausted,
                    "기본 활성화 — 소진 하수인은 활성화하지 않음");
            }

            // 3) MinionAttack을 거치지 않는 직접 AttackPlayer 경로도 소진 하수인이 공격한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 33);
                g.Form = Form.Hero;
                Card m = g.NewCard("01129"); g.PutMinion(m); m.Exhausted = true;
                int dmg = g.Identity.Damage;
                g.AttackPlayer(2, false, false, "시험", true, m);
                Check(g.Identity.Damage > dmg && m.Exhausted && g.LastAttackPlayerMade,
                    "직접 AttackPlayer — 소진 하수인 공격, 소진 유지");
            }

            // 4) 기절은 기존대로 카드 효과 공격을 취소하고 기절만 제거한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 34);
                g.Form = Form.Hero;
                Card m = g.NewCard("01129"); g.PutMinion(m);
                m.Exhausted = true; m.Status |= Status.Stunned;
                int dmg = g.Identity.Damage;
                g.MinionAttack(m, false, false);
                Check(g.Identity.Damage == dmg && !m.Stunned && m.Exhausted,
                    "기절+소진 — 공격 취소, 기절만 제거, 소진 유지");
            }

            // 5) 빌런은 소진 표시가 있어도 카드 효과 공격 경로에 소진 검사가 없다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 35);
                g.Form = Form.Hero;
                g.Villain.Exhausted = true;
                int dmg = g.Identity.Damage;
                g.AttackPlayer(2, false, false, "시험", true, g.Villain);
                Check(g.Identity.Damage > dmg && g.Villain.Exhausted,
                    "빌런 — 소진 표시가 있어도 카드 효과 공격");
            }
        }
    }
}
