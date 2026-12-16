using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  v3.13 — 울버린 · 스톰 영웅 팩 (Wave 6-4)
    //  규칙 본체는 Wave64.cs 의 W64* 헬퍼가 갖고, 핸들러는 그 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>35002 울버린의 발톱 — 히어로 행동: 소진 + 인쇄 비용만큼 피해 → 공격 이벤트를 공짜로.</summary>
    [CardHandler("35002", Trigger = CardTrigger.Activate)]
    public sealed class WolverineClawsHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W64ClawsAction(); }
    }

    /// <summary>35003 주빌리 — 등장 뒤 적 하나를 골라 이번 페이즈 기본 공격 +2 표적.</summary>
    [CardHandler("35003", Trigger = CardTrigger.AllyEnter)]
    public sealed class WolverineJubileeHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("주빌리", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            // 웨이브6 검수 — 반응이라 선택이고, 본문이 무효면 발동하지 않는다.
            if (rt.Game.IsTextBlanked(ally)) return;
            var pool = rt.Enemies.Where(e => e != null).ToList();
            if (pool.Count == 0) return;
            var jp = new ChoicePrompt
            {
                Title = ally.Name,
                Message = "적 하나를 골라 이번 페이즈 울버린·주빌리의 기본 공격 +2 표적으로 삼을까요?",
                PreviewCode = "35003",
                CancelLabel = "넘어간다"
            };
            jp.Add("반응 사용 — 표적 지정");
            if (rt.Choose(jp) != 0) return;
            Card t = pool.Count == 1 ? pool[0] : rt.PickEnemy("주빌리 — 공격 +2 표적", true, true, true);
            if (t == null) return;
            rt.Game.W64SetJubileeTarget(t);
            rt.Refresh();
        }
    }

    /// <summary>35007 로건의 오두막 — 일상 행동: 소진 → 버린 울버린 카드 1장을 덱에 섞는다.</summary>
    [CardHandler("35007", Trigger = CardTrigger.Activate)]
    public sealed class LoganCabinHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.Form != Form.AlterEgo)
            {
                rt.Say("로건의 오두막: 일상 형태에서만 사용할 수 있습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            if (card.Exhausted)
            {
                rt.Say("로건의 오두막이 이미 소진되었습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            // 웨이브6 검수 — 대상이 없거나 고르기를 취소하면 소진하지 않는다.
            if (g.W64LoganCabin()) card.Exhausted = true;
        }
    }

    /// <summary>35008 광전사 난무 — 피해 4, 격파하면 피해 2를 받고 반복.</summary>
    [CardHandler("35008", Trigger = CardTrigger.Event)]
    public sealed class BerserkerBarrageHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64BerserkerBarrage(); }
    }

    /// <summary>35009 난도질 — 공격 2회(피해 3).</summary>
    [CardHandler("35009", Trigger = CardTrigger.Event)]
    public sealed class SliceAndDiceHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64SliceAndDice(); }
    }

    /// <summary>35010 도약 강타 — 피해 8, 발톱으로 플레이했으면 압살.</summary>
    [CardHandler("35010", Trigger = CardTrigger.Event)]
    public sealed class LungingStrikeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64LungingStrike(); }
    }

    /// <summary>35011 냄새 추적 — 위협 3, 마지막 위협이면 카드 2장.</summary>
    [CardHandler("35011", Trigger = CardTrigger.Event)]
    public sealed class TrackByScentHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64TrackByScent(); }
    }

    /// <summary>35012 재생 치료 — 피해 4 치료 또는 기절·혼란 제거.</summary>
    [CardHandler("35012", Trigger = CardTrigger.Event)]
    public sealed class RegenerativeHealingHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64RegenerativeHealing(); }
    }

    /// <summary>35014 선파이어 — 등장 뒤 [energy] 소비 → 히어로 행동·반응 장착 카드 1장을 버린다.</summary>
    [CardHandler("35014", Trigger = CardTrigger.AllyEnter)]
    public sealed class SunfireHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // 웨이브6 검수 — "손에서 플레이한 뒤"라 놓기(put into play)로는 발동하지 않는다.
            if (!rt.Game.AllyEnteringFromHand || rt.Game.IsTextBlanked(ally)) return;
            rt.Game.W64Sunfire();
        }
    }

    /// <summary>35016 전사의 기술 — 기본 공격 난입: 카운터 1개 → 피해 +1.</summary>
    [CardHandler("35016", Trigger = CardTrigger.Interrupt)]
    public sealed class WarriorSkillHandler : IInterruptHandler
    {
        public bool TryCancel(CardRuntime rt, Card handCard, Card treachery) { return false; }
    }

    /// <summary>35017 비켜! — 피해 3(경호·순찰이면 5).</summary>
    [CardHandler("35017", Trigger = CardTrigger.Event)]
    public sealed class OuttaMyWayHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64OuttaMyWay(); }
    }

    /// <summary>35018 정밀 타격 — 피해 2, 격파하면 피해 2 치료.</summary>
    [CardHandler("35018", Trigger = CardTrigger.Event)]
    public sealed class PrecisionStrikeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64PrecisionStrike(); }
    }

    /// <summary>35022 무기 X — 일상 행동: 소진 + 피해 1 → 아이덴티티 고유 카드 1장을 뽑는다.</summary>
    [CardHandler("35022", Trigger = CardTrigger.Activate)]
    public sealed class WeaponXHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W64WeaponX(card); }
    }

    /// <summary>35023 패스트볼 스페셜 — 공격력 합계만큼 피해, 압살·관통.</summary>
    [CardHandler("35023", Trigger = CardTrigger.Event)]
    public sealed class FastballSpecialHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64FastballSpecial(); }
    }

    /// <summary>36006 스톰의 왕관 — 히어로 자원: 날씨 서포트의 인쇄 자원 1개.</summary>
    [CardHandler("36006", Trigger = CardTrigger.Resource)]
    public sealed class StormCrownHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            return rt.Game.W64CrownResource(card, opts);
        }
    }

    /// <summary>36008 오로로의 정원 — 일상 행동: 소진 → 피해 2 치료.</summary>
    [CardHandler("36008", Trigger = CardTrigger.Activate)]
    public sealed class OroroGardenHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W64Garden(card); }
    }

    /// <summary>36009 날씨의 여신 — 날씨 교체 + 새 날씨 특수.</summary>
    [CardHandler("36009", Trigger = CardTrigger.Event)]
    public sealed class WeatherGoddessHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64WeatherGoddess(); }
    }

    /// <summary>36010 폭우 — 위협 3, 허리케인이 있으면 그 특수.</summary>
    [CardHandler("36010", Trigger = CardTrigger.Event)]
    public sealed class TorrentialRainHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64TorrentialRain(); }
    }

    /// <summary>36011 번개 — 피해 8, 뇌우가 있으면 그 특수.</summary>
    [CardHandler("36011", Trigger = CardTrigger.Event)]
    public sealed class LightningBoltHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64LightningBolt(); }
    }

    /// <summary>36012 급속 냉동 — 방어 창에서만 쓴다(손에서 직접 플레이 금지).</summary>
    [CardHandler("36012", Trigger = CardTrigger.PlayBlock)]
    public sealed class FlashFreezeBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "급속 냉동: 빌런이 당신을 공격할 때 방어 창에서 사용합니다.";
        }
    }

    /// <summary>36012 급속 냉동 — 방어 창 밖에서 직접 내면 효과가 없다(안내만).</summary>
    [CardHandler("36012", Trigger = CardTrigger.Event)]
    public sealed class FlashFreezeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("급속 냉동은 빌런의 공격에 대한 방어 창에서 사용합니다.");
        }
    }

    /// <summary>36013 돌풍 — 플레이어 하나를 골라 빌런과 교전 하수인에게 피해 3 + 날씨 특수.</summary>
    [CardHandler("36013", Trigger = CardTrigger.Event)]
    public sealed class BlastOfWindHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64BlastOfWind(); }
    }

    /// <summary>36015 미라지 — 등장 뒤 암약이 저지보다 낮은 적을 기절.</summary>
    [CardHandler("36015", Trigger = CardTrigger.AllyEnter)]
    public sealed class MirageHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W64Mirage(ally); }
    }

    /// <summary>36017 픽시 — 손에서 플레이한 뒤 버린 더미의 [[엑스맨]] 동료 1장을 손에.</summary>
    [CardHandler("36017", Trigger = CardTrigger.AllyEnter)]
    public sealed class PixieHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            if (!rt.Game.AllyEnteringFromHand) return;   // 웨이브6 검수 — 손에서 플레이한 뒤만
            rt.Game.W64Pixie(ally);
        }
    }

    /// <summary>36020 내게로, 나의 엑스맨! — 덱 맨 위 5장에서 [[엑스맨]] 동료를 플레이.</summary>
    [CardHandler("36020", Trigger = CardTrigger.Event)]
    public sealed class ToMeMyXMenHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W64ToMeMyXMen(card); }
    }

    /// <summary>36022 포지 — 등장 뒤 [[엑스맨]]·[[엑스포스]] 서포트 1장을 손에.</summary>
    [CardHandler("36022", Trigger = CardTrigger.AllyEnter)]
    public sealed class ForgeHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W64Forge(ally); }
    }

    // ════════════════════════════════════════════════════════════════════════
    //  조우 — 울버린 네메시스 (오메가 레드 · 레이디 데스스트라이크)
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>35027 과거의 악마들 — 의무.</summary>
    [CardHandler("35027", Trigger = CardTrigger.Obligation)]
    public sealed class PastDemonsHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            rt.Game.W64PastDemons(obligation);
        }
    }

    /// <summary>35030 데스팩터 — 당신의 아이덴티티에게 장착.</summary>
    [CardHandler("35030", Trigger = CardTrigger.Attach)]
    public sealed class DeathFactorAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            rt.Game.W64AttachDeathFactor(attachment);
            return true;
        }
    }

    /// <summary>35031 촉수 강타 — 기절 + 피해 1(이미 기절이면 4).</summary>
    [CardHandler("35031", Trigger = CardTrigger.Treachery)]
    public sealed class TentacleStrikeHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W64TentacleStrike(); }
    }

    /// <summary>35031 촉수 강타 — ★부스트.</summary>
    [CardHandler("35031", Trigger = CardTrigger.Boost)]
    public sealed class TentacleStrikeBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage) { rt.Game.W64TentacleStrike(); }
    }

    /// <summary>35035 복수 추구 — 레이디 데스스트라이크 활성화/소환.</summary>
    [CardHandler("35035", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class SeekingVengeanceHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            rt.Game.W64SeekingVengeance();
        }
    }

    /// <summary>35036 아다만티움 개조 — 사본이 없는 적에게 장착.</summary>
    [CardHandler("35036", Trigger = CardTrigger.Attach)]
    public sealed class AdamantiumUpgradesAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            rt.Game.W64AttachAdamantiumUpgrades(attachment);
            return true;
        }
    }

    /// <summary>35036 아다만티움 개조 — 히어로 행동: 세 자원을 소비해 버린다.</summary>
    [CardHandler("35036", Trigger = CardTrigger.Activate)]
    public sealed class AdamantiumUpgradesActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W64DiscardAdamantiumUpgrades(card); }
    }

    /// <summary>35037 베고 가르기 — 무작위 버리기 + 인쇄 자원 수만큼 피해.</summary>
    [CardHandler("35037", Trigger = CardTrigger.Treachery)]
    public sealed class HackAndSlashHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W64HackAndSlash(); }
    }

    /// <summary>35037 베고 가르기 — ★부스트.</summary>
    [CardHandler("35037", Trigger = CardTrigger.Boost)]
    public sealed class HackAndSlashBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage) { rt.Game.W64HackAndSlash(); }
    }

    // ════════════════════════════════════════════════════════════════════════
    //  조우 — 스톰 네메시스 (모록 · 그림자 왕)
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>36030 폐소공포증 — 의무.</summary>
    [CardHandler("36030", Trigger = CardTrigger.Obligation)]
    public sealed class ClaustrophobiaHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
            rt.Game.W64Claustrophobia(obligation);
        }
    }

    /// <summary>36030 폐소공포증 — 일상 행동: 오로로 먼로 소진 → 게임에서 제거.</summary>
    [CardHandler("36030", Trigger = CardTrigger.Activate)]
    public sealed class ClaustrophobiaActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W64ClaustrophobiaRelease(card); }
    }

    /// <summary>36032 모록의 지도자 — 격파될 때 칼부림을 찾아 공개.</summary>
    [CardHandler("36032", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class LeaderOfTheMorlocksHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W64MorlocksDefeated(); }
    }

    /// <summary>36033 스위치블레이드 — 인쇄 공격력이 가장 높은 하수인에게 장착.</summary>
    [CardHandler("36033", Trigger = CardTrigger.Attach)]
    public sealed class SwitchbladeHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            rt.Game.W64AttachSwitchblade(attachment);
            return true;
        }
    }

    /// <summary>36034 칼부림 — 일상이면 쇄도, 히어로면 가장 센 적과 피해를 주고받는다.</summary>
    [CardHandler("36034", Trigger = CardTrigger.Treachery)]
    public sealed class KnifeFightHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W64KnifeFight(); }
    }

    /// <summary>36036 그림자 왕 — 등장 시 빙의를 찾아 공개.</summary>
    [CardHandler("36036", Trigger = CardTrigger.MinionEnter)]
    public sealed class ShadowKingEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            rt.Game.W64ShadowKingEnter();
        }
    }

    /// <summary>36037 아스트랄계의 지배자 — 격파될 때 빙의 1장을 버린다.</summary>
    [CardHandler("36037", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class RulerOfTheAstralPlaneHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W64RulerDefeated(); }
    }

    /// <summary>36037 아스트랄계의 지배자 — ★부스트: 지배된 하수인과 교전 중이면 공개.</summary>
    [CardHandler("36037", Trigger = CardTrigger.Boost)]
    public sealed class RulerBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage) { rt.Game.W64RulerBoost(boost); }
    }

    /// <summary>36038 빙의 — 저지가 가장 낮은 동료를 [[지배됨]] 하수인으로.</summary>
    [CardHandler("36038", Trigger = CardTrigger.Attach)]
    public sealed class PossessedAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            rt.Game.W64AttachPossessed(attachment);
            return true;
        }
    }

    /// <summary>36039 아스트랄 공격 — 각 지배된 하수인이 활성화.</summary>
    [CardHandler("36039", Trigger = CardTrigger.Treachery)]
    public sealed class AstralAttackHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W64AstralAttack(); }
    }

    /// <summary>36039 아스트랄 공격 — ★부스트: 버린 더미의 그림자 왕 카드를 조우 덱에.</summary>
    [CardHandler("36039", Trigger = CardTrigger.Boost)]
    public sealed class AstralAttackBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage) { rt.Game.W64AstralBoost(); }
    }
}
