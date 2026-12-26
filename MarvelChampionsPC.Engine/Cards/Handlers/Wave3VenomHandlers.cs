using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>v2.8 (Wave 3 3/3) — 베놈 영웅 팩(20001~20029) 카드 효과.</summary>

    internal static class VnmUtil
    {
        /// <summary>조종 중인 무기 업그레이드 전부 — 플레이 영역 + 자기 캐릭터에 장착된 것.</summary>
        public static System.Collections.Generic.List<Card> ControlledWeapons(CardRuntime rt)
        {
            var list = rt.Play.Where(c => c.Def.Kind == CardType.Upgrade && Wave3HeroUtil.Traits(c, "Weapon")).ToList();
            // 구간18 A4 — 동료에게 장착된 무기 포함. 구간18 재검수: 원문은 "you control"이라
            // 다른 플레이어가 조종하는 무기(그쪽 동료 장착분)는 빼고, 내가 조종해 다른
            // 플레이어 캐릭터에 장착한 무기(Owner=나)만 더한다.
            foreach (Card host in rt.Game.AllPlay.Concat(rt.Game.Players.Where(p => p != null && p.Identity != null).Select(p => p.Identity)).Where(h => h != null))
                foreach (Card a in host.Attachments)
                    if (a.Def.Kind == CardType.Upgrade && Wave3HeroUtil.Traits(a, "Weapon") && !list.Contains(a) &&
                        (rt.Play.Contains(host) || host == rt.Identity || a.Owner == rt.Active))
                        list.Add(a);
            return list;
        }
    }
    // ══════════════════════════════════════════════════════════════ 이벤트

    /// <summary>20002 — 적진 한복판: 위협 3, 정신 자원만으로 지불했다면 적 하나를 혼란.</summary>
    [CardHandler("20002", Trigger = CardTrigger.Event)]
    public sealed class VnmEvent_20002 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("적진 한복판은 히어로 형태에서만 사용할 수 있습니다."); return; }
            Card sch = rt.PickSchemeForThreatRemoval(3, true);   // 구간18 E7 — (thwart) 순찰 필터
            if (sch != null) rt.RemoveThreat(sch, 3, "적진 한복판", true);
            bool mentalOnly = pay != null && pay.Used.Count > 0 &&
                pay.Used.All(o => o.Type == "mental" || o.Type == "wild");
            if (mentalOnly)
            {
                Card t = rt.PickEnemy("적진 한복판 — 혼란", true, true, true);   // 웨이브3 재검사 — 혼란은 공격이 아니라 경호 무시
                if (t != null)
                {
                    rt.AddStatus(t, Status.Confused, "혼란");
                    rt.Say($"적진 한복판: 정신 자원만으로 지불 → {Josa.Iga(t.Name)} 혼란 상태가 됩니다.");
                }
            }
        }
    }

    /// <summary>20004 — 장전 완료: 덱에서 무기 업그레이드 1장을 손으로.</summary>
    [CardHandler("20004", Trigger = CardTrigger.Event)]
    public sealed class VnmEvent_20004 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브3 재검사 — 탐색은 어느 무기인지 플레이어가 고른다.
            var weapons = rt.Deck.Where(c => c.Def.Kind == CardType.Upgrade && Wave3HeroUtil.Traits(c, "Weapon")).ToList();
            if (weapons.Count == 0)
            {
                rt.Game.Shuffle(rt.Deck);
                rt.Say("장전 완료: 덱에 무기 업그레이드가 없습니다. (덱을 섞습니다.)");
                return;
            }
            Card found = weapons.Count == 1 ? weapons[0]
                : Wave3HeroUtil.ChooseFrom(rt, "장전 완료 — 무기 업그레이드", weapons);
            if (found == null) { rt.Game.AbortPlayIfCanceled(-1); return; }   // 구간18 P3 — 취소 시 플레이 롤백
            rt.Deck.Remove(found);
            found.Zone = Zone.Hand;
            rt.EnterHand(found);
            rt.Game.Shuffle(rt.Deck);
            rt.Say($"장전 완료: {Josa.QEul(found.Name)} 덱에서 찾아 손에 넣습니다.");
        }
    }

    /// <summary>20005 — 달리며 쏘기: 베놈과 조종하는 각 무기 업그레이드를 준비.</summary>
    [CardHandler("20005", Trigger = CardTrigger.Event)]
    public sealed class VnmEvent_20005 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("달리며 쏘기는 히어로 형태에서만 사용할 수 있습니다."); return; }
            rt.TryReady(rt.Identity, "준비");
            rt.Say("달리며 쏘기: 베놈이 준비됩니다.");
            foreach (Card c in VnmUtil.ControlledWeapons(rt))
            {
                if (!c.Exhausted) continue;
                rt.TryReady(c, "준비");
                rt.Say($"달리며 쏘기: {Josa.Iga(c.Name)} 준비됩니다.");
            }
        }
    }

    /// <summary>20006 — 야수적 공격: 피해 5, 에너지 자원만으로 지불했다면 압살.</summary>
    [CardHandler("20006", Trigger = CardTrigger.Event)]
    public sealed class VnmEvent_20006 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("야수적 공격은 히어로 형태에서만 사용할 수 있습니다."); return; }
            Card t = rt.PickEnemy("야수적 공격");
            if (t == null) return;
            bool energyOnly = pay != null && pay.Used.Count > 0 && pay.Used.All(o => o.Type == "energy" || o.Type == "wild");
            if (energyOnly) rt.Say("야수적 공격: 에너지 자원만으로 지불 → 압살");
            rt.Animate(AnimKind.HeroStrike, t.Uid, "5");
            rt.Pause(220);
            // v3.15.11 — 조건을 만족하면 실제로 압살(overkill)을 넘긴다(전에는 로그만 남았다).
            rt.StrikeAndRetaliate(rt.Identity, t, 5, "야수적 공격", true, energyOnly);
        }
    }

    /// <summary>20012 — 공포 전술: 혼란 상태인 적 하나에게 피해 3.</summary>
    [CardHandler("20012", Trigger = CardTrigger.Event)]
    public sealed class VnmEvent_20012 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("공포 전술은 히어로 형태에서만 사용할 수 있습니다."); return; }
            var list = rt.Enemies.Where(e => e.Confused).ToList();
            // 웨이브3 재검사 — 공격이라 경호 하수인이 있으면 빌런을 고를 수 없다.
            if (rt.Game.GuardMinionInPlay) list.RemoveAll(e => e == rt.Game.Villain || rt.Game.IsCrewVillain(e));
            if (list.Count == 0) { rt.Say("공포 전술: 혼란 상태인 적이 없습니다."); return; }
            Card t = Wave3HeroUtil.ChooseFrom(rt, "공포 전술 — 혼란 상태인 적", list);
            if (t == null) { rt.Game.AbortPlayIfCanceled(-1); return; }   // 구간18 P3 — 취소 시 플레이 롤백
            rt.Animate(AnimKind.HeroStrike, t.Uid, "3");
            rt.Pause(200);
            rt.StrikeAndRetaliate(rt.Identity, t, 3, "공포 전술", true);
        }
    }

    /// <summary>20026 — 일제 사격: 무기 업그레이드 1장 소진 → 피해 5.</summary>
    [CardHandler("20026", Trigger = CardTrigger.Event)]
    public sealed class VnmEvent_20026 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("일제 사격은 히어로 형태에서만 사용할 수 있습니다."); return; }
            var list = VnmUtil.ControlledWeapons(rt).Where(c => !c.Exhausted).ToList();
            if (list.Count == 0) { rt.Say("일제 사격: 소진할 무기 업그레이드가 없습니다."); return; }
            Card weapon = Wave3HeroUtil.ChooseFrom(rt, "일제 사격 — 소진할 무기", list);
            if (weapon == null) { rt.Game.AbortPlayIfCanceled(-1); return; }   // 구간18 P3 — 취소 시 플레이 롤백
            weapon.Exhausted = true;
            Card t = rt.PickEnemy("일제 사격 — 피해 5");
            if (t == null) return;
            rt.Animate(AnimKind.HeroStrike, t.Uid, "5");
            rt.Pause(220);
            rt.Say($"일제 사격: {weapon.Name} 소진 → {t.Name}에게 피해 5");
            rt.StrikeAndRetaliate(rt.Identity, t, 5, "일제 사격", true);
        }
    }

    /// <summary>
    /// 20020 — 임기응변: 플레이 영역에 낸 뒤에도 버려서 만능 1을 낸다.
    /// v3.15.11 — 전에는 손에 있을 때만 자원으로 쓸 수 있었다(같은 카드 10032처럼).
    /// </summary>
    /// <summary>20020 임기응변 클릭 안내 — 정리1B D1, 10032 앞군과 통일.</summary>
    [CardHandler("20020", Trigger = CardTrigger.Activate)]
    public sealed class VnmActivate_20020 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            rt.Say("임기응변: 카드 비용을 낼 때 자원으로 버려 만능 자원 1개를 냅니다.");
            rt.Sound(SoundKind.Deny);
        }
    }

    [CardHandler("20020", Trigger = CardTrigger.Resource)]
    public sealed class VnmResource_20020 : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (card.Zone != Zone.Play) return false;
            opts.Add(new ResourceOption
            {
                Id = "res:" + card.Uid,
                Label = card.Name + " (만능 1, 버림)",
                Type = "wild",
                Value = 1,
                Card = card,
                Source = "wave3discard"
            });
            return true;
        }
    }

    /// <summary>20027 — "어서 타": 이번 페이즈 다음 동료 비용 -2.</summary>
    [CardHandler("20027", Trigger = CardTrigger.Event)]
    public sealed class VnmEvent_20027 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("\\\"어서 타\\\"는 히어로 형태에서만 사용할 수 있습니다."); return; }
            // v3.15.16 — 라운드 1장 한도는 공용 게이트(CardSystem.DispatchCore)가 개시 시점에 차감한다.
            // 구간18 P1 — "이번 페이즈에 플레이되는 다음 동료"는 플레이어 단계 전체라
            // 다른 플레이어가 내는 다음 동료도 할인 대상이다. 전원에게 걸고 한 번 쓰면 전원 해제.
            foreach (PlayerState pl in rt.Game.Players) if (!pl.Defeated) pl.NextAllyDiscount = 2;
            rt.Say("\\\"어서 타\\\": 이번 페이즈 다음 동료의 자원 비용 -2");
        }
    }

    // ══════════════════════════════════════════════════════════════ 발동

    /// <summary>20007 — 리버스 프로젝트 2.0: 일상 행동, 소진 → 카드 1장 또는 플래시 톰슨 피해 3 치료.</summary>
    [CardHandler("20007", Trigger = CardTrigger.Activate)]
    public sealed class VnmActivate_20007 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("리버스 프로젝트 2.0은 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            if (rt.Form != Form.AlterEgo) { rt.Say("리버스 프로젝트 2.0은 일상 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            var p = new ChoicePrompt { Title = "리버스 프로젝트 2.0", Message = "다음 중 하나를 정합니다.", PreviewCode = "20007", CancelLabel = "취소" };
            p.Add("카드 1장을 뽑는다");
            p.Add("플래시 톰슨의 피해 3점을 치료한다");   // 웨이브3 재검사 — 피해 없어도 빈 사용 허용(허용 통일)
            int pick = rt.Choose(p);
            if (pick < 0) return;
            card.Exhausted = true;
            if (pick == 0) { rt.Say("리버스 프로젝트 2.0: 카드 1장"); rt.Draw(1); }
            else { rt.Say("리버스 프로젝트 2.0: 피해 3 치료"); rt.Heal(rt.Identity, 3); }
        }
    }

    /// <summary>20008 — 멀티 건: 소진 → 피해 2 / 하수인 1씩 / 위협 2.</summary>
    [CardHandler("20008", Trigger = CardTrigger.Activate)]
    public sealed class VnmActivate_20008 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("멀티 건은 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("멀티 건은 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            var p = new ChoicePrompt { Title = "멀티 건", Message = "다음 중 하나를 정합니다.", PreviewCode = "20008", CancelLabel = "취소" };
            p.Add("적 하나에게 피해 2");
            p.Add("플레이어 1명과 교전 중인 각 하수인에게 피해 1");
            p.Add("음모 하나에서 위협 2 제거");
            int pick = rt.Choose(p);
            if (pick < 0) return;
            card.Exhausted = true;
            if (pick == 0)
            {
                Card t = rt.PickEnemy("멀티 건 — 피해 2", true, true, true);   // 공격이 아니라 경호 무시
                if (t != null) { rt.Say($"멀티 건: {t.Name}에게 피해 2"); rt.DealDamage(t, 2, "멀티 건", true); }
            }
            else if (pick == 1)
            {
                PlayerState who = rt.Active;
                if (rt.PlayerCount > 1)
                {
                    who = rt.Game.ChooseOnePlayer("멀티 건 — 교전 하수인", "플레이어 1명을 정합니다.");
                    if (who == null) who = rt.Active;
                }
                var mins = rt.Minions.Where(m => m.EngagedWith == who).ToList();
                if (mins.Count == 0) rt.Say("멀티 건: 그 플레이어와 교전 중인 하수인이 없습니다.");
                foreach (Card m in mins)
                {
                    rt.Say($"멀티 건: {m.Name}에게 피해 1");
                    rt.DealDamage(m, 1, "멀티 건");
                }
            }
            else
            {
                Card sch = rt.PickSchemeForThreatRemoval(2);
                if (sch != null) { rt.Say("멀티 건: 위협 2 제거"); rt.RemoveThreat(sch, 2, "멀티 건", false); }   // 웨이브3 재검사 — 저지 능력이 아님
            }
        }
    }

    /// <summary>20011 — 잭 플래그: 소진 + 탄약 카운터 1 → 피해 2.</summary>
    [CardHandler("20011", Trigger = CardTrigger.Activate)]
    public sealed class VnmActivate_20011 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("잭 플래그는 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("잭 플래그는 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }   // v3.15.11 히어로 행동
            if (card.Counters <= 0) { rt.Say("잭 플래그: 탄약 카운터가 없습니다."); rt.Sound(SoundKind.Deny); return; }
            Card t = rt.PickEnemy("잭 플래그 — 피해 2", true, true, true);   // 공격이 아니라 경호 무시
            if (t == null) return;
            card.Exhausted = true;
            card.Counters--;
            rt.Say($"잭 플래그: 탄약 카운터 1개 제거 → {t.Name}에게 피해 2 (남은 {card.Counters})");
            rt.DealDamage(t, 2, "잭 플래그", true);
        }
    }

    /// <summary>20015 — 음파 소총: 소진 + 충전 1 → 혼란이면 피해 3, 아니면 혼란.</summary>
    [CardHandler("20015", Trigger = CardTrigger.Activate)]
    [CardHandler("51020", Trigger = CardTrigger.Activate)]   // Wave 9 — 음파 소총 재판
    public sealed class VnmActivate_20015 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("음파 소총은 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Counters <= 0) { rt.Say("음파 소총: 충전 카운터가 없습니다."); rt.Sound(SoundKind.Deny); return; }
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("음파 소총은 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            Card t = rt.PickEnemy("음파 소총 — 적 하나", true, true, true);   // 공격이 아니라 경호 무시
            if (t == null) return;
            card.Exhausted = true;
            card.Counters--;
            if (t.Confused)
            {
                rt.Say($"음파 소총: {Josa.Eun(t.Name)} 이미 혼란 → 피해 3 (충전 {card.Counters})");
                rt.DealDamage(t, 3, "음파 소총", true);
            }
            else
            {
                rt.AddStatus(t, Status.Confused, "혼란");
                rt.Say($"음파 소총: {Josa.Iga(t.Name)} 혼란 상태가 됩니다. (충전 {card.Counters})");
            }
            // 구간18 E3 — Uses 마지막 카운터 제거 시 버린다(51020 재판 포함).
            if (card.Counters <= 0) rt.DiscardFromPlay(card, "음파 소총");
        }
    }

    /// <summary>20022 — 플라스마 권총: 소진 + 충전 1 → 피해 1.</summary>
    [CardHandler("20022", Trigger = CardTrigger.Activate)]
    public sealed class VnmActivate_20022 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("플라스마 권총은 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            if (card.Counters <= 0) { rt.Say("플라스마 권총: 충전 카운터가 없습니다."); rt.Sound(SoundKind.Deny); return; }
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("플라스마 권총은 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            Card t = rt.PickEnemy("플라스마 권총 — 피해 1", true, true, true);   // 공격이 아니라 경호 무시
            if (t == null) return;
            card.Exhausted = true;
            card.Counters--;
            rt.Say($"플라스마 권총: {t.Name}에게 피해 1 (충전 {card.Counters})");
            rt.DealDamage(t, 1, "플라스마 권총");
            // 구간18 E3 — Uses 마지막 카운터 제거 시 버린다.
            if (card.Counters <= 0) rt.DiscardFromPlay(card, "플라스마 권총");
        }
    }

    /// <summary>20029 — 승무원 숙소: 소진 → 일상 면 하나의 피해 1 치료.</summary>
    [CardHandler("20029", Trigger = CardTrigger.Activate)]
    public sealed class VnmActivate_20029 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("승무원 숙소는 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            if (rt.Form != Form.AlterEgo) { rt.Say("승무원 숙소는 일상 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            var list = rt.Game.Players.Where(p => !p.Defeated && p.Identity != null && p.Form == Form.AlterEgo)
                .Select(p => p.Identity).ToList();
            if (list.Count == 0) { rt.Say("승무원 숙소: 일상 면이 없습니다."); return; }   // 피해 없어도 빈 사용 허용
            Card t = Wave3HeroUtil.ChooseFrom(rt, "승무원 숙소 — 치료할 일상 면", list);
            if (t == null) return;
            card.Exhausted = true;
            rt.Say($"승무원 숙소: {t.Name}의 피해 1 치료");
            rt.Heal(t, 1);
        }
    }

    // ══════════════════════════════════════════════════════════════ 동료 · 조우

    /// <summary>20016 — 스타로드(동료): 등장 뒤 자신에게 뒷면 조우 1장.</summary>
    [CardHandler("20016", Trigger = CardTrigger.AllyEnter)]
    public sealed class VnmAlly_20016 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            rt.Game.Wave3GiveFacedownEncounter(rt.Active, "스타로드(동료)");
        }
    }

    /// <summary>20025 — 격노한 심비오트: ★로 등장하면 교전 상태로 놓는다.</summary>
    [CardHandler("20025", Trigger = CardTrigger.Boost)]
    public sealed class VnmBoost_20025 : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Say("격노한 심비오트(★): 이 하수인을 당신과 교전하는 상태로 플레이에 놓습니다.");
            rt.Game.PutMinion(boost, false);   // v3.15.8 — ★부스트: put into play
        }
    }

    /// <summary>20023 — 지배권 다툼(의무) 두 번째 선택지: 격노한 심비오트를 놓거나 쇄도.</summary>
    [CardHandler("20023", Trigger = CardTrigger.Obligation)]
    public sealed class VnmObligation_20023 : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card card)
        {
            // 웨이브3 재검사 — 원문은 "set-aside copy"만 놓는다. 덱·버린 더미에서 찾지 않고,
            // 교전 상대는 첫 번째 플레이어다.
            Card minion = null;
            foreach (Card c in rt.Game.SetAside.ToList())
            {
                if (c.Def.Code != "20025") continue;
                minion = c;
                rt.Game.SetAside.Remove(c);
                break;
            }
            if (minion != null)
            {
                rt.Say("지배권 다툼: 격노한 심비오트를 첫 번째 플레이어와 교전하는 상태로 놓습니다.");
                rt.Game.PutMinionForFirstPlayer(minion, false);   // put into play
            }
            else
            {
                rt.Say("지배권 다툼: 격노한 심비오트가 없어 쇄도합니다.");
                rt.Game.Surge("지배권 다툼");
            }
            card.Zone = Zone.EncounterDiscard;
            rt.Game.EncounterDiscard.Add(card);
        }
    }
}
