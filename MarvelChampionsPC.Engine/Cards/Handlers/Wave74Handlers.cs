using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  v3.16.3 — X-23 · 데드풀 영웅 팩 (Wave 7-4) · 'Pool 성향 · 드레드풀
    //  규칙 본체는 Wave74.cs · Wave74Cards.cs 의 W74* 헬퍼가 갖고, 핸들러는 그 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── X-23 이벤트

    /// <summary>43005 발톱의 달인.</summary>
    [CardHandler("43005", Trigger = CardTrigger.Event)]
    public sealed class ClawMasteryHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (rt.Form != Form.Hero || !rt.Game.IsX23Hero) { rt.Say("발톱의 달인은 X-23의 히어로 형태에서만 쓸 수 있습니다."); return; }
            rt.Game.W74ClawMastery();
        }
    }

    /// <summary>43006 재생 장수.</summary>
    [CardHandler("43006", Trigger = CardTrigger.Event)]
    public sealed class RegenerativeLongevityHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74RegenerativeLongevity(); }
    }

    /// <summary>43016 치명타 — 승리 영역에 부가 음모가 있을 때만.</summary>
    [CardHandler("43016", Trigger = CardTrigger.Event)]
    public sealed class CriticalHitHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Say("치명타: 히어로가 적을 공격한 뒤 반응으로 사용합니다."); }
    }

    /// <summary>43040 예상된 공격 — 승리 영역에 부가 음모가 있을 때만, 히어로에게 강인함.</summary>
    [CardHandler("43040", Trigger = CardTrigger.Event)]
    public sealed class AnticipatedAttackHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74AnticipatedAttack(); }
    }

    /// <summary>43004·43007·43038 — 난입으로만 쓰는 카드(직접 플레이하면 안내).</summary>
    [CardHandler("43004", Trigger = CardTrigger.Event)]
    public sealed class AnimalInstinctHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("동물적 본능: 기본 저지를 할 때 난입으로 사용합니다.");
        }
    }

    [CardHandler("43007", Trigger = CardTrigger.Event)]
    public sealed class SisterlyBondHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("자매의 유대: 허니 배저가 공격·저지할 때 난입으로 사용합니다.");
        }
    }

    [CardHandler("43038", Trigger = CardTrigger.Event)]
    public sealed class PredictablePloyHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("뻔한 계획: 조우 덱에서 배반 카드가 공개될 때 난입으로 사용합니다.");
        }
    }

    /// <summary>43017 승리의 순간(재판 12030) — 공격으로 격파한 뒤 반응.</summary>
    [CardHandler("43017", Trigger = CardTrigger.Event)]
    public sealed class MomentOfTriumphX23Handler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("승리의 순간: 공격으로 적을 격파한 뒤 반응으로 사용합니다.");
        }
    }

    // 웨이브7 검수(43) — 반응·난입 전용 카드의 직접 플레이 차단 + 발톱의 달인 사전 제한.
    [CardHandler("43004", Trigger = CardTrigger.PlayBlock)]
    public sealed class AnimalInstinctBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card) { return "동물적 본능은 X-23이 기본 저지를 할 때 난입으로만 사용할 수 있습니다."; }
    }

    [CardHandler("43007", Trigger = CardTrigger.PlayBlock)]
    public sealed class SisterlyBondBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card) { return "자매의 유대는 허니 배저가 공격·저지할 때 난입으로만 사용할 수 있습니다."; }
    }

    [CardHandler("43016", Trigger = CardTrigger.PlayBlock)]
    public sealed class CriticalHitBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card) { return "치명타는 히어로가 적을 공격한 뒤 반응으로만 사용할 수 있습니다."; }
    }

    [CardHandler("43017", Trigger = CardTrigger.PlayBlock)]
    public sealed class MomentOfTriumphBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card) { return "승리의 순간은 공격으로 적을 격파한 뒤 반응으로만 사용할 수 있습니다."; }
    }

    [CardHandler("43038", Trigger = CardTrigger.PlayBlock)]
    public sealed class PredictablePloyBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card) { return "뻔한 계략은 조우 덱에서 배반 카드가 공개될 때 난입으로만 사용할 수 있습니다."; }
    }

    [CardHandler("43040", Trigger = CardTrigger.PlayBlock)]
    public sealed class AnticipatedAttackBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card) { return "예상된 공격은 적이 공격을 시작할 때 난입으로만 사용할 수 있습니다."; }
    }

    [CardHandler("43005", Trigger = CardTrigger.PlayBlock)]
    public sealed class ClawMasteryBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.Hero || !rt.Game.IsX23Hero) return "발톱의 달인은 X-23의 히어로 형태에서만 쓸 수 있습니다.";
            if (rt.Game.W74ClawMasteryUsedThisRound) return "발톱의 달인은 라운드당 1장만 플레이할 수 있습니다.";
            return null;
        }
    }

    // ── X-23 발동(클릭) 카드

    /// <summary>43002 X-23의 발톱.</summary>
    [CardHandler("43002", Trigger = CardTrigger.Activate)]
    public sealed class X23ClawsHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74ClawsAction(card); }
    }

    /// <summary>43008 자매단.</summary>
    [CardHandler("43008", Trigger = CardTrigger.Activate)]
    public sealed class SisterhoodHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74Sisterhood(card); }
    }

    /// <summary>43013 붐붐 — 동료의 행동 능력.</summary>
    [CardHandler("43013", Trigger = CardTrigger.Activate)]
    public sealed class BoomBoomHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74BoomBoomAction(card); }
    }

    /// <summary>43025 IPAC.</summary>
    [CardHandler("43025", Trigger = CardTrigger.Activate)]
    public sealed class X23IpacHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W73Ipac(card); }
    }

    /// <summary>43026 엑스 벙커.</summary>
    [CardHandler("43026", Trigger = CardTrigger.Activate)]
    public sealed class X23XBunkerHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W73XBunker(card); }
    }

    // ── 데드풀 이벤트

    [CardHandler("44003", Trigger = CardTrigger.Event)]
    public sealed class ExhaustingPersonalityHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74ExhaustingPersonality(); }
    }

    [CardHandler("44004", Trigger = CardTrigger.Event)]
    public sealed class MaximumEffortHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74TradeLife(false); }
    }

    [CardHandler("44006", Trigger = CardTrigger.Event)]
    public sealed class YooHooHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74TradeLife(true); }
    }

    [CardHandler("44005", Trigger = CardTrigger.Event)]
    public sealed class MetaknowledgeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74MetaknowledgeDirect(); }
    }

    [CardHandler("44012", Trigger = CardTrigger.Event)]
    public sealed class ThisCardIsFireHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74ThisCardIsFire(); }
    }

    [CardHandler("44018", Trigger = CardTrigger.Event)]
    public sealed class CutupperHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74Cutupper(); }
    }

    [CardHandler("44019", Trigger = CardTrigger.Event)]
    public sealed class DaBombHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74DaBomb(); }
    }

    [CardHandler("44020", Trigger = CardTrigger.Event)]
    public sealed class GetRageyHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74GetRagey(); }
    }

    [CardHandler("44021", Trigger = CardTrigger.Event)]
    public sealed class IGotThisHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74IGotThis(); }
    }

    [CardHandler("44022", Trigger = CardTrigger.Event)]
    public sealed class NotMyResponsibilityHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74NotMyResponsibilityArm(); }
    }

    [CardHandler("44023", Trigger = CardTrigger.Event)]
    public sealed class PoolInspectionHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74PoolInspection(); }
    }

    [CardHandler("44031", Trigger = CardTrigger.Event)]
    public sealed class DpFrenemiesHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74Frenemies(); }
    }

    [CardHandler("44046", Trigger = CardTrigger.Event)]
    public sealed class BreakTimeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74BreakTime(); }
    }

    [CardHandler("44048", Trigger = CardTrigger.Event)]
    public sealed class MulliganHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W74Mulligan(); }
    }

    [CardHandler("44017", Trigger = CardTrigger.Event)]
    public sealed class BarelyAScratchHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("긁힌 것도 아님: 공격으로 피해를 받으려 할 때 방어 난입으로 사용합니다.");
        }
    }

    [CardHandler("44047", Trigger = CardTrigger.Event)]
    public sealed class GetInFrontOfMeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("내 앞에 서!: 배반 카드가 공개될 때 난입으로 사용합니다.");
        }
    }

    [CardHandler("44044", Trigger = CardTrigger.Event)]
    public sealed class NegasonicHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("네가소닉 틴에이지 워헤드: 배반 카드가 공개될 때 난입으로 사용합니다.");
        }
    }

    // ── 데드풀 발동(클릭) 카드

    [CardHandler("44009", Trigger = CardTrigger.Activate)]
    public sealed class ArmedToTheTeethHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74ArmedToTheTeeth(card); }
    }

    [CardHandler("44010", Trigger = CardTrigger.Activate)]
    public sealed class DeadpoolKatanaHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74KatanaAction(card); }
    }

    [CardHandler("44030", Trigger = CardTrigger.Activate)]
    public sealed class StickToItivenessHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74StickToItiveness(card); }
    }

    [CardHandler("44040", Trigger = CardTrigger.Activate)]
    public sealed class AntiRegenRayHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74AntiRegenRayAction(card); }
    }

    [CardHandler("44049", Trigger = CardTrigger.Activate)]
    public sealed class CorpsShipHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74CorpsShip(card); }
    }

    [CardHandler("44050", Trigger = CardTrigger.Activate)]
    public sealed class PlotConvenienceHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74PlotConvenience(card); }
    }

    [CardHandler("44053", Trigger = CardTrigger.Activate)]
    public sealed class BlackoutHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74Blackout(card); }
    }

    [CardHandler("44056", Trigger = CardTrigger.Activate)]
    public sealed class RockPaperScissorsHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74RockPaperScissors(card); }
    }

    [CardHandler("44057", Trigger = CardTrigger.Activate)]
    public sealed class TicTacToeHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74TicTacToe(card); }
    }

    [CardHandler("44058", Trigger = CardTrigger.Activate)]
    public sealed class WarHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74War(card); }
    }

    [CardHandler("44052", Trigger = CardTrigger.Activate)]
    public sealed class BazookaHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74Bazooka(card); }
    }

    /// <summary>44056 가위바위보 · 44057 틱택토 · 44053 · 44058 은 업그레이드의 '히어로 행동'이다.
    /// 같은 코드에 이벤트 핸들러가 없으므로 Activate 로만 등록한다.</summary>

    // ── 동료 · 하수인 진입/격파

    /// <summary>44043 밥, 하이드라의 요원 — 등장 시 피해 2 또는 위협 1 제거.</summary>
    [CardHandler("44043", Trigger = CardTrigger.AllyEnter)]
    public sealed class BobHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W74BobEnter(ally); }
    }

    /// <summary>44038 드레드풀 — 첫 번째 플레이어와 교전.</summary>
    [CardHandler("44038", Trigger = CardTrigger.MinionEnter)]
    public sealed class DreadpoolEnterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            int fi = System.Math.Max(0, System.Math.Min(rt.Game.Players.Count - 1, rt.Game.FirstPlayerIndex));
            PlayerState first = rt.Game.Players[fi];
            if (first == null || first.Defeated) first = rt.Game.Players.FirstOrDefault(p => p != null && !p.Defeated);
            if (first != null && minion != null) minion.EngagedWith = first;
            rt.Say("드레드풀: 첫 번째 플레이어와 교전합니다.");
        }
    }

    /// <summary>43029 레이디 데스스트라이크 — 격파될 때.</summary>
    [CardHandler("43029", Trigger = CardTrigger.MinionDefeat)]
    public sealed class LadyDeathstrikeDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W74LadyDeathstrikeDefeat(); }
    }

    /// <summary>44013 도그풀 — 격파될 때 적 하나에게 피해 1.</summary>
    [CardHandler("44013", Trigger = CardTrigger.MinionDefeat)]
    public sealed class DogpoolDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W74DogpoolDefeat(); }
    }

    /// <summary>44016 레이디 데드풀 — 격파될 때 정예 아닌 하수인 격파.</summary>
    [CardHandler("44016", Trigger = CardTrigger.MinionDefeat)]
    public sealed class LadyDeadpoolDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W74LadyDeadpoolDefeat(); }
    }

    /// <summary>44038 드레드풀 — 격파될 때 조우 카드 1장.</summary>
    [CardHandler("44038", Trigger = CardTrigger.MinionDefeat)]
    public sealed class DreadpoolDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W74DreadpoolDefeat(minion); }
    }

    // ── 부가 음모 진입

    /// <summary>44039 무서운 짓 — 공개될 때 'Pool 플레이어당 위협 2.</summary>
    [CardHandler("44039", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class DreadfulDeedsHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;
            rt.Game.W74DreadfulDeeds(scheme);
        }
    }

    /// <summary>43030 복수의 이름으로 — 각 적이 보복 1을 얻는다(수치는 Game.W74RetaliateBonus 가 준다).</summary>
    [CardHandler("43030", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class InTheNameOfVengeanceHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            rt.Say("복수의 이름으로: 각 적이 보복 1을 얻습니다.");
        }
    }

    // ── 장착

    /// <summary>43031 사이버 개조 — 레이디 데스스트라이크(없으면 하수인)에게.</summary>
    [CardHandler("43031", Trigger = CardTrigger.Attach)]
    public sealed class CybermodsAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W74AttachCybermods(attachment); }
    }

    /// <summary>43032 치명상 — 아이덴티티에게.</summary>
    [CardHandler("43032", Trigger = CardTrigger.Attach)]
    public sealed class CriticalWoundAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Identity == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say("치명상: 아이덴티티에게 장착합니다. (턴이 끝날 때 버리고 피해 4)");
            return true;
        }
    }

    /// <summary>44035 타불라 라사 16 — 아이덴티티에게 장착(인쇄 텍스트 무효).</summary>
    [CardHandler("44035", Trigger = CardTrigger.Attach)]
    public sealed class TabulaRasaAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            if (rt.Identity == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = rt.Identity;
            rt.Identity.Attachments.Add(attachment);
            rt.Say("타불라 라사 16: 아이덴티티에게 장착합니다. (특성만 남고 인쇄 텍스트 무효)");
            rt.Game.RecalcIdentity();
            return true;
        }
    }

    /// <summary>44035 일상 행동: [mental][mental] → 버린다.</summary>
    [CardHandler("44035", Trigger = CardTrigger.Activate)]
    public sealed class TabulaRasaActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W74TabulaRasaAction(card); }
    }

    /// <summary>44040 재생 방지 광선 — 드레드풀(없으면 빌런)에게.</summary>
    [CardHandler("44040", Trigger = CardTrigger.Attach)]
    public sealed class AntiRegenRayAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W74AttachAntiRegenRay(attachment); }
    }

    /// <summary>44041 '풀'화 — 비용이 가장 높은 동료에게(조종자와 교전).</summary>
    [CardHandler("44041", Trigger = CardTrigger.Attach)]
    public sealed class PoolIzedAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment) { return rt.Game.W74AttachPoolIzed(attachment); }
    }

    // ── 배반

    /// <summary>43033 베고 가르기 — 손에서 무작위 1장, 인쇄 자원 수만큼 피해.</summary>
    [CardHandler("43033", Trigger = CardTrigger.Treachery, Pack = "w74")]
    public sealed class X23HackAndSlashHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W74HackAndSlash("베고 가르기"); }
    }

    /// <summary>43033 베고 가르기 — ★부스트(원본 35037과 같은 문구·같은 피해 전 해결).</summary>
    [CardHandler("43033", Trigger = CardTrigger.Boost)]   // 원본 35037과 동일하게 Pack 미지정(CoreOnly 경로) — w74 팩 부스트 디스패치는 없음
    public sealed class X23HackAndSlashBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage) { rt.Game.W74HackAndSlash("베고 가르기 (부스트)"); }
    }

    /// <summary>44042 메타 살의.</summary>
    [CardHandler("44042", Trigger = CardTrigger.Treachery, Pack = "w74")]
    public sealed class MetacidalTendenciesHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W74MetacidalTendencies(); }
    }

    /// <summary>44037 무한 데드풀들의 위기 — 따로 빼 둔 세트를 공개·섞기.</summary>
    [CardHandler("44037", Trigger = CardTrigger.Treachery, Pack = "w74")]
    public sealed class CrisisOfInfiniteDeadpoolsHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.W74CrisisOfInfiniteDeadpools();
            treachery.Zone = Zone.Removed;
            rt.Say("무한 데드풀들의 위기: 이 카드를 게임에서 제거합니다.");
        }
    }

    // ── 플레이 제한

    /// <summary>43012 찔린 상처 — 이번 턴 X-23·허니 배저가 공격한 적이 있어야 한다.</summary>
    [CardHandler("43012", Trigger = CardTrigger.PlayBlock)]
    public sealed class PunctureWoundPlayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            bool any = rt.Game.Enemies.Any(e => e.Def != null && rt.Game.W74AttackedThisTurn(e) &&
                                                 !e.Attachments.Any(a => a.Def != null && a.Def.Code == "43012"));
            return any ? null : "찔린 상처: 이번 턴에 X-23이나 허니 배저가 공격한 적이 없습니다.";
        }
    }

    /// <summary>43016·43038·43040 — 승리 영역에 부가 음모가 있어야 한다.</summary>
    [CardHandler("43016", Trigger = CardTrigger.PlayBlock)]
    public sealed class VictorySchemePlayBlockA : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.W71VictorySideSchemeCount > 0 ? null : "승리 영역에 부가 음모가 있어야 플레이할 수 있습니다.";
        }
    }

    [CardHandler("43038", Trigger = CardTrigger.PlayBlock)]
    public sealed class VictorySchemePlayBlockB : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.W71VictorySideSchemeCount > 0 ? null : "승리 영역에 부가 음모가 있어야 플레이할 수 있습니다.";
        }
    }

    [CardHandler("43040", Trigger = CardTrigger.PlayBlock)]
    public sealed class VictorySchemePlayBlockC : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.W71VictorySideSchemeCount > 0 ? null : "승리 영역에 부가 음모가 있어야 플레이할 수 있습니다.";
        }
    }

    /// <summary>44048 멀리건 — 이번 단계에 다른 카드를 플레이했다면 쓸 수 없다(라운드 근사).</summary>
    [CardHandler("44048", Trigger = CardTrigger.PlayBlock)]
    public sealed class MulliganPlayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.CardsPlayedThisRound > 0 ? "멀리건: 이번 단계에 다른 카드를 플레이했다면 쓸 수 없습니다." : null;
        }
    }

    /// <summary>44031 프레너미즈 — 팀업: 케이블과 데드풀이 모두 있어야 한다.</summary>
    [CardHandler("44031", Trigger = CardTrigger.PlayBlock)]
    public sealed class FrenemiesPlayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            // 웨이브7 감사 B — 케이블 히어로(40001a)·데드풀 동료(40024)도 인정한다.
            bool cable = rt.Game.W74FindCharacter("40001a", "44002", "45011") != null;
            bool dp = rt.Game.W74FindCharacter("44001a", "40024") != null;
            if (cable && dp) return null;
            return "프레너미: 케이블과 데드풀이 모두 플레이에 있어야 합니다.";
        }
    }

    /// <summary>44054 주의 분산 — 정예가 아닌 하수인이 있어야 한다.</summary>
    [CardHandler("44054", Trigger = CardTrigger.PlayBlock)]
    public sealed class DistractionPlayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            bool any = rt.Minions.Any(m => m.Def != null && !rt.Game.HasTrait(m, "Elite") &&
                                           !m.Attachments.Any(a => a.Def != null && a.Def.Code == "44054"));
            return any ? null : "주의 분산: 장착할 정예가 아닌 하수인이 없습니다.";
        }
    }

    /// <summary>44051 기습 — 부가 음모가 있어야 한다.</summary>
    [CardHandler("44051", Trigger = CardTrigger.PlayBlock)]
    public sealed class AmbushPlayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.VisibleSideSchemes().Any(s => s.Def != null) ? null : "기습: 장착할 부가 음모가 없습니다."; // 구간11 재검수 B: 3B 제외
        }
    }

    /// <summary>43020 정면 돌파 — 영속이 아닌 부가 음모가 있어야 한다.</summary>
    [CardHandler("43020", Trigger = CardTrigger.PlayBlock)]
    public sealed class DirectApproachPlayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.VisibleSideSchemes().Any(s => s.Def != null && !s.Def.Permanent) ? null : "정면 돌파: 장착할 부가 음모가 없습니다."; // 구간11 재검수 B: 3B 제외
        }
    }

    /// <summary>44041 '풀'화 — '풀'화가 붙지 않은 동료가 있어야 한다(없으면 쇄도).</summary>
    [CardHandler("44041", Trigger = CardTrigger.PlayBlock)]
    public sealed class PoolIzedPlayBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            bool any = rt.Play.Any(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                        !c.Attachments.Any(a => a.Def != null && a.Def.Code == "44041"));
            return any ? null : null;
        }
    }
}
