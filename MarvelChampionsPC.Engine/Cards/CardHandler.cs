using System;
using System.Collections.Generic;

namespace MarvelChampionsPC.Engine.Cards
{
    /// <summary>
    /// 특수 카드 핸들러 등록 표시. 한 클래스에 여러 번 붙여 여러 코드를 맡길 수 있다.
    /// 예: [CardHandler("04005", Trigger = CardTrigger.Event)]
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class CardHandlerAttribute : Attribute
    {
        public CardHandlerAttribute(string code) { Code = code; }

        /// <summary>이 핸들러가 맡는 카드 코드.</summary>
        public string Code { get; private set; }

        /// <summary>이 핸들러가 처리하는 시점(기본: 이벤트).</summary>
        public CardTrigger Trigger { get; set; } = CardTrigger.Event;

        /// <summary>같은 코드·시점에 핸들러가 여럿이면 작은 값이 먼저다.</summary>
        public int Order { get; set; } = 100;

        /// <summary>
        /// 이 핸들러가 속한 팩(`wave1b` · `wave2` …). 팩별 디스패처가 자기 팩만 처리하게 할 때 쓴다.
        /// null 이면 팩 구분 없이 어느 디스패처든 처리할 수 있다(3단계-① 카드).
        /// </summary>
        public string Pack { get; set; }
    }

    /// <summary>카드 핸들러 표식 인터페이스(직접 쓰지 않고 아래 기능 인터페이스를 쓴다).</summary>
    public interface ICardHandler
    {
    }

    /// <summary>이벤트 카드의 사용 효과를 직접 구현하는 핸들러.</summary>
    public interface IEventCardHandler : ICardHandler
    {
        void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay);
    }

    /// <summary>동료가 플레이 영역에 들어올 때의 효과를 직접 구현하는 핸들러.</summary>
    public interface IAllyEnterHandler : ICardHandler
    {
        void OnEnterPlay(CardRuntime rt, Card ally);
    }

    /// <summary>업그레이드·서포트·동료의 발동(클릭) 효과를 직접 구현하는 핸들러.</summary>
    public interface IActivateHandler : ICardHandler
    {
        void Activate(CardRuntime rt, Card card);
    }

    /// <summary>카드를 낼 수 없는 이유를 직접 판정하는 핸들러(있으면 null 이면 낼 수 있음).</summary>
    public interface IPlayBlockHandler : ICardHandler
    {
        string BlockReason(CardRuntime rt, Card card);
    }

    /// <summary>배반 카드의 '공개될 때' 효과를 직접 구현하는 핸들러.</summary>
    public interface ITreacheryHandler : ICardHandler
    {
        void ResolveWhenRevealed(CardRuntime rt, Card treachery);
    }

    /// <summary>부스트 카드로 뒤집혔을 때의 ★ 효과를 직접 구현하는 핸들러(카드가 스스로 처리한다).</summary>
    public interface IBoostHandler : ICardHandler
    {
        void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage);
    }

    /// <summary>하수인이 등장했을 때의 효과를 직접 구현하는 핸들러.</summary>
    public interface IMinionEnterHandler : ICardHandler
    {
        void OnMinionEnter(CardRuntime rt, Card minion);
    }

    /// <summary>하수인이 격파되었을 때의 효과를 직접 구현하는 핸들러.</summary>
    public interface IMinionDefeatHandler : ICardHandler
    {
        void OnMinionDefeated(CardRuntime rt, Card minion);
    }

    /// <summary>부가 음모가 등장했을 때의 효과를 직접 구현하는 핸들러.</summary>
    public interface ISideSchemeEnterHandler : ICardHandler
    {
        void OnSideSchemeEnter(CardRuntime rt, Card scheme);
    }

    /// <summary>부가 음모가 격파되었을 때의 효과를 직접 구현하는 핸들러.</summary>
    public interface ISideSchemeDefeatHandler : ICardHandler
    {
        void OnSideSchemeDefeated(CardRuntime rt, Card scheme);
    }

    /// <summary>장착 카드의 부착 대상을 직접 정하는 핸들러.</summary>
    public interface IAttachHandler : ICardHandler
    {
        /// <summary>부착했으면 true. false 면 AttachEncounter 가 기본 경로(빌런 등)로 넘어간다.</summary>
        bool Attach(CardRuntime rt, Card attachment);
    }

    /// <summary>의무 카드의 두 번째 선택지를 직접 구현하는 핸들러.</summary>
    public interface IObligationHandler : ICardHandler
    {
        void ResolveSecondOption(CardRuntime rt, Card obligation);
    }

    /// <summary>결제할 때 그 카드를 자원으로 쓸 수 있게 하는 핸들러(업그레이드·서포트).</summary>
    public interface IResourceHandler : ICardHandler
    {
        /// <summary>쓸 수 있으면 opts 에 자원 선택지를 하나 추가하고 true.</summary>
        bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts);
    }

    /// <summary>조우 카드 공개에 끼어들어 효과를 취소하는 난입(손패의 카드).</summary>
    public interface IInterruptHandler : ICardHandler
    {
        /// <summary>취소했으면 true — 공개된 카드의 효과를 해결하지 않는다.</summary>
        bool TryCancel(CardRuntime rt, Card handCard, Card treachery);
    }

    /// <summary>새 빌런 단계가 공개될 때의 효과를 직접 구현하는 핸들러.</summary>
    public interface IVillainRevealHandler : ICardHandler
    {
        /// <summary>
        /// 빌런 '공개될 때'. 함께 공개되어 화면에 알릴 카드 코드가 있으면 extras 에 넣는다
        /// (Ui.ShowPhaseChange 의 추가 카드 표시 — 기존 switch 가 돌려주던 extras 와 같은 값).
        /// </summary>
        void OnVillainRevealed(CardRuntime rt, Card villain, List<string> extras);
    }

    /// <summary>메인 음모가 다음 단계로 공개될 때의 효과를 직접 구현하는 핸들러.</summary>
    public interface IMainSchemeRevealHandler : ICardHandler
    {
        void OnMainSchemeRevealed(CardRuntime rt, Card scheme);
    }

    /// <summary>빌런의 방어되지 않은 공격 뒤 환경 카드의 강제 반응을 직접 구현하는 핸들러.</summary>
    public interface IEnvironmentResponseHandler : ICardHandler
    {
        void OnUndefendedAttack(CardRuntime rt, Card environment);
    }

    /// <summary>
    /// 렉킹 크루 부가 음모의 위협이 임계치(10) 이상일 때의 강타자 계열 강제 반응을 직접 구현하는 핸들러.
    /// `index` 는 그 부가 음모의 크루 순서(0=레커 … 3=불도저)다 — 어느 빌런의 음모인지 알아야 한다.
    /// 위협을 임계치 아래(3)로 되돌리는 공통 마무리는 디스패처(WreckingCrew.TriggerHardHitter)가 한다.
    /// </summary>
    public interface IHardHitterHandler : ICardHandler
    {
        void OnHardHitter(CardRuntime rt, Card scheme, int index);
    }
}
