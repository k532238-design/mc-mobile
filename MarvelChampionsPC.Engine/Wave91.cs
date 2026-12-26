using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 구간(a) — 에이전트 오브 S.H.I.E.L.D.(코드 50) 마리아 힐 · 닉 퓨리
    /// 히어로/성향·기본/네메시스 공용 상태·수치·반응 훅.
    /// 카드별 효과는 Wave91Cards.cs, 등록은 Cards/Handlers/Wave91Handlers.cs.
    /// 데이터는 조각 파일(/tmp/wave9/frag_a.json)로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// ── 공용 파일 훅 호출 지점 — v3.16.14 병합 시 24항목 전부 연결 완료 ──
    ///  1. Game.cs 셋업(W81HeroSetup 옆):            W91HeroSetup(player);
    ///  2. Game.cs RefreshGrantedTraitsCore(W84RefreshChildrenTraits 옆): W91RefreshMariaTraits();
    ///  3. PlayerActions.cs HeroSpecial:             if (W91HeroSpecial()) return;
    ///     PlayerActions.cs AlterEgoSpecial:         if (W91AlterEgoSpecial()) return;
    ///  4. Encounter.cs ResolveObligation(W84 옆):   if (W91ResolveObligation(c)) { Ui.Refresh(); return; }
    ///  5. PlayerActions.cs BuildPaymentOptions(W84AddResourceOptions 옆):
    ///                                               W91AddResourceOptions(opts, playing);
    ///     PlayerActions.cs ApplyPayment 자원 사용(W84ResourceUsed 옆): W91ResourceUsed(o.Card, o.Source);
    ///     PlayerActions.cs ComputeCost 할인(W84DeftFocusCostReduction 옆):
    ///                                               c -= W91CostReduction(def);
    ///  6. PlayerActions.cs 카드 플레이 뒤(W84AfterCardPlayed 옆):
    ///                                               W91AfterCardPlayed(card, pay);
    ///  7. PlayerActions.cs 동료 공격/저지 뒤(W82AfterAllyBasicPower 옆 2곳):
    ///                                               if (!GameEnded) W91AfterAllyBasicPower(ally);
    ///     동료 저지 위협 제거 직전: 제거량을 W91AllyThwartThreatToSuit(ally, scheme, removed)로
    ///     슈트에 옮길 수 있게 한다(마리아 힐 동료 50036 난입).
    ///  8. PlayerActions.cs 히어로 기본 공격(W82OfferSuperCharged 옆):
    ///                                               atkValue += W91BeforeHeroAttack(target);
    ///     히어로 기본 저지 뒤(W84AfterHeroThwart 옆): W91AfterHeroBasicThwart();
    ///     [[공격]] 이벤트 해결 시작(ResolvingEventCard 설정 지점, 50037·50039는 내부 처리라 제외):
    ///                                               bonus = W91BeforeAttackEvent(card); // 피해 계산에 가산
    ///  9. VillainPhase.cs 적 공격 개시(공격자 확정 직후, 방어 창 전):
    ///                                               if (W91StealthSchemesInstead(attacker)) { 활성화 종료 처리; return; }
    ///     적 암약 위협 배치 직전: 배치량을 W91StealthThreatRedirect(attacker, amount)로 조정.
    /// 10. Encounter.cs 조우 공개(W82OfferCuckoosCancel 옆):
    ///                                               if (W91OfferAgentsCancel(c)) { ResolveEncounter(c); Ui.Refresh(); return; }
    ///     ResolveEncounter 취소 카드 처리(W82CuckoosSuppressed 옆): W91AgentsSuppressed 동일 패턴.
    ///     배반 공개 해결 시작:                       W91AfterTreacheryRevealed(c);
    ///     조우 카드 나눠주기 뒤:                      W91AfterEncounterDealt(player);
    /// 11. Game.cs PlaceThreat(메인 음모 배치량 확정 지점, W84ServeAndProtect 옆):
    ///                                               amount = W91EyepatchRedirect(scheme, amount);
    /// 12. Game.cs DealDamage(아이덴티티 피해 확정 전) / VillainPhase 공격 피해:
    ///                                               amount = W91PreventAttackDamage(player, attacker, amount);
    /// 13. Game.cs DefeatMinion(하수인 제거 직전):    W91OnMinionDefeated(minion);
    ///     하수인 등장(PutMinion 뒤):                W91OnMinionEntered(minion, isRevealed);
    ///     하수인 암약 뒤(MinionActivation 암약 분기): W91AfterMinionSchemes(minion);
    /// 14. VillainPhase.cs 플레이어 단계 종료(EndPlayerPhase): W91EndOfPlayerPhase();
    ///     라운드 종료:                               W91EndOfRound();
    ///     단계 종료(플레이어/빌런):                   W91EndOfPhase();
    /// 15. Encounter.cs 조우 효과로 플레이어 카드 버리기 직전:
    ///                                               if (W91FrontOrganizationRedirect(card)) return;
    /// 16. PlayerActions.cs 동료 방어 후보 필터:       그랜트 워드(50022) 제외 — W91CannotDefend(ally)
    /// 17. Deck.cs TeamUpPairs 50024 등록 · 마리아 힐 타 성향 [[S.H.I.E.L.D.]] 서포트 덱빌딩 허용
    /// 18. Core.cs PackOwner "50"→"aos" · Ui/Menu.cs PackNameKo "aos" · Progress.cs 해금(Wave8 패턴)
    /// 19. Game.cs TraitNameKo: Leviathan → 레비아탄
    /// 20. PlayerActions.cs PlayCardCore 시작:      if (W91TrySlingshotPlay(card)) return;
    /// 21. 재판 별칭: Wave5Heroes.cs SmOfferDumDum 코드에 50021 추가 ·
    ///     Game.cs/PlayerActions.cs 감시 아래(06031) 판정에 50053 추가(목표 위협 +4·메인 장착·최대 1장)
    /// 22. 적 활성화 뒤(VillainPhase 빌런/하수인 활성화 종료): W91ControllerActivated(enemy, target);
    ///     닉 퓨리 피해 뒤(Game.cs DealDamage 아이덴티티 피해 확정 뒤):
    ///                                               W91AfterNickDamaged(player, dealt);
    ///     오리온 피해 뒤(같은 지점):                W91AfterOrionDamaged(target, dealt);
    /// 23. 하수인 암약 위협 배치 직전:               amount = W91InformantRedirect(minion, amount);
    ///     배반 공개 해결 직전:                      if (W91OfferIntelligenceAnalysisCancel(c, revealer)) 취소 처리;
    /// 24. UI: 서포트의 다목적 카운터 수(W91AllPurposeCount)와 슈트 형태 위협(Card.Threat) 표시.
    ///     공용 '사용 카운터' 활성화가 W91UsableCounters/W91SpendCounter를 보게 하면
    ///     이전 웨이브 [[S.H.I.E.L.D.]] 서포트도 다목적 카운터로 활성화할 수 있다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 아이덴티티 판정

        public bool W91IsMaria(PlayerState p)
        {
            return p != null && p.HeroDef != null && p.HeroDef.Code == "50001a";
        }

        public bool W91IsNick(PlayerState p)
        {
            return p != null && p.HeroDef != null && p.HeroDef.Code == "50034a";
        }

        public PlayerState W91MariaPlayer()
        {
            return Players.FirstOrDefault(p => p != null && !p.Defeated && W91IsMaria(p));
        }

        public PlayerState W91NickPlayer()
        {
            return Players.FirstOrDefault(p => p != null && !p.Defeated && W91IsNick(p));
        }

        /// <summary>50034b 셋업 — 슈트 형태 업그레이드를 돌격 면으로 플레이 영역에 놓는다.</summary>
        public void W91HeroSetup(PlayerState player)
        {
            if (!W91IsNick(player)) return;
            if (player.Play.Any(c => c.Def != null && (c.Def.Code == "50035a" || c.Def.Code == "50035b"))) return;
            Card suit = NewCard("50035a");
            suit.Owner = player;
            suit.Zone = Zone.Play;
            suit.Threat = 0;
            player.Play.Add(suit);
            Say("셋업: 슈트 형태 업그레이드를 돌격 면이 앞면이 되게 플레이 영역에 놓습니다.");
        }

        // ══════════════════════════════════════════════ 다목적 카운터

        /// <summary>
        /// 서포트 위에 놓인 다목적 카운터 수. 인쇄 카운터(Card.Counters)와 분리해 센다 —
        /// "다목적 카운터 1개를 제거/옮긴다"는 인쇄 카운터를 건드리지 않기 때문이다.
        /// 활성화 비용으로 카운터를 제거할 때는 어느 쪽이든 쓸 수 있다(W91SpendCounter).
        /// </summary>
        public readonly Dictionary<Card, int> W91AllPurpose = new Dictionary<Card, int>();

        public int W91AllPurposeCount(Card support)
        {
            int n;
            return support != null && W91AllPurpose.TryGetValue(support, out n) ? n : 0;
        }

        /// <summary>이 서포트에서 활성화 비용으로 제거할 수 있는 카운터 총수(인쇄+다목적).</summary>
        public int W91UsableCounters(Card support)
        {
            if (support == null) return 0;
            return support.Counters + W91AllPurposeCount(support);
        }

        /// <summary>
        /// 활성화 비용으로 카운터 1개를 제거한다. 인쇄 카운터를 먼저 쓰고 다목적 카운터를
        /// 남기는 쪽으로 근사한다(옮길 수 있는 쪽이 더 유연하므로). 제거했으면 true.
        /// </summary>
        public bool W91SpendCounter(Card support)
        {
            if (support == null) return false;
            if (support.Counters > 0) { support.Counters--; return true; }
            int n = W91AllPurposeCount(support);
            if (n <= 0) return false;
            W91AllPurpose[support] = n - 1;
            return true;
        }

        public void W91PlaceAllPurpose(Card support, int count, string source)
        {
            if (support == null || count <= 0) return;
            W91AllPurpose[support] = W91AllPurposeCount(support) + count;
            Say($"{source}: {support.Name}에 다목적 카운터 {count}개를 놓습니다. (다목적 {W91AllPurposeCount(support)}개)");
            Ui.Refresh();
        }

        /// <summary>다목적 카운터만 제거한다(인쇄 카운터는 건드리지 않음). 실제 제거 수 반환.</summary>
        public int W91RemoveAllPurpose(Card support, int count)
        {
            int have = W91AllPurposeCount(support);
            int removed = Math.Min(have, Math.Max(0, count));
            if (removed > 0) W91AllPurpose[support] = have - removed;
            return removed;
        }

        /// <summary>플레이어 한 명이 조종하는 [[S.H.I.E.L.D.]] 서포트.</summary>
        public List<Card> W91ShieldSupports(PlayerState p)
        {
            if (p == null) return new List<Card>();
            return p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Support &&
                                     HasTrait(c, "S.H.I.E.L.D.")).ToList();
        }

        /// <summary>모든 플레이어의 서포트(조종자 무관 — "서포트 하나"로 적힌 효과용).</summary>
        public List<Card> W91AllSupports()
        {
            var list = new List<Card>();
            foreach (PlayerState p in Players)
                if (p != null) list.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Support));
            return list;
        }

        /// <summary>다목적 카운터를 놓을 [[S.H.I.E.L.D.]] 서포트를 고르게 한다(선택 반응 창).</summary>
        public Card W91PickShieldSupport(string title, PlayerState controller)
        {
            var cands = controller != null ? W91ShieldSupports(controller)
                        : W91AllSupports().Where(c => HasTrait(c, "S.H.I.E.L.D.")).ToList();
            if (cands.Count == 0) return null;
            return cands.Count == 1 ? cands[0] : PickCharacter(title, cands);
        }

        /// <summary>다목적 카운터 1개를 놓는 선택 반응(닉 퓨리 동료 50002 등).</summary>
        public void W91OfferPlaceAllPurpose(PlayerState owner, string title, string source)
        {
            if (owner == null || GameEnded) return;
            var cands = W91AllSupports().Where(c => HasTrait(c, "S.H.I.E.L.D.")).ToList();
            if (cands.Count == 0) return;
            using (As(owner))
            {
                var p = new ChoicePrompt
                {
                    Title = title,
                    Message = "[[S.H.I.E.L.D.]] 서포트 하나에 다목적 카운터 1개를 놓으시겠습니까?",
                    CancelLabel = "놓지 않음"
                };
                p.Add("다목적 카운터 놓기", owner.Identity, "반응");
                if (Choose(p) != 0) return;
                Card target = cands.Count == 1 ? cands[0]
                    : PickCharacter(title + " — 다목적 카운터를 놓을 서포트", cands);
                if (target != null) W91PlaceAllPurpose(target, 1, source);
            }
        }

        // ══════════════════════════════════════════════ 마리아 힐 특성 부여

        /// <summary>50001a — 마리아 힐(히어로 형태)이 조종하는 각 동료는 [[S.H.I.E.L.D.]] 특성을 얻는다.</summary>
        public void W91RefreshMariaTraits()
        {
            foreach (PlayerState pl in PlayersInPlayerOrder())
            {
                if (pl == null || pl.Defeated || !W91IsMaria(pl) || pl.Form != Form.Hero) continue;
                if (pl.Identity != null && IsTextBlanked(pl.Identity)) continue;
                foreach (Card c in pl.Play.Where(x => x.Def != null && x.Def.Kind == CardType.Ally))
                    if (!c.GrantedTraits.Contains("S.H.I.E.L.D.")) c.GrantedTraits.Add("S.H.I.E.L.D.");
            }
        }

        // ══════════════════════════════════════════════ 슈트 형태(50035a/b)

        public Card W91SuitOf(PlayerState p)
        {
            if (p == null) return null;
            return p.Play.FirstOrDefault(c => c.Def != null &&
                (c.Def.Code == "50035a" || c.Def.Code == "50035b"));
        }

        public bool W91InAssault(PlayerState p)
        {
            Card suit = W91SuitOf(p);
            return suit != null && suit.Def.Code == "50035a";
        }

        public bool W91InStealth(PlayerState p)
        {
            Card suit = W91SuitOf(p);
            return suit != null && suit.Def.Code == "50035b";
        }

        /// <summary>슈트 형태를 바꾼다. 위협 토큰은 카드에 그대로 남는다.</summary>
        public void W91ChangeSuit(PlayerState p, bool toAssault, string source)
        {
            Card suit = W91SuitOf(p);
            if (suit == null) return;
            string want = toAssault ? "50035a" : "50035b";
            if (suit.Def.Code == want) return;
            suit.Def = CardDatabase.Get(want);
            Say($"{source}: {(toAssault ? "돌격" : "은신")} 슈트 형태로 바꿉니다. (슈트 위협 {suit.Threat})");
            Ui.Refresh();
        }

        public void W91PlaceSuitThreat(PlayerState p, int amount, string source)
        {
            Card suit = W91SuitOf(p);
            if (suit == null || amount <= 0) return;
            suit.Threat += amount;
            Say($"{source}: 슈트 형태 업그레이드에 위협 {Josa.Eul(amount)} 놓습니다. (총 {suit.Threat})");
            Ui.Refresh();
        }

        /// <summary>슈트에서 위협을 제거한다. 실제 제거 수 반환.</summary>
        public int W91RemoveSuitThreat(PlayerState p, int amount)
        {
            Card suit = W91SuitOf(p);
            if (suit == null || amount <= 0) return 0;
            int removed = Math.Min(suit.Threat, amount);
            suit.Threat -= removed;
            return removed;
        }

        // ══════════════════════════════════════════════ 아이덴티티 행동

        /// <summary>라운드당 1회 재배치를 쓴 라운드(플레이어별).</summary>
        public readonly Dictionary<PlayerState, int> W91ReassignmentRound = new Dictionary<PlayerState, int>();

        /// <summary>마리아 힐 히어로 행동 — 재배치. 처리했으면 true.</summary>
        public bool W91HeroSpecial()
        {
            if (!W91IsMaria(Active)) return false;
            if (Form != Form.Hero) { Say("재배치는 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (Identity != null && IsTextBlanked(Identity)) { Say(TextBlankBlock(Identity)); Ui.Sound(SoundKind.Deny); return true; }
            int usedRound;
            if (W91ReassignmentRound.TryGetValue(Active, out usedRound) && usedRound == Round)
            {
                Say("재배치는 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // 구간48 P1 — 원문에 "you control"이 없어 모든 플레이어의 [[S.H.I.E.L.D.]] 서포트 사이에서 옮긴다.
            var allShield = W91AllSupports().Where(c => HasTrait(c, "S.H.I.E.L.D.")).ToList();
            var from = allShield.Where(c => W91AllPurposeCount(c) > 0).ToList();
            var to = allShield;
            if (from.Count == 0 || to.Count < 2)
            {
                Say("재배치: 다목적 카운터가 있는 [[S.H.I.E.L.D.]] 서포트와 옮길 다른 서포트가 필요합니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Card src = from.Count == 1 ? from[0] : PickCharacter("재배치 — 다목적 카운터를 옮길 서포트", from);
            if (src == null) return true;
            var dests = to.Where(c => c != src).ToList();
            Card dst = dests.Count == 1 ? dests[0] : PickCharacter("재배치 — 다목적 카운터를 받을 서포트", dests);
            if (dst == null) return true;
            W91RemoveAllPurpose(src, 1);
            W91AllPurpose[dst] = W91AllPurposeCount(dst) + 1;
            W91ReassignmentRound[Active] = Round;
            Say($"재배치: {src.Name}에서 {Josa.Euro(dst.Name)} 다목적 카운터 1개를 옮깁니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>마리아 힐 일상 행동(소진→[[S.H.I.E.L.D.]] 서포트 탐색) · 닉 퓨리 잠입. 처리했으면 true.</summary>
        public bool W91AlterEgoSpecial()
        {
            if (W91IsMaria(Active))
            {
                if (Form != Form.AlterEgo) { Say("마리아 힐의 일상 행동은 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (Identity != null && IsTextBlanked(Identity)) { Say(TextBlankBlock(Identity)); Ui.Sound(SoundKind.Deny); return true; }
                if (Identity.Exhausted) { Say("마리아 힐이 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return true; }
                var cands = Deck.Where(c => c.Def != null && c.Def.Kind == CardType.Support &&
                                            HasTrait(c, "S.H.I.E.L.D.")).ToList();
                Identity.Exhausted = true;
                if (cands.Count == 0)
                {
                    Shuffle(Deck);
                    Say("마리아 힐: 덱에 [[S.H.I.E.L.D.]] 서포트가 없습니다. (소진 비용은 지불됨)");
                    Ui.Refresh();
                    return true;
                }
                Card pick = cands.Count == 1 ? cands[0]
                    : PickCharacter("마리아 힐 — 손에 넣을 [[S.H.I.E.L.D.]] 서포트", cands);
                if (pick != null)
                {
                    Deck.Remove(pick);
                    ResetCard(pick);
                    pick.Zone = Zone.Hand;
                    EnterHand(Active, pick);
                    Say($"마리아 힐: {Josa.QEul(pick.Name)} 찾아 손에 넣습니다.");
                }
                Shuffle(Deck);
                Ui.Refresh();
                return true;
            }
            if (W91IsNick(Active))
            {
                if (Form != Form.AlterEgo) { Say("잠입은 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (Identity != null && IsTextBlanked(Identity)) { Say(TextBlankBlock(Identity)); Ui.Sound(SoundKind.Deny); return true; }
                if (W91InStealth(Active)) { Say("이미 은신 슈트 형태입니다."); Ui.Sound(SoundKind.Deny); return true; }
                W91ChangeSuit(Active, false, "잠입");
                return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════ 닉 퓨리 공격/저지 훅

        /// <summary>
        /// 닉 퓨리가 공격할 때 — 위장 해제(강제 난입: 돌격으로 전환) 뒤
        /// 돌격 난입(슈트 위협 최대 3 제거 → 그만큼 피해 +)을 제시하고 추가 피해를 돌려준다.
        /// 기본 공격과 [[공격]] 이벤트 모두에서 부른다.
        /// </summary>
        public int W91BeforeNickAttack(PlayerState p)
        {
            if (p == null || !W91IsNick(p) || GameEnded) return 0;
            if (p.Form != Form.Hero || p.Identity == null || IsTextBlanked(p.Identity)) return 0;
            W91ChangeSuit(p, true, "위장 해제");
            Card suit = W91SuitOf(p);
            if (suit == null || IsTextBlanked(suit) || suit.Threat <= 0) return 0;
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "돌격",
                    Message = $"슈트 형태에서 위협을 최대 3까지 제거해 이번 공격의 피해를 그만큼 늘리시겠습니까? (현재 슈트 위협 {suit.Threat})",
                    PreviewCode = "50035a",
                    CancelLabel = "제거하지 않음"
                };
                for (int n = 1; n <= Math.Min(3, suit.Threat); n++)
                    prompt.Add($"위협 {n} 제거 → 피해 +{n}", n, "난입");
                int i = Choose(prompt);
                if (i < 0 || i >= prompt.Options.Count) return 0;
                int removed = W91RemoveSuitThreat(p, (int)prompt.Options[i].Tag);
                Say($"돌격: 슈트 위협 {Josa.Eul(removed)} 제거해 이번 공격 피해 +{removed}");
                Ui.Refresh();
                return removed;
            }
        }

        /// <summary>히어로 기본 공격 훅 — 활성 플레이어가 닉 퓨리면 위장 해제+돌격.</summary>
        public int W91BeforeHeroAttack(Card target)
        {
            return W91BeforeNickAttack(Active);
        }

        /// <summary>[[공격]] 이벤트 훅 — 닉 퓨리의 공격 이벤트면 위장 해제+돌격 추가 피해.</summary>
        public int W91AttackEventBonus;
        public int W91BeforeAttackEvent(Card card)
        {
            W91AttackEventBonus = 0;
            if (card == null || card.Def == null || !HasTrait(card, "Attack")) return 0;
            W91AttackEventBonus = W91BeforeNickAttack(Active);
            return W91AttackEventBonus;
        }

        /// <summary>닉 퓨리 기본 저지 뒤 — 정보 수집 반응(슈트에 위협 1).</summary>
        public void W91AfterHeroBasicThwart()
        {
            PlayerState p = Active;
            if (p == null || !W91IsNick(p) || GameEnded) return;
            if (p.Form != Form.Hero || p.Identity == null || IsTextBlanked(p.Identity)) return;
            if (W91SuitOf(p) == null) return;
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "정보 수집",
                    Message = "기본 저지를 했습니다. 슈트 형태 업그레이드에 위협 1을 놓으시겠습니까?",
                    PreviewCode = "50034a",
                    CancelLabel = "놓지 않음"
                };
                prompt.Add("위협 1 놓기", p.Identity, "반응");
                if (Choose(prompt) != 0) return;
                W91PlaceSuitThreat(p, 1, "정보 수집");
            }
        }

        // ══════════════════════════════════════════════ 은신 슈트(50035b)

        /// <summary>
        /// 은신 강제 난입 — 적이 닉 퓨리(히어로 형태)를 공격하려 하면 대신 암약한다.
        /// 암약으로 바꿨으면 true(호출 쪽은 공격 활성화를 암약 활성화로 대체한다).
        /// 위협 1개는 메인 음모 대신 슈트에 놓인다(W91StealthThreatRedirect가 조정).
        /// </summary>
        public Card W91StealthSchemeAttacker;
        public bool W91StealthSchemesInstead(Card attacker)
        {
            W91StealthSchemeAttacker = null;
            if (attacker == null || GameEnded) return false;
            PlayerState nick = W91NickPlayer();
            if (nick == null || nick.Form != Form.Hero || nick.Identity == null) return false;
            if (!W91InStealth(nick)) return false;
            Card suit = W91SuitOf(nick);
            if (suit == null || IsTextBlanked(suit)) return false;
            // 공격 대상이 닉 퓨리 본인일 때만(동료 방어 등으로 대상이 바뀐 뒤에는 아님).
            PlayerState engaged = attacker.EngagedWith ?? Active;
            if (engaged != nick && Active != nick) return false;
            W91StealthSchemeAttacker = attacker;
            Say($"은신: {Josa.Iga(attacker.Name)} 닉 퓨리를 공격하는 대신 암약합니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 은신으로 바뀐 암약의 위협 배치 조정 — 슈트 위협이 5 이하이면 1개를 슈트로 돌리고
        /// 메인 음모에 놓을 양을 돌려준다. 해당 없으면 원래 양 그대로.
        /// </summary>
        public int W91StealthThreatRedirect(Card attacker, int amount)
        {
            if (attacker == null || attacker != W91StealthSchemeAttacker || amount <= 0) return amount;
            W91StealthSchemeAttacker = null;
            PlayerState nick = W91NickPlayer();
            Card suit = W91SuitOf(nick);
            if (suit == null || suit.Threat > 5) return amount;
            suit.Threat += 1;
            Say($"은신: 활성화 위협 1개를 메인 음모 대신 슈트 형태에 놓습니다. (슈트 위협 {suit.Threat})");
            Ui.Refresh();
            return amount - 1;
        }

        // ══════════════════════════════════════════════ 동료 기본 능력 뒤 반응

        /// <summary>
        /// 동료 기본 공격/저지 뒤 — 닉 퓨리 동료(50002) 다목적 카운터 ·
        /// 멜린다 메이(50023) 조우 덱 맨 위 확인. 보복으로 쓰러져도 반응은 해결한다
        /// (사용자 결정 2026-12-12 — 격파된 동료의 "공격한 뒤" 능력 발동).
        /// </summary>
        public void W91AfterAllyBasicPower(Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded) return;
            PlayerState owner = ally.Owner ?? ControllerOf(ally) ?? Active;
            if (ally.Def.Code == "50002" && !IsTextBlanked(ally))
                W91OfferPlaceAllPurpose(owner, "닉 퓨리", "닉 퓨리");
            if (ally.Def.Code == "50023" && !IsTextBlanked(ally))
            {
                using (As(owner))
                {
                    // 정리1C 근사16 — 보기(look)는 덱이 비어도 재섞어 보지 않는다.
                    if (EncounterDeck.Count == 0) return;
                    Card top = EncounterDeck[0];
                    var p = new ChoicePrompt
                    {
                        Title = "멜린다 메이",
                        Message = $"조우 덱 맨 위 카드는 '{top.Name}'입니다. 버리시겠습니까?",
                        PreviewCode = "50023",
                        CancelLabel = "버리지 않음"
                    };
                    p.Add("맨 위 카드 버리기", ally, "반응");
                    if (Choose(p) != 0) return;
                    EncounterDeck.RemoveAt(0);
                    ToEncounterDiscard(top);
                    Say($"멜린다 메이: 조우 덱 맨 위 {Josa.QEul(top.Name)} 버립니다.");
                    Ui.Refresh();
                }
            }
        }

        /// <summary>
        /// 마리아 힐 동료(50036) 저지 난입 — 제거한 위협을 슈트에 놓을지 묻고,
        /// 놓기로 했으면 슈트에 위협을 더한 뒤 true(호출 쪽은 음모 위협 제거를 그대로 수행).
        /// </summary>
        public bool W91AllyThwartThreatToSuit(Card ally, Card scheme, int removed)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "50036" || removed <= 0) return false;
            if (IsTextBlanked(ally) || GameEnded) return false;
            PlayerState owner = ally.Owner ?? ControllerOf(ally) ?? Active;
            if (W91SuitOf(owner) == null) return false;
            using (As(owner))
            {
                var p = new ChoicePrompt
                {
                    Title = "마리아 힐",
                    Message = $"제거한 위협 {Josa.Eul(removed)} 슈트 형태 업그레이드에 놓으시겠습니까?",
                    PreviewCode = "50036",
                    CancelLabel = "놓지 않음"
                };
                p.Add("슈트에 위협 놓기", ally, "난입");
                if (Choose(p) != 0) return false;
                W91PlaceSuitThreat(owner, removed, "마리아 힐");
                return true;
            }
        }

        /// <summary>그랜트 워드(50022)는 방어할 수 없다.</summary>
        public bool W91CannotDefend(Card ally)
        {
            return ally != null && ally.Def != null && ally.Def.Code == "50022" && !IsTextBlanked(ally);
        }

        // ══════════════════════════════════════════════ 자원(50008 · 50044 · 50055)

        /// <summary>
        /// 자원 생성 옵션 — 지원 인력(50008, [[S.H.I.E.L.D.]] 아이덴티티 전용 [wild]) ·
        /// 퓨리의 시계(50044, 슈트 위협 최대 2 제거 → 그만큼 [mental]) ·
        /// 젬마 시먼스(50055, [[테크]] 전용 [mental]).
        /// </summary>
        public void W91AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (opts == null || GameEnded) return;
            // 50008 지원 인력
            if (Identity != null && HasTrait(Identity, "S.H.I.E.L.D."))
            {
                Card staff = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50008" &&
                                                      !c.Exhausted && !IsTextBlanked(c) &&
                                                      W91UsableCounters(c) > 0);
                if (staff != null)
                    opts.Add(new ResourceOption
                    {
                        Id = "w91staff:" + staff.Uid,
                        Label = "지원 인력 ([wild] 1 · 인력 카운터 제거)",
                        Type = "wild", Value = 1, Card = staff, Source = "w91staff"
                    });
            }
            // 50044 퓨리의 시계 — 슈트 위협 1개당 [mental] 1, 최대 2.
            // 구간48 A2 — "up to 2"라 제거량은 결제 확정 뒤 창에서 고른다
            // (W91ResourceUsed). 옵션 값은 최대치로 두되, 1개만 제거하는 선택은
            // 지불 총액이 비용을 여전히 채울 때만 제시한다.
            Card watch = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50044" &&
                                                  !c.Exhausted && !IsTextBlanked(c));
            Card suit = W91SuitOf(Active);
            if (watch != null && suit != null && suit.Threat > 0)
            {
                int value = Math.Min(2, suit.Threat);
                opts.Add(new ResourceOption
                {
                    Id = "w91watch:" + watch.Uid,
                    Label = value > 1
                        ? "퓨리의 시계 ([mental] 최대 2 · 슈트 위협 최대 2 제거)"
                        : "퓨리의 시계 ([mental] 1 · 슈트 위협 1 제거)",
                    Type = "mental", Value = value, Card = watch, Source = "w91watch"
                });
            }
            // 50014 조직 지원 — 소비 난입: 아이덴티티와 특성을 공유하는 동료/서포트를
            // 최대 3장까지 골라 소진하고 그 인쇄 자원을 종류 그대로 생성한다.
            // 구간48 A1 — 후보마다 별도 옵션으로 제시해 어느 카드를 몇 장 소진할지와
            // 자원 종류를 플레이어가 고르게 한다. 조직 지원 본체([mental] 1)를 함께
            // 내야 하고 소진은 3장까지라는 제한은 W91OrgSelectionValid로 결제 확정
            // 단계(PC·모바일·자동 지불·PaymentMeets)에서 검사한다.
            bool hasOrg = opts.Any(o => o.Source == "hand" && o.Card != null &&
                                        o.Card.Def != null && o.Card.Def.Code == "50014");
            if (hasOrg)
            {
                foreach (ResourceOption o in opts)
                    if (o.Source == "hand" && o.Card != null && o.Card.Def != null &&
                        o.Card.Def.Code == "50014")
                        o.Label = "조직 지원 ([mental] 1)";
                foreach (Card cand in W91OrgCandidates())
                {
                    var byType = new Dictionary<string, int>();
                    foreach (string r in cand.Def.Res)
                    {
                        if (!byType.ContainsKey(r)) byType[r] = 0;
                        byType[r]++;
                    }
                    foreach (KeyValuePair<string, int> kv in byType)
                        opts.Add(new ResourceOption
                        {
                            Id = "w91org:" + cand.Uid + ":" + kv.Key,
                            Label = $"조직 지원 — {cand.Name} 소진 ({CardText.IconsKo(kv.Key, kv.Value)})",
                            Type = kv.Key, Value = kv.Value, Card = cand, Source = "w91org"
                        });
                }
            }
            // 50055 젬마 시먼스 — [[테크]] 카드 전용
            if (playing != null && playing.Def != null && HasTrait(playing, "Tech"))
            {
                Card jemma = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50055" &&
                                                      !c.Exhausted && !IsTextBlanked(c));
                if (jemma != null)
                    opts.Add(new ResourceOption
                    {
                        Id = "w91jemma:" + jemma.Uid,
                        Label = "젬마 시먼스 ([mental] 1 · [[테크]] 전용)",
                        Type = "mental", Value = 1, Card = jemma, Source = "w91jemma"
                    });
            }
        }

        /// <summary>
        /// 구간48 A1 — 조직 지원 소진 선택이 유효한가. 소진 옵션(w91org)이 있으면
        /// 조직 지원 본체(50014)를 함께 내야 하고, 소진하는 카드는 서로 다른
        /// 최대 3장까지다(같은 카드의 자원 종류별 옵션은 1장으로 센다).
        /// </summary>
        public static bool W91OrgSelectionValid(List<ResourceOption> used)
        {
            if (used == null) return true;
            var orgCards = new HashSet<Card>();
            foreach (ResourceOption o in used)
                if (o != null && o.Source == "w91org" && o.Card != null) orgCards.Add(o.Card);
            if (orgCards.Count == 0) return true;
            if (orgCards.Count > 3) return false;
            return used.Any(o => o != null && o.Source == "hand" && o.Card != null &&
                                 o.Card.Def != null && o.Card.Def.Code == "50014");
        }

        /// <summary>
        /// 항목18 — 결제 창에서 조직 지원 소진 후보를 지금 고를 수 있는가.
        /// 본체(50014)를 먼저 골라야 후보가 선택 가능해지고, 서로 다른 후보는
        /// 최대 3장까지다. PC·모바일 결제 창이 후보 강조·클릭 가능 여부를 이
        /// 판정과 일치시켜, 합계만 차 보이고 확정은 안 되는 상태를 막는다.
        /// 이미 고른 후보는 해제할 수 있게 항상 true다.
        /// </summary>
        public static bool W91OrgOptionSelectable(List<ResourceOption> selected, ResourceOption candidate)
        {
            if (candidate == null || candidate.Source != "w91org") return true;
            if (selected == null) return false;
            if (selected.Any(o => o != null && o.Source == "w91org" && o.Card == candidate.Card))
                return true;
            bool body = selected.Any(o => o != null && o.Source == "hand" && o.Card != null &&
                                          o.Card.Def != null && o.Card.Def.Code == "50014");
            if (!body) return false;
            var orgCards = new HashSet<Card>();
            foreach (ResourceOption o in selected)
                if (o != null && o.Source == "w91org" && o.Card != null) orgCards.Add(o.Card);
            return orgCards.Count < 3;
        }

        public void W91ResourceUsed(Card c, string source)
        {
            W91ResourceUsed(c, source, null, 0);
        }

        /// <summary>결제 확정 뒤 자원 비용을 실제로 낸다. pay·cost는 퓨리의 시계
        /// "up to 2" 선택지(1개만 제거해도 비용이 채워지는지) 판정에 쓴다.</summary>
        public void W91ResourceUsed(Card c, string source, PaymentResult pay, int cost)
        {
            if (c == null) return;
            if (source == "w91staff")
            {
                c.Exhausted = true;
                W91SpendCounter(c);
                Say("지원 인력: 소진하고 카운터 1개를 제거해 [wild] 자원 1개를 생성합니다.");
                if (W91UsableCounters(c) <= 0) { DiscardPlayerCard(c); Say("지원 인력: 카운터를 모두 써서 버립니다."); }
            }
            else if (source == "w91watch")
            {
                c.Exhausted = true;
                Card suit = W91SuitOf(Active);
                int have = suit != null ? suit.Threat : 0;
                int remove = Math.Min(2, have);
                // 구간48 A2 — 위협 2개 중 1개만 제거해 [mental] 1만 생성하는 선택.
                // 지불 총액에서 1을 빼도 비용을 채울 때만 제시한다(모자라면 2개 강제).
                if (remove == 2 && pay != null && pay.Total - 1 >= cost)
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "퓨리의 시계",
                        Message = "슈트 위협을 몇 개 제거해 [mental] 자원을 생성하시겠습니까?",
                        PreviewCode = "50044",
                        Cancelable = false
                    };
                    prompt.Add("위협 2 제거 → [mental] 2", 2, "자원");
                    prompt.Add("위협 1 제거 → [mental] 1", 1, "자원");
                    int i = Choose(prompt);
                    if (i >= 0 && i < prompt.Options.Count) remove = (int)prompt.Options[i].Tag;
                }
                int removed = W91RemoveSuitThreat(Active, remove);
                Say($"퓨리의 시계: 소진하고 슈트 위협 {Josa.Eul(removed)} 제거해 [mental] 자원 {removed}개를 생성합니다.");
            }
            else if (source == "w91org")
            {
                // 구간48 A1 — 옵션의 카드가 곧 소진 대상이다(종류별 옵션이 겹치면
                // 이미 소진된 상태라 로그만 중복되지 않게 한 번만 찍는다).
                if (!c.Exhausted)
                {
                    c.Exhausted = true;
                    Say($"조직 지원: {Josa.Eul(c.Name)} 소진해 인쇄 자원을 생성합니다.");
                }
            }
            else if (source == "w91jemma")
            {
                c.Exhausted = true;
                Say("젬마 시먼스: 소진해 [mental] 자원 1개를 생성합니다.");
            }
            else return;
            Ui.Refresh();
        }

        /// <summary>조직 지원(50014)으로 소진할 후보 전부 — 아이덴티티와 특성 공유.
        /// 최대 3장 제한은 선택 검증(W91OrgSelectionValid)이 맡는다.</summary>
        public List<Card> W91OrgCandidates()
        {
            if (Identity == null) return new List<Card>();
            var identityTraits = GetTraits(Identity);
            return Play.Where(c => c.Def != null && !c.Exhausted &&
                                   (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Support) &&
                                   c.Def.Res != null && c.Def.Res.Count > 0 &&
                                   GetTraits(c).Any(t => identityTraits.Contains(t)))
                       .ToList();
        }

        /// <summary>젬마 시먼스(50055)·레오 피츠(50056) — [[S.H.I.E.L.D.]] 아이덴티티면 비용 -2.</summary>
        public int W91CostReduction(CardDef def)
        {
            if (def == null || (def.Code != "50055" && def.Code != "50056")) return 0;
            return Identity != null && HasTrait(Identity, "S.H.I.E.L.D.") ? 2 : 0;
        }

        // ══════════════════════════════════════════════ 카드 플레이 뒤 반응

        /// <summary>
        /// 카드 플레이 뒤 — 특별 예산(50007: [[S.H.I.E.L.D.]] 서포트 비용으로 소비했으면
        /// 그 서포트에 다목적 카운터 1) · 조직 지원(50014)은 결제 시점 난입이라 별도 훅.
        /// 스카이 디스트로이어(50057)는 정리2 묶음1 A7에서 27055와 공용인
        /// SmAfterCardPlayed로 옮겼다(이중 제시 방지).
        /// </summary>
        public void W91AfterCardPlayed(Card card, PaymentResult pay)
        {
            if (card == null || card.Def == null || GameEnded) return;
            // 50007 특별 예산
            if (pay != null && card.Def.Kind == CardType.Support && HasTrait(card, "S.H.I.E.L.D.") &&
                pay.Used.Any(o => o.Card != null && o.Card.Def != null && o.Card.Def.Code == "50007"))
            {
                W91PlaceAllPurpose(card, 1, "특별 예산");
            }
        }

        // ══════════════════════════════════════════════ 준비 카드 공통

        /// <summary>
        /// [[준비]] 카드를 버리고 해결한 뒤 — 비밀 요원(50046: 음모 위협 1을 슈트로 이동) ·
        /// 마스터 플랜(50058: 그 카드를 손으로 반환). 구간48 E5부터 공용 훅
        /// AfterPreparationTriggered에서 불러 이전 웨이브 [[준비]] 카드도 발동한다.
        /// </summary>
        public void W91AfterPreparationResolved(Card prep, PlayerState owner)
        {
            if (prep == null || owner == null || GameEnded) return;
            // 50046 비밀 요원 (히어로 반응)
            Card agent = owner.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50046" && !IsTextBlanked(c));
            if (agent != null && owner.Form == Form.Hero && W91SuitOf(owner) != null)
            {
                var schemes = new List<Card>();
                if (MainScheme != null && SchemeThreatOf(MainScheme) > 0) schemes.Add(MainScheme);
                schemes.AddRange(VisibleSideSchemes().Where(s => SchemeThreatOf(s) > 0)); // 구간11 재검수 B: 3B 중복 제외
                if (schemes.Count > 0)
                {
                    using (As(owner))
                    {
                        var p = new ChoicePrompt
                        {
                            Title = "비밀 요원",
                            Message = "[[준비]] 카드의 능력을 해결했습니다. 음모 하나에서 위협 1을 슈트 형태 업그레이드로 옮기시겠습니까?",
                            PreviewCode = "50046",
                            CancelLabel = "옮기지 않음"
                        };
                        p.Add("위협 1 옮기기", agent, "히어로 반응");
                        if (Choose(p) == 0)
                        {
                            Card scheme = schemes.Count == 1 ? schemes[0]
                                : PickCharacter("비밀 요원 — 위협을 옮길 음모", schemes);
                            if (scheme != null)
                            {
                                RemoveThreat(scheme, 1, "비밀 요원");
                                W91PlaceSuitThreat(owner, 1, "비밀 요원");
                            }
                        }
                    }
                }
            }
            // 50058 마스터 플랜
            Card plan = owner.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50058" && !IsTextBlanked(c));
            if (plan != null && owner.Discard.Contains(prep))
            {
                using (As(owner))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "마스터 플랜",
                        Message = $"[[준비]] 카드 {Josa.QEul(prep.Name)} 버렸습니다. 마스터 플랜을 버려 그 카드를 손으로 되돌리시겠습니까?",
                        PreviewCode = "50058",
                        CancelLabel = "되돌리지 않음"
                    };
                    p.Add("마스터 플랜 버리고 반환", plan, "반응");
                    if (Choose(p) != 0) return;
                    DiscardPlayerCard(plan);
                    owner.Discard.Remove(prep);
                    ResetCard(prep);
                    prep.Zone = Zone.Hand;
                    EnterHand(owner, prep);
                    // 구간10 근사1 — 마스터 플랜 자체도 준비 카드라 해결 뒤 통지한다.
                    AfterPreparationTriggered(plan, owner);
                    Say($"마스터 플랜: {Josa.QEul(prep.Name)} 손으로 되돌립니다.");
                    Ui.Refresh();
                }
            }
        }

        /// <summary>[[준비]] 카드를 버리는 공통 마무리 — 버린 뒤 반응까지 처리한다.</summary>
        public void W91DiscardPreparation(Card prep, PlayerState owner)
        {
            if (prep == null) return;
            DiscardPlayerCard(prep);
            // 구간48 E5 — 비밀 요원·마스터 플랜은 AfterPreparationTriggered 공용 훅에서
            // 발동하므로 여기서 따로 부르면 이중 발동한다.
            // 구간10 근사1 — 웨이브9 준비 카드(50010·50042·50043·50045·50050·50051·50052)도
            // 위도우메이커·합성 슈트·화이트 위도우에게 통지한다.
            AfterPreparationTriggered(prep, owner ?? Active);
        }

        // ══════════════════════════════════════════════ 단계/라운드 종료

        /// <summary>단계 끝 — 슬링샷(50013) 손 반환 · 닉 퓨리 시니어는 라운드 끝(W91EndOfRound).</summary>
        public void W91EndOfPhase()
        {
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated).ToList())
            {
                foreach (Card c in p.Play.Where(x => x.Def != null && x.Def.Code == "50013" &&
                                                     W91SlingshotReturn.Contains(x)).ToList())
                {
                    W91SlingshotReturn.Remove(c);
                    if (AllyLeavesPlay(c, "손")) continue;
                    p.Play.Remove(c);
                    ResetCard(c);
                    c.Zone = Zone.Hand;
                    PlayerState owner = c.Owner ?? p;
                    EnterHand(owner, c);
                    Say("슬링샷: 단계가 끝나 손으로 돌아갑니다.");
                }
            }
            Ui.Refresh();
        }

        /// <summary>행동으로 들어와 단계 끝에 손으로 돌아갈 슬링샷.</summary>
        public readonly HashSet<Card> W91SlingshotReturn = new HashSet<Card>();

        /// <summary>플레이어 단계 종료 — 기자 회견(50029) 강제 반응.</summary>
        public void W91EndOfPlayerPhase()
        {
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated).ToList())
            {
                Card obl = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50029" && !IsTextBlanked(c));
                if (obl == null) continue;
                int removed = 0;
                foreach (Card support in p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Support).ToList())
                    removed += W91RemoveAllPurpose(support, 1);
                Say($"기자 회견: 플레이어 단계가 끝나 조종하는 각 서포트에서 다목적 카운터 1개를 제거합니다. (총 {removed}개)");
            }
            Ui.Refresh();
        }

        /// <summary>라운드 종료 — 닉 퓨리 시니어(50054) 버리기.</summary>
        public void W91EndOfRound()
        {
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated).ToList())
            {
                foreach (Card c in p.Play.Where(x => x.Def != null && x.Def.Code == "50054").ToList())
                {
                    if (AllyLeavesPlay(c, "버린 더미")) continue;
                    p.Play.Remove(c);
                    DiscardPlayerCard(c);
                    Say("닉 퓨리 시니어: 라운드가 끝나 버립니다.");
                }
            }
            Ui.Refresh();
        }
    }
}
