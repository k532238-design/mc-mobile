using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 9 구간(a) — 에이전트 오브 S.H.I.E.L.D.(코드 50) 마리아 힐 · 닉 퓨리
    //  규칙 본체는 Wave91.cs · Wave91Cards.cs 의 W91* 헬퍼가 갖고, 핸들러는 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 마리아 힐 이벤트

    /// <summary>50003 전 요원 긴급 수배령.</summary>
    [CardHandler("50003", Trigger = CardTrigger.Event)]
    public sealed class AllPointsBulletinHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W91AllPointsBulletin(); }
    }

    /// <summary>50004 즉시 출동.</summary>
    [CardHandler("50004", Trigger = CardTrigger.Event)]
    public sealed class OnTheDoubleHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W91OnTheDouble(); }
    }

    /// <summary>50005 증원군.</summary>
    [CardHandler("50005", Trigger = CardTrigger.Event)]
    public sealed class ReinforcementsHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W91Reinforcements(); }
    }

    /// <summary>50006 어려운 결단.</summary>
    [CardHandler("50006", Trigger = CardTrigger.Event)]
    public sealed class HardCallHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W91HardCall(); }
    }

    /// <summary>50024 슈퍼 스파이들 (팀업).</summary>
    [CardHandler("50024", Trigger = CardTrigger.Event)]
    public sealed class SuperSpiesHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W91SuperSpies(); }
    }

    // ── 닉 퓨리 이벤트

    /// <summary>50037 집중 사격.</summary>
    [CardHandler("50037", Trigger = CardTrigger.Event)]
    public sealed class ConcentratedFireHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W91ConcentratedFire(); }
    }

    /// <summary>50038 비밀 감시.</summary>
    [CardHandler("50038", Trigger = CardTrigger.Event)]
    public sealed class CovertSurveillanceHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W91CovertSurveillance(); }
    }

    /// <summary>50039 난사.</summary>
    [CardHandler("50039", Trigger = CardTrigger.Event)]
    public sealed class SprayFireHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W91SprayFire(); }
    }

    /// <summary>50049 전 세계 물류 (재판 27043).</summary>
    [CardHandler("50049", Trigger = CardTrigger.Event)]
    public sealed class GlobalLogistics50049Handler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W91GlobalLogistics(); }
    }

    // ── 플레이 조건

    /// <summary>히어로 행동 이벤트는 히어로 형태에서만.</summary>
    [CardHandler("50003", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("50006", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("50024", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("50037", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("50038", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("50039", Trigger = CardTrigger.PlayBlock)]
    public sealed class W91HeroActionBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Form == Form.Hero ? null
                : card.Name + "은(는) 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
        }
    }

    /// <summary>50035a 돌격 형태 · 50035b 은신 형태 — 셋업으로 놓이는 영속 슈트 형태, 손에서 플레이 불가.</summary>
    [CardHandler("50035a", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("50035b", Trigger = CardTrigger.PlayBlock)]
    public sealed class SuitFormBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "슈트 형태 업그레이드는 셋업으로 플레이 영역에 놓이며 손에서 플레이할 수 없습니다.";
        }
    }

    /// <summary>50015 S.H.I.E.L.D. 요원들 — 플레이어당 [[팀]] 최대 1장.</summary>
    [CardHandler("50015", Trigger = CardTrigger.PlayBlock)]
    public sealed class AgentsOfShieldBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card) { return rt.Game.W91AgentsPlayBlock(card); }
    }

    // ── 서포트/업그레이드 활성화

    /// <summary>50009 일리아드.</summary>
    [CardHandler("50009", Trigger = CardTrigger.Activate)]
    public sealed class IliadHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W91Iliad(card); }
    }

    /// <summary>50011 S.H.I.E.L.D. 국장.</summary>
    [CardHandler("50011", Trigger = CardTrigger.Activate)]
    public sealed class ShieldDirectorHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W91ShieldDirector(card); }
    }

    /// <summary>50016 지휘 팀 (재판 23016).</summary>
    [CardHandler("50016", Trigger = CardTrigger.Activate)]
    public sealed class CommandTeam50016Handler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W91CommandTeam(card); }
    }

    /// <summary>50017 키르케.</summary>
    [CardHandler("50017", Trigger = CardTrigger.Activate)]
    public sealed class CirceHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W91Circe(card); }
    }

    /// <summary>50018 벨레로폰.</summary>
    [CardHandler("50018", Trigger = CardTrigger.Activate)]
    public sealed class BellerophonHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W91Bellerophon(card); }
    }

    /// <summary>50019 더글러스.</summary>
    [CardHandler("50019", Trigger = CardTrigger.Activate)]
    public sealed class DouglassHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W91Douglass(card); }
    }

    /// <summary>50020 페리클레스.</summary>
    [CardHandler("50020", Trigger = CardTrigger.Activate)]
    public sealed class PericlesHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W91Pericles(card); }
    }

    /// <summary>50040 퓨리의 비행차.</summary>
    [CardHandler("50040", Trigger = CardTrigger.Activate)]
    public sealed class FlyingCarHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W91FlyingCar(card); }
    }

    /// <summary>50041 제221 안전가옥.</summary>
    [CardHandler("50041", Trigger = CardTrigger.Activate)]
    public sealed class SafeHouse221Handler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W91SafeHouse(card); }
    }

    /// <summary>50056 레오 피츠.</summary>
    [CardHandler("50056", Trigger = CardTrigger.Activate)]
    public sealed class LeoFitzHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W91LeoFitz(card); }
    }

    /// <summary>50029 기자 회견 — 일상 행동으로 버리기.</summary>
    [CardHandler("50029", Trigger = CardTrigger.Activate)]
    public sealed class PressConferenceHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W91PressConferenceAction(card); }
    }

    /// <summary>
    /// 지속/난입 전용 카드 클릭 안내 — 지원 인력·젬마(자원), 라이프 모델 디코이·전자기 방패·
    /// 안대 카메라·첩보 분석·비밀 요원·정보원·첩보·프리즘 가루·마스터 플랜(난입/반응),
    /// S.H.I.E.L.D. 요원들·위장 조직(난입), 스카이 디스트로이어(반응), 슈트 형태.
    /// </summary>
    [CardHandler("50008", Trigger = CardTrigger.Activate)]
    [CardHandler("50010", Trigger = CardTrigger.Activate)]
    [CardHandler("50015", Trigger = CardTrigger.Activate)]
    [CardHandler("50028", Trigger = CardTrigger.Activate)]
    [CardHandler("50035a", Trigger = CardTrigger.Activate)]
    [CardHandler("50035b", Trigger = CardTrigger.Activate)]
    [CardHandler("50042", Trigger = CardTrigger.Activate)]
    [CardHandler("50043", Trigger = CardTrigger.Activate)]
    [CardHandler("50044", Trigger = CardTrigger.Activate)]
    [CardHandler("50045", Trigger = CardTrigger.Activate)]
    [CardHandler("50046", Trigger = CardTrigger.Activate)]
    [CardHandler("50050", Trigger = CardTrigger.Activate)]
    [CardHandler("50051", Trigger = CardTrigger.Activate)]
    [CardHandler("50052", Trigger = CardTrigger.Activate)]
    [CardHandler("50055", Trigger = CardTrigger.Activate)]
    [CardHandler("50057", Trigger = CardTrigger.Activate)]
    [CardHandler("50058", Trigger = CardTrigger.Activate)]
    public sealed class W91PassiveActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say(rt.Game.TextBlankBlock(card)); rt.Game.Ui.Sound(SoundKind.Deny); return; }
            string code = card.Def != null ? card.Def.Code : "";
            if (code == "50035a" || code == "50035b")
                rt.Say($"{card.Name} 슈트 형태입니다. (슈트 위협 {card.Threat})");
            else if (code == "50008" || code == "50044" || code == "50055")
                rt.Say(card.Name + "은(는) 자원 능력입니다. 비용을 지불할 때 자원으로 사용하세요.");
            else
                rt.Say(card.Name + "은(는) 난입/반응 능력입니다. 조건이 되면 자동으로 제시됩니다.");
            rt.Game.Ui.Sound(SoundKind.Deny);
        }
    }

    // ── 동료 등장

    /// <summary>50012 빅토리아 핸드.</summary>
    [CardHandler("50012", Trigger = CardTrigger.AllyEnter)]
    public sealed class VictoriaHandEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W91VictoriaHandEnter(ally); }
    }

    /// <summary>50047 에이전트 콜슨 (재판 08011).</summary>
    [CardHandler("50047", Trigger = CardTrigger.AllyEnter)]
    public sealed class Coulson50047EnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W91CoulsonEnter(ally); }
    }

    /// <summary>50054 닉 퓨리 시니어.</summary>
    [CardHandler("50054", Trigger = CardTrigger.AllyEnter)]
    public sealed class NickFurySrEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W91NickFurySrEnter(ally); }
    }

    // ── 네메시스 — 마리아 힐

    /// <summary>50031 지배된 자들의 군단 공개.</summary>
    [CardHandler("50031", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class ArmyOfControlledEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (rt.IsRevealed) rt.Game.W91ArmyRevealed(scheme);
        }
    }

    /// <summary>50031 격파.</summary>
    [CardHandler("50031", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class ArmyOfControlledDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W91ArmyDefeated(scheme); }
    }

    /// <summary>50033 악마의 원반 공개.</summary>
    [CardHandler("50033", Trigger = CardTrigger.Treachery)]
    public sealed class DiabolicalDiscsHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W91DiabolicalDiscs(); }
    }

    // ── 네메시스 — 닉 퓨리

    /// <summary>50063 냉동 창고 공개.</summary>
    [CardHandler("50063", Trigger = CardTrigger.Treachery)]
    public sealed class ColdStorageHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W91ColdStorage(); }
    }

    /// <summary>50063 부스트 ★.</summary>
    [CardHandler("50063", Trigger = CardTrigger.Boost)]
    public sealed class ColdStorageBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W91ColdStorageBoost();
        }
    }
}
