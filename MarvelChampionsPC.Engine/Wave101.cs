using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 10 구간 A — 시빌 워 영웅부(코드 56001~56058, 티그라·헐클링).
    /// 양면 아이덴티티 포함 60면이다(지시서의 "58면"은 코드 수 58개 기준).
    /// 카드별 효과는 Wave101Cards.cs, 등록은 Cards/Handlers/Wave101Handlers.cs.
    /// 데이터는 tools/wave10_56a_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    /// 번역명은 WAVE10_TRANSLATION_CONFIRMED.md 확정본, 수치는 MarvelCDB + 실물 이미지 대조.
    ///
    /// ── 공용 파일 훅 호출 지점 (중앙 병합 담당) ──
    ///  1. PlayerActions.cs HeroSpecial/AlterEgoSpecial:
    ///       if (W101HeroSpecial()) return; / if (W101AlterEgoSpecial()) return;
    ///     VillainPhase.cs 플레이어 단계 시작(W64PlayerPhaseBegin 옆): W101PlayerPhaseBegin();
    ///  2. Game.cs GuardMinionInPlay: 각 하수인 판정에 &amp;&amp; !W101LosesGuard(m) 추가
    ///     (Wave6.cs 경호 목록도 같은 조건). 티그라(56001a) 사냥당함(56007) 장착 하수인은 경호 상실.
    ///  3. PlayerActions.cs ComputeCost: c -= W101CostReduction(def);   // 이빨과 발톱(56008)
    ///     PlayBlockReason: W101PlayBlock(card) 를 다른 웨이브 PlayBlock 옆에 연결
    ///       (사냥당함 추가 비용 하수인 없음 / 옐로재킷 [[어벤져]] 없음 / 일격 필살 대상 없음 /
    ///        "덤벼!" 단계당 1장 / 방어·기본공격 난입 이벤트 직접 플레이 차단).
    ///     RequiresHero 목록: 56008 56009 56015 56016 56017 56037 56038 56039 56040 56047 56048 56049 56050
    ///     InterruptOnly 목록: 56017 56038 56047 56050
    ///     MaxPerPhase 목록(있으면): 56015 → "단계" (W101PlayBlock 이 자체로도 막는다)
    ///  4. PlayerActions.cs BuildPaymentOptions 끝: W101AddResourceOptions(opts, playing);
    ///     ApplyPayment 자원 사용: source "w101amulet"/"w101alien" → W101ResourceUsed(o.Card, o.Source);
    ///     자원 카드 소비 뒤(MtsAfterResourceSpent 호출 지점 옆): W101AfterResourceSpent(card);
    ///       (대담함 56018 · 보존 56051 — Mts.cs switch 에 코드를 추가하는 대신 이 훅 하나로 처리)
    ///  5. Players.cs HeroThw/HeroAtk/HeroDef_: v += G.W101HeroStatBonus(this, "thw"/"atk"/"def");
    ///       (형태 변환 업그레이드 56032~56035 · 공격 단련 56013 · 방어 훈련 56046)
    ///     Game.cs RecalcIdentity: hp += W101HeroHpBonus();   // 단련 2종 체력 +3
    ///     Players.cs HeroRetaliate: + G.W101HeroRetaliateBonus();  // 중장갑 형태 · 양날의 검
    ///     Game.cs RetaliateOf: v += W101RetaliateBonus(c);
    ///     Game.cs RefreshGrantedTraitsCore: W101RefreshTraits();  // 날개 형태 [[비행]]
    ///     Game.cs TraitNameKo: Shapeshift→형태 변환 · Skrull→스크럴 · Police→경찰
    ///  6. PlayerActions.cs 히어로 기본 공격 수치 확정 지점(W98OfferBasicAttackInterrupts 옆):
    ///       atkValue = W101OfferBasicAttackInterrupts(Identity, atkValue, ref wave3Overkill, ref wave3Piercing);
    ///       (날카로운 발톱 56005 · 거침없는 일격 56017)
    ///     동료 기본 공격: atk 계산 뒤 atk += W101IronLadBonus(ally, "atk");
    ///       타격 분기에서 Card w101Second = W101TwoGunSecondTarget(ally, target);
    ///       있으면 thorSweep 처럼 target 과 w101Second 각각에게 StrikeAndRetaliate (결과 피해는 1회).
    ///     동료 기본 저지: thw 계산 뒤 thw += W101IronLadBonus(ally, "thw");
    ///     히어로 기본 공격 뒤(W73AfterHeroBasicAttack 옆): W101AfterHeroBasicAttack(target);
    ///       // 더 후드의 망토(56026) 히어로 반응
    ///  7. PlayerActions.cs 카드 플레이 뒤(W91AfterCardPlayed 옆):
    ///       W101AfterCardPlayed(card, pay, controller);
    ///       (사냥당함 추가 비용 해결·장착 / 형태 변환 강제 반응 / 이벤트 뒤 형태 반응)
    ///     형태 변환 업그레이드가 효과로 플레이 영역에 들어오는 경로(W71PutCardIntoPlay 등)에서도
    ///       W101OnShapeshiftEntered(card, controller) 를 부르면 강제 반응이 빠지지 않는다.
    ///  8. Encounter.cs PutMinion 교전 지정 뒤: W101OnMinionEngaged(c);
    ///       (항공 엄호 56012 반응 · 패트리어트 56041 강인함)
    ///     Game.cs DefeatMinion 장착물 정리 전(W81SuppressingFireOnMinionDefeat 옆):
    ///       W101OnMinionDefeated(minion);  // 사냥당함 준비 · 제압 사격 56014 치료
    ///       (Wave81.cs 제압 사격 코드에 56014 를 추가하는 대신 이 훅이 재판본을 맡는다)
    ///  9. Reactions.cs OfferAttackInterrupts / OfferIndirectDamagePrevention:
    ///       offers.AddRange(W101DamagePreventionOffers(box, Identity, attacker));
    ///       (고양이 같은 반사신경 56006 — "피해를 받으려 할 때"라 간접 피해 창에도 필요)
    ///       offers.AddRange(W101DefenseInterruptOffers(box, attacker));
    ///       (중장갑 방어 56038 · 양날의 검 56050 — 공격 피해 창에서 제시하는 근사, 아래 참고)
    ///     VillainPhase.cs 방어 선택 창: "하루 종일 할 수도 있어"(56047) 선택지 추가 —
    ///       bool canAllDay = W101CanOfferAllDay(src) &amp;&amp; !mustDefend &amp;&amp; !cannotDefend;
    ///       p.Add("\"하루 종일 할 수도 있어\" (소진 없이 방어)", "w101allday", null, canAllDay, ActiveIndex);
    ///       mode 처리: shieldmaiden 분기를 복사하되 방어 +2 없이,
    ///       결제는 W101UseAllDayDefense() (실패하면 mode="none" 폴백), LastDefender 판정 목록에
    ///       "w101allday" 추가. 교차 방어까지 허용하려면 crosshero 옆에 같은 선택지를 더한다(선택).
    ///     VillainPhase.cs AfterHeroDefended 말미: W101AfterHeroDefended(attacker);
    ///       // 엑셀시어 56045 반응
    ///     형태 변경 뒤 반응 지점(V192.cs 형태 변경 반응 큐 옆): W101AfterFormChanged(Active);
    ///       // 비밀 기지 56043 일상 반응
    /// 10. VillainPhase.cs 적 활성화: 공격하려 할 때 암약으로 바꾸는 분기
    ///       (W95InvisibilitySchemesInstead 옆): 모방 형태(56035)
    ///       if (heroForm &amp;&amp; !Villain.Stunned &amp;&amp; W101ImitationSchemesInstead(Villain, Active)) heroForm = false;
    ///       하수인: bool w101Imitation = !minion.Stunned &amp;&amp; W101ImitationSchemesInstead(minion, minion.EngagedWith);
    ///     하수인 공격력 보정: atk += W101MinionAtkBonus(minion);  // 슈퍼 스크럴 56055 강제 난입
    ///       (공격 선언 시점에 1회만 불러야 한다 — 덱 맨 위를 버리는 부수효과가 있다)
    ///     하수인 공격 뒤: W101AfterMinionAttack(minion, damagedCharacter);
    ///       // 더 후드 56024 · 직소 56028 강제 반응 (damagedCharacter 없으면 null)
    ///       // 구간55 A7 — 직접·간접 AttackPlayer 안 + MinionAttackCore 간접 경로.
    ///       // 패트리어트 56041 교전 반응은 EngagementHook이 맡는다.
    /// 11. Game.cs DealDamage 초입(강인함 처리 전):
    ///       if (W101CannotTakeDamage(target)) { Say(...); return 0; }
    ///       // 범죄 지하세계(56025): [[범죄자]] 하수인은 피해를 입을 수 없다
    ///     Encounter.cs TopDiscardCandidate 말미(W71AfterDiscardFromTop 옆):
    ///       W101AfterDiscardFromTop(card);  // 스크럴 비즈니스(56056) 아래에 뒷면으로
    /// 12. Encounter.cs ResolveObligation: if (W101ResolveObligation(c)) { Ui.Refresh(); return; }
    ///     Duo.cs AnyPlayerControlCodes: 56013 · 56046 추가 (아무 플레이어의 조종으로)
    ///     Cards/CardLookupTables.cs HostPicks: 56007 · 56014 (Minion) — 단, 사냥당함은
    ///       추가 비용으로 불러온 하수인에게 장착되므로 일반 장착 대상 선택을 타면 안 된다.
    ///       PlayCardCore 의 needsHost 판정에서 56007 을 제외하고 W101AfterCardPlayed 가 장착한다.
    /// 13. Core.cs PackOwner: "56" → "cw" (시빌 워 박스 — 티그라/헐클링/시나리오 공용)
    ///     Ui/Menu.cs 팩명 cw → 시빌 워 · Progress.cs 티그라/헐클링 해금(웨이브10 규칙은 중앙 결정)
    ///     Deck.cs 팀업 쌍은 없음(56030 위칸·56002 문 나이트는 팀업 카드가 아니다).
    /// 14. 조각 modules 의 tigra_nemesis/hulkling_nemesis 는 네메시스 세트 목록(참고용)이다.
    ///     실제 네메시스 구성은 카드 set 필드로 CardDatabase.NemesisSet 가 자동 수집하므로
    ///     선택형 모듈러(modules)에는 병합하지 말 것.
    ///
    /// ── 근사/확인 필요 ──
    ///  · 중장갑 방어(56038)·양날의 검(56050) — 구간55 P1 확정: 공격 피해 방지 창
    ///    (OfferAttackInterrupts, 방어 선언 전)에서 제시하는 것은 전 방어 라벨 카드의
    ///    엔진 관례이고 RRG p.15와도 맞는다(방어 라벨 뒤에도 Declare Defender 단계에서
    ///    방어자 선언 가능, DEF 감소 없음). 원문이 "적이 공격할 때"(attacks you 아님)라
    ///    동료가 직접 대상인 공격에서도 제시한다(공중 민첩성 42004 선례). 방어 라벨을
    ///    쓰면 방어자가 없던 공격에서는 아이덴티티가 방어한 것으로 기록되고
    ///    (MarkDefenseLabelDefended), 뒤에 동료가 방어자로 선언되면 그 동료가 방어자다
    ///    (RRG: 이미 방어자가 있으면 아이덴티티는 방어자가 아니다).
    ///  · 사냥당함(56007) 추가 비용은 구간55 A6에서 비용 시점으로 옮겼다
    ///    (W101PayHuntedAdditionalCost — 자원 비용 전에 하수인 탐색·교전 배치,
    ///    장착·기절은 플레이 뒤). 하수인이 없으면 PlayBlock 으로 막고,
    ///    하수인을 고르지 않으면 플레이가 취소돼 카드가 손에 남는다.
    ///  · 일격 필살(56016)의 "격파될 때 능력 무시"는 구간55 E4에서 공용 격파 경로의
    ///    무시 플래그(DefeatMinionIgnoringWhenDefeated)로 구현했다 — 하수인 본인의
    ///    "격파될 때" 능력만 무시하고 장착물·다른 카드의 격파 반응은 그대로다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 판정·공용

        public bool W101IsTigra(PlayerState p) =>
            p != null && p.HeroDef != null && p.HeroDef.Code == "56001a";

        public bool W101IsHulkling(PlayerState p) =>
            p != null && p.HeroDef != null && p.HeroDef.Code == "56029a";

        public PlayerState W101TigraPlayer() =>
            Players.FirstOrDefault(p => p != null && !p.Defeated && W101IsTigra(p));

        public PlayerState W101HulklingPlayer() =>
            Players.FirstOrDefault(p => p != null && !p.Defeated && W101IsHulkling(p));

        public static bool W101Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        /// <summary>그 플레이어와 교전 중인 하수인들.</summary>
        public List<Card> W101EngagedMinions(PlayerState p)
        {
            if (p == null) return new List<Card>();
            return Minions.Where(m => m != null && (m.EngagedWith == p ||
                (PlayerCount == 1 && m.EngagedWith == null))).ToList();
        }

        public int W101EngagedCount(PlayerState p) => W101EngagedMinions(p).Count;

        /// <summary>선택 반응 창 — 쓰면 true.</summary>
        public bool W101Ask(string title, string message, string code, string useLabel)
        {
            if (GameEnded) return false;
            var p = new ChoicePrompt
            {
                Title = title,
                Message = message,
                PreviewCode = code,
                CancelLabel = "넘어간다",
                Mode = ChoiceMode.Interrupt
            };
            p.Add(useLabel);
            return Choose(p) == 0;
        }

        /// <summary>조우 덱·버린 더미에서 하수인 1명을 찾아 교전 상태로 놓는다(찾지 못하면 null).
        /// <paramref name="forced"/>면 강제 반응 탐색이라 취소 누수에도 첫 후보를 고르고,
        /// 아니면(사냥당함 추가 비용) 고르지 않으면 null이라 플레이가 취소된다.</summary>
        public Card W101SearchEncounterMinion(PlayerState engaged, string source, bool optional,
            bool forced = false)
        {
            var cands = new List<Card>();
            cands.AddRange(EncounterDeck.Where(c => c != null && c.Def != null &&
                c.Def.Kind == CardType.Minion));
            cands.AddRange(EncounterDiscard.Where(c => c != null && c.Def != null &&
                c.Def.Kind == CardType.Minion));
            if (cands.Count == 0)
            {
                Say(source + ": 조우 덱과 버린 더미에 하수인이 없습니다.");
                return null;
            }
            Card pick;
            if (cands.Count == 1 && !optional) pick = cands[0];
            else if (!optional && forced)
            {
                // 2026-12-26 — 강제 탐색(문 나이트 강제 반응)은 취소 자체가 없다.
                // 앞 창을 답한 탭이 취소로 새어 들어와도 첫 후보를 골라
                // 강제 효과가 사라지지 않게 한다(PickSearchCandidate).
                pick = PickSearchCandidate(source + " — 교전 상태로 놓을 하수인", cands);
                if (pick == null) return null;
            }
            else
            {
                var p = new ChoicePrompt
                {
                    Title = source,
                    Message = "조우 덱과 버린 더미에서 하수인 1명을 찾아 교전 중인 상태로 놓습니다.",
                    CancelLabel = optional ? "찾지 않는다" : "취소",
                    Cancelable = optional
                };
                foreach (Card c in cands) p.Add(c.Name, c);
                int i = Choose(p);
                if (i < 0 || i >= p.Options.Count) return null;
                pick = (Card)p.Options[i].Tag;
            }
            EncounterDeck.Remove(pick);
            EncounterDiscard.Remove(pick);
            Shuffle(EncounterDeck);
            using (As(engaged ?? Active))
            {
                Say(source + ": " + Josa.Eul(pick.Name) + " 찾아 교전 중인 상태로 플레이 영역에 놓습니다.");
                PutMinion(pick, false);
            }
            return Minions.Contains(pick) ? pick : null;
        }

        /// <summary>덱·버린 더미에서 조건에 맞는 카드 1장을 찾아 손에 넣는다.</summary>
        public Card W101SearchToHand(PlayerState owner, Func<Card, bool> filter,
            string source, string previewCode, bool optional)
        {
            if (owner == null) return null;
            using (As(owner))
            {
                var cands = new List<Card>();
                cands.AddRange(Deck.Where(c => c != null && c.Def != null && filter(c)));
                cands.AddRange(Discard.Where(c => c != null && c.Def != null && filter(c)));
                if (cands.Count == 0)
                {
                    Say(source + ": 덱과 버린 더미에 찾을 카드가 없습니다.");
                    Shuffle(Deck);
                    return null;
                }
                Card pick;
                if (cands.Count == 1 && !optional) pick = cands[0];
                else if (!optional)
                {
                    // 2026-12-26 — 강제 탐색은 취소 누수에도 첫 후보를 고른다
                    // (형태 변환자·잠복 근무, 문 나이트와 같은 부류).
                    pick = PickSearchCandidate(source + " — 손에 넣을 카드", cands);
                    if (pick == null) { Shuffle(Deck); return null; }
                }
                else
                {
                    var p = new ChoicePrompt
                    {
                        Title = source,
                        Message = "덱과 버린 더미에서 카드 1장을 찾아 손에 넣습니다.",
                        PreviewCode = previewCode,
                        CancelLabel = "찾지 않는다",
                        Cancelable = true
                    };
                    foreach (Card c in cands) p.Add(c.Name, c);
                    int i = Choose(p);
                    if (i < 0 || i >= p.Options.Count) { Shuffle(Deck); return null; }
                    pick = (Card)p.Options[i].Tag;
                }
                Deck.Remove(pick);
                Discard.Remove(pick);
                ResetCard(pick);
                pick.Zone = Zone.Hand;
                pick.Owner = owner;
                EnterHand(Active, pick);
                Shuffle(Deck);
                Say(source + ": " + Josa.Eul(pick.Name) + " 찾아 손에 넣습니다.");
                Ui.Refresh();
                return pick;
            }
        }

        /// <summary>덱 맨 위 N장에서 조건에 맞는 카드 1장을 찾아 손에 넣는다.
        /// 구간55 A2 — 섞기는 카드 원문에 있을 때만 한다: 브라더 부두(56042)는
        /// "Shuffle your deck."이 있어 탐색 뒤 덱 전체를 섞고, 옐로재킷(56019)은
        /// 섞기 문구가 없어 찾지 않은 카드를 본 순서 그대로 덱 맨 위에 되돌린다.
        /// 덱이 N장보다 적으면 재섞지 않고 있는 만큼만 본다(확정 결정).</summary>
        public Card W101SearchTopToHand(PlayerState owner, int count, Func<Card, bool> filter,
            string source, string previewCode, bool shuffleAfter = false)
        {
            if (owner == null) return null;
            using (As(owner))
            {
                // 정리1C 근사16 — 덱 확인은 있는 만큼만 본다(재섞어 마저 보지 않음).
                var top = TakeTopPlayerCards(count);
                Card pick = null;
                if (top.Count > 0)
                {
                    // 본 카드는 전부 보여 준다 — 조건에 맞는 카드만 고를 수 있고,
                    // 맞는 카드가 없어도 무엇을 봤는지는 확인할 수 있어야 한다
                    // (SearchTopFor 와 같은 방식, 제시카 드류의 아파트 실기 제보).
                    bool anyMatch = top.Any(c => c != null && c.Def != null && filter(c));
                    var p = new ChoicePrompt
                    {
                        Title = source,
                        Message = anyMatch
                            ? "덱 맨 위 " + top.Count + "장을 확인했습니다. 가져올 카드를 고르세요."
                            : "덱 맨 위 " + top.Count + "장을 확인했지만 조건에 맞는 카드가 없습니다.",
                        PreviewCode = previewCode,
                        ForceCardChoice = true,
                        CancelLabel = anyMatch ? "찾지 않는다" : "확인"
                    };
                    foreach (Card c in top)
                    {
                        bool ok = c != null && c.Def != null && filter(c);
                        p.Add(ok ? c.Name : c.Name + " (선택 불가)", c,
                            c.Def != null ? c.Def.Code : null, ok);
                    }
                    int i = Choose(p);
                    if (i >= 0 && i < p.Options.Count)
                    {
                        Card chosen = p.Options[i].Tag as Card;
                        if (chosen != null && chosen.Def != null && filter(chosen)) pick = chosen;
                    }
                }
                var rest = top.Where(c => c != pick).ToList();
                foreach (Card c in rest) c.Zone = Zone.Deck;
                if (shuffleAfter)
                {
                    // 원문에 섞기가 있는 카드 — 찾지 않은 카드를 덱에 넣고 전체를 섞는다.
                    Deck.AddRange(rest);
                }
                else
                {
                    // 섞기 문구가 없는 카드 — 본 카드들을 원래 순서 그대로 맨 위에 되돌린다.
                    Deck.InsertRange(0, rest);
                }
                if (pick != null)
                {
                    ResetCard(pick);
                    pick.Zone = Zone.Hand;
                    pick.Owner = owner;
                    EnterHand(Active, pick);
                    Say(source + ": " + Josa.Eul(pick.Name) + " 찾아 손에 넣습니다.");
                }
                else Say(source + ": 덱 맨 위 " + top.Count + "장에서 카드를 찾지 않았습니다.");
                if (shuffleAfter) Shuffle(Deck);
                Ui.Refresh();
                return pick;
            }
        }

        // ══════════════════════════════════════════════ 티그라 아이덴티티

        /// <summary>사냥당함이 장착된 하수인은 경호를 잃는다 — 티그라 히어로 면(56001a)의
        /// 정적 능력이라 일상 형태(그리어 넬슨)에서는 꺼지고, 본문이 무효여도 꺼진다(구간55 E1).</summary>
        public bool W101LosesGuard(Card minion)
        {
            PlayerState tigra = W101TigraPlayer();
            if (minion == null || tigra == null || tigra.Form != Form.Hero) return false;
            if (tigra.Identity != null && IsTextBlanked(tigra.Identity)) return false;
            return minion.Attachments.Any(a => W101Code(a, "56007") && !IsTextBlanked(a));
        }

        /// <summary>사냥 중 — 플레이어 단계가 시작된 뒤 교전 하수인 수만큼 드로우(최대 3, 선택).</summary>
        public void W101PlayerPhaseBegin()
        {
            if (GameEnded) return;
            PlayerState tigra = W101TigraPlayer();
            if (tigra == null || tigra.Form != Form.Hero) return;
            if (tigra.Identity != null && IsTextBlanked(tigra.Identity)) return;
            int n = Math.Min(3, W101EngagedCount(tigra));
            if (n <= 0) return;
            using (As(tigra))
            {
                if (!W101Ask("사냥 중",
                        "플레이어 단계가 시작됐습니다. 교전 중인 하수인 " + n + "명만큼 카드 " + n + "장을 뽑을까요?",
                        "56001a", "카드 " + n + "장을 뽑는다"))
                    return;
                Say("사냥 중: 교전 중인 하수인 수만큼 카드 " + n + "장을 뽑습니다.");
                DrawToHand(n);
                Ui.Refresh();
            }
        }


        /// <summary>티그라/헐클링 히어로 면 직접 행동은 없다(반응·강제 반응만).</summary>
        public bool W101HeroSpecial()
        {
            if (HeroDef == null) return false;
            if (HeroDef.Code == "56001a")
            {
                Say("티그라: 플레이어 단계 시작 반응(사냥 중)과 사냥당함 경호 상실만 있습니다.");
                return true;
            }
            if (HeroDef.Code == "56029a")
            {
                Say("헐클링: [[형태 변환]] 업그레이드가 들어올 때의 강제 반응(선택한 형태)만 있습니다.");
                return true;
            }
            return false;
        }

        /// <summary>일상 행동 — 그리어 넬슨 잠복 근무 / 테디 알트먼 형태 변환자 (라운드당 1회, 소진 없음).</summary>
        public bool W101AlterEgoSpecial()
        {
            if (HeroDef == null) return false;
            bool tigra = HeroDef.Code == "56001a";
            bool hulkling = HeroDef.Code == "56029a";
            if (!tigra && !hulkling) return false;
            string title = tigra ? "잠복 근무" : "형태 변환자";
            if (Form != Form.AlterEgo)
            {
                Say(title + ": 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (Identity != null && IsTextBlanked(Identity))
            {
                Say(title + ": 아이덴티티 본문이 무효입니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // 구간55 E11 — 라운드당 1회는 공용 한도 추적기로 강제한다
            // (모바일 PowerUsedOf·PC 버튼 Used 표시가 같은 기록을 본다).
            var rule = Cards.LimitRegistry.ForAbility(
                tigra ? "56001b" : "56029b",
                tigra ? "undercover-work" : "shape-changer");
            if (!LimitUsage.CanUse(rule, Identity, Active))
            {
                Say(Josa.Eun(title) + " 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            LimitUsage.TryConsume(rule, Identity, Active);
            if (tigra)
            {
                W101SearchToHand(Active, c => W101Code(c, "56007"),
                    "잠복 근무", "56001b", false);
            }
            else
            {
                W101SearchToHand(Active, c => HasTrait(c, "Shapeshift"),
                    "형태 변환자", "56029b", false);
            }
            return true;
        }

        // ══════════════════════════════════════════════ 비용·플레이 차단

        /// <summary>이빨과 발톱(56008) — 교전 하수인 1명마다 비용 -1.</summary>
        public int W101CostReduction(CardDef def)
        {
            if (def == null || def.Code != "56008" || Active == null) return 0;
            return W101EngagedCount(Active);
        }

        private int _w101BringItPhaseStamp = -1;

        /// <summary>플레이 차단 사유(없으면 null).</summary>
        public string W101PlayBlock(Card card)
        {
            if (card == null || card.Def == null) return null;
            switch (card.Def.Code)
            {
                case "56007": // 사냥당함 — 추가 비용으로 불러올 하수인이 있어야 한다
                    bool anyMinion = EncounterDeck.Any(c => c.Def != null && c.Def.Kind == CardType.Minion) ||
                                     EncounterDiscard.Any(c => c.Def != null && c.Def.Kind == CardType.Minion);
                    return anyMinion ? null
                        : "사냥당함: 조우 덱과 버린 더미에 하수인이 없어 추가 비용을 낼 수 없습니다.";
                case "56019": // 옐로재킷 — [[어벤져]] 특성 필요
                    return Identity != null && HasTrait(Identity, "Avenger") ? null
                        : "옐로재킷: [[어벤져]] 특성이 있을 때만 플레이할 수 있습니다.";
                case "56016": // 일격 필살 — 업그레이드 장착 비정예 하수인 필요
                    bool target = Minions.Any(m => !HasTrait(m, "Elite") &&
                        m.Attachments.Any(a => a.Def != null && a.Def.Kind == CardType.Upgrade));
                    return target ? null
                        : "일격 필살: 업그레이드가 장착된 [[정예]]가 아닌 하수인이 없습니다.";
                case "56032": case "56033": case "56034": case "56035":
                    // 구간55 P3 — 테디 알트먼(56029b) "[[형태 변환]] 업그레이드를
                    // 플레이 영역에 1장 넘게 가질 수 없다" 하드 강제. 단 히어로
                    // 형태에서는 새 형태를 내는 것이 교체 경로다: 들어온 뒤 강제
                    // 반응(선택한 형태)이 다른 형태를 버리고 헐클링을 준비시키므로
                    // 막으면 안 된다. 강제 반응이 꺼진 일상 형태에서만 두 번째
                    // 형태 플레이를 막는다. 아이덴티티 본문이 무효면 제한도 꺼진다.
                    if (Active != null && W101IsHulkling(Active) &&
                        Active.Form == Form.AlterEgo &&
                        !(Active.Identity != null && IsTextBlanked(Active.Identity)) &&
                        Active.Play.Any(c => c != card && c.Def != null &&
                            c.Def.Kind == CardType.Upgrade && HasTrait(c, "Shapeshift")))
                        return "형태 변환 업그레이드는 플레이 영역에 1장 넘게 가질 수 없습니다.";
                    return null;
                case "56015": // "덤벼!" — 단계당 최대 1장
                    return _w101BringItPhaseStamp == W71PhaseStamp
                        ? "\"덤벼!\"은 단계당 최대 1장만 플레이할 수 있습니다." : null;
                case "56017":
                case "56038":
                case "56047":
                case "56050":
                    return Josa.Eun(card.Name) + " 난입 이벤트라 직접 플레이할 수 없습니다.";
                case "56008":
                case "56009":
                case "56037":
                case "56039":
                case "56040":
                case "56048":
                case "56049":
                    return Form == Form.Hero ? null
                        : Josa.Eun(card.Name) + " 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
            }
            return null;
        }

        // ══════════════════════════════════════════════ 자원

        /// <summary>캣츠 헤드 아뮬릿(56004) · 외계 신체(56036) 자원 선택지.</summary>
        public void W101AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (opts == null || GameEnded || Active == null) return;
            Card amulet = Play.FirstOrDefault(c => W101Code(c, "56004") &&
                !c.Exhausted && !IsTextBlanked(c));
            if (amulet != null)
            {
                int value = Math.Min(3, W101EngagedCount(Active));
                if (value > 0)
                    opts.Add(new ResourceOption
                    {
                        Id = "w101amulet:" + amulet.Uid,
                        Label = "캣츠 헤드 아뮬릿 ([physical] " + value + " · 소진)",
                        Type = "physical", Value = value, Card = amulet, Source = "w101amulet"
                    });
            }
            Card alien = Play.FirstOrDefault(c => W101Code(c, "56036") &&
                !c.Exhausted && !IsTextBlanked(c));
            if (alien != null)
            {
                bool hulklingCard = playing != null && playing.Def != null &&
                    playing.Def.Set == "hulkling";
                opts.Add(new ResourceOption
                {
                    Id = "w101alien:" + alien.Uid,
                    Label = "외계 신체 ([wild] " + (hulklingCard ? 2 : 1) + " · 소진)",
                    Type = "wild", Value = hulklingCard ? 2 : 1, Card = alien, Source = "w101alien"
                });
            }
        }

        public void W101ResourceUsed(Card c, string source)
        {
            if (c == null) return;
            if (source != "w101amulet" && source != "w101alien") return;
            c.Exhausted = true;
            Say(c.Name + ": 소진해 자원을 생성합니다.");
            Ui.Refresh();
        }

        /// <summary>대담함(56018) · 보존(56051) — 소비한 뒤 히어로 반응.</summary>
        public void W101AfterResourceSpent(Card card)
        {
            if (card == null || card.Def == null || GameEnded || Form != Form.Hero) return;
            if (card.Def.Code == "56018" && Villain != null &&
                W101Ask("대담함", "대담함을 소비했습니다. 빌런에게 피해 1점을 줄까요?",
                    "56018", "빌런에게 피해 1점"))
            {
                Say("대담함: 빌런에게 피해 1점");
                DealDamage(Villain, 1, false, "대담함");
            }
            else if (card.Def.Code == "56051" && Identity != null &&   // 정리1B B8 — 피해 0이어도 묻는다
                W101Ask("보존", "보존을 소비했습니다. 히어로의 피해 1점을 치료할까요?",
                    "56051", "피해 1점 치료"))
            {
                Heal(Identity, 1);
                Say("보존: 히어로의 피해 1점을 치료합니다.");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 수치 보정

        /// <summary>형태 변환 업그레이드 + 단련 업그레이드 수치 보정.</summary>
        public int W101HeroStatBonus(PlayerState p, string kind)
        {
            if (p == null) return 0;
            int v = 0;
            foreach (Card c in p.Play)
            {
                if (c == null || c.Def == null || IsTextBlanked(c)) continue;
                switch (c.Def.Code)
                {
                    case "56032": v += 1; break;                       // 날개 형태 전부 +1
                    case "56033": if (kind == "atk") v += 2; else if (kind == "def") v += 1; break;
                    case "56034": if (kind == "atk") v += 1; else if (kind == "def") v += 2; break;
                    case "56035": if (kind == "thw") v += 2; break;    // 모방 형태
                    case "56013": if (kind == "atk") v += 1; break;    // 공격 단련
                    case "56046": if (kind == "def") v += 1; break;    // 방어 훈련
                }
            }
            return v;
        }

        /// <summary>공격 단련·방어 훈련 체력 +3 (활성 플레이어 기준 — RecalcIdentity 훅).</summary>
        public int W101HeroHpBonus()
        {
            if (Active == null) return 0;
            return Active.Play.Count(c => (W101Code(c, "56013") || W101Code(c, "56046")) &&
                !IsTextBlanked(c)) * 3;
        }

        private readonly Dictionary<PlayerState, int> _w101CutsRetaliateStamp =
            new Dictionary<PlayerState, int>();

        /// <summary>중장갑 형태 보복 1 + 양날의 검(이번 단계 보복 1).</summary>
        public int W101HeroRetaliateBonus()
        {
            if (Active == null) return 0;
            int v = 0;
            if (Active.Play.Any(c => W101Code(c, "56034") && !IsTextBlanked(c))) v += 1;
            int stamp;
            if (_w101CutsRetaliateStamp.TryGetValue(Active, out stamp) &&
                stamp == W71PhaseStamp) v += 1;
            return v;
        }

        public int W101RetaliateBonus(Card c)
        {
            if (c == null) return 0;
            PlayerState owner = PlayerOf(c);
            if (owner == null) return 0;
            using (As(owner)) return W101HeroRetaliateBonus();
        }

        /// <summary>날개 형태 — 헐클링 [[비행]] 특성 부여.</summary>
        public void W101RefreshTraits()
        {
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
            {
                if (p.Identity == null) continue;
                bool winged = p.Play.Any(c => W101Code(c, "56032") && !IsTextBlanked(c));
                if (winged && !p.Identity.GrantedTraits.Contains("Aerial"))
                    p.Identity.GrantedTraits.Add("Aerial");
                // 구간33 E7 — 날개 형태가 없다고 Aerial을 지우지 않는다. 피닉스 슈트(34005)·
                //   아이스 슬라이드(46006)·매그니토의 망토(49005)·자가 추진 활공(04039) 등
                //   다른 출처의 비행까지 지워지던 공용 버그. 낡은 부여는 RefreshGrantedTraitsCore가
                //   플레이어마다 GrantedTraits를 비우고 출처별로 다시 붙이며 정리한다.
            }
        }

        // ══════════════════════════════════════════════ 기본 공격 난입

        /// <summary>날카로운 발톱(56005) · 거침없는 일격(56017) — 히어로 기본 공격 난입.</summary>
        public int W101OfferBasicAttackInterrupts(Card attacker, int atk,
            ref bool overkill, ref bool piercing)
        {
            if (GameEnded || attacker == null || attacker != Identity || Form != Form.Hero)
                return atk;
            // 날카로운 발톱 — 티그라 기본 공격 시 소진 → 공격 +1, 압살/관통 중 선택 (복수 장착 가능)
            if (W101IsTigra(Active))
            {
                foreach (Card claws in Play.Where(c => W101Code(c, "56005") &&
                    !c.Exhausted && !IsTextBlanked(c)).ToList())
                {
                    if (!W101Ask("날카로운 발톱",
                            "날카로운 발톱을 소진해 이번 공격 공격력 +1을 얻고 압살 또는 관통을 얻을까요?",
                            "56005", "소진한다 — 공격력 +1"))
                        continue;
                    claws.Exhausted = true;
                    atk += 1;
                    var p = new ChoicePrompt
                    {
                        Title = "날카로운 발톱",
                        Message = "이번 공격이 얻을 키워드를 고르세요.",
                        PreviewCode = "56005",
                        Cancelable = false
                    };
                    p.Add("압살");
                    p.Add("관통");
                    if (Choose(p) == 0) { overkill = true; Say("날카로운 발톱: 공격력 +1, 이번 공격은 압살을 얻습니다."); }
                    else { piercing = true; Say("날카로운 발톱: 공격력 +1, 이번 공격은 관통을 얻습니다."); }
                }
            }
            // 거침없는 일격 — 손패 난입 이벤트, 기본 공격 +6·관통
            Card savage = HandLikeCards().FirstOrDefault(c => W101Code(c, "56017"));
            if (savage != null && CanAfford(ComputeCost(savage.Def), savage) &&
                W101Ask("거침없는 일격",
                    "거침없는 일격을 플레이해 이번 공격 공격력 +6과 관통을 얻을까요? (비용 " +
                    ComputeCost(savage.Def) + ")",
                    "56017", "플레이한다 — 공격력 +6·관통"))
            {
                if (MtsPayAndDiscard(savage, "거침없는 일격"))
                {
                    atk += 6;
                    piercing = true;
                    Say("거침없는 일격: 이번 공격 공격력 +6, 관통을 얻습니다. (공격력 " + atk + ")");
                }
            }
            Ui.Refresh();
            return atk;
        }

        /// <summary>아이언 래드(56052) — 다른 [[어벤져]] 동료를 소진해 대응 능력 합산.</summary>
        public int W101IronLadBonus(Card ally, string kind)
        {
            if (GameEnded || ally == null || !W101Code(ally, "56052") || IsTextBlanked(ally))
                return 0;
            var cands = Play.Where(c => c != ally && c.Def != null &&
                c.Def.Kind == CardType.Ally && !c.Exhausted && HasTrait(c, "Avenger")).ToList();
            if (cands.Count == 0) return 0;
            string word = kind == "atk" ? "공격" : "저지";
            if (!W101Ask("아이언 래드",
                    "다른 [[어벤져]] 동료 하나를 소진해 그 동료의 " + word +
                    " 능력을 아이언 래드의 이번 " + word + "에 더할까요?",
                    "56052", "동료를 소진한다"))
                return 0;
            Card pick = cands.Count == 1 ? cands[0]
                : PickCharacter("아이언 래드 — 소진할 [[어벤져]] 동료", cands);
            if (pick == null) return 0;
            pick.Exhausted = true;
            int bonus = kind == "atk" ? AllyAtk(pick) : AllyThw(pick);
            Say("아이언 래드: " + Josa.Eul(pick.Name) + " 소진해 " + word + " +" + Josa.Eul(bonus) + " 더합니다.");
            Ui.Refresh();
            return bonus;
        }

        /// <summary>투건 키드(56010) — 기본 공격 시 적 2명에게 해결. 두 번째 대상(없으면 null).</summary>
        public Card W101TwoGunSecondTarget(Card ally, Card firstTarget)
        {
            if (GameEnded || ally == null || !W101Code(ally, "56010") || IsTextBlanked(ally))
                return null;
            var others = Enemies.Where(e => e != null && e != firstTarget).ToList();
            if (others.Count == 0) return null;
            // 경호 하수인이 있으면 빌런은 두 번째 대상이 될 수 없다.
            if (GuardMinionInPlay) others.Remove(Villain);
            if (others.Count == 0) return null;
            if (!W101Ask("투건 키드",
                    "투건 키드의 기본 공격을 적 2명에게 해결할까요?",
                    "56010", "적 2명을 공격한다"))
                return null;
            Card second = others.Count == 1 ? others[0]
                : PickCharacter("투건 키드 — 두 번째 공격 대상", others);
            if (second != null)
                Say("투건 키드: " + Josa.Wa((firstTarget != null ? firstTarget.Name : "적")) + " " + second.Name + " 각각에게 이 공격을 해결합니다.");
            return second;
        }

        /// <summary>더 후드의 망토(56026) — 장착된 적에게 기본 공격한 뒤 자원 소비해 버리기.</summary>
        public void W101AfterHeroBasicAttack(Card target)
        {
            if (GameEnded || target == null || Form != Form.Hero) return;
            Card mantle = target.Attachments.FirstOrDefault(a => W101Code(a, "56026"));
            if (mantle == null) return;
            var opts = BuildPaymentOptions(null)
                .Where(o => o.Type == "energy" || o.Type == "physical" || o.Type == "wild")
                .ToList();
            if (!PaymentRules.Satisfied("ep", opts)) return;
            if (!W101Ask("더 후드의 망토",
                    "장착된 적에게 기본 공격했습니다. [energy] [physical] 자원을 소비해 더 후드의 망토를 버릴까요?",
                    "56026", "자원을 소비해 버린다"))
                return;
            var req = new PaymentRequest
            {
                Title = "더 후드의 망토",
                CardKo = "더 후드의 망토",
                Message = "[energy] 자원 1개와 [physical] 자원 1개를 소비하세요.",
                Cost = 2,
                RequireMix = "ep"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return;
            ApplyPayment(pay, 2);
            target.Attachments.Remove(mantle);
            mantle.Host = null;
            ToEncounterDiscard(mantle);
            Say("더 후드의 망토: 자원을 소비해 버립니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 카드 플레이 뒤

        // 구간55 A6 — 사냥당함(56007) 추가 비용으로 불러온 하수인 예약.
        // 비용 시점에 탐색·교전 배치를 마치고, 플레이 뒤 장착·기절에 쓴다.
        private Card _w101HuntedPendingCard;
        private Card _w101HuntedPendingMinion;

        /// <summary>
        /// 사냥당함(56007) 추가 비용을 비용 시점에 낸다(구간55 A6).
        /// "As an additional cost to play this upgrade, search … and put it
        /// into play engaged with you." — 자원 비용을 내기 전에 하수인을
        /// 찾아 교전 상태로 놓고, 장착·기절은 카드가 들어온 뒤에 한다.
        /// 하수인을 고르지 않으면(취소) 플레이 자체가 성립하지 않으므로
        /// false를 돌려 카드가 손에 남게 한다. 사냥당함이 아니면 true.
        /// 결제 취소로 플레이가 롤백되면 하수인도 스냅샷으로 되돌아가고,
        /// 예약은 다음 플레이에서 덮어쓰거나 Minions 확인으로 걸러진다.
        /// </summary>
        public bool W101PayHuntedAdditionalCost(Card card)
        {
            if (card == null || card.Def == null || card.Def.Code != "56007") return true;
            _w101HuntedPendingCard = null;
            _w101HuntedPendingMinion = null;
            Card minion = W101SearchEncounterMinion(Active, "사냥당함", false);
            if (minion == null)
            {
                Say("사냥당함: 추가 비용으로 불러올 하수인을 고르지 않아 플레이를 취소합니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            _w101HuntedPendingCard = card;
            _w101HuntedPendingMinion = minion;
            return true;
        }

        /// <summary>사냥당함 장착 · 형태 변환 강제 반응 · 이벤트 뒤 형태 반응.</summary>
        public void W101AfterCardPlayed(Card card, PaymentResult pay, PlayerState controller)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState owner = controller ?? ControllerOf(card) ?? Active;
            if (card.Def.Code == "56015") _w101BringItPhaseStamp = W71PhaseStamp;

            if (card.Def.Code == "56007")
            {
                // 구간55 A6 — 추가 비용(하수인 탐색·교전 배치)은 비용 시점에
                // 이미 냈고(W101PayHuntedAdditionalCost), 여기서는 장착·기절만
                // 한다. 비용 시점을 거치지 않은 경로(직접 호출 등)에서는
                // 종전처럼 여기서 탐색한다.
                Card minion = _w101HuntedPendingCard == card &&
                              _w101HuntedPendingMinion != null &&
                              Minions.Contains(_w101HuntedPendingMinion)
                    ? _w101HuntedPendingMinion
                    : W101SearchEncounterMinion(owner, "사냥당함", false, forced: true);   // 이미 플레이된 뒤라 강제
                _w101HuntedPendingCard = null;
                _w101HuntedPendingMinion = null;
                if (minion != null)
                {
                    if (owner != null) owner.Play.Remove(card);
                    Play.Remove(card);
                    card.Host = minion;
                    card.Zone = Zone.Play;
                    card.Owner = owner;
                    minion.Attachments.Add(card);
                    Say("사냥당함: " + minion.Name + "에게 장착합니다.");
                    AddStatus(minion, Status.Stunned, "기절");
                    Say("사냥당함: " + Josa.Eul(minion.Name) + " 기절시킵니다.");
                }
                Ui.Refresh();
                return;
            }

            if (HasTrait(card, "Shapeshift") && card.Def.Kind == CardType.Upgrade)
                W101OnShapeshiftEntered(card, owner);

            if (card.Def.Kind == CardType.Event && owner != null && owner.Form == Form.Hero)
                W101OfferShapeResponse(owner, card);
        }

        /// <summary>선택한 형태 — 다른 [[형태 변환]] 업그레이드를 버리고 헐클링 준비 (강제).</summary>
        public void W101OnShapeshiftEntered(Card entered, PlayerState owner)
        {
            if (entered == null || owner == null || GameEnded) return;
            if (!W101IsHulkling(owner)) return;
            if (owner.Identity != null && IsTextBlanked(owner.Identity)) return;
            var others = owner.Play.Where(c => c != entered && c.Def != null &&
                c.Def.Kind == CardType.Upgrade && HasTrait(c, "Shapeshift")).ToList();
            foreach (Card other in others)
            {
                Say("선택한 형태: " + Josa.Eul(other.Name) + " 버립니다.");
                using (As(owner)) DiscardFromPlay(other, "선택한 형태");
            }
            // 구간55 P3 — 준비는 히어로 면 강제 반응(선택한 형태)이라 일상
            // 형태에서는 일어나지 않는다(다른 형태 버림은 1장 제한 강제).
            if (owner.Form == Form.Hero && owner.Identity != null && owner.Identity.Exhausted)
            {
                TryReady(owner.Identity, "선택한 형태", owner);
                Say("선택한 형태: 헐클링을 준비시킵니다.");
            }
            RecalcIdentity();
            RefreshGrantedTraits();
            Ui.Refresh();
        }

        /// <summary>
        /// 구간55 E6 — 난입으로 플레이한 이벤트(거침없는 일격 56017·중장갑 방어 56038·
        /// "하루 종일 할 수도 있어" 56047·양날의 검 56050 등 MtsPayAndDiscard 경로)도
        /// "After you play an event" 반응(56032~56035)을 제시한다. 일반 플레이 경로는
        /// W101AfterCardPlayed가 맡으므로 여기서는 난입 결제 경로만 연결한다.
        /// </summary>
        public void W101AfterInterruptEventPlayed(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            if (card.Def.Kind != CardType.Event) return;
            PlayerState owner = Active;
            if (owner == null || owner.Form != Form.Hero) return;
            W101OfferShapeResponse(owner, card);
        }

        /// <summary>형태 업그레이드 히어로 반응 — 이벤트를 플레이한 뒤 소진해 효과.</summary>
        public void W101OfferShapeResponse(PlayerState owner, Card playedEvent)
        {
            if (owner == null || GameEnded || owner.Form != Form.Hero) return;
            Card shape = owner.Play.FirstOrDefault(c => c.Def != null &&
                HasTrait(c, "Shapeshift") && !c.Exhausted && !IsTextBlanked(c) &&
                (c.Def.Code == "56032" || c.Def.Code == "56033" ||
                 c.Def.Code == "56034" || c.Def.Code == "56035"));
            if (shape == null) return;
            string effect;
            switch (shape.Def.Code)
            {
                case "56032": effect = "음모 하나에서 위협 2를 제거합니다"; break;
                case "56033": effect = "적 하나에게 피해 2점을 줍니다"; break;
                case "56034": effect = "헐클링의 피해 2점을 치료합니다"; break;
                default: effect = "카드 1장을 뽑습니다"; break;
            }
            using (As(owner))
            {
                if (!W101Ask(shape.Name,
                        "이벤트를 플레이했습니다. " + Josa.Eul(shape.Name) + " 소진해 " + effect + "까요?",
                        shape.Def.Code, "소진한다"))
                    return;
                shape.Exhausted = true;
                switch (shape.Def.Code)
                {
                    case "56032":
                        Card sch = PickSchemeForThreatRemoval(2);
                        if (sch != null) RemoveThreat(sch, 2, shape.Name, ThreatRemovalSource.Direct);
                        break;
                    case "56033":
                        Card foe = PickEnemy(shape.Name + " — 피해 2");
                        if (foe != null) DealDamage(foe, 2, false, shape.Name, true);
                        break;
                    case "56034":
                        Heal(Identity, 2);
                        Say(shape.Name + ": 헐클링의 피해 2점을 치료합니다.");
                        break;
                    default:
                        DrawToHand(1);
                        Say(shape.Name + ": 카드 1장을 뽑습니다.");
                        break;
                }
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 하수인 등장·격파

        /// <summary>
        /// 패트리어트(56041) 반응 제시 — 구간55 A4·A7. "After you engage a
        /// minion"은 선택 반응이라 질문을 거치고, 등장 때만이 아니라 이미
        /// 플레이 중인 하수인의 교전 상대가 효과로 바뀌는 경로도 잡도록
        /// 공용 교전 훅(EngagementHook)이 이 메서드를 부른다.
        /// </summary>
        public void W101OfferPatriotTough(PlayerState controller)
        {
            if (controller == null || controller.Defeated || GameEnded) return;
            Card patriot = controller.Play.FirstOrDefault(c => W101Code(c, "56041") && !IsTextBlanked(c));
            if (patriot == null || patriot.Tough) return;
            using (As(controller))
            {
                if (!W101Ask("패트리어트",
                        "하수인과 교전했습니다. 패트리어트에게 강인함 상태 카드를 줄까요?",
                        "56041", "강인함 상태 카드를 준다"))
                    return;
                AddStatus(patriot, Status.Tough, "강인함");
                Say("패트리어트: 하수인과 교전해 강인함 상태 카드를 받습니다.");
                Ui.Refresh();
            }
        }

        /// <summary>항공 엄호(56012) 반응 — 하수인이 플레이 영역에 들어온 뒤.
        /// 패트리어트(56041)는 교전 훅이 맡으므로 여기서 다루지 않는다(구간55 A7).</summary>
        public void W101OnMinionEngaged(Card minion)
        {
            if (minion == null || GameEnded) return;
            // 항공 엄호 — 하수인이 들어온 뒤 소진+연료 제거 → 장착 가능한 [[전술]] 업그레이드 탐색
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated).ToList())
            {
                Card cover = p.Play.FirstOrDefault(c => W101Code(c, "56012") &&
                    !c.Exhausted && c.Counters > 0 && !IsTextBlanked(c));
                if (cover == null) continue;
                using (As(p))
                {
                    if (!W101Ask("항공 엄호",
                            Josa.Iga(minion.Name) + " 플레이 영역에 들어왔습니다. 항공 엄호를 소진하고 연료 카운터 1개를 제거해 그 하수인에게 장착할 수 있는 [[전술]] 업그레이드를 찾을까요? (연료 " + cover.Counters + ")",
                            "56012", "소진하고 찾는다"))
                        continue;
                    cover.Exhausted = true;
                    cover.Counters--;
                    W101SearchToHand(p, c => c.Def.Kind == CardType.Upgrade &&
                        HasTrait(c, "Tactic") && W101TacticAttachable(c, minion),
                        "항공 엄호", "56012", true);
                    if (cover.Counters <= 0) DiscardFromPlay(cover, "연료 카운터 소진");
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 그 [[전술]] 업그레이드를 해당 하수인에게 장착할 수 있는가(구간55 A3).
        /// 본문 문자열이 아니라 실제 장착 경로로 판정한다: 장착 대상 표
        /// (CardLookupTables.HostPicks)의 대상 종류가 적/하수인인 카드와,
        /// 표 밖에서 핸들러가 장착을 맡는 십자포화(58030, [[정예]] 아닌 하수인)·
        /// 합동 작전(58032, 플레이 영역의 조우 카드)만 하수인에게 붙을 수 있다.
        /// 하수인당 최대 1장인 카드는 이미 같은 카드가 붙어 있으면 제외하고,
        /// 카드 장착 자체가 막힌 하수인(오딘 등)도 제외한다.
        /// </summary>
        public bool W101TacticAttachable(Card upgrade, Card minion)
        {
            if (upgrade == null || upgrade.Def == null || minion == null) return false;
            if (minion.Def == null || minion.Def.Kind != CardType.Minion) return false;
            if (MtsCannotHaveCardsAttached(minion)) return false;
            string code = upgrade.Def.Code;
            // 하수인당 최대 1장 — 이미 같은 카드가 붙은 하수인에게는 붙일 수 없다.
            bool alreadyAttached = minion.Attachments.Any(a => a.Def != null && a.Def.Code == code);
            if (code == "58030")   // 십자포화 — [[정예]]가 아닌 하수인에게 장착, 하수인당 최대 1장
                return !HasTrait(minion, "Elite") && !alreadyAttached;
            if (code == "58032")   // 합동 작전 — 플레이 영역의 조우 카드에 장착, 카드당 최대 1장
                return !alreadyAttached;
            var rule = Cards.CardLookup.HostPick(code);
            if (rule == null) return false;
            if (rule.Kind != Cards.CardLookup.HostPickKind.Minion &&
                rule.Kind != Cards.CardLookup.HostPickKind.Enemy &&
                rule.Kind != Cards.CardLookup.HostPickKind.EnemyIgnoreGuard)
                return false;
            if (rule.NullOnDuplicate && alreadyAttached) return false;
            return true;
        }

        /// <summary>사냥당함(56007) 준비 난입 · 제압 사격(56014) 치료 난입 — 장착물 정리 전.</summary>
        public void W101OnMinionDefeated(Card minion)
        {
            if (minion == null || GameEnded) return;
            foreach (Card a in minion.Attachments.ToList())
            {
                if (W101Code(a, "56007") && !IsTextBlanked(a))
                {
                    PlayerState tigra = W101TigraPlayer();
                    if (tigra != null && tigra.Identity != null && tigra.Identity.Exhausted)
                    {
                        using (As(tigra))
                        {
                            if (W101Ask("사냥당함",
                                    "장착된 하수인이 격파됩니다. 티그라를 준비시킬까요?",
                                    "56007", "티그라를 준비시킨다"))
                            {
                                TryReady(tigra.Identity, "사냥당함", tigra);
                                Say("사냥당함: 티그라를 준비시킵니다.");
                            }
                        }
                    }
                }
                else if (W101Code(a, "56014") && !IsTextBlanked(a))
                {
                    PlayerState owner = a.Owner ?? ControllerOf(a);
                    PlayerState credit = CurrentDefeatCredit();
                    if (owner == null || owner.Form != Form.Hero || owner.Identity == null) continue;
                    if (credit != null && credit != owner) continue;
                    if (owner.Identity.Damage <= 0) continue;
                    using (As(owner))
                    {
                        if (W101Ask("제압 사격",
                                "장착된 하수인을 공격해 격파했습니다. 히어로를 피해 2점 치료할까요?",
                                "56014", "피해 2점 치료"))
                        {
                            Heal(owner.Identity, 2);
                            Say("제압 사격: 히어로를 피해 2점 치료합니다.");
                        }
                    }
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 피해 방지·방어 난입

        /// <summary>고양이 같은 반사신경(56006) — 피해를 받으려 할 때 버려 3 방지 + 혼란 선택.</summary>
        public List<ReactionOffer> W101DamagePreventionOffers(int[] box, Card target, Card attacker)
        {
            var list = new List<ReactionOffer>();
            if (box == null || target == null || target != Identity) return list;
            list.Add(new ReactionOffer
            {
                Name = "고양이 같은 반사신경",
                Label = "버려 피해 3 방지 (+ 교전 하수인 혼란 가능)",
                Detail = "고양이 같은 반사신경 (필드)",
                Code = "56006",
                Title = "고양이 같은 반사신경",
                MessageOf = () => "피해 " + box[0] + "점을 받으려 합니다. 고양이 같은 반사신경을 버려 3점을 방지할까요?",
                Available = () => !GameEnded && box[0] > 0 && Form == Form.Hero &&
                    Play.Any(c => W101Code(c, "56006") && !IsTextBlanked(c)),
                Use = () =>
                {
                    Card reflex = Play.FirstOrDefault(c => W101Code(c, "56006") && !IsTextBlanked(c));
                    if (reflex == null) return false;
                    DiscardFromPlay(reflex, "고양이 같은 반사신경");
                    box[0] = Math.Max(0, box[0] - 3);
                    Say("고양이 같은 반사신경: 피해 3점을 방지합니다. (남은 피해 " + box[0] + ")");
                    var engaged = W101EngagedMinions(Active);
                    if (engaged.Count > 0 && !GameEnded &&
                        W101Ask("고양이 같은 반사신경",
                            "당신과 교전 중인 하수인 하나를 혼란에 빠뜨릴까요?",
                            "56006", "혼란에 빠뜨린다"))
                    {
                        Card m = engaged.Count == 1 ? engaged[0]
                            : PickCharacter("고양이 같은 반사신경 — 혼란에 빠뜨릴 하수인", engaged);
                        if (m != null)
                        {
                            AddStatus(m, Status.Confused, "혼란");
                            Say("고양이 같은 반사신경: " + Josa.Eul(m.Name) + " 혼란에 빠뜨립니다.");
                        }
                    }
                    Ui.Refresh();
                    return true;
                }
            });
            return list;
        }

        // 구간55 E7 — 중장갑 방어(56038) "After this attack, give Hulkling a tough
        // status card." 강인함을 공격 중에 주면 이 공격 피해를 흡수하므로, 공격
        // 프레임 깊이를 기록해 그 공격이 끝날 때(AttackPlayer finally) 부여한다.
        // 중첩 공격은 깊이가 달라 바깥 공격 몫을 먼저 가져가지 않는다.
        private readonly List<(PlayerState Owner, int Depth)> _w101PendingArmoredTough =
            new List<(PlayerState Owner, int Depth)>();

        /// <summary>구간55 E7 — 해당 공격 프레임에서 예약된 중장갑 방어 강인함을 부여한다.</summary>
        public void W101ResolveArmoredDefenseTough(int depth)
        {
            var due = _w101PendingArmoredTough.Where(e => e.Depth == depth).ToList();
            if (due.Count == 0) return;
            _w101PendingArmoredTough.RemoveAll(e => e.Depth == depth);
            if (GameEnded) return;
            foreach (var entry in due)
            {
                PlayerState owner = entry.Owner;
                if (owner == null || owner.Defeated || owner.Identity == null) continue;
                AddStatus(owner.Identity, Status.Tough, "강인함");
                Say("중장갑 방어: 공격이 끝난 뒤 헐클링에게 강인함 상태 카드를 줍니다.");
            }
            Ui.Refresh();
        }

        /// <summary>중장갑 방어(56038) · 양날의 검(56050) — 적이 공격할 때의 히어로 난입(방어).</summary>
        public List<ReactionOffer> W101DefenseInterruptOffers(int[] box, Card attacker)
        {
            var list = new List<ReactionOffer>();
            if (box == null || attacker == null) return list;
            list.Add(new ReactionOffer
            {
                Name = "중장갑 방어",
                Label = "공격한 적에게 방어만큼 피해, 공격 뒤 강인함",
                Detail = "중장갑 방어 (손패)",
                Code = "56038",
                Title = "중장갑 방어",
                MessageOf = () => Josa.Iga(attacker.Name) + " 공격합니다. 중장갑 방어로 그 적에게 방어(" +
                    HeroDef_ + ")만큼 피해를 주고 공격 뒤 강인함을 받을까요?",
                Available = () =>
                {
                    if (GameEnded || Form != Form.Hero || !Enemies.Contains(attacker)) return false;
                    Card ev = HandLikeCards().FirstOrDefault(c => W101Code(c, "56038"));
                    return ev != null && CanAfford(ComputeCost(ev.Def), ev);
                },
                Use = () =>
                {
                    Card ev = HandLikeCards().FirstOrDefault(c => W101Code(c, "56038"));
                    if (ev == null || !MtsPayAndDiscard(ev, "중장갑 방어")) return false;
                    int dmg = HeroDef_;
                    Say("중장갑 방어: " + attacker.Name + "에게 방어만큼 피해 " + dmg + "점");
                    if (Enemies.Contains(attacker))
                        DealDamage(attacker, dmg, false, "중장갑 방어", true);
                    // 구간55 E7 — "이 공격 뒤" 강인함은 공격이 끝난 뒤 부여한다
                    // (즉시 주면 이 공격의 피해를 그 강인함이 흡수한다).
                    _w101PendingArmoredTough.Add((Active, _defenseLabelAttackDepth));
                    Say("중장갑 방어: 이 공격이 끝난 뒤 헐클링에게 강인함 상태 카드를 줍니다.");
                    Ui.Refresh();
                    return true;
                }
            });
            list.Add(new ReactionOffer
            {
                Name = "양날의 검",
                Label = "이번 단계가 끝날 때까지 보복 1",
                Detail = "양날의 검 (손패)",
                Code = "56050",
                Title = "양날의 검",
                MessageOf = () => Josa.Iga(attacker.Name) + " 공격합니다. 양날의 검으로 이번 단계가 끝날 때까지 보복 1을 얻을까요?",
                Available = () =>
                {
                    if (GameEnded || Form != Form.Hero || !Enemies.Contains(attacker)) return false;
                    Card ev = HandLikeCards().FirstOrDefault(c => W101Code(c, "56050"));
                    return ev != null && CanAfford(ComputeCost(ev.Def), ev);
                },
                Use = () =>
                {
                    Card ev = HandLikeCards().FirstOrDefault(c => W101Code(c, "56050"));
                    if (ev == null || !MtsPayAndDiscard(ev, "양날의 검")) return false;
                    _w101CutsRetaliateStamp[Active] = W71PhaseStamp;
                    Say("양날의 검: 이번 단계가 끝날 때까지 보복 1을 얻습니다.");
                    Ui.Refresh();
                    return true;
                }
            });
            return list;
        }

        /// <summary>"하루 종일 할 수도 있어"(56047) 방어 선택지 제시 가능 여부.</summary>
        public bool W101CanOfferAllDay(Card attacker)
        {
            if (GameEnded || Form != Form.Hero || attacker == null) return false;
            Card ev = HandLikeCards().FirstOrDefault(c => W101Code(c, "56047"));
            return ev != null && CanAfford(ComputeCost(ev.Def), ev);
        }

        /// <summary>"하루 종일 할 수도 있어" 결제·버리기. 성공하면 히어로가 소진 없이 방어한다.</summary>
        public bool W101UseAllDayDefense()
        {
            Card ev = HandLikeCards().FirstOrDefault(c => W101Code(c, "56047"));
            if (ev == null) return false;
            bool paid;
            using (RecordDefensePaymentAs("\"하루 종일 할 수도 있어\""))   // 큰 변경 — 간접 전환 시 결제·카드 복원
                paid = MtsPayAndDiscard(ev, "\"하루 종일 할 수도 있어\"");
            if (!paid) return false;
            Say("\"하루 종일 할 수도 있어\": 히어로를 소진시키지 않고 방어자로 선언합니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>엑셀시어(56045) — 히어로가 방어한 뒤 [energy] 소비해 피해 2.</summary>
        public void W101AfterHeroDefended(Card attacker)
        {
            if (GameEnded || Form != Form.Hero) return;
            Card sword = Play.FirstOrDefault(c => W101Code(c, "56045") && !IsTextBlanked(c));
            if (sword == null || !Enemies.Any()) return;
            var opts = BuildPaymentOptions(null)
                .Where(o => o.Type == "energy" || o.Type == "wild").ToList();
            if (opts.Count == 0) return;
            if (!W101Ask("엑셀시어",
                    "히어로가 방어했습니다. [energy] 자원 1개를 소비해 적 하나에게 피해 2점을 줄까요?",
                    "56045", "소비해 피해 2점"))
                return;
            var req = new PaymentRequest
            {
                Title = "엑셀시어",
                CardKo = "엑셀시어",
                Message = "[energy] 자원 1개를 소비하세요.",
                Cost = 1,
                RequireEnergy = true,
                EnergyNeeded = 1
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled || !pay.HasType("energy")) return;
            ApplyPayment(pay, 1);
            Card foe = PickEnemy("엑셀시어 — 피해 2");
            if (foe != null)
            {
                Say("엑셀시어: " + foe.Name + "에게 피해 2점");
                DealDamage(foe, 2, false, "엑셀시어", true);
            }
            Ui.Refresh();
        }

        /// <summary>비밀 기지(56043) — 형태를 바꾼 뒤 일상 반응으로 강인함.</summary>
        public void W101AfterFormChanged(PlayerState p)
        {
            if (p == null || GameEnded || p.Form != Form.AlterEgo) return;
            Card baseCard = p.Play.FirstOrDefault(c => W101Code(c, "56043") &&
                !c.Exhausted && c.Counters > 0 && !IsTextBlanked(c));
            if (baseCard == null) return;
            using (As(p))
            {
                if (!W101Ask("비밀 기지",
                        "형태를 바꿨습니다. 비밀 기지를 소진하고 요새 카운터 1개를 제거해 아이덴티티에게 강인함 상태 카드를 줄까요? (요새 " + baseCard.Counters + ")",
                        "56043", "소진하고 강인함"))
                    return;
                baseCard.Exhausted = true;
                baseCard.Counters--;
                AddStatus(p.Identity, Status.Tough, "강인함");
                Say("비밀 기지: 아이덴티티에게 강인함 상태 카드를 줍니다. (요새 " + baseCard.Counters + ")");
                if (baseCard.Counters <= 0) DiscardFromPlay(baseCard, "요새 카운터 소진");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 적 활성화·네메시스

        /// <summary>모방 형태(56035) — 적이 당신을 공격하려 할 때 대신 암약 (강제).</summary>
        public bool W101ImitationSchemesInstead(Card enemy, PlayerState target)
        {
            if (enemy == null || target == null || GameEnded) return false;
            if (target.Form != Form.Hero) return false;
            bool imitation = target.Play.Any(c => W101Code(c, "56035") && !IsTextBlanked(c));
            if (!imitation) return false;
            Say("모방 형태: " + Josa.Eun(enemy.Name) + " 공격 대신 암약합니다.");
            return true;
        }

        /// <summary>슈퍼 스크럴(56055) 강제 난입 — 공격할 때 덱 맨 위를 버리고 자원별 효과. 공격 보정 반환.</summary>
        public int W101MinionAtkBonus(Card minion)
        {
            if (minion == null || !W101Code(minion, "56055") || IsTextBlanked(minion) || GameEnded)
                return 0;
            PlayerState target = minion.EngagedWith ?? Active;
            using (As(target))
            {
                Card top = TopDiscardCandidate();
                if (top == null)
                {
                    Say("슈퍼 스크럴: 버릴 덱 카드가 없습니다.");
                    return 0;
                }
                Say("슈퍼 스크럴: 덱 맨 위 '" + Josa.QEul(top.Name) + " 버립니다.");
                int bonus = 0;
                var res = new HashSet<string>(top.Def.Res ?? new List<string>());
                if (res.Contains("energy"))
                {
                    bonus = 2;
                    Say("슈퍼 스크럴: [energy] — 이번 공격 공격력 +2");
                }
                if (res.Contains("mental") && Hand.Count > 0)
                {
                    Card discard = ChooseCardToDiscard("슈퍼 스크럴",
                        "[mental] — 손에서 카드 1장을 버리세요.", Hand.ToList(), true);
                    if (discard != null) DiscardFromHand(discard, "슈퍼 스크럴");
                }
                if (res.Contains("physical"))
                {
                    AddStatus(minion, Status.Tough, "강인함");
                    Say("슈퍼 스크럴: [physical] — 강인함 상태 카드를 받습니다.");
                }
                int wildReps = W71PresenceRepetitions(top, target, res.Contains("wild"));
                for (int i = 0; i < wildReps && !GameEnded; i++)
                {
                    var ups = Play.Where(c => c.Def != null && !c.Def.Permanent &&
                        c.Def.Kind == CardType.Upgrade).ToList(); // 영속 제외
                    if (ups.Count > 0)
                    {
                        Card up = ups.Count == 1 ? ups[0]
                            : PickCharacter("슈퍼 스크럴 — 버릴 업그레이드", ups, true);
                        if (up != null)
                        {
                            Say("슈퍼 스크럴: [wild] — " + Josa.Eul(up.Name) + " 버립니다."
                                + W71WildDoublingNote(new[] { top }, target));
                            DiscardFromPlay(up, "슈퍼 스크럴");
                        }
                    }
                }
                Ui.Refresh();
                return bonus;
            }
        }

        /// <summary>더 후드(56024)·직소(56028) 강제 반응 — 공격 뒤 범죄 지하세계에 위협.</summary>
        public void W101AfterMinionAttack(Card minion, Card damagedCharacter)
        {
            if (minion == null || GameEnded || IsTextBlanked(minion)) return;
            int amount = 0;
            if (W101Code(minion, "56024")) amount = 1;
            else if (W101Code(minion, "56028") && damagedCharacter != null) amount = 2;
            if (amount <= 0) return;
            Card scheme = SideSchemes.FirstOrDefault(s => W101Code(s, "56025"));
            if (scheme == null) return;
            Say(minion.Name + ": 범죄 지하세계에 위협 " + Josa.Eul(amount) + " 놓습니다.");
            PlaceThreat(scheme, amount, minion.Name);
            Ui.Refresh();
        }

        /// <summary>범죄 지하세계(56025) — [[범죄자]] 하수인은 피해를 입을 수 없다.</summary>
        public bool W101CannotTakeDamage(Card target)
        {
            if (target == null || target.Def == null || target.Def.Kind != CardType.Minion)
                return false;
            if (!HasTrait(target, "Criminal")) return false;
            return SideSchemes.Any(s => W101Code(s, "56025") && !IsTextBlanked(s));
        }

        /// <summary>범죄 지하세계에 위협을 놓거나, 없으면 찾아 공개한다(마담 마스크).</summary>
        public void W101PlaceOnCriminalUnderworld(int amount, string source)
        {
            Card scheme = SideSchemes.FirstOrDefault(s => W101Code(s, "56025"));
            if (scheme != null)
            {
                Say(source + ": 범죄 지하세계에 위협 " + Josa.Eul(amount) + " 놓습니다.");
                PlaceThreat(scheme, amount, source);
                Ui.Refresh();
                return;
            }
            Card found = EncounterDeck.FirstOrDefault(c => W101Code(c, "56025")) ??
                         EncounterDiscard.FirstOrDefault(c => W101Code(c, "56025"));
            if (found == null)
            {
                Say(source + ": 범죄 지하세계를 찾지 못했습니다.");
                return;
            }
            EncounterDeck.Remove(found);
            EncounterDiscard.Remove(found);
            Shuffle(EncounterDeck);
            Say(source + ": 범죄 지하세계를 찾아 공개합니다.");
            W101PutSideScheme(found);
        }

        /// <summary>부가 음모를 플레이 영역에 놓는다(시작 위협 적용).</summary>
        public void W101PutSideScheme(Card scheme)
        {
            if (scheme == null) return;
            ResetCard(scheme);
            scheme.Zone = Zone.Play;
            scheme.Threat = scheme.Def.BaseThreatFixed
                ? scheme.Def.BaseThreat
                : scheme.Def.BaseThreat * Math.Max(1, PlayerCount);
            SideSchemes.Add(scheme);
            Say(scheme.Name + " 공개 (위협 " + scheme.Threat + ")");
            Ui.Refresh();
        }

        // 스크럴 비즈니스(56056) 아래에 놓인 뒷면 카드들
        public readonly List<Card> W101UnderSkrullBusiness = new List<Card>();

        /// <summary>스크럴 비즈니스 강제 반응 — 덱 맨 위에서 버려진 카드를 음모 아래 뒷면으로.</summary>
        public void W101AfterDiscardFromTop(Card card)
        {
            if (card == null || GameEnded) return;
            Card scheme = SideSchemes.FirstOrDefault(s => W101Code(s, "56056") && !IsTextBlanked(s));
            if (scheme == null) return;
            // 봇 전 조합(2026-12-26) — 하수인 목록 등 다른 구역 잔재까지 걷어낸다.
            RemoveCardFromAllZones(card);
            card.FaceDown = true;
            card.Zone = Zone.SetAside;
            if (!W101UnderSkrullBusiness.Contains(card)) W101UnderSkrullBusiness.Add(card);
            Say("스크럴 비즈니스: 버려진 카드를 음모 아래에 뒷면으로 놓습니다. (총 " +
                W101UnderSkrullBusiness.Count + "장)");
            Ui.Refresh();
        }

        /// <summary>스크럴 비즈니스 격파 시 아래 카드들을 소유자 버린 더미로 되돌린다.</summary>
        public void W101SkrullBusinessDefeated()
        {
            foreach (Card c in W101UnderSkrullBusiness.ToList())
            {
                c.FaceDown = false;
                ResetCard(c);
                c.Zone = Zone.Discard;
                PlayerState owner = c.Owner;
                if (owner != null && Players.Contains(owner)) owner.Discard.Add(c);
                else Discard.Add(c);
            }
            if (W101UnderSkrullBusiness.Count > 0)
                Say("스크럴 비즈니스: 아래에 있던 카드 " + W101UnderSkrullBusiness.Count +
                    "장을 버린 더미로 되돌립니다.");
            W101UnderSkrullBusiness.Clear();
            Ui.Refresh();
        }
    }
}
