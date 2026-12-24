using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// v3.8 — 원문↔코드 자동 감사가 적발한 **미구현 플레이어 카드**(R008 23장)의 효과 본문.
    /// 시점 훅은 V38Audit.cs 가 만들고, 이 파일은 카드별 동작을 맡는다.
    ///
    /// 여기 있는 카드(우주의 왕좌 22 · 23 · 25 · 26 팩):
    ///  · 에로스(22011) · 스로그(25014) · 조캐스타(26013) — 동료 등장
    ///  · 훈련 서포트 4장(22034·23033·25034·26033) · 지휘 팀(23016) — 발동
    ///  · 재부팅(26024) — 이벤트
    ///  · 우연한 만남(26034) — 부가 음모 장착
    /// </summary>
    public static class V38Handlers
    {
        /// <summary>버린 카드 더미에서 그 진영의 이벤트를 골라 덱에 섞어 넣는다(훈련 서포트 4장 공용).</summary>
        internal static void ReshuffleAspectEvent(CardRuntime rt, Card support, Faction faction, string label)
        {
            var events = rt.Discard.Where(c => c.Def != null && c.Def.Kind == CardType.Event && c.Def.Faction == faction).ToList();
            if (events.Count == 0) { rt.Say($"{label}: 버린 카드 더미에 해당 진영 이벤트가 없습니다."); rt.Refresh(); return; }
            Card pick = events.Count == 1 ? events[0] : rt.PickCharacter(label + " — 덱에 섞을 이벤트", events);
            if (pick == null) return;
            support.Exhausted = true;
            support.Counters = Math.Max(0, support.Counters - 1);
            rt.Discard.Remove(pick);
            rt.Game.ResetCard(pick);
            pick.Zone = Zone.Deck;
            rt.Deck.Add(pick);
            rt.Game.Shuffle(rt.Deck);
            rt.Say($"{label}: '{pick.Name}'을(를) 덱에 섞어 넣습니다. (카운터 {support.Counters})");
            if (support.Counters <= 0)
            {
                rt.Say($"{label}: 카운터가 모두 사라져 버립니다.");
                rt.Game.DiscardFromPlay(support, label);
            }
            rt.Refresh();
        }

        /// <summary>훈련 서포트 공용 발동 — 소진 + 카운터 1 제거 → 그 진영 이벤트를 덱에 섞는다.</summary>
        internal static void TrainingActivate(CardRuntime rt, Card card, Faction faction)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say($"{card.Name}: 본문이 무효라 사용할 수 없습니다."); return; }
            if (card.Exhausted) { rt.Say($"{card.Name}은(는) 이미 소진되었습니다."); return; }
            if (card.Counters <= 0) { rt.Say($"{card.Name}: 훈련 카운터가 없습니다."); return; }
            ReshuffleAspectEvent(rt, card, faction, card.Name);
        }
    }

    // ─────────────────────────────────────────────── 동료 등장

    /// <summary>에로스(22011) — 손에서 플레이한 뒤, 비용을 지불한 [mental] 자원 1개마다 하수인 1명을 혼란 상태로.</summary>
    [CardHandler("22011", Trigger = CardTrigger.AllyEnter)]
    public sealed class ErosHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (!g.AllyEnteringFromHand) return;   // 웨이브4 재검사 — 손에서 플레이한 경우만
            if (g.TryDeferRevealResponse("에로스", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            // 웨이브4 재검사 — "After you play Eros from your hand": 손에서 플레이한 경우만.
            // (공개 과정 연기로 이 시점에는 플래그가 꺼져 있을 수 있어 결제 기록으로 판정한다 —
            //  놓기로 들어온 경우 PlayingPayment 가 비어 있어 아래에서 걸러진다.)
            PaymentResult pay = rt.Active != null ? rt.Active.PlayingPayment : null;
            int mental = 0;
            if (pay != null)
                foreach (ResourceOption o in pay.Used)
                    if (o.Type == "mental" || o.Type == "wild") mental += o.Value;
            if (mental <= 0) return;
            // 웨이브4 재검사 — 선택 반응이라 사용 여부를 묻는다.
            var ep = new ChoicePrompt { Title = "에로스", Message = $"하수인 {mental}명까지 혼란 상태로 만들까요?", PreviewCode = "22011", CancelLabel = "넘어간다" };
            ep.Add("혼란 상태로 만든다");
            if (rt.Choose(ep) != 0) return;
            rt.Say($"에로스: [mental] 자원 {mental}개로 플레이 — 하수인 {mental}명까지 혼란 상태로 만듭니다.");
            var done = new List<Card>();
            for (int i = 0; i < mental && !rt.GameEnded; i++)
            {
                Card m = rt.PickEnemy("에로스 — 혼란 상태로 만들 하수인", false, true, true, done);
                if (m == null) break;
                done.Add(m);
                rt.Say($"에로스: {m.Name}을(를) 혼란 상태로 만듭니다.");
                rt.AddStatus(m, Status.Confused, "혼란");
            }
            rt.Refresh();
        }
    }

    /// <summary>스로그(25014) — 플레이 영역에 들어온 뒤, 하수인과 교전 중이면 강인함 상태 카드 1장.</summary>
    [CardHandler("25014", Trigger = CardTrigger.AllyEnter)]
    public sealed class ThrogHandler : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // 선택 반응(Response)이라 쓸지 묻고, 공개 과정 중이면 공개가 끝날 때까지 미룬다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("스로그", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            if (rt.GameEnded || ally == null || !rt.Play.Contains(ally)) return;
            bool engaged = rt.Game.Minions.Any(m => m != null && m.EngagedWith == rt.Active);
            if (!engaged) return;
            var p = new ChoicePrompt
            {
                Title = "스로그",
                Message = "하수인과 교전 중입니다. 스로그에게 강인함 상태 카드를 줄까요?",
                PreviewCode = "25014",
                CancelLabel = "넘어간다"
            };
            p.Add("반응 사용 — 강인함 상태 카드");
            if (rt.Choose(p) != 0) return;
            rt.AddStatus(ally, Status.Tough, "강인함");
            rt.Say("스로그: 하수인과 교전 중이라 강인함 상태 카드를 받습니다.");
            rt.Refresh();
        }
    }

    /// <summary>
    /// 조캐스타(26013) — 등장: 버린 카드 더미에서 [[방어]] 이벤트 1장을 골라 뒷면으로 장착.
    /// 발동: 그 장착된 이벤트를 손에 있는 것처럼 플레이한다.
    /// </summary>
    [CardHandler("26013", Trigger = CardTrigger.AllyEnter)]
    [CardHandler("26013", Trigger = CardTrigger.Activate)]
    public sealed class JocastaHandler : IAllyEnterHandler, IActivateHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // v3.15.17 — 공개 과정 반응 연기(G, RRG v1.8 p.38): 이 반응이 공개 과정 중에
            //   격발되면 공개 1~4단계가 끝날 때까지 대기한다. 공개 밖이면 바로 해결한다.
            Game g = rt.Game;
            if (g.TryDeferRevealResponse("조캐스타", "동료가 들어온 뒤", () => { ResolveEnter(rt, ally); return true; })) return;
            ResolveEnter(rt, ally);
        }

        private void ResolveEnter(CardRuntime rt, Card ally)
        {
            if (rt.Game.IsTextBlanked(ally)) return;
            var events = rt.Discard.Where(c => c.Def != null && c.Def.Kind == CardType.Event &&
                                               Game.TraitsContain(c.Def.Traits, "Defense")).ToList();
            if (events.Count == 0) { rt.Say("조캐스타: 버린 카드 더미에 [[방어]] 이벤트가 없습니다."); return; }
            // 웨이브4 재검사(26) — 선택 반응(Response)이라 장착 여부를 먼저 묻는다.
            var ask = new ChoicePrompt
            {
                Title = "조캐스타",
                Message = "버린 카드 더미의 [[방어]] 이벤트 1장을 조캐스타에게 뒷면으로 장착할까요?",
                PreviewCode = "26013",
                CancelLabel = "넘어간다"
            };
            ask.Add("장착한다");
            if (rt.Choose(ask) != 0) return;
            Card pick = events.Count == 1 ? events[0] : rt.PickCharacter("조캐스타 — 장착할 [[방어]] 이벤트", events);
            if (pick == null) return;
            rt.Discard.Remove(pick);
            pick.Zone = Zone.Play;
            pick.FaceDown = true;
            pick.Host = ally;
            ally.Attachments.Add(pick);
            rt.Say($"조캐스타: '{pick.Name}'을(를) 뒷면으로 장착합니다.");
            rt.Refresh();
        }

        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say(rt.Game.TextBlankBlock(card)); return; }   // 구간24 A5
            Card attached = card.Attachments.FirstOrDefault(a => a != null && a.Def != null && a.Def.Kind == CardType.Event);
            if (attached == null) { rt.Say("조캐스타: 장착된 이벤트가 없습니다."); return; }
            card.Attachments.Remove(attached);
            attached.Host = null;
            attached.FaceDown = false;
            attached.Zone = Zone.Hand;
            rt.Hand.Add(attached);
            rt.Say($"조캐스타: 장착된 '{attached.Name}'을(를) 손에 있는 것처럼 플레이합니다.");
            rt.Refresh();
            bool played = rt.Game.PlayCard(attached);
            // 구간22 재검수 — 블랙 팬서와 같은 판정: 플레이에 성공해 손으로 돌아온
            //   이벤트는 그대로 손에 두고, 실패했을 때만 다시 뒷면으로 장착한다.
            if (!played && rt.Hand.Contains(attached))
            {
                rt.Hand.Remove(attached);
                if (card.Zone == Zone.Play)
                {
                    attached.Zone = Zone.Play;
                    attached.FaceDown = true;
                    attached.Host = card;
                    card.Attachments.Add(attached);
                    rt.Say($"조캐스타: '{attached.Name}'을(를) 플레이하지 않아 다시 뒷면으로 장착합니다.");
                }
                else
                {
                    attached.Zone = Zone.Discard;
                    attached.FaceDown = false;
                    attached.Host = null;
                    rt.Discard.Add(attached);
                }
                rt.Refresh();
            }
        }
    }

    // ─────────────────────────────────────────────── 서포트 발동

    /// <summary>방어 훈련(22034) — 일상 행동: 소진 + 훈련 카운터 1 → 보호 이벤트를 덱에 섞는다.</summary>
    [CardHandler("22034", Trigger = CardTrigger.Activate)]
    public sealed class ProtectionTrainingHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.AlterEgo) { rt.Say("방어 훈련: 일상 형태에서만 사용할 수 있습니다."); return; }
            V38Handlers.TrainingActivate(rt, card, Faction.Protection);
        }
    }

    /// <summary>자경단 훈련(23033) — 일상 행동: 소진 + 훈련 카운터 1 → 정의 이벤트를 덱에 섞는다.</summary>
    [CardHandler("23033", Trigger = CardTrigger.Activate)]
    public sealed class JusticeTrainingHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.AlterEgo) { rt.Say("자경단 훈련: 일상 형태에서만 사용할 수 있습니다."); return; }
            V38Handlers.TrainingActivate(rt, card, Faction.Justice);
        }
    }

    /// <summary>지휘 훈련(25034) — 일상 행동: 소진 + 훈련 카운터 1 → 지휘 이벤트를 덱에 섞는다.</summary>
    [CardHandler("25034", Trigger = CardTrigger.Activate)]
    public sealed class LeadershipTrainingHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.AlterEgo) { rt.Say("지휘 훈련: 일상 형태에서만 사용할 수 있습니다."); return; }
            V38Handlers.TrainingActivate(rt, card, Faction.Leadership);
        }
    }

    /// <summary>강습 훈련(26033) — 일상 행동: 소진 + 훈련 카운터 1 → 공격 이벤트를 덱에 섞는다.</summary>
    [CardHandler("26033", Trigger = CardTrigger.Activate)]
    public sealed class AggressionTrainingHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Form != Form.AlterEgo) { rt.Say("강습 훈련: 일상 형태에서만 사용할 수 있습니다."); return; }
            V38Handlers.TrainingActivate(rt, card, Faction.Aggression);
        }
    }

    /// <summary>지휘 팀(23016) — 행동: 소진 + 지휘 카운터 1 → 동료 하나를 준비시킨다.</summary>
    [CardHandler("23016", Trigger = CardTrigger.Activate)]
    public sealed class CommandTeamHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (rt.Game.IsTextBlanked(card)) { rt.Say("지휘 팀: 본문이 무효라 사용할 수 없습니다."); return; }
            if (card.Exhausted) { rt.Say("지휘 팀은 이미 소진되었습니다."); return; }
            if (card.Counters <= 0) { rt.Say("지휘 팀: 지휘 카운터가 없습니다."); return; }
            // 웨이브4 재검사(23) — "동료 하나"라 다른 플레이어의 동료도 준비시킬 수 있다.
            var allies = rt.Game.AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Exhausted).ToList();
            if (allies.Count == 0) { rt.Say("지휘 팀: 준비시킬 동료가 없습니다."); return; }
            Card pick = allies.Count == 1 ? allies[0] : rt.PickCharacter("지휘 팀 — 준비시킬 동료", allies);
            if (pick == null) return;
            card.Exhausted = true;
            card.Counters--;
            // 구간22 P3 — 준비 표준 절차(TryReady): 준비 차단·추가 비용·대체 난입을 거친다.
            bool readied = rt.TryReady(pick, "지휘 팀");
            rt.Say($"지휘 팀: 지휘 카운터 1개 제거(남은 {card.Counters}) → {pick.Name} " + (readied ? "준비" : "준비 불가"));
            if (card.Counters <= 0)
            {
                rt.Say("지휘 팀: 카운터가 모두 사라져 버립니다.");
                rt.Game.DiscardFromPlay(card, "지휘 팀");
            }
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 이벤트

    /// <summary>적을 추적하다(06013) — 반응(저지): 적을 격파한 뒤 음모 하나에서 위협 2.</summary>
    [CardHandler("06013", Trigger = CardTrigger.Event)]
    public sealed class PursuitHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card scheme = rt.PickSchemeForThreatRemoval(2);
            if (scheme == null) { rt.Say("적을 추적하다: 위협을 제거할 음모가 없습니다."); return; }
            rt.Say($"적을 추적하다: '{scheme.Name}'에서 위협 2 제거");
            rt.RemoveThreat(scheme, 2, "적을 추적하다", true);
        }
    }

    /// <summary>완력보다 지혜(22018) — 히어로 반응(공격): 기본 저지 뒤 적 하나에게 저지 값만큼 피해.</summary>
    [CardHandler("22018", Trigger = CardTrigger.Event)]
    public sealed class WisdomOverStrengthHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            int dmg = rt.HeroThw;
            // 웨이브4 재검사 — (공격) 반응이라 경호를 적용받고 보복도 받는다. 기절이면 기절만 제거.
            if (rt.Identity != null && rt.Identity.Stunned)
            {
                rt.Identity.Status &= ~Status.Stunned;
                rt.Say("완력보다 지혜: 기절 상태라 공격하지 못하고 기절을 제거합니다.");
                return;
            }
            Card target = rt.PickEnemy("완력보다 지혜 — 피해 " + dmg, true, true, false);
            if (target == null) { rt.Say("완력보다 지혜: 대상이 없어 효과가 사라집니다."); return; }
            rt.Say($"완력보다 지혜: {target.Name}에게 피해 {dmg}");
            rt.Game.StrikeAndRetaliate(rt.Identity, target, dmg, "완력보다 지혜", true);
        }
    }

    // ── 반응·난입 시점에만 쓸 수 있는 카드의 플레이 제한(직접 내면 사유를 보여 준다)

    /// <summary>옆걸음(26019) — 피해를 받으려 할 때의 난입으로만.</summary>
    [CardHandler("26019", Trigger = CardTrigger.PlayBlock)]
    public sealed class SidesStepBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "옆걸음은 피해를 받으려 할 때 난입으로만 사용할 수 있습니다.";
        }
    }

    /// <summary>함께 맞선다(23034) — 공격 피해를 받으려 할 때의 난입으로만.</summary>
    [CardHandler("23034", Trigger = CardTrigger.PlayBlock)]
    public sealed class StandTogetherBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "함께 맞선다는 공격 피해를 받으려 할 때 난입으로만 사용할 수 있습니다.";
        }
    }

    /// <summary>최선의 방어…(25020) — 공격을 방어할 때의 난입으로만.</summary>
    [CardHandler("25020", Trigger = CardTrigger.PlayBlock)]
    public sealed class BestDefenseBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "최선의 방어…는 공격을 방어할 때 난입으로만 사용할 수 있습니다.";
        }
    }

    /// <summary>내 뒤로!(26020) — 배반 카드가 공개될 때의 난입으로만.</summary>
    [CardHandler("26020", Trigger = CardTrigger.PlayBlock)]
    public sealed class GetBehindMeBlock : IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            return "내 뒤로!는 조우 덱에서 배반 카드가 공개될 때 난입으로만 사용할 수 있습니다.";
        }
    }

    /// <summary>재부팅(26024) — 행동: 아군 [[안드로이드]] 캐릭터 1명을 준비시키고 피해 1점을 치료한다.</summary>
    [CardHandler("26024", Trigger = CardTrigger.Event)]
    public sealed class RebootHandler : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브4 재검사(26) — 아군(friendly)이라 전 플레이어의 [[안드로이드]] 캐릭터가 대상이고,
            //   일상 형태 아이덴티티도 캐릭터다.
            var androids = new List<Card>();
            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                if (p.Identity != null && rt.Game.HasTrait(p.Identity, "Android")) androids.Add(p.Identity);
                androids.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && rt.Game.HasTrait(c, "Android")));
            }
            if (androids.Count == 0) { rt.Say("재부팅: 아군 [[안드로이드]] 캐릭터가 없습니다."); return; }
            Card pick = androids.Count == 1 ? androids[0] : rt.PickCharacter("재부팅 — [[안드로이드]] 캐릭터", androids);
            if (pick == null) return;
            bool readied = rt.TryReady(pick, "재부팅", rt.Active);   // 구간24 P3 — 준비 금지·추가 비용·대체 난입 존중
            if (pick.Damage > 0) rt.Heal(pick, 1);
            rt.Say($"재부팅: {pick.Name}을(를) " + (readied ? "준비시키고" : "준비시키지 못하고") + " 피해 1점을 치료합니다.");
            rt.Refresh();
        }
    }

    // ─────────────────────────────────────────────── 장착

    /// <summary>우연한 만남(26034) — 부가 음모에 장착한다(음모당 최대 1장).</summary>
    [CardHandler("26034", Trigger = CardTrigger.Attach)]
    [CardHandler("26034", Trigger = CardTrigger.PlayBlock)]
    public sealed class ChanceEncounterAttach : IAttachHandler, IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            // 구간24 A2 — 음모당 최대 1장(재판 60025 포함)이라 붙일 음모가 없으면 막는다.
            bool any = rt.SideSchemes.Any(s => !s.Attachments.Any(a => a.Def != null && (a.Def.Code == "26034" || a.Def.Code == "60025")));
            return any ? null : "우연한 만남: 장착할 부가 음모가 없습니다. (음모당 최대 1장)";
        }

        public bool Attach(CardRuntime rt, Card attachment)
        {
            var schemes = rt.SideSchemes.Where(s => !s.Attachments.Any(a => a.Def != null && (a.Def.Code == "26034" || a.Def.Code == "60025"))).ToList();   // 구간24 A2
            if (schemes.Count == 0) { rt.Say("우연한 만남: 장착할 부가 음모가 없습니다."); return false; }
            Card pick = schemes.Count == 1 ? schemes[0] : rt.PickCharacter("우연한 만남 — 장착할 부가 음모", schemes);
            if (pick == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Owner = rt.Active;   // 구간24 E8 — 격파 시 탐색·드로우는 낸 플레이어 기준(활성 플레이어 아님)
            attachment.Host = pick;
            pick.Attachments.Add(attachment);
            rt.Say($"우연한 만남: '{pick.Name}'에 장착합니다.");
            rt.Refresh();
            return true;
        }
    }
}
