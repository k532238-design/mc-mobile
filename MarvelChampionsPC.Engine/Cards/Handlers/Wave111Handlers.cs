namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 11 구간 A — Fear No Evil 영웅부(60001~60064, 데어데블·에코)
    //  규칙 본체는 Wave111.cs · Wave111Cards.cs 의 W111* 헬퍼가 갖고,
    //  핸들러는 입구만 부른다. [CardHandler] 속성으로 자동 등록된다(팩 지정 없음).
    //  난입 전용 이벤트(60049 주목 끌기 · 60051 강력한 펀치)는 Wave111.cs 의
    //  적 공격 선언 난입 창에서 제시하므로 이벤트 핸들러를 등록하지 않는다.
    //  사진 기억 반사(60040a/b/c)는 PlayCardCore 시작 훅(W111TryPhotographic)이 맡는다.
    //  감각 업그레이드(60002~60006)는 감각 덱에서만 플레이되므로 이벤트/장착
    //  핸들러가 없고, 클릭 활성화 안내만 등록한다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트 (반대 신문 · 증언 청취 · 살아있는 거짓말 탐지기 · 난장판 ·
    //    적을 알라 · 녹화 영상 연구 · 1인 군대 · 위험을 무릅쓰고 · 악을 보지도 듣지도 말라)

    [CardHandler("60008", Trigger = CardTrigger.Event)]
    [CardHandler("60009", Trigger = CardTrigger.Event)]
    [CardHandler("60010", Trigger = CardTrigger.Event)]
    [CardHandler("60011", Trigger = CardTrigger.Event)]
    [CardHandler("60023", Trigger = CardTrigger.Event)]
    [CardHandler("60041", Trigger = CardTrigger.Event)]
    [CardHandler("60048", Trigger = CardTrigger.Event)]
    [CardHandler("60050", Trigger = CardTrigger.Event)]
    [CardHandler("60055", Trigger = CardTrigger.Event)]
    public sealed class W111EventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.W111ResolveEvent(card, pay);
        }
    }

    /// <summary>히어로/일상 행동·난입 전용·장착 대상·팀업 조건 차단.</summary>
    [CardHandler("60008", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60009", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60011", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60023", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60025", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60026", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60031", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60040a", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60040b", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60040c", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60048", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60049", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60050", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60051", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("60055", Trigger = CardTrigger.PlayBlock)]
    public sealed class W111PlayBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.W111PlayBlock(card);
        }
    }

    // ── 서포트·업그레이드·동료 활성화 (포기 넬슨 · 캐런 페이지 · 빌리 클럽 ·
    //    두려움을 모르는 사나이 · 클록 · 비상 계획 · 악마와의 춤 · 도난당한 사이 ·
    //    레즈 · 안무 · 근육 기억) — 지속·반응·자원 전용 카드도 클릭 시 안내를 낸다.

    [CardHandler("60002", Trigger = CardTrigger.Activate)]
    [CardHandler("60003", Trigger = CardTrigger.Activate)]
    [CardHandler("60004", Trigger = CardTrigger.Activate)]
    [CardHandler("60005", Trigger = CardTrigger.Activate)]
    [CardHandler("60006", Trigger = CardTrigger.Activate)]
    [CardHandler("60013", Trigger = CardTrigger.Activate)]
    [CardHandler("60014", Trigger = CardTrigger.Activate)]
    [CardHandler("60015", Trigger = CardTrigger.Activate)]
    [CardHandler("60016", Trigger = CardTrigger.Activate)]
    [CardHandler("60017", Trigger = CardTrigger.Activate)]
    [CardHandler("60018", Trigger = CardTrigger.Activate)]
    [CardHandler("60020", Trigger = CardTrigger.Activate)]
    [CardHandler("60025", Trigger = CardTrigger.Activate)]
    [CardHandler("60026", Trigger = CardTrigger.Activate)]
    [CardHandler("60027", Trigger = CardTrigger.Activate)]
    [CardHandler("60028", Trigger = CardTrigger.Activate)]
    [CardHandler("60029", Trigger = CardTrigger.Activate)]
    [CardHandler("60030", Trigger = CardTrigger.Activate)]
    [CardHandler("60031", Trigger = CardTrigger.Activate)]
    [CardHandler("60035", Trigger = CardTrigger.Activate)]
    [CardHandler("60038", Trigger = CardTrigger.Activate)]
    [CardHandler("60042", Trigger = CardTrigger.Activate)]
    [CardHandler("60043", Trigger = CardTrigger.Activate)]
    [CardHandler("60044", Trigger = CardTrigger.Activate)]
    [CardHandler("60045", Trigger = CardTrigger.Activate)]
    [CardHandler("60046", Trigger = CardTrigger.Activate)]
    [CardHandler("60047", Trigger = CardTrigger.Activate)]
    [CardHandler("60052", Trigger = CardTrigger.Activate)]
    [CardHandler("60053", Trigger = CardTrigger.Activate)]
    [CardHandler("60054", Trigger = CardTrigger.Activate)]
    public sealed class W111ActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W111Activate(card); }
    }

    // ── 배반 (표적을 노리다 · 킹핀의 졸개)

    [CardHandler("60036", Trigger = CardTrigger.Treachery)]
    [CardHandler("60064", Trigger = CardTrigger.Treachery)]
    public sealed class W111TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.W111Treachery(treachery);
        }
    }

    // ── ★부스트 (도난당한 사이 · 배후 조종자)

    [CardHandler("60035", Trigger = CardTrigger.Boost)]
    [CardHandler("60062", Trigger = CardTrigger.Boost)]
    public sealed class W111BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W111Boost(boost);
        }
    }

    // ── 장착 (도난당한 사이 — 공격이 가장 높은 적)

    [CardHandler("60035", Trigger = CardTrigger.Attach)]
    public sealed class W111AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W111Attach(attachment); }
    }

    // ── 하수인 등장 (불스아이 공개될 때)

    [CardHandler("60033", Trigger = CardTrigger.MinionEnter)]
    public sealed class W111MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Game.W111MinionEnter(minion, rt.IsRevealed);
        }
    }

    // ── 부가 음모 등장 (배후 조종자 공개될 때 킹핀 찾기)

    [CardHandler("60062", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W111SideSchemeEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Game.W111SideSchemeEnter(scheme, rt.IsRevealed);
        }
    }
}
