using System.Collections.Generic;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 11 구간 G — 아이언 피스트 영웅 팩(코드 64)
    //  규칙 본체는 Wave117.cs · Wave117Cards.cs 의 W117* 헬퍼가 갖고,
    //  핸들러는 입구만 부른다. [CardHandler] 속성으로 자동 등록된다(팩 지정 없음).
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트 (심호흡 · 드래곤 펀치 · 분노의 주먹 · 만물의 이치 · 사기 저하 ·
    //    정권 지르기, 역정권 지르기 · 파워 맨과 아이언 피스트 · 선 같은 평온)
    //    반항(64015)은 난입 전용이라 부스트 공개 창(W117OfferDefiance)에서 직접 해결한다.

    [CardHandler("64002", Trigger = CardTrigger.Event)]
    [CardHandler("64003", Trigger = CardTrigger.Event)]
    [CardHandler("64004", Trigger = CardTrigger.Event)]
    [CardHandler("64005", Trigger = CardTrigger.Event)]
    [CardHandler("64015", Trigger = CardTrigger.Event)]
    [CardHandler("64016", Trigger = CardTrigger.Event)]
    [CardHandler("64023", Trigger = CardTrigger.Event)]
    [CardHandler("64024", Trigger = CardTrigger.Event)]
    [CardHandler("64031", Trigger = CardTrigger.Event)]
    public sealed class W117EventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Game.W117ResolveEvent(card);
        }
    }

    /// <summary>히어로 행동·난입 전용·팀업·전제 조건 플레이 제한.</summary>
    [CardHandler("64002", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("64003", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("64004", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("64005", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("64015", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("64016", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("64023", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("64024", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("64025", Trigger = CardTrigger.PlayBlock)]
    public sealed class W117PlayBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.W117PlayBlock(card);
        }
    }

    // ── 서포트·업그레이드·동료 활성화 (레이 쿵 · 아이언 피스트의 책 · 테크닉 3종 ·
    //    야간 간호사 · 천둥 도장)
    //    지속·반응·난입·자원 전용 카드도 클릭 시 안내를 낸다.

    [CardHandler("64006", Trigger = CardTrigger.Activate)]
    [CardHandler("64007", Trigger = CardTrigger.Activate)]
    [CardHandler("64008", Trigger = CardTrigger.Activate)]
    [CardHandler("64009", Trigger = CardTrigger.Activate)]
    [CardHandler("64010", Trigger = CardTrigger.Activate)]
    [CardHandler("64011", Trigger = CardTrigger.Activate)]
    [CardHandler("64012", Trigger = CardTrigger.Activate)]
    [CardHandler("64013", Trigger = CardTrigger.Activate)]
    [CardHandler("64014", Trigger = CardTrigger.Activate)]
    [CardHandler("64017", Trigger = CardTrigger.Activate)]
    [CardHandler("64018", Trigger = CardTrigger.Activate)]
    [CardHandler("64019", Trigger = CardTrigger.Activate)]
    [CardHandler("64020", Trigger = CardTrigger.Activate)]
    [CardHandler("64021", Trigger = CardTrigger.Activate)]
    [CardHandler("64022", Trigger = CardTrigger.Activate)]
    [CardHandler("64025", Trigger = CardTrigger.Activate)]
    [CardHandler("64026", Trigger = CardTrigger.Activate)]
    [CardHandler("64030", Trigger = CardTrigger.Activate)]
    [CardHandler("64032", Trigger = CardTrigger.Activate)]
    public sealed class W117ActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W117Activate(card); }
    }

    // ── 동료 등장 (친절한 행인 · 루크 케이지 강인함)

    [CardHandler("64013", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("64022", Trigger = CardTrigger.AllyEnter)]
    public sealed class W117AllyEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W117AllyEnter(ally); }
    }

    // ── 자원 (기의 방향 전환 — 디펜더스 손패 자원은 W117AddResourceOptions 훅)

    [CardHandler("64012", Trigger = CardTrigger.Resource)]
    public sealed class W117ResourceHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            return rt.Game.W117AddResourceOption(card, playing, opts);
        }
    }

    // ── 네메시스 (다보스 등장 · 학의 딸 격파)

    [CardHandler("64027", Trigger = CardTrigger.MinionEnter)]
    public sealed class W117MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { rt.Game.W117OnDavosEnter(minion); }
    }

    [CardHandler("64028", Trigger = CardTrigger.MinionDefeat)]
    public sealed class W117MinionDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W117OnCraneDefeated(minion); }
    }

    // ── ★부스트 (학의 딸 — 활성화 뒤 다보스 아래에 끼우기)

    [CardHandler("64028", Trigger = CardTrigger.Boost)]
    public sealed class W117BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W117BoostCrane(boost);
        }
    }
}
