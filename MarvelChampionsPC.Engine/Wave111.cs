using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 11 구간 A — Fear No Evil 영웅부(코드 60001~60064, 데어데블·에코, 양면 포함 68면).
    /// 데어데블(정의)·에코(보호) 프리콘, [[감각]] 덱(60002~60006), 네메시스 2종.
    /// 카드별 효과는 Wave111Cards.cs, 등록은 Cards/Handlers/Wave111Handlers.cs.
    /// 데이터는 tools/wave11_60a_fragment.json 조각으로 병합한다(cards.json 직접 편집 금지 구간).
    /// 번역명은 WAVE11_TRANSLATION_CONFIRMED.md 확정본, 수치는 MarvelCDB + 실물 이미지 대조.
    ///
    /// ── 공용 파일 훅 호출 지점 (중앙 병합 담당) ──
    ///  1. Game.cs 셋업(영웅별 W105HeroSetup 옆):        W111HeroSetup(player);
    ///     // 데어데블 [[감각]] 덱 5장 생성·섞기, 타고난 반사신경(60038) 시작 카드 손에 넣기
    ///     PlayerActions.cs HeroSpecial/AlterEgoSpecial:
    ///       if (W111HeroSpecial()) return; / if (W111AlterEgoSpecial()) return;
    ///     // 데어데블 행동: 감각 덱 맨 위 플레이 / 에코 일상 난입은 형태 전환 훅(아래 7)
    ///  2. PlayerActions.cs ComputeCost: c += W111CostDelta(def);
    ///     // 할인 1 3종(60023 무술가·60026 변호사/경찰·60027 무술가/첩보원),
    ///     // 다음 카드/이벤트 할인(강화한 후각·데어데블 동료·사진 기억 반사),
    ///     // 동료 1명마다 +1(60048·60050)
    ///     PlayBlockReason: W111PlayBlock(card) 를 다른 웨이브 PlayBlock 옆에 연결
    ///     RequiresHero 목록: 60008 60011 60017 60018 60023 60031 60048 60050 60055
    ///       (60040a/b/c는 비용 ★이라 직접 플레이 차단 — W111PlayBlock이 막는다)
    ///     InterruptOnly 목록: 60049 60051 (적이 공격을 시작할 때)
    ///     Cards/CardLookupTables.cs HostPicks: 60025(Scheme)·60026(Minion)·60031(Enemy)
    ///       + PlayerActions needsHost 목록에 같은 3코드 추가.
    ///       감각 업그레이드 60002~60006은 감각 덱에서만 플레이되므로 HostPicks 불필요.
    ///  3. Players.cs HeroAtk: v += G.W111HeroAtkBonus(this);   // 빌리 클럽 +1 · 최선의 공격은... 방어 대체
    ///     Players.cs HeroThw: v += G.W111HeroThwBonus(this);   // 최선의 공격은... 방어 대체
    ///     Players.cs HeroDef_: v += G.W111HeroDefBonus(this);  // 타고난 반사신경·최선의 공격은...·로닌
    ///     Players.cs HeroRec: v += G.W111RecBonus(this);       // 매기 수녀 일상 +3
    ///     Players.cs HeroRetaliate: + G.W111HeroRetaliateBonus(); // 로닌 보복 1
    ///     Game.cs RetaliateOf: v += W111RetaliateBonus(c);
    ///     Game.cs TraitNameKo: Sense→감각 · Martial Artist→무술가 · Midnight Sun→미드나이트 선 · Dance→춤
    ///       (Attorney→변호사·Persona→페르소나는 기존 표 확인)
    ///     Game.cs 특성 별칭 표: { "감각", "Sense" }, { "무술가", "Martial Artist" },
    ///       { "미드나이트 선", "Midnight Sun" }, { "춤", "Dance" }
    ///  4. PlayerActions.cs 카드 플레이 뒤(W105AfterCardPlayed 옆):
    ///                                                  W111AfterCardPlayed(card, controller);
    ///     // 에코 보고 배운다(성향/기본 이벤트 끼우기) · 그림자 속 이동 반응 ·
    ///     // 즉흥/카타나 히어로 반응 · 할인 소모 · 감각 과부하 강제 반응(감각 업그레이드 진입)
    ///     동료 등장 뒤(OnAllyEnter):                  W111OnAllyEntered(ally); // 클록/대거 상호 작용 안내
    ///  5. PlayerActions.cs 히어로/동료 기본 공격·저지 수치 확정 전:
    ///       atk += W111BasicPowerBonus(attacker, true);   // 스틱 난입(+1 소진 / -1 준비)
    ///       thw += W111BasicPowerBonus(attacker, false);
    ///     히어로/동료 기본 공격 뒤:                   W111AfterBasicAttack(attacker, target);
    ///       // 레이더 센스(60005) 반응 · 고스트 라이더(60022) 난입은 공격 선언 전이 원문이라
    ///       // 선언 직후·피해 확정 전 지점이 있으면 그쪽이 정확하다(없으면 이 훅 근사)
    ///     동료 기본 저지 뒤:                          W111AfterAllyThwart(ally); // 블라인드스팟
    ///     동료 기본 능력 뒤(공격/저지 공통):          W111AfterAllyBasicPower(ally); // 데어데블 동료
    ///     Game.cs ConsequentialDamage 시작:
    ///       if (W111ConsequentialRedirect(ally, amount)) return; // 엘렉트라→데어데블
    ///       amount = W111ConsequentialReduce(ally, amount);     // 대거 -1 (클록 있을 때)
    ///  6. Game.cs DealDamage 초입(강인함 처리 전):
    ///       if (W111CannotTakeDamage(target)) { Say(...); return 0; }
    ///       // 배후 조종자/킹핀의 부하: 킹핀 피해 불가 · 킹핀 밑에서 자람: 에코는 킹핀 피해 불가
    ///     Encounter.cs PutMinion 교전 지정 뒤:        W111OnMinionEngaged(c); // (현재 효과 없음, 확장 자리)
    ///     Game.cs DefeatMinion 장착물 정리 전:        W111OnMinionDefeated(minion);
    ///       // 예민한 촉각/강화한 후각 난입(격파될 때) · 넬슨 앤 머독은 음모 격파 훅(아래)
    ///     부가 음모 격파 직전(위협 0 확정·정리 전):   W111OnSideSchemeDefeated(scheme, credit);
    ///       // 감각 업그레이드 난입 · 우연한 만남은 기존 V38TryChanceEncounter가 처리 ·
    ///       // 넬슨 앤 머독(변호사 격파) · 은신 훈련(정확히 격파 — 근사, 아래 참고)
    ///     Wave71.cs W71PlayerSideSchemeReward switch에 추가:
    ///       if (W111PlayerSideSchemeReward(scheme, credit)) break;
    ///       // 감각 집중(60012) · 긴장 완화(60024) · 초능력 훈련(60056)
    ///     Game.cs RemoveThreat 진입:                  if (W111ThreatRemovalBlocked(scheme, via)) { Say(...); return; }
    ///       // 감각 집중: 데어데블/맷 머독만 제거 가능
    ///     위협 제거 뒤(RemoveThreat 말미):            W111AfterThreatRemoved(scheme, amount, via);
    ///       // 킹핀 밑에서 자람 반응(저지한 위협을 의무에 놓기)
    ///  7. 형태 전환 뒤(OnFormChanged 말미):            W111AfterFormChanged(player, toHero);
    ///       // 마야 로페즈 난입(히어로 전환 시 성향/기본 이벤트 탐색)
    ///     회복 뒤(Recover 말미):                      W111AfterRecover(player);
    ///       // 매기 수녀 반응(상태 버리기) · 감각 과부하 일상 반응(버리기)
    ///     단계 종료:                                  W111EndOfPhase(); // 할인 만료 정리
    ///  8. VillainPhase.cs 적 활성화: 공격하려 할 때 암약으로 바꾸는 분기
    ///    (W101ImitationSchemesInstead 옆):
    ///       if (W111KingpinSchemesInstead(enemy, targetPlayer)) heroForm = false;
    ///     적 공격 선언 뒤(방어자 선언 전):            W111OfferEnemyAttackInterrupts(attacker, targetPlayer);
    ///       // 주목 끌기(60049)·강력한 펀치(60051)·홀로 맞서기(60054)·예민한 청각(60004, -3은 아래)
    ///     적 공격력 계산: atk += W111EnemyAtkDelta(attacker); // 예민한 청각 -3 · 법적 문제 암약 -2는 암약 계산에
    ///     적 암약 계산: sch += W111EnemySchDelta(enemy);      // 법적 문제 -2
    ///     적 공격 종료 뒤:                            W111AfterEnemyAttack(attacker); // 청각 보정 해제
    ///     빌런 단계 가속 합계(AccelTotal): 클록(60020) 가속 1은 데이터 accel로 들어가며,
    ///       대거가 있으면 제외해야 한다 — AccelTotal에서 W111AccelExcluded(card)면 건너뛴다.
    ///     관통 판정: W111AttackPiercing(attacker)     // 도난당한 사이 장착 적
    ///     부스트 카드 공개 뒤:                        W111AfterBoostRevealed(boost); // 세상에서 가장 치명적인 사나이 뒷면 부스트
    ///       (불스아이 공격 시 뒷면 부스트 1장 — 공격 선언 지점 W111BeforeEnemyAttack(attacker)도 제공)
    ///  9. Encounter.cs ResolveObligation:              if (W111ResolveObligation(c)) { Ui.Refresh(); return; }
    ///     // 감각 과부하·킹핀 밑에서 자람은 플레이 영역에 남는 의무라 여기서 놓고 true
    ///     PlayerActions.cs ActivateCardCore(W101CardAction 옆): if (W111CardAction(c)) { Ui.Refresh(); return; }
    ///     CanActivate: W111IsActivatable(c) 를 다른 웨이브 옆에 연결
    ///     BuildPaymentOptions 말미:                   W111AddResourceOptions(opts, playing);
    ///       // 미국 수어(60043) 히어로 자원 — 이벤트 결제에서만
    ///     ApplyPayment 분기: else if (o.Source == "w111asl") W111ResourceUsed(o);
    /// 10. Encounter.cs SideSchemeBaseThreat 인당 표 추가:
    ///        60056 → 3, 60062 → 2
    ///     (실물 인쇄 3[per_hero]/2[per_hero] 이미지 확인. 감각 집중 4·긴장 완화 4·
    ///      세상에서 가장 치명적인 사나이 5는 고정 — baseThreatFixed=true.)
    /// 11. Core.cs PackOwner "60"→"fne" · Ui/Menu.cs PackNameKo "fne"→"악을 두려워 말라"
    ///     Progress.cs 데어데블/에코 해금(웨이브11 규칙은 중앙 결정)
    ///     Deck.cs 팀업 쌍: (데어데블, 엘렉트라) 60031 · (데어데블, 에코) 60055
    ///     Duo.cs AnyPlayerControlCodes: 60028 추가 (아무 플레이어의 조종으로)
    /// 12. 재판 별칭: 우연한 만남(60025=26034)은 V38TryChanceEncounter가 코드 무관하게
    ///     장착물을 보는지 확인 필요. 강력한 펀치(60051=32014)·초능력 훈련(60056=40059)은
    ///     이 구간 핸들러/보상이 따로 맡으므로 원본 핸들러와 중복 등록하지 말 것.
    ///
    /// ── 근사/확인 필요 ──
    ///  · 사진 기억 반사(60040a/b/c): 끼워진 이벤트를 손으로 옮겨 PlayCard로 플레이한다.
    ///    결제를 취소하면 이벤트가 손에 남는다(원문은 끼워진 채 플레이).
    ///  · 은신 훈련(60028) "정확히 격파"는 격파 시점 위협이 0인지만으로 판정한다
    ///    (초과 제거 여부까지는 추적하지 않음 — 저지 수치와 남은 위협 비교 훅이 있으면 정확해진다).
    ///  · 예민한 청각(60004)은 잔존 근사 23(2026-12-26)에서 공격 대상을
    ///    데어데블로 강제 전환하도록 연결했다(Active 전환 + 공격 뒤 복원).
    ///  · 고스트 라이더(60022) 난입은 기본 공격 뒤 훅에서 제시한다(원문은 공격할 때).
    ///  · 주목 끌기·강력한 펀치·홀로 맞서기는 적 공격 선언 훅에서 제시한다.
    ///    홀로 맞서기의 준비는 방어 선언 전이라야 의미가 있다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 판정·공용

        public bool W111IsDaredevil(PlayerState p) =>
            p != null && p.HeroDef != null && p.HeroDef.Code == "60001a";

        public bool W111IsEcho(PlayerState p) =>
            p != null && p.HeroDef != null && p.HeroDef.Code == "60037a";

        public PlayerState W111DaredevilPlayer() =>
            Players.FirstOrDefault(p => p != null && !p.Defeated && W111IsDaredevil(p));

        public PlayerState W111EchoPlayer() =>
            Players.FirstOrDefault(p => p != null && !p.Defeated && W111IsEcho(p));

        public static bool W111Code(Card c, string code) =>
            c != null && c.Def != null && c.Def.Code == code;

        public static bool W111IsSense(Card c) =>
            c != null && c.Def != null && c.Def.Set == "daredevil_sense_deck";

        /// <summary>선택 반응 창 — 쓰면 true.</summary>
        public bool W111Ask(string title, string message, string code, string useLabel)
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

        /// <summary>종류 지정 자원 소비 — W93SpendMix 재사용.</summary>
        public bool W111SpendMix(string mix, string title, string previewCode) =>
            W93SpendMix(mix, title, previewCode);

        /// <summary>일반 비용 결제(감각 업그레이드 등). 취소·부족이면 false.</summary>
        public bool W111PayCost(int cost, string title, string previewCode)
        {
            if (cost <= 0) return true;
            var req = new PaymentRequest
            {
                Title = title,
                CardKo = title,
                Message = "비용 " + Josa.Eul(cost) + " 지불하세요.",
                Cost = cost,
                CancelLabel = "취소"
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay))
            {
                Say(title + ": 비용을 내지 않았습니다.");
                return false;
            }
            ApplyPayment(pay, cost);
            return true;
        }

        /// <summary>덱·버린 더미에서 조건에 맞는 카드 1장을 찾아 손에 넣는다.</summary>
        public Card W111SearchToHand(PlayerState owner, Func<Card, bool> filter,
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
                else
                {
                    var p = new ChoicePrompt
                    {
                        Title = source,
                        Message = "덱과 버린 더미에서 카드 1장을 찾아 손에 넣습니다.",
                        PreviewCode = previewCode,
                        CancelLabel = optional ? "찾지 않는다" : "취소",
                        Cancelable = optional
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

        // ══════════════════════════════════════════════ 셋업

        private readonly Dictionary<PlayerState, List<Card>> _w111SenseDecks =
            new Dictionary<PlayerState, List<Card>>();
        private readonly HashSet<PlayerState> _w111SenseReady = new HashSet<PlayerState>();

        /// <summary>그 플레이어의 [[감각]] 덱(맨 위가 [0]). 셋업 전이면 만들어 둔다.</summary>
        public List<Card> W111SenseDeck(PlayerState player)
        {
            if (player == null) return new List<Card>();
            List<Card> deck;
            if (!_w111SenseDecks.TryGetValue(player, out deck))
            {
                deck = new List<Card>();
                _w111SenseDecks[player] = deck;
            }
            if (!_w111SenseReady.Contains(player) && W111IsDaredevil(player))
            {
                _w111SenseReady.Add(player);
                foreach (string code in new[] { "60002", "60003", "60004", "60005", "60006" })
                {
                    if (!CardDatabase.All.ContainsKey(code)) continue;
                    Card c = NewCard(code);
                    c.Zone = Zone.SetAside;
                    c.Owner = player;
                    c.FaceDown = true;
                    deck.Add(c);
                }
                Shuffle(deck);
            }
            return deck;
        }

        public int W111SenseDeckCount(PlayerState player) => W111SenseDeck(player).Count;

        /// <summary>셋업: 감각 덱 생성 + 타고난 반사신경(60038) 시작 카드.</summary>
        public void W111HeroSetup(PlayerState player)
        {
            if (player == null || player.Defeated) return;
            if (W111IsDaredevil(player))
            {
                var deck = W111SenseDeck(player);
                Say("셋업: 맷 머독이 [[감각]] 덱 " + deck.Count + "장을 가지고 시작합니다.");
            }
            // 시작(Starting): 시작 손패를 뽑기 전에 손에 넣을 수 있다.
            // 셋업 훅 시점에 손패가 이미 있으면 덱에서 찾아 손에 더하는 근사로 해결한다.
            Card starting = player.Deck.FirstOrDefault(c => W111Code(c, "60038"));
            if (starting != null)
            {
                using (As(player))
                {
                    if (W111Ask("타고난 반사신경",
                            "시작: 타고난 반사신경을 손에 넣겠습니까?",
                            "60038", "손에 넣는다"))
                    {
                        player.Deck.Remove(starting);
                        ResetCard(starting);
                        starting.Zone = Zone.Hand;
                        starting.Owner = player;
                        EnterHand(player, starting);
                        Say("타고난 반사신경: 시작 카드로 손에 넣습니다.");
                    }
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 아이덴티티 행동

        /// <summary>데어데블 행동 — 감각 덱 맨 위 카드를 손에 있는 것처럼 플레이(비용 지불).</summary>
        public bool W111HeroSpecial()
        {
            if (HeroDef == null) return false;
            if (HeroDef.Code == "60037a")
            {
                Say("에코: 보고 배운다(성향/기본 이벤트를 플레이한 뒤 끼우기) 반응만 있습니다.");
                return true;
            }
            if (HeroDef.Code != "60001a") return false;
            if (Form != Form.Hero)
            {
                Say("초인적인 감각: 히어로 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (Identity != null && IsTextBlanked(Identity))
            {
                Say("초인적인 감각: 아이덴티티 본문이 무효입니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var deck = W111SenseDeck(Active);
            if (deck.Count == 0)
            {
                Say("초인적인 감각: [[감각]] 덱이 비어 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Card top = deck[0];
            Say("초인적인 감각: [[감각]] 덱 맨 위 '" + Josa.QEul(top.Name) + " 플레이합니다.");
            W111PlaySenseUpgrade(Active, top, false, "초인적인 감각");
            return true;
        }

        /// <summary>일상 면 직접 행동은 없다(맷 머독 강제 난입·마야 로페즈 난입은 훅 담당).</summary>
        public bool W111AlterEgoSpecial()
        {
            if (HeroDef == null) return false;
            if (HeroDef.Code == "60001a")
            {
                Say("맷 머독: [[감각]] 업그레이드가 플레이 영역을 떠나려 하면 감각 덱 맨 아래로 갑니다.");
                return true;
            }
            if (HeroDef.Code == "60037a")
            {
                Say("마야 로페즈: 히어로 형태로 전환할 때 성향/기본 이벤트를 찾을 수 있습니다.");
                return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════ 감각 업그레이드 플레이·이탈

        /// <summary>감각 업그레이드가 장착될 수 있는 대상 목록.</summary>
        public List<Card> W111SenseHosts(Card upgrade)
        {
            var list = new List<Card>();
            if (upgrade == null || upgrade.Def == null) return list;
            switch (upgrade.Def.Code)
            {
                case "60002":
                case "60003":
                    list.AddRange(Enemies);
                    if (MainScheme != null) list.Add(MainScheme);
                    list.AddRange(VisibleSideSchemes()); // 구간11 재검수 B: 3B 중복·타시간대 제외
                    break;
                case "60004":
                case "60005":
                    list.AddRange(Enemies);
                    break;
                case "60006":
                    if (MainScheme != null) list.Add(MainScheme);
                    list.AddRange(VisibleSideSchemes()); // 구간11 재검수 B: 3B 중복·타시간대 제외
                    break;
            }
            return list.Where(c => c != null).ToList();
        }

        /// <summary>
        /// 감각 덱의 업그레이드를 플레이한다(대상 선택 → 비용 → 장착).
        /// 성공하면 true. 취소하면 감각 덱에 그대로 남는다.
        /// </summary>
        public bool W111PlaySenseUpgrade(PlayerState owner, Card upgrade, bool ignoreCost, string source)
        {
            if (owner == null || upgrade == null || upgrade.Def == null || GameEnded) return false;
            using (As(owner))
            {
                var hosts = W111SenseHosts(upgrade);
                if (hosts.Count == 0)
                {
                    Say(source + ": " + Josa.Eul(upgrade.Name) + " 장착할 대상이 없습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return false;
                }
                Card host = hosts.Count == 1 ? hosts[0]
                    : PickCharacter(upgrade.Name + " — 장착할 대상", hosts);
                if (host == null) return false;
                int cost = ignoreCost ? 0 : Math.Max(0, upgrade.Def.Cost);
                if (cost > 0 && !W111PayCost(cost, upgrade.Name, upgrade.Def.Code))
                    return false;
                var deck = W111SenseDeck(owner);
                deck.Remove(upgrade);
                ResetCard(upgrade);
                upgrade.Zone = Zone.Play;
                upgrade.Owner = owner;
                upgrade.Host = host;
                upgrade.FaceDown = false;
                if (!host.Attachments.Contains(upgrade)) host.Attachments.Add(upgrade);
                Say(source + ": " + Josa.Eul(upgrade.Name) + " " + host.Name + "에게 장착합니다." +
                    (ignoreCost ? " (비용 무시)" : ""));
                Ui.Refresh();
                W111AfterSenseEntered(owner, upgrade);
                return true;
            }
        }

        /// <summary>감각 업그레이드가 들어온 뒤 — 감각 과부하(60032) 강제 반응.</summary>
        public void W111AfterSenseEntered(PlayerState owner, Card upgrade)
        {
            if (owner == null || GameEnded) return;
            Card obligation = owner.Play.FirstOrDefault(c => W111Code(c, "60032") && !IsTextBlanked(c));
            if (obligation == null || owner.Identity == null) return;
            Say("감각 과부하: [[감각]] 업그레이드가 들어와 피해 1점을 받습니다.");
            DealDamage(owner.Identity, 1, false, "감각 과부하");
            Ui.Refresh();
        }

        /// <summary>
        /// 감각 업그레이드가 플레이 영역을 떠날 때 — 버리는 대신 감각 덱 맨 아래로
        /// (맷 머독 강제 난입). 처리했으면 true(호출부는 일반 버리기를 건너뛴다).
        /// </summary>
        public bool W111SenseLeavesPlay(Card upgrade, string source)
        {
            if (!W111IsSense(upgrade)) return false;
            PlayerState owner = upgrade.Owner ?? W111DaredevilPlayer() ?? Active;
            if (upgrade.Host != null) upgrade.Host.Attachments.Remove(upgrade);
            upgrade.Host = null;
            ResetCard(upgrade);
            upgrade.Zone = Zone.SetAside;
            upgrade.Owner = owner;
            upgrade.FaceDown = true;
            var deck = W111SenseDeck(owner);
            if (!deck.Contains(upgrade)) deck.Add(upgrade);   // 맨 아래
            Say(source + ": " + Josa.Eun(upgrade.Name) + " 버려지는 대신 [[감각]] 덱 맨 아래로 갑니다. (감각 덱 " +
                deck.Count + "장)");
            Ui.Refresh();
            return true;
        }

        /// <summary>감각 덱에서 원하는 업그레이드를 골라 플레이(증언 청취·두려움을 모르는 사나이·감각 집중).</summary>
        public bool W111ChooseSenseAndPlay(PlayerState owner, bool ignoreCost, string source, bool optional)
        {
            if (owner == null) return false;
            var deck = W111SenseDeck(owner);
            if (deck.Count == 0)
            {
                Say(source + ": [[감각]] 덱이 비어 있습니다.");
                return false;
            }
            using (As(owner))
            {
                var p = new ChoicePrompt
                {
                    Title = source,
                    Message = "[[감각]] 덱에서 업그레이드 1장을 골라 플레이합니다. (섞지 않습니다.)",
                    CancelLabel = optional ? "플레이하지 않는다" : "취소",
                    Cancelable = optional
                };
                foreach (Card c in deck) p.Add(c.Name, c);
                int i = Choose(p);
                if (i < 0 || i >= p.Options.Count) return false;
                Card pick = (Card)p.Options[i].Tag;
                return W111PlaySenseUpgrade(owner, pick, ignoreCost, source);
            }
        }

        // ══════════════════════════════════════════════ 비용·플레이 차단

        private sealed class W111Discount
        {
            public int Amount;
            public int Stamp;        // W71PhaseStamp (단계) 또는 Round (라운드)
            public bool RoundScope;  // true면 라운드 기준
            public bool EventOnly;
        }

        private readonly Dictionary<PlayerState, W111Discount> _w111Discounts =
            new Dictionary<PlayerState, W111Discount>();

        /// <summary>다음 카드/이벤트 할인 등록(강화한 후각·데어데블 동료·사진 기억 반사).</summary>
        public void W111GrantDiscount(PlayerState player, int amount, bool eventOnly, bool roundScope, string source)
        {
            if (player == null || amount <= 0) return;
            W111Discount cur;
            if (_w111Discounts.TryGetValue(player, out cur) && cur != null)
                amount += cur.Amount;   // 중첩 근사 — 먼저 등록된 범위 유지
            else
                cur = new W111Discount { EventOnly = eventOnly, RoundScope = roundScope };
            cur.Amount = amount;
            cur.Stamp = roundScope ? Round : W71PhaseStamp;
            _w111Discounts[player] = cur;
            Say(source + ": 다음 " + (eventOnly ? "이벤트" : "카드") + " 비용 -" + amount);
        }

        private W111Discount W111LiveDiscount(PlayerState player)
        {
            if (player == null) return null;
            W111Discount d;
            if (!_w111Discounts.TryGetValue(player, out d) || d == null) return null;
            int now = d.RoundScope ? Round : W71PhaseStamp;
            if (d.Stamp != now) { _w111Discounts.Remove(player); return null; }
            return d;
        }

        /// <summary>ComputeCost 보정 — 양수면 비용 증가, 음수면 할인.</summary>
        public int W111CostDelta(CardDef def)
        {
            if (def == null || Active == null) return 0;
            int delta = 0;
            // 할인 1 (특성 조건)
            if (Identity != null)
            {
                if (def.Code == "60023" && HasTrait(Identity, "Martial Artist")) delta -= 1;
                if (def.Code == "60026" && (HasTrait(Identity, "Attorney") || HasTrait(Identity, "Police"))) delta -= 1;
                if (def.Code == "60027" && (HasTrait(Identity, "Martial Artist") || HasTrait(Identity, "Spy"))) delta -= 1;
            }
            // 동료 1명마다 +1
            if (def.Code == "60048" || def.Code == "60050")
                delta += Play.Count(c => c != null && c.Def != null && c.Def.Kind == CardType.Ally);
            // 다음 카드/이벤트 할인
            W111Discount d = W111LiveDiscount(Active);
            if (d != null && (!d.EventOnly || def.Kind == CardType.Event))
                delta -= d.Amount;
            return delta;
        }

        /// <summary>팀업 두 캐릭터가 모두 플레이 영역에 있는가(아이덴티티·동료 이름 기준).</summary>
        public bool W111TeamUpInPlay(string a, string b)
        {
            bool Has(string name) =>
                Players.Any(p => p != null && p.Identity != null && p.Identity.Def != null &&
                                 p.Identity.Def.En == name) ||
                AllPlay.Any(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Def.En == name);
            return Has(a) && Has(b);
        }

        /// <summary>플레이 차단 사유(없으면 null).</summary>
        public string W111PlayBlock(Card card)
        {
            if (card == null || card.Def == null) return null;
            switch (card.Def.Code)
            {
                case "60040a":
                case "60040b":
                case "60040c":
                    return "사진 기억 반사는 비용이 ★이라 직접 플레이할 수 없습니다. 히어로 형태에서 버려 에코 아래에 끼워진 이벤트를 플레이하세요.";
                case "60008":
                case "60011":
                case "60023":
                case "60048":
                case "60050":
                    return Form == Form.Hero ? null
                        : Josa.Eun(card.Name) + " 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
                case "60009":
                    return Form == Form.AlterEgo ? null
                        : "증언 청취는 일상 행동이라 일상 형태에서만 플레이할 수 있습니다.";
                case "60049":
                case "60051":
                    return Josa.Eun(card.Name) + " 적이 공격을 시작할 때 쓰는 난입 이벤트라 직접 플레이할 수 없습니다.";
                case "60025":
                    // 구간24 A2 — 음모당 최대 1장(26034 포함)이라 붙일 음모가 없으면 막는다.
                    return SideSchemes.Any(s => !s.Attachments.Any(a => a.Def != null && (a.Def.Code == "26034" || a.Def.Code == "60025"))) ? null
                        : "우연한 만남: 장착할 부가 음모가 없습니다. (음모당 최대 1장)";
                case "60026":
                    // 구간61 E6 — Max 1 per minion: 아직 법적 문제가 없는 하수인이 있어야 한다.
                    return Minions.Any(m => !m.Attachments.Any(a => W111Code(a, "60026"))) ? null
                        : "법적 문제: 장착할 하수인이 없습니다. (하수인당 최대 1장)";
                case "60031":
                    if (!Enemies.Any()) return "악마와의 춤: 장착할 적이 없습니다.";
                    return W111TeamUpInPlay("Daredevil", "Elektra") ? null
                        : "악마와의 춤: 팀업(데어데블과 엘렉트라) — 두 캐릭터가 모두 플레이 영역에 있어야 합니다.";
                case "60055":
                    if (Form != Form.Hero)
                        return "악을 보지도 듣지도 말라는 히어로 행동이라 히어로 형태에서만 플레이할 수 있습니다.";
                    return W111TeamUpInPlay("Daredevil", "Echo") ? null
                        : "악을 보지도 듣지도 말라: 팀업(데어데블과 에코) — 두 캐릭터가 모두 플레이 영역에 있어야 합니다.";
            }
            return null;
        }

        // ══════════════════════════════════════════════ 수치 보정

        /// <summary>최선의 공격은...(60052) — 저지/공격 대신 방어 사용 중인가.</summary>
        public bool W111BestOffense(PlayerState p) =>
            p != null && p.Play.Any(c => W111Code(c, "60052") && !IsTextBlanked(c));

        public int W111HeroDefBonus(PlayerState p)
        {
            if (p == null) return 0;
            int v = 0;
            if (p.Play.Any(c => W111Code(c, "60038") && !IsTextBlanked(c))) v += 1;
            if (W111BestOffense(p)) v += 1;
            if (W111RoninActive(p)) v += 1;
            return v;
        }

        /// <summary>로닌(60053) — 동료를 조종하지 않을 때 방어 +1·보복 1.</summary>
        public bool W111RoninActive(PlayerState p) =>
            p != null && p.Play.Any(c => W111Code(c, "60053") && !IsTextBlanked(c)) &&
            !p.Play.Any(c => c != null && c.Def != null && c.Def.Kind == CardType.Ally);

        public int W111HeroAtkBonus(PlayerState p)
        {
            if (p == null) return 0;
            int v = 0;
            if (W111IsDaredevil(p) && p.Play.Any(c => W111Code(c, "60017") && !IsTextBlanked(c)))
                v += 1;   // 빌리 클럽
            if (W111BestOffense(p) && p.Identity != null)
                v += (p.HeroDef != null ? p.HeroDef.Def : 0) + W111HeroDefBonus(p) -
                     (p.HeroDef != null ? p.HeroDef.Atk : 0);
            return v;
        }

        public int W111HeroThwBonus(PlayerState p)
        {
            if (p == null) return 0;
            int v = 0;
            if (W111BestOffense(p) && p.Identity != null)
                v += (p.HeroDef != null ? p.HeroDef.Def : 0) + W111HeroDefBonus(p) -
                     (p.HeroDef != null ? p.HeroDef.Thw : 0);
            return v;
        }

        /// <summary>매기 수녀(60016) — 맷 머독 회복 +3.</summary>
        public int W111RecBonus(PlayerState p)
        {
            if (p == null || p.Form != Form.AlterEgo) return 0;
            return p.Play.Any(c => W111Code(c, "60016") && !IsTextBlanked(c)) ? 3 : 0;
        }

        public int W111HeroRetaliateBonus() => W111RoninActive(Active) ? 1 : 0;

        public int W111RetaliateBonus(Card c)
        {
            if (c == null) return 0;
            PlayerState owner = PlayerOf(c);
            if (owner == null || owner.Identity != c) return 0;
            return W111RoninActive(owner) ? 1 : 0;
        }

        /// <summary>클록(60020) 가속 아이콘 — 대거가 있으면 잃는다.</summary>
        public bool W111AccelExcluded(Card c)
        {
            if (!W111Code(c, "60020")) return false;
            return AllPlay.Any(x => W111Code(x, "60021") && !IsTextBlanked(x));
        }

        // ══════════════════════════════════════════════ 에코 끼워진 이벤트

        private readonly Dictionary<PlayerState, List<Card>> _w111EchoTucked =
            new Dictionary<PlayerState, List<Card>>();
        private readonly HashSet<Card> _w111NoTuck = new HashSet<Card>();

        public List<Card> W111EchoTucked(PlayerState player)
        {
            if (player == null) return new List<Card>();
            List<Card> list;
            if (!_w111EchoTucked.TryGetValue(player, out list))
            {
                list = new List<Card>();
                _w111EchoTucked[player] = list;
            }
            return list;
        }

        public int W111EchoTuckedCount(PlayerState player) => W111EchoTucked(player).Count;

        /// <summary>성향/기본 이벤트인가(보고 배운다·연습이 완벽을 만든다·안무 판정).</summary>
        public static bool W111IsAspectOrBasicEvent(CardDef def) =>
            def != null && def.Kind == CardType.Event &&
            (def.Faction == Faction.Justice || def.Faction == Faction.Aggression ||
             def.Faction == Faction.Leadership || def.Faction == Faction.Protection ||
             def.Faction == Faction.Basic);

        /// <summary>이벤트를 에코 아래에 끼운다(3장 초과 시 남길 3장 선택).</summary>
        public bool W111TuckUnderEcho(PlayerState echo, Card card, string source)
        {
            if (echo == null || card == null || card.Def == null) return false;
            var tucked = W111EchoTucked(echo);
            if (tucked.Contains(card)) return false;
            ResetCard(card);
            card.Zone = Zone.SetAside;
            card.Owner = echo;
            card.Host = echo.Identity;
            tucked.Add(card);
            Say(source + ": " + Josa.Eul(card.Name) + " 에코 아래에 끼웁니다. (끼워진 카드 " + tucked.Count + "장)");
            while (tucked.Count > 3)
            {
                // 구간61 P7 — 4장이든 그 이상이든 남길 3장을 플레이어가 고른다.
                Card drop = PickCharacter(source + " — 버릴 끼워진 카드 (3장만 남깁니다)", tucked.ToList(), true);
                if (drop == null) drop = tucked[0];
                tucked.Remove(drop);
                drop.Host = null;
                ResetCard(drop);
                drop.Zone = Zone.Discard;
                echo.Discard.Add(drop);
                Say(source + ": 끼워진 " + Josa.Eul(drop.Name) + " 버립니다.");
            }
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 카드 플레이 뒤

        /// <summary>
        /// 보고 배운다 · 그림자 속 이동 · 즉흥/카타나 · 할인 소모.
        /// controller는 카드를 플레이한 플레이어.
        /// </summary>
        public void W111AfterCardPlayed(Card card, PlayerState controller)
        {
            if (card == null || card.Def == null || GameEnded) return;
            PlayerState owner = controller ?? ControllerOf(card) ?? Active;

            // 할인 소모 — 이 카드가 할인 대상이었으면 소모한다.
            W111Discount d = W111LiveDiscount(owner);
            if (d != null && (!d.EventOnly || card.Def.Kind == CardType.Event))
                _w111Discounts.Remove(owner);

            // 그림자 속 이동(60027) 반응 — 카드 플레이 뒤 위협 1 제거 (이 카드 포함)
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                Card shadow = p.Play.FirstOrDefault(c => W111Code(c, "60027") && !IsTextBlanked(c));
                if (shadow == null || p != owner) continue;
                using (As(p))
                {
                    if (W111Ask("그림자 속 이동",
                            "카드를 플레이했습니다. 음모 하나에서 위협 1개를 제거하겠습니까?",
                            "60027", "위협 1개를 제거한다"))
                    {
                        Card sch = PickSchemeForThreatRemoval(1);
                        if (sch != null) RemoveThreat(sch, 1, "그림자 속 이동", ThreatRemovalSource.HeroThwart);
                    }
                }
                if (GameEnded) return;
            }

            if (card.Def.Kind != CardType.Event) return;

            // 즉흥(60046)·에코의 카타나(60045) 히어로 반응
            if (owner.Form == Form.Hero && !IsTextBlanked(owner.Identity))
            {
                Card improv = owner.Play.FirstOrDefault(c => W111Code(c, "60046") && !IsTextBlanked(c));
                if (improv != null)
                {
                    using (As(owner))
                    {
                        if (HasTrait(card, "Attack") && owner.Identity.Damage > 0 &&
                            W111Ask("즉흥", "[[공격]] 이벤트를 플레이했습니다. 에코의 피해 1점을 치료하겠습니까?",
                                "60046", "피해 1점 치료"))
                        {
                            Heal(owner.Identity, 1);
                            Say("즉흥: 에코의 피해 1점을 치료합니다.");
                        }
                        if (HasTrait(card, "Defense") &&
                            W111Ask("즉흥", "[[방어]] 이벤트를 플레이했습니다. 음모 하나에서 위협 1개를 제거하겠습니까?",
                                "60046", "위협 1개 제거"))
                        {
                            Card sch = PickSchemeForThreatRemoval(1);
                            if (sch != null) RemoveThreat(sch, 1, "즉흥", ThreatRemovalSource.Direct);
                        }
                        if (HasTrait(card, "Thwart") && Enemies.Any() &&
                            W111Ask("즉흥", "[[저지]] 이벤트를 플레이했습니다. 적 하나에게 피해 1점을 주겠습니까?",
                                "60046", "피해 1점"))
                        {
                            Card foe = PickEnemy("즉흥 — 피해 1");
                            if (foe != null) DealDamage(foe, 1, false, "즉흥", true);
                        }
                    }
                    if (GameEnded) return;
                }
                Card katana = owner.Play.FirstOrDefault(c => W111Code(c, "60045") &&
                    !c.Exhausted && !IsTextBlanked(c));
                if (katana != null && Enemies.Any())
                {
                    int dmg = Math.Max(0, card.Def.Cost);
                    using (As(owner))
                    {
                        if (W111Ask("에코의 카타나",
                                "이벤트를 플레이했습니다. 에코의 카타나를 소진해 적 하나에게 피해 " + dmg +
                                "점(관통)을 주겠습니까?",
                                "60045", "소진한다 — 피해 " + dmg + "점"))
                        {
                            katana.Exhausted = true;
                            Card foe = PickEnemy("에코의 카타나 — 피해 " + dmg);
                            if (foe != null && dmg > 0)
                            {
                                Say("에코의 카타나: " + foe.Name + "에게 피해 " + dmg + "점 (관통)");
                                // 웨이브11 검수 — 이 공격은 관통을 얻으므로 강인함·보복이 적용되는 공격 경로로 처리한다.
                                StrikeAndRetaliate(owner.Identity, foe, dmg, "에코의 카타나", true, false, true);
                            }
                        }
                    }
                    if (GameEnded) return;
                }
            }

            // 보고 배운다 — 성향/기본 이벤트를 에코 아래에 끼운다.
            PlayerState echo = W111EchoPlayer();
            if (echo != null && echo.Form == Form.Hero && echo.Identity != null &&
                !IsTextBlanked(echo.Identity) && W111IsAspectOrBasicEvent(card.Def) &&
                !_w111NoTuck.Contains(card))
            {
                // 이벤트는 해결 뒤 소유자의 버린 더미에 있다.
                PlayerState discarder = Players.FirstOrDefault(p => p != null && p.Discard.Contains(card));
                if (discarder != null)
                {
                    using (As(echo))
                    {
                        if (W111Ask("보고 배운다",
                                Josa.QEul(card.Name) + " 에코 아래에 끼우겠습니까?",
                                "60037a", "끼운다"))
                        {
                            discarder.Discard.Remove(card);
                            W111TuckUnderEcho(echo, card, "보고 배운다");
                        }
                    }
                }
            }
            _w111NoTuck.Remove(card);
            Ui.Refresh();
        }

        /// <summary>동료 등장 뒤 — 클록/대거 상호 작용 안내(수치는 데이터·훅 담당).</summary>
        public void W111OnAllyEntered(Card ally)
        {
            if (ally == null || GameEnded) return;
            if (W111Code(ally, "60021") && AllPlay.Any(c => W111Code(c, "60020")))
                Say("대거: 클록이 모든 [acceleration] 아이콘을 잃고, 대거는 결과 피해를 1점 덜 받습니다.");
            if (W111Code(ally, "60020") && AllPlay.Any(c => W111Code(c, "60021")))
                Say("클록: 대거가 플레이 영역에 있어 [acceleration] 아이콘을 잃습니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 기본 능력 훅

        /// <summary>스틱(60029) 난입 — 아군 [[무술가]] 기본 능력 +1(소진)/-1(준비).</summary>
        public int W111BasicPowerBonus(Card character, bool isAttack) =>
            W111BasicPowerBonus(character, isAttack ? "공격" : "저지");

        /// <summary>Wave 11 중앙 검수 — 기본 방어·기본 회복도 기본 능력이라 스틱 ±1 대상이다.</summary>
        public int W111BasicPowerBonus(Card character, string word)
        {
            if (GameEnded || character == null || character.Def == null) return 0;
            if (!HasTrait(character, "Martial Artist")) return 0;
            PlayerState owner = ControllerOf(character) ?? PlayerOf(character) ?? Active;
            Card stick = null;
            PlayerState stickOwner = null;
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                stick = p.Play.FirstOrDefault(c => W111Code(c, "60029") && !IsTextBlanked(c));
                if (stick != null) { stickOwner = p; break; }
            }
            if (stick == null) return 0;
            using (As(stickOwner))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "스틱",
                    Message = Josa.Iga(character.Name) + " 기본 " + Josa.Eul(word) + " 사용합니다.",
                    PreviewCode = "60029",
                    CancelLabel = "사용하지 않는다",
                    Mode = ChoiceMode.Interrupt
                };
                if (!stick.Exhausted)
                    prompt.Add("스틱을 소진 → 이번 " + word + " +1", "plus");
                prompt.Add("이번 " + word + " -1 → 스틱을 준비시킨다", "minus");
                int i = Choose(prompt);
                if (i < 0 || i >= prompt.Options.Count) return 0;
                string pick = prompt.Options[i].Tag as string;
                if (pick == "plus")
                {
                    stick.Exhausted = true;
                    Say("스틱: 소진해 " + character.Name + "의 이번 " + word + " +1");
                    Ui.Refresh();
                    return 1;
                }
                if (pick == "minus")
                {
                    if (stick.Exhausted) TryReady(stick, "스틱", stickOwner);
                    Say("스틱: " + character.Name + "의 이번 " + word + " -1, 스틱을 준비시킵니다.");
                    Ui.Refresh();
                    return -1;
                }
            }
            return 0;
        }

        /// <summary>
        /// Wave 11 중앙 검수 — 레이더 센스(60005) 반응: 기본 공격만이 아니라
        /// 공격 이벤트·능력으로 장착된 적을 공격한 뒤에도 제시한다(StrikeAndRetaliate 공용 경로).
        /// </summary>
        public void W111AfterAttackRadar(Card attacker, Card target)
        {
            if (attacker == null || target == null || GameEnded) return;
            // 구간61 E3 — 빌런 단계가 넘어갔으면 같은 캐릭터인 새 단계에 붙은 레이더를 본다.
            Card host = EnemyAsSameCharacter(target) ?? target;
            Card radar = host.Attachments.FirstOrDefault(a => W111Code(a, "60005") && !IsTextBlanked(a));
            if (radar == null) return;
            PlayerState owner = radar.Owner ?? W111DaredevilPlayer() ?? Active;
            // "After you attack" — 소유자의 아이덴티티가 공격한 경우만이다(동료·다른 플레이어 공격 제외).
            if (owner == null || owner.Identity != attacker) return;
            using (As(owner))
            {
                if (W111Ask("레이더 센스",
                        "장착된 적을 공격했습니다. 레이더 센스를 버려 그 적에게 피해 3점을 주겠습니까?",
                        "60005", "버린다 — 피해 3점"))
                {
                    W111SenseLeavesPlay(radar, "레이더 센스");
                    // 정리2 묶음1 — Response (attack)이라 효과 범위에 라벨을 실어
                    // 진동 저항·크리 전투 갑옷 -1이 직접 피해에도 걸리게 한다.
                    if (Enemies.Contains(host))
                    {
                        using (EffectScope(radar))
                            DealDamage(host, 3, false, "레이더 센스", true);
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>기본 공격 뒤 — 고스트 라이더(60022). 레이더 센스는 공용 공격 경로에서 처리한다.</summary>
        public void W111AfterBasicAttack(Card attacker, Card target)
        {
            if (attacker == null || target == null || GameEnded) return;
            if (W111Code(attacker, "60022") && !IsTextBlanked(attacker) && Enemies.Contains(target))
            {
                PlayerState owner = ControllerOf(attacker) ?? Active;
                bool villain = target == Villain;
                string mix = villain ? "ee" : "e";
                using (As(owner))
                {
                    if (W111Ask("고스트 라이더",
                            "고스트 라이더가 적을 공격합니다. " + (villain ? "[energy] [energy]" : "[energy]") +
                            " 자원을 소비해 그 적을 혼란 상태로 만들겠습니까?",
                            "60022", "자원을 소비한다 — 혼란"))
                    {
                        if (W111SpendMix(mix, "고스트 라이더", "60022"))
                        {
                            AddStatus(target, Status.Confused, "혼란");
                            Say("고스트 라이더: " + Josa.Eul(target.Name) + " 혼란 상태로 만듭니다.");
                        }
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>동료 기본 저지 뒤 — 블라인드스팟(60019).</summary>
        public void W111AfterAllyThwart(Card ally)
        {
            if (!W111Code(ally, "60019") || IsTextBlanked(ally) || GameEnded) return;
            var cands = Enemies.Where(e => e.Attachments.Any(a =>
                a.Def != null && a.Def.Kind == CardType.Upgrade)).ToList();
            if (cands.Count == 0) return;
            PlayerState owner = ControllerOf(ally) ?? Active;
            using (As(owner))
            {
                if (!W111Ask("블라인드스팟",
                        "블라인드스팟이 저지했습니다. 업그레이드가 장착된 적 하나를 혼란 상태로 만들겠습니까?",
                        "60019", "혼란 상태로 만든다")) return;
                Card foe = cands.Count == 1 ? cands[0]
                    : PickCharacter("블라인드스팟 — 혼란 상태로 만들 적", cands);
                if (foe != null)
                {
                    AddStatus(foe, Status.Confused, "혼란");
                    Say("블라인드스팟: " + Josa.Eul(foe.Name) + " 혼란 상태로 만듭니다.");
                }
            }
            Ui.Refresh();
        }

        /// <summary>동료 기본 능력 뒤 — 데어데블(60039) 다음 이벤트 할인.</summary>
        public void W111AfterAllyBasicPower(Card ally)
        {
            if (!W111Code(ally, "60039") || IsTextBlanked(ally) || GameEnded) return;
            PlayerState owner = ControllerOf(ally) ?? Active;
            using (As(owner))
            {
                if (W111Ask("데어데블",
                        "데어데블이 기본 능력을 사용했습니다. 이번 라운드에 다음으로 플레이하는 이벤트의 비용을 1 줄이겠습니까?",
                        "60039", "비용을 줄인다"))
                    W111GrantDiscount(owner, 1, true, true, "데어데블");
            }
            Ui.Refresh();
        }

        /// <summary>엘렉트라(60007) 결과 피해 — 데어데블이 대신 받는다(히어로 형태).</summary>
        public bool W111ConsequentialRedirect(Card ally, int amount)
        {
            if (!W111Code(ally, "60007") || IsTextBlanked(ally) || amount <= 0) return false;
            PlayerState owner = ControllerOf(ally) ?? Active;
            if (owner == null || owner.Form != Form.Hero || owner.Identity == null) return false;
            Say("엘렉트라: 결과 피해 " + amount + "점을 데어데블이 대신 받습니다.");
            DealDamage(owner.Identity, amount, false, "엘렉트라");
            Ui.Refresh();
            return true;
        }

        /// <summary>대거(60021) 결과 피해 -1 — 클록이 플레이 영역에 있을 때.</summary>
        public int W111ConsequentialReduce(Card ally, int amount)
        {
            if (!W111Code(ally, "60021") || IsTextBlanked(ally) || amount <= 0) return amount;
            if (!AllPlay.Any(c => W111Code(c, "60020"))) return amount;
            Say("대거: 클록이 있어 결과 피해를 1점 덜 받습니다.");
            return Math.Max(0, amount - 1);
        }

        // ══════════════════════════════════════════════ 격파·위협 훅

        // 구간61 E2 — 마지막 위협 제거 시점에 이미 제시한 부가 음모(격파 정리에서 중복 제시 방지).
        private readonly HashSet<Card> _w111SenseInterruptOffered = new HashSet<Card>();

        /// <summary>예민한 촉각/강화한 후각 난입 — 장착 대상이 격파/마지막 위협 제거될 때.
        /// 빌런 격파·메인 음모 마지막 위협 제거도 포함한다(구간61 E2).</summary>
        public void W111SenseHostDefeated(Card host)
        {
            if (host == null || GameEnded) return;
            PlayerState credit = CurrentDefeatCredit();
            foreach (Card a in host.Attachments.ToList())
            {
                if (!W111Code(a, "60002") && !W111Code(a, "60003")) continue;
                if (IsTextBlanked(a)) continue;
                PlayerState owner = a.Owner ?? W111DaredevilPlayer() ?? Active;
                // "When you defeat / remove" — 소유 플레이어가 격파·제거한 경우만이다.
                if (credit == null || credit != owner) continue;
                using (As(owner))
                {
                    if (W111Code(a, "60002"))
                    {
                        if (owner.Identity != null && owner.Identity.Exhausted &&
                            W111Ask("예민한 촉각",
                                    "장착된 대상이 격파/제거됩니다. 예민한 촉각을 버려 아이덴티티를 준비시키겠습니까?",
                                    "60002", "버린다 — 준비"))
                        {
                            W111SenseLeavesPlay(a, "예민한 촉각");
                            TryReady(owner.Identity, "예민한 촉각", owner);
                            Say("예민한 촉각: 아이덴티티를 준비시킵니다.");
                        }
                    }
                    else
                    {
                        if (W111Ask("강화한 후각",
                                "장착된 대상이 격파/제거됩니다. 강화한 후각을 버려 이번 단계 다음 카드 비용을 2 줄이겠습니까?",
                                "60003", "버린다 — 비용 -2"))
                        {
                            W111SenseLeavesPlay(a, "강화한 후각");
                            W111GrantDiscount(owner, 2, false, false, "강화한 후각");
                        }
                    }
                }
                if (GameEnded) return;
            }
        }

        /// <summary>하수인 격파 직전(장착물 정리 전).</summary>
        public void W111OnMinionDefeated(Card minion)
        {
            if (minion == null) return;
            W111SenseHostDefeated(minion);
        }

        public void W111OnMinionEngaged(Card minion) { }

        /// <summary>부가 음모 격파 직전 — 감각 난입 · 넬슨 앤 머독 · 은신 훈련.</summary>
        public void W111OnSideSchemeDefeated(Card scheme, PlayerState credit)
        {
            if (scheme == null || GameEnded) return;
            if (!_w111SenseInterruptOffered.Remove(scheme))
                W111SenseHostDefeated(scheme);
            if (GameEnded) return;
            // 넬슨 앤 머독(60015): [[변호사]] 캐릭터/서포트가 부가 음모를 격파한 뒤 혼란.
            // 큰 작업 1번 — 격파 출처 카드/캐릭터가 확정됐으면 그 카드가 변호사인지로
            // 판정한다. 출처를 모를 때만 종전 격파자 기준 근사로 떨어지고 기록한다.
            Card defeatSrc = LastSchemeDefeatSourceCard;
            Card defeatChar = LastSchemeDefeatSourceCharacter;
            bool? attorneyExact = null;
            if (defeatChar != null) attorneyExact = HasTrait(defeatChar, "Attorney");
            else if (defeatSrc != null)
                attorneyExact = HasTrait(defeatSrc, "Attorney") &&
                    (IsCharacterCard(defeatSrc) || defeatSrc.Def.Kind == CardType.Support ||
                     defeatSrc.Def.Kind == CardType.Event);
            if (attorneyExact == null) RecordSourceFallback("넬슨 앤 머독 격파 출처 미확정", scheme != null ? scheme.Name : null);
            // 2026-12-26 — 넬슨 앤 머독·은신 훈련은 선택 반응이라 공개 과정 중이면
            // 강제 반응 뒤로 연기한다(감각 난입은 난입이라 위에서 즉시 해결).
            // 변호사 판정은 격파 출처 전역값이 바뀌기 전에 지금 캡처한 값을 쓴다.
            if (TryDeferRevealResponse("부가 음모 격파 반응", "부가 음모가 격파된 뒤",
                    () => { W111AfterSideSchemeDefeatedNow(credit, attorneyExact); return true; }))
                return;
            W111AfterSideSchemeDefeatedNow(credit, attorneyExact);
        }

        private void W111AfterSideSchemeDefeatedNow(PlayerState credit, bool? attorneyExact)
        {
            if (GameEnded) return;
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                Card office = p.Play.FirstOrDefault(c => W111Code(c, "60015") && !IsTextBlanked(c));
                if (office == null) continue;
                bool attorney = attorneyExact ?? ((credit != null && credit.Identity != null &&
                                 HasTrait(credit.Identity, "Attorney")) ||
                                p.Play.Any(c => c != office && HasTrait(c, "Attorney")));
                if (!attorney || !Enemies.Any()) continue;
                using (As(p))
                {
                    if (W111Ask("넬슨 앤 머독",
                            "[[변호사]]가 부가 음모를 격파했습니다. 적 하나를 혼란 상태로 만들겠습니까?",
                            "60015", "혼란 상태로 만든다"))
                    {
                        Card foe = PickEnemy("넬슨 앤 머독 — 혼란 상태로 만들 적");
                        if (foe != null)
                        {
                            AddStatus(foe, Status.Confused, "혼란");
                            Say("넬슨 앤 머독: " + Josa.Eul(foe.Name) + " 혼란 상태로 만듭니다.");
                        }
                    }
                }
                if (GameEnded) return;
            }
            // 은신 훈련(60028): 저지해서 정확히 격파한 뒤 소진 → 기절 (근사 판정).
            if (credit != null)
            {
                Card stealth = credit.Play.FirstOrDefault(c => W111Code(c, "60028") &&
                    !c.Exhausted && !IsTextBlanked(c));
                if (stealth != null && Enemies.Any())
                {
                    using (As(credit))
                    {
                        if (W111Ask("은신 훈련",
                                "부가 음모를 격파했습니다. 은신 훈련을 소진해 적 하나를 기절 상태로 만들겠습니까?",
                                "60028", "소진한다 — 기절"))
                        {
                            stealth.Exhausted = true;
                            Card foe = PickEnemy("은신 훈련 — 기절 상태로 만들 적");
                            if (foe != null)
                            {
                                AddStatus(foe, Status.Stunned, "기절");
                                Say("은신 훈련: " + Josa.Eul(foe.Name) + " 기절 상태로 만듭니다.");
                            }
                        }
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>플레이어 부가 음모 격파 보상 — 감각 집중·긴장 완화·초능력 훈련.</summary>
        public bool W111PlayerSideSchemeReward(Card scheme, PlayerState credit)
        {
            if (scheme == null || scheme.Def == null) return false;
            PlayerState owner = scheme.Owner ?? credit ?? Active;
            switch (scheme.Def.Code)
            {
                case "60012": // 감각 집중
                {
                    PlayerState dd = W111DaredevilPlayer() ?? owner;
                    using (As(dd))
                    {
                        // 플레이 영역의 감각 업그레이드를 다른 대상으로 옮기기(원하는 만큼, 근사: 반복 선택)
                        int guard = 0;
                        while (!GameEnded && guard++ < 5)
                        {
                            var inPlay = Enemies.SelectMany(e => e.Attachments)
                                .Concat(SideSchemes.SelectMany(s => s.Attachments))
                                .Concat(MainScheme != null ? MainScheme.Attachments : Enumerable.Empty<Card>())
                                .Where(a => W111IsSense(a)).ToList();
                            if (inPlay.Count == 0) break;
                            if (!W111Ask("감각 집중",
                                    "플레이 영역의 [[감각]] 업그레이드를 다른 대상으로 옮기겠습니까?",
                                    "60012", "옮긴다")) break;
                            Card pick = inPlay.Count == 1 ? inPlay[0]
                                : PickCharacter("감각 집중 — 옮길 감각 업그레이드", inPlay);
                            if (pick == null) break;
                            var hosts = W111SenseHosts(pick).Where(h => h != pick.Host).ToList();
                            if (hosts.Count == 0) { Say("감각 집중: 옮길 대상이 없습니다."); break; }
                            Card host = hosts.Count == 1 ? hosts[0]
                                : PickCharacter("감각 집중 — 새 대상", hosts);
                            if (host == null) break;
                            if (pick.Host != null) pick.Host.Attachments.Remove(pick);
                            pick.Host = host;
                            host.Attachments.Add(pick);
                            Say("감각 집중: " + Josa.Eul(pick.Name) + " " + host.Name + "에게 옮깁니다.");
                        }
                        // 감각 덱에서 원하는 만큼 골라 플레이 영역에 놓기(비용 없음)
                        guard = 0;
                        while (!GameEnded && W111SenseDeck(dd).Count > 0 && guard++ < 5)
                        {
                            if (!W111Ask("감각 집중",
                                    "[[감각]] 덱에서 업그레이드를 골라 플레이 영역에 놓겠습니까? (남은 " +
                                    W111SenseDeck(dd).Count + "장)",
                                    "60012", "놓는다")) break;
                            if (!W111ChooseSenseAndPlay(dd, true, "감각 집중", true)) break;
                        }
                    }
                    return true;
                }
                case "60024": // 긴장 완화 — 플레이 영역의 가속 토큰 1개 제거(캉 2B 토큰 포함)
                    if (IsTowerDefense && TdRemoveAccelToken("긴장 완화")) { }
                    else if (MainAccel > 0)
                    {
                        MainAccel--;
                        Say("긴장 완화: 가속 토큰 1개를 제거합니다. (가속 토큰 " + MainAccel + ")");
                    }
                    else if (Kang2BAccel > 0)
                    {
                        Kang2BAccel--;
                        Say("긴장 완화: 시간의 지배자 (2B)의 가속 토큰 1개를 제거합니다. (2B 가속 토큰 " + Kang2BAccel + ")");
                    }
                    else Say("긴장 완화: 제거할 가속 토큰이 없습니다.");
                    Ui.Refresh();
                    return true;
                case "60056": // 초능력 훈련
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        string set = p.HeroDef != null ? p.HeroDef.Set : "";
                        using (As(p))
                        {
                            var cands = new List<Card>();
                            cands.AddRange(p.Deck.Where(c => c.Def != null &&
                                c.Def.Kind == CardType.Upgrade && c.Def.Set == set));
                            cands.AddRange(p.Discard.Where(c => c.Def != null &&
                                c.Def.Kind == CardType.Upgrade && c.Def.Set == set));
                            if (cands.Count == 0) continue;
                            if (!W111Ask("초능력 훈련",
                                    "덱과 버린 더미에서 아이덴티티 전용 업그레이드 1장을 찾아 플레이 영역에 놓겠습니까?",
                                    "60056", "찾아 놓는다")) continue;
                            Card pick = cands.Count == 1 ? cands[0]
                                : PickCharacter("초능력 훈련 — 플레이 영역에 놓을 업그레이드", cands);
                            if (pick == null) continue;
                            p.Deck.Remove(pick);
                            p.Discard.Remove(pick);
                            ResetCard(pick);
                            pick.Zone = Zone.Play;
                            pick.Owner = p;
                            p.Play.Add(pick);
                            Shuffle(p.Deck);
                            Say("초능력 훈련: " + Josa.Eul(pick.Name) + " 플레이 영역에 놓습니다.");
                        }
                        if (GameEnded) return true;
                    }
                    Ui.Refresh();
                    return true;
            }
            return false;
        }

        /// <summary>감각 집중(60012) — 데어데블/맷 머독으로만 위협 제거 가능.
        /// 큰 작업 1번 — 출처 캐릭터가 확정되면 그 캐릭터가 데어데블/맷 머독
        /// 아이덴티티인지로 판정한다(동료·서포트 저지는 데어데블 플레이어의
        /// 동료여도 막힌다). 이벤트는 낸 플레이어의 아이덴티티 기준이다.
        /// 출처를 모르는 후보 필터 단계에서는 고르는 플레이어(Active) 기준이다.</summary>
        public bool W111ThreatRemovalBlocked(Card scheme, ThreatRemovalSource via, Card sourceCharacter = null)
        {
            if (!W111Code(scheme, "60012") || IsTextBlanked(scheme)) return false;
            if (via == ThreatRemovalSource.Encounter || InEncounterEffect) return false;
            Card character = sourceCharacter ?? ThreatSourceCharacter();
            if (character != null)
            {
                PlayerState owner = Players.FirstOrDefault(pl => pl != null && pl.Identity == character);
                return owner == null || !W111IsDaredevil(owner);
            }
            PlayerState actor = ActingPlayer();
            if (actor != null) return !W111IsDaredevil(actor);
            RecordSourceFallback("감각 집중 행위자 미확정", scheme.Name);
            return !W111IsDaredevil(Active);
        }

        /// <summary>
        /// 구간61 E2 — 음모의 마지막 위협이 제거되는 순간 예민한 촉각/강화한 후각 난입.
        /// 메인 음모도 포함한다. 부가 음모는 격파 정리(W111OnSideSchemeDefeated)에서
        /// 다시 묻지 않게 표시해 둔다(난입이 반응보다 먼저 해결되어야 한다).
        /// </summary>
        public void W111OnLastThreatRemoved(Card scheme, ThreatRemovalSource via)
        {
            if (scheme == null || GameEnded) return;
            if (via == ThreatRemovalSource.Encounter) return;
            if (scheme != MainScheme) _w111SenseInterruptOffered.Add(scheme);
            W111SenseHostDefeated(scheme);
        }

        /// <summary>위협 제거 뒤 — 뛰어난 미각(60006) · 킹핀 밑에서 자람(60060) 반응.</summary>
        public void W111AfterThreatRemoved(Card scheme, int amount, ThreatRemovalSource via, Card sourceCharacter = null)
        {
            if (amount <= 0 || GameEnded || scheme == null) return;
            int threatLeft = scheme == MainScheme ? Threat : scheme.Threat;
            if (threatLeft > 0) _w111SenseInterruptOffered.Remove(scheme);
            if (via != ThreatRemovalSource.HeroThwart) return;   // 동료 저지는 "당신이 저지"가 아니다

            // 구간61 E1 — 뛰어난 미각(60006): 장착 음모를 저지한 뒤 버려 위협 2개 추가 제거.
            // (thwart) 라벨 반응이라 기본 저지·저지 이벤트/능력 모두 해당하고, 소유자가
            // 저지한 경우만이다. 버린 뒤 제거하므로 자기 자신에게 다시 반응하지 않는다.
            foreach (Card taste in scheme.Attachments.ToList())
            {
                if (!W111Code(taste, "60006") || IsTextBlanked(taste)) continue;
                PlayerState owner = taste.Owner ?? W111DaredevilPlayer() ?? Active;
                PlayerState credit = CurrentDefeatCredit();
                if (owner == null || credit == null || credit != owner) continue;
                using (As(owner))
                {
                    if (W111Ask("뛰어난 미각",
                            "장착된 음모를 저지했습니다. 뛰어난 미각을 버려 그 음모에서 위협 2개를 제거하겠습니까?",
                            "60006", "버린다 — 위협 2개 제거"))
                    {
                        W111SenseLeavesPlay(taste, "뛰어난 미각");
                        using (EffectScope(taste))
                            RemoveThreat(scheme, 2, "뛰어난 미각", ThreatRemovalSource.HeroThwart);
                    }
                }
                if (GameEnded) return;
            }

            PlayerState echo = W111EchoPlayer();
            // 큰 작업 1번 — "당신이 저지한 뒤"는 활성 플레이어가 아니라 실제로
            // 저지한 캐릭터/행위 플레이어 기준이다(다른 플레이어 턴 에코 반응 포함).
            PlayerState thwarter = sourceCharacter != null
                ? (Players.FirstOrDefault(pl => pl != null && pl.Identity == sourceCharacter)
                   ?? ControllerOf(sourceCharacter) ?? ActingPlayer())
                : ActingPlayer();
            if (echo == null || thwarter != echo) return;
            Card obligation = echo.Play.FirstOrDefault(c => W111Code(c, "60060") && !IsTextBlanked(c));
            if (obligation == null) return;
            using (As(echo))
            {
                if (!W111Ask("킹핀 밑에서 자람",
                        "저지했습니다. 제거한 위협 " + amount + "개를 이 의무에 놓겠습니까? (현재 " +
                        obligation.Threat + "/4)",
                        "60060", "위협을 놓는다")) return;
                PlaceThreat(obligation, amount, "킹핀 밑에서 자람", allowInterrupt: false);
                Say("킹핀 밑에서 자람: 위협 " + obligation.Threat + "개가 놓였습니다.");
                if (obligation.Threat >= 4)
                {
                    echo.Play.Remove(obligation);
                    ResetCard(obligation);
                    obligation.Zone = Zone.Removed;
                    Say("킹핀 밑에서 자람: 위협이 4개 이상이라 게임에서 제거됩니다.");
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 형태 전환·회복·단계 종료

        /// <summary>마야 로페즈 난입 — 히어로 형태로 전환할 때 성향/기본 이벤트 탐색.</summary>
        public void W111AfterFormChanged(PlayerState player, bool toHero)
        {
            if (player == null || !toHero || GameEnded) return;
            if (!W111IsEcho(player)) return;
            if (player.Identity != null && IsTextBlanked(player.Identity)) return;
            using (As(player))
            {
                if (W111Ask("연습이 완벽을 만든다",
                        "히어로 형태로 전환합니다. 덱에서 성향이나 기본 이벤트 1장을 찾아 손에 넣겠습니까?",
                        "60037b", "찾는다"))
                {
                    var cands = player.Deck.Where(c => W111IsAspectOrBasicEvent(c.Def)).ToList();
                    if (cands.Count == 0)
                    {
                        Say("연습이 완벽을 만든다: 덱에 성향/기본 이벤트가 없습니다.");
                        Shuffle(player.Deck);
                    }
                    else
                    {
                        Card pick = cands.Count == 1 ? cands[0]
                            : PickCharacter("연습이 완벽을 만든다 — 찾을 이벤트", cands);
                        if (pick != null)
                        {
                            player.Deck.Remove(pick);
                            ResetCard(pick);
                            pick.Zone = Zone.Hand;
                            pick.Owner = player;
                            EnterHand(player, pick);
                            Say("연습이 완벽을 만든다: " + Josa.Eul(pick.Name) + " 찾아 손에 넣습니다.");
                        }
                        Shuffle(player.Deck);
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>회복 뒤 — 매기 수녀(60016) · 감각 과부하(60032).</summary>
        public void W111AfterRecover(PlayerState player)
        {
            if (player == null || GameEnded) return;
            Card maggie = player.Play.FirstOrDefault(c => W111Code(c, "60016") && !IsTextBlanked(c));
            if (maggie != null && player.Identity != null && player.Identity.Status != Status.None)
            {
                using (As(player))
                {
                    if (W111Ask("매기 수녀",
                            "회복했습니다. 아이덴티티에서 상태 카드 1장을 버리겠습니까?",
                            "60016", "상태 카드를 버린다"))
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "매기 수녀",
                            Message = "버릴 상태 카드를 고르세요.",
                            PreviewCode = "60016",
                            Cancelable = false
                        };
                        var kinds = new List<Status>();
                        if ((player.Identity.Status & Status.Stunned) != 0) { prompt.Add("기절"); kinds.Add(Status.Stunned); }
                        if ((player.Identity.Status & Status.Confused) != 0) { prompt.Add("혼란"); kinds.Add(Status.Confused); }
                        if ((player.Identity.Status & Status.Tough) != 0) { prompt.Add("강인함"); kinds.Add(Status.Tough); }
                        int i = Choose(prompt);
                        if (i >= 0 && i < kinds.Count)
                        {
                            player.Identity.Status &= ~kinds[i];
                            Say("매기 수녀: 상태 카드 1장을 버립니다.");
                        }
                    }
                }
            }
            Card overload = player.Play.FirstOrDefault(c => W111Code(c, "60032") && !IsTextBlanked(c));
            if (overload != null && player.Form == Form.AlterEgo)
            {
                using (As(player))
                {
                    if (W111Ask("감각 과부하",
                            "회복했습니다. 감각 과부하를 버리겠습니까?",
                            "60032", "버린다"))
                    {
                        player.Play.Remove(overload);
                        ResetCard(overload);
                        ToEncounterDiscard(overload);
                        Say("감각 과부하: 이 카드를 버립니다.");
                    }
                }
            }
            Ui.Refresh();
        }

        public void W111EndOfPhase()
        {
            // 단계 범위 할인은 W111LiveDiscount가 스탬프로 만료시킨다.
            _w111HearingAtkDelta = 0;
            _w111HearingAttacker = null;
        }

        // ══════════════════════════════════════════════ 적 공격·암약 훅

        /// <summary>킹핀(60061) 강제 난입 — 마야 로페즈 플레이어를 공격하려 하면 암약.</summary>
        public bool W111KingpinSchemesInstead(Card enemy, PlayerState target)
        {
            if (!W111Code(enemy, "60061") || IsTextBlanked(enemy) || target == null) return false;
            if (!W111IsEcho(target)) return false;
            Say("킹핀: 마야 로페즈 플레이어를 공격하는 대신 암약합니다.");
            return true;
        }

        private Card _w111HearingAttacker;
        private int _w111HearingAtkDelta;

        /// <summary>예민한 청각(60004) -3 · 그 외 0.</summary>
        public int W111EnemyAtkDelta(Card attacker) =>
            attacker != null && attacker == _w111HearingAttacker ? _w111HearingAtkDelta : 0;

        /// <summary>법적 문제(60026) 암약 -2.</summary>
        public int W111EnemySchDelta(Card enemy)
        {
            if (enemy == null || enemy.Attachments == null) return 0;
            return enemy.Attachments.Any(a => W111Code(a, "60026") && !IsTextBlanked(a)) ? -2 : 0;
        }

        /// <summary>도난당한 사이(60035) 장착 적의 공격은 관통.</summary>
        public bool W111AttackPiercing(Card attacker)
        {
            if (attacker == null) return false;
            // 웨이브11 검수 — 60035 ★Boost: 이 활성화가 공격이면 관통을 얻는다(부스트 카드로 공개된 경우).
            if (BoostCards.Any(b => W111Code(b, "60035"))) return true;
            if (attacker.Attachments == null) return false;
            return attacker.Attachments.Any(a => W111Code(a, "60035") && !IsTextBlanked(a));
        }

        /// <summary>불스아이 공격 전 — 세상에서 가장 치명적인 사나이(60034) 뒷면 부스트.</summary>
        public void W111BeforeEnemyAttack(Card attacker)
        {
            // 구간61 E7 — "When Bullseye attacks": 네메시스 하수인(60033)뿐 아니라
            // 빌런 불스아이(60065~60067)·다른 불스아이 하수인(56088)도 포함한다.
            // 공격자 본문이 무효여도 이름은 불스아이 그대로다(음모 본문 무효는 아래에서 검사).
            if (attacker == null || attacker.Def == null || GameEnded) return;
            string ac = attacker.Def.Code;
            if (ac != "60033" && ac != "60065" && ac != "60066" && ac != "60067" && ac != "56088") return;
            Card scheme = SideSchemes.FirstOrDefault(s => W111Code(s, "60034") && !IsTextBlanked(s));
            if (scheme == null) return;
            if (W113TryPublicSupportReplace(attacker)) return;   // Wave 11 중앙 검수 — 대중의 지지(60163b) 대체
            Card top = TopEncounter();
            if (top == null)
            {
                Say("세상에서 가장 치명적인 사나이: 조우 덱이 비어 뒷면 부스트 카드를 줄 수 없습니다.");
                return;
            }
            EncounterDeck.Remove(top);
            top.FaceDown = true;
            top.Zone = Zone.SetAside;
            attacker.FacedownBoosts.Add(top);
            Say("세상에서 가장 치명적인 사나이: 불스아이에게 뒷면 부스트 카드 1장을 줍니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// 적 공격 선언 뒤 난입 — 주목 끌기(60049)·강력한 펀치(60051)·
        /// 홀로 맞서기(60054)·예민한 청각(60004).
        /// 잔존 근사 23(2026-12-26) — 예민한 청각을 쓰면 공격 대상이 데어데블
        /// 플레이어로 강제 전환된다. 이 엔진에서 공격 대상은 Active 플레이어라,
        /// Active를 데어데블로 바꾸고 원래 대상은 스택에 쌓아 공격이 끝난 뒤
        /// (W111RestoreHearingRedirect) 되돌린다. 방어 선언 창도 데어데블
        /// 기준으로 뜬다. 전환됐으면 새 대상을 돌려줘 호출처가 동료 직접 대상
        /// (호프 등)을 해제하게 한다.
        /// </summary>
        public PlayerState W111OfferEnemyAttackInterrupts(Card attacker, PlayerState target)
        {
            if (attacker == null || target == null || GameEnded) return null;
            W111BeforeEnemyAttack(attacker);
            PlayerState redirected = null;

            // 예민한 청각 — 장착된 적이 공격할 때 버려 공격 -3, 데어데블이 대상이 된다
            Card hearing = attacker.Attachments.FirstOrDefault(a => W111Code(a, "60004") && !IsTextBlanked(a));
            if (hearing != null)
            {
                PlayerState owner = hearing.Owner ?? W111DaredevilPlayer() ?? Active;
                if (owner != null && !owner.Defeated && owner.Form == Form.Hero)
                {
                    bool hearingUsed = false;
                    using (As(owner))
                    {
                        if (W111Ask("예민한 청각",
                                "장착된 적이 공격합니다. 예민한 청각을 버려 그 적의 이번 공격을 -3 하고 당신이 공격 대상이 되겠습니까?",
                                "60004", "버린다 — 공격 -3, 내가 대상"))
                        {
                            hearingUsed = true;
                            W111SenseLeavesPlay(hearing, "예민한 청각");
                            _w111HearingAttacker = attacker;
                            _w111HearingAtkDelta = -3;
                            // 결정5 — (방어) 라벨: 소유자가 방어한 것으로 기록한다
                            // (공격 선언 시점이라 AttackPlayer 진입 전 예약).
                            MarkDefenseLabelDefended(owner, attacker,
                                DefenseLabelTiming.UpcomingAttack);
                        }
                    }
                    // 잔존 근사 23 — 대상 전환은 As 스코프 밖에서 해야 한다
                    // (스코프 종료가 ActiveIndex를 원래 플레이어로 복원한다).
                    if (hearingUsed && owner != target)
                    {
                        _w111HearingRedirects.Add((attacker, target));
                        ActiveIndex = owner.Index;
                        if (PlayerCount > 1) Ui.FocusPlayer(owner.Index);
                        redirected = owner;
                        target = owner;
                        Say("예민한 청각: " + attacker.Name + "의 공격 대상이 " +
                            owner.Label + "(데어데블)로 바뀝니다. 이번 공격 -3");
                    }
                    else if (hearingUsed)
                        Say("예민한 청각: " + attacker.Name + "의 이번 공격 -3");
                }
            }

            if (target.Form != Form.Hero) { Ui.Refresh(); return redirected; }

            // 주목 끌기 / 강력한 펀치 — 손패 난입 이벤트
            foreach (string code in new[] { "60049", "60051" })
            {
                Card ev = target.Hand.FirstOrDefault(c => W111Code(c, code));
                if (ev == null) continue;
                using (As(target))
                {
                    int cost = ComputeCost(ev.Def);
                    if (!CanAfford(cost, ev)) continue;
                    string effect = code == "60049"
                        ? "음모 하나에서 위협 3개를 제거"
                        : "그 적에게 피해 4점을 줍니다";
                    if (!W111Ask(ev.Name,
                            "적이 공격을 시작합니다. " + Josa.Eul(ev.Name) + " 플레이해 " + effect +
                            "겠습니까? (비용 " + cost + ")",
                            code, "플레이한다"))
                        continue;
                    if (!MtsPayAndDiscard(ev, ev.Name)) continue;
                    // 구간53 같은 패턴 — 강력한 펀치(60051)는 (attack/defense)라
                    // 기절 중에도 제시하되, 비용 지불 뒤 능력 전체가 취소되고
                    // 기절만 제거된다(32014·팔 방어 54004와 같은 처리).
                    if (code == "60051" && Identity != null && Identity.Stunned)
                    {
                        Identity.Status &= ~Status.Stunned;
                        AttackEnergyBonusPending = 0;
                        Say("강력한 펀치: 기절 상태라 능력이 취소되고 기절만 제거됩니다.");
                    }
                    else if (code == "60049" && Identity != null && Identity.Confused)
                    {
                        // 구간61 E4 — (defense/thwart) 라벨: 혼란이면 비용을 낸 뒤
                        // 능력 전체가 취소되고 혼란만 제거된다(RRG Player Ability Type).
                        Identity.Status &= ~Status.Confused;
                        EventThreatBonus = 0;
                        Say("주목 끌기: 혼란 상태라 능력이 취소되고 혼란만 제거됩니다.");
                    }
                    else if (code == "60049")
                    {
                        Card sch = PickSchemeForThreatRemoval(3);
                        if (sch != null) RemoveThreat(sch, 3, "주목 끌기", ThreatRemovalSource.HeroThwart);
                    }
                    else if (Enemies.Contains(attacker))
                    {
                        Say("강력한 펀치: " + attacker.Name + "에게 피해 4점");
                        DealDamage(attacker, 4, false, "강력한 펀치", true);
                    }
                    W111AfterCardPlayed(ev, target);
                }
                if (GameEnded) return redirected;
            }

            // 홀로 맞서기 — 동료가 없을 때 소진해 히어로 준비
            Card alone = target.Play.FirstOrDefault(c => W111Code(c, "60054") &&
                !c.Exhausted && !IsTextBlanked(c));
            if (alone != null && target.Identity != null && target.Identity.Exhausted &&
                !target.Play.Any(c => c.Def != null && c.Def.Kind == CardType.Ally))
            {
                using (As(target))
                {
                    if (W111Ask("홀로 맞서기",
                            "적이 당신을 공격합니다. 홀로 맞서기를 소진해 히어로를 준비시키겠습니까?",
                            "60054", "소진한다 — 준비"))
                    {
                        alone.Exhausted = true;
                        TryReady(target.Identity, "홀로 맞서기", target);
                        Say("홀로 맞서기: 히어로를 준비시킵니다.");
                    }
                }
            }
            Ui.Refresh();
            return redirected;
        }

        // 잔존 근사 23 — 예민한 청각으로 바뀐 공격 대상의 원래 플레이어 스택.
        private readonly List<(Card Attacker, PlayerState From)> _w111HearingRedirects =
            new List<(Card, PlayerState)>();

        /// <summary>
        /// 예민한 청각(60004) 대상 전환 복원 — 공격과 그 뒤 반응이 끝난 자리에서
        /// 호출처가 부른다(빌런 활성화·카드 효과 공격·하수인 공격 끝).
        /// </summary>
        public void W111RestoreHearingRedirect(Card attacker)
        {
            for (int i = _w111HearingRedirects.Count - 1; i >= 0; i--)
            {
                if (_w111HearingRedirects[i].Attacker != attacker) continue;
                PlayerState from = _w111HearingRedirects[i].From;
                _w111HearingRedirects.RemoveAt(i);
                if (from != null && !from.Defeated) ActiveIndex = from.Index;
                return;
            }
        }

        public void W111AfterEnemyAttack(Card attacker)
        {
            if (attacker != null && attacker == _w111HearingAttacker)
            {
                _w111HearingAttacker = null;
                _w111HearingAtkDelta = 0;
            }
        }

        /// <summary>킹핀 피해 불가 — 배후 조종자·킹핀의 부하·킹핀 밑에서 자람.</summary>
        public bool W111CannotTakeDamage(Card target)
        {
            if (!W111Code(target, "60061") || IsTextBlanked(target)) return false;
            if (SideSchemes.Any(s => W111Code(s, "60062") && !IsTextBlanked(s))) return true;
            if (Minions.Any(m => W111Code(m, "60063") && !IsTextBlanked(m))) return true;
            // 킹핀 밑에서 자람: 에코 플레이어는 킹핀에게 피해를 줄 수 없다.
            // 피해 출처를 가릴 수 없어 활성 플레이어가 에코일 때만 막는다(근사).
            PlayerState echo = W111EchoPlayer();
            if (echo != null && Active == echo &&
                echo.Play.Any(c => W111Code(c, "60060") && !IsTextBlanked(c)))
                return true;
            return false;
        }

        // ══════════════════════════════════════════════ 자원 (미국 수어)

        /// <summary>미국 수어(60043) — 이벤트 결제에서 [wild] 1개 (소진).</summary>
        public void W111AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (opts == null || GameEnded || Active == null) return;
            if (playing == null || playing.Def == null || playing.Def.Kind != CardType.Event) return;
            // 웨이브11 검수 — "아무 플레이어가 플레이하는 이벤트"이므로 2인에서 상대 이벤트에도 쓸 수 있다.
            // 조종 플레이어가 히어로 형태인 미국 수어를 전원에서 찾는다.
            Card asl = Players.Where(p => p != null && p.Form == Form.Hero)
                .SelectMany(p => p.Play)
                .FirstOrDefault(c => W111Code(c, "60043") && !c.Exhausted && !IsTextBlanked(c));
            if (asl == null) return;
            opts.Add(new ResourceOption
            {
                Id = "w111asl:" + asl.Uid,
                Label = "미국 수어 ([wild] 1 · 소진)",
                Type = "wild",
                Value = 1,
                Card = asl,
                Source = "w111asl"
            });
        }

        public void W111ResourceUsed(ResourceOption o)
        {
            if (o == null || o.Card == null || o.Source != "w111asl") return;
            o.Card.Exhausted = true;
            Say("미국 수어: 소진해 [wild] 자원 1개를 생성합니다.");
            Ui.Refresh();
        }
    }
}
