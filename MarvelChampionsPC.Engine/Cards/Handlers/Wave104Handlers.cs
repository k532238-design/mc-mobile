using System.Collections.Generic;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 10 구간 D — 신서조이드 스맥다운 (쉬헐크 · 비전 · 모듈러 8종 · 표준 PVP)
    //  효과 본체는 Wave104.cs · Wave104Cards.cs 의 W104* 가 갖고, 핸들러는 입구만 부른다.
    //  정당한 대의 등 표준 PVP는 시빌 워 카드와 이름만 같아 코드별로 따로 등록한다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 리더 공개될 때 (II/IV)

    [CardHandler("57002", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("57004", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("57041", Trigger = CardTrigger.VillainReveal)]
    [CardHandler("57043", Trigger = CardTrigger.VillainReveal)]
    public sealed class LeaderRevealW104Handler : IVillainRevealHandler
    {
        public void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras)
        { rt.Game.W104LeaderRevealed(villain); }
    }

    // ── 장착

    [CardHandler("57007", Trigger = CardTrigger.Attach)]
    [CardHandler("57008", Trigger = CardTrigger.Attach)]
    [CardHandler("57023", Trigger = CardTrigger.Attach)]
    [CardHandler("57024", Trigger = CardTrigger.Attach)]
    [CardHandler("57029", Trigger = CardTrigger.Attach)]
    [CardHandler("57046a", Trigger = CardTrigger.Attach)]
    [CardHandler("57046b", Trigger = CardTrigger.Attach)]
    [CardHandler("57047", Trigger = CardTrigger.Attach)]
    [CardHandler("57048", Trigger = CardTrigger.Attach)]
    [CardHandler("57049", Trigger = CardTrigger.Attach)]
    [CardHandler("57050", Trigger = CardTrigger.Attach)]
    [CardHandler("57066", Trigger = CardTrigger.Attach)]
    public sealed class W104AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W104Attach(attachment); }
    }

    // ── 배반

    [CardHandler("57009", Trigger = CardTrigger.Treachery)]
    [CardHandler("57010", Trigger = CardTrigger.Treachery)]
    [CardHandler("57011", Trigger = CardTrigger.Treachery)]
    [CardHandler("57014", Trigger = CardTrigger.Treachery)]
    [CardHandler("57015", Trigger = CardTrigger.Treachery)]
    [CardHandler("57020", Trigger = CardTrigger.Treachery)]
    [CardHandler("57025", Trigger = CardTrigger.Treachery)]
    [CardHandler("57030", Trigger = CardTrigger.Treachery)]
    [CardHandler("57036", Trigger = CardTrigger.Treachery)]
    [CardHandler("57037", Trigger = CardTrigger.Treachery)]
    [CardHandler("57038", Trigger = CardTrigger.Treachery)]
    [CardHandler("57051", Trigger = CardTrigger.Treachery)]
    [CardHandler("57052", Trigger = CardTrigger.Treachery)]
    [CardHandler("57053", Trigger = CardTrigger.Treachery)]
    [CardHandler("57058", Trigger = CardTrigger.Treachery)]
    [CardHandler("57062", Trigger = CardTrigger.Treachery)]
    [CardHandler("57067", Trigger = CardTrigger.Treachery)]
    [CardHandler("57071", Trigger = CardTrigger.Treachery)]
    [CardHandler("57078", Trigger = CardTrigger.Treachery)]
    [CardHandler("57079", Trigger = CardTrigger.Treachery)]
    [CardHandler("57080", Trigger = CardTrigger.Treachery)]
    public sealed class W104TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W104Treachery(treachery); }
    }

    // ── 하수인 등장(공개될 때만)

    [CardHandler("57013", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57017", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57018", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57019", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57022", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57027", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57028", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57055", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57056", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57057", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57060", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57061", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57065", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57069", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("57070", Trigger = CardTrigger.MinionEnter)]
    public sealed class W104MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        { if (rt.IsRevealed) rt.Game.W104MinionRevealed(minion); }
    }

    // ── 부가 음모 격파

    [CardHandler("57026", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("57031", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("57039a", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("57054", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("57064", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("57068", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("57073", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("57081a", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W104SideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W104SideSchemeDefeated(scheme); }
    }

    // ── ★부스트

    [CardHandler("57007", Trigger = CardTrigger.Boost)]
    [CardHandler("57008", Trigger = CardTrigger.Boost)]
    [CardHandler("57010", Trigger = CardTrigger.Boost)]
    [CardHandler("57014", Trigger = CardTrigger.Boost)]
    [CardHandler("57017", Trigger = CardTrigger.Boost)]
    [CardHandler("57018", Trigger = CardTrigger.Boost)]
    [CardHandler("57019", Trigger = CardTrigger.Boost)]
    [CardHandler("57025", Trigger = CardTrigger.Boost)]
    [CardHandler("57029", Trigger = CardTrigger.Boost)]
    [CardHandler("57030", Trigger = CardTrigger.Boost)]
    [CardHandler("57038", Trigger = CardTrigger.Boost)]
    [CardHandler("57047", Trigger = CardTrigger.Boost)]
    [CardHandler("57048", Trigger = CardTrigger.Boost)]
    [CardHandler("57062", Trigger = CardTrigger.Boost)]
    [CardHandler("57067", Trigger = CardTrigger.Boost)]
    [CardHandler("57080", Trigger = CardTrigger.Boost)]
    public sealed class W104BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        { rt.Game.W104Boost(boost, attackDealtDamage); }
    }
}
