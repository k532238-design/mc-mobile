namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 10 구간 F — 헤라클레스 영웅 팩(코드 59)
    //  규칙 본체는 Wave106.cs · Wave106Cards.cs 의 W106* 헬퍼가 갖고,
    //  핸들러는 입구만 부른다. [CardHandler] 속성으로 자동 등록된다(팩 지정 없음).
    //  등록 36건: Event 5 · PlayBlock 11 · Activate 13 · Treachery 1 ·
    //             MinionEnter 1 · MinionDefeat 1 · SideSchemeEnter 1 ·
    //             SideSchemeDefeat 2 · Attach 1
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트 (전투의 선물 · 제우스의 아들 · 아테나의 지혜 · 오래된 라이벌 · 무한한 체력)
    //    팀워크(59021)는 난입 전용이라 W63OfferTeamwork 별칭으로 해결한다.

    [CardHandler("59009", Trigger = CardTrigger.Event)]
    [CardHandler("59010", Trigger = CardTrigger.Event)]
    [CardHandler("59011", Trigger = CardTrigger.Event)]
    [CardHandler("59026", Trigger = CardTrigger.Event)]
    [CardHandler("59027", Trigger = CardTrigger.Event)]
    public sealed class W106EventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.W106ResolveEvent(card);
        }
    }

    /// <summary>히어로 행동·팀업·특성·일상 전용·난입 전용 플레이 제한.</summary>
    [CardHandler("59009", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("59010", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("59011", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("59021", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("59023", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("59024", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("59026", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("59027", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("59028", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("59032", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("59034", Trigger = CardTrigger.PlayBlock)]
    public sealed class W106PlayBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.W106PlayBlock(card);
        }
    }

    // ── 활성화 (아마데우스 조 · 신병 모집 · 어벤져스 본부 · 헬리캐리어 · 아테나에게 호소)
    //    자원·반응·난입 전용 카드(올림푸스 · 건틀릿 · 메이스 · 투구 · 사자 · 힘의 왕자 ·
    //    "내 복수를 해줘!" · 퀀캐리어)도 클릭 시 안내를 낸다.

    [CardHandler("59008", Trigger = CardTrigger.Activate)]
    [CardHandler("59012", Trigger = CardTrigger.Activate)]
    [CardHandler("59013", Trigger = CardTrigger.Activate)]
    [CardHandler("59014", Trigger = CardTrigger.Activate)]
    [CardHandler("59015", Trigger = CardTrigger.Activate)]
    [CardHandler("59016", Trigger = CardTrigger.Activate)]
    [CardHandler("59017", Trigger = CardTrigger.Activate)]
    [CardHandler("59023", Trigger = CardTrigger.Activate)]
    [CardHandler("59024", Trigger = CardTrigger.Activate)]
    [CardHandler("59032", Trigger = CardTrigger.Activate)]
    [CardHandler("59033", Trigger = CardTrigger.Activate)]
    [CardHandler("59034", Trigger = CardTrigger.Activate)]
    [CardHandler("59035", Trigger = CardTrigger.Activate)]
    public sealed class W106ActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W106Activate(card); }
    }

    // ── 배반 (전쟁의 신)

    [CardHandler("59040", Trigger = CardTrigger.Treachery)]
    public sealed class W106TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.W106Treachery(treachery);
        }
    }

    // ── 하수인 등장·격파 (헤카테)

    [CardHandler("59042", Trigger = CardTrigger.MinionEnter)]
    public sealed class W106MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Game.W106MinionEnter(minion, rt.IsRevealed);
        }
    }

    [CardHandler("59042", Trigger = CardTrigger.MinionDefeat)]
    public sealed class W106MinionDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            rt.Game.W106MinionDefeat(minion);
        }
    }

    // ── 부가 음모 등장·격파 (올림푸스의 불화 · 만인 대 만인 · 떠도는 폭도들)

    [CardHandler("59038", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W106SideSchemeEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Game.W106SideSchemeEnter(scheme, rt.IsRevealed);
        }
    }

    [CardHandler("59041", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("59045", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W106SideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W106SideSchemeDefeat(scheme);
        }
    }

    // ── 장착 (아레스의 도끼)

    [CardHandler("59039", Trigger = CardTrigger.Attach)]
    public sealed class W106AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            return rt.Game.W106Attach(attachment);
        }
    }
}
