using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 9 — 실크 영웅 팩(코드 52)
    //  규칙 본체는 Wave96.cs · Wave96Cards.cs 의 W96* 헬퍼가 갖고, 핸들러는 입구만 부른다.
    //  재판 별칭: 52015 오늘은 안 돼!(Wave65Handlers) · 52022 스파이더맨(Wave5Heroes)
    //             52023 스파이더버스 너머로(Wave5SmPlayerHandlers)
    // ════════════════════════════════════════════════════════════════════════

    // ── 히어로 이벤트

    /// <summary>52002 비단처럼 매끄럽게.</summary>
    [CardHandler("52002", Trigger = CardTrigger.Event)]
    public sealed class SmoothAsSilkHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W96SmoothAsSilk(); }
    }

    /// <summary>52003 실크 날아차기.</summary>
    [CardHandler("52003", Trigger = CardTrigger.Event)]
    public sealed class SwingingSilkKickHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W96SwingingSilkKick(); }
    }

    /// <summary>52004 벽 타기.</summary>
    [CardHandler("52004", Trigger = CardTrigger.Event)]
    public sealed class WallcrawlHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W96Wallcrawl(); }
    }

    /// <summary>52034 재빠른 한마디.</summary>
    [CardHandler("52034", Trigger = CardTrigger.Event)]
    public sealed class QuickQuipHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W96QuickQuip(); }
    }

    // ── 반응 전용 이벤트(일반 플레이 차단)

    /// <summary>52016 "자꾸 왜 자기를 때려!" — 방어 뒤 반응에서만 쓴다.</summary>
    [CardHandler("52016", Trigger = CardTrigger.PlayBlock)]
    public sealed class StopHittingYourselfBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "\"자꾸 왜 자기를 때려!\": 히어로가 공격을 방어하고 피해를 받지 않은 뒤 반응으로 사용합니다.";
        }
    }

    /// <summary>52016 "자꾸 왜 자기를 때려!" — 반응 밖에서 내면 효과가 없다.</summary>
    [CardHandler("52016", Trigger = CardTrigger.Event)]
    public sealed class StopHittingYourselfHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("\"자꾸 왜 자기를 때려!\"는 방어 뒤 반응으로 사용합니다.");
        }
    }

    /// <summary>52024 탐사 보도 — 적이 암약하려 할 때 일상 난입으로만 쓴다.</summary>
    [CardHandler("52024", Trigger = CardTrigger.PlayBlock)]
    public sealed class InvestigativeJournalismBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "탐사 보도: 적이 암약하려 할 때 일상 난입으로 사용합니다.";
        }
    }

    /// <summary>52024 탐사 보도 — 난입 밖에서 내면 효과가 없다.</summary>
    [CardHandler("52024", Trigger = CardTrigger.Event)]
    public sealed class InvestigativeJournalismHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("탐사 보도는 적이 암약하려 할 때 일상 난입으로 사용합니다.");
        }
    }

    // ── 활성화 능력

    /// <summary>52005 특종을 잡아라 — 일상 행동.</summary>
    [CardHandler("52005", Trigger = CardTrigger.Activate)]
    public sealed class GetTheScoopHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W96GetTheScoopActivate(card); }
    }

    /// <summary>52006 앨버트 문 — 일상 행동.</summary>
    [CardHandler("52006", Trigger = CardTrigger.Activate)]
    public sealed class AlbertMoonHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W96AlbertMoonActivate(card); }
    }

    /// <summary>52007 J. 조나 제임슨 — 일상 행동/행동.</summary>
    [CardHandler("52007", Trigger = CardTrigger.Activate)]
    public sealed class JamesonHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W96JamesonActivate(card); }
    }

    /// <summary>52009 유기 거미줄 — 히어로 행동.</summary>
    [CardHandler("52009", Trigger = CardTrigger.Activate)]
    public sealed class SilkOrganicWebbingHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W96OrganicWebbingActivate(card); }
    }

    /// <summary>52017 닥터 싱클레어 — 일상 행동.</summary>
    [CardHandler("52017", Trigger = CardTrigger.Activate)]
    public sealed class DrSinclairHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W96SinclairActivate(card); }
    }

    /// <summary>52020 기절 총 — 히어로 행동.</summary>
    [CardHandler("52020", Trigger = CardTrigger.Activate)]
    public sealed class StunGunHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W96StunGunActivate(card); }
    }

    // ── 동료 등장

    /// <summary>52021 마담 웹 — 등장 뒤 반응.</summary>
    [CardHandler("52021", Trigger = CardTrigger.AllyEnter)]
    public sealed class MadameWebHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W96MadameWebEnter(ally); }
    }

    // ── 네메시스·모듈러

    /// <summary>52029 몰룬 — 격파될 때 52031 버리기.</summary>
    [CardHandler("52029", Trigger = CardTrigger.MinionDefeat)]
    public sealed class MorlunDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W96MorlunDefeated(minion); }
    }

    /// <summary>52030 위대한 사냥 — 공개될 때 위협 추가.</summary>
    [CardHandler("52030", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class GreatHuntHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Game.W96GreatHuntEnter(scheme, rt.IsRevealed);
        }
    }

    /// <summary>52036 무적으로 성장 — 공개될 때 위협 추가.</summary>
    [CardHandler("52036", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class GrowInvulnerableHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Game.W96GrowInvulnerableEnter(scheme, rt.IsRevealed);
        }
    }

    /// <summary>52031 거미 신부를 사냥하다 — 공개될 때 끼워 넣기(쇄도는 데이터).</summary>
    [CardHandler("52031", Trigger = CardTrigger.Treachery)]
    public sealed class HuntingSpiderBrideHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.W96HuntingSpiderBride(treachery);
        }
    }

    /// <summary>52037 강하게 성장하다 — 공개될 때 아틀라스 활성화.</summary>
    [CardHandler("52037", Trigger = CardTrigger.Treachery)]
    public sealed class GrowingStrongHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.W96GrowingStrongTreachery(treachery);
        }
    }

    /// <summary>52037 강하게 성장하다 — ★부스트.</summary>
    [CardHandler("52037", Trigger = CardTrigger.Boost)]
    public sealed class GrowingStrongBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W96GrowingStrongBoost(boost);
        }
    }

    /// <summary>52038 거인 같은 몸집 — 공개될 때 간접 피해.</summary>
    [CardHandler("52038", Trigger = CardTrigger.Treachery)]
    public sealed class TitanicProportionsHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.W96TitanicProportionsTreachery(treachery);
        }
    }

    /// <summary>52038 거인 같은 몸집 — ★부스트.</summary>
    [CardHandler("52038", Trigger = CardTrigger.Boost)]
    public sealed class TitanicProportionsBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W96TitanicProportionsBoost(boost);
        }
    }
}
