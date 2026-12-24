using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간14 재검수 구멍 묶음 C 킵 수정(2026-12-24) 회귀 테스트.
    /// 1) 피해 출처 판정(16029a·16032, 같은 판정의 발키리 죽음의 빛 포함)
    /// 2) 식물군과 동물군(16020) 장착물 포함 후보 3) 배터리 팩(16034) 장착물 포함
    /// 4) 입자 포·권총·발사기 대상 확정 후 비용 5) 후속타(16045) 전 플레이어
    /// 6) 스타호크(16012) 최종 피해량 판정.
    /// </summary>
    public static partial class Program
    {
        private static Card R14CPlay(Game g, string code, PlayerState owner = null)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            (owner ?? g.Active).Play.Add(c);
            return c;
        }

        private static Card R14CMinion(Game g, string code, int hp, PlayerState engaged = null)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play; m.MaxHp = hp; m.Damage = 0;
            m.EngagedWith = engaged ?? g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card R14CAttach(Game g, string code, Card host, PlayerState owner)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Host = host;
            c.Owner = owner;
            host.Attachments.Add(c);
            return c;
        }

        private static void CoreAuditSection14CVerify20261224(StubUi ui)
        {
            Section("전수조사 구간14 재검수 구멍 묶음C 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 1a) 동료 능력 피해 — 로켓 턴이어도 닉 퓨리(01084) 등장 피해는
            //     "죽였어!"·쾌재 모두 발동하지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                g.Identity.Damage = 3;
                g.GmwSchadenfreude = true;
                Card m = R14CMinion(g, "01121", 2);
                Card nick = GiveCard(g, "01084");
                int hand = g.Hand.Count;
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "닉 퓨리") return 2;   // 적 하나에게 피해 4
                    int i = p.Options.FindIndex(o => o.Tag == m);
                    if (i >= 0) return i;
                    return p.Title == "죽였어!" ? 0 : (p.Cancelable ? -1 : 0);
                };
                g.PlayCardFree(nick);
                Check(!g.Minions.Contains(m), "16029a/16032: 닉 퓨리 피해로 하수인 격파 자체는 실행");
                Check(!ui.Prompts.Any(p => p.Title == "죽였어!") && g.Hand.Count == hand - 1,
                    "16029a: 동료 능력 초과 피해에는 드로우 없음",
                    "hand " + hand + "→" + g.Hand.Count);
                Check(g.Identity.Damage == 3, "16032: 동료 능력 피해에는 치료 없음",
                    g.Identity.Damage.ToString());
            }

            // 1b) 다른 플레이어 턴 로켓 조종 업그레이드 피해 — Active가 로켓이
            //     아니어도 "죽였어!"·쾌재가 발동한다. 남의 업그레이드는 발동하지 않는다.
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "rocket");
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                g.Minions.Clear();
                p2.Identity.Damage = 3;
                g.GmwSchadenfreude = true;
                Card rocketPistol = R14CPlay(g, "16038", p2);
                Card otherPistol = R14CPlay(g, "16038", p1);
                int hand2 = p2.Hand.Count;
                ui.Chooser = p => p.Title == "죽였어!" ? 0 : (p.Cancelable ? -1 : 0);
                Card m1 = R14CMinion(g, "01121", 2, p1);
                using (g.As(p1)) using (g.EffectScope(otherPistol)) g.DealDamage(m1, 5, false, "남의 권총 테스트");
                Check(p2.Hand.Count == hand2 && p2.Identity.Damage == 3,
                    "16029a/16032: 다른 플레이어 조종 업그레이드 피해에는 미발동",
                    "hand=" + p2.Hand.Count + " dmg=" + p2.Identity.Damage);
                Card m2 = R14CMinion(g, "01121", 2, p2);
                using (g.As(p1)) using (g.EffectScope(rocketPistol)) g.DealDamage(m2, 5, false, "로켓 권총 테스트");
                Check(p2.Hand.Count == hand2 + 1, "16029a: 다른 플레이어 턴 로켓 조종 업그레이드 초과 피해에 드로우",
                    hand2 + "→" + p2.Hand.Count);
                Check(p2.Identity.Damage == 1, "16032: 다른 플레이어 턴 로켓 조종 업그레이드 피해에 치료 2",
                    p2.Identity.Damage.ToString());
            }

            // 1c) 같은 출처 판정 — 발키리 죽음의 빛(25002): 조종 업그레이드 피해로
            //     격파하면 준비되고, 동료 능력 피해로 격파하면 준비되지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie", 24);
                g.Form = Form.Hero; g.Minions.Clear();
                Card upgrade = R14CPlay(g, "16038");
                Card ally = R14CPlay(g, "01084");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card foe1 = R14CMinion(g, "01182", 2);
                Card dg1 = R14CAttach(g, "25002", foe1, g.Active);
                g.Identity.Exhausted = true;
                using (g.EffectScope(ally)) g.DealDamage(foe1, 5, false, "동료 능력 테스트");
                Check(!g.Minions.Contains(foe1) && g.Identity.Exhausted && g.SetAside.Contains(dg1),
                    "25002: 동료 능력 격파는 준비 없이 따로 놓기만");
                Card foe2 = R14CMinion(g, "01182", 2);
                R14CAttach(g, "25002", foe2, g.Active);
                g.Identity.Exhausted = true;
                using (g.EffectScope(upgrade)) g.DealDamage(foe2, 5, false, "조종 업그레이드 테스트");
                Check(!g.Minions.Contains(foe2) && !g.Identity.Exhausted,
                    "25002: 조종 업그레이드 피해 격파는 발키리 준비");
            }

            // 2a) 식물군과 동물군 — 로켓이 동료로만 있고 로켓 업그레이드가
            //     동료에게 장착돼 있어도 후보가 된다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                Card rocketAlly = R14CPlay(g, "16019");
                Card grootAlly = R14CPlay(g, "16047");
                Card pistol = R14CAttach(g, "16038", grootAlly, g.Active);
                pistol.Counters = 0; pistol.Exhausted = true;
                Card ev = GiveCard(g, "16020");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == pistol);
                    if (i >= 0) return i;
                    return p.Title == "동식물" ? 1 : (p.Cancelable ? -1 : 0);
                };
                g.PlayCardFree(ev);
                Check(pistol.Counters == 2 && !pistol.Exhausted,
                    "16020: 로켓 동료만 있어도 장착된 로켓 업그레이드에 충전 2+준비",
                    "counters=" + pistol.Counters + " exh=" + pistol.Exhausted);
                Check(g.Play.Contains(rocketAlly), "16020: 로켓 동료는 그대로 플레이에 있음");
            }

            // 2b) 식물군과 동물군 — 로켓 플레이어가 있어도 장착된 업그레이드가 후보.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                R14CPlay(g, "16047");   // 그루트 동료
                Card ally = R14CPlay(g, "01084");
                Card battery = R14CAttach(g, "16034", ally, g.Active);
                battery.Counters = 0; battery.Exhausted = true;
                Card ev = GiveCard(g, "16020");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == battery);
                    if (i >= 0) return i;
                    return p.Title == "동식물" ? 1 : (p.Cancelable ? -1 : 0);
                };
                g.PlayCardFree(ev);
                Check(battery.Counters == 2 && !battery.Exhausted,
                    "16020: 장착된 로켓 업그레이드에 충전 2+준비",
                    "counters=" + battery.Counters + " exh=" + battery.Exhausted);
            }

            // 3) 배터리 팩 — 장착된 [[기술]] 업그레이드로 충전 이동.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card battery = R14CPlay(g, "16034");
                battery.Counters = 2;
                Card ally = R14CPlay(g, "01084");
                Card pistol = R14CAttach(g, "16038", ally, g.Active);
                pistol.Counters = 0;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == pistol);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.ActivateCard(battery);
                Check(battery.Exhausted && battery.Counters == 1 && pistol.Counters == 1,
                    "16034: 장착된 기술 업그레이드로 충전 1 이동",
                    "battery=" + battery.Counters + " pistol=" + pistol.Counters);
            }

            // 4a) 입자 포 — 기절 + 유효 대상 없음(11049로 빌런 후보 제외, 하수인 없음):
            //     소진·충전·기절 제거가 일어나지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                R14CPlay(g, "11049");
                Card cannon = R14CPlay(g, "16036");
                cannon.Counters = 2;
                g.Identity.Status |= Status.Stunned;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ActivateCard(cannon);
                Check(!cannon.Exhausted && cannon.Counters == 2 && g.Identity.Stunned,
                    "16036: 기절+대상 없으면 비용·기절 제거 없음",
                    "exh=" + cannon.Exhausted + " counters=" + cannon.Counters + " stunned=" + g.Identity.Stunned);
            }

            // 4b) 입자 포 — 기절 + 대상 확정 뒤에야 비용을 내고 기절만 제거.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                Card cannon = R14CPlay(g, "16036");
                cannon.Counters = 2;
                Card m = R14CMinion(g, "01121", 5);
                g.Identity.Status |= Status.Stunned;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == m);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.ActivateCard(cannon);
                Check(cannon.Exhausted && cannon.Counters == 1 && !g.Identity.Stunned && m.Damage == 0,
                    "16036: 기절+대상 확정 시 비용 지불·기절 제거·피해 없음",
                    "exh=" + cannon.Exhausted + " counters=" + cannon.Counters + " dmg=" + m.Damage);
            }

            // 4c) 로켓의 권총 — 기절 + 대상 선택 취소: 비용·기절 제거 없음.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                Card pistol = R14CPlay(g, "16038");
                pistol.Counters = 3;
                R14CMinion(g, "01121", 5);
                g.Identity.Status |= Status.Stunned;
                ui.Chooser = p => -1;
                g.ActivateCard(pistol);
                Check(!pistol.Exhausted && pistol.Counters == 3 && g.Identity.Stunned,
                    "16038: 기절+대상 취소 시 비용·기절 제거 없음",
                    "exh=" + pistol.Exhausted + " counters=" + pistol.Counters + " stunned=" + g.Identity.Stunned);
            }

            // 4d) 로켓 발사기 — 다중 빌런 대상 선택 취소 시 비용 소모 없음.
            {
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "rocket");
                g.Form = Form.Hero;
                Card launcher = R14CPlay(g, "16037");
                launcher.Counters = 2;
                ui.Chooser = p => p.Title == "로켓 발사기 — 대상 빌런" ? -1 : (p.Cancelable ? -1 : 0);
                g.ActivateCard(launcher);
                Check(!launcher.Exhausted && launcher.Counters == 2,
                    "16037: 다중 빌런 대상 취소 시 비용 소모 없음",
                    "exh=" + launcher.Exhausted + " counters=" + launcher.Counters);
            }

            // 4e) 로켓 발사기 — 대상 플레이어 선택 취소 시 비용 소모 없음.
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket", "spider-man");
                g.Players[0].Form = Form.Hero; g.Players[1].Form = Form.Hero;
                g.Minions.Clear();
                Card launcher = R14CPlay(g, "16037", g.Players[0]);
                launcher.Counters = 2;
                ui.Chooser = p => -1;
                using (g.As(g.Players[0])) g.ActivateCard(launcher);
                Check(!launcher.Exhausted && launcher.Counters == 2,
                    "16037: 대상 플레이어 취소 시 비용 소모 없음",
                    "exh=" + launcher.Exhausted + " counters=" + launcher.Counters);
            }

            // 5) 후속타 — 전 플레이어 후속타 중 공격자가 조종자인 히어로인 것만 제시.
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "rocket");
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                g.Minions.Clear();
                R14CPlay(g, "16045", p1);
                R14CPlay(g, "16045", p2);
                ui.Chooser = p => p.Title == "후속타" ? 0 : (p.Cancelable ? -1 : 0);
                // Active는 p1인데 공격자는 p2 히어로 — p2 후속타만 열린다.
                Card m1 = R14CMinion(g, "01121", 2, p2);
                ui.Prompts.Clear();
                using (g.As(p1)) g.StrikeAndRetaliate(p2.Identity, m1, 6, "테스트 공격", true);
                Check(ui.Prompts.Count(p => p.Title == "후속타") == 1 &&
                      g.LastStrikePostPreventionAmount == 7,
                    "16045: 다른 플레이어 턴에도 공격자 조종 후속타만 제시(+1)",
                    "prompts=" + ui.Prompts.Count(p => p.Title == "후속타") +
                    " amount=" + g.LastStrikePostPreventionAmount);
                // 공격자가 p1 히어로면 p1 후속타만 열린다(남의 후속타 미제시).
                Card m2 = R14CMinion(g, "01121", 2, p1);
                ui.Prompts.Clear();
                using (g.As(p1)) g.StrikeAndRetaliate(p1.Identity, m2, 6, "테스트 공격", true);
                Check(ui.Prompts.Count(p => p.Title == "후속타") == 1 &&
                      g.LastStrikePostPreventionAmount == 7,
                    "16045: 남의 후속타는 제시하지 않음",
                    "prompts=" + ui.Prompts.Count(p => p.Title == "후속타") +
                    " amount=" + g.LastStrikePostPreventionAmount);
            }

            // 6a) 스타호크 — 조정(마법 방패 방지 3)으로 최종 피해가 남은 체력과
            //     정확히 같아지면 손으로 되돌아간다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card star = R14CPlay(g, "16012");
                star.MaxHp = 3; star.Damage = 1;   // 남은 체력 2
                R14CPlay(g, "15008");              // 마법 방패
                ui.Prompts.Clear();
                ui.Chooser = p => (p.Title == "마법 방패" || p.Title == "스타호크") ? 0 : (p.Cancelable ? -1 : 0);
                g.DealDamage(star, 5, false, "테스트 피해");
                Check(ui.Prompts.Any(p => p.Title == "스타호크") && g.Hand.Contains(star) && !g.Play.Contains(star),
                    "16012: 조정 후 최종 피해 2=남은 체력이면 손으로 복귀");
            }

            // 6b) 스타호크 — 처음엔 정확히 같아도 조정으로 달라지면 되돌아가지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card star = R14CPlay(g, "16012");
                star.MaxHp = 3; star.Damage = 1;   // 남은 체력 2
                R14CPlay(g, "15008");              // 마법 방패 — 피해 2를 전부 방지
                ui.Prompts.Clear();
                ui.Chooser = p => (p.Title == "마법 방패" || p.Title == "스타호크") ? 0 : (p.Cancelable ? -1 : 0);
                g.DealDamage(star, 2, false, "테스트 피해");
                Check(!ui.Prompts.Any(p => p.Title == "스타호크") && g.Play.Contains(star) && star.Damage == 1,
                    "16012: 조정으로 최종 피해가 달라지면 복귀 없음",
                    "damage=" + star.Damage);
            }
        }
    }
}
