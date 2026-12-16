using System.Collections.Generic;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 11 구간 C — Fear No Evil 시나리오 뒷부분 + 캠페인 + 모듈러
    //  (60121~60210, 111면)
    //  효과 본체는 Wave113.cs · Wave113Cards.cs 의 W113* 가 갖고, 핸들러는 입구만 부른다.
    //  Pack 미지정 = 기본 디스패치(Wave103 패턴).
    //  의무(60150 투옥됨 · 60184 지명 수배)는 핸들러가 아니라 Wave113.cs 머리말
    //  훅 9(W113ResolveObligation)로 연결한다 — 이중 해결 방지.
    // ════════════════════════════════════════════════════════════════════════

    // ── 메인 음모 공개될 때(킹핀 1B 대중의 지지 배치 · 2A 네메시스/부하 공개)

    [CardHandler("60161b", Trigger = CardTrigger.MainSchemeReveal)]
    [CardHandler("60162a", Trigger = CardTrigger.MainSchemeReveal)]
    public sealed class W113MainSchemeRevealHandler : IMainSchemeRevealHandler
    {
        public void OnMainSchemeRevealed(CardRuntime rt, Card scheme)
        { rt.Game.W113MainSchemeRevealed(scheme); }
    }

    // ── 장착(미술품 4종 · 선두 · 마스터 키 · 킹핀 장착물 5종 · 차량 3종 ·
    //        비행 혈청 · 얼음처럼 차가운 · 대리석처럼 단단한)

    [CardHandler("60122", Trigger = CardTrigger.Attach)]
    [CardHandler("60123", Trigger = CardTrigger.Attach)]
    [CardHandler("60124", Trigger = CardTrigger.Attach)]
    [CardHandler("60125", Trigger = CardTrigger.Attach)]
    [CardHandler("60129a", Trigger = CardTrigger.Attach)]
    [CardHandler("60143", Trigger = CardTrigger.Attach)]
    [CardHandler("60164", Trigger = CardTrigger.Attach)]
    [CardHandler("60165", Trigger = CardTrigger.Attach)]
    [CardHandler("60166", Trigger = CardTrigger.Attach)]
    [CardHandler("60167", Trigger = CardTrigger.Attach)]
    [CardHandler("60168", Trigger = CardTrigger.Attach)]
    [CardHandler("60186", Trigger = CardTrigger.Attach)]
    [CardHandler("60187", Trigger = CardTrigger.Attach)]
    [CardHandler("60188", Trigger = CardTrigger.Attach)]
    [CardHandler("60191", Trigger = CardTrigger.Attach)]
    [CardHandler("60195", Trigger = CardTrigger.Attach)]
    [CardHandler("60196", Trigger = CardTrigger.Attach)]
    public sealed class W113AttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W113Attach(attachment); }
    }

    // ── 배반(줄다리기 · 불타는 바퀴 · 보행자들 · 재판지 변경 · 속보 ·
    //        온갖 술수 · 집요한 증오 · 위험에 처한 행인들 · 차량 강탈 · 급강하)

    [CardHandler("60127", Trigger = CardTrigger.Treachery)]
    [CardHandler("60132", Trigger = CardTrigger.Treachery)]
    [CardHandler("60133", Trigger = CardTrigger.Treachery)]
    [CardHandler("60141", Trigger = CardTrigger.Treachery)]
    [CardHandler("60158", Trigger = CardTrigger.Treachery)]
    [CardHandler("60175", Trigger = CardTrigger.Treachery)]
    [CardHandler("60176", Trigger = CardTrigger.Treachery)]
    [CardHandler("60181", Trigger = CardTrigger.Treachery)]
    [CardHandler("60190", Trigger = CardTrigger.Treachery)]
    [CardHandler("60194", Trigger = CardTrigger.Treachery)]
    public sealed class W113TreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W113Treachery(treachery); }
    }

    // ── 하수인 등장(공개될 때만: 미술품 도둑 · 가게 주인 · 바론 제모 ·
    //        스팟 · 스틸트맨 · 미스터 피시 · 비틀 · 이반 바니오니스)

    [CardHandler("60126", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("60139", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("60145", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("60171", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("60172", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("60192", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("60197", Trigger = CardTrigger.MinionEnter)]
    [CardHandler("60200", Trigger = CardTrigger.MinionEnter)]
    public sealed class W113MinionEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        { if (rt.IsRevealed) rt.Game.W113MinionRevealed(minion); }
    }

    // ── 가게 주인(60139)은 조우 동료라 AllyEnter 경로로도 들어올 수 있다.
    //    W113ShopProprietorRevealed가 이미 플레이 중이면 건너뛰므로 이중 호출 안전.

    [CardHandler("60139", Trigger = CardTrigger.AllyEnter)]
    public sealed class W113ShopProprietorEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W113ShopProprietorRevealed(ally); }
    }

    // ── 하수인 격파될 때(경찰 · 부패 경찰 · 츄리닝 마피아 · 츄리닝 브로)
    //    주의: Wave113.cs 머리말 훅 8의 W113AfterMinionDefeated도 경찰/츄리닝을
    //    다루므로 중앙 병합에서 한 자리만 연결한다(핸들러 우선).

    [CardHandler("60182", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("60183", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("60202", Trigger = CardTrigger.MinionDefeat)]
    [CardHandler("60203", Trigger = CardTrigger.MinionDefeat)]
    public sealed class W113MinionDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W113MinionDefeated(minion); }
    }

    // ── 부가 음모 등장/격파(단독 인터뷰 · 경찰 저지선 · 츄리닝 마피아 /
    //        킹핀의 영향력 · 츄리닝 마피아)

    [CardHandler("60157", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("60185", Trigger = CardTrigger.SideSchemeEnter)]
    [CardHandler("60204", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class W113SideSchemeEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        { if (rt.IsRevealed) rt.Game.W113SideSchemeRevealed(scheme); }
    }

    [CardHandler("60173", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("60204", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class W113SideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W113SideSchemeDefeated(scheme); }
    }

    // ── ★부스트(조각 boostText 16장과 1:1 — VillainPhase PreDamageBoostCodes에도
    //    같은 목록을 중앙 병합에서 추가해야 사전 해결이 된다)

    [CardHandler("60126", Trigger = CardTrigger.Boost)]
    [CardHandler("60140", Trigger = CardTrigger.Boost)]
    [CardHandler("60141", Trigger = CardTrigger.Boost)]
    [CardHandler("60149", Trigger = CardTrigger.Boost)]
    [CardHandler("60150", Trigger = CardTrigger.Boost)]
    [CardHandler("60158", Trigger = CardTrigger.Boost)]
    [CardHandler("60165", Trigger = CardTrigger.Boost)]
    [CardHandler("60166", Trigger = CardTrigger.Boost)]
    [CardHandler("60168", Trigger = CardTrigger.Boost)]
    [CardHandler("60170", Trigger = CardTrigger.Boost)]
    [CardHandler("60175", Trigger = CardTrigger.Boost)]
    [CardHandler("60176", Trigger = CardTrigger.Boost)]
    [CardHandler("60181", Trigger = CardTrigger.Boost)]
    [CardHandler("60183", Trigger = CardTrigger.Boost)]
    [CardHandler("60193", Trigger = CardTrigger.Boost)]
    [CardHandler("60198", Trigger = CardTrigger.Boost)]
    public sealed class W113BoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        { rt.Game.W113Boost(boost, attackDealtDamage); }
    }
}
