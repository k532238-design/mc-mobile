using System.Collections.Generic;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 10 구간 B — 시빌 워 등록 찬성파 리더부 (56059~56136)
    //  효과 본체는 Wave102.cs · Wave102Cards.cs 의 W102* 가 갖고, 핸들러는 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 리더 공개될 때 (II/IV)

    [CardHandler("56060", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("56062", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("56093", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("56095", Trigger = CardTrigger.VillainReveal)]
    public sealed class W102LeaderRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        { rt.Game.W102LeaderRevealed(villain); }
    }

    // ── 메인 음모 공개될 때

    [CardHandler("56096b", Trigger = CardTrigger.MainSchemeReveal)]
    [CardHandler("56123b", Trigger = CardTrigger.MainSchemeReveal)]
    public sealed class W102MainSchemeRevealHandler : IMainSchemeRevealHandler
    {
        public void OnMainSchemeRevealed(CardRuntime rt, Card scheme)
        { rt.Game.W102MainSchemeRevealed(scheme); }
    }

    // ── 장착

    [CardHandler("56065", Trigger = CardTrigger.Attach)]
    [CardHandler("56066", Trigger = CardTrigger.Attach)]
    [CardHandler("56067", Trigger = CardTrigger.Attach)]
    [CardHandler("56068", Trigger = CardTrigger.Attach)]
    [CardHandler("56069", Trigger = CardTrigger.Attach)]
    [CardHandler("56080", Trigger = CardTrigger.Attach)]
    [CardHandler("56084", Trigger = CardTrigger.Attach)]
    [CardHandler("56098", Trigger = CardTrigger.Attach)]
    [CardHandler("56099", Trigger = CardTrigger.Attach)]
    [CardHandler("56100", Trigger = CardTrigger.Attach)]
    [CardHandler("56118", Trigger = CardTrigger.Attach)]
    [CardHandler("56131", Trigger = CardTrigger.Attach)]
    [CardHandler("56135", Trigger = CardTrigger.Attach)]
    public sealed class W102AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W102Attach(attachment); }
    }

    // ── 배반

    [CardHandler("56070", Trigger = CardTrigger.Treachery)]
    [CardHandler("56071", Trigger = CardTrigger.Treachery)]
    [CardHandler("56076", Trigger = CardTrigger.Treachery)]
    [CardHandler("56081", Trigger = CardTrigger.Treachery)]
    [CardHandler("56085", Trigger = CardTrigger.Treachery)]
    [CardHandler("56089", Trigger = CardTrigger.Treachery)]
    [CardHandler("56090", Trigger = CardTrigger.Treachery)]
    [CardHandler("56101", Trigger = CardTrigger.Treachery)]
    [CardHandler("56102", Trigger = CardTrigger.Treachery)]
    [CardHandler("56103", Trigger = CardTrigger.Treachery)]
    [CardHandler("56107", Trigger = CardTrigger.Treachery)]
    [CardHandler("56110", Trigger = CardTrigger.Treachery)]
    [CardHandler("56115", Trigger = CardTrigger.Treachery)]
    [CardHandler("56119", Trigger = CardTrigger.Treachery)]
    [CardHandler("56125", Trigger = CardTrigger.Treachery)]
    [CardHandler("56126", Trigger = CardTrigger.Treachery)]
    [CardHandler("56127", Trigger = CardTrigger.Treachery)]
    public sealed class W102TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W102Treachery(treachery); }
    }

    // ── 하수인 등장(공개될 때만)

    [CardHandler("56073", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56074", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56075", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56078", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56079", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56083", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56087", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56088", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56109", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56112", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56113", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56117", Trigger = CardTrigger.MinionEnter)]
    public sealed class W102MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        { if (rt.IsRevealed) rt.Game.W102MinionRevealed(minion); }
    }

    // ── 부가 음모 등장/격파

    [CardHandler("56077", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("56120", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W102SideSchemeEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        { if (rt.IsRevealed) rt.Game.W102SideSchemeRevealed(scheme); }
    }

    [CardHandler("56072", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("56082", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("56086", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("56104", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("56108", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("56116", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W102SideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W102SideSchemeDefeated(scheme); }
    }

    // ── ★부스트

    [CardHandler("56065", Trigger = CardTrigger.Boost)]
    [CardHandler("56066", Trigger = CardTrigger.Boost)]
    [CardHandler("56069", Trigger = CardTrigger.Boost)]
    [CardHandler("56073", Trigger = CardTrigger.Boost)]
    [CardHandler("56074", Trigger = CardTrigger.Boost)]
    [CardHandler("56075", Trigger = CardTrigger.Boost)]
    [CardHandler("56078", Trigger = CardTrigger.Boost)]
    [CardHandler("56079", Trigger = CardTrigger.Boost)]
    [CardHandler("56085", Trigger = CardTrigger.Boost)]
    [CardHandler("56090", Trigger = CardTrigger.Boost)]
    [CardHandler("56099", Trigger = CardTrigger.Boost)]
    [CardHandler("56100", Trigger = CardTrigger.Boost)]
    [CardHandler("56103", Trigger = CardTrigger.Boost)]
    [CardHandler("56109", Trigger = CardTrigger.Boost)]
    [CardHandler("56127", Trigger = CardTrigger.Boost)]
    public sealed class W102BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        { rt.Game.W102Boost(boost, attackDealtDamage); }
    }

    // ── 리더 플레이어 이벤트

    [CardHandler("56129", Trigger = CardTrigger.Event)]
    [CardHandler("56130", Trigger = CardTrigger.Event)]
    [CardHandler("56134", Trigger = CardTrigger.Event)]
    public sealed class W102PlayerEventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        { rt.Game.W102PlayerEvent(card, pay); }
    }

    // ── 클릭 행동 (의무/업그레이드 행동)

    [CardHandler("56106", Trigger = CardTrigger.Activate)]
    [CardHandler("56114", Trigger = CardTrigger.Activate)]
    [CardHandler("56128b", Trigger = CardTrigger.Activate)]
    [CardHandler("56131", Trigger = CardTrigger.Activate)]
    [CardHandler("56133", Trigger = CardTrigger.Activate)]
    [CardHandler("56135", Trigger = CardTrigger.Activate)]
    public sealed class W102ActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W102CardAction(card); }
    }
}
