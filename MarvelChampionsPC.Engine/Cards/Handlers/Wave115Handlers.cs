namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 11 구간 E — 루크 케이지 영웅 팩(코드 62)
    //  규칙 본체는 Wave115.cs · Wave115Cards.cs 의 W115* 헬퍼가 갖고,
    //  핸들러는 입구만 부른다. [CardHandler] 속성으로 자동 등록된다(팩 지정 없음).
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트 (할렘의 영웅 · 강냉이 너클 · 내 곁에 서! · 스위트 크리스마스! ·
    //    다이나믹 듀오 · 파워 맨과 아이언 피스트 · 깨지지 않는 유대 · 체격 우위 · 관찰하기)
    //    맞서다(62015)는 히어로 반응이라 방어 뒤 창에서 직접 해결한다.

    [CardHandler("62003", Trigger = CardTrigger.Event)]
    [CardHandler("62004", Trigger = CardTrigger.Event)]
    [CardHandler("62005", Trigger = CardTrigger.Event)]
    [CardHandler("62006", Trigger = CardTrigger.Event)]
    [CardHandler("62015", Trigger = CardTrigger.Event)]
    [CardHandler("62022", Trigger = CardTrigger.Event)]
    [CardHandler("62023", Trigger = CardTrigger.Event)]
    [CardHandler("62024", Trigger = CardTrigger.Event)]
    [CardHandler("62034", Trigger = CardTrigger.Event)]
    [CardHandler("62035", Trigger = CardTrigger.Event)]
    public sealed class W115EventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.W115ResolveEvent(card);
        }
    }

    /// <summary>히어로 행동·팀업·장착 대상·반응 전용 플레이 제한.</summary>
    [CardHandler("62003", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("62004", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("62005", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("62006", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("62009", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("62015", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("62023", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("62024", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("62034", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("62035", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("62037", Trigger = CardTrigger.PlayBlock)]
    public sealed class W115PlayBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.W115PlayBlock(card);
        }
    }

    // ── 서포트·업그레이드·장착물 활성화 (버스타인 프로세스 · 방어 진형 · 강화 턱)
    //    지속·반응·난입 전용 카드도 클릭 시 안내를 낸다.

    [CardHandler("62007", Trigger = CardTrigger.Activate)]
    [CardHandler("62008", Trigger = CardTrigger.Activate)]
    [CardHandler("62009", Trigger = CardTrigger.Activate)]
    [CardHandler("62010", Trigger = CardTrigger.Activate)]
    [CardHandler("62011", Trigger = CardTrigger.Activate)]
    [CardHandler("62018", Trigger = CardTrigger.Activate)]
    [CardHandler("62019", Trigger = CardTrigger.Activate)]
    [CardHandler("62028", Trigger = CardTrigger.Activate)]
    [CardHandler("62031", Trigger = CardTrigger.Activate)]
    [CardHandler("62036", Trigger = CardTrigger.Activate)]
    [CardHandler("62037", Trigger = CardTrigger.Activate)]
    public sealed class W115ActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W115Activate(card); }
    }

    // ── 동료 등장 (쉬헐크 — 아이덴티티에게 강인함)
    //    미스티 나이트·발키리·쉬헐크의 강인함 키워드는 본문 파서가 맡는다.

    [CardHandler("62021", Trigger = CardTrigger.AllyEnter)]
    public sealed class W115AllyEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W115AllyEnter(ally); }
    }

    // ── 장착 (매를 벌다 — 하수인 · 강화 턱 — 코튼마우스/빌런 · 검은 띠 — 우호 캐릭터)

    [CardHandler("62009", Trigger = CardTrigger.Attach)]
    [CardHandler("62031", Trigger = CardTrigger.Attach)]
    [CardHandler("62037", Trigger = CardTrigger.Attach)]
    public sealed class W115AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W115Attach(attachment); }
    }

    // ── 부가 음모 격파 (독기 어린 속삭임)

    [CardHandler("62030", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W115SideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W115SideSchemeDefeated(scheme);
        }
    }

    // ── ★부스트 (코튼마우스 · 독기 어린 속삭임 · 아스프)

    [CardHandler("62029", Trigger = CardTrigger.Boost)]
    [CardHandler("62030", Trigger = CardTrigger.Boost)]
    [CardHandler("62032", Trigger = CardTrigger.Boost)]
    public sealed class W115BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W115Boost(boost);
        }
    }
}
