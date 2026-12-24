using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간14 재검수 잔여 2건 킵 수정(2026-12-24) 회귀 테스트.
    /// 1) 재장전(16031): 장착물 포함 조종 [[기술]] 업그레이드 전부 준비
    ///    (TryReady 공용 경로 · 본문 무효 제외 · 다른 플레이어 조종 제외).
    /// 2) 스타호크(16012): 결과 피해(ConsequentialDamage) 경로에서도
    ///    최종 피해량이 남은 체력과 정확히 같을 때 손으로 되돌리는 난입 제시.
    /// </summary>
    public static partial class Program
    {
        private static Card R14RPlay(Game g, string code, PlayerState owner = null)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            c.Owner = owner ?? g.Active;
            (owner ?? g.Active).Play.Add(c);
            return c;
        }

        private static Card R14RAttach(Game g, string code, Card host, PlayerState owner)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Host = host;
            c.Owner = owner;
            host.Attachments.Add(c);
            return c;
        }

        private static void CoreAuditSection14ResidualKeep20261224(StubUi ui)
        {
            Section("전수조사 구간14 재검수 잔여 2건 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 1) 재장전 — Play의 기술 + 동료/아이덴티티/다른 플레이어 캐릭터에
            //    장착된 조종 기술 전부 준비. 남의 기술·본문 무효·비기술·
            //    준비 차단(TryReady) 대상은 소진 유지.
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket", "spider-man");
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                g.Minions.Clear(); p1.Play.Clear(); p2.Play.Clear();

                Card cannon = R14RPlay(g, "16036", p1);                 // Play 기술
                cannon.Exhausted = true;
                Card ally1 = R14RPlay(g, "01084", p1);
                Card pistol = R14RAttach(g, "16038", ally1, p1);        // 동료 장착 기술
                pistol.Exhausted = true;
                Card boots = R14RAttach(g, "16039", p1.Identity, p1);   // 아이덴티티 장착 기술
                boots.Exhausted = true;
                Card ally2 = R14RPlay(g, "01084", p2);
                Card launcher = R14RAttach(g, "16037", ally2, p1);      // 남의 동료에 붙었지만 조종은 p1
                launcher.Exhausted = true;

                Card otherTech = R14RPlay(g, "16036", p2);              // 다른 플레이어 조종 기술
                otherTech.Exhausted = true;
                Card blankedTech = R14RPlay(g, "16034", p1);            // 본문 무효 기술
                blankedTech.Exhausted = true;
                g.VivianBlankedCards.Add(blankedTech);
                Card nonTech = R14RPlay(g, "01057", p1);                // 비기술 업그레이드
                nonTech.Exhausted = true;
                Card blockedTech = R14RPlay(g, "16034", p1);            // 준비 차단 장착물(21158)
                blockedTech.Exhausted = true;
                R14RAttach(g, "21158", blockedTech, null);

                Card ev = GiveCard(g, "16031");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCardFree(ev);

                Check(!cannon.Exhausted && !pistol.Exhausted && !boots.Exhausted && !launcher.Exhausted,
                    "16031: 장착물 포함 조종 기술 업그레이드 전부 준비",
                    "cannon=" + cannon.Exhausted + " pistol=" + pistol.Exhausted +
                    " boots=" + boots.Exhausted + " launcher=" + launcher.Exhausted);
                Check(otherTech.Exhausted && nonTech.Exhausted,
                    "16031: 다른 플레이어 조종 기술·비기술 업그레이드는 준비 안 됨");
                Check(blankedTech.Exhausted && blockedTech.Exhausted,
                    "16031: 본문 무효 기술 제외 · 준비 차단은 TryReady 경로로 막힘",
                    "blanked=" + blankedTech.Exhausted + " blocked=" + blockedTech.Exhausted);
            }

            // 2a) 스타호크 결과 피해 — 남은 체력과 정확히 같으면 난입 제시, 수락 시 손으로.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card star = R14RPlay(g, "16012");
                star.MaxHp = 3; star.Damage = 1;   // 남은 체력 2
                Card attach = R14RAttach(g, "01057", star, g.Active);
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "스타호크" ? 0 : (p.Cancelable ? -1 : 0);
                g.ConsequentialDamage(star, 2, "공격");
                Check(ui.Prompts.Any(p => p.Title == "스타호크") && g.Hand.Contains(star) && !g.Play.Contains(star),
                    "16012: 결과 피해가 남은 체력과 정확히 같으면 손으로 복귀");
                Check(g.Discard.Contains(attach),
                    "16012: 결과 피해 복귀 시 장착물은 버린 더미로");
            }

            // 2b) 스타호크 결과 피해 — 난입 거절하면 그대로 격파된다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card star = R14RPlay(g, "16012");
                star.MaxHp = 3; star.Damage = 1;
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "스타호크" ? 1 : (p.Cancelable ? -1 : 0);
                g.ConsequentialDamage(star, 2, "공격");
                Check(ui.Prompts.Any(p => p.Title == "스타호크") && !g.Hand.Contains(star) &&
                      !g.Play.Contains(star) && g.Discard.Contains(star),
                    "16012: 결과 피해 난입 거절 시 격파");
            }

            // 2c) 스타호크 결과 피해 — 남은 체력을 넘으면(정확히 같지 않으면) 제시 없음.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card star = R14RPlay(g, "16012");
                star.MaxHp = 3; star.Damage = 1;   // 남은 체력 2, 결과 피해 3
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "스타호크" ? 0 : (p.Cancelable ? -1 : 0);
                g.ConsequentialDamage(star, 3, "공격");
                Check(!ui.Prompts.Any(p => p.Title == "스타호크") && g.Discard.Contains(star),
                    "16012: 결과 피해가 남은 체력을 넘으면 복귀 없음");
            }

            // 2d) 스타호크 결과 피해 — 윙맨 방지로 최종 피해가 정확히 같아지면 제시.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card star = R14RPlay(g, "16012");
                star.MaxHp = 3; star.Damage = 1;   // 남은 체력 2, 결과 피해 3 → 윙맨 -1 = 2
                Card wingHost = R14RPlay(g, "16012");   // 다른 [[비행]] 동료
                R14RAttach(g, "53024", wingHost, g.Active);
                ui.Prompts.Clear();
                ui.Chooser = p => (p.Title == "윙맨" || p.Title == "스타호크") ? 0 : (p.Cancelable ? -1 : 0);
                g.ConsequentialDamage(star, 3, "공격");
                Check(ui.Prompts.Any(p => p.Title == "윙맨") && wingHost.Exhausted &&
                      ui.Prompts.Any(p => p.Title == "스타호크") && g.Hand.Contains(star),
                    "16012: 윙맨 방지 후 최종 결과 피해가 정확히 같으면 손으로 복귀");
            }

            // 2e) 스타호크 결과 피해 — 강인함이 막으면 최종 피해 0이라 제시 없음.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card star = R14RPlay(g, "16012");
                star.MaxHp = 3; star.Damage = 1;
                star.Status |= Status.Tough;
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "스타호크" ? 0 : (p.Cancelable ? -1 : 0);
                g.ConsequentialDamage(star, 2, "공격");
                Check(!ui.Prompts.Any(p => p.Title == "스타호크") && g.Play.Contains(star) &&
                      star.Damage == 1 && !star.Tough,
                    "16012: 강인함이 결과 피해를 막으면 복귀 제시 없음",
                    "damage=" + star.Damage + " tough=" + star.Tough);
            }
        }
    }
}
