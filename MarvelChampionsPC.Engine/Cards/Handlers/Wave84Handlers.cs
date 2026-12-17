using System;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  Wave 8-4 — 주빌리(47) · 나이트크롤러(48) · 매그니토(49) 플레이어·조우 카드
    //  규칙 본체는 Wave84.cs · Wave84Cards.cs 의 W84* 헬퍼가 갖고, 핸들러는 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 주빌리 이벤트

    [CardHandler("47006", Trigger = CardTrigger.Event)]
    public sealed class BlindingFlashHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84BlindingFlash(pay); }
    }

    [CardHandler("47007a", Trigger = CardTrigger.Event)]
    [CardHandler("47007b", Trigger = CardTrigger.Event)]
    [CardHandler("47007c", Trigger = CardTrigger.Event)]
    public sealed class FirecrackerHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84Firecracker(pay); }
    }

    [CardHandler("47008a", Trigger = CardTrigger.Event)]
    [CardHandler("47008b", Trigger = CardTrigger.Event)]
    [CardHandler("47008c", Trigger = CardTrigger.Event)]
    public sealed class FlashOfLightHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84FlashOfLight(pay); }
    }

    [CardHandler("47009", Trigger = CardTrigger.Event)]
    public sealed class GrandeFinaleHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84GrandeFinale(pay); }
    }

    [CardHandler("47014", Trigger = CardTrigger.Event)]
    public sealed class WaylayHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("매복은 히어로가 저지한 뒤의 반응으로만 사용할 수 있습니다.");
        }
    }

    [CardHandler("47015", Trigger = CardTrigger.Event)]
    public sealed class ThreeStepsAheadHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84ThreeStepsAhead(pay); }
    }

    [CardHandler("47021", Trigger = CardTrigger.Event)]
    public sealed class MultitalentedHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84Multitalented(pay); }
    }

    [CardHandler("47022", Trigger = CardTrigger.Event)]
    public sealed class UnlikelyDuoHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84UnlikelyDuo(); }
    }

    [CardHandler("47028", Trigger = CardTrigger.Event)]
    public sealed class MutantMayhemHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84MutantMayhem(); }
    }

    [CardHandler("47029", Trigger = CardTrigger.Event)]
    public sealed class ServeAndProtectHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("봉사와 보호는 메인 음모에 위협이 놓이려 할 때의 난입으로만 쓸 수 있습니다.");
        }
    }

    // ── 주빌리 업그레이드 · 서포트

    [CardHandler("47003", Trigger = CardTrigger.Activate)]
    public sealed class ShoppingSpreeHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W84ShoppingSpreeAction(card); }
    }

    [CardHandler("47013", Trigger = CardTrigger.Activate)]
    public sealed class DisguiseHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W84DisguiseAction(card); }
    }

    [CardHandler("47019", Trigger = CardTrigger.Activate)]
    public sealed class CellPhoneHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W84CellPhoneAction(card); }
    }

    [CardHandler("47004", Trigger = CardTrigger.Activate)]
    [CardHandler("47005", Trigger = CardTrigger.Activate)]
    [CardHandler("47020", Trigger = CardTrigger.Activate)]
    public sealed class W84PassiveUpgradeHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say(rt.Game.TextBlankBlock(card)); rt.Game.Ui.Sound(SoundKind.Deny); return; }
            rt.Say($"{card.Name}은(는) 지속·자원 능력입니다.");
            rt.Game.Ui.Sound(SoundKind.Deny);
        }
    }

    // ── 주빌리 네메시스 · 아케이드 모듈러

    [CardHandler("47025", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class NaughtyChildrenEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (rt.IsRevealed) rt.Game.W84NaughtyChildrenRevealed(scheme);
        }
    }

    [CardHandler("47026", Trigger = CardTrigger.Attach)]
    public sealed class BattleSuitAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W84BattleSuitAttach(attachment); }
    }

    [CardHandler("47027", Trigger = CardTrigger.Attach)]
    public sealed class LostChildAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W84LostChildAttach(attachment); }
    }

    [CardHandler("47030", Trigger = CardTrigger.MinionEnter)]
    public sealed class ArcadeEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (rt.IsRevealed) rt.Game.W84ArcadeRevealed();
        }
    }

    [CardHandler("47031", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("47032", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("47033", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class TrapDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W84TrapDefeated(scheme, rt.Game.CurrentDefeatCredit());
        }
    }

    [CardHandler("47034", Trigger = CardTrigger.Treachery)]
    public sealed class ElaborateTrapHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W84ElaborateTrapRevealed(); }
    }

    // ── 나이트크롤러 이벤트

    [CardHandler("48007", Trigger = CardTrigger.Event)]
    public sealed class PortAndPunchHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84PortAndPunch(); }
    }

    [CardHandler("48008", Trigger = CardTrigger.Event)]
    public sealed class TeleportDropHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84TeleportDrop(); }
    }

    [CardHandler("48009", Trigger = CardTrigger.Event)]
    public sealed class ScoutAheadHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84ScoutAhead(); }
    }

    [CardHandler("48010", Trigger = CardTrigger.Event)]
    public sealed class PortAwayHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84PortAway(); }
    }

    [CardHandler("48011", Trigger = CardTrigger.Event)]
    public sealed class TallyHoHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("탤리 호!는 밤프!가 방어자를 만든 뒤의 반응으로만 쓸 수 있습니다.");
        }
    }

    [CardHandler("48016", Trigger = CardTrigger.Event)]
    public sealed class ComeGetMeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84ComeGetMe(); }
    }

    [CardHandler("48017", Trigger = CardTrigger.Event)]
    [CardHandler("48018", Trigger = CardTrigger.Event)]
    public sealed class W84InterruptOnlyEventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say($"{card.Name}은(는) 적이 공격할 때의 난입으로만 쓸 수 있습니다.");
        }
    }

    [CardHandler("48031", Trigger = CardTrigger.Event)]
    public sealed class CombineForcesHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84CombineForces(); }
    }

    [CardHandler("48032", Trigger = CardTrigger.Event)]
    public sealed class GunboatDiplomacyHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84GunboatDiplomacy(); }
    }

    // ── 나이트크롤러 업그레이드 · 서포트 · 동료

    [CardHandler("48003", Trigger = CardTrigger.Activate)]
    [CardHandler("48005", Trigger = CardTrigger.Activate)]
    [CardHandler("48006", Trigger = CardTrigger.Activate)]
    public sealed class W84PassiveSupportHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say(rt.Game.TextBlankBlock(card)); rt.Game.Ui.Sound(SoundKind.Deny); return; }
            if (card.Def != null && card.Def.Code == "48005") rt.Say("붙잡는 꼬리는 자원 능력과 제한 한도 +1입니다.");
            else if (card.Def != null && card.Def.Code == "48006") rt.Say("밤프!는 장착된 적이 공격할 때의 난입으로만 쓸 수 있습니다.");
            else rt.Say("커트의 예배당은 기본 회복 뒤의 반응입니다.");
            rt.Game.Ui.Sound(SoundKind.Deny);
        }
    }

    [CardHandler("48002", Trigger = CardTrigger.AllyEnter)]
    public sealed class DaytripperEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W84DaytripperEnter(ally); }
    }

    [CardHandler("48012", Trigger = CardTrigger.Activate)]
    public sealed class RogueHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W84RogueAction(card); }
    }

    [CardHandler("48021", Trigger = CardTrigger.AllyEnter)]
    public sealed class GambitEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W84GambitEnter(ally); }
    }

    // ── 나이트크롤러 네메시스 · 크레이지 갱

    [CardHandler("48028", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class BrimstoneDimensionDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W84BrimstoneDimensionDefeat(rt.Game.CurrentDefeatCredit());
        }
    }

    [CardHandler("48029", Trigger = CardTrigger.Attach)]
    public sealed class AzazelSwordAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W84AzazelSwordAttach(attachment); }
    }

    [CardHandler("48030", Trigger = CardTrigger.Treachery)]
    public sealed class BrimstoneStrikeHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W84BrimstoneStrike(); }
    }

    [CardHandler("48034", Trigger = CardTrigger.MinionEnter)]
    public sealed class QueenOfHeartsEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (rt.IsRevealed) rt.Game.W84QueenOfHeartsRevealed();
        }
    }

    [CardHandler("48035", Trigger = CardTrigger.MinionEnter)]
    public sealed class JesterEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (rt.IsRevealed) rt.Game.W84JesterOrTweedledope(true);
        }
    }

    [CardHandler("48036", Trigger = CardTrigger.MinionEnter)]
    public sealed class ExecutionerEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (rt.IsRevealed) rt.Game.W84ExecutionerRevealed(minion);
        }
    }

    [CardHandler("48037", Trigger = CardTrigger.MinionEnter)]
    public sealed class TweedledopeEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (rt.IsRevealed) rt.Game.W84JesterOrTweedledope(false);
        }
    }

    [CardHandler("48038", Trigger = CardTrigger.Treachery)]
    public sealed class OffWithHisHeadHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W84OffWithHisHead(); }
    }

    // ── 매그니토 이벤트

    [CardHandler("49008", Trigger = CardTrigger.Event)]
    public sealed class W84ElectromagneticBlastHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84ElectromagneticBlast(); }
    }

    [CardHandler("49009", Trigger = CardTrigger.Event)]
    public sealed class W84MetalShardsHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84MetalShards(); }
    }

    [CardHandler("49010", Trigger = CardTrigger.Event)]
    public sealed class W84MagneticMissileHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84MagneticMissile(); }
    }

    [CardHandler("49017", Trigger = CardTrigger.Event)]
    public sealed class SquaredOffHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84SquaredOff(); }
    }

    [CardHandler("49018", Trigger = CardTrigger.Event)]
    public sealed class NobleSacrificeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84NobleSacrifice(); }
    }

    [CardHandler("49019", Trigger = CardTrigger.Event)]
    public sealed class YouGotThisHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("\"넌 할 수 있어!\"는 기본 능력을 사용한 뒤의 반응으로만 쓸 수 있습니다.");
        }
    }

    [CardHandler("49022", Trigger = CardTrigger.Event)]
    public sealed class FaceThePastHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W84FaceThePast(card); }
    }

    // ── 매그니토 서포트 · 업그레이드

    [CardHandler("49002", Trigger = CardTrigger.Activate)]
    public sealed class AsteroidMHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W84AsteroidMAction(card); }
    }

    [CardHandler("49016", Trigger = CardTrigger.Activate)]
    public sealed class WontStayDownHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W84WontStayDownAction(card); }
    }

    [CardHandler("49023", Trigger = CardTrigger.Activate)]
    public sealed class DeftFocusHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W84DeftFocusAction(card); }
    }

    [CardHandler("49003", Trigger = CardTrigger.Activate)]
    [CardHandler("49004", Trigger = CardTrigger.Activate)]
    [CardHandler("49005", Trigger = CardTrigger.Activate)]
    [CardHandler("49006", Trigger = CardTrigger.Activate)]
    [CardHandler("49007", Trigger = CardTrigger.Activate)]
    [CardHandler("49037", Trigger = CardTrigger.Activate)]
    public sealed class W84PassiveMagnetoHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say(rt.Game.TextBlankBlock(card)); rt.Game.Ui.Sound(SoundKind.Deny); return; }
            rt.Say($"{card.Name}은(는) 지속 능력입니다.");
            rt.Game.Ui.Sound(SoundKind.Deny);
        }
    }

    [CardHandler("49007", Trigger = CardTrigger.Attach)]
    public sealed class WrappedInMetalAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            return false;   // 플레이어 업그레이드는 PlayCard 경로가 장착한다(HostPick 표)
        }
    }

    // ── 매그니토 동료

    [CardHandler("49012", Trigger = CardTrigger.AllyEnter)]
    public sealed class MEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W84MEnter(ally); }
    }

    [CardHandler("49013", Trigger = CardTrigger.AllyEnter)]
    public sealed class KidOmegaEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W84KidOmegaEnter(ally); }
    }

    [CardHandler("49014", Trigger = CardTrigger.AllyEnter)]
    public sealed class PhoenixEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W84PhoenixEnter(ally); }
    }

    [CardHandler("49015", Trigger = CardTrigger.AllyEnter)]
    public sealed class CyclopsEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W84CyclopsEnter(ally); }
    }

    [CardHandler("49021", Trigger = CardTrigger.AllyEnter)]
    public sealed class W84WhiteQueenEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W84WhiteQueenEnter(ally); }
    }

    [CardHandler("49035", Trigger = CardTrigger.AllyEnter)]
    public sealed class BlingEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W84BlingEnter(ally); }
    }

    [CardHandler("49027", Trigger = CardTrigger.Activate)]
    public sealed class OldGrievancesHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W84OldGrievancesAction(card); }
    }

    // ── 매그니토 네메시스 · 헬파이어 모듈러

    [CardHandler("49029", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class MartyrDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W84MartyrDefeat(rt.Game.CurrentDefeatCredit());
        }
    }

    [CardHandler("48027", Trigger = CardTrigger.Boost)]
    public sealed class AzazelBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // 나이트크롤러 검수 — ★부스트: 부스트 카드인 아자젤 본인을
            // 커트 바그너 플레이어에게 뒷면 조우 카드로 준다(즉시 공개하지 않는다).
            if (boost == null) return;
            var target = rt.Game.W84NightcrawlerPlayer() ?? rt.Active;
            rt.Game.W84DealFacedown(boost, target, "아자젤 (부스트)");
        }
    }

    [CardHandler("49030", Trigger = CardTrigger.MinionDefeat)]
    public sealed class FabianDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            rt.Game.W84FabianDefeat(rt.Game.CurrentDefeatCredit());
        }
    }

    [CardHandler("49030", Trigger = CardTrigger.Boost)]
    public sealed class FabianBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W84DiscardDeckTop(4, "파비안 코르테스 (부스트)");
        }
    }

    [CardHandler("49031", Trigger = CardTrigger.Boost)]
    public sealed class FrenzyBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W84DiscardDeckTop(4, "프렌지 (부스트)");
        }
    }

    [CardHandler("49032", Trigger = CardTrigger.Treachery)]
    public sealed class AngryAcolyteHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W84AngryAcolyte(); }
    }

    [CardHandler("49039", Trigger = CardTrigger.Boost)]
    public sealed class SeleneBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            var allies = rt.Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Ally).ToList(); // 영속 제외
            if (allies.Count == 0) return;
            Card a = allies.Count == 1 ? allies[0] : rt.PickCharacter("셀린 (부스트) — 버릴 동료", allies);
            if (a != null) rt.Game.DiscardPlayerCard(a);
        }
    }

    [CardHandler("49040", Trigger = CardTrigger.Boost)]
    public sealed class W84HellfirePawnBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // ★부스트: 이 카드를 당신과 교전 상태로 플레이에 놓는다(공개가 아니다).
            if (boost == null) return;
            rt.Game.PutMinion(boost, false);
        }
    }

    [CardHandler("49041", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class InnerCircleEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (rt.IsRevealed) rt.Game.W84InnerCircleRevealed(scheme);
        }
    }

    [CardHandler("49042", Trigger = CardTrigger.Treachery)]
    public sealed class PowerAndDecadenceHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W84PowerAndDecadence(treachery); }
    }

    [CardHandler("49042", Trigger = CardTrigger.Boost)]
    public sealed class PowerAndDecadenceBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W84PowerAndDecadenceBoost();
        }
    }

    // ── 플레이 조건(히어로 형태 · 특성)

    /// <summary>히어로 형태 전용 이벤트.</summary>
    [CardHandler("47006", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("47007a", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("47007b", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("47007c", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("47008a", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("47008b", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("47008c", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("47009", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("47015", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("47021", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("47022", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("47028", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("48007", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("48008", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("48009", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("48016", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("48031", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("48032", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("49017", Trigger = CardTrigger.PlayBlock)]
    public sealed class W84HeroOnlyBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Form == Form.Hero ? null : $"{card.Def.Ko}은(는) 히어로 형태에서만 플레이할 수 있습니다.";
        }
    }

    /// <summary>나이트크롤러 검수 — 비용·대상이 없으면 플레이 자체를 막는다.</summary>
    [CardHandler("48008", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("48010", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("48016", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("48031", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("48032", Trigger = CardTrigger.PlayBlock)]
    public sealed class W84NightcrawlerPlayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            var g = rt.Game;
            switch (card.Def != null ? card.Def.Code : "")
            {
                case "48008":
                    return g.W84BamfEnemies().Count > 0 ? null : "순간이동 강하: 밤프!가 장착된 적이 없습니다.";
                case "48010":
                    return g.Hand.Any(c => c.Def != null && c.Def.Code == "48006") ? null
                        : "순간이동 철수: 손에 밤프!가 없습니다.";
                case "48016":
                    return g.EncounterDeck.Concat(g.EncounterDiscard)
                        .Any(c => c.Def != null && c.Def.Kind == CardType.Minion) ? null
                        : "덤벼, 버브!: 조우 덱·버린 더미에 하수인이 없습니다.";
                case "48031":
                {
                    var xf = g.V38ReadyTraitCharacters("X-Force");
                    var xm = g.V38ReadyTraitCharacters("X-Men");
                    if (!xf.Any(a => xm.Any(b => b != a)))
                        return "힘을 모아: 준비된 [[엑스포스]]와 [[엑스맨]] 캐릭터가 각각 있어야 합니다.";
                    return g.Minions.Any(m => m.Def != null && !g.HasTrait(m, "Elite")) ? null
                        : "힘을 모아: 정예가 아닌 하수인이 없습니다.";
                }
                case "48032":
                {
                    var xf = g.V38ReadyTraitCharacters("X-Force");
                    var xm = g.V38ReadyTraitCharacters("X-Men");
                    return xf.Any(a => xm.Any(b => b != a)) ? null
                        : "함포 외교: 준비된 [[엑스포스]]와 [[엑스맨]] 캐릭터가 각각 있어야 합니다.";
                }
                default:
                    return null;
            }
        }
    }

    /// <summary>49007 금속에 휘감기다 — 히어로 형태 전용, 정예가 아닌 하수인 필요.</summary>
    [CardHandler("49007", Trigger = CardTrigger.PlayBlock)]
    public sealed class WrappedInMetalBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.Hero) return "금속에 휘감기다는 히어로 형태에서만 플레이할 수 있습니다.";
            bool any = rt.Minions.Any(m => m.Def != null && !rt.HasTrait(m, "Elite"));
            return any ? null : "금속에 휘감기다: 장착할 수 있는 하수인이 없습니다. ([[정예]] 제외)";
        }
    }

    /// <summary>49019 "넌 할 수 있어!" — 기본 능력 뒤 반응으로만.</summary>
    [CardHandler("49019", Trigger = CardTrigger.PlayBlock)]
    public sealed class YouGotThisBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "\"넌 할 수 있어!\"는 기본 저지·공격 뒤의 히어로 반응으로만 사용할 수 있습니다.";
        }
    }

    /// <summary>매그니토 이벤트 대상 조건 — 대상이 없으면 비용을 잃지 않게 막는다.</summary>
    [CardHandler("49008", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("49009", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("49010", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("49018", Trigger = CardTrigger.PlayBlock)]
    [CardHandler("49022", Trigger = CardTrigger.PlayBlock)]
    public sealed class W84MagnetoEventBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            if (card == null || card.Def == null) return null;
            if (rt.Form != Form.Hero)
                return $"{card.Def.Ko}은(는) 히어로 형태에서만 플레이할 수 있습니다.";
            Game g = rt.Game;
            switch (card.Def.Code)
            {
                case "49008":
                    // 전자기 폭발 — 위협을 제거할 음모가 있어야 한다(위기 등으로 메인 음모만 막힌 경우는 부가 음모로 가능).
                    bool schemeOk = rt.SideSchemes.Any(sc => sc != null && g.SchemeThreatOf(sc) > 0)
                        || (rt.MainScheme != null && g.SchemeThreatOf(rt.MainScheme) > 0 && !rt.CrisisInPlay);
                    return schemeOk ? null : "전자기 폭발: 위협을 제거할 음모가 없습니다.";
                case "49009":
                    // 금속 파편 — 공격할 수 있는 적이 있어야 한다(쇼 재공격 금지·과거와 대면·경호 반영).
                    bool villainOk = rt.Villain != null && !g.GuardMinionInPlay && !g.W84CannotAttackVillain(rt.Active);
                    bool minionOk = rt.Minions.Any(m => !g.W84ShawCannotBeAttacked(m));
                    return (villainOk || minionOk) ? null : "금속 파편: 공격할 수 있는 적이 없습니다.";
                case "49010":
                    bool wrapped = rt.Minions.Any(m => g.W84WrappedInMetal(m));
                    return wrapped ? null : "자기 미사일: 금속에 휘감기다가 장착된 하수인이 없습니다.";
                case "49018":
                    bool ally = rt.Play.Any(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                                 !(c.Def.Code == "32066" && c.Host != null));
                    return ally ? null : "고귀한 희생: 버릴 동료가 없습니다.";
                case "49022":
                    string nemCode = null;
                    foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                        if (g.HeroDef != null && h.Hero == g.HeroDef.Code) nemCode = h.NemesisMinion;
                    if (string.IsNullOrEmpty(nemCode)) return "과거와 대면: 이 영웅의 네메시스 하수인이 없습니다.";
                    if (rt.Minions.Any(m => m.Def != null && m.Def.Code == nemCode))
                        return "과거와 대면: 네메시스 하수인이 이미 플레이에 있습니다.";
                    bool findable = g.SetAside.Any(c => c.Def != null && c.Def.Code == nemCode)
                        || g.EncounterDeck.Any(c => c.Def != null && c.Def.Code == nemCode)
                        || g.EncounterDiscard.Any(c => c.Def != null && c.Def.Code == nemCode);
                    return findable ? null : "과거와 대면: 찾을 수 있는 네메시스 하수인이 없습니다.";
                default:
                    return null;
            }
        }
    }
}
