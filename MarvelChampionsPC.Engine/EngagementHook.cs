using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 정리 3단계 항목14(2026-12-25) — 교전 변경 공용 훅(근사2).
    ///
    /// 종전에는 "교전하게 된 뒤" 강제 반응이 하수인 등장 핸들러에만 붙어 있어,
    /// 이미 플레이 중인 하수인의 교전 상대가 카드 효과로 바뀌거나 교전 중이던
    /// 플레이어가 탈락해 다음 플레이어가 승계할 때는 반응이 나지 않았다.
    /// (블랙 스완 21182b: "After Black Swan engages you, discard 1 card from
    /// your hand." — 2인 이상에서만 드러나는 구멍.)
    ///
    /// 이제 교전 필드(<see cref="Card.EngagedWith"/>)가 프로퍼티가 돼 전역
    /// 대입 지점(77곳)이 전부 이 훅을 거친다. 대입 즉시 프롬프트를 띄우지 않고
    /// 대기 목록에 쌓아 합치는 이유:
    ///  · 등장 경로는 PutMinion이 먼저 공개한 플레이어와 교전시키고, 등장
    ///    핸들러가 "첫 번째 플레이어와 교전"으로 다시 맞춘다. 즉시 발동하면
    ///    두 플레이어가 각각 버리게 된다. PutMinion 구간은 연기를 걸어 두고
    ///    마지막 교전 상대 하나로 합쳐 한 번만 해결한다.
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
    /// 현재 이 훅으로 해결하는 카드는 블랙 스완뿐이다. 다른 "교전하면"
    /// 카드(바트록 50161·블랙 오더 포위병 21102 등)는 등장 경로에 각자
    /// 붙어 있어, 여기서 함께 발동시키면 등장 때 두 번 난다. 그 카드들의
    /// 교전 변경 반응은 남은 근사로 문서에 남긴다.
    /// </summary>
    public sealed partial class Game
    {
        private sealed class PendingEngagement
        {
            public Card Minion;
            public PlayerState From;
            public PlayerState To;
        }

        private readonly List<PendingEngagement> _pendingEngagements = new List<PendingEngagement>();
        private int _engagementHookDeferDepth;
        private bool _drainingEngagements;

        /// <summary>이 카드가 교전 변경 훅으로 해결되는 "교전하면" 반응을 가졌는가.</summary>
        private static bool HasEngagementHookResponse(Card card)
        {
            return card != null && card.Def != null && card.Def.Code == "21182b";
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

        /// <summary><see cref="Card.EngagedWith"/> 세터가 부르는 교전 변경 통지.</summary>
        internal void OnEngagedWithChanged(Card card, PlayerState oldPlayer, PlayerState newPlayer)
        {
            if (!HasEngagementHookResponse(card)) return;
            if (ReferenceEquals(oldPlayer, newPlayer)) return;

            PendingEngagement pending = _pendingEngagements.FirstOrDefault(p => ReferenceEquals(p.Minion, card));
            if (pending != null)
            {
                // 이미 대기 중이면 마지막 상대로 합친다. 원래 상대로 돌아오거나
                // 교전이 풀리면 이 교전은 없었던 일이 된다.
                pending.To = newPlayer;
                if (newPlayer == null || ReferenceEquals(pending.From, newPlayer))
                    _pendingEngagements.Remove(pending);
            }
            else
            {
                if (newPlayer == null) return;                    // 교전 해제는 격발이 아니다
                if (GameEnded || Phase == Phase.Setup) return;    // 셋업 배치·게임 종료 뒤
                if (newPlayer.Defeated) return;
                if (card.Zone != Zone.Play) return;               // 플레이 영역 밖(셋업·부스트·배열)
                _pendingEngagements.Add(new PendingEngagement
                {
                    Minion = card,
                    From = oldPlayer,
                    To = newPlayer,
                });
            }

            if (_engagementHookDeferDepth == 0) DrainPendingEngagements();
        }

        private void DrainPendingEngagements()
        {
            if (_drainingEngagements || _engagementHookDeferDepth > 0) return;
            if (_pendingEngagements.Count == 0) return;

            if (IsRevealing)
            {
                // 공개 과정 중 격발한 강제 반응은 공개 1~4단계가 끝난 뒤 해결한다.
                List<PendingEngagement> queued = _pendingEngagements.ToList();
                _pendingEngagements.Clear();
                foreach (PendingEngagement p in queued)
                {
                    PendingEngagement captured = p;
                    TryDeferRevealResponse("블랙 스완", "교전한 뒤", () =>
                    {
                        ResolveEngagementHookResponse(captured);
                        return true;
                    }, forced: true);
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
            if (p == null || p.Minion == null || p.To == null || GameEnded) return;
            // 대기하는 동안 하수인이 떠났거나 교전 상대가 또 바뀌었으면 이
            // 격발은 지나간 것이다(새 상대 쪽은 별도 대기로 이미 쌓여 있다).
            if (p.Minion.Zone != Zone.Play) return;
            if (!ReferenceEquals(p.Minion.EngagedWith, p.To)) return;
            if (p.To.Defeated) return;
            if (IsTextBlanked(p.Minion)) return;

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
