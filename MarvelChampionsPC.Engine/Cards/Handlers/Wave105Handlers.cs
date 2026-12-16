using System.Collections.Generic;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 10 구간 E — 원더맨 영웅 팩(코드 58)
    //  규칙 본체는 Wave105.cs · Wave105Cards.cs 의 W105* 헬퍼가 갖고,
    //  핸들러는 입구만 부른다. [CardHandler] 속성으로 자동 등록된다(팩 지정 없음).
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트 (능동적 이타주의 · 이온 블라스트 · 별에 홀린 · 전장의 자비 ·
    //    폭탄 투하[재판 42029] · 모든 곳에서 동시에)
    //    난입 전용(뭉치면 강하다 · 합동 공격 · 무력화 방어)은 난입 창에서 직접 해결한다.

    [CardHandler("58003", Trigger = CardTrigger.Event)]
    [CardHandler("58004", Trigger = CardTrigger.Event)]
    [CardHandler("58005", Trigger = CardTrigger.Event)]
    [CardHandler("58016", Trigger = CardTrigger.Event)]
    [CardHandler("58017", Trigger = CardTrigger.Event)]
    [CardHandler("58018", Trigger = CardTrigger.Event)]
    [CardHandler("58019", Trigger = CardTrigger.Event)]
    [CardHandler("58020", Trigger = CardTrigger.Event)]
    [CardHandler("58033", Trigger = CardTrigger.Event)]
    public sealed class W105EventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.W105ResolveEvent(card);
        }
    }

    /// <summary>히어로 행동·특성·장착 대상·난입 전용·평화주의 플레이 제한.</summary>
    [CardHandler("58002", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58003", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58004", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58005", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58016", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58017", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58018", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58019", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58020", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58030", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58031", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58032", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58033", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("58034", Trigger = CardTrigger.PlayBlock)]
    public sealed class W105PlayBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.W105PlayBlock(card);
        }
    }

    // ── 서포트·업그레이드·의무 활성화 (원더 팬클럽 · 평화주의 · 어벤져스 본부)
    //    지속·반응·난입·자원 전용 카드도 클릭 시 안내를 낸다.

    [CardHandler("58002", Trigger = CardTrigger.Activate)]
    [CardHandler("58007", Trigger = CardTrigger.Activate)]
    [CardHandler("58008", Trigger = CardTrigger.Activate)]
    [CardHandler("58009", Trigger = CardTrigger.Activate)]
    [CardHandler("58010", Trigger = CardTrigger.Activate)]
    [CardHandler("58011", Trigger = CardTrigger.Activate)]
    [CardHandler("58021", Trigger = CardTrigger.Activate)]
    [CardHandler("58024", Trigger = CardTrigger.Activate)]
    [CardHandler("58025", Trigger = CardTrigger.Activate)]
    [CardHandler("58030", Trigger = CardTrigger.Activate)]
    [CardHandler("58031", Trigger = CardTrigger.Activate)]
    [CardHandler("58032", Trigger = CardTrigger.Activate)]
    [CardHandler("58034", Trigger = CardTrigger.Activate)]
    public sealed class W105ActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W105Activate(card); }
    }

    // ── 동료 등장 (파이어버드 · 호크아이 · 스칼렛 위치 · 센트리)

    [CardHandler("58012", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("58013", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("58014", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("58015", Trigger = CardTrigger.AllyEnter)]
    public sealed class W105AllyEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W105AllyEnter(ally); }
    }

    // ── 장착 (십자포화 — 하수인 · 합동 작전 — 조우 카드)

    [CardHandler("58030", Trigger = CardTrigger.Attach)]
    [CardHandler("58032", Trigger = CardTrigger.Attach)]
    public sealed class W105AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W105Attach(attachment); }
    }

    // ── 자원 (제트 벨트 — 미스터 할리우드는 초과 지불 창에서만 제시)

    [CardHandler("58008", Trigger = CardTrigger.Resource)]
    public sealed class W105ResourceHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            return rt.Game.W105AddResourceOption(card, playing, opts);
        }
    }

    // ── 배반 (낫 일격 · 죽음은 죽지 않는다)

    [CardHandler("58028", Trigger = CardTrigger.Treachery)]
    [CardHandler("58029", Trigger = CardTrigger.Treachery)]
    public sealed class W105TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.W105Treachery(treachery);
        }
    }

    // ── ★부스트 (죽음은 죽지 않는다)

    [CardHandler("58029", Trigger = CardTrigger.Boost)]
    public sealed class W105BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W105Boost(boost);
        }
    }
}
