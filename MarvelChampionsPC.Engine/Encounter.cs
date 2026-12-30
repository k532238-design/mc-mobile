using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    public sealed partial class Game
    {
        private bool _noEncounterNotified;

        /// <summary>
        /// 지금 효과를 해결 중인 조우/부스트 카드 — UI 가 선택 창이 뜨는 동안에도
        /// 필드(작은 카드)에 남겨 보여 준다(v1.8.9, TODO-4). 효과가 다 끝나면 비운다.
        /// </summary>
        private readonly List<Card> _focusStack = new List<Card>();
        public Card FocusCard { get { return _focusStack.Count > 0 ? _focusStack[_focusStack.Count - 1] : null; } }
        public IReadOnlyList<Card> FocusCards { get { return _focusStack; } }

        public void PushFocus(Card c) { if (c != null) _focusStack.Add(c); }
        public void PopFocus(Card c)
        {
            if (_focusStack.Count == 0) return;
            if (c == null) { _focusStack.RemoveAt(_focusStack.Count - 1); return; }
            int i = _focusStack.LastIndexOf(c);
            if (i >= 0) _focusStack.RemoveAt(i);
        }
        public void ClearFocus() { _focusStack.Clear(); }

        // ── 조우 카드 공개 멘트 (2026-12-17) ─────────────────────────────
        // 조우 단계(DealEncounterCards) 동안 플레이어별로 "몇 번째/총 몇 장"과
        // 추가 사유(수렁/쇄도)를 추적해 공개 창 제목에 붙인다.
        //   예) 기존 뒷면 1장 + 기본 1장 + 수렁 1장 → (1/3), (2/3), (3/3) - 수렁
        //   쇄도로 뒷면 카드가 새로 들어오면 전체 장수가 늘어난다 → (4/4) - 쇄도!
        // 조우 단계 밖의 공개(카드 효과 등)는 세션이 없어 순번을 붙이지 않는다.
        private int _encRevealSessionDepth;
        private readonly Dictionary<PlayerState, int> _encRevealShown = new Dictionary<PlayerState, int>();
        private readonly Dictionary<PlayerState, int> _encRevealPlanned = new Dictionary<PlayerState, int>();
        /// <summary>세션 시작 때 잡은 기본+수렁 몫 — 실제 배분 몫과 달라지면 차이를 맞춘다.</summary>
        private readonly Dictionary<PlayerState, int> _encRevealInitialShare = new Dictionary<PlayerState, int>();
        /// <summary>뒷면 조우 카드가 어떤 사유로 들어왔는가(카드 인스턴스 기준). 쇄도만 기록한다.</summary>
        private readonly Dictionary<Card, string> _encRevealCardReasons = new Dictionary<Card, string>();
        /// <summary>바로 다음 공개에 붙일 사유(기본/수렁 배분처럼 카드를 미리 모르는 경우).</summary>
        private string _pendingRevealReason;

        /// <summary>
        /// 조우 단계 시작 — 기존 뒷면 카드 + 기본 1장 + 수렁 몫을 플레이어별 전체 장수로 잡는다.
        /// 실제 배분에서 장수가 달라지면(수렁 변화·정찰 방지·덱 부족) Adjust로 맞춘다.
        /// </summary>
        public void BeginEncounterRevealSession()
        {
            if (_encRevealSessionDepth++ > 0) return;
            _encRevealShown.Clear();
            _encRevealPlanned.Clear();
            _encRevealInitialShare.Clear();
            int hazard = HazardTotal();
            List<PlayerState> order = LivingPlayersFromFirst();
            if (order.Count == 0) return;
            if (PlayerCount <= 1)
            {
                PlayerState p = order[0];
                _encRevealInitialShare[p] = 1 + hazard;
                _encRevealPlanned[p] = p.FacedownEncounters.Count + 1 + hazard;
                return;
            }
            foreach (PlayerState p in order)
            {
                _encRevealInitialShare[p] = 1;
                _encRevealPlanned[p] = p.FacedownEncounters.Count + 1;
            }
            // 구간11 재검수 C — 분리 중 수렁 몫은 시간대별로 나눈다(HazardShares).
            var hazardShares = HazardShares(order);
            foreach (PlayerState p in order)
            {
                _encRevealInitialShare[p] += hazardShares[p];
                _encRevealPlanned[p] += hazardShares[p];
            }
        }

        public void EndEncounterRevealSession()
        {
            if (_encRevealSessionDepth <= 0) return;
            if (--_encRevealSessionDepth > 0) return;
            _encRevealShown.Clear();
            _encRevealPlanned.Clear();
            _encRevealInitialShare.Clear();
            _pendingRevealReason = null;
            EncounterRevealIndex = 0;
            EncounterRevealTotal = 0;
        }

        /// <summary>배분 장수가 처음 잡은 전체 장수와 달라졌을 때 맞춘다.</summary>
        public void AdjustEncounterRevealPlanned(PlayerState p, int delta)
        {
            if (_encRevealSessionDepth <= 0 || p == null || delta == 0) return;
            int cur;
            _encRevealPlanned.TryGetValue(p, out cur);
            _encRevealPlanned[p] = Math.Max(0, cur + delta);
        }

        /// <summary>
        /// 실제 배분 몫(기본+수렁)이 세션 시작 때 잡은 몫과 달라졌으면 전체 장수를 맞춘다.
        /// 기존 뒷면 공개 도중에 수렁 수가 바뀌는 경우를 위한 것이다.
        /// </summary>
        public void SyncEncounterRevealShare(PlayerState p, int share)
        {
            if (_encRevealSessionDepth <= 0 || p == null) return;
            int initial;
            _encRevealInitialShare.TryGetValue(p, out initial);
            AdjustEncounterRevealPlanned(p, share - initial);
            _encRevealInitialShare[p] = share;
        }

        /// <summary>
        /// 뒷면 조우 카드를 받았다 — 사유를 기록하고, 조우 단계 중이면 전체 장수를 늘린다.
        /// 쇄도로 받은 카드만 "- 쇄도!"로 표시하고, 그 밖의 뒷면 카드는 사유 없이 센다.
        /// </summary>
        public void NoteFacedownEncounterGiven(PlayerState p, Card c, string reason)
        {
            if (c != null && reason != null && reason.Contains("쇄도"))
                _encRevealCardReasons[c] = "쇄도!";
            if (_encRevealSessionDepth > 0 && p != null)
                AdjustEncounterRevealPlanned(p, 1);
        }

        /// <summary>바로 다음 조우 공개에 붙일 사유를 지정한다(수렁 배분 등).</summary>
        public void SetPendingRevealReason(string reason) { _pendingRevealReason = reason; }

        /// <summary>이번 공개의 사유를 꺼낸다 — 뒷면 줄 카드는 받은 사유, 그 외는 지정된 사유.</summary>
        private string ConsumeRevealReason(Card c, string label)
        {
            string reason = _pendingRevealReason;
            _pendingRevealReason = null;
            if (c != null && label != null && label.Contains("뒷면 조우"))
            {
                string recorded;
                if (_encRevealCardReasons.TryGetValue(c, out recorded))
                {
                    _encRevealCardReasons.Remove(c);
                    if (string.IsNullOrEmpty(reason)) reason = recorded;
                }
            }
            return reason ?? "";
        }

        /// <summary>
        /// 공개 창에 붙일 순번/전체 장수를 계산한다. 세션 밖이면 0/0(표시 없음).
        /// 전체 장수는 계획 장수와 "지금까지 공개 + 남은 뒷면 줄" 중 큰 쪽이라,
        /// 계획에 없던 뒷면 카드가 직접 들어와도 (4/3)처럼 거꾸로 되지 않는다.
        /// </summary>
        private void NextEncounterRevealCaption(out int index, out int total)
        {
            index = 0;
            total = 0;
            if (_encRevealSessionDepth <= 0 || Active == null) return;
            int shown;
            _encRevealShown.TryGetValue(Active, out shown);
            shown++;
            _encRevealShown[Active] = shown;
            int planned;
            _encRevealPlanned.TryGetValue(Active, out planned);
            total = Math.Max(planned, shown + Active.FacedownEncounters.Count);
            index = shown;
            EncounterRevealIndex = index;
            EncounterRevealTotal = total;
        }

        /// <summary>
        /// v3.15.16 — 공개 과정 반응 대기(RRG v1.8 p.38 REVEAL, 항목 5).
        /// 이 파일의 반응 지점 중 RunReactions/ResolveTriggerQueue를 거치지 않고 직접
        /// Choose()로 묻는 것들(예비 동작·위도우의 이빨·매복·덤벼라!·호크아이·신속)은
        /// 여기서 공용 TriggerQueue(_pendingRevealResponses)로 넘긴다.
        /// · 공개 중이면 ability를 대기 큐에 담고 true를 돌린다(호출부는 즉시 해결하지 않는다).
        ///   ResolveTriggerQueue가 Response 등급(41·42)을 대기 큐로 넘기는 것을 재사용하므로
        ///   새 큐를 만들지 않는다. 취소·난입은 Interrupt 등급이라 이 경로를 타지 않고
        ///   공개 도중에 그대로 해결된다(블랙 위도우·내 뒤로! 등).
        /// · 공개 밖이면 false를 돌린다(호출부가 바로 해결한다 — 놓기·직접 호출 경로).
        /// </summary>
        private bool TryDeferRevealResponse(TriggeredAbility ability)
        {
            if (ability == null || !IsRevealing) return false;
            var q = new TriggerQueue();
            q.Enqueue(ability);
            ResolveTriggerQueue(q);
            return true;
        }

        /// <summary>
        /// v3.15.17 — CardSystem 핸들러용 공개 반응 연기(G, RRG v1.8 p.38 REVEAL).
        /// 공개 중이면 resolve 전체를 대기 큐에 담고 true를 돌린다(호출부는 즉시 해결하지 않는다).
        /// 공개 밖이면 false를 돌린다(호출부가 바로 해결한다).
        /// · forced=true: "강제 반응" — 대기 큐 안에서 선택 반응보다 먼저 해결된다(RRG p.5 4a).
        /// · 취소·난입류(Interrupt 등급)는 이 overload로 만들지 않는다 — 그런 능력은 공개 도중
        ///   그대로 해결해야 하므로 핸들러에서 직접 Choose()한다(블랙 위도우·내 뒤로! 등).
        /// </summary>
        public bool TryDeferRevealResponse(string name, string trigger, Func<bool> resolve, bool forced = false)
        {
            if (resolve == null) return false;
            TriggeredAbility ability = forced
                ? TriggeredAbility.ForcedResponse(name, trigger, resolve)
                : TriggeredAbility.OptionalResponse(name, trigger, resolve);
            return TryDeferRevealResponse(ability);
        }

        /// <summary>
        /// 정리 3단계 항목8 — 동료 진입 반응 공용 연기 큐(RRG v1.8 p.38 REVEAL).
        /// 공개 과정 중에 격발된 진입 반응(Response/Forced Response)은 공개 1~4단계가
        /// 끝난 뒤 해결한다. 핸들러마다 TryDeferRevealResponse를 따로 부르던 것을
        /// CardSystem 디스패치 한곳으로 일반화하면서, 연기 시점의 진입 맥락
        /// (손패 플레이 여부·플레이한 플레이어·결제·활성 플레이어)을 함께 붙잡아
        /// 플러시 때 복원한다 — 종전 개별 연기에서는 플래그가 이미 복원된 뒤라
        /// "손에서 플레이한 뒤" 판정이나 결제 자원 판정이 어긋날 수 있었다.
        /// 공개 밖이면 false를 돌리고 호출부가 바로 해결한다.
        /// </summary>
        public bool DeferAllyEnterReaction(Card ally, Func<bool> resolve, bool forced = false, string name = null)
        {
            if (ally == null || resolve == null || !IsRevealing) return false;
            bool byPlay = AllyEnteringByPlay;
            bool fromHand = AllyEnteringFromHand;
            PlayerState playedBy = AllyEnteringPlayedBy;
            PlayerState active = Active;
            PaymentResult pay = active != null ? active.PlayingPayment : null;
            return TryDeferRevealResponse(name ?? ally.Name, "동료가 들어온 뒤", () =>
            {
                bool prevByPlay = AllyEnteringByPlay;
                bool prevFromHand = AllyEnteringFromHand;
                PlayerState prevPlayedBy = AllyEnteringPlayedBy;
                AllyEnteringByPlay = byPlay;
                AllyEnteringFromHand = fromHand;
                AllyEnteringPlayedBy = playedBy;
                try
                {
                    using (As(active))
                    {
                        PaymentResult prevPay = active != null ? active.PlayingPayment : null;
                        if (active != null) active.PlayingPayment = pay;
                        try
                        {
                            using (EffectScope(ally)) return resolve();
                        }
                        finally { if (active != null) active.PlayingPayment = prevPay; }
                    }
                }
                finally
                {
                    AllyEnteringByPlay = prevByPlay;
                    AllyEnteringFromHand = prevFromHand;
                    AllyEnteringPlayedBy = prevPlayedBy;
                }
            }, forced);
        }

        /// <summary>
        /// 큰 변경 2(2026-12-25) — 동료 진입에 반응하는 "다른 카드" 후크
        /// (유토피아·데인저 룸·노웨어·스파이더우먼·미끄러운 지면 등)의 공개
        /// 연기. 정리 3단계 항목8은 진입한 동료 자신의 반응(115코드)만 큐에
        /// 넣고 이 후크들은 공개 중 즉시 해결됐다. 이제 같은 큐(진입 맥락
        /// 캡처 포함)에 넣어 공개 1~4단계 뒤에 해결한다. 진입 상태
        /// (소진 상태로 들어옴·강인함)는 반응이 아니라 여기서 다루지 않는다.
        /// 공개 밖이면 바로 실행한다.
        /// </summary>
        public void DeferOtherAllyEnterReaction(string name, Card ally, bool forced, Action resolve)
        {
            if (ally == null || resolve == null) return;
            if (!DeferAllyEnterReaction(ally, () => { resolve(); return true; }, forced, name))
                resolve();
        }

        /// <summary>
        /// 정리 3단계 항목8 — 이 동료의 진입 능력이 공개 과정 뒤로 미뤄야 하는
        /// 반응인가. 본문(textEn)의 "(Forced/Hero) Response: After ~ enters play /
        /// After you play ~"만 연기한다. 진입 상태(강인함·카운터로 들어옴),
        /// 난입(Interrupt: When ~ enters play), 정적 수치 재계산, 다른 격발
        /// (하수인이 들어온 뒤 등)의 핸들러는 지금 해결해야 하므로 연기하지 않는다.
        /// forced는 강제 반응 여부(대기 큐에서 선택 반응보다 먼저 해결).
        /// </summary>
        public static bool AllyEnterReactionDefers(CardDef def, out bool forced)
        {
            forced = false;
            if (def == null || string.IsNullOrEmpty(def.TextEn)) return false;
            var m = System.Text.RegularExpressions.Regex.Match(def.TextEn,
                @"(Forced Response|Hero Response|Response):?\s*(</b>)?\s*:?\s*After (you play|.{0,80}?enters? play)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase |
                System.Text.RegularExpressions.RegexOptions.Singleline);
            if (!m.Success) return false;
            string subject = m.Groups[3].Value;
            // "After a minion enters play"류는 자기 진입 반응이 아니라 진입 상태
            // 핸들러(호크아이·아이스맨 카운터)라 연기하면 카운터가 늦게 붙는다.
            if (subject.StartsWith("a ", StringComparison.OrdinalIgnoreCase) ||
                subject.StartsWith("an ", StringComparison.OrdinalIgnoreCase)) return false;
            forced = m.Groups[1].Value.StartsWith("Forced", StringComparison.OrdinalIgnoreCase);
            return true;
        }

        public void RevealEncounterCard(string label)
        {
            RevealEncounterCard(label, null);
        }

        /// <summary>
        /// v2.0 Phase 2 — 조우 카드를 특정 플레이어 앞에서 공개한다(3.5).
        /// target 이 null 이면 Active(1인 경로는 예전과 같다).
        /// target 이 있으면 그 플레이어를 Active 로 두고 해결하므로, 카드 본문의 "you" 가 그 플레이어가 된다.
        /// </summary>
        public void RevealEncounterCard(string label, PlayerState target)
        {
            if (GameEnded) return;
            Card c = TopEncounter();
            RevealDealtEncounterCard(c, label, target);
        }

        /// <summary>이미 뽑아 둔(배분된) 조우 카드를 공개·해결한다.</summary>
        public void RevealDealtEncounterCard(Card c, string label, PlayerState target)
        {
            if (GameEnded)
            {
                // 봇 전 조합(2026-12-26) — 공개 직전 반응(로비 로버트슨 체력 카운터
                // 제거로 데일리 뷰글 이탈 패배 등)으로 게임이 끝나면, 호출처가 이미
                // 뒷면 목록에서 뺀 카드가 어느 구역에도 남지 않아 유실됐다.
                // 배분됐지만 공개 안 된 카드 보관소에 남겨 총량을 보존한다.
                if (c != null && c.Zone != Zone.Removed && !BoostCards.Contains(c)
                    && !IsCardInAnyZone(c))
                    DealtEncounterCards.Add(c);
                return;
            }
            // v3.15.16 — 공개 세대: 이번 공개의 When Revealed 장부 키를 구분한다(항목 4).
            //   같은 카드가 다른 공개에서 다시 나와도 새 세대로 해결된다.
            RevealGeneration++;
            if (c == null)
            {
                NoticeNoEncounterDeck();
                return;
            }
            // 구간55 A10 — 공개 대상 플레이어를 명시적으로 넘긴다. 취소 창 등에서
            // Active가 바뀌어도 지원 차단(56063b) 같은 "공개한 플레이어" 기준
            // 강제 난입이 대상 플레이어 기준으로 판정된다.
            PlayerState revealer = target ?? Active;
            if (target != null && target != Active)
            {
                using (As(target)) RevealDrawnEncounterCard(c, label, revealer);
                return;
            }
            RevealDrawnEncounterCard(c, label, revealer);
        }

        private void RevealDrawnEncounterCard(Card c, string label, PlayerState revealer = null)
        {
            // 공개 사유(수렁/쇄도)는 여기서 꺼내 둔다. 사진 기억으로 카드가 바뀌면
            // 대신 공개되는 카드가 같은 사유를 이어받는다.
            string revealReason = ConsumeRevealReason(c, label);
            _pendingRevealReason = revealReason;
            // Wave 9 — 사진 기억(52008): 공개하려는 카드와 끼워 넣은 카드를 바꾼다.
            bool eideticSwapped = W96OfferEideticMemory(c);
            _pendingRevealReason = null;
            if (eideticSwapped) return;
            // 웨이브5 구간 C — 스칼렛 스파이더(30020) 난입: 원문 순서대로 종류를 먼저 선언한 뒤
            // 카드를 확인한다. 공개 로그·상세 창(Choose)보다 먼저 묻어 카드 정보가 새지 않게 하고,
            // 취소 불가 카드(SmExpertCannotCancel·39071)에서도 제시되도록 그 분기 밖에 둔다.
            W5FOfferScarletSpider(c);
            Say($"{label} 공개: {c.Name}");
            Ui.Sound(SoundKind.Reveal);
            // v3.16.9 — 시간 통로(45027) 강제 난입: [[시간적]] 카드가 공개되면 쇄도.
            W82PortalGrantsSurge(c);

            // 조우 단계 공개 멘트 — 몇 번째/총 몇 장인지와 추가 사유(수렁/쇄도).
            // 기존 뒷면·기본·수렁·쇄도를 모두 세고, 쇄도로 늘어난 장수는 전체에 반영된다.
            int revealIndex, revealTotal;
            NextEncounterRevealCaption(out revealIndex, out revealTotal);
            var p = new ChoicePrompt
            {
                Title = c.Name,
                Mode = ChoiceMode.EncounterReveal,
                Cancelable = false,
                EncounterIndex = revealIndex,
                EncounterTotal = revealTotal,
                EncounterReason = revealIndex > 0 ? revealReason : "",
                // v2.0 Phase 4 — 이 카드를 받는 플레이어의 매트를 보여 준다(D-4).
                PlayerIndex = ActiveIndex,
                PlayerLabel = Active.Label
            };
            p.PickedCard = c;
            // v1.8.9 — 상세 창을 닫은 뒤에도 이 카드의 효과를 모두 해결할 때까지 필드에 남긴다.
            // (하수인·부가 음모처럼 그 자체가 보드에 남는 카드는 중복으로 보이지 않게 제외한다.)
            bool pinned = c.Def.Kind == CardType.Treachery || c.Def.Kind == CardType.Obligation;
            if (pinned) PushFocus(c);
            // v3.15.16 — 공개 과정 반응 대기(항목 5, RRG p.38 REVEAL): 이 공개의 1~4단계가 끝날
            //   때까지 Response는 대기하고, 취소·난입류는 도중에 개입할 수 있다. finally에서
            //   깊이를 내리며 대기한 반응을 플러시한다(취소돼 일찍 return해도 finally가 돈다).
            BeginRevealScope();
            // 구간48 P3 — 그랜트 워드(50022) 강제 반응은 "배반을 공개한 뒤"라
            // 효과가 취소돼도 공개 자체는 일어났으므로 발동한다. 정상 해결 경로는
            // 아래에서 직접 부르고, 취소로 일찍 return하는 경로는 finally가 맡는다.
            bool wardFired = false;
            if (revealer == null) revealer = Active;
            try
            {
                // 웨이브5 재검사 D — 27190 베놈(동료): 당신이 조우 카드를 공개한 뒤의 선택 반응.
                // 공개 1~4단계가 끝난 뒤 해결되도록 공개 반응 대기 큐에 넣는다.
                TryDeferRevealResponse(TriggeredAbility.OptionalResponse(
                    "베놈", "조우 카드를 공개한 뒤",
                    () => { SmOfferVenomAllyResponse(c); return true; }));
                Choose(p);
                Ui.Refresh();

                // 시니스터 식스 전문가: 선동/쇄도 카드는 취소할 수 없다(27108~27110·27112).
                // 39071 롱샷 · 39017 궁지에 몰리다! — "이 효과는 취소할 수 없습니다".
                // 구간54 A1 — 어둠의 홀(55036): 배반 카드는 취소할 수 없다(모든 취소 창 차단).
                if (SmExpertCannotCancel(c) || (c.Def != null && (c.Def.Code == "39071" || c.Def.Code == "39017")) ||
                    (c.Def != null && c.Def.Kind == CardType.Treachery && W99TreacheriesCannotBeCanceled()))
                {
                    Say($"{c.Name}: 이 효과는 취소할 수 없습니다.");
                }
                else
                {
                // v1.8.0 — 그래플링 훅 · 보호의 결계(배반만) · 첩보술(조우 카드 전부)
                if (OfferWave1BTreacheryCancel(c)) { Ui.Refresh(); return; }
                // v1.8.5 — 향상된 스파이더센스: 배반 카드의 '공개될 때' 효과를 모두 무효화한다.
                // v2.1 3단계-① — 카드 본문은 새 카드 등록 시스템(Interrupt 트리거)이 맡는다.
                if (c.Def.Kind == CardType.Treachery && Cards.CardSystem.TryTreacheryCancel(this, c)) { Ui.Refresh(); return; }
                // v3.16.9 — 스텝퍼드 쿠쿠스(45049): 배반 공개를 취소하고 버린 뒤 그 플레이어가 다시 공개.
                if (W82OfferCuckoosCancel(c)) { ResolveEncounter(c, revealer); Ui.Refresh(); return; }
                // v3.16.14 — S.H.I.E.L.D. 요원들(50015): 조우 공개 취소하고 다시 공개.
                if (W91OfferAgentsCancel(c, Active)) { ResolveEncounter(c, revealer); Ui.Refresh(); return; }
                // v3.16.14 — 첩보 분석(50045): 배반 공개 취소(슈트 위협 1 제거).
                if (c.Def.Kind == CardType.Treachery && W91OfferIntelligenceAnalysisCancel(c, Active))
                { ToEncounterDiscard(c); Ui.Refresh(); return; }
                // 블랙 위도우 — 공개된 카드의 효과를 취소하고 한 장 더 공개
                if (OfferBlackWidow(c)) { Ui.Refresh(); return; }
                // 웨이브7 검수(40048) — 뜻밖의 행운: 플레이 영역 업그레이드를 버려 취소하고 다른 카드 공개.
                if (W71OfferLuckyBreak(c)) { Ui.Refresh(); return; }
                // 내 뒤로! — 배반의 "공개될 때"를 취소하고 대신 빌런이 공격
                if (c.Def.Kind == CardType.Treachery && OfferGetBehindMe(c)) { Ui.Refresh(); return; }
                // v3.8 — 내 뒤로!(26020): 같은 취지의 보호 카드(우주의 왕좌 팩).
                if (c.Def.Kind == CardType.Treachery && V38TryCancelTreachery(c)) { Ui.Refresh(); return; }
                // v3.16.2 — 텔레파시 암시(41007) · 하늘의 눈(42030): "공개될 때"를 취소한다.
                // RRG v1.8: 쇄도는 "공개될 때: 뒷면 조우 카드 1장을 준다"와 동등하므로 함께 취소된다.
                // 카드는 그대로 해결로 넘어가 하수인·부가 음모는 등장한다(ResolveEncounterCore 억제 플래그).
                if (!SmExpertCannotCancel(c)) W73OfferRevealCancel(c);
                // v3.16.3 — 메타 지식(44005) · 뻔한 계획(43038) · 내 앞에 서!(44047) · 네가소닉(44044).
                // 봇 검수(2026-12-15) — W74 취소가 true면 공개 해결이 여기서 끝나므로
                // 취소된 카드를 여기서 버려야 한다(전에는 플래그만 세우고 아무도 안 버려 증발했다).
                if (!SmExpertCannotCancel(c) && W74OfferRevealCancel(c))
                {
                    W74RevealedSuppressed = null;
                    W74SuppressDiscard = false;
                    ToEncounterDiscard(c);
                    Ui.Refresh();
                    return;
                }
                // v3.4 — "그렇게는 안 돼!"(30005) · 거미 찌리릿(31020): 조우 카드 공개를 취소.
                if (W5FOfferEncounterCancel(c)) { Ui.Refresh(); return; }
                // v1.9.3 — 현실 왜곡(15006) · 질서와 혼돈(14018·15018)
                if (V193OfferEncounterCancel(c)) { Ui.Refresh(); return; }
                // 웨이브5 검수 A — 피루엣 앤 펀치(27005): "공개될 때" 효과를 취소하므로
                //   카드는 그대로 해결하되 ResolveEncounterCore가 억제 플래그를 본다(쇄도 포함 취소).
                SmOfferPirouette(c);

                // 웨이브3 재검사 — 돌격(16167)은 의무 카드 공개도 취소할 수 있어 넘기기 전에 묻는다.
                if (GmwTryAssaultCancel(c)) { Ui.Refresh(); return; }
                }   // SmExpertCannotCancel else 끝
                // v2.0 Phase 2 — 의무 카드는 '그 영웅의 플레이어'에게 준다(카드 인쇄: "○○ 플레이어에게 줍니다").
                PlayerState obligationOwner = PlayerCount > 1 ? OwnerOfObligation(c) : null;
                if (obligationOwner != null && obligationOwner != Active)
                {
                    Say($"{Josa.Eun(c.Name)} {obligationOwner.Label}({obligationOwner.IdentityName})에게 줍니다.");
                    using (As(obligationOwner)) ResolveEncounter(c);
                    Ui.Refresh();
                    return;
                }

                // 크리 지휘함(16108) — 배반의 '공개될 때'를 밀라노+자원으로 취소할 수 있다.
                if (!SmExpertCannotCancel(c) && !W99TreacheriesCannotBeCanceled() && c.Def.Kind == CardType.Treachery && GmwTryKreeShipCancel(c)) { Ui.Refresh(); return; }
                // v3.16.14 — 바트록의 여단(50101) 히어로 난입: 자원 3개로 하수인 무효·버림.
                if (W92BrigadeInterrupt(c)) { Ui.Refresh(); return; }
                // v3.5 — 위험(Peril): 이 카드를 해결하는 동안 다른 플레이어는 도울 수 없다.
                // 39064 이별 에피소드(각 조우 카드 위험) · 39065 내가 하는 거 봐(위험)도 포함한다.
                bool peril = IsPeril(c.Def) || W66PerilGranted(c);   // Wave 11 중앙 검수 — 위험은 배반만이 아니라 의무(60150 투옥됨·39065)에도 있다
                if (peril)
                {
                    PerilResolving = true;
                    Say($"위험: {Josa.QEul(c.Name)} 해결하는 동안 다른 플레이어는 도울 수 없습니다.");
                }
                try
                {
                    ResolveEncounter(c, revealer);
                }
                finally
                {
                    PerilResolving = false;
                }
                // v3.5 — 31015 스파이더맨 누아르: 배반을 해결한 뒤 뒷면으로 장착.
                // v3.15.16 — 배반 해결 사실을 공용 해결 장부(ResolveLedger)에 기록한다(RRG p.37:
                //   배반은 공개돼 1개 이상 능력이 해결될 때 해결된 것으로 본다). 31015 누아르의
                //   뒷면 장착은 카드별 반응이라 그대로 둔다.
                if (c.Def.Kind == CardType.Treachery && !GameEnded)
                {
                    ResolveLedger.RecordCardResolved(c, Cards.CardTrigger.Treachery);
                    wardFired = true;
                    W91AfterTreacheryRevealed(c, Active);   // v3.16.14 — 그랜트 워드(50022) 강제 반응
                    W96AfterTreacheryResolved(c, Active);   // Wave 9 — 실크 센스
                    V35AfterTreacheryResolved(c);
                    W73AfterTreacheryRevealed(c);   // 웨이브7 검수 — 41018 피트 위즈덤(전에는 호출처가 없었다)
                }
                Ui.Refresh();
            }
            finally
            {
                // 구간48 P3 — 취소된 배반도 공개는 됐으므로 그랜트 워드 강제 반응 발동.
                if (!wardFired && c.Def != null && c.Def.Kind == CardType.Treachery && !GameEnded)
                    W91AfterTreacheryRevealed(c, revealer);
                if (pinned) PopFocus(c);
                EndRevealScope();
                Ui.Refresh();
            }
        }

        /// <summary>이 의무 카드를 받아야 하는 플레이어(그 영웅의 플레이어). 없으면 null.</summary>
        private PlayerState OwnerOfObligation(Card c)
        {
            if (c == null || c.Def.Kind != CardType.Obligation) return null;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || p.HeroDeck == null) continue;
                if (p.HeroDeck.Obligation == c.Def.Code) return p;
            }
            return null;
        }

        /// <summary>조우 덱도 버린 더미도 비었을 때 — '조우덱 없음!' 창을 띄운다(v1.8.2).</summary>
        public void NoticeNoEncounterDeck()
        {
            if (_noEncounterNotified) return;
            _noEncounterNotified = true;
            Say("조우 덱이 없습니다.");
            Ui.Notify("조우덱 없음!", "");
        }

        /// <summary>
        /// 코어 재검사 — RRG Encounter Deck: 조우 덱이 비면 버린 더미를 즉시 섞어 새 덱을 만들고
        /// 메인 음모에 가속 토큰 1개를 놓는다. "…가 버려질 때까지 버린다" 효과는 덱이 비면 그 자리에서
        /// 충족된 것으로 끝나며(새 덱으로 이어서 버리지 않는다), 이 재섞기는 그 뒤에 일어난다.
        /// TopEncounter의 재섞기와 같은 처리다(카드를 뽑지 않는 경우용).
        /// </summary>
        public void ResetEncounterDeckIfEmpty()
        {
            if (EncounterDeck.Count > 0 || EncounterDiscard.Count == 0) return;
            foreach (Card c in EncounterDiscard) { EncounterDeck.Add(c); c.Zone = Zone.EncounterDeck; }
            EncounterDiscard.Clear();
            Shuffle(EncounterDeck);
            PlaceAccelerationTokenOnMain("조우 덱 재섞기",
                () => Say($"조우 덱을 다시 섞습니다. — 메인 음모에 가속 토큰 1개 (가속 {MainAccel})"));
            if (IsMojoMania) W66OnEncounterDeckReset();
        }

        /// <summary>
        /// "…가 버려질 때까지 조우 덱에서 카드를 버린다" 공용 처리(신속 대응·콘슈의 화신·징집 등).
        /// 지금 덱 범위에서만 뒤진다 — TopEncounter로 뽑으면 덱이 빌 때 버린 더미를 재섞어
        /// 방금 버린 카드까지 다시 뒤지므로, 덱+버린 더미에 조건 카드가 없으면 무한 루프가 된다
        /// (강화 봇 she_hulk_leader 타임아웃 7건, 2026-12-15). 위 ResetEncounterDeckIfEmpty 판정대로
        /// 덱이 비면 효과는 그 자리에서 끝나고, 그 뒤 재섞기+가속 토큰 1개를 처리한다.
        /// 조건에 안 맞는 카드는 버리고, 맞는 카드는 버리지 않은 채 돌려준다(못 찾으면 null).
        /// 맞는 카드까지 버리는 효과는 호출 쪽에서 Say+ToEncounterDiscard 한다.
        /// 구간14 재검수 A — 시작 시점에 이미 비어 있으면 재섞기+가속만 하고
        /// 탐색은 종료한다(새 덱에서 이어 뒤지지 않는다). 버리는 도중 비는
        /// 경우와 같은 자리에서 끝나는 처리다. 모든 호출처가 "…까지 버린다"
        /// 탐색 효과라 인자 없이 공용으로 적용한다.
        /// </summary>
        public Card DiscardEncounterUntil(Func<Card, bool> match, string source)
        {
            return DiscardEncounterUntil(match, source, false, out _);
        }

        /// <summary>
        /// 구간53 A2 — <paramref name="matchDiscarded"/>가 true면 맞는 카드도
        /// "버려진" 것으로 친다(싸움을 벼르다 54016: "until you discard a
        /// minion"). 버리는 카드 전부가 서펜트 솔루션스(53031) 강제 반응 훅을
        /// 거치고, 맞는 카드가 그 반응으로 선 플레이어에게 뒷면 조우 카드로
        /// 가면 <paramref name="matchDiverted"/>가 true가 되고 null을 돌려준다
        /// (플레이 영역에 놓을 수 없다). 덱이 비면 그 자리에서 멈추고 재섞기+
        /// 가속은 그 뒤에 한다 — 재섞은 덱에서 계속 찾지 않는다(확정 판정).
        /// </summary>
        public Card DiscardEncounterUntil(Func<Card, bool> match, string source,
                                          bool matchDiscarded, out bool matchDiverted)
        {
            matchDiverted = false;
            if (EncounterDeck.Count == 0)
            {
                ResetEncounterDeckIfEmpty();
                return null;
            }
            Card found = null;
            while (!GameEnded && EncounterDeck.Count > 0)
            {
                Card top = EncounterDeck[0];
                EncounterDeck.RemoveAt(0);
                if (top.Def != null && match(top))
                {
                    if (matchDiscarded)
                    {
                        Say($"{source}: 조우 덱 맨 위 {Josa.QEul(top.Name)} 버립니다.");
                        if (W97SerpentSolutionsDivert(top)) { matchDiverted = true; break; }
                    }
                    found = top;
                    break;
                }
                Say($"{source}: 조우 덱 맨 위 {Josa.QEul(top.Name)} 버립니다.");
                if (!W97SerpentSolutionsDivert(top)) ToEncounterDiscard(top);
            }
            if (EncounterDeck.Count == 0) ResetEncounterDeckIfEmpty();
            return found;
        }

        /// <summary>
        /// 구간14 결정 — "조우 덱 맨 위 N장을 버린다" 공용 처리.
        /// RRG v1.8 Encounter Deck: 지정 장수·조건까지 버리는 효과는 덱이 비면
        /// 그 자리에서 충족된 것으로 끝나고, 새로 섞은 덱에서 이어 버리지 않는다.
        /// 재섞기+가속 토큰은 버리기가 끝난 뒤 일어난다. 버리기 효과가 아닌
        /// 경우(조우 카드 지급·공개 등)는 TopEncounter가 재섞은 뒤 계속한다.
        /// 구간14 재검수 A — 시작 시점에 이미 비어 있으면 재섞은 덱에서
        /// N장을 버린다(덱이 빈 순간 재섞기가 일어났어야 하는 상태라,
        /// 버리는 도중 비어 멈추는 경우와 다르다). 버리는 도중 비면
        /// 그 자리에서 멈추고 새 덱에서 이어 버리지 않는다.
        /// </summary>
        public List<Card> DiscardTopEncounterCards(int count, string source = null)
        {
            var discarded = new List<Card>();
            if (count <= 0) return discarded;
            // 아이콘 검사 문구 명시 — 시작부터 비어 재섞은 덱에서 버리는
            // 경우와, 버리는 도중 비어 멈추는 경우, 버릴 카드가 아예 없는
            // 경우를 문구로 구분한다(판정 자체는 종전 그대로).
            bool refilled = EncounterDeck.Count == 0 && EncounterDiscard.Count > 0;
            if (EncounterDeck.Count == 0) ResetEncounterDeckIfEmpty();
            if (EncounterDeck.Count == 0 && !string.IsNullOrEmpty(source))
                Say($"{source}: 조우 덱과 버린 더미가 모두 비어 버릴 카드가 없습니다.");
            while (discarded.Count < count && !GameEnded && EncounterDeck.Count > 0)
            {
                Card top = EncounterDeck[0];
                EncounterDeck.RemoveAt(0);
                if (!string.IsNullOrEmpty(source))
                    Say($"{source}: {(refilled && discarded.Count == 0 ? "조우 덱이 비어 있어 재섞은 덱" : "조우 덱")} 맨 위 {Josa.QEul(top.Name)} 버립니다.");
                // 구간53 A2 — 버리는 카드마다 서펜트 솔루션스 강제 반응을 거친다.
                if (!W97SerpentSolutionsDivert(top)) ToEncounterDiscard(top);
                discarded.Add(top);
            }
            if (discarded.Count < count && !GameEnded && EncounterDeck.Count == 0
                && discarded.Count > 0 && !string.IsNullOrEmpty(source))
                Say($"{source}: 조우 덱이 도중 비어 {count}장 중 {discarded.Count}장만 버리고 멈춥니다. (재섞은 덱에서 이어 버리지 않음)");
            if (EncounterDeck.Count == 0) ResetEncounterDeckIfEmpty();
            return discarded;
        }

        /// <summary>v1.9.2 — 언론 보도(02049)가 '공개될 때'를 한 번 더 해결하는 중인가.</summary>
        private bool _revealRepeat;
        // 전수조사 구간12 — DuoEachPlayerSideScheme가 이미 해결한 부가 음모는
        // ResolveEncounterCore 뒤의 캉 핸들러가 다시 해결하지 않는다(11022 이중 실행 방지).
        private readonly HashSet<Card> _duoEachSideSchemeHandled = new HashSet<Card>();

        /// <summary>
        /// 조우 카드를 해결한다. <paramref name="revealer"/>는 이 카드를 공개한
        /// 플레이어(구간55 A10) — 지원 차단(56063b)처럼 공개한 플레이어를
        /// 기준으로 하는 강제 난입이 Active가 아니라 이 값을 본다.
        /// 직접 해결 경로(공개가 아닌 효과)는 null이라 Active 기준이다.
        /// </summary>
        public void ResolveEncounter(Card c, PlayerState revealer = null)
        {
            // v3.8.4 — 조우 카드를 해결하는 동안은 '조우 측 효과' 범위다.
            // (위기 아이콘이 있어도 조우 카드가 메인 음모 위협을 제거하는 능력은 정상 동작한다 — 원작 RRG)
            using (AsEncounterEffect()) using (EffectScope(c)) ResolveEncounterCore(c, revealer);
        }

        /// <summary>
        /// 공개 해결 뒤 안전망(봇 검수 2026-12-15) — 배반·장착·의무는 해결이 끝나면
        /// 어딘가에 실제로 놓여 있어야 한다(버린 더미·장착 호스트·플레이 영역·따로
        /// 빼 둠 등). 핸들러가 목적지 라우팅을 빠뜨린 경우(붙일 하수인/동료가 없어
        /// 쇄도만 얻은 장착 32077·27171, ResolveTreachery 를 우회하는 캉 배반
        /// 11026~11029, 게임 종료로 버리기를 건너뛴 의무 등) 카드가 어느 구역
        /// 목록에도 남지 않아 증발하므로, 여기서 조우 버린 더미로 보낸다.
        /// 하수인·부가 음모·환경은 정상 등장 자체가 목적지라 건드리지 않는다.
        /// 게임에서 제거된 카드(Zone.Removed)와 부스트 정리(DiscardBoostCards)가
        /// 목적지를 맡은 카드는 그대로 둔다.
        /// </summary>
        private void ResolveEncounterCore(Card c, PlayerState revealer = null)
        {
            ResolveEncounterCoreInner(c, revealer);
            EnsureResolvedEncounterCardRouted(c);
        }

        private void EnsureResolvedEncounterCardRouted(Card c)
        {
            if (c == null || c.Def == null) return;
            if (c.Def.Kind != CardType.Treachery && c.Def.Kind != CardType.Attachment &&
                c.Def.Kind != CardType.Obligation) return;
            if (c.Zone == Zone.Removed) return;   // 의무 해제 등으로 게임에서 제거됨
            if (BoostCards.Contains(c)) return;   // 부스트 정리가 목적지를 맡는다
            if (IsCardInAnyZone(c)) return;
            RouteOrphanEncounterCard(c);
        }

        /// <summary>
        /// 어느 구역 목록에도 없는 조우 카드를 목적지로 보낸다. Zone 표식만
        /// 승리 영역/수집품으로 남은 카드는 그 목록에 넣고, 나머지는 조우 버린
        /// 더미로 보낸다. 실제로는 플레이 영역에 없으므로 Zone 표식을 먼저
        /// 내려, 영속 카드의 플레이 이탈 거부나 승리 X 라우팅에 걸려 다시
        /// 고아가 되지 않게 한다.
        /// </summary>
        internal void RouteOrphanEncounterCard(Card c)
        {
            if (c == null) return;
            if (c.Zone == Zone.Victory)
            {
                c.Host = null;
                if (!VictoryDisplay.Contains(c)) VictoryDisplay.Add(c);
                return;
            }
            if (c.Zone == Zone.Collection)
            {
                c.Host = null;
                if (!Collection.Contains(c)) Collection.Add(c);
                return;
            }
            c.Host = null;
            c.Zone = Zone.EncounterDiscard;
            ToEncounterDiscard(c);
        }

        /// <summary>
        /// 카드 인스턴스가 열거 가능한 어느 구역 목록에 실제로 들어 있는가.
        /// Zone 표식만으로는 판단하지 않는다 — 호스트가 플레이를 떠난 장착물처럼
        /// 닿을 수 없는 호스트의 Attachments 에만 남은 카드는 없는 것으로 본다.
        /// 부착물·뒷면 부스트·뒷면 드론 원본 카드는 도달 가능한 카드에서
        /// 재귀로 따라간다. 추적용 목록(BoostCards·Focus)은 구역이 아니라 뺀다.
        /// </summary>
        public bool IsCardInAnyZone(Card c)
        {
            if (c == null) return false;
            var roots = ZoneRootsForAudit()
                .Where(x => x.zone != "부스트카드" && x.zone != "지연부스트")
                .Select(x => x.card).ToList();
            return CardReachableFrom(c, roots);
        }

        /// <summary>
        /// 열거 가능한 모든 구역의 카드 + 구역 이름(봇 전 조합 불변식 검사용).
        /// alias=true인 구역은 설계상 다른 구역과 같은 인스턴스를 함께 가리키는
        /// 별칭 목록이라 중복으로 세지 않는다(따로빼둠·부스트 추적·빌런/메인 별칭 등).
        /// 새 전용 덱·보관소를 만들면 여기에 반드시 추가해야 봇 유실 오탐이 안 난다.
        /// </summary>
        public List<(Card card, string zone, bool alias)> ZoneRootsForAudit()
        {
            var list = new List<(Card, string, bool)>();
            void AddAll(IEnumerable<Card> cards, string zone, bool alias = false)
            {
                if (cards == null) return;
                foreach (Card c in cards.ToList())
                    if (c != null) list.Add((c, zone, alias));
            }
            AddAll(EncounterDeck, "조우덱");
            AddAll(EncounterDiscard, "조우버린더미");
            AddAll(SideSchemes, "부가음모");
            AddAll(Minions, "하수인");
            AddAll(Collection, "수집품");
            AddAll(VictoryDisplay, "승리영역");
            AddAll(RemovedFromGame, "게임제외");
            AddAll(CrewVillains, "빌런들");
            AddAll(CrewUnderVillains, "크루아래빌런");
            AddAll(SmMains, "메인음모들");
            AddAll(TdSchemes, "타워메인음모");
            AddAll(_sideSchemeDeck, "부가음모덱");
            AddAll(_sideSchemeDiscard, "부가음모버린더미");
            AddAll(_experimentalWeapons, "실험용무기덱");
            AddAll(MtsStoneDeck, "인피니티스톤덱");
            AddAll(MtsStoneDiscard, "인피니티스톤버린더미");
            AddAll(MtsLokiSetAside, "로키따로빼둠");
            AddAll(W66ShowDeck, "쇼덱");
            AddAll(W101UnderSkrullBusiness, "스크럴사업아래");
            AddAll(W102SetAsidePlayerCards, "따로빼둔플레이어카드");
            AddAll(W102NegativeZonePrisoners, "네거티브존포로");
            AddAll(W103SetAsidePlayerCards, "따로빼둔플레이어카드");
            AddAll(W104SetAsidePlayerCards, "따로빼둔플레이어카드");
            AddAll(W92SetAsideCaptives, "따로빼둔포로");
            AddAll(W93HoldingDeck, "구금실덱");
            AddAll(W93SetAsideAdaptoidEnvs, "따로빼둔환경");
            AddAll(W93SetAsideThunderbolts, "따로빼둔썬더볼트");
            AddAll(W99SetAsideGazes, "따로빼둔시선");
            AddAll(W113SetAsideSchemes, "따로빼둔메인음모");
            AddAll(W113CampaignEnvs, "캠페인환경");
            AddAll(CrewInactiveDeckCards(), "크루비활성덱");
            AddAll(W83MissionAllies, "임무동료");
            AddAll(W83MissionMinions, "임무하수인");
            AddAll(Wave4BPhaseEndDiscard, "페이즈종료버릴카드", alias: true); // 플레이 중 추적 목록
            AddAll(DealtEncounterCards, "나눠진조우카드");
            foreach (var kv in W96ObligationTucked) AddAll(kv.Value, "의무아래카드");
            foreach (var kv in W96Tucked) AddAll(kv.Value, "끼워넣은카드");
            foreach (var kv in _w111EchoTucked) AddAll(kv.Value, "에코끼워넣은카드");
            foreach (var kv in _w106LaborDecks) AddAll(kv.Value, "과업덱");
            foreach (var kv in _w106GiftDecks) AddAll(kv.Value, "선물덱");
            foreach (var kv in _w116NinjaDecks) AddAll(kv.Value, "닌자덱");
            // 지연 공개 중인 공격 부스트 — 게임이 활성화 도중 끝나도 여기 남아 있다.
            foreach (var entry in _pendingAttackBoosts) AddAll(entry.PreDealt, "지연부스트");
            if (_preDealtBoostCards != null) AddAll(_preDealtBoostCards, "지연부스트", alias: true);
            foreach (PlayerState p in Players)
            {
                if (p == null) continue;
                string who = "P" + (p.Index + 1) + " ";
                if (p.Identity != null) list.Add((p.Identity, who + "아이덴티티", false));
                AddAll(p.Deck, who + "덱");
                AddAll(p.Hand, who + "손패");
                AddAll(p.Discard, who + "버린더미");
                AddAll(p.Play, who + "플레이");
                AddAll(p.InvocationDeck, who + "인보케이션덱");
                AddAll(p.InvocationDiscard, who + "인보케이션버림");
                AddAll(p.FacedownEncounters, who + "뒷면조우");
                AddAll(p.W64WeatherDeck, who + "날씨덱");
                AddAll(p.SmIdentityBoosts, who + "아이덴티티부스트");
                AddAll(W111SenseDeck(p), who + "감각덱");
                AddAll(W105Tucked(p), who + "끼워넣은카드", alias: true); // 이온 신체 구조 부착물 별칭
            }
            // 별칭 구역 — 같은 인스턴스가 정본 구역에도 있어 중복으로 세지 않는다.
            AddAll(SetAside, "따로빼둠", alias: true);
            AddAll(CrewSchemes, "크루음모", alias: true);
            AddAll(W94BoardCards, "보드카드", alias: true);
            AddAll(W113ProtectionSchemes, "보호비메인음모", alias: true);
            AddAll(W6RoleUpgradesInPlay, "역할업그레이드", alias: true);
            AddAll(BoostCards, "부스트카드", alias: true);
            // 중첩 활성화로 쌓아 둔 바깥 부스트 카드도 실제 보관 구역이다.
            foreach (var frame in _boostStateStack) AddAll(frame.Cards, "부스트카드", alias: true);
            if (Villain != null) list.Add((Villain, "빌런", true));
            if (MainScheme != null) list.Add((MainScheme, "메인음모", true));
            return list;
        }

        /// <summary>카드가 실제로 플레이 영역(플레이어 플레이·하수인·부가 음모·
        /// 빌런/메인 음모와 그 부착물)에 있는가 — 영속 카드 이탈 거부 판정용.</summary>
        internal bool IsCardInPlayArea(Card c)
        {
            if (c == null) return false;
            var roots = new List<Card>();
            roots.AddRange(AllPlay);
            roots.AddRange(Minions);
            roots.AddRange(SideSchemes);
            roots.AddRange(TdSchemes);
            roots.AddRange(CrewVillains);
            roots.AddRange(CrewSchemes);
            roots.AddRange(SmMains);
            roots.AddRange(W94BoardCards);
            if (Villain != null) roots.Add(Villain);
            if (MainScheme != null) roots.Add(MainScheme);
            foreach (PlayerState p in Players)
                if (p != null && p.Identity != null) roots.Add(p.Identity);
            return CardReachableFrom(c, roots);
        }

        private static bool CardReachableFrom(Card target, List<Card> roots)
        {
            var seen = new HashSet<Card>();
            var stack = new Stack<Card>();
            foreach (Card r in roots)
                if (r != null) stack.Push(r);
            while (stack.Count > 0)
            {
                Card cur = stack.Pop();
                if (cur == null || !seen.Add(cur)) continue;
                if (ReferenceEquals(cur, target)) return true;
                foreach (Card a in cur.Attachments) stack.Push(a);
                foreach (Card f in cur.FacedownBoosts) stack.Push(f);
                if (cur.Origin != null) stack.Push(cur.Origin);
            }
            return false;
        }

        private void ResolveEncounterCoreInner(Card c, PlayerState revealer = null)
        {
            // v2.9 — 미스터 나이프(17026): 교전 중인 플레이어가 이번 빌런 페이즈에 처음 공개하는 배반은 쇄도를 얻는다.
            bool knifeSurge = MisterKnifeGrantsSurge(c);
            // v1.9.1 (원칙 5) — 언론 보도(02049): 카드를 복사하지 않고, 그 카드의 '공개될 때'를 한 번 더 해결한다.
            // (예전에는 NewCard 로 복사본을 만들어 조우 덱에 넣고 다시 해결했다 — 같은 카드가 둘이 될 수 있었다.)
            bool mediaExtra = !_mediaRepeat &&
                              (Play.Any(x => x.Def.Code == "02049") ||
                               (Identity != null && Identity.Attachments.Any(a => a.Def.Code == "02049")));
            // 웨이브5 검수 A — 피루엣 앤 펀치로 "공개될 때"가 취소된 카드.
            bool pirouetteSuppressed = SmPirouetteSuppressed == c;
            if (pirouetteSuppressed) SmPirouetteSuppressed = null;
            // v3.16.2 — 텔레파시 암시·하늘의 눈이 취소한 카드. 하늘의 눈은 카드 자체를 버린다.
            bool w73Suppressed = W73RevealedSuppressed == c;
            if (w73Suppressed) W73RevealedSuppressed = null;
            // v3.16.3 — 메타 지식·내 앞에 서!·네가소닉·뻔한 계획이 취소한 카드.
            bool w74Suppressed = W74RevealedSuppressed == c;
            if (w74Suppressed) W74RevealedSuppressed = null;
            if (w74Suppressed)
            {
                pirouetteSuppressed = true;
                if (W74SuppressDiscard)
                {
                    W74SuppressDiscard = false;
                    Say($"메타 지식: '{c.Name}'의 효과를 취소하고 그 카드를 버립니다.");
                    ToEncounterDiscard(c);
                    Ui.Refresh();
                    return;
                }
            }
            if (w73Suppressed)
            {
                pirouetteSuppressed = true;
                if (W73SuppressDiscard)
                {
                    W73SuppressDiscard = false;
                    Say($"하늘의 눈: '{c.Name}'의 효과를 취소하고 그 카드를 버립니다.");
                    ToEncounterDiscard(c);
                    Ui.Refresh();
                    // 42030 — 그 뒤 조우 덱에서 다른 카드 1장을 공개한다(쇄도와 같은 재귀 공개).
                    if (!GameEnded) RevealEncounterCard("하늘의 눈");
                    return;
                }
            }
            // v3.16.9 — 스텝퍼드 쿠쿠스가 취소한 카드: 효과를 취소하고 버린 뒤 다시 공개한다.
            if (W82CuckoosSuppressed == c)
            {
                W82CuckoosSuppressed = null;
                Say($"스텝퍼드 쿠쿠스: '{c.Name}'의 효과를 취소하고 그 카드를 버립니다. 조우 카드 1장을 더 공개합니다.");
                ToEncounterDiscard(c);
                Ui.Refresh();
                if (!GameEnded) RevealEncounterCard("스텝퍼드 쿠쿠스");
                return;
            }
            // v3.16.14 — S.H.I.E.L.D. 요원들(50015)이 취소한 카드: 버린 뒤 다시 공개한다.
            if (W91AgentsSuppressed == c)
            {
                W91AgentsSuppressed = null;
                Say($"S.H.I.E.L.D. 요원들: '{c.Name}'의 효과를 취소하고 그 카드를 버립니다. 조우 카드 1장을 더 공개합니다.");
                ToEncounterDiscard(c);
                Ui.Refresh();
                if (!GameEnded) RevealEncounterCard("S.H.I.E.L.D. 요원들");
                return;
            }
            if (!pirouetteSuppressed) W113OnEncounterRevealed(c, revealer ?? Active);   // 구간63 A3 — 공개한 플레이어 기준   // Wave 11 구간 C — 츄리닝 끼운 하수인·캠페인 동료 메리 뒤집기
            switch (c.Def.Kind)
            {
                case CardType.Minion: PutMinion(c, !pirouetteSuppressed); break;
                case CardType.SideScheme: PutSideScheme(c, c.Name, !pirouetteSuppressed); break;
                case CardType.Attachment:
                    // 장착 지시 자체가 "공개될 때"라 취소되면 붙지 않고 버려진다.
                    if (pirouetteSuppressed) { Say($"피루엣 앤 펀치: {Josa.QEun(c.Name)} 장착되지 않고 버려집니다."); ToEncounterDiscard(c); }
                    // 구간39 T2 — 고지(40154)는 실물 배반이라 데이터 종류를 Treachery로 고쳤다.
                    else AttachEncounter(c);
                    break;
                case CardType.Treachery:
                    if (!pirouetteSuppressed)
                    {
                        // 구간55 A10 — 공개한 플레이어 기준(대상 플레이어). 직접
                        // 해결 경로는 revealer가 없어 Active로 폴백한다.
                        W102OnTreacheryRevealed(revealer ?? Active);   // Wave 10 — 지원 차단(56063b) 강제 난입
                        W103OnTreacheryRevealed(revealer ?? Active);   // Wave 10 — 멋진 기교 기술 카운터·공개반란(56172b)
                    }
                    if (pirouetteSuppressed) ToEncounterDiscard(c);
                    // v2.0 Phase 3 — 2인 전용 "각 플레이어" 배반은 캉 등 다른 처리기보다 먼저 맡는다.
                    else if (DuoHandlesEachPlayerTreachery(c)) ResolveTreachery(c);
                    else if (!ResolveV192Encounter(c, false)) ResolveTreachery(c);
                    break;
                case CardType.Obligation:
                    if (pirouetteSuppressed) ToEncounterDiscard(c);
                    else
                    {
                        // 전수조사 구간12 — 직접 ResolveEncounter로 공개돼도 의무는 그 영웅 플레이어에게 준다.
                        PlayerState obligationOwner = PlayerCount > 1 ? OwnerOfObligation(c) : null;
                        if (obligationOwner != null && obligationOwner != Active)
                        {
                            using (As(obligationOwner)) ResolveObligation(c);
                        }
                        else ResolveObligation(c);
                    }
                    break;
                // v3.15 — 모조매니아의 [[배경]] 환경은 '다른 배경'만 버린다(챔피언·도전자들·수레바퀴는 남는다).
                case CardType.Environment:
                    if (IsMojoMania)
                    {
                        // [[배경]] 환경의 '공개될 때': 다른 [[배경]]을 버리고, 조우 덱에서
                        // 공개됐으므로 쇄도를 얻는다(취소되면 둘 다 일어나지 않는다).
                        if (!pirouetteSuppressed)
                            foreach (Card other in W66AllPlay.Where(x => x.Def != null && W66IsShowEnvironment(x.Def.Code) && x != c).ToList())
                                W66DiscardShowEnvironment(other);
                        c.Zone = Zone.Play;
                        if (!Play.Contains(c)) Play.Add(c);
                        Say($"환경 카드 {Josa.QIga(c.Name)} 플레이에 들어옵니다.");
                        W66GrantSettingTough();
                        if (!pirouetteSuppressed && W66IsShowEnvironment(c.Def.Code) && !GameEnded)
                            Surge(c.Name);
                    }
                    else
                    {
                        PutEnvironment(c, pirouetteSuppressed); // 구간25 A4 — 공개될 때 취소 반영
                        // 시나리오 구성 전수조사 구간6 — 장르 모듈러는 어느 시나리오에나
                        // 쓸 수 있다(모조매니아 룰북 Modular Sets). 일반 시나리오에서
                        // [[쇼]] 환경이 조우 덱에서 공개되면 쇄도를 얻고, SF 환경이면
                        // 지금 있는 하수인·동료에게 강인함을 준다. 전에는 둘 다 빠졌다.
                        if (!pirouetteSuppressed && W66IsShowEnvironment(c.Def.Code) && !GameEnded)
                        {
                            W66GrantSettingTough();
                            Surge(c.Name);
                        }
                    }
                    break;
                // v3.15 — 롱샷: 조우 덱에서 공개되면 조종 아래 플레이에 놓인다.
                case CardType.Ally:
                    // 시나리오 구성 전수조사 구간6 — 롱샷 모듈러도 어느 시나리오에나
                    // 넣을 수 있다. 전에는 모조매니아 밖에서 공개되면 그냥 버려졌다.
                    if (IsMojoMania || c.Def.Code == "39071") W66LongshotReveal(c);
                    // 구간62 E2 — 가게 주인(60139): 공개될 때 조종 아래 플레이에
                    // 놓고 쇄도를 얻는다(취소되면 버려진다).
                    else if (c.Def.Code == "60139" && !pirouetteSuppressed)
                    {
                        if (revealer != null && revealer != Active)
                        {
                            using (As(revealer)) W113ShopProprietorRevealed(c);
                        }
                        else W113ShopProprietorRevealed(c);
                    }
                    else ToEncounterDiscard(c);
                    break;
                default:
                    // v3.0 — 매드 타이탄: 조우 덱에 섞인 [[코스믹 존재]] 이벤트(21042·21048·21054·21060).
                    if (!MtsResolveEncounterEvent(c)) ToEncounterDiscard(c);
                    break;
            }
            // 39035 M은 모조 — 다른 각 조우 카드는 선동 1을 얻는다.
            // 하수인·부가 음모는 등장 경로에서 이미 선동을 적용하므로 그 외 종류만 여기서.
            // 시나리오 구성 전수조사 구간6 — 범죄 환경을 일반 시나리오에 넣어도
            // 다른 조우 카드의 선동 +1은 적용된다(모조매니아로 막혀 있었다).
            if (!pirouetteSuppressed && W66CrimeSetting && c.Def.Code != "39035"
                && c.Def.Kind != CardType.Minion && c.Def.Kind != CardType.SideScheme && !GameEnded)
            {
                Say($"{c.Name} — 선동 1 (M은 모조): 메인 음모에 위협 1");
                PlaceThreat(MainScheme, 1, c.Name + " (선동)");
            }
            // v3.16.14 — 증거 인멸(50075) 선동 부여: 하수인·부가 음모는 등장 경로에서 이미 적용된다.
            if (!pirouetteSuppressed && c.Def.Kind != CardType.Minion &&
                c.Def.Kind != CardType.SideScheme && !GameEnded && W92InciteBonus(c) > 0)
            {
                Say($"{c.Name} — 선동 {W92InciteBonus(c)} (증거 인멸): 메인 음모에 위협 {W92InciteBonus(c)}");
                PlaceThreat(MainScheme, W92InciteBonus(c), c.Name + " (선동)");
            }
            // v1.9.2 — 캉의 하수인·부가 음모는 필드에 놓인 뒤의 '공개될 때'를 처리한다.
            if (!pirouetteSuppressed && (c.Def.Kind == CardType.Minion || c.Def.Kind == CardType.SideScheme)
                && !_duoEachSideSchemeHandled.Remove(c))
                ResolveV192Encounter(c, false);
            if (mediaExtra && !pirouetteSuppressed && !GameEnded)
            {
                // v3.15.16 — 언론 보도 재해결은 의도된 두 번째 해결이다(항목 4): 세대를 올려
                //   공개 시 장부의 키를 새로 만든다. 세대를 올리지 않으면 아래 재호출이 장부에 막힌다.
                NextRevealGeneration();
                _mediaRepeat = true;
                Say("언론 보도: 이 카드의 '공개될 때' 능력을 한 번 더 해결합니다.");
                switch (c.Def.Kind)
                {
                    case CardType.Treachery:
                        EncounterDiscard.Remove(c);      // 같은 카드가 버린 더미에 두 번 들어가지 않게
                        c.Zone = Zone.EncounterDeck;
                        ResolveTreachery(c);
                        break;
                    case CardType.Minion:
                    {
                        _revealRepeat = true;
                        PutMinion(c);
                        _revealRepeat = false;
                        break;
                    }
                    case CardType.SideScheme:
                    {
                        _revealRepeat = true;
                        PutSideScheme(c, c.Name);
                        _revealRepeat = false;
                        break;
                    }
                    case CardType.Environment:
                    {
                        _revealRepeat = true;
                        PutEnvironment(c);
                        _revealRepeat = false;
                        break;
                    }
                    case CardType.Attachment:
                        Say("언론 보도: 장착 카드의 '공개될 때'는 장착으로 이미 해결되었습니다.");
                        break;
                }
                _mediaRepeat = false;
            }
            // 데이터에 쇄도가 표시된 카드는 효과를 모두 해결한 뒤 뒷면 조우 카드 1장을 받는다.
            // (v3.15.13 — RRG 1.8: 즉시 공개하지 않고 큐에 넣는다. 아래 Surge 참조.)
            // RRG v1.8 — 쇄도는 "공개될 때: 자신에게 뒷면 조우 카드 1장을 준다"와 동등한
            // 격발 능력이라, "공개될 때" 효과를 취소한 카드(pirouetteSuppressed — 피루엣 앤 펀치·
            // 텔레파시 암시·하늘의 눈·메타 지식·뻔한 계략·내 앞에 서!·네가소닉 공용 억제)는
            // 인쇄 쇄도와 이 카드가 얻는 쇄도(아래 부여분)까지 함께 취소된다.
            // 앞으로 "공개될 때" 취소 카드가 이 억제 플래그 경로를 쓰면 쇄도도 자동 취소된다.
            // (다른 카드의 강제 난입이 따로 주는 쇄도 — 시간 통로 등 — 은 그 카드의 효과라 별개다.)
            if (!pirouetteSuppressed && c.Def.Surge && !GameEnded && c.Zone != Zone.SetAside)
                Surge(c.Name);
            // 웨이브8 검수 A — 45069 인피니트 병사: 유전자 풀 위협 6 이상이면 쇄도를 얻는다.
            if (!pirouetteSuppressed && W83InfiniteSoldierSurge(c) && !GameEnded && c.Zone != Zone.SetAside)
                Surge(c.Name);
            // 웨이브8 검수 A — 45100 하운드를 풀어라: 단계 첫 하운드 공개는 쇄도.
            if (!pirouetteSuppressed && W83HoundFirstSurge(c) && !GameEnded && c.Zone != Zone.SetAside)
                Surge(c.Name);
            // v3.16.14 — 대사관 경비원(50093): 경계 수준 높음이면 쇄도를 얻는다.
            if (!pirouetteSuppressed && W92GrantsSurge(c) && !GameEnded && c.Zone != Zone.SetAside)
                Surge(c.Name);
            // Wave 11 구간 C — 호위 차량(60130) 속도 9 이상이면 쇄도.
            if (!pirouetteSuppressed && W113EscortKeyword(c, "surge") && !GameEnded && c.Zone != Zone.SetAside)
                Surge(c.Name);
            // 웨이브5 재검사 C — 27146 사방에서: 전문가 모드에서는 쇄도를 얻는다.
            if (!pirouetteSuppressed && c.Def.Code == "27146" && Setup != null && Setup.Difficulty == Difficulty.Expert &&
                !GameEnded && c.Zone != Zone.SetAside)
                Surge(c.Name + " (전문가)");
            // 웨이브5 재검사 C — 27140 무한 공급: [[테크]] 장착물 각각은 쇄도를 얻는다.
            if (!pirouetteSuppressed && c.Def.Kind == CardType.Attachment && HasTrait(c, "Tech") &&
                SideSchemes.Any(x => x.Def.Code == "27140" && !IsTextBlanked(x)) && !GameEnded && c.Zone != Zone.SetAside)
                Surge(c.Name + " — 무한 공급");
            // v2.9 — 미스터 나이프가 준 쇄도(카드 자체의 쇄도와 별개로 한 번 더).
            if (!pirouetteSuppressed && knifeSurge && !GameEnded && c.Zone != Zone.SetAside)
                Surge(c.Name + " — 미스터 나이프");
            Ui.Refresh();
        }

        /// <summary>
        /// v2.9 — 미스터 나이프(17026). 원작 문구:
        /// "The first treachery the engaged player reveals each villain phase gains surge."
        /// · 지금이 빌런 페이즈이고, 처리 중인 플레이어가 미스터 나이프와 교전 중이며,
        ///   이번 빌런 페이즈에 아직 발동하지 않았을 때만 참을 돌려준다(플래그를 세운다).
        /// · 카드 자체에 인쇄된 쇄도(c.Def.Surge)는 따로 처리되므로 중복으로 세지 않는다.
        /// </summary>
        private bool MisterKnifeGrantsSurge(Card c)
        {
            if (c == null || c.Def == null || c.Def.Kind != CardType.Treachery) return false;
            if (Phase != Phase.Villain) return false;
            PlayerState me = Active;
            if (me == null || me.Defeated) return false;
            if (me.MisterKnifeTreacherySurgedThisPhase) return false;
            bool engaged = false;
            foreach (Card m in Minions)
            {
                if (m == null || m.Def == null || m.Def.Code != "17026") continue;
                if (m.EngagedWith == me) { engaged = true; break; }
            }
            if (!engaged) return false;
            me.MisterKnifeTreacherySurgedThisPhase = true;
            Say($"미스터 나이프: {Josa.Iga(me.Label)} 이번 빌런 페이즈에 처음 공개한 배반입니다 — 쇄도를 얻습니다.");
            Ui.Animate(AnimKind.Status, null, "쇄도!");
            return true;
        }

        /// <summary>
        /// v3.15.13 — RRG 1.8 Surge (쇄도).
        /// 원문: "When an encounter card with this keyword is revealed, the player resolving
        /// the card deals themself a facedown encounter card from the top of the encounter deck."
        /// (= "When Revealed: Deal yourself 1 facedown encounter card.")
        /// · 즉시 공개하지 않는다. 조우 덱 맨 위 1장을 꺼내 해결 중인 플레이어(Active)의
        ///   뒷면 조우 카드 줄(FacedownEncounters) 맨 뒤에 넣는다(Wave3GiveFacedownEncounter 재사용).
        /// · 그 카드는 빌런 페이즈 4단계에서 받은 순서대로 공개된다. 같은 조우 단계 도중에 터진
        ///   서지는 같은 플레이어 차례 안에서 RevealFacedownEncountersForPlayer()가,
        ///   빌런 페이즈 밖(플레이어 페이즈 등)에서 터진 서지는 다음 빌런 페이즈 시작 시
        ///   Wave3RevealFacedownEncounters()가 공개한다.
        /// · 원래 카드 해결 + 그 공개로 격발된 반응 능력을 모두 끝낸 뒤에 공개하므로, 이 함수는
        ///   원래 카드 해결이 끝난 뒤(ResolveEncounterCore 끝, 또는 효과 핸들러의 Surge 호출점)
        ///   에서만 부른다. 여기서 RevealEncounterCard()를 부르지 않는다.
        /// · 첩보(08033) 난입(OfferWave1BSurgeDraw)은 예전처럼 쇄도 처리 직전에 묻는다(Surge와 별개).
        /// · 예전의 _surgeDepth 8회 상한(즉시 공개 재귀 방지)은 큐 방식에서는 필요 없어 없앴다.
        ///   연쇄 서지의 안전 상한은 공개 쪽(RevealQueuedFacedownEncounters, 50회)이 맡는다.
        /// </summary>
        public void Surge(string reason)
        {
            OfferWave1BSurgeDraw();
            if (Active == null || GameEnded) return;
            // reason에 "쇄도!"를 넣어 기존 '쇄도!' 표기(로그·테스트)를 유지한다.
            // Wave3GiveFacedownEncounter가 덱이 비었을 때의 처리와 로그를 맡는다.
            Wave3GiveFacedownEncounter(Active, $"쇄도! ({reason})");
            Ui.Animate(AnimKind.Status, null, "쇄도!");
        }


        // ────────────────────────────────────────── 난입: 블랙 위도우 / 내 뒤로!

        /// <summary>
        /// 블랙 위도우(01075) — 조우 카드가 공개되면 소진 + [mental] 자원으로 그 효과를 취소한다.
        /// v3.15.18 — 항목 E: 원문이 "Interrupt: When a card is revealed..."라 공용 격발 큐에
        /// Interrupt 등급으로 태그해 해결한다(RRG p.5 2단계). 공개 스코프 안에서도 대기하지
        /// 않고 도중에 해결되므로 취소 성공 여부를 그대로 돌려준다(RRG p.38).
        /// </summary>
        private bool OfferBlackWidow(Card revealed)
        {
            if (revealed == null || GameEnded) return false;
            // 코어 확인 필요 정리 — "when a card is revealed" 난입이라 공개한 플레이어가
            // 아니어도, 블랙 위도우를 조종하는 다른 플레이어가 자기 자원으로 쓸 수 있다
            // (RRG v1.8 p.24 Interrupt: 조종하는 카드의 난입은 그 플레이어가 개시한다).
            // 공개한 플레이어부터 순서대로 묻고, 취소하면 그 플레이어가 다음 카드를 공개한다.
            if (PlayerCount > 1)
            {
                var order = new List<PlayerState>();
                for (int i = 0; i < Players.Count; i++)
                {
                    PlayerState p = Players[(ActiveIndex + i) % Players.Count];
                    if (!p.Defeated) order.Add(p);
                }
                foreach (PlayerState p in order)
                {
                    bool cancelled;
                    using (As(p)) cancelled = OfferBlackWidowForActive(revealed);
                    if (cancelled) return true;
                    if (GameEnded) return false;
                }
                return false;
            }
            return OfferBlackWidowForActive(revealed);
        }

        private bool OfferBlackWidowForActive(Card revealed)
        {
            if (revealed == null || GameEnded) return false;
            Card bw = Play.FirstOrDefault(c => c.Def.Code == "01075" && !c.Exhausted);
            if (bw == null) return false;
            if (!BuildPaymentOptions(null).Any(o => o.Type == "mental" || o.Type == "wild")) return false;

            return ResolveSingleOfferViaQueue(new ReactionOffer
            {
                Label = "취소한다 — 이 카드를 버리고 조우 카드를 1장 더 공개",
                Card = bw,
                Code = "01075",
                Title = "블랙 위도우",
                Message = $"{Josa.QIga(revealed.Def.Ko)} 공개되었습니다. 블랙 위도우를 소진하고 [mental] 자원을 소비해 효과를 취소할까요?",
                Available = () => !GameEnded && Play.Any(c => c.Def.Code == "01075" && !c.Exhausted) &&
                                  BuildPaymentOptions(null).Any(o => o.Type == "mental" || o.Type == "wild"),
                Use = () =>
                {
                    Card card = Play.FirstOrDefault(c => c.Def.Code == "01075" && !c.Exhausted);
                    if (card == null) return false;
                    var mental = BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
                    if (mental.Count == 0) return false;
                    var req = new PaymentRequest
                    {
                        Title = "블랙 위도우",
                        Message = "정신 자원 1개를 소비합니다.",
                        Card = card.Def,
                        Cost = 1,
                        RequireMix = "m",
                        CancelLabel = "취소"
                    };
                    req.Options.AddRange(mental);
                    PaymentResult pay = Ui.Pay(req);
                    if (pay == null || pay.Cancelled) { Say("블랙 위도우: 취소하지 않습니다."); return false; }
                    if (!PaymentMeets(req, pay)) { Say("블랙 위도우: 정신 자원이 부족합니다."); Ui.Sound(SoundKind.Deny); return false; }

                    card.Exhausted = true;
                    ApplyPayment(pay, 1);
                    Say($"블랙 위도우: '{revealed.Name}'의 효과를 취소하고 버립니다. (소진)");
                    Ui.Animate(AnimKind.Banner, null, "블랙 위도우!");
                    Ui.Sound(SoundKind.Thwart);
                    ToEncounterDiscard(revealed);
                    Ui.Refresh();
                    Ui.Pause(260);
                    RevealEncounterCard("블랙 위도우");
                    return true;
                }
            }, "조우 카드가 공개될 때", TriggerKind.Interrupt);
        }

        /// <summary>
        /// 내 뒤로!(01078)·내 뒤로!(05013) — 배반의 "공개될 때" 효과를 취소하고, 대신 빌런이 공격한다.
        /// v3.15.18 — 항목 E: 원문이 "Hero Interrupt: When a treachery card is revealed..."라
        /// 공용 격발 큐에 Interrupt 등급으로 태그해 공개 도중에 해결한다(RRG p.5 2단계 · p.38).
        /// </summary>
        private bool OfferGetBehindMe(Card treachery)
        {
            if (treachery == null || GameEnded || Villain == null) return false;
            if (Form != Form.Hero) return false;
            Card ev = Hand.FirstOrDefault(c => c.Def.Code == "01078" || c.Def.Code == "05013");
            if (ev == null) return false;

            return ResolveSingleOfferViaQueue(new ReactionOffer
            {
                Label = "사용한다 — 효과 취소 + 빌런이 공격",
                Detail = ev.Name + " (손패)",
                Card = ev,
                Code = ev.Def.Code,
                // v3.15.6 — 01078(내 뒤로!)과 05013(내 뒤로!)이 이 함수를 함께 쓴다. 제목·미리보기를 지금 쓰는 카드로 맞춘다.
                Title = ev.Name,
                Message = $"{Josa.QIga(treachery.Def.Ko)} 공개되었습니다. 카드를 내서 그 효과를 취소하고, 대신 빌런의 공격을 받을까요?",
                Available = () => !GameEnded && Villain != null && Form == Form.Hero &&
                                  Hand.Any(c => c.Def.Code == "01078" || c.Def.Code == "05013"),
                Use = () =>
                {
                    Card card = Hand.FirstOrDefault(c => c.Def.Code == "01078" || c.Def.Code == "05013");
                    if (card == null || Villain == null) return false;
                    int cost = ComputeCost(card.Def);
                    if (!CanAfford(cost)) { Say($"{card.Name}: 비용을 지불할 자원이 부족합니다."); Ui.Sound(SoundKind.Bad); return false; }
                    if (cost > 0)
                    {
                        var req = new PaymentRequest
                        {
                            Title = card.Name,
                            CardKo = card.Def.Ko,
                            Message = $"비용 {Josa.Eul(cost)} 지불할 카드를 고르세요.",
                            Card = card.Def,
                            PlayingCard = card,
                            Cost = cost
                        };
                        req.Options.AddRange(BuildPaymentOptions(card));
                        PaymentResult pay = Ui.Pay(req);
                        if (pay == null || pay.Cancelled) { Say($"{card.Name} 취소"); return false; }
                        ApplyPayment(pay, cost, card);
                    }
                    else ConsumeOneShotDiscounts(card);
                    DiscardFromHand(card);
                    Say($"{card.Name}: '{treachery.Name}'의 공개될 때 효과를 취소합니다. 대신 {Josa.Iga(Villain.Name)} 공격합니다.");
                    Ui.Animate(AnimKind.Banner, null, card.Name);
                    ToEncounterDiscard(treachery);
                    Ui.Refresh();
                    Ui.Pause(220);
                    VillainAttacks(treachery.Def.Ko + " (내 뒤로!)");
                    return true;
                }
            }, "배반 카드가 공개될 때", TriggerKind.Interrupt);
        }

        /// <summary>빌런이 곧바로 공격한다 — 부스트 카드까지 정식 절차대로.
        /// v3.15.23 — 활성화 측정 프레임(과신 02031)을 열고 닫는다.</summary>
        /// <summary>직전 VillainAttacks에서 실제로 공격이 이루어졌는가(16114 쇄도 판정용).</summary>
        public bool LastVillainAttackMade;
        public bool LastVillainSchemeMade;   // 구간23 근사 A7

        public void VillainAttacks(string source, bool stunOnDamage = false, int atkBonus = 0, Card targetedAlly = null, bool overkill = false)
        {
            BeginActivationMeasure();
            // 모킹버드(04004) 피해 방지 예약은 이 공격 안에서만 유효하다.
            // 중첩 공격이 바깥 예약·제시 기록을 덮거나, 이 공격의 예약이
            // 다음 공격으로 새지 않게 스냅샷을 되돌린다.
            var mockingbirdSnap = MockingbirdPreventSnapshot();
            try { VillainAttacksCore(source, stunOnDamage, atkBonus, targetedAlly, overkill); }
            finally { MockingbirdPreventRestore(mockingbirdSnap); EndActivationMeasure(); }
        }

        private void VillainAttacksCore(string source, bool stunOnDamage = false, int atkBonus = 0, Card targetedAlly = null, bool overkill = false)
        {
            LastVillainAttackMade = false;
            if (GameEnded || Villain == null) return;
            if (W112VillainCannotActivate()) return;   // Wave 11 — 메리 워커(60113b) 장착 빌런은 활성화할 수 없다
            // 구간25 E11 — 카드 효과 공격도 활성화라 거미줄 결박(27006) 창을 연다.
            bool webCancelled = false;
            if (SmOfferWebBinding(Villain, out webCancelled) && webCancelled) return;
            // 구간25 재검수 — 완전 동결(46007)도 같은 "활성화하려 할 때"라 카드 효과 공격을 취소한다.
            if (W81FrozenSolidCancelsActivation(Villain)) { Ui.Refresh(); return; }
            VillainTempAtkBonus = 0;   // v3.13.3 — 활성화 한정 보정
            VillainTempSchBonus = 0;
            // v3.15.7 — 04146 하이드라 제트 병사 ★부스트: "그 공격에는 부스트 카드를 주지 않는다"
            bool skipBoost = Wave2SkipBoostForAttack;
            Wave2SkipBoostForAttack = false;
            // v3.13.3 — 위험한 사업: 노먼 오스본은 "공격하려 할 때" 악명 카운터를 놓고 공격하지 않는다
            //  (02001a/02002a/02003a 강제 난입). 조우 카드로 인한 공격(예: 카드의 "노먼 오스본이 공격한다")에도 같다.
            if (IsRiskyBusiness && IsNormanSide)
            {
                // v3.15.6 — 상태 카드가 다른 모든 능력보다 먼저다(FAQ) — 기절이면 공격도 '악명으로 대체'도 일어나지 않는다.
                if (Villain.Stunned)
                {
                    Villain.Status &= ~Status.Stunned;
                    Say($"{Josa.Iga(Villain.Name)} 기절 상태라 공격하지 못합니다. (기절 제거) ({source})");
                    Ui.Animate(AnimKind.Status, Villain.Uid, "기절!");
                    Ui.Refresh();
                    Ui.Pause(320);
                    return;
                }
                int inf = Villain.Def.Code == "02003a" ? 3 : Villain.Def.Code == "02002a" ? 2 : 1;
                Say($"{Josa.Eun(Villain.Name)} 공격하는 대신 범죄 조직에 악명 카운터 {inf}개를 놓습니다. ({source})");
                AddInfamy(inf);
                Ui.Refresh();
                return;
            }
            // 웨이브3 GMW 재검사 — 네뷸라 기법 '특수'는 카드 효과로 인한 활성화에서도 처리한다
            //  (빌런 페이즈 활성화와 같은 순서: 기절 판정보다 먼저).
            GmwBeforeVillainActivation(Villain, Active, 1);
            // v3.0 — 에보니 모의 강제 난입(주문 카운터 제거)은 활성화 앞에서 처리한다.
            // 웨이브4 재검사 C — 공격 활성화임을 알려 기절 취소 판정을 종류로 가른다.
            MtsBeforeVillainActivation(Villain, Active, 1);
            if (GameEnded || Villain == null) return;
            if (Villain.Stunned)
            {
                Villain.Status &= ~Status.Stunned;
                Say($"{Josa.Iga(Villain.Name)} 기절 상태라 공격하지 못합니다. (기절 제거)");
                Ui.Animate(AnimKind.Status, Villain.Uid, "기절!");
                Ui.Refresh();
                Ui.Pause(320);
                return;
            }
            // 스파이럴 [[도주]] 면 강제 난입 — 카드 효과 공격도 암약으로 대체된다.
            if (IsSpiralScenario && W66SpiralEscaped && !IsTextBlanked(Villain))
            {
                Say($"{Villain.Name}: [[도주]] 면이라 공격 대신 암약합니다. ({source})");
                if (skipBoost) SkipBoostForScheme = true;   // 묶음3 B13 — 부스트 금지는 대체된 암약에도 이어진다
                VillainScheming(source);
                return;
            }
            // 코어 확인 필요 정리 — 거미줄 포획(01009)은 "would attack" 강제 난입이라
            // 카드 효과로 인한 빌런 공격도 대체한다(전에는 빌런 페이즈 활성화에서만 검사했다).
            // 대체된 공격은 개시되지 않으므로 스파이더센스도 발동하지 않는다(RRG Appendix IV).
            if (TryWebTrap(Villain)) return;
            // v3.16.14 — 은신 슈트(50035b): 카드 효과 공격도 대신 암약한다.
            if (!Villain.Stunned && W91StealthSchemesInstead(Villain))
            {
                if (skipBoost) SkipBoostForScheme = true;   // 묶음3 B13 — 부스트 금지는 대체된 암약에도 이어진다
                VillainScheming(source);
                return;
            }
            // Wave 9 — 투명 장비(51019): 카드 효과 공격도 대신 암약한다.
            if (!Villain.Stunned && W95InvisibilitySchemesInstead(Villain))
            {
                if (skipBoost) SkipBoostForScheme = true;   // 묶음3 B13 — 부스트 금지는 대체된 암약에도 이어진다
                VillainScheming(source);
                return;
            }
            // 구간55 E5 — 모방 형태(56035): 카드 효과 빌런 공격도 대신 암약한다.
            //   동료가 직접 대상인 공격은 "당신을 공격"이 아니므로 대체하지 않는다.
            //   본문 무효 검사는 W101ImitationSchemesInstead 안에서 한다.
            if (targetedAlly == null && !Villain.Stunned && W101ImitationSchemesInstead(Villain, Active))
            {
                if (skipBoost) SkipBoostForScheme = true;   // 묶음3 B13 — 부스트 금지는 대체된 암약에도 이어진다
                VillainScheming(source);
                return;
            }
            // 구간59 E2 — 카드 효과 공격도 활성화다(RRG ACTIVATION): 밀도 제어(57050) 강제 난입.
            W104BeforeVisionActivation(true);
            W94ZemoActivationInterrupt();   // v3.16.14 — 가면 벗음 제모 ★ 강제 난입(부스트 계산 앞)
            // Wave 11 구간 C — 킹핀 1면은 공격 대신 암약한다(카드 효과 공격도).
            // 구간63 P5 — "당신을 공격할 때"라 동료가 직접 대상인 공격은 대체하지 않는다.
            if (targetedAlly == null && W113KingpinSide1(Villain) && !IsTextBlanked(Villain))
            {
                Say($"{Villain.Name}: 뒤에서 조종하는 면이라 공격 대신 암약합니다. ({source})");
                if (skipBoost) SkipBoostForScheme = true;   // 묶음3 B13 — 부스트 금지는 대체된 암약에도 이어진다
                VillainScheming(source);
                return;
            }
            // 웨이브7 검수 B — 호프를 붙잡은 자(40105): 카드 효과 공격도 암약으로 대체된다.
            if (W72VillainMustSchemeInstead())
            {
                Say($"{Villain.Name}: 공격하려 할 때 대신 암약합니다. ({source})");
                if (skipBoost) SkipBoostForScheme = true;   // 묶음3 B13 — 부스트 금지는 대체된 암약에도 이어진다
                VillainScheming(source);
                return;
            }
            if (W6PhasedAndConfusedCancels(Villain)) { Ui.Refresh(); return; }
            // 스파이더센스(01001a) — 카드 효과 공격도 "빌런이 공격을 개시"에 포함된다.
            if (OfferSpiderSenseInterrupt()) { Ui.Refresh(); return; }   // 휘감는 촉수 — 공격 취소
            if (GameEnded) return;
            // 구간5 재검수 — 모킹버드도 개시 시점에 제시한다(드론 배치·캉 선택·약탈자
            // 난입·선제타·샌드맨 간접 공격보다 먼저).
            // 2026-12-24 사용자 정정 — 모킹버드는 공격 취소가 아니라 이 공격의 모든
            // 피해 방지다. 사용해도 공격은 그대로 진행된다: 부스트 공개·해결, 방어자
            // 선언, 방어되지 않은 공격 판정, 공격 뒤 반응, 활성화 뒤 정리(인피니티
            // 건틀렛·동상 회수·확립된 지배력 등) 전부 정상 처리하고 피해만 0이 된다.
            // 옛 구간21·23 재검수(건틀렛·확립된 지배력 미처리)는 이 정정으로 폐기됐다.
            if (targetedAlly == null && !W72VillainAttackHitsHope())
                OfferMockingbirdAtInitiation(Villain);
            // v3.15.5 — 울트론 (II): 카드 효과로 인한 공격에서도 드론을 놓고 공격력 +1.
            int ultronDroneBonus = UltronPreAttackDroneBonus(source);
            // 히스테리 — 그린 고블린이 공격할 때 부스트 카드를 1장 더 받는다.
            // v3.15.7 — 하이드라 제트 병사(04146) ★부스트: "그 공격에는 부스트 카드를 주지 않습니다."
            // 뒷면 부스트 카드(청부업자·위협으로 받은 것)도 이 공격 활성화에 쓴다.
            // 웨이브2 재검사 — 최고 전략가(04134)는 "When Red Skull activates"라
            //  카드 효과로 인한 공격 활성화에도 추가 부스트를 준다(빌런 페이즈 활성화와 동일).
            // 웨이브3 GMW 재검사 — 로난 추가 부스트(파워 스톤 조종자 상대)도 카드 효과 공격에 붙는다.
            int w113Atk = W113BeforeEnemyAttack(Villain);   // Wave 11 구간 C — 킹핀 추가 부스트/압살·선두 원거리(부스트 계산 앞)
            int boostN = skipBoost ? 0 : 1 + ExtraBoostCards() + Wave1ExtraBoostCards() + VillainExtraBoostCards + V311VillainExtraBoost(Villain) + GmwExtraBoostFor(Villain, Active) + W112VillainAttackExtraBoost();   // Wave 11 — 판돈 올리기·전기 충전 추가 부스트
            VillainExtraBoostCards = 0;
            if (skipBoost) Say("이번 공격에는 부스트 카드를 주지 않습니다.");
            W83BeforeVillainAttack(Villain);   // 웨이브8 검수 — 카드 효과 공격도 강제 난입
            Card w111VillainAttacker = Villain;
            PlayerState w111Redirected = W111OfferEnemyAttackInterrupts(Villain, Active);   // Wave 11 — 주목 끌기·강력한 펀치·홀로 맞서기·예민한 청각(부스트 공개 전)
            if (w111Redirected != null) targetedAlly = null;   // 잔존 근사 23 — 청각 전환이 동료 직접 대상보다 우선
            if (GameEnded || Villain == null) { ClearPendingDefenseLabelPreAttack(w111VillainAttacker); W111RestoreHearingRedirect(w111VillainAttacker); return; }
            // 구간5B — 부스트 공개는 방어자 선언 뒤로 미룬다.
            int boostNDeferred = boostN;
            int droneBonusDeferred = ultronDroneBonus;
            int atkBonusDeferred = atkBonus;
            DeferAttackBoost(Villain, boostNDeferred, () => DrawBoostCards(boostNDeferred, source, BoostKind.Attack, VillainAtk + droneBonusDeferred + atkBonusDeferred, boostForbidden: skipBoost)
                + SmBoostIconsAfterDraw(source), skipBoost);   // v3.3 베놈: 아이덴티티의 뒷면 부스트 카드
            int dmgBefore = Identity != null ? Identity.Damage : 0;
            MachineGunDamageToIdentityThisAttack = 0;
            // v3.15.10 — 캉 (I)·(III) 강제 난입: 카드 효과로 인한 공격에서도 '위협 1 또는 공격 +2'를 묻는다.
            int v192KangAtk = (IsKang && Villain != null && Villain.Def != null) ? V192KangAttackChoice() : 0;
            // v3.15.19 — 선제 공격(05014)은 부스트 카드가 공개될 때 쓰는 난입이라 카드 효과로 인한
            //  빌런 공격에서도 제시한다. (전에는 빌런 페이즈 활성화에서만 제시됐다.)
            // v3.16.1 — 약탈자 빌런 7명의 강제 난입(공격 +2 또는 대체 효과).
            int w72MarauderAtk = W72MarauderAttackInterrupt(Villain, source);
            // 구간54 E10 — 비참한 로키(55032a) 활성화 강제 난입은 카드 효과 공격에도 적용한다
            // (기절·암약 대체 검사를 지난 뒤라 활성화가 실제로 개시된 경우에만 덱을 버린다).
            int totalAtk = Math.Max(0, (VillainAtk + ultronDroneBonus + SmTakeAttackBonus() + v192KangAtk + atkBonus + w72MarauderAtk + W99WretchActivationBonus(Villain)) + W111EnemyAtkDelta(Villain) + w113Atk);   // 구간5B — 부스트 아이콘은 공개 시점에 더한다
            LastVillainAttackMade = true;
            // 웨이브3 GMW 재검사 — 광신(16110)의 압살도 카드 효과 공격에 붙는다(관통은 AttackHasPiercing이 본다).
            bool fanaticismOverkill = Villain.Attachments.Any(a => a.Def.Code == "16110" && a.Counters > 0 && !IsTextBlanked(a));
            // 웨이브4 재검사 C — 건틀렛은 부스트 ★ 해결 뒤에 처리한다.
            MtsDeferGauntlet = true;
            // 웨이브4 재검사 — 프록시마의 창(21103) 압살도 카드 효과 공격에 붙는다.
            // 웨이브5 재검사 C — 27122 ★부스트면 이 공격은 간접 피해다.
            // 모킹버드 예약은 이 공격의 피해 분기 안에서만 이어받을 수 있다.
            BeginMockingbirdClaimScope();
            try
            {
            // 2026-12-29 — RRG Indirect Damage: "If an enemy's attack deals indirect damage, the indirect
            //   damage is dealt during step four of the enemy activation (after players have the opportunity
            //   to defend against the attack)." 샌드맨 (I)(II) '모래 폭격'과 ★부스트 27122 전환은 카드 효과 공격도
            //   일반 빌런 공격과 같은 방어 흐름(방어 선택 → 부스트 공개 → 기본 방어면 DEF 차감 → 남은 피해만
            //   간접 배정)을 탄다. AttackPlayerCore가 공격자 규칙을 보고 _indirectAttackToAssign을 세운다.
            // 웨이브7 검수 C — 시니스터의 최후 (3B): 호프를 공격하되 다른 캐릭터가 방어할 수 있다.
            Card w72Target = w111Redirected == null && W72VillainAttackHitsHope() ? W72Hope : null;
            if (w72Target != null) Say($"{Josa.Iga(Villain.Name)} 호프 서머스를 공격합니다. (피해 {totalAtk})");
            // 웨이브5 재검사 C — 27122 ★부스트 전환은 부스트 공개 지점(RevealPendingAttackBoost)에서 판정한다.
            //   여기까지 남아 있는 값은 부스트가 이미 공개된 레거시 경로일 때만 쓰인다 — 이번 공격만의 표시로 소비하고
            //   공격이 끝나면 되돌린다.
            bool preConvertedIndirect = SmBoostIndirectAttack;
            SmBoostIndirectAttack = false;
            bool prevIndirectAssign = _indirectAttackToAssign;
            Card prevIndirectAssigner = _indirectAttackAssigner;
            if (preConvertedIndirect) { _indirectAttackToAssign = true; _indirectAttackAssigner = Villain; }
            try { AttackPlayer(totalAtk, overkill || fanaticismOverkill || EnemyAttackHasOverkill(Villain), stunOnDamage, source, true, Villain, w72Target ?? targetedAlly); }
            finally
            {
                W72ForceOverkillNextAttack = false;
                MtsDeferGauntlet = false;
                _indirectAttackToAssign = prevIndirectAssign;
                _indirectAttackAssigner = prevIndirectAssigner;
            }
            if (w72Target != null) W72CheckHope();
            // 샌드맨 (I)(II) 모래 폭격 — 카드 효과 공격도 간접 피해. 아이덴티티가 이 공격으로 피해를 받았으면 밀려드는 모래.
            // 모킹버드·방어·간접 배정으로 아이덴티티가 피해를 받지 않았으면 발동하지 않는다.
            if (IsSandmanScenario && Villain != null &&
                (Villain.Def.Code == "27061" || Villain.Def.Code == "27062") &&
                Identity != null && Identity.Damage > dmgBefore && !GameEnded)
                SmSurgingSands("모래 폭격");
            // 샌드맨 (III) 모래 파도 — 아이덴티티가 피해를 받았으면 밀려드는 모래.
            // 모킹버드로 피해가 방지됐으면 피해를 받지 않았으므로 발동하지 않는다.
            if (IsSandmanScenario && Villain != null && Villain.Def.Code == "27063"
                && Identity != null && Identity.Damage > dmgBefore && !GameEnded)
                SmSurgingSands("모래 파도");
            }
            finally { EndMockingbirdClaimScope(); }
            // 광신 — 공격이 끝날 때 분노 카운터 1개 제거.
            if (Villain != null)
            {
                Card fan = Villain.Attachments.FirstOrDefault(a => a.Def.Code == "16110" && a.Counters > 0 && !IsTextBlanked(a));
                if (fan != null)
                {
                    fan.Counters--;
                    Say($"광신: 분노 카운터 1개 제거 (남은 {fan.Counters})");
                    // 구간15 E6 — Uses: 마지막 카운터를 제거하면 버린다.
                    if (fan.Counters <= 0) DiscardFromPlay(fan, "광신 분노 소진");
                }
            }
            bool dealt = Identity != null && Identity.Damage > dmgBefore;
            Card attackingVillain = Villain;
            ResolveBoostEffects(dealt || LastAttackDamagedCharacter != null);
            W112AfterVillainAttack();   // Wave 11 — 판돈 올리기 정리·에너지 개틀링건 재공격·해머헤드 기절
            W111AfterEnemyAttack(attackingVillain);   // Wave 11 — 청각 보정 해제(간접 경로 포함)
            W83AfterVillainAttack(attackingVillain);   // 웨이브8 검수 — 카드 효과 공격 뒤 강제 반응·기사 카운터
            W72AfterVillainAttack();   // 웨이브7 검수 C — 던져진 물체(40157)
            // 시니스터 식스 — 카드 효과 공격(고통의 동업 등)도 공격 후 강제 반응·활성 카운터 이동.
            if (!GameEnded) SmSinisterSixAfterAttack(attackingVillain, dealt);
            // 웨이브4 재검사 C — 건틀렛 강제 반응 + 스톤의 지배자 버림(활성화 끝).
            if (!GameEnded) MtsResolveGauntlet();
            MtsAfterVillainActivationEnd();
            // 동력 건틀릿(04074)은 공격 피해 기준 — 기관총(04064) 간접 피해만 받았으면 발동하지 않는다.
            Wave2AfterVillainAttack(Identity != null && Identity.Damage - dmgBefore > MachineGunDamageToIdentityThisAttack);
            V311AfterVillainAttack(Villain, dealt);   // 웨이브2 재검사 — 최고 전략가(04134)·미래 무기(11015) 정리
            // v3.15.6 — 카드 효과로 인한 빌런 공격에도 '공격한 뒤' 강제 반응을 발동한다
            //  (호박 폭탄 02021·02034 폭발 · 그린 고블린 02014~02016의 위협).
            AfterVillainAttackWave1(dealt, Villain != null ? Villain.Def.Ko : source);
            if (GameEnded) { Ui.Refresh(); return; }
            // v3.15.5 — 울트론 (I): 공격한 뒤 강제 반응(카드 효과 공격에서도 발동).
            UltronAfterAttackResponse();
            // 돌진(01099) — "At the end of this attack, discard Charge."
            // 빌런 활성화 경로(VillainPhase)만 버리고 있어 카드 효과 공격(쇄도·습격 등) 뒤에는 남았다.
            if (Villain != null && Villain.Attachments.Any(a => a.Def.Code == "01099"))
            {
                Card charge = Villain.Attachments.First(a => a.Def.Code == "01099");
                Villain.Attachments.Remove(charge);
                ToEncounterDiscard(charge);
                Say("돌진을 버립니다.");
            }
            // 웨이브6 검수 A — 멈출 수 없는 힘(32028)은 카드 효과 공격이 끝나도 버린다.
            if (LastVillainAttackMade && Villain != null) W6AfterEnemyAttack(Villain);
            // 웨이브4 재검사 — 직접 공격(21105)은 카드 효과로 인한 공격이 끝나도 버린다.
            if (LastVillainAttackMade && Villain != null) MtsAfterVillainActivatedAttack(Villain);
            Wave2AfterVillainActivation();   // 웨이브2 재검사 — 카드 효과 공격도 활성화다(업소빙 맨 III)
            // 웨이브5 재검사 C — 카드 효과 공격 뒤에도 베놈 고블린·폭탄·글라이더·이온 부츠가 발동한다.
            if (!GameEnded) SmVenomGoblinAfterActivation();
            if (!GameEnded) SmAfterVillainAttackedPlayer(dealt, Villain != null ? Villain.Def.Ko : source);
            // 웨이브6 검수 C — 카드 효과 공격 뒤에도 매그니토 자석 카운터·맨션 빌런 강제 반응이 발동한다.
            if (!GameEnded && attackingVillain != null) W6AfterVillainAttackedResponse(attackingVillain, dealt);
            GmwAfterVillainActivated();      // 웨이브3 재검사 — 드랭 (III)은 카드 효과 공격 뒤에도 충전
            // 구간23 E8 — 카드 효과로 인한 빌런 공격도 활성화라 확립된 지배력(24007)이 발동한다.
            if (!GameEnded && attackingVillain != null) HoodAfterVillainActivated(attackingVillain);
            HoodAfterEnemyActivated(Villain, dealt, true);   // 재검사 — 그림 형제 계열 장착(24019~24022)
            if (!GameEnded) W114AfterVillainActivates(Active);   // Wave 11 중앙 검수 — "이제 열받았어!"(61012) 카드 효과 공격 활성화 뒤에도
            if (!GameEnded && LastAttackTargetedYou) W65OfferBishop();   // 구간35 P4 — 실제로 당신을 공격한 경우만
            if (!GameEnded) W66AfterVillainAttack(dealt, Identity != null ? Identity.Damage - dmgBefore : 0);   // 마고그 평점
            if (!GameEnded) W66SpiralAfterActivation();   // 스파이럴 [[궁지]] 면 순간이동 카운터
            // 전수조사 구간12 — 카드 효과 공격도 활성화다(크기 증가·동상 회수).
            if (LastVillainAttackMade && attackingVillain != null)
            {
                V192AfterEnemyActivation(attackingVillain);
                W81AfterEnemyActivation(attackingVillain);
            }
            W111RestoreHearingRedirect(attackingVillain);   // 잔존 근사 23 — 청각 대상 전환 복원
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 하수인

        /// <summary>
        /// 뮤타젠 방출(02017/02017b) — "[[고블린]] 하수인과 교전 중이 아닌 각 플레이어는 조우 덱에서
        /// 카드 3장을 버리고, 이렇게 버린 첫 [[고블린]] 하수인을 자신과 교전하도록 플레이에 놓는다."
        /// v3.13.3 — 버리는 것과 공개하는 것은 다르다. 3장은 **버리기만** 하고(공개 효과 없음),
        /// 그중 첫 번째 [[고블린]] 하수인 1장만 교전 상태로 놓는다(나머지 하수인은 버린 더미에 남는다).
        /// 현재 플레이어(Active) 기준으로 처리한다.
        /// </summary>
        public void ResolveMutagenFormulaDiscard(string reason)
        {
            if (GameEnded) return;
            Card first = null;
            bool engaged = Minions.Any(m => m != null && m.Def != null && m.EngagedWith == Active && HasTrait(m, "Goblin"));
            if (engaged)
            {
                Say($"{reason}: 이미 [[고블린]] 하수인과 교전 중이라 버리지 않습니다. ({Active.Label})");
                return;
            }
            for (int i = 0; i < 3 && !GameEnded; i++)
            {
                Card top = TopEncounter();
                if (top == null) break;
                ToEncounterDiscard(top);
                Say($"{reason}: 조우 덱 맨 위 {Josa.Eul(top.Name)} 버립니다. (앞면 공개 아님)");
                if (first == null && top.Def.Kind == CardType.Minion && HasTrait(top, "Goblin")) first = top;
            }
            if (first == null)
            {
                Say($"{reason}: 버린 3장에 [[고블린]] 하수인이 없습니다.");
                return;
            }
            EncounterDiscard.Remove(first);
            first.Zone = Zone.Play;
            PutMinion(first, false);   // v3.15.8 — 02017 "put ... into play engaged with them": 공개 아님
            Say($"{reason}: 버린 카드 중 첫 [[고블린]] 하수인 '{first.Name}'만 교전 상태로 놓습니다.");
        }

        /// <summary>
        /// v3.15.15 — RRG v1.8 Unique Icon p.45: 플레이 중(플레이어 플레이 영역·하수인·부가 음모·
        /// 빌런 및 그 부착물·아이덴티티)과 매칭되는 고유 조우 카드는 플레이에 들어올 수 없다.
        /// 들어오려던 카드는 조우 버린 더미로 보내고 진입 효과는 무시한다. 공개 중이었다면
        /// 공개한 플레이어에게 뒷면 조우 카드 1장을 대체 지급한다.
        /// 네메시스 하수인 예외(과거의 그림자 — CoreEncounterHandlers.cs 01190)는 그쪽이
        /// PutMinion 호출 전에 같은 이름 검사를 하고 따로 빼 두므로 이 검사에 닿지 않는다.
        /// 언론 보도(_revealRepeat)로 이미 필드에 있는 카드를 다시 해결하는 경우는 진입이
        /// 아니라 재해결이므로 차단하지 않는다.
        /// </summary>
        /// <returns>중복으로 진입이 차단됐으면 true(호출부는 그대로 종료할 것).</returns>
        private bool BlockDuplicateUnique(Card c, bool isRevealed)
        {
            if (c == null || c.Def == null || !c.Def.Unique) return false;
            if (c.Def.Kind == CardType.Villain) return false;   // 고유 규칙은 빌런 외 조우 카드에 적용
            if (_revealRepeat) return false;
            if (!EncounterUniqueInPlay(c)) return false;
            ToEncounterDiscard(c);
            Say($"{Josa.Eun(c.Name)} 고유 카드입니다. 같은 카드가 이미 플레이 영역에 있어 진입하지 못하고 버립니다.");
            if (isRevealed) Wave3GiveFacedownEncounter(Active, $"{c.Name} (고유 중복)");
            return true;
        }

        /// <summary>
        /// 이 고유 카드와 매칭되는 카드가 이미 플레이 영역에 있는가.
        /// 플레이어 플레이 영역·부착물·아이덴티티는 DuplicateUniqueInPlay 가 보고,
        /// AllPlay(플레이어 Play만)에 안 들어가는 하수인·부가 음모·빌런 및 그 부착물은 여기서 본다.
        /// 자기 자신(언론 보도 재해결 등 이미 필드에 있는 경우)은 제외한다.
        /// </summary>
        private bool EncounterUniqueInPlay(Card c)
        {
            // 봇 검수(2026-12-15) — DuplicateUniqueInPlay 가 플레이어 영역·하수인·부가 음모·
            // 빌런 부착물(뒷면 제외)까지 보게 됐으므로, 여기서는 빌런 본체 매칭만 더한다.
            // (빌런 본체는 플레이어 카드 진입에서는 예외지만, 조우 카드가 빌런과 같은 제목이면 막힌다.)
            if (DuplicateUniqueInPlay(c)) return true;
            if (Villain != null && !ReferenceEquals(Villain, c) && Villain.Def != null &&
                SameUniqueCardForTest(Villain.Def, c.Def)) return true;
            return false;
        }

        public void PutMinion(Card c)
        {
            PutMinion(c, true);
        }

        /// <summary>
        /// v3.15.8 — <paramref name="isRevealed"/>: 이번 배치가 조우 카드의 **공개**인가.
        /// 원작 RRG — 카드의 <b>When Revealed(공개될 때)</b> 능력과 '공개될 때' 키워드(쇄도·선동 등)는
        /// 그 카드가 공개될 때만 실행한다. 다른 카드의 효과로 <b>put into play</b>(찾아서 놓기·부스트로 내기·셋업)
        /// 된 경우에는 실행하지 않는다. 인자 없는 짧은 호출(`PutMinion(c)`)은 공개 경로다.
        /// </summary>
        public void PutMinion(Card c, bool isRevealed)
        {
            // 정리 3단계 항목14 — 등장 구간 전체를 교전 훅 연기 구간으로 감싼다.
            // PutMinion이 공개한 플레이어와 교전시키고 등장 핸들러가 첫 번째
            // 플레이어로 다시 맞추는 카드(블랙 스완 등)가 두 번 반응하지 않고,
            // 마지막 교전 상대 하나로 합쳐져 구간 끝에서 한 번만 해결된다.
            using (DeferEngagementHook())
                PutMinionCore(c, isRevealed);
        }

        private void PutMinionCore(Card c, bool isRevealed)
        {
            // 22028 가모라 — 강제 난입("이 하수인이 플레이 영역에 들어오려 할 때")이라
            // 고유 중복 차단보다 먼저 가모라 동료를 버린다. 동료가 남아 있으면 고유
            // 판정에 걸려 하수인 자체가 버려지고 동료 버리기가 영영 발동하지 않는다.
            if (!_revealRepeat) V311OnMinionEnter(c);
            // 네뷸라(18026)도 가모라(22028)와 같은 강제 난입("이 하수인이 플레이 영역에
            // 들어오려 할 때")이라 고유 중복 차단보다 먼저 네뷸라 동료를 버린다. 동료가
            // 남아 있으면 고유 판정에 걸려 하수인 자체가 버려지고 동료 버리기가 발동하지 않는다.
            if (c != null && c.Def != null && c.Def.Code == "18026" && !_revealRepeat)
            {
                PlayerState nebulaOwner = Players.FirstOrDefault(pl => pl.Play.Any(x => x.Def.Code == "18002"));
                if (nebulaOwner != null)
                {
                    Card nebulaAlly = nebulaOwner.Play.First(x => x.Def.Code == "18002");
                    using (As(nebulaOwner)) DiscardFromPlay(nebulaAlly, "네뷸라(하수인)");
                    Say("네뷸라: 플레이 영역의 네뷸라 동료를 버립니다.");
                }
            }
            if (BlockDuplicateUnique(c, isRevealed)) return;
            // 결정(2026-12-25) Elite 원작 판정: Elite는 특성이며 중복 차단 규칙이 없다.
            // 같은 이름 고유 중복만 위 BlockDuplicateUnique가 막고, 이름이 다른 Elite는
            // 썬더볼츠 여부와 무관하게 공존한다. Elite 부여로 2명이 돼도 이름이 다르면 허용.
            if (!_revealRepeat)
            {
                RemoveCardFromAllZones(c);   // 봇 검수 — 버린 더미 등 옛 구역 잔재 제거
                c.FaceDown = false;
                c.Zone = Zone.Play;
                c.MaxHp = c.Def.Hp * (c.Def.HpPerHero ? PlayerCount : 1);   // v3.15 — [per_hero] 인쇄 체력
                c.MaxHp += DroneTraitBonus(c);   // v3.15.5 — 울트론 (III): [[드론]] 하수인 체력 +1
                InitEntryCounters(c);   // v1.9.13 — 필드에 들어오는 카드는 인쇄된 기본 카운터로 시작한다
                // v3.3 — Wave 5의 '강인함' 인쇄 카드는 강인함 상태로 들어온다.
                if (c.Def.ToughOnEntry) c.Status |= Status.Tough;
                if (W113EscortKeyword(c, "tough")) c.Status |= Status.Tough;   // Wave 11 구간 C — 호위 차량(60130) 속도 3 이상 강인함
                // v3.4 — 범죄 급증(31037): [[범죄자]] 하수인은 쇄도를 얻는다.
                // v3.15.8 — 쇄도는 '공개될 때' 키워드다. 찾아서 놓기(put into play)에는 발동하지 않는다.
                if (isRevealed && c.Def.Faction == Faction.Encounter && W5FCriminalSurge(c)) Surge(c.Name);
                // 정리 3단계 항목14 — 필드를 떠났다 다시 들어오는 카드는 옛 교전
                // 상대가 남아 있을 수 있다(ResetCard가 지우지 않던 값). 같은
                // 플레이어와 다시 교전하면 세터가 변화 없음으로 봐 교전 반응이
                // 빠지므로, Minions에 넣기 전에 비워 새 교전으로 만든다.
                c.EngagedWith = null;
                Minions.Add(c);
                c.EngagedWith = Active;   // v2.0 Phase 2 — 공개한 플레이어와 교전한다(3.6)
                KangTagCardZone(c);   // 구간11 재검수 C — 교전 상대가 없어져도 진입 시간대로 귀속
                W95OfferTargetSpotter(c);   // Wave 9 — 표적 관측수(51038) 교전 난입
                W83OnMinionEntered(c, isRevealed);   // 웨이브8 검수 — 프렐레이트·유니바이크 교전, 동적 키워드
                // 큰 변경 1 — 예비 동작(25035)·일렉트로(31032) 등 "교전하면"
                // 반응은 교전 훅(EngagementHook)이 등장 말미에 한 번만 해결한다.
                W5FRefreshEnemyHp();      // v3.4 즈작스·일렉트로 체력 보정

                if (c.Def.Code == "01099") { /* 장착 카드 — 하수인 아님 */ }
                if (c.Def.Code == "01102") c.Status |= Status.Tough;   // 샌드맨
                if (W66MinionsAndAlliesTough) c.Status |= Status.Tough;   // v3.15 모조 러너(SF)
                if (c.Def.Code == "06029") c.Status |= Status.Tough;   // 서리 거인(강인함)
                if (c.Def.Code == "01120") c.Status |= Status.Tough;   // 무장 경비원
                if (c.Def.Code == "01143") c.Status |= Status.None;    // 고급 울트론 드론(경호는 데이터)
                Say($"{c.Name} 등장 (HP {c.MaxHp}, 공격 {c.Def.Atk})" + (MinionHasGuard(c) ? " · 경호" : ""));
                Ui.Animate(AnimKind.Banner, null, c.Name + " 등장!");
                Ui.Sound(SoundKind.Bad);
                W113AfterCharacterEntersPlay(c);   // Wave 11 구간 C — 빨래널기(60136b)
            }

            // v2.4 — 하수인 '등장' 효과(옛 switch)는 아래 OnWave1MinionEnter 가 새 시스템(팩 구분 없음)으로
            //   디스패치한다. 그래서 여기에 따로 부르지 않는다(두 번 실행 방지).
            W72GrantMinionToughness(c);   // 웨이브7 검수 C — 뮤턴트 반란(40189) 각 하수인 강인함
            W92OnMinionEntered(c);        // v3.16.14 — 바트록의 여단(50101) 각 하수인 강인함
            // 항목28 — 프리즘 가루(50052)·항공 엄호(56012)는 "하수인이 들어온 뒤"
            // 선택 반응이라 여기서 바로 제시하지 않고 신속(강제 반응) 뒤로 넘긴다
            // (아래 플러시 뒤 선택 반응 묶음).
            // 큰 변경 1 — 바트록·짜릿한 사랑·공격 자세 등 "교전하면" 반응은
            // EngagedWith 세터 교전 훅(EngagementHook)이 등장·직접 대입 경로
            // 모두에서 해결한다. 여기서 또 부르면 두 번 뜬다.
            if (!_revealRepeat && Minions.Contains(c)) W111OnMinionEngaged(c);   // Wave 11 — 교전 지정 뒤(확장 자리)
            // 가모라(22028) 동료 버리기는 강제 난입이라 진입 전(고유 차단 앞)에서 처리했다.
            OnWave1MinionEnter(c, isRevealed);
            OnWave2MinionEnter(c, isRevealed);
            SmAfterMinionEnter(c);   // v3.3 강인함·심비오트 괴수·모래 분신
            SmWristNavigatorEnter(c);
            // 큰 변경 1 — 27159 일렉트로 교전 강제 반응은 교전 훅이 맡는다.
            // v3.10 — 협동(Teamwork) · 농구장(강인함).
            W6AfterMinionEntered(c);   // 웨이브6 검수 C — 협동은 모듈러를 다른 시나리오에 넣어도 동작해야 한다
            // v2.0 Phase 3 — "각 플레이어"(4.3 A) 하수인의 공개 효과.
            DuoEachHeroMinionEnter(c, isRevealed);
            // Wave 10 — 지구 최강의 히어로들 키워드 공유·반란 히어로 사냥 (공개 효과 뒤, 신속 해결 전)
            if (!_revealRepeat && Minions.Contains(c)) W102MinionEntered(c, isRevealed);
            // Wave 10 — 국토 안보·영 어벤져스: 매 라운드 처음 공개되는 하수인 쇄도
            if (!_revealRepeat && isRevealed && Minions.Contains(c)) W104OnMinionRevealed(c);
            if (_revealRepeat) { Ui.Refresh(); return; }
            Ui.Refresh();
            // 큰 변경 1 — 등장 구간의 교전 반응(하수인 자체 강제·신속·매복·
            // 덤벼라!·예비 동작·공격 자세·패트리어트·짜릿한 사랑)을 여기서
            // 한 번만 해결한다. 공개 중이면 훅이 등급 순으로 대기 큐에 넣는다
            // (RRG p.38·p.5 4a).
            FlushPendingEngagements();
            // 항목28 — "하수인이 등장한 뒤" 선택 반응(호크아이 01066/03012·
            // 아이스맨 38010·프리즘 가루 50052·항공 엄호 56012·위도우의 이빨
            // 08010)은 신속(강제 반응, 키워드)과 같은 격발 시점이라 강제 반응이
            // 먼저 해결된다(RRG Appendix IV FAQ 08010과 같은 판정). 종전에는
            // 호크아이·아이스맨·프리즘 가루·항공 엄호가 플러시보다 먼저 떠서
            // 체력 2 이하 신속 하수인을 먼저 처치·기절시켜 신속 공격이
            // 일어나지 않았다. 공개 중에는 대기 큐 등급(강제 41 < 선택 42)이
            // 이 순서를 만들고, 공개 밖(놓기)에서는 아래 순서가 만든다.
            if (!TryDeferRevealResponse(TriggeredAbility.OptionalResponse(
                "호크아이", "하수인이 등장한 뒤",
                () => { OfferHawkeyeOnMinionEnter(c); return true; })))
                OfferHawkeyeOnMinionEnter(c);
            if (!TryDeferRevealResponse(TriggeredAbility.OptionalResponse(
                "아이스맨", "하수인이 등장한 뒤",
                () => { W65OfferIceman(c); return true; })))
                W65OfferIceman(c);
            if (Minions.Contains(c) &&
                !TryDeferRevealResponse(TriggeredAbility.OptionalResponse(
                    "프리즘 가루", "하수인이 등장한 뒤",
                    () => { if (Minions.Contains(c)) W91OnMinionEntered(c, isRevealed); return true; })))
                W91OnMinionEntered(c, isRevealed);
            if (Minions.Contains(c) &&
                !TryDeferRevealResponse(TriggeredAbility.OptionalResponse(
                    "항공 엄호", "하수인이 등장한 뒤",
                    () => { if (Minions.Contains(c)) W101OnMinionEngaged(c); return true; })))
                W101OnMinionEngaged(c);
            if (!TryDeferRevealResponse(TriggeredAbility.OptionalResponse(
                "위도우의 이빨", "하수인이 등장한 뒤",
                () => { OfferPreparationMinionEnter(c); return true; })))
                OfferPreparationMinionEnter(c);
        }

        /// <summary>
        /// 토르 "덤벼라!"(06001a) — 하수인과 교전하게 된 뒤 카드 2장 (페이즈당 1회).
        /// PutMinion에서 분리했다: 공개 중에는 대기 큐에 담아 공개가 끝난 뒤 해결한다(v3.15.16).
        /// </summary>
        internal bool OfferThorBringItOn()
        {
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). Wave1BPhaseUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (HeroDef == null || HeroDef.Code != "06001a" || Form != Form.Hero || HeroTriggersBlocked) return false;   // v3.5 27153
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("06001a", "have-at-thee"), Identity, Active)) return false;
            // 원문은 선택 반응(Response)이다 — 자동 발동하면 단계당 1회 한도를 원치 않게 소모한다.
            var p = new ChoicePrompt
            {
                Title = "덤벼라!",
                Message = "하수인과 교전했습니다. 카드 2장을 뽑을까요? (단계당 1회)",
                PreviewCode = "06001a",
                CancelLabel = "넘어간다"
            };
            p.Add("카드 2장을 뽑는다");
            if (Choose(p) != 0) return false;
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("06001a", "have-at-thee"), Identity, Active);
            Wave1BPhaseUsed = true;
            Say("덤벼라! 하수인과 교전해 카드 2장을 뽑습니다.");
            DrawToHand(2);
            return true;
        }

        /// <summary>
        /// 호크아이의 화살 반응(v1.8.7) — 코어본(01066)과 재판본(03012) 모두 반응한다.
        /// 하수인이 플레이 영역에 들어온 뒤 화살 카운터 1개를 제거하고 그 하수인에게 피해 2점.
        /// </summary>
        public void OfferHawkeyeOnMinionEnter(Card minion)
        {
            if (minion == null || GameEnded) return;
            // v3.15.19 — "After a minion enters play"라 다른 플레이어와 교전해 들어온 하수인에도
            //  반응한다. (전에는 지금 플레이어의 호크아이만 봤다.)
            foreach (Card hawk in AllPlay.Where(x => (x.Def.Code == "01066" || x.Def.Code == "03012") && x.Counters > 0).ToList())
            {
                if (GameEnded) break;
                if (!Minions.Contains(minion) || minion.Damage >= minion.MaxHp) break;   // 이미 처치됨
                ChoicePrompt hp = new ChoicePrompt
                {
                    Title = "호크아이",
                    Message = $"{Josa.Iga(minion.Name)} 등장했습니다. 화살 카운터를 써서 피해 2점을 줄까요? (남은 화살 {hawk.Counters})",
                    PreviewCode = hawk.Def.Code
                };
                hp.Add("화살을 쏜다 (피해 2)");
                hp.Add("넘어간다");
                if (Choose(hp) == 0)
                {
                    hawk.Counters--;
                    Say($"호크아이: 화살 카운터 1개 사용 → {minion.Name}에게 피해 2 (남은 화살 {hawk.Counters})");
                    DealDamage(minion, 2, false, "호크아이");
                }
            }
        }

        /// <summary>
        /// 신속(Quickstrike) 하수인은 필드에 나온 뒤 곧바로 공격한다(v1.8.7).
        /// 등장 연출이 끝나도록 화면을 한 번 갱신하고 잠깐 기다린 뒤에 공격한다.
        /// </summary>
        /// <summary>이 하수인이 지금 신속을 가졌는가(인쇄·부여 전부). 교전 훅의 격발 판정도 이걸 쓴다.</summary>
        public bool HasQuickstrike(Card minion)
        {
            if (minion == null || minion.Def == null) return false;
            return ((minion.Def.Quickstrike || minion.Def.Code == "01167" || minion.Def.Code == "02038" || minion.Def.Code == "03028") && !IsTextBlanked(minion)) || W6BrotherhoodQuickstrike(minion) // 구간5 재검수 — 하드코드 신속도 본문 무효면 없음
                || (minion.Def.Code == "27121" && SmSymbioteEnvironments().Count > 0)   // 웨이브5 재검사 C — 심비오트 환경이 있는 동안 신속
                || W72MarauderQuickstrike(minion)   // 웨이브7 검수 B — 뮤턴트 사냥꾼(40101) 신속 부여
                || (minion.Def.Code == "48027" && !IsTextBlanked(minion)) || W83HasQuickstrike(minion)   // 나이트크롤러 검수 — 아자젤 신속 / 웨이브8 검수 — 동적 신속
                || W92HasQuickstrike(minion)   // v3.16.14 — 포로 구출(3B) 전문가: 각 하수인 신속
                || W113EscortKeyword(minion, "quickstrike")   // Wave 11 구간 C — 호위 차량(60130) 속도 6 이상 신속
                || W66MinionsHaveQuickstrike;   // v3.15 모조 파일(호러)
        }

        public void ResolveQuickstrike(Card minion)
        {
            if (minion == null || GameEnded) return;
            // 교전 상대가 활성 플레이어가 아니면 그 플레이어 기준으로 공격한다
            // (교전 변경으로 신속이 격발한 경우 — RRG QUICKSTRIKE: 교전한 플레이어를 공격).
            if (minion.EngagedWith != null && !ReferenceEquals(minion.EngagedWith, Active))
            {
                using (As(minion.EngagedWith)) ResolveQuickstrike(minion);
                return;
            }
            // 39049 광신도 — 크라켄 신속은 강제 반응 완료(광신도 버림) 뒤에 호출부가 해결한다.
            if (W66IsQuickstrikeDeferred(minion)) return;
            if (!HasQuickstrike(minion)) return;
            if (!Minions.Contains(minion) || minion.Damage >= minion.MaxHp)
            {
                Say($"{Josa.Eun(minion.Name)} 이미 처치되어 신속 공격을 하지 않습니다.");
                return;
            }
            Ui.Refresh();
            Ui.Pause(420);      // 등장 슬라이드 + 텀 (v1.8.8 — 650 → 420)
            if (Form != Form.Hero) { Say($"신속: 일상 형태라 {Josa.Iga(minion.Name)} 공격하지 않습니다."); return; }
            Say($"신속: {Josa.Iga(minion.Name)} 곧바로 공격합니다.");
            SmMinionActivationProceeded = false;
            W94AgentActivation(minion); // 구간50 E8 — 신속 공격도 활성화(RRG ACTIVATION)
            MinionAttack(minion, false, false);   // 신속 공격(소진 상태여도 공격, 2026-12-24 결정)
            if (SmMinionActivationProceeded) MtsAfterMinionActivated(minion);   // 구간20 E5 — 신속 뒤 매구스 등
        }

        // ────────────────────────────────────────── 부가 음모

        public void PutSideScheme(Card c, string source)
        {
            PutSideScheme(c, source, true);
        }

        /// <summary>
        /// v3.15.8 — <paramref name="isRevealed"/>: 이번 배치가 공개인가(하수인과 같은 RRG 구분).
        /// 부가 음모의 '공개될 때' 능력은 공개 배치일 때만 실행한다.
        /// </summary>
        public void PutSideScheme(Card c, string source, bool isRevealed)
        {
            if (BlockDuplicateUnique(c, isRevealed)) return;
            if (!_revealRepeat)
            {
                RemoveCardFromAllZones(c);   // 봇 검수 — 조우/부가 음모 버린 더미 잔재 제거
                c.FaceDown = false;
                c.Zone = Zone.Play;
                InitEntryCounters(c);   // v1.9.13 — 부가 음모도 인쇄된 기본 카운터로 시작한다
                int threat = SideSchemeBaseThreat(c);
                // 코어 검수 B — 01107·01109·01125·01126·01161·01171·01176(+같은 문구의 08027)의
                // '공개될 때: 추가 위협 1[per_hero]'는 시작 위협이 아니라 카드 효과 배치다.
                // 전에는 시작 위협에 합산해 위협 방지 난입 창(이의 있습니다·큰 힘에는 큰 책임이)이
                // 열리지 않았고, 공개가 아닌 '놓기'에도 붙었다. 아래에서 PlaceThreat 로 분리한다.
                // (v1.9.14 — B1: 01128·01151 은 인쇄 텍스트에 [per_hero] 가 없어 제외.)
                // v3.15.9 — RRG 1.6: Hinder X는 카드가 '플레이에 들어올 때' 시작 위협 위에 X×인원을 '더한다'.
                //  전에는 팩별 표(GMW·SM·뮤턴트 제네시스)가 시작 위협을 Hinder 값으로 '덮어써' 16069·16113처럼
                //  표에 0으로 적힌 카드는 위협이 0이 되었고, MTS·후드·모조 등 다른 팩은 아예 빠져 있었다.
                threat += SideSchemeHinderThreat(c);
                c.Threat = threat;
                if (KangTimeSplit) c.Owner = Active; // 구간11 시간대 표시
                KangTagCardZone(c);   // 구간11 재검수 C — Owner가 지워져도 진입 시간대로 귀속
                SideSchemes.Add(c);
                SmWristNavigatorEnter(c);
                Say($"{c.Name} 등장 (위협 {c.Threat}/{SideSchemeBaseThreat(c)})");   // 웨이브1 검수 A — 분모도 인당 시작 위협 총량
                Ui.Animate(AnimKind.Banner, null, c.Name + " 등장!");
                Ui.Sound(SoundKind.Bad);
            }
            // 코어 검수 B — 위 '공개될 때: 추가 위협 1[per_hero]' 분리분. 공개 배치일 때만,
            // 위협 방지 난입 창이 열리도록 PlaceThreat 경유. 언론 보도 재해결(_revealRepeat)도
            // 다른 '공개될 때' 처리기와 같이 다시 실행한다.
            if (isRevealed && !GameEnded &&
                (c.Def.Code == "01107" || c.Def.Code == "01109" || c.Def.Code == "01125" ||
                 c.Def.Code == "01126" || c.Def.Code == "01161" ||
                 c.Def.Code == "01171" || c.Def.Code == "01176" || c.Def.Code == "08027"))
            {
                Say($"{c.Name}: 공개될 때 추가 위협 {KangSchemeScale} (1[per_hero])");
                PlaceThreat(c, KangSchemeScale, c.Name);
            }
            // '공개될 때' 처리기 — 언론 보도로 다시 해결할 때도 실행한다.
            // v2.0 Phase 3 — "각 플레이어"(4.3 A) 부가 음모는 2인 전용 처리기가 대신한다.
            bool duoEach = DuoEachPlayerSideScheme(c, isRevealed);
            if (duoEach) _duoEachSideSchemeHandled.Add(c);
            if (!duoEach)
            {
                OnWave1BSideSchemeEnter(c, isRevealed);
                OnWave2SideSchemeEnter(c, isRevealed);
            }

            // v2.4 — 코어·Wave 1 부가 음모의 '공개될 때' 효과는 등록 핸들러가 처리한다(옛 if·switch 자리).
            //   2인 "각 플레이어" 변형(duoEach)은 DuoCards 가 이미 처리했으므로 건너뛴다.
            if (!duoEach) Cards.CardSystem.TrySideSchemeEnter(this, c, Cards.CardSystem.CoreOnly, isRevealed);
            // v2.7 — 갤럭시의 수배자들 부가 음모 '공개될 때'.
            if (!duoEach) Cards.CardSystem.TrySideSchemeEnter(this, c, "gmw", isRevealed);
            if (!duoEach) Cards.CardSystem.TrySideSchemeEnter(this, c, "mojo", isRevealed);   // v3.15 모조매니아
            // 구간28 확정2 — 팩 핸들러가 등록만 되고 호출이 없어 피드백 루프(29036) 등이
            //   등장해도 아무 일도 없었다. 같은 패턴의 누락 팩을 전부 연결한다.
            if (!duoEach) Cards.CardSystem.TrySideSchemeEnter(this, c, "nova", isRevealed);
            if (!duoEach) Cards.CardSystem.TrySideSchemeEnter(this, c, "zzzax", isRevealed);
            if (!duoEach) Cards.CardSystem.TrySideSchemeEnter(this, c, "inheritors", isRevealed);
            if (!duoEach) Cards.CardSystem.TrySideSchemeEnter(this, c, "spdr", isRevealed);
            if (!duoEach) Cards.CardSystem.TrySideSchemeEnter(this, c, "ironspider_sinister", isRevealed);

            if (!duoEach) OnWave1SideSchemeEnter(c, isRevealed);
            W83AfterSideSchemeEntered(c, isRevealed);   // 웨이브8 검수 — 다크 라이더스 강인함·배경 환경 교체
            W5FRefreshEnemyHp();   // Wave 11 중앙 검수 — 조직 범죄(60174) 등장 시 기존 하수인 체력 +2 반영
            if (!_revealRepeat) Ui.Refresh();
        }

        /// <summary>
        /// v3.15.12 — 부가 음모의 시작 위협 기본값. 인쇄가 `N[per_hero]` 인 카드는 인원을 곱한다
        /// (지금은 MTS 9장 — 데이터에 인당 표기 플래그가 없어 코드 표로 가린다).
        /// </summary>
        public int SideSchemeBaseThreat(Card c)
        {
            if (c == null || c.Def == null) return 0;
            int per = MtsSideSchemeBasePerHero(c.Def.Code);
            if (per <= 0) per = GmwSideSchemeBasePerHero(c.Def.Code);   // 웨이브3 GMW 재검사
            if (per <= 0 && c.Def.Code == "39008") per = 4;   // 관중 열기 고조 4[per_hero]
            if (per <= 0 && c.Def.Code == "39016") per = 3;   // 스파이럴 추적 3[per_hero]
            if (per <= 0 && c.Def.Code == "44024") per = 3;   // 웨이브7 검수(44) — 위험하게 살아라 3[per_hero] (MarvelCDB base_threat_fixed=false)
            if (per <= 0 && c.Def.Code == "38026") per = 2;   // 웨이브6 로그 검수 — 미스티크의 계략 2[per_hero] (MarvelCDB)
            if (per <= 0 && c.Def.Code == "36032") per = 2;
            if (per <= 0 && c.Def.Code == "42017") per = 3;   // 코드42 검수 — 의료 지원 시작 위협 3[per_hero] (MarvelCDB)
            if (per <= 0 && c.Def.Code == "42026") per = 2;   // 코드42 검수 — 통째로 속기 시작 위협 2[per_hero] (MarvelCDB)
            if (per <= 0 && c.Def.Code == "40124") per = 3;   // 웨이브7 검수 B — 기세 축적 3[per_hero]
            if (per <= 0 && c.Def.Code == "40131") per = 3;   // 웨이브7 검수 C — 붙잡힌 호프 3[per_hero]
            if (per <= 0 && c.Def.Code == "40175") per = 2;   // 웨이브7 검수 C — 대뇌 소거 2[per_hero]
            if (per <= 0 && c.Def.Code == "41016") per = 3;   // 웨이브7 검수 — 함정 설치 시작 위협 3[per_hero] (MarvelCDB)   // 웨이브6 검수 — 모록의 지도자 시작 위협 인당 2 (MarvelCDB)
            // 웨이브6 검수 C — 인쇄 시작 위협이 3[per_hero]인 부가 음모(MarvelCDB base_threat_fixed=false · 카드 이미지 확인).
            if (per <= 0 && (c.Def.Code == "32144a" || c.Def.Code == "32144b" || c.Def.Code == "32145a" ||
                             c.Def.Code == "32158" || c.Def.Code == "32165" || c.Def.Code == "32168")) per = 3;
            // 웨이브7 검수(43) — 플레이어 부가 음모 3장 모두 시작 위협이 인당이다(이미지 확인).
            if (per <= 0 && c.Def.Code == "43018") per = 3;
            if (per <= 0 && c.Def.Code == "43021") per = 5;
            if (per <= 0 && c.Def.Code == "43039") per = 3;
            // 웨이브7 검수(40001~40070) — NeXt Evolution 플레이어 부가 음모 시작 위협은 인당이다
            // (MarvelCDB base_threat_fixed=false 확인. 40006 정화만 고정 5).
            if (per <= 0 && c.Def.Code == "40018") per = 3;   // 지원군 호출
            if (per <= 0 && c.Def.Code == "40019") per = 2;   // 탄약 장전
            if (per <= 0 && c.Def.Code == "40020") per = 2;   // 방어선 구축
            if (per <= 0 && c.Def.Code == "40027") per = 3;   // 지원 구축
            if (per <= 0 && c.Def.Code == "40054") per = 4;   // 경비 제거
            if (per <= 0 && c.Def.Code == "40059") per = 3;   // 초능력 훈련
            if (per <= 0 && c.Def.Code == "48033") per = 2;   // 나이트크롤러 검수 — 크레이지 갱 시작 위협 2[per_hero](실물 이미지)
            if (per <= 0 && c.Def.Code == "45126") per = 2;   // 웨이브8 검수 — 시간여행 소동 시작 위협 2[per_hero](MarvelCDB)
            // 웨이브8 별도 검수 확정 — 인당 시작 위협 누락 3장(실물/MarvelCDB base_threat_fixed=false).
            if (per <= 0 && c.Def.Code == "47016") per = 3;   // 제너레이션 X 시작 위협 3[per_hero]
            if (per <= 0 && c.Def.Code == "49020") per = 2;   // 신병 모집 시작 위협 2[per_hero]
            if (per <= 0 && c.Def.Code == "49029") per = 3;   // 뮤턴트 순교자 시작 위협 3[per_hero]
            if (per <= 0 && c.Def.Code == "46018") per = 2;   // 웨이브8 검수 — 압박 유지 시작 위협 2[per_hero](실물 인당 아이콘)
            if (per <= 0 && c.Def.Code == "50081") per = 2;   // v3.16.14 — 초인 유괴 시작 위협 2[per_hero]
            if (per <= 0 && c.Def.Code == "50095") per = 3;   // v3.16.14 — 경비실 장악 시작 위협 3[per_hero]
            if (per <= 0 && c.Def.Code == "51026") per = 3;   // Wave 9 — 지원 구축 시작 위협 3[per_hero]
            if (per <= 0 && c.Def.Code == "51041") per = 3;   // Wave 9 — 목숨을 건 승부 시작 위협 3[per_hero]
            // v3.16.14 — 구간 (c) 인당 시작 위협 부가 음모
            if (per <= 0 && (c.Def.Code == "50121" || c.Def.Code == "50127" || c.Def.Code == "50136" || c.Def.Code == "50140" || c.Def.Code == "50146")) per = 3;
            if (per <= 0 && c.Def.Code == "50135") per = 2;
            // Wave 9 재검수 — 시작 위협 인당 부가 음모(실물 인쇄 `N[per_hero]` 기준).
            //  MarvelCDB base_threat_fixed=false 를 인당 근거로 삼으면 안 된다:
            //  고정값인 55021·55061·55022·55045·55047·55048·55060 이 그 전제로 잘못 들어가
            //  2인전에서 곱해졌고, 인당인 50031·54029·54036 은 표에서 빠져 있었다.
            if (per <= 0 && (c.Def.Code == "50031" || c.Def.Code == "54029" || c.Def.Code == "54036")) per = 3;
            if (per <= 0 && c.Def.Code == "55006") per = 2;
            if (per <= 0 && c.Def.Code == "55046") per = 7;
            // 웨이브1 검수 A — 코어·웨이브1 부가 음모 인당 시작 위협(실물 인쇄 `N[per_hero]`, 데이터 baseThreat=인당값).
            //  표에 없어 2인전에서 절반으로 놓였다. 01128은 위 +PlayerCount 추가 목록과 무관하다(그쪽은 별도 추가 위협).
            // 전수조사 구간7 — 웨이브2(레드 스컬의 부상) 부가 음모 인당 시작 위협 전수 재점검
            //  (실물 인쇄 N[per_hero]·MarvelCDB base_threat_fixed=false, 데이터 baseThreat=인당값).
            //  고정값 04028·04055·04071·04107·04122·04140·04144는 넣지 않는다.
            if (per <= 0 && (c.Def.Code == "04070" || c.Def.Code == "04091" || c.Def.Code == "04108" ||
                             c.Def.Code == "04123" || c.Def.Code == "04143" || c.Def.Code == "04154")) per = 2;
            if (per <= 0 && (c.Def.Code == "04092" || c.Def.Code == "04124" || c.Def.Code == "04139" ||
                             c.Def.Code == "04141" || c.Def.Code == "04142")) per = 3;
            if (per <= 0 && (c.Def.Code == "02028" || c.Def.Code == "02046")) per = 1;
            if (per <= 0 && (c.Def.Code == "02009" || c.Def.Code == "02010" || c.Def.Code == "02011" ||
                             c.Def.Code == "02027" || c.Def.Code == "02041" || c.Def.Code == "05026" ||
                             c.Def.Code == "10027" || c.Def.Code == "01108" || c.Def.Code == "01150")) per = 2;
            if (per <= 0 && (c.Def.Code == "03027" || c.Def.Code == "09029" || c.Def.Code == "01127" ||
                             c.Def.Code == "01128" || c.Def.Code == "01149" || c.Def.Code == "01156" ||
                             c.Def.Code == "01166")) per = 3;
            // 웨이브4 검수 A — 후드·네뷸라 부가 음모 인당 시작 위협(실물 인쇄 `N[per_hero]`, 데이터 baseThreat=인당값).
            //  표에 없어 2인전에서 절반으로 놓였다. 24011·24064·25030은 인당이 아니라 넣지 않는다.
            if (per <= 0 && (c.Def.Code == "24023" || c.Def.Code == "22029")) per = 2;
            if (per <= 0 && (c.Def.Code == "24014" || c.Def.Code == "24042" || c.Def.Code == "24055" ||
                             c.Def.Code == "24056" || c.Def.Code == "24057" || c.Def.Code == "24058")) per = 3;
            if (per <= 0 && c.Def.Code == "24033") per = 5;
            // 웨이브5 검수 A — 시니스터 모티브·노바/아이언하트 부가 음모 인당 시작 위협(실물 인쇄 `N[per_hero]`, 데이터 baseThreat=인당값).
            //  표에 없어 2인전에서 절반으로 놓였다. 27068·27102a는 고정값이라 넣지 않는다.
            if (per <= 0 && c.Def.Code == "27176") per = 2;   // 골목 강도
            if (per <= 0 && (c.Def.Code == "27133" || c.Def.Code == "27177" || c.Def.Code == "27178" ||
                             c.Def.Code == "27179" || c.Def.Code == "28028")) per = 3;
            if (per <= 0 && c.Def.Code == "27180") per = 5;   // 잔해 구조
            if (per <= 0 && c.Def.Code == "27155") per = 6;   // 바보의 낙원
            // 웨이브6 검수 A — 부가 음모 인당 시작 위협(실물 인쇄 `N[per_hero]` 아이콘 직접 확인,
            //  데이터 baseThreat=인당값). 표에 없어 2인전에서 절반으로 놓였다.
            //  대조군 32071 의료 응급 상황(2)·32079 형제단(3)은 인당 아이콘이 없는 고정값이라 넣지 않는다.
            if (per <= 0 && (c.Def.Code == "32027" || c.Def.Code == "32057" ||
                             c.Def.Code == "33029" || c.Def.Code == "39059")) per = 2;
            if (per <= 0 && (c.Def.Code == "32104" || c.Def.Code == "32108" ||
                             c.Def.Code == "32119")) per = 3;
            if (per <= 0 && c.Def.Code == "32065a") per = 5;   // 의원 찾기
            if (per <= 0 && c.Def.Code == "39045") per = 6;    // 심부름 퀘스트
            // Wave 10 — 시작 위협 인당 부가 음모(실물 인쇄 `N[per_hero]`·헤더 대조).
            //  고정 3 + 방해 1[per_hero] 카드(56077 등)와 고정인 56025·56056은 넣지 않는다.
            if (per <= 0 && (c.Def.Code == "56072" || c.Def.Code == "56104" ||
                             c.Def.Code == "56149" || c.Def.Code == "56179" ||
                             c.Def.Code == "57012" || c.Def.Code == "57054" ||
                             c.Def.Code == "59022")) per = 3;
            if (per <= 0 && (c.Def.Code == "56128a" || c.Def.Code == "56206a" ||
                             c.Def.Code == "57039a" || c.Def.Code == "57081a")) per = 4;   // 편 가르기
            if (per <= 0 && (c.Def.Code == "58027" || c.Def.Code == "59028")) per = 2;
            // Wave 11 — 시작 위협 인당 부가 음모(실물 인쇄 확인. 감각 집중·긴장 완화·세상에서 가장 치명적인 사나이는 고정).
            if (per <= 0 && c.Def.Code == "60056") per = 3;   // 초능력 훈련 3[per_hero]
            if (per <= 0 && c.Def.Code == "60062") per = 2;   // 배후 조종자 2[per_hero]
            if (per <= 0 && c.Def.Code == "60113a") per = 8;   // 신뢰 구축 8[per_hero] (웨이브11 외부감사 §1-1, 실물 인당 아이콘 확인)
            // Wave 11 구간 C — 시작 위협 인당 부가 음모(실물 인쇄 확인).
            if (per <= 0 && c.Def.Code == "60173") per = 2;
            if (per <= 0 && (c.Def.Code == "60174" || c.Def.Code == "60199" || c.Def.Code == "60204")) per = 3;
            // Wave 11 구간 D·E — 시작 위협 인당 부가 음모(실물 인쇄 확인).
            if (per <= 0 && c.Def.Code == "61020") per = 4;   // 끝까지 추적하기 4[per_hero]
            if (per <= 0 && (c.Def.Code == "61021" || c.Def.Code == "61028" || c.Def.Code == "61039")) per = 3;
            if (per <= 0 && c.Def.Code == "62030") per = 3;   // 독기 어린 속삭임 3[per_hero]
            // Wave 11 구간 F·G — 시작 위협 인당 부가 음모(실물 인쇄 확인).
            if (per <= 0 && c.Def.Code == "63030") per = 3;   // 핸드에 맞는 주먹 3[per_hero]
            if (per <= 0 && c.Def.Code == "63034") per = 2;   // 이중 배신 2[per_hero]
            if (per <= 0 && c.Def.Code == "64029") per = 4;   // 강철 뱀 4[per_hero]
            // 전수조사 구간12 — 캉·앤트맨 부가 음모 인당 시작 위협(실물 인당 아이콘 확인).
            if (per <= 0 && (c.Def.Code == "11033" || c.Def.Code == "12026")) per = 2;
            if (per <= 0 && (c.Def.Code == "11023" || c.Def.Code == "11045" || c.Def.Code == "11050")) per = 3;
            // 전수조사 구간13 — 와스프·퀵실버 부가 음모 인당 시작 위협 2[per_hero](실물 인당 아이콘 확인).
            if (per <= 0 && (c.Def.Code == "13027" || c.Def.Code == "14025")) per = 2;
            // 전수조사 구간14 — 다음 진화(15024) 시작 위협 2[per_hero](실물 인당 아이콘 확인).
            if (per <= 0 && c.Def.Code == "15024") per = 2;
            // 캉 시간대 분리 중에는 각 게임 영역이 1인 스케일이라 전역 인원을 곱하지 않는다.
            return per > 0 ? per * KangSchemeScale : c.Def.BaseThreat;
        }

        /// <summary>
        /// v3.15.9 — 부가 음모가 플레이에 들어올 때 더하는 Hinder 위협(X × 플레이어 수).
        /// 원작 RRG 1.6: "When a card with the hinder X keyword <b>enters play</b>, place X threat on that card."
        /// (1.4의 'is revealed' 문구가 1.6에서 'enters play'로 개정됐다 — 공개·놓기·셋업을 가리지 않는다.)
        /// </summary>
        public int SideSchemeHinderThreat(Card c)
        {
            if (c == null || c.Def == null) return 0;
            int per = SideSchemeHinderPerHero(c.Def.Code);
            return per > 0 ? per * KangSchemeScale : 0;
        }

        /// <summary>
        /// v3.15.9 — 인쇄된 Hinder X 값(플레이어 1명당). 본문 파서(`CardDef.HinderPerHero`)를 먼저 쓰고,
        /// 파서가 못 읽은 카드는 GMW·MTS 표로 보완한다(표의 0·-1 은 'Hinder 없음'으로 본다).
        /// </summary>
        public int SideSchemeHinderPerHero(string code)
        {
            if (string.IsNullOrEmpty(code)) return 0;
            // Wave 9 재검수 — 꼭두각시 조종자(55061)의 방해 1[per_hero]는 전문가 모드 전용이다.
            //  본문 파서(Sm.cs)는 인쇄값을 조건 없이 읽으므로, 가산 여부는 여기서 난이도로 가린다.
            //  (데이터 hazard:1 은 인쇄 수렁 아이콘이라 그대로 둔다.)
            if (code == "55061" && !(Setup != null && Setup.Difficulty == Difficulty.Expert)) return 0;
            // Wave 11 — 신뢰 구축(60113a)의 방해 3[per_hero]도 전문가 모드 전용이다(55061과 같은 게이트).
            if (code == "60113a" && !(Setup != null && Setup.Difficulty == Difficulty.Expert)) return 0;
            // Wave 11 구간 C — 방해 표(본문 파서와 같은 값 명시).
            if (code == "60131" || code == "60185") return 1;
            if (code == "60180" || code == "60189") return 2;
            if (CardDatabase.All.TryGetValue(code, out CardDef d) && d.HinderPerHero > 0) return d.HinderPerHero;
            int per = GmwHinderPerHero(code);
            if (per > 0) return per;
            per = MtsHinderPerHero(code);
            return per > 0 ? per : 0;
        }

        /// <summary>장착 카드의 부착 대상을 고른다 — 빌런이 기본, 환경·하수인에 붙는 카드도 있다.</summary>
        public void AttachEncounter(Card c)
        {
            AttachEncounter(c, true);
        }

        /// <summary>
        /// v3.15.15 — <paramref name="isRevealed"/>: 이번 배치가 조우 카드의 **공개**인가.
        /// 공개가 아닌 찾아서 붙이기(인챈트리스의 유혹 25032 · 고급 글라이더 27136)는
        /// 인자 없는 호출이 공개 경로로 취급되는 기존 관례를 그대로 둔다 — 두 카드 모두
        /// 고유가 아니라서 고유 차단에는 닿지 않는다.
        /// </summary>
        public void AttachEncounter(Card c, bool isRevealed)
        {
            if (c == null) return;
            if (BlockDuplicateUnique(c, isRevealed)) return;
            // v1.9.13 — 어느 장착 경로로 가든(빌런·아이덴티티·하수인·환경·부가 음모) 인쇄 카운터로 시작한다.
            InitEntryCounters(c);
            if (V192AttachEncounter(c)) return;
            // v3.5 — 렉킹 크루 장착 11장: 인질(07005·07021·07036·07050)은 활성 빌런의 부가 음모에,
            //   나머지 무기는 해당 빌런에게 붙는다(예전에는 호출부가 없어 빌런에게만 붙었다).
            if (IsWreckingCrew && AttachWreckingCrew(c)) return;
            c.Zone = Zone.Play;
            // v2.4 — 장착 대상 선택은 등록 핸들러가 맡는다(옛 switch 자리·팩 구분 없이).
            //   붙이지 못했으면(false) 기본 경로(빌런 장착)로 넘어간다.
            //   예전 `AttachWave1` 이 이 자리보다 앞에서 같은 디스패치를 불렀다 — 두 번 실행되지 않게 한 곳으로 모았다.
            // 구간52 P7 — 픽서 강제 난입은 장착 핸들러보다 먼저다.
            if (W97TryRedirectTechAttach(c)) { GmwAfterAttachmentEnter(c); W113AfterAttachmentOrUpgradeEntersPlay(c); return; }
            if (Cards.CardSystem.TryAttach(this, c, null, isRevealed)) { GmwAfterAttachmentEnter(c); W113AfterAttachmentOrUpgradeEntersPlay(c); return; }
            AttachToVillain(c);
            // v2.7 — 갤럭시 [[기법]] 장착: 라운드 첫 장착은 쇄도.
            GmwAfterAttachmentEnter(c);
            W113AfterAttachmentOrUpgradeEntersPlay(c);   // Wave 11 구간 C — 전당포 대결(60137b)
        }

        public void AttachToVillain(Card c)
        {
            // 구간26 근사 A5 — 빌런이 플레이 영역에 없으면(시니스터 식스 전원 격파 등)
            // 장착할 곳이 없어 조우 버린 더미로 간다(널 참조 방지).
            if (Villain == null)
            {
                Say($"{c.Name}: 장착할 빌런이 없어 버려집니다.");
                c.Host = null;
                ToEncounterDiscard(c);
                return;
            }
            // Wave 9 — 픽서(53038) 강제 난입: 시나리오 고유 아닌 [[테크]] 장착은 픽서에게.
            if (W97RedirectTechToFixer(c)) return;
            c.Zone = Zone.Play;
            InitEntryCounters(c);   // v1.9.13 — 장착 카드의 인쇄 카운터(예: 크로스본즈의 기관총 탄약 2)
            c.Host = Villain;
            Villain.Attachments.Add(c);
            GmwClearStatusOnStalwartGain(c);   // 구간15 P4
            string who = Villain != null ? Villain.Def.Ko : "빌런";
            Say($"{Josa.Iga(c.Name)} {who}에게 장착됩니다." + (c.Def.Atk > 0 ? $" (공격 +{c.Def.Atk})" : ""));
            Ui.Animate(AnimKind.Attach, Villain.Uid, c.Def.Code);
            Ui.Sound(SoundKind.PlayCard);

            // 고체 음파 몸체 — 보복 1은 VillainRetaliate 로 처리
            Ui.Refresh();
            Ui.Pause(520);
        }

        // ────────────────────────────────────────── 배반

        /// <summary>덱 맨 위 카드를 버리고 그 카드를 돌려준다(덱이 비면 버린 더미를 재활용).</summary>
        public Card TopDiscardCandidate()
        {
            // 웨이브4 재검사 — 덱이 바닥나면 버린 더미 재섞기 + 뒷면 조우 카드 + 덱 리셋 반응
            // (소울 월드·진리의 보편 교회)까지 공용 경로로 처리한다.
            if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) return null;
            Card card = Deck[0];
            Deck.RemoveAt(0);
            // 거울의 미로 강제 난입 — 덱에서 조우 카드를 버리려 하면 대신 뒷면 조우 카드로 받고 1장 뽑는다.
            //  반환값은 버려진 카드로 취급하되 실제로는 뒷면 조우 카드가 됐음을 로그로 남긴다.
            if (SmMazeOfMirrorsInterrupt(card)) return card;
            ResetCard(card);
            card.Zone = Zone.Discard;
            Discard.Add(card);
            // v3.16 — 덱 맨 위에서 버려진 카드의 반응(잭팟! · 깊이 파기 · 화이트 폭스 · 페인티드 레이디).
            W71AfterDiscardFromTop(card);
            W101AfterDiscardFromTop(card);   // Wave 10 — 스크럴 비즈니스(56056) 아래에 뒷면으로
            return card;
        }

        /// <summary>덱 맨 위 카드를 버린다.</summary>
        public void DiscardTopCard(string reason)
        {
            Card top = TopDiscardCandidate();
            if (top == null) return;
            DiscardTopCardOne(top, reason);
        }

        /// <summary>
        /// v1.9.12 — 덱 맨 위에서 여러 장을 '한 번에' 버린다.
        /// (길을 치워라(07048)처럼 10장을 버리는 효과가 알림을 10번 띄우던 것을 1번으로 묶는다.)
        /// 버린 카드를 모아 로그 한 줄 + 알림 한 번으로 보여 주고, 버린 카드들을 돌려준다.
        /// </summary>
        public List<Card> DiscardTopCards(int count, string reason)
        {
            // 전수조사 구간7 — RRG v1.8 PLAYER DECK: 버리는 도중 덱이 비면 재셔플 뒤
            //  새 덱에서 더 버리지 않는다(뽑기는 계속, 버리기는 중단). 덱이 처음부터
            //  비어 있으면 재순환부터 하고 버린다(덱 소진 재순환은 원래 즉시 일어남).
            bool startedEmpty = count > 0 && Deck.Count == 0;
            if (startedEmpty) RefillPlayerDeckIfEmpty();
            bool refilled = startedEmpty && Deck.Count > 0;
            var gone = new List<Card>();
            for (int i = 0; i < count && Deck.Count > 0; i++)
            {
                Card top = TopDiscardCandidate();
                if (top == null) break;
                gone.Add(top);
            }
            // 아이콘 검사 문구 명시 — 시작부터 비어 재섞은 덱에서 버린 경우와
            // 도중 비어 멈춘 경우, 버릴 카드가 아예 없는 경우를 구분한다.
            bool stoppedEarly = gone.Count > 0 && gone.Count < count && Deck.Count == 0;
            string deckNote = (refilled ? " (덱이 비어 있어 재섞은 덱에서 버림)" : "")
                + (stoppedEarly ? $" (덱이 도중 비어 {count}장 중 {gone.Count}장만 버리고 멈춤 — 재섞은 덱에서 이어 버리지 않음)" : "");
            if (gone.Count > 0 && Deck.Count == 0) RefillPlayerDeckIfEmpty();
            if (gone.Count == 0)
            {
                if (count > 0)
                    Say($"{(string.IsNullOrEmpty(reason) ? "" : reason + ": ")}덱과 버린 더미가 모두 비어 버릴 카드가 없습니다.");
                return gone;
            }
            if (gone.Count == 1) { DiscardTopCardOne(gone[0], reason, deckNote); return gone; }
            string names = string.Join(", ", gone.Select(c => c.Name));
            Say($"{(string.IsNullOrEmpty(reason) ? "" : reason + ": ")}덱 맨 위 {gone.Count}장을 버립니다 — {names}{deckNote}");
            // Notify 그림은 첫 장만 연결되므로, 나머지 카드도 자원 아이콘까지
            // 본문에 장별로 적어 그림 없이도 검사 근거를 확인할 수 있게 한다.
            string lines = string.Join("\n", gone.Select(c => $"· {c.Name} (자원: {PrintedResourceLabel(c)})"));
            Ui.Notify("버린 카드",
                $"덱 맨 위 {gone.Count}장을 버렸습니다." + (string.IsNullOrEmpty(reason) ? "" : " (" + reason + ")")
                + deckNote + "\n" + lines + "\n(그림은 첫 장만 표시됩니다)",
                gone[0].Def.Code);
            return gone;
        }

        /// <summary>이미 덱에서 빼둔 카드 한 장의 알림(묶음 버리기에서 1장만 빠졌을 때).</summary>
        private void DiscardTopCardOne(Card top, string reason, string deckNote = "")
        {
            Say($"{(string.IsNullOrEmpty(reason) ? "" : reason + ": ")}{Josa.Eul(top.Name)} 버립니다. (자원: {PrintedResourceLabel(top)}){deckNote}");
            Ui.Notify("버린 카드", Josa.Eul(top.Name) + $" 덱 맨 위에서 버렸습니다. (자원: {PrintedResourceLabel(top)})" + (string.IsNullOrEmpty(reason) ? "" : " (" + reason + ")") + deckNote, top.Def.Code);
        }

        /// <summary>
        /// v3.15.17 — RRG v1.8 p.38 REVEAL 3~4단계: 배반은 '공개될 때' 능력(3단계)을 먼저 해결하고
        /// 그 뒤에 버린다(4단계). 전에는 첫 줄에서 바로 버려, 능력을 해결하는 동안 카드가 이미
        /// 버린 더미에 있었다. finally에서 버리되, 핸들러가 카드를 다른 곳으로 옮겼으면
        /// (게임에서 제거·플레이어 덱에 섞기·조우 덱으로 되돌리기·장착 등) 그 배치를 존중한다.
        /// 취소로 일찍 return해도 finally가 버린다(취소는 능력만 막고 공개 절차 4단계는 그대로 간다).
        /// </summary>
        public void ResolveTreachery(Card c)
        {
            try
            {
            // v3.0 — 코스믹 수호(21036)가 그 '공개될 때' 효과를 취소할 수 있다.
            if (MtsTryCosmicWard(c)) { Ui.Refresh(); return; }
            // v2.0 Phase 3 — "각 플레이어"(4.3 A) 배반 카드는 플레이어 순서로 각자 처리한다.
            if (DuoEachPlayerTreachery(c)) { Ui.Refresh(); return; }
            if (ResolveWave2Treachery(c)) { Ui.Refresh(); return; }
            if (ResolveWave1BTreachery(c)) { Ui.Refresh(); return; }
            if (ResolveCrewTreachery(c)) { Ui.Refresh(); return; }
            // v3.15.10 — 앤트맨·와스프·퀵실버·스칼렛 위치 네메시스 배반 4장
            //  (12029 옐로재킷의 계획 · 13030 비틀 매니아 · 14028 지진 · 15027 혼돈 조작).
            //  바로 아래 `ResolveWave1Treachery` 가 **팩 구분 없는 catch-all**(exceptPack: kang)이라
            //  그보다 먼저 이 팩을 명시적으로 집는다.
            if (Cards.CardSystem.TryTreachery(this, c, "v192")) { Ui.Refresh(); return; }
            // v3.16.3 — X-23·데드풀 네메시스·드레드풀 배반(43033·44042·44037).
            if (Cards.CardSystem.TryTreachery(this, c, "w74")) { Ui.Refresh(); return; }
            if (ResolveWave1Treachery(c)) { Ui.Refresh(); return; }
            // v3.15 — 모조매니아 배반.
            if (Cards.CardSystem.TryTreachery(this, c, "mojo")) { Ui.Refresh(); return; }
            // v2.7 — 갤럭시의 수배자들 배반.
            if (Cards.CardSystem.TryTreachery(this, c, "gmw")) { Ui.Refresh(); return; }
            // v2.4 — 코어·Wave 1 배반 카드는 새 카드 등록 시스템이 처리한다(옛 switch 자리에서).
            //   등록되지 않은 카드만 아래 기본 문구로 넘어간다.
            if (Cards.CardSystem.TryTreachery(this, c, Cards.CardSystem.CoreOnly)) { Ui.Refresh(); return; }
            Say($"{c.Name}: 특별한 효과가 없습니다.");
            Ui.Refresh();
            }
            finally
            {
                DiscardTreacheryAfterResolve(c);
            }
        }

        /// <summary>
        /// v3.15.17 — 배반 해결 뒤 버리기(M1): 핸들러가 카드를 다른 곳으로 옮기지 않았을 때만
        /// 조우 버린 더미로 보낸다. 옮긴 경우(24012·27175 게임에서 제거, 27092·32082·32083 플레이어
        /// 덱에 섞기, 27071 조우 덱으로 되돌리기, 장착·플레이에 놓기·따로 빼 두기)는 그대로 둔다.
        /// 직접 ResolveTreachery를 부르는 테스트용 새 카드(NewCard는 어느 목록에도 없음)도 버린다.
        /// </summary>
        private void DiscardTreacheryAfterResolve(Card c)
        {
            if (c == null) return;
            W99AfterTreacheryResolved(Active);   // Wave 9 — 아바타 강제 반응 · 어둠의 홀 반응
            if (c.Zone == Zone.Removed) return;
            if (c.Host != null) return;
            if (EncounterDiscard.Contains(c) || EncounterDeck.Contains(c) || SetAside.Contains(c)) return;
            // 39017 궁지에 몰리다! — 핸들러가 쇼 덱에 섞어 넣은 카드를 조우 버린 더미에도 넣지 않는다.
            if (W66ShowDeck.Contains(c)) return;
            if (Minions.Contains(c) || SideSchemes.Contains(c)) return;
            // Wave 11 — 빗나가지 않는 욕망(60075)처럼 빌런 뒷면 부스트로 옮겨진 배반은 버리지 않는다.
            if (Villain != null && Villain.FacedownBoosts.Contains(c)) return;
            foreach (PlayerState p in Players)
            {
                if (p == null) continue;
                if (p.Deck.Contains(c) || p.Hand.Contains(c) || p.Discard.Contains(c) || p.Play.Contains(c)) return;
            }
            ToEncounterDiscard(c);
        }

        /// <summary>
        /// 히어로/동료에게 피해를 나누어 배분한다(간접 피해).
        /// v1.9.0 (TODO-1) — 1점씩 바로 적용하지 않고 **임시 배분량을 모았다가**
        /// 마지막 1점까지 배분하면(전체 도달) 확인 창 없이 곧바로 적용한다.
        ///          진행률은 모든 대상 선택 창에서 `1/3` 처럼 실시간으로 보여 준다.
        /// 2026-12-18 — 배분은 강제라 취소/되돌리기 버튼을 두지 않는다.
        /// 전에는 처음에 취소하면 남은 피해가 전부 히어로에게 몰렸다.
        /// 화면 위 안내(알람)만 뜨고 캐릭터를 탭해 끝까지 나눈다.
        /// </summary>
        /// <param name="amongHeroesAndAllies">
        /// 코어 재검사 — 폭발(01111)처럼 "assign X damage among heroes and allies"인 경우.
        /// RRG Indirect Damage: 그룹에게 주는 간접 피해는 플레이 영역의 아군 캐릭터들 사이에서
        /// 그룹이 나누며, 일상 형태의 아이덴티티는 히어로가 아니므로 대상이 아니다(Form 참조).
        /// 기본값(false)은 기존대로 활성 플레이어의 캐릭터들 사이에서 나눈다.
        /// </param>
        public void AssignDamage(int total, string source, bool amongHeroesAndAllies = false)
        {
            var alloc = new Dictionary<Card, int>();
            var order = new List<Card>();
            int left = total;
            int guard = 0;
            Func<Card, bool> hasRoom = x => x != null &&
                x.Damage + (alloc.TryGetValue(x, out int a) ? a : 0) < x.MaxHp;
            Func<List<Card>> eligible = () =>
            {
                var list = new List<Card>();
                if (!amongHeroesAndAllies)
                {
                    list.Add(Identity);
                    list.AddRange(Play.Where(x => x.Def.Kind == CardType.Ally && hasRoom(x)));
                    return list;
                }
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p == null || p.Defeated) continue;
                    using (As(p))
                    {
                        if (Form == Form.Hero && hasRoom(Identity)) list.Add(Identity);
                        list.AddRange(Play.Where(x => x.Def.Kind == CardType.Ally && hasRoom(x)));
                    }
                }
                return list;
            };
            if (amongHeroesAndAllies && eligible().Count == 0)
            {
                Say($"{source}: 배분할 히어로·동료가 없어 피해 {total}점은 무시됩니다.");
                return;
            }
            while (!GameEnded && guard++ < total + 80)
            {
                var chars = eligible();
                if (chars.Count == 0)
                {
                    if (!amongHeroesAndAllies) chars.Add(Identity);
                    else break;   // 남은 체력까지 다 배분했다 — 초과분은 배분할 수 없다
                }

                var p = new ChoicePrompt
                {
                    Title = source,
                    Message = $"{total - left}/{total} — 남은 피해 {left}점",
                    Mode = ChoiceMode.TargetCharacter,
                    Cancelable = false,
                    CancelLabel = null
                };
                foreach (Card ch in chars)
                {
                    int got = alloc.TryGetValue(ch, out int n) ? n : 0;
                    PlayerState owner = PlayerOf(ch) ?? Players.FirstOrDefault(q => q.Play.Contains(ch));
                    string name = amongHeroesAndAllies && owner != null
                        ? $"{owner.Label} {ch.Name}"
                        : ch == Identity ? IdentityName : ch.Name;
                    p.Add($"{name} (HP {ch.MaxHp - ch.Damage}/{ch.MaxHp})" + (got > 0 ? $" +{got}" : ""), ch);
                }
                int i = Choose(p);
                if (i < 0 || i >= p.Options.Count)
                {
                    // 취소 버튼이 없는 강제 배분이라 취소 결과는 오지 않는다.
                    // (봇·테스트 선택기가 -1을 줘도 남은 피해를 히어로에게
                    //  몰지 않고 다시 묻는다. guard가 무한 반복을 막는다.)
                    Ui.Refresh();
                    continue;
                }
                Card target = p.Options[i].Tag as Card;
                if (target == null) break;
                alloc[target] = (alloc.TryGetValue(target, out int cur) ? cur : 0) + 1;
                if (!order.Contains(target)) order.Add(target);
                left--;
                Ui.Refresh();
                if (left <= 0) break;   // v1.9.7 — 모든 대상을 정했으면 바로 적용한다(재확인 없음)
            }

            // 모아 둔 배분을 적용한다.
            // v3.13.3 — 간접 피해는 "1점씩" 배분되어 **1점마다 별개의 피해**로 처리된다(원잭 RRG).
            //  예전에는 여러 점을 한 번의 피해로 묶어 DealDamage 해, "피해를 받으려 할 때" 난입
            //  (에너지 배리어 05017/31018 · 방어 태세 08032 등)가 아예 물어보지도 못했다.
            //  이제 1점씩 피해 방지 난입을 거쳐 적용한다.
            //  단, 강인함 대상은 예외(v3.15.15, 아래 ApplyIndirectDamage) — RRG Indirect Damage p.24:
            //  강인함 캐릭터는 남은 체력까지 배정받을 수 있고, 배정된 피해 전부를 강인함 1장이 막는다.
            foreach (KeyValuePair<Card, int> kv in alloc)
            {
                if (GameEnded) break;
                if (kv.Value <= 0) continue;
                // 구간22 재검수 E7 — 간접 공격 배정으로 아군 캐릭터가 피해를 받으려
                // 할 때 함께 맞선다를 한 번 제시한다(거절하면 이 공격에서는 끝).
                int assigned = kv.Value;
                if (StandTogetherIndirectAttacker != null && !kv.Key.Tough)
                {
                    assigned = OfferStandTogetherInterrupt(assigned, StandTogetherIndirectAttacker);
                    if (assigned <= 0) continue;
                }
                // 그룹 배분에서는 다른 플레이어의 캐릭터도 대상이라, 피해 방지 난입이
                // 그 플레이어 기준으로 제시되도록 소유자를 Active로 두고 적용한다.
                PlayerState owner = PlayerOf(kv.Key) ?? Players.FirstOrDefault(q => q.Play.Contains(kv.Key));
                if (owner != null && owner != Active)
                {
                    using (As(owner))
                    {
                        Say($"간접 피해 {assigned}점 → {NameOf(kv.Key)}");
                        ApplyIndirectDamage(kv.Key, assigned, source);
                    }
                }
                else
                {
                    Say($"간접 피해 {assigned}점 → {NameOf(kv.Key)}");
                    ApplyIndirectDamage(kv.Key, assigned, source);
                }
            }
            if (left > 0 && !GameEnded)
            {
                // 배분할 남은 체력이 없어 남은 피해는 배분할 수 없다(RRG Indirect Damage).
                // 취소로 남은 피해를 히어로에게 몰던 경로는 없앴다(2026-12-18).
                Say($"남은 피해 {left}점은 배분할 히어로·동료가 없어 무시됩니다.");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// v3.15.15 — 배정된 간접 피해 한 묶음을 한 캐릭터에게 적용한다.
        /// 강인함이 없는 대상은 예전처럼 1점씩 피해 방지 난입을 거쳐 적용한다(v3.13.3).
        /// 강인함 대상은 RRG Indirect Damage p.24 + Tough p.44에 따라 배정된 피해 전부를
        /// **하나의 피해**로 취급한다: 방지 난입으로 줄인 뒤 남은 피해가 1점이라도 있으면
        /// DealDamage 를 한 번만 불러, 그 안의 강인함 조기 반환(Game.cs)이 강인함 1장을
        /// 버리고 남은 피해 전부를 막게 한다. 방지 난입으로 0점이 되면 DealDamage 를
        /// 부르지 않으므로 강인함은 그대로 남는다.
        /// </summary>
        private void ApplyIndirectDamage(Card target, int amount, string source)
        {
            if (target == null || amount <= 0 || GameEnded) return;
            // 코드42 검수 — 42026 강제 반응은 실제로 간접 피해를 받았을 때만(전부 방지·강인함이면 없음).
            int dealtIndirect = 0;
            if (target.Tough)
            {
                int dmg = target == Identity
                    ? OfferIndirectDamagePrevention(amount, target)
                    : V192PreventDamage(amount, target, source);   // 동료 — 마법 방패 등
                // 구간14 재검수 B — 간접 피해 창에서 이미 제시한 마법 방패를 DealDamage에서 다시 묻지 않는다.
                if (dmg > 0)
                {
                    MagicShieldSuppressDepth++;
                    try { dealtIndirect = DealDamage(target, dmg, false, source); }
                    finally { MagicShieldSuppressDepth--; }
                }
                if (!GameEnded && dealtIndirect > 0) W73AfterIndirectDamage(target);   // v3.16.2 — 통째로 속기
                return;
            }
            // 웨이브7 확인 필요 1 — 1점씩 따로 적용하므로 39066 와일드 와일드 모조의
            // "피해를 받을 때 +1"도 점마다 붙는다(각 점이 별개의 피해).
            for (int i = 0; i < amount && !GameEnded; i++)
            {
                int dmg = target == Identity
                    ? OfferIndirectDamagePrevention(1, target)
                    : V192PreventDamage(1, target, source);   // 동료 — 마법 방패 등
                if (dmg > 0)
                {
                    MagicShieldSuppressDepth++;
                    try { dealtIndirect += DealDamage(target, dmg, false, source); }
                    finally { MagicShieldSuppressDepth--; }
                }
            }
            if (!GameEnded && dealtIndirect > 0) W73AfterIndirectDamage(target);   // v3.16.2 — 통째로 속기
        }

        private string NameOf(Card c) => c == Identity ? IdentityName : c.Name;

        // ────────────────────────────────────────── 의무

        /// <summary>의무 카드 — 영웅별로 문구와 두 번째 선택지가 다르다.</summary>
        /// <remarks>
        /// · 01165 퇴거 통지(피터 파커): 소진 → 제거 / 손에서 1장 무작위 버리기 + 쇄도
        /// · 01175 가족의 응급상황(캐럴 댄버스): 소진 → 제거 / 기절 + 쇄도
        /// </remarks>
        public void ResolveObligation(Card c)
        {
            if (c == null) return;
            // v2.7 — 갤럭시의 수배자들 의무(시들음 · 하프월드의 위기).
            if (GmwResolveObligation(c)) return;
            // v3.16 — 넥스트 에볼루션(테크노바이러스 재발 · 아마겟돈의 기억).
            if (W71ResolveObligation(c)) { Ui.Refresh(); return; }
            if (W72ResolveObligation(c)) { Ui.Refresh(); return; }   // 웨이브7 검수 C — 꾸며낸 드라마·불화의 씨앗
            // v3.0 — 매드 타이탄의 그림자 의무(제어 상실 · 재생 순환).
            if (MtsResolveObligation(c)) return;
            if (SmResolveObligation(c)) return;
            if (W5FResolveObligation(c)) return;   // v3.4 영웅 팩 4종의 의무
            if (W6ResolveObligation(c)) { Ui.Refresh(); return; }   // v3.9 콜로서스 향수병 · 섀도우캣 영구 위상 상태
            if (W63ResolveObligation(c)) { Ui.Refresh(); return; }  // v3.12 잃어버린 바이저 · 타오르는 굶주림
            if (W64ResolveObligation(c)) { Ui.Refresh(); return; }  // v3.13 과거의 악마들 · 폐소공포증
            if (W66ResolveObligation(c)) { Ui.Refresh(); return; }  // v3.15 모조매니아 의무 7종
            if (W73ResolveObligation(c)) { Ui.Refresh(); return; }  // v3.16.2 육체 교환 · 아포칼립스의 영향
            if (W74ResolveObligation(c)) { Ui.Refresh(); return; }  // v3.16.3 자기 고립 · 입담 좋은 용병
            if (W81ResolveObligation(c)) { Ui.Refresh(); return; }  // Wave 8 — 다혈질
            if (W82ResolveObligation(c)) { Ui.Refresh(); return; }  // v3.16.9 — 미래에 대한 두려움 · 다크차일드
            if (W83ResolveObligation(c)) { Ui.Refresh(); return; }  // v3.16.10 — 사냥당함 · 다가오는 것 · 겁에 질린 난민
            if (W84ResolveObligation(c)) { Ui.Refresh(); return; }  // v3.16.11 — 외출 금지 · 신앙의 위기 · 묵은 원한
            if (W93ResolveObligation(c)) { Ui.Refresh(); return; }   // v3.16.14 — 무고한 행인들(50134)
            if (W91ResolveObligation(c)) { Ui.Refresh(); return; }   // v3.16.14 — 기자 회견·정체 발각
            if (W96ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 9 — 실크 센스 과부하(52028)
            if (W94ResolveObligation(c)) { Ui.Refresh(); return; }   // v3.16.14 — 체포 영장(50179)
            if (W98ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 9 — 레드 룸 세뇌(54027)
            if (W95ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 9 — 티찰라의 그림자(51031)
            if (W97ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 9 — 할렘의 수호자(53029)
            if (W101ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 10 — 티그라·헐클링 의무
            if (W102ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 10 — 미등록 초인·이젠 사적인 일이야
            if (W103ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 10 — 저항군 리더 의무
            if (W104ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 10 — 쉬헐크·비전 리더 의무
            if (W105ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 10 — 평화주의(58025)
            if (W106ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 10 — 아테나에게 호소(59035)
            if (W111ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 11 — 감각 과부하·킹핀 밑에서 자람(플레이 영역에 남음)
            if (W112ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 11 — 싸워라/보호하라/섬겨라(60105~60107, 플레이 영역에 남음)
            if (W113ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 11 구간 C — 투옥됨(60150)·지명 수배(60184)
            if (W114ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 11 구간 D — 워라밸(61030)·암시(61033)
            if (W115ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 11 구간 E — 내상(62028)
            if (W116ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 11 구간 F — 핸드의 세뇌(63028)
            if (W117ResolveObligation(c)) { Ui.Refresh(); return; }   // Wave 11 구간 G — 기 부족(64026)
            // v3.15.10 — 영웅 팩 4종의 의무(12025 · 13026 · 14024 · 15023): 인쇄된 두 번째 선택지.
            if (V192ResolveObligation(c)) { Ui.Refresh(); return; }
            // v1.9.2 — 캉의 의무 카드는 플레이 영역에 남아 일상 행동으로 해제한다.
            if (c.Def.Code == "11018" || c.Def.Code == "11019" || c.Def.Code == "11020" || c.Def.Code == "11021" || c.Def.Code == "11049")   // 웨이브2 재검사 — 11049 캉에 대한 두려움도 플레이 영역에 남는 의무
            {
                c.Zone = Zone.Play;
                Play.Add(c);
                Say($"의무 카드 {Josa.QIga(c.Name)} 플레이 영역에 놓입니다. (일상 행동으로 해제)");
                if (c.Def.Code == "11019")
                {
                    // 웨이브2 결정 29 — 덱이 8장 미만이면 모자란 만큼 버린 더미를 섞어 채운다.
                    for (int i = 0; i < 8; i++)
                    {
                        if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) break;
                        Card top = Deck[0];
                        Deck.RemoveAt(0);
                        top.Zone = Zone.SetAside;
                        top.FaceDown = true;   // 봇 검수(2026-12-15) — 뒷면으로 놓는 카드
                        top.Host = c;
                        c.Attachments.Add(top);
                    }
                    Say($"빼앗긴 기억: 덱 맨 위 {c.Attachments.Count}장을 이 카드 아래에 뒷면으로 놓습니다.");
                }
                if (c.Def.Code == "11021")
                {
                    // 웨이브2 재검사 — 비용이 가장 높은 카드가 여럿이면 조종자가 고른다.
                    // 2026-12-15 의무 감사 — 장착 카드도 "조종하는 카드"에 포함한다.
                    var pool = Play.Where(x => x != c && !x.Def.Permanent && x.Def.Kind != CardType.Obligation).ToList(); // 영속 제외
                    if (Identity != null) pool.AddRange(Identity.Attachments.Where(x => x != c && !x.Def.Permanent && x.Def.Kind != CardType.Obligation));
                    foreach (Card ally in Play.Where(x => x.Def.Kind == CardType.Ally).ToList())
                        pool.AddRange(ally.Attachments.Where(x => x != c && !x.Def.Permanent && x.Def.Kind != CardType.Obligation));
                    pool = pool.Distinct().ToList();
                    int maxCost = pool.Count == 0 ? -1 : pool.Max(x => x.Def.Cost);
                    var ties = pool.Where(x => x.Def.Cost == maxCost).ToList();
                    Card best = ties.Count == 0 ? null : ties.Count == 1 ? ties[0]
                        : PickCharacter("시간 여행 장난 — 버릴 카드", ties, true);
                    if (best != null)
                    {
                        // 봇 검수 — 동료가 옮겨지면 장착물(임무 훈련 등)은 버리고,
                        // best 자체가 장착물이었으면 옛 호스트 목록에서도 뺀다.
                        DiscardAttachmentsOf(best, "시간 여행 장난");
                        RemoveCardFromAllZones(best);
                        ResetCard(best);
                        best.Zone = Zone.SetAside;
                        best.FaceDown = true;   // 봇 검수(2026-12-15) — 뒷면으로 놓는 카드
                        best.Host = c;
                        if (!c.Attachments.Contains(best)) c.Attachments.Add(best);
                        Say($"시간 여행 장난: {Josa.QEul(best.Name)} 버리고 이 카드 아래에 뒷면으로 놓습니다.");
                    }
                }
                Ui.Refresh();
                return;
            }
            if (ResolveWave2Obligation(c)) { Ui.Refresh(); return; }
            if (ResolveWave1BObligation(c)) { Ui.Refresh(); return; }
            // v3.15.12 — C6: 오염된 프로그램(26028)은 아이덴티티에 장착되어야 밀도 형태 본문 무효가 걸린다.
            if (c.Def.Code == "26028")
            {
                // 웨이브4 재검사(26) — "비전 플레이어에게 줍니다": 공개한 플레이어가 달라도 비전에게 붙는다.
                PlayerState vision = Players.FirstOrDefault(p => p.HeroDef != null && p.HeroDef.Code == "26001a") ?? Active;
                c.Zone = Zone.Play;
                c.Host = vision.Identity;
                vision.Identity.Attachments.Add(c);
                Say("오염된 프로그램: 아이덴티티에 장착됩니다. 밀도 형태 업그레이드의 본문이 무효가 됩니다. (일상 행동: 소진 → 게임에서 제거)");
                Ui.Refresh();
                return;
            }
            // 2026-12-12 사용자 결정(의무 통일) — 두 선택지가 없는 의무는 공용 선택 흐름을
            // 거치지 않고 전용 핸들러로 직접 보낸다(일상 소진만으로 제거하는 회피 차단).
            if (c.Def.Code == "37025" || c.Def.Code == "38024" || c.Def.Code == "32099" || c.Def.Code == "25028" ||
                c.Def.Code == "22027" || c.Def.Code == "23028")   // 2026-12-15 의무 감사 — 전체 흐름 핸들러라 공용 흐름을 거치면 선택지가 두 번 뜬다
            {
                if (Cards.CardSystem.TryObligation(this, c)) { Ui.Refresh(); return; }
            }
            string title = c.Def.Ko;
            string code = c.Def.Code;
            bool stunInstead = code == "01175";
            bool discardUpgrade = code == "01155";
            bool accelToken = code == "01160";
            bool exhaustUpgrades = code == "01170";
            Say($"의무 카드: {title} — {IdentityName}에게 갑니다.");
            // 코어 재검사 — 두 번째 선택지의 가용성을 전환 전에 판정한다.
            // 국무(01155): [[블랙 팬서]] 업그레이드가 없으면 고를 수 없다(v3.12.1).
            // 사업 문제(01170): "Exhaust each upgrade you control"은 대상이 0장이거나 전부
            // 이미 소진이어도 고를 수 있다(빈 집합에 대한 '각'은 그대로 해결되고 의무는 버려진다).
            // (퇴거 통지·가족의 응급상황은 쇄도가 있어 손패가 비었거나 이미 기절이어도 부분 해결된다.)
            // 2026-12-15 의무 감사 — 장착된 업그레이드도 "조종하는 업그레이드"다(Play에만 없음).
            var bpUpgradesForChoice = discardUpgrade
                ? HoodControlledCards(CardType.Upgrade).Where(x => !x.Def.Permanent && HasTrait(x, "Black Panther")).ToList() // 영속 제외
                : null;
            bool secondAvailable = discardUpgrade
                ? bpUpgradesForChoice != null && bpUpgradesForChoice.Count > 0
                : code == "03026"
                    // 손패 절반(내림) 버리기 — 손패 0~1장이면 버릴 카드가 없어 고를 수 없다.
                    ? Hand.Count >= 2
                    : code == "18024"
                        // 손에서 이벤트 2장 버리기 — 웨이브3 재검사: 2장 미만이면 고를 수 없다.
                        ? Hand.Count(x => x.Def.Kind == CardType.Event) >= 2
                        : true;   // 사업 문제(01170) 포함 — 업그레이드 0장/전부 소진이어도 선택 가능
            if (Form == Form.Hero)
            {
                // 두 번째 선택지를 고를 수 없으면, 일상 형태로 전환해 첫 선택지를 고를 수 있게
                // 되는 한 전환을 거부할 수 없다(RRG Choose (Option): 고를 수 없는 선택지는 고를 수 없다).
                bool mustFlip = !secondAvailable && !Identity.Exhausted;
                ChoicePrompt p = new ChoicePrompt
                {
                    Title = title,
                    Message = mustFlip
                        ? "두 번째 선택지를 고를 수 없어 일상 형태로 전환해야 합니다."
                        : "일상 형태로 전환할 수 있습니다. 전환할까요?",
                    PreviewCode = code,
                    Cancelable = false
                };
                p.Add("일상 형태로 전환한다");
                if (!mustFlip) p.Add("히어로 형태를 유지한다");
                if (Choose(p) == 0)
                {
                    // v3.15.5 — 직접 대입 대신 공용 변신 훅을 쓴다.
                    //  (예전에는 Form = Form.AlterEgo 로 끝나서 OnFormChanged · W63/W64/W65AfterFormChanged 같은
                    //   "일상으로 전환하면 버린다" 강제 반응이 하나도 발동하지 않았다.)
                    if (!ChangeFormByEffect())
                        Say($"{title}: 형태를 바꾸지 못합니다.");
                }
            }

            // 첫 선택지는 "Exhaust [일상 이름] → 제거"라 일상 형태에서만 고를 수 있다.
            // (히어로 형태를 유지하면 일상 아이덴티티가 플레이 영역에 없어 소진시킬 수 없다.)
            bool canRemove = Form == Form.AlterEgo && !Identity.Exhausted;
            // 2026-12-12 사용자 결정 — 양쪽 선택지를 모두 고를 수 없으면(일상 형태인데 이미
            // 소진 + 두 번째 선택지 불가 등) 효과 없이 이 카드를 버린다.
            if (!canRemove && !secondAvailable)
            {
                Say($"{title}: 고를 수 있는 선택지가 없어 효과 없이 버립니다.");
                c.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(c);
                Ui.Refresh();
                return;
            }
            ChoicePrompt q = new ChoicePrompt
            {
                Title = title,
                Message = canRemove
                    ? "다음 중 하나를 합니다."
                    : Form != Form.AlterEgo
                        ? "히어로 형태에서는 '일상 소진 → 제거'를 고를 수 없습니다."
                        : $"{Josa.Iga(IdentityName)} 이미 소진되어 '소진 → 제거'는 고를 수 없습니다.",
                PreviewCode = code,
                Cancelable = false   // 코어 재검사 — 의무 선택은 강제다(취소로 두 번째 선택지에 떨어지지 않는다)
            };
            q.Add(code == "20023"
                    ? $"{Josa.Eul(IdentityName)} 소진하고 피해 2점 → {Josa.Eul(title)} 버린다"
                    : $"{Josa.Eul(IdentityName)} 소진 → {Josa.Eul(title)} 게임에서 제거", "remove", null, canRemove);
            string second = stunInstead
                ? "당신은 기절합니다. 이 카드는 쇄도를 얻습니다"
                : discardUpgrade
                    ? "[[블랙 팬서]] 업그레이드 1장을 골라 버린다"
                    : accelToken
                        ? "메인 음모에 가속 토큰 1개를 놓는다"
                        : exhaustUpgrades
                            ? "당신이 조종하는 각 업그레이드를 소진한다"
                            // v3.15.19 — 시간 밖에 선 남자(03026)·새벽까지 귀가(05025)의 두 번째
                            //  선택지 문구가 실제 효과와 달랐다(무작위 1장 버리고 쇄도로 표시).
                            : code == "03026"
                                ? "손패의 절반(내림)을 버린다. 이 카드를 버린다"
                                : code == "05025"
                                    ? "[[페르소나]] 서포트 1장을 버린다 (버리지 않으면 쇄도). 이 카드를 버린다"
                                    : Wave3ObligationSecondLabel(code)
                                      ?? "손에서 카드 1장을 무작위로 버리고 쇄도";
            q.Add(second, "discard", secondAvailable ? null
                : discardUpgrade ? "[[블랙 팬서]] 업그레이드가 없어 고를 수 없습니다"
                : "소진시킬 수 있는 업그레이드가 없어 고를 수 없습니다", secondAvailable);
            int pick = Choose(q);
            if (pick == 0 && !canRemove) pick = 1;
            if (pick == 1 && !secondAvailable) pick = 0;
            if (pick < 0) pick = canRemove ? 0 : 1;

            if (pick == 0)
            {
                // v3.15.11 — 지배권 다툼(20023): 인쇄된 첫 선택지는 '소진 + 피해 2 → 이 카드를 버린다'.
                if (code == "20023")
                {
                    Identity.Exhausted = true;
                    Say($"{title}: {Josa.Iga(IdentityName)} 소진되고 피해 2점을 받습니다.");
                    DealDamage(Identity, 2, false, title);
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                    Ui.Refresh();
                    return;
                }
                Identity.Exhausted = true;
                c.Zone = Zone.Removed;
                Say($"{Josa.Iga(IdentityName)} 소진되고 {Josa.Iga(title)} 게임에서 제거됩니다.");
            }
            else
            {
                if (stunInstead)
                {
                    AddStatus(Identity, Status.Stunned, "기절");
                    Say($"{title}: {Josa.Iga(IdentityName)} 기절합니다.");
                }
                else if (discardUpgrade)
                {
                    var upgrades = bpUpgradesForChoice ?? Play.Where(x => x.Def.Kind == CardType.Upgrade && !x.Def.Permanent && HasTrait(x, "Black Panther")).ToList(); // 영속 제외
                    if (upgrades.Count > 0)
                    {
                        // 코어 재검사 — 강제 버리기라 선택 취소로 우회할 수 없다.
                        Card drop = PickCharacter("버릴 업그레이드", upgrades, true) ?? upgrades[0];
                        DiscardFromPlay(drop);
                    }
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                    Say($"{title}: 업그레이드를 버리고 이 의무 카드를 버립니다.");
                    Ui.Refresh();
                    return;
                }
                else if (accelToken)
                {
                    PlaceAccelerationTokenOnMain(title,
                        () => Say($"{title}: 메인 음모에 가속 토큰 1개 (가속 합계 {MainAccel})"));
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                    Ui.Refresh();
                    return;
                }
                else if (exhaustUpgrades)
                {
                    foreach (Card u in HoodControlledCards(CardType.Upgrade)) u.Exhausted = true;   // 장착 업그레이드 포함
                    Say($"{title}: 업그레이드를 모두 소진합니다.");
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                    Ui.Refresh();
                    return;
                }
                else if (ResolveWave1Obligation(c))
                {
                    Ui.Refresh();
                    return;
                }
                else if (Hand.Count > 0)
                {
                    Card lost = Hand[Rng.Next(Hand.Count)];
                    DiscardFromHand(lost, c.Name);
                    Say($"손에서 {Josa.Eul(lost.Name)} 무작위로 버립니다.");
                    Ui.Notify(title, $"손에서 {Josa.QEul(lost.Name)} 무작위로 버렸습니다.", lost.Def.Code);
                }
                c.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(c);
                Surge(title);
            }
            Ui.Refresh();
        }
    }
}
