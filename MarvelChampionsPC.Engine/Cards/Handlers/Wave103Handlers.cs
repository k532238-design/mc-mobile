using System.Collections.Generic;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 10 구간 C — 시빌 워 저항군 리더부 + PvP 공용 (56137~56214)
    //  효과 본체는 Wave103.cs · Wave103Cards.cs 의 W103* 가 갖고, 핸들러는 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 리더 공개될 때 (II/IV)

    [CardHandler("56138", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("56140", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("56169", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("56171", Trigger = CardTrigger.VillainReveal)]
    public sealed class W103LeaderRevealHandler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        { rt.Game.W103LeaderRevealed(villain); }
    }

    // ── 메인 음모 공개될 때

    [CardHandler("56141b", Trigger = CardTrigger.MainSchemeReveal)]
    [CardHandler("56173b", Trigger = CardTrigger.MainSchemeReveal)]
    public sealed class W103MainSchemeRevealHandler : IMainSchemeRevealHandler
    {
        public void OnMainSchemeRevealed(CardRuntime rt, Card scheme)
        { rt.Game.W103MainSchemeRevealed(scheme); }
    }

    // ── 장착

    [CardHandler("56143", Trigger = CardTrigger.Attach)]
    [CardHandler("56144", Trigger = CardTrigger.Attach)]
    [CardHandler("56145", Trigger = CardTrigger.Attach)]
    [CardHandler("56161", Trigger = CardTrigger.Attach)]
    [CardHandler("56162", Trigger = CardTrigger.Attach)]
    [CardHandler("56174", Trigger = CardTrigger.Attach)]
    [CardHandler("56175", Trigger = CardTrigger.Attach)]
    [CardHandler("56181", Trigger = CardTrigger.Attach)]
    [CardHandler("56191", Trigger = CardTrigger.Attach)]
    [CardHandler("56196", Trigger = CardTrigger.Attach)]
    public sealed class W103AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W103Attach(attachment); }
    }

    // ── 배반

    [CardHandler("56146", Trigger = CardTrigger.Treachery)]
    [CardHandler("56147", Trigger = CardTrigger.Treachery)]
    [CardHandler("56148", Trigger = CardTrigger.Treachery)]
    [CardHandler("56153", Trigger = CardTrigger.Treachery)]
    [CardHandler("56157", Trigger = CardTrigger.Treachery)]
    [CardHandler("56158", Trigger = CardTrigger.Treachery)]
    [CardHandler("56163", Trigger = CardTrigger.Treachery)]
    [CardHandler("56166", Trigger = CardTrigger.Treachery)]
    [CardHandler("56176", Trigger = CardTrigger.Treachery)]
    [CardHandler("56177", Trigger = CardTrigger.Treachery)]
    [CardHandler("56178", Trigger = CardTrigger.Treachery)]
    [CardHandler("56182", Trigger = CardTrigger.Treachery)]
    [CardHandler("56186", Trigger = CardTrigger.Treachery)]
    [CardHandler("56187", Trigger = CardTrigger.Treachery)]
    [CardHandler("56192", Trigger = CardTrigger.Treachery)]
    [CardHandler("56197", Trigger = CardTrigger.Treachery)]
    [CardHandler("56203", Trigger = CardTrigger.Treachery)]
    [CardHandler("56204", Trigger = CardTrigger.Treachery)]
    [CardHandler("56205", Trigger = CardTrigger.Treachery)]
    public sealed class W103TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W103Treachery(treachery); }
    }

    // ── 하수인 등장(공개될 때만)

    [CardHandler("56160", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56165", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56180", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56184", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56185", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56189", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56190", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56194", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("56195", Trigger = CardTrigger.MinionEnter)]
    public sealed class W103MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        { if (rt.IsRevealed) rt.Game.W103MinionRevealed(minion); }
    }

    // ── 하수인 격파될 때(뒷면 부스트로)

    [CardHandler("56150", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("56151", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("56152", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("56155", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("56156", Trigger = CardTrigger.MinionDefeat)]
    public sealed class W103MinionDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W103MinionDefeated(minion); }
    }

    // ── 부가 음모 등장/격파

    [CardHandler("56167", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("56183", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W103SideSchemeEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        { if (rt.IsRevealed) rt.Game.W103SideSchemeRevealed(scheme); }
    }

    [CardHandler("56149", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("56154", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("56159", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("56198", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("56206a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W103SideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W103SideSchemeDefeated(scheme); }
    }

    // ── ★부스트

    [CardHandler("56144", Trigger = CardTrigger.Boost)]
    [CardHandler("56145", Trigger = CardTrigger.Boost)]
    [CardHandler("56150", Trigger = CardTrigger.Boost)]
    [CardHandler("56151", Trigger = CardTrigger.Boost)]
    [CardHandler("56152", Trigger = CardTrigger.Boost)]
    [CardHandler("56153", Trigger = CardTrigger.Boost)]
    [CardHandler("56155", Trigger = CardTrigger.Boost)]
    [CardHandler("56156", Trigger = CardTrigger.Boost)]
    [CardHandler("56157", Trigger = CardTrigger.Boost)]
    [CardHandler("56163", Trigger = CardTrigger.Boost)]
    [CardHandler("56175", Trigger = CardTrigger.Boost)]
    [CardHandler("56176", Trigger = CardTrigger.Boost)]
    [CardHandler("56178", Trigger = CardTrigger.Boost)]
    [CardHandler("56181", Trigger = CardTrigger.Boost)]
    [CardHandler("56184", Trigger = CardTrigger.Boost)]
    [CardHandler("56185", Trigger = CardTrigger.Boost)]
    [CardHandler("56189", Trigger = CardTrigger.Boost)]
    [CardHandler("56190", Trigger = CardTrigger.Boost)]
    [CardHandler("56191", Trigger = CardTrigger.Boost)]
    [CardHandler("56194", Trigger = CardTrigger.Boost)]
    [CardHandler("56195", Trigger = CardTrigger.Boost)]
    [CardHandler("56205", Trigger = CardTrigger.Boost)]
    public sealed class W103BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        { rt.Game.W103Boost(boost, attackDealtDamage); }
    }

    // ── 리더 플레이어 카드 이벤트

    [CardHandler("56208", Trigger = CardTrigger.Event)]
    [CardHandler("56209", Trigger = CardTrigger.Event)]
    [CardHandler("56211", Trigger = CardTrigger.Event)]
    [CardHandler("56212", Trigger = CardTrigger.Event)]
    public sealed class W103PlayerEventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        { rt.Game.W103PlayerEvent(card, pay); }
    }

    [CardHandler("56209", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56211", Trigger = CardTrigger.PlayBlock)]
    public sealed class W103PlayBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card) { return rt.Game.W103PlayBlock(card); }
    }

    // ── 리더 플레이어 업그레이드 등장(맞히기 힘든 상대 장착)

    [CardHandler("56213", Trigger = CardTrigger.AllyEnter)]
    public sealed class W103UpgradeEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W103UpgradePlayed(ally); }
    }
}
