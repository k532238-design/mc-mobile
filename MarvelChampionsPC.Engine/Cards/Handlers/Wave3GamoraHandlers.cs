using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>v2.8 (Wave 3 3/3) — 가모라 영웅 팩(18001~18032) 카드 효과.</summary>
    // ══════════════════════════════════════════════════════════════ 이벤트

    /// <summary>18006 — 결정타: 피해 4 (이번 턴에 저지 이벤트를 플레이했다면 7).</summary>
    [CardHandler("18006", Trigger = CardTrigger.Event)]
    public sealed class GamEvent_18006 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("결정타는 히어로 형태에서만 사용할 수 있습니다."); return; }
            int amount = rt.Game.ThwartEventPlayedThisTurn ? 7 : 4;
            Card t = rt.PickEnemy("결정타");
            if (t == null) return;
            rt.Animate(AnimKind.HeroStrike, t.Uid, amount.ToString());
            rt.Pause(220);
            rt.Say(rt.Game.ThwartEventPlayedThisTurn
                ? "결정타: 이번 턴 저지 이벤트를 플레이 → 피해 7"
                : "결정타: 피해 4");
            rt.StrikeAndRetaliate(rt.Identity, t, amount, "결정타", true);
        }
    }

    /// <summary>18007 — 앞으로 나아가기: 위협 3 (이번 턴에 공격 이벤트를 플레이했다면 5).</summary>
    [CardHandler("18007", Trigger = CardTrigger.Event)]
    public sealed class GamEvent_18007 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("앞으로 나아가기는 히어로 형태에서만 사용할 수 있습니다."); return; }
            int amount = rt.Game.AttackEventPlayedThisTurn ? 5 : 3;
            Card sch = rt.PickSchemeForThreatRemoval(amount, true); // 구간17 E2 (thwart) 순찰 필터
            if (sch == null) return;
            rt.Say(rt.Game.AttackEventPlayedThisTurn
                ? "앞으로 나아가기: 이번 턴 공격 이벤트를 플레이 → 위협 5 제거"
                : $"앞으로 나아가기: 위협 {amount} 제거");
            rt.RemoveThreat(sch, amount, "앞으로 나아가기", true);
        }
    }

    /// <summary>18012 — 강타: 피해 3, 이번 라운드 첫 카드라면 손으로.</summary>
    [CardHandler("18012", Trigger = CardTrigger.Event)]
    public sealed class GamEvent_18012 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("강타는 히어로 형태에서만 사용할 수 있습니다."); return; }
            Card t = rt.PickEnemy("강타");
            if (t != null)
            {
                rt.Animate(AnimKind.HeroStrike, t.Uid, "3");
                rt.Pause(220);
                rt.StrikeAndRetaliate(rt.Identity, t, 3, "강타", false);
            }
            if (rt.Game.CardsPlayedThisRound == 1 && rt.Discard.Contains(card))
            {
                rt.Discard.Remove(card);
                rt.Game.ResetCard(card);
                card.Zone = Zone.Hand;
                rt.EnterHand(card);
                rt.Say("강타: 이번 라운드 첫 카드 → 손으로 되돌립니다.");
            }
        }
    }

    /// <summary>18016 — 가로막기: 메인 음모 위협 3, 이번 라운드 첫 카드라면 손으로.</summary>
    [CardHandler("18016", Trigger = CardTrigger.Event)]
    public sealed class GamEvent_18016 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("가로막기는 히어로 형태에서만 사용할 수 있습니다."); return; }
            // 구간17 E2 — (thwart)라 순찰 하수인과 교전 중이면 메인 음모를 저지할 수 없다.
            if (rt.Threat > 0 && !rt.Game.PatrolBlocksMainAgainstActive())
            {
                rt.Say("가로막기: 메인 음모에서 위협 3 제거");
                rt.RemoveThreat(rt.MainScheme, 3, "가로막기", true);
            }
            if (rt.Game.CardsPlayedThisRound == 1 && rt.Discard.Contains(card))
            {
                rt.Discard.Remove(card);
                rt.Game.ResetCard(card);
                card.Zone = Zone.Hand;
                rt.EnterHand(card);
                rt.Say("가로막기: 이번 라운드 첫 카드 → 손으로 되돌립니다.");
            }
        }
    }

    /// <summary>18029 — 결정적 순간: 빌런에게 피해 2 (메인 음모에 위협이 없으면 5).</summary>
    [CardHandler("18029", Trigger = CardTrigger.Event)]
    public sealed class GamEvent_18029 : IEventCardHandler, IPlayBlockHandler
    {
        // 구간17 재검수 A6 — (attack)이라 경호 하수인과 교전 중이면 비용을 내기 전에 막는다.
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.GuardMinionInPlay ? "결정적 순간은 경호 하수인이 있어 빌런을 공격할 수 없습니다." : null;
        }

        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (rt.Game.GuardMinionInPlay) { rt.Say("결정적 순간: 경호 하수인이 있어 빌런을 공격할 수 없습니다."); return; }
            Card target = rt.Game.PickVillainForEffect("결정적 순간 — 대상 빌런"); if (target == null) return; // 구간17 A6
            int amount = rt.Threat <= 0 ? 5 : 2;
            rt.Animate(AnimKind.HeroStrike, target.Uid, amount.ToString());
            rt.Pause(220);
            rt.Say(rt.Threat <= 0
                ? "결정적 순간: 메인 음모에 위협이 없어 피해 5"
                : "결정적 순간: 피해 2");
            rt.StrikeAndRetaliate(rt.Identity, target, amount, "결정적 순간", true);
        }
    }

    /// <summary>18013 — 공격 계획: 덱 맨 위 4장(일상 7장)에서 공격 이벤트 1장을 손으로.
    /// 웨이브3 확인 필요 6 — 탐색은 못 찾을 수 있어 자발적 탐색 실패 선택 현행 유지.</summary>
    [CardHandler("18013", Trigger = CardTrigger.Event)]
    public sealed class GamEvent_18013 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            int n = rt.Form == Form.AlterEgo ? 7 : 4;
            // v3.15.11 — 원작 '탐색'은 찾은 카드만 빼고 나머지는 덱으로 되돌려 섞는다(버리지 않는다).
            Card taken = rt.Game.SearchTopFor(card, n, d => d.Kind == CardType.Event && Game.TraitsContain(d.Traits ?? "", "Attack"));
            if (taken != null)
            {
                taken.Zone = Zone.Hand;
                rt.EnterHand(taken);
                rt.Say($"공격 계획: {Josa.QEul(taken.Name)} 손에 넣습니다.");
            }
            else rt.Say("공격 계획: 공격 이벤트를 찾지 못했습니다.");
        }
    }

    // ══════════════════════════════════════════════════════════════ 발동 · 자원

    /// <summary>18008 — 단련실: 소진 → 버린 더미 맨 아래의 공격/저지 이벤트를 손으로, 가모라 피해 1 치료.</summary>
    [CardHandler("18008", Trigger = CardTrigger.Activate)]
    public sealed class GamActivate_18008 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("단련실은 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            if (rt.Form != Form.AlterEgo) { rt.Say("단련실은 일상 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            Card found = null;
            // v3.15.11 — '가장 아래(가장 먼저 버린)' 이벤트를 찾는다(버린 더미는 index 0 이 가장 오래된 카드).
            for (int i = 0; i < rt.Discard.Count; i++)
            {
                Card c = rt.Discard[i];
                if (c.Def.Kind == CardType.Event && (Wave3HeroUtil.Traits(c, "Attack") || Wave3HeroUtil.Traits(c, "Thwart")))
                { found = c; rt.Discard.RemoveAt(i); break; }
            }
            card.Exhausted = true;
            if (found != null)
            {
                found.Zone = Zone.Hand;
                rt.EnterHand(found);
                rt.Say($"단련실: {Josa.QEul(found.Name)} 손으로 되돌립니다.");
            }
            else rt.Say("단련실: 버린 더미에 공격/저지 이벤트가 없습니다.");
            // 웨이브3 재검사 — 원문은 조종자가 아니라 가모라의 피해를 치료한다.
            PlayerState gamora = rt.Game.Players.FirstOrDefault(pl => pl.HeroDef != null && pl.HeroDef.Code == "18001a");
            Card healTarget = gamora != null ? gamora.Identity : rt.Identity;
            if (healTarget != null && healTarget.Damage > 0) rt.Heal(healTarget, 1);
        }
    }

    /// <summary>18009 — 날카로운 본능: 소진 → 공격/저지 이벤트를 위해 만능 1.</summary>
    [CardHandler("18009", Trigger = CardTrigger.Resource)]
    public sealed class GamResource_18009 : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (card.Exhausted || playing == null || rt.Game.IsTextBlanked(card)) return false;
            if (playing.Def.Kind != CardType.Event) return false;
            if (!Wave3HeroUtil.Traits(playing, "Attack") && !Wave3HeroUtil.Traits(playing, "Thwart")) return false;
            opts.Add(new ResourceOption
            {
                Id = "upg:" + card.Uid,
                Label = card.Name + " (만능 1, 공격/저지 이벤트)",
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
            return true;
        }
    }

    /// <summary>18032 — 향상된 반사신경: 소진 + 에너지 카운터 → 에너지 자원.</summary>
    [CardHandler("18032", Trigger = CardTrigger.Resource)]
    public sealed class GamResource_18032 : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            // 웨이브3 재검사 — Hero Resource라 히어로 형태에서만, 본문 무효면 불가.
            if (card.Exhausted || card.Counters <= 0 || rt.Form != Form.Hero || rt.Game.IsTextBlanked(card)) return false;
            opts.Add(new ResourceOption
            {
                Id = "upg:" + card.Uid,
                Label = card.Name + $" (에너지 1, 카운터 {card.Counters})",
                Type = "energy",
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
            return true;
        }
    }

    // ══════════════════════════════════════════════════════════════ 동료 · 장착

    /// <summary>18002 — 네뷸라: 덱에서 공격/저지 이벤트 1장을 찾아 손으로, 덱 섞기.</summary>
    [CardHandler("18002", Trigger = CardTrigger.AllyEnter)]
    public sealed class GamAlly_18002 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // 웨이브3 재검사 — 선택 반응(Response)이라 쓸지 묻고, 탐색 대상은 플레이어가 고른다.
            var candidates = rt.Deck.Where(c => c.Def.Kind == CardType.Event &&
                (Wave3HeroUtil.Traits(c, "Attack") || Wave3HeroUtil.Traits(c, "Thwart"))).ToList();
            var p = new ChoicePrompt
            {
                Title = "네뷸라",
                Message = "덱에서 공격/저지 이벤트 1장을 찾아 손에 넣을까요?",
                PreviewCode = "18002",
                CancelLabel = "넘어간다"
            };
            p.Add("반응 사용 — 이벤트 탐색");
            p.Add("넘어간다");
            if (rt.Choose(p) != 0) return;
            Card found = candidates.Count == 0 ? null : Wave3HeroUtil.ChooseFrom(rt, "네뷸라 — 가져올 이벤트", candidates);
            if (found != null)
            {
                rt.Deck.Remove(found);
                found.Zone = Zone.Hand;
                rt.EnterHand(found);
                rt.Say($"네뷸라: {Josa.QEul(found.Name)} 덱에서 찾아 손에 넣습니다.");
            }
            else rt.Say("네뷸라: 덱에 공격/저지 이벤트가 없습니다.");
            rt.Game.Shuffle(rt.Deck);
        }
    }

    /// <summary>18011·25015 — 안젤라: 조우 덱 맨 위 10장에서 하수인을 골라 교전 상태로. 못 찾으면 안젤라를 버린다.
    /// 웨이브3 확인 필요 7 — 격발된 강제 반응은 출처가 떠난 뒤에도 해결되는 현행 유지.</summary>
    [CardHandler("18011", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("25015", Trigger = CardTrigger.AllyEnter)]   // v3.13.10 — 발키리 팩 재판(같은 카드)도 같은 효과
    public sealed class GamAlly_18011 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("안젤라", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; }, forced: true)) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            // 정리1C 근사16 — 맨 위 10장 탐색(search the top 10)도 보기와 같은 자리다.
            //   모자라도 버린 더미를 재섞어 채워 마저 탐색하지 않는다(있는 만큼만).
            var revealed = rt.Game.TakeTopEncounterCards(10);
            // v3.13.10 — 탐색은 플레이어가 직접: 10장을 보여 주고 하수인만 고를 수 있다(강제 반응이라 건너뛸 수 없다).
            Card minion = null;
            if (revealed.Any(c => c.Def != null && c.Def.Kind == CardType.Minion))
            {
                var p = new ChoicePrompt { Title = "안젤라 — 강제 반응!", PreviewCode = ally.Def.Code, SourceName = "안젤라", Cancelable = false };
                foreach (Card c in revealed) p.Add(c.Name, c, null, c.Def != null && c.Def.Kind == CardType.Minion);
                int idx = rt.Choose(p);
                if (idx >= 0 && idx < p.Options.Count) minion = p.Options[idx].Tag as Card;
                // 2026-12-26 — 강제 반응이라 취소 누수·비활성 선택이 돌아와도
                // 첫 하수인을 고른다(안젤라가 버려지는 쪽으로 떨어지지 않게).
                if (minion == null || minion.Def == null || minion.Def.Kind != CardType.Minion)
                    minion = revealed.First(c => c.Def != null && c.Def.Kind == CardType.Minion);
            }
            else if (revealed.Count > 0)
            {
                rt.Game.Ui.RevealTaken(revealed, $"안젤라 — 조우 덱 맨 위 {revealed.Count}장에 하수인 없음 → 안젤라를 버립니다 (본 카드는 덱에 섞어 넣음)");
            }
            foreach (Card c in revealed)
            {
                if (c == minion) continue;
                // v3.13.10 — 탐색(search)에서 찾지 않은 카드는 버리는 게 아니라 보던 덱에 섞어 넣는다(v3.12.1 재정).
                c.Zone = Zone.EncounterDeck;
                rt.Game.EncounterDeck.Add(c);
            }
            rt.Game.Shuffle(rt.Game.EncounterDeck);
            if (minion != null)
            {
                rt.Say($"안젤라: {Josa.QEul(minion.Name)} 찾아 교전 상태로 놓습니다.");
                rt.Game.PutMinion(minion, false);   // v3.15.8 — put into play
                // 웨이브3 재검사 — 고유 중복 등으로 실제로 놓지 못했으면 안젤라도 버린다.
                if (!rt.Game.Minions.Contains(minion))
                {
                    rt.Say("안젤라: 하수인을 플레이에 놓지 못해 안젤라를 버립니다.");
                    rt.DiscardFromPlay(ally, "안젤라");
                }
            }
            else
            {
                rt.Say("안젤라: 하수인을 찾지 못해 안젤라를 버립니다.");
                rt.DiscardFromPlay(ally, "안젤라");
            }
        }
    }

    /// <summary>18030 — 통신 이식 장치: 가디언 동료에게 장착.</summary>
    [CardHandler("18030", Trigger = CardTrigger.Attach)]
    public sealed class GamAttach_18030 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            var list = rt.Game.AllPlay.Where(c => c.Def.Kind == CardType.Ally && rt.HasTrait(c, "Guardian")
                && !c.Attachments.Any(a => a.Def.Code == "18030")).ToList();
            if (list.Count == 0) return false;
            Card host = Wave3HeroUtil.ChooseFrom(rt, "통신 이식 장치 — 가디언 동료", list);
            if (host == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Game.RefreshGrantedTraits();
            rt.Say($"통신 이식 장치: {host.Name}에게 장착 (저지 +1, 최대 체력 +1)");
            return true;
        }
    }

    /// <summary>18027 — 속박: 가모라에게 장착. 히어로 행동: 공격 이벤트를 버리고 피해 1 → 이 카드를 버린다.</summary>
    [CardHandler("18027", Trigger = CardTrigger.Attach)]
    public sealed class GamAttach_18027 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            // 웨이브3 재검사 — 공개한 플레이어가 아니라 가모라에게 장착한다.
            PlayerState gamora = rt.Game.Players.FirstOrDefault(pl => pl.HeroDef != null && pl.HeroDef.Code == "18001a" && !pl.Defeated);
            Card host = gamora != null ? gamora.Identity : rt.Identity;
            if (host == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Say("속박: 가모라에게 장착합니다. (가모라의 기본 본문은 없는 것으로 취급)");
            return true;
        }
    }

    [CardHandler("18027", Trigger = CardTrigger.Activate)]
    public sealed class GamActivate_18027 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            // 웨이브3 재검사 — 비용(공격 이벤트 버리기·가모라 피해 1)은 가모라 플레이어 기준이다.
            PlayerState gamora = rt.Game.Players.FirstOrDefault(pl => pl.HeroDef != null && pl.HeroDef.Code == "18001a" && !pl.Defeated);
            if (gamora == null) return;
            using (rt.Game.As(gamora))
            {
                if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("속박은 히어로 형태에서만 버릴 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
                var events = rt.Hand.Where(c => c.Def.Kind == CardType.Event && Wave3HeroUtil.Traits(c, "Attack")).ToList();
                if (events.Count == 0) { rt.Say("속박: 손에 공격 이벤트가 없습니다."); rt.Sound(SoundKind.Deny); return; }
                Card pick = Wave3HeroUtil.ChooseFrom(rt, "속박 — 버릴 공격 이벤트", events);
                if (pick == null) return;
                rt.DiscardCardFromHand(pick);
                rt.Say($"속박: {Josa.Eul(pick.Name)} 버립니다.");
                rt.DealDamage(rt.Identity, 1, "속박");
                // 피해 1은 화살표 비용 — 강인함이 막아도 지불한 것으로 인정한다
                //   (2026-12-15 오상님 결정).
                rt.DiscardFromPlay(card, "속박");
            }
        }
    }

    // ══════════════════════════════════════════════════════════════ 조우 카드

    /// <summary>18026 — 네뷸라(하수인): 등장하려 할 때 네뷸라 동료를 버린다.</summary>
    [CardHandler("18026", Trigger = CardTrigger.MinionEnter)]
    public sealed class GamMinion_18026 : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            // 웨이브3 재검사 — "the Nebula ally"라 어느 플레이어 아래 있어도 버린다.
            PlayerState owner = rt.Game.Players.FirstOrDefault(pl => pl.Play.Any(c => c.Def.Code == "18002"));
            if (owner == null) return;
            Card ally = owner.Play.First(c => c.Def.Code == "18002");
            using (rt.Game.As(owner)) rt.DiscardFromPlay(ally, "네뷸라(하수인)");
            rt.Say("네뷸라: 플레이 영역의 네뷸라 동료를 버립니다.");
        }
    }

    /// <summary>18028 — 매복: 가모라를 기절·혼란. 이미 상태면 쇄도.</summary>
    [CardHandler("18028", Trigger = CardTrigger.Treachery)]
    public sealed class GamTreachery_18028 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            // 웨이브3 재검사 — 공개한 플레이어가 아니라 가모라를 기절·혼란시킨다.
            PlayerState gamora = rt.Game.Players.FirstOrDefault(pl => pl.HeroDef != null && pl.HeroDef.Code == "18001a" && !pl.Defeated);
            Card target = gamora != null ? gamora.Identity : rt.Identity;
            if (target == null) return;
            bool already = target.Stunned || target.Confused;
            if (!target.Stunned) rt.AddStatus(target, Status.Stunned, "기절");
            if (!target.Confused) rt.AddStatus(target, Status.Confused, "혼란");
            rt.Say("매복: 가모라가 기절하고 혼란 상태가 됩니다.");
            if (already) rt.Game.Surge("매복");
        }
    }

    /// <summary>18024 — 이루지 못한 운명(의무) 두 번째 선택지: 손에서 이벤트 2장을 골라 버린다.</summary>
    [CardHandler("18024", Trigger = CardTrigger.Obligation)]
    public sealed class GamObligation_18024 : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card card)
        {
            var events = rt.Hand.Where(c => c.Def.Kind == CardType.Event).ToList();
            // 의무 통일 원칙 — 버릴 이벤트가 하나도 없으면 두 번째 선택지는 부분 해결조차
            // 불가능해 고를 수 없다. 일상 형태에서 소진할 수 있으면 첫 선택지를 강제하고,
            // 둘 다 불가능할 때만 효과 없이 버린다.
            // 웨이브3 재검사 — 이벤트 1장만으로는 "2장 버리기"를 고를 수 없다(부분 해결 불가).
            if (events.Count < 2)
            {
                // 히어로 형태에서 전환을 거부해 빠져나갈 수도 없다 — 전환이 가능하면 강제한다.
                if (rt.Form == Form.Hero && rt.Identity != null && !rt.Identity.Exhausted)
                    rt.Game.ChangeFormByEffect();
                if (rt.Form == Form.AlterEgo && rt.Identity != null && !rt.Identity.Exhausted)
                {
                    rt.Identity.Exhausted = true;
                    card.Zone = Zone.Removed;
                    rt.Say("이루지 못한 운명: 버릴 이벤트가 없어 일상을 소진해 이 카드를 게임에서 제거합니다.");
                }
                else
                {
                    card.Zone = Zone.EncounterDiscard;
                    rt.Game.EncounterDiscard.Add(card);
                    rt.Say("이루지 못한 운명: 고를 수 있는 선택지가 없어 효과 없이 버립니다.");
                }
                return;
            }
            int n = 0;
            while (n < 2 && events.Count > 0)
            {
                // 강제 버리기 — 선택 취소로 버릴 장수를 줄일 수 없다.
                Card pick = Wave3HeroUtil.ChooseFrom(rt, $"이루지 못한 운명 — 버릴 이벤트 ({n + 1}/2)", events, null, true) ?? events[0];
                events.Remove(pick);
                rt.DiscardCardFromHand(pick);
                rt.Say($"이루지 못한 운명: {Josa.Eul(pick.Name)} 버립니다.");
                n++;
            }
            card.Zone = Zone.EncounterDiscard;
            rt.Game.EncounterDiscard.Add(card);
            rt.Say("이루지 못한 운명: 이 의무 카드를 버립니다.");
        }
    }
}
