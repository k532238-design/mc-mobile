namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 11 구간 D — 제시카 존스 영웅 팩(코드 61)
    //  규칙 본체는 Wave114.cs · Wave114Cards.cs 의 W114* 헬퍼가 갖고,
    //  핸들러는 입구만 부른다. [CardHandler] 속성으로 자동 등록된다(팩 지정 없음).
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트 ("큰 실수야!" · 염탐하기 · 전략 회의 · 삶의 기쁨 · 깨지지 않는 유대)
    //    반응 전용(돌파 · 법을 집행하다)은 반응 창에서 직접 해결한다.

    [CardHandler("61004", Trigger = CardTrigger.Event)]
    [CardHandler("61005", Trigger = CardTrigger.Event)]
    [CardHandler("61006", Trigger = CardTrigger.Event)]
    [CardHandler("61018", Trigger = CardTrigger.Event)]
    [CardHandler("61019", Trigger = CardTrigger.Event)]
    [CardHandler("61026", Trigger = CardTrigger.Event)]
    [CardHandler("61027", Trigger = CardTrigger.Event)]
    public sealed class W114EventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.W114ResolveEvent(card);
        }
    }

    /// <summary>히어로/일상 행동·반응 전용·팀업·전제 조건·장착 대상 플레이 제한.</summary>
    [CardHandler("61002", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("61004", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("61005", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("61006", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("61014", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("61018", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("61027", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("61029", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("61040", Trigger = CardTrigger.PlayBlock)]
    public sealed class W114PlayBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.W114PlayBlock(card);
        }
    }

    // ── 활성화 (루크 케이지 · 은혜 요청 · 4K 디지털 캠코더 · 잠복 ·
    //    스파이더우먼 · 스쿼럴 걸 · 갈고리 발사기 · 워라밸 · 암시 3종)
    //    지속·반응 전용 카드도 클릭 시 안내를 낸다.

    [CardHandler("61002", Trigger = CardTrigger.Activate)]
    [CardHandler("61003", Trigger = CardTrigger.Activate)]
    [CardHandler("61008", Trigger = CardTrigger.Activate)]
    [CardHandler("61009", Trigger = CardTrigger.Activate)]
    [CardHandler("61010", Trigger = CardTrigger.Activate)]
    [CardHandler("61011", Trigger = CardTrigger.Activate)]
    [CardHandler("61012", Trigger = CardTrigger.Activate)]
    [CardHandler("61013", Trigger = CardTrigger.Activate)]
    [CardHandler("61014", Trigger = CardTrigger.Activate)]
    [CardHandler("61016", Trigger = CardTrigger.Activate)]
    [CardHandler("61017", Trigger = CardTrigger.Activate)]
    [CardHandler("61023", Trigger = CardTrigger.Activate)]
    [CardHandler("61024", Trigger = CardTrigger.Activate)]
    [CardHandler("61030", Trigger = CardTrigger.Activate)]
    [CardHandler("61033a", Trigger = CardTrigger.Activate)]
    [CardHandler("61033b", Trigger = CardTrigger.Activate)]
    [CardHandler("61033c", Trigger = CardTrigger.Activate)]
    [CardHandler("61035", Trigger = CardTrigger.Activate)]
    [CardHandler("61040", Trigger = CardTrigger.Activate)]
    public sealed class W114ActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W114Activate(card); }
    }

    // ── 동료 등장 (루크 케이지 · 캡틴 마블 · 스쿼럴 걸)

    [CardHandler("61003", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("61015", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("61017", Trigger = CardTrigger.AllyEnter)]
    public sealed class W114AllyEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W114AllyEnter(ally); }
    }

    // ── 장착 (완화된 위협 — 카드 하나)

    [CardHandler("61040", Trigger = CardTrigger.Attach)]
    public sealed class W114AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W114Attach(attachment); }
    }

    // ── 부가 음모 등장 (불굴의 의지 — 공개될 때 암시 카운터)

    [CardHandler("61032", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W114SideSchemeEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Game.W114SideSchemeEnter(scheme, rt.IsRevealed);
        }
    }
}
