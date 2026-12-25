namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 9 — 블랙 팬서(슈리) 영웅 팩(코드 51)
    //  규칙 본체는 Wave95.cs · Wave95Cards.cs 의 W95* 헬퍼가 갖고,
    //  핸들러는 입구만 부른다. [CardHandler] 속성으로 자동 등록된다(팩 지정 없음).
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트 (발톱 강타 · 은밀한 사냥 · 와칸다 포에버! · 잠입 · 팬서의 심장)

    [CardHandler("51003", Trigger = CardTrigger.Event)]
    [CardHandler("51004", Trigger = CardTrigger.Event)]
    [CardHandler("51005", Trigger = CardTrigger.Event)]
    [CardHandler("51015", Trigger = CardTrigger.Event)]
    [CardHandler("51025", Trigger = CardTrigger.Event)]
    public sealed class W95EventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.W95ResolveEvent(card);
        }
    }

    /// <summary>히어로 행동 이벤트는 히어로 형태에서만. 팬서의 심장은 팀업 조건도 본다.</summary>
    [CardHandler("51003", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("51004", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("51005", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("51015", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("51025", Trigger = CardTrigger.PlayBlock)]
    public sealed class W95HeroActionBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.Hero)
                return Josa.Eun(card.Name) + " 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
            return rt.Game.W95PlayBlock(card);
        }
    }

    // ── 서포트·업그레이드 활성화 (코끼리 코 · 라몬다 여왕 · 아자-아단나 · 도라 밀라제 · 에너지 곤봉)
    //    지속·반응·난입 전용 카드(더 래프트 · 투명 장비 · 함정 수사 · 표적 관측수 ·
    //    [[블랙 팬서]] 업그레이드 · 구원)도 클릭 시 안내를 낸다.

    [CardHandler("51007", Trigger = CardTrigger.Activate)]
    [CardHandler("51008", Trigger = CardTrigger.Activate)]
    [CardHandler("51009", Trigger = CardTrigger.Activate)]
    [CardHandler("51010", Trigger = CardTrigger.Activate)]
    [CardHandler("51011", Trigger = CardTrigger.Activate)]
    [CardHandler("51012", Trigger = CardTrigger.Activate)]
    [CardHandler("51013", Trigger = CardTrigger.Activate)]
    [CardHandler("51018", Trigger = CardTrigger.Activate)]
    [CardHandler("51019", Trigger = CardTrigger.Activate)]
    [CardHandler("51021", Trigger = CardTrigger.Activate)]
    [CardHandler("51030", Trigger = CardTrigger.Activate)]
    [CardHandler("51036", Trigger = CardTrigger.Activate)]
    [CardHandler("51038", Trigger = CardTrigger.Activate)]
    [CardHandler("51040", Trigger = CardTrigger.Activate)]
    public sealed class W95ActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W95Activate(card); }
    }

    // ── 동료 등장 (매니폴드)

    [CardHandler("51014", Trigger = CardTrigger.AllyEnter)]
    public sealed class W95AllyEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W95AllyEnter(ally); }
    }

    // ── 배반 (비명 · 극한의 위험)

    [CardHandler("51035", Trigger = CardTrigger.Treachery)]
    [CardHandler("51042", Trigger = CardTrigger.Treachery)]
    public sealed class W95TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.W95Treachery(treachery);
        }
    }

    // ── ★부스트 (비명. 극한의 위험은 DrawBoostCards의 ExtraBoostCount에서 처리)

    [CardHandler("51035", Trigger = CardTrigger.Boost)]
    public sealed class W95BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W95Boost(boost);
        }
    }

    // ── 하수인 등장·격파 (M.U.S.I.C.)

    [CardHandler("51034", Trigger = CardTrigger.MinionEnter)]
    public sealed class W95MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            rt.Game.W95MinionEnter(minion, rt.IsRevealed);
        }
    }

    [CardHandler("51034", Trigger = CardTrigger.MinionDefeat)]
    public sealed class W95MinionDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            rt.Game.W95MinionDefeat(minion);
        }
    }

    // ── 부가 음모 등장·격파 (조종당한 M.U.S.I.C.)

    [CardHandler("51033", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W95SideSchemeEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Game.W95SideSchemeEnter(scheme, rt.IsRevealed);
        }
    }

    [CardHandler("51033", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W95SideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W95SideSchemeDefeat(scheme);
        }
    }

    // ── 장착 (에너지 곤봉)

    [CardHandler("51040", Trigger = CardTrigger.Attach)]
    public sealed class W95AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W95Attach(attachment); }
    }
}
