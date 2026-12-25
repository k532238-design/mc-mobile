using System;
using System.Collections.Generic;

namespace MarvelChampionsPC.Engine.Cards
{
    /// <summary>
    /// Limit once per 의 기간(RRG p.26-27 "Limit X per [period]").
    /// Attack/Activation 은 "그 공격/활성화당 1회"로, 안정적인 경계(에포크)가 없어
    /// 추적기에서 강제하지 않는다(해당 카드는 해결 뒤 스스로 버려져 사실상 자기 강제된다).
    /// </summary>
    public enum LimitPeriod
    {
        Round,
        Phase,
        Turn,
        Game,
        Attack,
        Activation
    }

    /// <summary>
    /// Limit 의 적용 범위(RRG p.26-27: "Each copy of an ability with such a limit
    /// may be used X times per the specified period, per instance of that ability").
    /// </summary>
    public enum LimitScope
    {
        /// <summary>카드 제목당 · 플레이어별(이벤트의 "Max 1 per round/phase" — 같은 제목의 다른 복사본도 함께 센다).</summary>
        PerTitle,
        /// <summary>물리적 카드 1장(인스턴스)당 — 같은 카드가 2장 플레이에 있어도 각각 1회씩 쓸 수 있다.</summary>
        PerInstance,
        /// <summary>공유 카드(메인 음모·환경 등)의 "per player" — 플레이어마다 따로 센다(키는 PerTitle 과 같다).</summary>
        PerPlayer,
        /// <summary>성향(aspect)마다 따로 — 스파이더우먼 초인적 민첩(04031a) 전용.</summary>
        PerAspect
    }

    /// <summary>
    /// Limit 규칙 하나 — (카드, 능력, 기간, 횟수, 범위).
    /// 출처는 cards.json textEn 전수 추출(2026-12-12, 67장 · 68개 능력 — 가모라 18001a 가 기교·정밀함 2개).
    /// </summary>
    public sealed class LimitRule
    {
        /// <summary>카드 코드.</summary>
        public string Code = "";
        /// <summary>능력 식별자 — 같은 카드에 한도가 다른 능력이 여럿 있을 때 구분한다(예: 가모라 "finesse"/"precision").</summary>
        public string Ability = "";
        /// <summary>
        /// CardSystem 디스패치가 강제할 시점. null 이면 디스패치 게이트를 타지 않는다
        /// (기존 카드별 플래그가 강제 중이거나, Reactions.cs 등 다른 경로에서 해결된다 — 이후 이관 시 채운다).
        /// </summary>
        public CardTrigger? Trigger;
        public LimitPeriod Period = LimitPeriod.Round;
        public int Max = 1;
        public LimitScope Scope = LimitScope.PerInstance;
        /// <summary>이 규칙을 추적기가 강제하는가. false 면 목록에만 남기고 강제하지 않는다(Attack/Activation).</summary>
        public bool Enforced = true;
        /// <summary>한국어 카드명 · 출처 메모.</summary>
        public string Note = "";
    }

    /// <summary>
    /// Limit once per 공용 사용량 저장소 — (카드 인스턴스, 능력, 기간)별 횟수.
    ///
    /// RRG p.26-27 Limit: "If an effect with a limit is canceled, the card is still considered
    /// to have been played or the ability initiated, and it counts toward the limit."
    /// 그래서 차감은 <b>개시 시점</b>에 하고, 저장소는 Game 에 둔다. PlayCanceledException 롤백은
    /// PlayerState 스냅샷만 되돌리므로(SnapshotPlay/RestorePlay, PlayerActions.cs) Game 에 둔
    /// 사용량은 취소돼도 소진된 채 남는다 — 기존 bool 플래그(스냅샷 포함)는 취소 시 되돌아가는 것과 대조적이다.
    ///
    /// 기간 경계는 키에 라운드·페이즈를 넣어 에포크로 구분한다(페이즈 한도는 플레이어 페이즈에 쓴 것이
    /// 빌런 페이즈에 다시 쓸 수 있어야 한다 — 19030처럼 Clear 를 라운드 끝에서만 하면 사실상 라운드 한도가 된다).
    /// ResetPhaseCounts/ResetRoundCounts 는 경계에서 명시적으로 비워 메모리도 정리한다.
    /// </summary>
    public sealed class LimitUsage
    {
        private readonly Game _game;
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>(StringComparer.Ordinal);

        public LimitUsage(Game game)
        {
            _game = game;
        }

        /// <summary>저장된 항목 수(테스트·진단용).</summary>
        public int EntryCount { get { return _counts.Count; } }

        /// <summary>기간 이름(한국어 안내 문구용).</summary>
        public static string PeriodKo(LimitPeriod period)
        {
            switch (period)
            {
                case LimitPeriod.Round: return "라운드";
                case LimitPeriod.Phase: return "단계";
                case LimitPeriod.Turn: return "턴";
                case LimitPeriod.Game: return "게임";
                case LimitPeriod.Attack: return "공격";
                case LimitPeriod.Activation: return "활성화";
                default: return "라운드";
            }
        }

        /// <summary>이벤트 한도의 개수 단위(한국어 안내 문구용 — 이벤트는 "장", 능력은 "회").</summary>
        public static string CountWord(CardTrigger trigger)
        {
            return trigger == CardTrigger.Event ? "장" : "회";
        }

        /// <summary>지금 기간의 에포크 키 — 기간이 바뀌면 키가 달라져 옛 사용량이 자동으로 무효가 된다.</summary>
        public string EpochFor(LimitPeriod period)
        {
            if (_game == null) return "G";
            switch (period)
            {
                case LimitPeriod.Round: return "R" + _game.Round;
                case LimitPeriod.Phase: return "R" + _game.Round + "P" + (int)_game.Phase;
                case LimitPeriod.Turn: return "R" + _game.Round + "T" + (_game.Active != null ? _game.Active.Index : 0);
                case LimitPeriod.Game: return "G";
                default: return "R" + _game.Round; // Attack/Activation — 안정적 에포크 없음(강제하지 않음)
            }
        }

        private string BuildKey(LimitRule rule, Card card, PlayerState player, string scopeKey)
        {
            int p = player != null ? player.Index : (_game != null && _game.Active != null ? _game.Active.Index : 0);
            string inst;
            switch (rule.Scope)
            {
                case LimitScope.PerInstance:
                    inst = card != null && !string.IsNullOrEmpty(card.Uid) ? "u:" + card.Uid : "c:" + rule.Code;
                    break;
                case LimitScope.PerAspect:
                    inst = "a:" + (scopeKey ?? (card != null && !string.IsNullOrEmpty(card.Uid) ? card.Uid : rule.Code));
                    break;
                default: // PerTitle, PerPlayer — 제목·플레이어별(인스턴스 구분 없음)
                    inst = "t";
                    break;
            }
            return rule.Period + ":" + EpochFor(rule.Period) + "|p" + p + "|" + rule.Code + "|" + (rule.Ability ?? "") + "|" + inst;
        }

        /// <summary>아직 쓸 수 있는가(조회만 — 차감하지 않는다).</summary>
        public bool CanUse(LimitRule rule, Card card, PlayerState player, string scopeKey = null)
        {
            if (rule == null || !rule.Enforced) return true;
            int used;
            _counts.TryGetValue(BuildKey(rule, card, player, scopeKey), out used);
            return used < rule.Max;
        }

        /// <summary>이번 기간에 이미 쓴 횟수.</summary>
        public int Used(LimitRule rule, Card card, PlayerState player, string scopeKey = null)
        {
            if (rule == null) return 0;
            int used;
            _counts.TryGetValue(BuildKey(rule, card, player, scopeKey), out used);
            return used;
        }

        /// <summary>
        /// 개시 시점에 1회 차감한다. 한도가 찼으면 false(차감하지 않음).
        /// 효과가 나중에 취소돼도 이미 차감된 횟수는 남는다(RRG p.26-27 Limit).
        /// </summary>
        public bool TryConsume(LimitRule rule, Card card, PlayerState player, string scopeKey = null)
        {
            if (rule == null || !rule.Enforced) return true;
            string key = BuildKey(rule, card, player, scopeKey);
            int used;
            _counts.TryGetValue(key, out used);
            if (used >= rule.Max) return false;
            _counts[key] = used + 1;
            return true;
        }

        /// <summary>페이즈 한도 사용량을 비운다 — 플레이어 페이즈 종료 시(EndOfPlayerPhase) 부른다.</summary>
        public void ResetPhaseCounts()
        {
            DropPeriod(LimitPeriod.Phase);
        }

        /// <summary>라운드 한도 사용량을 비운다 — 라운드 종료 시(EndOfVillainPhase) 부른다.</summary>
        public void ResetRoundCounts()
        {
            DropPeriod(LimitPeriod.Round);
        }

        /// <summary>턴 한도 사용량을 비운다.</summary>
        public void ResetTurnCounts()
        {
            DropPeriod(LimitPeriod.Turn);
        }

        private void DropPeriod(LimitPeriod period)
        {
            string prefix = period + ":";
            var dead = new List<string>();
            foreach (string k in _counts.Keys)
                if (k.StartsWith(prefix, StringComparison.Ordinal)) dead.Add(k);
            foreach (string k in dead) _counts.Remove(k);
        }

        // ── 정적 편의 API(플레이 전 판정용 — PlayerActions.PlayBlockReason 에서 쓴다) ──

        /// <summary>이벤트 카드의 한도가 아직 남았는가(조회만).</summary>
        public static bool CanUseEvent(Game game, string code)
        {
            if (game == null || game.LimitUsage == null || string.IsNullOrEmpty(code)) return true;
            LimitRule rule;
            if (!LimitRegistry.TryGet(code, CardTrigger.Event, out rule)) return true;
            return game.LimitUsage.CanUse(rule, null, game.Active);
        }
    }

    /// <summary>
    /// Limit 규칙 표 — cards.json textEn 전수 추출(2026-12-12).
    /// 67장 · 68개 능력. "Limit once/twice per round/phase[/turn/game]",
    /// "(Max once per phase/attack/activation)", "Max 1 per round/phase" 를 모두 포함한다.
    ///
    /// 범위 밖(기간 한도가 아니라 별개 규칙이라 이 표에 없다):
    ///  · "Max 1 per player" — 플레이 영역 고유성(MaxOnePerPlayer 이 별도로 강제)
    ///  · "Max 2 per deck" — 덱 구성 제한 · "Max 2 restricted cards per player" — 제한 키워드
    ///  · "Limit 1 ally at a time"(38028 의무실) — 수용 한도(기간 한도 아님)
    ///  · 트롤 핍(21032) — 원문에 한도 문구가 없다("Interrupt: When a player is attacked,
    ///    spend [energy][mental] resources → put Pip the Troll into play…"). 한도를 만들지 않는다.
    ///
    /// Trigger 가 Event 인 9장(03015·14005·17015·19030·20027·22015·27032·28006·30017)은
    /// CardSystem 디스패치 게이트가 강제한다. 나머지는 Trigger=null — 디스패치 게이트를 타지 않고
    /// 능력 본문(또는 호출부)에서 LimitUsage 를 직접 부른다.
    /// v3.15.18 — 남은 32개(22001b·32030b·33001b·06001a·21031a·04001b·04031b·06001b·08001b·
    /// 09001b·10001b·13001b·14001b·15001b·15010·17001a·23001b·26001a·26014·27001a·27001b·
    /// 29001b·29002b·29003b·33001a·36001a·37001a·38001a·16073b·16085a·27065·27136)도 모두
    /// 공용 게이트로 이관했다. 이로써 의도적 미강제 2개(04104·04134)를 빼고 전 규칙이 게이트 강제다.
    /// 27001b(그웬 스테이시)는 기존 강제 코드가 없어 게이트로 새로 강제한다.
    /// 17001a(스타로드)는 본문이 Wave3Hero.cs 라 호출부(PlayerActions.PlayCardCore)에서 게이트를 건다.
    ///
    /// v3.15.17 이관 방식 — 직접 호출이 기본이다(가모라 18001a 선례). 디스패치 게이트(Trigger 채우기)는
    /// Activate 에 쓰지 않는다: 게이트가 핸들러보다 먼저 차감하는데, 핸들러 안에서 소진·비용 검사가
    /// 뒤에 있어 소진된 카드를 눌렀을 때나 비용이 없을 때도 한도가 소진돼 버리기 때문이다.
    /// 자원 능력은 결제 경로라 디스패치를 안 타므로 PlayerActions.ApplyPayment 등에서 직접 부른다.
    /// 이관한 규칙은 Note 에 "v3.15.17 공용 게이트로 이관(직접 호출)"을 적는다.
    /// 이관 시 옛 플래그의 차단 읽기만 떼고, 쓰기는 골든·테스트 호환용 사용 표시로 남기는 것을 원칙으로 한다
    /// (단, 공용 bool 을 여러 능력이 공유해 서로를 막던 경우 — V192PhaseUsed·Wave2GoliathUsed 등 —
    ///  읽기를 떼면 그 부작용도 함께 사라진다).
    /// </summary>
    public static class LimitRegistry
    {
        public static readonly Dictionary<string, List<LimitRule>> ByCode =
            new Dictionary<string, List<LimitRule>>(StringComparer.Ordinal);

        public static int RuleCount
        {
            get
            {
                int n = 0;
                foreach (List<LimitRule> v in ByCode.Values) n += v.Count;
                return n;
            }
        }

        static LimitRegistry()
        {
            // ── 이벤트 "Max 1 per round/phase" — 디스패치 게이트 강제(Trigger=Event, PerTitle) ──
            Add(Ev("03015", LimitPeriod.Round, "어벤져스 집결! — 기존 AvengersAssembleUsed bool 도 함께 둔다(PlayBlockReason 사전 차단용, v3.15.16 이중 강제)"));
            Add(Ev("14005", LimitPeriod.Phase, "최고 속도 — 기존 강제 없음(게이트가 새로 막는다)"));
            Add(Ev("17015", LimitPeriod.Round, "영광의 불꽃"));
            Add(Ev("19030", LimitPeriod.Phase, "덤벼! — 단계 한도(라운드 끝 Clear 가 아닌 페이즈 에포크로 구분)"));
            Add(Ev("20027", LimitPeriod.Round, "어서 타"));
            Add(Ev("22015", LimitPeriod.Round, "어느 쪽이든 — 기존 Wave4BUseOncePerRound 는 게임 전체 1회였으나 Limit 은 플레이어별(RRG 'per instance')"));
            Add(Ev("27032", LimitPeriod.Round, "이중생활 — 기존 강제 없음(SmSecondLifeUsedThisRound 플래그는 세우는 곳이 없었다)"));
            Add(Ev("28006", LimitPeriod.Round, "노바 포스 해방 — NovaForceThisRound 는 효과 지속 표시로 남고, 한도는 게이트가 맡는다"));
            Add(Ev("30017", LimitPeriod.Round, "어느 쪽이든(스파이더햄 판) — 기존 강제 없음"));

            // ── 정체성·동료·업그레이드 등의 "Limit once per round/phase" ──
            //    Trigger=null — 디스패치 게이트를 타지 않고 능력 본문에서 직접 호출한다.
            Add(Ab("01001b", "scientist", LimitPeriod.Round, "피터 파커 — 과학자(자원) — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("01010a", "rechannel", LimitPeriod.Round, "캡틴 마블 — 재충전 — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("01010b", "commander", LimitPeriod.Round, "캐럴 댄버스 — 사령관 — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("01019b", "object", LimitPeriod.Round, "제니퍼 월터스 — 이의 있습니다! — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("01029b", "futurist", LimitPeriod.Round, "토니 스타크 — 퓨처리스트 — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("01068", "action", LimitPeriod.Round, "비전(동료) — 행동 — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("03001a", "all-day", LimitPeriod.Round, "캡틴 아메리카 — 오늘 하루 종일 할 수 있어! — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("04001b", "weapon-of-choice", LimitPeriod.Phase, "클린트 바튼 — 애착 무기 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("04013", "action", LimitPeriod.Phase, "골리앗 — 행동(Max once per phase) — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("04031b", "double-agent", LimitPeriod.Round, "제시카 드류 — 이중 요원 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("05001b", "teen-spirit", LimitPeriod.Round, "카말라 칸 — 십 대의 기운 — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("06001a", "have-at-thee", LimitPeriod.Phase, "토르 — 덤벼라(반응) — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("06001b", "worthy", LimitPeriod.Round, "오딘손 — 자격 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("08001b", "mission-prep", LimitPeriod.Phase, "나타샤 로마노프 — 임무 준비 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("09001b", "natural-talent", LimitPeriod.Phase, "스티븐 스트레인지 — 타고난 재능 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("10001b", "experimental-research", LimitPeriod.Round, "브루스 배너 — 실험 연구 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("13001b", "girl", LimitPeriod.Round, "나디아 반 다인 — G.I.R.L. — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("14001a", "super-speed", LimitPeriod.Phase, "퀵실버 — 초고속(반응) — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("14001b", "superpowered-siblings", LimitPeriod.Round, "피에트로 막시모프 — 초능력 남매 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("15001a", "chaos-control", LimitPeriod.Phase, "스칼렛 위치 — 혼돈 통제(난입) — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("15001b", "superpowered-siblings", LimitPeriod.Round, "완다 막시모프 — 초능력 남매 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("15002", "action", LimitPeriod.Phase, "퀵실버(동료) — 행동 — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("15010", "response", LimitPeriod.Round, "스피드 — 반응 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("16001b", "growth-spurt", LimitPeriod.Round, "그루트 — 급성장 — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("16029b", "tinkering", LimitPeriod.Round, "로켓 라쿤 — 만지작거리기 — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("17001a", "what-could-go-wrong", LimitPeriod.Round, "스타로드 — 잘못될 게 뭐 있어?(난입) — v3.15.18 공용 게이트로 이관(호출부 PlayerActions 에서 직접 호출)"));
            Add(Ab("17001b", "smooth-talker", LimitPeriod.Round, "피터 퀼 — 능청스러운 말솜씨 — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("18001a", "finesse", LimitPeriod.Phase, "가모라 — 기교(반응) — v3.15.16 공용 게이트로 이관(Wave3Hero.cs 직접 호출)"));
            Add(Ab("18001a", "precision", LimitPeriod.Phase, "가모라 — 정밀함(반응) — v3.15.16 공용 게이트로 이관(Wave3Hero.cs 직접 호출)"));
            Add(Ab("18001b", "skilled-tactician", LimitPeriod.Round, "가모라(일상) — 숙련된 전술가 — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("20001a", "symbiotic-bond", LimitPeriod.Phase, "베놈 — 공생체 유대(자원) — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("21031a", "battle-mage", LimitPeriod.Phase, "아담 워록 — 전투 마법사 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("22001b", "cybernetic-upgrades", LimitPeriod.Round, "네뷸라 — 사이버 개조(반응) — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("23001b", "action", LimitPeriod.Phase, "제임스 로즈 — 행동 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("23015", "action", LimitPeriod.Phase, "골리앗 — 행동(Max once per phase) — v3.15.17 공용 게이트로 이관(직접 호출) — 기존 강제 없음(신규)"));
            Add(Ab("26001a", "density-manipulation", LimitPeriod.Round, "비전(히어로) — 밀도 조작 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("26014", "interrupt", LimitPeriod.Round, "프로텍터 — 난입 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("27001a", "dizzying-reflexes", LimitPeriod.Phase, "고스트 스파이더 — 어지러운 반사신경(반응) — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("27001b", "action", LimitPeriod.Round, "그웬 스테이시 — 행동 — v3.15.18 공용 게이트로 신규 강제(기존 강제 없음)"));
            Add(Ab("27182a", "response", LimitPeriod.Round, "소형 다트 — 반응 — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("27182b", "response", LimitPeriod.Round, "소형 다트(개량) — 반응 — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("29001b", "child-prodigy", LimitPeriod.Round, "리리 윌리엄스 — 신동 — v3.15.18 공용 게이트로 이관(직접 호출, 세 버전 규칙 모두 차감해 기존 공유 동작 보존)"));
            Add(Ab("29002b", "child-prodigy", LimitPeriod.Round, "리리 윌리엄스 — 신동 — v3.15.18 공용 게이트로 이관(직접 호출, 세 버전 규칙 모두 차감해 기존 공유 동작 보존)"));
            Add(Ab("29003b", "child-prodigy", LimitPeriod.Round, "리리 윌리엄스 — 신동 — v3.15.18 공용 게이트로 이관(직접 호출, 세 버전 규칙 모두 차감해 기존 공유 동작 보존)"));
            Add(Ab("29004", "resource", LimitPeriod.Phase, "브론 — 자원(소진 중일 때만) — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("32030b", "phase-control", LimitPeriod.Round, "키티 프라이드 — 단계 제어 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("33001a", "optic-blast", LimitPeriod.Round, "사이클롭스 — 옵틱 블래스트 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("33001b", "constant-training", LimitPeriod.Round, "스콧 서머스 — 끊임없는 훈련 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("34001a", "psionic-bond", LimitPeriod.Phase, "피닉스 — 사이오닉 유대(자원) — v3.15.17 공용 게이트로 이관(직접 호출)"));
            Add(Ab("36001a", "weather-control", LimitPeriod.Round, "스톰 — 날씨 제어 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("37001a", "charge-de-card", LimitPeriod.Round, "갬빗 — 카드 충전 — v3.15.18 공용 게이트로 이관(직접 호출)"));
            Add(Ab("38001a", "skin-contact", LimitPeriod.Round, "로그 — 피부 접촉 — v3.15.18 공용 게이트로 이관(직접 호출)"));

            // ── "Limit once per round per player" — 공유 카드, 플레이어별 ──
            Add(new LimitRule { Code = "16073b", Ability = "action", Period = LimitPeriod.Round, Scope = LimitScope.PerPlayer, Note = "위대한 수집품(메인 음모) — 히어로 행동 — v3.15.18 공용 게이트로 이관(직접 호출, PerPlayer)" });
            Add(new LimitRule { Code = "16085a", Ability = "action", Period = LimitPeriod.Round, Scope = LimitScope.PerPlayer, Note = "도서관 미궁(환경) — 히어로 행동 — v3.15.18 공용 게이트로 이관(직접 호출, PerPlayer)" });
            Add(new LimitRule { Code = "27065", Ability = "action", Period = LimitPeriod.Round, Scope = LimitScope.PerPlayer, Note = "도시의 거리(환경) — 히어로 행동 — v3.15.18 공용 게이트로 이관(직접 호출, PerPlayer)" });
            Add(new LimitRule { Code = "27136", Ability = "forced-response", Period = LimitPeriod.Round, Scope = LimitScope.PerPlayer, Note = "고급 글라이더(장착) — 강제 반응 — v3.15.18 공용 게이트로 이관(직접 호출, PerPlayer)" });

            // ── 성향마다 따로 ──
            Add(new LimitRule { Code = "04031a", Ability = "superhuman-agility", Period = LimitPeriod.Round, Scope = LimitScope.PerAspect, Note = "스파이더우먼 — 초인적 민첩(성향마다 라운드당 1회, scopeKey=성향) — v3.15.17 공용 게이트로 이관(직접 호출)" });

            // ── 공격/활성화당 1회 — 강제하지 않음(해결 뒤 스스로 버려진다) ──
            Add(new LimitRule { Code = "04104", Ability = "forced-interrupt", Period = LimitPeriod.Attack, Scope = LimitScope.PerInstance, Enforced = false, Note = "사진 반사(태스크마스터 장착) — Max once per attack, 해결 뒤 버려짐" });
            Add(new LimitRule { Code = "04134", Ability = "forced-interrupt", Period = LimitPeriod.Activation, Scope = LimitScope.PerInstance, Enforced = false, Note = "명석한 전략가(레드 스컬 장착) — Max once per activation, 해결 뒤 버려짐" });

            // ── v3.16.9 — 에이지 오브 아포칼립스(비숍·매직) — 직접 호출(PerInstance) ──
            Add(Ab("45002", "action", LimitPeriod.Phase, "맬컴 — 행동(단계당 1회)"));
            Add(Ab("45003", "action", LimitPeriod.Phase, "랜들 — 행동(단계당 1회)"));
            Add(Ab("45030a", "top-play", LimitPeriod.Phase, "매직 — 덱 맨 위 카드 플레이(단계당 1회)"));
            Add(Ab("45030b", "hero-form", LimitPeriod.Phase, "일리아나 라스푸틴 — 히어로 전환 시 주문 회수(단계당 1회)"));
            Add(new LimitRule { Code = "45027", Ability = "surge", Period = LimitPeriod.Phase, Scope = LimitScope.PerPlayer, Note = "시간 통로 — [[시간적]] 카드 공개 시 쇄도(단계당 1회)" });

            // ── v3.16.11 — Wave 8-4(주빌리 · 나이트크롤러 · 매그니토) — 직접 호출 ──
            Add(Ab("47001b", "mallrat", LimitPeriod.Phase, "주빌레이션 리 — 몰 타운(단계당 1회)"));
            Add(Ab("48001a", "teleport", LimitPeriod.Phase, "나이트크롤러 — 빠른 순간이동(단계당 1회)"));
            Add(Ab("48001b", "search", LimitPeriod.Round, "커트 바그너 — 밤프! 찾기(라운드당 1회)"));
            Add(Ab("48012", "action", LimitPeriod.Round, "로그 — 행동(라운드당 1회)"));
            Add(Ab("49001a", "pull", LimitPeriod.Round, "매그니토 — 자기 끌어당기기(라운드당 1회)"));

            // ── 구간52 E1 — Wave 9 팔콘(샘 윌슨) — 직접 호출(PerInstance) ──
            // W97AlterEgoSpecial 이 ForAbility("53001b","birds-of-a-feather") 로 조회하는데
            // 등록이 없어 null → CanUse/TryConsume 이 무조건 통과해 라운드당 1회가 강제되지 않았다.
            // 모바일 PowerUsedOf 의 공용 한도 조회도 이 등록으로 사용 표시가 켜진다(구간52 E2).
            Add(Ab("53001b", "birds-of-a-feather", LimitPeriod.Round, "샘 윌슨 — 같은 깃털의 새들(라운드당 1회)"));

            // ── 구간55 E11 — Wave 10 티그라·헐클링 일상 행동(라운드당 1회) ──
            // 전에는 Wave101 자체 라운드 카운터로만 제한해 모바일 PowerUsedOf
            // 공용 한도 조회가 사용 완료를 몰랐다. 공용 추적기로 이관한다.
            Add(Ab("56001b", "undercover-work", LimitPeriod.Round, "그리어 넬슨 — 잠복 근무(라운드당 1회)"));
            Add(Ab("56029b", "shape-changer", LimitPeriod.Round, "테디 알트먼 — 형태 변환자(라운드당 1회)"));
        }

        /// <summary>이벤트 규칙 팩토리(Trigger=Event, PerTitle).</summary>
        private static LimitRule Ev(string code, LimitPeriod period, string note)
        {
            return new LimitRule { Code = code, Ability = "event", Trigger = CardTrigger.Event, Period = period, Max = 1, Scope = LimitScope.PerTitle, Note = note };
        }

        /// <summary>플레이 중 능력 규칙 팩토리(Trigger=null — 디스패치 게이트 미적용, 기존 플래그 유지).</summary>
        private static LimitRule Ab(string code, string ability, LimitPeriod period, string note)
        {
            return new LimitRule { Code = code, Ability = ability, Trigger = null, Period = period, Max = 1, Scope = LimitScope.PerInstance, Note = note };
        }

        private static void Add(LimitRule rule)
        {
            List<LimitRule> list;
            if (!ByCode.TryGetValue(rule.Code, out list))
            {
                list = new List<LimitRule>();
                ByCode[rule.Code] = list;
            }
            list.Add(rule);
        }

        /// <summary>이 코드·시점에 게이트가 강제할 규칙(없으면 null).</summary>
        public static LimitRule For(string code, CardTrigger trigger)
        {
            List<LimitRule> list;
            if (code == null || !ByCode.TryGetValue(code, out list)) return null;
            foreach (LimitRule r in list)
                if (r.Trigger.HasValue && r.Trigger.Value == trigger && r.Enforced) return r;
            return null;
        }

        public static bool TryGet(string code, CardTrigger trigger, out LimitRule rule)
        {
            rule = For(code, trigger);
            return rule != null;
        }

        /// <summary>능력 식별자로 규칙 찾기(가모라 기교·정밀함처럼 직접 호출하는 능력용).</summary>
        public static LimitRule ForAbility(string code, string ability)
        {
            List<LimitRule> list;
            if (code == null || ability == null || !ByCode.TryGetValue(code, out list)) return null;
            foreach (LimitRule r in list)
                if (string.Equals(r.Ability, ability, StringComparison.OrdinalIgnoreCase)) return r;
            return null;
        }

        // ── card_effects.json "limit" 필드 파싱용 ──

        public static LimitPeriod ParsePeriod(string s)
        {
            if (string.IsNullOrEmpty(s)) return LimitPeriod.Round;
            switch (s.Trim().ToLowerInvariant())
            {
                case "round": return LimitPeriod.Round;
                case "phase": return LimitPeriod.Phase;
                case "turn": return LimitPeriod.Turn;
                case "game": return LimitPeriod.Game;
                case "attack": return LimitPeriod.Attack;
                case "activation": return LimitPeriod.Activation;
                default: return LimitPeriod.Round;
            }
        }

        public static LimitScope ParseScope(string s)
        {
            if (string.IsNullOrEmpty(s)) return LimitScope.PerInstance;
            switch (s.Trim().ToLowerInvariant())
            {
                case "title": return LimitScope.PerTitle;
                case "instance": return LimitScope.PerInstance;
                case "player": return LimitScope.PerPlayer;
                case "aspect": return LimitScope.PerAspect;
                default: return LimitScope.PerInstance;
            }
        }

        public static CardTrigger? ParseTrigger(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            switch (s.Trim().ToLowerInvariant())
            {
                case "event": return CardTrigger.Event;
                case "activate": return CardTrigger.Activate;
                case "allyenter": return CardTrigger.AllyEnter;
                case "treachery": return CardTrigger.Treachery;
                case "boost": return CardTrigger.Boost;
                case "interrupt": return CardTrigger.Interrupt;
                case "resource": return CardTrigger.Resource;
                case "none": return null;
                default: return null;
            }
        }
    }
}
