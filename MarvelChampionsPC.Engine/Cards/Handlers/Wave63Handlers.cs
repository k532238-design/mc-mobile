using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  v3.12 — 사이클롭스 영웅 팩
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>33002 피닉스(동료) — 등장 뒤 버린 더미의 사이클롭스 카드 1장을 손에.</summary>
    [CardHandler("33002", Trigger = CardTrigger.AllyEnter)]
    public sealed class Wave63PhoenixAllyHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("피닉스", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            if (rt.Game.IsTextBlanked(ally)) return;
            var pool = rt.Discard.Where(c => c.Def != null && c.Def.Set == "cyclops").ToList();
            if (pool.Count == 0)
            {
                rt.Say("피닉스: 버린 카드 더미에 사이클롭스 카드가 없습니다.");
                return;
            }
            // 웨이브6 검수 — 선택 반응이라 쓸지 묻는다.
            var pp = new ChoicePrompt { Title = "피닉스", Message = "버린 카드 더미의 사이클롭스 카드 1장을 손에 넣을까요?", PreviewCode = "33002", CancelLabel = "넘어간다" };
            pp.Add("사용한다");
            if (rt.Choose(pp) != 0) return;
            Card pick = pool.Count == 1 ? pool[0] : rt.PickCharacter("피닉스 — 손에 넣을 사이클롭스 카드", pool);
            if (pick == null) return;
            rt.Discard.Remove(pick);
            rt.Game.ResetCard(pick);
            pick.Zone = Zone.Hand;
            rt.Hand.Add(pick);
            rt.Say($"피닉스: 버린 카드 더미에서 '{pick.Name}'을(를) 손에 넣습니다.");
            rt.Refresh();
        }
    }

    /// <summary>33009 도탄 빔 — 적 하나에 피해 3, 업그레이드가 장착된 적 하나에 피해 3.</summary>
    [CardHandler("33009", Trigger = CardTrigger.Event)]
    public sealed class RicochetBeamHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card first = rt.PickEnemy(card.Name + " — 피해 3", true, true, false);
            if (first == null) return;
            rt.Say($"{card.Name}: {first.Name}에게 피해 3점");
            rt.Animate(AnimKind.HeroStrike, first.Uid, "3");
            rt.StrikeAndRetaliate(rt.Identity, first, 3, card.Name, false);
            if (rt.GameEnded) return;
            // 웨이브6 검수 — 두 번째 피해는 같은 적에게도 줄 수 있다(업그레이드 장착 조건만).
            // 구간33 P2 — 능력 전체가 (attack)이라 두 번째 문장 대상도 경호·미스티크·
            //   캉에 대한 두려움 등 공격 대상 제한을 받는다(문장마다 해결, RRG FAQ).
            var attackable = rt.Game.PickEnemyCandidates(true, true, false);
            var armed = rt.Enemies.Where(e => e != null && attackable.Contains(e) &&
                e.Attachments.Any(a => a.Def != null && a.Def.Kind == CardType.Upgrade)).ToList();
            if (armed.Count == 0) return;
            Card second = armed.Count == 1 ? armed[0] : rt.PickCharacter(card.Name + " — 업그레이드가 장착된 적", armed);
            if (second == null) return;
            rt.Say($"{card.Name}: {second.Name}에게 피해 3점 (업그레이드 장착)");
            rt.Animate(AnimKind.HeroStrike, second.Uid, "3");
            rt.StrikeAndRetaliate(rt.Identity, second, 3, card.Name, false);
            rt.Refresh();
        }
    }

    /// <summary>33010 전술적 탁월함 — 위협 3 제거 + 버린 더미의 [[전술]] 카드 1장을 손에.</summary>
    [CardHandler("33010", Trigger = CardTrigger.Event)]
    public sealed class TacticalBrillianceHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 구간33 E8 — 두 문장은 별개 해결이다. 제거할 위협이 없어도
            //   버린 더미의 [[전술]] 카드 회수는 계속한다.
            Card s = rt.PickSchemeForThreatRemoval(3);
            if (s != null)
            {
                rt.Say($"{card.Name}: '{s.Name}'에서 위협 3 제거");
                rt.RemoveThreat(s, 3, card.Name, true);
            }
            // 웨이브6 검수 — [[전술]] "카드"라 업그레이드가 아닌 전술 카드도 대상이다.
            var pool = rt.Discard.Where(c => c.Def != null && rt.HasTrait(c, "Tactic")).ToList();
            if (pool.Count == 0) return;
            Card pick = pool.Count == 1 ? pool[0] : rt.PickCharacter(card.Name + " — 손에 넣을 [[전술]] 카드", pool);
            if (pick == null) return;
            rt.Discard.Remove(pick);
            rt.Game.ResetCard(pick);
            pick.Zone = Zone.Hand;
            rt.Hand.Add(pick);
            rt.Say($"{card.Name}: '{pick.Name}'을(를) 손에 넣습니다.");
            rt.Refresh();
        }
    }

    /// <summary>33011 비스트 — 등장 뒤 덱·버린 더미에서 자원 카드 1장을 손에.</summary>
    [CardHandler("33011", Trigger = CardTrigger.AllyEnter)]
    public sealed class BeastHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("비스트", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            if (rt.Game.IsTextBlanked(ally)) return;
            var pool = new List<Card>();
            pool.AddRange(rt.Deck.Where(c => c.Def != null && c.Def.Kind == CardType.Resource));
            pool.AddRange(rt.Discard.Where(c => c.Def != null && c.Def.Kind == CardType.Resource));
            if (pool.Count == 0)
            {
                rt.Say("비스트: 찾을 자원 카드가 없습니다.");
                rt.Game.Shuffle(rt.Deck);   // v3.15.18 — 33011 탐색(RRG p.39)
                return;
            }
            var bp = new ChoicePrompt { Title = "비스트", Message = "덱·버린 더미에서 자원 카드 1장을 찾아 손에 넣을까요?", PreviewCode = "33011", CancelLabel = "넘어간다" };
            bp.Add("사용한다");
            if (rt.Choose(bp) != 0) return;
            Card pick = pool.Count == 1 ? pool[0] : rt.PickCharacter("비스트 — 손에 넣을 자원 카드", pool);
            if (pick == null) { rt.Game.Shuffle(rt.Deck); return; }   // v3.15.18 — 33011 탐색(RRG p.39)
            rt.Deck.Remove(pick);
            rt.Discard.Remove(pick);
            rt.Game.ResetCard(pick);
            pick.Zone = Zone.Hand;
            rt.Hand.Add(pick);
            rt.Say($"비스트: '{pick.Name}'을(를) 찾아 손에 넣습니다.");
            rt.Game.Shuffle(rt.Deck);
            rt.Refresh();
        }
    }

    /// <summary>33014 블라인드폴드 — 등장 뒤 조우 덱 맨 위 5장을 보고 1장을 버린다.</summary>
    [CardHandler("33014", Trigger = CardTrigger.AllyEnter)]
    public sealed class BlindfoldHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("블라인드폴드", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(ally)) return;
            var fp = new ChoicePrompt { Title = "블라인드폴드", Message = "조우 덱 맨 위 5장을 보고 1장을 버릴까요?", PreviewCode = "33014", CancelLabel = "넘어간다" };
            fp.Add("사용한다");
            if (rt.Choose(fp) != 0) return;
            var peek = new List<Card>();
            for (int i = 0; i < 5; i++)
            {
                if (g.EncounterDeck.Count == 0) g.ResetEncounterDeckIfEmpty();
                if (g.EncounterDeck.Count == 0) break;
                Card c = g.EncounterDeck[0];
                g.EncounterDeck.RemoveAt(0);
                peek.Add(c);
            }
            if (peek.Count == 0)
            {
                rt.Say("블라인드폴드: 조우 덱이 비어 있습니다.");
                return;
            }
            var p = new ChoicePrompt
            {
                Title = "블라인드폴드",
                Message = "조우 덱 맨 위 카드입니다. 1장을 골라 버립니다.",
                PreviewCode = "33014",
                Mode = ChoiceMode.TargetHand,
                Cancelable = false
            };
            foreach (Card c in peek) p.Add(c.Name, c);
            int i0 = rt.Choose(p);
            if (i0 < 0) i0 = 0;
            Card drop = (Card)p.Options[i0].Tag;
            // 나머지는 같은 순서로 되돌린다.
            for (int i = peek.Count - 1; i >= 0; i--)
            {
                Card c = peek[i];
                if (c == drop) continue;
                g.EncounterDeck.Insert(0, c);
            }
            g.ToEncounterDiscard(drop);
            rt.Say($"블라인드폴드: '{drop.Name}'을(를) 버리고 나머지는 같은 순서로 되돌립니다.");
            rt.Refresh();
        }
    }

    /// <summary>33022 실전 투입 — [[훈련]] 업그레이드가 붙은 동료를 준비시키고 피해 1 치료.</summary>
    [CardHandler("33022", Trigger = CardTrigger.Event)]
    public sealed class GameTimeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브6 검수 — "동료 하나"라 다른 플레이어의 동료도 대상이다.
            var pool = rt.Game.AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                c.Attachments.Any(a => a.Def != null && rt.HasTrait(a, "Training"))).ToList();
            if (pool.Count == 0)
            {
                rt.Say("실전 투입: [[훈련]] 업그레이드가 장착된 동료가 없습니다.");
                return;
            }
            Card ally = pool.Count == 1 ? pool[0] : rt.PickCharacter("실전 투입", pool);
            if (ally == null) return;
            rt.TryReady(ally, "실전 투입");
            rt.Heal(ally, 1);
            rt.Say($"실전 투입: {ally.Name}을(를) 준비시키고 피해 1점을 치료합니다.");
            rt.Refresh();
        }
    }

    /// <summary>33023 / 34023 정신 교감 — 사이클롭스와 피닉스를 준비, 버린 더미의 사이클롭스 카드 또는 파워 카운터 2.</summary>
    [CardHandler("33023", Trigger = CardTrigger.Event)]
    [CardHandler("34023", Trigger = CardTrigger.Event)]
    public sealed class PsychicRapportHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브6 검수 — 사이클롭스·피닉스 아이덴티티/동료는 어느 플레이어 것이든 준비시킨다.
            foreach (PlayerState pl in g.PlayersInPlayerOrder())
            {
                if (pl == null || pl.Defeated || pl.Identity == null) continue;
                if (pl.HeroDef != null && (pl.HeroDef.Code == "33001a" || pl.HeroDef.Code == "34001a"))
                { using (g.As(pl)) rt.TryReady(pl.Identity, card.Name); }
            }
            foreach (Card ally in g.AllPlay.Where(c => c.Def != null && (c.Def.Code == "33002" || c.Def.Code == "34003" ||
                                       c.Def.Code == "49014" || c.Def.Code == "49015")).ToList())
                rt.TryReady(ally, card.Name);
            rt.Say($"{card.Name}: 사이클롭스와 피닉스를 준비시킵니다.");
            var pool = rt.Discard.Where(c => c.Def != null && c.Def.Set == "cyclops").ToList();
            PlayerState phoenixPlayer = g.Players.FirstOrDefault(pl => pl != null && !pl.Defeated &&
                pl.HeroDef != null && pl.HeroDef.Code == "34001a");
            bool hasForce = phoenixPlayer != null &&
                phoenixPlayer.Play.Any(c => c.Def != null && Game.IsPhoenixForceCard(c.Def.Code) && !c.FaceDown);
            var p = new ChoicePrompt { Title = card.Name, PreviewCode = card.Def.Code };
            p.Add("버린 더미의 사이클롭스 카드 1장을 손에 넣는다", null, null, pool.Count > 0);
            if (hasForce) p.Add("피닉스 포스에 파워 카운터 2개를 놓는다");
            int i = rt.Choose(p);
            if (i < 0) { rt.Refresh(); return; }   // 웨이브6 재검사(34) — 취소 시 카운터를 놓지 않는다
            if (i == 0 && pool.Count > 0)
            {
                Card pick = pool.Count == 1 ? pool[0] : rt.PickCharacter(card.Name + " — 손에 넣을 카드", pool);
                if (pick != null)
                {
                    rt.Discard.Remove(pick);
                    g.ResetCard(pick);
                    pick.Zone = Zone.Hand;
                    rt.Hand.Add(pick);
                    rt.Say($"{card.Name}: '{pick.Name}'을(를) 손에 넣습니다.");
                }
            }
            else if (hasForce)
            {
                using (g.As(phoenixPlayer)) g.W63PlacePower(2);
            }
            rt.Refresh();
        }
    }

    /// <summary>33027 잃어버린 바이저 — 일상 행동: 스콧 서머스를 소진 → 바이저를 손에, 이 카드를 게임에서 제거.</summary>
    [CardHandler("33027", Trigger = CardTrigger.Activate)]
    public sealed class LostVisorActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.Form != Form.AlterEgo)
            {
                rt.Say("잃어버린 바이저: 일상 형태에서만 해제할 수 있습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            if (g.Identity == null || g.Identity.Exhausted)
            {
                rt.Say("잃어버린 바이저: 스콧 서머스가 이미 소진되었습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            var p = new ChoicePrompt { Title = card.Name, PreviewCode = "33027", Cancelable = false };
            p.Add("스콧 서머스를 소진 → 루비 쿼츠 바이저를 손에, 이 카드를 게임에서 제거");
            p.Add("아무것도 하지 않는다");
            if (rt.Choose(p) != 0) return;
            g.Identity.Exhausted = true;
            Card visor = card.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "33003");
            if (visor != null)
            {
                card.Attachments.Remove(visor);
                visor.Host = null;
                g.ResetCard(visor);
                visor.FaceDown = false;
                visor.Zone = Zone.Hand;
                rt.Hand.Add(visor);
                rt.Say("루비 쿼츠 바이저를 손에 넣습니다.");
            }
            rt.Play.Remove(card);
            g.ResetCard(card);
            card.Zone = Zone.Removed;
            g.RemovedFromGame.Add(card);
            rt.Say("잃어버린 바이저를 게임에서 제거합니다.");
            rt.Refresh();
        }
    }

    /// <summary>33028 미스터 시니스터 — ★부스트: 기절, 이미 기절이면 피해 2.</summary>
    [CardHandler("33028", Trigger = CardTrigger.Boost)]
    public sealed class MisterSinisterBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W63SinisterBoost();
        }
    }

    /// <summary>33029 유전자 조작 — 격파될 때 유전자 치료를 찾아 공개한다.</summary>
    [CardHandler("33029", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class GeneticManipulationHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W63FindGeneTherapy();
        }
    }

    /// <summary>33030 유전자 치료 — 가장 낮은 인쇄 공격력의 적에게 장착.</summary>
    [CardHandler("33030", Trigger = CardTrigger.Attach)]
    public sealed class GeneTherapyAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            return rt.Game.W63AttachGeneTherapy(attachment);
        }
    }

    /// <summary>33031 충격파 — 미스터 시니스터가 있으면 그가 암약/공격.</summary>
    [CardHandler("33031", Trigger = CardTrigger.Treachery)]
    public sealed class ConcussiveForceHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.W63ConcussiveForce();
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    //  v3.12 — 피닉스 영웅 팩
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>34004 화이트 핫 룸 — 일상 행동: 소진 → 파워 카운터 1 또는 진 그레이 피해 2 치료.</summary>
    [CardHandler("34004", Trigger = CardTrigger.Activate)]
    public sealed class WhiteHotRoomHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(card)) { rt.Say("화이트 핫 룸: 본문이 무효라 발동할 수 없습니다."); rt.Sound(SoundKind.Deny); return; }
            if (g.Form != Form.AlterEgo)
            {
                rt.Say("화이트 핫 룸: 일상 형태에서만 발동할 수 있습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            if (card.Exhausted)
            {
                rt.Say("화이트 핫 룸이 이미 소진되었습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            var p = new ChoicePrompt { Title = card.Name, PreviewCode = "34004" };
            p.Add("피닉스 포스에 파워 카운터 1개를 놓는다", null, null, g.W63ForceFront != null);
            p.Add("진 그레이의 피해 2점을 치료한다");
            int i = rt.Choose(p);
            if (i < 0) return;   // 웨이브6 재검사(34) — 취소하면 소진·치료 없이 끝난다
            card.Exhausted = true;
            if (i == 0) g.W63PlacePower(1);
            else rt.Heal(rt.Identity, 2);
            rt.Refresh();
        }
    }

    /// <summary>34007 염동 방패 — 아군 캐릭터에게 장착.</summary>
    [CardHandler("34007", Trigger = CardTrigger.Attach)]
    public sealed class TelekineticShieldAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            // "friendly character" — 다른 플레이어의 히어로·동료도 대상이다(사용자 결정 2026-12-12).
            var chars = new List<Card>();
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
                if (!p.Defeated && p.Identity != null) chars.Add(p.Identity);
            chars.AddRange(rt.Game.AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            chars = chars.Where(c => !c.Attachments.Any(a => a.Def != null && a.Def.Code == "34007")).ToList();
            if (chars.Count == 0)
            {
                rt.Say("염동 방패: 장착할 아군 캐릭터가 없습니다.");
                return true;
            }
            Card host = chars.Count == 1 ? chars[0] : rt.PickCharacter("염동 방패 — 장착할 캐릭터", chars);
            if (host == null) return true;
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Say($"염동 방패가 {host.Name}에게 장착됩니다.");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>34008 정신 마비 — 히어로 형태, [[정예]]가 아닌 하수인에게 장착.</summary>
    [CardHandler("34008", Trigger = CardTrigger.Attach)]
    public sealed class MentalParalysisAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Form != Form.Hero)
            {
                rt.Say("정신 마비: 히어로 형태에서만 플레이할 수 있습니다.");
                return true;
            }
            var pool = g.Minions.Where(m => m.Def != null && !rt.HasTrait(m, "Elite") &&
                !m.Attachments.Any(a => a.Def != null && a.Def.Code == "34008")).ToList();
            if (pool.Count == 0)
            {
                rt.Say("정신 마비: 장착할 수 있는 하수인이 없습니다. ([[정예]] 제외)");
                return true;
            }
            Card host = pool.Count == 1 ? pool[0] : rt.PickCharacter("정신 마비 — 장착할 하수인", pool);
            if (host == null) return true;
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Say($"정신 마비가 {host.Name}에게 장착됩니다. (활성화 불가)");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>34008 정신 마비 — 플레이 제한.</summary>
    [CardHandler("34008", Trigger = CardTrigger.PlayBlock)]
    public sealed class MentalParalysisBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.Form != Form.Hero) return "정신 마비: 히어로 형태에서만 플레이할 수 있습니다.";
            bool any = g.Minions.Any(m => m.Def != null && !rt.HasTrait(m, "Elite") &&
                !m.Attachments.Any(a => a.Def != null && a.Def.Code == "34008"));
            return any ? null : "정신 마비: 장착할 수 있는 하수인이 없습니다. ([[정예]] 제외)";
        }
    }

    /// <summary>34009 정신 지배 — [[정예]]가 아닌 하수인을 [[지배됨]] 동료로.</summary>
    [CardHandler("34009", Trigger = CardTrigger.Attach)]
    public sealed class MindControlAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            var pool = g.Minions.Where(m => m.Def != null && !rt.HasTrait(m, "Elite")).ToList();
            if (pool.Count == 0)
            {
                rt.Say("정신 지배: 조종할 수 있는 하수인이 없습니다. ([[정예]] 제외)");
                return true;
            }
            Card host = pool.Count == 1 ? pool[0] : rt.PickCharacter("정신 지배 — 조종할 하수인", pool);
            if (host == null) return true;
            // 장착 카드는 그 하수인에게 그대로 남는다(원작 FAQ).
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            g.W63ConvertMinionToAlly(host);
            rt.Refresh();
            return true;
        }
    }

    /// <summary>34009 정신 지배 — 플레이 제한.</summary>
    [CardHandler("34009", Trigger = CardTrigger.PlayBlock)]
    public sealed class MindControlBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            bool any = rt.Game.Minions.Any(m => m.Def != null && !rt.HasTrait(m, "Elite"));
            return any ? null : "정신 지배: 조종할 수 있는 하수인이 없습니다. ([[정예]] 제외)";
        }
    }

    /// <summary>34010 염동 공격 — 피해 7 (해방이면 +2 · 압살).</summary>
    [CardHandler("34010", Trigger = CardTrigger.Event)]
    public sealed class TelekineticAttackHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            bool unleashed = g.W63Unleashed;
            int dmg = unleashed ? 9 : 7;
            Card t = rt.PickEnemy(card.Name + " — 피해 " + dmg, true, true, false);
            if (t == null) return;
            rt.Say($"{card.Name}: {t.Name}에게 피해 {dmg}점" + (unleashed ? " (해방 · 압살)" : ""));
            rt.Animate(AnimKind.HeroStrike, t.Uid, dmg.ToString());
            rt.StrikeAndRetaliate(rt.Identity, t, dmg, card.Name, unleashed, unleashed);   // 웨이브6 재검사(34) — 해방이면 압살
            rt.Refresh();
        }
    }

    /// <summary>34011 사이킥 블래스트 — 빌런에게 피해 4, 해방이면 교전 중인 각 하수인에게 4.</summary>
    [CardHandler("34011", Trigger = CardTrigger.Event)]
    public sealed class PsychicBlastHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.Villain != null && rt.EnemiesContain(g.Villain))
            {
                rt.Say($"{card.Name}: 빌런에게 피해 4점");
                rt.Animate(AnimKind.HeroStrike, g.Villain.Uid, "4");
                rt.DealDamage(g.Villain, 4, card.Name, true);
            }
            if (rt.GameEnded || !g.W63Unleashed) { rt.Refresh(); return; }
            foreach (Card m in g.Minions.Where(x => x.EngagedWith == rt.Active).ToList())
            {
                if (rt.GameEnded) break;
                if (!rt.EnemiesContain(m)) continue;
                rt.Say($"{card.Name}: {m.Name}에게 피해 4점 (해방)");
                rt.DealDamage(m, 4, card.Name, true);
            }
            rt.Refresh();
        }
    }

    /// <summary>34012 텔레파시 속임수 — 위협 4 제거, 해방이면 적 하나를 기절·혼란.</summary>
    [CardHandler("34012", Trigger = CardTrigger.Event)]
    public sealed class TelepathicTrickeryHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card s = rt.PickSchemeForThreatRemoval(4);
            if (s != null)
            {
                rt.Say($"{card.Name}: '{s.Name}'에서 위협 4 제거");
                rt.RemoveThreat(s, 4, card.Name, true);
            }
            if (rt.GameEnded || !g.W63Unleashed) { rt.Refresh(); return; }
            Card t = rt.PickEnemy(card.Name + " — 기절·혼란", true, true, true);
            if (t == null) { rt.Refresh(); return; }
            rt.AddStatus(t, Status.Stunned, "기절");
            rt.AddStatus(t, Status.Confused, "혼란");
            rt.Say($"{card.Name}: {t.Name}을(를) 기절시키고 혼란시킵니다. (해방)");
            rt.Refresh();
        }
    }

    /// <summary>34013 피닉스 — 카운터 1 제거 후 준비, 또는 카운터 2.</summary>
    [CardHandler("34013", Trigger = CardTrigger.Event)]
    public sealed class PhoenixFirebirdHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            bool canRemove = g.W63ForceFront != null && g.W63ForceFront.Counters > 0;
            var p = new ChoicePrompt { Title = card.Name, PreviewCode = "34013", Cancelable = false };
            p.Add("피닉스 포스에서 파워 카운터 1개를 제거 → 피닉스를 준비시킨다", null, null, canRemove);
            p.Add("피닉스 포스에 파워 카운터 2개를 놓는다", null, null, g.W63ForceFront != null);
            int i = rt.Choose(p);
            if (i == 0)
            {
                g.W63RemovePower(1);
                rt.TryReady(rt.Identity, card.Name);
                rt.Say($"{card.Name}: 피닉스를 준비시킵니다.");
            }
            else g.W63PlacePower(2);
            rt.Refresh();
        }
    }

    /// <summary>34018 뮤턴트 평화유지군 — 히어로와 [[엑스맨]] 동료를 소진해 합계 저지만큼 위협 제거.</summary>
    [CardHandler("34018", Trigger = CardTrigger.Event)]
    public sealed class MutantPeacekeepersHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            // 웨이브6 재검사(34) — 히어로 소진은 화살표 비용이라 이미 소진됐으면 해결할 수 없다.
            if (g.Identity == null || g.Identity.Exhausted)
            {
                rt.Say("뮤턴트 평화유지군: 히어로가 이미 소진되어 소진 비용을 낼 수 없습니다.");
                return;
            }
            var allies = rt.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.Exhausted &&
                                            rt.HasTrait(c, "X-Men")).ToList();
            int used = g.HeroThw;
            g.Identity.Exhausted = true;
            // "any number" — 소진할 동료를 한 명씩 고른다(전부/전무가 아니다).
            while (allies.Count > 0)
            {
                var p = new ChoicePrompt { Title = card.Name, PreviewCode = "34018", CancelLabel = "더 소진하지 않는다" };
                foreach (Card a in allies) p.Add($"{a.Name} 소진 (저지 +{g.AllyThw(a)})", a);
                int i = rt.Choose(p);
                if (i < 0 || i >= p.Options.Count) break;
                Card pick = p.Options[i].Tag as Card;
                if (pick == null) break;
                allies.Remove(pick);
                pick.Exhausted = true;
                used += g.AllyThw(pick);
            }
            rt.Say($"{card.Name}: 합계 저지 {used}만큼 위협을 제거합니다.");
            // 구간33 P1 — "from among schemes"는 한 번의 제거량을 나눈 것이라
            //   이벤트 위협 보정(정의에 대한 열정 등)은 전체에 1회만 붙는다.
            //   첫 덩어리 제거 뒤 보정을 잠시 거둬 나눈 덩어리마다 붙지 않게 한다.
            int savedBonus = g.EventThreatBonus;
            bool bonusApplied = false;
            int left = used;
            int guard = 0;
            while (left > 0 && guard++ < 8)
            {
                var schemes = new List<Card>();
                if (g.Threat > 0) schemes.Add(g.MainScheme);
                schemes.AddRange(g.VisibleSideSchemes().Where(x => x.Threat > 0)); // 구간11 재검수 B: 3B 중복 제외
                if (schemes.Count == 0) break;
                Card s = schemes.Count == 1 ? schemes[0] : rt.PickSchemeForThreatRemoval(Math.Min(left, 99));
                if (s == null) break;
                int maxAt = Math.Min(left, g.SchemeThreatOf(s));
                int at = maxAt;
                if (schemes.Count > 1 && maxAt > 1)
                {
                    // "from among schemes" — 음모마다 제거량을 나눌 수 있다.
                    var pa = new ChoicePrompt { Title = card.Name, PreviewCode = "34018", Cancelable = false };
                    for (int n = 1; n <= maxAt; n++) pa.Add($"'{s.Name}'에서 위협 {n} 제거");
                    int ai = rt.Choose(pa);
                    if (ai >= 0 && ai < maxAt) at = ai + 1;
                }
                if (at <= 0) break;
                rt.RemoveThreat(s, at, card.Name, true);
                if (!bonusApplied) { bonusApplied = true; g.EventThreatBonus = 0; }
                left -= at;
                if (rt.GameEnded) break;
            }
            g.EventThreatBonus = savedBonus;
            rt.Refresh();
        }
    }

    /// <summary>34019 신속한 응징 — 빌런이 암약한 뒤 빌런에게 피해 4.</summary>
    [CardHandler("34019", Trigger = CardTrigger.Event)]
    public sealed class SwiftRetributionHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            if (g.Villain == null) return;
            rt.Say($"{card.Name}: 빌런이 암약합니다.");
            g.VillainScheming(card.Name);
            if (rt.GameEnded) return;
            // 구간33 E2 — (attack)이라 경호 하수인·캉에 대한 두려움(11049)·미스티크가
            //   빌런 공격을 막는다(재판 15014와 동일, 암약 해결 뒤 상태로 판정).
            if (g.Villain != null && g.GuardMinionInPlay)
                rt.Say($"{card.Name}: 경호 하수인이 있어 빌런을 공격할 수 없습니다.");
            else if (g.Villain != null && g.AllPlay.Any(c => c.Def != null && c.Def.Code == "11049"))
                rt.Say($"{card.Name}: 캉에 대한 두려움 때문에 빌런을 공격할 수 없습니다.");
            else if (g.Villain != null && g.W6MystiqueBlocksVillain)
                rt.Say($"{card.Name}: 미스티크 때문에 빌런을 공격할 수 없습니다.");
            else if (rt.EnemiesContain(g.Villain))
            {
                rt.Say($"{card.Name}: {g.Villain.Name}에게 피해 4점");
                rt.Animate(AnimKind.HeroStrike, g.Villain.Uid, "4");
                rt.StrikeAndRetaliate(rt.Identity, g.Villain, 4, card.Name, false);
            }
            rt.Refresh();
        }
    }

    /// <summary>34022 세레브로 — 일상 행동: 덱 맨 위 5장(또는 덱 전체)에서 [[엑스맨]] 동료를 찾아 손에.</summary>
    [CardHandler("34022", Trigger = CardTrigger.Activate)]
    public sealed class CerebroHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(card)) { rt.Say("세레브로: 본문이 무효라 발동할 수 없습니다."); rt.Sound(SoundKind.Deny); return; }
            if (g.Form != Form.AlterEgo)
            {
                rt.Say("세레브로: 일상 형태에서만 발동할 수 있습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            if (card.Exhausted)
            {
                rt.Say("세레브로가 이미 소진되었습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            bool psionic = (rt.Identity != null && rt.HasTrait(rt.Identity, "Psionic")) ||
                           rt.Play.Any(c => c.Def != null && c.Def.Kind == CardType.Ally && rt.HasTrait(c, "Psionic"));
            card.Exhausted = true;
            // v3.13.10 — 탐색은 플레이어가 직접: 본 장면을 보여 주고 [[엑스맨]] 동료만 고르게 한다.
            Card found = null;
            if (psionic)
            {
                // 덱 전체 탐색 — 덱이 비어 있으면 버린 더미를 섞어 새 덱을 만든 뒤 찾는다.
                if (rt.Deck.Count == 0) g.RefillPlayerDeckIfEmpty();
                // 후보([[엑스맨]] 동료)만 보여 주고 고른다.
                var pool = rt.Deck.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && rt.HasTrait(c, "X-Men")).ToList();
                if (pool.Count > 0)
                {
                    var p = new ChoicePrompt { Title = "세레브로", PreviewCode = "34022", CancelLabel = "넘어간다" };
                    foreach (Card c in pool) p.Add(c.Name, c);
                    int idx = g.Choose(p);
                    if (idx >= 0 && idx < p.Options.Count) found = p.Options[idx].Tag as Card;
                }
            }
            else
            {
                // 덱 맨 위 5장 — 5장을 모두 보여 주고 동료만 고를 수 있다(나머지는 덱에 섞는다).
                found = g.SearchTopFor(card, 5, d => d != null && d.Kind == CardType.Ally && g.HasTrait(d, "X-Men"));
            }
            if (found == null)
            {
                rt.Say("세레브로: [[엑스맨]] 동료를 찾지 못했습니다. (덱을 섞습니다)");
                g.Shuffle(rt.Deck);
                rt.Refresh();
                return;
            }
            rt.Deck.Remove(found);
            g.ResetCard(found);
            found.Zone = Zone.Hand;
            rt.Hand.Add(found);
            g.Shuffle(rt.Deck);
            rt.Say($"세레브로: '{found.Name}'을(를) 찾아 손에 넣습니다." + (psionic ? " (사이오닉 — 덱 전체)" : ""));
            rt.Refresh();
        }
    }

    /// <summary>34029 다크 피닉스 — 공개될 때 세계를 삼키다를 찾아 공개한다.</summary>
    [CardHandler("34029", Trigger = CardTrigger.MinionEnter)]
    public sealed class DarkPhoenixEnterHandler : IMinionEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card minion) { }

        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            if (!rt.IsRevealed) return;   // v3.15.8 — When Revealed 전용: 찾아서 놓기(put into play)에는 발동하지 않는다
            rt.Say("다크 피닉스: 세계를 삼키다를 찾아 공개합니다.");
            rt.Game.W63RevealConsumeTheWorld();
        }
    }

    /// <summary>34031 불타는 분노 — 다크 피닉스가 활성화하거나 세계를 삼키다에 위협 1 + 쇄도.</summary>
    [CardHandler("34031", Trigger = CardTrigger.Treachery)]
    public sealed class FieryRageHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            rt.Game.W63FieryRage();
        }
    }

    /// <summary>34032 사이킥 강타 — 피해 3 + 혼란.</summary>
    [CardHandler("34032", Trigger = CardTrigger.Event)]
    public sealed class PsychicAssaultHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy(card.Name + " — 피해 3", true, true, false);
            if (t == null) return;
            rt.Say($"{card.Name}: {t.Name}에게 피해 3점");
            rt.Animate(AnimKind.HeroStrike, t.Uid, "3");
            rt.StrikeAndRetaliate(rt.Identity, t, 3, card.Name, false);
            if (rt.GameEnded || rt.EnemyAsSameCharacter(t) == null) { rt.Refresh(); return; }
            rt.AddStatus(t, Status.Confused, "혼란");
            rt.Say($"{card.Name}: {t.Name}을(를) 혼란시킵니다.");
            rt.Refresh();
        }
    }

    /// <summary>34034 사이킥 추가타 — 동료를 준비시키고 다음 기본 행동에 +2/+2.</summary>
    [CardHandler("34034", Trigger = CardTrigger.Event)]
    public sealed class PsychicKickerHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var pool = rt.Game.AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();   // 웨이브6 재검사(34) — "동료 하나"라 다른 플레이어 동료도 대상
            if (pool.Count == 0)
            {
                rt.Say("사이킥 추가타: 동료가 없습니다.");
                return;
            }
            Card ally = pool.Count == 1 ? pool[0] : rt.PickCharacter("사이킥 추가타", pool);
            if (ally == null) return;
            rt.TryReady(ally, card.Name);
            rt.Game.W63PsychicKicker(ally);
            rt.Refresh();
        }
    }

    /// <summary>34003 사이클롭스(동료) — 등장한 뒤 선택 반응: 파워 카운터 2개.</summary>
    [CardHandler("34003", Trigger = CardTrigger.AllyEnter)]
    public sealed class CyclopsAllyEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (ally == null || g.IsTextBlanked(ally)) return;
            PlayerState phoenix = g.Players.FirstOrDefault(pl => pl != null && !pl.Defeated &&
                pl.HeroDef != null && pl.HeroDef.Code == "34001a");
            if (phoenix == null) return;
            var p = new ChoicePrompt
            {
                Title = ally.Name,
                Message = "사이클롭스가 등장했습니다. 피닉스 포스에 파워 카운터 2개를 놓을까요?",
                PreviewCode = "34003",
                CancelLabel = "넘어간다"
            };
            p.Add("반응 사용 — 파워 카운터 2개");
            if (rt.Choose(p) != 0) return;
            using (g.As(phoenix)) g.W63PlacePower(2);
            rt.Refresh();
        }
    }

    /// <summary>34035 소울 시스터즈 — 피닉스와 스톰을 준비시키고 각각 피해 2 치료.</summary>
    [CardHandler("34035", Trigger = CardTrigger.Event)]
    public sealed class SoulSistersHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브6 재검사(34) — 피닉스·스톰 아이덴티티와 스톰 동료는 어느 플레이어 것이든 준비·치료한다.
            // 2026-12-24 — 스톰 아이덴티티(36001a)가 빠져 있던 것을 추가.
            foreach (PlayerState pl in rt.Game.PlayersInPlayerOrder())
                if (!pl.Defeated && pl.HeroDef != null &&
                    (pl.HeroDef.Code == "34001a" || pl.HeroDef.Code == "36001a") && pl.Identity != null)
                { rt.TryReady(pl.Identity, card.Name); rt.Heal(pl.Identity, 2); }
            // 구간33 E3 — 피닉스 동료(33002·49014)와 스톰 동료(34021)도 준비·치료한다.
            foreach (Card ally in rt.Game.AllPlay.Where(c => c.Def != null &&
                         (c.Def.Code == "33002" || c.Def.Code == "49014" || c.Def.Code == "34021")).ToList())
            {
                rt.TryReady(ally, card.Name);
                rt.Heal(ally, 2);
            }
            rt.Say($"{card.Name}: 피닉스와 스톰을 준비시키고 각각 피해 2점을 치료합니다.");
            rt.Refresh();
        }
    }
}
