using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  v3.16.14 (Wave 9-2) — 에이전트 오브 쉴드: 블랙 위도우 · 바트록 ·
    //  모듈러 A.I.M. 유괴/과학 · 바트록의 여단 (50064~50102)
    //  효과 본체는 Wave92.cs · Wave92Cards.cs 의 W92* 가 갖고, 핸들러는 입구만 부른다.
    //  준비 능력·경계 수준·포로 구출 등 공용 흐름은 Wave92.cs 훅이 맡는다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 빌런 공개될 때

    [CardHandler("50065", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("50066", Trigger = CardTrigger.VillainReveal)]
    public sealed class BlackWidowRevealW92Handler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        { rt.Game.W92BlackWidowRevealed(villain); }
    }

    // ── 메인 음모 공개될 때 (포로 구출 3A)

    [CardHandler("50089b", Trigger = CardTrigger.MainSchemeReveal)]
    public sealed class ExtractCaptivesW92Handler : IMainSchemeRevealHandler
    {
        public void OnMainSchemeRevealed(CardRuntime rt, Card scheme)
        { rt.Game.W92ExtractCaptivesRevealed(); }
    }

    // ── 장착

    [CardHandler("50068", Trigger = CardTrigger.Attach)]
    [CardHandler("50069", Trigger = CardTrigger.Attach)]
    [CardHandler("50070", Trigger = CardTrigger.Attach)]
    [CardHandler("50071", Trigger = CardTrigger.Attach)]
    [CardHandler("50092", Trigger = CardTrigger.Attach)]
    public sealed class W92AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W92Attach(attachment); }
    }

    // ── 발동(히어로 행동)

    [CardHandler("50071", Trigger = CardTrigger.Activate)]
    public sealed class StunNetW92Handler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W92StunNetAction(card); }
    }

    [CardHandler("50090a", Trigger = CardTrigger.Activate)]
    [CardHandler("50090b", Trigger = CardTrigger.Activate)]
    public sealed class AlertLevelW92Handler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W92AlertAction(card); }
    }

    [CardHandler("50091", Trigger = CardTrigger.Activate)]
    public sealed class RescuedCaptiveW92Handler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W92CaptiveAction(card); }
    }

    // ── 배반

    [CardHandler("50076", Trigger = CardTrigger.Treachery)]
    public sealed class AttacrobaticsW92Handler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W92Attacrobatics(); }
    }

    [CardHandler("50077", Trigger = CardTrigger.Treachery)]
    public sealed class CovertOpsW92Handler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W92CovertOps(); }
    }

    [CardHandler("50078", Trigger = CardTrigger.Treachery)]
    public sealed class DanceOfDeathW92Handler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W92DanceOfDeath(); }
    }

    [CardHandler("50079", Trigger = CardTrigger.Treachery)]
    public sealed class WidowsBiteW92Handler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W92WidowsBite(); }
    }

    [CardHandler("50082", Trigger = CardTrigger.Treachery)]
    public sealed class NabbedW92Handler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W92Nabbed(); }
    }

    [CardHandler("50096", Trigger = CardTrigger.Treachery)]
    public sealed class LeapingKickW92Handler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W92LeapingKick(); }
    }

    [CardHandler("50097", Trigger = CardTrigger.Treachery)]
    public sealed class SecurityCamerasW92Handler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W92SecurityCameras(); }
    }

    [CardHandler("50102", Trigger = CardTrigger.Treachery)]
    public sealed class SoldiersOfFortuneW92Handler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W92SoldiersOfFortune(); }
    }

    // ── 하수인 등장(공개될 때만)

    [CardHandler("50080", Trigger = CardTrigger.MinionEnter)]
    public sealed class AimAbductorW92Handler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        { if (rt.IsRevealed) rt.Game.W92AbductorRevealed(minion); }
    }

    [CardHandler("50084", Trigger = CardTrigger.MinionEnter)]
    public sealed class AimSoldierW92Handler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        { if (rt.IsRevealed) rt.Game.W92SoldierRevealed(minion); }
    }

    [CardHandler("50099", Trigger = CardTrigger.MinionEnter)]
    public sealed class RapidoW92Handler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        { if (rt.IsRevealed && !rt.Game.IsTextBlanked(minion)) rt.Game.W92RapidoDamage("라피도"); }
    }

    [CardHandler("50100", Trigger = CardTrigger.MinionEnter)]
    public sealed class ZaranW92Handler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        { if (rt.IsRevealed) rt.Game.W92ZaranRevealed(minion); }
    }

    // ── 하수인 격파될 때

    [CardHandler("50093", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("50094", Trigger = CardTrigger.MinionDefeat)]
    public sealed class EmbassyW92Handler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W92EmbassyDefeated(minion); }
    }

    [CardHandler("50098", Trigger = CardTrigger.MinionDefeat)]
    public sealed class MacheteW92Handler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W92MacheteDefeated(minion); }
    }

    // ── 부가 음모 등장/격파

    [CardHandler("50074", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class AutoDefensesEnterW92Handler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        { rt.Game.W92StampPreparationSource(scheme); }
    }

    [CardHandler("50095", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class SecurityOfficeEnterW92Handler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        { rt.Game.W92SecurityOfficeEntered(scheme, rt.IsRevealed); }
    }

    [CardHandler("50101", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class BrigadeEnterW92Handler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        { rt.Game.W92BrigadeRevealed(scheme, rt.IsRevealed); }
    }

    [CardHandler("50081", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class AbductDefeatW92Handler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W92AbductDefeated(scheme); }
    }

    [CardHandler("50095", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class SecurityOfficeDefeatW92Handler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W92SecurityOfficeDefeated(scheme); }
    }

    // ── ★부스트 (용병들 50102는 값 계산 전 선택이라 DrawBoostCards 훅이 맡는다)

    [CardHandler("50092", Trigger = CardTrigger.Boost)]
    public sealed class ReflexesBoostW92Handler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        { rt.Game.W92ReflexesBoost(boost); }
    }

    [CardHandler("50099", Trigger = CardTrigger.Boost)]
    public sealed class RapidoBoostW92Handler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        { rt.Game.W92RapidoDamage("라피도 (부스트)"); }
    }
}
