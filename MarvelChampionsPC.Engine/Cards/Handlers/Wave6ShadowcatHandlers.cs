using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// v3.9 — 섀도우캣 영웅 팩 카드 효과.
    ///  32031a 고체 상태(자원) · 32032 록히드 · 32033 키티의 방 · 32036 위상 상태와 혼란
    ///  32037 섀도우캣 서프라이즈 · 32038 위상 타격 · 32039 에어워크
    ///  32056 화이트 퀸 · 32057 헬파이어 클럽 · 32058 헬파이어 졸병 · 32059 텔레파시 구속
    /// </summary>
    public static class Wave6Shadowcat
    {
        /// <summary>[[공격]]·[[방어]] 이벤트를 낼 때 고체 상태를 자원으로 쓸 수 있게 한다.</summary>
        internal static bool IsAttackOrDefenseEvent(Card playing)
        {
            if (playing == null || playing.Def == null) return false;
            string tr = playing.Def.Traits ?? "";
            return Game.TraitsContain(tr, "Attack") || Game.TraitsContain(tr, "Defense");
        }
    }

    /// <summary>32031a 고체 상태 — 히어로 자원: 소진 → [[공격]]·[[방어]] 이벤트를 위해 [physical] 1.</summary>
    [CardHandler("32031a", Trigger = CardTrigger.Resource)]
    public sealed class SolidFormResourceHandler : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(card) || card.Exhausted || card.FaceDown) return false;
            if (g.Form != Form.Hero) return false;
            if (!Wave6Shadowcat.IsAttackOrDefenseEvent(playing)) return false;
            opts.Add(new ResourceOption
            {
                Id = "w6solid:" + card.Uid,
                Label = card.Name + " (육체 1)",
                Type = "physical",
                Value = 1,
                Card = card,
                Source = "w6solid"
            });
            return true;
        }
    }

    /// <summary>32032 록히드 — 등장 뒤: 고체 상태면 피해 2 / 위상 상태면 위협 2 제거.</summary>
    [CardHandler("32032", Trigger = CardTrigger.AllyEnter)]
    public sealed class LockheedHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("록히드", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            Game g = rt.Game;
            if (g.IsTextBlanked(ally)) return;
            // 웨이브6 검수 A — 선택 반응이라 쓸지 먼저 묻는다.
            var prompt = new ChoicePrompt
            {
                Title = "록히드",
                Message = g.W6Phased ? "위상 상태 질량 형태입니다. 음모에서 위협 2를 제거할까요?"
                    : "고체 상태 질량 형태입니다. 적 하나에게 피해 2점을 줄까요?",
                PreviewCode = "32032",
                CancelLabel = "넘어간다"
            };
            prompt.Add(g.W6Phased ? "위협 2 제거" : "피해 2");
            if (rt.Choose(prompt) != 0) return;
            if (g.W6Phased)
            {
                Card s = rt.PickSchemeForThreatRemoval(2);
                if (s != null)
                {
                    rt.Say("록히드: 위상 상태 — 음모에서 위협 2 제거");
                    rt.RemoveThreat(s, 2, "록히드", false);
                }
            }
            else if (g.W6Solid)
            {
                Card t = rt.PickEnemy("록히드 — 피해 2", true, true, true);   // 피해 효과라 경호에 막히지 않는다
                if (t != null)
                {
                    rt.Say("록히드: 고체 상태 — 적 하나에게 피해 2");
                    rt.DealDamage(t, 2, "록히드", true);
                }
            }
            rt.Refresh();
        }
    }

    /// <summary>32033 키티의 방 — 일상 행동: 소진 → 고체 상태면 피해 2 치료 / 위상 상태면 카드 1장.</summary>
    [CardHandler("32033", Trigger = CardTrigger.Activate)]
    public sealed class KittyRoomHandler : IActivateHandler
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
            if (g.W6Phased)
            {
                rt.Say("키티의 방: 위상 상태 — 카드 1장을 뽑습니다.");
                rt.Draw(1);
            }
            else
            {
                rt.Say("키티의 방: 고체 상태 — 키티 프라이드의 피해 2점을 치료합니다.");
                rt.Heal(rt.Identity, 2);
            }
            rt.Refresh();
        }
    }

    /// <summary>32036 위상 상태와 혼란 — 히어로 형태 전용, 적에게 장착(적마다 최대 1장).</summary>
    [CardHandler("32036", Trigger = CardTrigger.Attach)]
    public sealed class PhasedAndConfusedAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Form != Form.Hero)
            {
                rt.Say("위상 상태와 혼란은 히어로 형태에서만 플레이할 수 있습니다.");
                return true;
            }
            var candidates = g.Enemies.Where(c => c != null).ToList();
            candidates = candidates.Where(c => c.Def != null &&
                !c.Attachments.Any(a => a.Def != null && a.Def.Code == "32036")).ToList();
            if (candidates.Count == 0)
            {
                rt.Say("위상 상태와 혼란: 장착할 수 있는 적이 없습니다. (적마다 최대 1장)");
                return true;
            }
            Card host = rt.PickCharacter("위상 상태와 혼란 — 장착 대상", candidates, true);
            if (host == null) host = candidates[0];
            attachment.Owner = rt.Active;
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Say($"위상 상태와 혼란이 {host.Name}에게 장착됩니다.");
            rt.Refresh();
            return true;
        }
    }

    /// <summary>32036 위상 상태와 혼란 — 공격 난입 안내(실제 취소는 엔진이 공격 전에 처리).</summary>
    [CardHandler("32036", Trigger = CardTrigger.PlayBlock)]
    public sealed class PhasedAndConfusedBlockHandler : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.Form != Form.Hero)
                return "위상 상태와 혼란: 히어로 형태에서만 플레이할 수 있습니다.";
            bool anyHost = g.Enemies.Any(e => e != null && !e.Attachments.Any(a => a.Def != null && a.Def.Code == "32036"));
            if (!anyHost)
                return "위상 상태와 혼란: 장착할 수 있는 적이 없습니다. (적마다 최대 1장)";
            return null;
        }
    }

    /// <summary>32037 섀도우캣 서프라이즈 — 적 하나에게 피해 3, 히어로 준비.</summary>
    [CardHandler("32037", Trigger = CardTrigger.Event)]
    public sealed class ShadowcatSurpriseHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy(card.Name + " — 피해 3", true, true, false);
            if (t == null) return;
            rt.Say($"{card.Name}: {t.Name}에게 피해 3점");
            rt.Animate(AnimKind.HeroStrike, t.Uid, "3");
            rt.StrikeAndRetaliate(rt.Identity, t, 3, card.Name, true);
            if (!rt.GameEnded)
            {
                rt.TryReady(rt.Identity, card.Name);
                rt.Say($"{card.Name}: 히어로를 준비시킵니다.");
            }
            rt.Refresh();
        }
    }

    /// <summary>32038 위상 타격 — 적 하나에게 피해 6. 위상 상태면 장착 카드 1장을 버릴 수 있다.</summary>
    [CardHandler("32038", Trigger = CardTrigger.Event)]
    public sealed class PhasedStrikeHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            bool phased = g.W6Phased;
            Card t = rt.PickEnemy(card.Name + " — 피해 6", true, true, false);
            if (t == null) return;
            rt.Say($"{card.Name}: {t.Name}에게 피해 6점");
            rt.Animate(AnimKind.HeroStrike, t.Uid, "6");
            rt.StrikeAndRetaliate(rt.Identity, t, 6, card.Name, true);
            // 단계가 넘어갔으면 장착물은 같은 캐릭터인 새 단계로 승계됐다 — 그쪽을 본다.
            t = rt.EnemyAsSameCharacter(t);
            bool hasValidAttachment = t != null && t.Attachments.Any(a => a.Def != null &&
                ((a.Def.TextEn ?? "").Contains("Hero Action") || (a.Def.TextEn ?? "").Contains("Hero Response")));
            if (!g.GameEnded && phased && t != null && hasValidAttachment)
            {
                var p = new ChoicePrompt
                {
                    Title = card.Name,
                    Message = "위상 상태 질량 형태입니다. 그 적의 장착 카드 중 \"히어로 행동/히어로 반응\" 문구가 있는 1장을 버릴까요?",
                    PreviewCode = "32038",
                    CancelLabel = "넘어간다"
                };
                p.Add("장착 카드 1장을 버린다");
                if (rt.Choose(p) == 0) g.W6DiscardHostileAttachment(t);
            }
            rt.Refresh();
        }
    }

    /// <summary>32039 에어워크 — 음모 하나에서 위협 2(위상 상태면 4).</summary>
    [CardHandler("32039", Trigger = CardTrigger.Event)]
    public sealed class AirwalkHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Game g = rt.Game;
            int n = g.W6Phased ? 4 : 2;
            Card s = rt.PickSchemeForThreatRemoval(n);
            if (s == null) return;
            rt.Say($"{card.Name}: '{s.Name}'에서 위협 {n} 제거" + (g.W6Phased ? " (위상 상태)" : ""));
            g.RemoveThreat(s, n, card.Name, ThreatRemovalSource.HeroThwart);
            rt.Refresh();
        }
    }

    /// <summary>32056 화이트 퀸 — 교전하는 동안 당신은 혼란 상태.</summary>
    [CardHandler("32056", Trigger = CardTrigger.MinionEnter)]
    public sealed class WhiteQueenEnterHandler : IMinionEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card minion) { }

        public void OnMinionEnter(CardRuntime rt, Card minion)
        {
            Game g = rt.Game;
            PlayerState engaged = minion.EngagedWith ?? rt.Active;
            if (engaged == null || engaged.Identity == null || g.IsTextBlanked(minion)) return;
            rt.Say("화이트 퀸: 교전하는 동안 당신은 혼란 상태입니다.");
            // 구간30 P2 — FAQ대로 실제 혼란 상태 카드를 놓는다(떠나도 남음).
            g.W6WhiteQueenEnsureConfused(engaged);
        }
    }

    /// <summary>32056 화이트 퀸 — ★ 부스트: 당신은 혼란 상태가 된다.</summary>
    [CardHandler("32056", Trigger = CardTrigger.Boost)]
    public sealed class WhiteQueenBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            if (rt.Game.Identity == null) return;
            rt.Say("화이트 퀸 (부스트): 당신은 혼란 상태가 됩니다.");
            rt.Game.AddStatus(rt.Game.Identity, Status.Confused, "혼란");
        }
    }

    /// <summary>32057 헬파이어 클럽 — 격파될 때: 헬파이어 졸병을 찾아 격파한 플레이어와 교전.</summary>
    [CardHandler("32057", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class HellfireClubDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            rt.Game.W6FetchHellfirePawn(rt.Active);
            rt.Refresh();
        }
    }

    /// <summary>32058 헬파이어 졸병 — ★ 부스트: 이 하수인을 당신과 교전하도록 플레이에 놓는다.</summary>
    [CardHandler("32058", Trigger = CardTrigger.Boost)]
    public sealed class HellfirePawnBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("헬파이어 졸병 (부스트): 당신과 교전하도록 등장합니다.");
            rt.Game.PutMinion(boost, false);   // v3.15.8 — ★부스트: put into play
        }
    }

    /// <summary>32059 텔레파시 구속 — 아이덴티티에 장착. 행동: [mental][mental]을 내고 버린다.</summary>
    [CardHandler("32059", Trigger = CardTrigger.Attach)]
    public sealed class TelepathicRestraintAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            Game g = rt.Game;
            if (g.Identity == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = g.Identity;
            g.Identity.Attachments.Add(attachment);
            rt.Say("텔레파시 구속이 아이덴티티에 장착됩니다. (장착된 동안 기절 상태)");
            // 기절은 Card.Stunned 가 장착물로 판정한다 — 버리면 자동으로 풀린다(웨이브6 검수 A).
            rt.Refresh();
            return true;
        }
    }

    /// <summary>32059 텔레파시 구속 — 행동: [mental][mental] 자원을 내고 버린다.</summary>
    [CardHandler("32059", Trigger = CardTrigger.Activate)]
    public sealed class TelepathicRestraintActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            var mental = g.BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            if (mental.Sum(o => o.Value) < 2)   // 구간30 E2 — 선택지 개수가 아니라 자원 총량(2아이콘 카드 1장 가능)
            {
                rt.Say("텔레파시 구속: [mental] 자원 2개가 필요합니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            var req = new PaymentRequest
            {
                Title = "텔레파시 구속",
                CardKo = "텔레파시 구속",
                Message = "[mental] 자원 2개를 소비해 이 카드를 버립니다.",
                Cost = 2,
                RequireMix = "mm"
            };
            req.Options.AddRange(mental);
            PaymentResult pay = rt.Game.Ui.Pay(req);
            if (pay == null || pay.Cancelled)
            {
                rt.Say("텔레파시 구속: 취소합니다.");
                return;
            }
            int n = pay.Used.Where(o => o.Type == "mental" || o.Type == "wild").Sum(o => o.Value);
            if (n < 2)
            {
                rt.Say("텔레파시 구속: 정신 자원이 2개 필요합니다.");
                return;
            }
            g.ApplyPayment(pay, 2);
            if (g.Identity != null && g.Identity.Attachments.Contains(card)) g.Identity.Attachments.Remove(card);
            card.Host = null;
            g.ResetCard(card);
            g.ToEncounterDiscard(card);
            rt.Say("텔레파시 구속을 버립니다.");
            rt.Refresh();
        }
    }

    /// <summary>32055 영구 위상 상태 — 일상 행동: 키티 프라이드를 소진 → 게임에서 제거.</summary>
    [CardHandler("32055", Trigger = CardTrigger.Activate)]
    public sealed class PermanentlyPhasedActivateHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            Game g = rt.Game;
            if (g.Form != Form.AlterEgo)
            {
                rt.Say("영구 위상 상태: 일상 형태에서만 해제할 수 있습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            if (g.Identity == null || g.Identity.Exhausted)
            {
                rt.Say("영구 위상 상태: 키티 프라이드가 이미 소진되었습니다.");
                rt.Sound(SoundKind.Deny);
                return;
            }
            var p = new ChoicePrompt { Title = "영구 위상 상태", PreviewCode = "32055", Cancelable = false };
            p.Add("키티 프라이드를 소진 → 게임에서 제거");
            p.Add("아무것도 하지 않는다");
            if (rt.Choose(p) != 0) return;
            g.Identity.Exhausted = true;
            g.Play.Remove(card);
            card.Host = null;
            g.ResetCard(card);
            card.Zone = Zone.Removed;
            g.RemovedFromGame.Add(card);
            rt.Say("영구 위상 상태: 게임에서 제거합니다.");
            g.RecalcIdentity();
            rt.Refresh();
        }
    }
}
