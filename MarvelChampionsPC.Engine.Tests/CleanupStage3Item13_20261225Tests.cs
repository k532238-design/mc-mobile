using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 3단계 항목13(2026-12-25) — 근사6 간접 전환 방어 되돌리기.
    /// ★부스트 27122(심비오트 괴수)는 방어자 선언·전문 방어(03033) 결정 뒤에
    /// 공개돼 공격을 간접 피해로 바꾸므로, 방어력으로 줄지 않는 피해 앞에서
    /// 소모된 방어자 소진·전문 방어 사용을 전환 확정 시 되돌린다.
    /// 방어 창 전 예고(뒷면 부스트 엿보기)는 숨은 정보 누설이라 쓰지 않는다.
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
            Section("정리 3단계 항목13 — 간접 전환 방어 되돌리기 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;

            // ── (a) 히어로 방어 + 전문 방어 → 27122 전환: 소진·카드 되돌리고 간접 전량 배정
            {
                Game g = I13Game(ui, 61301);
                Card ed = I13Hand(g, g.Active, "03033");
                I13StackBoost(g, "27122");   // 부스트 3 + 간접 전환
                int dmg0 = g.Identity.Damage;
                ui.Chooser = I13Chooser("hero", g.Identity, useExpert: true);
                g.VillainAttacks("테스트");
                // 라이노 공격 2 + 부스트 3 = 간접 5. 방어력(2+3)은 적용되지 않는다.
                Check(g.Identity.Damage == dmg0 + 5,
                    "27122: 간접 피해 5점이 방어력 차감 없이 배정된다",
                    "damage=" + g.Identity.Damage);
                Check(!g.Identity.Exhausted,
                    "27122: 방어자 소진이 되돌려져 준비 상태다");
                Check(g.Hand.Contains(ed) && !g.Discard.Contains(ed),
                    "27122: 전문 방어가 손으로 돌아온다");
                Check(g.LastAttackUndefended && g.LastDefender == null,
                    "27122: 방어되지 않은 공격으로 기록된다");
            }

            // ── (b) 동료 방어 → 전환: 동료 소진 되돌리고 동료는 피해 없음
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
                Check(!ally.Exhausted && g.Play.Contains(ally),
                    "27122: 방어 동료 소진이 되돌려진다");
                Check(g.LastAttackUndefended && g.LastDefender == null,
                    "27122: 동료 방어 기록이 지워진다");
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

            // ── (e) 교차 방어 + 다른 플레이어 전문 방어 → 전환: 교차 방어자 기준으로 되돌림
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
                Check(p2.Identity.Damage == dmg2 + 5 && p1.Identity.Damage == dmg1,
                    "27122: 교차 방어하면 간접 피해는 방어한 플레이어에게 배정된다",
                    $"1P={p1.Identity.Damage} 2P={p2.Identity.Damage}");
                Check(!p2.Identity.Exhausted,
                    "27122: 교차 방어자 소진이 되돌려진다");
                Check(p2.Hand.Contains(ed) && !p2.Discard.Contains(ed),
                    "27122: 교차 방어자의 전문 방어가 그 손으로 돌아온다");
            }
        }
    }
}
