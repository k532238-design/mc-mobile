using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 — 실크 영웅 팩(코드 52) 공용 상태·수치·반응 훅.
    /// 카드별 효과는 Wave96Cards.cs, 등록은 Cards/Handlers/Wave96Handlers.cs.
    /// 데이터는 tools/wave9_52_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// ── 핵심 상태: "끼워 넣은 카드(tucked)" ──
    /// 아이덴티티 Attachments 에 넣지 않는다(장착물 체력 보정·호스트 퇴장 의미가 섞인다).
    /// 플레이어별 목록(W96Tucked)과 의무(52028) 아래 목록(W96ObligationTucked)을 따로 둔다.
    /// 끼워진 카드는 원래 영역에서 제거하고 Zone=SetAside 로 둔다. 버릴 때는 조우 버린 더미로 간다.
    ///
    /// ── 공용 파일 훅 호출 지점 ──
    ///  1. Encounter.cs RevealDrawnEncounterCard 시작: if (W96OfferEideticMemory(c)) return;
    ///     배반 해결 뒤(W91AfterTreacheryRevealed 옆): W96AfterTreacheryResolved(c, Active);
    ///     ResolveObligation(W91 옆): if (W96ResolveObligation(c)) { Ui.Refresh(); return; }
    ///  2. Game.cs DefeatMinion(OnWave2MinionDefeated 옆): W96AfterMinionDefeated(minion, defeatCredit);
    ///     CompleteSideScheme 끝: W96AfterSideSchemeDefeated(scheme, schemeDefeatCredit);
    ///     DealDamage 강인함 뒤(W93InterceptDamage 옆): if (W96InterceptDamage(target, ref amount, source)) return 0;
    ///     HasTrait 부여 체인: if (W96GrantedTrait(c, key)) return true;
    ///     TraitNameKo: Therapist → 치료사
    ///  3. Wave1B.cs OfferDefenseBoosts(W65AddDefenseOffers 옆): W96AddDefenseOffers(offers, box);
    ///     Wave65.cs 오늘은 안 돼! 코드에 52015 추가(재판) · Wave65Handlers 별칭 등록
    ///  4. VillainPhase.cs 히어로 방어 뒤(W65AfterDefenseResolved 옆):
    ///       W96AfterHeroDefended(src, actualHeroDef, defense);
    ///     빌런 암약 분기(템퍼스 옆)·VillainSchemingCore 혼란 앞·하수인 암약 분기 혼란 앞:
    ///       if (W96OfferSchemeInterrupt(enemy)) { Ui.Refresh(); return; }
    ///     하수인 공격력 합산: atk += W96MinionAtkBonus(minion);
    ///     EndOfVillainPhase 시작: W96EndOfVillainPhase();
    ///  5. V35.cs EnemySchemeValue: v += W96MinionSchBonus(enemy);
    ///  6. PlayerActions.cs 기본 공격: atkValue += W96OfferSpiderClaws(target, ref wave3Piercing);
    ///     기본 저지: thwValue += W96OfferOutwit(scheme);
    ///     ComputeCost: c -= W96CostReduction(def);
    ///     RequirementMixOf: 52019→"p", 52022→"emp", 52034→"m"
    ///     RequiresHero: 52002·52003·52004·52015·52016·52023·52034
    ///     needsHost 에 52018 · PickHostForCard Character 분기에 52018 적 후보 추가
    ///     OnAllyEnter: W96OnAllyEntered(ally) (조기 반환 경로 포함)
    ///     동료 공격/저지 뒤(SmAfterAllyAction 옆 2곳): W96AfterAllyBasicPower(ally);
    ///     HeroSpecial/AlterEgoSpecial(W91 옆): if (W96HeroSpecial()) return; 등
    ///  7. Players.cs HeroThw BonusCards: 52009 저지 +1(본문 무효 제외)
    ///  8. Core.cs MaxHp: 52035 성장 카운터 1개마다 +2 · PackOwner "52"→"silk"
    ///  9. Wave71.cs 플레이어 부가 음모 보상 default: W96PlayerSideSchemeReward(scheme, credit)
    /// 10. Wave5Heroes.cs SmAfterAllyAction 코드에 52022 추가 · Wave5SmPlayerHandlers 52023 별칭
    /// 11. Deck.cs TeamUpPairs/Names 52024 · Wave63.cs 팀업 플레이 조건 52024
    /// 12. Ui/Menu.cs PackNameKo "silk" · Progress.cs 실크 해금(아이스맨 패턴)
    /// </summary>
    public partial class Game
    {
        // ────────────────────────────────────────── 끼워 넣은 카드 상태

        /// <summary>플레이어 아이덴티티 아래 끼워 넣은 조우 카드.</summary>
        public readonly Dictionary<PlayerState, List<Card>> W96Tucked =
            new Dictionary<PlayerState, List<Card>>();

        /// <summary>실크 센스 과부하(52028) 아래 끼워 넣은 카드(의무 카드 → 목록).</summary>
        public readonly Dictionary<Card, List<Card>> W96ObligationTucked =
            new Dictionary<Card, List<Card>>();

        /// <summary>신디 문 일상 행동을 마지막으로 쓴 라운드(플레이어별).</summary>
        public readonly Dictionary<PlayerState, int> W96CindyActionRound =
            new Dictionary<PlayerState, int>();

        /// <summary>거미 반사신경(52012)을 이번 공격에 쓴 플레이어 — 공격 뒤 맨 위 카드를 끼워 넣는다.</summary>
        public readonly HashSet<PlayerState> W96ReflexPending = new HashSet<PlayerState>();

        /// <summary>유기 거미줄(52009)로 [[비행]]을 얻은 라운드(플레이어별).</summary>
        public readonly Dictionary<PlayerState, int> W96AerialRound =
            new Dictionary<PlayerState, int>();

        /// <summary>스칼렛 스파이더(52013) 대신 받기 재귀 방지.</summary>
        public bool W96RedirectGuard;

        public bool W96IsSilkPlayer(PlayerState p)
        {
            return p != null && p.HeroDef != null && p.HeroDef.Code == "52001a";
        }

        public PlayerState W96SilkPlayer => Players.FirstOrDefault(p => W96IsSilkPlayer(p) && !p.Defeated);

        public List<Card> W96TuckedOf(PlayerState p)
        {
            if (p == null) return new List<Card>();
            List<Card> list;
            if (!W96Tucked.TryGetValue(p, out list))
            {
                list = new List<Card>();
                W96Tucked[p] = list;
            }
            return list;
        }

        public int W96TuckedCount(PlayerState p) => W96TuckedOf(p).Count;

        /// <summary>모든 아이덴티티 아래 끼워진 카드 총수(몰룬·위대한 사냥).</summary>
        public int W96TotalTucked => Players.Sum(p => W96TuckedOf(p).Count);

        /// <summary>같은 조우 세트인가 — 세트가 빈 카드끼리는 같은 세트로 보지 않는다.</summary>
        public static bool W96SameSet(Card a, Card b)
        {
            if (a == null || b == null || a.Def == null || b.Def == null) return false;
            string sa = a.Def.Set ?? "";
            string sb = b.Def.Set ?? "";
            return sa.Length > 0 && string.Equals(sa, sb, StringComparison.Ordinal);
        }

        public int W96TuckedSameSetCount(PlayerState p, Card other)
        {
            return W96TuckedOf(p).Count(c => W96SameSet(c, other));
        }

        /// <summary>플레이 영역의 실크 센스 과부하(52028) 의무. 없으면 null.</summary>
        public Card W96OverloadInPlay =>
            AllPlay.FirstOrDefault(c => c.Def != null && c.Def.Code == "52028");

        /// <summary>
        /// 카드를 플레이어 아이덴티티 아래에 끼워 넣는다. 원래 영역 제거는 호출처가 했거나 여기서 한다.
        /// <paramref name="fromPlayerEffect"/> 가 참이고 의무(52028)가 플레이 영역에 있으면
        /// 강제 난입으로 의무 아래에 대신 끼워 넣는다.
        /// </summary>
        public void W96TuckUnderIdentity(PlayerState p, Card card, string source, bool fromPlayerEffect)
        {
            if (p == null || card == null) return;
            W96RemoveFromZones(card);
            Card overload = fromPlayerEffect ? W96OverloadInPlay : null;
            if (overload != null && !IsTextBlanked(overload))
            {
                List<Card> under;
                if (!W96ObligationTucked.TryGetValue(overload, out under))
                {
                    under = new List<Card>();
                    W96ObligationTucked[overload] = under;
                }
                card.Zone = Zone.SetAside;
                card.Host = overload;
                under.Add(card);
                Say($"실크 센스 과부하: {Josa.QEul(card.Name)} 아이덴티티 대신 의무 아래에 끼워 넣습니다. (의무 아래 {under.Count}장)");
                W96CheckOverload(overload);
                Ui.Refresh();
                return;
            }
            card.Zone = Zone.SetAside;
            card.Host = p.Identity;
            W96TuckedOf(p).Add(card);
            Say($"{source}: {Josa.QEul(card.Name)} {p.IdentityName} 아래에 끼워 넣습니다. (끼워 넣은 카드 {W96TuckedOf(p).Count}장)");
            W96EnforceTuckLimit(p);
            Ui.Refresh();
        }

        /// <summary>카드를 모든 공용 영역에서 제거한다(끼워 넣기·교체 전 정리).</summary>
        public void W96RemoveFromZones(Card card)
        {
            if (card == null) return;
            EncounterDeck.Remove(card);
            EncounterDiscard.Remove(card);
            Minions.Remove(card);
            SideSchemes.Remove(card);
            foreach (PlayerState p in Players)
            {
                p.Deck.Remove(card);
                p.Hand.Remove(card);
                p.Discard.Remove(card);
                p.Play.Remove(card);
                p.FacedownEncounters.Remove(card);
                List<Card> tucked;
                if (W96Tucked.TryGetValue(p, out tucked)) tucked.Remove(card);
            }
            foreach (var kv in W96ObligationTucked) kv.Value.Remove(card);
        }

        /// <summary>끼워 넣은 카드가 4장보다 많으면 4장만 남기고 버린다(아이덴티티 본문).</summary>
        public void W96EnforceTuckLimit(PlayerState p)
        {
            if (p == null || !W96IsSilkPlayer(p)) return;
            if (p.Identity != null && IsTextBlanked(p.Identity)) return;
            List<Card> list = W96TuckedOf(p);
            while (list.Count > 4)
            {
                Card drop;
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "실크",
                        Message = $"끼워 넣은 카드가 {list.Count}장입니다. 4장만 남기도록 버릴 카드를 고르세요.",
                        PreviewCode = "52001a",
                        Cancelable = false
                    };
                    foreach (Card c in list) { prompt.Add($"'{c.Name}' 버린다"); prompt.Options[prompt.Options.Count - 1].CardCode = c.Def != null ? c.Def.Code : null; }
                    int idx = Choose(prompt);
                    drop = idx >= 0 && idx < list.Count ? list[idx] : list[list.Count - 1];
                }
                W96DiscardTucked(p, drop, true);
            }
        }

        /// <summary>
        /// 끼워 넣은 카드를 버린다(조우 버린 더미로).
        /// 플레이어 카드 효과로 거미 신부를 사냥하다(52031)가 버려지면 강제 반응 피해 2.
        /// </summary>
        public void W96DiscardTucked(PlayerState p, Card card, bool fromPlayerEffect)
        {
            if (p == null || card == null) return;
            W96TuckedOf(p).Remove(card);
            card.Host = null;
            ResetCard(card);
            Say($"끼워 넣은 카드 {Josa.QEul(card.Name)} 버립니다.");
            ToEncounterDiscard(card);
            if (fromPlayerEffect && card.Def != null && card.Def.Code == "52031" &&
                !IsTextBlanked(card) && p.Identity != null && !GameEnded)
            {
                Say("거미 신부를 사냥하다 — 강제 반응: 아이덴티티가 피해 2점을 받습니다.");
                DealDamage(p.Identity, 2, false, "거미 신부를 사냥하다");
            }
            Ui.Refresh();
        }

        /// <summary>끼워 넣은 카드 중 하나를 고르게 한다. 취소하면 null.</summary>
        public Card W96PickTucked(PlayerState p, string title, string message, Func<Card, bool> filter = null)
        {
            var cands = W96TuckedOf(p).Where(c => filter == null || filter(c)).ToList();
            if (cands.Count == 0) return null;
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = title,
                    Message = message,
                    PreviewCode = "52001a",
                    CancelLabel = "취소"
                };
                foreach (Card c in cands) { prompt.Add($"'{c.Name}'"); prompt.Options[prompt.Options.Count - 1].CardCode = c.Def != null ? c.Def.Code : null; }
                int idx = Choose(prompt);
                return idx >= 0 && idx < cands.Count ? cands[idx] : null;
            }
        }

        // ────────────────────────────────────────── 실크 센스 반응

        /// <summary>실크 센스 — 격파·해결한 카드를 조우 버린 더미에서 끼워 넣을지 묻는다.</summary>
        public void W96OfferSilkSense(PlayerState p, Card card, string what)
        {
            if (GameEnded || p == null || card == null) return;
            // 2026-12-26 — 선택 반응이라 공개 과정 중이면 강제 반응 뒤로 연기한다.
            if (TryDeferRevealResponse("실크 센스", what + " 뒤",
                    () => { W96OfferSilkSenseNow(p, card, what); return true; }))
                return;
            W96OfferSilkSenseNow(p, card, what);
        }

        private void W96OfferSilkSenseNow(PlayerState p, Card card, string what)
        {
            if (GameEnded || p == null || card == null) return;
            if (!W96IsSilkPlayer(p) || p.Defeated) return;
            if (p.Identity != null && IsTextBlanked(p.Identity)) return;
            if (!EncounterDiscard.Contains(card)) return;   // 승리 영역 등으로 갔으면 대상 아님
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "실크 센스",
                    Message = $"{what} {Josa.QEul(card.Name)} 조우 버린 더미에서 아이덴티티 아래에 끼워 넣을까요?",
                    PreviewCode = "52001a",
                    CancelLabel = "넘어간다"
                };
                prompt.Add("반응 사용 — 끼워 넣는다");
                if (Choose(prompt) != 0) return;
            }
            // 아이덴티티 능력(플레이어 카드 효과)이므로 의무(52028) 우회 대상이다.
            W96TuckUnderIdentity(p, card, "실크 센스", true);
        }

        public void W96AfterMinionDefeated(Card minion, PlayerState credit)
        {
            W96OfferSilkSense(credit, minion, "격파한 하수인");
        }

        public void W96AfterSideSchemeDefeated(Card scheme, PlayerState credit)
        {
            if (scheme != null && scheme.Def != null && scheme.Def.Kind == CardType.PlayerSideScheme) return;
            W96OfferSilkSense(credit, scheme, "격파한 부가 음모");
        }

        public void W96AfterTreacheryResolved(Card treachery, PlayerState resolver)
        {
            W96OfferSilkSense(resolver, treachery, "해결한 배반 카드");
        }

        // ────────────────────────────────────────── 사진 기억(52008)

        /// <summary>
        /// 사진 기억 — 공개하려는 카드와 같은 조우 세트인 끼워 넣은 카드가 있으면
        /// 소진해 두 카드를 바꾸고 끼워져 있던 카드를 대신 공개한다. 교체했으면 true.
        /// </summary>
        public bool W96OfferEideticMemory(Card revealing)
        {
            if (GameEnded || revealing == null || revealing.Def == null) return false;
            PlayerState p = Active;
            if (!W96IsSilkPlayer(p) || p.Defeated) return false;
            Card memory = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "52008" &&
                !c.Exhausted && !IsTextBlanked(c));
            if (memory == null) return false;
            var cands = W96TuckedOf(p).Where(c => W96SameSet(c, revealing)).ToList();
            if (cands.Count == 0) return false;
            Card pick;
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "사진 기억",
                    Message = $"{Josa.QEul(revealing.Name)} 공개하려 합니다. 사진 기억을 소진해 같은 조우 세트인 끼워 넣은 카드와 바꿀까요?",
                    PreviewCode = "52008",
                    CancelLabel = "사용하지 않음"
                };
                foreach (Card c in cands) { prompt.Add($"'{c.Name}'와 바꾼다"); prompt.Options[prompt.Options.Count - 1].CardCode = c.Def != null ? c.Def.Code : null; }
                int idx = Choose(prompt);
                if (idx < 0 || idx >= cands.Count) return false;
                pick = cands[idx];
            }
            memory.Exhausted = true;
            W96TuckedOf(p).Remove(pick);
            pick.Host = null;
            Say($"사진 기억: '{revealing.Name}' 대신 끼워 넣었던 {Josa.QEul(pick.Name)} 공개합니다.");
            // 공개하려던 카드는 플레이어 카드 효과로 끼워지므로 의무(52028) 우회 대상이다.
            W96TuckUnderIdentity(p, revealing, "사진 기억", true);
            RevealDrawnEncounterCard(pick, "사진 기억");
            Ui.Refresh();
            return true;
        }

        // ────────────────────────────────────────── 의무(52028)

        /// <summary>실크 센스 과부하 공개 — 실크 플레이어에게 주고 플레이 영역에 남긴다.</summary>
        public bool W96ResolveObligation(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "52028") return false;
            PlayerState silk = W96SilkPlayer ?? Active;
            using (As(silk))
            {
                c.Zone = Zone.Play;
                c.Owner = silk;
                if (!silk.Play.Contains(c)) silk.Play.Add(c);
                Say("의무 카드: 실크 센스 과부하 — 신디 문 플레이어에게 갑니다. 플레이어 카드 효과로 아이덴티티 아래에 끼워 넣을 카드가 대신 이 카드 아래에 끼워집니다.");
                Ui.Refresh();
            }
            return true;
        }

        /// <summary>의무 아래 2장 이상이면 버릴지 묻는다(2장=버림, 3장 이상=게임에서 제거).</summary>
        public void W96CheckOverload(Card overload)
        {
            if (overload == null || GameEnded) return;
            List<Card> under;
            if (!W96ObligationTucked.TryGetValue(overload, out under) || under.Count < 2) return;
            PlayerState owner = ControllerOf(overload) ?? W96SilkPlayer ?? Active;
            bool remove = under.Count >= 3;
            using (As(owner))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "실크 센스 과부하",
                    Message = remove
                        ? $"의무 아래 끼워 넣은 카드가 {under.Count}장입니다. 이 의무를 게임에서 제거할까요?"
                        : "의무 아래 끼워 넣은 카드가 2장입니다. 이 의무를 버릴까요?",
                    PreviewCode = "52028",
                    CancelLabel = "넘어간다"
                };
                prompt.Add(remove ? "게임에서 제거한다" : "버린다");
                if (Choose(prompt) != 0) return;
            }
            W96RemoveOverload(overload, remove);
        }

        public void W96RemoveOverload(Card overload, bool removeFromGame)
        {
            List<Card> under;
            if (W96ObligationTucked.TryGetValue(overload, out under))
            {
                foreach (Card c in under.ToList())
                {
                    c.Host = null;
                    ResetCard(c);
                    ToEncounterDiscard(c);
                }
                under.Clear();
                W96ObligationTucked.Remove(overload);
            }
            PlayerState owner = ControllerOf(overload);
            if (owner != null) owner.Play.Remove(overload);
            foreach (PlayerState p in Players) p.Play.Remove(overload);
            overload.Host = null;
            ResetCard(overload);
            if (removeFromGame)
            {
                overload.Zone = Zone.Removed;
                Say("실크 센스 과부하를 게임에서 제거합니다. 아래 끼워 넣었던 카드는 조우 버린 더미로 갑니다.");
            }
            else
            {
                Say("실크 센스 과부하를 버립니다. 아래 끼워 넣었던 카드는 조우 버린 더미로 갑니다.");
                ToEncounterDiscard(overload);
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 방어 난입·반응

        /// <summary>거미 반사신경(52012) 방어 보정 제안.</summary>
        public void W96AddDefenseOffers(List<ReactionOffer> offers, int[] box)
        {
            if (offers == null || box == null) return;
            offers.Add(new ReactionOffer
            {
                Name = "거미 반사신경",
                Label = "방어 +(같은 세트 끼워 넣은 카드 수)",
                Detail = "거미 반사신경 (플레이 영역)",
                Code = "52012",
                Title = "거미 반사신경",
                MessageOf = () =>
                {
                    Card attacker = V38LastAttacker;
                    int n = attacker == null ? 0 : W96TuckedSameSetCount(Active, attacker);
                    return $"거미 반사신경을 소진해 이번 공격에 방어 +{n}을 얻을까요? (방어력 {box[0]} → {box[0] + n}) 이 공격 뒤 조우 버린 더미 맨 위 카드를 끼워 넣습니다.";
                },
                Available = () =>
                {
                    if (GameEnded || Form != Form.Hero || !W96IsSilkPlayer(Active)) return false;
                    return Play.Any(c => c.Def != null && c.Def.Code == "52012" && !c.Exhausted && !IsTextBlanked(c));
                },
                Use = () =>
                {
                    Card reflex = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "52012" &&
                        !c.Exhausted && !IsTextBlanked(c));
                    if (reflex == null) return false;
                    reflex.Exhausted = true;
                    Card attacker = V38LastAttacker;
                    int n = attacker == null ? 0 : W96TuckedSameSetCount(Active, attacker);
                    box[0] += n;
                    W96ReflexPending.Add(Active);
                    // 큰 변경 — 간접 전환 시 소진 복원 + 끼워 넣기 후속 취소(이중 이득 방지).
                    PlayerState reflexOwner = Active;
                    RecordDefenseRestore("거미 반사신경", () =>
                    {
                        reflex.Exhausted = false;
                        W96ReflexPending.Remove(reflexOwner);
                    });
                    Say($"거미 반사신경: 이번 공격에 방어 +{n} (총 {box[0]})");
                    return true;
                }
            });
        }

        /// <summary>
        /// 히어로 방어 뒤 — 거미 반사신경 후속(맨 위 카드 끼워 넣기)과
        /// "자꾸 왜 자기를 때려!"(52016, 피해 0이면 DEF만큼 반격).
        /// </summary>
        public void W96AfterHeroDefended(Card attacker, int actualDamage, int defense)
        {
            if (GameEnded) return;
            PlayerState p = Active;
            if (W96ReflexPending.Remove(p) && W96IsSilkPlayer(p))
            {
                Card top = EncounterDiscard.Count > 0 ? EncounterDiscard[EncounterDiscard.Count - 1] : null;
                if (top != null)
                    W96TuckUnderIdentity(p, top, "거미 반사신경", true);
                else
                    Say("거미 반사신경: 조우 버린 더미가 비어 끼워 넣을 카드가 없습니다.");
            }
            if (actualDamage > 0 || attacker == null || !Enemies.Contains(attacker)) return;
            if (Form != Form.Hero || defense <= 0) return;
            Card quip = HandLikeCards().FirstOrDefault(c => c.Def != null && c.Def.Code == "52016");
            if (quip == null || !CanAfford(ComputeCost(quip.Def))) return;
            var prompt = new ChoicePrompt
            {
                Title = "\"자꾸 왜 자기를 때려!\"",
                Message = $"피해를 받지 않았습니다. 비용 {ComputeCost(quip.Def)}를 내고 {attacker.Name}에게 방어력({defense})만큼 피해를 줄까요?",
                PreviewCode = "52016",
                CancelLabel = "넘어간다"
            };
            prompt.Add($"사용한다 — 피해 {defense}");
            if (Choose(prompt) != 0) return;
            if (!PayThenDiscard(quip, "\"자꾸 왜 자기를 때려!\"", ComputeCost(quip.Def))) return;
            Say($"\"자꾸 왜 자기를 때려!\": {attacker.Name}에게 피해 {defense}점");
            // 구간52 E5/A5 — (attack) 라벨 반응 이벤트라 공용 공격 경로를 타 보복이 발동하고,
            //   해결 중인 공격 이벤트로 표시해 공격 대상 기록도 남긴다(수동 지불 경로라 직접 설정).
            Card prevResolving = ResolvingEventCard;
            LastAttackEventTarget = null; LastAttackEventTargets.Clear();
            HeroStrikeJarnOffered.Clear(); HeroStrikeFuryOffered = false; CrewTauntOfferedThisEvent = false;
            W83HorseWingOfferedThisEvent.Clear();
            ResolvingEventCard = quip;
            try { StrikeAndRetaliate(Identity, attacker, defense, "\"자꾸 왜 자기를 때려!\"", defense >= 3); }
            finally { ResolvingEventCard = prevResolving; }
            if (!GameEnded) Wave1BAfterHeroAttackEvent(quip);
        }

        // ────────────────────────────────────────── 피해 대신 받기·방지

        /// <summary>
        /// 스칼렛 스파이더(52013) 대신 받기 · 에너지 방패(52018) 방지.
        /// 강인함 처리 뒤에 호출된다. 피해를 전부 처리했으면 true.
        /// </summary>
        public bool W96InterceptDamage(Card target, ref int amount, string source)
        {
            if (target == null || amount <= 0 || GameEnded) return false;

            // 52013 스칼렛 스파이더 — 다른 [[웹 워리어]] 캐릭터가 받을 피해를 대신 받는다.
            // 구간52 A3 — "another [[Web-Warrior]] character": 아군(아이덴티티·동료)만 대상.
            bool friendlyTarget = Players.Any(p => p != null && (p.Identity == target ||
                p.Play.Any(c => c == target && c.Def != null && c.Def.Kind == CardType.Ally)));
            if (!W96RedirectGuard && friendlyTarget && HasTrait(target, "Web-Warrior"))
            {
                foreach (PlayerState p in Players)
                foreach (Card scarlet in p.Play.Where(c => c.Def != null && c.Def.Code == "52013" &&
                        !IsTextBlanked(c)).ToList())
                {
                    if (scarlet == target) continue;
                    bool use;
                    using (As(p))
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "스칼렛 스파이더",
                            Message = $"{Josa.Iga(target.Name)} 피해 {amount}점을 받으려 합니다. 스칼렛 스파이더가 대신 받을까요?",
                            PreviewCode = "52013",
                            CancelLabel = "넘어간다"
                        };
                        prompt.Add("대신 받는다");
                        use = Choose(prompt) == 0;
                    }
                    if (!use) continue;
                    Say($"스칼렛 스파이더: {target.Name} 대신 피해 {amount}점을 받습니다.");
                    W96RedirectGuard = true;
                    try { DealDamage(scarlet, amount, false, source); }
                    finally { W96RedirectGuard = false; }
                    amount = 0;
                    return true;
                }
            }

            // 52018 에너지 방패 — [energy] 자원 X개를 소비해 X점 방지.
            Card shield = target.Attachments.FirstOrDefault(a => a.Def != null &&
                a.Def.Code == "52018" && !IsTextBlanked(a));
            if (shield != null)
            {
                PlayerState controller = shield.Owner != null && Players.Contains(shield.Owner)
                    ? shield.Owner : Active;
                int prevented = 0;
                using (As(controller))
                {
                    while (prevented < amount && W96CanSpendResource("energy"))
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "에너지 방패",
                            Message = $"{Josa.Iga(target.Name)} 피해 {amount}점을 받으려 합니다. [energy] 자원을 소비해 소비한 개수만큼 방지할까요? (지금까지 방지 {prevented})",
                            PreviewCode = "52018",
                            CancelLabel = prevented > 0 ? "그만둔다" : "사용하지 않음"
                        };
                        prompt.Add("[energy] 자원 소비 — 소비한 개수만큼 방지");
                        if (Choose(prompt) != 0) break;
                        // 구간52 E6 — 아이콘이 2개인 카드(에너지 등)는 자원 2개를 생성하므로
                        //   실제로 낸 자원 개수만큼 방지한다(X 소비 → X점 방지).
                        int paid = W96SpendResourceValue("energy", "에너지 방패",
                                "[energy] 자원을 소비해 소비한 개수만큼 피해를 방지합니다.", shield.Def);
                        if (paid <= 0) break;
                        prevented = Math.Min(amount, prevented + paid);
                    }
                }
                if (prevented > 0)
                {
                    amount -= prevented;
                    Say($"에너지 방패: 피해 {prevented}점을 방지합니다. (남은 피해 {amount})");
                    if (amount <= 0) return true;
                }
            }
            return false;
        }

        // ────────────────────────────────────────── 암약 난입

        /// <summary>
        /// 적이 암약하려 할 때 — 싸울 준비 완료(52019)·탐사 보도(52024) 난입.
        /// 원래 암약 활성화를 중단했으면 true.
        /// </summary>
        public bool W96OfferSchemeInterrupt(Card enemy)
        {
            if (GameEnded || enemy == null) return false;
            PlayerState p = Active;
            if (p == null || p.Defeated || p.Form != Form.AlterEgo) return false;

            // 52024 탐사 보도 — 일상 난입: 활성화 취소 + 혼란. 팀업 조건 포함.
            Card scoop = p.Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "52024");
            if (scoop != null && W63TeamUpCharactersInPlay("52024"))
            {
                using (As(p))
                {
                    if (CanAfford(ComputeCost(scoop.Def)))
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "탐사 보도",
                            Message = $"{Josa.Iga(enemy.Name)} 암약하려 합니다. 비용 {ComputeCost(scoop.Def)}를 내고 활성화를 취소하고 그 적을 혼란 상태로 만들까요?",
                            PreviewCode = "52024",
                            CancelLabel = "넘어간다"
                        };
                        prompt.Add("사용한다 — 활성화 취소·혼란");
                        if (Choose(prompt) == 0 &&
                            PayThenDiscard(scoop, "탐사 보도", ComputeCost(scoop.Def)))
                        {
                            Say($"탐사 보도: {enemy.Name}의 활성화를 취소하고 혼란 상태로 만듭니다.");
                            AddStatus(enemy, Status.Confused, "혼란");
                            Ui.Refresh();
                            return true;
                        }
                    }
                }
            }

            // 52019 싸울 준비 완료 — 버리고 히어로 형태로 바꿔 그 적이 대신 공격한다.
            Card ready = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "52019" &&
                !IsTextBlanked(c));
            if (ready != null)
            {
                bool use;
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "싸울 준비 완료",
                        Message = $"{Josa.Iga(enemy.Name)} 암약하려 합니다. 싸울 준비 완료를 버리고 히어로 형태로 바꿔 그 적이 대신 당신을 공격하게 할까요?",
                        PreviewCode = "52019",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("사용한다 — 히어로 형태로 전환·공격 받기");
                    use = Choose(prompt) == 0;
                }
                if (use)
                {
                    using (As(p))
                    {
                        DiscardFromPlay(ready, "싸울 준비 완료");
                        p.Form = Form.Hero;
                        RecalcIdentity();
                        Say($"싸울 준비 완료: 히어로 형태로 바꿉니다. {Josa.Iga(enemy.Name)} 대신 공격합니다.");
                        Ui.Refresh();
                        if (enemy == Villain)
                        {
                            VillainAttacks("싸울 준비 완료");   // 활성화 뒤 처리는 VillainAttacks 공용 경로
                        }
                        else
                        {
                            MinionAttack(enemy, false, true, 0, true);
                            SmMinionActivationProceeded = true;   // 활성화 뒤 반응이 이어지게
                        }
                        AfterPreparationTriggered(ready, p);   // 구간10 근사1 — 대신 공격까지 해결한 뒤
                    }
                    return true;
                }
            }
            return false;
        }

        // ────────────────────────────────────────── 기본 공격·저지 보정

        /// <summary>거미 발톱(52011) — 기본 공격 난입: 같은 세트 끼워 넣은 카드 수만큼 ATK+, 관통.</summary>
        public int W96OfferSpiderClaws(Card target, ref bool piercing)
        {
            if (GameEnded || target == null || !W96IsSilkPlayer(Active) || Form != Form.Hero) return 0;
            Card claws = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "52011" &&
                !c.Exhausted && !IsTextBlanked(c));
            if (claws == null) return 0;
            int n = W96TuckedSameSetCount(Active, target);
            var prompt = new ChoicePrompt
            {
                Title = "거미 발톱",
                Message = $"거미 발톱을 소진해 이번 공격에 공격력 +{n}과 관통을 얻을까요?",
                PreviewCode = "52011",
                CancelLabel = "사용하지 않음"
            };
            prompt.Add($"사용한다 — 공격력 +{n}·관통");
            if (Choose(prompt) != 0) return 0;
            claws.Exhausted = true;
            piercing = true;
            Say($"거미 발톱: 이번 공격 공격력 +{n}, 관통을 얻습니다.");
            return n;
        }

        /// <summary>한 수 위(52010) — 기본 저지 난입: 같은 세트 끼워 넣은 카드 수만큼 THW+.</summary>
        public int W96OfferOutwit(Card scheme)
        {
            if (GameEnded || scheme == null || !W96IsSilkPlayer(Active) || Form != Form.Hero) return 0;
            Card outwit = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "52010" &&
                !c.Exhausted && !IsTextBlanked(c));
            if (outwit == null) return 0;
            int n = W96TuckedSameSetCount(Active, scheme);
            var prompt = new ChoicePrompt
            {
                Title = "한 수 위",
                Message = $"한 수 위를 소진해 이번 저지에 저지력 +{n}을 얻을까요?",
                PreviewCode = "52010",
                CancelLabel = "사용하지 않음"
            };
            prompt.Add($"사용한다 — 저지력 +{n}");
            if (Choose(prompt) != 0) return 0;
            outwit.Exhausted = true;
            Say($"한 수 위: 이번 저지 저지력 +{n}");
            return n;
        }

        // ────────────────────────────────────────── 비용·자원

        /// <summary>스파이더 바이트(52014) — 조종하는 [[테크]] 카드 1장마다 비용 -1.</summary>
        public int W96CostReduction(CardDef def)
        {
            if (def == null || def.Code != "52014") return 0;
            int n = Play.Count(c => c.Def != null && HasTrait(c, "Tech"));
            n += Play.SelectMany(c => c.Attachments).Count(a => a.Def != null && HasTrait(a, "Tech"));
            if (Identity != null)
                n += Identity.Attachments.Count(a => a.Def != null && HasTrait(a, "Tech"));
            return n;
        }

        public bool W96CanSpendResource(string type)
        {
            return BuildPaymentOptions(null).Any(o => o.Type == type || o.Type == "wild");
        }

        /// <summary>지정 자원 1개 소비(Wave91Cards.W91SpendResource 패턴).</summary>
        public bool W96SpendResource(string type, string title, string message, CardDef preview)
        {
            return W96SpendResourceValue(type, title, message, preview) > 0;
        }

        /// <summary>지정 자원을 소비하고 실제로 낸 자원 개수를 돌려준다(아이콘 2개 카드 = 2).
        /// 구간52 E6 — 에너지 방패의 X 소비 계산용. 취소·실패면 0.</summary>
        public int W96SpendResourceValue(string type, string title, string message, CardDef preview)
        {
            var opts = BuildPaymentOptions(null)
                .Where(o => o.Type == type || o.Type == "wild").ToList();
            if (opts.Count == 0) return 0;
            var req = new PaymentRequest
            {
                Title = title,
                Message = message,
                Card = preview,
                Cost = 1,
                RequireMix = type == "energy" ? "e" : type == "mental" ? "m" : "p",
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return 0;
            int paid = pay.Used.Where(o => o.Type == type || o.Type == "wild").Sum(o => o.Value);
            ApplyPayment(pay, 1);
            return paid;
        }

        // ────────────────────────────────────────── 몰룬·아틀라스 수치

        /// <summary>몰룬(52029) — 끼워 넣은 카드 1장마다 공격 +1.</summary>
        public int W96MinionAtkBonus(Card minion)
        {
            if (minion == null || minion.Def == null || minion.Def.Code != "52029") return 0;
            if (IsTextBlanked(minion)) return 0;
            return W96TotalTucked;
        }

        /// <summary>몰룬(52029) — 끼워 넣은 카드 1장마다 암약 +1.</summary>
        public int W96MinionSchBonus(Card enemy)
        {
            if (enemy == null || enemy.Def == null || enemy.Def.Code != "52029") return 0;
            if (IsTextBlanked(enemy)) return 0;
            return W96TotalTucked;
        }

        public Card W96AtlasInPlay =>
            Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "52035");

        /// <summary>아틀라스 성장 카운터 배치 + 무적으로 성장(52036) 패배 조건 검사.</summary>
        public void W96PlaceGrowth(Card atlas, int n, string source)
        {
            if (atlas == null || n <= 0) return;
            atlas.Counters += n;
            Say($"{source}: 아틀라스에게 성장 카운터 {n}개를 놓습니다. (총 {atlas.Counters}개, 체력 +{atlas.Counters * 2})");
            W96CheckGrowInvulnerable();
            Ui.Refresh();
        }

        public void W96CheckGrowInvulnerable()
        {
            if (GameEnded) return;
            Card scheme = SideSchemes.FirstOrDefault(s => s.Def != null && s.Def.Code == "52036" &&
                !IsTextBlanked(s));
            Card atlas = W96AtlasInPlay;
            if (scheme != null && atlas != null && atlas.Counters >= 10)
                Lose("무적으로 성장: 아틀라스의 성장 카운터가 10개 이상이 되어 패배했습니다.");
        }

        /// <summary>아틀라스 강제 반응 — 빌런 단계가 끝난 뒤 성장 카운터 1개.</summary>
        public void W96EndOfVillainPhase()
        {
            if (GameEnded) return;
            Card atlas = W96AtlasInPlay;
            if (atlas != null && !IsTextBlanked(atlas))
                W96PlaceGrowth(atlas, 1, "아틀라스 — 강제 반응");
        }

        // ────────────────────────────────────────── 동료 등장·기본 능력

        /// <summary>스파이더우먼(52033) — [[웹 워리어]] 동료가 등장한 뒤 적 하나에게 피해 1.</summary>
        public void W96OnAllyEntered(Card ally)
        {
            if (GameEnded || ally == null || ally.Def == null) return;
            if (!HasTrait(ally, "Web-Warrior")) return;
            foreach (PlayerState p in Players)
            {
                Card woman = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "52033" &&
                    !IsTextBlanked(c));
                if (woman == null) continue;
                if (Enemies.Count() == 0) continue;
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "스파이더우먼",
                        Message = $"[[웹 워리어]] 동료 {Josa.QIga(ally.Name)} 등장했습니다. 적 하나에게 피해 1점을 줄까요?",
                        PreviewCode = "52033",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("반응 사용 — 피해 1");
                    if (Choose(prompt) != 0) continue;
                    Card target = PickEnemy("스파이더우먼 — 피해 1", true, true, true);
                    if (target != null)
                    {
                        Say($"스파이더우먼: {target.Name}에게 피해 1점");
                        DealDamage(target, 1, false, "스파이더우먼");
                    }
                }
            }
        }

        /// <summary>스파이더맨 2099(52032) — 기본 능력 사용 뒤 [[웹 워리어]] 동료 1명을 소유자 손으로.</summary>
        public void W96AfterAllyBasicPower(Card ally)
        {
            if (GameEnded || ally == null || ally.Def == null || ally.Def.Code != "52032") return;
            if (IsTextBlanked(ally)) return;
            PlayerState controller = ControllerOf(ally) ?? Active;
            var cands = AllPlay.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Ally &&
                HasTrait(c, "Web-Warrior")).ToList(); // 영속 제외
            if (cands.Count == 0) return;
            using (As(controller))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "스파이더맨 2099",
                    Message = "기본 능력을 사용했습니다. 플레이 영역의 [[웹 워리어]] 동료 1명을 소유자의 손으로 되돌릴까요?",
                    PreviewCode = "52032",
                    CancelLabel = "넘어간다"
                };
                foreach (Card c in cands) { prompt.Add($"{Josa.QEul(c.Name)} 손으로 되돌린다"); prompt.Options[prompt.Options.Count - 1].CardCode = c.Def != null ? c.Def.Code : null; }
                int idx = Choose(prompt);
                if (idx < 0 || idx >= cands.Count) return;
                Card pick = cands[idx];
                PlayerState owner = pick.Owner != null && Players.Contains(pick.Owner) ? pick.Owner : controller;
                if (AllyLeavesPlay(pick, "손")) { Ui.Refresh(); return; }
                foreach (PlayerState p in Players) p.Play.Remove(pick);
                foreach (Card a in pick.Attachments.ToList())
                {
                    pick.Attachments.Remove(a);
                    a.Host = null;
                    DiscardFromPlay(a, "스파이더맨 2099");
                }
                ResetCard(pick);
                pick.Zone = Zone.Hand;
                EnterHand(owner, pick);
                Say($"스파이더맨 2099: {Josa.QEul(pick.Name)} 소유자의 손으로 되돌립니다.");
                Ui.Refresh();
            }
        }

        // ────────────────────────────────────────── 특성 부여·특수 능력

        /// <summary>유기 거미줄(52009) — 라운드 끝까지 [[비행]].</summary>
        public bool W96GrantedTrait(Card c, string key)
        {
            if (c == null || !string.Equals(key, "Aerial", StringComparison.OrdinalIgnoreCase)) return false;
            foreach (PlayerState p in Players)
            {
                if (p.Identity != c) continue;
                int round;
                return W96AerialRound.TryGetValue(p, out round) && round == Round;
            }
            return false;
        }

        /// <summary>실크 히어로 능력은 반응(실크 센스)이라 자동 제시된다고 안내한다.</summary>
        public bool W96HeroSpecial()
        {
            if (!W96IsSilkPlayer(Active)) return false;
            if (Form != Form.Hero)
            {
                Say("실크 센스는 히어로 형태의 반응 능력입니다. 하수인·부가 음모를 격파하거나 배반 카드를 해결한 뒤 자동으로 제시됩니다.");
                return true;
            }
            Say($"실크 센스: 하수인·부가 음모를 격파하거나 배반 카드를 해결한 뒤 그 카드를 끼워 넣을 수 있습니다. (지금 끼워 넣은 카드 {W96TuckedCount(Active)}장)");
            Ui.Refresh();
            return true;
        }

        /// <summary>신디 문 일상 행동 — 끼워 넣은 카드 1장을 버리고 카드 2장 뽑기(라운드당 1회).</summary>
        public bool W96AlterEgoSpecial()
        {
            if (!W96IsSilkPlayer(Active)) return false;
            if (Form != Form.AlterEgo)
            {
                Say("신디 문 능력은 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (Identity != null && IsTextBlanked(Identity))
            {
                Say("신디 문: 아이덴티티 본문이 무효입니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            int usedRound;
            if (W96CindyActionRound.TryGetValue(Active, out usedRound) && usedRound == Round)
            {
                Say("신디 문: 이 능력은 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (W96TuckedCount(Active) == 0)
            {
                Say("신디 문: 버릴 끼워 넣은 카드가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Card pick = W96PickTucked(Active, "신디 문",
                "끼워 넣은 카드 1장을 버리고 카드 2장을 뽑습니다. 버릴 카드를 고르세요.");
            if (pick == null) return true;
            W96CindyActionRound[Active] = Round;
            W96DiscardTucked(Active, pick, true);
            Say("신디 문: 카드 2장을 뽑습니다.");
            DrawToHand(2);
            Ui.Refresh();
            return true;
        }
    }
}
