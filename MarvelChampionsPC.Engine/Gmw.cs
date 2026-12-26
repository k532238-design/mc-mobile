using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v2.7 (Wave 3 2/3) — 갤럭시의 수배자들 공통 엔진.
    ///  · 그루트 성장 카운터 · 로켓 라쿤 초과 피해 · 밀라노 공유 서포트
    ///  · 컬렉션(수집품) 영역 · 승리 영역 · 파워 스톤 · 네뷸라 [[기법]] · 바둔 함선 충전
    ///  · 시나리오별 준비/진행 훅 (GmwScenarios.cs) · 캠페인 (GmwCampaign.cs)
    /// 새 카드 효과는 Cards/Handlers/Wave3GmwHandlers.cs 에 등록한다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 상태

        /// <summary>컬렉터 1(박물관 잠입)의 '수집품' 영역 — 플레이 밖 공용 영역.</summary>
        public readonly List<Card> Collection = new List<Card>();

        /// <summary>승리 영역 — '승리 X' 카드가 격파되면 이곳으로.</summary>
        public readonly List<Card> VictoryDisplay = new List<Card>();

        /// <summary>박물관 탈출 — 컬렉터 (B) 면은 무한 체력(격파 불가).</summary>
        public bool GmwInfiniteVillainHp;

        /// <summary>도서관 미궁을 뒤집었는가(박물관 탈출 3A).</summary>
        public bool GmwLibraryFlipped;

        /// <summary>이번 라운드에 처음 공개된 [[기법]] 장착이 쇄도를 얻었는가.</summary>
        private bool _gmwTechniqueSurgeUsed;

        /// <summary>플레이어별 '수집품에서 카드 버리기' 이번 라운드 사용 여부.</summary>
        private readonly HashSet<int> _gmwCollectionUsedThisRound = new HashSet<int>();

        /// <summary>이번 저지에만 적용할 저지 보정(휘감는 덩굴 16008).</summary>
        public int GmwTempThwUsed;

        /// <summary>이번 단계 다음 카드 비용 -3(확실한 승부수 16169).</summary>
        public int GmwNextCardDiscount;

        /// <summary>웨이브3 재검사 — 이번 턴 '내가 플레이하는 다음 이벤트' 비용 감소(반응로 코어 16165).</summary>
        public int GmwNextEventDiscount;
        /// <summary>16165 할인의 소유 플레이어 자리(-1이면 없음).</summary>
        public int GmwNextEventDiscountOwner = -1;
        /// <summary>구간16 결정 — 반응로 코어 할인은 플레이어별로 합산한다.</summary>
        public readonly int[] GmwNextEventDiscountByPlayer = new int[8];
        public void GmwAddNextEventDiscount(int playerIndex, int amount)
        {
            if (playerIndex >= 0 && playerIndex < GmwNextEventDiscountByPlayer.Length)
                GmwNextEventDiscountByPlayer[playerIndex] += amount;
            GmwNextEventDiscount += amount;
            GmwNextEventDiscountOwner = playerIndex;
        }
        public int GmwEventDiscountFor(int playerIndex) =>
            playerIndex >= 0 && playerIndex < GmwNextEventDiscountByPlayer.Length
                ? GmwNextEventDiscountByPlayer[playerIndex] : 0;

        /// <summary>
        /// 정리2 묶음2 C12 — 능숙한 집중(16024·49023) 할인 공용 저장소.
        /// 종전에는 16024가 전역 1개+소유자라 다른 플레이어가 쓰면 앞사람 할인이
        /// 소멸했고, 49023은 플레이어별이었다. 두 재판 모두 플레이어별로 쌓고
        /// (같은 플레이어가 둘 다 쓰면 합산), "you play"라 본인 카드에만 적용한다.
        /// </summary>
        public readonly Dictionary<PlayerState, int> DeftFocusDiscounts =
            new Dictionary<PlayerState, int>();

        public int DeftFocusDiscountFor(PlayerState p)
        {
            int n;
            return p != null && DeftFocusDiscounts.TryGetValue(p, out n) ? n : 0;
        }

        /// <summary>능숙한 집중 할인 +1. 쌓인 총량을 돌려준다.</summary>
        public int AddDeftFocusDiscount(PlayerState p)
        {
            if (p == null) return 0;
            int n = DeftFocusDiscountFor(p) + 1;
            DeftFocusDiscounts[p] = n;
            return n;
        }

        /// <summary>그 플레이어의 능숙한 집중 할인 만료(턴 종료).</summary>
        public void ExpireDeftFocusDiscount(PlayerState p)
        {
            if (p != null) DeftFocusDiscounts.Remove(p);
        }

        /// <summary>능숙한 집중 할인 전체 만료(단계·라운드 경계).</summary>
        public void ClearDeftFocusDiscounts()
        {
            DeftFocusDiscounts.Clear();
        }

        /// <summary>
        /// 정리2 묶음2 C12 — [[초능력]] 판정은 현재 특성 기준이다(부여 특성 포함).
        /// 카드 실물을 알면 그 카드로, 정의만 알면 인쇄 특성 또는 손패 취급 영역의
        /// 같은 코드 실물이 지금 [[초능력]]인지를 본다. 종전 49023은 인쇄 특성만 봤다.
        /// </summary>
        public bool IsSuperpowerCard(CardDef def, Card card = null)
        {
            if (card != null) return HasTrait(card, "Superpower");
            if (def == null) return false;
            if (HasTraitForDef(def, "Superpower")) return true;
            return HandLikeCards().Any(c => c.Def != null && c.Def.Code == def.Code &&
                                            HasTrait(c, "Superpower"));
        }

        /// <summary>이번 턴 적에게 피해를 줄 때마다 로켓 치유 2(쾌재 16032).</summary>
        public bool GmwSchadenfreude;

        /// <summary>웨이브3 확인 필요 11 — StrikeAndRetaliate가 지금 공격 중인 캐릭터.
        /// 쾌재(16032)·"죽였어!"(16029a)의 "당신이 준 피해"는 로켓 아이덴티티가 준 것만 센다.
        /// 동료 공격은 여기서 걸러지고, 공격이 아닌 피해는 구간14 재검수 C부터
        /// 효과 출처 카드와 그 조종자(CurrentEffectSourceCard/Controller)로 본다.</summary>
        public Card GmwCurrentStrikeAttacker;

        public int GmwCostReduction(CardDef def)
        {
            if (def == null) return 0;
            int d = 0;
            if (GmwNextCardDiscount > 0) d += GmwNextCardDiscount;
            if (def.Kind == CardType.Event) d += GmwEventDiscountFor(ActiveIndex);
            if (IsSuperpowerCard(def)) d += DeftFocusDiscountFor(Active);
            return d;
        }

        /// <summary>카드를 실제로 냈다 — 한 번짜리 비용 감소를 소모한다.</summary>
        public void GmwConsumeDiscounts(Card card)
        {
            if (card == null) return;
            if (GmwNextCardDiscount > 0)
            {
                Say($"확실한 승부수: 다음 카드 비용 -{GmwNextCardDiscount}");
                GmwNextCardDiscount = 0;
            }
            if (card.Def != null && card.Def.Kind == CardType.Event && GmwEventDiscountFor(ActiveIndex) > 0)
            {
                Say($"반응로 코어: 다음 이벤트 비용 -{GmwEventDiscountFor(ActiveIndex)}");
                GmwNextEventDiscount = Math.Max(0, GmwNextEventDiscount - GmwEventDiscountFor(ActiveIndex));
                if (ActiveIndex >= 0 && ActiveIndex < GmwNextEventDiscountByPlayer.Length)
                    GmwNextEventDiscountByPlayer[ActiveIndex] = 0;
                if (GmwNextEventDiscount == 0) GmwNextEventDiscountOwner = -1;
            }
            ConsumeDeftFocusDiscount(card);
        }

        /// <summary>
        /// 큰 변경(2026-12-25) — 능숙한 집중(16024·49023) 할인 소모 공용.
        /// 일반 플레이는 ExecuteCard의 GmwConsumeDiscounts가, 난입·반응 결제 경로는
        /// ApplyPayment의 playingCard 맥락이나 공용 결제 헬퍼가 이걸 부른다.
        /// 구간14 결정 — 비용 0인 초능력 카드에서도 할인은 소모된다(현행 유지).
        /// 정리2 묶음2 C12 — 두 재판 모두 여기서 한 번에 소모한다. 이미 소모됐으면 무동작이라
        /// 결제·헬퍼 양쪽에서 불러도 이중 소모가 없다.
        /// </summary>
        public void ConsumeDeftFocusDiscount(Card card)
        {
            if (card == null || card.Def == null) return;
            int deft = DeftFocusDiscountFor(Active);
            if (deft > 0 && IsSuperpowerCard(card.Def, card))
            {
                Say($"능숙한 집중: [[초능력]] 카드 비용 -{deft}");
                ExpireDeftFocusDiscount(Active);
            }
        }

        // ══════════════════════════════════════════════════════
        // 잔존 근사 29 (2026-12-26) — 일회성 할인 난입 결제 소모 공용.
        // "다음 카드/이벤트/동료 비용 감소" 전반은 일반 플레이뿐 아니라
        // 난입·반응으로 낸 카드에서도 소모된다. 결제 시작(ApplyPayment의
        // playingCard 맥락)과 비용 0 경로(공용 결제 헬퍼)가 이걸 부른다.
        // 이미 소모됐으면 무동작이라 결제·플레이 뒤 훅 양쪽에서 불러도
        // 이중 소모가 없다. 결제 취소는 이 지점 전에 끝나므로 소모되지
        // 않고, 플레이 취소 롤백(PlayTxn)과 간접 전환 방어 복원은
        // DiscountSnapshot으로 되돌린다.
        // 대상: 헬리캐리어(01092·10024·29026·59033)·나키아 바하디르(05008)
        //  (HelicarrierBonus), 스티브 로저스(03001b) 첫 동료·어벤져스 타워
        //  (03024·04021·21020), 확실한 승부수(16169)·반응로 코어(16165)·
        //  능숙한 집중(16024·49023), 테크노 오가닉 날개(42010),
        //  벽 위의 사나이(54019), 급식소(53007), 신병 모집(59023),
        //  강화한 후각(60003)·데어데블(60039)·사진 기억 반사(60040a~c),
        //  엘렉트라의 사이(63012), "어서 타"(20027), 전당포 대결(60137b)
        //  첫 업그레이드, 임무 팀(45171a) 임무 지역 동료, 매직(45030a)
        //  덱 맨 위 -1, 명상(26036)·정부 연락관(27054) 즉시 플레이 할인.
        // 상시 할인(특성 조건 할인 1, 우리 도시를 지켜라 단계 할인,
        //  위협 평가 단계 할인 등)은 일회성이 아니라 제외한다.

        /// <summary>일회성 할인 상태 전체의 스냅샷 — 취소 롤백 복원용.</summary>
        public sealed class DiscountSnapshot
        {
            public Dictionary<PlayerState, int> Helicarrier, NextAlly, Soup, W98, W98Stamp,
                SaiStamp, SaiCount, Recruit, Deft;
            public Dictionary<PlayerState, bool> AllyUsed;
            public Dictionary<int, int> Mission;
            public Dictionary<PlayerState, (int Amount, int Stamp, bool RoundScope, bool EventOnly)> W111;
            public int Avenger, GmwNextCard, GmwNextEvent, GmwNextEventOwner, W73, W73Stamp,
                Wave4B, Pending;
            public int[] GmwNextEventByPlayer;
            public PlayerState W73Owner;
            public bool PawnUsed;
            public Card MagikCard;
        }

        public DiscountSnapshot CaptureDiscounts()
        {
            var s = new DiscountSnapshot
            {
                Helicarrier = new Dictionary<PlayerState, int>(),
                NextAlly = new Dictionary<PlayerState, int>(),
                AllyUsed = new Dictionary<PlayerState, bool>(),
                Soup = new Dictionary<PlayerState, int>(W97SoupDiscount),
                W98 = new Dictionary<PlayerState, int>(_w98Discount),
                W98Stamp = new Dictionary<PlayerState, int>(_w98DiscountStamp),
                SaiStamp = new Dictionary<PlayerState, int>(_w116SaiDiscountStamp),
                SaiCount = new Dictionary<PlayerState, int>(_w116SaiDiscountCount),
                Recruit = new Dictionary<PlayerState, int>(_w106RecruitStamp),
                Deft = new Dictionary<PlayerState, int>(DeftFocusDiscounts),
                Mission = new Dictionary<int, int>(_w83MissionAllyDiscount),
                W111 = new Dictionary<PlayerState, (int, int, bool, bool)>(),
                Avenger = AvengerAllyDiscount,
                GmwNextCard = GmwNextCardDiscount,
                GmwNextEvent = GmwNextEventDiscount,
                GmwNextEventOwner = GmwNextEventDiscountOwner,
                GmwNextEventByPlayer = (int[])GmwNextEventDiscountByPlayer.Clone(),
                W73 = W73AerialEventDiscount,
                W73Stamp = W73AerialEventDiscountStamp,
                W73Owner = W73AerialEventDiscountOwner,
                Wave4B = Wave4BNextCardDiscount,
                Pending = PendingCostReduction,
                PawnUsed = W113PawnDiscountUsedThisRound,
                MagikCard = W82MagikDiscountCard
            };
            foreach (PlayerState p in Players)
            {
                if (p == null) continue;
                s.Helicarrier[p] = p.HelicarrierBonus;
                s.NextAlly[p] = p.NextAllyDiscount;
                s.AllyUsed[p] = p.AllyDiscountUsed;
            }
            foreach (var kv in _w111Discounts)
                if (kv.Value != null)
                    s.W111[kv.Key] = (kv.Value.Amount, kv.Value.Stamp, kv.Value.RoundScope, kv.Value.EventOnly);
            return s;
        }

        public void RestoreDiscounts(DiscountSnapshot s)
        {
            if (s == null) return;
            foreach (var kv in s.Helicarrier) kv.Key.HelicarrierBonus = kv.Value;
            foreach (var kv in s.NextAlly) kv.Key.NextAllyDiscount = kv.Value;
            foreach (var kv in s.AllyUsed) kv.Key.AllyDiscountUsed = kv.Value;
            void Restore<TKey>(Dictionary<TKey, int> target, Dictionary<TKey, int> snap)
            {
                target.Clear();
                foreach (var kv in snap) target[kv.Key] = kv.Value;
            }
            Restore(W97SoupDiscount, s.Soup);
            Restore(_w98Discount, s.W98);
            Restore(_w98DiscountStamp, s.W98Stamp);
            Restore(_w116SaiDiscountStamp, s.SaiStamp);
            Restore(_w116SaiDiscountCount, s.SaiCount);
            Restore(_w106RecruitStamp, s.Recruit);
            Restore(DeftFocusDiscounts, s.Deft);
            Restore(_w83MissionAllyDiscount, s.Mission);
            _w111Discounts.Clear();
            foreach (var kv in s.W111)
                _w111Discounts[kv.Key] = new W111Discount
                {
                    Amount = kv.Value.Amount, Stamp = kv.Value.Stamp,
                    RoundScope = kv.Value.RoundScope, EventOnly = kv.Value.EventOnly
                };
            AvengerAllyDiscount = s.Avenger;
            GmwNextCardDiscount = s.GmwNextCard;
            GmwNextEventDiscount = s.GmwNextEvent;
            GmwNextEventDiscountOwner = s.GmwNextEventOwner;
            Array.Copy(s.GmwNextEventByPlayer, GmwNextEventDiscountByPlayer,
                Math.Min(s.GmwNextEventByPlayer.Length, GmwNextEventDiscountByPlayer.Length));
            W73AerialEventDiscount = s.W73;
            W73AerialEventDiscountStamp = s.W73Stamp;
            W73AerialEventDiscountOwner = s.W73Owner;
            Wave4BNextCardDiscount = s.Wave4B;
            PendingCostReduction = s.Pending;
            W113PawnDiscountUsedThisRound = s.PawnUsed;
            W82MagikDiscountCard = s.MagikCard;
        }

        /// <summary>
        /// 잔존 근사 29 — 카드를 실제로 냈다(일반·난입·반응 공통).
        /// 그 카드에 적용될 수 있는 일회성 할인을 전부 소모한다.
        /// 비용 0 카드에서도 소모된다(능숙한 집중 기존 결정과 동일).
        /// </summary>
        public void ConsumeOneShotDiscounts(Card card)
        {
            if (card == null || card.Def == null || Active == null) return;
            // 간접 전환으로 방어 소모가 되돌려지는 구간이면 할인 소모도
            // 함께 복원되게 소모 전 상태를 장부에 남긴다.
            if (_defensePaymentLabels.Count > 0)
            {
                DiscountSnapshot snap = CaptureDiscounts();
                RecordDefenseRestore(card.Name + " 할인", () => RestoreDiscounts(snap));
            }
            CardDef def = card.Def;
            if (HelicarrierBonus > 0)
            {
                Say($"헬리캐리어: 비용 {HelicarrierBonus} 감소");
                HelicarrierBonus = 0;
            }
            ConsumeWave1Discount(card);
            GmwConsumeDiscounts(card);   // 확실한 승부수·반응로 코어·능숙한 집중
            if (def.Kind == CardType.Event && HasTrait(card, "Aerial") &&
                W73AerialEventDiscount > 0 &&
                W73AerialEventDiscountStamp == W71PhaseStamp &&
                (W73AerialEventDiscountOwner == null || W73AerialEventDiscountOwner == Active))
            {
                Say($"테크노 오가닉 날개: 다음 [[비행]] 이벤트 비용 -{W73AerialEventDiscount}");
                W73AerialEventDiscount = 0;
                W73AerialEventDiscountOwner = null;
            }
            if (_w98Discount.TryGetValue(Active, out int w98) && w98 > 0 &&
                _w98DiscountStamp.TryGetValue(Active, out int w98Stamp) && w98Stamp == W71PhaseStamp)
            {
                _w98Discount[Active] = 0;
                Say($"벽 위의 사나이: {card.Name} 비용 -{w98} 적용");
            }
            W97ConsumeSoupDiscount(card, Active);
            if (def.Kind == CardType.Ally &&
                _w106RecruitStamp.TryGetValue(Active, out int rs) && rs == W71PhaseStamp)
            {
                _w106RecruitStamp.Remove(Active);
                Say("신병 모집: 다음 동료 비용 0 적용");
            }
            W111Discount w111 = W111LiveDiscount(Active);
            if (w111 != null && (!w111.EventOnly || def.Kind == CardType.Event))
            {
                _w111Discounts.Remove(Active);
                Say($"다음 {(w111.EventOnly ? "이벤트" : "카드")} 비용 -{w111.Amount} 적용");
            }
            if (def.Kind == CardType.Event &&
                (HasTrait(card, "Acrobatic") || HasTrait(card, "Attack")) &&
                _w116SaiDiscountStamp.TryGetValue(Active, out int saiStamp) &&
                saiStamp == W71PhaseStamp)
            {
                int sai = _w116SaiDiscountCount.TryGetValue(Active, out int sc) ? sc : 1;
                _w116SaiDiscountStamp.Remove(Active);
                _w116SaiDiscountCount.Remove(Active);
                Say($"엘렉트라의 사이: 다음 [[곡예]]/[[공격]] 이벤트 비용 -{sai} 적용");
            }
            if (def.Kind == CardType.Ally && NextAllyDiscount > 0)
            {
                Say($"\"어서 타\": 동료 비용 -{NextAllyDiscount}");
                foreach (PlayerState fp in Players) fp.NextAllyDiscount = 0;
            }
            if (def.Kind == CardType.Upgrade && W113CostDelta(def) < 0)
            {
                W113PawnDiscountUsedThisRound = true;
                Say("전당포 대결: 이번 라운드 첫 업그레이드 비용 -1 적용");
            }
            if (def.Kind == CardType.Ally && _w83PendingAlly == card && _w83PendingToMission)
                W83ConsumeMissionDiscount(Active);
            if (W82MagikDiscountCard == card) W82MagikDiscountCard = null;
            Wave4BNextCardDiscount = 0;
            PendingCostReduction = 0;
        }

        /// <summary>기본 공격 뒤 — 버그(16040)가 피해 1을 치료한다.
        /// 웨이브3 확인 필요 10 — 히어로 반응(선택)이라 사용 여부를 묻는다.</summary>
        public void GmwAfterHeroBasicAttack()
        {
            if (GameEnded || Form != Form.Hero) return;
            // 구간14 판단 — 회복 효과는 치료할 피해가 0이어도 개시할 수 있다(확정 판정).
            Card bug = Play.FirstOrDefault(c => c.Def.Code == "16040" && !IsTextBlanked(c));
            if (bug == null || !Play.Contains(bug)) return;
            var p = new ChoicePrompt { Title = "버그", Message = "히어로가 기본 공격을 했습니다. 버그의 피해 1점을 치료할까요?", PreviewCode = "16040", CancelLabel = "넘어간다" };
            p.Add("피해 1 치료");
            p.Add("넘어간다");
            if (Choose(p) == 0) Heal(bug, 1);
        }

        /// <summary>히어로가 방어한 뒤 — 무시하기 힘든(16017) · 채찍 덩굴(16009). (불굴의 정신 16018은 공용 offer)
        /// 웨이브3 재검사 — damageTaken 은 방지·강인함 뒤 실제 피해다. 16017은 무피해일 때만,
        /// 16009는 피해를 받았어도 발동한다.</summary>
        public void GmwAfterHeroDefended(int damageTaken)
        {
            if (GameEnded) return;
            if (damageTaken <= 0)
            {
                // 준비된 16017이 여러 장이면 각각 반응할 수 있다.
                foreach (Card hard in Play.Where(c => c.Def.Code == "16017" && !c.Exhausted && !IsTextBlanked(c)).ToList())
                {
                    if (GameEnded || hard.Exhausted || !Play.Contains(hard)) continue;
                    var p = new ChoicePrompt
                    {
                        Title = "무시하기 힘든",
                        Message = "피해 없이 방어했습니다. 무시하기 힘든을 소진해 메인 음모의 위협 1을 제거할까요?",
                        PreviewCode = "16017",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("제거한다");
                    if (Choose(p) == 0)
                    {
                        hard.Exhausted = true;
                        RemoveThreat(MainScheme, 1, "무시하기 힘든");
                    }
                }
            }
            // 정리1A C8 — 불굴의 정신(16018)은 기본 방어 경로 전용 늦은 제시를 없애고
            //   VillainPhase.AfterHeroDefended 공용 offer(방어 해결 뒤)로 이동했다.
            // 웨이브3 재검사 — 기본 방어도 기본 능력이라 채찍 덩굴(16009)이 반응한다.
            GmwAfterBasicPower();
            Ui.Refresh();
        }

        /// <summary>GMW 의무 카드(시들음 16025 · 하프월드의 위기 16053).</summary>
        public bool GmwResolveObligation(Card c)
        {
            if (c == null) return false;
            string code = c.Def.Code;
            if (code != "16025" && code != "16053") return false;
            string title = c.Def.Ko;
            Say($"의무 카드: {title} — {IdentityName}에게 갑니다.");
            if (Form == Form.Hero)
            {
                var fp = new ChoicePrompt
                {
                    Title = title,
                    Message = "일상 형태로 전환할 수 있습니다. 전환할까요?",
                    PreviewCode = code,
                    Cancelable = false
                };
                fp.Add("일상 형태로 전환한다");
                fp.Add("히어로 형태를 유지한다");
                if (Choose(fp) == 0)
                {
                    // 2026-12-15 의무 감사 — 직접 대입은 형태 전환 반응·금지를 우회한다.
                    if (!ChangeFormByEffect()) Say($"{title}: 형태를 바꾸지 못합니다.");
                }
            }
            // 2026-12-12 사용자 결정(의무 통일) — 원문 "Exhaust your alter-ego"라 일상
            //  형태에서만 고를 수 있다(히어로 형태 유지 시 소진 제거로 피할 수 없다).
            //  두 번째 선택지는 성장 카운터/업그레이드가 없어도 쇄도로 항상 고를 수 있다.
            bool canRemove = Form == Form.AlterEgo && !Identity.Exhausted;
            var q = new ChoicePrompt
            {
                Title = title,
                Message = canRemove ? "다음 중 하나를 정합니다."
                    : Form != Form.AlterEgo ? "히어로 형태에서는 '일상 소진 → 제거'를 고를 수 없습니다."
                    : $"{Josa.Iga(IdentityName)} 이미 소진되어 '소진 → 제거'를 고를 수 없습니다.",
                PreviewCode = code,
                Cancelable = false
            };
            q.Add($"{Josa.Eul(IdentityName)} 소진 → {Josa.Eul(title)} 게임에서 제거", "remove", null, canRemove);
            q.Add(code == "16025" ? "성장 카운터 3개 제거 (하나도 제거하지 못하면 이 카드는 쇄도)" : "비용이 가장 높은 업그레이드 1장 버리기 (없으면 이 카드는 쇄도)", "other");
            int pick = Choose(q);
            if (pick == 0 && !canRemove) pick = 1;
            if (pick < 0) pick = canRemove ? 0 : 1;
            if (pick == 0)
            {
                Identity.Exhausted = true;
                c.Zone = Zone.Removed;
                Say($"{Josa.Iga(IdentityName)} 소진되고 {Josa.Iga(title)} 게임에서 제거됩니다.");
            }
            else if (code == "16025")
            {
                int removed = GmwRemoveGrowth(3, title);
                // v3.15.11 — 쇄도는 '성장 카운터를 하나도 제거하지 못했을 때'만이다(1~2개는 쇄도 아님).
                bool shortFall = removed == 0;
                c.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(c);
                Say($"{title}: 성장 카운터 {removed}개를 제거하고 카드를 버립니다.");
                if (shortFall) Surge(title);
            }
            else
            {
                var ups = HoodControlledCards(CardType.Upgrade).Where(x => !x.Def.Permanent).ToList();   // 2026-12-15 의무 감사 — 장착 업그레이드 포함 · 영속 제외
                // 웨이브3 재검사 — 최고 비용이 동률이면 조종자가 고른다(전에는 첫 장 자동).
                Card drop = null;
                if (ups.Count > 0)
                {
                    int maxCost = ups.Max(x => x.Def.Cost);
                    var ties = ups.Where(x => x.Def.Cost == maxCost).ToList();
                    drop = ties.Count == 1 ? ties[0] : PickCharacter(title + " — 버릴 업그레이드", ties, true);
                    if (drop == null) drop = ties[0];
                }
                if (drop != null)
                {
                    DiscardFromPlay(drop, title);
                    Say($"{title}: {Josa.Eul(drop.Name)} 버립니다.");
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                }
                else
                {
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                    Surge(title);
                }
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>이번 활성화에 이미 네뷸라의 기법을 처리했는가(중복 방지).</summary>
        private bool _gmwTechniquesResolvedThisActivation;

        public bool IsGmw => Scenario != null && Scenario.Pack == "gmw";
        public bool IsGmwCampaign => Scenario != null && Scenario.CampaignKey == "gmw";
        public string GmwScenarioKey => Scenario != null ? Scenario.Key : "";

        /// <summary>이 판의 모든 플레이 영역(플레이어별)에서 코드로 카드를 찾는다.</summary>
        public Card GmwFindInPlay(string code)
        {
            foreach (Card c in AllPlay)
                if (c != null && c.Def != null && c.Def.Code == code) return c;
            return null;
        }

        public Card GmwEnvironment(string code) => GmwFindInPlay(code);

        /// <summary>밀라노 — 첫 번째 플레이어(2인은 라운드마다 선 플레이어)가 조종하는 공유 서포트.</summary>
        public Card GmwMilano => GmwFindInPlay("16142");

        /// <summary>그루트 플레이어(없으면 null).</summary>
        public PlayerState GmwGrootPlayer =>
            Players.FirstOrDefault(p => p != null && !p.Defeated && p.HeroDef != null && p.HeroDef.Code == "16001a");

        /// <summary>로켓 라쿤 플레이어(없으면 null).</summary>
        public PlayerState GmwRocketPlayer =>
            Players.FirstOrDefault(p => p != null && !p.Defeated && p.HeroDef != null && p.HeroDef.Code == "16029a");

        /// <summary>
        /// 구간14 재검수 C — 플레이 영역의 업그레이드 전부(장착물 포함).
        /// 장착된 업그레이드는 어느 플레이어의 Play 목록에도 없어서, Play만 보면
        /// 아이덴티티·동료 등에 장착된 업그레이드가 후보에서 빠진다
        /// (식물군과 동물군 16020 · 배터리 팩 16034).
        /// </summary>
        public List<Card> UpgradesInPlayIncludingAttachments()
        {
            var pool = new List<Card>();
            void Add(Card c)
            {
                if (c != null && c.Def != null && c.Def.Kind == CardType.Upgrade && !pool.Contains(c))
                    pool.Add(c);
            }
            foreach (Card c in AllPlay) Add(c);
            var hosts = new List<Card>();
            foreach (PlayerState p in Players)
                if (p != null && p.Identity != null) hosts.Add(p.Identity);
            hosts.AddRange(AllPlay);
            hosts.AddRange(Enemies);
            hosts.AddRange(SideSchemes);
            if (MainScheme != null) hosts.Add(MainScheme);
            foreach (Card h in hosts.Distinct())
                if (h != null && h.Attachments != null)
                    foreach (Card a in h.Attachments) Add(a);
            return pool;
        }

        /// <summary>
        /// 구간14 재검수 C — 식물군과 동물군(16020) 후보: 플레이 영역의
        /// 로켓 고유(Set=="rocket") 업그레이드 전부(장착물 포함, 어느 플레이어
        /// 영역이든). 로켓이 동료(16019)로만 있어 로켓 플레이어가 없어도 같은 기준이다.
        /// </summary>
        public List<Card> GmwRocketUpgradesInPlay() =>
            UpgradesInPlayIncludingAttachments().Where(c => c.Def.Set == "rocket").ToList();

        /// <summary>
        /// 구간14 재검수 C — 그 플레이어가 조종하는 업그레이드 전부(장착물 포함).
        /// 배터리 팩(16034)의 "another [[tech]] upgrade you control" 후보용.
        /// 다른 플레이어 캐릭터·적에게 장착됐어도 소유자가 그 플레이어면 조종 중이다.
        /// </summary>
        public List<Card> ControlledUpgradesInPlay(PlayerState p)
        {
            if (p == null) return new List<Card>();
            return UpgradesInPlayIncludingAttachments()
                .Where(c => EffectSourceControllerOf(c) == p).ToList();
        }

        /// <summary>그루트의 성장 카운터(최대 10).</summary>
        public int GmwGrowth
        {
            get
            {
                PlayerState g = GmwGrootPlayer;
                return g != null && g.Identity != null ? g.Identity.Counters : 0;
            }
        }

        /// <summary>그루트에게 성장 카운터를 놓는다(최대 10).</summary>
        public int GmwAddGrowth(int n, string source = null)
        {
            PlayerState g = GmwGrootPlayer;
            if (g == null || g.Identity == null || n <= 0) return 0;
            int before = g.Identity.Counters;
            g.Identity.Counters = Math.Min(10, before + n);
            int added = g.Identity.Counters - before;
            if (added > 0)
            {
                Say($"성장 카운터 +{added} → {g.Identity.Counters}/10" + (string.IsNullOrEmpty(source) ? "" : $" ({source})"));
                Ui.Animate(AnimKind.Banner, g.Identity.Uid, "+" + added);
            }
            else Say("성장 카운터가 이미 최대(10)입니다.");
            return added;
        }

        /// <summary>그루트에게서 성장 카운터를 제거한다(가진 만큼).</summary>
        public int GmwRemoveGrowth(int n, string source = null)
        {
            PlayerState g = GmwGrootPlayer;
            if (g == null || g.Identity == null || n <= 0) return 0;
            int used = Math.Min(n, g.Identity.Counters);
            g.Identity.Counters -= used;
            if (used > 0) Say($"성장 카운터 -{used} → {g.Identity.Counters}/10" + (string.IsNullOrEmpty(source) ? "" : $" ({source})"));
            return used;
        }

        /// <summary>
        /// 그루트 '식물 거인' — 피해를 받으려 할 때 성장 카운터로 1점씩 방지한다.
        /// (강인함이 먼저 막으므로 호출은 강인함 판정 **뒤**에 한다.)
        /// </summary>
        public bool GmwGrowthPreventDamage(Card target, ref int amount)
        {
            if (amount <= 0 || target == null) return false;
            PlayerState p = PlayerOf(target);
            // 웨이브3 재검사 — 식물 거인은 히어로 면 능력이라 일상 형태에서는 발동하지 않는다.
            if (p == null || p.HeroDef == null || p.HeroDef.Code != "16001a" || p.Form != Form.Hero) return false;
            if (target.Counters <= 0) return false;
            int used = Math.Min(amount, target.Counters);
            target.Counters -= used;
            amount -= used;
            Say($"식물 거인: 성장 카운터 {used}개를 제거해 피해 {used}점을 방지합니다. (남은 성장 {target.Counters})");
            Ui.Animate(AnimKind.Flash, target.Uid, null);
            return true;
        }

        // ══════════════════════════════════════════════════════ 카드 효과 훅

        /// <summary>적에게 피해를 준 직후 — 로켓의 초과 피해 드로우 · 파워 스톤 이동.</summary>
        public void GmwAfterDamage(Card target, int requested, int dealt, string source, int roomBefore = -1)
        {
            if (target == null) return;

            // 로켓 라쿤 — "죽였어!": 당신이 적에게 초과 피해를 준 뒤 카드 1장.
            // v3.7 (3-1) — 하수인은 이 시점에 이미 격파되어 Minions 에서 빠져 있고,
            //  빌런은 단계가 넘어가면 Villain 이 다른 카드로 바뀐다. 그래서 '플레이 영역에 있는지'가 아니라
            //  카드 종류로 적인지 판정한다. (전에는 초과 피해로 하수인을 처치해도 드로우가 나오지 않았다.)
            bool enemy = target.Def != null && (target.Def.Kind == CardType.Villain || target.Def.Kind == CardType.Minion);
            // v3.15.11 — 쾌재(16032): 이번 턴 적에게 피해를 줄 때마다 로켓의 피해 2를 치료한다.
            //  (전에는 플래그만 세우고 읽는 곳이 없었다.)
            if (GmwSchadenfreude && enemy && dealt > 0 && !GameEnded)
            {
                PlayerState rocket = GmwRocketPlayer;
                // 웨이브3 재검사 — 쾌재는 로켓이 준 피해에만 반응한다(다른 플레이어 턴 피해 제외).
                // 웨이브3 확인 필요 11 — 동료가 준 피해는 제외하고, 강인함으로 막힌 피해는
                // dealt>0 조건과 강인함 조기 반환으로 이미 세지 않는다.
                // 구간14 판단 — 조우 효과가 적에게 준 피해도 로켓이 준 피해가 아니다.
                if (rocket != null && rocket.Identity != null && GmwDamageDealtByRocket(rocket))
                {
                    Say("쾌재: 적에게 피해를 줘서 로켓의 피해 2점을 치료합니다.");
                    Heal(rocket.Identity, 2);
                }
            }
            PlayerState rk = GmwRocketPlayer;
            // 웨이브3 재검사 — "죽였어!"는 히어로 면 반응이다(일상 형태에서는 뽑지 않는다).
            // 구간14 근사 — 초과분만 센다. 방지·감소·상한을 거친 뒤 실제로 주려 한
            // 피해(requested=방지 후 양)가 남은 체력을 넘고 실제로 격파됐을 때만
            // 초과 피해다. 내부 감소로 requested>dealt가 된 경우는 세지 않는다.
            bool excess = roomBefore >= 0
                ? requested > roomBefore && dealt >= roomBefore && dealt > 0
                : requested > dealt && dealt >= 0;
            // 구간14 판단 — 선택 반응(Response)이라 확인 창을 거치고, 2인에서
            //   로켓이 아닌 플레이어의 턴에 로켓 본인이 준 초과 피해에도 열린다.
            if (enemy && rk != null && rk.Form == Form.Hero && excess && !GameEnded &&
                GmwDamageDealtByRocket(rk))
            {
                GmwOfferMurderedYou(rk, false);
                // v3.15.11 — 후속타(16045)는 어떤 영웅의 히어로 공격에도 붙는 상시 능력이라
                //  StrikeAndRetaliate 의 초과 피해 계산에서 처리한다(여기 Rocket 전용 분기 제거).
            }

            // v2.8 — 파워 스톤 이동은 '단일 공격'일 때만이다. 공격 경로(StrikeAndRetaliate)가
            //   GmwPowerStoneAfterAttack 을 부르고, 여기서는 더 이상 움직이지 않는다.
        }

        /// <summary>
        /// 웨이브3 재검사 — 초과 피해는 '준(dealt)' 양 기준이라 강인함 등으로 막혀
        /// 실제로 받지 않아도 로켓 "죽였어!"가 발동한다(FFG 재정). DealDamage 의
        /// 강인함 조기 반환 자리에서 남은 체력과 비교해 부른다.
        /// </summary>
        public void GmwAfterExcessDamagePrevented(Card target, int requested, int roomBefore)
        {
            if (target == null || GameEnded || requested <= roomBefore) return;
            if (target.Def == null || (target.Def.Kind != CardType.Villain && target.Def.Kind != CardType.Minion)) return;
            PlayerState rk = GmwRocketPlayer;
            if (rk == null || rk.Form != Form.Hero) return;
            // 웨이브3 확인 필요 11 — 동료 공격의 초과 피해는 로켓이 준 피해가 아니다.
            // 구간14 판단 — 선택 반응 확인 창 + 2인(로켓 턴이 아니어도 본인 피해면 제시).
            if (!GmwDamageDealtByRocket(rk)) return;
            GmwOfferMurderedYou(rk, true);
        }

        /// <summary>
        /// 구간14 재검수 C — 이 피해가 그 플레이어 본인이 준 피해인가("you deal damage").
        /// 공격이면 공격자가 그 아이덴티티일 때만(동료·다른 히어로 공격 제외,
        /// 2인에서 그 플레이어 턴이 아니어도 본인 공격이면 인정). 공격이 아닌
        /// 피해는 효과 출처 카드로 본다: 그 아이덴티티 본인, 또는 그 플레이어가
        /// 조종하는 이벤트·업그레이드·서포트 등의 효과면 인정하고, 동료(다른
        /// 캐릭터)의 능력 피해와 조우 효과 피해는 제외한다. 전에는 Active가
        /// 로켓인지로만 봐서 로켓 턴 동료 능력 피해를 세고, 다른 플레이어 턴에
        /// 로켓 조종 업그레이드가 준 피해를 놓쳤다.
        /// 출처를 알 수 없는 직접 피해(효과 범위 밖 엔진 훅)는
        /// <paramref name="fallbackToActive"/>일 때만 Active 기준으로 본다.
        /// </summary>
        public bool DamageDealtByPlayer(PlayerState p, bool fallbackToActive)
        {
            if (p == null || p.Identity == null || InEncounterEffect) return false;
            if (GmwCurrentStrikeAttacker != null) return GmwCurrentStrikeAttacker == p.Identity;
            Card src = CurrentEffectSourceCard;
            if (src == null && ResolvingEventCard != null) src = ResolvingEventCard;
            if (src != null)
            {
                if (src == p.Identity) return true;
                if (src.Def == null || src.Def.Faction == Faction.Encounter) return false;
                // 동료·다른 아이덴티티·적 캐릭터의 능력 피해는 "당신"이 준 피해가 아니다.
                if (src.Def.Kind == CardType.Ally || src.Def.Kind == CardType.Villain ||
                    src.Def.Kind == CardType.Minion) return false;
                if (Players.Any(q => q != null && q.Identity == src)) return false;
                PlayerState controller = CurrentEffectSourceCard != null
                    ? CurrentEffectController
                    : EffectSourceControllerOf(src) ?? Active;
                return controller == p;
            }
            return fallbackToActive && Active == p;
        }

        /// <summary>구간14 재검수 C — 로켓 본인이 준 피해인가(쾌재 16032·"죽였어!" 16029a 공용).</summary>
        private bool GmwDamageDealtByRocket(PlayerState rk) => DamageDealtByPlayer(rk, true);

        /// <summary>구간14 판단 — "죽였어!"(16029a)는 선택 반응이라 사용 여부를 묻는다.</summary>
        private void GmwOfferMurderedYou(PlayerState rk, bool prevented)
        {
            if (rk == null || GameEnded) return;
            using (As(rk))
            {
                if (Form != Form.Hero || HeroTriggersBlocked || IsTextBlanked(Identity)) return;
                var p = new ChoicePrompt
                {
                    Title = "죽였어!",
                    Message = prevented
                        ? "강인함으로 막혔지만 초과 피해를 줬습니다. 카드 1장을 뽑을까요?"
                        : "적에게 초과 피해를 줬습니다. 카드 1장을 뽑을까요?",
                    PreviewCode = "16029a",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("카드 1장을 뽑는다");
                if (Choose(p) != 0) return;
                Say("죽였어!: 초과 피해를 줘서 카드 1장을 뽑습니다.");
                DrawFor(rk, 1);
            }
        }

        /// <summary>
        /// 웨이브3 재검사 — "각 플레이어에게 간접 피해 N"은 총량을 나누는 게 아니라
        /// 플레이어마다 N점씩이다(맹렬한 화염 16026 · 퍼낙스 16027).
        /// </summary>
        public void GmwIndirectDamageEachPlayer(int amount, string source)
        {
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (GameEnded) return;
                if (p.Defeated) continue;
                using (As(p)) AssignDamage(amount, source);
            }
        }

        /// <summary>
        /// v2.8 — 파워 스톤(16149): 히어로나 빌런이 단일 **공격**으로 3점 이상을 준 뒤,
        /// 그 공격한 쪽으로 옮겨 장착한다. (피해·간접 피해에는 움직이지 않는다 — 3/3 정밀화)
        /// </summary>
        /// <summary>구간16 근사 — 우월한 전술이 있으면 파워 스톤은 로난에게서 어떤 경로로도 떼어낼 수 없다.</summary>
        public bool GmwPowerStoneLockedToRonan(Card c) =>
            c != null && c.Def != null && c.Def.Code == "16149" && Villain != null &&
            Villain.Attachments.Contains(c) && SideSchemes.Any(x => x.Def != null && x.Def.Code == "16113");

        public void GmwPowerStoneAfterAttack(Card attacker, Card target, int amount)
        {
            if (!IsGmw || GameEnded || target == null || amount < 3) return;
            Card stone = target.Attachments.FirstOrDefault(a => a.Def.Code == "16149");
            if (stone == null) return;
            Card receiver = null;
            // 구간16 P10 — 공격한 히어로는 활성 플레이어의 아이덴티티가 아닐 수도 있다
            // (2인 교차 반응 등). 어느 플레이어의 아이덴티티든 그 히어로에게 옮긴다.
            if (attacker != null && Players.Any(pl => pl != null && pl.Identity == attacker)) receiver = attacker;
            else if (attacker == Villain) receiver = Villain;
            else return;    // 하수인·동료의 공격 — 히어로/빌런이 아니므로 옮기지 않는다
            if (receiver == target) return;
            // 웨이브3 GMW 재검사 — 우월한 전술(16113): 파워 스톤은 로난에게서 떼어낼 수 없다.
            if (target == Villain && SideSchemes.Any(s => s.Def != null && s.Def.Code == "16113" && !IsTextBlanked(s))) // 구간16 재검수 — 본문 무효면 잠금 없음
            {
                Say("우월한 전술: 파워 스톤은 고발자 로난에게서 떼어낼 수 없습니다.");
                return;
            }
            target.Attachments.Remove(stone);
            stone.Host = null;
            receiver.Attachments.Add(stone);
            stone.Host = receiver;
            Say($"파워 스톤: 공격한 {receiver.Name}에게 장착됩니다.");
            Ui.Animate(AnimKind.Attach, receiver.Uid, "16149");
            RecalcIdentity();
        }

        /// <summary>
        /// 넘어가려는 피해를 막는 카드(스타호크 16012 · 컬렉터의 생체도형 상 16074).
        /// 구간14 재검수 C — 스타호크는 "정확히 같은 피해"라 피해 조정(증가·감소·
        /// 방지 난입)이 모두 끝난 최종 피해량으로 판정해야 한다. DealDamage는
        /// 조정 전 지점에서 <paramref name="includeStarhawk"/>=false로 생체도형
        /// 상만 처리하고, 최종 피해량 확정 지점에서 스타호크만 다시 묻는다.
        /// 피해 이동(MoveDamage)처럼 조정이 없는 경로는 기본값으로 둘 다 처리한다.
        /// </summary>
        public bool GmwTryPreventLethal(Card target, int amount, bool includeStarhawk = true, bool includeStatue = true)
        {
            if (target == null || amount <= 0) return false;
            // 스타호크 — 남은 체력과 정확히 같은 피해를 받을 때 손으로 되돌린다.
            if (includeStarhawk && target.Def != null && target.Def.Kind == CardType.Ally && target.Def.Code == "16012" && !IsTextBlanked(target))
            {
                int left = target.MaxHp - target.Damage;
                if (amount == left && left > 0)
                {
                    PlayerState starOwner = ControllerOf(target) ?? Active;
                    // 웨이브3 확인 필요 10 — 난입(선택)이라 사용 여부를 묻는다.
                    var sp = new ChoicePrompt { Title = "스타호크", Message = "스타호크가 남은 체력과 정확히 같은 피해를 받으려 합니다. 손으로 되돌릴까요?", PreviewCode = "16012", CancelLabel = "넘어간다", PlayerIndex = starOwner != null ? starOwner.Index : -1, PlayerLabel = starOwner != null ? starOwner.Label : "" };
                    sp.Add("손으로 되돌린다");
                    sp.Add("넘어간다");
                    if (Choose(sp) != 0) return false;
                    // 구간14 판단 — 장착물은 버려진다. ResetCard의 Attachments.Clear()만으로는
                    //   장착 카드가 어느 구역에도 남지 않고 사라진다.
                    DiscardAttachmentsOf(target, "스타호크");
                    starOwner.Play.Remove(target);
                    ResetCard(target);
                    target.Zone = Zone.Hand;
                    EnterHand(starOwner, target);
                    Say("스타호크: 치명적인 피해를 받는 대신 손으로 되돌아갑니다.");
                    W92TryAbductReturnedAlly(target);   // 잔존 근사 19 — 손행도 플레이 이탈이다
                    Ui.Animate(AnimKind.Banner, null, "스타호크!");
                    Ui.Refresh();
                    return true;
                }
            }
            // 생체도형 상(16074) — 컬렉터가 피해를 받으려 할 때 이 카드를 수집품에 넣고 피해를 모두 방지.
            if (includeStatue && target == Villain && target != null)
            {
                Card statue = target.Attachments.FirstOrDefault(a => a.Def.Code == "16074");
                // v3.15.11 — 인쇄대로 '어떤 피해든' 막는다(전에는 그 피해로 쓰러질 때만이었다).
                if (statue != null && amount > 0)
                {
                    target.Attachments.Remove(statue);
                    statue.Host = null;
                    GmwPutIntoCollection(statue);
                    Say("생체도형 상: 컬렉터가 받을 피해를 모두 방지하고, 이 카드를 수집품에 넣습니다.");
                    PlaceThreat(MainScheme, amount, "생체도형 상");
                    return true;
                }
            }
            return false;
        }

        // ══════════════════════════════════════════════════════ 컬렉션 (수집품)

        /// <summary>지금 '수집품' 강제 난입이 도는 시나리오인가(컬렉터 1, 빌런이 플레이에 있음).</summary>
        public bool GmwCollectionActive =>
            IsGmw && GmwScenarioKey == "collector1" && Villain != null &&
            (Villain.Def.Code == "16070" || Villain.Def.Code == "16071" || Villain.Def.Code == "16072");

        /// <summary>
        /// 카드를 플레이에서 버린 더미 대신 '수집품'으로 보낸다.
        /// 컬렉터가 없거나 이미 플레이 밖이면 false(호출부가 기본 경로를 계속 쓴다).
        /// </summary>
        public bool GmwTryCollect(Card c)
        {
            if (c == null || !GmwCollectionActive) return false;
            if (c.Zone != Zone.Play) return false;          // 플레이 영역의 카드만
            // v3.11 — 원작 FAQ: 플레이에서 버려지는 카드는 예외 없이 수집품으로 간다.
            //  (밀라노가 컬렉터 1에 없는 것이 맞으므로 예외를 두지 않는다.)
            if (c == Villain || c == MainScheme || c == Identity) return false;
            GmwPutIntoCollection(c);
            // 컬렉터 (III) — 수집품에 넣은 뒤 메인 음모에 위협 1.
            if (Villain.Def.Code == "16072")
                PlaceThreat(MainScheme, 1, "컬렉터 (III)");
            return true;
        }

        /// <summary>카드를 앞면으로 수집품에 넣는다. 손패·덱 등 어느 구역에서 와도
        /// 옛 목록에서 빼고 넣는다(봇 검수 — '우주를 보다' 손패 카드 복제).</summary>
        public void GmwPutIntoCollection(Card c)
        {
            if (c == null) return;
            // 대기 3번 — 플레이 중인 동료가 수집품으로 가는 것도 이탈이라
            // 초인 유괴가 먼저 끼워 넣는다(손패·덱에서 오는 카드는 대상 아님).
            if (AllPlay.Contains(c) && AllyLeavesPlay(c, "수집품")) return;
            DiscardAttachmentsOf(c);
            RemoveCardFromAllZones(c);
            ResetCard(c);
            c.FaceDown = false;
            c.Zone = Zone.Collection;
            Collection.Add(c);
            Say($"{Josa.QEul(c.Name)} 앞면으로 수집품에 넣습니다. (수집품 {Collection.Count}장)");
            Ui.Animate(AnimKind.Banner, null, "수집품");
            GmwCheckCollectionLoss();
            Ui.Refresh();
        }

        /// <summary>수집품에서 카드 1장을 소유자의 버린 더미로 보낸다(컬렉터 1의 1B 히어로 행동).</summary>
        public void GmwDiscardFromCollection(Card c)
        {
            if (c == null || !Collection.Contains(c)) return;
            Collection.Remove(c);
            ResetCard(c);
            if (c.Def.Faction == Faction.Encounter)
            {
                c.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(c);
            }
            else
            {
                PlayerState owner = c.Owner ?? Active;
                c.Zone = Zone.Discard;
                owner.Discard.Add(c);
            }
            Say($"수집품에서 {Josa.QEul(c.Name)} 버립니다. (수집품 {Collection.Count}장)");
            Ui.Refresh();
        }

        /// <summary>위대한 수집품 (1B) 히어로 행동 — 히어로 소진 **또는** 자원 2개 → 수집품에서 카드 1장 버리기(플레이어당 라운드 1회).</summary>
        public bool GmwCollectionActionAvailable =>
            GmwCollectionActive && MainScheme != null && MainScheme.Def.Code == "16073b" &&
            Form == Form.Hero && Identity != null && (!Identity.Exhausted || CanAfford(2)) &&
            // v3.15.18 — "(Limit once per round per player.)" 공용 게이트로 이관(RRG p.26-27, PerPlayer).
            Collection.Count > 0 &&
            LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("16073b", "action"), MainScheme, Active);

        /// <summary>수집품에서 카드 1장을 버린다(히어로 소진).</summary>
        public bool GmwCollectionAction(Card c)
        {
            if (c == null || !Collection.Contains(c)) return false;
            if (!GmwCollectionActionAvailable)
            {
                Say("수집품에서 카드를 버리려면 히어로가 준비되어 있거나 자원 2개를 낼 수 있어야 하고, 플레이어당 라운드 1회만 할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            // 웨이브3 재검사 — "exhaust your hero OR spend 2 resources": 둘 다 가능하면
            //  플레이어가 고른다(전에는 준비된 히어로를 무조건 소진시켰다).
            bool canExhaust = !Identity.Exhausted;
            bool canPay = CanAfford(2);
            bool useExhaust = canExhaust;
            if (canExhaust && canPay)
            {
                var cp = new ChoicePrompt
                {
                    Title = "위대한 수집품",
                    Message = $"수집품에서 {Josa.QEul(c.Name)} 버립니다. 비용을 고르세요.",
                    PreviewCode = "16073b",
                    CancelLabel = "취소"
                };
                cp.Add("히어로를 소진한다", "exhaust");
                cp.Add("자원 2개를 소비한다", "pay");
                int pick = Choose(cp);
                if (pick < 0) return false;
                useExhaust = pick == 0;
            }
            // v3.15.18 — 차감은 비용을 실제로 낸 뒤에 한다(결제 취소 시 옛 코드도 표시를 되돌렸다).
            //   _gmwCollectionUsedThisRound 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (useExhaust) Identity.Exhausted = true;
            else if (!PayAnyResource(2, "위대한 수집품")) return false;
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("16073b", "action"), MainScheme, Active);
            _gmwCollectionUsedThisRound.Add(ActiveIndex);
            GmwDiscardFromCollection(c);
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 위대한 수집품 (1B) 메인 음모 자체를 눌렀을 때 — 수집품에서 버릴 카드를
        /// 고르게 한 뒤 히어로 행동을 해결한다(2026-12-18 모바일 탭 연결).
        /// 처리했으면 true.
        /// </summary>
        public bool GmwCollectionSchemeAction(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "16073b" || c != MainScheme) return false;
            if (!GmwCollectionActionAvailable)
            {
                Say(AbilityBlockReason(c) ?? "위대한 수집품: 지금은 히어로 행동을 쓸 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var ask = new ChoicePrompt
            {
                Title = "위대한 수집품",
                Message = "수집품에서 버릴 카드를 고르세요.",
                PreviewCode = "16073b",
                CancelLabel = "취소"
            };
            foreach (Card x in Collection) ask.Add(x.Name, x);
            int idx = Choose(ask);
            if (idx < 0 || idx >= Collection.Count) return true;
            GmwCollectionAction(Collection[idx]);
            return true;
        }

        public void GmwCheckCollectionLoss()
        {
            if (!GmwCollectionActive || GameEnded) return;
            int limit = 5 * PlayerCount;
            if (Collection.Count >= limit)
                Lose($"수집품에 카드가 {limit}장 이상 모였습니다.");
        }

        // ══════════════════════════════════════════════════════ 파워 스톤 · 상태

        /// <summary>컬렉터 (A) 면의 암약 +X. (파워 스톤 16149 인쇄 +1 SCH는 데이터 sch로 VillainScheme가 합산한다 — 2026-12-17 전수 대조.)</summary>
        public int GmwVillainSchemeBonus()
        {
            if (Villain == null) return 0;
            return GmwCollectorStageX();
        }

        /// <summary>컬렉터 (A) 면의 공격 +X. (파워 스톤 16149 인쇄 +1 ATK는 데이터 atk로 VillainAtk가 합산한다 — 2026-12-17 전수 대조.)</summary>
        public int GmwVillainAtkBonus()
        {
            if (Villain == null) return 0;
            return GmwCollectorStageX();
        }

        /// <summary>로난 (I·II·III)은 인쇄된 '강인함'을 가진 채 등장한다.</summary>
        public void GmwApplyVillainEntryStatus(Card v)
        {
            if (v == null) return;
            if (v.Def.Code == "16103" || v.Def.Code == "16104" || v.Def.Code == "16105")
                v.Status |= Status.Tough;
            // v3.8 — 16133 크리 중위는 '확고(Stalwart)'지 '강인함'이 아니다.
            //  (예전에는 이 자리에서 강인함 상태 카드를 잘못 주었고, 확고는 어디에서도 적용되지 않았다.)
            if (v.Def.Code == "16109" || v.Def.Code == "16110") { /* 부착물 */ }
        }

        /// <summary>경보를 울려라(16140) — 각각의 적은 공격 +1.</summary>
        public int GmwAlarmBonus()
        {
            return IsGmw && SideSchemes.Any(s => s.Def.Code == "16140" && !IsTextBlanked(s)) ? 1 : 0; // 구간16 재검수 — 본문 무효면 +1 없음
        }

        /// <summary>순찰(Patrol) — 이 하수인과 교전하는 동안 메인 음모를 저지할 수 없다.</summary>
        /// v3.15.11 — 손으로 적은 코드 목록 대신 인쇄 키워드(`PatrolKeyword`)를 팩 구분 없이 본다.
        public bool GmwPatrolBlocksMain => IsGmw && PatrolBlocksMainAgainstActive();

        /// <summary>확고(Stalwart) — 기절·혼란 상태가 될 수 없다.</summary>
        public bool GmwIsStalwart(Card c)
        {
            if (c == null) return false;
            if (c.Def != null && c.Def.StalwartKeyword && !IsTextBlanked(c)) return true;   // v3.8 — 인쇄 '확고/완강'(16133 크리 중위)
            if (c.Attachments.Any(a => a.Def.Code == "16064" && !IsTextBlanked(a))) return true;   // 드랭의 창
            if (c.Attachments.Any(a => (a.Def.Code == "16095" || a.Def.Code == "16096") && !IsTextBlanked(a))) return true; // 네뷸라 기법
            if (c.Attachments.Any(a => a.Def.Code == "16109" && !IsTextBlanked(a))) return true;   // 유니버설 웨폰
            return false;
        }

        /// <summary>구간15 P4 — 확고(Stalwart)를 얻을 때 이미 가진 기절·혼란 상태 카드를 모두 제거한다(RRG Stalwart).
        /// 확고 부여 장착물이 빌런에게 붙는 순간 호출한다.</summary>
        public void GmwClearStatusOnStalwartGain(Card attachment)
        {
            if (attachment == null || attachment.Def == null || Villain == null) return;
            string code = attachment.Def.Code;
            // 구간21 E9 — 헬라의 망토(21148) ★부스트 장착(AttachToVillain 경유)도 확고 획득이라 포함.
            if (code != "16064" && code != "16095" && code != "16096" && code != "16109" && code != "21148") return;
            if (IsTextBlanked(attachment)) return;
            if (Villain.Stunned || Villain.Confused || Villain.StunCards > 0 || Villain.ConfuseCards > 0)
            {
                Villain.Status &= ~(Status.Stunned | Status.Confused);
                Villain.StunCards = 0;
                Villain.ConfuseCards = 0;
                Say($"{Villain.Name}: 확고를 얻어 기절·혼란 상태 카드가 제거됩니다.");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════════════ 밀라노

        /// <summary>첫 번째 플레이어의 조종 아래 밀라노를 플레이에 놓는다(이미 있으면 조종만 옮긴다).</summary>
        public Card GmwPlaceMilano(string source)
        {
            Card m = GmwMilano;
            PlayerState first = Players.Count > 0 ? Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))] : Active;
            if (m != null) { m.Owner = first; return m; }
            // 구간15 근사 — 따로 빼 둔 밀라노 인스턴스를 그대로 쓴다(새로 만들지 않는다).
            m = SetAside.FirstOrDefault(x => x.Def != null && x.Def.Code == "16142");
            if (m != null) SetAside.Remove(m);
            else m = NewCard("16142");
            m.Zone = Zone.Play;
            m.Owner = first;
            first.Play.Add(m);
            Say($"밀라노: 첫 번째 플레이어({first.Label})가 조종합니다. — {source}");
            Ui.Animate(AnimKind.Banner, null, "밀라노!");
            return m;
        }

        /// <summary>라운드가 바뀌면 밀라노의 조종권을 새 선 플레이어에게 넘긴다(2인).</summary>
        public void GmwMoveMilanoToFirstPlayer()
        {
            if (PlayerCount <= 1) return;
            Card m = GmwMilano;
            if (m == null) return;
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            if (m.Owner == first) return;
            foreach (PlayerState p in Players) p.Play.Remove(m);
            m.Owner = first;
            first.Play.Add(m);
            Say($"밀라노의 조종권이 {first.Label}에게 넘어갑니다.");
        }

        /// <summary>
        /// '첫 번째 플레이어 행동'이 적힌 카드인가. 행동은 밀라노를 눌러 목록에서 고를 수도 있지만,
        /// 행동이 적힌 음모·환경 카드 자체를 눌러도 바로 쓸 수 있어야 한다.
        /// (솔로에서는 그 플레이어가 곧 첫 번째 플레이어다.)
        /// </summary>
        public bool GmwIsFirstPlayerActionCard(Card c)
        {
            if (c == null || c.Def == null || c.FaceDown) return false;
            switch (c.Def.Code)
            {
                case "16066":   // 봉쇄
                case "16067":   // 폭격
                case "16068":   // 압제의 함대
                case "16069":   // 공간 배치
                case "16112":   // 협공 기동
                case "16144":   // 포격
                    return SideSchemes.Contains(c);
                case "16061b":  // 지구 침공 (1B)
                case "16062b":  // 행성을 지켜라 (2B)
                case "16084b":  // 위대한 탈출 (3B)
                case "16106b":  // 요격 임박 (1B)
                    return c == MainScheme;
                case "16093":   // 네뷸라의 함선 — 추진기를 쏴라!
                case "16143":   // 무법 함선
                    return AllPlay.Contains(c);
                default:
                    return false;
            }
        }

        /// <summary>행동이 적힌 카드를 직접 눌렀을 때 그 카드의 첫 번째 플레이어 행동을 해결한다.</summary>
        public bool GmwFirstPlayerAction(Card source)
        {
            if (!GmwIsFirstPlayerActionCard(source)) return false;
            new Cards.Handlers.GmwMilano_16142().ActivateFirstPlayerAction(new CardRuntime(this), source);
            return true;
        }

        /// <summary>밀라노 자원 선택지(소진 → 만능 1). 결제 목록에 넣는다.</summary>
        public void GmwAddMilanoResource(List<ResourceOption> opts)
        {
            Card m = GmwMilano;
            if (m == null || m.Exhausted || IsTextBlanked(m)) return; // 구간16 재검수 — 본문 무효면 자원 능력 없음
            opts.Add(new ResourceOption
            {
                Id = "milano:" + m.Uid,
                Label = "밀라노 (만능 1)",
                Type = "wild",
                Value = 1,
                Card = m,
                Source = "milano"
            });
        }

        // ══════════════════════════════════════════════════════ 바둔 함선 · 네뷸라

        /// <summary>바둔 함선의 '충전' — 포격 카운터 1개, 4개 이상이면 각 플레이어에게 간접 피해 2.</summary>
        public void GmwChargeUp(string source = null)
        {
            Card ship = GmwEnvironment("16063");
            if (ship == null || IsTextBlanked(ship)) return; // 구간15 재검수 — 본문 무효면 충전 없음
            ship.Counters++;
            Say($"바둔 함선 충전: 포격 카운터 {ship.Counters}/4" + (string.IsNullOrEmpty(source) ? "" : $" ({source})"));
            Ui.Animate(AnimKind.Flash, ship.Uid, null);
            if (ship.Counters >= 4)
            {
                Say("바둔 함선: 포격 카운터가 4개 — 각 플레이어에게 간접 피해 2점!");
                Ui.Animate(AnimKind.Banner, null, "포격!");
                foreach (PlayerState p in LivingPlayersFromFirst())
                {
                    if (GameEnded) break;
                    using (As(p)) AssignDamage(2, "바둔 함선");
                }
                ship.Counters = 0;
            }
            Ui.Refresh();
        }

        /// <summary>네뷸라의 함선 — 빌런 페이즈 시작 시 회피 카운터 +1.</summary>
        public void GmwNebulaShipTick()
        {
            Card ship = GmwEnvironment("16093");
            if (ship == null || IsTextBlanked(ship)) return; // 구간15 재검수 — 본문 무효면 회피 카운터 없음
            ship.Counters++;
            Say($"네뷸라의 함선: 회피 카운터 +1 (총 {ship.Counters})");
            // v3.7 (3-2) — 2B 의 임계치(+X per player)가 카운터 수를 따라 올라간다.
            if (CurrentMainStage != null && CurrentMainStage.Code == "16092b")
                Say($"워프 드라이브 가동 (2B): 임계치 {MainSchemeMax} (회피 카운터 {ship.Counters})");
            Ui.Refresh();
        }

        /// <summary>v3.7 (3-2) — 네뷸라의 함선에 있는 회피 카운터 수.</summary>
        public int GmwEvasionCounters
        {
            get { Card ship = GmwEnvironment("16093"); return ship != null ? ship.Counters : 0; }
        }

        /// <summary>
        /// v3.7 (3-2) — 도서관 미궁(16085a)의 히어로 행동.
        /// 자신에게 뒷면 조우 카드 1장을 줌 → 메인 음모에서 위협 5 제거. (플레이어당 라운드당 1회)
        /// </summary>
        public bool GmwLibraryMazeAction(Card maze)
        {
            if (maze == null || !IsGmw) return false;
            if (Form != Form.Hero) { Say("도서관 미궁은 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). "(Limit once per round per player.)" —
            //   공유 환경이라 플레이어별로 센다(PerPlayer). GmwLibraryUsedThisRound 쓰기는 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("16085a", "action"), maze, Active))
            {
                Say("도서관 미궁: 이번 라운드에 이미 사용했습니다. (플레이어당 라운드당 1회)");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var p = new ChoicePrompt
            {
                Title = "도서관 미궁",
                Message = "자신에게 뒷면 조우 카드 1장을 줍니다 → 메인 음모에서 위협 5를 제거합니다.",
                PreviewCode = "16085a",
                CancelLabel = "넘어간다"
            };
            p.Add("뒷면 조우 카드 1장을 받고 위협 5 제거");
            if (Choose(p) != 0) return true;
            // 웨이브3 재검사 — 뒷면 조우 카드는 비용(→ 앞)이다. 줄 카드가 없으면
            //  행동 자체가 성립하지 않으므로 제한도 소모하지 않고 위협도 제거하지 않는다.
            bool got = Wave3GiveFacedownEncounter(Active, "도서관 미궁");
            if (!got)
            {
                Say("도서관 미궁: 조우 덱이 비어 있어 비용을 낼 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("16085a", "action"), maze, Active);
            Active.GmwLibraryUsedThisRound = true;
            Card target = MainScheme;
            int amount = target != null && Threat > 0 ? Math.Min(5, Threat) : 0;
            if (amount > 0)
                // 환경(조우 카드)의 능력이므로 위기 아이콘은 막지 못한다(RRG: 플레이어 카드만 차단).
                RemoveThreat(target, amount, "도서관 미궁", ThreatRemovalSource.Encounter);
            else Say("도서관 미궁: 메인 음모에 제거할 위협이 없습니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>네뷸라의 [[기법]] 장착 카드인가.</summary>
        /// <remarks>v3.15.11 — ★부스트로 장착하는 자리에서도 쓴다.</remarks>
        public static bool GmwIsTechnique(string code)
        {
            return code == "16094" || code == "16095" || code == "16096" || code == "16097" || code == "16098";
        }

        /// <summary>네뷸라가 플레이어를 상대로 활성화를 시작할 때 — 각 기법의 '특수'를 처리하고 버린다.</summary>
        public void GmwResolveNebulaTechniques(PlayerState target)
        {
            if (!IsGmw || GmwScenarioKey != "nebula" || Villain == null) return;
            if (IsTextBlanked(Villain)) return; // 구간15 재검수 — 네뷸라 본문 무효면 기법 강제 난입 없음
            if (_gmwTechniquesResolvedThisActivation) return;
            _gmwTechniquesResolvedThisActivation = true;
            var techs = Villain.Attachments.Where(a => GmwIsTechnique(a.Def.Code)).ToList();
            if (techs.Count == 0) return;
            Say($"네뷸라: [[테크닉]] {techs.Count}장의 '특수' 능력을 처리합니다.");
            foreach (Card t in techs)
            {
                if (GameEnded) break;
                GmwResolveNebulaTechniqueSpecial(t, target);
            }
            // 웨이브3 GMW 재검사 — 단계별 버리기: I는 모두, II는 1장 골라, III는 덱 맨 위를
            //  게임에서 제거하면 1장 골라 버릴 수 있다(전에는 단계와 무관하게 모두 버렸다).
            var remaining = techs.Where(t => Villain != null && Villain.Attachments.Contains(t)).ToList();
            string vcode = Villain != null && Villain.Def != null ? Villain.Def.Code : "";
            if (vcode == "16089" || vcode == "16090")
            {
                if (remaining.Count > 0 && !GameEnded)
                {
                    bool canRemove = vcode == "16089" || (target != null && target.Deck.Count > 0);
                    var p = new ChoicePrompt
                    {
                        Title = Villain.Name,
                        Message = vcode == "16089"
                            ? "기법 장착 카드 중 1장을 골라 버립니다."
                            : "덱 맨 위 카드를 게임에서 제거하여 기법 장착 카드 1장을 골라 버릴 수 있습니다.",
                        PreviewCode = vcode,
                        CancelLabel = vcode == "16090" ? "버리지 않는다" : null,
                        Cancelable = vcode == "16090"
                    };
                    foreach (Card t in remaining) p.Add($"{Josa.Eul(t.Name)} 버린다", t);
                    int pick = canRemove ? Choose(p) : -1;
                    if (pick >= 0 && pick < remaining.Count)
                    {
                        if (vcode == "16090" && target != null && target.Deck.Count > 0)
                        {
                            Card removed = target.Deck[0];
                            target.Deck.RemoveAt(0);
                            removed.Zone = Zone.SetAside;
                            Say($"{target.Label}의 덱 맨 위 {Josa.QEul(removed.Name)} 게임에서 제거합니다.");
                        }
                        Card chosen = remaining[pick];
                        Villain.Attachments.Remove(chosen);
                        chosen.Host = null;
                        ToEncounterDiscard(chosen);
                        Say($"네뷸라: [[테크닉]] {Josa.QEul(chosen.Name)} 버립니다.");
                    }
                }
            }
            else
            {
                foreach (Card t in remaining)
                {
                    Villain.Attachments.Remove(t);
                    t.Host = null;
                    ToEncounterDiscard(t);
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// v3.15.11 — 네뷸라의 [[기법]] 한 장의 '특수'만 처리한다(버리지 않는다 — ★부스트가 장착 뒤 부르는 자리).
        /// </summary>
        public void GmwResolveNebulaTechniqueSpecial(Card t, PlayerState target)
        {
            if (t == null || t.Def == null) return;
            if (IsTextBlanked(t)) return; // 구간15 재검수 — 기법 본문 무효면 '특수' 없음(버림은 네뷸라 능력대로)
            if (target == null) target = Active;
            switch (t.Def.Code)
            {
                case "16094":
                    PlaceThreat(MainScheme, 1, "잔혹한 야망");
                    break;
                case "16095":
                    if (target.Identity != null && target.Identity.Stunned)
                    {
                        // 웨이브3 GMW 재검사 — 뒷면 부스트는 버리지 않고 다음 활성화에 쓴다.
                        MtsGiveFacedownBoost("회피 기동 (이미 기절 상태)");
                    }
                    else if (target.Identity != null) AddStatus(target.Identity, Status.Stunned, "기절");
                    break;
                case "16096":
                    if (Villain != null && Villain.Tough)
                    {
                        MtsGiveFacedownBoost("굴하지 않는 집념 (이미 강인함)");
                    }
                    else if (Villain != null) AddStatus(Villain, Status.Tough, "강인함");
                    break;
                case "16097":
                    if (target.Identity != null) DealDamage(target.Identity, 1, false, "무기 달인");
                    break;
                case "16098":
                    if (target.Hand.Count > 0)
                    {
                        Card lost = target.Hand[Rng.Next(target.Hand.Count)];
                        using (As(target)) DiscardFromHand(lost, "넓은 자세");
                        Say($"넓은 자세: {target.Label}의 손에서 {Josa.Eul(lost.Name)} 무작위로 버립니다.");
                    }
                    break;
            }
        }

        // ══════════════════════════════════════════════════════ 시나리오 훅 (본문은 GmwScenarios.cs)

        /// <summary>메인 음모가 다음 단계로 공개된 직후.</summary>
        public void GmwOnMainSchemeRevealed(Card scheme)
        {
            if (!IsGmw || scheme == null) return;
            string code = scheme.Def.Code;
            // 웨이브3 재검사 — 시나리오 main 목록에는 B 코드만 있어 AdvanceMainScheme 은
            //  16083b/16084b/16062b 로 이 훅을 부른다. A 코드만 검사하면 2A·3A 효과가
            //  한 번도 발동하지 않았다(밀라노 미등장·미궁 안 뒤집힘·함선 지휘 미혼합).
            // 박물관 탈출 2A — 따로 빼 둔 밀라노를 첫 번째 플레이어 아래에 놓는다.
            if (code == "16083a" || code == "16083b")
            {
                GmwPlaceMilano("박물관에서 길을 잃다 (2A)");
            }
            // 박물관 탈출 3A — 도서관 미궁을 뒤집고, 가속 토큰 1개, 남은 함선 지휘 카드를 조우 덱에 섞는다.
            if ((code == "16084a" || code == "16084b") && !GmwLibraryFlipped)
            {
                Card maze = GmwEnvironment("16085a");
                if (maze != null)
                {
                    maze.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(maze);
                    foreach (PlayerState p in Players) p.Play.Remove(maze);
                }
                Card flipped = NewCard("16085b");
                flipped.Zone = Zone.Play;
                Play.Add(flipped);
                GmwLibraryFlipped = true;
                Say("도서관 미궁을 뒤집습니다 — 박물관 함선이 됩니다.");
                PlaceAccelerationTokenOnMain("도서관 미궁",
                    () => Say("메인 음모에 가속 토큰 1개."));
                GmwShuffleShipCommandBack();
            }
            // 네뷸라 2A — 회피 카운터 2개, 그 수만큼 덱·조우 덱 맨 위 2장 버리기.
            // 웨이브3 GMW 재검사 — 진행 시 MainScheme 코드는 B면(16092b)이라 A면만 보면
            //  공개 효과가 한 번도 실행되지 않았다. B면 코드도 받는다.
            if (code == "16092a" || code == "16092b")
            {
                Card ship = GmwEnvironment("16093");
                if (ship != null)
                {
                    ship.Counters += 2;
                    Say($"네뷸라의 함선: 회피 카운터 +2 (총 {ship.Counters})");
                    int n = ship.Counters;
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated) continue;
                        // v3.11 — 원작: 회피 카운터마다 **각 플레이어** 덱 위 2장(인원수로 나누지 않는다).
                        using (As(p)) DiscardTopCards(n * 2, "워프 드라이브 가동");
                    }
                    for (int i = 0; i < n * 2; i++)
                    {
                        Card c = TopEncounter();
                        if (c == null) break;
                        ToEncounterDiscard(c);
                    }
                }
            }
            // 로난 2A — 파워 스톤을 로난에게. (진행 시 코드는 B면 16107b — 위 네뷸라와 같은 이유.)
            if (code == "16107a" || code == "16107b")
            {
                Card stone = GmwPowerStoneCard();
                bool already = Villain != null && Villain.Attachments.Any(a => a.Def.Code == "16149");
                if (already)
                {
                    // 웨이브3 GMW 재검사 — 이미 로난에게 있으면 뒷면 부스트 1장(버리지 않는다).
                    MtsGiveFacedownBoost("\"내 것을 가지겠다\" (이미 파워 스톤 보유)");
                }
                else if (stone != null && Villain != null)
                {
                    if (stone.Host != null) stone.Host.Attachments.Remove(stone);
                    stone.Zone = Zone.Play;
                    stone.Host = Villain;
                    Villain.Attachments.Add(stone);
                    Say("파워 스톤이 고발자 로난에게 장착됩니다.");
                    RecalcIdentity();
                }
            }
            // 드랭 2A — 바둔 함선 충전.
            if (code == "16062a" || code == "16062b") GmwChargeUp("행성을 지켜라 (2A)");
        }

        /// <summary>파워 스톤 카드(빌런·아이덴티티·버린 더미 어디든).</summary>
        public Card GmwPowerStoneCard()
        {
            if (Villain != null)
            {
                Card a = Villain.Attachments.FirstOrDefault(x => x.Def.Code == "16149");
                if (a != null) return a;
            }
            foreach (PlayerState p in Players)
            {
                if (p.Identity == null) continue;
                Card a = p.Identity.Attachments.FirstOrDefault(x => x.Def.Code == "16149");
                if (a != null) return a;
            }
            return EncounterDeck.FirstOrDefault(x => x.Def.Code == "16149")
                ?? EncounterDiscard.FirstOrDefault(x => x.Def.Code == "16149")
                ?? SetAside.FirstOrDefault(x => x.Def.Code == "16149");
        }

        /// <summary>메인 음모 임계치에 도달했을 때의 시나리오별 예외.</summary>
        public bool GmwHandleMainSchemeThreshold()
        {
            if (!IsGmw || MainScheme == null) return false;
            string code = MainScheme.Def.Code;
            // v3.7 (3-2) — 사라진 밀라노(1B)·박물관에서 길을 잃다(2B): 마지막 위협을 제거하면 2A/3A 로 진행한다.
            //  (임계치까지 차면 패배 — lose 표시는 cards.json/scenarios 에 있다.)
            if ((code == "16082b" || code == "16083b") && Threat <= 0 && !GameEnded)
            {
                Say($"{MainScheme.Name}: 마지막 위협을 제거했습니다 — 다음 단계로 진행합니다.");
                AdvanceMainScheme();
                return true;
            }
            // 박물관 탈출 3B — 위협이 없으면 플레이어들이 승리.
            if (code == "16084b" && Threat <= 0)
            {
                Win("위대한 탈출 — 박물관을 벗어났습니다!");
                return true;
            }
            return false;
        }

        /// <summary>메인 음모에서 위협을 제거할 수 없는 경우(파워 스톤을 로난이 조종 중).</summary>
        public bool GmwBlocksMainSchemeThwart()
        {
            if (!IsGmw || MainScheme == null) return false;
            if (MainScheme.Def.Code == "16107b" && Villain != null &&
                Villain.Attachments.Any(a => a.Def.Code == "16149" && !IsTextBlanked(a)))   // 구간11 재검수 A — 본문 무효면 차단 없음
                return true;
            return false;
        }

        /// <summary>빌런 페이즈 1단계 뒤 — 바둔 함선 충전.</summary>
        public void GmwAfterVillainPhaseStepOne()
        {
            if (!IsGmw || GmwScenarioKey != "drang") return;
            // 웨이브3 재검사 — 메인 음모 1B/2B 의 강제 반응과 폭격(16067)의 강제 반응은
            //  별개라, 폭격이 있으면 1단계 뒤에 충전이 두 번 일어난다(전에는 한 번만).
            if (MainScheme != null && (MainScheme.Def.Code == "16061b" || MainScheme.Def.Code == "16062b"))
                GmwChargeUp("빌런 페이즈 1단계 (메인 음모)");
            if (!GameEnded && SideSchemes.Any(s => s.Def.Code == "16067"))
                GmwChargeUp("빌런 페이즈 1단계 (폭격)");
        }

        /// <summary>빌런 페이즈 시작 훅 — 네뷸라의 함선 · 박물관 함선.</summary>
        public void GmwVillainPhaseStart()
        {
            if (!IsGmw) return;
            // 구간15 정정 — 기법 쇄도 플래그는 빌런 페이즈 시작에 초기화한다.
            _gmwTechniqueSurgeUsed = false;
            _gmwCollectionUsedThisRound.Clear();
            if (GmwEnvironment("16093") != null) GmwNebulaShipTick();
            Card museumShip = GmwEnvironment("16085b");
            if (museumShip != null && !IsTextBlanked(museumShip)) // 구간15 재검수 — 본문 무효 검사
            {
                // 실물 본문은 간접 피해 2[per_hero]/3[per_hero] — 인당 2점/3점이므로
                //  총량은 (2 또는 3) × 플레이어 수다(2인 시 4점/6점). 그 총량을 플레이어 사이에 배분한다.
                Card milano = GmwMilano;
                var p = new ChoicePrompt
                {
                    Title = "박물관 함선",
                    Message = "플레이어들 사이에 간접 피해를 배분합니다.",
                    PreviewCode = "16085b",
                    Cancelable = false
                };
                bool canMilano = milano != null && !milano.Exhausted;
                p.Add($"밀라노를 소진 → 간접 피해 총 {2 * PlayerCount}점 배분 (인당 2점)", "milano", null, canMilano);
                p.Add($"간접 피해 총 {3 * PlayerCount}점 배분 (인당 3점)", "none");
                int pick = Choose(p);
                bool useMilano = pick == 0 && canMilano;
                int total = (useMilano ? 2 : 3) * PlayerCount;
                if (useMilano) milano.Exhausted = true;
                var living = LivingPlayersFromFirst();
                if (living.Count <= 1)
                {
                    if (living.Count == 1) using (As(living[0])) AssignDamage(total, "박물관 함선");
                }
                else
                {
                    var dp = new ChoicePrompt
                    {
                        Title = "박물관 함선",
                        Message = $"간접 피해 총 {total}점을 어떻게 배분할까요?",
                        PreviewCode = "16085b",
                        Cancelable = false
                    };
                    for (int first = total; first >= 0; first--)
                        dp.Add($"{living[0].Label} {first}점 · {living[1].Label} {total - first}점", first);
                    int dpick = Choose(dp);
                    int firstShare = dpick >= 0 && dpick < dp.Options.Count ? (int)dp.Options[dpick].Tag : total;
                    if (firstShare > 0 && !GameEnded) using (As(living[0])) AssignDamage(firstShare, "박물관 함선");
                    if (total - firstShare > 0 && !GameEnded && !living[1].Defeated)
                        using (As(living[1])) AssignDamage(total - firstShare, "박물관 함선");
                }
            }
        }

        /// <summary>라운드가 끝날 때 — 컬렉터 (B) 면을 뒤집고 체력을 되돌린다.</summary>
        public void GmwRoundEnd()
        {
            if (!IsGmw) return;
            // 무법 함선(16143) — 빌런 페이즈가 끝날 때 각 플레이어에게 피해 1.
            // v3.15.11 — 16143 은 데이터상 Environment 라 플레이 영역에 놓인다(전에는 SideSchemes 만 뒤져 한 번도 발동하지 않았다).
            if (GmwFindInPlay("16143") != null)
            {
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p.Defeated || GameEnded) continue;
                    using (As(p)) DealDamage(Identity, 1, false, "무법 함선");
                }
            }
            if (Villain == null) return;
            if (Villain.Def.Code == "16080b" || Villain.Def.Code == "16081b")
            {
                GmwFlipCollectorBack();
            }
        }

        // ══════════════════════════════════════════════════════ 캐릭터 능력 (영웅 특별 행동)

        /// <summary>그루트 '급성장' — 라운드당 1회, 성장 카운터 2개.</summary>
        public bool GmwGrootGrowthSpurt()
        {
            // 구간14 결정 — 일상 면 능력이라 일상 형태에서만 사용한다(현행 유지).
            if (Form != Form.AlterEgo) { Say("급성장은 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("16001b", "growth-spurt"), Identity, Active)) { Say("급성장은 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("16001b", "growth-spurt"), Identity, Active);
            HeroAbilityUsed = true;
            Say("급성장: 성장 카운터 2개를 놓습니다.");
            GmwAddGrowth(2, "급성장");
            Ui.Refresh();
            return true;
        }

        /// <summary>로켓 '만지작거리기' — 라운드당 1회, 기술 업그레이드 1장을 버리고 2장 드로우.</summary>
        public bool GmwRocketTinker()
        {
            if (Form != Form.AlterEgo) { Say("만지작거리기는 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). 차감은 버릴 카드 확정 뒤(옛 플래그 자리)에서 한다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("16029b", "tinkering"), Identity, Active)) { Say("만지작거리기는 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            var techs = Play.Where(c => c.Def.Kind == CardType.Upgrade && !c.Def.Permanent && HasTrait(c, "Tech")).ToList(); // 영속 제외
            if (techs.Count == 0) { Say("버릴 [[기술]] 업그레이드가 없습니다."); Ui.Sound(SoundKind.Bad); return true; }
            Card drop = PickCharacter("버릴 [[기술]] 업그레이드", techs);
            if (drop == null) return true;
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("16029b", "tinkering"), Identity, Active);
            HeroAbilityUsed = true;
            DiscardFromPlay(drop, "만지작거리기");
            Say($"만지작거리기: {Josa.Eul(drop.Name)} 버리고 카드 2장을 뽑습니다.");
            DrawToHand(2);
            Ui.Refresh();
            return true;
        }

        /// <summary>그루트 히어로 형태 기본 공격 난입 — 덩굴 가시(+2).</summary>
        public void GmwOfferBasicAttackUpgrade()
        {
            // 구간14 판단 — 복수 사본은 각각 사용할 수 있다(취소하면 그만 묻는다).
            while (Form == Form.Hero && GmwGrowth > 0)
            {
            Card spike = Play.FirstOrDefault(c => c.Def.Code == "16011" && !c.Exhausted && !IsTextBlanked(c));
            if (spike == null) break;
            {
                var p = new ChoicePrompt
                {
                    Title = "덩굴 가시",
                    Message = $"성장 카운터 1개를 제거하고 덩굴 가시를 소진 → 이 공격에 공격 +2.",
                    PreviewCode = "16011",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 공격 +2", spike);
                if (Choose(p) != 0) break;
                if (!spike.Exhausted && GmwGrowth > 0)
                {
                    GmwRemoveGrowth(1, "덩굴 가시");
                    spike.Exhausted = true;
                    AttackBoost += 2;
                    Say("덩굴 가시: 이번 공격에 공격 +2");
                }
            }
            }
            // 구간15 재검수 — 핸드 캐논 사본마다 따로 제시한다(제한은 사본 수 제한일 뿐).
            while (Form == Form.Hero)
            {
            Card cannon = Play.FirstOrDefault(c => c.Def.Code == "16046" && !c.Exhausted && c.Counters > 0 && !IsTextBlanked(c));
            if (cannon == null) break;
            {
                var p = new ChoicePrompt
                {
                    Title = "핸드 캐논",
                    Message = $"충전 카운터 1개를 제거하고 핸드 캐논을 소진 → 이 공격에 공격 +2, 압살.",
                    PreviewCode = "16046",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 공격 +2 · 압살", cannon);
                if (Choose(p) != 0) break;
                if (!cannon.Exhausted && cannon.Counters > 0)
                {
                    cannon.Counters--;
                    cannon.Exhausted = true;
                    AttackBoost += 2;
                    AttackBoostOverkill = true;
                    Say($"핸드 캐논: 공격 +2 · 압살 (남은 충전 {cannon.Counters})");
                    // 구간15 E5 — Uses: 마지막 카운터를 제거하면 버린다.
                    if (cannon.Counters <= 0) DiscardFromPlay(cannon, "핸드 캐논 충전 소진");
                }
            }
            }
        }

        /// <summary>그루트 히어로 형태 기본 저지 난입 — 휘감는 덩굴(+2).</summary>
        public void GmwOfferBasicThwartUpgrade()
        {
            // 구간14 판단 — 복수 사본은 각각 사용할 수 있다(취소하면 그만 묻는다).
            while (Form == Form.Hero && GmwGrowth > 0)
            {
                Card vine = Play.FirstOrDefault(c => c.Def.Code == "16008" && !c.Exhausted && !IsTextBlanked(c));
                if (vine == null) return;
                var p = new ChoicePrompt
                {
                    Title = "휘감는 덩굴",
                    Message = "성장 카운터 1개를 제거하고 휘감는 덩굴을 소진 → 이번 저지에 저지 +2.",
                    PreviewCode = "16008",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 저지 +2", vine);
                if (Choose(p) != 0) return;
                if (vine.Exhausted || GmwGrowth <= 0) return;
                GmwRemoveGrowth(1, "휘감는 덩굴");
                vine.Exhausted = true;
                Identity.TempThw += 2;
                GmwTempThwUsed += 2;   // 복수 사본분까지 원복되게 누적
                Say("휘감는 덩굴: 이번 저지에 저지 +2");
            }
        }

        /// <summary>기본 능력을 쓴 뒤 — 채찍 덩굴(성장 2 → 준비).</summary>
        public void GmwAfterBasicPower()
        {
            // 구간14 판단 — 복수 사본은 각각 사용할 수 있다(취소하면 그만 묻는다).
            //   준비는 TryReady 경유(준비 금지·대체 적용).
            while (!GameEnded && Form == Form.Hero && GmwGrowth >= 2)
            {
                Card whip = Play.FirstOrDefault(c => c.Def.Code == "16009" && !c.Exhausted && !IsTextBlanked(c));
                if (whip == null) return;
                var p = new ChoicePrompt
                {
                    Title = "채찍 덩굴",
                    Message = "성장 카운터 2개를 제거하고 채찍 덩굴을 소진 → 그루트를 준비시킵니다.",
                    PreviewCode = "16009",
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 준비", whip);
                if (Choose(p) != 0) return;
                if (whip.Exhausted || GmwGrowth < 2) return;
                GmwRemoveGrowth(2, "채찍 덩굴");
                whip.Exhausted = true;
                TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
                Say("채찍 덩굴: 그루트가 준비됩니다.");
                Ui.Animate(AnimKind.Banner, null, "준비!");
            }
        }

        /// <summary>웨이브3 확인 필요 5 — 반항(16153)은 방어력 보정이 아니라 원문대로
        /// "아이덴티티가 공격으로 피해를 받으려 할 때 피해 2 방지 + 카드 1장"이다.
        /// "an identity"라 전 플레이어 손패에서 쓸 수 있고, 직접 AttackPlayer로 들어오는
        /// 공격 피해 경로(OfferAttackInterrupts)에서도 제시된다.</summary>
        public void GmwAddInDefianceOffer(List<ReactionOffer> offers, int[] box)
        {
            offers.Add(new ReactionOffer
            {
                Name = "반항",
                Label = "피해 2 방지 · 카드 1장",
                Detail = "반항 (손패)",
                Code = "16153",
                Title = "반항",
                MessageOf = () =>
                {
                    Card ev = FindInterruptHandCard("16153", true, out PlayerState owner);
                    string who = ev != null && owner != null && owner != Active ? $" ({owner.Label}의 반항)" : "";
                    return $"피해 {box[0]}점 중 2점을 방지하고 카드 1장을 뽑을까요?{who}";
                },
                Available = () => !GameEnded && box[0] > 0 &&
                    FindInterruptHandCard("16153", true, out _) != null,
                Use = () =>
                {
                    Card ev = FindInterruptHandCard("16153", true, out PlayerState owner);
                    if (ev == null) return false;
                    using (As(owner))
                    {
                        if (!PayThenDiscard(ev, "반항", ComputeCost(ev.Def))) return false;
                        DrawToHand(1);
                    }
                    box[0] = Math.Max(0, box[0] - 2);
                    Say($"반항: 피해 2 방지 (남은 {box[0]}) · 카드 1장");
                    return true;
                }
            });
        }

        /// <summary>웨이브3 확인 필요 5 — 장갑판(16162)은 "아이덴티티가 피해를 받으려 할 때"라
        /// 공격·간접·직접 피해를 가리지 않고, 다른 플레이어 아이덴티티 피해에도 쓸 수 있다.
        /// 이중 제시를 막기 위해 DealDamage 공용 경로에서만 묻는다(강인함 판정 뒤).
        /// 밀라노 보너스는 장갑판 조종자가 밀라노를 조종할 때만.</summary>
        public int GmwOfferArmorPlating(Card target, int amount)
        {
            if (GameEnded || amount <= 0 || target == null) return amount;
            if (!Players.Any(pl => pl != null && !pl.Defeated && pl.Identity == target)) return amount;
            foreach (PlayerState owner in InterruptOwnersInOrder().ToList())
            {
                if (amount <= 0 || GameEnded) break;
                if (owner.Form != Form.Hero) continue;
                Card plate = owner.Play.FirstOrDefault(c => c.Def.Code == "16162" && !c.Exhausted && !IsTextBlanked(c));
                if (plate == null) continue;
                Card milano = GmwMilano;
                int n = milano != null ? 2 : 1; // 구간16 재검수 — 밀라노 조종권 공유 결정대로 소유자와 무관
                var p = new ChoicePrompt
                {
                    Title = "장갑판",
                    Message = $"{Josa.Iga(target.Name)} 피해 {amount}점을 받으려 합니다. 장갑판을 소진해 {n}점을 방지할까요?",
                    PreviewCode = "16162",
                    CancelLabel = "넘어간다"
                };
                p.Add($"장갑판 — 피해 {n} 방지");
                p.Add("넘어간다");
                if (Choose(p) != 0) continue;
                plate.Exhausted = true;
                amount = Math.Max(0, amount - n);
                Say($"장갑판: 피해 {n} 방지 (남은 {amount})");
            }
            return amount;
        }

        /// <summary>공격 피해를 받으려 할 때 — 부스터 부츠(16052) · 반항(16153).
        /// 장갑판(16162)은 DealDamage 공용 경로(GmwOfferArmorPlating)에서만 묻는다.</summary>
        public List<ReactionOffer> GmwDamagePreventionOffers(int[] box, Card attacker = null, bool heroTarget = true)
        {
            var offers = new List<ReactionOffer>();
            offers.Add(new ReactionOffer
            {
                Name = "부스터 부츠",
                Label = "피해 1 방지",
                Detail = "부스터 부츠 (필드)",
                Code = "16052",
                Title = "부스터 부츠",
                MessageOf = () => $"부스터 부츠를 소진하고 덱 맨 위 카드를 버려 피해 1을 방지할까요? (피해 {box[0]} → {Math.Max(0, box[0] - 1)})",
                // 구간15 E8 — "공격으로 인한 피해"만 (attacker==null인 비공격 효과 피해 제외).
                Available = () => !GameEnded && attacker != null && heroTarget && Form == Form.Hero && box[0] > 0 && Play.Any(c => c.Def.Code == "16052" && !c.Exhausted && !IsTextBlanked(c)),
                Use = () =>
                {
                    Card boots = Play.FirstOrDefault(c => c.Def.Code == "16052" && !c.Exhausted && !IsTextBlanked(c));
                    if (boots == null) return false;
                    boots.Exhausted = true;
                    DiscardTopCard("부스터 부츠");
                    box[0] = Math.Max(0, box[0] - 1);
                    Say($"부스터 부츠: 피해 1 방지 (남은 {box[0]})");
                    return true;
                }
            });
            if (attacker != null && heroTarget) GmwAddInDefianceOffer(offers, box);   // 반항(16153)도 공격 피해·아이덴티티 대상만(구간15 재검수)
            return offers;
        }

        /// <summary>방어 난입 — 덩굴 방패(16010) · 필사의 방어(16013).</summary>
        public void GmwAddDefenseOffers(List<ReactionOffer> offers, int[] box)
        {
            // 반항(16153)은 방어력 보정이 아니라 피해 방지라 여기서 제시하지 않는다(확인 필요 5).
            offers.Add(new ReactionOffer
            {
                Name = "덩굴 방패",
                Label = "방어력 +3 (성장 1)",
                Detail = "덩굴 방패 (플레이 영역)",
                Code = "16010",
                Title = "덩굴 방패",
                MessageOf = () => $"성장 카운터 1개를 제거하고 소진 → 방어력 +3 (방어력 {box[0]} → {box[0] + 3})",
                // 구간14 판단 — 본문 무효 검사(다른 덩굴과 통일). 복수 사본은
                //   소진된 사본이 빠지므로 난입 창이 다시 뜰 때 다음 사본이 제시된다.
                Available = () => !GameEnded && Form == Form.Hero && Play.Any(c => c.Def.Code == "16010" && !c.Exhausted && !IsTextBlanked(c)) && GmwGrowth > 0,
                Use = () =>
                {
                    Card shield = Play.FirstOrDefault(c => c.Def.Code == "16010" && !c.Exhausted && !IsTextBlanked(c));
                    if (shield == null || GmwGrowth <= 0) return false;
                    GmwRemoveGrowth(1, "덩굴 방패");
                    shield.Exhausted = true;
                    // 큰 변경 — 간접 전환 시 소진·성장 카운터 복원.
                    Card grootId = GmwGrootPlayer != null ? GmwGrootPlayer.Identity : null;
                    RecordDefenseRestore("덩굴 방패", () =>
                    {
                        shield.Exhausted = false;
                        if (grootId != null && grootId.Counters < 10) grootId.Counters++;
                    });
                    box[0] += 3;
                    Say($"덩굴 방패: 방어력 +3 (총 {box[0]})");
                    return true;
                }
            });
            offers.Add(new ReactionOffer
            {
                Name = "필사의 방어",
                Label = "방어력 +2 (피해 0이면 준비)",
                Detail = "필사의 방어 (손패)",
                Code = "16013",
                Title = "필사의 방어",
                MessageOf = () => $"방어력 +2를 얻을까요? (방어력 {box[0]} → {box[0] + 2})",
                Available = () =>
                {
                    if (GameEnded) return false;
                    Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "16013");
                    return ev != null && CanAfford(ComputeCost(ev.Def));
                },
                Use = () =>
                {
                    Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "16013");
                    if (ev == null) return false;
                    int cost = ComputeCost(ev.Def);
                    if (!PayThenDiscard(ev, "필사의 방어", cost)) return false;
                    DesperateDefenseUsed = true;
                    box[0] += 2;
                    Say($"필사의 방어: 방어력 +2 (총 {box[0]})");
                    return true;
                }
            });
        }

        // ══════════════════════════════════════════════════════ v3.15.11 — ★부스트 · 순찰 · 행동 훅

        /// <summary>
        /// v3.15.11 — GMW ★부스트 효과 디스패처.
        /// `VillainPhase.ResolveBoostEffects` 가 `gmw` 갈래를 부르지 않아 이 팩의 ★부스트 30장이
        /// 아이콘만 더하고 문장은 실행되지 않았다. 카드 등록 시스템(`CardTrigger.Boost`)으로 배선한다.
        /// </summary>
        public bool ResolveGmwBoost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return false;
            return Cards.CardSystem.TryBoost(this, boost, attackDealtDamage, "gmw");
        }

        /// <summary>
        /// v3.15.11 — 순찰: 이 활성 플레이어와 교전 중인 순찰 하수인이 있으면 메인 음모를 저지할 수 없다.
        /// 인쇄 키워드를 팩 구분 없이 본다(GMW·SM 전용 판정에 갇혀 있던 것을 한 곳으로 모았다).
        /// </summary>
        public bool PatrolBlocksMainAgainstActive()
        {
            return Minions.Any(m => m != null && m.Def != null && m.EngagedWith == Active &&
                ((m.Def.PatrolKeyword && !IsTextBlanked(m)) || W5FGrantPatrol(m) || W66IceTeroidInPlay || W112HasPatrol(m) || W113MinionHasPatrol(m) ||   // Wave 11 — 퍼플맨 III [[조종]] 순찰 · 구간 C 호위 차량/경찰 저지선 순찰
                 m.Attachments.Any(a => a.Def != null && a.Def.Code == "32044" && !IsTextBlanked(a)) ||   // 게이트키퍼(본문 무효면 순찰 없음)
                 (m.Def.Code == "27123" && SmSymbioteEnvironments().Count > 0)));
        }

        /// <summary>
        /// v3.15.11 — 계획이 있어(16030): 기본 저지를 한 뒤의 반응.
        /// 인쇄대로 '기본 저지 직후'에만 열린다(손에서 아무 때나 낼 수 있던 것을 막는다).
        /// </summary>
        public void GmwOfferPlanInPlace(bool usedThw = true)
        {
            // 구간14 판단 — "(using your THW)": 돌격 음모 등 ATK로 대신 저지한
            //   기본 저지에는 열리지 않는다. +1 THW는 단계 한정 보정(W5FAddPhaseTemp)
            //   이고 HeroThw는 히어로 형태에서만 쓰이므로 형태 조건도 함께 지켜진다.
            if (GameEnded || Form != Form.Hero || !usedThw) return;
            Card ev = Hand.FirstOrDefault(c => c.Def.Code == "16030");
            if (ev == null) return;
            PlayerState rocket = GmwRocketPlayer;
            if (rocket == null || rocket != Active) return;
            var p = new ChoicePrompt
            {
                Title = "계획이 있어",
                Message = "기본 저지를 했습니다. 카드를 내어 로켓을 준비시키고 이번 페이즈 저지 +1을 받을까요?",
                PreviewCode = "16030",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 로켓 준비 · 저지 +1", ev, ev.Name + " (손패)");
            if (Choose(p) != 0) return;
            if (!Hand.Contains(ev)) return;
            int cost = ComputeCost(ev.Def);
            if (!PayThenDiscard(ev, "계획이 있어", cost)) return;
            if (rocket != null && rocket.Identity != null) TryReady(rocket.Identity, "계획이 있어");   // 구간12 — 11016 등 준비 대체·금지 적용
            if (rocket != null && rocket.Identity != null) W5FAddPhaseTemp(rocket.Identity, 0, 1);   // 구간5B — 이번 페이즈
            Say("계획이 있어: 로켓을 준비시키고 이번 페이즈 저지 +1");
            Ui.Refresh();
        }

        /// <summary>
        /// v3.15.11 — 인양(16033): 이 카드를 자원으로 소비한 뒤, 버린 더미의 [[기술]] 업그레이드 1장을 덱 맨 위로.
        /// </summary>
        public void GmwAfterResourceSpent16033()
        {
            if (GameEnded) return;
            var cands = Active.Discard.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade && HasTrait(c, "Tech")).ToList();
            if (cands.Count == 0) { Say("인양: 버린 더미에 [[기술]] 업그레이드가 없습니다."); return; }
            // 구간14 근사 — 선택 반응(Response)이라 사용 여부를 먼저 묻는다.
            var p = new ChoicePrompt
            {
                Title = "인양",
                Message = "버린 더미의 [[기술]] 업그레이드 1장을 덱 맨 위에 놓을까요?",
                PreviewCode = "16033",
                CancelLabel = "사용하지 않는다"
            };
            p.Add("사용한다");
            if (Choose(p) != 0) return;
            Card pick = cands.Count == 1 ? cands[0] : PickCharacter("인양 — [[기술]] 업그레이드", cands);
            if (pick == null) return;
            Active.Discard.Remove(pick);
            ResetCard(pick);
            pick.Zone = Zone.Deck;
            Active.Deck.Insert(0, pick);
            Say($"인양: {Josa.QEul(pick.Name)} 덱 맨 위에 놓습니다.");
        }

        /// <summary>
        /// 재장전(16031) — "Ready each [[tech]] upgrade you control".
        /// 구간14 재검수 잔여 — Play 목록만이 아니라 장착된(아이덴티티·동료·
        /// 다른 플레이어 캐릭터 장착 포함) 조종 기술 업그레이드 전부.
        /// 본문이 무효인 카드는 [[기술]] 특성을 잃은 것으로 보아 제외하고,
        /// 준비는 TryReady 공용 경로(준비 차단·추가 비용)를 거친다.
        /// </summary>
        public void GmwReadyTechUpgrades(PlayerState controller = null)
        {
            controller = controller ?? Active;
            int n = 0;
            foreach (Card c in ControlledUpgradesInPlay(controller)
                .Where(x => x.Exhausted && HasTrait(x, "Tech") && !IsTextBlanked(x)).ToList())
            {
                if (TryReady(c, "재장전", controller) && !c.Exhausted) n++;
            }
            Say($"기술 업그레이드 {n}장을 준비시킵니다.");
        }
    }
}
