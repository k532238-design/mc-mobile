using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// 코어(기본 세트) **플레이어 카드** 잔여분 핸들러 — `PlayerActions.cs` 의 옛 switch 를 옮긴 것이다.
    ///
    ///  · `ResolveEvent` 의 switch : 01053 거침없는 돌진 · 01069 준비하라 · 01070 선두 지휘 · 01071 메이크 더 콜
    ///  · `OnAllyEnter` 의 switch : 01084 닉 퓨리
    ///  · `ActivateCardCore` 의 switch : 01093 불굴의 의지 · 01068 비전
    ///
    /// 본문은 **글자 그대로** 옮겼다(로그 문구·호출 순서·연출 불변).
    /// 카드 골든 765/765 · 영웅 골든 1,236/1,236 으로 확인한다.
    /// </summary>
    public static class CorePlayerHandlers
    {
    }

    /// <summary>01053 — 거침없는 돌진 — 하수인에게 피해 5, 육체 자원을 냈으면 압살.</summary>
    [CardHandler("01053", Trigger = CardTrigger.Event)]
    public sealed class CoreEvent_01053 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = g.PickEnemy("공격 대상", false, true);
            if (target == null) { g.Say("대상이 없어 효과가 사라집니다."); return; }
            bool physical = pay != null && pay.HasType("physical");
            g.Ui.Animate(AnimKind.HeroStrike, target.Uid, "5");
            g.Ui.Pause(280);
            int hpLeft = target.MaxHp - target.Damage;
            int real = Math.Min(5, Math.Max(0, hpLeft));
            g.StrikeAndRetaliate(g.Identity, target, 5, "거침없는 돌진" + (physical ? " (압살)" : ""), true);
            // 코어 재검사 — 압살 초과 피해는 하수인이 실제로 격파됐을 때만 이전한다.
            // 강인함으로 피해가 방지돼 살아남으면 초과 피해도 없다(RRG Overkill).
            if (physical && real < 5 && target != g.Villain && g.Villain != null && !g.GameEnded
                && !g.Minions.Contains(target))
            {
                int excess = 5 - real;
                g.Say($"압살: 초과 피해 {excess}점이 {g.Villain.Name}에게");
                g.Ui.Pause(200);
                // 코어 검수 A — 압살 초과 피해는 공격이 아니므로 보복·공격 반응 없이 DealDamage 직행.
                g.DealDamage(g.Villain, excess, false, "거침없는 돌진 (압살)");
            }
        }
    }

    /// <summary>01069 — 준비하라 — 소진된 동료 하나를 준비시킨다.</summary>
    [CardHandler("01069", Trigger = CardTrigger.Event)]
    public sealed class CoreEvent_01069 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 코어 재검사 — 원문은 "Ready an ally"라 다른 플레이어의 동료도 준비시킬 수 있다.
            var allies = g.AllPlay.Where(c => c.Def.Kind == CardType.Ally && c.Exhausted).ToList();
            if (allies.Count == 0) { g.Say("준비시킬 동료가 없습니다."); return; }
            Card target = g.PickCharacter("준비시킬 동료", allies);
            if (target != null)
            {
                rt.TryReady(target, "준비");
                g.Say($"{target.Name} 준비!");
                g.Ui.Animate(AnimKind.Banner, null, "준비!");
            }
        }
    }

    /// <summary>01070 — 선두 지휘 — 이번 페이즈 저지 +1, 공격 +1.</summary>
    [CardHandler("01070", Trigger = CardTrigger.Event)]
    public sealed class CoreEvent_01070 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.PlayerCount > 1)
            {
                // v2.0 Phase 3 (4.3 G) — 고른 플레이어의 캐릭터가 저지 +1, 공격 +1.
                PlayerState tgt = g.ChooseOnePlayer("선두 지휘 — 대상 플레이어",
                    "그 플레이어가 조종하는 각 캐릭터가 이번 페이즈가 끝날 때까지 저지 +1, 공격 +1을 받습니다.");
                if (tgt == null) tgt = g.Active;
                tgt.LeadFromTheFront++;   // 중첩 가능(보정 누적)
                g.Say($"선두 지휘: {tgt.Label}의 캐릭터들이 이번 페이즈 저지 +1, 공격 +1");
            }
            else
            {
                g.LeadFromTheFront++;
                g.Say("선두 지휘: 이번 페이즈 동안 당신의 캐릭터들이 저지 +1, 공격 +1");
            }
            g.Ui.Animate(AnimKind.Banner, null, "선두 지휘!");
        }
    }

    /// <summary>01071 — 메이크 더 콜 — 버린 더미에서 동료를 되살린다.</summary>
    [CardHandler("01071", Trigger = CardTrigger.Event)]
    public sealed class CoreEvent_01071 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.ResolveMakeTheCall(card.Def.Code);
        }
    }

    /// <summary>01084 — 닉 퓨리 — 위협 2 제거 / 카드 3장 / 피해 4 중 하나.</summary>
    [CardHandler("01084", Trigger = CardTrigger.AllyEnter)]
    public sealed class CoreAllyEnter_01084 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("닉 퓨리", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; }, forced: true)) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            ChoicePrompt p = new ChoicePrompt
            {
                Title = "닉 퓨리",
                Message = "다음 중 하나를 합니다.",
                PreviewCode = "01084",
                // v3.15.2 — 강제 반응은 취소할 수 없다(취소하면 아래 else 로 떨어져 '피해 4'가 적용되던 버그).
                Cancelable = false,
                CancelLabel = null
            };
            p.Add("음모에서 위협 2 제거");
            p.Add("카드 3장 뽑기");
            p.Add("적 하나에게 피해 4점");
            int i = g.Choose(p);
            if (i < 0 || i > 2) i = 1;   // 2026-12-24 — 강제 반응이라 취소 누수 시에도 건너뛰지 않는다(카드 뽑기로)
            if (i == 0)
            {
                Card sch = g.PickSchemeForThreatRemoval(2, null, true);
                if (sch != null) g.RemoveThreat(sch, 2, "닉 퓨리");
            }
            else if (i == 1)
            {
                g.DrawToHand(3);
            }
            else
            {
                Card target = g.PickEnemy("닉 퓨리 — 피해 4", true, true, true, null, true);   // 피해 효과는 공격이 아니다 · 강제 반응이라 취소 불가(2026-12-24)
                if (target != null) g.DealDamage(target, 4, false, "닉 퓨리");
            }
        }
    }

    /// <summary>01093 — 불굴의 의지 — 육체 자원 1개를 지불하고 히어로를 준비시킨다.</summary>
    [CardHandler("01093", Trigger = CardTrigger.Activate)]
    public sealed class CoreActivate_01093 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.Form != Form.Hero) { g.Say("히어로 형태에서만 사용할 수 있습니다."); g.Ui.Sound(SoundKind.Deny); return; }
            var phys = g.BuildPaymentOptions(null).Where(o => o.Type == "physical" || o.Type == "wild").ToList();
            if (phys.Count == 0) { g.Say("육체 자원이 없습니다."); return; }
            var req = new PaymentRequest
            {
                Title = "불굴의 의지",
                Message = "육체 자원 1개를 지불하고 히어로를 준비시킵니다.",
                Card = card.Def,
                Cost = 0,
                RequirePhysical = true,
                PhysicalNeeded = 1
            };
            req.Options.AddRange(phys);
            PaymentResult pay = g.Ui.Pay(req);
            if (pay == null || pay.Cancelled) return;
            g.ApplyPayment(pay, 0);
            rt.TryReady(g.Identity, "준비");
            g.DiscardFromPlay(card);
            g.Say($"불굴의 의지: {g.HeroName} 준비!");
            g.Ui.Animate(AnimKind.Banner, null, "준비 완료!");
        }
    }

    /// <summary>01068 — 비전 — 에너지 자원 1개로 이번 페이즈 저지 +2 또는 공격 +2.</summary>
    [CardHandler("01068", Trigger = CardTrigger.Activate)]
    public sealed class CoreActivate_01068 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
            //   차감은 결제 성공 뒤(옛 Counters=1 자리)에서 한다 — 결제 전 취소는 소진하지 않는다.
            if (!g.LimitUsage.CanUse(LimitRegistry.ForAbility("01068", "action"), card, g.Active)) { g.Say("비전의 능력은 라운드당 1회입니다."); g.Ui.Sound(SoundKind.Deny); return; }
            var energy = g.BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
            if (energy.Count == 0) { g.Say("에너지 자원이 없습니다."); g.Ui.Sound(SoundKind.Bad); return; }
            ChoicePrompt p = new ChoicePrompt
            {
                Title = "비전",
                Message = "이번 페이즈 동안 +2를 얻을 능력을 고르세요.",
                PreviewCode = "01068"
            };
            p.Add("저지 +2");
            p.Add("공격 +2");
            int pick = g.Choose(p);
            if (pick < 0) return;
            var req = new PaymentRequest
            {
                Title = "비전",
                Message = "에너지 자원 1개를 소비합니다.",
                Card = card.Def,
                Cost = 1,
                RequireEnergy = true,
                EnergyNeeded = 1
            };
            req.Options.AddRange(energy);
            PaymentResult pay = g.Ui.Pay(req);
            if (pay == null || pay.Cancelled) return;
            g.ApplyPayment(pay, 1);
            g.LimitUsage.TryConsume(LimitRegistry.ForAbility("01068", "action"), card, g.Active);
            card.Counters = 1;    // 이번 라운드 사용 표시(표시용으로만 남김 — 차단은 공용 게이트가 맡는다)
            if (pick == 0) g.W5FAddPhaseTemp(card, 0, 2); else g.W5FAddPhaseTemp(card, 2, 0);   // 구간5B — 단계 끝까지
            g.Say(pick == 0 ? "비전: 저지 +2" : "비전: 공격 +2");
        }
    }
}
