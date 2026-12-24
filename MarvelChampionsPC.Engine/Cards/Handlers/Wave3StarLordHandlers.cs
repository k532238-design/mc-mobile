using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    /// <summary>
    /// v2.8 (Wave 3 3/3) — 스타로드 영웅 팩(17001~17031) 카드 효과.
    /// 핸들러는 팩 미지정(Pack = null)이라 코어 디스패처가 그대로 부른다 — 코어에 같은 코드의 처리가 없다.
    /// </summary>
    public static class Wave3HeroUtil
    {
        public static bool IsHero(CardRuntime rt) { return rt.Form == Form.Hero; }

        public static bool Traits(Card c, string t)
        {
            return c != null && c.Def != null && MarvelChampionsPC.Engine.Game.TraitsContain(c.Def.Traits ?? "", t);
        }

        /// <summary>
        /// 덱에서 조건에 맞는 카드 1장을 찾아 손으로. 없으면 null.
        /// v3.15.17 — RRG v1.8 p.39 SEARCH: 덱의 일부라도 탐색하면 그 덱 전체를 섞는다.
        ///   찾지 못해도 덱은 탐색했으므로 섞는다(전에는 찾았을 때만 섞었다).
        /// </summary>
        public static Card SearchDeckToHand(CardRuntime rt, Func<Card, bool> pred, string label)
        {
            Card found = null;
            foreach (Card c in rt.Deck.ToList())
            {
                if (!pred(c)) continue;
                found = c;
                rt.Deck.Remove(c);
                break;
            }
            if (found == null)
            {
                rt.Game.Shuffle(rt.Deck);
                rt.Say($"{label}: 덱에서 찾는 카드가 없습니다. (덱을 섞습니다.)");
                return null;
            }
            found.Zone = Zone.Hand;
            rt.Hand.Add(found);
            rt.Game.Shuffle(rt.Deck);
            rt.Say($"{label}: '{found.Name}'을(를) 덱에서 찾아 손에 넣습니다.");
            return found;
        }

        public static void DiscardRandomHand(CardRuntime rt, string reason)
        {
            if (rt.Hand.Count == 0) { rt.Say($"{reason}: 손패가 없습니다."); return; }
            Card lost = rt.Hand[rt.Game.Rng.Next(rt.Hand.Count)];
            rt.DiscardCardFromHand(lost, reason);
            rt.Say($"{reason}: 손에서 {lost.Name}을(를) 무작위로 버립니다.");
        }

        public static void DiscardTopDeck(CardRuntime rt, int n, string reason)
        {
            for (int i = 0; i < n && rt.Deck.Count > 0; i++)
            {
                Card c = rt.Game.TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                if (c == null) break;
                rt.Say($"{reason}: 덱 맨 위 {c.Name}을(를) 버립니다.");
            }
        }

        /// <summary>후보 중 하나를 고른다(한 장이면 그대로).
        /// <paramref name="mandatory"/>면 취소 자체가 없다(2026-12-24 — 취소하면
        /// 호출처가 첫 후보를 대신 고르는 강제 선택용). UI 누수로 취소가 돌아오면 첫 후보.</summary>
        public static Card ChooseFrom(CardRuntime rt, string title, List<Card> candidates, string detail = null, bool mandatory = false)
        {
            if (candidates == null || candidates.Count == 0) return null;
            if (candidates.Count == 1) return candidates[0];
            var p = new ChoicePrompt
            {
                Title = title, Message = detail ?? "",
                Cancelable = !mandatory, CancelLabel = mandatory ? null : "취소"
            };
            foreach (Card c in candidates) p.Add(c.Name + (c.MaxHp > 0 ? $" (HP {c.MaxHp - c.Damage}/{c.MaxHp})" : ""), c);
            int i = rt.Choose(p);
            if (i < 0 || i >= p.Options.Count) return mandatory ? candidates[0] : null;
            return (Card)p.Options[i].Tag;
        }

        public static List<Card> MyCharacters(CardRuntime rt)
        {
            var list = new List<Card>();
            if (rt.Identity != null) list.Add(rt.Identity);
            list.AddRange(rt.Play.Where(c => c.Def.Kind == CardType.Ally));
            return list;
        }

        public static int GuardianCount(CardRuntime rt)
        {
            return MyCharacters(rt).Count(c => rt.HasTrait(c, "Guardian"));
        }
    }

    // ══════════════════════════════════════════════════════════════ 스타로드 이벤트

    /// <summary>17003 — 대담한 탈출: 뒷면 조우 1장 → 히어로 준비 + 카드 1장.</summary>
    [CardHandler("17003", Trigger = CardTrigger.Event)]
    public sealed class StldEvent_17003 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("대담한 탈출은 히어로 형태에서만 사용할 수 있습니다."); return; }
            if (!rt.Game.Wave3GiveFacedownEncounter(rt.Active, "대담한 탈출")) return;
            rt.TryReady(rt.Identity, "준비");
            rt.Say("대담한 탈출: 히어로가 준비됩니다.");
            rt.Draw(1);
        }
    }

    /// <summary>17004 — 배짱 승부: 위협 2 + 뒷면 조우 1장당 2.</summary>
    [CardHandler("17004", Trigger = CardTrigger.Event)]
    public sealed class StldEvent_17004 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("배짱 승부는 히어로 형태에서만 사용할 수 있습니다."); return; }
            int amount = 2 + 2 * rt.Game.FacedownEncounterCount;
            Card sch = rt.PickSchemeForThreatRemoval(amount, true); // 구간17 E2 (thwart) 순찰 필터
            if (sch == null) return;
            rt.Say($"배짱 승부: 위협 {amount} 제거 (뒷면 조우 {rt.Game.FacedownEncounterCount}장)");
            rt.RemoveThreat(sch, amount, "배짱 승부", true);
        }
    }

    /// <summary>17005 — 슬라이딩 사격: 엘리먼트 건 필요, 피해 5 + 뒷면 조우 1장당 2.</summary>
    [CardHandler("17005", Trigger = CardTrigger.Event)]
    public sealed class StldEvent_17005 : IEventCardHandler, IPlayBlockHandler
    {
        public string BlockReason(CardRuntime rt, Card card)
        {
            if (!rt.Play.Any(c => c.Def.Code == "17007"))
                return "슬라이딩 사격은 '엘리먼트 건'을 조종하고 있을 때만 플레이할 수 있습니다.";
            return null;
        }

        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            int amount = 5 + 2 * rt.Game.FacedownEncounterCount;
            Card t = rt.PickEnemy("슬라이딩 사격");
            if (t == null) return;
            rt.Animate(AnimKind.HeroStrike, t.Uid, amount.ToString());
            rt.Pause(240);
            rt.Say($"슬라이딩 사격: 피해 {amount} (뒷면 조우 {rt.Game.FacedownEncounterCount}장)");
            rt.StrikeAndRetaliate(rt.Identity, t, amount, "슬라이딩 사격", true);
        }
    }

    /// <summary>17028 — 급강하 폭격: 피해 7 + 다른 적 각각 1.</summary>
    [CardHandler("17028", Trigger = CardTrigger.Event)]
    public sealed class StldEvent_17028 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            Card t = rt.PickEnemy("급강하 폭격");
            if (t == null) return;
            rt.Animate(AnimKind.HeroStrike, t.Uid, "7");
            rt.Pause(240);
            var others = rt.Enemies.Where(e => e != t).ToList(); // 구간17 P8 단계 전환 새 빌런 제외, 보복은 현행
            rt.StrikeAndRetaliate(rt.Identity, t, 7, "급강하 폭격", true);
            foreach (Card e in others)
            {
                if (rt.GameEnded) return;
                if (e == t) continue;
                rt.Say($"급강하 폭격: {e.Name}에게 피해 1점");
                // 웨이브3 재검사 — 공격 능력이라 다른 적도 공격 대상이다(보복 받음).
                rt.StrikeAndRetaliate(rt.Identity, e, 1, "급강하 폭격", false);
            }
        }
    }

    /// <summary>17029 — 민첩한 비행: 음모들에서 총 위협 5까지 제거(나눠서).</summary>
    [CardHandler("17029", Trigger = CardTrigger.Event)]
    public sealed class StldEvent_17029 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            int left = 5;
            int guard = 0;
            while (left > 0 && guard++ < 5 && !rt.GameEnded)
            {
                List<Card> schemes = new List<Card>();
                if (rt.MainScheme != null && rt.Threat > 0) schemes.Add(rt.MainScheme);
                schemes.AddRange(rt.SideSchemes.Where(s => s.Threat > 0));
                if (schemes.Count == 0) break;
                // 구간17 E2·E6 — (thwart) 순찰 필터 + "up to 5"라 중간에 멈출 수 있다.
                // 두 번째부터는 취소가 플레이 롤백이 되지 않게 SuppressPlayCancelDepth로 감싼다.
                Card sch;
                if (left < 5) rt.Game.SuppressPlayCancelDepth++;
                try { sch = rt.Game.PickSchemeForThreatRemoval(left, true, $"남은 제거량 {left}/5", false); }
                finally { if (left < 5) rt.Game.SuppressPlayCancelDepth--; }
                if (sch == null) break;
                int now = rt.Game.SchemeThreatOf(sch);
                int maxUse = Math.Min(left, Math.Max(1, now));
                int use = maxUse;
                if (maxUse > 1)
                {
                    var ap = new ChoicePrompt { Title = "민첩한 비행", Message = $"{sch.Name}에서 위협을 몇 개 제거할까요? (남은 총량 {left})", PreviewCode = "17029", Cancelable = false };
                    for (int n = 1; n <= maxUse; n++) ap.Add($"위협 {n} 제거", n);
                    int ai = rt.Choose(ap);
                    if (ai >= 0) use = (int)ap.Options[ai].Tag;
                }
                rt.RemoveThreat(sch, use, "민첩한 비행", true);
                left -= use;
            }
            rt.Say($"민첩한 비행: 위협 {5 - left} 제거");
        }
    }

    /// <summary>17030 — 항상 대비: 히어로 준비 + 메인 음모 위협 2.</summary>
    [CardHandler("17030", Trigger = CardTrigger.Event)]
    public sealed class StldEvent_17030 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            rt.TryReady(rt.Identity, "준비");
            rt.Say("항상 대비: 히어로가 준비됩니다.");
            if (rt.Threat > 0) rt.RemoveThreat(rt.MainScheme, 2, "항상 대비", ThreatRemovalSource.Direct); // 구간17 P7 라벨 없는 제거는 저지 아님
        }
    }

    /// <summary>17014 — 공중 우위: 비행 캐릭터 수만큼 적에게 피해 3.</summary>
    [CardHandler("17014", Trigger = CardTrigger.Event)]
    public sealed class StldEvent_17014 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            int x = 0;
            if (rt.Aerial) x++;
            x += rt.Play.Count(c => c.Def.Kind == CardType.Ally && rt.HasTrait(c, "Aerial"));
            if (x <= 0) { rt.Say("공중 우위: 비행 캐릭터가 없습니다."); return; }
            var chosen = new List<Card>();
            for (int i = 0; i < x; i++)
            {
                if (rt.GameEnded) return;
                // 구간17 E5 — "up to X"라 한 명만 골라 중단 가능. 두 번째부터 취소는 롤백 아님.
                Card t;
                if (chosen.Count > 0) rt.Game.SuppressPlayCancelDepth++;
                try { t = rt.PickEnemy($"공중 우위 ({i + 1}/{x}) — 피해 3", true, true, true, chosen); } // 공격이 아니라 경호 무시
                finally { if (chosen.Count > 0) rt.Game.SuppressPlayCancelDepth--; }
                if (t == null) break;
                chosen.Add(t);
                rt.Animate(AnimKind.HeroStrike, t.Uid, "3");
                rt.DealDamage(t, 3, "공중 우위");
            }
        }
    }

    /// <summary>17015 — 영광의 불꽃: 가디언 캐릭터 +2/+2, 페이즈 끝 피해 1.</summary>
    [CardHandler("17015", Trigger = CardTrigger.Event)]
    public sealed class StldEvent_17015 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            // 웨이브3 재검사 — 원문 "Each [[Guardian]] character"라 조종자 제한이 없다(전 플레이어).
            var list = new List<Card>();
            foreach (var pl in rt.Game.PlayersInPlayerOrder())
            {
                if (pl.Defeated) continue;
                if (pl.Identity != null && rt.HasTrait(pl.Identity, "Guardian")) list.Add(pl.Identity);
                list.AddRange(pl.Play.Where(c => c.Def.Kind == CardType.Ally && rt.HasTrait(c, "Guardian")));
            }
            rt.Game.Wave3FlameActiveCount++; // 구간17 A4
            // v3.15.16 — 라운드 1장 한도는 공용 게이트(CardSystem.DispatchCore)가 개시 시점에 차감한다.
            //   (전에는 여기서 Wave3OnceUsed 에 넣었으나, 효과가 없을 때(가디언 없음)는 소진되지 않았다 —
            //   RRG p.26-27 Limit: 카드를 플레이한 것만으로 한도에 counts 된다.)
            foreach (Card c in list)
            {
                rt.Game.W5FAddPhaseTemp(c, 2, 2);   // 구간5B — 이번 페이즈
                rt.Game.Wave3FlameTargets.Add(c);
                rt.Say($"영광의 불꽃: {c.Name}이(가) 이번 페이즈 저지 +2, 공격 +2");
            }
        }
    }

    /// <summary>17016 — 준비하라: 동료 하나를 준비시킨다.</summary>
    [CardHandler("17016", Trigger = CardTrigger.Event)]
    public sealed class StldEvent_17016 : IEventCardHandler
    {
        public void ResolveEvent(CardRuntime rt, Card card, PaymentResult pay)
        {
            var allies = rt.Game.AllPlay.Where(c => c.Def.Kind == CardType.Ally && c.Exhausted).ToList(); // 구간17 A3 // "an ally" — 다른 플레이어 동료도 가능
            if (allies.Count == 0) { rt.Say("준비하라: 준비할 동료가 없습니다."); return; }
            Card ally = Wave3HeroUtil.ChooseFrom(rt, "준비하라 — 준비할 동료", allies);
            if (ally == null) { rt.Game.AbortPlayIfCanceled(-1); return; } // 구간17 P6 취소=플레이 롤백
            rt.TryReady(ally, "준비");
            rt.Say($"준비하라: {ally.Name}이(가) 준비됩니다.");
        }
    }

    // ══════════════════════════════════════════════════════════════ 스타로드 발동

    /// <summary>17007 — 엘리먼트 건: 소진 + 자원 1 → 피해 3(관통).</summary>
    [CardHandler("17007", Trigger = CardTrigger.Activate)]
    public sealed class StldActivate_17007 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("엘리먼트 건은 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("엘리먼트 건은 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            Card t = rt.PickEnemy("엘리먼트 건 — 피해 3 (관통)");
            if (t == null) return;
            var opts = rt.Game.BuildPaymentOptions(null);
            if (opts.Count == 0) { rt.Say("엘리먼트 건: 소비할 자원이 없습니다."); rt.Sound(SoundKind.Deny); return; }
            var req = new PaymentRequest
            {
                Title = "엘리먼트 건",
                Message = "원하는 자원 1개를 소비합니다.",
                Card = card.Def,
                Cost = 1
            };
            req.Options.AddRange(opts);
            PaymentResult pay = rt.Game.Ui.Pay(req);
            if (pay == null || pay.Cancelled) return;
            rt.Game.ApplyPayment(pay, 1);
            card.Exhausted = true;
            rt.Animate(AnimKind.HeroStrike, t.Uid, "3");
            rt.Pause(220);
            rt.Say("엘리먼트 건: 피해 3 (관통)");
            rt.StrikeAndRetaliate(rt.Identity, t, 3, "엘리먼트 건", true, false, true); // 구간17 A1 관통
        }
    }

    /// <summary>17021 — C.I.T.T.: 소진 + 자원 2 → 가디언 캐릭터 하나를 준비.</summary>
    [CardHandler("17021", Trigger = CardTrigger.Activate)]
    public sealed class StldActivate_17021 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (card.Exhausted) { rt.Say("C.I.T.T.는 이미 소진되었습니다."); rt.Sound(SoundKind.Deny); return; }
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("C.I.T.T.는 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            var list = new List<Card>();
            foreach (var pl in rt.Game.PlayersInPlayerOrder())
            {
                if (pl.Defeated) continue;
                if (pl.Identity != null && rt.HasTrait(pl.Identity, "Guardian")) list.Add(pl.Identity);
                list.AddRange(pl.Play.Where(c => c.Def.Kind == CardType.Ally && rt.HasTrait(c, "Guardian")));
            }
            if (list.Count == 0) { rt.Say("C.I.T.T.: 준비시킬 가디언 캐릭터가 없습니다."); return; }
            Card ch = Wave3HeroUtil.ChooseFrom(rt, "C.I.T.T. — 준비할 가디언", list);
            if (ch == null) return;
            var opts = rt.Game.BuildPaymentOptions(null);
            if (opts.Count == 0) { rt.Say("C.I.T.T.: 소비할 자원이 없습니다."); rt.Sound(SoundKind.Deny); return; }
            var req = new PaymentRequest
            {
                Title = "C.I.T.T.",
                Message = "원하는 자원 2개를 소비합니다.",
                Card = card.Def,
                Cost = 2
            };
            req.Options.AddRange(opts);
            PaymentResult pay = rt.Game.Ui.Pay(req);
            if (pay == null || pay.Cancelled) return;
            rt.Game.ApplyPayment(pay, 2);
            card.Exhausted = true;
            rt.TryReady(ch, "준비");
            rt.Say($"C.I.T.T.: {ch.Name}이(가) 준비됩니다.");
        }
    }

    /// <summary>17023 — 맥동 수류탄: 버리고 조우 덱 맨 위 2장 → 부스트 아이콘만큼 피해.</summary>
    [CardHandler("17023", Trigger = CardTrigger.Activate)]
    public sealed class StldActivate_17023 : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card)
        {
            if (!Wave3HeroUtil.IsHero(rt)) { rt.Say("맥동 수류탄은 히어로 형태에서만 사용할 수 있습니다."); rt.Sound(SoundKind.Deny); return; }
            Card t = rt.PickEnemy("맥동 수류탄 — 적 하나");
            if (t == null) return;
            rt.DiscardFromPlay(card, "맥동 수류탄");
            int icons = 0;
            for (int i = 0; i < 2; i++)
            {
                Card top = rt.Game.TopEncounter();
                if (top == null) break;
                icons += top.Def.Boost;
                rt.Say($"맥동 수류탄: {top.Name} 공개 (부스트 {top.Def.Boost})");
                rt.Game.ToEncounterDiscard(top);
            }
            rt.Say($"맥동 수류탄: {t.Name}에게 피해 {icons}");
            // 웨이브3 재검사 — Hero Action (attack)이라 보복을 받는다(아이콘 0이어도 공격은 해결됨).
            rt.StrikeAndRetaliate(rt.Identity, t, icons, "맥동 수류탄", false);
        }
    }

    // ══════════════════════════════════════════════════════════════ 동료 · 장착 · 자원

    /// <summary>17002 — 노바 프라임: 정예가 아닌 하수인 하나를 격파.</summary>
    [CardHandler("17002", Trigger = CardTrigger.AllyEnter)]
    public sealed class StldAlly_17002 : IAllyEnterHandler
    {
        public void OnEnterPlay(CardRuntime rt, Card ally)
        {
            // 웨이브3 재검사 — "After you play Nova Prime from your hand"라 놓기(put into play)로는 발동하지 않는다.
            if (!rt.Game.AllyEnteringFromHand) return;
            var list = rt.Minions.Where(m => !rt.HasTrait(m, "Elite")).ToList();
            if (list.Count == 0) { rt.Say("노바 프라임: 격파할 정예가 아닌 하수인이 없습니다."); return; }
            Card m = Wave3HeroUtil.ChooseFrom(rt, "노바 프라임 — 격파할 하수인", list);
            if (m == null) return;
            rt.Say($"노바 프라임: {m.Name}을(를) 격파합니다.");
            rt.Game.DefeatMinion(m);
        }
    }

    /// <summary>17019 — 레이저 블래스터: 가디언 동료에게 장착.</summary>
    [CardHandler("17019", Trigger = CardTrigger.Attach)]
    public sealed class StldAttach_17019 : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            var list = rt.Game.AllPlay.Where(c => c.Def.Kind == CardType.Ally && rt.HasTrait(c, "Guardian")
                && !c.Attachments.Any(a => a.Def.Code == "17019")).ToList();
            if (list.Count == 0) return false;
            Card host = Wave3HeroUtil.ChooseFrom(rt, "레이저 블래스터 — 가디언 동료", list);
            if (host == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = host;
            host.Attachments.Add(attachment);
            rt.Game.RecalcIdentity();
            rt.Say($"레이저 블래스터: {host.Name}에게 장착 (공격 +1, 압살)");
            return true;
        }
    }

    /// <summary>17031 — 향상된 인식: 소진 + 정신 카운터 → 정신 자원.</summary>
    [CardHandler("17031", Trigger = CardTrigger.Resource)]
    public sealed class StldResource_17031 : IResourceHandler
    {
        public bool AddResourceOption(CardRuntime rt, Card card, Card playing, List<ResourceOption> opts)
        {
            if (rt.Form != Form.Hero || card.Exhausted || card.Counters <= 0 || rt.Game.IsTextBlanked(card)) return false; // 구간17 A2 // Hero Resource
            opts.Add(new ResourceOption
            {
                Id = "upg:" + card.Uid,
                Label = card.Name + $" (정신 1, 카운터 {card.Counters})",
                Type = "mental",
                Value = 1,
                Card = card,
                Source = "upgrade"
            });
            return true;
        }
    }

    /// <summary>17027 — 스파르토이의 간계: 무작위 손패 1장 버리기 + 피해 1 + 메인 음모 위협 1.</summary>
    [CardHandler("17027", Trigger = CardTrigger.Treachery)]
    public sealed class StldTreachery_17027 : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            Wave3HeroUtil.DiscardRandomHand(rt, "스파르토이의 간계");
            if (rt.Identity != null) rt.DealDamage(rt.Identity, 1, "스파르토이의 간계");
            rt.Game.PlaceThreat(rt.MainScheme, 1, "스파르토이의 간계");
            rt.Say("스파르토이의 간계: 피해 1 · 메인 음모 위협 1");
        }
    }

    /// <summary>17024 — 유배(의무) 두 번째 선택지.</summary>
    [CardHandler("17024", Trigger = CardTrigger.Obligation)]
    public sealed class StldObligation_17024 : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card card)
        {
            Card gun = rt.Play.FirstOrDefault(c => c.Def.Code == "17007");
            if (gun != null)
            {
                rt.DiscardFromPlay(gun, "유배");
                rt.Say("유배: 엘리먼트 건을 버립니다.");
            }
            else
            {
                rt.Game.PlaceThreat(rt.MainScheme, 3, "유배");
                rt.Say("유배: 엘리먼트 건이 없어 메인 음모에 위협 3을 놓습니다.");
            }
            card.Zone = Zone.EncounterDiscard;
            rt.Game.EncounterDiscard.Add(card);
            rt.Say("유배: 이 의무 카드를 버립니다.");
        }
    }
}
