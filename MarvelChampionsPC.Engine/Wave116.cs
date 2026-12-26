using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 F — 엘렉트라 영웅 팩(코드 63, 팩 elektra) 공용 상태·수치·반응 훅.
    /// 카드별 효과는 Wave116Cards.cs, 등록은 Cards/Handlers/Wave116Handlers.cs.
    /// 데이터는 tools/wave11_63_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    ///
    /// 핵심 메커니즘: 닌자 덱(63002~63004 각 2장, 총 6장) + 악당(Villainous) 히어로.
    /// 셋업에서 닌자 덱을 섞어 따로 빼 두고, 일상→히어로 전환·카드 효과로 맨 위 카드를
    /// 조우 덱에 섞어 넣는다. 엘렉트라(63001a)·블랙 캣(63016)이 기본 능력을 쓰면
    /// 악당 키워드로 부스트 카드 1장을 받고, 이미 받아 둔 뒷면 부스트와 함께 뒤집어
    /// 부스트 아이콘을 그 능력에 더한다. 살인 본능(63001a)은 선택 난입이라
    /// 부스트 능력을 취소하는 대신 [boost] 1개를 얻을 수 있다(닌자 카드는 보통 취소하지 않는다).
    /// 닌자 카드는 공개되면 쇄도 후 엘렉트라에게 뒷면 부스트로 가고, 적 활성화 부스트로
    /// 뒤집히면 (엘렉트라가 기본 방어 중이 아니면) 역시 엘렉트라에게 뒷면 부스트로 간다.
    ///
    /// ── 공용 파일 훅 호출 지점 (중앙 병합 담당) ──
    ///  1. Game.cs 셋업(W106HeroSetup 옆):              W116HeroSetup(player);
    ///                                                  // 닌자 덱 6장 + 이중 배신(63034) 연결 3장 따로 빼기
    ///     PlayerActions.cs 형태 전환 뒤(W104AfterFormChange 옆):
    ///                                                  W116AfterFormChange(Active, Form == Form.Hero);
    ///                                                  // 닌자 훈련·화이트 타이거(63011)·핸드와의 과거(63013) 버리기
    ///  2. PlayerActions.cs 히어로 기본 공격 수치 확정(W106OfferGoldenMace 옆):
    ///                                                  atkValue += W116HeroBasicPowerBonus("공격");
    ///     PlayerActions.cs 히어로 기본 저지 수치 확정:  thwValue += W116HeroBasicPowerBonus("저지");
    ///     Wave1B.cs OfferDefenseBoosts 시작:           defense += W116HeroBasicPowerBonus("방어");
    ///                                                  // 악당 부스트 뒤집기(엘렉트라만, 1회 가드 내장)
    ///     PlayerActions.cs 동료 기본 공격 수치 확정:    atk += W116AllyBasicPowerBonus(ally, "공격");
    ///     PlayerActions.cs 동료 기본 저지 수치 확정:    thw += W116AllyBasicPowerBonus(ally, "저지");
    ///                                                  // 블랙 캣 악당 부스트 · 문드래곤(63038) +X
    ///     PlayerActions.cs 동료 결과 피해 2곳:          + W116AllyConseqBonus(ally)   // 문드래곤 +X
    ///     PlayerActions.cs 동료 기본 공격/저지 뒤(W106AfterAllyThwart 옆):
    ///                                                  W116AfterAllyBasicPower(ally);  // 데어데블(63005)
    ///     VillainPhase.cs 동료 방어 StrikeTarget 직전:  amount = W116MoonKnightDefend(ally, src, amount);
    ///  3. PlayerActions.cs ComputeCost:                c -= W116CostReduction(def);
    ///                                                  // 할인 1(63019·63021) · 사이(63012) 다음 이벤트 -1
    ///     PlayerActions.cs PlayCardCore 카드 플레이 뒤: W116AfterCardPlayed(card, controller);
    ///     PlayerActions.cs PlayBlockReason:            W116PlayBlock(card) 를 다른 웨이브 옆에 연결
    ///     Deck.cs TeamUpPairs/TeamUpNames:             63027(데어데블+엘렉트라)
    ///     CardLookupTables HostPicks:                  63027 → Enemy(적), PlayerActions needsHost에 63027 추가
    ///     Players.cs MaxHandSize:                      v += G.W116HandBonus(this);   // 핸드와의 과거(63013)
    ///  4. Encounter.cs ResolveObligation:              if (W116ResolveObligation(c)) { Ui.Refresh(); return; }
    ///     VillainPhase.cs EndOfPlayerPhase(W91EndOfPlayerPhase 옆): W116EndOfPlayerPhase();
    ///                                                  // 핸드의 세뇌(63028) 강제 반응
    ///     Game.cs DealDamage 아이덴티티 격파 판정(W63TryRiseFromTheAshes 옆):
    ///                                                  if (W116TryResurrectionAltar()) return real;
    ///     Wave71.cs W71PlayerSideSchemeReward default: if (W116PlayerSideSchemeReward(scheme, credit)) break;
    ///     Encounter.cs SideSchemeBaseThreat 표:        63030 → 3[per_hero], 63034 → 2[per_hero]
    ///  5. PlayerActions.cs StrikeAndRetaliate 말미(격파 큐 뒤):
    ///                                                  W116AfterStrike(attacker, target, amount, w116HpBefore);  // 시작에서 hpBefore 캡처
    ///                                                  // 전투의 흐름(63020)·스톤(63022) 정확 격파
    ///     PlayerActions.cs 동료 기본 저지 뒤:          W116AfterAllyThwartScheme(ally, scheme, thw, threatBeforeThw);
    ///     PlayerActions.cs StrikeAndRetaliate 피해 확정 직전:
    ///                                                  amount = W116StealthModify(amount, attacker, target);
    ///     VillainPhase.cs StrikeTarget 피해 확정 직전:  damage = W116StealthModifyEnemy(damage, target, attacker);
    ///                                                  // 은신 숙련(63014) 강제 난입 ±3
    ///  6. Wave1B.cs MinionAtk:                         atk += W116MinionStatBonus(minion);
    ///     VillainPhase.cs 하수인 암약 schValue:        + W116MinionStatBonus(minion)
    ///                                                  // 핸드에 맞는 주먹(63030) · 핸드 검객(63032)
    ///     Wave2.cs AttackHasRanged:                    || W116EnemyAttackRanged(attacker)  // 핸드 궁수(63033)
    ///     Game.cs DefeatMinion 장착물 정리 전:         W116MinionDefeated(minion);
    ///                                                  // 아카·핸드 검객·핸드 궁수 조우 덱에 섞기
    ///  7. Core.cs PackOwner "63" → "elektra" · Ui/Menu.cs 팩명 elektra · Progress.cs 해금
    ///     Game.cs TraitNameKo: Martial Artist→무술가, Ninja→닌자, Acrobatic→곡예, Hand→핸드, Dance→춤
    ///     모듈러 선택 풀: elektra_nemesis/elektra_ninja_deck은 선택 가능 모듈러에서 제외할 것.
    ///     (63034~63039는 성향 카드라 모듈러가 아니다 — 이중 배신 연결 3장은 셋업에서 따로 뺀다.)
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 상태

        private readonly Dictionary<PlayerState, List<Card>> _w116NinjaDecks =
            new Dictionary<PlayerState, List<Card>>();
        private readonly HashSet<PlayerState> _w116SetupDone = new HashSet<PlayerState>();
        private readonly Dictionary<PlayerState, int> _w116SaiDiscountStamp =
            new Dictionary<PlayerState, int>();
        private readonly Dictionary<PlayerState, int> _w116SaiDiscountCount =
            new Dictionary<PlayerState, int>();
        private readonly Dictionary<Card, int> _w116MoondragonConseq =
            new Dictionary<Card, int>();
        private readonly Dictionary<PlayerState, int> _w116ShangChiStamp =
            new Dictionary<PlayerState, int>();
        private readonly Dictionary<PlayerState, int> _w116ShangChiUses =
            new Dictionary<PlayerState, int>();
        // 적 부스트로 뒤집힌 닌자 일격(63003)의 방어 +3 — 방어 수치 확정 때 합산한다.
        // (공유 파일 VillainPhase의 PreDamageBoostCodes에 63002~63004 등이 등록돼
        //  피해 전에 W116Boost가 불려야 이 값이 이번 방어에 들어간다.)
        private int _w116PendingDefenseBonus;

        /// <summary>구간65 E1 — 엘렉트라가 지금 기본 방어를 사용 중인가.
        /// 닌자 ★부스트(63002~63004)와 악당 부스트 뒤집기는 기본 능력 사용 중에만
        /// 발동하므로, 공중제비·질량 증가 같은 비기본 방어 선언과 구분한다.</summary>
        public bool W116BasicDefenseInProgress;

        /// <summary>구간65 E1 — 부스트 공개로 뒤늦게 얻은 닌자 일격 방어 +3을
        /// 이번 방어 수치에 합산하고 비운다(다음 방어로 새지 않게).</summary>
        public int W116ConsumePendingDefenseBonus()
        {
            int v = _w116PendingDefenseBonus;
            _w116PendingDefenseBonus = 0;
            if (v > 0) Say($"닌자 일격 (부스트): 이번 방어 +{v}");
            return v;
        }

        // ══════════════════════════════════════════════ 판정·공용 도구

        public bool W116IsElektra(PlayerState p) =>
            p != null && p.HeroDef != null && p.HeroDef.Code == "63001a";

        public PlayerState W116ElektraPlayer() =>
            Players.FirstOrDefault(p => W116IsElektra(p) && !p.Defeated);

        public static bool W116Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        public bool W116Ask(string title, string message, string code, string useLabel)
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

        public Card W116PickCard(string title, List<Card> candidates, string previewCode,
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

        // ══════════════════════════════════════════════ 셋업 — 닌자 덱·연결 카드

        /// <summary>엘렉트라 셋업: 닌자 덱 6장을 섞어 따로 빼 두고, 이중 배신 연결 3장도 따로 뺀다.</summary>
        public void W116HeroSetup(PlayerState player)
        {
            if (player == null) return;
            if (W116IsElektra(player) && !_w116SetupDone.Contains(player))
            {
                _w116SetupDone.Add(player);
                var deck = new List<Card>();
                foreach (string code in new[] { "63002", "63002", "63003", "63003", "63004", "63004" })
                {
                    if (!CardDatabase.All.ContainsKey(code)) continue;
                    Card c = NewCard(code);
                    c.Owner = player;
                    c.Zone = Zone.SetAside;
                    deck.Add(c);
                    if (!SetAside.Contains(c)) SetAside.Add(c);
                }
                Shuffle(deck);
                _w116NinjaDecks[player] = deck;
                Say("엘렉트라 나치오스: 닌자 덱 6장을 섞어 따로 빼 둡니다.");
            }
            // 연결(Linked) — 이중 배신(63034)을 덱에 넣은 플레이어라면 배반 3장을 따로 빼 둔다.
            bool hasDoubleCross = player.Deck.Any(c => W116Code(c, "63034")) ||
                                  player.Hand.Any(c => W116Code(c, "63034"));
            if (hasDoubleCross) W116SetAsideLinked(player);
        }

        public void W116SetAsideLinked(PlayerState player)
        {
            if (player == null) return;
            foreach (string code in new[] { "63035", "63036", "63037" })
            {
                if (SetAside.Any(c => W116Code(c, code) && c.Owner == player)) continue;
                if (!CardDatabase.All.ContainsKey(code)) continue;
                Card c = NewCard(code);
                c.Owner = player;
                c.Zone = Zone.SetAside;
                SetAside.Add(c);
            }
            Say("연결: 배후 공격·주의 돌리기·파괴 공작을 따로 빼 둡니다. (이중 배신이 격파되면 조우 덱에 섞습니다)");
        }

        public void W116EnsureSetup(PlayerState player)
        {
            if (W116IsElektra(player) && !_w116SetupDone.Contains(player))
                W116HeroSetup(player);
        }

        public List<Card> W116NinjaDeck(PlayerState p)
        {
            W116EnsureSetup(p);
            return p != null && _w116NinjaDecks.TryGetValue(p, out List<Card> d)
                ? d : new List<Card>();
        }

        /// <summary>닌자 덱 맨 위 카드를 조우 덱에 섞어 넣는다. 넣었으면 true.</summary>
        public bool W116ShuffleNinjaIntoEncounter(PlayerState p, string source)
        {
            if (GameEnded || !W116IsElektra(p)) return false;
            List<Card> deck = W116NinjaDeck(p);
            if (deck.Count == 0)
            {
                Say($"{source}: 닌자 덱에 남은 카드가 없습니다.");
                return false;
            }
            Card ninja = deck[0];
            deck.Remove(ninja);
            SetAside.Remove(ninja);
            ninja.Owner = p;
            ninja.Host = null;
            ninja.FaceDown = false;
            ninja.Zone = Zone.EncounterDeck;
            EncounterDeck.Add(ninja);
            Shuffle(EncounterDeck);
            Say($"{source}: 닌자 덱 맨 위 카드를 조우 덱에 섞어 넣습니다. (닌자 덱 {deck.Count}장 남음)");
            Ui.Refresh();
            return true;
        }

        /// <summary>닌자 카드를 닌자 덱에 섞어 되돌린다(부스트 해결 뒤).</summary>
        public void W116ReturnToNinjaDeck(Card ninja)
        {
            if (ninja == null) return;
            PlayerState owner = ninja.Owner != null && W116IsElektra(ninja.Owner)
                ? ninja.Owner : W116ElektraPlayer();
            EncounterDeck.Remove(ninja);
            EncounterDiscard.Remove(ninja);
            BoostCards.Remove(ninja);
            if (ninja.Host != null)
            {
                ninja.Host.FacedownBoosts.Remove(ninja);
                ninja.Host = null;
            }
            ResetCard(ninja);
            ninja.Owner = owner;
            ninja.Zone = Zone.SetAside;
            if (owner != null)
            {
                List<Card> deck = W116NinjaDeck(owner);
                if (!deck.Contains(ninja)) deck.Add(ninja);
                Shuffle(deck);
            }
            if (!SetAside.Contains(ninja)) SetAside.Add(ninja);
            Say($"{ninja.Name}: 닌자 덱에 섞어 넣습니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 뒷면 부스트 지급

        /// <summary>카드 1장을 엘렉트라에게 뒷면 부스트 카드로 준다.</summary>
        public bool W116GiveFacedownBoost(Card card, string source)
        {
            PlayerState p = W116ElektraPlayer();
            if (card == null || p == null || p.Identity == null) return false;
            EncounterDeck.Remove(card);
            EncounterDiscard.Remove(card);
            SetAside.Remove(card);
            BoostCards.Remove(card);
            card.Owner = p;
            card.FaceDown = true;
            // Zone.SetAside면 공개 경로의 쇄도 판정(c.Zone != SetAside)에 걸려 쇄도가 막힌다.
            // Host를 걸어 두면 배반 해결 뒤 버리기에서도 제외된다.
            card.Zone = Zone.Play;
            card.Host = p.Identity;
            if (!p.Identity.FacedownBoosts.Contains(card))
                p.Identity.FacedownBoosts.Add(card);
            Say($"{source}: 엘렉트라에게 뒷면 부스트 카드 1장 (뒷면 부스트 {p.Identity.FacedownBoosts.Count}장)");
            Ui.Refresh();
            return true;
        }

        /// <summary>조우 덱 맨 위 카드를 엘렉트라에게 뒷면 부스트로 준다(곡예 실력·화이트 타이거).</summary>
        public bool W116DealFacedownBoost(PlayerState p, string source)
        {
            if (p == null || p.Identity == null) return false;
            Card top = TopEncounter();
            if (top == null)
            {
                NoticeNoEncounterDeck();
                return false;
            }
            return W116GiveFacedownBoost(top, source);
        }

        // ══════════════════════════════════════════════ 악당 부스트 뒤집기

        /// <summary>히어로 기본 능력 악당 부스트 — 엘렉트라 히어로 형태일 때만 보너스를 돌려준다.</summary>
        public int W116HeroBasicPowerBonus(string power)
        {
            PlayerState p = Active;
            if (!W116IsElektra(p) || p.Form != Form.Hero || p.Identity == null) return 0;
            // 구간65 E1 — 방어는 기본 방어 사용 중에만 악당 부스트를 뒤집는다.
            // OfferDefenseBoosts는 비기본 방어 선언에서도 열리므로 여기서 가른다.
            if (power == "방어" && !W116BasicDefenseInProgress) return 0;
            // 방어 모드는 공격마다 배타적으로 한 번만 OfferDefenseBoosts를 거치므로
            // 같은 페이즈에 두 번째 기본 방어를 해도 악당 부스트를 다시 뒤집는다.
            int bonus = W116FlipVillainousBoosts(p, p.Identity, power);
            if (power == "방어" && _w116PendingDefenseBonus > 0)
            {
                bonus += _w116PendingDefenseBonus;
                Say($"닌자 일격 (부스트): 이번 방어 +{_w116PendingDefenseBonus}");
                _w116PendingDefenseBonus = 0;
            }
            return bonus;
        }

        /// <summary>동료 기본 능력 보너스 — 블랙 캣 악당 부스트 · 문드래곤 +X.</summary>
        public int W116AllyBasicPowerBonus(Card ally, string power)
        {
            if (ally == null || IsTextBlanked(ally)) return 0;
            PlayerState p = ControllerOf(ally) ?? ally.Owner ?? Active;
            if (W116Code(ally, "63016"))
                return W116FlipVillainousBoosts(p, ally, power);
            if (W116Code(ally, "63038"))
            {
                // 지난 사용에서 결과 피해 전에 쓰러져 남은 +X가 다음 사용에 붙지 않게 비운다.
                _w116MoondragonConseq.Remove(ally);
                var prompt = new ChoicePrompt
                {
                    Title = "문드래곤",
                    Message = $"기본 {power}에 +X를 얻고 결과 피해 +X를 받는 X를 정하세요.",
                    PreviewCode = "63038",
                    CancelLabel = "넘어간다"
                };
                prompt.Add("X = 1", 1);
                prompt.Add("X = 2", 2);
                prompt.Add("X = 3", 3);
                int i = Choose(prompt);
                if (i < 0 || i >= prompt.Options.Count) return 0;
                int x = (int)prompt.Options[i].Tag;
                _w116MoondragonConseq[ally] = x;
                Say($"문드래곤: 이번 {power} +{x}, 결과 피해 +{x}");
                return x;
            }
            return 0;
        }

        public int W116AllyConseqBonus(Card ally)
        {
            if (ally != null && _w116MoondragonConseq.TryGetValue(ally, out int v))
            {
                _w116MoondragonConseq.Remove(ally);
                return v;
            }
            return 0;
        }

        /// <summary>
        /// 악당 부스트 뒤집기: 부스트 카드 1장을 새로 받고, 받아 둔 뒷면 부스트와 함께 뒤집어
        /// 아이콘 합계(+증폭 아이콘)를 능력 보너스로 돌려준다.
        /// 부스트 능력은 살인 본능 취소 여부를 묻고, 취소하지 않으면 해결한다.
        /// </summary>
        public int W116FlipVillainousBoosts(PlayerState p, Card character, string power)
        {
            if (GameEnded || p == null || character == null) return 0;
            var boosts = new List<Card>();
            // 악당 부스트는 닌자 덱 등 플레이어 진영 카드일 수 있어 진영 필터를 걸지 않는다.
            foreach (Card b in character.FacedownBoosts.ToList())
            {
                character.FacedownBoosts.Remove(b);
                if (b == null) continue;
                b.FaceDown = false;
                b.Host = null;
                boosts.Add(b);
            }
            Card dealt = TopEncounter();
            if (dealt != null) boosts.Add(dealt);
            if (boosts.Count == 0) return 0;

            bool elektra = W116IsElektra(p) && character == p.Identity;
            int icons = 0;
            int flipped = 0;
            foreach (Card boost in boosts)
            {
                if (GameEnded) break;
                flipped++;
                Say($"{character.Name} 악당 부스트 공개: {boost.Name} (부스트 아이콘 {boost.Def.Boost})");
                icons += boost.Def.Boost;
                bool hasBoostAbility = HasStarBoostIcon(boost.Def);   // 구간14 재검수 A ★ 판정
                bool cancelled = false;
                if (elektra && hasBoostAbility)
                {
                    using (As(p))
                    {
                        cancelled = W116Ask("살인 본능",
                            $"{boost.Name}의 \"부스트\" 능력을 취소하고 대신 [boost] 1개를 얻을까요?",
                            "63001a", "부스트 능력 취소 — [boost] +1");
                    }
                    if (cancelled)
                    {
                        icons += 1;
                        Say($"살인 본능: {boost.Name}의 부스트 능력을 취소하고 [boost]를 얻습니다.");
                    }
                }
                if (!cancelled && hasBoostAbility)
                    icons += W116ResolveBoostAbility(p, character, boost, power);
                // 닌자 덱으로 돌아갔거나 뒷면 부스트로 다시 간 카드는 버리지 않는다.
                if (boost.Zone != Zone.SetAside && boost.Host == null &&
                    !EncounterDeck.Contains(boost) && !Minions.Contains(boost) &&
                    !SideSchemes.Contains(boost))
                    ToEncounterDiscard(boost);
            }
            // 증폭 아이콘(개정): 기본 능력 중 해결하는 부스트 카드마다 아이콘 1개당 +1.
            int amplify = AmplifyIconsInPlay();
            if (amplify > 0 && flipped > 0)
            {
                icons += amplify * flipped;
                Say($"증폭 아이콘 {amplify}개 × 부스트 카드 {flipped}장 — 부스트 아이콘 +{amplify * flipped}");
            }
            // 구간14 재검수 A — 악당 부스트 아이콘 세기도 보정 경유
            // (살인 본능 +1·★ 능력·증폭은 고정분, 인쇄값만 카드별 추적).
            if (flipped > 0) icons = CountBoostIcons(icons, boosts.Take(flipped).ToList());
            Say($"{character.Name}: 악당 부스트로 이번 {power} +{icons}");
            Ui.Refresh();
            return icons;
        }

        /// <summary>
        /// 엘렉트라·블랙 캣 기본 능력 중 뒤집힌 부스트 능력 해결.
        /// 돌려주는 값은 추가로 얻는 부스트 아이콘 수(배후 공격 등).
        /// </summary>
        public int W116ResolveBoostAbility(PlayerState p, Card character, Card boost, string power)
        {
            if (boost == null || boost.Def == null) return 0;
            switch (boost.Def.Code)
            {
                case "63002":   // 표창 — 카드 2장, 닌자 덱으로
                    if (W116IsElektra(p) && character == p.Identity)
                    {
                        using (As(p)) DrawToHand(2);
                        Say("표창 (부스트): 카드 2장을 뽑습니다.");
                        W116ReturnToNinjaDeck(boost);
                    }
                    else W116GiveFacedownBoost(boost, "표창 (부스트)");
                    return 0;
                case "63003":   // 닌자 일격 — 능력 +3, 닌자 덱으로
                    if (W116IsElektra(p) && character == p.Identity)
                    {
                        Say($"닌자 일격 (부스트): 이번 {power} +3");
                        W116ReturnToNinjaDeck(boost);
                        return 3;
                    }
                    W116GiveFacedownBoost(boost, "닌자 일격 (부스트)");
                    return 0;
                case "63004":   // 닌자 은신술 — 강인함, 닌자 덱으로
                    if (W116IsElektra(p) && character == p.Identity)
                    {
                        AddStatus(p.Identity, Status.Tough, "강인함");
                        Say("닌자 은신술 (부스트): 엘렉트라가 강인함 상태가 됩니다.");
                        W116ReturnToNinjaDeck(boost);
                    }
                    else W116GiveFacedownBoost(boost, "닌자 은신술 (부스트)");
                    return 0;
                case "63029":   // 아카 — 뒷면 조우 카드로 지급
                    W116DealFacedownEncounter(boost, "아카 (부스트)");
                    return 0;
                case "63035":   // 배후 공격 — 적 활성화 중이면 그 적에게 피해 2, 아니면 [boost][boost]
                    if (power == "방어")
                    {
                        // 기본 방어는 적 활성화 중에만 일어나므로 활성화 중인 적이 있다.
                        Card enemy = BoostActivatingEnemy ?? Villain;
                        if (enemy != null && Enemies.Contains(enemy))
                        {
                            Say($"배후 공격 (부스트): 활성화 중인 {enemy.Name}에게 피해 2점을 줍니다.");
                            DealDamage(enemy, 2, false, "배후 공격 (부스트)");
                        }
                        return 0;
                    }
                    Say("배후 공격 (부스트): 적이 활성화 중이 아니라 [boost][boost]를 얻습니다.");
                    return 2;
                case "63036":   // 주의 돌리기 — 적 기절
                {
                    Card enemy = PickEnemy("주의 돌리기 (부스트) — 기절시킬 적");
                    if (enemy != null) AddStatus(enemy, Status.Stunned, "기절");
                    return 0;
                }
                case "63037":   // 파괴 공작 — 적 혼란
                {
                    Card enemy = PickEnemy("파괴 공작 (부스트) — 혼란 상태로 만들 적");
                    if (enemy != null) AddStatus(enemy, Status.Confused, "혼란");
                    return 0;
                }
                default:
                    // 그 밖의 조우 카드 부스트 능력은 공용 부스트 해결 경로로 넘긴다(근사:
                    // 활성화 중인 적이 없는 상태라 일부 능력은 대상 판정이 다를 수 있다).
                    W116ResolveForeignBoost(boost);
                    return 0;
            }
        }

        private void W116ResolveForeignBoost(Card boost)
        {
            var saved = BoostCards.ToList();
            BoostCards.Clear();
            BoostCards.Add(boost);
            try { ResolveBoostEffects(false); }
            finally
            {
                BoostCards.Clear();
                BoostCards.AddRange(saved);
            }
        }

        /// <summary>아카 부스트: 이 카드를 엘렉트라 플레이어에게 뒷면 조우 카드로 준다.</summary>
        public void W116DealFacedownEncounter(Card card, string source)
        {
            PlayerState p = W116ElektraPlayer();
            if (card == null) return;
            if (p == null)
            {
                // 엘렉트라 플레이어가 없으면 줄 대상이 없어 부스트 카드로 버려진다.
                Say($"{source}: 엘렉트라 플레이어가 없어 {Josa.Eul(card.Name)} 줄 수 없습니다.");
                return;
            }
            EncounterDeck.Remove(card);
            EncounterDiscard.Remove(card);
            BoostCards.Remove(card);
            SetAside.Remove(card);
            card.FaceDown = true;
            card.Host = null;
            card.Zone = Zone.SetAside;   // 부스트 정리에서 버려지지 않게
            if (!p.FacedownEncounters.Contains(card)) W97DealFacedownEncounter(p, card);
            Say($"{source}: {Josa.Eul(card.Name)} {p.Label}에게 뒷면 조우 카드로 줍니다. (뒷면 조우 {p.FacedownEncounters.Count}장)");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 형태 전환 반응

        public void W116AfterFormChange(PlayerState player, bool toHero)
        {
            if (player == null || GameEnded) return;
            // 핸드와의 과거(63013) 강제 반응: 형태를 전환한 뒤 버린다.
            foreach (Card c in player.Play.Where(x => W116Code(x, "63013") &&
                                                      !IsTextBlanked(x)).ToList())
            {
                Say("핸드와의 과거: 형태를 전환해 버립니다.");
                using (As(player)) DiscardFromPlay(c, "핸드와의 과거");
            }
            if (!toHero || !W116IsElektra(player)) return;
            // 닌자 훈련(63001b) 난입 + 화이트 타이거(63011) 반응 — 둘 다 선택 능력이다.
            using (As(player))
            {
                if (W116NinjaDeck(player).Count > 0 &&
                    W116Ask("닌자 훈련",
                            "히어로 형태로 전환했습니다. 닌자 덱 맨 위 카드를 조우 덱에 섞어 넣을까요?",
                            "63001b", "닌자 덱 맨 위를 섞어 넣는다"))
                    W116ShuffleNinjaIntoEncounter(player, "닌자 훈련");
            }
            Card tiger = player.Play.FirstOrDefault(c => W116Code(c, "63011") &&
                                                         !IsTextBlanked(c));
            if (tiger != null && !GameEnded)
            {
                bool useTiger;
                using (As(player))
                {
                    useTiger = W116Ask("화이트 타이거",
                                       "히어로 형태로 전환했습니다. 화이트 타이거 반응을 사용할까요? (닌자 덱이 비었으면 뒷면 부스트 1장)",
                                       "63011", "반응 사용");
                }
                if (useTiger && !W116ShuffleNinjaIntoEncounter(player, "화이트 타이거"))
                    W116DealFacedownBoost(player, "화이트 타이거");
            }
        }

        // ══════════════════════════════════════════════ 비용·플레이 제한

        public int W116CostReduction(CardDef def)
        {
            if (def == null) return 0;
            PlayerState p = Active;
            int v = 0;
            // 할인 1 ([[무술가]]): 아이덴티티가 무술가면 신경 타격·수리검 비용 -1.
            if ((def.Code == "63019" || def.Code == "63021") &&
                p != null && p.Identity != null && HasTrait(p.Identity, "Martial Artist"))
                v += 1;
            // 엘렉트라의 사이(63012): 다음 [[곡예]]/[[공격]] 이벤트 -1 (이번 단계).
            // 사이 2장을 모두 소진하면 같은 다음 이벤트에 -2가 겹친다.
            if (p != null && def.Kind == CardType.Event &&
                (HasTraitForDef(def, "Acrobatic") || HasTraitForDef(def, "Attack")) &&
                _w116SaiDiscountStamp.TryGetValue(p, out int stamp) &&
                stamp == W71PhaseStamp &&
                _w116SaiDiscountCount.TryGetValue(p, out int count))
                v += count;
            return v;
        }

        public void W116AfterCardPlayed(Card card, PlayerState controller)
        {
            if (card == null || card.Def == null || controller == null) return;
            if (card.Def.Kind == CardType.Event &&
                (HasTrait(card, "Acrobatic") || HasTrait(card, "Attack")) &&
                _w116SaiDiscountStamp.TryGetValue(controller, out int stamp) &&
                stamp == W71PhaseStamp)
            {
                _w116SaiDiscountStamp.Remove(controller);
                _w116SaiDiscountCount.Remove(controller);
            }
        }

        public void W116SetSaiDiscount(PlayerState p)
        {
            if (p == null) return;
            if (_w116SaiDiscountStamp.TryGetValue(p, out int stamp) &&
                stamp == W71PhaseStamp &&
                _w116SaiDiscountCount.TryGetValue(p, out int count))
                _w116SaiDiscountCount[p] = count + 1;
            else
            {
                _w116SaiDiscountStamp[p] = W71PhaseStamp;
                _w116SaiDiscountCount[p] = 1;
            }
        }

        public string W116PlayBlock(Card card)
        {
            if (card == null || card.Def == null) return null;
            PlayerState p = Active;
            switch (card.Def.Code)
            {
                case "63006":
                case "63007":
                case "63008":
                case "63009":
                case "63017":
                case "63018":
                case "63019":
                case "63023":
                    if (Form != Form.Hero)
                        return Josa.Eun(card.Name) + " 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
                    return null;
                case "63013":
                    if (Form != Form.Hero)
                        return "핸드와의 과거는 전제 조건 (히어로 형태)이라 히어로 형태에서만 플레이할 수 있습니다.";
                    return null;
                case "63020":
                    if (p.Identity == null || !HasTrait(p.Identity, "Martial Artist"))
                        return "전투의 흐름은 전제 조건 ([[무술가]])이라 아이덴티티가 [[무술가]]일 때만 플레이할 수 있습니다.";
                    return null;
                case "63027":
                    if (!W116TeamUpInPlay())
                        return "악마와의 춤은 데어데블과 엘렉트라가 모두 플레이 영역에 있을 때만 플레이할 수 있습니다.";
                    if (!Enemies.Any())
                        return "악마와의 춤을 장착할 적이 없습니다.";
                    return null;
                default:
                    return null;
            }
        }

        public bool W116TeamUpInPlay()
        {
            bool elektra = Players.Any(p => W116IsElektra(p) && !p.Defeated)
                        || AllPlay.Any(c => c != null && c.Def != null &&
                                            c.Def.Kind == CardType.Ally &&
                                            c.Def.En == "Elektra");
            bool daredevil = Players.Any(p => p.HeroDef != null &&
                                              p.HeroDef.En == "Daredevil" && !p.Defeated)
                          || AllPlay.Any(c => c != null && c.Def != null &&
                                              c.Def.Kind == CardType.Ally &&
                                              c.Def.En == "Daredevil");
            return elektra && daredevil;
        }

        public int W116HandBonus(PlayerState p)
        {
            if (p == null) return 0;
            return p.Play.Count(c => W116Code(c, "63013") && !IsTextBlanked(c));
        }

        // ══════════════════════════════════════════════ 의무·페이즈 종료·부활

        /// <summary>핸드의 세뇌(63028)는 엘렉트라 플레이어에게 준다.</summary>
        public bool W116ResolveObligation(Card c)
        {
            if (!W116Code(c, "63028")) return false;
            PlayerState p = W116ElektraPlayer();
            if (p == null) return false;
            c.Owner = p;
            c.Zone = Zone.Play;
            if (!p.Play.Contains(c)) p.Play.Add(c);
            Say("핸드의 세뇌: 엘렉트라 나치오스 플레이어에게 줍니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>핸드의 세뇌 강제 반응: 플레이어 페이즈가 끝난 뒤 다른 아이덴티티/동료에게 피해 3.</summary>
        public void W116EndOfPlayerPhase()
        {
            if (GameEnded) return;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                Card obligation = p.Play.FirstOrDefault(c => W116Code(c, "63028") &&
                                                              !IsTextBlanked(c));
                if (obligation == null || p.Form != Form.Hero) continue;
                var targets = new List<Card>();
                foreach (PlayerState q in PlayersInPlayerOrder())
                {
                    if (q == null || q.Defeated || q == p) continue;
                    if (q.Identity != null) targets.Add(q.Identity);
                }
                targets.AddRange(AllPlay.Where(c => c != null && c.Def != null &&
                                                    c.Def.Kind == CardType.Ally));
                if (targets.Count == 0)
                {
                    Say("핸드의 세뇌: 피해를 줄 다른 아이덴티티나 동료가 없습니다.");
                    continue;
                }
                Card target = targets.Count == 1 ? targets[0]
                    : PickCharacter("핸드의 세뇌 — 피해 3점을 줄 다른 아이덴티티/동료", targets, true);
                if (target != null)
                {
                    Say($"핸드의 세뇌: {target.Name}에게 피해 3점을 줍니다.");
                    DealDamage(target, 3, false, "핸드의 세뇌");
                }
                if (GameEnded) return;
            }
        }

        /// <summary>부활 제단(63010) 난입: 격파되는 대신 체력 9로 돌아오고 의무를 공개한다.</summary>
        public bool W116TryResurrectionAltar()
        {
            PlayerState p = Active;
            if (GameEnded || !W116IsElektra(p) || p.Identity == null) return false;
            Card altar = p.Play.FirstOrDefault(c => W116Code(c, "63010") &&
                                                    !IsTextBlanked(c));   // 본문 무효면 난입 없음
            if (altar == null) return false;
            if (!W116Ask("부활 제단",
                    "격파되는 대신 부활 제단을 게임에서 제거하고 체력을 9로 맞출까요? 의무 카드를 찾아 공개합니다.",
                    "63010", "부활 제단 사용 — 체력 9"))
                return false;
            p.Play.Remove(altar);
            altar.Host = null;
            ResetCard(altar);
            altar.Zone = Zone.Removed;
            Say("부활 제단: 게임에서 제거하고 엘렉트라의 체력을 9로 맞춥니다.");
            p.Identity.Damage = Math.Max(0, p.Identity.MaxHp - 9);
            RecalcIdentity();
            // 의무 카드를 찾아 공개한다. 구간65 A7 — RRG Find: 어디 있는지 아는
            // 구역(플레이 영역·버린 더미·손패·따로 빼 둔 곳)을 먼저 보고,
            // 덱은 필요할 때만 뒤진다(불필요한 셔플 방지).
            Card obligation = p.Play.FirstOrDefault(c => W116Code(c, "63028"))
                           ?? p.Discard.FirstOrDefault(c => W116Code(c, "63028"))
                           ?? p.Hand.FirstOrDefault(c => W116Code(c, "63028"))
                           ?? EncounterDiscard.FirstOrDefault(c => W116Code(c, "63028"))
                           ?? SetAside.FirstOrDefault(c => W116Code(c, "63028"))
                           ?? p.Deck.FirstOrDefault(c => W116Code(c, "63028"))
                           ?? EncounterDeck.FirstOrDefault(c => W116Code(c, "63028"));
            if (obligation != null && !p.Play.Contains(obligation))
            {
                bool inDeck = p.Deck.Remove(obligation);
                p.Discard.Remove(obligation);
                p.Hand.Remove(obligation);
                bool inEncounter = EncounterDeck.Remove(obligation);
                EncounterDiscard.Remove(obligation);
                SetAside.Remove(obligation);
                // 탐색한 덱은 섞는다(찾지 못한 경우도 마찬가지 — 아래).
                if (inDeck) Shuffle(p.Deck);
                if (inEncounter) Shuffle(EncounterDeck);
                W116ResolveObligation(obligation);
            }
            else if (obligation == null)
            {
                Say("부활 제단: 의무 카드를 찾지 못했습니다.");
                Shuffle(p.Deck);
                Shuffle(EncounterDeck);
            }
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 플레이어 부가 음모 보상

        public bool W116PlayerSideSchemeReward(Card scheme, PlayerState credit = null)
        {
            if (!W116Code(scheme, "63034")) return false;
            // 승리 영역에 이미 사본이 있으면 연결 카드를 섞지 않는다.
            // (격파된 이 카드 자체는 보상 뒤 승리 영역으로 가므로 지금은 세지 않는다.)
            if (VictoryDisplay.Any(c => W116Code(c, "63034")))
            {
                Say("이중 배신: 승리 영역에 이미 사본이 있어 연결 카드를 섞지 않습니다.");
                return true;
            }
            // 연결 카드는 음모 소유자 몫이다 — 격파한 플레이어(credit) 몫을 새로 만들지 않는다.
            PlayerState owner = scheme.Owner ?? credit ?? Active;
            W116SetAsideLinked(owner);
            var linked = SetAside.Where(c => c != null && c.Def != null &&
                (c.Def.Code == "63035" || c.Def.Code == "63036" || c.Def.Code == "63037") &&
                (c.Owner == owner || c.Owner == null)).ToList();
            if (linked.Count == 0)
            {
                Say("이중 배신: 따로 빼 둔 연결 카드를 찾지 못했습니다.");
                return true;
            }
            foreach (Card c in linked)
            {
                SetAside.Remove(c);
                ResetCard(c);
                c.Owner = owner;
                c.Zone = Zone.EncounterDeck;
            }
            int take = Math.Min(10, EncounterDeck.Count);
            var top = EncounterDeck.Take(take).ToList();
            EncounterDeck.RemoveRange(0, take);
            top.AddRange(linked);
            Shuffle(top);
            EncounterDeck.InsertRange(0, top);
            Say($"이중 배신: 배후 공격·주의 돌리기·파괴 공작을 조우 덱 맨 위 {take}장에 섞어 넣습니다.");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 정확 격파·은신 숙련

        /// <summary>공격 해결 뒤: 정확 격파 기록으로 전투의 흐름·스톤 반응을 제시한다.</summary>
        public void W116AfterStrike(Card attacker, Card target, int amount, int hpBefore, int stageBefore = -1)
        {
            if (GameEnded || attacker == null || target == null || target.Def == null) return;
            // 항목12 — 사이오닉 환영으로 아군이 대상이 된 공격은 "적 정확히 격파"가 아니다.
            if (target.Def.Kind != CardType.Minion && target.Def.Kind != CardType.Villain) return;
            // Wave 11 중앙 검수 — amount는 방지 후 피해량, 빌런은 단계 전환도 격파로 본다.
            bool defeated = !Enemies.Contains(target) ||
                            (target == Villain && stageBefore >= 0 && VillainStage != stageBefore);
            bool exact = amount > 0 && hpBefore > 0 && amount == hpBefore && defeated;
            if (!exact) return;
            PlayerState p = ControllerOf(attacker) ?? PlayerOf(attacker) ?? Active;
            if (p == null) return;
            // 전투의 흐름(63020): 당신이 공격해 정확히 격파. (히어로 반응)
            if (attacker == p.Identity && p.Form == Form.Hero)
            {
                Card flow = p.Play.FirstOrDefault(c => W116Code(c, "63020") &&
                                                       !IsTextBlanked(c));
                if (flow != null)
                {
                    using (As(p))
                    {
                        if (W116Ask("전투의 흐름",
                                "적을 정확히 격파했습니다. 전투의 흐름을 버리고 카드 3장을 뽑을까요?",
                                "63020", "버린다 — 카드 3장 드로우"))
                        {
                            DiscardFromPlay(flow, "전투의 흐름");
                            DrawToHand(3);
                        }
                    }
                }
            }
            // 스톤(63022): 적을 정확히 격파하면 피해 2 치료.
            if (W116Code(attacker, "63022") && !IsTextBlanked(attacker) &&
                AllPlay.Contains(attacker) && attacker.Damage > 0)
            {
                using (As(p))
                {
                    if (W116Ask("스톤",
                            "스톤이 적을 정확히 격파했습니다. 스톤의 피해 2점을 치료할까요?",
                            "63022", "피해 2점 치료"))
                        Heal(attacker, 2);
                }
            }
        }

        /// <summary>스톤(63022): 부가 음모를 정확히 격파하면 피해 2 치료.</summary>
        public void W116AfterAllyThwartScheme(Card ally, Card scheme, int thwValue, int threatBefore)
        {
            if (GameEnded || !W116Code(ally, "63022") || IsTextBlanked(ally)) return;
            if (scheme == null || scheme.Def == null ||
                (scheme.Def.Kind != CardType.SideScheme &&
                 scheme.Def.Kind != CardType.PlayerSideScheme)) return;
            if (thwValue <= 0 || thwValue != threatBefore) return;
            if (SideSchemes.Contains(scheme) || ally.Damage <= 0) return;
            PlayerState p = ControllerOf(ally) ?? ally.Owner ?? Active;
            using (As(p))
            {
                if (W116Ask("스톤",
                        "스톤이 부가 음모를 정확히 격파했습니다. 스톤의 피해 2점을 치료할까요?",
                        "63022", "피해 2점 치료"))
                    Heal(ally, 2);
            }
        }

        /// <summary>은신 숙련(63014) — 당신이 공격할 때 강제 난입 ±3, 덱 맨 위로.</summary>
        public int W116StealthModify(int amount, Card attacker, Card target)
        {
            if (GameEnded || attacker == null) return amount;
            PlayerState p = Players.FirstOrDefault(q => q != null && q.Identity == attacker);
            if (p == null) return amount;
            Card stealth = p.Play.FirstOrDefault(c => W116Code(c, "63014") &&
                                                      !IsTextBlanked(c));
            if (stealth == null) return amount;
            return W116StealthChoice(p, stealth, amount, "공격");
        }

        /// <summary>은신 숙련(63014) — 당신이 공격받을 때 강제 난입 ±3, 덱 맨 위로.</summary>
        public int W116StealthModifyEnemy(int amount, Card target, Card attacker)
        {
            if (GameEnded || target == null || attacker == null) return amount;
            if (attacker.Def == null ||
                (attacker.Def.Kind != CardType.Villain &&
                 attacker.Def.Kind != CardType.Minion))
                return amount;
            PlayerState p = Players.FirstOrDefault(q => q != null && q.Identity == target);
            if (p == null) return amount;
            Card stealth = p.Play.FirstOrDefault(c => W116Code(c, "63014") &&
                                                      !IsTextBlanked(c));
            if (stealth == null) return amount;
            return W116StealthChoice(p, stealth, amount, "피격");
        }

        private int W116StealthChoice(PlayerState p, Card stealth, int amount, string what)
        {
            int result = amount;
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "은신 숙련",
                    Message = $"강제 난입: 이 공격이 주는 피해({amount})를 3 증가시키거나 3 감소시키세요. 은신 숙련은 덱 맨 위에 놓입니다.",
                    PreviewCode = "63014",
                    Cancelable = false
                };
                prompt.Add($"피해 +3 (→ {amount + 3})", 3);
                prompt.Add($"피해 -3 (→ {Math.Max(0, amount - 3)})", -3);
                int i = Choose(prompt);
                int delta = i >= 0 && i < prompt.Options.Count
                    ? (int)prompt.Options[i].Tag : -3;
                result = Math.Max(0, amount + delta);
                p.Play.Remove(stealth);
                ResetCard(stealth);
                stealth.Owner = p;
                stealth.Zone = Zone.Deck;
                p.Deck.Insert(0, stealth);
                Say($"은신 숙련: {what} 피해 {amount} → {result}. 은신 숙련을 덱 맨 위에 놓습니다.");
            }
            Ui.Refresh();
            return result;
        }

        // ══════════════════════════════════════════════ 네메시스 하수인 보정

        /// <summary>핸드에 맞는 주먹(63030)·핸드 검객(63032) 암약/공격 +1.</summary>
        public int W116MinionStatBonus(Card minion)
        {
            if (minion == null || minion.Def == null) return 0;
            int v = 0;
            // 핸드에 맞는 주먹 보정은 음모의 능력이라 하수인 본문이 무효여도 적용된다.
            if (HasTrait(minion, "Hand") &&
                SideSchemes.Any(s => W116Code(s, "63030") && !IsTextBlanked(s)))
                v += 1;
            if (W116Code(minion, "63032") && !IsTextBlanked(minion) &&
                Minions.Any(m => m != minion && HasTrait(m, "Hand")))
                v += 1;
            return v;
        }

        public bool W116EnemyAttackRanged(Card attacker) =>
            W116Code(attacker, "63033") && !IsTextBlanked(attacker);

        /// <summary>아카·핸드 검객·핸드 궁수 격파될 때 조우 덱에 섞어 넣는다.</summary>
        public void W116MinionDefeated(Card minion)
        {
            if (minion == null || minion.Def == null) return;
            if (minion.Def.Code != "63029" && minion.Def.Code != "63032" &&
                minion.Def.Code != "63033")
                return;
            if (IsTextBlanked(minion)) return;   // 본문이 무효면 '격파될 때'도 없다
            // DefeatMinion 정리 전에 불리므로, 정리 뒤 버린 더미행과 겹치지 않게
            // 카드를 조우 덱으로 옮겨 표시한다(중앙 병합 시 정리 가드 확인 필요).
            minion.Zone = Zone.EncounterDeck;
            if (!EncounterDeck.Contains(minion)) EncounterDeck.Add(minion);
            Shuffle(EncounterDeck);
            Say($"{minion.Name}: 격파되어 조우 덱에 섞어 넣습니다.");
        }

        // ══════════════════════════════════════════════ 샹치 사용 횟수

        public bool W116ShangChiCanUse(PlayerState p)
        {
            if (p == null) return false;
            if (!_w116ShangChiStamp.TryGetValue(p, out int stamp) || stamp != Round)
                return true;
            return !_w116ShangChiUses.TryGetValue(p, out int uses) || uses < 2;
        }

        public void W116ShangChiUsed(PlayerState p)
        {
            if (p == null) return;
            if (!_w116ShangChiStamp.TryGetValue(p, out int stamp) || stamp != Round)
            {
                _w116ShangChiStamp[p] = Round;
                _w116ShangChiUses[p] = 0;
            }
            _w116ShangChiUses[p] = (_w116ShangChiUses.TryGetValue(p, out int u) ? u : 0) + 1;
        }
    }

}
