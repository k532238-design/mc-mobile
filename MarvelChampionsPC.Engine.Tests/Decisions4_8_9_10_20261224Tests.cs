using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 결정 4·8·9·10(2026-12-24).
    /// 4 — 폭발 화살(04006) 다중 빌런: 렉킹 크루는 활성 빌런만, 시니스터 식스는
    ///     플레이어가 빌런 하나를 고른다(삽입물 문구 차이. 근거는 보고 참조).
    /// 8 — 캉 시간의 지배자(2B·11008)를 실물 카드 객체로 공개해 화면에 그리고,
    ///     가속 토큰을 카드 위에 모으며, 4단계 진입 때 카드가 떠나고 토큰이 4B로 넘어간다.
    /// 9 — 분리 전 소속 없이 있던 환경 카드는 양쪽 시간대, 그 외는 첫 플레이어 시간대.
    /// 10 — 귀속 기록 없는 카드는 현행대로 양쪽 후보에 포함(코드 변경 없이 고정만).
    /// </summary>
    public static partial class Program
    {
        private static void Decisions4_8_9_10_20261224(StubUi ui)
        {
            Section("결정4·8·9·10 (2026-12-24)");

            // ── 4a. 렉킹 크루: "the villain" = 활성 빌런만(삽입물 The Active Villain).
            {
                ui.Prompts.Clear();
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "hawkeye", 26);
                g.Form = Form.Hero;
                PutPlay(g, "04002");
                Card bow = g.Play.First(c => c.Def.Code == "04002");
                Card ev = GiveCard(g, "04006");
                Card active = g.Villain;
                int activeHp = active.MaxHp;
                g.PlayCard(ev);
                Check(!ui.Prompts.Any(p => p.Title.Contains("대상 빌런")),
                    "결정4: 렉킹 크루 폭발 화살은 빌런 선택 창이 뜨지 않는다");
                Check(active.Damage == 3 && active.MaxHp == activeHp,
                    "결정4: 렉킹 크루 폭발 화살은 활성 빌런에게 피해 3", "피해=" + active.Damage);
                Check(g.CrewVillains.Where(v => v != active).All(v => v.Damage == 0),
                    "결정4: 렉킹 크루 비활성 빌런은 폭발 화살 피해를 받지 않는다");
                Check(bow.Exhausted, "결정4: 폭발 화살로 호크아이의 활이 소진된다");
            }

            // ── 4b. 시니스터 식스: 활성 한정은 조우 카드 효과뿐이라 플레이어 카드는
            //        빌런 하나를 골라 맞힌다. 경호 하수인이 있어도 공격이 아니므로
            //        빌런과 그 하수인이 함께 맞는다.
            {
                ui.Prompts.Clear();
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "hawkeye", 26);
                g.Form = Form.Hero;
                PutPlay(g, "04002");
                Card ev = GiveCard(g, "04006");
                Card active = g.Villain;
                Card target = g.CrewVillains.First(v => v != active && v.Damage < v.MaxHp);
                Card guard = g.NewCard("01101"); // 경호 하수인
                guard.Zone = Zone.Play;
                guard.EngagedWith = g.Players[0];
                guard.MaxHp = 9;
                g.Minions.Add(guard);
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("대상 빌런"))
                    {
                        for (int i = 0; i < p.Options.Count; i++)
                            if (ReferenceEquals(p.Options[i].Tag, target)) return i;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                g.PlayCard(ev);
                Check(ui.Prompts.Any(p => p.Title.Contains("대상 빌런")),
                    "결정4: 시니스터 식스 폭발 화살은 대상 빌런을 고르게 한다");
                Check(target.Damage == 3,
                    "결정4: 시니스터 식스 폭발 화살은 고른 빌런에게 피해 3", "피해=" + target.Damage);
                Check(active.Damage == 0,
                    "결정4: 시니스터 식스에서 고르지 않은 활성 빌런은 맞지 않는다");
                Check(guard.Damage == 3,
                    "결정4: 폭발 화살은 공격이 아니라 경호 하수인과 빌런이 함께 맞는다",
                    "하수인 피해=" + guard.Damage);
            }

            // ── 4c. 시니스터 식스에서 빌런 선택을 취소하면 활 소진 전에 플레이가 롤백된다.
            {
                ui.Prompts.Clear();
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "hawkeye", 26);
                g.Form = Form.Hero;
                PutPlay(g, "04002");
                Card bow = g.Play.First(c => c.Def.Code == "04002");
                Card ev = GiveCard(g, "04006");
                int handBefore = g.Hand.Count;
                g.PlayCard(ev);
                Check(!bow.Exhausted, "결정4: 빌런 선택 취소 시 활이 소진되지 않는다");
                Check(g.Hand.Contains(ev) && g.Hand.Count == handBefore,
                    "결정4: 빌런 선택 취소 시 폭발 화살과 비용이 손패로 돌아온다");
                Check(g.CrewVillains.All(v => v.Damage == 0),
                    "결정4: 빌런 선택 취소 시 어느 빌런도 피해를 받지 않는다");
            }

            // ── 8a. 솔로 캉: 2B가 실물 카드로 공개되고 가속 토큰이 카드 위에 모인다.
            {
                ui.Prompts.Clear();
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man", 26);
                g.Villain.Damage = g.Villain.MaxHp;
                g.VillainDefeated();
                g.KangProcessPendingPhaseEnd();
                Card card2b = g.Kang2BCard;
                Check(g.Kang2BInPlay && card2b != null && card2b.Def.Code == "11008",
                    "결정8: 캉 2B가 실물 카드(11008) 객체로 공개된다");
                Check(card2b != null && card2b.Zone == Zone.Play && card2b.Threat == 0,
                    "결정8: 2B 카드는 플레이 영역에 있고 위협은 0(—)이다");
                Check(card2b != null && g.CardsInPlay().Contains(card2b) && !g.SideSchemes.Contains(card2b),
                    "결정8: 2B는 플레이 영역 카드지만 부가 음모 목록에는 들어가지 않는다");
                Check(card2b != null && card2b.Counters == g.Kang2BAccel,
                    "결정8: 2B 카드 카운터가 가속 토큰 수와 같다",
                    "카운터=" + (card2b != null ? card2b.Counters : -1) + " 가속=" + g.Kang2BAccel);
                int accelBefore = g.Kang2BAccel;
                g.PlaceAccelerationTokenOnMain("테스트");
                Check(g.Kang2BAccel == accelBefore + 1 && card2b.Counters == accelBefore + 1
                      && g.MainAccel == 0,
                    "결정8: 다른 음모로 갈 가속 토큰이 2B 카드 위에 놓인다");

                // ── 8b. 4단계 진입: 2B 카드가 떠나고 가속 토큰은 4B로 넘어간다.
                int carry = g.Kang2BAccel;
                g.Villain.Damage = g.Villain.MaxHp;
                g.VillainDefeated();
                g.KangProcessPendingPhaseEnd();
                Check(!g.Kang2BInPlay && card2b.Zone == Zone.Removed,
                    "결정8: 4단계 진입 시 2B 카드가 게임에서 제거된다");
                Check(g.MainAccel == carry,
                    "결정8: 2B 가속 토큰이 4B 메인 음모로 넘어간다",
                    "메인 가속=" + g.MainAccel + " 기대=" + carry);
                g.PlaceAccelerationTokenOnMain("테스트");
                Check(g.MainAccel == carry + 1,
                    "결정8: 4B에서는 가속 토큰이 더 이상 2B로 새지 않는다");
            }

            // ── 8c·9·10. 듀오 캉 분리.
            {
                ui.Prompts.Clear();
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Game g = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");

                // 분리 전에 소속 없이 있던 환경(수렁 1)과 교전 상대 없는 하수인.
                Card env = g.NewCard("16108"); // 크리 지휘함 — 환경, 수렁 1
                env.Zone = Zone.Play;
                g.Players[1].Play.Add(env);
                Card looseMinion = g.NewCard("01101");
                looseMinion.Zone = Zone.Play;
                looseMinion.EngagedWith = null;
                g.Minions.Add(looseMinion);

                g.Villain.Damage = g.Villain.MaxHp;
                g.VillainDefeated();
                g.KangProcessPendingPhaseEnd();
                Check(g.KangTimeSplit, "결정9: 캉 시간대 분리 상태다");

                // 8c — 2B 카드가 중앙 영역에 있어 양쪽 시간대 모두에서 보인다.
                Card card2b = g.Kang2BCard;
                Check(card2b != null && card2b.Def.Code == "11008" && card2b.Zone == Zone.Play,
                    "결정8: 듀오 캉에서도 2B 실물 카드가 공개된다");
                Check(card2b != null && g.KangCardInZone(card2b, 0) && g.KangCardInZone(card2b, 1),
                    "결정8: 2B는 중앙 영역이라 양쪽 시간대에서 모두 적용된다");

                // 9 — 분리 전 환경은 양쪽, 환경 아닌 소속 없는 카드는 첫 플레이어 시간대만.
                Check(env.KangZoneTag == -2 && g.KangCardInZone(env, 0) && g.KangCardInZone(env, 1),
                    "결정9: 분리 전 소속 없던 환경 카드는 양쪽 시간대에 적용된다",
                    "태그=" + env.KangZoneTag);
                int firstZone = g.KangZoneOf(g.FirstPlayerIndex);
                Check(g.KangCardInZone(looseMinion, firstZone)
                      && !g.KangCardInZone(looseMinion, 1 - firstZone),
                    "결정9: 환경이 아닌 소속 없는 카드는 첫 플레이어 시간대만 적용된다");
                int hazard0, hazard1, hazard0After, hazard1After;
                using (g.As(g.Players[0])) hazard0 = g.HazardIconsInPlay();
                using (g.As(g.Players[1])) hazard1 = g.HazardIconsInPlay();
                g.Players[1].Play.Remove(env);
                env.Zone = Zone.Discard;
                using (g.As(g.Players[0])) hazard0After = g.HazardIconsInPlay();
                using (g.As(g.Players[1])) hazard1After = g.HazardIconsInPlay();
                Check(hazard0 == hazard0After + 1 && hazard1 == hazard1After + 1,
                    "결정9: 분리 전 환경의 수렁 아이콘이 양쪽 시간대에서 모두 센다",
                    "P0 " + hazard0 + "→" + hazard0After + " / P1 " + hazard1 + "→" + hazard1After);

                // 9b — 분리 뒤 한 시간대에서 새로 들어온 환경은 그 시간대만 적용된다.
                Card env2 = g.NewCard("16108");
                using (g.As(g.Players[1])) g.PutEnvironment(env2);
                Check(g.KangCardInZone(env2, 1) && !g.KangCardInZone(env2, 0),
                    "결정9: 분리 뒤 들어온 환경은 들어온 시간대만 적용된다");

                // 10 — 귀속 기록 없는 카드는 현행대로 양쪽 후보에 포함된다(고정만).
                Card orphan = g.NewCard("01109"); // 부가 음모를 진입 경로 없이 직접 배치
                orphan.Zone = Zone.Play;
                orphan.Threat = 2;
                orphan.Owner = null;
                orphan.KangZoneTag = -1;
                g.SideSchemes.Add(orphan);
                Check(g.KangCardZone(orphan) == -1
                      && g.KangCardInZone(orphan, 0) && g.KangCardInZone(orphan, 1),
                    "결정10: 귀속 기록 없는 카드는 양쪽 시간대 모두에 포함된다(현행 유지)");
                bool visible0, visible1;
                using (g.As(g.Players[0])) visible0 = g.VisibleSideSchemes().Contains(orphan);
                using (g.As(g.Players[1])) visible1 = g.VisibleSideSchemes().Contains(orphan);
                Check(visible0 && visible1,
                    "결정10: 귀속 기록 없는 부가 음모는 양쪽 플레이어 화면에 모두 보인다");
                foreach (PlayerState p in g.Players)
                {
                    ui.Prompts.Clear();
                    using (g.As(p)) g.PickSchemeForThreatRemoval(1);
                    Check(ui.Prompts.Any(pr => pr.Options.Any(o => ReferenceEquals(o.Tag, orphan))),
                        "결정10: 귀속 기록 없는 부가 음모가 P" + (p.Index + 1) + " 위협 제거 후보에 뜬다");
                }
            }
        }
    }
}
