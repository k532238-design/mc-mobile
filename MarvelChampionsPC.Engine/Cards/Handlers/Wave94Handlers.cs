using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 9 구간(d) — 바론 제모 · S.H.I.E.L.D. 모듈러 · 이사회 · 증거
    //  규칙 본체는 Wave94.cs · Wave94Cards.cs · Wave94Campaign.cs 의 W94* 헬퍼가 갖고,
    //  핸들러는 입구만 부른다. [CardHandler] 속성으로 자동 등록된다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 메인 음모 공개 (고발 2B · 제모와의 결전 3B)

    [CardHandler("50168b", Trigger = CardTrigger.MainSchemeReveal)]
    public sealed class W94AccusationHandler : IMainSchemeRevealHandler
    {
        public void OnMainSchemeRevealed(CardRuntime rt, Card scheme) { rt.Game.W94ResolveAccusation(scheme); }
    }

    [CardHandler("50169b", Trigger = CardTrigger.MainSchemeReveal)]
    public sealed class W94FightingZemoHandler : IMainSchemeRevealHandler
    {
        public void OnMainSchemeRevealed(CardRuntime rt, Card scheme) { rt.Game.W94ResolveFightingZemo(scheme); }
    }

    // ── 장착 (마지못한 적 · 바론 제모의 검은 빌런 장착 기본 경로)

    [CardHandler("50171", Trigger = CardTrigger.Attach)]
    public sealed class W94ReluctantFoeHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W94AttachReluctantFoe(attachment); }
    }

    // ── 하수인 격파 (S.H.I.E.L.D. 요원 · 병사)

    [CardHandler("50172", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("50178", Trigger = CardTrigger.MinionDefeat)]
    public sealed class W94ShieldMinionDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W94AgentOrTrooperDefeated(minion); }
    }

    // ── 부가 음모 (분열된 충성 · 지원 기반 약화 격파 / 공식 제명 등장)

    [CardHandler("50173", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("50174", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W94ZemoSideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W94SideSchemeDefeated(scheme); }
    }

    [CardHandler("50180", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W94DisavowedHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme) { rt.Game.W94DisavowedEnter(scheme); }
    }

    // ── 배반 (지략 대결 · 힘이 정의다 · 목적이 수단을 정당화한다 · A.I.M. 방해)

    [CardHandler("50175", Trigger = CardTrigger.Treachery)]
    public sealed class W94BattleOfWitsHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W94BattleOfWits(treachery); }
    }

    [CardHandler("50176", Trigger = CardTrigger.Treachery)]
    public sealed class W94MightMakesRightHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W94MightMakesRight(treachery); }
    }

    [CardHandler("50177", Trigger = CardTrigger.Treachery)]
    public sealed class W94EndsJustifyMeansHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W94EndsJustifyMeans(treachery); }
    }

    [CardHandler("50184a", Trigger = CardTrigger.Treachery)]
    [CardHandler("50184b", Trigger = CardTrigger.Treachery)]
    [CardHandler("50184c", Trigger = CardTrigger.Treachery)]
    public sealed class W94AimInterferenceHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W94AimInterference(treachery, false); }
    }

    // ── ★ 부스트 (A.I.M. 방해 — 공개될 때 능력을 해결한다)

    [CardHandler("50184a", Trigger = CardTrigger.Boost)]
    [CardHandler("50184b", Trigger = CardTrigger.Boost)]
    [CardHandler("50184c", Trigger = CardTrigger.Boost)]
    public sealed class W94AimInterferenceBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W94AimInterference(boost, true);
        }
    }
}
