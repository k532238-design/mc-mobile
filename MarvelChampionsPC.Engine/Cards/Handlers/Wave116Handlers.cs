namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 11 구간 F — 엘렉트라 영웅 팩(코드 63)
    //  규칙 본체는 Wave116.cs · Wave116Cards.cs 의 W116* 헬퍼가 갖고,
    //  핸들러는 입구만 부른다. [CardHandler] 속성으로 자동 등록된다(팩 지정 없음).
    //  등록 45건: Event 8 · PlayBlock 11 · Activate 11 · AllyEnter 1 ·
    //             Treachery 6 · Boost 7 · Attach 1
    //  (닌자 덱 셋업·악당 부스트·형태 전환·의무·정확 격파·은신 숙련·네메시스 보정은
    //   Wave116.cs 상단의 공용 파일 훅으로 연결한다.)
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트 (곡예 실력 · 치명적인 일격 · 은밀한 이동 · 사이 일격 ·
    //    콤보 공격 · 연쇄 반응 · 신경 타격 · 그림자 사냥)

    [CardHandler("63006", Trigger = CardTrigger.Event)]
    [CardHandler("63007", Trigger = CardTrigger.Event)]
    [CardHandler("63008", Trigger = CardTrigger.Event)]
    [CardHandler("63009", Trigger = CardTrigger.Event)]
    [CardHandler("63017", Trigger = CardTrigger.Event)]
    [CardHandler("63018", Trigger = CardTrigger.Event)]
    [CardHandler("63019", Trigger = CardTrigger.Event)]
    [CardHandler("63023", Trigger = CardTrigger.Event)]
    public sealed class W116EventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.W116ResolveEvent(card);
        }
    }

    /// <summary>히어로 행동·전제 조건·팀업 플레이 제한.</summary>
    [CardHandler("63006", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("63007", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("63008", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("63009", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("63013", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("63017", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("63018", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("63019", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("63020", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("63023", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("63027", Trigger = CardTrigger.PlayBlock)]
    public sealed class W116PlayBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.W116PlayBlock(card);
        }
    }

    // ── 활성화 (엘렉트라의 사이 · 샹치 · 수리검 · 악마와의 춤 · 핸드의 세뇌 · 핸드 카타나)
    //    난입·반응 전용 카드(부활 제단 · 화이트 타이거 · 핸드와의 과거 · 은신 숙련 ·
    //    전투의 흐름)도 클릭 시 안내를 낸다.

    [CardHandler("63010", Trigger = CardTrigger.Activate)]
    [CardHandler("63011", Trigger = CardTrigger.Activate)]
    [CardHandler("63012", Trigger = CardTrigger.Activate)]
    [CardHandler("63013", Trigger = CardTrigger.Activate)]
    [CardHandler("63014", Trigger = CardTrigger.Activate)]
    [CardHandler("63015", Trigger = CardTrigger.Activate)]
    [CardHandler("63020", Trigger = CardTrigger.Activate)]
    [CardHandler("63021", Trigger = CardTrigger.Activate)]
    [CardHandler("63027", Trigger = CardTrigger.Activate)]
    [CardHandler("63028", Trigger = CardTrigger.Activate)]
    [CardHandler("63031", Trigger = CardTrigger.Activate)]
    public sealed class W116ActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W116Activate(card); }
    }

    // ── 동료 등장 (샹치 링 카운터 10)

    [CardHandler("63015", Trigger = CardTrigger.AllyEnter)]
    public sealed class W116AllyEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W116AllyEnter(ally); }
    }

    // ── 배반 (표창 · 닌자 일격 · 닌자 은신술 · 배후 공격 · 주의 돌리기 · 파괴 공작)

    [CardHandler("63002", Trigger = CardTrigger.Treachery)]
    [CardHandler("63003", Trigger = CardTrigger.Treachery)]
    [CardHandler("63004", Trigger = CardTrigger.Treachery)]
    [CardHandler("63035", Trigger = CardTrigger.Treachery)]
    [CardHandler("63036", Trigger = CardTrigger.Treachery)]
    [CardHandler("63037", Trigger = CardTrigger.Treachery)]
    public sealed class W116TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.W116Treachery(treachery);
        }
    }

    // ── ★부스트 (닌자 3종 · 아카 · 연결 배반 3종) — 팩 지정 없이 코어 디스패치로 받는다.

    [CardHandler("63002", Trigger = CardTrigger.Boost)]
    [CardHandler("63003", Trigger = CardTrigger.Boost)]
    [CardHandler("63004", Trigger = CardTrigger.Boost)]
    [CardHandler("63029", Trigger = CardTrigger.Boost)]
    [CardHandler("63035", Trigger = CardTrigger.Boost)]
    [CardHandler("63036", Trigger = CardTrigger.Boost)]
    [CardHandler("63037", Trigger = CardTrigger.Boost)]
    public sealed class W116BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W116Boost(boost, attackDealtDamage);
        }
    }

    // ── 장착 (핸드 카타나)

    [CardHandler("63031", Trigger = CardTrigger.Attach)]
    public sealed class W116AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            return rt.Game.W116Attach(attachment);
        }
    }
}
