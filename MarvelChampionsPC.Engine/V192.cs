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
        /// 전수조사 구간12 — 3형태 전환도 2형태 FlipForm/ChangeFormByEffect와 같은
        /// 형태 잠금·추가 비용을 지킨다(캐시 돌보기·위협인가 재앙인가·폐소공포증 등).
        /// </summary>
        private bool ThreeFormChangeAllowed(bool toHero, bool voluntary)
        {
            if (!toHero && Form == Form.Hero && W113CannotChangeForm())
            { Say("일상 형태로 바꿀 수 없습니다."); Ui.Sound(SoundKind.Deny); return false; }
            if (TiedUpInPlay)
            { Say("꽁꽁 묶인: 형태를 바꿀 수 없습니다."); Ui.Sound(SoundKind.Deny); return false; }
            if (W64CannotChangeToHero())
            { Say("폐소공포증: 형태를 전환할 수 없습니다."); Ui.Sound(SoundKind.Deny); return false; }
            if (Active != null && Active.SmFormLockedNextTurn)
            { Say("이번 턴에는 형태를 바꿀 수 없습니다."); Ui.Sound(SoundKind.Deny); return false; }
            if (Active != null && Active.V192FormLockedNextTurn)
            { Say("캐시 돌보기: 이번 턴에는 형태를 바꿀 수 없습니다."); Ui.Sound(SoundKind.Deny); return false; }
            if (!toHero && W6TargetedBlocksFlip())
            { Say("제거 대상 지정: 센티넬과 교전 중이라 일상 형태로 전환할 수 없습니다."); Ui.Sound(SoundKind.Deny); return false; }
            if (toHero && Form == Form.AlterEgo && (voluntary || Phase == Phase.Player) && !W84PayGroundedCost()) return false;
            if (W114FormChangeBlocked()) return false;
            if (!W114PayFormChangeCost()) return false;
            return true;
        }

        /// <summary>
        /// 구간12-14 — 형태 전환 자체가 잠겨 있는가(추가 비용 지불 같은 부수효과 없이).
        /// 급속 성장처럼 전환을 전제로 카드를 내기 전에 제시 여부를 가릴 때 쓴다.
        /// </summary>
        internal bool V192FormChangeLocked()
        {
            return TiedUpInPlay || W64CannotChangeToHero()
                || (Active != null && (Active.SmFormLockedNextTurn || Active.V192FormLockedNextTurn));
        }

        /// <summary>
        /// 히어로 형태로 전환한다(3면 영웅 전용). giant=true 면 자이언트, false 면 타이니.
        /// 원작: 일상 → 히어로는 어느 면이든 고를 수 있고, 타이니 ↔ 자이언트 전환도 형태 전환이다.
        /// </summary>
        public void ChangeHeroForm(bool giant)
        {
            if (!RequirePlayerPhase()) return;
            if (!IsThreeForm) { FlipForm(); return; }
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
            if (!ThreeFormChangeAllowed(toHero: true, voluntary: true)) return;
            ApplyHeroForm(giant ? HeroSize.Giant : HeroSize.Tiny);
            FormChangedThisRound = true;
            AfterFormChangeCommonHooks();   // 구간12-14 — 2형태 공용 후속 훅 전부
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();
        }

        /// <summary>
        /// 카드 효과로 형태를 바꾼다 — 원작 FAQ: 카드 능력에 의한 전환은 '턴당 1회' 제한을 쓰지 않는다.
        /// (크기 변경·군집 전술·급속 성장)
        /// </summary>
        public bool ChangeHeroFormByEffect(bool giant)
        {
            if (!IsThreeForm) return false;
            if (Form == Form.Hero && Size == (giant ? HeroSize.Giant : HeroSize.Tiny)) return false;
            if (!ThreeFormChangeAllowed(toHero: true, voluntary: false)) return false;
            ApplyHeroForm(giant ? HeroSize.Giant : HeroSize.Tiny);
            AfterFormChangeCommonHooks();   // 구간12-14·22 — 잠금 검사 + 2형태 공용 후속 훅 전부
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 구간12-22 — 크기 변경(12005)·군집 전술(12020·13020) 공용 진입점.
        /// 「다른 히어로 형태로 전환」을 형태 잠금·추가 비용 검사와 2형태 공용
        /// 후속 훅까지 태워 수행하고, 실제로 바뀌었으면 true.
        /// 3형태 영웅이 아니면 바꿀 다른 히어로 형태가 없으므로 false
        /// (핸들러의 Form 직접 대입 폴백을 이 메서드로 대체할 것).
        /// </summary>
        public bool ChangeToOtherHeroFormByEffect()
        {
            if (!IsThreeForm || Form != Form.Hero) return false;
            return ChangeHeroFormByEffect(!IsGiant);
        }

        /// <summary>카드 효과로 일상 형태로 전환한다 — '턴당 1회' 제한을 쓰지 않는다.</summary>
        public bool ChangeToAlterEgoByEffect()
        {
            if (!IsThreeForm) return false;
            if (Form == Form.AlterEgo) return false;
            if (!ThreeFormChangeAllowed(toHero: false, voluntary: false)) return false;
            ApplyHeroForm(HeroSize.Normal);
            AfterFormChangeCommonHooks();   // 구간12-14 — 2형태 공용 후속 훅 전부
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();
            return true;
        }

        /// <summary>일상 형태로 전환한다(3면 영웅 전용).</summary>
        public void ChangeToAlterEgo()
        {
            if (!RequirePlayerPhase()) return;
            if (!IsThreeForm) { FlipForm(); return; }
            if (Form == Form.AlterEgo) { Say("이미 일상 형태입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (FormChangedThisRound)
            {
                Say("이번 라운드에는 이미 형태를 바꿨습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            if (!ThreeFormChangeAllowed(toHero: false, voluntary: true)) return;
            ApplyHeroForm(HeroSize.Normal);
            FormChangedThisRound = true;
            AfterFormChangeCommonHooks();   // 구간12-14 — 2형태 공용 후속 훅 전부
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();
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
            RefreshGrantedTraits();   // 구간13 — 앤트맨 동료(13002) 거인/타이니 특성을 전환 즉시 반영
            Say(size == HeroSize.Giant
                ? $"변신! {HeroName} (자이언트 형태, 손패 {MaxHandSize})"
                : size == HeroSize.Tiny
                    ? $"변신! {HeroName} (타이니 형태, 손패 {MaxHandSize})"
                    : $"{Josa.Euro(AlterName)} 돌아갑니다 (일상 형태, 손패 {MaxHandSize})");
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
                // 구간12-13 — 아이덴티티 인쇄 본문이 무효면 세 면의 반응은 제시하지 않는다
                //   (헬멧 등 다른 카드는 각자 본문 무효를 검사한다).
                bool identityBlanked = Identity != null && IsTextBlanked(Identity);
                // 웨이브2 재검사(앤트맨) — 아이덴티티·헬멧 반응은 원문이 "Response"라 선택 반응이다(강제 아님).
                if (!identityBlanked && IsTiny && AskOptionalResponse("작은 골칫거리", "음모 하나에서 위협 1을 제거할까요?", "12001a"))
                {
                    Card sch = PickSchemeForThreatRemoval(1);
                    if (sch != null) RemoveThreat(sch, 1, "작은 골칫거리");
                }
                else if (!identityBlanked && IsGiant && AskOptionalResponse("거대한 골칫거리", "적 하나에게 피해 1을 줄까요?", "12001c"))
                {
                    Card target = PickEnemy("거대한 골칫거리 — 피해 1", true, true, true);
                    if (target != null)
                    {
                        Say("거대한 골칫거리: 적 하나에게 피해 1");
                        DealDamage(target, 1, false, "거대한 골칫거리");
                    }
                }
                // 구간12-13 — 피해가 0이어도 치료 반응은 제시한다(회복 개시 허용 확정 판정).
                else if (!identityBlanked && !IsTiny && !IsGiant &&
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
            Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "12016" && !IsTextBlanked(c));
            if (ev == null || GameEnded) return;   // 구간12-14 — 본문 무효면 제시하지 않는다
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
                    Card card = HandLikeCards().FirstOrDefault(c => c.Def.Code == "12016" && !IsTextBlanked(c));
                    return !GameEnded && card != null && CanAfford(ComputeCost(card.Def));
                },
                Use = () =>
                {
                    Card card = HandLikeCards().FirstOrDefault(c => c.Def.Code == "12016" && !IsTextBlanked(c));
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
            // 구간13 — 형태 유전으로 손에 돌아온 같은 카드를 같은 반응 창에서 다시
            // 제시하지 않는다(다른 사본은 제시 가능). 창 안에서 쓴 인스턴스를 기록한다.
            var usedInWindow = new HashSet<Card>();
            if (HandLikeCards().Any(c => c.Def.Code == "13014"))
            {
                offers.Add(new ReactionOffer
                {
                    Name = "기습",
                    Label = "적 하나에게 피해 3 (육체 자원이면 4)",
                    Card = HandLikeCards().First(c => c.Def.Code == "13014"),
                    Title = "기습",
                    Message = "형태를 바꿨습니다. 기습을 사용할까요?",
                    Available = () => HandLikeCards().Any(c => c.Def.Code == "13014" && !usedInWindow.Contains(c)) && CanAfford(ComputeCost(CardDatabase.Get("13014"))),
                    Use = () =>
                    {
                        Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "13014" && !usedInWindow.Contains(c));
                        if (ev == null) return false;
                        usedInWindow.Add(ev);
                        PaymentResult pay = V192PayCard(ev);
                        if (pay == null) return false;
                        // 구간13 — 기절 상태면 공격 이벤트는 기절 제거로 대체된다(비용은 지불됨).
                        if (Identity != null && Identity.Stunned)
                        {
                            Identity.Status &= ~Status.Stunned;
                            Say("기절 상태라 기습을 해결하지 않고 기절만 제거합니다.");
                            Ui.Animate(AnimKind.Status, Identity.Uid, "기절!");
                            Ui.Refresh();
                            return true;
                        }
                        // 구간13 — (공격) 이벤트라 경호·11049·미스티크 차단을 적용한다.
                        Card target = PickEnemy("기습 — 공격 대상");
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
            if (HandLikeCards().Any(c => c.Def.Code == "12031" && !IsTextBlanked(c)))
            {
                offers.Add(new ReactionOffer
                {
                    Name = "법을 집행하다",
                    Label = "음모 하나에서 위협 3 (정신 자원이면 4)",
                    Card = HandLikeCards().First(c => c.Def.Code == "12031" && !IsTextBlanked(c)),
                    Title = "법을 집행하다",
                    Message = "형태를 바꿨습니다. 법을 집행하다를 사용할까요?",
                    Available = () => HandLikeCards().Any(c => c.Def.Code == "12031" && !IsTextBlanked(c) && !usedInWindow.Contains(c)) && CanAfford(ComputeCost(CardDatabase.Get("12031"))),
                    Use = () =>
                    {
                        Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "12031" && !IsTextBlanked(c) && !usedInWindow.Contains(c));
                        if (ev == null) return false;
                        usedInWindow.Add(ev);
                        PaymentResult pay = V192PayCard(ev);
                        if (pay == null) return false;
                        // 구간13 — 혼란 상태면 저지 이벤트는 혼란 제거로 대체된다(기습 기절과 같은 뿌리).
                        if (Identity != null && Identity.Confused)
                        {
                            Identity.Status &= ~Status.Confused;
                            Say("혼란 상태라 법을 집행하다를 해결하지 않고 혼란만 제거합니다.");
                            Ui.Animate(AnimKind.Status, Identity.Uid, "혼란!");
                            Ui.Refresh();
                            return true;
                        }
                        int amount = pay.HasType("mental") ? 4 : 3;
                        Card sch = PickSchemeForThreatRemoval(amount, true);   // (thwart) — 순찰·저지 제한 적용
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
                    Available = () => HandLikeCards().Any(c => c.Def.Code == "13033" && !usedInWindow.Contains(c)) && CanAfford(ComputeCost(CardDatabase.Get("13033"))),
                    Use = () =>
                    {
                        Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "13033" && !usedInWindow.Contains(c));
                        if (ev == null) return false;
                        usedInWindow.Add(ev);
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
            bool canceled = Wave1BEventPlayedSideEffects(ev);
            OfferMorphogenetics(ev);   // 구간13 — 미즈 마블 형태 유전(취소돼도 플레이한 이벤트)
            return !canceled;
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
                    Message = $"비용 {Josa.Eul(cost)} 지불할 카드를 고르세요.",
                    Card = ev.Def,
                    PlayingCard = ev,
                    Cost = cost
                };
                req.Options.AddRange(BuildPaymentOptions(ev));
                PaymentResult pay = Pay(req);
                if (pay == null || pay.Cancelled) return false;
                ApplyPayment(pay, cost, ev);
                paid = pay;
            }
            else ConsumeOneShotDiscounts(ev);   // 큰 변경 — 비용 0 반응도 일회성 할인 소모(잔존 근사 29)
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
                    Message = $"비용 {Josa.Eul(cost)} 지불할 카드를 고르세요.",
                    Card = ev.Def,
                    PlayingCard = ev,
                    Cost = cost
                };
                req.Options.AddRange(BuildPaymentOptions(ev));
                pay = Pay(req);
                if (pay == null || pay.Cancelled) return null;
                ApplyPayment(pay, cost, ev);
            }
            else ConsumeOneShotDiscounts(ev);   // 큰 변경 — 비용 0 반응도 일회성 할인 소모(잔존 근사 29)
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
            if (HeroIs("14001a") && Form == Form.Hero && Identity != null && !IsTextBlanked(Identity) && Identity.Exhausted   // 구간13 재검수 — 본문 무효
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
            if (Form == Form.Hero) OfferCampaignImprovedDraw("04161b", "방어");   // Hero Response
        }

        // ══════════════════════════════════════════════ 공용 헬퍼

        /// <summary>
        /// 구간14 확정1 — 부스트 아이콘을 셀 때의 보정(다음 진화 15024 +1/장 ·
        /// 스칼렛 위치의 문장 15009 ±1 · 혼돈 통제 15001a 대체)은 빌런 활성화의
        /// 부스트 카드뿐 아니라 조우 덱을 버려 아이콘을 세는 모든 경로에 적용된다
        /// (FFG 공식 판정 #106·#115·#222·#203). 이미 버린 카드들의 인쇄 아이콘
        /// 합계를 넘기면 보정된 합계를 돌려준다.
        /// </summary>
        public int CountBoostIcons(int printedIcons, List<Card> cards)
        {
            return CountBoostIcons(printedIcons, cards, true);
        }

        /// <summary>
        /// 아이콘 검사 문구 명시(2026-12-30) — 보정 전후 값이 다르면 이유를
        /// Say로 남긴다. 상시 보정(다음 진화·시간 여행 전술)은 여기서 이름을
        /// 대고, 그 밖의 차이는 V192BoostCounting 안에서 이미 Say된 스칼렛
        /// 위치의 문장/혼돈 통제 보정으로 귀속한다(보정원은 이 넷뿐이다).
        /// announce=false는 호출 쪽이 한 줄로 합쳐 말하는 경우(부스트 영역).
        /// </summary>
        internal int CountBoostIcons(int printedIcons, List<Card> cards, bool announce)
        {
            int result = V192BoostCounting(printedIcons, cards);
            if (announce && result != printedIcons)
                Say($"부스트 아이콘 보정: 보정 전 {printedIcons}개 → 보정 후 {result}개{BoostCorrectionReason(printedIcons, result, cards)}");
            return result;
        }

        /// <summary>보정 전후 차이의 이유 표기. 차이가 없으면 빈 문자열.</summary>
        internal string BoostCorrectionReason(int printedIcons, int result, List<Card> cards)
        {
            if (result == printedIcons || cards == null || cards.Count == 0) return "";
            var reasons = new List<string>();
            int passiveDelta = 0;
            // 다음 진화(15024) — 카드마다 +1 (V192BoostCounting과 같은 판정)
            if (SideSchemes.Any(s => s.Def.Code == "15024" && !IsTextBlanked(s)))
            {
                passiveDelta += cards.Count;
                reasons.Add($"다음 진화(15024)로 카드마다 +1");
            }
            // 시간 여행 전술(11028) — 그 카드에 의무 수만큼 + (같은 판정)
            int obligations = Play.Count(c => c.Def.Kind == CardType.Obligation)
                + (Identity != null ? Identity.Attachments.Count(c => c.Def.Kind == CardType.Obligation) : 0);
            if (obligations > 0 && cards.Any(c => c != null && c.Def != null && c.Def.Code == "11028"))
            {
                passiveDelta += obligations;
                reasons.Add($"시간 여행 전술(11028)로 의무 {obligations}장만큼 +{obligations}");
            }
            if (result - printedIcons != passiveDelta)
                reasons.Add("스칼렛 위치의 문장(15009)/혼돈 통제(15001a) 보정 반영");
            return reasons.Count == 0 ? "" : " (" + string.Join(" · ", reasons) + ")";
        }

        /// <summary>
        /// 구간14 재검수 A — 조우 덱 맨 위 N장을 버리고 그 부스트 아이콘
        /// 합계를 보정(15024·15009·15001a)까지 적용해 돌려준다. 버리기
        /// 자체는 DiscardTopEncounterCards 규칙(시작 시 비면 재섞은 덱에서
        /// 버리고, 도중 비면 멈춤)을 따른다.
        /// </summary>
        public int DiscardTopBoostIcons(int count, string source = null)
        {
            var discarded = DiscardTopEncounterCards(count, source);
            if (discarded.Count == 0) return 0;
            int printed = discarded.Sum(c => Math.Max(0, c.Def.Boost));
            // 아이콘 검사 문구 명시 — 장별 인쇄 [boost]와 합계를 남기고,
            // ★ 부스트 능력이 있는 카드가 섞였으면 ★는 세지 않음을 밝힌다.
            string perCard = string.Join(", ", discarded.Select(c => $"'{c.Name}' [boost] {Math.Max(0, c.Def.Boost)}개"));
            string starNote = discarded.Any(c => HasStarBoostIcon(c.Def))
                ? " (★ 부스트 능력은 세지 않고 인쇄 [boost]만 셈)" : "";
            Say($"{(string.IsNullOrEmpty(source) ? "" : source + ": ")}버린 카드 부스트 아이콘 합계 {printed}개 — {perCard}{starNote}");
            return CountBoostIcons(printed, discarded);
        }

        /// <summary>
        /// 구간14 재검수 A — 부스트 영역 아이콘([star]+[boost])을 세는 경로.
        /// 인쇄 [boost]에 ★ 1개를 더한 값을 CountBoostIcons에 넘기므로
        /// 다음 진화·문장·혼돈 통제 보정이 [boost] 쪽에만 걸리고 ★는
        /// 고정분으로 남는다.
        /// </summary>
        public int CountBoostAreaIcons(Card card)
        {
            if (card == null || card.Def == null) return 0;
            int boost = Math.Max(0, card.Def.Boost);
            int star = HasStarBoostIcon(card.Def) ? 1 : 0;
            int printed = boost + star;
            int result = CountBoostIcons(printed, new List<Card> { card }, false);
            // 아이콘 검사 문구 명시 — "아이콘"만으로는 ★ 포함 여부를 알 수
            // 없어, 부스트 영역 합계의 내역([boost]+★)을 항상 Say로 남긴다.
            // 보정으로 값이 바뀌면 그 이유도 같은 줄에 붙인다.
            Say($"'{card.Name}' 부스트 영역 아이콘: 인쇄 [boost] {boost}개 + ★ {star}개 = {printed}개 (부스트 아이콘+★ 합계)"
                + (result != printed
                    ? $" → 보정 후 {result}개{BoostCorrectionReason(printed, result, new List<Card> { card })}"
                    : ""));
            return result;
        }

        /// <summary>
        /// 조우 덱 맨 위 카드를 버리고 그 부스트 아이콘 수를 돌려준다.
        /// 기본값은 아이콘을 "세는" 경로라 보정(15024·15009·15001a)을 적용한다.
        /// 아이콘을 세지 않고 버리기만 하는 경로(15003 혼돈 마법)와 혼돈 통제
        /// 자체의 대체 카드 버리기는 <paramref name="countCorrections"/>=false로
        /// 인쇄값만 받는다(대체 카드에 보정을 또 걸면 이중 계산이 된다).
        /// </summary>
        internal int V192DiscardTopBoost(out Card card, bool countCorrections = true)
        {
            // 구간14 재검수 A — 시작 시점에 이미 비어 있으면 재섞은 뒤
            // 그 덱에서 1장을 버린다(DiscardTopEncounterCards와 같은 판정).
            // 덱·버린 더미가 모두 비어 있을 때만 버릴 카드가 없다.
            bool refilled = EncounterDeck.Count == 0 && EncounterDiscard.Count > 0;
            if (EncounterDeck.Count == 0) ResetEncounterDeckIfEmpty();
            if (EncounterDeck.Count == 0)
            {
                // 아이콘 검사 문구 명시 — 버릴 카드가 아예 없는 경우를 구분한다.
                Say("조우 덱과 버린 더미가 모두 비어 버릴 카드가 없습니다. (부스트 아이콘 0개로 셈)");
                card = null;
                return 0;
            }
            card = EncounterDeck[0];
            EncounterDeck.RemoveAt(0);
            int icons = card.Def.Boost;
            // 인쇄 [boost]만 세는 경로다 — ★가 있는 카드면 ★ 제외를 밝히고,
            // 보정으로 값이 바뀌면 CountBoostIcons가 이유를 이어서 Say한다.
            Say($"{(refilled ? "조우 덱이 비어 있어 재섞은 덱" : "조우 덱")} 맨 위 카드 '{card.Name}' — 인쇄 부스트 아이콘 {icons}개"
                + (HasStarBoostIcon(card.Def) ? " (★ 부스트 능력은 세지 않음)" : ""));
            ToEncounterDiscard(card);
            if (EncounterDeck.Count == 0) ResetEncounterDeckIfEmpty();
            if (countCorrections && !GameEnded)
                icons = CountBoostIcons(icons, new List<Card> { card });
            return icons;
        }

        /// <summary>
        /// 구간14 확정4 — (저지) 능력으로 메인 음모를 저지할 수 없는 순찰 상태인가.
        /// 순찰 무시 효과(각종 IgnorePatrol 플래그)가 켜져 있으면 막지 않는다.
        /// </summary>
        public bool PatrolBlocksMainThwart()
        {
            return PatrolBlocksMainAgainstActive() &&
                !W6IgnoresPatrol && !Wave4IgnoresPatrol && !W73IgnorePatrolThisThwart;
        }

        /// <summary>
        /// 구간14 확정7·구간19 E2 — 빌런의 단계 숫자(카드에 인쇄된 단계).
        /// VillainStage는 현재 단계 목록의 인덱스라 전문가 모드(II부터 시작)에서는
        /// 단계 숫자보다 1 작고, 다중 빌런(A1→B1 등)에서는 인덱스가 늘어나도
        /// 인쇄 숫자는 그대로다. 그래서 인덱스가 아니라 인쇄 표기를 읽는다:
        /// 로마숫자 I~V, 숫자(1·2), 문자+숫자(A1·B1·C2 등)는 그 숫자.
        /// stage 데이터가 비어 있지만 실제로는 I/II/III 단계인 세트
        /// (울트론·세이버투스·센티넬·마스터 몰드·매그니토·스파이럴·모조)는
        /// 코드로 인쇄 단계를 돌려준다. 단계 숫자가 없는 빌런(A/B면·마고그·
        /// 맨션 어택 등)은 1로 본다(화이트 타이거 본문 "숫자 없으면 1장").
        /// </summary>
        public int VillainStageNumber()
        {
            if (Villain == null || Villain.Def == null) return 1;
            string stage = (Villain.Def.Stage ?? "").Trim();
            switch (stage)
            {
                case "I": return 1;
                case "II": return 2;
                case "III": return 3;
                case "IV": return 4;
                case "V": return 5;
            }
            // A1·B1·C2·1·2 같은 표기 — 들어 있는 숫자가 단계 숫자다.
            foreach (char ch in stage)
                if (ch >= '1' && ch <= '9') return ch - '0';
            if (stage.Length > 0) return 1;   // A/B면 — 단계 숫자 없음
            // stage가 비어 있는 I/II/III 세트 — 코드 끝자리 순서가 인쇄 단계다.
            switch (Villain.Def.Code)
            {
                case "01134": case "32060": case "32084": case "32109":
                case "32138": case "39012a": case "39012b": case "39022":
                    return 1;
                case "01135": case "32061": case "32085": case "32110":
                case "32139": case "39013a": case "39013b": case "39023":
                    return 2;
                case "01136": case "32062": case "32086": case "32111":
                case "32140": case "39014a": case "39014b": case "39024":
                    return 3;
                default: return 1;   // 단계 숫자 없는 빌런
            }
        }

        /// <summary>
        /// 구간14 확정3 — 부스트 영역에 ★ 아이콘이 있는 카드인가.
        /// ★ 부스트 능력문(BoostText)이 있거나, 데이터에서 BoostText가 빠져
        /// 원문에만 "[star] Boost"가 남은 카드(45058·49030 등 10장)도 센다.
        /// 본문의 "[star] 강제 난입"처럼 부스트 영역이 아닌 ★는 세지 않는다
        /// (12028 크기 증가의 가짜 boostText는 이미 제거돼 있다).
        /// </summary>
        public static bool HasStarBoostIcon(CardDef d)
        {
            if (d == null) return false;
            if (!string.IsNullOrEmpty(d.BoostText)) return true;
            string t = d.TextEn ?? "";
            int i = t.IndexOf("[star]", StringComparison.OrdinalIgnoreCase);
            while (i >= 0)
            {
                string rest = t.Substring(i + 6).TrimStart();
                if (rest.StartsWith("<b>", StringComparison.OrdinalIgnoreCase)) rest = rest.Substring(3).TrimStart();
                if (rest.StartsWith("Boost", StringComparison.OrdinalIgnoreCase)) return true;
                i = t.IndexOf("[star]", i + 6, StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        /// <summary>
        /// 피해를 원하는 적에게 나누어 준다(자이언트 와스프·와스프의 침·와스프의 도움).
        /// 구간13 근사 — 보드에서 이미 고른 첫 대상(firstTarget)은 다시 묻지 않는다.
        /// 실제로 피해를 나눠 줬으면 true(첫 선택 취소면 false).
        /// </summary>
        internal bool V192DealDivided(int total, string source, bool piercing = false, Card firstTarget = null)
        {
            int left = total;
            var chosen = new List<Card>();
            int guard = 0;
            while (left > 0 && guard++ < 20 && !GameEnded)
            {
                Card target = firstTarget != null && chosen.Count == 0 && Enemies.Contains(firstTarget)
                    ? firstTarget
                    : PickEnemy($"{source} — 남은 피해 {left}", true, true, false, chosen.Count > 0 ? chosen : null);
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
            return chosen.Count > 0;
        }

        /// <summary>
        /// 위협을 원하는 음모에 나누어 제거한다(자이언트 와스프의 도움).
        /// 구간13 근사 — 이미 고른 첫 음모(firstScheme)는 다시 묻지 않는다.
        /// 실제로 위협을 지웠으면 true(첫 선택 취소면 false).
        /// </summary>
        internal bool V192RemoveDivided(int total, string source, ThreatRemovalSource via = ThreatRemovalSource.Direct, Card firstScheme = null)
        {
            int left = total;
            var chosen = new List<Card>();
            int guard = 0;
            // 구간13 — 저지 분류 분할(거인의 도움·자이언트 기본 저지)은 순찰·저지 제한
            // 음모를 후보에서 뺀다. 전에는 위기만 봐서 순찰 중인 메인 음모·27133 등을
            // 고를 수 있었고, RemoveThreat에서 막혀 분할량이 그대로 낭비됐다.
            bool thwart = via == ThreatRemovalSource.HeroThwart || via == ThreatRemovalSource.AllyThwart;
            bool patrolBlocks = thwart && PatrolBlocksMainAgainstActive() &&
                !(SmIgnorePatrol && via == ThreatRemovalSource.HeroThwart && source == "기본 저지") && !W6IgnoresPatrol && !Wave4IgnoresPatrol && !W73IgnorePatrolThisThwart;
            Func<Card, bool> allowed = s =>
            {
                if (s == null || SchemeThreatOf(s) <= 0) return false;
                if (ThreatRemovalBlockedForCandidate(s, via)) return false;
                if (!thwart || InEncounterEffect) return true;
                if (s == MainScheme && patrolBlocks) return false;
                if (W6RelentlessBlocksThwart(s)) return false;   // 32108 가차없는 로봇들
                if (s.Def != null && s.Def.Code == "27133" && !IsTextBlanked(s)) return false;   // 자원봉사
                if (s != MainScheme && Minions.Any(m => m.Def != null && m.Def.Code == "27142" &&
                    m.EngagedWith == Active && !IsTextBlanked(m))) return false;   // 실물 크기 미끼
                return true;
            };
            while (left > 0 && guard++ < 20 && !GameEnded)
            {
                var schemes = new List<Card>();
                // v3.8.4 — 위기는 플레이어 카드만 막는다. 조우 측 효과면 메인 음모도 고를 수 있다.
                if ((!CrisisInPlay || InEncounterEffect || via == ThreatRemovalSource.Encounter ||
                     (SmIgnoreCrisis && via == ThreatRemovalSource.HeroThwart && source == "기본 저지") || W6IgnoresCrisis || Wave4IgnoresCrisis || W73IgnoreCrisisThisThwart) &&
                    allowed(MainScheme)) schemes.Add(MainScheme);
                schemes.AddRange(VisibleSideSchemes().Where(s => allowed(s))); // 구간11 재검수 B: 3B 중복 제외
                schemes.RemoveAll(s => chosen.Contains(s));
                if (schemes.Count == 0) schemes.AddRange(VisibleSideSchemes().Where(s => allowed(s))); // 구간11 재검수 B: 3B 중복 제외
                if (schemes.Count == 0) break;
                Card sch = firstScheme != null && chosen.Count == 0 && schemes.Contains(firstScheme)
                    ? firstScheme
                    : schemes.Count == 1 ? schemes[0] : PickCharacter($"{source} — 남은 위협 {left}", schemes);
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
            return chosen.Count > 0;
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
