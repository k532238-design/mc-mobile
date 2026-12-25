using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// v3.9 — 뮤턴트 제네시스 어그레션 카드.
    ///  32041 울버린 · 32042 매직 · 32043 공격 훈련 · 32044 게이트키퍼 · 32045 팀 스트라이크 · 32046 정면 승부
    ///  (32047 공격 에너지는 엔진의 결제 훅이 처리)
    /// </summary>
    public static class Wave6Aggression
    {
        /// <summary>게이트키퍼가 붙은 하수인의 체력 보정(+2)을 다시 계산한다.</summary>
        public static void RefreshGatekeeperHp(Game g, Card minion)
        {
            // 체력 보정은 재계산(W5FEnemyHpBonus)에 맡긴다 — 직접 더하면 다음 재계산이 지운다.
            if (minion == null || minion.Def == null) return;
            g.W5FRefreshEnemyHp();
        }
    }

    /// <summary>32043 공격 훈련 — [[엑스맨]] 동료에게 장착(동료당 훈련 1장). 공격 +1, 체력 +2.</summary>
    [CardHandler("32043", Trigger = CardTrigger.Attach)]
    public sealed class AttackTrainingAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            var list = g.AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                         g.HasTrait(c, "X-Men") && !Wave6Protection.HasTraining(c)).ToList();
            if (list.Count == 0)
            {
                rt.Say("공격 훈련: 장착할 수 있는 [[엑스맨]] 동료가 없습니다. (동료당 훈련 1장)");
                return true;
            }
            Card host = list.Count == 1 ? list[0] : rt.PickCharacter("공격 훈련 — 장착할 동료", list);
            if (host == null) return true;
            attachment.Owner = rt.Active;
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Say($"공격 훈련을 {host.Name}에게 장착합니다. (공격 +1, 체력 +2)");
            g.RefreshGrantedTraits();
            rt.Refresh();
            return true;
        }
    }

    /// <summary>32043 공격 훈련 — 붙일 동료가 없으면 막는다.</summary>
    [CardHandler("32043", Trigger = CardTrigger.PlayBlock)]
    public sealed class AttackTrainingBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            bool any = g.AllPlay.Any(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                       g.HasTrait(c, "X-Men") && !Wave6Protection.HasTraining(c));
            return any ? null : "공격 훈련: 장착할 수 있는 [[엑스맨]] 동료가 없습니다. (동료당 훈련 1장)";
        }
    }

    /// <summary>32044 게이트키퍼 — 하수인에게 장착: 체력 +2, 순찰을 얻는다.</summary>
    [CardHandler("32044", Trigger = CardTrigger.Attach)]
    public sealed class GatekeeperAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            // 웨이브6 검수 A — 원문에 "하수인마다 최대 1장"이 없어 같은 하수인에게 여러 장 붙일 수 있다.
            var list = g.Minions.Where(m => m.Def != null).ToList();
            if (list.Count == 0)
            {
                rt.Say("게이트키퍼: 장착할 수 있는 하수인이 없습니다.");
                return true;
            }
            Card host = list.Count == 1 ? list[0] : rt.PickCharacter("게이트키퍼 — 장착할 하수인", list);
            if (host == null) return true;
            attachment.Owner = rt.Active;
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            Wave6Aggression.RefreshGatekeeperHp(g, host);
            rt.Say($"게이트키퍼가 {host.Name}에게 장착됩니다. (체력 +2, 순찰)");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>32044 게이트키퍼 — 장착할 하수인이 없으면 플레이 전에 막는다.</summary>
    [CardHandler("32044", Trigger = CardTrigger.PlayBlock)]
    public sealed class GatekeeperBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return rt.Game.Minions.Count > 0 ? null : "게이트키퍼: 장착할 수 있는 하수인이 없습니다.";
        }
    }

    /// <summary>32044 게이트키퍼 — 장착된 하수인이 격파될 때 메인 음모 위협 4 제거.</summary>
    [CardHandler("32044", Trigger = CardTrigger.MinionDefeat)]
    public sealed class GatekeeperDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion)
        {
            Game g = rt.Game;
            // 실제 격파 처리는 Game.DefeatMinion → W6OnMinionDefeated 가 장착물 정리 전에 한다
            // (이 핸들러는 하수인 코드로 디스패치되지 않는다 — 웨이브6 검수 A).
            if (minion == null) return;
            int n = minion.Attachments.Count(a => a.Def != null && a.Def.Code == "32044" && !g.IsTextBlanked(a));
            if (n == 0 || g.MainScheme == null) return;
            rt.Say($"게이트키퍼: 하수인이 격파되어 메인 음모에서 위협 {4 * n}를 제거합니다.");
            g.RemoveThreat(g.MainScheme, 4 * n, "게이트키퍼", ThreatRemovalSource.Direct);
            rt.Refresh();
        }
    }

    /// <summary>32042 매직 — 손에서 플레이한 뒤 [mental]을 내고 [[정예]]가 아닌 하수인을 조우 덱에 섞는다.</summary>
    [CardHandler("32042", Trigger = CardTrigger.AllyEnter)]
    public sealed class MagikEnterHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("매직", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            // 웨이브6 검수 A — "손에서 플레이한 뒤"라 놓기(뮤턴트 수호자들 등)로는 발동하지 않는다.
            if (!g.AllyEnteringFromHand || g.IsTextBlanked(ally)) return;
            // 대상은 [[엑스맨]] 히어로와 교전 중인, [[정예]]가 아닌 하수인이다.
            var list = g.Minions.Where(m => m.Def != null && !g.HasTrait(m, "Elite") &&
                                            m.EngagedWith != null && !m.EngagedWith.Defeated &&
                                            m.EngagedWith.Form == Form.Hero &&
                                            m.EngagedWith.Identity != null &&
                                            g.HasTrait(m.EngagedWith.Identity, "X-Men")).ToList();
            if (list.Count == 0)
            {
                rt.Say("매직: 조우 덱에 섞을 하수인이 없습니다.");
                return;
            }
            var mental = g.BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            if (mental.Count == 0)
            {
                rt.Say("매직: [mental] 자원이 없습니다.");
                return;
            }
            var p = new ChoicePrompt
            {
                Title = "매직",
                Message = "[mental] 자원 1개를 소비해 [[정예]]가 아닌 하수인 1장을 조우 덱에 섞어 넣을까요?",
                PreviewCode = "32042",
                CancelLabel = "넘어간다"
            };
            p.Add("소비하고 섞어 넣는다");
            if (rt.Choose(p) != 0) return;
            Card target = list.Count == 1 ? list[0] : rt.PickCharacter("매직 — 섞어 넣을 하수인", list);
            if (target == null) return;
            var req = new PaymentRequest
            {
                Title = "매직", CardKo = "매직",
                Message = "[mental] 자원 1개를 소비합니다.", Cost = 1, RequireMix = "m"
            };
            req.Options.AddRange(mental);
            PaymentResult pay = g.Ui.Pay(req);
            if (pay == null || pay.Cancelled) return;
            g.ApplyPayment(pay, 1);
            if (g.W65PsionicShieldSave(target)) { rt.Refresh(); return; }   // 항목10 — 섞기 대신 치료(비용은 소모됨)
            g.Minions.Remove(target);
            // 붙어 있던 플레이어 업그레이드는 소유자 버린 더미로, 조우 장착물은 조우 버린 더미로 간다.
            foreach (Card a in target.Attachments.ToList())
            {
                a.Host = null;
                if (a.Def != null && a.Def.Faction == Faction.Encounter) { g.ResetCard(a); g.ToEncounterDiscard(a); }
                else { PlayerState ao = a.Owner ?? rt.Active; g.ResetCard(a); a.Zone = Zone.Discard; ao.Discard.Add(a); }
            }
            target.EngagedWith = null;
            g.ResetCard(target);
            target.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(target);
            g.Shuffle(g.EncounterDeck);
            rt.Say($"매직: {Josa.Eul(target.Name)} 조우 덱에 섞어 넣습니다.");
            rt.Refresh();
        }
    }

    /// <summary>32045 팀 스트라이크 — 히어로 소진이 비용이라 히어로가 소진 상태면 낼 수 없다.</summary>
    [CardHandler("32045", Trigger = CardTrigger.PlayBlock)]
    public sealed class TeamStrikeBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.Identity != null && g.Identity.Exhausted)
                return "팀 스트라이크: 히어로를 소진해야 하므로 히어로가 준비 상태여야 합니다.";
            return null;
        }
    }

    /// <summary>32045 팀 스트라이크 — 히어로와 [[엑스맨]] 동료를 소진해 공격력 합계만큼 피해를 나눈다.</summary>
    [CardHandler("32045", Trigger = CardTrigger.Event)]
    public sealed class TeamStrikeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            var allies = g.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                           g.HasTrait(c, "X-Men") && !c.Exhausted).ToList();
            int total = 0;
            if (g.Identity != null && !g.Identity.Exhausted)
            {
                g.Identity.Exhausted = true;
                total += g.HeroAtk;
                rt.Say($"팀 스트라이크: 히어로 소진 (공격 {g.HeroAtk})");
            }
            foreach (Card a in allies)
            {
                var p = new ChoicePrompt
                {
                    Title = "팀 스트라이크",
                    Message = $"{Josa.Eul(a.Name)} 소진할까요? (합계 {total})",
                    PreviewCode = "32045",
                    CancelLabel = "그만 소진한다"
                };
                p.Add($"소진한다 (공격 {g.AllyAtk(a)})");
                if (rt.Choose(p) != 0) break;
                a.Exhausted = true;
                total += g.AllyAtk(a);
                rt.Say($"팀 스트라이크: {a.Name} 소진 (합계 {total})");
                if (g.GameEnded) break;
            }
            // 공격 에너지(32047)의 +1은 나눠 주는 총량에 한 번만 더한다(대상마다 더하지 않는다).
            // 구간53 — 공격 에너지는 전용 대기값에서 한 번만 총량에 넣고 비운다.
            if (g.EventDamageBonus > 0) { total += g.EventDamageBonus; g.EventDamageBonus = 0; }
            if (g.AttackEnergyBonusPending > 0) { total += g.AttackEnergyBonusPending; g.AttackEnergyBonusPending = 0; }
            if (total <= 0)
            {
                rt.Say("팀 스트라이크: 소진한 캐릭터가 없어 피해를 주지 않습니다.");
                return;
            }
            rt.Say($"팀 스트라이크: 적들에게 피해 {total}점을 나누어 줍니다.");
            int left = total;
            int guard = 0;
            while (left > 0 && guard++ < 20 && !g.GameEnded)
            {
                Card t = rt.PickEnemy($"팀 스트라이크 — 남은 피해 {left}", true, true, false);
                if (t == null) break;
                int amount = left;
                if (left > 1)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "팀 스트라이크",
                        Message = $"'{t.Name}'에게 줄 피해를 고르세요. (남은 피해 {left})",
                        CancelLabel = "그만 나눈다"
                    };
                    for (int n = 1; n <= left; n++) p.Add("피해 " + n, n);
                    int i = rt.Choose(p);
                    if (i < 0) break;
                    amount = (int)p.Options[i].Tag;
                }
                rt.Say($"팀 스트라이크: {t.Name}에게 피해 {amount}");
                rt.Animate(AnimKind.HeroStrike, t.Uid, amount.ToString());
                g.StrikeAndRetaliate(g.Identity, t, amount, card.Name, false);
                left -= amount;
            }
            rt.Refresh();
        }
    }

    /// <summary>32046 정면 승부 — 적 하나를 골라 그 적이 나를 공격하게 하고, 그 적에게 피해 5.</summary>
    [CardHandler("32046", Trigger = CardTrigger.Event)]
    public sealed class ToeToToeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            Card t = rt.PickEnemy(card.Name + " — 대상", true, true, false);   // 공격 이벤트라 경호에 막힌다
            if (t == null) return;
            rt.Say($"{card.Name}: {Josa.Iga(t.Name)} 당신을 공격합니다.");
            if (t == g.Villain) g.VillainAttacks(card.Name);
            // 소진된 하수인도 카드 효과 공격은 한다(2026-12-24 결정).
            else if (g.Minions.Contains(t)) g.MinionAttack(t, false, false, 0, true);
            if (g.GameEnded) return;
            // 공격 중 단계가 넘어갔으면 같은 캐릭터인 새 단계에게 피해 5를 준다.
            t = rt.EnemyAsSameCharacter(t);
            if (t != null)
            {
                rt.Say($"{card.Name}: {t.Name}에게 피해 5점");
                rt.Animate(AnimKind.HeroStrike, t.Uid, "5");
                g.StrikeAndRetaliate(g.Identity, t, 5, card.Name, true);
            }
            rt.Refresh();
        }
    }
}
