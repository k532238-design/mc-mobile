using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v1.9.3 — 이번 판의 마무리 보강.
    ///  · 기술 절도(12026): [[기술]] 플레이어 카드의 **인쇄된 본문 전체**를 없는 것으로 취급한다
    ///    (상시 스탯·전환 반응·자동/반응/난입·클릭 능력·자원 생성 전부).
    ///  · Wave 2 난입 카드의 자동 창: 사이드 스텝(14015) · 마법 방패(15008) · 현실 왜곡(15006) ·
    ///    질서와 혼돈(14018·15018) · 최후의 저항(15029) · 전세 역전(15015) · 매복(13017).
    ///  · 캉 2단계 '시간의 지배자(2B)' 카드를 화면 중앙에 크게 보여 준다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 기술 절도 (12026)

        /// <summary>기술 절도(12026)가 플레이 영역에 있는가.</summary>
        public bool TechTheftInPlay
        {
            get
            {
                // 구간12 재검수 — 캉 시간대 분리 중 다른 영역의 기술 절도는 이 영역에 걸리지 않는다.
                return SideSchemes.Any(s => s != null && s.Def != null && s.Def.Code == "12026" &&
                    (s.Owner == null || KangSameZone(s.Owner, Active)));
            }
        }

        /// <summary>
        /// '플레이어 카드'이면서 [[기술]] 특성을 가진 카드인가.
        /// 조우 덱 카드(빌런 장착·환경)는 플레이어 카드가 아니므로 대상이 아니다.
        /// </summary>
        public static bool IsTechPlayerCard(CardDef d)
        {
            if (d == null) return false;
            if (d.Faction == Faction.Encounter) return false;
            return TraitsContain(d.Traits, "Tech");
        }

        /// <summary>기술 절도로 본문이 무효가 되는 카드인가(정의 기준).</summary>
        public bool IsTextBlanked(CardDef d)
        {
            return TechTheftInPlay && IsTechPlayerCard(d);
        }

        public bool IsTextBlanked(Card c)
        {
            if (c != null && VivianBlankedCards.Contains(c)) return true;   // v3.4 비비안(29024) — 복사본마다
            if (W64IsBlankedMinion(c)) return true;              // v3.13 눈보라 — 하수인 본문 무효
            if (Wave1IsBlankedThisPhase(c)) return true;         // v3.15.6 05028 에디슨의 거대 로봇 — 이번 단계 본문 무효
            // 웨이브4 재검사 D — 전사한 전사(21153)·매혹(21178)으로 하수인이 된 동료는
            // 본문이 없는 것으로 취급한다.
            if (c != null && c.AsMinion) return true;
            if (W74AntiRegenBlanked(c)) return true;   // 구간42 E5 — 재생 방지 광선(44040) 공격 범위
            // 웨이브7 검수(44) — 44035 타불라 라사 16: 아이덴티티 인쇄 텍스트 무효(특성 제외).
            if (c != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "44035")) return true;
            // 웨이브5 재검사 C — 27127 거리의 공황: 장소·페르소나 서포트 인쇄 본문 무효.
            if (c != null && SmTextBlankedSupport(c)) return true;
            // 39061 가족 문제: 그 플레이어의 각 서포트 인쇄 본문 무효(특성 제외).
            if (c != null && W66FamilyMattersBlanked(c)) return true;
            // 웨이브7 검수 B — 억제 목걸이(40092): 아이덴티티 인쇄 본문 무효(특성 제외)
            if (c != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "40092")) return true;
            // v3.16.11 — 금속에 휘감기다(49007): 장착된 하수인의 인쇄 텍스트 상자를 없는 것으로 취급.
            if (c != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "49007" && !IsTextBlanked(a.Def))) return true;
            // 웨이브8 검수 A — 역병 강제 반응·역병과 전염병(45088): 아이덴티티 본문 무효(특성 제외).
            if (c != null && Players.Any(p => p != null && p.W83IdentityBlank && p.Identity == c)) return true;
            return c != null && IsTextBlanked(c.Def);
        }

        /// <summary>본문이 무효인 카드를 발동하려 할 때 보여 줄 한 줄(아니면 null).</summary>
        public string TextBlankBlock(Card c)
        {
            if (c == null || c.Def == null) return null;
            if (SmTextBlankedSupport(c))
                return $"{c.Def.Ko}: 거리의 공황 때문에 이 서포트의 인쇄 본문이 무효입니다.";
            if (W66FamilyMattersBlanked(c))
                return $"{c.Def.Ko}: 가족 문제 때문에 이 서포트의 인쇄 본문이 무효입니다.";
            if (!IsTextBlanked(c.Def)) return null;
            return $"{c.Def.Ko}: 기술 절도로 카드의 본문이 무효입니다.";
        }

        // ══════════════════════════════════════════════ 피해 방지 난입 (14015 · 15008)

        /// <summary>
        /// 피해를 받으려 할 때의 v1.9.3 난입 목록 — 사이드 스텝(14015) · 마법 방패(15008).
        /// Wave1B 목록과 같은 창에 모여 보이도록 ReactionOffer 로 만든다.
        /// </summary>
        public List<ReactionOffer> V193DamagePreventionOffers(int[] box, Card target)
        {
            var list = new List<ReactionOffer>();
            if (box == null) return list;

            // 사이드 스텝 (14015) — 내가 피해를 받으려 할 때, 피해 3 방지. 에너지로 지불했다면 적 하나에게 피해 1.
            list.Add(new ReactionOffer
            {
                Name = "사이드 스텝",
                Label = "피해 3 방지",
                Detail = "사이드 스텝 (손패)",
                Code = "14015",
                Title = "사이드 스텝",
                MessageOf = () => $"피해 {box[0]}점 중 3점을 방지할까요? (에너지 자원으로 지불하면 적 하나에게 피해 1)",
                Available = () =>
                {
                    // 웨이브2 재검사(퀵실버) — <b>히어로 난입</b>이라 일상 형태에서는 쓸 수 없다.
                    if (GameEnded || box[0] <= 0 || Form != Form.Hero) return false;
                    if (target != null && target != Identity) return false;
                    Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "14015");
                    return ev != null && CanAfford(ComputeCost(ev.Def));
                },
                Use = () =>
                {
                    Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "14015");
                    if (ev == null) return false;
                    int cost = ComputeCost(ev.Def);
                    bool energy = false;
                    PaymentResult pay = null;
                    if (cost > 0)
                    {
                        var req = new PaymentRequest
                        {
                            Title = "사이드 스텝",
                            CardKo = ev.Def.Ko,
                            Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                            Card = ev.Def,
                            PlayingCard = ev,
                            Cost = cost
                        };
                        req.Options.AddRange(BuildPaymentOptions(ev));
                        pay = Ui.Pay(req);
                        if (pay == null || pay.Cancelled) return false;
                        energy = pay.HasType("energy");
                        ApplyPayment(pay, cost, ev);
                    }
                    else ConsumeOneShotDiscounts(ev);
                    if (IsHandLike(ev)) DiscardFromHand(ev);
                    if (pay != null) W6OnEventPayment(ev, pay);   // 정리2 묶음2 C13 — 방어 에너지 드로우
                    box[0] = Math.Max(0, box[0] - 3);
                    Say($"사이드 스텝: 피해 3 방지 (남은 피해 {box[0]})");
                    Ui.Animate(AnimKind.Banner, null, "사이드 스텝!");
                    OfferMorphogenetics(ev);   // 구간8 — [[방어]] 이벤트 플레이 뒤 형태 유전
                    V38AfterDefenseCardPlayed(ev);   // 정리1B C14 — 방어 카드 후속 반응(물처럼 흐르듯·그림자 카운터), 26019 뒤군 기준
                    if (energy && !GameEnded)
                    {
                        Card t = PickEnemy("사이드 스텝 — 피해 1", true, true, true);   // 피해 효과는 공격이 아니다
                        if (t != null)
                        {
                            Say($"사이드 스텝: 에너지로 지불 → {t.Name}에게 피해 1");
                            DealDamage(t, 1, false, "사이드 스텝");
                        }
                    }
                    return true;
                }
            });

            // 마법 방패 (15008) — 아군 캐릭터가 피해를 받으려 할 때, 버리고 피해 3 방지.
            list.Add(new ReactionOffer
            {
                Name = "마법 방패",
                Label = "피해 3 방지",
                Detail = "마법 방패 (필드)",
                Code = "15008",
                Title = "마법 방패",
                MessageOf = () =>
                {
                    string who = target != null ? target.Name : HeroName;
                    return $"{Josa.Iga(who)} 피해 {box[0]}점을 받으려 합니다. 마법 방패를 버리고 3점을 방지할까요?";
                },
                Available = () =>
                {
                    if (GameEnded || box[0] <= 0) return false;
                    // 구간14 재검수 B — 강인함이 먼저 막는 피해에는 제시하지 않는다
                    // (관통 공격이면 강인함이 벗겨지므로 예외).
                    if (target != null && target.Tough && !AttackPiercingForPrevention) return false;
                    if (target != null && target != Identity && !AllPlay.Contains(target)) return false;
                    // v3.15.22 항목 18 — "a friendly character"라 다른 플레이어 필드의
                    //   마법 방패도 쓸 수 있다(Hero Interrupt라 소유자가 히어로 형태여야 함).
                    return FindInterruptPlayCard("15008", true, out _) != null;
                },
                Use = () =>
                {
                    Card shield = FindInterruptPlayCard("15008", true, out PlayerState owner);
                    if (shield == null) return false;
                    using (As(owner)) DiscardFromPlay(shield, "마법 방패");
                    box[0] = Math.Max(0, box[0] - 3);
                    Say($"마법 방패: 피해 3 방지 (남은 피해 {box[0]})");
                    Ui.Animate(AnimKind.Banner, null, "마법 방패!");
                    return true;
                }
            });

            return list;
        }

        // ══════════════════════════════════════════════ 조우 카드 공개 난입 (15006 · 14018 · 15018)

        /// <summary>
        /// 조우 카드가 공개되었을 때의 v1.9.3 난입.
        ///  · 현실 왜곡(15006): 어떤 조우 카드든 모든 효과를 취소하고 버린 뒤, 그 카드의 부스트 아이콘 수만큼 조우 덱을 버린다.
        ///  · 질서와 혼돈(14018·15018): 배반의 '공개될 때'를 취소하고 빌런에게 피해 2.
        /// 하나라도 썼으면 true(공개 해결을 멈춘다).
        /// v3.15.18 — 항목 E: 두 카드 모두 원문이 "Hero Interrupt: When an encounter/
        /// treachery card is revealed..."라 공용 격발 큐에 Interrupt 등급으로 태그해 공개
        /// 도중에 해결한다(RRG p.5 2단계 · p.38). 한 창에 합치면 난입 창의 다중 선택으로
        /// 둘 다 쓸 수 있게 돼 취소가 겹치므로, 옛 순서대로 한 장씩 묻는다.
        /// 구간14 재검수 B — 현실 왜곡은 2인에서 소유자별로 차례로 제시한다(첫 소유자가
        /// 거절하거나 지불을 취소하면 다음 소유자). 지불 취소는 사용이 아니므로
        /// 모든 소유자가 거절·취소한 뒤에는 질서와 혼돈도 제시한다.
        /// </summary>
        public bool V193OfferEncounterCancel(Card revealed)
        {
            if (GameEnded || revealed == null) return false;

            // 현실 왜곡 (15006) — 조우 카드 전체 취소. Hero Interrupt라 히어로 형태에서만.
            // 웨이브2 확인 필요 52 — 경고(09021)와 비슷하게 2인에서는 전 플레이어 손패에서 찾는다.
            // 구간14 재검수 B — 소유자별 차례 제시: 한 소유자가 거절하거나 지불을
            // 취소하면 다음 소유자에게 묻는다(같은 소유자에게 다시 묻지 않는다).
            {
                int icons = revealed.Def.Boost;
                // 확인 문구 — 인쇄 아이콘 수에 보정(다음 진화·문장·혼돈 통제)이
                // 걸릴 수 있으면 그 가능성을 함께 표시한다(실제 장수는 사용 시점에 셈).
                bool correctionPossible =
                    SideSchemes.Any(sc => sc.Def != null && sc.Def.Code == "15024" && !IsTextBlanked(sc)) ||
                    Players.Any(pl => pl != null && !pl.Defeated &&
                        pl.Play.Any(c => c.Def != null && c.Def.Code == "15009" && !c.Exhausted && !IsTextBlanked(c))) ||
                    Players.Any(pl => pl != null && !pl.Defeated && pl.Form == Form.Hero &&
                        pl.HeroIs("15001a") && pl.Identity != null && !IsTextBlanked(pl.Identity));
                string discardNote = correctionPossible
                    ? $"조우 덱 맨 위를 공개된 카드의 부스트 아이콘 수(인쇄 {icons}개, 다음 진화·문장·혼돈 통제 보정에 따라 달라질 수 있음)만큼 버립니다"
                    : $"조우 덱 맨 위 {icons}장을 버립니다";
                foreach (PlayerState realityOwner in InterruptOwnersInOrder().ToList())
                {
                    if (GameEnded) return false;
                    if (realityOwner.Form != Form.Hero) continue;
                    Card reality = HandLikeCards(realityOwner).FirstOrDefault(c => c.Def.Code == "15006");
                    if (reality == null) continue;
                    using (As(realityOwner)) { if (!CanAfford(ComputeCost(reality.Def))) continue; }
                    PlayerState owner = realityOwner;
                    bool paymentCancelled = false;
                    bool used = ResolveSingleOfferViaQueue(new ReactionOffer
                    {
                        Label = "사용한다 — 효과 취소",
                        Detail = reality.Name + " (손패)" + (PlayerCount > 1 ? $" — {owner.Label}" : ""),
                        Card = reality,
                        Code = "15006",
                        Title = "현실 왜곡",
                        Message = $"'{revealed.Def.Ko}'의 모든 효과를 취소하고 버릴까요? ({discardNote})",
                        Available = () =>
                        {
                            using (As(owner))
                            {
                                Card card = HandLikeCards().FirstOrDefault(c => c.Def.Code == "15006");
                                return !GameEnded && Form == Form.Hero && card != null && CanAfford(ComputeCost(card.Def));
                            }
                        },
                        Use = () =>
                        {
                          using (As(owner))
                          {
                            Card card = HandLikeCards().FirstOrDefault(c => c.Def.Code == "15006");
                            if (card == null) return false;
                            int cost = ComputeCost(card.Def);
                            if (cost > 0)
                            {
                                var req = new PaymentRequest
                                {
                                    Title = "현실 왜곡",
                                    CardKo = card.Def.Ko,
                                    Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                                    Card = card.Def,
                                    PlayingCard = card,
                                    Cost = cost
                                };
                                req.Options.AddRange(BuildPaymentOptions(card));
                                PaymentResult pay = Ui.Pay(req);
                                // 지불 취소는 거절과 구분해 기록만 하고, 다음 소유자·
                                // 질서와 혼돈 제시를 막지 않는다(사용한 것이 아니다).
                                if (pay == null || pay.Cancelled) { paymentCancelled = true; return false; }
                                ApplyPayment(pay, cost, card);
                            }
                            else ConsumeOneShotDiscounts(card);
                            if (IsHandLike(card)) DiscardFromHand(card);
                            ToEncounterDiscard(revealed);
                            Say($"현실 왜곡: '{revealed.Name}'의 모든 효과를 취소하고 버립니다.");
                            Ui.Animate(AnimKind.Banner, null, "현실 왜곡!");
                            Ui.Sound(SoundKind.Thwart);
                            // 구간14 확정1 — 버릴 장수는 공개된 카드의 부스트 아이콘을
                            //   세는 것이라 다음 진화(+1)·문장(±1)·혼돈 통제(대체)가 걸린다.
                            int discardCount = CountBoostIcons(icons, new List<Card> { revealed });
                            // 구간14 결정 — 모든 효과 취소라 쇄도까지 사라진다(현행 유지).
                            // 조우 덱 버리기는 덱이 비면 멈춘다(RRG v1.8).
                            if (!GameEnded) DiscardTopEncounterCards(discardCount, "현실 왜곡");
                            Ui.Refresh();
                            return true;
                          }
                        }
                    }, "조우 카드가 공개될 때", TriggerKind.Interrupt);
                    if (used) return true;
                    // 거절이든 지불 취소든 이 소유자는 넘어가고 다음 소유자에게 묻는다.
                    _ = paymentCancelled;
                }
            }

            // 질서와 혼돈 (14018 · 15018) — 배반의 '공개될 때' 취소 + 빌런에게 피해 2
            if (revealed.Def.Kind == CardType.Treachery)
            {
                // Hero Interrupt + 팀업(퀵실버·스칼렛 위치가 모두 플레이 영역에 있어야 함).
                // 웨이브2 확인 필요 43 — 2인에서는 전 플레이어 손패에서 찾는다(소유자 순서 우선).
                Card chaos = null;
                PlayerState chaosOwner = null;
                if (W63TeamUpCharactersInPlay("15018"))
                {
                    foreach (PlayerState owner in InterruptOwnersInOrder())
                    {
                        if (owner.Form != Form.Hero) continue;
                        Card found = HandLikeCards(owner).FirstOrDefault(c => c.Def.Code == "14018" || c.Def.Code == "15018");
                        if (found == null) continue;
                        using (As(owner)) { if (!CanAfford(ComputeCost(found.Def))) continue; }
                        chaos = found; chaosOwner = owner; break;
                    }
                }
                if (chaos != null)
                {
                    return ResolveSingleOfferViaQueue(new ReactionOffer
                    {
                        Label = "사용한다 — 효과 취소 + 피해 2",
                        Detail = chaos.Name + " (손패)" + (PlayerCount > 1 ? $" — {chaosOwner.Label}" : ""),
                        Card = chaos,
                        Code = chaos.Def.Code,
                        Title = "질서와 혼돈",
                        Message = $"'{revealed.Def.Ko}'의 '공개될 때' 효과를 취소하고 {Villain?.Def.Ko}에게 피해 2를 줄까요?",
                        Available = () =>
                        {
                            using (As(chaosOwner))
                            {
                                Card card = HandLikeCards().FirstOrDefault(c => c.Def.Code == "14018" || c.Def.Code == "15018");
                                return !GameEnded && Form == Form.Hero && W63TeamUpCharactersInPlay("15018")
                                    && card != null && CanAfford(ComputeCost(card.Def));
                            }
                        },
                        Use = () =>
                        {
                          using (As(chaosOwner))
                          {
                            Card card = HandLikeCards().FirstOrDefault(c => c.Def.Code == "14018" || c.Def.Code == "15018");
                            if (card == null) return false;
                            int cost = ComputeCost(card.Def);
                            if (cost > 0)
                            {
                                var req = new PaymentRequest
                                {
                                    Title = "질서와 혼돈",
                                    CardKo = card.Def.Ko,
                                    Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                                    Card = card.Def,
                                    PlayingCard = card,
                                    Cost = cost
                                };
                                req.Options.AddRange(BuildPaymentOptions(card));
                                PaymentResult pay = Ui.Pay(req);
                                if (pay == null || pay.Cancelled) return false;
                                ApplyPayment(pay, cost, card);
                            }
                            else ConsumeOneShotDiscounts(card);
                            if (IsHandLike(card)) DiscardFromHand(card);
                            ToEncounterDiscard(revealed);
                            Say($"질서와 혼돈: '{revealed.Name}'의 '공개될 때'를 취소합니다.");
                            Ui.Animate(AnimKind.Banner, null, "질서와 혼돈!");
                            if (!GameEnded && Villain != null)
                            {
                                Say($"질서와 혼돈: {Villain.Name}에게 피해 2");
                                DealDamage(Villain, 2, false, "질서와 혼돈");
                            }
                            // RRG v1.8 — 쇄도는 "공개될 때: 뒷면 조우 카드 1장을 준다"와 동등한
                            // 격발 능력이라, "공개될 때" 취소에 쇄도도 함께 취소된다.
                            Ui.Refresh();
                            return true;
                          }
                        }
                    }, "배반 카드가 공개될 때", TriggerKind.Interrupt);
                }
            }
            return false;
        }

        // ══════════════════════════════════════════════ 동료 공격 난입 (15029) · 저지 반응 (15015)


        /// <summary>최후의 저항(15029) — 조종 중인 동료가 공격할 때, +3 공격력. 공격이 끝나면 그 동료를 버린다.
        /// 구간14 재검수 B — 같은 공격에 사본을 연속으로 쓸 수 있다(거절한 사본은 다시 묻지 않음).
        /// 동료 버리기는 사본 수와 무관하게 공격 뒤 한 번만이다(V193LastStandUsed).</summary>
        public int V193OfferLastStand(Card ally)
        {
            V193LastStandUsed = false;
            if (GameEnded || ally == null || Form != Form.Hero) return 0;
            int bonus = 0;
            var declined = new HashSet<Card>();
            while (!GameEnded)
            {
                Card ev = Hand.FirstOrDefault(c => c.Def.Code == "15029" && !declined.Contains(c) &&
                                                   CanAfford(ComputeCost(c.Def)));
                if (ev == null) break;
                var p = new ChoicePrompt
                {
                    Title = "최후의 저항",
                    Message = bonus > 0
                        ? $"{ally.Name}의 공격에 최후의 저항을 한 장 더 써서 공격 +3을 추가로 줄까요? (현재 +{bonus}, 공격이 끝나면 그 동료를 버립니다)"
                        : $"{ally.Name}의 공격에 공격 +3을 줄까요? (공격이 끝나면 그 동료를 버립니다)",
                    PreviewCode = "15029",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 공격 +3", ev, ev.Name + " (손패)");
                if (Choose(p) != 0) { declined.Add(ev); continue; }
                if (!Hand.Contains(ev)) break;
                int cost = ComputeCost(ev.Def);
                if (cost > 0)
                {
                    var req = new PaymentRequest
                    {
                        Title = "최후의 저항",
                        CardKo = ev.Def.Ko,
                        Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                        Card = ev.Def,
                        PlayingCard = ev,
                        Cost = cost
                    };
                    req.Options.AddRange(BuildPaymentOptions(ev));
                    PaymentResult pay = Ui.Pay(req);
                    if (pay == null || pay.Cancelled) { declined.Add(ev); continue; }
                    ApplyPayment(pay, cost, ev);
                }
                else ConsumeOneShotDiscounts(ev);
                DiscardFromHand(ev);
                V193LastStandUsed = true;
                bonus += 3;
                Say($"최후의 저항: {ally.Name}의 이번 공격 +3 (합계 +{bonus}, 공격이 끝나면 버립니다)");
            }
            return bonus;
        }

        /// <summary>최후의 저항 — 공격이 끝난 뒤 그 동료를 버린다.</summary>
        public void V193AfterLastStand(Card ally)
        {
            if (!V193LastStandUsed) return;
            V193LastStandUsed = false;
            if (ally != null && Play.Contains(ally))
            {
                DiscardFromPlay(ally, "최후의 저항");
                Say($"최후의 저항: {Josa.Eul(ally.Name)} 버립니다.");
            }
        }

        /// <summary>
        /// 전세 역전(15015) — 내 히어로가 저지해 음모의 위협을 모두 제거한 뒤, 적 하나에게 피해 3.
        /// 구간14 재검수 B — 사본을 연속으로 쓸 수 있다(적을 추적하다 방식: 거절한
        /// 사본은 기록해 다시 묻지 않는다). 대상이 없으면 확인 창 전에 걸러 비용·카드만
        /// 소모되지 않게 하고, 대상 선택은 취소 불가로 둔다(기절 대체 시에는 대상 불필요).
        /// </summary>
        public void V193OfferTotalDomination(Card scheme)
        {
            if (GameEnded || scheme == null) return;
            bool cleared = ReferenceEquals(scheme, MainScheme)
                ? Threat <= 0
                : scheme.Threat <= 0;
            if (!cleared) return;
            var declined = new HashSet<Card>();
            while (!GameEnded)
            {
                // 대상 검사 — 기절 상태면 기절 제거로 대체돼 대상이 없어도 쓸 수 있다.
                bool stunned = Identity != null && Identity.Stunned;
                if (!stunned && PickEnemyCandidates().Count == 0) return;
                Card ev = Hand.FirstOrDefault(c => c.Def.Code == "15015" && !declined.Contains(c) &&
                                                   CanAfford(ComputeCost(c.Def)));
                if (ev == null) return;
                var p = new ChoicePrompt
                {
                    Title = "전세 역전",
                    Message = $"'{scheme.Name}'의 위협을 모두 제거했습니다. 적 하나에게 피해 3을 줄까요?",
                    PreviewCode = "15015",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 적 하나에게 피해 3", ev, ev.Name + " (손패)");
                if (Choose(p) != 0) { declined.Add(ev); continue; }
                if (!Hand.Contains(ev)) return;
                int cost = ComputeCost(ev.Def);
                if (cost > 0)
                {
                    var req = new PaymentRequest
                    {
                        Title = "전세 역전",
                        CardKo = ev.Def.Ko,
                        Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                        Card = ev.Def,
                        PlayingCard = ev,
                        Cost = cost
                    };
                    req.Options.AddRange(BuildPaymentOptions(ev));
                    PaymentResult pay = Ui.Pay(req);
                    if (pay == null || pay.Cancelled) { declined.Add(ev); continue; }
                    ApplyPayment(pay, cost, ev);
                }
                else ConsumeOneShotDiscounts(ev);
                DiscardFromHand(ev);
                // 구간14 확정14 — Response (attack)이라 기절 상태면 비용은 지불하되
                //   기절만 제거하고 피해는 주지 않는다(공격 이벤트 기절 대체 규칙,
                //   적을 추적하다의 혼란 처리와 같은 방식).
                if (Identity != null && Identity.Stunned)
                {
                    Identity.Status &= ~Status.Stunned;
                    Say("전세 역전: 기절 상태라 피해를 주지 못하고 기절만 제거합니다.");
                    Ui.Animate(AnimKind.Status, Identity.Uid, "기절!");
                    Ui.Refresh();
                    continue;
                }
                // 구간14 재검수 B — 비용을 낸 뒤 대상 선택을 취소해 카드·비용만
                // 소모되지 않게 취소 불가로 고른다(확인 창 전 대상 검사와 한 쌍).
                Card t = PickEnemy("전세 역전 — 피해 3", true, true, false, null, true);   // Response (attack) — 경호가 적용된다
                if (t != null)
                {
                    Say($"전세 역전: {t.Name}에게 피해 3");
                    Ui.Animate(AnimKind.HeroStrike, t.Uid, "3");
                    Ui.Pause(220);
                    // 구간14 판단 — Response (attack)이라 공격 경로로 해결한다:
                    //   보복(Retaliate)이 발동하고 「공격한 뒤」 반응에도 잡힌다.
                    StrikeAndRetaliate(Identity, t, 3, "전세 역전", false);
                }
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 동료 저지 반응 (15010 · 15011)


        /// <summary>스피드(15010) · 위칸(15011) — 동료가 저지한 뒤의 반응.</summary>
        public void V193AfterAllyThwart(Card ally)
        {
            if (GameEnded || ally == null) return;
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). 인스턴스별 한도라 스피드가
            //   2장 플레이에 있어도 각각 1회씩 쓴다(옛 V193SpeedReadyUsed 공용 bool 은 함께 셌다). 쓰기는 호환용으로만 남긴다.
            if (ally.Def.Code == "15010" && Play.Contains(ally) &&
                LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("15010", "response"), ally, Active))
            {
                // 웨이브2 재검사 — Response는 선택이다. 거절하면 라운드 한도도 소모하지 않는다.
                var p10 = new ChoicePrompt
                {
                    Title = "스피드",
                    Message = "스피드가 저지했습니다. 스피드를 준비시킬까요? (라운드당 1회)",
                    PreviewCode = "15010",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p10.Add("준비시킨다");
                if (Choose(p10) != 0) return;
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("15010", "response"), ally, Active);
                // 구간14 판단 — 직접 대입 대신 공용 TryReady 경유(준비 불가·
                //   시간 속에 얼어붙다 등 준비 대체/금지 효과를 우회하지 않는다).
                if (TryReady(ally, "스피드"))
                {
                    V193SpeedReadyUsed = true;
                    Say("스피드: 저지한 뒤 준비됩니다. (라운드당 1회)");
                    Ui.Animate(AnimKind.Banner, null, "스피드 준비!");
                }
                return;
            }
            if (ally.Def.Code == "15011")
            {
                // 웨이브2 재검사 — Response는 선택이다.
                var p11 = new ChoicePrompt
                {
                    Title = "위칸",
                    Message = "위칸이 저지했습니다. 조우 덱 맨 위 카드를 버리고 그 부스트 아이콘만큼 적에게 피해를 줄까요?",
                    PreviewCode = "15011",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p11.Add("사용한다");
                if (Choose(p11) != 0) return;
                // 구간14 확정1 — 아이콘 세기에 다음 진화·문장·혼돈 통제 보정 적용
                Card top;
                int icons = V192DiscardTopBoost(out top);
                if (top == null) return;
                Say($"위칸: 조우 덱 맨 위 {Josa.QEul(top.Name)} 버립니다. (부스트 아이콘 {icons})");
                if (icons <= 0) return;
                Card t = PickEnemy($"위칸 — 피해 {icons}", true, true, true);   // 피해 효과는 공격이 아니다
                if (t != null)
                {
                    Say($"위칸: {t.Name}에게 피해 {icons}");
                    DealDamage(t, icons, false, "위칸", icons >= 5);
                }
            }
        }

        // ══════════════════════════════════════════════ 핌 입자 (12006 · 13007)

        /// <summary>
        /// 핌 입자(12006·13007) — 이 카드로 비용을 지불한 뒤, 자이언트면 피해 2 치료 / 타이니면 카드 1장.
        /// (v1.9.2 에서 문구만 있고 처리기가 없었다.)
        /// </summary>
        public void V193OfferPymParticles(string spentCode = null)
        {
            if (GameEnded || !IsThreeForm || Form != Form.Hero) return;
            if (!IsGiant && !IsTiny) return;
            // 구간12-10 — 자이언트인데 피해가 0이어도 치료 반응은 제시한다
            //   (회복 효과는 현재 피해량과 상관없이 개시 가능 — 확정 판정).
            var p = new ChoicePrompt
            {
                Title = "핌 입자",
                Message = IsGiant ? "자이언트 형태입니다. 히어로의 피해 2를 치료할까요?" : "타이니 형태입니다. 카드 1장을 뽑을까요?",
                PreviewCode = spentCode ?? (IsGiant ? "12006" : "13007"),
                Mode = ChoiceMode.Dialog,
                CancelLabel = "넘어간다"
            };
            p.Add(IsGiant ? "피해 2 치료" : "카드 1장");
            if (Choose(p) != 0) return;
            if (IsGiant) { Say("핌 입자: 피해 2 치료"); Heal(Identity, 2); }
            else { Say("핌 입자: 카드 1장"); DrawToHand(1); }
        }

        // ══════════════════════════════════════════════ 캉 2B 연출
        /// <summary>
        /// 캉 (I) 격파 뒤 — 2단계 '시간의 지배자(2B)' 카드를 화면 중앙에 크게 보여 준다.
        /// (부가 설명 없이 카드 이름만 — 제목 원칙.)
        /// </summary>
        public void V193RevealKangTimeLord()
        {
            if (CardDatabase.All.ContainsKey("11008"))
            {
                Card card = NewCard("11008");
                Ui.ShowBigCard(card, "시간의 지배자");
                Ui.Pause(320);
            }
            Ui.Animate(AnimKind.BigBanner, null, "시간의 지배자!");
        }
    }
}
