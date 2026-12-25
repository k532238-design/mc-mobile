using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  v3.16.14 (Wave 9-3) — 에이전트 오브 쉴드: M.O.D.O.K. · 썬더볼츠 ·
    //  모듈러 최고 과학자/중력 끌어당기기/고체 음파/창백한 작은 거미/
    //  원자의 힘/초음속/도약자 (50103~50164)
    //  효과 본체는 Wave93.cs · Wave93Cards.cs 의 W93* 가 갖고, 핸들러는 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 장착

    [CardHandler("50114", Trigger = CardTrigger.Attach)]
    [CardHandler("50115", Trigger = CardTrigger.Attach)]
    [CardHandler("50116", Trigger = CardTrigger.Attach)]
    [CardHandler("50117", Trigger = CardTrigger.Attach)]
    [CardHandler("50118", Trigger = CardTrigger.Attach)]
    [CardHandler("50119", Trigger = CardTrigger.Attach)]
    [CardHandler("50132", Trigger = CardTrigger.Attach)]
    [CardHandler("50144", Trigger = CardTrigger.Attach)]
    [CardHandler("50145", Trigger = CardTrigger.Attach)]
    [CardHandler("50149", Trigger = CardTrigger.Attach)]
    [CardHandler("50153", Trigger = CardTrigger.Attach)]
    [CardHandler("50157", Trigger = CardTrigger.Attach)]
    [CardHandler("50158", Trigger = CardTrigger.Attach)]
    public sealed class W93AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W93Attach(attachment); }
    }

    // ── 하수인 등장 (A.I.M. 간수 · 어댑토이드 환경 부여)

    [CardHandler("50113", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("50120", Trigger = CardTrigger.MinionEnter)]
    public sealed class W93MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { rt.Game.W93MinionEnter(minion, rt.IsRevealed); }   // 구간49 A1·A3 — 공개/놓기 구분
    }

    // ── 하수인 격파 (어댑토이드 카운터 · 졸트 위협)

    [CardHandler("50113", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("50133", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("50139", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("50143", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("50148", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("50152", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("50156", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("50161", Trigger = CardTrigger.MinionDefeat)]
    public sealed class W93MinionDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W93MinionDefeated(minion); }
    }

    // ── 부가 음모 등장

    [CardHandler("50121", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("50127", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("50135", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("50136", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("50150", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W93SideSchemeEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme) { rt.Game.W93SideSchemeEnter(scheme); }
    }

    // ── 부가 음모 격파 (인질극 동료 반환)

    [CardHandler("50121", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W93SideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W93SideSchemeDefeated(scheme); }
    }

    // ── 배반

    [CardHandler("50123", Trigger = CardTrigger.Treachery)]
    [CardHandler("50124", Trigger = CardTrigger.Treachery)]
    [CardHandler("50128", Trigger = CardTrigger.Treachery)]
    [CardHandler("50137", Trigger = CardTrigger.Treachery)]
    [CardHandler("50138", Trigger = CardTrigger.Treachery)]
    [CardHandler("50141", Trigger = CardTrigger.Treachery)]
    [CardHandler("50142", Trigger = CardTrigger.Treachery)]
    [CardHandler("50147", Trigger = CardTrigger.Treachery)]
    [CardHandler("50151", Trigger = CardTrigger.Treachery)]
    [CardHandler("50155", Trigger = CardTrigger.Treachery)]
    [CardHandler("50160", Trigger = CardTrigger.Treachery)]
    [CardHandler("50163", Trigger = CardTrigger.Treachery)]
    [CardHandler("50164", Trigger = CardTrigger.Treachery)]
    public sealed class W93TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W93Treachery(treachery); }
    }

    // ── 발동 (구금실 히어로 행동 · 졸트 히어로 행동)

    [CardHandler("50105a", Trigger = CardTrigger.Activate)]
    [CardHandler("50106a", Trigger = CardTrigger.Activate)]
    [CardHandler("50107a", Trigger = CardTrigger.Activate)]
    [CardHandler("50108a", Trigger = CardTrigger.Activate)]
    [CardHandler("50133", Trigger = CardTrigger.Activate)]
    public sealed class W93ActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W93Activate(card); }
    }

    // ── 부스트 ★

    [CardHandler("50113", Trigger = CardTrigger.Boost)]
    [CardHandler("50117", Trigger = CardTrigger.Boost)]
    [CardHandler("50118", Trigger = CardTrigger.Boost)]
    [CardHandler("50122", Trigger = CardTrigger.Boost)]
    [CardHandler("50128", Trigger = CardTrigger.Boost)]
    [CardHandler("50140", Trigger = CardTrigger.Boost)]
    [CardHandler("50141", Trigger = CardTrigger.Boost)]
    [CardHandler("50145", Trigger = CardTrigger.Boost)]
    [CardHandler("50147", Trigger = CardTrigger.Boost)]
    [CardHandler("50151", Trigger = CardTrigger.Boost)]
    [CardHandler("50155", Trigger = CardTrigger.Boost)]
    [CardHandler("50160", Trigger = CardTrigger.Boost)]
    [CardHandler("50163", Trigger = CardTrigger.Boost)]
    [CardHandler("50164", Trigger = CardTrigger.Boost)]
    public sealed class W93BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        { rt.Game.W93Boost(boost, attackDealtDamage); }
    }
}
