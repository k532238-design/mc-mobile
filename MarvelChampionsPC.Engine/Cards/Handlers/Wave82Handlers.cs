using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 8-2 — 에이지 오브 아포칼립스(코드 45) 플레이어 카드
    //  규칙 본체는 Wave82.cs · Wave82Cards.cs 의 W82* 헬퍼가 갖고, 핸들러는 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 시그니처 이벤트 · 동료 행동

    /// <summary>45007 충격 폭발.</summary>
    [CardHandler("45007", Trigger = CardTrigger.Event)]
    public sealed class ConcussiveBlastHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82ConcussiveBlast(pay); }
    }

    /// <summary>45008 지휘 권한.</summary>
    [CardHandler("45008", Trigger = CardTrigger.Event)]
    public sealed class CommandAuthorityHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82CommandAuthority(pay); }
    }

    /// <summary>45009 에너지 전환 — 방어 난입 전용(손에서 그냥 쓰면 안내만).</summary>
    [CardHandler("45009", Trigger = CardTrigger.Event)]
    public sealed class EnergyConversionHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("에너지 전환은 적이 공격할 때의 히어로 난입으로만 사용할 수 있습니다.");
        }
    }

    /// <summary>45002 맬컴 · 45003 랜들 — 자원 카드를 버려 준비.</summary>
    [CardHandler("45002", Trigger = CardTrigger.Activate)]
    [CardHandler("45003", Trigger = CardTrigger.Activate)]
    public sealed class TemporalAllyActionHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W82TemporalAllyAction(card); }
    }

    /// <summary>45004 비숍의 소총 — 소진 → 손의 자원 카드 수만큼 피해(원거리).</summary>
    [CardHandler("45004", Trigger = CardTrigger.Activate)]
    public sealed class BishopRifleHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W82BishopRifle(card); }
    }

    /// <summary>45006 과충전 — 자원 카드를 버려 충전 카운터.</summary>
    [CardHandler("45006", Trigger = CardTrigger.Activate)]
    public sealed class SuperChargedHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W82SuperChargedAction(card); }
    }

    /// <summary>45005 비숍의 제복 · 45033 왕관 · 45034 소울소드 · 45035 갑옷 · 45043 피의 분노 · 45044 방어 시험 · 45050 블러드젬 — 지속.</summary>
    [CardHandler("45005", Trigger = CardTrigger.Activate)]
    [CardHandler("45033", Trigger = CardTrigger.Activate)]
    [CardHandler("45034", Trigger = CardTrigger.Activate)]
    [CardHandler("45035", Trigger = CardTrigger.Activate)]
    [CardHandler("45043", Trigger = CardTrigger.Activate)]
    [CardHandler("45044", Trigger = CardTrigger.Activate)]
    [CardHandler("45050", Trigger = CardTrigger.Activate)]
    public sealed class W82PassiveActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say(rt.Game.TextBlankBlock(card)); rt.Game.Ui.Sound(SoundKind.Deny); return; }
            rt.Say($"{card.Name}은(는) 지속 능력입니다.");
            rt.Game.Ui.Sound(SoundKind.Deny);
        }
    }

    /// <summary>45013 팀 훈련 · 45049 스텝퍼드 쿠쿠스 — 지속/사용 카운터.</summary>
    [CardHandler("45013", Trigger = CardTrigger.Activate)]   // 재판 04016 과 같다
    [CardHandler("45049", Trigger = CardTrigger.Activate)]
    public sealed class W82PassiveSupportHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say(rt.Game.TextBlankBlock(card)); rt.Game.Ui.Sound(SoundKind.Deny); return; }
            if (card.Def != null && card.Def.Code == "45049")
                rt.Say($"스텝퍼드 쿠쿠스는 배반 공개를 취소하는 난입으로만 쓸 수 있습니다. (사이 카운터 {card.Counters})");
            else rt.Say("팀 훈련은 지속 능력입니다.");
            rt.Game.Ui.Sound(SoundKind.Deny);
        }
    }

    /// <summary>45032 림보 — 소진 → 손의 카드 1장과 덱 맨 위 교환.</summary>
    [CardHandler("45032", Trigger = CardTrigger.Activate)]
    public sealed class LimboSwapHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W82LimboSwap(card); }
    }

    // ── 매직 시그니처 이벤트

    [CardHandler("45036", Trigger = CardTrigger.Event)]
    public sealed class ScryingHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82Scrying(); }
    }

    [CardHandler("45037", Trigger = CardTrigger.Event)]
    public sealed class SteppingDiscHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82SteppingDisc(); }
    }

    [CardHandler("45038", Trigger = CardTrigger.Event)]
    public sealed class ExorcismHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82Exorcism(); }
    }

    [CardHandler("45039", Trigger = CardTrigger.Event)]
    public sealed class SoulStrikeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82SoulStrike(); }
    }

    /// <summary>45040 마법 장벽 — 방어 난입 전용.</summary>
    [CardHandler("45040", Trigger = CardTrigger.Event)]
    public sealed class MagicBarrierHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("마법 장벽은 적이 공격을 개시할 때의 히어로 난입으로만 사용할 수 있습니다.");
        }
    }

    // ── 지휘 성향

    [CardHandler("45016", Trigger = CardTrigger.Event)]
    public sealed class SideBySideHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82SideBySide(); }
    }

    [CardHandler("45016", Trigger = CardTrigger.PlayBlock)]
    public sealed class SideBySideBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            Card side = rt.Game.W82SidekickOf(rt.Active);
            if (side == null) return "나란히: 조종 중인 사이드킥이 있어야 플레이할 수 있습니다.";
            if (!side.Exhausted) return "나란히: 사이드킥이 소진 상태여야 비용으로 준비시킬 수 있습니다.";
            return null;
        }
    }

    [CardHandler("45017", Trigger = CardTrigger.Event)]
    public sealed class SuitUpHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82SuitUp(); }
    }

    [CardHandler("45018", Trigger = CardTrigger.Event)]
    public sealed class LeadFromTheFrontHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82LeadFromTheFront(); }
    }

    // ── 동료 등장

    [CardHandler("45021", Trigger = CardTrigger.AllyEnter)]
    public sealed class MarrowEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W82MarrowEnter(ally); }
    }

    [CardHandler("45048", Trigger = CardTrigger.AllyEnter)]
    public sealed class TriageEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W82TriageEnter(ally); }
    }

    // ── 공격 성향 · 기본 이벤트

    [CardHandler("45045", Trigger = CardTrigger.Event)]
    public sealed class FullBodyChargeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82FullBodyCharge(); }
    }

    [CardHandler("45046", Trigger = CardTrigger.Event)]
    public sealed class ClobberHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82Clobber(card); }
    }

    [CardHandler("45051", Trigger = CardTrigger.Event)]
    public sealed class BasicSpellHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82BasicSpell(); }
    }

    [CardHandler("45052", Trigger = CardTrigger.Event)]
    public sealed class SpiritualMeditationHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W82SpiritualMeditation(); }
    }

    // ── 의무

    [CardHandler("45025", Trigger = CardTrigger.Obligation)]
    public sealed class FearTheFutureObligation : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            rt.Game.W82ObligationSecondOption(obligation, rt.Active);
        }
    }

    [CardHandler("45053", Trigger = CardTrigger.Obligation)]
    public sealed class DarkchildeObligation : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            rt.Game.W82ObligationSecondOption(obligation, rt.Active);
        }
    }

    // ── 네메시스 — 비숍(시간 통로)

    /// <summary>45028 밴텀 공개.</summary>
    [CardHandler("45028", Trigger = CardTrigger.MinionEnter)]
    public sealed class BantamEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;
            rt.Game.W82BantamRevealed();
        }
    }

    /// <summary>45029 시간 속임수 공개.</summary>
    [CardHandler("45029", Trigger = CardTrigger.Treachery)]
    public sealed class TemporalTrickeryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W82TemporalTrickery(); }
    }

    // ── 네메시스 — 매직(림보의 지배자)

    /// <summary>45055 림보의 지배자 공개 — 림보를 찾아 뒷면 장착.</summary>
    [CardHandler("45055", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class RulerOfLimboEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (rt.IsRevealed) rt.Game.W82RulerOfLimboRevealed();
        }
    }

    /// <summary>45055 격파 — 림보를 소유자의 조종으로 플레이에.</summary>
    [CardHandler("45055", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class RulerOfLimboDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W82RulerOfLimboDefeated(scheme); }
    }

    /// <summary>45056 심 공개.</summary>
    [CardHandler("45056", Trigger = CardTrigger.MinionEnter)]
    public sealed class SymEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;
            rt.Game.W82LimboMinionThreat(2, "심");
        }
    }

    /// <summary>45058 림보 쟁탈전 공개.</summary>
    [CardHandler("45058", Trigger = CardTrigger.Treachery)]
    public sealed class BattleForLimboHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W82BattleForLimbo(); }
    }

    /// <summary>45058 부스트 — 림보의 지배자 위협 2.</summary>
    [CardHandler("45058", Trigger = CardTrigger.Boost)]
    public sealed class BattleForLimboBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage) { rt.Game.W82BattleForLimboBoost(); }
    }

    /// <summary>45027 시간 통로 — 영속 부가 음모의 강제 난입(디스패치 경로가 아니라 PlayerActions 훅이 맡는다).</summary>
    [CardHandler("45027", Trigger = CardTrigger.Activate)]
    public sealed class PortalThroughTimeHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Say("시간 통로는 [[시간적]] 카드가 공개될 때 쇄도를 주는 지속 능력입니다.");
            rt.Game.Ui.Sound(SoundKind.Deny);
        }
    }
}
