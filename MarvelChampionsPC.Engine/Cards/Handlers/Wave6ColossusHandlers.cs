using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// v3.9 — 콜로서스 영웅 팩 카드 효과.
    ///  32003 피오트르의 작업실 · 32005 티타늄 근육 · 32008 강철 주먹 · 32009 방탄 수호자
    ///  32026 저거너트(★부스트) · 32027 날뛰는 저거너트 · 32028 멈출 수 없는 힘 · 32029 강타
    /// </summary>
    public static class Wave6Colossus
    {
    }

    /// <summary>32003 피오트르의 작업실 — 일상 행동: 소진 → 콜로서스 카드가 나올 때까지 덱을 버리고 그 카드를 손에.</summary>
    [CardHandler("32003", Trigger = CardTrigger.Activate)]
    public sealed class PiotrStudioHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(card)) { rt.Say($"{card.Name}: 본문이 무효입니다."); return; }
            if (g.Form != Form.AlterEgo)
            {
                rt.Say($"{Josa.Eun(card.Name)} 일상 형태에서만 발동할 수 있습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            if (card.Exhausted)
            {
                rt.Say($"{Josa.Iga(card.Name)} 이미 소진되었습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            card.Exhausted = true;
            g.W6DiscardUntilToHand(c => c.Def != null && c.Def.Set == "colossus" && c.Def.Faction == Faction.Hero, card.Name);
        }
    }

    /// <summary>32005 티타늄 근육 — 히어로 자원: 소진 → 콜로서스의 강인함 1장마다 [physical] 1.</summary>
    [CardHandler("32005", Trigger = CardTrigger.Resource)]
    public sealed class TitaniumMusclesHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(card) || card.Exhausted) return false;
            if (g.Form != Form.Hero || g.Identity == null) return false;
            int n = g.Identity.Tough ? Math.Max(1, g.Identity.ToughCards) : 0;
            if (n <= 0) return false;
            opts.Add(new ResourceOption
            {
                Id = "w6titanium:" + card.Uid,
                Label = card.Name + $" ({CardText.IconsKo("physical", n)})",
                Type = "physical",
                Value = n,
                Card = card,
                Source = "w6titanium"
            });
            return true;
        }
    }

    /// <summary>32008 강철 주먹 — 히어로 행동: 적 하나에게 피해 5. 강인함을 버리면 기절·혼란.</summary>
    [CardHandler("32008", Trigger = CardTrigger.Event)]
    public sealed class SteelFistHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card target = rt.PickEnemy(card.Name + " — 대상", true, true, false);
            if (target == null) return;
            rt.Say($"{card.Name}: {target.Name}에게 피해 5점");
            rt.Animate(AnimKind.HeroStrike, target.Uid, "5");
            rt.StrikeAndRetaliate(rt.Identity, target, 5, card.Name, true);
            if (g.GameEnded) return;
            if (target != null && rt.EnemyAsSameCharacter(target) != null && rt.Identity.Tough)
            {
                var p = new ChoicePrompt
                {
                    Title = card.Name,
                    Message = "강인함 상태 카드를 1장 버려 그 적을 기절시키고 혼란시킬까요?",
                    PreviewCode = "32008",
                    CancelLabel = "넘어간다"
                };
                p.Add("버린다 — 기절·혼란");
                if (rt.Choose(p) == 0 && g.W6DiscardToughFromHero(card.Name))
                {
                    g.AddStatus(target, Status.Stunned, "기절");
                    g.AddStatus(target, Status.Confused, "혼란");
                }
            }
            rt.Refresh();
        }
    }

    /// <summary>32009 방탄 수호자 — 비용인 강인함 상태 카드가 없으면 낼 수 없다(구간30 E5).</summary>
    [CardHandler("32009", Trigger = CardTrigger.PlayBlock)]
    public sealed class BulletproofProtectorBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.Identity == null || !g.Identity.Tough)
                return "방탄 수호자: 버릴 강인함 상태 카드가 있어야 합니다.";
            return null;
        }
    }

    /// <summary>32009 방탄 수호자 — 히어로 행동: 강인함 1장을 버려 강인함 2장 또는 준비.</summary>
    [CardHandler("32009", Trigger = CardTrigger.Event)]
    public sealed class BulletproofProtectorHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.Identity == null || !g.Identity.Tough)
            {
                rt.Say($"{card.Name}: 버릴 강인함 상태 카드가 없습니다.");
                return;
            }
            // 웨이브6 검수 A — 원문 순서: 강인함을 버린 뒤(버림 반응 포함) 하나를 고른다.
            if (!g.W6DiscardToughFromHero(card.Name)) return;
            if (g.GameEnded) return;
            var p = new ChoicePrompt
            {
                Title = card.Name,
                Message = "하나를 고르세요.",
                PreviewCode = "32009",
                Cancelable = false
            };
            p.Add("강인함 상태 카드 2장을 받는다");
            p.Add("히어로를 준비시킨다");
            int pick = rt.Choose(p);
            if (pick == 0)
            {
                g.AddStatus(g.Identity, Status.Tough, "강인함");
                g.AddStatus(g.Identity, Status.Tough, "강인함");
            }
            else
            {
                rt.TryReady(g.Identity, card.Name);
            }
            rt.Refresh();
        }
    }

    /// <summary>32026 저거너트 — ★ 부스트: 공격이라면 압살·관통(공격 전에 적용되도록 여기서는 안내만).</summary>
    [CardHandler("32026", Trigger = CardTrigger.Boost)]
    public sealed class JuggernautBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("저거너트 (부스트): 이번 활성화가 공격이라면 압살과 관통을 얻습니다.");
        }
    }

    /// <summary>32027 날뛰는 저거너트 — 공개될 때: 아군의 강인함을 모두 버리고 그 수만큼 위협 2.</summary>
    [CardHandler("32027", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class RampagingJuggernautHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            Game g = rt.Game;
            int n = g.W6StripAllFriendlyTough();
            int threat = n * 2;
            if (threat > 0)
            {
                rt.Say($"날뛰는 저거너트: 버린 강인함 {n}장 → 이곳에 위협 {threat}");
                g.PlaceThreat(scheme, threat, "날뛰는 저거너트");
            }
            else rt.Say("날뛰는 저거너트: 버린 강인함 상태 카드가 없습니다.");
            rt.Refresh();
        }
    }

    /// <summary>32028 멈출 수 없는 힘 — 공격력이 가장 높은(이미 붙지 않은) 적에게 장착.</summary>
    [CardHandler("32028", Trigger = CardTrigger.Attach)]
    public sealed class UnstoppableAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            var candidates = g.Enemies.Where(c => c != null).ToList();
            candidates = candidates.Where(c => c.Def != null &&
                !c.Attachments.Any(a => a.Def != null && a.Def.Code == "32028")).ToList();
            if (candidates.Count == 0)
            {
                rt.Say("멈출 수 없는 힘: 붙일 수 있는 적이 없어 쇄도를 얻습니다.");
                attachment.Zone = Zone.EncounterDiscard;
                g.Surge("멈출 수 없는 힘");
                return true;
            }
            candidates.Sort((a, b) =>
            {
                int ca = Math.Max(0, a.Def.Atk);
                int cb = Math.Max(0, b.Def.Atk);
                return cb.CompareTo(ca);
            });
            int top = Math.Max(0, candidates[0].Def.Atk);
            var best = candidates.Where(c => Math.Max(0, c.Def.Atk) == top).ToList();
            Card host = best.Count == 1 ? best[0] : (rt.PickCharacter("멈출 수 없는 힘 — 장착 대상", best, true) ?? best[0]);
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Say($"멈출 수 없는 힘이 {host.Name}에게 장착됩니다.");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>32029 강타 — 공개될 때: 기절. 이미 기절이면 피해 2. ★부스트: 이 카드를 공개.</summary>
    [CardHandler("32029", Trigger = CardTrigger.Treachery)]
    public sealed class SlammedHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Game g = rt.Game;
            if (g.Identity == null) return;
            if (g.Identity.Stunned)
            {
                rt.Say("강타: 이미 기절 상태라 피해 2점을 받습니다.");
                rt.DealDamage(g.Identity, 2, "강타", true);
            }
            else rt.AddStatus(g.Identity, Status.Stunned, "기절");
            rt.Refresh();
        }
    }

    /// <summary>32029 강타 — ★ 부스트: 이 카드를 공개한다.</summary>
    [CardHandler("32029", Trigger = CardTrigger.Boost)]
    public sealed class SlammedBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("강타 (부스트): 이 카드를 공개합니다.");
            new SlammedHandler().ResolveWhenRevealed(rt, boost);
        }
    }
}
