using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 3단계 항목13(2026-12-25) — ★부스트 27122(심비오트 괴수)로 공격이 간접 피해가 될 때의 방어.
    ///
    /// 2026-12-29 RRG 정정 — RRG Indirect Damage: "If an enemy's attack deals indirect damage, the
    /// indirect damage is dealt during step four of the enemy activation (after players have the
    /// opportunity to defend against the attack)." 부스트는 방어자 선언·전문 방어(03033) 결정 뒤에
    /// 공개되지만, 이미 선언된 방어는 그대로 유효하다 — 되돌리지 않는다. 기본 방어(DEF)로 줄인 뒤
    /// 남은 피해만 간접 피해로 배정된다(전에는 전환 확정 시 방어 소모·전문 방어를 되돌렸다).
    /// </summary>
    public static partial class Program
    {
        // 방어 모드·전문 방어·간접 배정 대상만 고르고 나머지는 넘어가는 선택기.
        private static Func<ChoicePrompt, int> I13Chooser(string defenseTag, Card assignTo, bool useExpert)
        {
            return p =>
            {
                if (p.Mode == ChoiceMode.Defense)
                {
                    int i = p.Options.FindIndex(o => (o.Tag as string) == defenseTag && o.Enabled);
                    if (i >= 0) return i;
                }
                if (useExpert)
                {
                    int i = p.Options.FindIndex(o => o.Enabled && o.Label.Contains("전문 방어"));
                    if (i >= 0) return i;
                }
                if (assignTo != null)
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, assignTo));
                    if (i >= 0) return i;
                }
                int skip = p.Options.FindIndex(o => o.Label == "넘어간다");
                if (skip >= 0) return skip;
                return p.Cancelable ? -1 : 0;
            };
        }

        private static Game I13Game(StubUi ui, int seed)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america", seed);
            g.Form = Form.Hero;
            g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            g.Identity.Exhausted = false;
            return g;
        }

        private static Card I13Hand(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            c.Owner = p;
            p.Hand.Add(c);
            return c;
        }

        private static void I13StackBoost(Game g, string code)
        {
            Card boost = g.NewCard(code);
            boost.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Insert(0, boost);
        }

        private static void CleanupStage3Item13_20261225(StubUi ui)
        {
            Section("정리 3단계 항목13 — 27122 간접 전환 시 방어 선언 유지 (2026-12-29 RRG 정정)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;

            // ── (a) 히어로 방어 + 전문 방어 → 27122 전환: 방어 유지. DEF 2 + 전문 방어 3 = 5 ≥ 5 → 남은 피해 0
            {
                Game g = I13Game(ui, 61301);
                Card ed = I13Hand(g, g.Active, "03033");
                I13StackBoost(g, "27122");   // 부스트 3 + 간접 전환
                int dmg0 = g.Identity.Damage;
                ui.Chooser = I13Chooser("hero", g.Identity, useExpert: true);
                g.VillainAttacks("테스트");
                // 라이노 공격 2 + 부스트 3 = 5. 기본 방어(캡틴 아메리카 DEF 2) + 전문 방어 +3 = 5 → 남은 간접 0.
                Check(g.Identity.Damage == dmg0,
                    "27122: 기본 방어(2)+전문 방어(+3)=5 ≥ 공격 5 → 남은 간접 피해 0",
                    "damage=" + g.Identity.Damage);
                Check(g.Identity.Exhausted,
                    "27122: 방어자 소진이 유지된다(되돌리지 않는다)");
                Check(g.Discard.Contains(ed) && !g.Hand.Contains(ed),
                    "27122: 전문 방어는 쓴 채로 남는다(손으로 돌아오지 않는다)");
                Check(!g.LastAttackUndefended && g.LastDefendingCharacter == g.Identity,
                    "27122: 방어한 공격으로 기록된다",
                    $"undef={g.LastAttackUndefended}");
            }

            // ── (b) 동료 방어 → 전환: 동료 방어 유지(소진), 남은 5점은 간접 피해로 배정(동료 말고 고른 캐릭터)
            {
                Game g = I13Game(ui, 61302);
                Card ally = g.NewCard("01083");   // 모킹버드 동료
                ally.Zone = Zone.Play; ally.Owner = g.Active; ally.MaxHp = ally.Def.Hp;
                g.Play.Add(ally);
                I13StackBoost(g, "27122");
                int dmg0 = g.Identity.Damage;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "ally" && o.Enabled);
                        if (i >= 0) { p.PickedCard = ally; return i; }
                    }
                    return I13Chooser("ally", g.Identity, useExpert: false)(p);
                };
                g.VillainAttacks("테스트");
                Check(g.Identity.Damage == dmg0 + 5 && ally.Damage == 0,
                    "27122: 동료 방어여도 간접 피해는 배정으로 간다",
                    $"hero={g.Identity.Damage} ally={ally.Damage}");
                Check(ally.Exhausted && g.Play.Contains(ally),
                    "27122: 방어 동료 소진이 유지된다(되돌리지 않는다)");
                Check(!g.LastAttackUndefended && g.LastDefender == ally,
                    "27122: 동료 방어 기록이 유지된다",
                    $"undef={g.LastAttackUndefended}");
            }

            // ── (c) 대조군 — 전환 없는 부스트: 소진·전문 방어 그대로 소모
            {
                Game g = I13Game(ui, 61303);
                Card ed = I13Hand(g, g.Active, "03033");
                I13StackBoost(g, "01153");   // 부스트 1, 전환 없음
                int dmg0 = g.Identity.Damage;
                ui.Chooser = I13Chooser("hero", g.Identity, useExpert: true);
                g.VillainAttacks("테스트");
                Check(g.Identity.Damage == dmg0,
                    "대조군: 공격 2+부스트 1-방어 5 = 피해 0",
                    "damage=" + g.Identity.Damage);
                Check(g.Identity.Exhausted && g.Discard.Contains(ed),
                    "대조군: 전환이 없으면 소진·전문 방어는 소모된 채 남는다");
            }

            // ── (d) 방어하지 않음 → 전환: 간접 배정만 정상 진행
            {
                Game g = I13Game(ui, 61304);
                Card ed = I13Hand(g, g.Active, "03033");
                I13StackBoost(g, "27122");
                int dmg0 = g.Identity.Damage;
                ui.Chooser = I13Chooser("none", g.Identity, useExpert: false);
                g.VillainAttacks("테스트");
                Check(g.Identity.Damage == dmg0 + 5,
                    "27122: 방어하지 않아도 간접 5점이 배정된다",
                    "damage=" + g.Identity.Damage);
                Check(!g.Identity.Exhausted && g.Hand.Contains(ed),
                    "27122: 쓰지 않은 소진·전문 방어는 그대로다");
            }

            // ── (e) 교차 방어 + 다른 플레이어 전문 방어 → 전환: 교차 방어 유지. 캡틴 마블 DEF 1 + 전문 방어 3 = 4 → 남은 간접 1
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                g.Play.Clear(); g.Minions.Clear();
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                p1.Hand.Clear(); p2.Hand.Clear(); p2.Play.Clear();
                p1.Identity.Exhausted = false; p2.Identity.Exhausted = false;
                Card ed = I13Hand(g, p2, "03033");
                I13StackBoost(g, "27122");
                int dmg1 = p1.Identity.Damage, dmg2 = p2.Identity.Damage;
                ui.Chooser = I13Chooser("crosshero:1", p2.Identity, useExpert: true);
                g.VillainAttacks("테스트");
                Check(p2.Identity.Damage == dmg2 + 1 && p1.Identity.Damage == dmg1,
                    "27122: 교차 방어(1P DEF 1+전문 방어 3=4) → 남은 간접 1점만 방어한 플레이어에게 배정된다",
                    $"1P={p1.Identity.Damage} 2P={p2.Identity.Damage}");
                Check(p2.Identity.Exhausted,
                    "27122: 교차 방어자 소진이 유지된다(되돌리지 않는다)");
                Check(p2.Discard.Contains(ed) && !p2.Hand.Contains(ed),
                    "27122: 교차 방어자의 전문 방어는 쓴 채로 남는다");
            }
        }
    }
}
