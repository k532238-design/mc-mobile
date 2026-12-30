using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 정리 3단계 항목14(2026-12-25) — 교전 변경 공용 훅(근사2).
    /// 큰 변경 1(2026-12-25) — 블랙 스완만이던 범위를 "교전하면" 카드 전수로 확장.
    ///
    /// 종전에는 "교전하게 된 뒤" 강제 반응이 하수인 등장 핸들러에만 붙어 있어,
    /// 이미 플레이 중인 하수인의 교전 상대가 카드 효과로 바뀌거나 교전 중이던
    /// 플레이어가 탈락해 다음 플레이어가 승계할 때는 반응이 나지 않았다.
    ///
    /// 이제 교전 필드(<see cref="Card.EngagedWith"/>)가 프로퍼티가 돼 전역
    /// 대입 지점이 전부 이 훅을 거친다. 대입 즉시 프롬프트를 띄우지 않고
    /// 대기 목록에 쌓아 합치는 이유:
    ///  · 등장 경로는 PutMinion이 먼저 공개한 플레이어와 교전시키고, 등장
    ///    핸들러가 "첫 번째 플레이어와 교전"으로 다시 맞춘다. 즉시 발동하면
    ///    두 플레이어가 각각 반응하게 된다. PutMinion 구간은 연기를 걸어 두고
    ///    마지막 교전 상대 하나로 합쳐 한 번만 해결한다(등장 말미의
    ///    FlushPendingEngagements 지점 — 위도우의 이빨보다 앞, 신속이 선택
    ///    반응보다 먼저라는 FAQ 순서 유지).
    ///  · 활성화 대상을 잠깐 바꿨다 되돌리는 내부 대입(Wave98 첨단 무장)도
    ///    연기 구간으로 감싸면 원래 상대로 돌아온 시점에 합쳐져 취소된다.
    ///  · 공개 과정 중 격발하면 강제 반응 대기 큐로 넘겨 공개가 끝난 뒤
    ///    해결한다(RRG p.38, 기존 TryDeferRevealResponse 재사용).
    ///
    /// 오발동 가드: 같은 플레이어 재대입, 교전 해제(null), 플레이 영역 밖
    /// 카드(셋업 배치·부스트 카드·테스트 배열), 탈락한 플레이어, 셋업 단계,
    /// 게임 종료 뒤에는 발동하지 않는다. 플레이 영역 판정은 Minions 목록이
    /// 아니라 Zone으로 한다 — 정신 지배에서 하수인으로 돌아오는 경로는
    /// 교전 대입 뒤에 Minions에 넣기 때문이다.
    ///
    /// 대상 카드 전수(cards.json textEn "engages you / engage a minion" 대조,
    /// 2026-12-25):
    ///  · 하수인 자체 강제 반응 17종 — 바둔 공병 16065·바둔 암살자 16117·
    ///    바둔 병졸 16118·블랙 오더 포위병 21102·블랙 스완 21182b·
    ///    일렉트로 27159·그린 고블러 30026·일렉트로 31032·
    ///    센티넬 마크 VIII 32114·미스티크 38025·도널드 피어스 38029·
    ///    스컬버스터 38030·본브레이커 38031·아발란체 9.0 39054·
    ///    토드 2.0 39058·총잡이 39069(강제 난입, 신속 전)·바트록 50161(강제 난입).
    ///    등장 핸들러의 기존 처리는 걷어내 이 훅이 등장·교전 변경 모두 맡는다.
    ///  · 짜릿한 사랑 50162(부가 음모, 강제 난입) — 어느 하수인이든 교전하면.
    ///  · 신속 키워드(RRG QUICKSTRIKE: "After a minion with the quickstrike
    ///    keyword engages a player whose identity is in hero form, that minion
    ///    attacks that player") — 인쇄·부여(형제단 32079·뮤턴트 사냥꾼 40101·
    ///    탈출한 뮤턴트 45137·모조 파일 39047·포로 구출 전문가 등) 전부
    ///    HasQuickstrike 판정으로 함께 잡는다.
    ///  · 교전하게 된 플레이어 쪽 — 토르 "덤벼라!" 06001a·매복 13017·
    ///    예비 동작 25035(히어로 난입)·공격 자세 54017·패트리어트 56041.
    ///  · 표적 관측수 51038("When a minion would engage a player") —
    ///    잔존 근사 27(2026-12-26): 등장 경로의 이른 제시(PutMinion)는 그대로
    ///    두고, 교전 상대 변경 등 나머지 전 경로는 이 훅이 교전 반응보다 먼저
    ///    제시한다. 같은 교전에 두 번 묻지 않게 제시 기록(_spotterOffered)으로
    ///    건너뛰고, 가로채면 대기 항목의 교전 상대를 관측수 조종자로 바꿔
    ///    반응도 새 상대 기준으로 해결한다. 팀워크(등장해 교전한 뒤 같은 특성 하수인 활성화)는
    ///    RRG상 등장 격발이라 교전 변경에는 발동하지 않는다.
    ///
    /// 해결 순서(RRG p.5 등급): 강제 난입(바트록·짜릿한 사랑·총잡이) →
    /// 예비 동작(선택 난입) → 강제 반응(하수인 자체·신속) → 선택 반응
    /// (덤벼라!·매복·공격 자세·패트리어트).
    /// </summary>
    public sealed partial class Game
    {
        private sealed class PendingEngagement
        {
            public Card Minion;
            public PlayerState From;
            public PlayerState To;
            public bool SelfForced;         // 하수인 자체 "교전하면" 강제 반응(17종)
            public bool Coup;               // 50162 짜릿한 사랑(강제 난입)
            public bool Quickstrike;        // 신속 키워드(강제 반응)
            public bool Anticipation;       // 25035 예비 동작(선택 난입, 교전한 플레이어 소유)
            public bool Thor;               // 06001a 덤벼라!(선택 반응)
            public bool LieInWait;          // 13017 매복(선택 반응)
            public bool AggressiveStance;   // 54017 공격 자세(선택 반응)
            public bool Patriot;            // 56041 패트리어트(선택 반응)
            public bool Spotter;            // 51038 표적 관측수(교전 전 난입, 잔존 근사 27)

            public bool Any => SelfForced || Coup || Quickstrike || Anticipation ||
                               Thor || LieInWait || AggressiveStance || Patriot || Spotter;
        }

        private readonly List<PendingEngagement> _pendingEngagements = new List<PendingEngagement>();
        private int _engagementHookDeferDepth;
        private bool _drainingEngagements;

        // 잔존 근사 27 — 표적 관측수를 이미 제시한 교전(제시 대상→결과 상대).
        // 등장 경로에서 먼저 제시한 교전을 훅이 또 묻지 않게 한다. 교전이
        // 풀리거나 기록과 다른 상대로 바뀌면 지운다.
        internal readonly Dictionary<Card, (PlayerState For, PlayerState Result)> _spotterOffered =
            new Dictionary<Card, (PlayerState, PlayerState)>();
        internal bool _spotterRedirecting;

        /// <summary>하수인 자체의 "교전하면" 강제 반응이 있는 코드 전수(원문 대조).</summary>
        private static readonly HashSet<string> EngagementSelfForcedCodes = new HashSet<string>
        {
            "16065", "16117", "16118", "21102", "21182b", "27159", "30026",
            "31032", "32114", "38025", "38029", "38030", "38031", "39054",
            "39058", "39069", "50161",
        };

        private void FillEngagementFlags(PendingEngagement p)
        {
            Card card = p.Minion;
            PlayerState player = p.To;
            p.SelfForced = card != null && card.Def != null &&
                           EngagementSelfForcedCodes.Contains(card.Def.Code);
            p.Coup = card != null && SideSchemes.Any(s => s.Def != null &&
                        s.Def.Code == "50162" && !IsTextBlanked(s));
            p.Quickstrike = HasQuickstrike(card);
            p.Anticipation = PlayerControlsCode(player, "25035");
            p.Thor = player != null && player.HeroDef != null && player.HeroDef.Code == "06001a";
            p.LieInWait = PlayerControlsCode(player, "13017");
            p.AggressiveStance = PlayerControlsCode(player, "54017");
            p.Patriot = PlayerControlsCode(player, "56041");
            p.Spotter = Players.Any(pl => pl != null && !pl.Defeated &&
                pl.Play.Any(c => c.Def != null && c.Def.Code == "51038" &&
                                 c.Counters > 0 && !IsTextBlanked(c)));
        }

        private bool PlayerControlsCode(PlayerState player, string code)
        {
            return player != null && player.Play.Any(c => c.Def != null &&
                       c.Def.Code == code && !IsTextBlanked(c));
        }

        /// <summary>
        /// 교전 대입 구간을 연기한다 — 구간 안의 대입은 대기 목록에 합쳐지고,
        /// 구간이 끝날 때 마지막 상대로 한 번만 해결된다. 원래 상대로 되돌아오면
        /// 대기 자체가 취소된다(임시 대입 가드).
        /// </summary>
        public IDisposable DeferEngagementHook()
        {
            _engagementHookDeferDepth++;
            return new EngagementDeferScope(this);
        }

        private sealed class EngagementDeferScope : IDisposable
        {
            private Game _game;
            public EngagementDeferScope(Game game) { _game = game; }
            public void Dispose()
            {
                if (_game == null) return;
                Game g = _game;
                _game = null;
                if (g._engagementHookDeferDepth > 0) g._engagementHookDeferDepth--;
                if (g._engagementHookDeferDepth == 0) g.DrainPendingEngagements();
            }
        }

        /// <summary>
        /// 연기 구간 안에서도 지금 쌓인 교전 반응을 해결한다(PutMinion 등장
        /// 말미 — 등장 핸들러가 교전 상대를 다시 맞춘 뒤, 위도우의 이빨보다
        /// 앞 지점에서 부른다). 구간 깊이는 그대로 두고 대기만 비운다.
        /// </summary>
        internal void FlushPendingEngagements()
        {
            int saved = _engagementHookDeferDepth;
            _engagementHookDeferDepth = 0;
            try { DrainPendingEngagements(); }
            finally { _engagementHookDeferDepth = saved; }
        }

        /// <summary><see cref="Card.EngagedWith"/> 세터가 부르는 교전 변경 통지.</summary>
        internal void OnEngagedWithChanged(Card card, PlayerState oldPlayer, PlayerState newPlayer)
        {
            if (card == null || card.Def == null) return;
            if (ReferenceEquals(oldPlayer, newPlayer)) return;
            // 잔존 근사 27 — 훅 해결 중 관측수가 가로챈 대입은 대기 항목을
            // 호출처가 직접 갱신하므로 새 대기를 만들지 않는다.
            if (_spotterRedirecting && _drainingEngagements) return;
            if (_spotterOffered.TryGetValue(card, out var offered) &&
                !ReferenceEquals(newPlayer, offered.For) &&
                !ReferenceEquals(newPlayer, offered.Result))
                _spotterOffered.Remove(card);
            PendingEngagement pending = _pendingEngagements.FirstOrDefault(p => ReferenceEquals(p.Minion, card));

            if (pending != null)
            {
                // 이미 대기 중이면 마지막 상대로 합친다. 원래 상대로 돌아오거나
                // 교전이 풀리면 이 교전은 없었던 일이 된다. 보유 카드 판정은
                // 마지막 교전 상대 기준으로 다시 본다.
                pending.To = newPlayer;
                FillEngagementFlags(pending);
                if (newPlayer == null || ReferenceEquals(pending.From, newPlayer) || !pending.Any)
                    _pendingEngagements.Remove(pending);
            }
            else
            {
                if (newPlayer == null) return;                    // 교전 해제는 격발이 아니다
                if (GameEnded || Phase == Phase.Setup) return;    // 셋업 배치·게임 종료 뒤
                if (newPlayer.Defeated) return;
                if (card.Zone != Zone.Play) return;               // 플레이 영역 밖(셋업·부스트·배열)
                var fresh = new PendingEngagement { Minion = card, From = oldPlayer, To = newPlayer };
                FillEngagementFlags(fresh);
                if (!fresh.Any) return;
                _pendingEngagements.Add(fresh);
            }

            if (_engagementHookDeferDepth == 0) DrainPendingEngagements();
        }

        private void DrainPendingEngagements()
        {
            if (_drainingEngagements || _engagementHookDeferDepth > 0) return;
            if (_pendingEngagements.Count == 0) return;

            if (IsRevealing)
            {
                // 공개 과정 중 격발한 반응은 공개 1~4단계가 끝난 뒤 해결한다.
                // 등급(강제 난입 < 선택 난입 < 강제 반응 < 선택 반응)은
                // TriggeredAbility 등급으로 큐가 정렬한다.
                List<PendingEngagement> queued = _pendingEngagements.ToList();
                _pendingEngagements.Clear();
                foreach (PendingEngagement p in queued)
                {
                    PendingEngagement captured = p;
                    string name = captured.Minion != null ? captured.Minion.Name : "교전";
                    // 잔존 근사 27 — 표적 관측수는 교전 전 난입이라 교전 반응보다
                    // 먼저 해결해 가로챈 상대 기준으로 반응이 나가게 한다.
                    if (captured.Spotter)
                        TryDeferRevealResponse(TriggeredAbility.ForcedInterrupt("표적 관측수", "하수인이 교전하려 할 때", () =>
                        {
                            ResolveEngagementSpotter(captured);
                            return true;
                        }));
                    TryDeferRevealResponse(TriggeredAbility.ForcedInterrupt(name, "교전할 때", () =>
                    {
                        ResolveEngagementForcedInterrupts(captured);
                        return true;
                    }));
                    TryDeferRevealResponse(TriggeredAbility.OptionalInterrupt("예비 동작", "하수인과 교전할 때", () =>
                    {
                        ResolveEngagementAnticipation(captured);
                        return true;
                    }));
                    TryDeferRevealResponse(TriggeredAbility.ForcedResponse(name, "교전한 뒤", () =>
                    {
                        ResolveEngagementForcedResponses(captured);
                        return true;
                    }));
                    TryDeferRevealResponse(TriggeredAbility.OptionalResponse(name, "하수인과 교전한 뒤", () =>
                    {
                        ResolveEngagementOptionalResponses(captured);
                        return true;
                    }));
                }
                return;
            }

            _drainingEngagements = true;
            try
            {
                int guard = 0;
                while (_pendingEngagements.Count > 0 && !GameEnded && guard++ < 100)
                {
                    PendingEngagement p = _pendingEngagements[0];
                    _pendingEngagements.RemoveAt(0);
                    ResolveEngagementHookResponse(p);
                }
                if (_pendingEngagements.Count > 0 && !GameEnded)
                    Say("대기한 교전 반응이 너무 많아 나머지는 해결하지 않았습니다.");
                _pendingEngagements.Clear();
            }
            finally { _drainingEngagements = false; }
        }

        private void ResolveEngagementHookResponse(PendingEngagement p)
        {
            if (p == null) return;
            ResolveEngagementSpotter(p);   // 잔존 근사 27 — 교전 전 난입이 먼저
            ResolveEngagementForcedInterrupts(p);
            ResolveEngagementAnticipation(p);
            ResolveEngagementForcedResponses(p);
            ResolveEngagementOptionalResponses(p);
        }

        private bool EngagementStillValid(PendingEngagement p)
        {
            if (p == null || p.Minion == null || p.To == null || GameEnded) return false;
            // 대기하는 동안 하수인이 떠났거나 교전 상대가 또 바뀌었으면 이
            // 격발은 지나간 것이다(새 상대 쪽은 별도 대기로 이미 쌓여 있다).
            if (p.Minion.Zone != Zone.Play) return false;
            if (!ReferenceEquals(p.Minion.EngagedWith, p.To)) return false;
            if (p.To.Defeated) return false;
            return true;
        }

        // ── 교전 전 난입: 표적 관측수 51038 (잔존 근사 27)
        private void ResolveEngagementSpotter(PendingEngagement p)
        {
            if (p == null || !p.Spotter || !EngagementStillValid(p)) return;
            if (_spotterOffered.TryGetValue(p.Minion, out var offered) &&
                (ReferenceEquals(p.To, offered.For) || ReferenceEquals(p.To, offered.Result)))
            {
                _spotterOffered.Remove(p.Minion);   // 등장 경로에서 이미 제시한 교전
                return;
            }
            W95OfferTargetSpotter(p.Minion);
            // 가로챘으면 교전 반응도 새 상대 기준으로 다시 판정한다.
            if (p.Minion != null && !ReferenceEquals(p.Minion.EngagedWith, p.To) &&
                p.Minion.EngagedWith != null)
            {
                p.To = p.Minion.EngagedWith;
                FillEngagementFlags(p);
            }
        }

        // ── 강제 난입: 바트록 50161 · 짜릿한 사랑 50162 · 총잡이 39069(신속 전)
        private void ResolveEngagementForcedInterrupts(PendingEngagement p)
        {
            if (!EngagementStillValid(p)) return;
            string code = p.Minion.Def != null ? p.Minion.Def.Code : "";
            if (p.SelfForced && code == "50161" && !IsTextBlanked(p.Minion))
                using (As(p.To))
                {
                    Say($"바트록: {Josa.Wa(p.To.Label)} 교전합니다 — 손에서 카드 1장을 버립니다.");
                    W93DiscardFromHand(1, "바트록");
                }
            if (p.Coup) ResolveCoupDeFoudre(p);
            if (!EngagementStillValid(p)) return;
            if (p.SelfForced && code == "39069" && !IsTextBlanked(p.Minion))
                using (As(p.To)) W66GunslingerEngage(p.Minion);
        }

        private void ResolveCoupDeFoudre(PendingEngagement p)
        {
            // 짜릿한 사랑(50162): 교전한 플레이어는 덱 맨 위 X장(부스트 아이콘 수)
            // 버리고 버린 인쇄 [energy] 자원 1개마다 이 음모에 위협 1.
            foreach (Card scheme in SideSchemes.Where(s => s.Def != null &&
                         s.Def.Code == "50162" && !IsTextBlanked(s)).ToList())
            {
                if (!EngagementStillValid(p)) return;
                int x = CountBoostIcons(Math.Max(0, p.Minion.Def.Boost), new List<Card> { p.Minion });
                if (x <= 0) continue;
                using (As(p.To))
                {
                    List<Card> gone = DiscardTopCards(x, "짜릿한 사랑");
                    int energy = gone.Sum(c => c.Def != null && c.Def.Res != null
                        ? c.Def.Res.Count(r => r == "energy") : 0);
                    int wildExcluded = gone.Sum(c => c.Def != null && c.Def.Res != null
                        ? c.Def.Res.Count(r => r == "wild") : 0);
                    // 아이콘 검사 문구 명시 — [energy]만 세고 [wild]는 세지 않는다.
                    Say($"짜릿한 사랑: {p.To.Label}가 덱 맨 위 {gone.Count}장을 버립니다. 인쇄 [energy] {energy}개 → 위협 {energy}"
                        + (wildExcluded > 0 ? $" ([wild] {wildExcluded}개는 [energy]로 세지 않음)" : ""));
                    if (energy > 0) PlaceThreat(scheme, energy, "짜릿한 사랑");
                }
            }
        }

        // ── 선택 난입: 예비 동작 25035
        private void ResolveEngagementAnticipation(PendingEngagement p)
        {
            if (!p.Anticipation || !EngagementStillValid(p)) return;
            if (!PlayerControlsCode(p.To, "25035")) return;
            using (As(p.To)) V38OfferStandReady(p.Minion);
        }

        // ── 강제 반응: 하수인 자체 17종 중 난입 2종 제외 + 신속
        private void ResolveEngagementForcedResponses(PendingEngagement p)
        {
            if (!EngagementStillValid(p)) return;
            if (p.SelfForced && !IsTextBlanked(p.Minion)) ResolveSelfEngagement(p);
            if (!EngagementStillValid(p)) return;
            if (p.Quickstrike) ResolveQuickstrike(p.Minion);
        }

        private void ResolveSelfEngagement(PendingEngagement p)
        {
            Card minion = p.Minion;
            string code = minion.Def != null ? minion.Def.Code : "";
            switch (code)
            {
                case "50161":
                case "39069":
                    break;   // 강제 난입 단계에서 이미 해결
                case "21182b":
                    ResolveBlackSwanEngagement(p);
                    break;
                case "16065":   // 바둔 공병 — 바둔 함선 "충전"
                    GmwChargeUp("바둔 공병");
                    break;
                case "16117":   // 바둔 암살자 — 공격 +2로 공격(히어로 형태일 때만)
                    using (As(p.To))
                    {
                        if (Form != Form.Hero) { Say("바둔 암살자: 일상 형태라 공격하지 않습니다."); break; }
                        Say("바둔 암살자: 교전한 뒤 공격 +2로 공격합니다.");
                        MinionAttack(minion, false, false, 2);
                    }
                    break;
                case "16118":   // 바둔 병졸 — 다른 하수인이 없으면 뒷면 조우 카드 1장
                    if (!Minions.Any(m => m != minion && ReferenceEquals(m.EngagedWith, p.To)))
                    {
                        Say("바둔 병졸: 다른 하수인이 없어 뒷면 조우 카드 1장을 받습니다.");
                        Wave3GiveFacedownEncounter(p.To, "바둔 병졸");
                    }
                    break;
                case "21102":   // 블랙 오더 포위병 — 타워 1 또는 아이덴티티 2(교전한 플레이어 선택)
                    using (As(p.To))
                    {
                        var prompt = new ChoicePrompt { Title = "블랙 오더 포위병", PreviewCode = "21102", Cancelable = false };
                        prompt.Add("어벤져스 타워에 피해 1점");
                        prompt.Add("아이덴티티에게 피해 2점");
                        if (Choose(prompt) == 0) TdDamageTower(1, "블랙 오더 포위병");
                        else DealDamage(Identity, 2, false, "블랙 오더 포위병", true);
                    }
                    break;
                case "27159":   // 일렉트로 — [energy]/[wild] 카드까지 덱 위 버리기
                    using (As(p.To)) SmSinisterAssaultEngage(minion);
                    break;
                case "30026":   // 그린 고블러 — 조종하는 카드 각각의 모든 카운터 제거
                    using (As(p.To))
                    {
                        int removed = 0;
                        var cards = new List<Card> { Identity };
                        cards.AddRange(Identity.Attachments);
                        foreach (Card c in Play.ToList()) { cards.Add(c); cards.AddRange(c.Attachments); }
                        foreach (Card c in cards)
                            if (c.Counters > 0) { removed += c.Counters; c.Counters = 0; }
                        Say($"그린 고블러: 조종하는 카드 각각에서 모든 카운터를 제거합니다. (총 {removed}개)");
                        Ui.Refresh();
                    }
                    break;
                case "31032":   // 일렉트로 — 손의 인쇄 [energy] 카드 1장 장착
                    using (As(p.To)) W5FElectroEngage(minion, "교전");
                    break;
                case "32114":   // 센티넬 마크 VIII — 버린 더미 맨 위 [[센티넬]] 장착물을 붙임
                    ResolveSentinelMarkVIII(minion);
                    break;
                case "38025":   // 미스티크 — 현혹을 교전한 플레이어 덱에 섞음
                    W65MystiqueEngages(minion);
                    break;
                case "38029":   // 도널드 피어스 — 버린 더미 맨 위 [[레이버]] 하수인 공개
                    W65DonaldPierce();
                    break;
                case "38030":   // 스컬버스터 — 교전 중인 [[레이버]] 수만큼 메인 음모 위협
                    W65Skullbuster();
                    break;
                case "38031":   // 본브레이커 — 교전 중인 [[레이버]] 수만큼 간접 피해
                    W65Bonebreaker();
                    break;
                case "39054":   // 아발란체 9.0 — 캐릭터 1명 소진하고 피해 1
                    using (As(p.To)) W66AvalancheEngage(minion);
                    break;
                case "39058":   // 토드 2.0 — 업그레이드 1장을 뒷면으로 아래에 놓음
                    using (As(p.To)) W66ToadEngage(minion);
                    break;
            }
        }

        private void ResolveSentinelMarkVIII(Card minion)
        {
            // 결정8-7 정정(2026-12-24) — 후보 기준은 [[Sentinel]] 특성 장착 카드뿐이다.
            Card att = EncounterDiscard.LastOrDefault(c => c.Def != null &&
                c.Def.Kind == CardType.Attachment && HasTrait(c, "Sentinel"));
            if (att == null) { Say("센티넬 마크 VIII: 버린 더미에 센티넬 장착 카드가 없습니다."); return; }
            EncounterDiscard.Remove(att);
            att.Zone = Zone.Play;
            att.Host = minion;
            minion.Attachments.Add(att);
            if (att.Def.Code == "32103") AddStatus(minion, Status.Tough, "강인함");
            // 잔존 근사 11 — 32115 +2는 MaxHp 게터 동적 보정
            if (att.Def.Code == "32077") AddStatus(minion, Status.Tough, "강인함");   // +5는 게터 동적 보정
            Say($"센티넬 마크 VIII: 버린 더미의 {Josa.QEul(att.Name)} 붙입니다.");
        }

        // ── 선택 반응: 덤벼라! · 매복 · 공격 자세 · 패트리어트
        private void ResolveEngagementOptionalResponses(PendingEngagement p)
        {
            if (!EngagementStillValid(p)) return;
            if (p.Thor)
                using (As(p.To)) OfferThorBringItOn();
            if (!EngagementStillValid(p)) return;
            if (p.LieInWait && PlayerControlsCode(p.To, "13017"))
                V192OnMinionEnter(p.Minion);
            if (!EngagementStillValid(p)) return;
            if (p.AggressiveStance && PlayerControlsCode(p.To, "54017"))
                W98OfferAggressiveStance(p.To);
            if (!EngagementStillValid(p)) return;
            if (p.Patriot && PlayerControlsCode(p.To, "56041"))
                W101OfferPatriotTough(p.To);
        }

        private void ResolveBlackSwanEngagement(PendingEngagement p)
        {
            // 블랙 스완(21182b) 강제 반응: 교전하게 된 플레이어는 손에서 1장 버린다.
            using (EffectScope(p.Minion, "교전한 뒤 손에서 카드 1장을 버립니다."))
            using (As(p.To))
            {
                if (Hand.Count == 0) return;
                // 시스템 충격(21185)은 손에서 버릴 수 없는 의무라 후보에서 뺀다(종전 등장 처리와 동일).
                var cands = Hand.Where(c => c.Def.Code != "21185").ToList();
                if (cands.Count == 0) { Say("블랙 스완: 버릴 수 있는 손패가 없습니다."); return; }
                Card lost = cands.Count == 1 ? cands[0]
                    : PickCharacter("블랙 스완 — 버릴 카드", cands, true, p.To.Index);
                if (lost == null) lost = cands[0];
                DiscardFromHand(lost);
                Say($"블랙 스완: 손에서 {Josa.Eul(lost.Name)} 버립니다.");
            }
        }
    }
}
