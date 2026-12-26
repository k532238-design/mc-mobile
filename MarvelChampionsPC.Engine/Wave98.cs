using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 — 윈터 솔저 영웅 팩(코드 54) 공용 상태·수치·반응 훅.
    /// 카드별 효과는 Wave98Cards.cs, 등록은 Cards/Handlers/Wave98Handlers.cs.
    /// 데이터는 tools/wave9_54_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// ── 공용 파일 훅 호출 지점 ──
    ///  1. PlayerActions.cs BuildPaymentOptions(W91AddResourceOptions 옆):
    ///                                               W98AddResourceOptions(opts, playing);
    ///     PlayerActions.cs ApplyPayment 자원 사용:  else if (o.Source == "w98arm") W98ResourceUsed(o.Card, o.Source);
    ///     PlayerActions.cs ComputeCost 할인(W91CostReduction 옆):
    ///                                               c -= W98CostReduction(def);
    ///     PlayerActions.cs 카드 플레이 뒤(W91AfterCardPlayed 옆):
    ///                                               W98AfterCardPlayed(card, pay);
    ///  2. Game.cs DealDamage(W91AttackEventBonus 옆): amount += W98ArmDamageBonus(target, amount, source);
    ///  3. PlayerActions.cs StrikeAndRetaliate 초입(W92AttackBlocked 옆):
    ///                                               if (W98EncasedBlocksAttack(attacker, target)) return 0;
    ///     격파 반응 큐(heroDefeatedTarget):         W98QueueDefeatResponses(attackQueue);
    ///  4. Reactions.cs OfferAttackInterrupts:       offers.AddRange(W98AttackInterruptOffers(box, attacker));
    ///     PlayerActions.cs InterruptOnly 목록:      "54004" (팔 방어)
    ///     PlayerActions.cs PlayBlockReason:         W98PlayBlock(card)
    ///  5. PlayerActions.cs 히어로 기본 공격:        atkValue = W98OfferBasicAttackInterrupts(Identity, atkValue, ref wave3Overkill, ref wave3Piercing, ref w98Ranged);
    ///     동료 기본 공격:                          atk = W98OfferBasicAttackInterrupts(ally, atk, ref rocketOverkill, ref allyPiercing, ref w98AllyRanged);
    ///     RestrictedCardsInPlay:                    밤비노(54018) 아이덴티티 장착 시 제한으로 셈
    ///  6. PlayerActions.cs OnAllyEnter 첫머리:      W98OnAllyEntered(ally);   // 미끄러운 지면(54036)
    ///     EngagementHook.cs 교전 훅:                W98OfferAggressiveStance(owner); // 공격 자세(54017)
    ///     Encounter.cs ResolveObligation:           if (W98ResolveObligation(c)) { Ui.Refresh(); return; }
    ///  7. VillainPhase.cs MinionAttack 공격력 보정: atk += W98MinionAtkBonus(minion);
    ///     하수인 공격 뒤(2곳):                     W98AfterMinionAttack(minion);
    ///     라운드 종료(W91EndOfRound 옆):            W98EndOfRound();
    ///  8. Wave1B.cs AfterPreparationTriggered 첫머리: W98AfterPreparationResolved(prep);  // 화이트 위도우(54032)
    ///  9. Game.cs RecalcIdentity: 윈터 아머(54009) 체력 +3 · 부국장(54033) 아이덴티티 장착 체력 +1
    ///     Game.cs AddStatus 침착 판정:             W98IsSteady(target)
    ///     Game.cs RefreshGrantedTraitsCore:         W98RefreshTraits(); + 동료 체력 보정에 부국장 +1
    ///     Wave5Final.cs W5FEnemyHpBonus:            하이드라 암살조(54029) [[하이드라]] 하수인 체력 +2
    /// 10. PlayerActions.cs AlterEgoSpecial:         if (W98AlterEgoSpecial()) return;
    ///     CanActivate:                              W98IsActivatable(c)
    ///     ActivateCardCore:                         if (W98CardAction(c)) { Ui.Refresh(); return; }
    ///     PickHostForCard Character 분기:           54018·54020은 [[S.H.I.E.L.D.]] 캐릭터만
    ///     needsHost 목록:                           54018 · 54020 · 54033
    /// 11. Cards/CardLookupTables.cs HostPicks:      54018 · 54020 · 54033 (Character)
    ///     Deck.cs TeamUpPairs/TeamUpNames:          54022 · 54023
    ///     Wave63.cs W63TeamUpCharactersInPlay:      54022 · 54023 두 캐릭터 판정
    ///     Core.cs PackOwner "54" → "winter-soldier" · Ui/Menu.cs 팩명 윈터 솔저
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 아이덴티티 판정

        public bool W98IsWinterSoldier(PlayerState p)
        {
            return p != null && p.HeroDef != null && p.HeroDef.Code == "54001a";
        }

        public PlayerState W98WinterPlayer()
        {
            return Players.FirstOrDefault(p => p != null && !p.Defeated && W98IsWinterSoldier(p));
        }

        /// <summary>
        /// 구간53 P3 — 그 이름(영문)과 일치하는 캐릭터 전부(아이덴티티·동료).
        /// RRG Identity: 히어로/일상 타이틀로 참조하면 그 타이틀의 면만 가리키고
        /// 반대 면은 가리키지 않는다(스티브 로저스·버키 반스는 대상 아님).
        /// 동료는 타이틀 또는 부제(subtitle)가 일치하면 그 캐릭터다(RRG Team-Up).
        /// 동명 아이덴티티와 동료가 함께 있으면 둘 다 돌려준다.
        /// </summary>
        public List<Card> W98CharactersByName(string en)
        {
            var chars = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
            {
                if (p.Identity != null && p.Identity.Def != null &&
                    string.Equals(p.Identity.Def.En, en, StringComparison.OrdinalIgnoreCase))
                    chars.Add(p.Identity);
                chars.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                    (string.Equals(c.Def.En, en, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(c.Def.Subname, en, StringComparison.OrdinalIgnoreCase))));
            }
            return chars;
        }

        /// <summary>
        /// 구간53 E1/A5 — 버키 반스(54001b) 사이버네틱 강화를 지금 쓸 수 없는가.
        /// PC 능력 버튼·모바일 사용 표시 공용 판정. 팔이 이미 플레이 영역에 있으면
        /// 행동 자체가 막히는 현행(A5)을 그대로 표시하고, 덱·버린 더미에 팔이
        /// 없거나 아이덴티티 본문이 무효여도 쓸 수 없다.
        /// </summary>
        public bool W98BuckyActionUnavailable(PlayerState p)
        {
            if (p == null || p.Identity == null) return true;
            if (IsTextBlanked(p.Identity)) return true;
            if (p.Play.Any(c => c.Def != null && c.Def.Code == "54002")) return true;
            return !p.Deck.Any(c => c.Def != null && c.Def.Code == "54002") &&
                   !p.Discard.Any(c => c.Def != null && c.Def.Code == "54002");
        }

        /// <summary>전 플레이어의 [[S.H.I.E.L.D.]] 캐릭터(아이덴티티·동료).</summary>
        public List<Card> W98ShieldCharacters()
        {
            var chars = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
            {
                if (p.Identity != null && HasTrait(p.Identity, "S.H.I.E.L.D.")) chars.Add(p.Identity);
                chars.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                                 HasTrait(c, "S.H.I.E.L.D.")));
            }
            return chars;
        }

        // ══════════════════════════════════════════════ 사이버네틱 팔(54002) 자원

        /// <summary>팔 자원으로 [[공격]] 이벤트 비용을 냈는가 — 그 이벤트의 첫 피해 인스턴스에 +1.</summary>
        public bool W98ArmBonusPending;

        public void W98AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (opts == null || GameEnded) return;
            // 54002 사이버네틱 팔 — [[공격]] 이벤트 전용 [wild]
            if (playing == null || playing.Def == null || !HasTrait(playing, "Attack")) return;
            Card arm = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "54002" &&
                                                 !c.Exhausted && !IsTextBlanked(c));
            if (arm == null) return;
            opts.Add(new ResourceOption
            {
                Id = "w98arm:" + arm.Uid,
                Label = "사이버네틱 팔 ([wild] 1 · 소진, 이 이벤트 피해 +1)",
                Type = "wild", Value = 1, Card = arm, Source = "w98arm"
            });
        }

        public void W98ResourceUsed(Card c, string source)
        {
            if (c == null || source != "w98arm") return;
            c.Exhausted = true;
            W98ArmBonusPending = true;
            Say("사이버네틱 팔: 소진해 [wild] 자원 1개를 생성합니다. 이 이벤트는 피해 1점을 추가로 입힙니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// 구간53 P1 — 팔 보너스 +1은 이벤트 총 1점이라 첫 피해 인스턴스에만 붙는다.
        /// 원문 "That event deals 1 additional damage."는 커져라!(05010)의
        /// "increase the amount of damage that event deals by 2"(RRG Attack
        /// (Player Ability Type): 피해 인스턴스마다 증가)와 문구가 다르다.
        /// 추가 피해 총량이 1점이므로 다중 대상·후속 타격에는 붙지 않는다.
        /// </summary>
        public int W98ArmDamageBonus(Card target, int amount, string source)
        {
            if (!W98ArmBonusPending || amount <= 0 || target == null) return 0;
            // 구간53 A1 — 얼음에 갇히다도 하수인처럼 공격하므로 팔 +1이 붙는다.
            if (!Enemies.Contains(target) && !W98IsEncasedIce(target)) return 0;
            if (source != null && source.Contains("압살")) return 0;
            W98ArmBonusPending = false;
            Say($"사이버네틱 팔: 이 이벤트의 피해 +1 (피해 {amount + 1})");
            return 1;
        }

        // ══════════════════════════════════════════════ 벽 위의 사나이(54019) 비용 감소

        private readonly Dictionary<PlayerState, int> _w98Discount = new Dictionary<PlayerState, int>();
        private readonly Dictionary<PlayerState, int> _w98DiscountStamp = new Dictionary<PlayerState, int>();

        public void W98SetDiscount(PlayerState p, int amount)
        {
            if (p == null) return;
            _w98Discount[p] = amount;
            _w98DiscountStamp[p] = W71PhaseStamp;
        }

        public int W98CostReduction(CardDef def)
        {
            if (def == null || Active == null) return 0;
            int amount;
            if (!_w98Discount.TryGetValue(Active, out amount) || amount <= 0) return 0;
            int stamp;
            if (!_w98DiscountStamp.TryGetValue(Active, out stamp) || stamp != W71PhaseStamp) return 0;
            return amount;
        }

        /// <summary>카드 플레이 뒤 — 팔 보너스 잔여 해제 · 벽 위의 사나이 할인 소모.</summary>
        public void W98AfterCardPlayed(Card card, PaymentResult pay)
        {
            W98ArmBonusPending = false;
            if (card == null || Active == null) return;
            int amount;
            if (_w98Discount.TryGetValue(Active, out amount) && amount > 0)
            {
                int stamp;
                if (_w98DiscountStamp.TryGetValue(Active, out stamp) && stamp == W71PhaseStamp)
                {
                    _w98Discount[Active] = 0;
                    Say($"벽 위의 사나이: {card.Name} 비용 -{amount} 적용");
                }
            }
        }

        // ══════════════════════════════════════════════ 윈터 아머(54009) 침착 · 특성 부여

        /// <summary>윈터 아머(54009) — 조종 플레이어의 플레이 영역에 있으면 침착.</summary>
        public bool W98IsSteady(Card target)
        {
            if (target == null || target.Def == null) return false;
            PlayerState owner = PlayerOf(target) ?? ControllerOf(target);
            if (owner == null) return false;
            // 아이덴티티만 침착을 얻는다("You get +3 hit points and gain steady").
            if (target != owner.Identity) return false;
            return owner.Play.Any(c => c.Def != null && c.Def.Code == "54009" && !IsTextBlanked(c));
        }

        /// <summary>
        /// 부국장(54033) 장착 캐릭터 [[S.H.I.E.L.D.]] · 윈터 마스크(54010) 조종자 [[스파이]] 부여.
        /// RefreshGrantedTraitsCore가 Active 캐릭터만 지우므로, 다른 플레이어 캐릭터는
        /// 장착이 떨어진 뒤에도 특성이 남을 수 있다(기존 새로고침 한계와 동일).
        /// </summary>
        public void W98RefreshTraits()
        {
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
            {
                var chars = new List<Card>();
                if (p.Identity != null) chars.Add(p.Identity);
                chars.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                foreach (Card c in chars)
                {
                    if (c.Attachments.Any(a => a.Def != null && a.Def.Code == "54033" && !IsTextBlanked(a)) &&
                        !c.GrantedTraits.Contains("S.H.I.E.L.D."))
                        c.GrantedTraits.Add("S.H.I.E.L.D.");
                }
                if (p.Identity != null &&
                    p.Play.Any(c => c.Def != null && c.Def.Code == "54010" && !IsTextBlanked(c)) &&
                    !p.Identity.GrantedTraits.Contains("Spy"))
                    p.Identity.GrantedTraits.Add("Spy");
            }
        }

        /// <summary>밤비노(54018) — 아이덴티티에 장착된 동안 제한을 얻는다.</summary>
        public bool W98IsRestrictedBambino(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "54018" || c.Host == null) return false;
            return Players.Any(p => p != null && p.Identity == c.Host);
        }

        // ══════════════════════════════════════════════ 공격해 격파한 뒤 반응
        // 54001a 치명적인 수호자 · 54008 은밀 잠입 · 54010 윈터 마스크

        /// <summary>StrikeAndRetaliate 격파 큐에 윈터 솔저 반응을 넣는다(선택 반응 등급).</summary>
        public void W98QueueDefeatResponses(TriggerQueue queue)
        {
            if (queue == null || GameEnded) return;
            if (!W98IsWinterSoldier(Active) || Form != Form.Hero) return;
            bool any = !IsTextBlanked(Identity)
                       || Play.Any(c => c.Def != null && c.Def.Code == "54008" && !IsTextBlanked(c))
                       || Play.Any(c => c.Def != null && c.Def.Code == "54010" && !c.Exhausted && !IsTextBlanked(c));
            if (!any) return;
            queue.Enqueue(TriggeredAbility.OptionalResponse("윈터 솔저", "공격해 적을 격파한 뒤",
                () => { W98AfterHeroDefeatedEnemy(); return true; }));
        }

        public void W98AfterHeroDefeatedEnemy()
        {
            if (GameEnded || !W98IsWinterSoldier(Active) || Form != Form.Hero) return;

            // 54001a 치명적인 수호자 — 음모에서 위협 2 제거(선택 반응)
            if (!IsTextBlanked(Identity) &&
                (Threat > 0 || SideSchemes.Any(s => s.Threat > 0)))
            {
                var p = new ChoicePrompt
                {
                    Title = "치명적인 수호자",
                    Message = "공격해 적을 격파했습니다. 음모 1개에서 위협 2개를 제거할까요?",
                    PreviewCode = "54001a",
                    CancelLabel = "넘어간다"
                };
                p.Add("위협 2개 제거");
                if (Choose(p) == 0)
                {
                    Card scheme = PickSchemeForThreatRemoval(2);
                    if (scheme != null)
                    {
                        Say($"치명적인 수호자: {scheme.Name}에서 위협 2개를 제거합니다.");
                        RemoveThreat(scheme, 2, "치명적인 수호자");
                    }
                }
            }
            if (GameEnded) return;

            // 54008 은밀 잠입 — 사본마다 버리기 → 히어로 준비 + 적 혼란(히어로 반응)
            foreach (Card prep in Play.Where(c => c.Def != null && c.Def.Code == "54008" &&
                                                  !IsTextBlanked(c)).ToList())
            {
                if (GameEnded || !Play.Contains(prep)) break;
                var p = new ChoicePrompt
                {
                    Title = "은밀 잠입",
                    Message = "공격해 적을 격파했습니다. 은밀 잠입을 버려 히어로를 준비하고 적 1명을 혼란시킬까요?",
                    PreviewCode = "54008",
                    CancelLabel = "넘어간다"
                };
                p.Add("버리고 준비 + 혼란");
                if (Choose(p) != 0) continue;
                TriggerPreparation("54008", "은밀 잠입", () =>
                {
                    TryReady(Identity, "은밀 잠입");
                    Card foe = Enemies.Any() ? PickEnemy("은밀 잠입 — 혼란시킬 적", true, true, true) : null;
                    if (foe != null)
                    {
                        Say($"은밀 잠입: {Josa.Eul(foe.Name)} 혼란시킵니다.");
                        AddStatus(foe, Status.Confused, "혼란");
                    }
                });
            }
            if (GameEnded) return;

            // 54010 윈터 마스크 — 소진 → 카드 1장(히어로 반응)
            Card mask = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "54010" &&
                                                 !c.Exhausted && !IsTextBlanked(c));
            if (mask != null)
            {
                var p = new ChoicePrompt
                {
                    Title = "윈터 마스크",
                    Message = "공격해 적을 격파했습니다. 윈터 마스크를 소진해 카드 1장을 뽑을까요?",
                    PreviewCode = "54010",
                    CancelLabel = "넘어간다"
                };
                p.Add("소진하고 카드 1장");
                if (Choose(p) == 0)
                {
                    mask.Exhausted = true;
                    Say("윈터 마스크: 소진해 카드 1장을 뽑습니다.");
                    DrawToHand(1);
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 팔 방어(54004) 공격 난입

        public List<ReactionOffer> W98AttackInterruptOffers(int[] box, Card attacker)
        {
            var list = new List<ReactionOffer>();
            if (box == null || attacker == null) return list;
            list.Add(new ReactionOffer
            {
                Name = "팔 방어",
                Label = "공격한 적에게 피해 3 (팔로 지불하면 피해 전부 방지)",
                Detail = "팔 방어 (손패)",
                Code = "54004",
                Title = "팔 방어",
                MessageOf = () => $"{Josa.Iga(attacker.Name)} 공격합니다. 팔 방어로 그 적에게 피해 3점을 줄까요? (사이버네틱 팔을 소진해 지불하면 이 공격의 피해를 전부 방지합니다)",
                Available = () =>
                {
                    if (GameEnded || Form != Form.Hero || attacker == null) return false;
                    // 구간53 P2 — (attack/defense) 겸용이라 기절해도 피격 방어로서
                    // 제시한다. 다만 RRG Labeled Ability: 표기 중 하나라도 취소하는
                    // 상태가 있으면 비용을 낸 뒤 능력 전체가 취소되고 그 상태가
                    // 제거된다(반격 18004·공격 이벤트 기절 처리와 동일). Use 참조.
                    if (!Enemies.Contains(attacker)) return false;
                    if (W98EncasedCard(Identity) != null) return false;      // 얼음에 갇히다
                    Card ab = HandLikeCards().FirstOrDefault(c => c.Def.Code == "54004");
                    return ab != null && CanAfford(ComputeCost(ab.Def), ab);
                },
                Use = () =>
                {
                    Card ab = HandLikeCards().FirstOrDefault(c => c.Def.Code == "54004");
                    if (ab == null) return false;
                    int cost = ComputeCost(ab.Def);
                    W98ArmBonusPending = false;
                    if (!PayThenDiscard(ab, "팔 방어", cost))
                    {
                        W98ArmBonusPending = false;
                        return false;
                    }
                    // 구간53 P2 — 기절 중 시도하면 비용은 지불하되 능력 전체가
                    // 취소되고 기절 상태 카드가 전부 제거된다(RRG Labeled Ability).
                    // 공격한 것으로도, 방어한 것으로도 치지 않는다.
                    if (Identity != null && Identity.Stunned)
                    {
                        Identity.Status &= ~Status.Stunned;
                        W98ArmBonusPending = false;
                        Say("팔 방어: 기절 상태라 효과가 취소되고 기절만 제거됩니다.");
                        Ui.Animate(AnimKind.Status, Identity.Uid, "기절!");
                        Ui.Refresh();
                        return true;
                    }
                    bool armUsed = W98ArmBonusPending;
                    if (attacker != null && Enemies.Contains(attacker))
                    {
                        Say($"팔 방어: {attacker.Name}에게 피해 3점" + (armUsed ? " (사이버네틱 팔 +1)" : ""));
                        Ui.Animate(AnimKind.HeroStrike, attacker.Uid, "3");
                        DealDamage(attacker, 3, false, "팔 방어", true);
                    }
                    W98ArmBonusPending = false;
                    if (armUsed)
                    {
                        box[0] = 0;
                        Say("팔 방어: 사이버네틱 팔로 지불해 이 공격의 피해를 전부 방지합니다.");
                    }
                    Ui.Refresh();
                    return true;
                }
            });
            return list;
        }

        // ══════════════════════════════════════════════ 기본 공격 난입
        // 54011 윈터 라이플 · 54018 밤비노 · 54020 S.H.I.E.L.D. 보조 무기

        /// <summary>
        /// 기본 공격 난입을 묻고 보정된 공격력을 돌려준다.
        /// 라이플은 윈터 솔저 아이덴티티 기본 공격만, 밤비노·보조 무기는 장착 캐릭터 기본 공격.
        /// </summary>
        public int W98OfferBasicAttackInterrupts(Card attacker, int atk,
            ref bool overkill, ref bool piercing, ref bool ranged)
        {
            if (GameEnded || attacker == null) return atk;
            PlayerState owner = ControllerOf(attacker) ?? Active;

            // 54011 윈터 라이플 — 윈터 솔저 기본 공격 시 소진 → 공격력 +2, 관통·원거리
            if (attacker == Identity && W98IsWinterSoldier(Active) && Form == Form.Hero)
            {
                Card rifle = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "54011" &&
                                                      !c.Exhausted && !IsTextBlanked(c));
                if (rifle != null && W98AskInterrupt("윈터 라이플",
                        "윈터 라이플을 소진해 이번 공격 공격력 +2, 관통과 원거리를 얻을까요?", "54011"))
                {
                    rifle.Exhausted = true;
                    atk += 2;
                    piercing = true;
                    ranged = true;
                    Say($"윈터 라이플: 소진 → 공격력 +2, 관통·원거리 (공격력 {atk})");
                }
            }

            // 54018 밤비노 — 장착 캐릭터 기본 공격 시 탄약 1 제거 → 피해 +3, 압살
            Card bambino = attacker.Attachments.FirstOrDefault(a => a.Def != null &&
                a.Def.Code == "54018" && a.Counters > 0 && !IsTextBlanked(a));
            if (bambino != null && W98AskInterrupt("밤비노",
                    $"밤비노 탄약 카운터 1개를 제거해 이번 공격 피해 +3, 압살을 얻을까요? (남은 탄약 {bambino.Counters})",
                    "54018"))
            {
                bambino.Counters--;
                atk += 3;
                overkill = true;
                Say($"밤비노: 탄약 1개 제거 → 피해 +3, 압살 (공격력 {atk}, 남은 탄약 {bambino.Counters})");
                if (bambino.Counters <= 0) W98DiscardAttached(bambino, "밤비노 탄약 소진");
            }

            // 54020 S.H.I.E.L.D. 보조 무기 — 소진+탄약 1 제거 → 적 1명에게 피해 1
            Card sidearm = attacker.Attachments.FirstOrDefault(a => a.Def != null &&
                a.Def.Code == "54020" && !a.Exhausted && a.Counters > 0 && !IsTextBlanked(a));
            if (sidearm != null && (Enemies.Any() || W98EncasedIceCards().Count > 0) &&
                W98AskInterrupt("S.H.I.E.L.D. 보조 무기",
                    $"S.H.I.E.L.D. 보조 무기를 소진하고 탄약 1개를 제거해 적 1명에게 피해 1점을 줄까요? (남은 탄약 {sidearm.Counters})",
                    "54020"))
            {
                // 항목22 — 피해 대상 후보에 얼음에 갇히다(54035) 자체도 넣는다.
                Card foe = PickEnemy("S.H.I.E.L.D. 보조 무기 — 피해 1점을 줄 적", true, true, true,
                                     includeEncasedIce: true);
                if (foe != null)
                {
                    sidearm.Exhausted = true;
                    sidearm.Counters--;
                    Say($"S.H.I.E.L.D. 보조 무기: {foe.Name}에게 피해 1점 (남은 탄약 {sidearm.Counters})");
                    DealDamage(foe, 1, false, "S.H.I.E.L.D. 보조 무기");
                    if (sidearm.Counters <= 0) W98DiscardAttached(sidearm, "보조 무기 탄약 소진");
                }
            }
            Ui.Refresh();
            return atk;
        }

        private bool W98AskInterrupt(string title, string message, string previewCode)
        {
            var p = new ChoicePrompt
            {
                Title = title,
                Message = message,
                PreviewCode = previewCode,
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다");
            return Choose(p) == 0;
        }

        /// <summary>장착된 카드를 버린다(사용 카운터 소진 등).</summary>
        public void W98DiscardAttached(Card c, string reason)
        {
            if (c == null) return;
            if (c.Host != null) c.Host.Attachments.Remove(c);
            c.Host = null;
            DiscardPlayerCard(c);
            Say($"{c.Name}: {reason} — 버립니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 얼음에 갇히다(54035)

        /// <summary>그 캐릭터에 장착된 얼음에 갇히다(없으면 null).</summary>
        public Card W98EncasedCard(Card character)
        {
            if (character == null) return null;
            return character.Attachments.FirstOrDefault(a => a.Def != null &&
                a.Def.Code == "54035" && !IsTextBlanked(a));
        }

        /// <summary>장착 캐릭터는 이 카드가 아닌 적을 공격할 수 없다(기본 공격·공격 이벤트·능력 공통).</summary>
        public bool W98EncasedBlocksAttack(Card attacker, Card target, bool silent = false)
        {
            if (attacker == null || target == null) return false;
            if (W98EncasedCard(attacker) == null) return false;
            if (!Enemies.Contains(target)) return false;
            if (!silent)
            {
                Say($"얼음에 갇히다: {Josa.Eun(attacker.Name)} 얼음에 갇히다가 아닌 적을 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
            }
            return true;
        }

        /// <summary>
        /// 구간53 A1 — [[공격]] 이벤트 플레이 자체는 막지 않는다. 원문 "Any player
        /// can attack this card as if it were a minion"은 기본 공격으로 한정하지
        /// 않으므로 공격 이벤트로도 이 카드를 하수인처럼 대상으로 삼을 수 있다.
        /// 대신 대상 선택(PickEnemyCandidates)에서 갇힌 플레이어의 공격 대상을
        /// 이 카드로 한정하고, 대상 없이 적 전체에 주는 공격 피해는
        /// DealDamageCore에서 막는다. 종전 전면 차단은 원문보다 좁았다.
        /// </summary>
        public string W98PlayBlock(Card card)
        {
            return null;
        }

        /// <summary>이 카드가 공격 대상으로 삼을 수 있는 얼음에 갇히다인가.</summary>
        public bool W98IsEncasedIce(Card c)
        {
            return c != null && c.Def != null && c.Def.Code == "54035" &&
                   c.Host != null && !IsTextBlanked(c);
        }

        /// <summary>플레이 영역에서 공격 대상으로 삼을 수 있는 얼음에 갇히다 전부.</summary>
        public List<Card> W98EncasedIceCards()
        {
            var list = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated || p.Identity == null) continue;
                Card ice = W98EncasedCard(p.Identity);
                if (ice != null) list.Add(ice);
            }
            return list;
        }

        /// <summary>
        /// 얼음에 갇히다에 피해 누적 — 3점 이상이면 3을 넘는 만큼 장착 캐릭터에게
        /// 옮기고 버린다. 클릭 기본 공격과 공격 이벤트 피해가 공유한다(구간53 A1).
        /// 돌려주는 값은 얼음에 누적된 피해량.
        /// </summary>
        public int W98DealDamageToIce(Card ice, int amount, string source)
        {
            if (ice == null || amount <= 0) return 0;
            ice.Damage += amount;
            Say($"얼음에 갇히다: 피해 {ice.Damage}점 누적");
            if (ice.Damage >= 3)
            {
                int excess = ice.Damage - 3;
                Card host = ice.Host;
                ice.Host = null;
                if (host != null) host.Attachments.Remove(ice);
                ResetCard(ice);
                ToEncounterDiscard(ice);
                Say("얼음에 갇히다: 피해 3점 이상이라 이 카드를 버립니다.");
                if (excess > 0 && host != null && !GameEnded)
                {
                    Say($"얼음에 갇히다: 3점을 넘는 피해 {excess}점이 {host.Name}에게 옮겨집니다.");
                    DealDamage(host, excess, false, "얼음에 갇히다");
                }
            }
            Ui.Refresh();
            return amount;
        }

        public bool W98IsActivatable(Card c)
        {
            return c != null && c.Def != null &&
                   (c.Def.Code == "54030" || c.Def.Code == "54035");
        }

        /// <summary>장착물 클릭 행동 — 첨단 무장(54030) 해제 · 얼음에 갇히다(54035) 기본 공격.</summary>
        public bool W98CardAction(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Code == "54030") { W98RemoveHighTechArmament(c); return true; }
            if (c.Def.Code == "54035") { W98AttackEncasedInIce(c); return true; }
            return false;
        }

        // ══════════════════════════════════════════════ 교전·등장 반응

        /// <summary>54017 공격 자세 제시 — 교전 훅(EngagementHook)이 격발을 모아 부른다(구간53 P6).</summary>
        public void W98OfferAggressiveStance(PlayerState owner)
        {
            if (owner == null || GameEnded) return;
            using (As(owner))
            {
                if (Form != Form.Hero) return;   // 히어로 반응
                foreach (Card prep in Play.Where(c => c.Def != null && c.Def.Code == "54017" &&
                                                      !IsTextBlanked(c)).ToList())
                {
                    if (GameEnded || !Play.Contains(prep)) break;
                    var p = new ChoicePrompt
                    {
                        Title = "공격 자세",
                        Message = "하수인과 교전했습니다. 공격 자세를 버려 덱에서 [[공격]] 이벤트 1장을 찾아 손에 넣을까요?",
                        PreviewCode = "54017",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("버리고 [[공격]] 이벤트 탐색");
                    if (Choose(p) != 0) continue;
                    TriggerPreparation("54017", "공격 자세", () =>
                    {
                        var cands = Deck.Where(c => c.Def != null && c.Def.Kind == CardType.Event &&
                                                    HasTrait(c, "Attack")).ToList();
                        if (cands.Count == 0)
                        {
                            Say("공격 자세: 덱에 [[공격]] 이벤트가 없습니다.");
                        }
                        else
                        {
                            Card pick = cands.Count == 1 ? cands[0]
                                : PickCharacter("공격 자세 — 손에 넣을 [[공격]] 이벤트", cands);
                            if (pick != null)
                            {
                                Deck.Remove(pick);
                                ResetCard(pick);
                                pick.Zone = Zone.Hand;
                                EnterHand(Active, pick);
                                Say($"공격 자세: {Josa.QEul(pick.Name)} 찾아 손에 넣습니다.");
                            }
                        }
                        Shuffle(Deck);
                    });
                }
                Ui.Refresh();
            }
        }

        /// <summary>54036 미끄러운 지면 — 동료가 플레이 영역에 들어온 뒤 그 동료 소진(강제 반응).</summary>
        public void W98OnAllyEntered(Card ally)
        {
            if (ally == null || GameEnded) return;
            if (!SideSchemes.Any(s => s.Def != null && s.Def.Code == "54036" && !IsTextBlanked(s)))
                return;
            if (ally.Exhausted) return;
            ally.Exhausted = true;
            Say($"미끄러운 지면: {Josa.Iga(ally.Name)} 플레이 영역에 들어와 소진됩니다.");
            Ui.Refresh();
        }

        /// <summary>54032 화이트 위도우 — 조종하는 [[준비]] 카드 능력 해결 뒤 그 인쇄 비용만큼 치료.</summary>
        public void W98AfterPreparationResolved(Card prep)
        {
            if (prep == null || prep.Def == null || GameEnded) return;
            if (!HasTrait(prep, "Preparation")) return;
            PlayerState owner = prep.Owner ?? ControllerOf(prep) ?? Active;
            if (owner == null) return;
            Card widow = owner.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "54032" &&
                                                        !IsTextBlanked(c));
            if (widow == null) return;
            int heal = Math.Max(0, prep.Def.Cost);
            if (heal <= 0) return;
            var p = new ChoicePrompt
            {
                Title = "화이트 위도우",
                Message = $"[[준비]] 카드({prep.Name})의 능력을 해결했습니다. 화이트 위도우를 피해 {heal}점 치료할까요?",
                PreviewCode = "54032",
                CancelLabel = "넘어간다"
            };
            p.Add($"피해 {heal}점 치료");
            if (Choose(p) != 0) return;
            Say($"화이트 위도우: {prep.Name}의 인쇄 비용 {heal}만큼 치료합니다.");
            Heal(widow, heal);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 하수인 공격 뒤 강제 반응
        // 54028 크로스본즈 · 54034 블리자드

        public void W98AfterMinionAttack(Card minion)
        {
            if (minion == null || minion.Def == null || GameEnded) return;
            if (IsTextBlanked(minion)) return;
            Card attacked = LastDefender ?? Identity;

            // 54028 크로스본즈 — 공격해 동료를 격파한 뒤 메인 음모에 위협 2
            if (minion.Def.Code == "54028" && attacked != null &&
                attacked.Def != null && attacked.Def.Kind == CardType.Ally &&
                !AllPlay.Contains(attacked))
            {
                Say($"크로스본즈: 공격해 동료 {Josa.Eul(attacked.Name)} 격파했습니다. 메인 음모에 위협 2개를 놓습니다.");
                if (MainScheme != null) PlaceThreat(MainScheme, 2, "크로스본즈");
                Ui.Refresh();
                return;
            }

            // 54034 블리자드 — 캐릭터를 공격한 뒤 얼음에 갇히다를 그 캐릭터에게 장착.
            //                그렇지 않다면 공격받은 캐릭터 기절.
            if (minion.Def.Code == "54034" && attacked != null)
            {
                bool inPlay = attacked == Identity ||
                              Players.Any(p => p != null && (p.Identity == attacked || p.Play.Contains(attacked)));
                if (!inPlay) return;
                Card ice = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "54035")
                           ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "54035");
                if (ice != null)
                {
                    EncounterDeck.Remove(ice);
                    EncounterDiscard.Remove(ice);
                    Shuffle(EncounterDeck);
                    ice.Zone = Zone.Play;
                    ice.Host = attacked;
                    attacked.Attachments.Add(ice);
                    Say($"블리자드: 얼음에 갇히다를 {attacked.Name}에게 장착합니다.");
                }
                else
                {
                    Say($"블리자드: 얼음에 갇히다가 없어 {Josa.Eul(attacked.Name)} 기절시킵니다.");
                    AddStatus(attacked, Status.Stunned, "기절");
                }
                Ui.Refresh();
            }
        }

        /// <summary>54029 하이드라 암살조 — 각 [[하이드라]] 하수인 공격력 +1.</summary>
        public int W98MinionAtkBonus(Card minion)
        {
            if (minion == null || minion.Def == null) return 0;
            if (!HasTrait(minion, "Hydra")) return 0;
            return SideSchemes.Count(s => s.Def != null && s.Def.Code == "54029" && !IsTextBlanked(s));
        }

        // ══════════════════════════════════════════════ 라운드 종료

        /// <summary>54021 닉 퓨리 시니어 — 라운드 종료 시 아직 플레이 영역에 있으면 버린다.</summary>
        public void W98EndOfRound()
        {
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated).ToList())
            {
                foreach (Card c in p.Play.Where(x => x.Def != null && x.Def.Code == "54021").ToList())
                {
                    if (AllyLeavesPlay(c, "버린 더미")) continue;
                    p.Play.Remove(c);
                    DiscardPlayerCard(c);
                    Say("닉 퓨리 시니어: 라운드가 끝나 버립니다.");
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 자원 소비 보조

        /// <summary>아무 자원 1개를 소비한다(선택 창). 소비했으면 true.</summary>
        public bool W98SpendAnyResource(string title, string message, CardDef preview)
        {
            var opts = BuildPaymentOptions(null);
            if (opts.Count == 0) return false;
            var req = new PaymentRequest
            {
                Title = title,
                Message = message,
                Card = preview,
                Cost = 1,
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || pay.Total < 1) return false;
            ApplyPayment(pay, 1);
            return true;
        }

        public bool W98CanSpendAnyResource()
        {
            return BuildPaymentOptions(null).Count > 0;
        }
    }
}
