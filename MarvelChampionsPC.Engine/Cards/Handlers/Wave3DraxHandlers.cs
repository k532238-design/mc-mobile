using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>v2.8 (Wave 3 3/3) — 드랙스 영웅 팩(19001~19033) 카드 효과.</summary>
    // ══════════════════════════════════════════════════════════════ 이벤트

    /// <summary>19003 — "덤벼, 겁쟁이!": 히어로 준비 + 카드 1장, 빌런이 공격.</summary>
    [CardHandler("19003", Trigger = CardTrigger.Event)]
    public sealed class DraxEvent_19003 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("\\\"덤벼, 겁쟁이!\\\"는 히어로 형태에서만 사용할 수 있습니다."); return; }
            rt.TryReady(rt.Identity, "준비");
            rt.Say("\\\"덤벼, 겁쟁이!\\\": 히어로가 준비됩니다.");
            rt.Draw(1);
            if (rt.Villain == null) return;
            rt.Say($"\\\"덤벼, 겁쟁이!\\\": 빌런 {rt.Villain.Name}이(가) 공격합니다.");
            rt.Game.AttackPlayer(Math.Max(0, rt.Game.VillainAtk), false, false, "\\\"덤벼, 겁쟁이!\\\"", true, rt.Villain);
        }
    }

    /// <summary>19004 — 협박: 위협 X (X = 공격 값).</summary>
    [CardHandler("19004", Trigger = CardTrigger.Event)]
    public sealed class DraxEvent_19004 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            int x = rt.HeroAtk;
            if (x <= 0) { rt.Say("협박: 공격 값이 0입니다."); return; }
            Card sch = rt.PickSchemeForThreatRemoval(x, true);   // 구간18 E7 — (thwart) 순찰 필터
            if (sch == null) return;
            rt.Say($"협박: 공격 값 {x}만큼 위협 제거");
            rt.RemoveThreat(sch, x, "협박", true);
        }
    }

    /// <summary>19016 — 거친 타격: 피해 4, 격파하면 강인함.</summary>
    [CardHandler("19016", Trigger = CardTrigger.Event)]
    public sealed class DraxEvent_19016 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy("거친 타격");
            if (t == null) return;
            rt.Animate(AnimKind.HeroStrike, t.Uid, "4");
            rt.Pause(220);
            int stageBefore = rt.Game.VillainStage;
            rt.StrikeAndRetaliate(rt.Identity, t, 4, "거친 타격", true);
            bool defeated = !rt.EnemiesContain(t) || rt.Game.VillainStage != stageBefore;
            if (defeated && !rt.GameEnded)
            {
                rt.AddStatus(rt.Identity, Status.Tough, "강인함");
                rt.Say("거친 타격: 적을 격파해 강인함을 얻습니다.");
            }
        }
    }

    /// <summary>19021 — 체력 단련: 히어로에서 기절 또는 혼란 1장을 버린다.</summary>
    [CardHandler("19021", Trigger = CardTrigger.Event)]
    public sealed class DraxEvent_19021 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("체력 단련은 히어로 형태에서만 사용할 수 있습니다."); return; }
            if (rt.Identity == null) return;
            if (!rt.Identity.Stunned && !rt.Identity.Confused) { rt.Say("체력 단련: 제거할 상태이상이 없습니다."); return; }
            // v3.15.11 — 둘 다 있으면 어느 상태를 지울지 플레이어가 고른다.
            if (rt.Identity.Stunned && rt.Identity.Confused)
            {
                var p = new ChoicePrompt { Title = "체력 단련", Message = "기절과 혼란 중 하나를 고릅니다.", PreviewCode = "19021", Cancelable = false };
                p.Add("기절을 제거합니다");
                p.Add("혼란을 제거합니다");
                if (rt.Choose(p) == 1) { rt.Identity.Status &= ~Status.Confused; rt.Say("체력 단련: 혼란을 제거합니다."); }
                else { rt.Identity.Status &= ~Status.Stunned; rt.Say("체력 단련: 기절을 제거합니다."); }
                return;
            }
            if (rt.Identity.Stunned) { rt.Identity.Status &= ~Status.Stunned; rt.Say("체력 단련: 기절을 제거합니다."); }
            else { rt.Identity.Status &= ~Status.Confused; rt.Say("체력 단련: 혼란을 제거합니다."); }
        }
    }

    /// <summary>19030 — "덤벼!": 교전 중인 하수인 1명당 카드 1장.</summary>
    [CardHandler("19030", Trigger = CardTrigger.Event)]
    public sealed class DraxEvent_19030 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            int n = rt.Minions.Count(m => m.EngagedWith == rt.Active);
            if (n <= 0) { rt.Say("\\\"덤벼!\\\": 교전 중인 하수인이 없습니다."); return; }
            // v3.15.16 — 단계 1장 한도는 공용 게이트(CardSystem.DispatchCore)가 개시 시점에 차감한다.
            //   (전에는 하수인이 없을 때 소진되지 않았으나, RRG p.26-27 Limit: 카드를 플레이한 것만으로 한도에 counts 된다.)
            rt.Say($"\\\"덤벼!\\\": 교전 중인 하수인 {n}명 → 카드 {n}장");
            rt.Draw(n);
        }
    }

    /// <summary>19031 — "얼른 생각해!": 피해 1을 받고 빌런을 혼란.</summary>
    [CardHandler("19031", Trigger = CardTrigger.Event)]
    public sealed class DraxEvent_19031 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (rt.Villain == null) return;
            rt.DealDamage(rt.Identity, 1, "\\\"얼른 생각해!\\\"");
            rt.AddStatus(rt.Villain, Status.Confused, "혼란");
            rt.Say("\\\"얼른 생각해!\\\": 빌런이 혼란 상태가 됩니다.");
        }
    }

    // ══════════════════════════════════════════════════════════════ 발동 · 자원

    /// <summary>19002 — 맨티스: 소진 + 피해 1 → 아이덴티티 피해 3 치료.</summary>
    [CardHandler("19002", Trigger = CardTrigger.Activate)]
    public sealed class DraxActivate_19002 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("맨티스는 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            // 대상은 개시 시점에 고른다(비용 지불 전).
            var target = rt.Identity;
            if (rt.PlayerCount > 1)
            {
                var chars = rt.Game.Players.Where(p => !p.Defeated && p.Identity != null).Select(p => p.Identity).ToList();
                Card pick = Wave3HeroUtil.ChooseFrom(rt, "맨티스 — 치료할 아이덴티티", chars);
                if (pick == null) return;   // 구간18 P3 — 취소하면 비용(소진·피해) 없이 중단
                target = pick;
            }
            card.Exhausted = true;
            rt.DealDamage(card, 1, "맨티스", true);
            rt.Say("맨티스: 피해 1을 받고 아이덴티티 피해 3을 치료합니다.");
            if (target != null) rt.Heal(target, 3);
        }
    }

    /// <summary>19013 — 문드래곤: 소진 후 버리고, 하수인 하나가 다른 적 하나를 공격.</summary>
    [CardHandler("19013", Trigger = CardTrigger.Activate)]
    public sealed class DraxActivate_19013 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("문드래곤은 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            var minions = rt.Minions.ToList();
            if (minions.Count == 0) { rt.Say("문드래곤: 공격시킬 하수인이 없습니다."); rt.Sound(SoundKind.Deny); return; }
            Card minion = Wave3HeroUtil.ChooseFrom(rt, "문드래곤 — 공격할 하수인", minions);
            if (minion == null) return;
            var targets = rt.Enemies.Where(e => e != minion).ToList();
            if (targets.Count == 0) { rt.Say("문드래곤: 공격 대상이 될 다른 적이 없습니다."); return; }
            Card target = Wave3HeroUtil.ChooseFrom(rt, "문드래곤 — 공격 대상", targets);
            if (target == null) return;
            card.Exhausted = true;
            rt.DiscardFromPlay(card, "문드래곤");
            if (minion.Stunned)
            {
                // 기절한 적은 공격 대신 기절 상태 카드만 제거한다.
                minion.Status &= ~Status.Stunned;
                rt.Say($"문드래곤: {minion.Name}은(는) 기절 상태라 공격하지 못하고 기절만 제거됩니다.");
                return;
            }
            rt.Say($"문드래곤: {minion.Name}이(가) {target.Name}을(를) 공격합니다.");
            rt.Game.StrikeAndRetaliate(minion, target, rt.Game.MinionAtk(minion), "문드래곤", false);
        }
    }

    /// <summary>19033 — 향상된 체격: 소진 + 육체 카운터 → 육체 자원.</summary>
    [CardHandler("19033", Trigger = CardTrigger.Resource)]
    public sealed class DraxResource_19033 : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (card.Exhausted || card.Counters <= 0 || rt.Game.IsTextBlanked(card)) return false; // 구간18 A6
            if (rt.Form != Form.Hero) return false;   // Hero Resource — 히어로 형태에서만
            opts.Add(new ResourceOption
            {
                Id = "upg:" + card.Uid,
                Label = card.Name + $" (육체 1, 카운터 {card.Counters})",
                Type = "physical",
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
            return true;
        }
    }

    // ══════════════════════════════════════════════════════════════ 장착 · 조우

    /// <summary>19028 — 도전 수락: 공격 값이 가장 높은 적에게 장착.</summary>
    [CardHandler("19028", Trigger = CardTrigger.Attach)]
    public sealed class DraxAttach_19028 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            var enemies = rt.Enemies.ToList();
            if (enemies.Count == 0) return false;
            int AtkOf(Card e) => e == rt.Villain ? rt.Game.VillainAtk : rt.Game.MinionAtk(e);
            int best = enemies.Max(AtkOf);
            var tied = enemies.Where(e => AtkOf(e) == best).ToList();
            Card host = tied.Count == 1 ? tied[0]
                : Wave3HeroUtil.ChooseFrom(rt, "도전 수락 — 공격 값이 가장 높은 적 (동률)", tied, null, true) ?? tied[0];
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Say($"도전 수락: 공격 값이 가장 높은 {host.Name}에게 장착합니다.");
            return true;
        }
    }

    /// <summary>19029 — "내가 널 파괴하겠다!": 일상이면 쇄도, 히어로면 요타트(또는 빌런)가 공격.</summary>
    [CardHandler("19029", Trigger = CardTrigger.Treachery)]
    public sealed class DraxTreachery_19029 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            if (rt.Form == Form.AlterEgo)
            {
                rt.Say("\\\"내가 널 파괴하겠다!\\\": 일상 형태 → 쇄도");
                rt.Game.Surge("\\\"내가 널 파괴하겠다!\\\"");
                return;
            }
            Card yotath = rt.Minions.FirstOrDefault(m => m.Def.Code == "19027");
            if (yotath != null && yotath.Exhausted && !yotath.Stunned)
            {
                // 구간18 P2 — 소진 상태라 공격이 이루어지지 않으므로 빌런이 공격한다.
                rt.Say("\"내가 널 파괴하겠다!\": 요타트가 소진 상태라 공격이 없어 빌런이 공격합니다.");
                if (rt.Villain != null)
                    rt.Game.AttackPlayer(Math.Max(0, rt.Game.VillainAtk), false, false, "\"내가 널 파괴하겠다!\"", true, rt.Villain);
                return;
            }
            if (yotath != null && yotath.Stunned)
            {
                // 기절이면 공격이 이루어지지 않으므로 원문대로 빌런이 공격한다.
                yotath.Status &= ~Status.Stunned;
                rt.Say("\"내가 널 파괴하겠다!\": 요타트가 기절 상태라 공격이 없어 빌런이 공격합니다.");
                if (rt.Villain != null)
                    rt.Game.AttackPlayer(Math.Max(0, rt.Game.VillainAtk), false, false, "\"내가 널 파괴하겠다!\"", true, rt.Villain);
                return;
            }
            if (yotath != null)
            {
                rt.Say("\\\"내가 널 파괴하겠다!\\\": 파괴자 요타트가 공격 +1로 공격합니다.");
                // v3.15.11 — 인쇄대로 방어할 수 있는 정식 공격으로 처리하고, 격파 뒤의 잉여 재공격 줄을 지운다.
                rt.Game.AttackPlayer(Math.Max(0, rt.Game.MinionAtk(yotath) + 1), false, false, "\\\"내가 널 파괴하겠다!\\\"", true, yotath);
                return;
            }
            if (rt.Villain != null)
            {
                rt.Say("\\\"내가 널 파괴하겠다!\\\": 요타트가 없어 빌런이 공격합니다.");
                rt.Game.AttackPlayer(Math.Max(0, rt.Game.VillainAtk), false, false, "\\\"내가 널 파괴하겠다!\\\"", true, rt.Villain);
            }
        }
    }

    /// <summary>19025 — 다른 삶의 기억(의무) 두 번째 선택지: 기절, 이미 기절이면 쇄도.</summary>
    [CardHandler("19025", Trigger = CardTrigger.Obligation)]
    public sealed class DraxObligation_19025 : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card card)
        {
            bool already = rt.Identity != null && rt.Identity.Stunned;
            if (rt.Identity != null) rt.AddStatus(rt.Identity, Status.Stunned, "기절");
            rt.Say("다른 삶의 기억: 드랙스가 기절합니다.");
            card.Zone = Zone.EncounterDiscard;
            rt.Game.EncounterDiscard.Add(card);
            if (already) rt.Game.Surge("다른 삶의 기억");
        }
    }
}
