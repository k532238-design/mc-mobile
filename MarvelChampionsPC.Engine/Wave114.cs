using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 D — 제시카 존스 영웅 팩(코드 61, 팩 jessica_jones) 공용 상태·수치·반응 훅.
    /// 카드별 효과는 Wave114Cards.cs, 등록은 Cards/Handlers/Wave114Handlers.cs.
    /// 데이터는 tools/wave11_61_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// 핵심 메커니즘: 앨리어스 탐정사무소(61002, 영속·셋업) 위의 증거 카운터.
    /// 증거 카운터는 61002의 Counters에 보관한다. 증거가 놓일 때마다 돌파(61005) 반응을 제시한다.
    ///
    /// ── 공용 파일 훅 호출 지점 (중앙 병합 담당) ──
    ///  1. Game.cs 셋업(W106HeroSetup 옆):              W114HeroSetup(player);
    ///     // 앨리어스 탐정사무소(61002) 플레이 영역에 놓기
    ///     셋업 시작 손패 뽑기 전:                       W114StartingSetup(player);
    ///     // 시작(61034·61036·61037) — 덱에서 손으로(선택)
    ///     PlayerActions.cs AlterEgoSpecial:              if (W114AlterEgoSpecial()) return;
    ///     // 잠행 모드(61001b) — 히어로로 바꾸고 이번 단계 복귀 불가
    ///     PlayerActions.cs FlipForm/ChangeFormByEffect 시작:
    ///         if (W114FormChangeBlocked()) return;       // 잠행 모드 복귀 금지
    ///         if (!W114PayFormChangeCost()) return;      // 워라밸(61030) 추가 비용 손패 1장 버리기
    ///     ApplyFormChange 말미(W105AfterFormChanged 옆): W114AfterFormChanged();
    ///     // 법을 집행하다(61018) 히어로 반응
    ///     단계 종료(W105EndOfPhase 옆):                  W114EndOfPhase();
    ///     // 잠행 모드 복귀 금지·헬캣(61025) 버리기·팀업 할인(61029) 해제
    ///     라운드 종료:                                   W114EndOfRound();
    ///     // 완화된 위협(61040) 강제 반응 — 각 플레이어 자원 1 소비 여부
    ///  2. Players.cs HeroAtk:  v += G.W114HeroAtkBonus(this);   // 타고난 공격성(61034) +1
    ///     Players.cs HeroThw:  v += G.W114HeroThwBonus(this);   // 타고난 통찰(61036) +1
    ///     Players.cs HeroDef_: v += G.W114HeroDefBonus(this);   // 가죽 재킷(61011) 제시카 방어 +2
    ///     Game.cs 동료 최대 체력 재계산: bonus += W114AllyHpBonus(ally);
    ///     // 타고난 영감(61037) 동료 체력 +1
    ///     VillainPhase.cs 하수인 공격 수치 합산: atk += W114MinionAtkBonus(minion);
    ///     Encounter.cs/V35.cs EnemySchemeValue:    v += W114MinionSchBonus(enemy);
    ///     // 퍼플 맨(61031) ★암약/★공격 — 캐릭터 중 최고값(기본 데이터 0)
    ///  3. PlayerActions.cs 히어로 기본 능력(저지·공격·방어) 뒤:
    ///                                                  W114AfterBasicPower(Active);
    ///     // 증거 수집(61001a) 반응 — 증거 카운터 1개
    ///     히어로/동료 기본 저지 뒤:                      W114AfterCharacterThwarts(character);
    ///     // 스파이더우먼(61016) 팔다리 카운터
    ///     히어로 방어 뒤:                                W114AfterHeroDefended(Active);
    ///     // 가죽 재킷(61011) 증거 1개
    ///     Game.cs RemoveThreat 위협량 확정 전:
    ///         amount += W114StakeoutBonus(scheme, via);  // 잠복(61014) 장착 음모 저지 +2
    ///     Game.cs CompleteSideScheme/W71CompletePlayerSideScheme 장착물 정리 전:
    ///                                                  W114AfterSideSchemeDefeated(scheme, credit);
    ///     // 앨리어스 탐정사무소(61002) 반응 · 잠복 증거 2개
    ///     Game.cs DefeatMinion/VillainDefeated 말미:     W114AfterEnemyDefeated(enemy);
    ///     // 정황 증거(61010) 반응
    ///     공격 해결에서 하수인을 정확히 격파(초과 0)했을 때:
    ///                                                  W114AfterExactMinionDefeat(attacker, minionDef, credit);
    ///     // 족치기(61035) 반응
    ///  4. VillainPhase.cs 빌런 활성화 완료 뒤:           W114AfterVillainActivates(targetPlayer);
    ///     // "이제 열받았어!"(61012) 강제 반응
    ///     VillainPhase.cs 빌런 암약 완료 뒤(놓인 위협량): W114AfterVillainSchemes(threatPlaced);
    ///     // 함정 수사(61024) 일상 반응
    ///     VillainPhase.cs 히어로가 공격 피해 확정 직전:
    ///         amount = W114OfferReluctantFlier(amount, attacker); // 마지못한 비행(61013)
    ///     VillainPhase.cs 동료가 적 공격 피해 확정 직전:
    ///         amount = W114EchoReduction(target, amount);         // 에코(61038) 히어로 방어만큼 감소
    ///     VillainPhase.cs 빌런 단계 시작: if (W114VillainPhaseStart()) 단계 건너뜀 처리;
    ///     // 끝까지 추적하기(61020) — 다음 빌런 단계 건너뛰기
    ///     Game.cs DealDamage 시작: if (W114VillainDamageImmune(target)) return 0;
    ///     // 끝까지 추적하기 — 빌런 피해 불가(건너뛰지 않은 단계 시작까지)
    ///  5. Encounter.cs ResolveObligation: if (W114ResolveObligation(c)) { Ui.Refresh(); return; }
    ///     // 워라밸(61030) 제시카에게 · 암시(61033a/b/c) 공개한 플레이어에게 + 불굴의 의지 추가 카운터
    ///     Encounter.cs SideSchemeBaseThreat 인당 표: 61020→4, 61021→3, 61028→3, 61039→3
    ///     // 이미지 확인: 61007 고정 6 · 61029 고정 3+방해 1[per_hero] · 61032 고정 2+방해 3[per_hero]
    ///     Wave71.cs W71PlayPlayerSideScheme 위협 배치:
    ///         card.Threat = SideSchemeBaseThreat(card) + SideSchemeHinderThreat(card);
    ///     // 우리 도시를 지켜라(61029) 방해 — 플레이어 부가 음모도 방해 가산
    ///     Wave71.cs W71PssLimit 개수 계산에서 61007 제외(W114PssExempt(scheme))
    ///     Wave71.cs W71PlayerSideSchemeReward default: if (W114PlayerSideSchemeReward(scheme, credit)) break;
    ///  6. PlayerActions.cs InterruptOnly 집합에 추가: "61005", "61018" (반응 전용 이벤트)
    ///     PlayerActions.cs RequiresHero 집합에 추가: "61004", "61027"
    ///     PlayerActions.cs PlayCardCore 동료 61025 결제 전:
    ///         if (W114TryHellcatFreePlay(card)) return;  // 헬캣 무료 놓기(디펜더 아이덴티티)
    ///     PlayerActions.cs ComputeCost: c -= W114CostReduction(def);
    ///     // 우리 도시를 지켜라 팀업 할인(단계 끝까지)
    ///     PlayerActions.cs 자원 카드 소비 뒤(MtsAfterResourceSpent 옆):
    ///                                                  W114AfterResourceSpent(card); // 결의(61022)
    ///     Duo.cs AnyPlayerControlCodes에 추가: "61035" (족치기 — 아무 플레이어 조종)
    ///     Deck.cs TeamUpPairs/TeamUpNames: 61027(제시카 존스+루크 케이지)
    ///     아이콘 개수 계산(위기·증폭·가속·수렁): W114LosesIcons(card)이면 0으로 센다.
    ///     // 완화된 위협(61040) 장착된 카드
    ///  7. Core.cs PackOwner "61" → "jessica-jones" · Ui/Menu.cs 팩명 jessica_jones/jessica-jones
    ///     Game.cs TraitNameKo: Martial Artist→무술가 (그 외 특성은 기존 표 확인)
    ///     플레이어 턴 종료 시 암시(61033a/b/c) 강제 행동 미사용이면 W114CheckSuggestionForced(player) 제시.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 상태

        /// <summary>잠행 모드로 히어로가 된 플레이어 — 이번 단계 일상 복귀 불가.</summary>
        public readonly HashSet<PlayerState> W114NoChangeBack = new HashSet<PlayerState>();
        /// <summary>헬캣(61025) 무료로 놓인 카드 — 단계 끝 버리기.</summary>
        public readonly List<Card> W114HellcatTemp = new List<Card>();
        /// <summary>우리 도시를 지켜라(61029) 팀업 할인 — 단계 끝까지.</summary>
        public bool W114TeamUpDiscount;
        /// <summary>끝까지 추적하기(61020) — 다음 빌런 단계 건너뛰기.</summary>
        public bool W114SkipNextVillainPhase;
        /// <summary>끝까지 추적하기(61020) — 빌런 피해 불가(건너뛰지 않은 단계 시작까지).</summary>
        public bool W114VillainImmune;

        // ══════════════════════════════════════════════ 판정

        public bool W114IsJessica(PlayerState p) =>
            p != null && p.HeroDef != null && p.HeroDef.Code == "61001a";

        public PlayerState W114JessicaPlayer() =>
            Players.FirstOrDefault(p => W114IsJessica(p) && !p.Defeated);

        public static bool W114Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        public static bool W114IsSuggestion(Card c) =>
            c != null && c.Def != null &&
            (c.Def.Code == "61033a" || c.Def.Code == "61033b" || c.Def.Code == "61033c");

        /// <summary>선택 반응 창 — 쓰면 true.</summary>
        public bool W114Ask(string title, string message, string code, string useLabel)
        {
            if (GameEnded) return false;
            var p = new ChoicePrompt
            {
                Title = title,
                Message = message,
                PreviewCode = code,
                CancelLabel = "넘어간다"
            };
            p.Add(useLabel);
            return Choose(p) == 0;
        }

        // ══════════════════════════════════════════════ 셋업 · 시작

        /// <summary>셋업: 앨리어스 탐정사무소(61002)를 플레이 영역에 놓는다.</summary>
        public void W114HeroSetup(PlayerState player)
        {
            if (player == null || player.Defeated || !W114IsJessica(player)) return;
            if (W114Alias(player) != null) return;
            if (!CardDatabase.All.TryGetValue("61002", out CardDef def)) return;
            Card alias = new Card(def) { Uid = NextUid(), Zone = Zone.Play, Owner = player };
            ResetCard(alias);
            alias.Zone = Zone.Play;
            alias.Owner = player;
            player.Play.Add(alias);
            Say("셋업: 앨리어스 탐정사무소를 플레이 영역에 놓습니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// 시작(61034·61036·61037) — 시작 손패를 뽑기 전에 덱에서 손에 넣을 수 있다.
        /// 셋업 손패 뽑기 전에 불러야 한다(중앙 병합 훅).
        /// </summary>
        public void W114StartingSetup(PlayerState player)
        {
            if (player == null || player.Defeated) return;
            foreach (Card c in player.Deck.Where(c => c.Def != null &&
                         (c.Def.Code == "61034" || c.Def.Code == "61036" || c.Def.Code == "61037")).ToList())
            {
                using (As(player))
                {
                    if (!W114Ask(c.Def.Ko,
                            "시작: 시작 손패를 뽑기 전에 " + Josa.Eul(c.Def.Ko) + " 손에 넣을까요?",
                            c.Def.Code, "손에 넣는다"))
                        continue;
                }
                player.Deck.Remove(c);
                c.Zone = Zone.Hand;
                EnterHand(player, c);
                Say("시작: " + Josa.Eul(c.Name) + " 손에 넣습니다.");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 앨리어스 탐정사무소 · 증거 카운터

        /// <summary>그 플레이어가 조종하는 앨리어스 탐정사무소(없으면 null).</summary>
        public Card W114Alias(PlayerState player)
        {
            if (player == null) return null;
            return player.Play.FirstOrDefault(c => W114Code(c, "61002") && !IsTextBlanked(c));
        }

        public int W114Evidence(PlayerState player)
        {
            Card alias = W114Alias(player);
            return alias != null ? alias.Counters : 0;
        }

        /// <summary>
        /// 증거 카운터를 놓는다. 놓인 뒤 돌파(61005) 반응을 제시한다.
        /// 실제로 놓은 수를 돌려준다.
        /// </summary>
        public int W114PlaceEvidence(PlayerState player, int amount, string source)
        {
            Card alias = W114Alias(player);
            if (alias == null || amount <= 0 || GameEnded) return 0;
            alias.Counters += amount;
            Say(source + ": 앨리어스 탐정사무소에 증거 카운터 " + amount +
                "개를 놓습니다. (증거 " + alias.Counters + "개)");
            Ui.Refresh();
            W114OfferBreakthrough(player);
            return amount;
        }

        /// <summary>증거 카운터를 제거한다. 충분하지 않으면 false(아무것도 제거하지 않음).</summary>
        public bool W114RemoveEvidence(PlayerState player, int amount, string source)
        {
            Card alias = W114Alias(player);
            if (alias == null || amount < 0 || alias.Counters < amount) return false;
            if (amount == 0) return true;
            alias.Counters -= amount;
            Say(source + ": 앨리어스 탐정사무소에서 증거 카운터 " + amount +
                "개를 제거합니다. (증거 " + alias.Counters + "개)");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 돌파(61005) 반응 — 증거 카운터가 놓인 뒤 아이덴티티를 준비하고 이 카드를 덱에 섞는다.
        /// 비용 0 반응 이벤트라 손패에서 직접 해결한다.
        /// </summary>
        public void W114OfferBreakthrough(PlayerState player)
        {
            if (GameEnded || player == null || player.Defeated) return;
            Card card = player.Hand.FirstOrDefault(c => W114Code(c, "61005"));
            if (card == null || player.Identity == null || !player.Identity.Exhausted) return;
            using (As(player))
            {
                if (!W114Ask("돌파",
                        "앨리어스 탐정사무소에 증거 카운터가 놓였습니다. 돌파를 사용해 아이덴티티를 준비할까요? (돌파는 덱에 섞어 넣습니다)",
                        "61005", "돌파 사용"))
                    return;
                player.Hand.Remove(card);
                ResetCard(card);
                card.Zone = Zone.Deck;
                player.Deck.Add(card);
                Shuffle(player.Deck);
                Say("돌파: 아이덴티티를 준비하고 돌파를 덱에 섞어 넣습니다.");
                TryReady(player.Identity, "돌파");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 형태 변경 (잠행 모드 · 워라밸 · 법을 집행하다)

        /// <summary>잠행 모드(61001b) 일상 행동 — 히어로로 바꾸고 이번 단계 복귀 불가.</summary>
        public bool W114AlterEgoSpecial()
        {
            if (!W114IsJessica(Active)) return false;
            if (Form != Form.AlterEgo)
            {
                Say("잠행 모드: 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (ChangeFormByEffect())
            {
                W114NoChangeBack.Add(Active);
                Say("잠행 모드: 히어로 형태로 바꿉니다. 이번 단계에는 일상 형태로 다시 바꿀 수 없습니다.");
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>잠행 모드 복귀 금지 — 히어로→일상 전환이면 true(막음).</summary>
        public bool W114FormChangeBlocked()
        {
            if (Form == Form.Hero && W114NoChangeBack.Contains(Active))
            {
                Say("잠행 모드: 이번 단계에는 일상 형태로 다시 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            return false;
        }

        /// <summary>
        /// 워라밸(61030) — 형태를 바꾸는 추가 비용으로 손패 1장을 버린다.
        /// 비용을 냈거나 해당 없으면 true, 낼 수 없거나 취소하면 false.
        /// </summary>
        public bool W114PayFormChangeCost()
        {
            Card obligation = Active.Play.FirstOrDefault(c => W114Code(c, "61030") && !IsTextBlanked(c));
            if (obligation == null) return true;
            if (Hand.Count == 0)
            {
                Say("워라밸: 버릴 손패가 없어 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            Card drop = Hand.Count == 1 ? Hand[0]
                : PickCharacter("워라밸 — 형태 변경 추가 비용으로 버릴 카드", Hand.ToList());
            if (drop == null) return false;
            DiscardFromHand(drop, "워라밸");
            Say("워라밸: 형태 변경 추가 비용으로 " + Josa.Eul(drop.Name) + " 버립니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 형태를 바꾼 뒤 — 법을 집행하다(61018) 히어로 반응을 제시한다.
        /// 히어로 반응이라 히어로 형태로 바꾼 경우에만 해결한다.
        /// </summary>
        public void W114AfterFormChanged()
        {
            if (GameEnded || Form != Form.Hero) return;
            // 검수 수정 — 혼란 상태에서는 (저지) 반응을 해결할 수 없어 제시하지 않는다
            // (반응은 선택이라 내지 않는 쪽이 원작 범위 안이다).
            if (Identity != null && Identity.Confused) return;
            // 검수 수정 — 손에 여러 장이면 같은 형태 변경에 각각 반응할 수 있다.
            while (!GameEnded && Form == Form.Hero)
            {
                Card card = Hand.FirstOrDefault(c => W114Code(c, "61018"));
                if (card == null) return;
                if (!W114Ask("법을 집행하다",
                        "형태를 바꿨습니다. 법을 집행하다를 사용해 음모 하나에서 위협 3개를 제거할까요? ([mental] 자원으로 지불하면 4개)",
                        "61018", "법을 집행하다 사용"))
                    return;
                PaymentResult pay = W114PayEvent(card);
                if (pay == null) return;
                int amount = pay.HasType("mental") ? 4 : 3;
                Card scheme = PickSchemeForThreatRemoval(amount);
                if (scheme != null)
                {
                    Say("법을 집행하다: 위협 " + amount + "개를 제거합니다.");
                    RemoveThreat(scheme, amount, "법을 집행하다", ThreatRemovalSource.HeroThwart);
                    // 스파이더우먼 카운터는 RemoveThreat 공용 훅에서 놓는다(Wave 11 중앙 검수).
                }
                Ui.Refresh();
            }
        }

        /// <summary>반응 이벤트를 지불하고 버린 뒤 결제 결과를 돌려준다(취소하면 null).</summary>
        public PaymentResult W114PayEvent(Card ev)
        {
            int cost = ComputeCost(ev.Def);
            PaymentResult pay = new PaymentResult();
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = ev.Def.Ko,
                    CardKo = ev.Def.Ko,
                    Message = "비용 " + Josa.Eul(cost) + " 지불할 카드를 고르세요.",
                    Card = ev.Def,
                    PlayingCard = ev,
                    Cost = cost
                };
                req.Options.AddRange(BuildPaymentOptions(ev));
                pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return null;
                ApplyPayment(pay, cost, ev);
            }
            else ConsumeOneShotDiscounts(ev);
            DiscardFromHand(ev, ev.Def.Ko);
            return pay;
        }

        // ══════════════════════════════════════════════ 수치 보정

        /// <summary>공격 보정 — 타고난 공격성(61034) 조종 중이면 +1.</summary>
        public int W114HeroAtkBonus(PlayerState player)
        {
            if (player == null) return 0;
            return player.Play.Count(c => W114Code(c, "61034") && !IsTextBlanked(c));
        }

        /// <summary>저지 보정 — 타고난 통찰(61036) 조종 중이면 +1.</summary>
        public int W114HeroThwBonus(PlayerState player)
        {
            if (player == null) return 0;
            return player.Play.Count(c => W114Code(c, "61036") && !IsTextBlanked(c));
        }

        /// <summary>방어 보정 — 가죽 재킷(61011)은 제시카 존스에게 방어 +2.</summary>
        public int W114HeroDefBonus(PlayerState player)
        {
            if (!W114IsJessica(player)) return 0;
            return player.Play.Count(c => W114Code(c, "61011") && !IsTextBlanked(c)) * 2;
        }

        /// <summary>동료 체력 보정 — 타고난 영감(61037) 조종자의 동료는 체력 +1.</summary>
        public int W114AllyHpBonus(Card ally)
        {
            if (ally == null || ally.Def == null || ally.Def.Kind != CardType.Ally) return 0;
            PlayerState owner = ControllerOf(ally) ?? ally.Owner;
            if (owner == null) return 0;
            return owner.Play.Count(c => W114Code(c, "61037") && !IsTextBlanked(c));
        }

        /// <summary>
        /// 퍼플 맨(61031) ★공격 — 플레이 영역 캐릭터 중 가장 높은 공격과 같다.
        /// 기본 데이터 atk 0에 이 값을 더한다(자기 자신은 제외해 순환을 막는다).
        /// </summary>
        public int W114MinionAtkBonus(Card minion)
        {
            if (!W114Code(minion, "61031") || IsTextBlanked(minion)) return 0;
            int best = 0;
            foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
            {
                if (p.Form == Form.Hero) best = Math.Max(best, p.HeroAtk);
                // 검수 수정 — "가장 높은 공격"은 현재 유효 수치다(동료 보정 포함).
                foreach (Card ally in p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally))
                    best = Math.Max(best, AllyAtk(ally));
            }
            // 구간64 E6 — "characters in play"의 현재 수치다. 빌런·하수인은
            // 장착물·보정이 반영된 VillainAtk/MinionAtk로 본다(인쇄값만 보면
            // 강화된 턱 장착 빌런 등에서 낮게 잡혔다). 다른 퍼플 맨은 서로를
            // 기준으로 삼는 순환이라 0으로 제외한다(구간64 A3 현행 유지).
            if (Villain != null && Villain.Def != null) best = Math.Max(best, VillainAtk);
            foreach (Card m in Minions.Where(m => m != null && m.Def != null && m != minion))
                best = Math.Max(best, W114Code(m, "61031") ? 0 : MinionAtk(m) + m.TempAtk);
            return best;
        }

        /// <summary>
        /// 퍼플 맨(61031) ★암약 — 플레이 영역 캐릭터 중 가장 높은 암약 또는 저지와 같다.
        /// 기본 데이터 sch 0에 이 값을 더한다(자기 자신은 제외).
        /// </summary>
        public int W114MinionSchBonus(Card minion)
        {
            if (!W114Code(minion, "61031") || IsTextBlanked(minion)) return 0;
            return W114PurpleManSchValue(minion);
        }

        /// <summary>
        /// 퍼플 맨 ★암약 값 — 플레이 영역 캐릭터 중 가장 높은 암약 또는 저지.
        /// 족치기(61035)의 "기본 암약" 판정에도 쓴다(격파 뒤라 본인은 이미 빠져 있다).
        /// </summary>
        public int W114PurpleManSchValue(Card exclude = null)
        {
            int best = 0;
            foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated))
            {
                if (p.Form == Form.Hero) best = Math.Max(best, p.HeroThw);
                // 검수 수정 — 동료는 현재 유효 저지 수치로 본다.
                foreach (Card ally in p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally))
                    best = Math.Max(best, AllyThw(ally));
            }
            // 구간64 E6 — 암약도 현재 수치(VillainScheme/EnemySchemeValue) 기준.
            if (Villain != null && Villain.Def != null) best = Math.Max(best, VillainScheme);
            foreach (Card m in Minions.Where(m => m != null && m.Def != null && m != exclude))
                best = Math.Max(best, W114Code(m, "61031") ? 0 : EnemySchemeValue(m));
            return best;
        }

        /// <summary>퍼플 맨의 현재 암약 수치(족치기 등 기본 암약 판정용 근사).</summary>
        public int W114PurpleManSch(Card minion) =>
            W114Code(minion, "61031") ? W114MinionSchBonus(minion) : (minion?.Def?.Sch ?? 0);

        // ══════════════════════════════════════════════ 기본 능력 · 방어 · 저지 반응

        /// <summary>증거 수집(61001a) — 기본 능력을 사용한 뒤 증거 카운터 1개(선택 반응).</summary>
        public void W114AfterBasicPower(PlayerState player)
        {
            if (GameEnded || !W114IsJessica(player) || player.Form != Form.Hero) return;
            if (W114Alias(player) == null) return;
            using (As(player))
            {
                if (!W114Ask("증거 수집",
                        "기본 능력을 사용했습니다. 앨리어스 탐정사무소에 증거 카운터 1개를 놓을까요?",
                        "61001a", "증거를 놓는다"))
                    return;
                W114PlaceEvidence(player, 1, "증거 수집");
            }
        }

        /// <summary>가죽 재킷(61011) — 제시카가 방어한 뒤 증거 카운터 1개.</summary>
        public void W114AfterHeroDefended(PlayerState player)
        {
            if (GameEnded || !W114IsJessica(player)) return;
            if (!player.Play.Any(c => W114Code(c, "61011") && !IsTextBlanked(c))) return;
            W114PlaceEvidence(player, 1, "가죽 재킷");
        }

        /// <summary>
        /// 스파이더우먼(61016) — 조종하는 캐릭터가 저지한 뒤 팔다리 카운터 1개(최대 8).
        /// 기본 저지 뒤 훅에서 부른다(저지 이벤트는 근사 — 보고 확인 필요).
        /// </summary>
        public void W114AfterCharacterThwarts(Card character)
        {
            if (GameEnded || character == null) return;
            PlayerState owner = ControllerOf(character) ?? character.Owner ?? Active;
            if (owner == null) return;
            Card spider = owner.Play.FirstOrDefault(c => W114Code(c, "61016") && !IsTextBlanked(c));
            if (spider == null) return;
            // 구간64 E4 — 한 Response 안에서 카운터를 놓고 이어서 버려 피해를
            // 줄 수 있다. 카운터가 이미 최대 8개여도 버리기 선택지는 남는다.
            // (전에는 클릭 행동으로 아무 때나 버릴 수 있었고 저지 직후에는
            //  선택지가 없었다.)
            if (spider.Counters < 8)
            {
                spider.Counters++;
                Say("스파이더우먼: 팔다리 카운터 1개를 놓습니다. (팔다리 " + spider.Counters + "개)");
            }
            if (spider.Counters <= 0 || !Enemies.Any(e => e != null && e.Def != null))
            {
                Ui.Refresh();
                return;
            }
            using (As(owner))
            {
                if (!W114Ask("스파이더우먼",
                        "스파이더우먼을 버려 적 하나에게 피해 " + spider.Counters +
                        "점을 줄까요? (팔다리 카운터 " + spider.Counters + "개)",
                        "61016", "버리고 피해를 준다"))
                {
                    Ui.Refresh();
                    return;
                }
                Card target = PickEnemy("스파이더우먼 — 피해 " + spider.Counters);
                if (target == null || !owner.Play.Contains(spider))
                {
                    Ui.Refresh();
                    return;
                }
                int amount = spider.Counters;
                DiscardFromPlay(spider, "스파이더우먼");
                Ui.Animate(AnimKind.HeroStrike, target.Uid, amount.ToString());
                Ui.Pause(220);
                DealDamage(target, amount, false, "스파이더우먼", true);
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 잠복(61014) 난입 — 장착된 음모를 저지할 때 위협 2개 추가 제거.
        /// RemoveThreat 위협량 확정 전에 더한다.
        /// </summary>
        public int W114StakeoutBonus(Card scheme, ThreatRemovalSource via)
        {
            if (scheme == null) return 0;
            if (via != ThreatRemovalSource.HeroThwart && via != ThreatRemovalSource.AllyThwart) return 0;
            return scheme.Attachments.Count(a => W114Code(a, "61014") && !IsTextBlanked(a)) * 2;
        }

        // ══════════════════════════════════════════════ 격파 반응

        /// <summary>
        /// 부가 음모가 격파된 뒤 — 앨리어스 탐정사무소(61002) 반응과 잠복(61014) 증거.
        /// 장착물 정리 전에 불러야 잠복 장착을 확인할 수 있다.
        /// </summary>
        public void W114AfterSideSchemeDefeated(Card scheme, PlayerState credit = null,
            ThreatRemovalSource via = ThreatRemovalSource.Direct)
        {
            if (GameEnded || scheme == null) return;
            // 구간64 P1 — 잠복 증거 2개는 "그 저지로 격파"된 경우만이다.
            // 직접 위협 제거 등 저지가 아닌 격파에는 주지 않는다.
            // 본문이 무효인 잠복도 발동하지 않는다.
            bool byThwart = via == ThreatRemovalSource.HeroThwart ||
                            via == ThreatRemovalSource.AllyThwart;
            foreach (Card stakeout in scheme.Attachments.Where(a => W114Code(a, "61014") &&
                                                                     !IsTextBlanked(a) && byThwart).ToList())
            {
                PlayerState owner = stakeout.Owner ?? credit ?? W114JessicaPlayer();
                if (owner != null) W114PlaceEvidence(owner, 2, "잠복");
            }
            // 앨리어스 탐정사무소 — 소진해 증거 2개, 그 뒤 증거로 빌런 단계 격파 가능.
            // 2026-12-26 — 선택 반응이라 공개 과정 중이면 강제 반응 뒤로 연기한다
            // (잠복 증거는 난입 결과라 위에서 즉시 놓는다).
            if (TryDeferRevealResponse("앨리어스 탐정사무소", "부가 음모가 격파된 뒤",
                    () => { W114AliasAfterSideSchemeDefeatedNow(); return true; }))
                return;
            W114AliasAfterSideSchemeDefeatedNow();
        }

        private void W114AliasAfterSideSchemeDefeatedNow()
        {
            if (GameEnded) return;
            PlayerState jessica = W114JessicaPlayer();
            if (jessica == null) return;
            Card alias = W114Alias(jessica);
            if (alias == null || alias.Exhausted) return;
            using (As(jessica))
            {
                if (!W114Ask("앨리어스 탐정사무소",
                        "부가 음모가 격파됐습니다. 앨리어스 탐정사무소를 소진해 증거 카운터 2개를 놓을까요?",
                        "61002", "소진하고 증거를 놓는다"))
                    return;
                alias.Exhausted = true;
                W114PlaceEvidence(jessica, 2, "앨리어스 탐정사무소");
                W114OfferAliasVillainDefeat(jessica);
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 앨리어스 탐정사무소 후속 — 증거 카운터를 빌런의 남은 체력만큼 제거해
        /// 빌런의 현재 단계를 격파할 수 있다.
        /// </summary>
        public void W114OfferAliasVillainDefeat(PlayerState player)
        {
            if (GameEnded || Villain == null || Villain.Def == null) return;
            int remaining = Math.Max(0, Villain.MaxHp - Villain.Damage);
            if (remaining <= 0 || W114Evidence(player) < remaining) return;
            using (As(player))
            {
                if (!W114Ask("앨리어스 탐정사무소",
                        "증거 카운터 " + remaining + "개를 제거해 빌런의 현재 단계를 격파할까요? (증거 " +
                        W114Evidence(player) + "개, 빌런 남은 체력 " + remaining + ")",
                        "61002", "증거를 제거하고 격파한다"))
                    return;
                if (!W114RemoveEvidence(player, remaining, "앨리어스 탐정사무소")) return;
                Say("앨리어스 탐정사무소: 증거로 빌런의 현재 단계를 격파합니다.");
                Villain.Damage = Villain.MaxHp;
                // 큰 변경(2026-12-25) — 피해 경로 밖 직접 격파라 격파자를 명시한다
                // (부가 음모 격파가 조우 효과 범위 안에서 일어났어도 제시카가 격파자).
                PlayerState prevCredit = DefeatCreditOverride;
                DefeatCreditOverride = player;
                try { VillainDefeated(); }
                finally { DefeatCreditOverride = prevCredit; }
            }
            Ui.Refresh();
        }

        /// <summary>정황 증거(61010) — 적이 격파된 뒤 소진해 증거 카운터 1개.</summary>
        public void W114AfterEnemyDefeated(Card enemy)
        {
            if (GameEnded || enemy == null) return;
            PlayerState jessica = W114JessicaPlayer();
            if (jessica == null) return;
            Card evidence = jessica.Play.FirstOrDefault(c => W114Code(c, "61010") &&
                                                               !c.Exhausted && !IsTextBlanked(c));
            if (evidence == null || W114Alias(jessica) == null) return;
            using (As(jessica))
            {
                if (!W114Ask("정황 증거",
                        Josa.Iga(enemy.Name) + " 격파됐습니다. 정황 증거를 소진해 증거 카운터 1개를 놓을까요?",
                        "61010", "소진하고 증거를 놓는다"))
                    return;
                evidence.Exhausted = true;
                W114PlaceEvidence(jessica, 1, "정황 증거");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 족치기(61035) — 공격해 하수인을 정확히 격파한 뒤 소진해 그 하수인의
        /// 기본 암약만큼 위협을 제거한다.
        /// </summary>
        public void W114AfterExactMinionDefeat(Card attacker, CardDef minionDef, PlayerState credit)
        {
            if (GameEnded || minionDef == null || credit == null || credit.Defeated) return;
            // 검수 수정 — 원문 "After you attack"은 히어로(아이덴티티)의 공격만이다.
            // 동료 공격으로 정확히 격파해도 발동하던 것을 막는다.
            if (attacker == null || attacker != credit.Identity) return;
            Card shakedown = credit.Play.FirstOrDefault(c => W114Code(c, "61035") &&
                                                              !c.Exhausted && !IsTextBlanked(c));
            if (shakedown == null) return;
            // 검수 수정 — 퍼플 맨(61031)의 기본 암약은 ★로 정의된 값(캐릭터 중 최고 암약/저지)이다.
            int amount = minionDef.Code == "61031" ? W114PurpleManSchValue() : minionDef.Sch;
            if (amount <= 0) return;
            using (As(credit))
            {
                if (!W114Ask("족치기",
                        "하수인을 정확히 격파했습니다. 족치기를 소진해 음모 하나에서 위협 " + amount +
                        "개를 제거할까요?",
                        "61035", "소진하고 위협을 제거한다"))
                    return;
                shakedown.Exhausted = true;
                Card scheme = PickSchemeForThreatRemoval(amount);
                if (scheme != null) RemoveThreat(scheme, amount, "족치기");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 빌런 활성화 반응 · 방어 난입

        /// <summary>
        /// "이제 열받았어!"(61012) 강제 반응 — 빌런이 플레이어를 상대로 활성화한 뒤,
        /// 일상 형태면 히어로로 바꾸고 빌런과 그 플레이어와 교전 중인 하수인에게 피해 5.
        /// </summary>
        public void W114AfterVillainActivates(PlayerState target)
        {
            if (GameEnded || target == null) return;
            PlayerState jessica = W114JessicaPlayer();
            if (jessica == null) return;
            Card card = jessica.Play.FirstOrDefault(c => W114Code(c, "61012") && !IsTextBlanked(c));
            if (card == null) return;
            jessica.Play.Remove(card);
            ResetCard(card);
            card.Zone = Zone.Discard;
            jessica.Discard.Add(card);
            using (As(jessica))
            {
                Say("\"이제 열받았어!\": 강제 반응으로 이 카드를 버립니다.");
                if (jessica.Form == Form.AlterEgo) ChangeFormByEffect();
                if (!GameEnded && Villain != null)
                    DealDamage(Villain, 5, false, "\"이제 열받았어!\"", true);
                foreach (Card minion in Minions.Where(m => m != null && m.EngagedWith == target).ToList())
                {
                    if (GameEnded) break;
                    DealDamage(minion, 5, false, "\"이제 열받았어!\"", true);
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 함정 수사(61024) 일상 반응 — 빌런이 암약한 뒤 히어로로 바꾸고 버려
        /// 놓인 위협만큼 빌런에게 피해를 준다.
        /// </summary>
        public void W114AfterVillainSchemes(int threatPlaced)
        {
            if (GameEnded || threatPlaced <= 0) return;
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated &&
                                                              p.Form == Form.AlterEgo).ToList())
            {
                Card card = owner.Play.FirstOrDefault(c => W114Code(c, "61024") && !IsTextBlanked(c));
                if (card == null) continue;
                using (As(owner))
                {
                    if (!W114Ask("함정 수사",
                            "빌런이 암약해 위협 " + threatPlaced + "개를 놓았습니다. 히어로 형태로 바꾸고 " +
                            "함정 수사를 버려 빌런에게 피해 " + threatPlaced + "점을 줄까요?",
                            "61024", "함정 수사 사용"))
                        continue;
                    // 구간64 P2 — "change to hero form and discard this card →"
                    // 화살표 앞은 전부 비용이다(RRG Cost Arrow: 앞부분을 온전히
                    // 지불·해결해야 뒷부분이 해결된다). 형태를 바꿀 수 없으면
                    // (워라밸 추가 비용 취소·형태 차단 등) 비용을 낼 수 없어
                    // 카드도 버리지 않고 피해도 주지 않는다.
                    if (!ChangeFormByEffect())
                    {
                        Say("함정 수사: 히어로 형태로 바꿀 수 없어 발동하지 않습니다.");
                        continue;
                    }
                    owner.Play.Remove(card);
                    ResetCard(card);
                    card.Zone = Zone.Discard;
                    owner.Discard.Add(card);
                    // 검수 수정 — (공격) 반응이라 기절 상태면 피해 대신 기절만 제거된다.
                    if (owner.Identity != null && owner.Identity.Stunned)
                    {
                        owner.Identity.Status &= ~Status.Stunned;
                        Say("함정 수사: 기절 상태라 피해를 주지 못하고 기절만 제거합니다.");
                    }
                    else if (!GameEnded && Villain != null)
                        DealDamage(Villain, threatPlaced, false, "함정 수사", true);
                    AfterPreparationTriggered(card, owner);   // 구간10 근사1
                }
                if (GameEnded) return;
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 마지못한 비행(61013) 히어로 난입(방어) — 공격 피해 3점 이상을 받으려 할 때
        /// 버려 모두 방지하고 피해 1점을 받는다. 최종 피해량을 돌려준다.
        /// </summary>
        public int W114OfferReluctantFlier(int amount, Card attacker, PlayerState targetPlayer = null)
        {
            // 결정5 — 피해를 받는 플레이어 소유로 찾는다(Active 스코프면 교차
            // 방어 등에서 소유자가 달라 제시 자체가 빠졌다).
            PlayerState owner = targetPlayer ?? Active;
            if (GameEnded || amount < 3 || owner == null || owner.Form != Form.Hero) return amount;
            Card card = owner.Play.FirstOrDefault(c => W114Code(c, "61013") && !IsTextBlanked(c));
            if (card == null) return amount;
            using (As(owner))
            {
                if (!W114Ask("마지못한 비행",
                        (attacker != null ? attacker.Name : "적") + "의 공격으로 피해 " + amount +
                        "점을 받으려 합니다. 마지못한 비행을 버려 모두 방지하고 피해 1점을 받을까요?",
                        "61013", "버리고 방지한다"))
                    return amount;
                owner.Play.Remove(card);
                ResetCard(card);
                card.Zone = Zone.Discard;
                owner.Discard.Add(card);
                Say("마지못한 비행: 공격 피해를 모두 방지하고 피해 1점을 받습니다.");
                // 결정5 — (방어) 라벨: 소유자가 방어한 것으로 기록한다.
                MarkDefenseLabelDefended(owner, attacker);
                AfterPreparationTriggered(card, owner);   // 구간10 근사1
                // 구간64 A1 — "Take 1 damage"는 공격 피해가 아니라 별도 피해다.
                // 공격 피해량으로 돌려주면 뒤쪽 공격 피해 보정(방어 복장 등)이
                // 이 1점까지 줄였다. 별도 피해로 주고 공격 피해는 0으로 돌려준다
                // (강인함 등 일반 피해 방지는 DealDamage가 처리한다).
                if (owner.Identity != null)
                    DealDamage(owner.Identity, 1, false, "마지못한 비행");
                Ui.Refresh();
                return 0;
            }
        }

        /// <summary>에코(61038) — 적 공격으로 받는 피해를 히어로 방어만큼 줄인다.</summary>
        public int W114EchoReduction(Card target, int amount)
        {
            if (!W114Code(target, "61038") || IsTextBlanked(target) || amount <= 0) return amount;
            PlayerState owner = ControllerOf(target) ?? target.Owner ?? Active;
            if (owner == null) return amount;
            int reduced = Math.Min(amount, Math.Max(0, owner.HeroDef_));
            if (reduced > 0)
                Say("에코: 적 공격 피해를 히어로 방어만큼 " + reduced + "점 줄입니다.");
            return amount - reduced;
        }

        // ══════════════════════════════════════════════ 끝까지 추적하기 · 단계/라운드 종료

        /// <summary>
        /// 빌런 단계 시작 훅 — 건너뛸 단계면 true를 돌려준다.
        /// 건너뛰지 않은 단계가 시작되면 빌런 피해 불가도 끝난다.
        /// </summary>
        public bool W114VillainPhaseStart()
        {
            if (W114SkipNextVillainPhase)
            {
                W114SkipNextVillainPhase = false;
                Say("끝까지 추적하기: 이번 빌런 단계를 건너뜁니다.");
                Ui.Refresh();
                return true;
            }
            if (W114VillainImmune)
            {
                W114VillainImmune = false;
                Say("끝까지 추적하기: 빌런이 다시 피해를 받을 수 있습니다.");
            }
            return false;
        }

        /// <summary>끝까지 추적하기(61020) — 빌런은 피해를 받을 수 없다.</summary>
        public bool W114VillainDamageImmune(Card target) =>
            W114VillainImmune && target != null && target == Villain;

        /// <summary>단계 종료 — 잠행 모드·헬캣·팀업 할인 해제.</summary>
        public void W114EndOfPhase()
        {
            W114NoChangeBack.Clear();
            W114TeamUpDiscount = false;
            foreach (Card hellcat in W114HellcatTemp.ToList())
            {
                PlayerState owner = ControllerOf(hellcat) ?? hellcat.Owner;
                if (owner != null && owner.Play.Contains(hellcat))
                {
                    Say("헬캣: 단계가 끝나 헬캣을 버립니다.");
                    using (As(owner)) DiscardFromPlay(hellcat, "헬캣");
                }
            }
            W114HellcatTemp.Clear();
            Ui.Refresh();
        }

        /// <summary>
        /// 완화된 위협(61040) 강제 반응 — 라운드 끝 각 플레이어가 자원 1개를
        /// 소비할 수 있고, 어느 플레이어라도 소비하지 않으면 버린다.
        /// </summary>
        public void W114EndOfRound()
        {
            if (GameEnded) return;
            // 검수 수정 — 장착된 카드는 주인 Play 목록에 없고 호스트 Attachments에만 있어
            // Play만 뒤지면 강제 반응이 영영 발동하지 않았다. CardsInPlay(장착물 포함)로 찾는다.
            var attached = CardsInPlay()
                .Where(c => W114Code(c, "61040") && !IsTextBlanked(c)).ToList();
            foreach (Card card in attached)
            {
                bool allPaid = true;
                foreach (PlayerState p in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
                {
                    using (As(p))
                    {
                        if (!W114Ask("완화된 위협",
                                "라운드가 끝났습니다. 자원 1개를 소비해 완화된 위협을 유지할까요? " +
                                "(어느 플레이어라도 소비하지 않으면 버립니다)",
                                "61040", "자원 1개를 소비한다"))
                        {
                            allPaid = false;
                            continue;
                        }
                        var req = new PaymentRequest
                        {
                            Title = "완화된 위협",
                            CardKo = card.Def.Ko,
                            Message = "소비할 자원 1개를 고르세요.",
                            Card = card.Def,
                            PlayingCard = card,
                            Cost = 1
                        };
                        // 구간64 A8 — "각 플레이어는 자원 1개를 소비할 수 있다"라
                        // 다른 플레이어 대납(help)으로 자기 몫을 대신 내면 안 된다.
                        req.Options.AddRange(BuildPaymentOptions(card)
                            .Where(o => o.Source != "help"));
                        PaymentResult pay = Ui.Pay(req);
                        if (pay == null || pay.Cancelled || !PaymentMeets(req, pay))
                            allPaid = false;
                        else
                            ApplyPayment(pay, 1);
                    }
                }
                if (!allPaid)
                {
                    PlayerState owner = ControllerOf(card) ?? card.Owner ?? Active;
                    Say("완화된 위협: 자원을 소비하지 않은 플레이어가 있어 버립니다.");
                    using (As(owner)) DiscardFromPlay(card, "완화된 위협");
                }
                else
                {
                    Say("완화된 위협: 모든 플레이어가 자원을 소비해 유지됩니다.");
                }
            }
            Ui.Refresh();
        }

        /// <summary>완화된 위협(61040)이 장착된 카드는 위기·증폭·가속·수렁 아이콘을 잃는다.</summary>
        public bool W114LosesIcons(Card card) =>
            card != null && card.Attachments.Any(a => W114Code(a, "61040") && !IsTextBlanked(a));

        /// <summary>조각 모음(61007)은 플레이어 부가 음모 한도에 포함되지 않는다.</summary>
        public bool W114PssExempt(Card scheme) => W114Code(scheme, "61007");

        /// <summary>우리 도시를 지켜라(61029) 팀업 할인 — 단계 끝까지 팀업 카드 비용 -1.</summary>
        public int W114CostReduction(CardDef def)
        {
            if (!W114TeamUpDiscount || def == null) return 0;
            return (def.TextEn ?? "").Contains("Team-Up") ? 1 : 0;
        }

        /// <summary>결의(61022) 히어로 반응 — 소비한 뒤 메인 음모 위협 1개 제거.</summary>
        public void W114AfterResourceSpent(Card card)
        {
            if (!W114Code(card, "61022") || GameEnded || Form != Form.Hero) return;
            if (MainScheme == null || Threat <= 0) return;
            if (!W114Ask("결의",
                    "결의를 소비했습니다. 메인 음모에서 위협 1개를 제거할까요?",
                    "61022", "위협 1개를 제거한다"))
                return;
            RemoveThreat(MainScheme, 1, "결의");
            Ui.Refresh();
        }

        /// <summary>
        /// 헬캣(61025) — 아이덴티티가 [[디펜더]]면 손에서 무료로 놓을 수 있다.
        /// 놓았으면 true(단계 끝 버리기 예약). 결제 전 훅에서 부른다.
        /// </summary>
        public bool W114TryHellcatFreePlay(Card card)
        {
            if (!W114Code(card, "61025") || GameEnded) return false;
            bool defender = HasTrait(Identity, "Defender") ||
                            (HeroDef != null && TraitsContain(HeroDef.Traits, "Defender")) ||
                            (AlterDef != null && TraitsContain(AlterDef.Traits, "Defender"));
            if (!defender) return false;
            if (!W114Ask("헬캣",
                    "아이덴티티가 [[디펜더]] 특성을 가집니다. 헬캣을 손에서 무료로 플레이 영역에 놓을까요? " +
                    "(단계가 끝날 때 버립니다. 취소하면 비용을 내고 플레이합니다)",
                    "61025", "무료로 놓는다"))
                return false;
            Hand.Remove(card);
            W114PutAllyIntoPlay(card, "헬캣", false);
            if (Play.Contains(card)) W114HellcatTemp.Add(card);
            Ui.Refresh();
            return true;
        }

        /// <summary>동료를 플레이 영역에 놓는다(고유·한도·등장 능력 처리).</summary>
        public void W114PutAllyIntoPlay(Card ally, string source, bool byPlay, bool fromHand = false)
        {
            if (ally == null || ally.Def == null) return;
            if (ally.Def.Unique && DuplicateUniqueInPlay(ally))
            {
                Say(source + ": " + Josa.Eun(ally.Name) + " 고유 카드라 이미 플레이 영역에 있어 버립니다.");
                ResetCard(ally);
                ally.Zone = Zone.Discard;
                Discard.Add(ally);
                Ui.Refresh();
                return;
            }
            ally.Zone = Zone.Play;
            if (ally.Owner == null) ally.Owner = Active;   // 큰 변경 — 소유자는 덮지 않음
            Play.Add(ally);
            InitEntryCounters(ally);
            Say(source + ": " + Josa.Iga(ally.Name) + " 플레이 영역에 들어옵니다.");
            EnforceAllyLimitAfterPlay(ally);
            if (!Play.Contains(ally)) return;
            bool prev = AllyEnteringByPlay;
            bool prevHand = AllyEnteringFromHand;
            PlayerState prevPlayedBy = AllyEnteringPlayedBy;
            AllyEnteringByPlay = byPlay;
            // 구간64 E3 — 은혜 요청(61008)은 "손에 있는 것처럼 플레이"라
            // 손에서 플레이한 뒤 반응(스쿼럴 걸 61017 등)이 발동한다.
            // 헬캣(61025)은 "put into play"라 fromHand=false가 맞다(A4).
            AllyEnteringFromHand = fromHand;
            if (byPlay) AllyEnteringPlayedBy = Active;   // 구간22 재검수 E8
            try { OnAllyEnter(ally); }
            finally { AllyEnteringByPlay = prev; AllyEnteringFromHand = prevHand; AllyEnteringPlayedBy = prevPlayedBy; }
            Ui.Refresh();
        }

        /// <summary>
        /// 암시(61033a/b/c) 강제 행동 미사용 확인 — 플레이어 턴 종료 훅에서 제시한다.
        /// </summary>
        public void W114CheckSuggestionForced(PlayerState player)
        {
            if (GameEnded || player == null || player.Defeated) return;
            foreach (Card suggestion in player.Play.Where(c => W114IsSuggestion(c) &&
                                                               !c.Exhausted && c.Counters > 0).ToList())
            {
                using (As(player)) W114ActivateSuggestion(suggestion);
            }
        }
    }
}
