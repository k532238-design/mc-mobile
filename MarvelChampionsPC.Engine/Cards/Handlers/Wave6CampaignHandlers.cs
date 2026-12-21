using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.10 — 뮤턴트 제네시스 캠페인 역할 업그레이드(32176~32195)
    //   브롤러 · 커맨더 · 디펜더 · 피스키퍼 — 각 5장. 사용하면 게임과 캠페인 풀에서 제거된다.
    //   난입형(일격 필살·위세·뻔뻔한 방어·단호한 방어)은 PlayerActions/VillainPhase 의 훅이 제안한다.
    // ══════════════════════════════════════════════════════════════════════

    internal static class RoleUpgrade
    {
        /// <summary>이 카드를 게임과 캠페인 풀에서 제거한다.</summary>
        public static void RemoveFromGame(CardRuntime rt, Card card, string reason)
        {
            rt.Say($"{reason}: '{card.Name}'을(를) 게임과 캠페인 풀에서 제거합니다.");
            rt.Play.Remove(card);
            if (card.Host != null) { card.Host.Attachments.Remove(card); card.Host = null; }
            // 웨이브6 검수 D — '게임에서 제거'는 승리 영역이 아니다(승리 값으로 세면 안 된다).
            card.Zone = Zone.Removed;
        }

        /// <summary>
        /// 웨이브6 검수 D — "remove N threat from among schemes in play"(32187·32188·32191·32194):
        /// 음모마다 제거량을 나눠 고른다(04038 눈에 띄지 않기과 같은 방식). 전에는 한 음모에서만
        /// 전부 제거해 분배가 불가능했다.
        /// </summary>
        public static void RemoveThreatAmong(CardRuntime rt, int total, string source, string code)
        {
            int left = total;
            int guard = 0;
            while (left > 0 && guard++ < 8 && !rt.GameEnded)
            {
                Card sch = rt.PickSchemeForThreatRemoval(left, $"남은 제거량 {left}/{total}", left < total);
                if (sch == null) break;
                int before = sch == rt.MainScheme ? rt.Threat : sch.Threat;
                int max = Math.Min(left, before);
                if (max <= 0) break;
                int amount = max;
                if (max > 1)
                {
                    var p = new ChoicePrompt
                    {
                        Title = source,
                        Message = $"'{(sch == rt.MainScheme ? "메인 음모" : sch.Name)}'에서 위협을 몇 개 제거할까요? (남은 제거량 {left})",
                        PreviewCode = code,
                        Cancelable = false
                    };
                    for (int n = max; n >= 1; n--) p.Add($"위협 {n} 제거", n);
                    int i = rt.Choose(p);
                    if (i >= 0 && i < p.Options.Count) amount = (int)p.Options[i].Tag;
                }
                rt.RemoveThreat(sch, amount, source, ThreatRemovalSource.Direct);
                int after = sch == rt.MainScheme ? rt.Threat : Math.Max(0, sch.Threat);
                int removed = Math.Min(amount, Math.Max(0, before - after));
                left -= removed > 0 ? removed : amount;
            }
        }

        public static List<Card> InPlay(CardRuntime rt, params string[] codes)
        {
            return rt.Play.Where(c => c.Def != null && codes.Contains(c.Def.Code)).ToList();
        }
    }

    // ─────────────────────────────────────────────── 행동형

    [CardHandler("32179", Trigger = CardTrigger.Activate)]
    public sealed class FerociousAttackHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.Hero) { rt.Say("맹렬한 공격은 히어로 행동입니다."); return; }
            Card target = rt.PickEnemy(card.Name, true, true, false);
            if (target == null) return;
            if (!g.W6PayAny(3, card.Name)) return;
            // 웨이브6 검수 D — (공격) 행동이라 기절 상태면 비용만 내고 기절만 제거한다.
            if (rt.Identity != null && rt.Identity.Stunned)
            {
                rt.Identity.Status &= ~Status.Stunned;
                rt.Say("맹렬한 공격: 기절 상태라 피해를 주지 못하고 기절만 제거합니다.");
                RoleUpgrade.RemoveFromGame(rt, card, card.Name);
                return;
            }
            rt.Say($"맹렬한 공격: {target.Name}에게 피해 6점, 히어로 준비.");
            g.DealDamage(target, 6, false, card.Name, true);
            if (!g.GameEnded) rt.TryReady(rt.Identity, card.Name);
            RoleUpgrade.RemoveFromGame(rt, card, card.Name);
        }
    }

    [CardHandler("32183", Trigger = CardTrigger.Activate)]
    public sealed class GroupAssaultHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.Hero) { rt.Say("집단 돌격은 히어로 행동입니다."); return; }
            rt.Game.W6PreventAllyConsequential = true;
            rt.Say("집단 돌격: 이번 페이즈가 끝날 때까지 공격하는 동료의 결과 피해를 모두 막습니다.");
            RoleUpgrade.RemoveFromGame(rt, card, card.Name);
        }
    }

    [CardHandler("32184", Trigger = CardTrigger.Activate)]
    public sealed class ShockAndAweHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.Hero) { rt.Say("충격과 경악은 히어로 행동입니다."); return; }
            Card target = rt.PickEnemy(card.Name, true, true, false);
            if (target == null) return;
            if (!g.W6PayAny(3, card.Name)) return;
            // 웨이브6 검수 D — (공격) 행동이라 기절 상태면 비용만 내고 기절만 제거한다.
            if (rt.Identity != null && rt.Identity.Stunned)
            {
                rt.Identity.Status &= ~Status.Stunned;
                rt.Say("충격과 경악: 기절 상태라 효과를 해결하지 못하고 기절만 제거합니다.");
                RoleUpgrade.RemoveFromGame(rt, card, card.Name);
                return;
            }
            rt.Say($"충격과 경악: {target.Name}에게 피해 6점, 동료 모두 준비.");
            g.DealDamage(target, 6, false, card.Name, true);
            // 웨이브6 검수 D — 준비 금지·추가 비용을 거치는 공용 준비 경로를 쓴다.
            foreach (Card a in rt.Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
                if (!g.GameEnded) rt.TryReady(a, card.Name, rt.Active);
            RoleUpgrade.RemoveFromGame(rt, card, card.Name);
        }
    }

    [CardHandler("32187", Trigger = CardTrigger.Activate)]
    [CardHandler("32191", Trigger = CardTrigger.Activate)]
    public sealed class SurpriseRoleHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            // 웨이브6 검수 D — "After you thwart" 반응이라 클릭 발동은 막는다.
            // 실제 제안은 기본 저지 뒤 W6OfferSurpriseAfterThwart가 맡는다.
            rt.Say("기습!: 히어로가 저지한 뒤에만 사용할 수 있습니다.");
        }
    }

    [CardHandler("32188", Trigger = CardTrigger.Activate)]
    public sealed class HeroicInterventionHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.Hero) { rt.Say("영웅적 개입은 히어로 행동입니다."); return; }
            if (!g.W6PayAny(3, card.Name)) return;
            // 웨이브6 검수 D — (저지) 행동이라 혼란 상태면 비용만 내고 혼란만 제거한다.
            if (rt.Identity != null && rt.Identity.Confused)
            {
                rt.Identity.Status &= ~Status.Confused;
                rt.Say("영웅적 개입: 혼란 상태라 효과를 해결하지 못하고 혼란만 제거합니다.");
                RoleUpgrade.RemoveFromGame(rt, card, card.Name);
                return;
            }
            RoleUpgrade.RemoveThreatAmong(rt, 5, card.Name, card.Def.Code);
            if (rt.Identity != null) g.AddStatus(rt.Identity, Status.Tough, "강인함");
            RoleUpgrade.RemoveFromGame(rt, card, card.Name);
        }
    }

    [CardHandler("32193", Trigger = CardTrigger.Activate)]
    public sealed class RescueOperationHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.Hero) { rt.Say("구조 작전은 히어로 행동입니다."); return; }
            rt.Game.W6PreventAllyThwartConsequential = true;
            rt.Say("구조 작전: 이번 페이즈가 끝날 때까지 저지하는 동료의 결과 피해를 모두 막습니다.");
            RoleUpgrade.RemoveFromGame(rt, card, card.Name);
        }
    }

    [CardHandler("32194", Trigger = CardTrigger.Activate)]
    public sealed class MentorshipHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (rt.Form != Form.Hero) { rt.Say("지도는 히어로 행동입니다."); return; }
            if (!g.W6PayAny(3, card.Name)) return;
            // 웨이브6 검수 D — (저지) 행동이라 혼란 상태면 비용만 내고 혼란만 제거한다.
            if (rt.Identity != null && rt.Identity.Confused)
            {
                rt.Identity.Status &= ~Status.Confused;
                rt.Say("지도: 혼란 상태라 효과를 해결하지 못하고 혼란만 제거합니다.");
                RoleUpgrade.RemoveFromGame(rt, card, card.Name);
                return;
            }
            RoleUpgrade.RemoveThreatAmong(rt, 5, card.Name, card.Def.Code);
            // 웨이브6 검수 D — 준비 금지·추가 비용을 거치는 공용 준비 경로를 쓴다.
            foreach (Card a in rt.Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
                if (!g.GameEnded) rt.TryReady(a, card.Name, rt.Active);
            RoleUpgrade.RemoveFromGame(rt, card, card.Name);
        }
    }

    // ─────────────────────────────────────────────── 자원형

    [CardHandler("32180", Trigger = CardTrigger.Resource)]
    public sealed class WarCryResourceHandler : WildRoleResource
    {
        public WarCryResourceHandler() : base("32180", new[] { "Attack", "Defense" }, "전투 함성") { }
    }

    [CardHandler("32185", Trigger = CardTrigger.Resource)]
    public sealed class ImprovisationResourceHandler : WildRoleResource
    {
        public ImprovisationResourceHandler() : base("32185", new[] { "Attack", "Tactic" }, "즉흥") { }
    }

    [CardHandler("32190", Trigger = CardTrigger.Resource)]
    public sealed class BodyguardResourceHandler : WildRoleResource
    {
        public BodyguardResourceHandler() : base("32190", new[] { "Defense", "Thwart" }, "경호원") { }
    }

    [CardHandler("32195", Trigger = CardTrigger.Resource)]
    public sealed class FortitudeResourceHandler : WildRoleResource
    {
        public FortitudeResourceHandler() : base("32195", new[] { "Tactic", "Thwart" }, "불굴") { }
    }

    /// <summary>역할 업그레이드의 [wild][wild] 자원 — 정해진 특성의 이벤트에만 쓸 수 있다.</summary>
    public abstract class WildRoleResource : IResourceHandler
    {
        private readonly string _code;
        private readonly string[] _traits;
        private readonly string _label;

        protected WildRoleResource(string code, string[] traits, string label)
        {
            _code = code; _traits = traits; _label = label;
        }

        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (card.Def == null || card.Def.Code != _code) return false;
            // 웨이브6 검수 D — 히어로 자원이므로 히어로 형태에서, 해당 특성의 '이벤트'에만 쓸 수 있다.
            if (rt.Form != Form.Hero) return false;
            if (playing == null || playing.Def == null || playing.Def.Kind != CardType.Event) return false;
            bool match = _traits.Any(t => rt.HasTrait(playing, t));
            if (!match) return false;
            opts.Add(new ResourceOption
            {
                Id = "w6role" + _code,
                Label = _label + " — [wild][wild]",
                Card = card,
                Type = "wild",
                Value = 2,
                Source = "role"
            });
            rt.Say($"{_label}: '{playing.Name}'을(를) 위해 [wild][wild] 자원을 생성합니다.");
            return true;
        }
    }

    // ─────────────────────────────────────────────── 반응형(연민)

    [CardHandler("32182", Trigger = CardTrigger.Activate)]
    [CardHandler("32192", Trigger = CardTrigger.Activate)]
    public sealed class CompassionHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            // 웨이브6 검수 D — "After you recover" 반응이라 클릭 발동은 막는다.
            // 실제 제안은 회복 뒤 W6OfferCompassionAfterRecover가 맡는다.
            rt.Say("연민: 일상 형태에서 회복한 뒤에만 사용할 수 있습니다.");
        }
    }
}
