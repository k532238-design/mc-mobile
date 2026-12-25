using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 8 — 아이스맨 영웅 팩(코드 46)
    //  규칙 본체는 Wave81.cs · Wave81Cards.cs 의 W81* 헬퍼가 갖고, 핸들러는 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 시그니처 이벤트

    /// <summary>46009 북극의 공격.</summary>
    [CardHandler("46009", Trigger = CardTrigger.Event)]
    public sealed class ArcticAttackHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W81ArcticAttack(); }
    }

    /// <summary>46010 아이스 블래스트.</summary>
    [CardHandler("46010", Trigger = CardTrigger.Event)]
    public sealed class IceBlastHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W81IceBlast(); }
    }

    /// <summary>46011 진정해!</summary>
    [CardHandler("46011", Trigger = CardTrigger.Event)]
    public sealed class ChillOutHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W81ChillOut(); }
    }

    // ── 성향/기본 이벤트

    /// <summary>46015 기습 동작 — 기본 공격 난입으로만 쓴다.</summary>
    [CardHandler("46015", Trigger = CardTrigger.Event)]
    public sealed class SurpriseMoveHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("기습 동작: 업그레이드가 장착된 적에게 기본 공격을 할 때 난입으로 사용합니다.");
        }
    }

    [CardHandler("46015", Trigger = CardTrigger.PlayBlock)]
    public sealed class SurpriseMoveBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "기습 동작은 업그레이드가 장착된 적에게 기본 공격을 할 때 난입으로만 사용할 수 있습니다.";
        }
    }

    /// <summary>46016 받아라!</summary>
    [CardHandler("46016", Trigger = CardTrigger.Event)]
    public sealed class TakeThatHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W81TakeThat(); }
    }

    [CardHandler("46016", Trigger = CardTrigger.PlayBlock)]
    public sealed class TakeThatBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            bool any = rt.Game.Enemies.Any(e => e.Attachments != null &&
                e.Attachments.Any(a => a.Def != null && a.Def.Kind == CardType.Upgrade));
            return any ? null : "받아라!는 업그레이드가 장착된 적이 있어야 플레이할 수 있습니다.";
        }
    }

    // ── 동료 등장

    /// <summary>46013 글롭.</summary>
    [CardHandler("46013", Trigger = CardTrigger.AllyEnter)]
    public sealed class GlobEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W81GlobEnter(ally); }
    }

    /// <summary>46019 섀도우캣 — 손에서 플레이했을 때만(공용 디스패치가 구분한다).</summary>
    [CardHandler("46019", Trigger = CardTrigger.AllyEnter)]
    public sealed class Shadowcat46019EnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W81ShadowcatEnter(ally); }
    }

    /// <summary>46020 비크.</summary>
    [CardHandler("46020", Trigger = CardTrigger.AllyEnter)]
    public sealed class BeakEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W81BeakEnter(ally); }
    }

    // ── 플레이 조건

    /// <summary>46007 완전 동결 — 히어로 형태에서만.</summary>
    [CardHandler("46007", Trigger = CardTrigger.PlayBlock)]
    public sealed class FrozenSolidBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Form == Form.Hero ? null : "완전 동결은 히어로 형태에서만 플레이할 수 있습니다.";
        }
    }

    /// <summary>46013 글롭 · 46019 섀도우캣 — [[엑스맨]] 아이덴티티일 때만.</summary>
    [CardHandler("46013", Trigger = CardTrigger.PlayBlock)]
    public sealed class GlobBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.HasTrait(rt.Identity, "X-Men") ? null
                : "글롭은 당신의 아이덴티티에 [[엑스맨]] 특성이 있을 때만 플레이할 수 있습니다.";
        }
    }

    [CardHandler("46019", Trigger = CardTrigger.PlayBlock)]
    public sealed class Shadowcat46019Block : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.HasTrait(rt.Identity, "X-Men") ? null
                : "섀도우캣은 당신의 아이덴티티에 [[엑스맨]] 특성이 있을 때만 플레이할 수 있습니다.";
        }
    }

    // 46018 압박 유지 격파는 W71PlayerSideSchemeReward 스위치가 맡는다.

    // ── 의무 · 네메시스

    /// <summary>46026 불장난 격파.</summary>
    [CardHandler("46026", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class PlayingWithFireDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W81PlayingWithFireDefeat(rt.Game.CurrentDefeatCredit());
        }
    }

    /// <summary>46028 불타라! 공개.</summary>
    [CardHandler("46028", Trigger = CardTrigger.Treachery)]
    public sealed class BurnTreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W81BurnRevealed(); }
    }

    /// <summary>46028 불타라! 부스트 ★ — 추가 아이콘은 DrawBoostCards가 합산한다(여기서는 중복 방지용).</summary>
    [CardHandler("46028", Trigger = CardTrigger.Boost)]
    public sealed class BurnBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage) { }
    }

    /// <summary>46027 파이로의 화염방사기 — 파이로에게 장착, 없으면 쇄도.</summary>
    [CardHandler("46027", Trigger = CardTrigger.Attach)]
    public sealed class PyroFlamethrowerAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Card pyro = rt.Game.Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "46025");
            if (pyro == null)
            {
                rt.Say("파이로의 화염방사기: 파이로가 플레이 영역에 없어 쇄도를 얻습니다.");
                rt.Game.Surge("파이로의 화염방사기");
                rt.Game.ToEncounterDiscard(attachment);   // 구간46 E6 — 빌런 장착 폴백 방지
                return true;
            }
            attachment.Zone = Zone.Play;
            attachment.Host = pyro;
            pyro.Attachments.Add(attachment);
            rt.Say("파이로의 화염방사기: 파이로에게 장착합니다.");
            return true;
        }
    }

    // ── 사우론 모듈러

    /// <summary>46029 사우론 등장 — 생명력 흡수를 찾아 공개.</summary>
    [CardHandler("46029", Trigger = CardTrigger.MinionEnter)]
    public sealed class SauronEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { rt.Game.W81SauronRevealed(); }
    }

    /// <summary>46029 사우론 부스트 ★ — 활성화한 적 치료 3 + 강인함.</summary>
    [CardHandler("46029", Trigger = CardTrigger.Boost)]
    public sealed class SauronBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W81SauronBoost(rt.Game.BoostActivatingEnemy ?? rt.Villain);
        }
    }

    /// <summary>46030 사우론은 살아 있다! 격파.</summary>
    [CardHandler("46030", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class SauronLivesDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W81SauronLivesDefeat(rt.Game.CurrentDefeatCredit());
        }
    }

    /// <summary>46031 생명력 흡수 장착.</summary>
    [CardHandler("46031", Trigger = CardTrigger.Attach)]
    public sealed class LifeDrainAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W81LifeDrainAttach(attachment); }
    }

    /// <summary>46032 사우론의 눈 공개.</summary>
    [CardHandler("46032", Trigger = CardTrigger.Treachery)]
    public sealed class EyeOfSauronHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W81EyeOfSauronRevealed(); }
    }
}
