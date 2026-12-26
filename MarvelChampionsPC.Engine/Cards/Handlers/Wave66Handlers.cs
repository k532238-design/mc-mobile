using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  v3.15 — 모조매니아(MojoMania) 시나리오 팩 (Wave 6-6)
    //  규칙 본체는 Wave66.cs · Wave66Cards.cs 의 W66* 헬퍼가 갖고, 핸들러는 그 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 장착 (마고그 · 스파이럴 · 모조 · 서부극 · 말뚝 탄띠)

    /// <summary>39005 아드레날린 폭발 · 39006 공격성의 물결 — 마고그에게 장착.</summary>
    [CardHandler("39005", Trigger = CardTrigger.Attach)]
    [CardHandler("39006", Trigger = CardTrigger.Attach)]
    public sealed class MagogConditionHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card card) { return rt.Game.W66AttachToVillain(card); }
    }

    /// <summary>39018 스파이럴의 검 — 스파이럴에게 장착.</summary>
    [CardHandler("39018", Trigger = CardTrigger.Attach)]
    public sealed class SpiralSwordsAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card card) { return rt.Game.W66AttachToVillain(card); }
    }

    /// <summary>39018 스파이럴의 검 — 히어로 행동: [physical][physical] → 검 카운터 1개 제거.</summary>
    [CardHandler("39018", Trigger = CardTrigger.Activate)]
    public sealed class SpiralSwordsActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W66SwordsAction(card); }
    }

    /// <summary>39027 메이저 도모 · 39028 독침 꼬리 — 모조에게 장착.</summary>
    [CardHandler("39027", Trigger = CardTrigger.Attach)]
    [CardHandler("39028", Trigger = CardTrigger.Attach)]
    public sealed class MojoAttachmentHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card card) { return rt.Game.W66AttachToVillain(card); }
    }

    /// <summary>39027 메이저 도모 — 히어로 행동: 자원 3개 → 버린다.</summary>
    [CardHandler("39027", Trigger = CardTrigger.Activate)]
    public sealed class MajorDomoHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W66MajorDomoAction(card); }
    }

    /// <summary>39067 생사 불문 — 인쇄 체력이 가장 높은 하수인에게 장착.</summary>
    [CardHandler("39067", Trigger = CardTrigger.Attach)]
    public sealed class DeadOrAliveHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card card) { return rt.Game.W66BountyAttach(card); }
    }

    /// <summary>39048 말뚝 탄띠 — 공개 시 선택 장착.</summary>
    [CardHandler("39048", Trigger = CardTrigger.Attach)]
    public sealed class BandolierAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card card) { rt.Game.W66BandolierReveal(card); return true; }
    }

    /// <summary>39048 말뚝 탄띠 — 말뚝 카운터 1개 → 기본 공격 +1 · 관통.</summary>
    [CardHandler("39048", Trigger = CardTrigger.Activate)]
    public sealed class BandolierActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W66BandolierAction(card); }
    }

    // ── 배반

    [CardHandler("39009", Trigger = CardTrigger.Treachery)]
    public sealed class BreakALegHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66BreakALeg(c); }
    }

    [CardHandler("39010", Trigger = CardTrigger.Treachery)]
    public sealed class DefendTheTitleHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66DefendTheTitle(c); }
    }

    [CardHandler("39011", Trigger = CardTrigger.Treachery)]
    public sealed class StageFrightHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66StageFright(c); }
    }

    [CardHandler("39017", Trigger = CardTrigger.Treachery)]
    public sealed class CorneredHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66CorneredTreachery(c); }
    }

    [CardHandler("39019", Trigger = CardTrigger.Treachery)]
    public sealed class ErraticTeleportationHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66ErraticTeleportation(c); }
    }

    [CardHandler("39020", Trigger = CardTrigger.Treachery)]
    public sealed class ShowMustGoOnHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66ShowMustGoOn(c); }
    }

    [CardHandler("39021", Trigger = CardTrigger.Treachery)]
    public sealed class WellArmedHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66WellArmed(c); }
    }

    [CardHandler("39032", Trigger = CardTrigger.Treachery)]
    public sealed class CurtainCallHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66CurtainCall(c); }
    }

    [CardHandler("39033", Trigger = CardTrigger.Treachery)]
    public sealed class DirectorsDirectionsHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66DirectorsDirections(c); }
    }

    [CardHandler("39034", Trigger = CardTrigger.Treachery)]
    public sealed class TopBillingHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66TopBilling(c); }
    }

    [CardHandler("39040", Trigger = CardTrigger.Treachery)]
    public sealed class ElementaryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66Elementary(c); }
    }

    [CardHandler("39046", Trigger = CardTrigger.Treachery)]
    public sealed class ManaDrainHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66ManaDrain(c); }
    }

    [CardHandler("39070", Trigger = CardTrigger.Treachery)]
    public sealed class GameOfCardsHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W66GameOfCards(c); }
    }

    // ── 부가 음모

    [CardHandler("39008", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class PumpUpTheCrowdEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card s)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            rt.Game.W66PumpUpCrowdEnter(s);
        }
    }

    [CardHandler("39008", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class PumpUpTheCrowdDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card s) { rt.Game.W66PumpUpCrowdDefeat(s); }
    }

    [CardHandler("39045", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class FetchQuestDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card s) { rt.Game.W66FetchQuestDefeat(s); }
    }

    /// <summary>39016 스파이럴 추적 — 히어로 행동: 피해 2 → 위협 3 제거.</summary>
    [CardHandler("39016", Trigger = CardTrigger.Activate)]
    public sealed class SearchForSpiralHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W66SearchForSpiralAction(card); }
    }

    /// <summary>39037·39038·39039 — 자원 X개 → 위협 X 제거.</summary>
    [CardHandler("39037", Trigger = CardTrigger.Activate)]
    public sealed class CrimeSceneInvestigationHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W66SpendThreatAction(card, "mental"); }
    }

    [CardHandler("39038", Trigger = CardTrigger.Activate)]
    public sealed class LawAndOrderHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W66SpendThreatAction(card, "energy"); }
    }

    [CardHandler("39039", Trigger = CardTrigger.Activate)]
    public sealed class DragnetHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W66SpendThreatAction(card, "physical"); }
    }

    // ── 하수인

    [CardHandler("39007", Trigger = CardTrigger.MinionDefeat)]
    public sealed class SurpriseContenderDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card m) { rt.Game.W66SurpriseContenderDefeat(m); }
    }

    [CardHandler("39042", Trigger = CardTrigger.MinionDefeat)]
    public sealed class DragonDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card m) { rt.Game.W66DragonDefeat(m); }
    }

    [CardHandler("39043", Trigger = CardTrigger.MinionDefeat)]
    public sealed class GoblinDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card m) { rt.Game.W66GoblinDefeat(m); }
    }

    [CardHandler("39044", Trigger = CardTrigger.MinionDefeat)]
    public sealed class TrollDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card m) { rt.Game.W66TrollDefeat(m); }
    }

    [CardHandler("39050", Trigger = CardTrigger.MinionDefeat)]
    public sealed class KrakenDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card m) { rt.Game.W66KrakenDefeat(m); }
    }

    [CardHandler("39058", Trigger = CardTrigger.MinionDefeat)]
    public sealed class ToadDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card m) { rt.Game.W66ToadDefeat(m); }
    }

    [CardHandler("39052", Trigger = CardTrigger.MinionEnter)]
    public sealed class WerewolfEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card m)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            rt.Game.W66WerewolfEnter(m);
        }
    }

    [CardHandler("39054", Trigger = CardTrigger.MinionEnter)]
    public sealed class AvalancheEngageHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card m) { /* 큰 변경 1 — 교전 강제 반응은 교전 훅이 맡는다. */ }
    }

    [CardHandler("39058", Trigger = CardTrigger.MinionEnter)]
    public sealed class ToadEngageHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card m) { /* 큰 변경 1 — 교전 강제 반응은 교전 훅이 맡는다. */ }
    }

    [CardHandler("39069", Trigger = CardTrigger.MinionEnter)]
    public sealed class GunslingerEngageHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card m) { /* 큰 변경 1 — 교전 강제 난입은 교전 훅이 맡는다(신속 전). */ }
    }

    // ── 빌런 (모조 II·III 공개될 때)

    [CardHandler("39023", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("39024", Trigger = CardTrigger.VillainReveal)]
    public sealed class MojoVillainRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        {
            rt.Game.W66MojoVillainReveal(villain);
        }
    }

    // ── 의무 (파파라치 · 사건 구성 · 시트콤 5종)

    [CardHandler("39030", Trigger = CardTrigger.Activate)]
    [CardHandler("39061", Trigger = CardTrigger.Activate)]
    [CardHandler("39062", Trigger = CardTrigger.Activate)]
    [CardHandler("39063", Trigger = CardTrigger.Activate)]
    [CardHandler("39064", Trigger = CardTrigger.Activate)]
    [CardHandler("39065", Trigger = CardTrigger.Activate)]
    public sealed class MojoObligationHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W66ObligationAction(card); }
    }
}
