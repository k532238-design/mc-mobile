using System.Collections.Generic;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 11 구간 B — Fear No Evil [[부하]] 빌런 5종 (60065~60120)
    //  효과 본체는 Wave112.cs · Wave112Cards.cs 의 W112* 가 갖고, 핸들러는 입구만 부른다.
    //  Pack은 지정하지 않는다(공용 디스패치 경로로 해결되는 카드만 등록).
    // ════════════════════════════════════════════════════════════════════════

    // ── 빌런 공개될 때 (불스아이·일렉트로 단계)

    [CardHandler("60065", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("60066", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("60067", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("60076", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("60077", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("60078", Trigger = CardTrigger.VillainReveal)]
    public sealed class W112VillainRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        { rt.Game.W112VillainRevealed(villain); }
    }

    // ── 장착

    [CardHandler("60068a", Trigger = CardTrigger.Attach)]
    [CardHandler("60068b", Trigger = CardTrigger.Attach)]
    [CardHandler("60069", Trigger = CardTrigger.Attach)]
    [CardHandler("60070", Trigger = CardTrigger.Attach)]
    [CardHandler("60071", Trigger = CardTrigger.Attach)]
    [CardHandler("60079", Trigger = CardTrigger.Attach)]
    [CardHandler("60080", Trigger = CardTrigger.Attach)]
    [CardHandler("60089", Trigger = CardTrigger.Attach)]
    [CardHandler("60090", Trigger = CardTrigger.Attach)]
    [CardHandler("60100", Trigger = CardTrigger.Attach)]
    [CardHandler("60113b", Trigger = CardTrigger.Attach)]
    [CardHandler("60114", Trigger = CardTrigger.Attach)]
    [CardHandler("60117", Trigger = CardTrigger.Attach)]
    public sealed class W112AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W112Attach(attachment); }
    }

    // ── 배반

    [CardHandler("60074", Trigger = CardTrigger.Treachery)]
    [CardHandler("60075", Trigger = CardTrigger.Treachery)]
    [CardHandler("60083", Trigger = CardTrigger.Treachery)]
    [CardHandler("60084", Trigger = CardTrigger.Treachery)]
    [CardHandler("60085", Trigger = CardTrigger.Treachery)]
    [CardHandler("60096", Trigger = CardTrigger.Treachery)]
    [CardHandler("60109", Trigger = CardTrigger.Treachery)]
    [CardHandler("60115", Trigger = CardTrigger.Treachery)]
    [CardHandler("60116", Trigger = CardTrigger.Treachery)]
    [CardHandler("60118", Trigger = CardTrigger.Treachery)]
    [CardHandler("60119", Trigger = CardTrigger.Treachery)]
    public sealed class W112TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W112Treachery(treachery); }
    }

    // ── 하수인 등장(공개될 때만) · 격파될 때

    [CardHandler("60091", Trigger = CardTrigger.MinionEnter)]
    public sealed class W112MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        { if (rt.IsRevealed) rt.Game.W112MinionRevealed(minion); }
    }

    [CardHandler("60101", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("60102", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("60103", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("60104", Trigger = CardTrigger.MinionDefeat)]
    public sealed class W112MinionDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        { rt.Game.W112MinionDefeated(minion); }
    }

    // ── 부가 음모 등장/격파

    [CardHandler("60073", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("60095", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W112SideSchemeEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        { if (rt.IsRevealed) rt.Game.W112SideSchemeRevealed(scheme); }
    }

    [CardHandler("60082", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("60113a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W112SideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        { rt.Game.W112SideSchemeDefeated(scheme); }
    }

    // ── ★부스트 (퍼플맨 세트는 빌런이 부여하는 ★ 포함)

    [CardHandler("60073", Trigger = CardTrigger.Boost)]
    [CardHandler("60074", Trigger = CardTrigger.Boost)]
    [CardHandler("60075", Trigger = CardTrigger.Boost)]
    [CardHandler("60090", Trigger = CardTrigger.Boost)]
    [CardHandler("60100", Trigger = CardTrigger.Boost)]
    [CardHandler("60101", Trigger = CardTrigger.Boost)]
    [CardHandler("60102", Trigger = CardTrigger.Boost)]
    [CardHandler("60103", Trigger = CardTrigger.Boost)]
    [CardHandler("60104", Trigger = CardTrigger.Boost)]
    [CardHandler("60105", Trigger = CardTrigger.Boost)]
    [CardHandler("60106", Trigger = CardTrigger.Boost)]
    [CardHandler("60107", Trigger = CardTrigger.Boost)]
    [CardHandler("60108", Trigger = CardTrigger.Boost)]
    [CardHandler("60109", Trigger = CardTrigger.Boost)]
    [CardHandler("60114", Trigger = CardTrigger.Boost)]
    [CardHandler("60115", Trigger = CardTrigger.Boost)]
    [CardHandler("60116", Trigger = CardTrigger.Boost)]
    [CardHandler("60117", Trigger = CardTrigger.Boost)]
    [CardHandler("60118", Trigger = CardTrigger.Boost)]
    [CardHandler("60119", Trigger = CardTrigger.Boost)]
    [CardHandler("60120", Trigger = CardTrigger.Boost)]
    public sealed class W112BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        { rt.Game.W112Boost(boost, attackDealtDamage); }
    }

    // ── 클릭 행동 (히어로 행동 장착물 · 명령 의무 강제 행동)

    [CardHandler("60079", Trigger = CardTrigger.Activate)]
    [CardHandler("60090", Trigger = CardTrigger.Activate)]
    [CardHandler("60105", Trigger = CardTrigger.Activate)]
    [CardHandler("60106", Trigger = CardTrigger.Activate)]
    [CardHandler("60107", Trigger = CardTrigger.Activate)]
    [CardHandler("60114", Trigger = CardTrigger.Activate)]
    public sealed class W112ActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W112CardAction(card); }
    }
}
