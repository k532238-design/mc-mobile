namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 10 구간 A — 시빌 워 영웅부(56001~56058, 티그라·헐클링)
    //  규칙 본체는 Wave101.cs · Wave101Cards.cs 의 W101* 헬퍼가 갖고,
    //  핸들러는 입구만 부른다. [CardHandler] 속성으로 자동 등록된다(팩 지정 없음).
    //  난입 전용 이벤트(56017 거침없는 일격 · 56038 중장갑 방어 ·
    //  56047 "하루 종일 할 수도 있어" · 56050 양날의 검)는 Wave101.cs 의
    //  기본 공격/방어 난입 창에서 제시하므로 이벤트 핸들러를 등록하지 않는다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트 (이빨과 발톱 · 고양이 감각 · "덤벼!" · 일격 필살 ·
    //    형태 변환 일격 · 사칭 · 형태 변환자 · 도발 · 태클 · 상황 파악)

    [CardHandler("56008", Trigger = CardTrigger.Event)]
    [CardHandler("56009", Trigger = CardTrigger.Event)]
    [CardHandler("56015", Trigger = CardTrigger.Event)]
    [CardHandler("56016", Trigger = CardTrigger.Event)]
    [CardHandler("56037", Trigger = CardTrigger.Event)]
    [CardHandler("56039", Trigger = CardTrigger.Event)]
    [CardHandler("56040", Trigger = CardTrigger.Event)]
    [CardHandler("56048", Trigger = CardTrigger.Event)]
    [CardHandler("56049", Trigger = CardTrigger.Event)]
    [CardHandler("56053", Trigger = CardTrigger.Event)]
    public sealed class W101EventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.W101ResolveEvent(card, pay);
        }
    }

    /// <summary>히어로 행동·추가 비용·대상 조건 차단.</summary>
    [CardHandler("56007", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56008", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56009", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56015", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56016", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56017", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56019", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56037", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56038", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56039", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56040", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56047", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56048", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56049", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("56050", Trigger = CardTrigger.PlayBlock)]
    public sealed class W101PlayBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.W101PlayBlock(card);
        }
    }

    // ── 서포트·업그레이드 활성화 (관할 본부 · 알트먼 거주지 · 야간 간호사)
    //    지속·반응·자원 전용 카드도 클릭 시 안내를 낸다.

    [CardHandler("56003", Trigger = CardTrigger.Activate)]
    [CardHandler("56004", Trigger = CardTrigger.Activate)]
    [CardHandler("56005", Trigger = CardTrigger.Activate)]
    [CardHandler("56006", Trigger = CardTrigger.Activate)]
    [CardHandler("56012", Trigger = CardTrigger.Activate)]
    [CardHandler("56013", Trigger = CardTrigger.Activate)]
    [CardHandler("56014", Trigger = CardTrigger.Activate)]
    [CardHandler("56031", Trigger = CardTrigger.Activate)]
    [CardHandler("56032", Trigger = CardTrigger.Activate)]
    [CardHandler("56033", Trigger = CardTrigger.Activate)]
    [CardHandler("56034", Trigger = CardTrigger.Activate)]
    [CardHandler("56035", Trigger = CardTrigger.Activate)]
    [CardHandler("56036", Trigger = CardTrigger.Activate)]
    [CardHandler("56043", Trigger = CardTrigger.Activate)]
    [CardHandler("56044", Trigger = CardTrigger.Activate)]
    [CardHandler("56045", Trigger = CardTrigger.Activate)]
    [CardHandler("56046", Trigger = CardTrigger.Activate)]
    public sealed class W101ActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W101Activate(card); }
    }

    // ── 동료 등장 (문 나이트 · 스파이더걸 · 옐로재킷 · 위칸 · 브라더 부두)

    [CardHandler("56002", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("56011", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("56019", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("56030", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("56042", Trigger = CardTrigger.AllyEnter)]
    public sealed class W101AllyEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W101AllyEnter(ally); }
    }

    // ── 배반 (넌 나랑 간다!)

    [CardHandler("56058", Trigger = CardTrigger.Treachery)]
    public sealed class W101TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.W101Treachery(treachery);
        }
    }

    // ── ★부스트 (더 후드의 망토 · 마담 마스크)

    [CardHandler("56026", Trigger = CardTrigger.Boost)]
    [CardHandler("56027", Trigger = CardTrigger.Boost)]
    public sealed class W101BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W101Boost(boost);
        }
    }

    // ── 장착 (더 후드의 망토 · 판타스틱 파워)

    [CardHandler("56026", Trigger = CardTrigger.Attach)]
    [CardHandler("56057", Trigger = CardTrigger.Attach)]
    public sealed class W101AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W101Attach(attachment); }
    }

    // ── 하수인 등장 (마담 마스크 공개될 때)

    [CardHandler("56027", Trigger = CardTrigger.MinionEnter)]
    public sealed class W101MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Game.W101MinionEnter(minion, rt.IsRevealed);
        }
    }

    // ── 부가 음모 격파 (스크럴 비즈니스 아래 카드 반환)

    [CardHandler("56056", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W101SideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W101SideSchemeDefeat(scheme);
        }
    }
}
