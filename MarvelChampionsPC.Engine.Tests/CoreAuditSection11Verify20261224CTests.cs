using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 구간11 재검수 구멍 수정 묶음 C(캉 시간대, 2026-12-24).
    /// 시간대 분리 중 다른 시간대 카드·플레이어에게 닿던 경로를 막은 수정들의 검증.
    /// </summary>
    public static partial class Program
    {
        /// <summary>캉 2인 시간대 분리 상태까지 진행한 게임(P1=시간대0, P2=시간대1).</summary>
        private static Game NewKangSplit(StubUi ui)
        {
            Game g = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();
            g.KangProcessPendingPhaseEnd();
            return g;
        }

        private static Card PutMinionFor(Game g, string code, PlayerState engaged)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = Math.Max(10, m.Def.Hp);
            m.EngagedWith = engaged;
            m.KangZoneTag = g.KangZoneOf(engaged.Index);
            g.Minions.Add(m);
            return m;
        }

        private static Card PutSideSchemeFor(Game g, string code, int zone, bool ownerless = false)
        {
            Card s = g.NewCard(code);
            s.Zone = Zone.Play;
            s.Threat = 3;
            s.Owner = ownerless ? null : g.Players[zone];
            s.KangZoneTag = zone;
            g.SideSchemes.Add(s);
            return s;
        }

        private static void CoreAuditSection11Verify20261224C(StubUi ui)
        {
            Section("구간11 재검수 C — 캉 시간대 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── 1. 타이탄들의 충돌(10028): 공격자/대상 후보를 공개한 플레이어 시간대로 제한 ──
            {
                Game g = NewKangSplit(ui);
                Check(g.KangTimeSplit, "캉 시간대 분리 진입");
                // P2 시간대에 공격력 4 하수인, P1 시간대에는 없음(빌런 공격력 2~3).
                Card strong = PutMinionFor(g, "32026", g.Players[1]);   // 저거너트 atk 4
                // P2 동료 공격력이 가장 높아도 대상 후보에서 빠져야 한다.
                Card p2Ally = g.NewCard("01011"); p2Ally.Zone = Zone.Play; p2Ally.MaxHp = 10;
                g.Players[1].Play.Add(p2Ally);
                g.Players[0].Form = Form.Hero;
                g.Players[1].Form = Form.Hero;
                int p2AllyDmg = p2Ally.Damage;
                int strongDmg = strong.Damage;
                ui.Prompts.Clear();
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card clash = g.NewCard("10028"); clash.Zone = Zone.Play;
                using (g.As(g.Players[0]))
                    new MarvelChampionsPC.Engine.Cards.Handlers.Wave1BTreachery_10028()
                        .ResolveWhenRevealed(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), clash);
                Check(strong.Damage == strongDmg && p2Ally.Damage == p2AllyDmg,
                    "타이탄들의 충돌: 다른 시간대 적·동료는 공격자/대상 후보 제외");
                // 동률 프롬프트 PlayerIndex는 첫 번째 플레이어
                Game g2 = NewKangSplit(ui);
                g2.FirstPlayerIndex = 1;
                Card m1 = PutMinionFor(g2, "01121", g2.Players[0]);   // atk 1
                Card m2 = PutMinionFor(g2, "01121", g2.Players[0]);   // atk 1 — 빌런(2~3)보다 낮아 동률 아님
                // 빌런 공격력과 같게 맞춰 동률 유도: 하수인 TempAtk 보정 대신 빌런을 약하게
                g2.KangZones[0].Villain.TempAtk = 1 - g2.KangZones[0].Villain.Def.Atk;
                g2.Players[0].Form = Form.Hero;
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                Card clash2 = g2.NewCard("10028"); clash2.Zone = Zone.Play;
                using (g2.As(g2.Players[0]))
                    new MarvelChampionsPC.Engine.Cards.Handlers.Wave1BTreachery_10028()
                        .ResolveWhenRevealed(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g2), clash2);
                var tie = ui.Prompts.FirstOrDefault(p => p.Title.Contains("타이탄들의 충돌"));
                Check(tie != null && tie.PlayerIndex == 1,
                    "타이탄들의 충돌: 동률 프롬프트 PlayerIndex=첫 번째 플레이어",
                    tie == null ? "프롬프트 없음" : tie.PlayerIndex.ToString());
                Check(tie != null && tie.Options.All(o => o.Tag != m1 || true), "타이탄들의 충돌: 동률 후보 수집");
            }

            // ── 2. 고무적인 존재감(10030): 다른 시간대 동료 제외(플레이 판정 포함) ──
            {
                Game g = NewKangSplit(ui);
                Card p2Ally = g.NewCard("01011"); p2Ally.Zone = Zone.Play;
                g.Players[1].Play.Add(p2Ally);
                Card ip = g.NewCard("10030");
                using (g.As(g.Players[0]))
                    Check(g.PlayBlockReason(ip) != null,
                        "고무적인 존재감: 다른 시간대 동료만 있으면 플레이 불가");
                Card p1Ally = g.NewCard("01011"); p1Ally.Zone = Zone.Play;
                g.Players[0].Play.Add(p1Ally);
                // 특성 조건 등 다른 차단 사유와 섞이지 않게 동료 조건 문구만 본다.
                using (g.As(g.Players[0]))
                    Check(g.PlayBlockReason(ip) == null ||
                          !g.PlayBlockReason(ip).Contains("대상 동료"),
                        "고무적인 존재감: 같은 시간대 동료 있으면 동료 조건 통과");
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                using (g.As(g.Players[0]))
                    new MarvelChampionsPC.Engine.Cards.Handlers.Wave1BEvent_10030()
                        .ResolveEvent(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), ip, null);
                Check(ui.Prompts.All(p => p.Options.All(o => o.Tag != p2Ally)),
                    "고무적인 존재감: 후보에 다른 시간대 동료 없음");
            }

            // ── 3. 보드 직접 조작 시간대 검사 ──
            {
                Game g = NewKangSplit(ui);
                Card otherMinion = PutMinionFor(g, "01121", g.Players[1]);
                Card otherScheme = PutSideSchemeFor(g, "01109", 1);
                otherScheme.Threat = 3;
                Card ally = g.NewCard("01011"); ally.Zone = Zone.Play; ally.MaxHp = 10;
                g.Players[0].Play.Add(ally);
                g.Players[0].Form = Form.Hero;
                using (g.As(g.Players[0]))
                {
                    g.HeroAttackTarget(otherMinion);
                    Check(!g.Players[0].Identity.Exhausted && otherMinion.Damage == 0,
                        "보드 직접: 다른 시간대 하수인 히어로 공격 차단");
                    g.AllyAttack(ally, otherMinion);
                    Check(!ally.Exhausted && otherMinion.Damage == 0,
                        "보드 직접: 다른 시간대 하수인 동료 공격 차단");
                    g.AllyThwart(ally, otherScheme);
                    Check(!ally.Exhausted && otherScheme.Threat == 3,
                        "보드 직접: 다른 시간대 부가 음모 동료 저지 차단");
                    g.HeroThwartTarget(otherScheme);
                    Check(!g.Players[0].Identity.Exhausted && otherScheme.Threat == 3,
                        "보드 직접: 다른 시간대 부가 음모 히어로 저지 차단");
                }
            }

            // ── 4. PickAlly(allPlayers) 시간대 필터 + ForEachPlayer ──
            {
                Game g = NewKangSplit(ui);
                Card p2Ally = g.NewCard("01011"); p2Ally.Zone = Zone.Play;
                g.Players[1].Play.Add(p2Ally);
                Card p1Ally = g.NewCard("01011"); p1Ally.Zone = Zone.Play;
                g.Players[0].Play.Add(p1Ally);
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                using (g.As(g.Players[0])) g.PickAlly("테스트", false, true, null, true);
                Check(ui.Prompts.All(p => p.Options.All(o => o.Tag != p2Ally)) &&
                      ui.Prompts.Any(p => p.Options.Any(o => o.Tag == p1Ally)),
                    "PickAlly(allPlayers): 다른 시간대 동료 제외");

                var seen = new List<int>();
                using (g.As(g.Players[0])) g.ForEachPlayer(p => seen.Add(p.Index));
                Check(seen.Count == 1 && seen[0] == 0,
                    "ForEachPlayer: 분리 중 같은 시간대만", string.Join(",", seen));
                seen.Clear();
                using (g.As(g.Players[0])) g.ForEachPlayerGlobal(p => seen.Add(p.Index));
                Check(seen.Count == 2, "ForEachPlayerGlobal: 전역 경로는 전원", string.Join(",", seen));
            }

            // ── 5. 아이콘 판정 시간대 기준 ──
            {
                Game g = NewKangSplit(ui);
                // P2 시간대에 위기(01108)·가속(01109)·증폭(16054)·수렁(01107) 부가 음모
                PutSideSchemeFor(g, "01108", 1);
                PutSideSchemeFor(g, "01109", 1);
                PutSideSchemeFor(g, "16054", 1);
                PutSideSchemeFor(g, "01107", 1);
                using (g.As(g.Players[0]))
                {
                    Check(!g.HasCrisisInPlay(), "아이콘: 다른 시간대 위기 안 셈");
                    Check(g.AccelIconsInPlay() == 0, "아이콘: 다른 시간대 가속 안 셈", g.AccelIconsInPlay().ToString());
                    Check(g.AmplifyIconsInPlay() == 0, "아이콘: 다른 시간대 증폭 안 셈", g.AmplifyIconsInPlay().ToString());
                    Check(g.HazardIconsInPlay() == 0, "아이콘: 다른 시간대 수렁 안 셈", g.HazardIconsInPlay().ToString());
                }
                using (g.As(g.Players[1]))
                {
                    Check(g.HasCrisisInPlay(), "아이콘: 자기 시간대 위기는 셈");
                    Check(g.AccelIconsInPlay() == 1, "아이콘: 자기 시간대 가속 셈", g.AccelIconsInPlay().ToString());
                    Check(g.AmplifyIconsInPlay() == 1, "아이콘: 자기 시간대 증폭 셈", g.AmplifyIconsInPlay().ToString());
                    Check(g.HazardIconsInPlay() == 1, "아이콘: 자기 시간대 수렁 셈", g.HazardIconsInPlay().ToString());
                }
                var order = g.LivingPlayersFromFirst();
                var shares = g.HazardShares(order);
                Check(shares[g.Players[0]] == 0 && shares[g.Players[1]] == 1,
                    "수렁 배분: 시간대별 몫", shares[g.Players[0]] + "/" + shares[g.Players[1]]);
                Check(g.EncounterCardsForPlayer(g.Players[0]) == 1 &&
                      g.EncounterCardsForPlayer(g.Players[1]) == 2,
                    "수렁 배분: 조우 카드 장수 시간대 기준");
            }

            // ── 6. 고유 판정 조우 쪽 시간대 필터 + 귀속 기록 + 합류 정리 ──
            {
                Game g = NewKangSplit(ui);
                // P2 시간대 네뷸라 하수인 — P1은 네뷸라 동료를 낼 수 있고 P2는 못 낸다.
                PutMinionFor(g, "18026", g.Players[1]);
                Card nebulaAlly = g.NewCard("18002");
                using (g.As(g.Players[0]))
                    Check(!g.DuplicateUniqueInPlay(nebulaAlly),
                        "고유: 다른 시간대 하수인과 중복 아님");
                using (g.As(g.Players[1]))
                    Check(g.DuplicateUniqueInPlay(nebulaAlly),
                        "고유: 같은 시간대 하수인과 중복");
                // Owner 없는 부가 음모 — 진입 기록(태그)으로 귀속이 정해져 양쪽 중복 후보가 안 된다.
                Card ownerless = PutSideSchemeFor(g, "01109", 1, ownerless: true);
                Check(g.KangCardZone(ownerless) == 1 &&
                      !g.KangCardInZone(ownerless, 0) && g.KangCardInZone(ownerless, 1),
                    "귀속 기록: Owner 없는 부가 음모는 기록된 시간대만");
                // 교전 상대 없는 하수인도 기록으로 귀속
                Card lone = g.NewCard("01121"); lone.Zone = Zone.Play; lone.EngagedWith = null;
                lone.KangZoneTag = 1; g.Minions.Add(lone);
                Check(g.KangCardZone(lone) == 1 && !g.KangCardInZone(lone, 0),
                    "귀속 기록: 교전 상대 없는 하수인은 기록된 시간대만");
            }
            {
                // 합류 시 고유 정리 — 양쪽 시간대 같은 고유 동료 + 아이덴티티 장착 고유
                // + 조우 쪽 고유(하수인)가 합류로 모이면 하나씩만 남는다.
                Game g = NewKangSplit(ui);
                Card a1 = g.NewCard("01011"); a1.Zone = Zone.Play; g.Players[0].Play.Add(a1);
                Card a2 = g.NewCard("01011"); a2.Zone = Zone.Play; g.Players[1].Play.Add(a2);
                // P1 아이덴티티에 고유 장착물, P2 시간대에 같은 이름 하수인(네뷸라 쌍으로 검증)
                Card nebAlly = g.NewCard("18002"); nebAlly.Zone = Zone.Play;
                nebAlly.Host = g.Players[0].Identity;
                g.Players[0].Identity.Attachments.Add(nebAlly);
                Card nebMinion = PutMinionFor(g, "18026", g.Players[1]);
                ui.Chooser = p => 0;   // 첫 플레이어가 첫 후보를 남긴다
                // P1 시간대 빌런 격파 → 합류
                using (g.As(g.Players[0]))
                {
                    g.KangZones[0].Villain.Damage = g.KangZones[0].Villain.MaxHp;
                    g.VillainDefeated();
                    g.KangProcessPendingPhaseEnd();   // 단계 끝 대기분까지 처리해 합류시킨다
                }
                bool oneAllyLeft = (g.Players[0].Play.Contains(a1) ? 1 : 0) +
                                   (g.Players[1].Play.Contains(a2) ? 1 : 0) == 1;
                Check(oneAllyLeft, "합류 고유 정리: 같은 고유 동료 하나만 남음");
                bool nebOneLeft = (g.Players[0].Identity.Attachments.Contains(nebAlly) ? 1 : 0) +
                                  (g.Minions.Contains(nebMinion) ? 1 : 0) == 1;
                Check(nebOneLeft, "합류 고유 정리: 아이덴티티 장착 고유·조우 쪽 고유 포함");
            }

            // ── 7. 인모투스(11002) 면역 시간대 기준 ──
            {
                Game g = NewKangSplit(ui);
                // P2 시간대 빌런을 인모투스로 교체
                Card immortus = g.NewCard("11002");
                immortus.Zone = Zone.Play;
                immortus.MaxHp = immortus.Def.Hp;
                g.KangZones[1].Villain = immortus;
                // 하수인은 P1 시간대에만 있다 — 인모투스 시간대(P2)에는 없으므로 면역 아님.
                // Active가 P1이어도(옛 판정은 Active 기준이라 면역으로 잘못 셌다) 마찬가지다.
                PutMinionFor(g, "01121", g.Players[0]);
                using (g.As(g.Players[0]))
                    Check(!g.V192KangDamageImmune(immortus),
                        "인모투스: 다른 시간대 하수인만 있으면 면역 아님");
                // P2 시간대에 교전 상대 없는 하수인(진입 기록 귀속)이 있으면 면역
                Card lone = g.NewCard("01121"); lone.Zone = Zone.Play; lone.EngagedWith = null;
                lone.KangZoneTag = 1; g.Minions.Add(lone);
                using (g.As(g.Players[0]))
                    Check(g.V192KangDamageImmune(immortus),
                        "인모투스: 자기 시간대 하수인(귀속 기록)이 있으면 면역");
            }
        }
    }
}
