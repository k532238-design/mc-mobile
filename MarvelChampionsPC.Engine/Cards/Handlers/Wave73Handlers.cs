using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  v3.16.2 — 사일록(Psylocke) · 엔젤(Angel) 영웅 팩 (Wave 7-3)
    //  규칙 본체는 Wave73.cs · Wave73Cards.cs 의 W73* 헬퍼가 갖고, 핸들러는 그 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 이벤트

    /// <summary>41004 칼날 세례.</summary>
    [CardHandler("41004", Trigger = CardTrigger.Event)]
    public sealed class FlurryOfBladesHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W73FlurryOfBlades(); }
    }

    /// <summary>41005 정신 탐지.</summary>
    [CardHandler("41005", Trigger = CardTrigger.Event)]
    public sealed class MentalDetectionHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W73MentalDetection(); }
    }

    /// <summary>41019 집중된 힘 — 난입(공격 중 피해 +2). 직접 플레이용 해결은 안내만.</summary>
    [CardHandler("41019", Trigger = CardTrigger.Event)]
    public sealed class DirectedForceHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.Say("집중된 힘: 키워드가 있는 공격을 할 때 난입으로 사용합니다.");
        }
    }

    /// <summary>41020 · 42021 비상하는 마음.</summary>
    [CardHandler("41020", Trigger = CardTrigger.Event)]
    public sealed class SoaringHeartsHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W73SoaringHearts(); }
    }

    [CardHandler("42021", Trigger = CardTrigger.Event)]
    public sealed class SoaringHeartsAngelHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W73SoaringHearts(); }
    }

    /// <summary>41030 사이보우 공격 — 피해 4, 원거리.</summary>
    [CardHandler("41030", Trigger = CardTrigger.Event)]
    public sealed class PsiBowAttackHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.Form != Form.Hero || !g.HasTrait(g.Identity, "Psionic")) { rt.Say("사이보우 공격: 히어로가 [[사이오닉]] 특성을 가졌을 때만 플레이할 수 있습니다."); return; }
            Card target = g.PickEnemy("사이보우 공격 — 공격 대상");
            if (target == null) return;
            rt.Say("사이보우 공격: 피해 4 (원거리)");
            rt.StrikeAndRetaliateRanged(g.Identity, target, 4, "사이보우 공격", true);
        }
    }

    /// <summary>42003 적응형 깃털.</summary>
    [CardHandler("42003", Trigger = CardTrigger.Event)]
    public sealed class AdaptivePlumageHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W73AdaptivePlumage(); }
    }

    /// <summary>42005 탈바꿈.</summary>
    [CardHandler("42005", Trigger = CardTrigger.Event)]
    public sealed class MetamorphosisHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W73Metamorphosis(); }
    }

    /// <summary>42006 타고난 비행.</summary>
    [CardHandler("42006", Trigger = CardTrigger.Event)]
    public sealed class NaturalFlightHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W73NaturalFlight(); }
    }

    /// <summary>42007 칼날 급강하.</summary>
    [CardHandler("42007", Trigger = CardTrigger.Event)]
    public sealed class RazorDiveHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W73RazorDive(); }
    }

    /// <summary>42016 도발.</summary>
    [CardHandler("42016", Trigger = CardTrigger.Event)]
    public sealed class TauntHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W73Taunt(); }
    }

    /// <summary>42029 폭탄 투하.</summary>
    [CardHandler("42029", Trigger = CardTrigger.Event)]
    public sealed class BombsAwayHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W73BombsAway(); }
    }

    /// <summary>42031 비행 대형.</summary>
    [CardHandler("42031", Trigger = CardTrigger.Event)]
    public sealed class FlyingFormationHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay) { rt.Game.W73FlyingFormation(); }
    }

    /// <summary>41014 충격타(재판 05031) — 적 하나를 혼란. [physical] 로 지불했으면 피해 3.
    /// 원본 05031은 card_effects.json 정형 효과가 맡으므로 핸들러를 중복 등록하지 않는다.
    /// 정리2 묶음1 C1 — Hero Action (attack)이라 피해도 공격 피해다: 원본 정형 효과의
    /// attack op와 같은 StrikeAndRetaliate 경로(보복·공격 보정·진동 저항 등)로 통일한다.</summary>
    [CardHandler("41014", Trigger = CardTrigger.Event)]
    public sealed class UpsideTheHeadHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = g.PickEnemy("충격타 — 혼란");
            if (target == null) return;
            // 웨이브7 검수 — "using a [physical] resource"는 하나라도 쓰면 된다(전부일 필요 없음).
            bool physical = pay != null && pay.Used.Any(o => o.Type == "physical" || o.Type == "wild");
            rt.Say($"충격타: {Josa.Eul(target.Name)} 혼란 상태로 만듭니다.");
            g.AddStatus(target, Status.Confused, "혼란");
            if (physical && g.Enemies.Contains(target))
            {
                rt.Say($"충격타: [physical] 로 지불 → 피해 3");
                g.Ui.Animate(AnimKind.HeroStrike, target.Uid, "3");
                g.Ui.Pause(220);
                g.StrikeAndRetaliate(g.Identity, target, 3, "충격타", true);
            }
        }
    }

    /// <summary>42015 항상 대비(재판 17030) — 히어로 준비 + 메인 음모 위협 2.</summary>
    [CardHandler("42015", Trigger = CardTrigger.Event)]
    public sealed class EverVigilantHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.TryReady(rt.Identity, "준비");
            rt.Say("항상 대비: 히어로가 준비됩니다.");
            if (rt.Game.MainScheme != null && rt.Game.Threat > 0)
                rt.Game.RemoveThreat(rt.Game.MainScheme, 2, "항상 대비", ThreatRemovalSource.Direct);   // 코드42 검수 — 저지 능력이 아니다
        }
    }

    // ── 동료 진입

    /// <summary>41003 엔젤(사일록 전용 동료) — 손에서 플레이한 뒤 아이덴티티 준비.</summary>
    [CardHandler("41003", Trigger = CardTrigger.AllyEnter)]
    public sealed class AngelAllyEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally) { rt.Game.W73AngelAllyEnter(ally); }
    }

    // ── 발동 (업그레이드 · 서포트)

    /// <summary>41008 훈련 과정.</summary>
    [CardHandler("41008", Trigger = CardTrigger.Activate)]
    public sealed class TrainingRegimenHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W73TrainingRegimen(card); }
    }

    /// <summary>41022 IPAC.</summary>
    [CardHandler("41022", Trigger = CardTrigger.Activate)]
    public sealed class IpacHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W73Ipac(card); }
    }

    /// <summary>41023 엑스 벙커.</summary>
    [CardHandler("41023", Trigger = CardTrigger.Activate)]
    public sealed class XBunkerHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W73XBunker(card); }
    }

    /// <summary>41024 텔레파시 · 41033 염동력.</summary>
    [CardHandler("41024", Trigger = CardTrigger.Activate)]
    public sealed class TelepathyHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W73MentalUpgradeAction(card); }
    }

    [CardHandler("41033", Trigger = CardTrigger.Activate)]
    public sealed class TelekinesisHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W73MentalUpgradeAction(card); }
    }

    /// <summary>42009 워딩턴 인더스트리.</summary>
    [CardHandler("42009", Trigger = CardTrigger.Activate)]
    public sealed class WorthingtonIndustriesHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W73WorthingtonIndustries(card); }
    }

    /// <summary>42010 테크노 오가닉 날개.</summary>
    [CardHandler("42010", Trigger = CardTrigger.Activate)]
    public sealed class TechnoOrganicWingsHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W73TechnoOrganicWings(card); }
    }

    /// <summary>42018 엔젤의 보금자리.</summary>
    [CardHandler("42018", Trigger = CardTrigger.Activate)]
    public sealed class AngelsAerieHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W73AngelsAerie(card); }
    }

    // ── 하수인 · 부가 음모 · 장착 등장

    /// <summary>42025 하푼 — 공개될 때 이벤트까지 버려 간접 피해.</summary>
    [CardHandler("42025", Trigger = CardTrigger.MinionEnter)]
    public sealed class HarpoonHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;
            rt.Game.W73HarpoonReveal(minion);
        }
    }

    /// <summary>41027 차원 약탈 — 공개될 때 업그레이드 수만큼 위협.</summary>
    [CardHandler("41027", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class InterdimensionalPlunderHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;
            Game g = rt.Game;
            // 웨이브7 검수 — "업그레이드 1장마다"는 전 플레이어 + 장착된 업그레이드까지 센다.
            int n = g.AllPlay.Count(c => c.Def != null && c.Def.Kind == CardType.Upgrade)
                  + g.AllPlay.Sum(c => c.Attachments.Count(a => a.Def != null && a.Def.Kind == CardType.Upgrade))
                  + g.Enemies.Sum(c => c.Attachments.Count(a => a.Def != null && a.Def.Kind == CardType.Upgrade))
                  + g.SideSchemes.Sum(c => c.Attachments.Count(a => a.Def != null && a.Def.Kind == CardType.Upgrade))
                  + g.Players.Sum(p => p.Identity == null ? 0 : p.Identity.Attachments.Count(a => a.Def != null && a.Def.Kind == CardType.Upgrade));
            if (n <= 0) { rt.Say("차원 약탈: 플레이 영역에 업그레이드가 없습니다."); return; }
            rt.Say($"차원 약탈: 업그레이드 {n}장 → 위협 {n}");
            rt.Game.PlaceThreat(scheme, n, "차원 약탈", false);
        }
    }

    /// <summary>42027 하푼의 작살 — 하푼에게 장착(없으면 찾아 공개).</summary>
    [CardHandler("42027", Trigger = CardTrigger.Attach)]
    public sealed class HarpoonsHarpoonAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card card) { return rt.Game.W73AttachHarpoonHarpoon(card); }
    }

    /// <summary>41028 사이오닉 환영 — 아이덴티티에 장착.</summary>
    [CardHandler("41028", Trigger = CardTrigger.Attach)]
    public sealed class PsionicIllusionAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.Identity == null) return false;
            card.Zone = Zone.Play;
            card.Host = g.Identity;
            g.Identity.Attachments.Add(card);
            rt.Say("사이오닉 환영: 당신의 아이덴티티에게 장착합니다.");
            return true;
        }
    }

    // ── 배반

    /// <summary>41029 염동 용 — [mental] 아이콘 수만큼 간접 피해(0이면 쇄도).</summary>
    [CardHandler("41029", Trigger = CardTrigger.Treachery)]
    public sealed class TelekineticDragonHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c)
        {
            Game g = rt.Game;
            int x = g.W73MentalIconCount;
            if (x <= 0)
            {
                rt.Say("염동 용: 조종하는 카드에 [mental] 자원이 없어 쇄도를 얻습니다.");
                g.Surge("염동 용");   // 웨이브7 검수 — 쇄도는 즉시 공개가 아니라 뒷면 조우 카드를 받는다(RRG v1.8).
                return;
            }
            rt.Say($"염동 용: 간접 피해 {x}점");
            g.AssignDamage(x, "염동 용");
        }
    }

    /// <summary>42028 작살 사격 — 이벤트까지 버려 간접 피해(비행 이벤트면 쇄도).</summary>
    [CardHandler("42028", Trigger = CardTrigger.Treachery)]
    public sealed class SpearShotHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card c) { rt.Game.W73SpearShot(); }
    }

    // ── 부스트

    /// <summary>41029 염동 용 ★ — [mental] 소비 또는 혼란.</summary>
    [CardHandler("41029", Trigger = CardTrigger.Boost)]
    public sealed class TelekineticDragonBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            var p = new ChoicePrompt
            {
                Title = "염동 용",
                Message = "[mental] 자원 1개를 소비하거나, 당신의 아이덴티티를 혼란 상태로 만듭니다.",
                PreviewCode = "41029",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = null,
                Cancelable = false
            };
            var mental = g.BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            bool canPay = mental.Count > 0;
            if (canPay) p.Add("[mental] 자원 1개를 소비한다");
            p.Add("혼란 상태가 된다");
            int i = rt.Choose(p);
            bool pay = canPay && i == 0;
            if (pay)
            {
                var req = new PaymentRequest
                {
                    Title = "염동 용",
                    Message = "[mental] 자원 1개를 소비합니다.",
                    Card = boost.Def,
                    Cost = 1,
                    RequireMix = "m"
                };
                req.Options.AddRange(mental);
                PaymentResult pr = g.Ui.Pay(req);
                if (pr == null || pr.Cancelled)
                {
                    g.AddStatus(g.Identity, Status.Confused, "혼란");
                    rt.Say("염동 용(부스트): 혼란 상태가 됩니다.");
                    return;
                }
                g.ApplyPayment(pr, 1);
                rt.Say("염동 용(부스트): [mental] 자원 1개를 소비합니다.");
            }
            else
            {
                g.AddStatus(g.Identity, Status.Confused, "혼란");
                rt.Say("염동 용(부스트): 혼란 상태가 됩니다.");
            }
        }
    }

    /// <summary>42028 작살 사격 ★ — 간접 피해 2.</summary>
    [CardHandler("42028", Trigger = CardTrigger.Boost)]
    public sealed class SpearShotBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("작살 사격(부스트): 간접 피해 2점");
            rt.Game.AssignDamage(2, "작살 사격");
        }
    }

    // ── 플레이 제한 (팀업 · 장착 대상 없음)

    /// <summary>41020 · 42021 비상하는 마음 — 팀업: 엔젤(엔젤 형태)과 사일록이 모두 플레이에 있어야 한다.</summary>
    [CardHandler("41020", Trigger = CardTrigger.PlayBlock)]
    public sealed class SoaringHeartsBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card) { return rt.Game.W73SoaringHeartsBlock(); }
    }

    [CardHandler("42021", Trigger = CardTrigger.PlayBlock)]
    public sealed class SoaringHeartsAngelBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card) { return rt.Game.W73SoaringHeartsBlock(); }
    }

    /// <summary>41025 육체 교환 — 일상 행동으로 해제(클릭 발동).</summary>
    [CardHandler("41025", Trigger = CardTrigger.Activate)]
    public sealed class BodySwappedActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W73BodySwappedDiscard(); }
    }

    /// <summary>42024 아포칼립스의 영향 — 일상 행동으로 해제(클릭 발동).</summary>
    [CardHandler("42024", Trigger = CardTrigger.Activate)]
    public sealed class ApocalypticInfluenceActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W73ApocalypticInfluenceDiscard(); }
    }

    /// <summary>41019 집중된 힘 — 난입 전용이라 손에서 직접 플레이할 수 없다.</summary>
    [CardHandler("41019", Trigger = CardTrigger.PlayBlock)]
    public sealed class DirectedForceBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "집중된 힘: 키워드(압살·관통·원거리)가 있는 히어로 공격을 할 때 난입으로 사용합니다.";
        }
    }

    /// <summary>구간41 P1 — 42029 폭탄 투하: 소진할 조종 [[비행]] 캐릭터가 없으면 막는다.</summary>
    [CardHandler("42029", Trigger = CardTrigger.PlayBlock)]
    public sealed class BombsAwayBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.W73HasReadyControlledAerial ? null
                : "폭탄 투하: 소진할 조종 [[비행]] 캐릭터가 필요합니다.";
        }
    }

    /// <summary>42032 엑스포스 신병 — 장착할 아군 캐릭터가 없으면 막는다.</summary>
    [CardHandler("42032", Trigger = CardTrigger.PlayBlock)]
    public sealed class XForceRecruitBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (!g.HasTrait(g.Identity, "X-Force")) return "엑스포스 신병: 아이덴티티가 [[엑스포스]] 특성을 가졌을 때만 플레이할 수 있습니다.";
            // 코드42 검수 — "아군 캐릭터"라 다른 플레이어의 캐릭터도 대상이 된다.
            bool any = g.Players.Any(p => p != null && !p.Defeated &&
                ((p.Identity != null && !p.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "42032")) ||
                 p.Play.Any(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                 !c.Attachments.Any(a => a.Def != null && a.Def.Code == "42032"))));
            return any ? null : "엑스포스 신병: 장착할 아군 캐릭터가 없습니다. (캐릭터당 최대 1장)";
        }
    }
}
