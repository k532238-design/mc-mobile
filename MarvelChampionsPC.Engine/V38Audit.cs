using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.8 — 원문↔코드 자동 감사(R008 '구현 미발견')가 적발한 **미구현 플레이어 카드 23장**의 엔진 훅.
    ///
    /// 카드 효과 본문은 Cards/Handlers/V38Handlers.cs 가 맡고, 이 파일은 **시점(hook)** 만 만든다:
    ///  · 기본 공격으로 적을 격파한 뒤(06013) · 기본 저지 뒤(22018) · 음모의 마지막 위협 제거(22014)
    ///  · 공격 피해 난입 목록(26019 · 23034) · 부스트 카드 공개(22012) · 방어(25020)
    ///  · 하수인과 교전(25035) · 동료에게 업그레이드(22033) · [[방어]] 카드 사용 뒤(26016)
    ///  · 아군 캐릭터 피해 감소(26014) · 동료 공격·저지 자원(26022) · 부가 음모 격파(26034)
    ///
    /// 각 훅은 **그 카드가 손패/플레이 영역에 있을 때만** 창을 열므로, 기존 카드·골든 로그는 바뀌지 않는다.
    /// </summary>
    public sealed partial class Game
    {
        // ── 이번 공격의 공격자(26016 '공격한 적') — 공격 해결 동안만 유지된다.
        internal Card V38LastAttacker;

        // ── 프로텍터(26014)의 '라운드당 1회' — 카드 Uid → 마지막으로 쓴 라운드.
        private readonly Dictionary<string, int> _v38ProtectorRound = new Dictionary<string, int>();
        // ── 22033 가디언즈 오브 갤럭시의 '동료에게 업그레이드를 플레이한 뒤' 중복 방지.
        private bool _v38InGuardiansDraw;

        /// <summary>플레이 영역에서 그 코드의 카드(본문이 무효가 아닌 것).</summary>
        public Card V38InPlay(string code)
        {
            return Play.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == code && !IsTextBlanked(c));
        }

        /// <summary>손패(장착 이벤트 포함 — 확인 필요 12)에서 그 코드의 카드.</summary>
        public Card V38InHand(string code)
        {
            return FindHandLikeCard(code);
        }

        /// <summary>손패의 그 카드를 비용까지 내고 버린다 — 냈으면 true.</summary>
        internal bool V38PayAndDiscard(Card card, string title)
        {
            if (card == null || !IsHandLike(card)) return false;
            int cost = ComputeCost(card.Def);
            PaymentResult pay = null;
            if (cost > 0)
            {
                if (!CanAfford(cost)) { Say($"{title}: 비용을 지불할 자원이 부족합니다."); Ui.Sound(SoundKind.Bad); return false; }
                var req = new PaymentRequest
                {
                    Title = title, CardKo = card.Def.Ko,
                    Message = $"비용 {Josa.Eul(cost)} 지불할 카드를 고르세요.",
                    Card = card.Def, PlayingCard = card, Cost = cost
                };
                req.Options.AddRange(BuildPaymentOptions(card));
                pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled) { Say($"{title} 취소"); return false; }
                var defenseSnap = BeginDefensePaymentSnapshot();   // 큰 변경 — 방어 결제 복원 기록
                ApplyPayment(pay, cost, card);
                DiscardFromHand(card);
                EndDefensePaymentSnapshot(defenseSnap);
            }
            else
            {
                ConsumeOneShotDiscounts(card);   // 큰 변경 — 비용 0 난입도 일회성 할인 소모(잔존 근사 29)
                var defenseSnap0 = BeginDefensePaymentSnapshot();
                DiscardFromHand(card);
                EndDefensePaymentSnapshot(defenseSnap0);
            }
            if (pay != null) W6OnEventPayment(card, pay);   // 정리2 묶음2 C13 — 방어 에너지(32018·38017) 등 결제 반응
            OfferMorphogenetics(card);   // 구간8 — 난입 이벤트 플레이 뒤 형태 유전
            W101AfterInterruptEventPlayed(card);   // 구간55 E6 — 난입 이벤트 뒤 형태 반응(56032~56035)
            return true;
        }

        // ════════════════════════════════════════════════ 06013 적을 추적하다

        /// <summary>
        /// 06013 적을 추적하다 — <b>반응</b>(저지): 당신의 히어로가 공격해 적을 격파한 뒤, 음모 하나에서 위협 2를 제거한다.
        /// 기본 공격이 적을 격파한 직후(HeroAttackTarget)에 창을 연다.
        /// </summary>
        public void V38OfferPursuit()
        {
            // 적을 추적하다(06013)은 장수 제한이 없어, 같은 격파에 손의 여러 장을 각각 쓸 수 있다.
            while (!GameEnded && Form == Form.Hero)
            {
            Card ev = V38InHand("06013");
            if (ev == null) return;
            if (!CanAfford(ComputeCost(ev.Def))) return;
            var p = new ChoicePrompt
            {
                Title = "적을 추적하다",
                Message = "적을 격파했습니다. 적을 추적하다을 내어 음모 하나에서 위협 2를 제거할까요?",
                PreviewCode = "06013",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add($"사용한다 — 위협 2 제거 (비용 {ComputeCost(ev.Def)})", ev, ev.Name + " (손패)");
            if (Choose(p) != 0) return;
            if (!V38PayAndDiscard(ev, "적을 추적하다")) return;
            // Response (thwart)라 혼란 상태면 위협 제거 대신 혼란을 버린다.
            if (Identity != null && Identity.Confused)
            {
                Identity.Status &= ~Status.Confused;
                Say("적을 추적하다: 혼란 상태라 저지하지 못하고 혼란을 제거합니다.");
                Ui.Refresh();
                return;
            }
            Card scheme = PickSchemeForThreatRemoval(2);
            if (scheme == null) { Say("적을 추적하다: 위협을 제거할 음모가 없습니다."); return; }
            Say($"적을 추적하다: '{scheme.Name}'에서 위협 2 제거");
            Ui.Animate(AnimKind.HeroStrike, scheme.Uid, "2");
            Ui.Pause(200);
            RemoveThreat(scheme, 2, "적을 추적하다", ThreatRemovalSource.HeroThwart);
            Ui.Refresh();
            }
        }

        // ════════════════════════════════════════════════ 22018 완력보다 지혜

        /// <summary>
        /// 22018 완력보다 지혜 — <b>히어로 반응</b>(공격): 당신의 히어로가 기본 저지를 한 뒤,
        /// 적 하나에게 히어로의 저지 값만큼 피해를 준다.
        /// </summary>
        public void V38OfferWisdomOverStrength()
        {
            // 웨이브4 재검사 — 장수 제한이 없어 같은 기본 저지에 여러 장을 각각 쓸 수 있다.
            while (!GameEnded && Form == Form.Hero && !HeroTriggersBlocked)
            {
            Card ev = V38InHand("22018");
            if (ev == null) return;
            if (!CanAfford(ComputeCost(ev.Def))) return;
            var p = new ChoicePrompt
            {
                Title = "완력보다 지혜",
                Message = $"기본 저지를 마쳤습니다. 카드를 내어 적 하나에게 피해 {HeroThw}를 줄까요?",
                PreviewCode = "22018",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add($"사용한다 — 피해 {HeroThw} (비용 {ComputeCost(ev.Def)})", ev, ev.Name + " (손패)");
            if (Choose(p) != 0) return;
            int dmg = HeroThw;
            // 웨이브4 재검사 — (공격)이라 경호 적용·보복 있음. 기절이면 기절만 제거한다.
            Card target = Identity != null && Identity.Stunned ? null : PickEnemy("완력보다 지혜 — 피해 " + dmg, true, true, false);
            // 구간22 E9 — 대상 선택을 취소했거나 대상이 없으면 카드·자원을 지불하지 않는다.
            if (target == null && !(Identity != null && Identity.Stunned)) return;
            if (!V38PayAndDiscard(ev, "완력보다 지혜")) return;
            if (Identity != null && Identity.Stunned)
            {
                Identity.Status &= ~Status.Stunned;
                Say("완력보다 지혜: 기절 상태라 공격하지 못하고 기절을 제거합니다.");
                Ui.Refresh();
                continue;
            }
            Say($"완력보다 지혜: {target.Name}에게 피해 {dmg}");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, dmg.ToString());
            Ui.Pause(220);
            StrikeAndRetaliate(Identity, target, dmg, "완력보다 지혜", true);
            Ui.Refresh();
            }
        }

        // ════════════════════════════════════════════════ 22014 정의 실현

        /// <summary>
        /// 22014 정의 실현 — <b>히어로 반응</b>: 당신이 저지해 음모의 위협을 모두 제거한 뒤,
        /// 이 카드를 버린다 → 당신의 히어로를 준비시킨다.
        /// </summary>
        public void V38OfferJusticeServed()
        {
            if (GameEnded || Form != Form.Hero || HeroTriggersBlocked) return;
            Card card = V38InPlay("22014");
            if (card == null) return;
            var p = new ChoicePrompt
            {
                Title = "정의 실현",
                Message = "음모의 위협을 모두 제거했습니다. 정의 실현을 버리고 히어로를 준비시킬까요?",
                PreviewCode = "22014",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 정의 실현을 버리고 히어로 준비", card, card.Name);
            if (Choose(p) != 0) return;
            DiscardFromPlay(card, "정의 실현");
            if (GameEnded) return;
            if (TryReady(Identity, "정의 실현"))
            {
                Say("정의 실현: 히어로가 준비됩니다.");
                Ui.Animate(AnimKind.Banner, null, "준비!");
            }
            Ui.Refresh();
        }

        // ════════════════════════════════════════════════ 26019 옆걸음 · 23034 함께 맞선다

        /// <summary>
        /// 공격 피해 난입 목록에 v3.8 카드를 더한다 — 옆걸음(26019) · 함께 맞선다(23034).
        /// box[0] 은 남은 피해(방지하면 줄인다).
        /// </summary>
        public List<ReactionOffer> V38AttackInterruptOffers(int[] box, Card attacker)
        {
            var list = new List<ReactionOffer>();

            // 옆걸음 (26019) — 히어로 난입(방어): 피해 3 방지. [energy] 로 비용을 지불했다면 적 하나에게 피해 1.
            list.Add(new ReactionOffer
            {
                Name = "옆걸음",
                Label = "피해 3 방지",
                Detail = "옆걸음 (손패)",
                Code = "26019",
                Title = "옆걸음",
                MessageOf = () => $"피해 {box[0]}점을 받으려 합니다. 옆걸음을 써서 3점을 방지할까요?",
                Available = () =>
                {
                    if (GameEnded || box[0] <= 0 || Form != Form.Hero) return false;
                    Card ev = V38InHand("26019");
                    return ev != null && CanAfford(ComputeCost(ev.Def));
                },
                Use = () =>
                {
                    Card ev = V38InHand("26019");
                    if (ev == null) return false;
                    int cost = ComputeCost(ev.Def);
                    bool energyPaid = false;
                    PaymentResult pay = null;
                    if (cost > 0)
                    {
                        if (!CanAfford(cost)) return false;
                        var req = new PaymentRequest
                        {
                            Title = "옆걸음", CardKo = ev.Def.Ko,
                            Message = $"비용 {Josa.Eul(cost)} 지불할 카드를 고르세요. ([energy] 로 지불하면 피해 1을 더 줍니다.)",
                            Card = ev.Def, PlayingCard = ev, Cost = cost
                        };
                        req.Options.AddRange(BuildPaymentOptions(ev));
                        pay = Ui.Pay(req);
                        if (pay == null || pay.Cancelled) return false;
                        energyPaid = pay.HasType("energy");
                        ApplyPayment(pay, cost, ev);
                    }
                    else ConsumeOneShotDiscounts(ev);
                    DiscardFromHand(ev);
                    if (pay != null) W6OnEventPayment(ev, pay);   // 정리2 묶음2 C13 — 방어 에너지 드로우
                    OfferMorphogenetics(ev);   // 구간8 — [[방어]] 이벤트 플레이 뒤 형태 유전
                    V38AfterDefenseCardPlayed(ev);   // 웨이브4 재검사(26) — [[방어]] 카드 플레이 뒤 물처럼 흐르듯
                    int prevented = Math.Min(3, box[0]);
                    box[0] = Math.Max(0, box[0] - 3);
                    Say($"옆걸음: 피해 {prevented}점을 방지합니다. (남은 피해 {box[0]})");
                    Ui.Animate(AnimKind.Banner, null, "옆걸음!");
                    Ui.Sound(SoundKind.Thwart);
                    if (energyPaid && !GameEnded)
                    {
                        Card target = PickEnemy("옆걸음 — 피해 1", true, true, true);
                        if (target != null)
                        {
                            Say($"옆걸음: [energy] 로 지불해 {target.Name}에게 피해 1");
                            DealDamage(target, 1, false, "옆걸음");
                        }
                    }
                    Ui.Refresh();
                    return true;
                }
            });

            // 함께 맞선다 (23034) — 히어로 난입: 아군 캐릭터가 공격으로 피해를 받으려 할 때,
            //  [[어벤져]] 캐릭터 1명과 [[가디언]] 캐릭터 1명을 소진 → 그 피해를 모두 방지하고 공격한 적에게 그만큼 피해.
            list.Add(new ReactionOffer
            {
                Name = "함께 맞선다",
                Label = "피해 모두 방지 + 반사",
                Detail = "함께 맞선다 (손패)",
                Code = "23034",
                Title = "함께 맞선다",
                MessageOf = () => $"피해 {box[0]}점을 받으려 합니다. 어벤져와 가디언을 소진해 모두 막고 공격한 적에게 그만큼 돌려줄까요?",
                Available = () =>
                {
                    if (GameEnded || box[0] <= 0 || attacker == null || !Enemies.Contains(attacker)) return false;
                    // v3.15.22 항목 18 — "a friendly character"라 전 플레이어 손패에서 쓸 수 있다
                    //   (Hero Interrupt라 소유자가 히어로 형태여야 하고, 소진할 어벤져·가디언도
                    //   소유 플레이어 쪽 캐릭터로 본다).
                    Card ev = FindInterruptHandCard("23034", true, out PlayerState owner);
                    if (ev == null) return false;
                    // 웨이브4 재검사(23) — 연합이라 어느 플레이어의 캐릭터든 소진 비용을 낼 수 있다.
                    var avs0 = V38ReadyTraitCharacters("Avenger");
                    var gus0 = V38ReadyTraitCharacters("Guardian");
                    // 구간22 P2 — 한 캐릭터가 두 특성을 다 가져도 서로 다른 2명을 소진해야 한다.
                    return avs0.Any(a => gus0.Any(g => g != a));
                },
                Use = () =>
                {
                    Card ev = FindInterruptHandCard("23034", true, out PlayerState owner);
                    if (ev == null || attacker == null || !Enemies.Contains(attacker)) return false;
                    // 웨이브4 재검사(23) — 소진할 캐릭터를 플레이어가 고른다(연합: 전 플레이어).
                    var avs = V38ReadyTraitCharacters("Avenger");
                    var gus = V38ReadyTraitCharacters("Guardian");
                    avs = avs.Where(a => gus.Any(g => g != a)).ToList();
                    if (avs.Count == 0 || gus.Count == 0) return false;
                    Card avenger = avs.Count == 1 ? avs[0] : PickCharacter("함께 맞선다 — [[어벤져]] 캐릭터", avs);
                    if (avenger == null) return false;
                    gus = gus.Where(g => g != avenger).ToList();
                    if (gus.Count == 0) return false;
                    Card guardian = gus.Count == 1 ? gus[0] : PickCharacter("함께 맞선다 — [[가디언]] 캐릭터", gus);
                    if (guardian == null) return false;
                    using (As(owner))
                    {
                        if (!V38PayAndDiscard(ev, "함께 맞선다")) return false;
                    }
                    avenger.Exhausted = true;
                    guardian.Exhausted = true;
                    Say($"함께 맞선다: {avenger.Name}·{Josa.Eul(guardian.Name)} 소진해 피해 {box[0]}점을 모두 방지하고 {attacker.Name}에게 같은 피해를 줍니다.");
                    int reflected = box[0];
                    box[0] = 0;
                    Ui.Animate(AnimKind.Banner, null, "함께 맞선다!");
                    if (reflected > 0 && Enemies.Contains(attacker)) DealDamage(attacker, reflected, false, "함께 맞선다", true);
                    Ui.Refresh();
                    return true;
                }
            });

            return list;
        }

        // 구간22 재검수 E7 — 함께 맞선다(23034)는 한 공격에 한 번만 기회다.
        // 방어 선언 전 창(OfferAttackInterrupts)에서는 빼고, 실제 피해 대상이 정해진
        // 시점(동료 방어·직접 대상·몰록/켈리 대신 받기·히어로 최종 피해·간접 배정)에만
        // 제시한다. 거절하면 같은 공격에서 다시 제시하지 않는다.
        private readonly Stack<int> _standTogetherFrames = new Stack<int>();
        private readonly HashSet<int> _standTogetherOffered = new HashSet<int>();
        private int _standTogetherSeq;
        private Card _standTogetherIndirectAttacker;

        /// <summary>공격 단위 기회 프레임을 연다(중첩 공격은 각자 한 번).</summary>
        public int BeginStandTogetherAttack()
        {
            int id = ++_standTogetherSeq;
            _standTogetherFrames.Push(id);
            return id;
        }

        public void EndStandTogetherAttack(int id)
        {
            if (_standTogetherFrames.Count > 0 && _standTogetherFrames.Peek() == id)
                _standTogetherFrames.Pop();
            _standTogetherOffered.Remove(id);
        }

        /// <summary>
        /// 간접 <b>공격</b> 피해 배정 — 배정받은 아군 캐릭터가 피해를 받으려 할 때
        /// 함께 맞선다를 제시한다(AssignDamage가 맥락을 본다). 간접 피해 일반
        /// (부스트·배반 효과 등)은 공격이 아니므로 이 경로를 타지 않는다.
        /// </summary>
        public void AssignIndirectAttackDamage(int amount, string source, Card attacker)
        {
            // 모킹버드(04004) — 이 공격의 모든 피해 방지에는 간접 배정도 포함된다.
            // 공격 자체와 공격 뒤 처리는 호출부가 정상 진행하고, 배정만 하지 않는다.
            if (amount > 0 && ConsumeMockingbirdPendingForIndirect(attacker))
            {
                Say($"모킹버드: 이 공격의 간접 피해 {amount}점을 전부 방지합니다.");
                Ui.Refresh();
                return;
            }
            bool ownFrame = _standTogetherFrames.Count == 0;
            int frame = ownFrame ? BeginStandTogetherAttack() : 0;
            Card prev = _standTogetherIndirectAttacker;
            _standTogetherIndirectAttacker = attacker;
            try { AssignDamage(amount, source); }
            finally
            {
                _standTogetherIndirectAttacker = prev;
                if (ownFrame) EndStandTogetherAttack(frame);
            }
        }

        /// <summary>지금 간접 공격 배정 중이면 그 공격자(아니면 null).</summary>
        public Card StandTogetherIndirectAttacker => _standTogetherIndirectAttacker;

        /// <summary>
        /// 구간22 E7 — 함께 맞선다(23034)는 "아군 캐릭터"가 공격 피해를 받을 때라
        /// 동료가 방어하거나 동료가 직접 공격 대상인 경우에도, 최종 피해가 정해진
        /// 시점에 제시한다. 구간22 재검수 — 한 공격 한 번 기회라 이미 제시했으면
        /// (거절 포함) 다시 제시하지 않는다. 공격자가 아군(가모라 등)이면 원문
        /// "attacking enemy"라 제시하지 않는다(Available의 Enemies 검사).
        /// </summary>
        public int OfferStandTogetherInterrupt(int amount, Card attacker)
        {
            if (GameEnded || amount <= 0 || attacker == null) return amount;
            int frame = _standTogetherFrames.Count > 0 ? _standTogetherFrames.Peek() : 0;
            if (frame != 0 && _standTogetherOffered.Contains(frame)) return amount;
            var box = new int[] { amount };
            var offers = V38AttackInterruptOffers(box, attacker).Where(o => o.Code == "23034").ToList();
            if (offers.Count == 0 || offers[0].Available == null || !offers[0].Available())
                return amount;   // 쓸 수 없으면 기회를 소모하지 않는다
            if (frame != 0) _standTogetherOffered.Add(frame);
            ResolveOffersViaQueue(offers, "피해를 받으려 할 때", TriggerKind.Interrupt,
                StageLabel + " 난입!",
                () => $"피해 {box[0]}점을 받으려 합니다. 함께 맞선다로 막을까요?");
            return box[0];
        }

        /// <summary>웨이브4 재검사(23) — 전 플레이어의 준비된 그 특성 캐릭터 목록(연합 비용용).</summary>
        public List<Card> V38ReadyTraitCharacters(string trait)
        {
            var list = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                using (As(p))
                {
                    if (Form == Form.Hero && Identity != null && !Identity.Exhausted && HasTrait(Identity, trait))
                        list.Add(Identity);
                    list.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.Exhausted &&
                                                  !IsTextBlanked(c) && HasTrait(c, trait)));
                }
            }
            return list;
        }

        /// <summary>준비되어 있고 본문이 살아 있는, 그 특성을 가진 아군 캐릭터(히어로 또는 동료).</summary>
        public Card V38ReadyTraitCharacter(string trait)
        {
            if (Form == Form.Hero && Identity != null && !Identity.Exhausted && HasTrait(Identity, trait)) return Identity;
            return Play.FirstOrDefault(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.Exhausted &&
                                            !IsTextBlanked(c) && HasTrait(c, trait));
        }

        // ════════════════════════════════════════════════ 22012 레이스

        /// <summary>
        /// 22012 레이스 — <b>히어로 난입</b>: 부스트 카드가 앞면으로 공개될 때, 레이스를 소진시키고
        /// 레이스에게 피해 1점을 준다 → 그 카드의 부스트 효과를 취소한다.
        /// OfferWave1BBoostInterrupt(부스트 창)가 부른다.
        /// </summary>
        public ReactionOffer V38WraithBoostOffer(Card boost, List<Card> candidates = null)
        {
            // 구간10 — "그 카드"의 부스트 효과만 취소한다. 부스트가 여러 장이면 고르는 창을 띄우고,
            // 다른 부스트 카드의 ★능력은 그대로 해결된다(전역 플래그 폐지).
            Func<List<Card>> targets = () => (candidates ?? new List<Card> { boost })
                .Where(b => b != null && b.Def != null && (BoostCards.Count == 0 || BoostCards.Contains(b)) && !BoostAbilityCanceled(b)).ToList();
            return new ReactionOffer
            {
                Name = "레이스",
                Label = "부스트 효과 취소",
                Detail = "레이스 (필드)",
                Code = "22012",
                Title = "레이스",
                MessageOf = () => targets().Count > 1
                    ? "부스트 카드가 여러 장입니다. 레이스로 어느 카드의 부스트 효과를 취소할까요? (레이스를 소진하고 피해 1)"
                    : $"'{boost.Name}'의 부스트 효과를 취소할까요? (레이스를 소진하고 피해 1)",
                // 웨이브4 재검사 — "you" 제한이 없어 다른 플레이어의 레이스도 쓸 수 있다
                // (히어로 난입이라 조종자가 히어로 형태여야 한다).
                Available = () => !GameEnded && boost != null && targets().Count > 0 && FindWraith() != null,
                Use = () =>
                {
                    Card wraith = FindWraith();
                    if (wraith == null) return false;
                    var list = targets();
                    if (list.Count == 0) return false;
                    Card target = list[0];
                    if (list.Count > 1)
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "레이스",
                            Message = "부스트 효과를 취소할 부스트 카드를 고르세요.",
                            PreviewCode = "22012",
                            CancelLabel = "넘어간다",
                            Mode = ChoiceMode.Interrupt
                        };
                        foreach (Card b in list)
                            prompt.Add($"{b.Name} — 부스트 효과 취소", b, "부스트 카드");
                        int pick = Choose(prompt);
                        if (pick < 0 || pick >= prompt.Options.Count) return false;
                        target = list[pick];
                    }
                    wraith.Exhausted = true;
                    Say($"레이스: 소진하고 피해 1점을 받아 '{target.Name}'의 부스트 효과를 취소합니다.");
                    Ui.Animate(AnimKind.Status, wraith.Uid, "1");
                    DealDamage(wraith, 1, false, "레이스", true);
                    CancelBoostAbilityOf(target);
                    Ui.Refresh();
                    return true;
                }
            };
        }

        /// <summary>웨이브4 재검사 — 조종자가 히어로 형태인, 쓸 수 있는 레이스(22012).</summary>
        private Card FindWraith()
        {
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || p.Form != Form.Hero) continue;
                Card w = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "22012" && !c.Exhausted && !IsTextBlanked(c));
                if (w != null) return w;
            }
            return null;
        }

        // ════════════════════════════════════════════════ 25020 최선의 방어…

        /// <summary>
        /// 25020 최선의 방어… — <b>히어로 난입</b>(방어): 방어할 때 방어 값 대신 공격 값을 사용한다.
        /// 방어 선택 창(AttackPlayerCore)이 부른다. 방어했으면 true(그 뒤 처리는 호출부가 한다).
        /// v3.15.18 — 항목 E: 원문이 "Hero Interrupt (defense): When your hero defends..."라
        /// 공용 격발 큐에 Interrupt 등급으로 태그해 해결한다(RRG p.5 2단계). 난입은 공개
        /// 중에도 대기하지 않으므로 방어 값을 그 자리에서 돌려줄 수 있다.
        /// </summary>
        public bool V38DefendWithAtk(out int defense)
        {
            defense = 0;
            // 방어하려면 히어로를 소진해야 하므로 이미 소진된 히어로는 이 난입으로 방어할 수 없다.
            // 구간24 E7 — 비실체 비전은 방어 자체가 불가능하다.
            if (GameEnded || Form != Form.Hero || Identity == null || Identity.Exhausted || VisionCannotDefend) return false;
            Card ev = V38InHand("25020");
            if (ev == null || !CanAfford(ComputeCost(ev.Def))) return false;
            // 구간24 P2 — 드래곤팽(25006) +2는 죽음의 빛 적을 공격할 때만이라
            // 방어 중에는 상시 +1(HeroAtk에 포함)만 쓴다. 추가분은 더하지 않는다.
            int atkVsAttacker = HeroAtk;
            int box = 0;
            bool used = ResolveSingleOfferViaQueue(new ReactionOffer
            {
                Label = $"사용한다 — 공격 값 {atkVsAttacker}로 방어",
                Detail = ev.Name + " (손패)",
                Card = ev,
                Code = "25020",
                Title = "최선의 방어…",
                MessageOf = () => $"방어 값({HeroDef_}) 대신 공격 값({HeroAtk})으로 방어할까요?",
                Available = () =>
                {
                    Card card = V38InHand("25020");
                    return !GameEnded && Form == Form.Hero && card != null && CanAfford(ComputeCost(card.Def));
                },
                Use = () =>
                {
                    Card card = V38InHand("25020");
                    if (card == null) return false;
                    bool paid;
                    using (RecordDefensePaymentAs("최선의 방어…"))   // 큰 변경 — 간접 전환 시 결제·카드 복원
                        paid = V38PayAndDiscard(card, "최선의 방어…");
                    if (!paid) return false;
                    // 구간24 A3 — 형태 유전은 V38PayAndDiscard가 이미 제시한다.
                    V38AfterDefenseCardPlayed(card);   // 구간24 E5 — [[방어]] 카드 플레이 뒤 물처럼 흐르듯(26016)
                    box = HeroAtk;   // 구간24 P2 — 드래곤팽 추가분은 공격 중에만
                    return true;
                }
            }, "히어로가 방어할 때", TriggerKind.Interrupt);
            defense = box;
            return used;
        }

        // ════════════════════════════════════════════════ 25035 예비 동작

        /// <summary>
        /// 25035 예비 동작 — <b>히어로 난입</b>: 당신이 하수인과 교전하게 될 때, 이 카드를 버린다 →
        /// 당신의 히어로를 준비시킨다. PutMinion 이 하수인을 교전 상태로 놓은 뒤 부른다.
        /// </summary>
        public void V38OfferStandReady(Card minion)
        {
            if (GameEnded || Form != Form.Hero || HeroTriggersBlocked || minion == null) return;
            Card card = V38InPlay("25035");
            // 히어로가 이미 준비돼 있어도 버리는 것 자체는 선택할 수 있다(버리기 반응 등).
            if (card == null || Identity == null) return;
            var p = new ChoicePrompt
            {
                Title = "예비 동작",
                Message = $"{Josa.Iga(minion.Name)} 당신과 교전합니다. 예비 동작을 버리고 히어로를 준비시킬까요?",
                PreviewCode = "25035",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 카드를 버리고 히어로 준비", card, card.Name);
            if (Choose(p) != 0) return;
            DiscardFromPlay(card, "예비 동작");
            if (GameEnded) return;
            if (TryReady(Identity, "예비 동작"))
            {
                Say("예비 동작: 히어로가 준비됩니다.");
                Ui.Animate(AnimKind.Banner, null, "준비!");
            }
            AfterPreparationTriggered(card, Active);   // 구간10 근사1
            Ui.Refresh();
        }

        // ════════════════════════════════════════════════ 22033 가디언즈 오브 갤럭시

        /// <summary>
        /// 22033 가디언즈 오브 갤럭시 — 당신의 캐릭터가 모두 [[가디언]] 특성을 가졌다면
        /// "<b>반응</b>: 동료에게 업그레이드를 플레이한 뒤, 카드 1장을 뽑습니다."를 얻는다.
        /// </summary>
        public void V38AfterUpgradeOnAlly(Card upgrade, Card ally)
        {
            if (GameEnded || _v38InGuardiansDraw || upgrade == null || ally == null) return;
            Card support = V38InPlay("22033");
            if (support == null) return;
            if (Identity == null || !HasTrait(Identity, "Guardian")) return;
            if (Play.Any(c => c.Def != null && c.Def.Kind == CardType.Ally && !HasTrait(c, "Guardian"))) return;
            // 웨이브4 재검사 — 선택 반응이라 사용 여부를 묻는다.
            var gp = new ChoicePrompt { Title = "가디언즈 오브 갤럭시", Message = $"{ally.Name}에게 업그레이드를 플레이했습니다. 카드 1장을 뽑을까요?", PreviewCode = "22033", CancelLabel = "넘어간다" };
            gp.Add("카드 1장을 뽑는다");
            if (Choose(gp) != 0) return;
            _v38InGuardiansDraw = true;
            try
            {
                Say($"가디언즈 오브 갤럭시: {ally.Name}에게 업그레이드를 플레이해 카드 1장을 뽑습니다.");
                DrawToHand(1);
                Ui.Refresh();
            }
            finally { _v38InGuardiansDraw = false; }
        }

        // ════════════════════════════════════════════════ 26016 물처럼 흐르듯

        /// <summary>
        /// 26016 물처럼 흐르듯 — <b>반응</b>: 당신이 [[방어]] 카드를 플레이한 뒤, 공격한 적에게 피해 1점을 준다.
        /// </summary>
        public void V38AfterDefenseCardPlayed(Card played)
        {
            if (GameEnded || played == null || played.Def == null) return;
            if (!HasTrait(played, "Defense") && !HasTrait(played, "Defense")) return;
            // 2026-12-15 의무 감사 — 방어 카드로 방어한 뒤에도 티찰라의 그림자 카운터 감소.
            W95ObligationAfterAct(Active);
            // 웨이브4 재검사(26) — 선택 반응이라 장수마다 사용 여부를 묻는다.
            foreach (Card flow in Play.Where(c => c != null && c.Def != null && c.Def.Code == "26016" && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded || !Play.Contains(flow)) return;
                Card attacker = V38LastAttacker;
                if (attacker == null || !Enemies.Contains(attacker)) return;
                var p = new ChoicePrompt
                {
                    Title = "물처럼 흐르듯",
                    Message = $"[[방어]] 카드를 플레이했습니다. 공격한 적 {attacker.Name}에게 피해 1점을 줄까요?",
                    PreviewCode = "26016",
                    CancelLabel = "넘어간다"
                };
                p.Add("피해 1점을 준다", flow, flow.Name);
                if (Choose(p) != 0) continue;
                Say($"물처럼 흐르듯: [[방어]] 카드를 내어 {attacker.Name}에게 피해 1");
                Ui.Animate(AnimKind.HeroStrike, attacker.Uid, "1");
                Ui.Pause(180);
                DealDamage(attacker, 1, false, "물처럼 흐르듯");
                Ui.Refresh();
            }
        }

        // ════════════════════════════════════════════════ 26014 프로텍터

        /// <summary>
        /// 26014 프로텍터 — <b>난입</b>: 프로텍터가 피해를 받으려 할 때, [mental] 자원 1개를 소비 →
        /// 그 피해를 1 줄인다. (라운드당 1회 제한.) DealDamage 가 부른다.
        /// </summary>
        public int V38ProtectorReduce(Card target, int amount)
        {
            if (GameEnded || amount <= 0 || target == null || target.Def == null) return amount;
            if (target.Tough) return amount;   // 강인함이 방지 난입보다 먼저 막는다
            // 웨이브4 재검사(26) — 조종 플레이어 기준으로 판정·결제한다(다른 플레이어 동료여도).
            PlayerState controller = ControllerOf(target);
            if (target.Def.Code != "26014" || controller == null || !controller.Play.Contains(target) || IsTextBlanked(target)) return amount;
            if (controller != Active)
            {
                using (As(controller)) return V38ProtectorReduce(target, amount);
            }
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). 인스턴스별 한도(프로텍터 카드 1장당).
            //   _v38ProtectorRound 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("26014", "interrupt"), target, Active)) return amount;
            var opts = BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            if (opts.Count == 0) return amount;
            var p = new ChoicePrompt
            {
                Title = "프로텍터",
                Message = $"피해 {amount}점을 받으려 합니다. [mental] 자원 1개를 소비해 1 줄일까요? (라운드당 1회)",
                PreviewCode = "26014",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "그냥 받는다"
            };
            p.Add("사용한다 — 피해 1 감소", target, target.Name);
            if (Choose(p) != 0) return amount;
            var req = new PaymentRequest
            {
                Title = "프로텍터", CardKo = target.Def.Ko,
                Message = "[mental] 자원 1개(만능 가능)를 소비합니다.",
                Card = target.Def, Cost = 1, RequireMix = "m", CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return amount;
            ApplyPayment(pay, 1);
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("26014", "interrupt"), target, Active);
            _v38ProtectorRound[target.Uid] = Round;
            Say($"프로텍터: 피해 1점을 줄입니다. (남은 피해 {Math.Max(0, amount - 1)})");
            Ui.Refresh();
            return Math.Max(0, amount - 1);
        }

        // ════════════════════════════════════════════════ 26022 머신 맨

        /// <summary>
        /// 26022 머신 맨 — <b>난입</b>: 머신 맨이 공격하거나 저지할 때, 아무 종류의 자원을 최대 3개까지 소비 →
        /// 소비한 자원 1개마다 이번 사용에서 저지 +1, 공격 +1을 얻는다. 늘어난 수치를 돌려준다.
        /// </summary>
        public int V38MachineManBoost(Card ally)
        {
            if (GameEnded || ally == null || ally.Def == null || ally.Def.Code != "26022" || IsTextBlanked(ally)) return 0;
            var opts = BuildPaymentOptions(null);
            if (opts.Count == 0) return 0;
            var p = new ChoicePrompt
            {
                Title = "머신 맨",
                Message = "자원을 최대 3개까지 소비해 이번 사용에서 자원 1개당 저지 +1, 공격 +1을 얻습니다.",
                PreviewCode = "26022",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            for (int n = 1; n <= 3; n++) p.Add($"자원 {n}개 소비 (공격·저지 +{n})", n);
            int pick = Choose(p);
            if (pick < 0 || pick >= p.Options.Count) return 0;
            int want = (int)p.Options[pick].Tag;
            var req = new PaymentRequest
            {
                Title = "머신 맨", CardKo = ally.Def.Ko,
                Message = $"자원 {want}개를 소비하세요.", Card = ally.Def, Cost = want, CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled) return 0;
            int spent = Math.Min(want, pay.Total);
            if (spent <= 0) return 0;
            ApplyPayment(pay, spent);
            Say($"머신 맨: 자원 {spent}개 소비 → 이번 사용에서 공격·저지 +{spent}");
            return spent;
        }

        // ════════════════════════════════════════════════ 26020 내 뒤로!

        /// <summary>
        /// 26020 내 뒤로! — <b>히어로 난입</b>: 조우 덱에서 배반 카드가 공개될 때, 그 카드의
        /// <b>공개될 때</b> 효과를 취소합니다. 대신 빌런이 당신을 공격합니다.
        /// Encounter.RevealDrawnEncounterCard 가 배반 공개 직전에 부른다(취소했으면 true).
        /// v3.15.18 — 항목 E: 원문이 "Hero Interrupt: When a treachery card is revealed..."라
        /// 공용 격발 큐에 Interrupt 등급으로 태그해 공개 도중에 해결한다(RRG p.5 2단계 · p.38).
        /// </summary>
        public bool V38TryCancelTreachery(Card treachery)
        {
            if (GameEnded || treachery == null || Villain == null) return false;
            if (HeroTriggersBlocked) return false;
            // 웨이브4 재검사(26) — "당신" 제한이 없는 히어로 난입이라 전 플레이어 손패에서 쓸 수 있다
            //   (경고 09021과 같은 처리). 빌런은 그 카드를 쓴 플레이어를 공격한다.
            Card ev = FindInterruptHandCard("26020", true, out PlayerState owner);
            if (ev == null) return false;
            return ResolveSingleOfferViaQueue(new ReactionOffer
            {
                Label = $"사용한다 — 효과 취소 + 빌런이 공격 (비용 {ComputeCost(ev.Def)})",
                Detail = ev.Name + " (손패)",
                Card = ev,
                Code = "26020",
                Title = "내 뒤로!",
                Message = $"{Josa.QIga(treachery.Def.Ko)} 공개되었습니다. 카드를 내서 그 '공개될 때' 효과를 취소하고, 대신 빌런의 공격을 받을까요?",
                Available = () =>
                {
                    Card card = FindInterruptHandCard("26020", true, out PlayerState o);
                    return !GameEnded && Villain != null && !HeroTriggersBlocked && card != null;
                },
                Use = () =>
                {
                    Card card = FindInterruptHandCard("26020", true, out PlayerState o);
                    if (card == null || Villain == null) return false;
                    using (As(o))
                    {
                        if (!V38PayAndDiscard(card, "내 뒤로!")) return false;
                        Say($"내 뒤로!: '{treachery.Name}'의 공개될 때 효과를 취소합니다. 대신 {Josa.Iga(Villain.Name)} {Josa.Eul(o.Label)} 공격합니다.");
                        Ui.Animate(AnimKind.Banner, null, "내 뒤로!");
                        ToEncounterDiscard(treachery);
                        Ui.Refresh();
                        Ui.Pause(220);
                        VillainAttacks(treachery.Def.Ko + " (내 뒤로!)");
                        // RRG v1.8 — 쇄도는 "공개될 때"와 동등한 격발 능력이라 취소에 함께 사라진다.
                    }
                    return true;
                }
            }, "배반 카드가 공개될 때", TriggerKind.Interrupt);
        }

        // ════════════════════════════════════════════════ 26034 우연한 만남

        /// <summary>
        /// 26034 우연한 만남 — <b>난입</b>: 장착된 부가 음모가 격파될 때, 덱과 버린 카드 더미에서
        /// 동료 1장을 찾아 손에 넣는다. 덱을 섞는다. CompleteSideScheme 이 부른다.
        /// </summary>
        public bool V38TryChanceEncounter(Card scheme)
        {
            if (GameEnded || scheme == null) return false;
            Card ch = scheme.Attachments.FirstOrDefault(a => a != null && a.Def != null && (a.Def.Code == "26034" || a.Def.Code == "60025"));   // Wave 11 — 우연한 만남 재판(60025)도 같은 처리
            if (ch == null || IsTextBlanked(ch)) return false;   // 구간24 A5 — 본문 무효면 난입 없음
            // 웨이브4 재검사(26) — 선택 난입이라 사용 여부를 묻고, 찾을 동료도 고른다.
            //   탐색·버리기는 카드 소유 플레이어 기준이다.
            PlayerState owner = ch.Owner ?? Active;
            using (As(owner))
            {
                var allies = Deck.Concat(Discard).Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
                var ask = new ChoicePrompt
                {
                    Title = "우연한 만남",
                    Message = "장착된 부가 음모가 격파됩니다. 덱과 버린 카드 더미에서 동료 1장을 찾아 손에 넣을까요?",
                    PreviewCode = ch.Def.Code,
                    CancelLabel = "넘어간다"
                };
                foreach (Card a in allies) ask.Add(a.Name + " 가져오기", a);
                if (allies.Count == 0) ask.Add("동료를 찾지 못한다");
                int i = Choose(ask);
                scheme.Attachments.Remove(ch);
                ch.Host = null;
                if (i >= 0 && i < ask.Options.Count && ask.Options[i].Tag is Card pick)
                {
                    Deck.Remove(pick);
                    Discard.Remove(pick);
                    ResetCard(pick);
                    pick.Zone = Zone.Hand;
                    EnterHand(Active, pick);
                    Say($"우연한 만남: {Josa.Eul(pick.Name)} 손에 넣습니다.");
                }
                else Say("우연한 만남: 동료를 가져오지 않습니다.");
                Shuffle(Deck);
                ResetCard(ch);
                ch.Zone = Zone.Discard;
                Discard.Add(ch);
                Ui.Refresh();
            }
            return true;
        }
    }
}
