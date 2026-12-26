using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 10 구간 F — 헤라클레스 영웅 팩(코드 59, 팩 hercules) 공용 상태·수치·반응 훅.
    /// 카드별 효과는 Wave106Cards.cs, 등록은 Cards/Handlers/Wave106Handlers.cs.
    /// 데이터는 tools/wave10_59_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// 핵심 메커니즘: 과업 덱(59002~59004)·선물 덱(59005~59007) 특수 덱.
    /// 셋업에서 각각 섞어 따로 빼 두고(SetAside), 일상 형태 행동으로 과업 맨 위를 공개하며,
    /// 과업이 승리 영역에 들어가면 속죄(59001a) 반응으로 선물 맨 위를 플레이 영역에 놓는다.
    /// 과업이 승리 영역행이 아닌 방식으로 플레이를 떠나면 과업 덱 맨 아래로 돌아간다(공식 FAQ).
    ///
    /// ── 공용 파일 훅 호출 지점 (중앙 병합 담당) ──
    ///  1. Game.cs 셋업(W95HeroSetup 옆):               W106HeroSetup(player);
    ///     PlayerActions.cs HeroSpecial/AlterEgoSpecial: if (W106HeroSpecial()) return;
    ///                                                  if (W106AlterEgoSpecial()) return;
    ///  2. Game.cs DealDamage 피해 적용 직전:           if (W106LaborDamageImmune(target, source)) return 0;
    ///                                                  // 히드라를 처치하라(59002) 장착 하수인은 헤라클레스 공격만
    ///     Game.cs RemoveThreat 시작:                   if (W106BlocksThreatRemoval(scheme, via)) { Say(...); return; }
    ///                                                  // 파토스를 구현하라(59003) 장착 음모는 헤라클레스 저지만
    ///     PlayerActions.cs 저지 2곳 assault 판정:      || W106SchemeHasAssault(scheme)
    ///  3. VillainPhase.cs AttackPlayer 시작:           targetedAlly = W106RedirectVillainAttack(attacker, targetedAlly);
    ///                                                  // 인류를 보호하라(59004) 빌런 공격을 동료로
    ///     VillainPhase.cs MinionAttack 공격 대상 확정: targetedAlly = W106RedirectMinionAttack(minion, targetedAlly);
    ///                                                  // 아마데우스 조(59008) 하수인 공격을 자신으로
    ///     VillainPhase.cs AttackPlayerCore 방어 선택 전: amount = W106OfferHelm(amount, attacker);
    ///                                                  // 헤라클레스의 투구(59015)
    ///     VillainPhase.cs 히어로 방어 모드:            W106OfferGauntlets();   // 헤라클레스의 건틀릿(59013)
    ///     VillainPhase.cs AttackPlayer 말미:           W106AfterEnemyAttack(attacker, targetedAlly);
    ///                                                  // 59004 과업 카운터 · 아레스의 도끼(59039) 버리기 · 방어 보복
    ///  4. Players.cs HeroRetaliate:                    v += G.W106HeroRetaliateBonus();  // 페르세우스의 방패+건틀릿
    ///     Players.cs HeroThw/HeroAtk/HeroDef_:         v += G.W106StatBonus(Identity);   // 올림푸스의 사자(59016)
    ///     Game.cs RecalcIdentity 체력 합산:            hp += W106HeroHpBonus();          // 선물 체력 +2/+1/+1
    ///     Game.cs AddStatus 침착 판정:                 || W106IsSteady(target)           // 네메아 사자 가죽(59005)
    ///     Game.cs 동료 최대 체력 재계산:               bonus += W106AllyHpBonus(ally);   // 나모라(59019)
    ///  5. PlayerActions.cs 히어로 기본 공격 수치 확정:  atkValue += W106OfferGoldenMace(ref wave3Overkill);
    ///                                                  if (W106BasicAttackPiercing()) wave3Piercing = true;
    ///     PlayerActions.cs StrikeAndRetaliate 격파 큐: W106OfferPrinceOfPower(excess);   // 힘의 왕자(59017)
    ///     PlayerActions.cs 동료 기본 공격 선언 직후:    W106OfferDeathcry(ally);          // 데스크라이(59018)
    ///     Game.cs 동료 결과 피해 계산:                 amount -= W106AllyConseqReduction(ally);
    ///     PlayerActions.cs 동료 기본 저지 뒤:          W106AfterAllyThwart(ally);        // 토르(59020) 강제 반응
    ///  6. PlayerActions.cs ComputeCost:                c -= W106CostReduction(def);
    ///                                                  // 전투의 선물·아테나의 지혜·신병 모집·위협 평가
    ///     PlayerActions.cs PlayCardCore 카드 플레이 뒤: W106AfterCardPlayed(card, controller);
    ///                                                  // 신병 모집 할인 소모 · 길가메시(59025) 혼란 비용
    ///     PlayerActions.cs BuildPaymentOptions 말미:   W106AddResourceOptions(opts, playing);
    ///                                                  // 올림푸스(59012) 선물 수만큼 [wild] · 퀀캐리어(59034)
    ///     PlayerActions.cs ApplyPayment 분기:          else if (o.Source.StartsWith("w106")) W106ResourceUsed(o);
    ///     PlayerActions.cs InterruptOnly 집합에 추가:  "59021" (팀워크 — 난입 전용)
    ///     Wave63.cs W63OfferTeamwork 코드 목록:        59021을 33017과 같은 재판 별칭으로 추가
    ///                                                  (공격·저지 모두 — 06032 저지 전용 분기와 구분)
    ///  7. Encounter.cs ResolveObligation:              if (W106ResolveObligation(c)) { Ui.Refresh(); return; }
    ///                                                  // 아테나에게 호소(59035)를 헤라클레스에게
    ///     Wave71.cs W71PlayerSideSchemeReward default: if (W106PlayerSideSchemeReward(scheme, credit)) break;
    ///                                                  // 지원군 호출(59022) · 위협 평가(59028)
    ///     Encounter.cs SideSchemeBaseThreat 표:        59022 → 3[per_hero], 59028 → 2[per_hero]
    ///  8. Game.cs DefeatMinion 장착물 정리 전:         W106LaborHostDefeated(minion); W106OnCharacterDefeated();
    ///     Game.cs CompleteSideScheme 장착물 정리 전:   W106LaborHostDefeated(scheme);
    ///     Game.cs CompleteSideScheme 말미 버리기 가드: SetAside.Contains(scheme)이면 다시 넣지 않음
    ///                                                  // 만인 대 만인(59041) 따로 빼 두기 유지
    ///     Game.cs DefeatAlly 시작:                     W106BeforeAllyDefeated(ally);
    ///                                                  // "내 복수를 해줘!"(59024) 드로우 · 59041 위협
    ///     Game.cs DiscardFromPlay 시작:                if (W106TryDiscardLabor(c)) { Ui.Refresh(); return; }
    ///                                                  // 과업 이탈 시 과업 덱 맨 아래(FAQ)
    ///  9. VillainPhase.cs 하수인 암약 뒤:              W106AfterMinionSchemes(minion);   // 아레스(59036)
    ///     VillainPhase.cs 하수인 활성화 뒤:            W106AfterMinionActivation(minion);
    ///                                                  // 헤카테(59042)·키크노스(59043) 만인 대 만인 위협
    ///     StrikeAndRetaliate/W93AfterPlayerAttack 옆: W106AfterPlayerAttack(attacker, target, dealt);
    ///                                                  // 레르나 히드라(59037) 선택
    ///     Wave2.cs AttackHasPiercing/AttackHasRanged:  || W106EnemyAttackPiercing(attacker)
    ///                                                  || W106EnemyAttackRanged(attacker)  // 매료된 장교(59044)
    /// 10. Core.cs PackOwner "59" → "hercules" · Ui/Menu.cs 팩명 hercules · Progress.cs 해금
    ///     Game.cs TraitNameKo: Labor→과업, Gift→선물, Brute→투사, Eternal→이터널, Atlantis→아틀란티스
    ///     Deck.cs TeamUpPairs/TeamUpNames: 59026(헤라클레스+토르)
    ///     CardLookupTables HostPicks: 59024 → Ally, PlayerActions.cs needsHost에 59024 추가
    ///     모듈러 선택 풀: hercules_nemesis/hercules_labor_deck/hercules_gift_deck은
    ///     선택 가능 모듈러에서 제외하고 all_versus_all만 모듈러로 노출할 것.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 상태

        private readonly Dictionary<PlayerState, List<Card>> _w106LaborDecks =
            new Dictionary<PlayerState, List<Card>>();
        private readonly Dictionary<PlayerState, List<Card>> _w106GiftDecks =
            new Dictionary<PlayerState, List<Card>>();
        private readonly HashSet<PlayerState> _w106SetupDone = new HashSet<PlayerState>();
        private readonly Dictionary<PlayerState, int> _w106AtonementStamp =
            new Dictionary<PlayerState, int>();
        private readonly Dictionary<PlayerState, int> _w106GauntletRetaliate =
            new Dictionary<PlayerState, int>();
        private readonly HashSet<PlayerState> _w106HelmUsed = new HashSet<PlayerState>();
        private readonly Dictionary<Card, int> _w106DeathcryReduction =
            new Dictionary<Card, int>();
        private readonly Dictionary<PlayerState, int> _w106RecruitStamp =
            new Dictionary<PlayerState, int>();
        private readonly Dictionary<PlayerState, int> _w106ThreatStamp =
            new Dictionary<PlayerState, int>();
        private readonly Dictionary<PlayerState, HashSet<Card>> _w106ThreatCards =
            new Dictionary<PlayerState, HashSet<Card>>();

        // ══════════════════════════════════════════════ 판정

        public bool W106IsHercules(PlayerState p) =>
            p != null && p.HeroDef != null && p.HeroDef.Code == "59001a";

        public PlayerState W106HerculesPlayer() =>
            Players.FirstOrDefault(p => W106IsHercules(p) && !p.Defeated);

        public static bool W106Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        /// <summary>선택 반응 창 — 쓰면 true.</summary>
        public bool W106Ask(string title, string message, string code, string useLabel)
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

        /// <summary>후보 카드 1장 고르기(취소 가능하면 null).</summary>
        public Card W106PickCard(string title, List<Card> candidates, string previewCode,
            bool optional = false)
        {
            if (candidates == null || candidates.Count == 0) return null;
            if (candidates.Count == 1 && !optional) return candidates[0];
            var p = new ChoicePrompt
            {
                Title = title,
                Message = "카드를 고르세요.",
                PreviewCode = previewCode,
                CancelLabel = optional ? "넘어간다" : "취소",
                Cancelable = optional
            };
            foreach (Card c in candidates) p.Add(c.Name, c, c.Def.TypeName);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return null;
            return p.Options[i].Tag as Card;
        }

        // ══════════════════════════════════════════════ 셋업 — 과업/선물 덱

        /// <summary>헤라클레스 셋업: 과업 3장·선물 3장을 각각 섞어 따로 빼 둔다(인서트).</summary>
        public void W106HeroSetup(PlayerState player)
        {
            if (!W106IsHercules(player) || _w106SetupDone.Contains(player)) return;
            _w106SetupDone.Add(player);
            _w106LaborDecks[player] = W106MakeDeck(player, "59002", "59003", "59004");
            _w106GiftDecks[player] = W106MakeDeck(player, "59005", "59006", "59007");
            Say("헤라클레스: 과업 덱 3장과 선물 덱 3장을 섞어 따로 빼 둡니다.");
        }

        private List<Card> W106MakeDeck(PlayerState player, params string[] codes)
        {
            var deck = new List<Card>();
            foreach (string code in codes)
            {
                if (!CardDatabase.All.ContainsKey(code)) continue;
                Card c = NewCard(code);
                c.Owner = player;
                c.Zone = Zone.SetAside;
                deck.Add(c);
                if (!SetAside.Contains(c)) SetAside.Add(c);
            }
            Shuffle(deck);
            return deck;
        }

        /// <summary>셋업 훅이 연결되지 않았어도 일상 행동 시점에 한 번만 초기화한다.</summary>
        public void W106EnsureSetup(PlayerState player)
        {
            if (W106IsHercules(player) && !_w106SetupDone.Contains(player))
                W106HeroSetup(player);
        }

        public List<Card> W106LaborDeck(PlayerState p)
        {
            W106EnsureSetup(p);
            return p != null && _w106LaborDecks.TryGetValue(p, out List<Card> d)
                ? d : new List<Card>();
        }

        public List<Card> W106GiftDeck(PlayerState p)
        {
            W106EnsureSetup(p);
            return p != null && _w106GiftDecks.TryGetValue(p, out List<Card> d)
                ? d : new List<Card>();
        }

        /// <summary>플레이 영역에 있는 과업 카드(장착 포함). 없으면 null.</summary>
        public Card W106LaborInPlay(PlayerState p)
        {
            if (p == null) return null;
            Card direct = p.Play.FirstOrDefault(c => c != null && HasTrait(c, "Labor"));
            if (direct != null) return direct;
            var hosts = new List<Card>();
            if (p.Identity != null) hosts.Add(p.Identity);
            hosts.AddRange(p.Play);
            hosts.AddRange(Minions);
            hosts.AddRange(SideSchemes);
            if (Villain != null) hosts.Add(Villain);
            if (MainScheme != null) hosts.Add(MainScheme);
            foreach (Card h in hosts)
            {
                Card a = h.Attachments.FirstOrDefault(x => x != null && HasTrait(x, "Labor"));
                if (a != null) return a;
            }
            return null;
        }

        /// <summary>조종 중인 선물 수. 아테나에게 호소(59035)가 있으면 0으로 취급한다.</summary>
        public int W106GiftCount(PlayerState p)
        {
            if (p == null) return 0;
            if (p.Play.Any(c => W106Code(c, "59035"))) return 0;
            return p.Play.Count(c => c != null && HasTrait(c, "Gift") && !IsTextBlanked(c));
        }

        /// <summary>선물 상시 보너스 판정 — 의무(59035)와 무관하게 실제 존재를 본다.</summary>
        public bool W106GiftInPlay(PlayerState p, string code) =>
            p != null && p.Play.Any(c => W106Code(c, code) && !IsTextBlanked(c));

        // ══════════════════════════════════════════════ 과업 공개·완료

        /// <summary>일상 형태 행동: 과업이 없으면 과업 덱 맨 위를 공개한다(소진 비용 없음).</summary>
        public bool W106AlterEgoSpecial()
        {
            if (!W106IsHercules(Active)) return false;
            if (Form != Form.AlterEgo)
            {
                Say("헤라클레스의 새로운 과업: 일상 형태에서만 사용할 수 있습니다.");
                return true;
            }
            W106RevealLabor(Active);
            return true;
        }

        /// <summary>히어로 형태 특별 행동은 없다(속죄는 반응). 헤라클레스면 true로 가로챈다.</summary>
        public bool W106HeroSpecial() => W106IsHercules(Active);

        public void W106RevealLabor(PlayerState p)
        {
            if (GameEnded || !W106IsHercules(p)) return;
            W106EnsureSetup(p);
            if (W106LaborInPlay(p) != null)
            {
                Say("헤라클레스의 새로운 과업: 이미 플레이 영역에 과업 카드가 있습니다.");
                return;
            }
            List<Card> deck = W106LaborDeck(p);
            if (deck.Count == 0)
            {
                Say("헤라클레스의 새로운 과업: 과업 덱에 남은 카드가 없습니다.");
                return;
            }
            Card labor = deck[0];
            bool ok;
            using (As(p))
            {
                switch (labor.Def.Code)
                {
                    case "59002": ok = W106RevealHydraLabor(p, labor); break;
                    case "59003": ok = W106RevealPathosLabor(p, labor); break;
                    case "59004": ok = W106RevealProtectLabor(p, labor); break;
                    default: ok = false; break;
                }
            }
            if (!ok)
            {
                // 공식 FAQ: 공개 시 대상을 찾지 못하면 과업 덱 맨 아래로.
                deck.Remove(labor);
                deck.Add(labor);
                Say($"{labor.Name}: 대상을 찾지 못해 과업 덱 맨 아래로 돌아갑니다.");
            }
            Ui.Refresh();
        }

        private void W106TakeLaborFromDeck(PlayerState p, Card labor)
        {
            W106LaborDeck(p).Remove(labor);
            SetAside.Remove(labor);
            labor.Owner = p;
            labor.Zone = Zone.Play;
        }

        private bool W106RevealHydraLabor(PlayerState p, Card labor)
        {
            var cands = new List<Card>();
            cands.AddRange(Minions);
            cands.AddRange(EncounterDeck);
            cands.AddRange(EncounterDiscard);
            cands.AddRange(SetAside);
            cands = cands.Where(c => c != null && c.Def != null &&
                                     c.Def.Kind == CardType.Minion &&
                                     c.Def.Hp >= 6 && !HasTrait(c, "Elite"))
                         .Distinct().ToList();
            if (cands.Count == 0) return false;
            Card minion = W106PickCard("히드라를 처치하라 — 장착할 하수인", cands, "59002");
            if (minion == null) return false;

            W106TakeLaborFromDeck(p, labor);
            if (!Minions.Contains(minion))
            {
                EncounterDeck.Remove(minion);
                EncounterDiscard.Remove(minion);
                SetAside.Remove(minion);
                PutMinion(minion, true);
                if (!Minions.Contains(minion))
                {
                    // 고유 중복 등으로 들어오지 못하면 과업을 덱 맨 아래로 되돌린다.
                    labor.Zone = Zone.SetAside;
                    W106LaborDeck(p).Add(labor);
                    if (!SetAside.Contains(labor)) SetAside.Add(labor);
                    return true;
                }
            }
            if (minion.Damage > 0) Heal(minion, minion.Damage);
            labor.Host = minion;
            minion.Attachments.Add(labor);
            if (!minion.GrantedTraits.Contains("Elite")) minion.GrantedTraits.Add("Elite");
            Say($"히드라를 처치하라: {minion.Name}에게 장착합니다. (체력 +6, [[정예]], 헤라클레스의 공격으로만 피해)");
            return true;
        }

        private bool W106RevealPathosLabor(PlayerState p, Card labor)
        {
            var cands = new List<Card>();
            cands.AddRange(EncounterDeck);
            cands.AddRange(EncounterDiscard);
            cands.AddRange(SetAside);
            cands = cands.Where(c => c != null && c.Def != null &&
                                     c.Def.Kind == CardType.SideScheme &&
                                     c.Def.Faction == Faction.Encounter &&
                                     !SideSchemes.Contains(c))
                         .Distinct().ToList();
            if (cands.Count == 0) return false;
            Card scheme = W106PickCard("파토스를 구현하라 — 장착할 부가 음모", cands, "59003");
            if (scheme == null) return false;

            W106TakeLaborFromDeck(p, labor);
            EncounterDeck.Remove(scheme);
            EncounterDiscard.Remove(scheme);
            SetAside.Remove(scheme);
            PutSideScheme(scheme, "파토스를 구현하라", true);
            if (!SideSchemes.Contains(scheme))
            {
                labor.Zone = Zone.SetAside;
                W106LaborDeck(p).Add(labor);
                if (!SetAside.Contains(labor)) SetAside.Add(labor);
                return true;
            }
            // 구간60 E9 — 각 [per_hero]를 1로 취급: 시작 위협·방해뿐 아니라
            // 공개될 때 추가된 인당 위협도 1인분으로 보정한다.
            if (!scheme.Def.BaseThreatFixed && PlayerCount > 1)
            {
                int perHeroBase = scheme.Def.BaseThreat + scheme.Def.HinderPerHero;
                int excess = scheme.Threat - perHeroBase * PlayerCount;
                int desired = perHeroBase + (excess > 0
                    ? (excess + PlayerCount - 1) / PlayerCount : excess);
                if (scheme.Threat > desired) scheme.Threat = desired;
            }
            labor.Host = scheme;
            scheme.Attachments.Add(labor);
            Say($"파토스를 구현하라: {scheme.Name}에 장착합니다. (돌격, 헤라클레스의 저지로만 위협 제거)");
            PlaceThreat(scheme, 6, "파토스를 구현하라");
            return true;
        }

        private bool W106RevealProtectLabor(PlayerState p, Card labor)
        {
            W106TakeLaborFromDeck(p, labor);
            labor.Counters = 3;
            if (!p.Play.Contains(labor)) p.Play.Add(labor);
            Say("인류를 보호하라: 과업 카운터 3개를 놓고 플레이 영역에 둡니다.");

            Card cho = p.Play.FirstOrDefault(c => W106Code(c, "59008"));
            if (cho == null)
            {
                // 구간60 A5 — 찾기는 모든 게임 영역(따로 빼 둔 곳 포함), 덱을 찾았으면 섞는다.
                bool fromDeck = p.Deck.Any(c => W106Code(c, "59008"));
                cho = p.Deck.FirstOrDefault(c => W106Code(c, "59008"))
                   ?? p.Discard.FirstOrDefault(c => W106Code(c, "59008"))
                   ?? p.Hand.FirstOrDefault(c => W106Code(c, "59008"))
                   ?? SetAside.FirstOrDefault(c => W106Code(c, "59008"));
                if (cho != null)
                {
                    p.Deck.Remove(cho);
                    p.Discard.Remove(cho);
                    p.Hand.Remove(cho);
                    SetAside.Remove(cho);
                    W71PutCardIntoPlay(cho, "인류를 보호하라");
                }
                if (fromDeck) Shuffle(p.Deck);
            }
            if (cho == null)
                Say("인류를 보호하라: 아마데우스 조를 찾지 못했습니다.");
            return true;
        }

        /// <summary>과업 완료: 승리 영역으로 보내고 속죄 반응을 제시한다.</summary>
        public void W106CompleteLabor(Card labor)
        {
            if (labor == null || VictoryDisplay.Contains(labor)) return;
            PlayerState owner = labor.Owner != null && Players.Contains(labor.Owner)
                ? labor.Owner : W106HerculesPlayer();
            if (labor.Host != null)
            {
                labor.Host.Attachments.Remove(labor);
                labor.Host = null;
            }
            foreach (PlayerState pp in Players) pp.Play.Remove(labor);
            ResetCard(labor);
            labor.Owner = owner;
            labor.Zone = Zone.Victory;
            VictoryDisplay.Add(labor);
            Say($"{labor.Name}: 과업을 완료해 승리 영역에 넣습니다.");
            if (owner != null) W106OfferAtonement(owner);
            Ui.Refresh();
        }

        /// <summary>속죄(59001a) 반응: 선물 공개 + 준비 + 일상 전환 선택. 단계당 1회.</summary>
        public void W106OfferAtonement(PlayerState p)
        {
            if (GameEnded || !W106IsHercules(p) || p.Form != Form.Hero) return;
            if (_w106AtonementStamp.TryGetValue(p, out int stamp) && stamp == W71PhaseStamp)
                return;
            using (As(p))
            {
                if (!W106Ask("속죄",
                        "과업이 승리 영역에 들어갔습니다. 선물 덱 맨 위 카드를 플레이 영역에 놓고 헤라클레스를 준비시킬까요?",
                        "59001a", "속죄 반응 사용"))
                    return;
                _w106AtonementStamp[p] = W71PhaseStamp;
                W106PutGiftIntoPlay(p);
                if (p.Identity != null) TryReady(p.Identity, "속죄", p);
                if (W106Ask("속죄", "일상 형태로 전환할까요?", "59001a", "일상 형태로 전환"))
                    ChangeFormByEffect();
            }
        }

        /// <summary>선물 덱 맨 위를 플레이 영역에 놓고 카드 4장을 뽑는다.</summary>
        public Card W106PutGiftIntoPlay(PlayerState p)
        {
            List<Card> deck = W106GiftDeck(p);
            if (deck.Count == 0)
            {
                Say("선물 덱에 남은 카드가 없습니다.");
                return null;
            }
            Card gift = deck[0];
            deck.Remove(gift);
            SetAside.Remove(gift);
            gift.Owner = p;
            gift.Zone = Zone.Play;
            if (!p.Play.Contains(gift)) p.Play.Add(gift);
            Say($"{gift.Name}: 선물 카드를 플레이 영역에 놓습니다.");
            using (As(p))
            {
                RecalcIdentity();
                DrawToHand(4);
            }
            Ui.Refresh();
            return gift;
        }

        /// <summary>과업이 승리 영역행이 아닌 방식으로 플레이를 떠나면 과업 덱 맨 아래로(FAQ).</summary>
        public void W106LaborLeavesPlay(Card labor)
        {
            if (labor == null || VictoryDisplay.Contains(labor)) return;
            PlayerState owner = labor.Owner != null && Players.Contains(labor.Owner)
                ? labor.Owner : W106HerculesPlayer();
            if (labor.Host != null)
            {
                labor.Host.Attachments.Remove(labor);
                labor.Host = null;
            }
            foreach (PlayerState pp in Players) pp.Play.Remove(labor);
            ResetCard(labor);
            labor.Owner = owner;
            labor.Zone = Zone.SetAside;
            if (owner != null)
            {
                W106EnsureSetup(owner);
                List<Card> deck = W106LaborDeck(owner);
                if (!deck.Contains(labor)) deck.Add(labor);
            }
            if (!SetAside.Contains(labor)) SetAside.Add(labor);
            Say($"{labor.Name}: 과업 덱 맨 아래로 돌아갑니다.");
            Ui.Refresh();
        }

        /// <summary>DiscardFromPlay 훅: 과업 카드는 버려지지 않고 과업 덱 맨 아래로 간다.</summary>
        public bool W106TryDiscardLabor(Card c)
        {
            if (c == null || c.Def == null || !HasTrait(c, "Labor")) return false;
            if (VictoryDisplay.Contains(c)) return false;
            W106LaborLeavesPlay(c);
            return true;
        }

        /// <summary>호스트(하수인·부가 음모) 격파 시 장착된 과업을 승리 영역으로 보낸다.</summary>
        public void W106LaborHostDefeated(Card host)
        {
            if (host == null) return;
            foreach (Card a in host.Attachments
                         .Where(x => x != null && HasTrait(x, "Labor")).ToList())
                W106CompleteLabor(a);
        }

        // ══════════════════════════════════════════════ 수치 보정

        public int W106HeroHpBonus()
        {
            PlayerState p = Active;
            if (!W106IsHercules(p)) return 0;
            int v = 0;
            if (W106GiftInPlay(p, "59005")) v += 2;
            if (W106GiftInPlay(p, "59006")) v += 1;
            if (W106GiftInPlay(p, "59007")) v += 1;
            return v;
        }

        public int W106HeroRetaliateBonus()
        {
            PlayerState p = Active;
            if (!W106IsHercules(p)) return 0;
            int v = W106GiftInPlay(p, "59006") ? 1 : 0;
            if (_w106GauntletRetaliate.TryGetValue(p, out int g)) v += g;
            return v;
        }

        /// <summary>올림푸스의 사자(59016) 복사본 수만큼 저지/공격/방어 +1.</summary>
        public int W106StatBonus(Card identity)
        {
            PlayerState p = identity != null ? PlayerOf(identity) : null;
            if (p == null) p = Active;
            if (p == null) return 0;
            return p.Play.Count(c => W106Code(c, "59016") && !IsTextBlanked(c));
        }

        public bool W106IsSteady(Card target)
        {
            if (target == null) return false;
            PlayerState p = PlayerOf(target);
            return W106IsHercules(p) && W106GiftInPlay(p, "59005");
        }

        /// <summary>나모라(59019): 조종 중인 다른 동료마다 체력 +1.</summary>
        public int W106AllyHpBonus(Card ally)
        {
            if (!W106Code(ally, "59019") || IsTextBlanked(ally)) return 0;
            PlayerState p = ControllerOf(ally) ?? ally.Owner;
            if (p == null) return 0;
            return p.Play.Count(c => c != null && c != ally &&
                                     c.Def != null && c.Def.Kind == CardType.Ally);
        }

        public bool W106SchemeHasAssault(Card scheme) =>
            scheme != null && scheme.Attachments.Any(a => W106Code(a, "59003") && !IsTextBlanked(a));   // 구간60 P3

        /// <summary>파토스를 구현하라 장착 음모는 헤라클레스의 저지로만 위협을 제거할 수 있다.</summary>
        public bool W106BlocksThreatRemoval(Card scheme, ThreatRemovalSource via)
        {
            if (!W106SchemeHasAssault(scheme)) return false;
            return !(via == ThreatRemovalSource.HeroThwart && W106IsHercules(Active));
        }

        /// <summary>히드라를 처치하라 장착 하수인은 헤라클레스의 공격으로만 피해를 받는다.</summary>
        public bool W106LaborDamageImmune(Card target, string source)
        {
            if (target == null ||
                !target.Attachments.Any(a => W106Code(a, "59002") && !IsTextBlanked(a)))   // 구간60 P3
                return false;
            PlayerState herc = W106HerculesPlayer();
            if (herc == null) return true;
            if (source == "기본 공격" && Active == herc) return false;
            if (ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack") &&
                Active == herc)
                return false;
            if (Wave4LastAttacker != null && herc.Identity != null &&
                Wave4LastAttacker == herc.Identity)
                return false;
            Say($"{target.Name}: 히드라를 처치하라 — 헤라클레스의 공격으로만 피해를 받을 수 있습니다.");
            return true;
        }

        // ══════════════════════════════════════════════ 비용·자원

        public int W106CostReduction(CardDef def, Card instance = null)
        {
            if (def == null) return 0;
            PlayerState p = Active;
            int v = 0;
            if (def.Code == "59009" || def.Code == "59011")
                v += W106GiftCount(p);
            if (def.Kind == CardType.Ally &&
                _w106RecruitStamp.TryGetValue(p, out int rs) && rs == W71PhaseStamp)
                v += 999;   // 신병 모집(59023): 다음 동료 비용 0
            // 구간60 E13 — 위협 평가 할인은 찾은 그 카드 개체에만 적용된다.
            if (instance != null &&
                _w106ThreatStamp.TryGetValue(p, out int ts) && ts == W71PhaseStamp &&
                _w106ThreatCards.TryGetValue(p, out HashSet<Card> found) &&
                found.Contains(instance))
                v += 2;
            return v;
        }

        public void W106AfterCardPlayed(Card card, PlayerState controller)
        {
            if (card == null || card.Def == null || controller == null) return;
            if (card.Def.Kind == CardType.Ally &&
                _w106RecruitStamp.TryGetValue(controller, out int rs) &&
                rs == W71PhaseStamp)
                _w106RecruitStamp.Remove(controller);
            if (W106Code(card, "59025") && controller.Identity != null &&
                !HasTrait(controller.Identity, "Eternal"))
            {
                using (As(controller))
                    AddStatus(controller.Identity, Status.Confused, "혼란");
                Say("길가메시: [[이터널]] 특성이 없어 아이덴티티가 혼란 상태가 됩니다. (추가 비용)");
            }
        }

        public void W106AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            PlayerState p = Active;
            if (p == null) return;
            Card olympus = p.Play.FirstOrDefault(c => W106Code(c, "59012") &&
                                                      !c.Exhausted && !IsTextBlanked(c));
            int gifts = W106GiftCount(p);
            if (olympus != null && gifts > 0)
            {
                opts.Add(new ResourceOption
                {
                    Id = "w106olympus:" + olympus.Uid,
                    Label = $"올림푸스 소진 ({CardText.IconsKo("wild", gifts)})",
                    Type = "wild",
                    Value = gifts,
                    Card = olympus,
                    Source = "w106olympus"
                });
            }
            // 정리1A C18 — 퀀캐리어(59034)도 다른 재판처럼 사본마다 자원 선택지에 오르고,
            //   뒷면·본문 무효 카드는 능력이 없다.
            foreach (Card quin in p.Play.Where(c => W106Code(c, "59034") &&
                                                   !c.Exhausted && !c.FaceDown && !IsTextBlanked(c)))
            {
                opts.Add(new ResourceOption
                {
                    Id = "w106quin:" + quin.Uid,
                    Label = "퀀캐리어 소진 (만능 1)",
                    Type = "wild",
                    Value = 1,
                    Card = quin,
                    Source = "w106quin"
                });
            }
        }

        public void W106ResourceUsed(ResourceOption o)
        {
            if (o == null || o.Card == null) return;
            o.Card.Exhausted = true;
            Say($"{o.Card.Name} 소진 → 만능 자원 {o.Value} 생성");
        }

        // ══════════════════════════════════════════════ 플레이 제한·의무

        public string W106PlayBlock(Card card)
        {
            if (card == null || card.Def == null) return null;
            PlayerState p = Active;
            switch (card.Def.Code)
            {
                case "59009":
                case "59010":
                case "59011":
                    if (Form != Form.Hero)
                        return Josa.Eun(card.Name) + " 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
                    return null;
                case "59021":
                    return "팀워크는 기본 저지/공격 시 난입으로만 사용할 수 있습니다.";
                case "59023":
                    if (Form != Form.AlterEgo)
                        return "신병 모집은 일상 형태 전용입니다.";
                    return null;
                case "59024":
                    if (p.Identity == null || !HasTrait(p.Identity, "Avenger"))
                        return "\"내 복수를 해줘!\"는 아이덴티티가 [[어벤져]]일 때만 플레이할 수 있습니다.";
                    // 구간60 E12 — 다른 플레이어의 동료에게도 장착할 수 있다.
                    if (!AllPlay.Any(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                         !c.Attachments.Any(a => W106Code(a, "59024"))))
                        return "\"내 복수를 해줘!\"를 장착할 동료가 없습니다.";
                    return null;
                case "59026":
                    if (Form != Form.Hero)
                        return "오래된 라이벌은 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
                    if (!W106TeamUpInPlay())
                        return "오래된 라이벌은 헤라클레스와 토르가 모두 플레이 영역에 있을 때만 플레이할 수 있습니다.";
                    return null;
                case "59027":
                    if (Form != Form.Hero)
                        return "무한한 체력은 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
                    if (p.HeroDef == null || p.HeroDef.Hp < 14)
                        return "무한한 체력은 인쇄 체력이 14 이상일 때만 플레이할 수 있습니다.";
                    return null;
                case "59028":
                    if (p.Identity == null ||
                        (!HasTrait(p.Identity, "Avenger") &&
                         !HasTrait(p.Identity, "S.H.I.E.L.D.")))
                        return "위협 평가는 아이덴티티가 [[어벤져]] 또는 [[S.H.I.E.L.D.]]일 때만 플레이할 수 있습니다.";
                    return null;
                case "59025":
                    // 구간60 P5 — 추가 비용으로 혼란을 받을 수 없으면 플레이할 수 없다.
                    if (p.Identity != null && !HasTrait(p.Identity, "Eternal") &&
                        p.Identity.Confused)
                        return "길가메시: 추가 비용으로 아이덴티티가 혼란 상태가 되어야 하는데 이미 혼란 상태입니다.";
                    return null;
                case "59032":
                case "59034":
                    if (p.Identity == null || !HasTrait(p.Identity, "Avenger"))
                        return Josa.Eun(card.Name) + " 아이덴티티가 [[어벤져]]일 때만 플레이할 수 있습니다.";
                    return null;
                default:
                    return null;
            }
        }

        public bool W106TeamUpInPlay()
        {
            bool herc = Players.Any(p => W106IsHercules(p) && !p.Defeated)
                     || AllPlay.Any(c => c != null && c.Def != null &&
                                         c.Def.Kind == CardType.Ally && c.Def.Code == "06011");
            bool thor = Players.Any(p => p.HeroDef != null && p.HeroDef.En == "Thor" &&
                                         !p.Defeated)
                     || AllPlay.Any(c => c != null && c.Def != null &&
                                         c.Def.Kind == CardType.Ally && c.Def.En == "Thor");
            return herc && thor;
        }

        /// <summary>아테나에게 호소(59035)는 헤라클레스 플레이어에게 준다.</summary>
        public bool W106ResolveObligation(Card c)
        {
            if (!W106Code(c, "59035")) return false;
            PlayerState herc = W106HerculesPlayer();
            if (herc == null) return false;
            c.Owner = herc;
            c.Zone = Zone.Play;
            if (!herc.Play.Contains(c)) herc.Play.Add(c);
            Say("아테나에게 호소: 헤라클레스에게 줍니다. [[선물]] 카드 수를 셀 때 0장으로 취급합니다.");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 공격 난입·반응

        /// <summary>인류를 보호하라: 빌런이 헤라클레스를 공격하려 하면 동료가 대신 공격받는다.</summary>
        public Card W106RedirectVillainAttack(Card attacker, Card targetedAlly)
        {
            if (attacker == null || attacker != Villain || targetedAlly != null)
                return targetedAlly;
            PlayerState p = Active;
            if (!W106IsHercules(p)) return targetedAlly;
            if (!p.Play.Any(c => W106Code(c, "59004") && !IsTextBlanked(c))) return targetedAlly;   // 구간60 P3
            var allies = p.Play.Where(c => c.Def != null &&
                                           c.Def.Kind == CardType.Ally).ToList();
            if (allies.Count == 0) return targetedAlly;
            Card pick = allies.Count == 1 ? allies[0]
                : PickCharacter("인류를 보호하라 — 대신 공격받을 동료", allies);
            if (pick != null)
                Say($"인류를 보호하라: 빌런이 대신 {Josa.Eul(pick.Name)} 공격합니다.");
            return pick ?? targetedAlly;
        }

        /// <summary>아마데우스 조: 하수인이 당신을 공격하려 하면 대신 아마데우스 조를 공격한다.</summary>
        public Card W106RedirectMinionAttack(Card minion, Card targetedAlly)
        {
            if (minion == null || targetedAlly != null) return targetedAlly;
            PlayerState p = Active;
            if (p == null) return targetedAlly;
            Card cho = p.Play.FirstOrDefault(c => W106Code(c, "59008") &&
                                                  !IsTextBlanked(c));
            if (cho == null) return targetedAlly;
            Say($"아마데우스 조: {Josa.Iga(minion.Name)} 대신 아마데우스 조를 공격합니다.");
            return cho;
        }

        /// <summary>헤라클레스의 투구(59015): 빌런 공격 피해 1 감소.</summary>
        public int W106OfferHelm(int amount, Card attacker)
        {
            PlayerState p = Active;
            if (amount <= 0 || attacker == null || attacker != Villain ||
                !W106IsHercules(p))
                return amount;
            Card helm = p.Play.FirstOrDefault(c => W106Code(c, "59015") &&
                                                   !c.Exhausted && !IsTextBlanked(c));
            if (helm == null) return amount;
            if (!W106Ask("헤라클레스의 투구",
                    "투구를 소진해 이 공격이 주는 피해를 1 감소시킬까요?",
                    "59015", "투구 소진 — 피해 -1"))
                return amount;
            helm.Exhausted = true;
            MarkDefenseLabelDefended();   // 구간11 재검수 A — 방어 창 전 (defense) 라벨(59015)도 방어한 뒤 반응을 연다
            _w106HelmUsed.Add(p);
            Say("헤라클레스의 투구: 공격 피해를 1 감소시킵니다.");
            return amount - 1;
        }

        /// <summary>헤라클레스의 건틀릿(59013): 방어 시 선물마다 보복 1.</summary>
        public void W106OfferGauntlets()
        {
            PlayerState p = Active;
            if (!W106IsHercules(p)) return;
            int gifts = W106GiftCount(p);
            if (gifts <= 0) return;
            Card gauntlets = p.Play.FirstOrDefault(c => W106Code(c, "59013") &&
                                                        !c.Exhausted && !IsTextBlanked(c));
            if (gauntlets == null) return;
            if (!W106Ask("헤라클레스의 건틀릿",
                    $"건틀릿을 소진해 이번 공격에 보복 {gifts}을 얻을까요?",
                    "59013", $"건틀릿 소진 — 보복 {gifts}"))
                return;
            gauntlets.Exhausted = true;
            _w106GauntletRetaliate[p] = gifts;
            Say($"헤라클레스의 건틀릿: 이번 공격에 보복 {gifts}을 얻습니다.");
        }

        /// <summary>적 공격 해결 뒤: 59004 카운터 · 59039 도끼 · 동료 대상 방어 보복.</summary>
        public void W106AfterEnemyAttack(Card attacker, Card targetedAlly)
        {
            PlayerState p = Active;
            if (attacker != null)
            {
                foreach (Card axe in attacker.Attachments
                             .Where(a => W106Code(a, "59039")).ToList())
                {
                    if (LastAttackDamagedCharacters == null ||
                        LastAttackDamagedCharacters.Count == 0)
                    {
                        Say("아레스의 도끼: 아군 캐릭터가 피해를 받지 않아 버립니다.");
                        DiscardFromPlay(axe, "아레스의 도끼");
                    }
                }
            }
            if (W106IsHercules(p))
            {
                // 투구 소진은 방어 선언이 아니라 난입이라 "방어했다"에 해당하지 않는다.
                bool defended = p.Identity != null && LastDefendingCharacter == p.Identity;
                Card labor = p.Play.FirstOrDefault(c => W106Code(c, "59004"));
                if (labor != null && attacker != null && attacker == Villain && defended)
                {
                    labor.Counters = Math.Max(0, labor.Counters - 1);
                    Say($"인류를 보호하라: 헤라클레스가 방어해 과업 카운터가 {labor.Counters}개 남았습니다.");
                    if (labor.Counters <= 0) W106CompleteLabor(labor);
                }
                // 동료가 대상인 공격을 헤라클레스가 방어한 경우의 보복(일반 경로는 대상이
                // 아이덴티티일 때만 보복을 적용하므로 여기서 보완한다).
                if (targetedAlly != null && defended && attacker != null &&
                    Minions.Contains(attacker) || targetedAlly != null && defended &&
                    attacker != null && attacker == Villain)
                {
                    int ret = W106HeroRetaliateBonus();
                    if (ret > 0 && !GameEnded)
                        DealDamage(attacker, ret, false, "보복", sourceCard: Identity);
                }
            }
            if (p != null)
            {
                _w106GauntletRetaliate.Remove(p);
                _w106HelmUsed.Remove(p);
            }
        }

        /// <summary>황금 메이스(59014): 기본 공격 ATK +선물 수, 압살 획득.</summary>
        public int W106OfferGoldenMace(ref bool overkill)
        {
            PlayerState p = Active;
            if (!W106IsHercules(p)) return 0;
            int gifts = W106GiftCount(p);
            if (gifts <= 0) return 0;
            Card mace = p.Play.FirstOrDefault(c => W106Code(c, "59014") &&
                                                   !c.Exhausted && !IsTextBlanked(c));
            if (mace == null) return 0;
            if (!W106Ask("황금 메이스",
                    $"메이스를 소진해 이번 공격에 공격력 +{gifts}과 압살을 얻을까요?",
                    "59014", $"메이스 소진 — 공격력 +{gifts}, 압살"))
                return 0;
            mace.Exhausted = true;
            overkill = true;
            Say($"황금 메이스: 이번 공격 공격력 +{gifts}, 압살을 얻습니다.");
            return gifts;
        }

        /// <summary>펠레우스의 검(59007): 기본 공격 관통.</summary>
        public bool W106BasicAttackPiercing() =>
            W106IsHercules(Active) && W106GiftInPlay(Active, "59007");

        /// <summary>힘의 왕자(59017): 초과 피해만큼 치료.</summary>
        public void W106OfferPrinceOfPower(int excess)
        {
            PlayerState p = Active;
            if (excess <= 0 || !W106IsHercules(p) || p.Identity == null) return;
            Card title = p.Play.FirstOrDefault(c => W106Code(c, "59017") &&
                                                    !c.Exhausted && !IsTextBlanked(c));
            if (title == null) return;
            if (!W106Ask("힘의 왕자",
                    $"힘의 왕자를 소진해 헤라클레스의 피해 {excess}점을 치료할까요?",
                    "59017", $"소진 — 피해 {excess}점 치료"))
                return;
            title.Exhausted = true;
            Heal(p.Identity, excess);
        }

        /// <summary>데스크라이(59018): 히어로 피해 1 → 이번 공격 결과 피해 -1.</summary>
        public void W106OfferDeathcry(Card ally)
        {
            if (!W106Code(ally, "59018") || IsTextBlanked(ally)) return;
            PlayerState p = ControllerOf(ally) ?? ally.Owner ?? Active;
            if (p == null || p.Form != Form.Hero || p.Identity == null) return;
            using (As(p))
            {
                if (!W106Ask("데스크라이",
                        "히어로에게 피해 1점을 주고 데스크라이의 이번 공격 결과 피해를 1 줄일까요?",
                        "59018", "히어로 피해 1 — 결과 피해 -1"))
                    return;
                _w106DeathcryReduction[ally] = 1;
                DealDamage(p.Identity, 1, false, "데스크라이");
            }
        }

        public int W106AllyConseqReduction(Card ally)
        {
            if (ally != null && _w106DeathcryReduction.TryGetValue(ally, out int v))
            {
                _w106DeathcryReduction.Remove(ally);
                return v;
            }
            return 0;
        }

        /// <summary>토르(59020) 강제 반응: 조우 덱에서 하수인이 나올 때까지 버리고 교전 배치.</summary>
        public void W106AfterAllyThwart(Card ally)
        {
            if (!W106Code(ally, "59020") || IsTextBlanked(ally) || GameEnded) return;
            PlayerState p = ControllerOf(ally) ?? ally.Owner ?? Active;
            using (As(p))
            {
                // 전수 검사 — 가드 200까지 재셔플(가속 토큰 누락)해 다시 뒤지던 것을
                // 공용 DiscardEncounterUntil(지금 덱 한 바퀴)로 교체한다.
                Card top = DiscardEncounterUntil(
                    c => c.Def.Kind == CardType.Minion, "토르");
                if (top != null)
                {
                    Say($"토르: {Josa.Eul(top.Name)} 교전 상태로 플레이 영역에 놓습니다.");
                    PutMinion(top, false);   // 구간60 E10 — 공개가 아니라 플레이 영역에 놓는다
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 격파·활성화 반응

        /// <summary>동료 격파 확정 뒤: "내 복수를 해줘!" 드로우 · 만인 대 만인 위협.
        /// 구간60 E11 — 저장·구출로 살아남으면 발동하지 않는다.</summary>
        public void W106AfterAllyDefeatedConfirmed(Card ally, PlayerState controller, int avengeCount)
        {
            if (ally == null) return;
            PlayerState p = controller ?? ally.Owner;
            int n = avengeCount;
            if (n > 0 && p != null && !GameEnded)
            {
                Say($"\"내 복수를 해줘!\": 카드 {2 * n}장을 뽑습니다.");
                using (As(p)) DrawToHand(2 * n);
            }
            W106OnCharacterDefeated();
        }

        /// <summary>만인 대 만인(59041) 강제 반응: 캐릭터 격파 뒤 위협 2.</summary>
        public void W106OnCharacterDefeated()
        {
            Card scheme = SideSchemes.FirstOrDefault(c => W106Code(c, "59041") &&
                                                          !IsTextBlanked(c));
            if (scheme != null && !GameEnded)
                PlaceThreat(scheme, 2, "만인 대 만인");
        }

        /// <summary>아레스(59036) 강제 반응: 암약 뒤 뒷면 조우 카드 1장.</summary>
        public void W106AfterMinionSchemes(Card minion)
        {
            if (!W106Code(minion, "59036") || IsTextBlanked(minion) || GameEnded)
                return;
            PlayerState p = minion.EngagedWith ?? Active;
            Wave3GiveFacedownEncounter(p, "아레스");
        }

        /// <summary>헤카테(59042)·키크노스(59043) 강제 반응: 활성화 뒤 위협 배치.</summary>
        public void W106AfterMinionActivation(Card minion)
        {
            if (minion == null || IsTextBlanked(minion) || GameEnded) return;
            Card all = SideSchemes.FirstOrDefault(c => W106Code(c, "59041"));
            if (W106Code(minion, "59042"))
            {
                if (all != null) PlaceThreat(all, 2, "헤카테");
            }
            else if (W106Code(minion, "59043"))
            {
                if (all != null) PlaceThreat(all, 2, "키크노스");
                else if (MainScheme != null) PlaceThreat(MainScheme, 1, "키크노스");
            }
        }

        /// <summary>레르나 히드라(59037) 강제 반응: 공격 피해 뒤 자원 소비 또는 치료 선택.</summary>
        public void W106AfterPlayerAttack(Card attacker, Card target, int dealt)
        {
            if (!W106Code(target, "59037") || IsTextBlanked(target) ||
                dealt <= 0 || GameEnded)
                return;
            // 구간60 P4 — 조종 중인 하수인의 공격도 "조종 중인 캐릭터"의 공격이다.
            if (attacker == null || attacker.Def == null ||
                (attacker.Def.Kind != CardType.Hero &&
                 attacker.Def.Kind != CardType.Ally &&
                 ControllerOf(attacker) == null))
                return;
            PlayerState p = ControllerOf(attacker) ?? PlayerOf(attacker) ?? Active;
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "레르나 히드라",
                    Message = "다음 중 하나를 정하세요.",
                    PreviewCode = "59037",
                    Cancelable = false
                };
                // 구간60 P4 — 낼 수 없으면 지불 선택지를 내지 않는다.
                bool canPay = BuildPaymentOptions(null).Any(o =>
                    o.Value > 0 && (o.Type == "physical" || o.Type == "wild"));
                if (canPay) prompt.Add("[physical] 자원 1개 소비", "pay");
                prompt.Add("레르나 히드라의 피해 2점 치료", "heal");
                int i = Choose(prompt);
                bool pay = i >= 0 && i < prompt.Options.Count &&
                           (string)prompt.Options[i].Tag == "pay";
                if (pay && W93SpendMix("p", "레르나 히드라", "59037")) return;
                if (pay) Say("레르나 히드라: 자원을 내지 못해 치료를 선택한 것으로 처리합니다.");
                Heal(target, 2);
            }
        }

        public bool W106EnemyAttackPiercing(Card attacker) =>
            W106Code(attacker, "59044") && !IsTextBlanked(attacker);

        public bool W106EnemyAttackRanged(Card attacker) =>
            W106Code(attacker, "59044") && !IsTextBlanked(attacker);

        /// <summary>만인 대 만인(59041)을 찾아 공개한다(조우 덱·버린 더미·따로 빼 둔 곳).</summary>
        public void W106FindAllVersusAll(string source)
        {
            if (GameEnded) return;
            if (SideSchemes.Any(c => W106Code(c, "59041"))) return;
            Card scheme = EncounterDeck.FirstOrDefault(c => W106Code(c, "59041"))
                       ?? EncounterDiscard.FirstOrDefault(c => W106Code(c, "59041"))
                       ?? SetAside.FirstOrDefault(c => W106Code(c, "59041"));
            if (scheme == null)
            {
                Say($"{source}: 만인 대 만인을 찾지 못했습니다.");
                return;
            }
            EncounterDeck.Remove(scheme);
            EncounterDiscard.Remove(scheme);
            SetAside.Remove(scheme);
            PutSideScheme(scheme, source, true);
        }

        // ══════════════════════════════════════════════ 플레이어 부가 음모 보상

        public bool W106PlayerSideSchemeReward(Card scheme, PlayerState credit = null)
        {
            if (scheme == null || scheme.Def == null) return false;
            switch (scheme.Def.Code)
            {
                case "59022":   // 지원군 호출 — 각 플레이어가 동료 1장을 찾아 놓는다
                    W71EachPlayerSearchPut("지원군 호출",
                        c => c.Def.Kind == CardType.Ally);
                    return true;
                case "59028":   // 위협 평가 — [[어벤져]]/[[S.H.I.E.L.D.]] 탐색 + 비용 -2
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        if (GameEnded) break;
                        using (As(p))
                        {
                            var cands = new List<Card>();
                            cands.AddRange(p.Deck);
                            cands.AddRange(p.Discard);
                            cands = cands.Where(c => c != null && c.Def != null &&
                                (HasTrait(c, "Avenger") || HasTrait(c, "S.H.I.E.L.D.")))
                                .ToList();
                            Card pick = cands.Count == 0 ? null
                                : W106PickCard("위협 평가 — 손에 넣을 카드", cands,
                                               "59028", optional: true);
                            if (pick != null)
                            {
                                p.Deck.Remove(pick);
                                p.Discard.Remove(pick);
                                pick.Zone = Zone.Hand;
                                EnterHand(p, pick);
                                _w106ThreatStamp[p] = W71PhaseStamp;
                                if (!_w106ThreatCards.TryGetValue(p, out HashSet<Card> set))
                                {
                                    set = new HashSet<Card>();
                                    _w106ThreatCards[p] = set;
                                }
                                set.Add(pick);
                                Say($"위협 평가: {Josa.Eul(pick.Name)} 손에 넣습니다. 단계 종료까지 비용 -2.");
                            }
                            Shuffle(p.Deck);
                        }
                    }
                    return true;
                default:
                    return false;
            }
        }

        // ══════════════════════════════════════════════ 신병 모집 상태

        public void W106SetRecruitDiscount(PlayerState p)
        {
            if (p != null) _w106RecruitStamp[p] = W71PhaseStamp;
        }
    }
}
