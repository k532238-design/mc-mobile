using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ══════════════════════════════════════════════════════════════════════
    // v3.3 (Wave 5 2/3) — 사악한 동기 플레이어 카드
    //   고스트 스파이더 · 스파이더맨(마일즈) · 박스 성향/공용 카드
    //   카드 밖 규칙(어지러운 반사신경·조지 스테이시·웹 워리어 반응)은 Wave5Heroes.cs
    // ══════════════════════════════════════════════════════════════════════

    // ─────────────────────────────────────────────── 고스트 스파이더

    /// <summary>고스트 킥(27002) — 히어로 반응 (공격): 적 하나에게 피해 6.</summary>
    [CardHandler("27002", Trigger = CardTrigger.Event)]
    public sealed class GhostKickHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card target = rt.PickEnemy("고스트 킥 — 피해 6", true, true, false);
            if (target == null) { rt.Say("고스트 킥: 대상이 없습니다."); return; }
            rt.Say($"고스트 킥: {target.Name}에게 피해 6점");
            rt.Animate(AnimKind.HeroStrike, target.Uid, "6");
            rt.Pause(220);
            rt.StrikeAndRetaliate(rt.Identity, target, 6, "고스트 킥", true);
        }
    }

    /// <summary>부모의 조언(27003) — 일상 행동: 조지에게 이벤트 장착 / 그를 찾아 손에.</summary>
    [CardHandler("27003", Trigger = CardTrigger.Event)]
    public sealed class ParentalGuidanceHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card george = g.GeorgeStacy;
            if (george != null)
            {
                // 웨이브5 검수 A — 조지 소진 여부와 무관하고, 손뿐 아니라 버린 더미 이벤트도
                //   후보이며, 있으면 의무적으로 1장을 골라 장착한다.
                var events = rt.Hand.Where(c => c.Def.Kind == CardType.Event && c != card)
                    .Concat(rt.Discard.Where(c => c.Def.Kind == CardType.Event && c != card)).ToList();
                if (events.Count == 0) { rt.Say("부모의 조언: 장착할 이벤트가 없습니다."); return; }
                if (george.Attachments.Count >= 3) { rt.Say("부모의 조언: 조지 스테이시에게 이미 이벤트 3장이 장착되어 있습니다."); return; }
                var p = new ChoicePrompt { Title = card.Name, PreviewCode = "27003", Cancelable = false };
                foreach (Card ev in events) p.Add(ev.Name + (rt.Discard.Contains(ev) ? " (버린 더미)" : " (손패)"), ev);
                int pick = rt.Choose(p);
                Card chosen = pick >= 0 && pick < p.Options.Count ? (Card)p.Options[pick].Tag : events[0];
                g.SmAttachEventToGeorgeStacy(chosen, "부모의 조언");
                return;
            }
            Card found = rt.Deck.FirstOrDefault(c => c.Def.Code == "27007")
                         ?? rt.Discard.FirstOrDefault(c => c.Def.Code == "27007");
            if (found != null)
            {
                rt.Deck.Remove(found);
                rt.Discard.Remove(found);
                g.ResetCard(found);
                found.Zone = Zone.Hand;
                rt.EnterHand(found);
                rt.Say("부모의 조언: 조지 스테이시를 찾아 손에 넣습니다.");
            }
            else rt.Say("부모의 조언: 덱과 버린 카드 더미에 조지 스테이시가 없습니다.");
            g.Shuffle(rt.Deck);
        }
    }

    /// <summary>환상적인 공중제비(27004) — 히어로 반응 (저지): 음모 하나에서 위협 5 제거.</summary>
    [CardHandler("27004", Trigger = CardTrigger.Event)]
    public sealed class PhantomFlipHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card scheme = rt.PickSchemeForThreatRemoval(5, true); // 구간25 E1 — (thwart) 순찰 필터
            if (scheme == null) return;
            rt.Say($"환상적인 공중제비: {scheme.Name}에서 위협 5 제거");
            rt.RemoveThreat(scheme, 5, "환상적인 공중제비", true);
        }
    }

    /// <summary>
    /// 피루엣 앤 펀치(27005) — 실제 제안은 Wave5Heroes.SmOfferPirouette가 맡는다
    /// (모든 조우 카드·전 플레이어·조지 장착본, When Revealed만 취소).
    /// 이 핸들러는 등록 검증용으로만 남긴다.
    /// </summary>
    [CardHandler("27005", Trigger = CardTrigger.Interrupt)]
    public sealed class PirouetteAndPunchHandler : IInterruptHandler
    {
        public bool TryCancel(CardRuntime rt, Card handCard, Card treachery)
        {
            return false;
        }
    }

    /// <summary>조지 스테이시(27007) — 발동: 소진하고 손의 이벤트를 뒷면으로 장착 / 장착 이벤트 사용.</summary>
    [CardHandler("27007", Trigger = CardTrigger.Activate)]
    public sealed class GeorgeStacyHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            var p = new ChoicePrompt { Title = "조지 스테이시", PreviewCode = "27007", CancelLabel = "넘어간다" };
            // 소진 중에도 장착 이벤트 사용은 가능하므로(2026-12-19), 장착 쪽만 비활성으로 보여 준다.
            p.Add("소진하고 손의 이벤트를 장착한다", null, null, !card.Exhausted && card.Attachments.Count < 3);
            if (card.Attachments.Count > 0) p.Add($"장착된 이벤트를 사용한다 ({card.Attachments.Count}장)");
            int pick = rt.Choose(p);
            if (pick == 0) g.SmGeorgeStacyAttachAction();
            else if (pick == 1) g.SmPlayEventFromGeorgeStacy();
        }
    }

    /// <summary>멀티버스행 티켓(27008) — 발동: 게임에서 제거, 손 버리고 덱 재구성, 고스트 스파이더 카드 준비.</summary>
    [CardHandler("27008", Trigger = CardTrigger.Activate)]
    public sealed class TicketToTheMultiverseHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            var p = new ChoicePrompt { Title = card.Name, PreviewCode = "27008", Cancelable = false };
            p.Add("게임에서 제거하고 손을 버린 뒤 다시 뽑아 고스트 스파이더 카드를 준비시킨다");
            int pick = rt.Choose(p);
            if (pick != 0) return;
            foreach (Card h in new List<Card>(rt.Hand)) g.DiscardFromHand(h, "멀티버스행 티켓");
            foreach (Card d in new List<Card>(rt.Discard))
            {
                rt.Discard.Remove(d);
                g.ResetCard(d);
                d.Zone = Zone.Deck;
                rt.Deck.Add(d);
            }
            g.Shuffle(rt.Deck);
            rt.Say("멀티버스행 티켓: 손을 버리고 버린 더미를 덱에 섞은 뒤 손패 크기만큼 뽑습니다.");
            g.DrawToMaxHand();
            // 웨이브5 검수 A — 동료판 고스트 스파이더(27048)도 "Ghost-Spider card"다.
            // 구간25 재검수 — 아이덴티티 세트 대리 판정이 아니라 고스트 스파이더 세트로 고정하고,
            // 다른 캐릭터에 장착돼 조종 중인 고스트 스파이더 카드도 포함한다.
            foreach (Card c in g.HoodControlledCards(CardType.Ally, CardType.Support, CardType.Upgrade)
                         .Where(x => x.Def.Set == "ghost_spider" || x.Def.Code == "27048").Distinct())
                rt.TryReady(c, "준비");
            rt.TryReady(rt.Identity, "준비");
            g.SmRemoveFromPlay(card);
            card.Zone = Zone.Removed;
            rt.Say("멀티버스행 티켓: 게임에서 제거하고 고스트 스파이더 카드 각각을 준비시킵니다.");
            rt.Refresh();
        }
    }

    /// <summary>실크(27010) — 손에서 플레이한 뒤 선택 반응: 조우 덱에서 배반 1장을 골라 버린다.</summary>
    [CardHandler("27010", Trigger = CardTrigger.AllyEnter)]
    public sealed class SilkHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브5 검수 A — "After you play Silk from your hand"라 놓기(put into play)에는 발동하지 않는다.
            if (!g.AllyEnteringFromHand || g.IsTextBlanked(ally)) return;
            if (g.TryDeferRevealResponse("실크", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.SmWebWarriorCount() < 2) { rt.Say("실크: 다른 [[웹 워리어]]가 없습니다."); return; }
            var p = new ChoicePrompt
            {
                Title = "실크",
                Message = "조우 덱에서 배반 카드 1장을 찾아 버릴까요?",
                PreviewCode = "27010",
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다");
            if (rt.Choose(p) != 0) return;
            var treacheries = g.EncounterDeck.Where(c => c.Def.Kind == CardType.Treachery).ToList();
            if (treacheries.Count == 0) { rt.Say("실크: 조우 덱에 배반 카드가 없습니다."); g.Shuffle(g.EncounterDeck); return; }
            var q = new ChoicePrompt { Title = "실크 — 버릴 배반", PreviewCode = "27010", Cancelable = false };
            foreach (Card t in treacheries) q.Add(t.Name, t);
            int pick = rt.Choose(q);
            Card chosen = pick >= 0 && pick < q.Options.Count ? (Card)q.Options[pick].Tag : treacheries[0];
            g.EncounterDeck.Remove(chosen);
            g.ToEncounterDiscard(chosen);
            rt.Say($"실크: 조우 덱에서 배반 {Josa.QEul(chosen.Name)} 찾아 버립니다.");
            g.Shuffle(g.EncounterDeck);
        }
    }

    /// <summary>스파이더맨(27011) — 손에서 플레이한 뒤 선택 반응: [[웹 워리어]] 3장 이상이면 적 기절·혼란.</summary>
    [CardHandler("27011", Trigger = CardTrigger.AllyEnter)]
    public sealed class MilesAllySpiderManHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (!g.AllyEnteringFromHand || g.IsTextBlanked(ally)) return;
            if (g.TryDeferRevealResponse("스파이더맨", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            if (rt.Game.SmWebWarriorCount() < 3) { rt.Say("스파이더맨: [[웹 워리어]]가 3장 미만입니다."); return; }
            var p = new ChoicePrompt
            {
                Title = "스파이더맨",
                Message = "적 하나를 기절·혼란시킬까요?",
                PreviewCode = "27011",
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다");
            if (rt.Choose(p) != 0) return;
            Card target = rt.PickEnemy("스파이더맨 — 기절 · 혼란", true, true, true);
            if (target == null) return;
            rt.Say($"스파이더맨: {Josa.Eul(target.Name)} 기절·혼란시킵니다.");
            rt.AddStatus(target, Status.Stunned, "기절");
            if (rt.EnemiesContain(target)) rt.AddStatus(target, Status.Confused, "혼란");
        }
    }

    /// <summary>미끼와 교체(27013) — 히어로 행동 (저지): 빌런이 공격, 메인 음모 위협 4 제거.</summary>
    [CardHandler("27013", Trigger = CardTrigger.Event)]
    public sealed class BaitAndSwitchHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            rt.Say("미끼와 교체: 빌런이 공격합니다.");
            g.VillainAttacks("미끼와 교체");
            if (g.GameEnded) return;
            if (g.MainScheme != null)
            {
                rt.Say("미끼와 교체: 메인 음모에서 위협 4 제거");
                rt.RemoveThreat(g.MainScheme, 4, "미끼와 교체", true);
            }
        }
    }

    /// <summary>은혜 갚기(27015) — 히어로 행동 (공격): 배반이 나올 때까지 버리고, 그 배반을 공개해 빌런 피해 5.</summary>
    [CardHandler("27015", Trigger = CardTrigger.Event)]
    public sealed class ReturnTheFavorHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card tre = null;
            // 웨이브5 검수 A — "버려질 때까지 버린다"는 지금 조우 덱 범위에서 끝난다.
            //   덱이 비면 새 덱으로 이어서 뒤지지 않고, 재섞기+가속 토큰으로 마무리한다.
            while (g.EncounterDeck.Count > 0)
            {
                Card top = g.EncounterDeck[0];
                g.EncounterDeck.RemoveAt(0);
                rt.Say($"은혜 갚기: {Josa.Eul(top.Name)} 버립니다.");
                if (top.Def.Kind == CardType.Treachery) { tre = top; break; }
                g.ToEncounterDiscard(top);
            }
            if (tre == null)
            {
                rt.Say("은혜 갚기: 배반 카드가 나오지 않았습니다.");
                g.ResetEncounterDeckIfEmpty();
                return;
            }
            rt.Say($"은혜 갚기: {Josa.QEul(tre.Name)} 공개합니다.");
            g.RevealDealtEncounterCard(tre, "은혜 갚기", null);
            g.ResetEncounterDeckIfEmpty();
            if (g.GameEnded || g.Villain == null) return;
            // 구간25 E4 — (attack)이라 경호를 적용하고 보복·공격 기록을 남긴다.
            if (g.GuardMinionInPlay) { rt.Say("은혜 갚기: 경호 하수인과 교전 중이라 빌런을 공격할 수 없습니다."); return; }
            Card gwTarget = g.PickVillainForEffect("은혜 갚기 — 대상 빌런");
            rt.Say("은혜 갚기: 빌런에게 피해 5점");
            if (gwTarget != null) rt.StrikeAndRetaliate(rt.Identity, gwTarget, 5, "은혜 갚기", true);
        }
    }

    /// <summary>나를 죽이지 못하는 것(27016) — 히어로 행동: 피해 2 치료 후 준비.</summary>
    [CardHandler("27016", Trigger = CardTrigger.Event)]
    public sealed class WhatDoesntKillMeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (rt.Identity == null) return;
            rt.Say("나를 죽이지 못하는 것: 히어로 피해 2점을 치료하고 준비시킵니다.");
            rt.Heal(rt.Identity, 2);
            rt.TryReady(rt.Identity, "준비");
            rt.Refresh();
        }
    }

    /// <summary>
    /// 스파이더버스 너머로(27018) — 히어로 행동: [[웹 워리어]] 소진 → 버린 더미의
    /// [[웹 워리어]] 동료를 놓고, 플레이어 1명을 정한다. 그 플레이어가 자원 3개를
    /// 소비하면 능력을 반복한다(그 플레이어 기준으로 소진·탐색).
    /// </summary>
    [CardHandler("27018", Trigger = CardTrigger.Event)]
    [CardHandler("52023", Trigger = CardTrigger.Event)]   // Wave 9 — 실크 팩 재판
    public sealed class AcrossTheSpiderVerseHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            PlayerState current = rt.Active;
            int guard = 0;
            while (!g.GameEnded && guard++ < 8)
            {
                bool repeated = false;
                using (g.As(current))
                {
                    var webs = new List<Card>();
                    if (rt.Identity != null && !rt.Identity.Exhausted && g.HasTrait(rt.Identity, "Web-Warrior")) webs.Add(rt.Identity);
                    webs.AddRange(rt.Play.Where(c => g.HasTrait(c, "Web-Warrior") && !c.Exhausted));
                    // 웨이브5 검수 A — 고유 중복 동료는 후보에서 제외한다.
                    var allies = rt.Discard.Where(c => c.Def.Kind == CardType.Ally && g.HasTrait(c, "Web-Warrior") &&
                                                       !(c.Def.Unique && g.DuplicateUniqueInPlay(c))).ToList();
                    if (webs.Count == 0 || allies.Count == 0)
                    {
                        rt.Say("스파이더버스 너머로: 소진할 [[웹 워리어]]나 버린 더미의 동료가 없습니다.");
                        return;
                    }
                    Card exhaust = webs.Count == 1 ? webs[0] : rt.PickCharacter("스파이더버스 너머로 — 소진", webs);
                    if (exhaust == null) return;
                    Card ally = allies.Count == 1 ? allies[0] : rt.PickCharacter("스파이더버스 너머로 — 동료", allies);
                    if (ally == null) return;
                    exhaust.Exhausted = true;
                    rt.Discard.Remove(ally);
                    g.ResetCard(ally);
                    ally.Zone = Zone.Play;
                    ally.MaxHp = ally.Def.Hp;
                    ally.Owner = current;
                    rt.Play.Add(ally);
                    rt.Say($"스파이더버스 너머로: {exhaust.Name} 소진 → {Josa.QEul(ally.Name)} 플레이 영역에 놓습니다.");
                    g.EnforceAllyLimitAfterPlay(ally);
                    if (rt.Play.Contains(ally)) g.OnAllyEnter(ally);
                    rt.Refresh();
                    if (g.GameEnded) return;
                    PlayerState next = g.PlayerCount > 1
                        ? g.ChooseOnePlayer("스파이더버스 너머로", "자원 3개를 소비해 능력을 반복할 수 있는 플레이어를 고르세요.")
                        : current;
                    if (next == null) return;
                    using (g.As(next))
                    {
                        // 구간25 재검수 — 반복할 수 없는 플레이어(소진할 웹 워리어·버린 더미 동료 없음)에게는
                        // 자원 3개를 먼저 받지 않는다.
                        bool canRepeat =
                            ((rt.Identity != null && !rt.Identity.Exhausted && g.HasTrait(rt.Identity, "Web-Warrior")) ||
                             rt.Play.Any(c => g.HasTrait(c, "Web-Warrior") && !c.Exhausted)) &&
                            rt.Discard.Any(c => c.Def.Kind == CardType.Ally && g.HasTrait(c, "Web-Warrior") &&
                                                !(c.Def.Unique && g.DuplicateUniqueInPlay(c)));
                        if (!canRepeat)
                        {
                            rt.Say("스파이더버스 너머로: 반복할 수 있는 [[웹 워리어]]나 동료가 없어 반복하지 않습니다.");
                            return;
                        }
                        var again = new ChoicePrompt { Title = "스파이더버스 너머로", PreviewCode = "27018", CancelLabel = "그만둔다" };
                        again.Add("자원 3개를 소비해 한 번 더");
                        if (rt.Choose(again) != 0) return;
                        if (!g.SmPayResource(3, "스파이더버스 너머로")) return;
                    }
                    current = next;
                    repeated = true;
                }
                if (!repeated) return;
            }
        }
    }

    /// <summary>어린 사랑(27019·27050) — 일상 행동: 그웬과 마일즈의 피해를 각각 3 치료.</summary>
    [CardHandler("27019", Trigger = CardTrigger.Event)]
    [CardHandler("27050", Trigger = CardTrigger.Event)]
    public sealed class YoungLoveHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브5 검수 A — 아이덴티티뿐 아니라 동료판 그웬(27048)·마일즈(27011)도 치료 대상이다.
            var targets = new List<Card>();
            foreach (PlayerState p in g.PlayersInPlayerOrder())
            {
                if (p.Defeated || p.Identity == null || p.HeroDef == null) continue;
                if (p.HeroDef.Code == "27001a" || p.HeroDef.Code == "27030a") targets.Add(p.Identity);
            }
            targets.AddRange(g.AllPlay.Where(c => c.Def.Code == "27048" || c.Def.Code == "27011" || c.Def.Code == "13019"));
            int healed = 0;
            foreach (Card t in targets.Distinct())
            {
                if (t.Damage <= 0) continue;
                rt.Say($"어린 사랑: {t.Name}의 피해 3점을 치료합니다.");
                g.Heal(t, 3);
                healed++;
            }
            if (healed == 0) rt.Say("어린 사랑: 치료할 피해가 없습니다.");
            rt.Refresh();
        }
    }

    /// <summary>플랜 B(27024) — 발동: 소진 + 손에서 무작위 1장 버리기 → 적 하나에게 피해 2.</summary>
    [CardHandler("27024", Trigger = CardTrigger.Activate)]
    public sealed class PlanBHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("플랜 B는 이미 소진되었습니다."); return; }
            if (rt.Hand.Count == 0) { rt.Say("플랜 B: 버릴 카드가 없습니다."); return; }
            Card target = rt.PickEnemy("플랜 B — 피해 2", true, true, true);
            if (target == null) return;
            card.Exhausted = true;
            Card lost = rt.Hand[rt.Game.Rng.Next(rt.Hand.Count)];
            rt.Game.DiscardFromHand(lost, "플랜 B");
            rt.Say($"플랜 B: {target.Name}에게 피해 2");
            rt.DealDamage(target, 2, "플랜 B");
        }
    }

    // ─────────────────────────────────────────────── 스파이더맨(마일즈)

    /// <summary>거미줄 곡예(27031) — 히어로 행동 (공격): 피해 2 + 기절 3 + 혼란 3.</summary>
    [CardHandler("27031", Trigger = CardTrigger.Event)]
    public sealed class SpiderAcrobaticsHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card target = rt.PickEnemy("거미줄 곡예 — 피해 2", true, true, false);
            if (target == null) { rt.Say("거미줄 곡예: 대상이 없습니다."); return; }
            int amount = 2;
            if (target.Stunned) amount += 3;
            if (target.Confused) amount += 3;
            rt.Say($"거미줄 곡예: {target.Name}에게 피해 {amount}점" +
                (target.Stunned ? " (기절 +3)" : "") + (target.Confused ? " (혼란 +3)" : ""));
            rt.Animate(AnimKind.HeroStrike, target.Uid, amount.ToString());
            rt.Pause(200);
            rt.StrikeAndRetaliate(rt.Identity, target, amount, "거미줄 곡예", true);
        }
    }

    /// <summary>이중 생활(27032) — 행동: 형태를 바꾼다. physical로 지불했으면 준비.</summary>
    [CardHandler("27032", Trigger = CardTrigger.Event)]
    public sealed class DoubleLifeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            bool physical = pay != null && pay.HasType("physical");
            // 웨이브5 검수 A — 카드 효과 변신은 기본 변신(라운드당 1회)을 소모하지 않는다.
            bool changed = g.ChangeFormByEffect();
            if (changed && physical && !g.GameEnded && rt.Identity != null)
            {
                rt.TryReady(rt.Identity, "준비");
                rt.Say("이중 생활: [physical]로 지불해 스파이더맨을 준비시킵니다.");
            }
            rt.Refresh();
        }
    }

    /// <summary>거미줄을 타고(27033) — 히어로 행동 (저지): 위협 4 제거, mental이면 스파이더 위장.</summary>
    [CardHandler("27033", Trigger = CardTrigger.Event)]
    public sealed class SwingInHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card scheme = rt.PickSchemeForThreatRemoval(4, true); // 구간25 E2 — (thwart) 순찰 필터
            if (scheme == null) { if (pay != null && pay.HasType("mental") && !rt.GameEnded) rt.Game.SmMilesCamouflage("거미줄을 타고"); return; }
            rt.Say($"거미줄을 타고: {scheme.Name}에서 위협 4 제거");
            rt.RemoveThreat(scheme, 4, "거미줄을 타고", true);
            if (pay != null && pay.HasType("mental") && !rt.GameEnded)
                rt.Game.SmMilesCamouflage("거미줄을 타고");
        }
    }

    /// <summary>거미줄 발사(27034) — 히어로 행동 (공격): 피해 4, energy면 베놈 블라스트.</summary>
    [CardHandler("27034", Trigger = CardTrigger.Event)]
    public sealed class WebShotHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card target = rt.PickEnemy("거미줄 발사 — 피해 4", true, true, false);
            if (target == null) { rt.Say("거미줄 발사: 대상이 없습니다."); return; }
            rt.Say($"거미줄 발사: {target.Name}에게 피해 4점");
            rt.Animate(AnimKind.HeroStrike, target.Uid, "4");
            rt.Pause(200);
            rt.StrikeAndRetaliate(rt.Identity, target, 4, "거미줄 발사", true);
            if (pay != null && pay.HasType("energy") && !rt.GameEnded)
                rt.Game.SmMilesVenomBlast("거미줄 발사");
        }
    }

    /// <summary>갱크 리(27035) — 발동: 소진 → 카드 1장. 히어로 형태면 손에서 1장 버리기.</summary>
    [CardHandler("27035", Trigger = CardTrigger.Activate)]
    public sealed class GankeLeeHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("갱크 리는 이미 소진되었습니다."); return; }
            card.Exhausted = true;
            rt.Say("갱크 리: 카드 1장을 뽑습니다.");
            rt.Draw(1);
            if (rt.Form == Form.Hero && rt.Hand.Count > 0)
            {
                // 구간25 재검수 — 히어로 형태의 버리기는 강제라 취소로 건너뛸 수 없다.
                Card pick = rt.Hand.Count == 1 ? rt.Hand[0] : rt.PickCharacter("갱크 리 — 버릴 카드", new List<Card>(rt.Hand), true);
                if (pick != null)
                {
                    rt.Game.DiscardFromHand(pick, "갱크 리");
                    rt.Say($"갱크 리: {Josa.Eul(pick.Name)} 버립니다.");
                }
            }
        }
    }

    /// <summary>제퍼슨 데이비스(27036) — 일상 행동: 소진 → 위협이 가장 적은 음모에서 위협 1 제거.</summary>
    [CardHandler("27036", Trigger = CardTrigger.Activate)]
    public sealed class JeffersonDavisHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.AlterEgo) { rt.Say("제퍼슨 데이비스는 일상 형태에서만 사용할 수 있습니다."); return; }
            if (card.Exhausted) { rt.Say("제퍼슨 데이비스는 이미 소진되었습니다."); return; }
            // 웨이브5 검수 A — 위협 0인 음모도 "가장 적은 음모" 후보이며, 동률이면 플레이어가 고른다.
            // 구간25 P3 — 베놈 고블린·타워 디펜스의 다른 메인 음모도 후보이고,
            //   위기 등으로 제거가 막힌 음모는 후보에서 빼 소진만 되는 일을 막는다.
            var schemes = new List<Card>();
            if (rt.Game.MainScheme != null) schemes.Add(rt.Game.MainScheme);
            schemes.AddRange(rt.Game.SmMains.Where(s => !schemes.Contains(s)));
            schemes.AddRange(rt.Game.TdSchemes.Where(s => !schemes.Contains(s)));
            schemes.AddRange(rt.SideSchemes.Where(s => !schemes.Contains(s)));
            schemes = schemes.Where(s => !rt.Game.ThreatRemovalBlockedForCandidate(s, ThreatRemovalSource.Direct) &&
                !(rt.Game.CrisisInPlay && (s == rt.Game.MainScheme || rt.Game.SmMains.Contains(s) || rt.Game.TdSchemes.Contains(s)))).ToList();
            if (schemes.Count == 0) { rt.Say("제퍼슨 데이비스: 위협을 제거할 수 있는 음모가 없습니다."); return; }
            Func<Card, int> threatOf = s => s == rt.Game.MainScheme ? rt.Threat : s.Threat;
            int least = schemes.Min(threatOf);
            var tied = schemes.Where(s => threatOf(s) == least).ToList();
            Card pick = tied.Count == 1 ? tied[0] : rt.Game.PickSchemeList("제퍼슨 데이비스 — 위협이 가장 적은 음모", tied);
            if (pick == null) return;
            card.Exhausted = true;
            rt.Say($"제퍼슨 데이비스: {pick.Name}에서 위협 1 제거");
            rt.RemoveThreat(pick, 1, "제퍼슨 데이비스", false);
        }
    }

    /// <summary>
    /// 내면의 힘(27037) — 히어로 반응: 기본 능력 사용 뒤 버리고 베놈 블라스트.
    /// 실제 제안은 SmOfferBasicPowerResponse가 맡고, 클릭 발동은 막는다.
    /// </summary>
    [CardHandler("27037", Trigger = CardTrigger.Activate)]
    public sealed class InnerStrengthHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
        }
    }

    /// <summary>
    /// 방어 메커니즘(27038) — 히어로 반응: 기본 능력 사용 뒤 버리고 스파이더 위장.
    /// 실제 제안은 SmOfferBasicPowerResponse가 맡고, 클릭 발동은 막는다.
    /// </summary>
    [CardHandler("27038", Trigger = CardTrigger.Activate)]
    public sealed class DefenseMechanismHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
        }
    }

    /// <summary>웹슈터(27039) — 자원: 소진 + 웹 카운터 1 → 만능 1.</summary>
    [CardHandler("27039", Trigger = CardTrigger.Resource)]
    public sealed class MilesWebShooterHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (card.Exhausted || card.FaceDown || card.Counters <= 0 || rt.Form != Form.Hero || rt.Game.IsTextBlanked(card)) return false; // 구간25 A2 · 정리1A C11 뒷면/본문 무효면 자원 능력 없음
            opts.Add(new ResourceOption
            {
                Id = "misweb:" + card.Uid,
                Label = "웹슈터 (만능 1, 카운터 " + card.Counters + ")",
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "webshooter"
            });
            return true;
        }
    }

    /// <summary>모니카 챙(27040) — 등장 뒤 선택 반응: 감시팀을 찾아 놓고, 감시팀마다 잠복 카운터 1.</summary>
    [CardHandler("27040", Trigger = CardTrigger.AllyEnter)]
    public sealed class MonicaChangHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(ally)) return;
            if (g.TryDeferRevealResponse("모니카 챙", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            var p = new ChoicePrompt
            {
                Title = "모니카 챙",
                Message = "덱·손·버린 더미에서 감시팀을 찾아 플레이 영역에 놓고, 감시팀마다 잠복 카운터 1개를 놓을까요?",
                PreviewCode = "27040",
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다");
            if (rt.Choose(p) != 0) return;
            // 구간25 E6 — 감시팀 재판(01064·08016)도 같은 카드다.
            Func<Card, bool> isTeam = c => c.Def.Code == "27045" || c.Def.Code == "01064" || c.Def.Code == "08016";
            Card team = rt.Deck.FirstOrDefault(isTeam)
                        ?? rt.Hand.FirstOrDefault(isTeam)
                        ?? rt.Discard.FirstOrDefault(isTeam);
            if (team != null)
            {
                rt.Deck.Remove(team);
                rt.Hand.Remove(team);
                rt.Discard.Remove(team);
                g.ResetCard(team);
                team.Zone = Zone.Play;
                team.Owner = rt.Active;
                rt.Play.Add(team);
                g.InitEntryCounters(team);
                rt.Say("모니카 챙: 감시팀을 찾아 플레이 영역에 놓습니다.");
            }
            else rt.Say("모니카 챙: 감시팀을 찾지 못했습니다.");
            g.Shuffle(rt.Deck);
            // 웨이브5 검수 A — 감시팀마다 1개씩(감시팀 수만큼씩이 아니다).
            foreach (Card t in rt.Play.Where(isTeam).ToList())
            {
                t.Counters += 1;
                rt.Say($"모니카 챙: {t.Name}에 잠복 카운터 1개 (총 {t.Counters})");
            }
            rt.Refresh();
        }
    }

    /// <summary>본토 개입(27042) — 행동: [[S.H.I.E.L.D.]] 카드 3장까지 소진 → 소진한 만큼 위협 2 제거.</summary>
    [CardHandler("27042", Trigger = CardTrigger.Event)]
    public sealed class HomelandInterventionHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브5 검수 A — 처음 3장만 후보로 삼지 않고, 아이덴티티가 [[S.H.I.E.L.D.]]면 포함한다.
            var shields = new List<Card>();
            if (rt.Identity != null && !rt.Identity.Exhausted && g.HasTrait(rt.Identity, "S.H.I.E.L.D.")) shields.Add(rt.Identity);
            shields.AddRange(rt.Play.Where(c => g.HasTrait(c, "S.H.I.E.L.D.") && !c.Exhausted));
            if (shields.Count == 0) { rt.Say("본토 개입: 소진할 [[S.H.I.E.L.D.]] 카드가 없습니다."); return; }
            var chosen = new List<Card>();
            while (chosen.Count < 3 && shields.Count > 0)
            {
                var p = new ChoicePrompt
                {
                    Title = card.Name,
                    Message = $"소진할 [[S.H.I.E.L.D.]] 카드를 고르세요. (지금 {chosen.Count}장, 최대 3장)",
                    PreviewCode = "27042",
                    CancelLabel = chosen.Count == 0 ? "넘어간다" : "그만 고른다"
                };
                foreach (Card c in shields) p.Add(c.Name, c);
                int pick = rt.Choose(p);
                if (pick < 0 || pick >= p.Options.Count) break;
                Card c2 = (Card)p.Options[pick].Tag;
                shields.Remove(c2);
                chosen.Add(c2);
            }
            if (chosen.Count == 0) return;
            Card scheme = rt.PickSchemeForThreatRemoval(chosen.Count * 2);
            if (scheme == null) return;
            foreach (Card c in chosen) c.Exhausted = true;
            rt.Say($"본토 개입: [[S.H.I.E.L.D.]] 카드 {chosen.Count}장 소진 → {scheme.Name}에서 위협 {chosen.Count * 2} 제거");
            rt.RemoveThreat(scheme, chosen.Count * 2, "본토 개입", false);
        }
    }

    /// <summary>
    /// 전 세계 물류(27043) — 행동: [[S.H.I.E.L.D.]] 1장 소진 → 아무 플레이어 덱 또는
    /// 조우 덱 맨 위 4장을 보고, 원하는 만큼 버리고 나머지를 위/아래에 원하는 순서로 놓는다.
    /// </summary>
    [CardHandler("27043", Trigger = CardTrigger.Event)]
    public sealed class GlobalLogisticsHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            var shields = new List<Card>();
            if (rt.Identity != null && !rt.Identity.Exhausted && g.HasTrait(rt.Identity, "S.H.I.E.L.D.")) shields.Add(rt.Identity);
            shields.AddRange(rt.Play.Where(c => g.HasTrait(c, "S.H.I.E.L.D.") && !c.Exhausted));
            if (shields.Count == 0) { rt.Say("전 세계 물류: 소진할 [[S.H.I.E.L.D.]] 카드가 없습니다."); return; }
            Card pick = shields.Count == 1 ? shields[0] : rt.PickCharacter("전 세계 물류 — 소진", shields);
            if (pick == null) return;

            var p = new ChoicePrompt { Title = card.Name, PreviewCode = "27043", Cancelable = false };
            foreach (PlayerState pl in g.PlayersInPlayerOrder().Where(x => !x.Defeated))
                p.Add(pl.Label + "의 덱 맨 위 4장", pl);
            p.Add("조우 덱 맨 위 4장", "encounter");
            int which = rt.Choose(p);
            if (which < 0 || which >= p.Options.Count) return;
            bool isEncounter = (p.Options[which].Tag as string) == "encounter";
            PlayerState deckOwner = isEncounter ? null : (PlayerState)p.Options[which].Tag;
            var list = isEncounter ? g.EncounterDeck : deckOwner.Deck;
            pick.Exhausted = true;

            // 정리1C 근사16 — 보기(look)는 모자라도 재섞어 마저 보지 않는다(있는 만큼만).
            List<Card> top;
            if (isEncounter) top = g.TakeTopEncounterCards(4);
            else using (g.As(deckOwner)) top = g.TakeTopPlayerCards(4);
            rt.Say($"전 세계 물류: 덱 맨 위 {top.Count}장을 확인합니다."); // 구간25 A3 — 카드 이름을 전체 로그에 찍지 않는다
            var toTop = new List<Card>();
            var toBottom = new List<Card>();
            foreach (Card c in top)
            {
                var q = new ChoicePrompt { Title = "전 세계 물류 — " + c.Name, PreviewCode = "27043", Cancelable = false };
                q.Add("버린다");
                q.Add("덱 맨 위에 놓는다");
                q.Add("덱 맨 아래에 놓는다");
                int a = rt.Choose(q);
                if (a == 1) toTop.Add(c);
                else if (a == 2) toBottom.Add(c);
                else if (isEncounter) g.ToEncounterDiscard(c);
                // 덱에서 버리는 카드 — 거울의 미로 강제 난입 공용 경로를 거친다.
                else g.DiscardFromPlayerDeck(deckOwner, c);
            }
            // 맨 위에 놓는 카드들의 순서를 플레이어가 정한다(먼저 고른 카드가 맨 위).
            var orderedTop = new List<Card>();
            while (toTop.Count > 1)
            {
                var q = new ChoicePrompt { Title = "전 세계 물류 — 맨 위 순서", PreviewCode = "27043", Cancelable = false };
                foreach (Card c in toTop) q.Add(Josa.Eul(c.Name) + " 다음으로 위에", c);
                int a = rt.Choose(q);
                Card c2 = a >= 0 && a < q.Options.Count ? (Card)q.Options[a].Tag : toTop[0];
                toTop.Remove(c2);
                orderedTop.Add(c2);
            }
            orderedTop.AddRange(toTop);
            // 구간25 A3 — 맨 아래 순서도 플레이어가 정한다(먼저 고른 카드가 맨 아래).
            var orderedBottom = new List<Card>();
            while (toBottom.Count > 1)
            {
                var q = new ChoicePrompt { Title = "전 세계 물류 — 맨 아래 순서", PreviewCode = "27043", Cancelable = false };
                foreach (Card c in toBottom) q.Add(Josa.Eul(c.Name) + " 다음으로 아래에", c);
                int a = rt.Choose(q);
                Card c2 = a >= 0 && a < q.Options.Count ? (Card)q.Options[a].Tag : toBottom[0];
                toBottom.Remove(c2);
                orderedBottom.Add(c2);
            }
            orderedBottom.AddRange(toBottom);
            toBottom = orderedBottom;
            foreach (Card c in orderedTop)
            {
                c.Zone = isEncounter ? Zone.EncounterDeck : Zone.Deck;
                list.Add(c);
            }
            // list 앞쪽이 덱 맨 위다: orderedTop을 맨 앞에, toBottom을 맨 뒤에 둔다.
            foreach (Card c in orderedTop) list.Remove(c);
            list.InsertRange(0, orderedTop);
            // 구간25 재검수 — 먼저 고른 카드가 맨 아래이므로 뒤집어 붙인다
            // (그대로 붙이면 마지막에 고른 카드가 맨 아래가 된다).
            foreach (Card c in Enumerable.Reverse(toBottom))
            {
                c.Zone = isEncounter ? Zone.EncounterDeck : Zone.Deck;
                list.Add(c);
            }
            if (isEncounter) g.ResetEncounterDeckIfEmpty();
            else if (deckOwner.Deck.Count == 0) using (g.As(deckOwner)) g.RefillPlayerDeckIfEmpty();
            rt.Say($"전 세계 물류: {orderedTop.Count + toBottom.Count}장을 덱에 돌려놓습니다.");
            rt.Refresh();
        }
    }

    /// <summary>감시팀(27045) — 발동: 소진 + 잠복 1 → 음모에서 위협 1 제거.</summary>
    [CardHandler("27045", Trigger = CardTrigger.Activate)]
    public sealed class SurveillanceTeamHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            // 정리1A B9 — 유효 대상(음모)을 먼저 고르고, 카운터는 인쇄+다목적 총량으로
            //   세며 총량 0에서 버린다(01064·08016 데이터 경로와 통일).
            if (card.FaceDown || rt.Game.IsTextBlanked(card)) { rt.Say("감시팀: 본문이 무효라 사용할 수 없습니다."); return; }
            if (card.Exhausted || rt.Game.W91UsableCounters(card) <= 0) { rt.Say("감시팀: 소진되었거나 잠복 카운터가 없습니다."); return; }
            Card scheme = rt.PickSchemeForThreatRemoval(1);
            if (scheme == null) return;
            card.Exhausted = true;
            rt.Game.W91SpendCounter(card);
            rt.Say($"감시팀: 잠복 카운터 1개 제거(남은 {rt.Game.W91UsableCounters(card)}) → {scheme.Name}에서 위협 1 제거");
            rt.RemoveThreat(scheme, 1, "감시팀", false);
            if (rt.Game.W91UsableCounters(card) <= 0) { rt.Say("감시팀: 카운터가 모두 사라져 버립니다."); rt.Game.DiscardFromPlay(card, "감시팀"); }
        }
    }

    /// <summary>정부 연락관(27054) — 히어로 행동: 소진 → 손의 [[S.H.I.E.l.D.]] 카드를 비용 -1로 사용.</summary>
    [CardHandler("27054", Trigger = CardTrigger.Activate)]
    public sealed class GovernmentLiaisonHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (card.Exhausted) { rt.Say("정부 연락관은 이미 소진되었습니다."); return; }
            // 웨이브5 검수 A — 실제로 플레이할 수 있는 카드만 후보로 삼는다(난입 전용 등 제외).
            var cards = rt.Hand.Where(c => g.HasTrait(c, "S.H.I.E.L.D.") && c.Def.Kind != CardType.Resource &&
                                           g.PlayBlockReason(c) == null).ToList();
            if (cards.Count == 0) { rt.Say("정부 연락관: 손에 [[S.H.I.E.L.D.]] 카드가 없습니다."); return; }
            Card pick = cards.Count == 1 ? cards[0] : rt.PickCharacter("정부 연락관", cards);
            if (pick == null) return;
            card.Exhausted = true;
            g.PendingCostReduction = 1;
            rt.Say($"정부 연락관: '{pick.Name}'의 자원 비용을 1 줄여 사용합니다.");
            g.PlayCard(pick);
            g.PendingCostReduction = 0;
            // 플레이가 취소돼 카드가 손에 남았으면 정부 연락관 소진을 되돌린다.
            if (rt.Hand.Contains(pick)) card.Exhausted = false;
        }
    }

    // ─────────────────────────────────────────────── 의무 카드 (엔진 훅)

    /// <summary>걱정하는 아버지(27025) / 비밀 지키기(27056) / 친구와 가족(27132)의 공개 처리.</summary>
    [CardHandler("27025", Trigger = CardTrigger.Obligation)]
    public sealed class WorriedFatherHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation)
        {
        }
    }
}
