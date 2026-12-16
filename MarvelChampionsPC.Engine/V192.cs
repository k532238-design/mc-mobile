using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>v1.9.2 — 3면 영웅(앤트맨·와스프)의 크기. Form 은 히어로/일상을 그대로 쓰고,
    /// 타이니·자이언트는 모두 Form.Hero 로 취급한다(기존 폼 판정 호환).</summary>
    public enum HeroSize { Normal, Tiny, Giant }

    /// <summary>
    /// v1.9.2 — 앤트맨 · 와스프 · 퀵실버 · 스칼렛 위치.
    ///  · 3면 변신(일상 / 타이니 / 자이언트)과 형태 전환 반응
    ///  · 기본 능력 뒤의 초고속(퀵실버) · 부스트 아이콘 조작(스칼렛 위치)
    ///  · 네 영웅의 카드 처리기
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 3면 영웅
        // v2.0 Phase 1 — Size · TinyHeroDef · GiantHeroDef · IsThreeForm · HeroIs · IsTiny · IsGiant ·
        // V192* 플래그 · V192MagicSuspension 은 Players.cs 의 PlayerState 로 이동(호환 프로퍼티는 Players.cs).

        /// <summary>셋업 — 3면 영웅이면 자이언트 면 카드를 준비한다.</summary>
        private void SetupV192Identity()
        {
            Size = HeroSize.Normal;
            GiantHeroDef = null;
            TinyHeroDef = null;
            if (HeroDef == null) return;
            string code = HeroDef.Code;
            if (code == "12001a" || code == "13001a")
            {
                TinyHeroDef = HeroDef;
                GiantHeroDef = CardDatabase.Get(code.Substring(0, code.Length - 1) + "c");
                if (GiantHeroDef == null) { TinyHeroDef = null; GiantHeroDef = null; }
            }
        }

        /// <summary>상황 파악 · 패기 같은 '이번 페이즈/라운드' 보정을 지운다.</summary>
        private void ResetV192TurnBonuses()
        {
            V192HandBonus = 0;
            V192TurnAtk = 0;
            V192TurnThw = 0;
        }

        /// <summary>
        /// 히어로 형태로 전환한다(3면 영웅 전용). giant=true 면 자이언트, false 면 타이니.
        /// 원작: 일상 → 히어로는 어느 면이든 고를 수 있고, 타이니 ↔ 자이언트 전환도 형태 전환이다.
        /// </summary>
        public void ChangeHeroForm(bool giant)
        {
            if (!RequirePlayerPhase()) return;
            if (!IsThreeForm) { FlipForm(); return; }
            if (TiedUpInPlay) { Say("꽁꽁 묶인: 형태를 바꿀 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Form == Form.Hero && Size == (giant ? HeroSize.Giant : HeroSize.Tiny))
            {
                Say("이미 그 형태입니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (FormChangedThisRound)
            {
                Say("이번 라운드에는 이미 형태를 바꿨습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            ApplyHeroForm(giant ? HeroSize.Giant : HeroSize.Tiny);
            FormChangedThisRound = true;
            OnFormChanged();
            Wave2OnFormChanged();
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();
            V192AfterFormChange();
        }

        /// <summary>
        /// 카드 효과로 형태를 바꾼다 — 원작 FAQ: 카드 능력에 의한 전환은 '턴당 1회' 제한을 쓰지 않는다.
        /// (크기 변경·군집 전술·급속 성장)
        /// </summary>
        public void ChangeHeroFormByEffect(bool giant)
        {
            if (!IsThreeForm) return;
            ApplyHeroForm(giant ? HeroSize.Giant : HeroSize.Tiny);
            OnFormChanged();
            Wave2OnFormChanged();
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();
            V192AfterFormChange();
        }

        /// <summary>카드 효과로 일상 형태로 전환한다 — '턴당 1회' 제한을 쓰지 않는다.</summary>
        public void ChangeToAlterEgoByEffect()
        {
            if (!IsThreeForm) return;
            ApplyHeroForm(HeroSize.Normal);
            OnFormChanged();
            Wave2OnFormChanged();
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();
            V192AfterFormChange();
        }

        /// <summary>일상 형태로 전환한다(3면 영웅 전용).</summary>
        public void ChangeToAlterEgo()
        {
            if (!RequirePlayerPhase()) return;
            if (!IsThreeForm) { FlipForm(); return; }
            if (TiedUpInPlay) { Say("꽁꽁 묶인: 형태를 바꿀 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Form == Form.AlterEgo) { Say("이미 일상 형태입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (FormChangedThisRound)
            {
                Say("이번 라운드에는 이미 형태를 바꿨습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            ApplyHeroForm(HeroSize.Normal);
            FormChangedThisRound = true;
            OnFormChanged();
            Wave2OnFormChanged();
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();
            V192AfterFormChange();
        }

        /// <summary>
        /// 형태를 실제로 바꾼다 — 크기·히어로 카드(특성·능력치의 근거)를 함께 바꾼다.
        /// 일상으로 갈 때는 타이니 면을 기준 카드로 되돌린다(능력치는 일상에서 쓰지 않는다).
        /// </summary>
        private void ApplyHeroForm(HeroSize size)
        {
            Size = size;
            if (size == HeroSize.Normal)
            {
                Form = Form.AlterEgo;   // v3.13.4 — Form 세터가 Identity.Def = AlterDef 까지 맞춘다
                if (TinyHeroDef != null) HeroDef = TinyHeroDef;
            }
            else
            {
                Form = Form.Hero;
                CardDef face = size == HeroSize.Giant ? GiantHeroDef : TinyHeroDef;
                HeroDef = face;
                Identity.Def = face;
            }
            RecalcIdentity();
            Say(size == HeroSize.Giant
                ? $"변신! {HeroName} (자이언트 형태, 손패 {MaxHandSize})"
                : size == HeroSize.Tiny
                    ? $"변신! {HeroName} (타이니 형태, 손패 {MaxHandSize})"
                    : $"{AlterName}(으)로 돌아갑니다 (일상 형태, 손패 {MaxHandSize})");
            Ui.Animate(AnimKind.Banner, null,
                size == HeroSize.Giant ? "자이언트!" : size == HeroSize.Tiny ? "타이니!" : AlterName);
        }

        /// <summary>형태를 바꾼 뒤의 인쇄된 반응 — 앤트맨의 세 면, 와스프의 면, 마법적 정지 등.</summary>
        private void V192AfterFormChange()
        {
            if (GameEnded) return;
            if (HeroTriggersBlocked) return;   // v3.5 27153 — 히어로 기본 본문의 유발 능력 차단
            string tiny = TinyHeroDef != null ? TinyHeroDef.Code : "";
            if (tiny == "12001a")
            {
                // 웨이브2 재검사(앤트맨) — 아이덴티티·헬멧 반응은 원문이 "Response"라 선택 반응이다(강제 아님).
                if (IsTiny && AskOptionalResponse("작은 골칫거리", "음모 하나에서 위협 1을 제거할까요?", "12001a"))
                {
                    Card sch = PickSchemeForThreatRemoval(1);
                    if (sch != null) RemoveThreat(sch, 1, "작은 골칫거리");
                }
                else if (IsGiant && AskOptionalResponse("거대한 골칫거리", "적 하나에게 피해 1을 줄까요?", "12001c"))
                {
                    Card target = PickEnemy("거대한 골칫거리 — 피해 1", true, true, true);
                    if (target != null)
                    {
                        Say("거대한 골칫거리: 적 하나에게 피해 1");
                        DealDamage(target, 1, false, "거대한 골칫거리");
                    }
                }
                else if (!IsTiny && !IsGiant && Identity.Damage > 0 &&
                         AskOptionalResponse("휴식할 시간", "스콧 랭의 피해 1을 치료할까요?", "12001b"))
                {
                    Say("휴식할 시간: 스콧 랭의 피해 1 치료");
                    Heal(Identity, 1);
                }
                // 12008 앤트맨의 헬멧 — 자이언트: 피해 2 치료 / 타이니: 카드 1장
                Card helmet = Play.FirstOrDefault(c => c.Def.Code == "12008");
                if (helmet != null && !IsTextBlanked(helmet) && (IsGiant || IsTiny) &&
                    AskOptionalResponse("앤트맨의 헬멧",
                        IsGiant ? "히어로의 피해 2를 치료할까요?" : "카드 1장을 뽑을까요?", "12008"))
                {
                    if (IsGiant) { Say("앤트맨의 헬멧: 피해 2 치료"); Heal(Identity, 2); }
                    else { Say("앤트맨의 헬멧: 카드 1장"); DrawToHand(1); }
                }
            }
            // 거인의 힘(12009) — 자이언트로 전환한 뒤 이번 턴 공격 +1. 사본마다 따로 격발한다.
            if (IsGiant)
            {
                foreach (Card gs in Play.Where(c => c.Def.Code == "12009" && !IsTextBlanked(c)).ToList())
                {
                    if (!AskOptionalResponse("거인의 힘", "이번 턴 공격 +1을 얻을까요?", "12009")) continue;
                    V192TurnAtk += 1;
                    Say("거인의 힘: 이번 턴 공격 +1");
                }
            }
            V192OfferMoxie();
            // 13014 기습 · 12031/13033 등 '형태를 바꾼 뒤' 반응
            V192OfferAfterFormChangeCards();
        }

        /// <summary>선택 반응("Response") 사용 여부 창 — 웨이브2 재검사(앤트맨).</summary>
        private bool AskOptionalResponse(string title, string message, string code)
        {
            if (GameEnded) return false;
            var p = new ChoicePrompt { Title = title, Message = message, PreviewCode = code };
            p.Add("반응 사용");
            p.Add("넘어간다");
            return Choose(p) == 0;
        }

        /// <summary>
        /// 패기(12016) — 형태를 바꾼 뒤 +1/+1/+1 (이번 라운드).
        /// v3.15.18 — 항목 E: 원문이 "Hero Response: After you change form..."이라 공용 격발
        /// 큐에 Response 등급으로 태그해 해결한다(RRG p.5 4단계). 조우 공개 도중 형태가
        /// 바뀌면 공개가 끝날 때까지 대기했다가 해결된다(RRG p.38 — 공개 과정의 반응은
        /// 공개 1~4단계가 끝난 뒤에 해결). 뒤이어 묻는 형태 전환 반응(기습 등)도 같은
        /// Response 등급이라 대기 큐 안 접수 순서가 옛 순서(패기 먼저)를 유지한다.
        /// </summary>
        private void V192OfferMoxie()
        {
            // 웨이브2 재검사(앤트맨) — 원문이 "Hero Response"라 일상 형태로 전환한 뒤에는 쓸 수 없다.
            if (Form != Form.Hero) return;
            Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "12016");
            if (ev == null || GameEnded) return;
            int cost = ComputeCost(ev.Def);
            if (!CanAfford(cost)) return;
            ResolveSingleOfferViaQueue(new ReactionOffer
            {
                Label = "사용한다 — 이번 라운드 +1/+1/+1",
                Detail = ev.Name + " (손패)",
                Card = ev,
                Code = "12016",
                Title = "패기",
                Message = "형태를 바꿨습니다. 패기를 내서 저지·공격·방어 +1을 얻을까요?",
                Available = () =>
                {
                    Card card = HandLikeCards().FirstOrDefault(c => c.Def.Code == "12016");
                    return !GameEnded && card != null && CanAfford(ComputeCost(card.Def));
                },
                Use = () =>
                {
                    Card card = HandLikeCards().FirstOrDefault(c => c.Def.Code == "12016");
                    if (card == null) return false;
                    if (!V192PayAndPlay(card)) return false;
                    V192RoundAtk += 1; V192RoundThw += 1; V192RoundDef += 1;
                    Say("패기: 이번 라운드 저지·공격·방어 +1");
                    Ui.Animate(AnimKind.Banner, null, "패기!");
                    Ui.Refresh();
                    return true;
                }
            }, "형태를 바꾼 뒤", TriggerKind.Response);
        }

        /// <summary>형태 전환 뒤 손패에서 낼 수 있는 반응 카드(기습 등)를 한 창에 모은다.</summary>
        private void V192OfferAfterFormChangeCards()
        {
            if (GameEnded || Form != Form.Hero) return;
            var offers = new List<ReactionOffer>();
            if (HandLikeCards().Any(c => c.Def.Code == "13014"))
            {
                offers.Add(new ReactionOffer
                {
                    Name = "기습",
                    Label = "적 하나에게 피해 3 (육체 자원이면 4)",
                    Card = HandLikeCards().First(c => c.Def.Code == "13014"),
                    Title = "기습",
                    Message = "형태를 바꿨습니다. 기습을 사용할까요?",
                    Available = () => HandLikeCards().Any(c => c.Def.Code == "13014") && CanAfford(ComputeCost(CardDatabase.Get("13014"))),
                    Use = () =>
                    {
                        Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "13014");
                        if (ev == null) return false;
                        PaymentResult pay = V192PayCard(ev);
                        if (pay == null) return false;
                        Card target = PickEnemy("기습 — 공격 대상", true, true, true);
                        if (target == null) return true;
                        int dmg = pay.HasType("physical") ? 4 : 3;
                        Say($"기습: {target.Name}에게 피해 {dmg}");
                        Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
                        Ui.Pause(240);
                        StrikeAndRetaliate(Identity, target, dmg, "기습", false);
                        return true;
                    }
                });
            }
            if (HandLikeCards().Any(c => c.Def.Code == "12031"))
            {
                offers.Add(new ReactionOffer
                {
                    Name = "법을 집행하다",
                    Label = "음모 하나에서 위협 3 (정신 자원이면 4)",
                    Card = HandLikeCards().First(c => c.Def.Code == "12031"),
                    Title = "법을 집행하다",
                    Message = "형태를 바꿨습니다. 법을 집행하다를 사용할까요?",
                    Available = () => HandLikeCards().Any(c => c.Def.Code == "12031") && CanAfford(ComputeCost(CardDatabase.Get("12031"))),
                    Use = () =>
                    {
                        Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "12031");
                        if (ev == null) return false;
                        PaymentResult pay = V192PayCard(ev);
                        if (pay == null) return false;
                        int amount = pay.HasType("mental") ? 4 : 3;
                        Card sch = PickSchemeForThreatRemoval(amount);
                        if (sch != null) RemoveThreat(sch, amount, "법을 집행하다" + (amount == 4 ? " (정신)" : ""), ThreatRemovalSource.HeroThwart);
                        return true;
                    }
                });
            }
            // 웨이브2 재검사 — 인내(13033): 형태를 바꾼 뒤 히어로에게 강인함. 전에는 제시 창이 없었다.
            if (HandLikeCards().Any(c => c.Def.Code == "13033"))
            {
                offers.Add(new ReactionOffer
                {
                    Name = "인내",
                    Label = "히어로에게 강인함 상태 카드를 준다",
                    Card = HandLikeCards().First(c => c.Def.Code == "13033"),
                    Title = "인내",
                    Message = "형태를 바꿨습니다. 인내를 사용해 강인함을 얻을까요?",
                    Available = () => HandLikeCards().Any(c => c.Def.Code == "13033") && CanAfford(ComputeCost(CardDatabase.Get("13033"))),
                    Use = () =>
                    {
                        Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "13033");
                        if (ev == null) return false;
                        if (!V192PayAndPlay(ev)) return false;
                        AddStatus(Identity, Status.Tough, "강인함");
                        Say("인내: 히어로에게 강인함");
                        return true;
                    }
                });
            }
            // v3.15.17 — 항목 I: 형태 전환 뒤 반응을 공용 큐로 해결한다(RRG p.5 4단계 Response —
            //   기습 13014·법을 집행하다 12031 원문이 모두 "Hero Response: After you change form").
            //   옛 직접 RunReactions("형태 전환")와 같은 창(한 장씩, 1장이면 그 카드 창).
            if (offers.Count > 0)
                ResolveOffersViaQueue(offers, "형태를 바꾼 뒤", TriggerKind.Response, "형태 전환");
        }

        /// <summary>
        /// 2026-12-16 제보 — 형태 전환 뒤 기습(13014, 공격 성향)을 내도 스파이더우먼
        /// 초인적 민첩이 안 떴다. 이 결제 경로만 '카드 플레이' 공용 훅을 안 타고 있었다.
        /// PayThenDiscard(Reactions.cs)와 같은 훅을 태운다. 효과가 취소됐으면 false.
        /// </summary>
        private bool V192AfterPaidCardPlayed(Card ev, PaymentResult pay)
        {
            if (pay != null) W6OnEventPayment(ev, pay);
            Wave3OnCardPlayed(ev);
            SmAfterCardPlayed(ev);
            Wave2OnAspectCardPlayed(ev);   // 스파이더우먼 초인적 민첩
            return !Wave1BEventPlayedSideEffects(ev);
        }

        /// <summary>비용을 지불하고 그 카드를 버린다(반응 카드 공용). 취소하면 false.</summary>
        private bool V192PayAndPlay(Card ev)
        {
            int cost = ComputeCost(ev.Def);
            PaymentResult paid = null;
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = ev.Def.Ko,
                    CardKo = ev.Def.Ko,
                    Message = $"비용 {cost}을(를) 지불할 카드를 고르세요.",
                    Card = ev.Def,
                    PlayingCard = ev,
                    Cost = cost
                };
                req.Options.AddRange(BuildPaymentOptions(ev));
                PaymentResult pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled) return false;
                ApplyPayment(pay, cost);
                paid = pay;
            }
            DiscardFromHand(ev);
            return V192AfterPaidCardPlayed(ev, paid);
        }

        /// <summary>반응 카드를 지불하고 버린 뒤 결제 결과를 돌려준다(취소하면 null).</summary>
        private PaymentResult V192PayCard(Card ev)
        {
            int cost = ComputeCost(ev.Def);
            PaymentResult pay = new PaymentResult();
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = ev.Def.Ko,
                    CardKo = ev.Def.Ko,
                    Message = $"비용 {cost}을(를) 지불할 카드를 고르세요.",
                    Card = ev.Def,
                    PlayingCard = ev,
                    Cost = cost
                };
                req.Options.AddRange(BuildPaymentOptions(ev));
                pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled) return null;
                ApplyPayment(pay, cost);
            }
            DiscardFromHand(ev);
            return V192AfterPaidCardPlayed(ev, pay) ? pay : null;
        }

        // ══════════════════════════════════════════════ 기본 능력 뒤 반응

        /// <summary>기본 능력(저지·공격·방어)을 쓴 뒤 — 퀵실버 초고속.</summary>
        private void V192AfterBasicPower()
        {
            // 웨이브2 재검사 — 급속 성장(13005) +2는 이번 사용만이라 여기서 되돌린다.
            if (Active != null && Active.V192RapidGrowthAtk) { V192TurnAtk -= 2; Active.V192RapidGrowthAtk = false; }
            if (Active != null && Active.V192RapidGrowthThw) { V192TurnThw -= 2; Active.V192RapidGrowthThw = false; }
            if (Active != null && Active.V192RapidGrowthDef) { Active.V192RapidGrowthDef = false; }
            if (GameEnded) return;
            if (HeroDef == null) return;
            // 약화(11018) — 기본 히어로 능력을 사용한 뒤 피해 1 (강제 반응, 장수만큼)
            int weakened = Play.Count(c => c.Def.Code == "11018");
            for (int i = 0; i < weakened && !GameEnded; i++)
            {
                Say("약화: 기본 능력을 사용해 피해 1을 받습니다.");
                HitIdentity(1, "약화");
            }
            if (GameEnded) return;
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). 옛 V192PhaseUsed 공용 bool 은
            //   초고속·혼돈 통제·퀵실버(동료)가 공유해 서로를 막았으나, 원문은 능력별·인스턴스별 한도라
            //   각자 따로 센다. 플래그 쓰기는 골든·테스트 호환용으로만 남긴다.
            // 웨이브2 재검사(14001a) — 원문은 "<b>Response:</b> After you use one of Quicksilver's
            //   basic powers (THW, ATK, or DEF), ready him. (Limit once per phase.)"라 선택 반응이다.
            //   예전에는 묻지 않고 자동 준비하며 한도까지 소진해, 빌런 페이즈 방어를 위해 아껴 둘 수 없었다.
            //   또 Identity.Exhausted 를 직접 풀어 준비 불가(14024 속도에 대한 갈망·11016·21159)와
            //   준비 추가 비용(24027)을 우회했다. TryReady 로 보내고, 마찰 저항(14009) 반응은
            //   TryReady 안의 공용 훅이 항상 달려라(14003) 등 다른 준비 효과에서도 묻는다.
            if (HeroIs("14001a") && Form == Form.Hero && Identity != null && Identity.Exhausted
                && Identity.Damage < Identity.MaxHp
                && LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("14001a", "super-speed"), Identity, Active) && !HeroTriggersBlocked)   // v3.5 27153
            {
                var p = new ChoicePrompt
                {
                    Title = "초고속",
                    Message = "기본 능력을 사용했습니다. 초고속 반응으로 퀵실버를 준비시킬까요? (페이즈당 1회 제한)",
                    PreviewCode = "14001a",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("준비시킨다");
                if (Choose(p) == 0)
                {
                    LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("14001a", "super-speed"), Identity, Active);
                    V192PhaseUsed = true;
                    if (TryReady(Identity, "초고속"))
                    {
                        Say("초고속: 기본 능력을 사용한 뒤 퀵실버를 준비시킵니다. (페이즈당 1회)");
                        Ui.Animate(AnimKind.Banner, null, "초고속!");
                        Ui.Sound(SoundKind.Transform);
                    }
                    Ui.Refresh();
                }
            }
            W5FAfterBasicPower();   // v3.4 — 슈퍼노바 헬멧 준비
        }

        /// <summary>히어로가 방어한 뒤 — 방어 능력의 초고속과 캠페인 개량 방어 업그레이드.</summary>
        private void V192AfterHeroDefended()
        {
            V192AfterBasicPower();
            OfferCampaignImprovedDraw("04161b", "방어");
        }

        // ══════════════════════════════════════════════ 공용 헬퍼

        /// <summary>조우 덱 맨 위 카드를 버리고 그 부스트 아이콘 수를 돌려준다.</summary>
        internal int V192DiscardTopBoost(out Card card)
        {
            card = TopEncounter();
            if (card == null) return 0;
            int icons = card.Def.Boost;
            Say($"조우 덱 맨 위 카드 '{card.Name}' — 부스트 아이콘 {icons}개");
            ToEncounterDiscard(card);
            return icons;
        }

        /// <summary>피해를 원하는 적에게 나누어 준다(자이언트 와스프·와스프의 침·와스프의 도움).</summary>
        internal void V192DealDivided(int total, string source, bool piercing = false)
        {
            int left = total;
            var chosen = new List<Card>();
            int guard = 0;
            while (left > 0 && guard++ < 20 && !GameEnded)
            {
                Card target = PickEnemy($"{source} — 남은 피해 {left}", true, true, false, chosen.Count > 0 ? chosen : null);
                if (target == null) break;
                int amount = left;
                if (left > 1)
                {
                    var p = new ChoicePrompt
                    {
                        Title = source,
                        Message = $"'{target.Name}'에게 줄 피해를 고르세요. (남은 피해 {left})",
                        Mode = ChoiceMode.Dialog,
                        CancelLabel = "그만 나눈다"
                    };
                    for (int n = 1; n <= left; n++) p.Add("피해 " + n, n);
                    int i = Choose(p);
                    if (i < 0) break;
                    amount = (int)p.Options[i].Tag;
                }
                Say($"{source}: {target.Name}에게 피해 {amount}");
                Ui.Animate(AnimKind.HeroStrike, target.Uid, amount.ToString());
                Ui.Pause(200);
                StrikeAndRetaliate(Identity, target, amount, source, false, false, piercing);
                chosen.Add(target);
                left -= amount;
            }
        }

        /// <summary>위협을 원하는 음모에 나누어 제거한다(자이언트 와스프의 도움).</summary>
        internal void V192RemoveDivided(int total, string source, ThreatRemovalSource via = ThreatRemovalSource.Direct)
        {
            int left = total;
            var chosen = new List<Card>();
            int guard = 0;
            while (left > 0 && guard++ < 20 && !GameEnded)
            {
                var schemes = new List<Card>();
                // v3.8.4 — 위기는 플레이어 카드만 막는다. 조우 측 효과면 메인 음모도 고를 수 있다.
                if ((!CrisisInPlay || InEncounterEffect || via == ThreatRemovalSource.Encounter) && Threat > 0) schemes.Add(MainScheme);
                schemes.AddRange(SideSchemes.Where(s => s.Threat > 0));
                schemes.RemoveAll(s => chosen.Contains(s));
                if (schemes.Count == 0) schemes.AddRange(SideSchemes.Where(s => s.Threat > 0));
                if (schemes.Count == 0) break;
                Card sch = schemes.Count == 1 ? schemes[0] : PickCharacter($"{source} — 남은 위협 {left}", schemes);
                if (sch == null) break;
                int amount = Math.Min(left, SchemeThreatOf(sch));
                if (amount <= 0) break;
                if (left > 1 && SchemeThreatOf(sch) > 1)
                {
                    var p = new ChoicePrompt
                    {
                        Title = source,
                        Message = $"'{sch.Name}'에서 지울 위협을 고르세요. (남은 위협 {left})",
                        Mode = ChoiceMode.Dialog,
                        CancelLabel = "그만 나눈다"
                    };
                    int max = Math.Min(left, SchemeThreatOf(sch));
                    for (int n = 1; n <= max; n++) p.Add("위협 " + n, n);
                    int i = Choose(p);
                    if (i < 0) break;
                    amount = (int)p.Options[i].Tag;
                }
                RemoveThreat(sch, amount, source, via);
                chosen.Add(sch);
                left -= amount;
            }
        }

        /// <summary>손패에서 자원 1개를 골라 버린다(의무 카드 해제 비용).</summary>
        private bool V192DiscardResourceFromHand(string type, string reason)
        {
            var cands = Hand.Where(c => type == "any" || (c.Def.Res != null && c.Def.Res.Contains(type))).ToList();
            if (cands.Count == 0) { Say($"{reason}: 손패에 해당 자원 카드가 없습니다."); Ui.Sound(SoundKind.Bad); return false; }
            // 후보가 1장뿐이어도 자동 버림하지 않는다 — 플레이어가 직접 고르거나 취소한다(2026-12-15 오상님 지시).
            Card pick = PickCharacter(reason + " — 버릴 자원 카드", cands);
            if (pick == null) return false;
            DiscardFromHand(pick, reason);
            return true;
        }
    }
}
