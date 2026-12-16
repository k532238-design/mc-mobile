using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  v3.16.0 — 넥스트 에볼루션 (Wave 7-1) · 케이블 · 도미노 · 성향/기본
    //  규칙 본체는 Wave71.cs · Wave71Cards.cs 의 W71* 헬퍼가 갖고, 핸들러는 그 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트

    /// <summary>40002 바디슬라이드 — 형태 전환.</summary>
    [CardHandler("40002", Trigger = CardTrigger.Event)]
    public sealed class BodyslideHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W71Bodyslide(); }
    }

    /// <summary>40003 정신 스캔 — 위협 3 + 승리 영역 부가 음모 수.</summary>
    [CardHandler("40003", Trigger = CardTrigger.Event)]
    public sealed class MindScanHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W71MindScan(); }
    }

    /// <summary>40004 예지 — 조우 덱 맨 위 X장.</summary>
    [CardHandler("40004", Trigger = CardTrigger.Event)]
    public sealed class PrecognitionHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W71Precognition(); }
    }

    /// <summary>40005 염동 폭발 — 피해 6 + 승리 영역 부가 음모 수.</summary>
    [CardHandler("40005", Trigger = CardTrigger.Event)]
    public sealed class TelekineticBlastEventHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W71TelekineticBlastEvent(); }
    }

    /// <summary>40017 임무 계획 — 동료 필수 피해 면제.</summary>
    [CardHandler("40017", Trigger = CardTrigger.Event)]
    public sealed class MissionPlanningHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W71MissionPlanning(); }
    }

    /// <summary>40026 프레너미즈 — 케이블·데드풀 피해 1, 서로 다른 음모 위협 3씩.</summary>
    [CardHandler("40026", Trigger = CardTrigger.Event)]
    public sealed class FrenemiesHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W71Frenemies(); }
    }

    /// <summary>40040 제대로 된 운동.</summary>
    [CardHandler("40040", Trigger = CardTrigger.Event)]
    public sealed class AGoodWorkoutHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W71AGoodWorkout(); }
    }

    /// <summary>40041 행운의 여신.</summary>
    [CardHandler("40041", Trigger = CardTrigger.Event)]
    public sealed class LuckBeALadyHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W71LuckBeALady(); }
    }

    /// <summary>40042 적시적소.</summary>
    [CardHandler("40042", Trigger = CardTrigger.Event)]
    public sealed class RightPlaceRightTimeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W71RightPlaceRightTime(); }
    }

    /// <summary>40052 균형 맞추기 (재판).</summary>
    [CardHandler("40052", Trigger = CardTrigger.Event)]
    public sealed class EvenTheOddsReprintHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W71EvenTheOdds(); }
    }

    /// <summary>40053 합동 수사.</summary>
    [CardHandler("40053", Trigger = CardTrigger.Event)]
    public sealed class TeamInvestigationHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W71TeamInvestigation(); }
    }

    /// <summary>40058 패거리.</summary>
    [CardHandler("40058", Trigger = CardTrigger.Event)]
    public sealed class ThePosseHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W71ThePosse(); }
    }

    // ── 동료 진입

    [CardHandler("40014", Trigger = CardTrigger.AllyEnter)]
    public sealed class CalibanHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W71CalibanEnter(ally); }
    }

    [CardHandler("40015", Trigger = CardTrigger.AllyEnter)]
    public sealed class FantomexHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W71FantomexEnter(ally); }
    }

    [CardHandler("40016", Trigger = CardTrigger.AllyEnter)]
    public sealed class SunspotHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W71SunspotEnter(ally); }
    }

    [CardHandler("40025", Trigger = CardTrigger.AllyEnter)]
    public sealed class DeathlokHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W71DeathlokEnter(ally); }
    }

    [CardHandler("40204", Trigger = CardTrigger.AllyEnter)]
    public sealed class HopeSummersHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W71HopeSummersEnter(ally); }
    }

    // ── 발동 (업그레이드 · 서포트 · 동료)

    [CardHandler("40008", Trigger = CardTrigger.Activate)]
    public sealed class ProfessorHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W71ProfessorAction(card); }
    }

    [CardHandler("40011", Trigger = CardTrigger.Activate)]
    public sealed class PlasmaRifleHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W71PlasmaRifleAction(card); }
    }

    [CardHandler("40021", Trigger = CardTrigger.Activate)]
    public sealed class EvaHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W71EvaAction(card); }
    }

    [CardHandler("40038", Trigger = CardTrigger.Activate)]
    public sealed class DiamondbackHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W71DiamondbackAction(card); }
    }

    [CardHandler("40044", Trigger = CardTrigger.Activate)]
    public sealed class PipThePugHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W71PipThePugAction(card); }
    }

    [CardHandler("40045", Trigger = CardTrigger.Activate)]
    public sealed class PaintedLadyHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W71PaintedLadyAction(card); }
    }

    [CardHandler("40046", Trigger = CardTrigger.Activate)]
    public sealed class DominoPistolHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W71DominoPistolAction(card); }
    }

    [CardHandler("40056", Trigger = CardTrigger.Activate)]
    public sealed class AtlasBearHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W71AtlasBearAction(card); }
    }

    [CardHandler("40065", Trigger = CardTrigger.Activate)]
    public sealed class MemoriesOfArmageddonHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W71MemoriesDiscardAction(card); }
    }

    [CardHandler("40069", Trigger = CardTrigger.Activate)]
    public sealed class SuperpowerFeedbackHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W71SuperpowerFeedbackAction(card); }
    }

    // ── 자원

    /// <summary>40007 그레이몰킨 — 소진 → [energy].</summary>
    [CardHandler("40007", Trigger = CardTrigger.Resource)]
    public sealed class GraymalkinResourceHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            return rt.Game.W71GraymalkinResource(card, playing, opts);
        }
    }

    // ── 난입 · 장착

    /// <summary>40034 염동 역장 (네메시스) — 스트라이프, 없으면 빌런에게 장착.</summary>
    [CardHandler("40034", Trigger = CardTrigger.Attach)]
    public sealed class NemesisForceFieldAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card card) { return rt.Game.W71AttachNemesisForceField(card); }
    }

    /// <summary>40069 초능력 반동 — 당신의 아이덴티티에게 장착.</summary>
    [CardHandler("40069", Trigger = CardTrigger.Attach)]
    public sealed class SuperpowerFeedbackAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card card) { return rt.Game.W71AttachToIdentity(card); }
    }

    // ── 플레이 조건 (부가 음모 · 패거리)

    /// <summary>40017 임무 계획 — 승리 영역에 부가 음모가 있을 때만.</summary>
    [CardHandler("40017", Trigger = CardTrigger.PlayBlock)]
    public sealed class MissionPlanningBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            if (rt.Game.W71VictorySideSchemeCount > 0) return null;
            return "임무 계획: 승리 영역에 부가 음모가 있을 때만 플레이할 수 있습니다.";
        }
    }

    /// <summary>40058 패거리 — [[패거리]] 캐릭터를 3명 이상 조종할 때만.</summary>
    [CardHandler("40058", Trigger = CardTrigger.PlayBlock)]
    public sealed class ThePosseBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            int n = 0;
            if (g.Identity != null && g.HasTrait(g.Identity, "Posse")) n++;
            n += g.Play.Count(c => c.Def != null && c.Def.Kind == CardType.Ally && g.HasTrait(c, "Posse"));
            if (n >= 3) return null;
            return $"패거리: [[패거리]] 캐릭터를 3명 이상 조종할 때만 플레이할 수 있습니다. (지금 {n}명)";
        }
    }

    // ── 부스트

    /// <summary>40034 염동 역장(네메시스) ★ — 활성화 중인 적에게 장착.</summary>
    [CardHandler("40034", Trigger = CardTrigger.Boost)]
    public sealed class NemesisForceFieldBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // 웨이브7 검수(40034) — 부스트 ★는 활성화 중인 적에게 장착한다.
            rt.Game.W71AttachNemesisForceField(boost, rt.Game.BoostActivatingEnemy);
        }
    }

    /// <summary>40035 정신 스캔 ★ — 혼란.</summary>
    [CardHandler("40035", Trigger = CardTrigger.Boost)]
    public sealed class NemesisMindScanBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.AddStatus(rt.Game.Identity, Status.Confused, "혼란");
            rt.Say("정신 스캔(부스트): 혼란 상태가 됩니다.");
        }
    }

    /// <summary>40036 염동 폭발 ★ — 기절.</summary>
    [CardHandler("40036", Trigger = CardTrigger.Boost)]
    public sealed class NemesisTelekineticBlastBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.AddStatus(rt.Game.Identity, Status.Stunned, "기절");
            rt.Say("염동 폭발(부스트): 기절 상태가 됩니다.");
        }
    }

    // ── 배반

    [CardHandler("40035", Trigger = CardTrigger.Treachery)]
    public sealed class NemesisMindScanHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W71TreacheryMindScan(); }
    }

    [CardHandler("40036", Trigger = CardTrigger.Treachery)]
    public sealed class NemesisTelekineticBlastHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W71TreacheryTelekineticBlast(); }
    }

    // ── 하수인 · 부가 음모 등장

    [CardHandler("40066", Trigger = CardTrigger.MinionEnter)]
    public sealed class TopazHandler : IMinionEnterHandler
    {
        // 웨이브7 검수(40066) — "공개될 때"라 공개 배치가 아니면 발동하지 않는다.
        public void OnMinionEnter(CardRuntime rt, Card minion) { if (rt.IsRevealed) rt.Game.W71TopazEnter(minion); }
    }

    [CardHandler("40068", Trigger = CardTrigger.MinionEnter)]
    public sealed class PrototypeHandler : IMinionEnterHandler
    {
        // 웨이브7 검수(40068) — "공개될 때"라 공개 배치가 아니면 발동하지 않는다.
        public void OnMinionEnter(CardRuntime rt, Card minion) { if (rt.IsRevealed) rt.Game.W71PrototypeEnter(minion); }
    }

    [CardHandler("40067", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class NotMyLuckyDayHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;
            rt.Game.W71NotMyLuckyDay(scheme);
        }
    }
}
