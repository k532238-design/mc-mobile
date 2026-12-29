using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 큰 변경 마지막 2건(2026-12-25).
    /// 1) 라벨 판정 능력 단위화 1차 + 카운터 펀치 경호 외 공격 불가 조건.
    /// 2) 간접 전환 시 방어 보정·방어 모드 카드 비용 복원.
    ///    → 2026-12-29 RRG 정정: ★부스트 27122로 공격이 간접이 돼도 방어 선언은 유지된다.
    ///    방어 보정·방어 모드 카드는 쓴 채로 남고, DEF·방지로 줄고 남은 피해만 간접으로 배정된다.
    /// </summary>
    public static partial class Program
    {
        private static Game LcSetup(StubUi ui)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
            g.Form = Form.Hero; g.RecalcIdentity();
            g.Hand.Clear(); g.Minions.Clear();
            ui.Chooser = p => 0; ui.MultiChooser = null; ui.PayOverride = null;
            return g;
        }

        private static void BigChangeLabelCounterPunch20261225(StubUi ui)
        {
            Section("큰 변경 마지막1 — 라벨 능력 단위화·카운터 펀치 공격 불가 조건 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── 카운터 펀치: 미스티크(32080)가 있으면 빌런 불가, 미스티크 본인은 가능
            foreach (string code in new[] { "01077", "21062", "19014" })
            {
                Game g = LcSetup(ui);
                Card mystique = S2Minion(g, "32080", 10);
                Card cp = CaHand(g, g.Active, code);
                var vsVillain = g.CounterPunchOffers(g.Villain);
                var vsMystique = g.CounterPunchOffers(mystique);
                int villainDmg0 = g.Villain.Damage;
                bool usedBlocked = vsVillain.Count == 1 && vsVillain[0].Use();
                Check(vsVillain.Count == 1 && !vsVillain[0].Available() &&
                      vsMystique.Count == 1 && vsMystique[0].Available() &&
                      !usedBlocked && g.Hand.Contains(cp) && g.Villain.Damage == villainDmg0,
                    "카운터 펀치 " + code + " 미스티크 중 빌런 불가(비용도 안 냄), 미스티크에게는 가능");
            }

            // ── 카운터 펀치: 독기 어린 속삭임(62030) — 서펜트 소사이어티 하수인 불가
            {
                Game g = LcSetup(ui);
                Card side = g.NewCard("62030");
                side.Zone = Zone.Play; side.Threat = 3;
                g.SideSchemes.Add(side);
                Card cotton = S2Minion(g, "62029", 10);   // 코튼마우스 — 서펜트 소사이어티
                Card other = S2Minion(g, "01101", 10);    // 하이드라 용병 — 경호지만 본인은 가능
                CaHand(g, g.Active, "01077");
                var vsCotton = g.CounterPunchOffers(cotton);
                var vsOther = g.CounterPunchOffers(other);
                Check(vsCotton.Count == 1 && !vsCotton[0].Available() &&
                      vsOther.Count == 1 && vsOther[0].Available(),
                    "카운터 펀치 독기 어린 속삭임 — 서펜트 하수인 불가, 다른 하수인은 가능");
            }

            // ── 카운터 펀치: 과거와 대면(49022) — 이번 단계 빌런 불가
            {
                Game g = LcSetup(ui);
                g.W84CannotAttackVillainPlayers.Add(g.Active);
                Card minion = S2Minion(g, "01172", 10);
                CaHand(g, g.Active, "01077");
                Check(!g.CounterPunchOffers(g.Villain)[0].Available() &&
                      g.CounterPunchOffers(minion)[0].Available(),
                    "카운터 펀치 과거와 대면 — 빌런 불가, 하수인은 가능");
            }

            // ── 카운터 펀치: 캉에 대한 두려움(11049)·세바스찬 쇼 재공격 금지·기절 그물
            {
                Game g = LcSetup(ui);
                CaPlay(g, g.Active, "11049");
                CaHand(g, g.Active, "01077");
                Check(!g.CounterPunchOffers(g.Villain)[0].Available(),
                    "카운터 펀치 캉에 대한 두려움 — 빌런 불가");
            }
            {
                Game g = LcSetup(ui);
                Card shaw = S2Minion(g, "49038", 10);
                g.W84ShawAttackedThisPhase.Add(shaw);
                CaHand(g, g.Active, "01077");
                Check(!g.CounterPunchOffers(shaw)[0].Available() &&
                      g.CounterPunchOffers(g.Villain)[0].Available(),
                    "카운터 펀치 세바스찬 쇼 — 이번 단계 재공격 불가");
            }
            {
                Game g = LcSetup(ui);
                S2Attach(g, g.Identity, "50071");   // 기절 그물 — 장착 캐릭터 공격 불가
                CaHand(g, g.Active, "01077");
                Check(!g.CounterPunchOffers(g.Villain)[0].Available(),
                    "카운터 펀치 기절 그물 장착 — 공격 불가");
            }

            // ── 카운터 펀치: 조건 없으면 종전대로 가능하고 능력 라벨이 attack이다
            {
                Game g = LcSetup(ui);
                CaHand(g, g.Active, "01077");
                var offer = g.CounterPunchOffers(g.Villain)[0];
                int dmg0 = g.Villain.Damage;
                bool used = offer.Available() && offer.Use();
                Check(used && g.Villain.Damage == dmg0 + g.HeroAtk &&
                      offer.AbilityAttackLabel == true && offer.AbilityThwartLabel == false &&
                      g.HeroAttackTargetBlockedReason(g.Villain) == null,
                    "카운터 펀치 대조군 — 조건 없으면 사용 가능, 능력 라벨 (attack)");
            }

            // ── 능력 단위 라벨: 이벤트 범위 명시가 카드 단위 판정을 덮는다
            {
                Game g = LcSetup(ui);
                Card solar = g.NewCard("26008");   // 태양 광선 — Attack·Thwart 양쪽 인쇄
                g.ResolvingEventCard = solar;
                bool cardLevel = g.CurrentEventAbilityIsAttack && g.CurrentEventAbilityIsThwart;
                bool thwartSide, attackSide, restored;
                using (g.EventAbilityLabelScope(attack: false, thwart: true))
                    thwartSide = !g.CurrentEventAbilityIsAttack && g.CurrentEventAbilityIsThwart;
                using (g.EventAbilityLabelScope(attack: true, thwart: false))
                    attackSide = g.CurrentEventAbilityIsAttack && !g.CurrentEventAbilityIsThwart;
                restored = g.CurrentEventAbilityIsAttack && g.CurrentEventAbilityIsThwart;
                g.ResolvingEventCard = null;
                Check(cardLevel && thwartSide && attackSide && restored &&
                      !g.CurrentEventAbilityIsAttack && !g.CurrentEventAbilityIsThwart,
                    "능력 단위 라벨 — 태양 광선 면별 명시가 카드 단위를 덮고 범위 밖에서 복원");
            }

            // ── 능력 단위 라벨: 비이벤트 능력 범위 명시(에너지 채널 충전/방출 구조)
            {
                Game g = LcSetup(ui);
                Card channel = CaPlay(g, g.Active, "01018");   // 에너지 채널
                bool cardLevel, charge, release;
                using (g.EffectScope(channel)) cardLevel = g.CurrentAbilityIsAttack;
                using (g.EffectScope(channel, attackLabel: false, thwartLabel: false))
                    charge = !g.CurrentAbilityIsAttack && !g.CurrentAbilityIsThwart;
                using (g.EffectScope(channel, attackLabel: true, thwartLabel: false))
                    release = g.CurrentAbilityIsAttack && !g.CurrentAbilityIsThwart;
                Check(cardLevel && charge && release,
                    "능력 단위 라벨 — 에너지 채널 충전은 라벨 없음, 방출만 (attack)");
            }

            // ── 능력 단위 라벨: 명시 없는 카드는 종전 카드 단위 판정 그대로
            {
                Game g = LcSetup(ui);
                Card sky = CaPlay(g, g.Active, "27055");   // 스카이 디스트로이어 — 라벨 없음
                bool none;
                using (g.EffectScope(sky)) none = !g.CurrentAbilityIsAttack && !g.CurrentAbilityIsThwart;
                Card ev = g.NewCard("01077");
                g.ResolvingEventCard = ev;
                bool evAttack = g.CurrentEventAbilityIsAttack && !g.CurrentEventAbilityIsThwart;
                g.ResolvingEventCard = null;
                Check(none && evAttack,
                    "능력 단위 라벨 대조군 — 명시 없으면 카드 단위 판정 유지");
            }
        }
        // 방어 모드·보정 offer·간접 배정 대상만 고르는 선택기.
        private static Func<ChoicePrompt, int> LcChooser(string defenseTag, string offerLabel, Card assignTo)
        {
            return p =>
            {
                if (p.Mode == ChoiceMode.Defense)
                {
                    int i = p.Options.FindIndex(o => (o.Tag as string) == defenseTag && o.Enabled);
                    if (i >= 0) return i;
                }
                if (offerLabel != null)
                {
                    int i = p.Options.FindIndex(o => o.Enabled && o.Label.Contains(offerLabel));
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

        private static void BigChangeIndirectRestore20261225(StubUi ui)
        {
            Section("큰 변경 마지막2 — 간접 전환 시 방어 유지·남은 피해만 간접 (2026-12-29 RRG 정정)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;

            // ── 코스믹 플라이트(01017): 방어 유지 — 방지 3은 그대로 적용, 남은 2점만 간접 배정, 카드는 버려진 채 남는다
            {
                Game g = I13Game(ui, 62501);
                Card flight = CaPlay(g, g.Active, "01017");
                I13StackBoost(g, "27122");
                int dmg0 = g.Identity.Damage;
                ui.Chooser = LcChooser("flight", null, g.Identity);
                g.VillainAttacks("테스트");
                Check(g.Discard.Contains(flight) && !g.Play.Contains(flight),
                    "간접 전환: 코스믹 플라이트는 쓴 채로 남는다(되돌리지 않는다)");
                Check(g.Identity.Damage == dmg0 + 2,
                    "간접 전환: 코스믹 플라이트 방지 3 후 남은 간접 피해 2점만 배정된다",
                    "damage=" + g.Identity.Damage);
            }

            // ── 대조군: 전환 없는 부스트면 코스믹 플라이트는 버려진 채 남는다
            {
                Game g = I13Game(ui, 62502);
                Card flight = CaPlay(g, g.Active, "01017");
                I13StackBoost(g, "01153");   // 부스트 1
                ui.Chooser = LcChooser("flight", null, g.Identity);
                g.VillainAttacks("테스트");
                Check(g.Discard.Contains(flight) && !g.Play.Contains(flight),
                    "대조군: 전환이 없으면 코스믹 플라이트는 소모된 채 남는다");
            }

            // ── 뻔뻔한 방어(32178): 방어 유지 — 피해 3 방지·빌런에게 피해 3 그대로, 남은 2점만 간접. 카드·결제는 소모된 채 남는다
            {
                Game g = I13Game(ui, 62503);
                Card brazen = CaPlay(g, g.Active, "32178");
                Card res = I13Hand(g, g.Active, "01088");
                I13StackBoost(g, "27122");
                int villainDmg0 = g.Villain.Damage, dmg0 = g.Identity.Damage;
                ui.Chooser = LcChooser("w6brazen", null, g.Identity);
                g.VillainAttacks("테스트");
                Check(!g.Play.Contains(brazen) && !g.Hand.Contains(res),
                    "간접 전환: 뻔뻔한 방어 카드·결제 자원은 소모된 채 남는다(되돌리지 않는다)");
                Check(g.Villain.Damage == villainDmg0 + 3 && g.Identity.Damage == dmg0 + 2,
                    "간접 전환: 뻔뻔한 방어로 피해 3 방지·반격 3 그대로, 남은 간접 2점만 배정된다",
                    $"villain={g.Villain.Damage} hero={g.Identity.Damage}");
            }

            // ── 하루 종일(56047): 방어 유지 — 소진 없이 방어, 기본 방어(DEF 2)로 줄고 남은 3점만 간접. 카드·결제는 소모
            {
                Game g = I13Game(ui, 62504);
                Card allDay = I13Hand(g, g.Active, "56047");
                Card res = I13Hand(g, g.Active, "01088");
                I13StackBoost(g, "27122");
                int dmg0 = g.Identity.Damage;
                ui.Chooser = LcChooser("w101allday", null, g.Identity);
                g.VillainAttacks("테스트");
                Check(!g.Hand.Contains(allDay) && !g.Hand.Contains(res) &&
                      g.Identity.Damage == dmg0 + 3 && !g.Identity.Exhausted,
                    "간접 전환: 하루 종일은 소진 없이 방어 유지(DEF 2 차감 → 남은 간접 3점), 카드·결제는 소모 유지",
                    $"damage={g.Identity.Damage}");
            }

            // ── 최선의 방어…(25020): 카드 복원(비용 0)
            {
                Game g = I13Game(ui, 62505);
                Card best = I13Hand(g, g.Active, "25020");
                I13StackBoost(g, "27122");
                int dmg0 = g.Identity.Damage;
                ui.Chooser = LcChooser("bestdefense", "최선의 방어", g.Identity);
                g.VillainAttacks("테스트");
                Check(g.Hand.Contains(best) && g.Identity.Damage == dmg0 + 5 &&
                      !g.Identity.Exhausted,
                    "간접 전환: 최선의 방어… 카드가 손으로 복원된다",
                    $"damage={g.Identity.Damage}");
            }

            // ── 방어 보정: 스피드 메탈 합금(31012) — 소진 유지 + 방어 +2 적용 → DEF 2+2=4, 남은 간접 1
            {
                Game g = I13Game(ui, 62506);
                Card alloy = CaPlay(g, g.Active, "31012");
                I13StackBoost(g, "27122");
                int dmg0 = g.Identity.Damage;
                ui.Chooser = LcChooser("hero", "스피드 메탈 합금", g.Identity);
                g.VillainAttacks("테스트");
                Check(alloy.Exhausted && g.Identity.Damage == dmg0 + 1,
                    "간접 전환: 스피드 메탈 합금은 소진 유지(+2 방어 적용) → 남은 간접 1점",
                    $"damage={g.Identity.Damage}");
            }

            // ── 방어 보정: 유도 스킬(38014) — 카운터 소모 유지(0이면 버림), 공격 -2 적용(5→3), DEF 2 차감 → 남은 간접 1
            {
                Game g = I13Game(ui, 62507);
                Card judo = CaPlay(g, g.Active, "38014");
                judo.Counters = 1;
                I13StackBoost(g, "27122");
                int dmg0 = g.Identity.Damage;
                ui.Chooser = LcChooser("hero", "유도 스킬", g.Identity);
                g.VillainAttacks("테스트");
                Check(g.Discard.Contains(judo) && judo.Counters == 0 &&
                      g.Identity.Damage == dmg0 + 1,
                    "간접 전환: 유도 스킬 카운터는 소모 유지(-2 공격, 0이면 버림) → 남은 간접 1점",
                    $"counters={judo.Counters} damage={g.Identity.Damage}");
            }

            // ── 방어 보정: 오늘은 안 돼!(38016) — 소모 유지, 방어 +2 적용 → DEF 2+2=4, 남은 1 받아 위협 제거 후속 없음
            {
                Game g = I13Game(ui, 62508);
                Card notToday = I13Hand(g, g.Active, "38016");
                Card res = I13Hand(g, g.Active, "01088");
                g.Threat = 5;
                I13StackBoost(g, "27122");
                int dmg0 = g.Identity.Damage;
                ui.Chooser = LcChooser("hero", "오늘은 안 돼", g.Identity);
                g.VillainAttacks("테스트");
                Check(!g.Hand.Contains(notToday) && !g.Hand.Contains(res) &&
                      g.Identity.Damage == dmg0 + 1 && g.Threat == 5,
                    "간접 전환: 오늘은 안 돼! 카드·결제는 소모 유지(+2 방어), 피해를 받아 위협 제거 후속 없음",
                    $"damage={g.Identity.Damage} threat={g.Threat}");
            }

            // ── 방어 보정 대조군: 전환 없으면 스피드 메탈 소진 유지
            {
                Game g = I13Game(ui, 62509);
                Card alloy = CaPlay(g, g.Active, "31012");
                I13StackBoost(g, "01153");
                ui.Chooser = LcChooser("hero", "스피드 메탈 합금", g.Identity);
                g.VillainAttacks("테스트");
                Check(alloy.Exhausted,
                    "대조군: 전환이 없으면 스피드 메탈 합금 소진이 유지된다");
            }
        }

    }
}
