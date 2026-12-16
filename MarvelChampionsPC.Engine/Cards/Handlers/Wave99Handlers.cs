using System.Collections.Generic;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 9 코드 55 — 트릭스터 테이크오버 (인챈트리스 · 거짓의 신 · 트릭스터 마법)
    //  효과 본체는 Wave99.cs · Wave99Cards.cs 의 W99* 가 갖고, 핸들러는 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 빌런 공개될 때

    [CardHandler("55002", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("55003", Trigger = CardTrigger.VillainReveal)]
    public sealed class EnchantressRevealW99Handler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        { rt.Game.W99EnchantressRevealed(villain); }
    }

    // ── 메인 음모 공개될 때

    [CardHandler("55005b", Trigger = CardTrigger.MainSchemeReveal)]
    public sealed class SovereignW99Handler : IMainSchemeRevealHandler
    {
        public void OnMainSchemeRevealed(CardRuntime rt, Card scheme)
        { rt.Game.W99SovereignRevealed(); }
    }

    // ── 장착

    [CardHandler("55012", Trigger = CardTrigger.Attach)]
    [CardHandler("55013", Trigger = CardTrigger.Attach)]
    [CardHandler("55014", Trigger = CardTrigger.Attach)]
    [CardHandler("55015", Trigger = CardTrigger.Attach)]
    [CardHandler("55016", Trigger = CardTrigger.Attach)]
    [CardHandler("55034a", Trigger = CardTrigger.Attach)]
    [CardHandler("55034b", Trigger = CardTrigger.Attach)]
    [CardHandler("55035", Trigger = CardTrigger.Attach)]
    [CardHandler("55036", Trigger = CardTrigger.Attach)]
    [CardHandler("55062", Trigger = CardTrigger.Attach)]
    public sealed class W99AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W99Attach(attachment); }
    }

    // ── 배반

    [CardHandler("55023", Trigger = CardTrigger.Treachery)]
    [CardHandler("55024", Trigger = CardTrigger.Treachery)]
    [CardHandler("55025", Trigger = CardTrigger.Treachery)]
    [CardHandler("55026", Trigger = CardTrigger.Treachery)]
    [CardHandler("55049", Trigger = CardTrigger.Treachery)]
    [CardHandler("55050", Trigger = CardTrigger.Treachery)]
    [CardHandler("55051", Trigger = CardTrigger.Treachery)]
    public sealed class W99TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W99Treachery(treachery); }
    }

    // ── 하수인 등장(공개될 때만)

    [CardHandler("55019", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("55020", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("55040", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("55043", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("55059", Trigger = CardTrigger.MinionEnter)]
    public sealed class W99MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        { if (rt.IsRevealed) rt.Game.W99MinionRevealed(minion); }
    }

    // ── 하수인 격파될 때

    [CardHandler("55020", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("55037", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("55038", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("55039", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("55040", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("55041", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("55042", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("55043", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("55044", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("55056", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("55057", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("55058", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("55059", Trigger = CardTrigger.MinionDefeat)]
    public sealed class W99MinionDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W99MinionDefeated(minion); }
    }

    // ── 부가 음모 등장/격파

    [CardHandler("55006", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("55021", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("55022", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("55045", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W99SideSchemeEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        { if (rt.IsRevealed) rt.Game.W99SideSchemeRevealed(scheme); }
    }

    [CardHandler("55046", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("55047", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("55048", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W99SideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W99SideSchemeDefeated(scheme); }
    }

    // ── 동료 등장(즈작스)

    [CardHandler("55066", Trigger = CardTrigger.AllyEnter)]
    public sealed class ZzzaxAllyW99Handler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W99ZzzaxAllyEnter(ally); }
    }

    // ── ★부스트

    [CardHandler("55012", Trigger = CardTrigger.Boost)]
    [CardHandler("55013", Trigger = CardTrigger.Boost)]
    [CardHandler("55014", Trigger = CardTrigger.Boost)]
    [CardHandler("55017", Trigger = CardTrigger.Boost)]
    [CardHandler("55018", Trigger = CardTrigger.Boost)]
    [CardHandler("55021", Trigger = CardTrigger.Boost)]
    [CardHandler("55026", Trigger = CardTrigger.Boost)]
    [CardHandler("55047", Trigger = CardTrigger.Boost)]
    [CardHandler("55049", Trigger = CardTrigger.Boost)]
    [CardHandler("55050", Trigger = CardTrigger.Boost)]
    [CardHandler("55060", Trigger = CardTrigger.Boost)]
    public sealed class W99BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        { rt.Game.W99Boost(boost, attackDealtDamage); }
    }
}
