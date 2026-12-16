using System;
using System.Collections.Generic;

namespace MarvelChampionsPC.Engine.Cards
{
    /// <summary>해결 기록의 조회 범위 — 장부는 현재 라운드 창만 본다(라운드가 끝나면 옛 기록은 비운다).</summary>
    public enum ResolveScope
    {
        /// <summary>이번 라운드에 해결된 것.</summary>
        Round,
        /// <summary>이번 페이즈(플레이어/빌런)에 해결된 것.</summary>
        Phase
    }

    /// <summary>
    /// 해결 사실 1건 — RRG v1.8 p.37 "RESOLVE".
    ///
    ///  · 능력은 "효과가 1개라도 해결될 때" 해결된 것으로 본다. 모든 효과가 취소되면 해결된
    ///    것으로 보지 않으므로, Record 는 효과 해결이 확인된 뒤에만 불러야 한다(개시 시점이 아니다).
    ///  · 상수 능력은 해결된 것으로 보지 않는다(RRG p.37) — 상수 능력은 기록하지 않는다.
    ///  · 이벤트·배반 카드 자체는 "1개 이상 능력이 해결될 때" 해결된 것으로 본다.
    ///    카드 자체의 해결은 Ability=""(빈 식별자)인 기록으로 남긴다(RecordCardResolved).
    /// </summary>
    public sealed class ResolveRecord
    {
        /// <summary>카드 코드(예: "01005").</summary>
        public string Code = "";
        /// <summary>
        /// 능력 식별자 — 같은 카드의 여러 능력 중 어느 것이 해결됐는지 구분한다
        /// (예: "event", "attack", "basic-attack", "treachery"). 카드 자체의 해결이면 "".
        /// </summary>
        public string Ability = "";
        /// <summary>트리거 조건 — CardTrigger 에 맞는 시점이 없으면 null(기본 공격처럼).</summary>
        public CardTrigger? Trigger;
        /// <summary>해결된 라운드.</summary>
        public int Round;
        /// <summary>해결된 페이즈(기록 시점의 Game.Phase).</summary>
        public Phase Phase;
        /// <summary>게임 내 단조 증가 순서 번호(같은 라운드 안의 해결 순서).</summary>
        public long Sequence;
        /// <summary>해결한 플레이어 인덱스(-1이면 모름).</summary>
        public int PlayerIndex = -1;
    }

    /// <summary>
    /// 능력/카드 해결을 기록하는 중앙 장부 — RRG v1.8 p.37 "RESOLVE".
    ///
    /// 다른 두 공용 저장소와는 역할이 다르다:
    ///  · LimitUsage(Cards/LimitTracker.cs) — "Limit once per"의 <b>사용 횟수</b>를 개시 시점에
    ///    차감한다. 한도는 취소돼도 소진된다(RRG p.26-27). 이 장부는 횟수가 아니라 <b>해결 사실</b>을
    ///    해결 시점에 기록한다(취소돼 해결되지 않았으면 기록하지 않는다).
    ///  · Reactions.cs 의 _resolveLedger(TryMarkResolved/IsResolved) — 불투명 문자열 키의
    ///    <b>중복 해결 방지</b> 가드(부스트 ★·공개 시 When Revealed를 같은 범위에서 두 번 해결하지
    ///    않는다). 이 장부는 키 중복을 막지 않는다 — 같은 능력이 한 라운드에 두 번 해결되는 것은
    ///    정상이며 CountResolvedThisRound 로 셀 수 있다.
    ///
    /// 조회는 "이번 라운드/페이즈에 이 능력이 해결됐는가", "이 카드가 해결됐는가" 형태다.
    /// 오래된 기록은 라운드/페이즈 경계에서 비운다(PruneRoundEntries/PrunePhaseEntries —
    /// VillainPhase.cs 의 EndOfPlayerPhase/RunVillainPhase/EndOfVillainPhase 에서 부른다).
    /// 조회도 현재 라운드/페이즈 범위만 보므로, 비우기가 늦어져도 옛 기록이 새 조회에 섞이지 않는다.
    /// </summary>
    public sealed class ResolveLedger
    {
        private readonly Game _game;
        private readonly List<ResolveRecord> _entries = new List<ResolveRecord>();
        private long _sequence;

        /// <summary>안전 상한 — 한 라운드에 이보다 많이 기록되면 가장 오래된 것부터 버린다.</summary>
        public const int MaxEntries = 4096;

        public ResolveLedger(Game game)
        {
            _game = game;
        }

        /// <summary>저장된 기록 수(테스트·진단용).</summary>
        public int EntryCount { get { return _entries.Count; } }

        /// <summary>진단용 스냅샷 — 저장 순서대로 복사한다(호출 뒤 장부가 바뀌어도 이 배열은 그대로다).</summary>
        public ResolveRecord[] Snapshot()
        {
            return _entries.ToArray();
        }

        // ── 기록 ──

        /// <summary>
        /// 카드의 능력이 해결됐음을 기록한다. card 가 null 이거나 코드가 비면 기록하지 않고 null 을 돌려준다.
        /// 호출 시점이 곧 해결 시점이다 — 효과가 1개라도 해결된 것이 확인된 뒤에만 부를 것
        /// (모든 효과가 취소됐으면 RRG p.37에 따라 해결된 것으로 보지 않으므로 기록하지 않는다).
        /// </summary>
        public ResolveRecord Record(Card card, string ability, CardTrigger? trigger)
        {
            if (card == null || card.Def == null || string.IsNullOrEmpty(card.Def.Code)) return null;
            return Record(card.Def.Code, ability, trigger);
        }

        /// <summary>카드 자체가 해결됐음을 기록한다(능력 식별자 "" — 이벤트·배반 카드의 해결, RRG p.37).</summary>
        public ResolveRecord RecordCardResolved(Card card, CardTrigger? trigger)
        {
            return Record(card, "", trigger);
        }

        /// <summary>
        /// 코드·능력 식별자로 직접 기록한다. playerIndex 를 생략하면 현재 활성 플레이어로 채운다.
        /// </summary>
        public ResolveRecord Record(string code, string ability, CardTrigger? trigger, int playerIndex = -1)
        {
            if (string.IsNullOrEmpty(code)) return null;
            int p = playerIndex;
            if (p < 0 && _game != null && _game.Active != null) p = _game.Active.Index;
            var rec = new ResolveRecord
            {
                Code = code,
                Ability = ability ?? "",
                Trigger = trigger,
                Round = _game != null ? _game.Round : 0,
                Phase = _game != null ? _game.Phase : Phase.Setup,
                Sequence = ++_sequence,
                PlayerIndex = p
            };
            _entries.Add(rec);
            // 안전 상한 — 비우기가 늦어지거나 한 라운드에 대량 기록돼도 무한히 커지지 않는다.
            if (_entries.Count > MaxEntries)
                _entries.RemoveRange(0, _entries.Count - MaxEntries);
            return rec;
        }

        // ── 조회 ──

        /// <summary>이 능력이 해당 범위에 해결됐는가.</summary>
        public bool WasAbilityResolved(string code, string ability, ResolveScope scope)
        {
            return CountResolved(code, ability, scope) > 0;
        }

        /// <summary>이 능력이 이번 라운드에 해결됐는가.</summary>
        public bool WasAbilityResolvedThisRound(string code, string ability)
        {
            return WasAbilityResolved(code, ability, ResolveScope.Round);
        }

        /// <summary>이 능력이 이번 페이즈에 해결됐는가.</summary>
        public bool WasAbilityResolvedThisPhase(string code, string ability)
        {
            return WasAbilityResolved(code, ability, ResolveScope.Phase);
        }

        /// <summary>이 카드가 해당 범위에 해결됐는가(어느 능력이든 — 카드 자체 해결 기록 포함).</summary>
        public bool WasCardResolved(string code, ResolveScope scope)
        {
            if (string.IsNullOrEmpty(code) || _game == null) return false;
            foreach (ResolveRecord e in _entries)
                if (InScope(e, scope) && string.Equals(e.Code, code, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>이 카드가 이번 라운드에 해결됐는가.</summary>
        public bool WasCardResolvedThisRound(string code)
        {
            return WasCardResolved(code, ResolveScope.Round);
        }

        /// <summary>이 카드가 이번 페이즈에 해결됐는가.</summary>
        public bool WasCardResolvedThisPhase(string code)
        {
            return WasCardResolved(code, ResolveScope.Phase);
        }

        /// <summary>이 능력이 해당 범위에 해결된 횟수(같은 능력이 여러 번 해결되는 것도 센다).</summary>
        public int CountResolved(string code, string ability, ResolveScope scope)
        {
            if (string.IsNullOrEmpty(code) || _game == null) return 0;
            string ab = ability ?? "";
            int n = 0;
            foreach (ResolveRecord e in _entries)
                if (InScope(e, scope) &&
                    string.Equals(e.Code, code, StringComparison.Ordinal) &&
                    string.Equals(e.Ability, ab, StringComparison.Ordinal)) n++;
            return n;
        }

        /// <summary>이 능력이 이번 라운드에 해결된 횟수.</summary>
        public int CountResolvedThisRound(string code, string ability)
        {
            return CountResolved(code, ability, ResolveScope.Round);
        }

        /// <summary>이 능력이 이번 페이즈에 해결된 횟수.</summary>
        public int CountResolvedThisPhase(string code, string ability)
        {
            return CountResolved(code, ability, ResolveScope.Phase);
        }

        private bool InScope(ResolveRecord e, ResolveScope scope)
        {
            if (_game == null || e.Round != _game.Round) return false;
            if (scope == ResolveScope.Round) return true;
            return e.Phase == _game.Phase;
        }

        // ── 정리(경계에서 부른다 — 조회가 범위만 보므로 늦어져도 정확성은 그대로다) ──

        /// <summary>
        /// 이번 페이즈가 아닌 기록을 비운다 — 페이즈가 바뀐 뒤에 부른다(RunVillainPhase 의
        /// Phase=Villain 직후, EndOfPlayerPhase). 끝난 페이즈의 기록은 이후 "이번 페이즈"
        /// 조회에 어차피 안 잡히므로, 비우기는 메모리 정리다.
        /// </summary>
        public void PrunePhaseEntries()
        {
            if (_game == null) return;
            _entries.RemoveAll(e => e.Round < _game.Round ||
                (e.Round == _game.Round && e.Phase != _game.Phase));
        }

        /// <summary>
        /// 지난 라운드 기록을 비운다 — EndOfVillainPhase 에서 Round++ 뒤에 부른다.
        /// </summary>
        public void PruneRoundEntries()
        {
            if (_game == null) return;
            _entries.RemoveAll(e => e.Round < _game.Round);
        }
    }
}
