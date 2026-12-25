using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 9 — 팔콘 영웅 팩(코드 53)
    //  규칙 본체는 Wave97.cs · Wave97Cards.cs 의 W97* 헬퍼가 갖고, 핸들러는 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트

    /// <summary>53003 랩터.</summary>
    [CardHandler("53003", Trigger = CardTrigger.Event)]
    public sealed class BirdOfPreyHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W97BirdOfPrey(); }
    }

    /// <summary>53004 조감도.</summary>
    [CardHandler("53004", Trigger = CardTrigger.Event)]
    public sealed class BirdsEyeViewHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W97BirdsEyeView(); }
    }

    /// <summary>53005 하늘 높이 — 부스트 카드가 주어진 뒤의 반응으로만 쓴다(W97OfferUpUpAway).</summary>
    [CardHandler("53005", Trigger = CardTrigger.Event)]
    public sealed class UpUpAndAwayHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("하늘 높이는 공격하는 적에게 부스트 카드가 주어진 뒤 반응으로 사용합니다.");
        }
    }

    [CardHandler("53005", Trigger = CardTrigger.PlayBlock)]
    public sealed class UpUpAndAwayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "하늘 높이는 공격하는 적에게 뒷면 부스트 카드가 주어진 뒤 반응으로만 사용할 수 있습니다.";
        }
    }

    /// <summary>53019 다양성의 힘.</summary>
    [CardHandler("53019", Trigger = CardTrigger.Event)]
    public sealed class StrengthInDiversityHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W97StrengthInDiversity(); }
    }

    // ── 플레이 조건

    /// <summary>히어로 행동 이벤트는 히어로 형태에서만.</summary>
    [CardHandler("53003", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("53004", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("53019", Trigger = CardTrigger.PlayBlock)]
    public sealed class W97HeroActionBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Form == Form.Hero ? null
                : Josa.Eun(card.Name) + " 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
        }
    }

    /// <summary>53020 비행 편대 — 아이덴티티 [[비행]]일 때만, 플레이어당 [[팀]] 최대 1장.</summary>
    [CardHandler("53020", Trigger = CardTrigger.PlayBlock)]
    public sealed class FlightSquadronBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            if (!rt.Game.HasTrait(rt.Identity, "Aerial"))
                return "비행 편대는 당신의 아이덴티티에 [[비행]] 특성이 있을 때만 플레이할 수 있습니다.";
            bool team = rt.Game.Play.Any(c => c.Def != null &&
                Game.TraitsContain(c.Def.Traits, "Team"));
            return team ? "플레이어당 [[팀]] 카드는 최대 1장까지만 조종할 수 있습니다." : null;
        }
    }

    /// <summary>53023 캡틴 아메리카(칭호) — 버키 반스나 샘 윌슨 플레이어일 때만.</summary>
    [CardHandler("53023", Trigger = CardTrigger.PlayBlock)]
    public sealed class CaptainAmericaTitleBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            string hero = rt.Game.HeroDef != null ? rt.Game.HeroDef.Code : "";
            string alter = rt.Game.AlterDef != null ? rt.Game.AlterDef.Code : "";
            // 구간52 E3 — 버키는 윈터 솔저 54001a/54001b 다. 08001a 는 블랙 위도우라 허용하면 안 된다.
            bool ok = hero == "53001a" || alter == "53001b" ||
                      hero == "54001a" || alter == "54001b";
            return ok ? null
                : "캡틴 아메리카는 버키 반스나 샘 윌슨 플레이어일 때만 플레이할 수 있습니다.";
        }
    }

    /// <summary>53034 캡틴 아메리카의 방패 — 연결 카드라 손에서 직접 플레이할 수 없다(찾아 손에 넣은 뒤 플레이).</summary>
    [CardHandler("53034", Trigger = CardTrigger.PlayBlock)]
    public sealed class CaptainAmericaShieldBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            bool title = rt.Game.Play.Any(c => c.Def != null && c.Def.Code == "53023");
            return title ? null
                : "캡틴 아메리카의 방패는 연결(캡틴 아메리카 업그레이드) 카드라 캡틴 아메리카 칭호를 조종할 때만 플레이할 수 있습니다.";
        }
    }

    // ── 동료 등장 · 발동

    /// <summary>53002 레드윙.</summary>
    [CardHandler("53002", Trigger = CardTrigger.Activate)]
    public sealed class RedwingHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W97Redwing(card); }
    }

    /// <summary>53015 에어로.</summary>
    [CardHandler("53015", Trigger = CardTrigger.Activate)]
    public sealed class AeroHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W97Aero(card); }
    }

    /// <summary>53017 후긴과 무닌 등장.</summary>
    [CardHandler("53017", Trigger = CardTrigger.AllyEnter)]
    public sealed class HuginMuninEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W97HuginMuninEnter(ally); }
    }

    /// <summary>53018 스펙트럼 등장 — 비용으로 쓴 카드 끼워 넣기.</summary>
    [CardHandler("53018", Trigger = CardTrigger.AllyEnter)]
    public sealed class Spectrum53018EnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W97SpectrumEnter(ally); }
    }

    // ── 서포트 · 업그레이드 발동

    /// <summary>53007 급식소.</summary>
    [CardHandler("53007", Trigger = CardTrigger.Activate)]
    public sealed class SoupKitchenHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W97SoupKitchen(card); }
    }

    /// <summary>53009 공중 정찰.</summary>
    [CardHandler("53009", Trigger = CardTrigger.Activate)]
    public sealed class AerialReconHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W97AerialRecon(card); }
    }

    /// <summary>53021 자원 비축.</summary>
    [CardHandler("53021", Trigger = CardTrigger.Activate)]
    public sealed class ResourceReserveHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W97ResourceReserve(card); }
    }

    /// <summary>53023 캡틴 아메리카(칭호).</summary>
    [CardHandler("53023", Trigger = CardTrigger.Activate)]
    public sealed class CaptainAmericaTitleHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W97CaptainAmericaTitle(card); }
    }

    /// <summary>53029 할렘의 수호자 일상 행동.</summary>
    [CardHandler("53029", Trigger = CardTrigger.Activate)]
    public sealed class HarlemProtectorHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W97HarlemProtector(card); }
    }

    // ── 네메시스 · 테크노

    /// <summary>53033 살모사 광고 공개.</summary>
    [CardHandler("53033", Trigger = CardTrigger.Treachery)]
    public sealed class AdderTisementHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W97AdderTisement(); }
    }

    /// <summary>53041 기술 혁신 공개.</summary>
    [CardHandler("53041", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class TechInnovationEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme) { rt.Game.W97TechInnovation(scheme); }
    }

    /// <summary>53039 제트 팩 · 53040 테크 팩 장착 — 픽서에게, 없으면 빌런에게.</summary>
    [CardHandler("53039", Trigger = CardTrigger.Attach)]
    [CardHandler("53040", Trigger = CardTrigger.Attach)]
    public sealed class W97TechAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W97TechAttach(attachment); }
    }

    /// <summary>53042 테크노 공개.</summary>
    [CardHandler("53042", Trigger = CardTrigger.Treachery)]
    public sealed class TechnoTreacheryHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W97TechnoTreachery(); }
    }

    /// <summary>53032 서펜트 병사 ★부스트 — 추가 부스트 카드.</summary>
    [CardHandler("53032", Trigger = CardTrigger.Boost)]
    public sealed class SerpentSoldierBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W97SerpentSoldierBoost();
        }
    }

    /// <summary>53042 테크노 ★부스트 — 공격이면 관통(수치는 EnemyAttackHasPiercing이 본다).</summary>
    [CardHandler("53042", Trigger = CardTrigger.Boost)]
    public sealed class TechnoBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W97TechnoBoost();
        }
    }
}
