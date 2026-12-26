using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 반응·난입 한 장(v1.8.6).
    /// 같은 타이밍에 쓸 수 있는 카드가 여럿이면 한 창에 목록으로 보여 주고,
    /// 고른 카드를 처리한 뒤 남은 카드로 다시 한 번 물어 여러 장을 이어서 쓸 수 있게 한다.
    /// </summary>
    public sealed class ReactionOffer
    {
        /// <summary>카드 이름 — 목록에서 "여유 공간 — 피해 3 방지" 처럼 앞에 붙는다.</summary>
        public string Name { get; set; } = "";
        /// <summary>목록에 보일 효과 문구 — "피해 3 방지 + 1장 드로우".</summary>
        public string Label { get; set; } = "";
        /// <summary>목록에 보이는 전체 문구(카드 이름 + 효과).</summary>
        public string DisplayLabel => string.IsNullOrEmpty(Name) ? Label : Name + " — " + Label;
        /// <summary>이름 아래 작은 설명(없으면 생략).</summary>
        public string Detail { get; set; }

        /// <summary>손패·필드의 카드(있으면 카드 그림으로 보여 준다).</summary>
        public Card Card { get; set; }

        /// <summary>카드 코드 — Card 가 없을 때 미리보기 카드로 쓴다.</summary>
        public string Code { get; set; }

        /// <summary>구간43 E3 — 이 반응을 해결하는 플레이어(활성 플레이어와 다를 때).
        /// (defense) 라벨 기록을 실제 사용자에게 붙이는 데 쓴다. 없으면 활성 플레이어.</summary>
        public PlayerState Owner { get; set; }

        /// <summary>지금 쓸 수 있는가(카드가 아직 있는지·비용을 낼 수 있는지).</summary>
        public Func<bool> Available { get; set; }

        /// <summary>실제로 발동한다 — 발동했으면 true.</summary>
        public Func<bool> Use { get; set; }

        /// <summary>이 카드 하나만 남았을 때 띄우는 창의 제목(예전 문구를 그대로 유지).</summary>
        public string Title { get; set; }
        /// <summary>이 카드 하나만 남았을 때의 안내 문구.</summary>
        public string Message { get; set; }
        /// <summary>안내 문구를 그때그때 만든다(피해량처럼 값이 바뀌는 문구용).</summary>
        public Func<string> MessageOf { get; set; }

        /// <summary>
        /// v3.15.16 — 이 반응의 격발 종류(RRG v1.8 p.5 동시 타이밍 우선순위).
        /// 기본값 Response: 기존 offer 생성처는 종류를 안 적으므로, 난입 창(OfferAttackInterrupts 등)
        /// choke point에서 Interrupt로 태그한다.
        /// </summary>
        public TriggerKind Kind { get; set; } = TriggerKind.Response;
        /// <summary>v3.15.16 — 강제 능력인가(RRG p.20 Forced: 조건이 맞으면 반드시 해결, 선택 창 없음).</summary>
        public bool IsForced { get; set; }
        /// <summary>v3.15.16 — 상태 카드의 강제 난입인가(RRG p.5 2a: 강제 난입 중 가장 먼저).</summary>
        public bool IsStatusCard { get; set; }

        /// <summary>큰 변경(2026-12-25) — 이 offer 능력 자체의 (attack) 라벨 여부.
        /// null이면 카드 단위 판정, 값이 있으면 능력 단위로 덮는다(한 카드에
        /// 공격/비공격 능력이 섞인 경우).</summary>
        public bool? AbilityAttackLabel { get; set; }
        /// <summary>큰 변경 — 이 offer 능력 자체의 (thwart) 라벨 여부(null=카드 단위).</summary>
        public bool? AbilityThwartLabel { get; set; }

        /// <summary>v3.15.16 — 이 offer를 공용 격발 큐의 항목으로 바꾼다(종류·강제 태그를 그대로 가져간다).</summary>
        public TriggeredAbility ToTriggered(string trigger)
        {
            ReactionOffer offer = this;
            return new TriggeredAbility
            {
                Name = Name,
                Trigger = trigger,
                Kind = Kind,
                Forced = IsForced,
                StatusCard = IsStatusCard,
                Offer = offer,
                Available = () => offer.IsAvailable(),
                Resolve = () =>
                {
                    try { return offer.Use != null && offer.Use(); }
                    catch { return false; }
                }
            };
        }

        public bool IsAvailable()
        {
            try { return Available == null || Available(); }
            catch { return false; }
        }

        public string CurrentMessage()
        {
            try { return MessageOf != null ? MessageOf() : Message; }
            catch { return Message; }
        }
    }

    // ══════════════════════════════════════════════════════════════════
    //  v3.15.16 — 동시 격발 우선순위 공용 큐 (RRG v1.8 p.5 · p.13 · p.20)
    //
    //  RRG p.5 "Simultaneous Timing Priority" — 같은 격발 조건의 능력은:
    //    1 상수·지연·지속 → 2 난입(2a 상태 카드 강제 난입 → 2b 강제 난입 → 2c 난입)
    //    → 3 부스트·공개될 때 → 4 반응(4a 강제 반응 → 4b 반응) → 5 결과 피해.
    //  RRG p.20 Forced — 강제 능력은 조건이 맞으면 반드시 해결한다(선택이 아니다).
    //  같은 등급 안에서는 들어온 순서대로 해결한다(1인 게임의 선 플레이어 결정과 동일).
    //  2인에서는 같은 등급 묶음을 꺼낸 직후 ResolveTriggerQueue가 Duo.cs의
    //  ChooseSimultaneousOrder를 불러 선 플레이어가 순서를 정한다(RRG p.5 · p.40, v3.15.17 항목 I·J).
    //  두 플레이어의 능력이 섞여 있을 때만 묻고, 아니면 기본 순서(선 플레이어 우선)로 간다.
    //
    //  스키마(CardEffectDef)에는 Interrupt 목록만 있고 Response/Forced 목록이 없어
    //  (별도 담당자가 스키마 파일을 고치는 중) 종류·강제 여부는 이 파일의 태그로만
    //  표현한다. 스키마에 Response/Forced 목록이 생기면 이 태그는 그쪽에서 채우게
    //  바꾸면 된다(남은 항목).
    // ══════════════════════════════════════════════════════════════════

    /// <summary>RRG v1.8 p.5 동시 타이밍 우선순위 — 격발 능력의 종류.</summary>
    public enum TriggerKind
    {
        /// <summary>1 — 상수 능력·지연 효과·지속 효과.</summary>
        Constant,
        /// <summary>2 — 난입 (2a 상태 카드 강제 → 2b 강제 → 2c 일반).</summary>
        Interrupt,
        /// <summary>3 — 부스트·공개될 때(When Revealed) 능력.</summary>
        BoostOrWhenRevealed,
        /// <summary>4 — 반응 (4a 강제 반응 → 4b 일반 반응).</summary>
        Response,
        /// <summary>5 — 결과 피해(동료 공격·저지 뒤).</summary>
        Consequential
    }

    /// <summary>
    /// 공용 격발 능력 1건 — 종류(TriggerKind) + 강제 여부(Forced) + 상태 카드 여부(StatusCard)
    /// 태그로 RRG p.5 우선순위를 표현한다. Resolve는 실제 효과(선택형이면 offer.Use,
    /// 강제·자동이면 카드별 처리)이며, Available이 false면 해결하지 않는다.
    /// </summary>
    public sealed class TriggeredAbility
    {
        public string Name { get; set; } = "";
        /// <summary>격발 조건 문구 — "공격받은 뒤" · "피해를 받으려 할 때" 등(로그·디버그용).</summary>
        public string Trigger { get; set; } = "";
        public TriggerKind Kind { get; set; } = TriggerKind.Response;
        public bool Forced { get; set; }
        public bool StatusCard { get; set; }
        /// <summary>큐가 부여하는 접수 순서 — 같은 등급 안은 먼저 들어온 순서대로.</summary>
        public int Sequence { get; set; }
        /// <summary>선택형이면 원래 ReactionOffer, 자동 해결이면 null.</summary>
        public ReactionOffer Offer { get; set; }
        public Func<bool> Available { get; set; }
        /// <summary>실제로 해결한다 — 해결했으면 true.</summary>
        public Func<bool> Resolve { get; set; }

        /// <summary>RRG p.5 등급 — 낮을수록 먼저 해결한다.</summary>
        public int PriorityRank
        {
            get
            {
                switch (Kind)
                {
                    case TriggerKind.Constant: return 10;
                    case TriggerKind.Interrupt: return StatusCard && Forced ? 20 : Forced ? 21 : 22;
                    case TriggerKind.BoostOrWhenRevealed: return 30;
                    case TriggerKind.Response: return Forced ? 41 : 42;
                    case TriggerKind.Consequential: return 50;
                    default: return 42;
                }
            }
        }

        public bool IsAvailable()
        {
            try
            {
                if (Available != null) return Available();
                if (Offer != null) return Offer.IsAvailable();
                return true;
            }
            catch { return false; }
        }

        public static TriggeredAbility ForcedResponse(string name, string trigger, Func<bool> resolve)
        {
            return new TriggeredAbility { Name = name, Trigger = trigger, Kind = TriggerKind.Response, Forced = true, Resolve = resolve };
        }

        public static TriggeredAbility OptionalResponse(string name, string trigger, Func<bool> resolve)
        {
            return new TriggeredAbility { Name = name, Trigger = trigger, Kind = TriggerKind.Response, Forced = false, Resolve = resolve };
        }

        public static TriggeredAbility ForcedInterrupt(string name, string trigger, Func<bool> resolve)
        {
            return new TriggeredAbility { Name = name, Trigger = trigger, Kind = TriggerKind.Interrupt, Forced = true, Resolve = resolve };
        }

        public static TriggeredAbility OptionalInterrupt(string name, string trigger, Func<bool> resolve)
        {
            return new TriggeredAbility { Name = name, Trigger = trigger, Kind = TriggerKind.Interrupt, Forced = false, Resolve = resolve };
        }

        /// <summary>3단계 — 부스트·공개될 때 능력(게임이 격발하므로 선택이 아니다).</summary>
        public static TriggeredAbility WhenRevealed(string name, string trigger, Func<bool> resolve)
        {
            return new TriggeredAbility { Name = name, Trigger = trigger, Kind = TriggerKind.BoostOrWhenRevealed, Resolve = resolve };
        }

        /// <summary>5단계 — 결과 피해(공격·저지 뒤, 반응보다 나중 — RRG p.13 9단계).</summary>
        public static TriggeredAbility ConsequentialDamage(string name, string trigger, Func<bool> resolve)
        {
            return new TriggeredAbility { Name = name, Trigger = trigger, Kind = TriggerKind.Consequential, Resolve = resolve };
        }
    }

    /// <summary>
    /// 격발 능력 공용 큐 — 모았다가 RRG p.5 등급 순서로 해결한다.
    /// 같은 등급 안은 접수 순서(FIFO). 해결 도중 새로 들어온 항목은 다음 바퀴에서
    /// 다시 정렬해 해결한다(100회 가드 — 무한 연쇄 방지).
    /// UI가 필요한 선택형은 Game.ResolveTriggerQueue가 RunReactions으로 물어보고,
    /// UI가 필요 없는 테스트·단순 해결은 ResolveAll()이 바로 해결한다.
    /// </summary>
    public sealed class TriggerQueue
    {
        private readonly List<TriggeredAbility> _entries = new List<TriggeredAbility>();
        private int _nextSeq;

        public int Count { get { return _entries.Count; } }
        public bool IsEmpty { get { return _entries.Count == 0; } }

        public TriggeredAbility Enqueue(TriggeredAbility ability)
        {
            if (ability == null) return null;
            ability.Sequence = _nextSeq++;
            _entries.Add(ability);
            return ability;
        }

        /// <summary>ReactionOffer를 태그 그대로 큐에 담는다.</summary>
        public TriggeredAbility EnqueueOffer(ReactionOffer offer, string trigger)
        {
            if (offer == null) return null;
            return Enqueue(offer.ToTriggered(trigger));
        }

        /// <summary>정렬된 스냅샷(등급 → 접수 순서) — 테스트·검증용.</summary>
        public IReadOnlyList<TriggeredAbility> Ordered()
        {
            return _entries.OrderBy(a => a.PriorityRank).ThenBy(a => a.Sequence).ToList();
        }

        /// <summary>가장 앞 등급 한 묶음을 큐에서 빼서 접수 순서대로 돌려준다.</summary>
        internal List<TriggeredAbility> TakeTier()
        {
            if (_entries.Count == 0) return new List<TriggeredAbility>();
            int rank = _entries.Min(a => a.PriorityRank);
            List<TriggeredAbility> tier = _entries.Where(a => a.PriorityRank == rank)
                .OrderBy(a => a.Sequence).ToList();
            foreach (TriggeredAbility a in tier) _entries.Remove(a);
            return tier;
        }

        /// <summary>UI 없이 등급 순서대로 전부 해결한다(테스트·자동 효과용).</summary>
        public void ResolveAll()
        {
            int guard = 0;
            while (_entries.Count > 0 && guard++ < 100)
            {
                foreach (TriggeredAbility a in TakeTier())
                {
                    try { if (a.IsAvailable() && a.Resolve != null) a.Resolve(); }
                    catch { /* 한 능력의 실패가 나머지를 막지 않는다(RunReactions와 같은 방침) */ }
                }
            }
        }
    }

    /// <summary>엔진의 공용 반응 창·공격 난입 목록(v1.8.6).</summary>
    public sealed partial class Game
    {
        /// <summary>
        /// 반응 창 — 지금 쓸 수 있는 반응·난입 카드를 한 목록으로 보여 주고, 고른 카드를 처리한 뒤
        /// 남은 카드로 다시 물어본다(여러 장 연속 사용). 쓸 수 있는 카드가 하나뿐이면 그 카드의
        /// 기존 창을 그대로 띄운다. 하나라도 썼으면 true.
        /// </summary>
        /// <param name="interrupt">
        /// v1.9.9 — 난입 타이밍이면 `난입!` 창으로 보여 주고, 여러 장을 한 번에 골라 쓸 수 있게 한다.
        /// (반응 타이밍은 예전처럼 `… 반응!` 창에서 한 장씩 고른다.)
        /// </param>
        public bool RunReactions(string title, IList<ReactionOffer> offers, string cancelLabel = "넘어간다",
                                 Func<string> message = null, bool interrupt = false)
        {
            if (offers == null || offers.Count == 0) return false;
            // v3.15.16 — 공개 과정 반응 대기(RRG v1.8 p.38 REVEAL, 항목 5): 조우 카드 공개 1~4단계가
            //   끝날 때까지 그 공개의 Response는 해결하지 않는다. 난입(interrupt=true — 배반 취소·
            //   피해 방지 등)은 도중에 개입할 수 있어 그대로 해결한다. 대기한 반응은 공개가 끝나면
            //   EndRevealScope → FlushPendingRevealResponses 가 순서대로 해결한다(강제 반응은 선택 창 없이).
            //   반환값 false는 "지금 해결한 반응 없음"이다 — 공개 중 반응 창의 반환값에 의존하는 호출처는
            //   현재 없으며(유일한 사용처 VillainPhase:1983은 난입 창이라 이 분기를 타지 않는다),
            //   대기한 반응은 공개 뒤 플러시에서 해결된다.
            if (_revealDepth > 0 && !interrupt)
            {
                foreach (ReactionOffer o in offers)
                    if (o != null) _pendingRevealResponses.EnqueueOffer(o, title);
                return false;
            }
            bool anyUsed = false;
            int guard = 0;
            while (!GameEnded && guard++ < 12)
            {
                List<ReactionOffer> usable = offers.Where(o => o != null && !W74MercBlocksOffer(o) && o.IsAvailable()).ToList();   // 구간42 A6
                if (usable.Count == 0) break;

                if (usable.Count == 1)
                {
                    // 한 장뿐이면 예전처럼 그 카드의 창을 그대로 띄운다(문구·제목 유지).
                    if (!OfferSingle(usable[0])) break;
                    anyUsed = true;
                    continue;
                }

                // v1.8.6 — 같은 타이밍의 반응 카드를 한 창에 모아 보여 준다.
                var p = new ChoicePrompt
                {
                    Title = interrupt ? StageLabel + " 난입!" : (string.IsNullOrEmpty(title) ? StageLabel + " 반응!" : title),
                    Message = message != null ? message() : "",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = cancelLabel,
                    PreviewCode = usable[0].Code ?? (usable[0].Card != null && usable[0].Card.Def != null ? usable[0].Card.Def.Code : null),
                    SourceName = usable[0].Name,
                    // v1.9.9 — 난입은 여러 장을 한 번에. (반응 창은 예전 그대로 한 장씩)
                    AllowMulti = interrupt
                };
                foreach (ReactionOffer o in usable)
                {
                    // v2.0.1 — Tag 에는 카드를 넣어 UI 가 '손패에서 난입 가능' 방식으로 그릴 수 있게 하고,
                    // 엔진은 Data 에서 원래 ReactionOffer 를 꺼낸다.
                    p.Add(o.DisplayLabel, o.Card != null ? (object)o.Card : o, o.Detail);
                    p.Options[p.Options.Count - 1].Data = o;
                }

                int pick = Choose(p);

                // v1.9.9 — 난입 창에서 여러 장을 체크해 [사용] 으로 넘어온 경우:
                //   고른 순서대로 하나씩 처리하고, 남은 카드가 있으면 다시 물어본다.
                if (p.HasMultiPick)
                {
                    bool usedAny = false;
                    foreach (int idx in p.MultiPicked)
                    {
                        if (idx < 0 || idx >= p.Options.Count) continue;
                        ReactionOffer multi = (p.Options[idx].Data as ReactionOffer) ?? (p.Options[idx].Tag as ReactionOffer);
                        if (multi == null || multi.Use == null || !multi.IsAvailable()) continue;
                        bool ok;
                        try { ok = UseOffer(multi); }
                        catch { ok = false; }
                        if (ok) { usedAny = true; anyUsed = true; }
                        if (GameEnded) break;
                    }
                    if (!usedAny) break;
                    continue;
                }

                if (pick < 0 || pick >= p.Options.Count) break;
                ReactionOffer chosen = (p.Options[pick].Data as ReactionOffer) ?? (p.Options[pick].Tag as ReactionOffer);
                if (chosen == null || chosen.Use == null) break;
                bool used;
                try { used = UseOffer(chosen); }
                catch { used = false; }
                if (!used) break;
                anyUsed = true;
            }
            return anyUsed;
        }

        /// <summary>
        /// v3.15.16 — 공용 격발 큐 해결(RRG v1.8 p.5 · p.20).
        /// 등급(낮은 등급 먼저) 순서대로 한 묶음씩 해결한다. 같은 등급 안에서는
        ///   · 강제 항목: 선택 창 없이 자동으로 해결한다(Forced는 반드시 해결).
        ///   · 선택형 offer: 한 번의 RunReactions 창으로 모아 물어본다(같은 등급 안 선택 순서).
        ///   · offer 없는 선택형: 내부에서 직접 묻거나 바로 해결한다.
        /// 해결 도중 새로 들어온 항목(연쇄 격발)은 다음 바퀴에서 다시 정렬해 해결한다.
        /// title/message는 선택형 offer 창의 문구(없으면 RunReactions 기본값).
        /// </summary>
        public void ResolveTriggerQueue(TriggerQueue q, string title = null, Func<string> message = null,
                                        string cancelLabel = "넘어간다")
        {
            if (q == null) return;
            int guard = 0;
            while (!GameEnded && !q.IsEmpty && guard++ < 100)
            {
                List<TriggeredAbility> tier = q.TakeTier();
                if (tier.Count == 0) break;
                // v3.15.16 — 공개 과정 반응 대기(RRG v1.8 p.38 REVEAL, 항목 5): 공개 중에는
                //   Response(41·42)·결과 피해(50) 등급만 대기 큐로 넘긴다. 상수·난입·공개될 때
                //   (When Revealed) 등급은 공개 과정 자체라 지금 해결한다. 대기한 항목은 공개가
                //   끝나면 EndRevealScope가 플러시한다. (q가 대기 큐 자체면 다시 담지 않는다 —
                //   플러시 중 새 공개가 열려도 바깥 플러시 루프가 마저 해결한다.)
                //   ※ 순서 결정보다 대기 판정을 먼저 한다 — 대기할 묶음에 지금 순서 창을 띄우면
                //   플러시 때 같은 묶음을 또 묻게 되기 때문이다. 대기한 묶음의 순서는 플러시 때
                //   (q == _pendingRevealResponses) 아래에서 한 번만 정한다.
                if (_revealDepth > 0 && tier[0].PriorityRank >= 41 && !ReferenceEquals(q, _pendingRevealResponses))
                {
                    foreach (TriggeredAbility a in tier) _pendingRevealResponses.Enqueue(a);
                    continue;
                }
                // v3.15.17 — 항목 I·J: 2인 동시 격발 순서(RRG v1.8 p.5 · p.40 — 같은 굵은
                //   타이밍 격발은 선 플레이어가 해결 순서를 정한다). 같은 등급 묶음을 꺼낸
                //   직후(대기 판정 뒤, 실제 해결 직전)에 연결한다. 1인·묶음 1장·한 플레이어의
                //   능력만이면 묻지 않고 기본 순서(선 플레이어 우선, 접수 순서)를 그대로
                //   돌려준다(ChooseSimultaneousOrder). 강제/선택을 나누기 전에 묶음 전체에
                //   적용하므로, 강제 능력끼리의 순서도 선 플레이어가 정한다(RRG p.20 — 강제
                //   능력도 같은 순간이면 선 플레이어 결정).
                tier = ChooseSimultaneousOrder(tier, title);
                bool tierIsInterrupt = tier[0].Kind == TriggerKind.Interrupt;

                // 강제 항목 — 자동 해결(선택 창 없음). 해결 도중 게임이 끝나면 멈춘다
                // (예전 순차 코드의 !GameEnded 가드와 같다 — 보복으로 히어로가 쓰러지면 남은 반응은 스킵).
                foreach (TriggeredAbility a in tier.Where(a => a.Forced))
                {
                    if (GameEnded) break;
                    if (a.Offer != null && W74MercBlocksOffer(a.Offer)) continue;   // 구간42 A6
                    ResolveTriggerEntry(a);
                }
                if (GameEnded) break;

                // 선택형 offer — 한 창에 모아 묻는다.
                List<TriggeredAbility> withOffer = tier.Where(a => !a.Forced && a.Offer != null).ToList();
                if (withOffer.Count > 0)
                {
                    RunReactions(title, withOffer.Select(a => a.Offer).ToList(), cancelLabel, message, tierIsInterrupt);
                    if (GameEnded) break;
                }

                // offer 없는 선택형 — 내부 프롬프트·즉시 해결.
                foreach (TriggeredAbility a in tier.Where(a => !a.Forced && a.Offer == null))
                {
                    if (GameEnded) break;
                    ResolveTriggerEntry(a);
                }
            }
            if (!q.IsEmpty && !GameEnded)
                Say("격발 큐가 너무 많아 나머지는 해결하지 않았습니다.");
        }

        /// <summary>
        /// v3.15.17 — 항목 I: ReactionOffer 목록을 공용 격발 큐로 해결하는 다리(직접 RunReactions
        /// 호출처의 이관용). offer마다 종류 태그를 달아 큐에 담고 ResolveTriggerQueue로 해결한다.
        ///   · kind(또는 kindOf가 돌려준 종류)를 offer에 달아 큐에 담는다 — 호출처가 원문대로
        ///     종류를 정한다. 같은 목록 안에서 종류가 갈리는 경우(부스트 창: 08024만 Response)는
        ///     kindOf로 카드별로 정한다.
        ///   · 선택형 offer는 큐가 한 번의 RunReactions 창으로 모아 묻는다(옛 직접 호출과 같은 창 —
        ///     1장이면 OfferSingle, 난입이면 여러 장 한 번에 고르기). 강제 offer는 선택 창 없이 자동 해결.
        ///   · 공개 중이면 Response 등급은 대기 큐로 넘어가고(ResolveTriggerQueue의 공개 대기 규칙),
        ///     Interrupt 등급은 도중에 바로 해결된다 — 옛 RunReactions의 공개 중 분기와 같은 갈래.
        ///   · 반환값이 없다: "썼는가"가 필요한 호출처(나이트크롤러)는 offer.Use를 감싸서 따로 센다.
        /// </summary>
        public void ResolveOffersViaQueue(IList<ReactionOffer> offers, string trigger, TriggerKind kind,
                                          string title = null, Func<string> message = null,
                                          string cancelLabel = "넘어간다",
                                          Func<ReactionOffer, TriggerKind> kindOf = null)
        {
            if (offers == null || offers.Count == 0) return;
            var queue = new TriggerQueue();
            foreach (ReactionOffer o in offers)
            {
                if (o == null) continue;
                if (W6WrappedBlocksOffer(o)) continue;   // 결정8-8 — 금속 라벨 난입/반응 제시 금지
                o.Kind = kindOf != null ? kindOf(o) : kind;
                queue.EnqueueOffer(o, trigger);
            }
            ResolveTriggerQueue(queue, title, message, cancelLabel);
        }

        /// <summary>
        /// v3.15.18 — 항목 E: 단건 Choose 프롬프트 반응 1건을 공용 격발 큐로 해결하는 다리.
        /// RunReactions를 거치지 않고 직접 Choose()로 묻던 단건 반응(블랙 위도우·뒤로
        /// 물러서세요!·내 뒤로!·"그렇게는 안 돼!"/거미 찌리릿·현실 왜곡/질서와 혼돈·
        /// 첩보·패기·최선의 방어…)을 이 다리로 옮긴다(RRG v1.8 p.5 동시 타이밍 우선순위).
        ///   · kind 태그가 등급을 정한다: 취소류·방어 난입은 Interrupt(2단계)라 조우 공개
        ///     도중에도 대기하지 않고 바로 해결되고(RRG p.38 — 공개 과정에 개입하는 난입),
        ///     Response(4단계, 패기 12016)는 공개 중이면 대기 큐로 넘어가 공개가 끝난 뒤
        ///     해결된다.
        ///   · 한 번만 묻는다: Use가 한 번 실행되면 Available이 닫혀, 같은 카드가 손패에
        ///     또 있어도(RunReactions의 반복 창) 두 번째로 다시 묻지 않는다 — 옛 단건
        ///     프롬프트가 1회만 묻던 것과 같다. 거절하면(취소 버튼) 그대로 끝난다.
        ///   · 창은 OfferSingle이 그린다: offer의 Title·Message·Code(미리보기)·Label
        ///     (선택지 문구)·Detail을 옛 프롬프트 문구 그대로 실어 보내면 창이 유지된다.
        ///   · 반환값은 "지금 해결됐는가"다. Interrupt는 도중 해결되므로 취소 성공 여부를
        ///     그대로 돌려주고, 공개 중에 대기한 Response는 아직 해결 전이라 false다
        ///     (대기한 반응은 EndRevealScope 플러시에서 해결된다).
        /// </summary>
        public bool ResolveSingleOfferViaQueue(ReactionOffer offer, string trigger, TriggerKind kind)
        {
            if (offer == null) return false;
            bool done = false;
            bool used = false;
            Func<bool> available = offer.Available;
            Func<bool> use = offer.Use;
            offer.Available = () => !done && (available == null || available());
            offer.Use = () =>
            {
                if (done) return false;
                done = true;
                used = use != null && use();
                return used;
            };
            ResolveOffersViaQueue(new List<ReactionOffer> { offer }, trigger, kind);
            return used;
        }

        /// <summary>큐 항목 1건을 해결한다 — 실패해도(예외) 나머지는 이어서 해결한다.</summary>
        private void ResolveTriggerEntry(TriggeredAbility a)
        {
            if (a == null) return;
            // 효과 출처 범위 — 강제 능력·offer 없는 격발도 출처 카드 이름이 창에 실린다.
            string code = a.Offer != null
                ? (a.Offer.Code ?? (a.Offer.Card != null && a.Offer.Card.Def != null ? a.Offer.Card.Def.Code : ""))
                : "";
            string summary = a.Offer != null ? a.Offer.Label : "";
            try
            {
                // 구간14 재검수 C — 출처 카드까지 실어 피해 귀속 판정에 쓴다.
                using (EffectScope(a.Name, code, summary, a.Offer != null ? a.Offer.Card : null,
                                       controllerOverride: a.Offer != null ? a.Offer.Owner : null))
                    if (a.IsAvailable() && a.Resolve != null) a.Resolve();
            }
            catch { /* RunReactions와 같은 방침: 한 능력의 실패가 나머지를 막지 않는다 */ }
        }

        // ══════════════════════════════════════════════════════════════════
        //  v3.15.16 — 공개 과정 반응 대기 큐(항목 5) + 해결 기록 장부(항목 4)
        // ══════════════════════════════════════════════════════════════════

        /// <summary>지금 조우 카드 공개(1~4단계) 중인가 — RevealDrawnEncounterCard가 올리고 내린다.</summary>
        private int _revealDepth;

        /// <summary>공개 중인지(공개 과정 반응 대기·공개 시 장부의 적용 범위 판정용).</summary>
        public bool IsRevealing { get { return _revealDepth > 0; } }

        /// <summary>공개 중에 대기한 Response·결과 피해(공개가 끝나면 순서대로 해결).</summary>
        private readonly TriggerQueue _pendingRevealResponses = new TriggerQueue();

        private bool _flushingRevealResponses;

        /// <summary>이번 공개의 세대 — 공개마다 1씩 올려 같은 카드의 When Revealed 재해결을 구분한다.</summary>
        public int RevealGeneration;

        /// <summary>조우 카드 공개 시작 — 반응 대기와 공개 시 장부의 범위를 연다(Encounter.cs).</summary>
        public void BeginRevealScope() { _revealDepth++; }

        /// <summary>
        /// 조우 카드 공개 종료 — 깊이가 0이 되면 대기한 반응을 순서대로 해결한다.
        /// 중첩 공개(블랙 위도우 취소로 한 장 더 공개)는 바깥 공개가 끝날 때 함께 플러시한다 —
        /// 그 사이에는 사용자 행동이 끼지 않는 동기 구간이라 순서가 바뀌지 않는다.
        /// </summary>
        public void EndRevealScope()
        {
            if (_revealDepth > 0) _revealDepth--;
            if (_revealDepth == 0) FlushPendingRevealResponses();
        }

        /// <summary>대기한 공개 반응을 공용 큐로 해결한다(강제 반응은 선택 창 없이 자동 해결).</summary>
        public void FlushPendingRevealResponses()
        {
            if (_flushingRevealResponses || _pendingRevealResponses.IsEmpty) return;
            _flushingRevealResponses = true;
            try
            {
                int guard = 0;
                while (!_pendingRevealResponses.IsEmpty && !GameEnded && guard++ < 100)
                    ResolveTriggerQueue(_pendingRevealResponses);
            }
            finally { _flushingRevealResponses = false; }
            if (!_pendingRevealResponses.IsEmpty && !GameEnded)
                Say("대기한 공개 반응이 너무 많아 나머지는 해결하지 않았습니다.");
        }

        /// <summary>
        /// v3.15.16 — 해결 기록 장부(항목 4): 이미 해결한 능력을 같은 범위 안에서 또 해결하지 않는다.
        /// 키는 "범위:카드Uid:능력:세대" 형태("boost:&lt;uid&gt;" = 이번 활성화,
        /// "reveal:&lt;트리거&gt;:&lt;팩&gt;:&lt;uid&gt;:&lt;세대&gt;" = 이번 공개). 범위가 끝나면
        /// ClearResolveLedger(범위)로 비운다. 의도된 재해결(언론 보도 02049)은 NextRevealGeneration()으로
        /// 세대를 올려 새 키가 되게 한다. 반응(Response)은 발생별 ID가 없어 장부로 묶지 않는다 —
        /// 같은 반응이 다른 격발에 다시 나는 것은 정상이며, 큐의 Available() 검사가 그 자리를 지킨다.
        /// </summary>
        private readonly HashSet<string> _resolveLedger = new HashSet<string>();

        /// <summary>아직 해결하지 않은 키면 기록하고 true, 이미 해결한 키면 false(중복 호출 차단용).</summary>
        public bool TryMarkResolved(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (_resolveLedger.Contains(key)) return false;
            _resolveLedger.Add(key);
            return true;
        }

        /// <summary>이 키가 이미 해결됐는가.</summary>
        public bool IsResolved(string key)
        {
            return !string.IsNullOrEmpty(key) && _resolveLedger.Contains(key);
        }

        /// <summary>
        /// 장부에서 해당 범위의 키만 비운다(범위 접두사 "boost:"·"reveal:" 등).
        /// scope가 비어 있으면 전부 비운다.
        /// </summary>
        public void ClearResolveLedger(string scope)
        {
            if (string.IsNullOrEmpty(scope)) { _resolveLedger.Clear(); return; }
            string prefix = scope + ":";
            _resolveLedger.RemoveWhere(k => k.StartsWith(prefix, StringComparison.Ordinal));
        }

        /// <summary>공개 세대를 1 올리고 돌려준다 — 의도된 When Revealed 재해결(언론 보도)용.</summary>
        public int NextRevealGeneration() { return ++RevealGeneration; }

        /// <summary>
        /// 반응·난입 효과를 그 카드의 효과 범위 안에서 실행한다(2026-12-17).
        /// 실행 중 뜨는 대상 선택·프롬프트 창에 출처 카드 이름과 효과 요약이 실린다.
        /// </summary>
        private bool UseOffer(ReactionOffer offer)
        {
            if (offer == null || offer.Use == null) return false;
            string code = offer.Code ?? (offer.Card != null && offer.Card.Def != null ? offer.Card.Def.Code : "");
            // 구간14 재검수 C — 출처 카드까지 실어 피해 귀속 판정에 쓴다
            // (동료 반응 피해와 조종 업그레이드 반응 피해를 가른다).
            // 정리2 묶음1 — offer 실행은 그 능력 자체의 해결이라 이벤트 카드여도 라벨을 싣는다.
            using (EffectScope(offer.Name, code, offer.Label, offer.Card, abilityLabel: true,
                               attackLabel: offer.AbilityAttackLabel, thwartLabel: offer.AbilityThwartLabel,
                               controllerOverride: offer.Owner))
                return offer.Use();
        }

        /// <summary>반응 카드 하나만 남았을 때 — 그 카드의 창(제목·문구)을 그대로 띄우고 처리한다.</summary>
        private bool OfferSingle(ReactionOffer offer)
        {
            if (offer == null || offer.Use == null) return false;
            var p = new ChoicePrompt
            {
                Title = string.IsNullOrEmpty(offer.Title)
                    ? StageLabel + " " + (offer.IsForced ? "강제 " : "") + (offer.Kind == TriggerKind.Interrupt ? "난입!" : "반응!")
                    : offer.Title,
                Message = offer.CurrentMessage() ?? "",
                PreviewCode = offer.Code ?? (offer.Card != null && offer.Card.Def != null ? offer.Card.Def.Code : null),
                SourceName = offer.Name,
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add(offer.DisplayLabel, offer.Card != null ? (object)offer.Card : offer, offer.Detail);
            p.Options[p.Options.Count - 1].Data = offer;   // v2.0.1 — 엔진은 Data 로 원래 객체를 꺼낸다
            if (Choose(p) != 0) return false;
            try { return UseOffer(offer); }
            catch { return false; }
        }

        /// <summary>손패에서 버리고 비용을 지불하는 카드의 공용 결제 — 지불했으면 true.</summary>
        private bool PayThenDiscard(Card card, string title, int cost)
        {
            if (card == null) return false;
            // 구간17 P1 — 손에서 내는 난입/반응 이벤트도 스타로드 할인 제안(일반 플레이와 같은 게이트).
            int facedownBefore = Active.FacedownEncounters.Count;
            bool starLordDiscounted = false;
            if (IsHandLike(card) && LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("17001a", "what-could-go-wrong"), Identity, Active))
            {
                int discounted = Wave3OfferStarLordDiscount(card, cost);
                if (discounted < cost)
                {
                    LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("17001a", "what-could-go-wrong"), Identity, Active);
                    starLordDiscounted = true;
                }
                cost = discounted;
            }
            PaymentResult w6Pay = null;
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = title,
                    CardKo = card.Def.Ko,
                    Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                    Card = card.Def,
                    PlayingCard = card,
                    Cost = cost
                };
                req.Options.AddRange(BuildPaymentOptions(card));
                PaymentResult pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled)
                {
                    // 구간17 재검수 P1 — 결제 취소면 할인으로 받은 뒷면 조우 카드를 되돌린다
                    //   (한도 차감은 일반 플레이 롤백과 같이 남는다).
                    if (starLordDiscounted && Active.FacedownEncounters.Count > facedownBefore)
                    {
                        Card given = Active.FacedownEncounters[Active.FacedownEncounters.Count - 1];
                        Active.FacedownEncounters.RemoveAt(Active.FacedownEncounters.Count - 1);
                        given.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(given);
                        StarLordDiscountUsed = false;
                    }
                    return false;
                }
                w6Pay = pay;
                var defenseSnap = BeginDefensePaymentSnapshot();   // 큰 변경 — 방어 결제 복원 기록
                ApplyPayment(pay, cost, card);
                if (IsHandLike(card)) DiscardFromHand(card);
                EndDefensePaymentSnapshot(defenseSnap);
            }
            else
            {
                ConsumeOneShotDiscounts(card);   // 큰 변경 — 비용 0 난입도 일회성 할인 소모(잔존 근사 29)
                var defenseSnap0 = BeginDefensePaymentSnapshot();
                if (IsHandLike(card)) DiscardFromHand(card);
                EndDefensePaymentSnapshot(defenseSnap0);
            }
            // 웨이브6 검수 A — 난입 이벤트 비용으로 쓴 방어 에너지(32018)·공격 에너지(32047)도 발동한다.
            if (w6Pay != null) W6OnEventPayment(card, w6Pay);
            Wave3OnCardPlayed(card);   // 웨이브3 재검사 — 난입/반응 이벤트도 플레이한 카드로 센다(가모라)
            SmAfterCardPlayed(card);    // 웨이브5 검수 A — 스카이 디스트로이어(27055)
            Wave2OnAspectCardPlayed(card);   // v3.13.9 — 스파이더우먼 '초인적 민첩'(난입/반응 성향 카드 포함)
            // 전수 재검사 — 난입/반응 이벤트도 09030 주문 무효화(효과 취소)와
            //   09027 신체적 피로(추가 비용 소모·의무 버림)를 탄다. 취소면 false.
            if (Wave1BEventPlayedSideEffects(card)) { AttackEnergyBonusPending = 0; return false; }   // 구간53 — 취소된 이벤트의 공격 에너지 +1 소멸
            OfferMorphogenetics(card);   // 구간8 — 난입 [[공격]]/[[저지]]/[[방어]] 이벤트도 형태 유전
            W101AfterInterruptEventPlayed(card);   // 구간55 E6 — 난입 이벤트 뒤 형태 반응(56032~56035)
            return true;
        }

        /// <summary>
        /// 큰 변경(2026-12-25) — 히어로가 지금 이 적을 (attack) 라벨 능력으로
        /// 공격할 수 없는 이유(없으면 null). 카운터 펀치처럼 대상이 고정된 공격
        /// 능력의 제시 가능 판정에 쓴다. 종전에는 경호만 봐서 미스티크(32080)·
        /// 독기 어린 속삭임(62030)·과거와 대면(49022) 등에서는 비용을 낸 뒤
        /// StrikeAndRetaliate에서 0피해로 끝났다. 판정은 대상 선택
        /// (PickEnemyCandidates ignoreGuard=false)과 StrikeAndRetaliateCore의
        /// 개시 차단 조건을 합친 것이며, 부수효과 없이 순수하게 판정한다
        /// (Say를 내는 판정은 silent로 부른다). 속박·거미줄 포획처럼 공격을
        /// 대신하는 강제 효과는 개시 자체를 막지 않으므로 여기서 막지 않고
        /// StrikeAndRetaliate의 대체 처리에 맡긴다. 기절도 개시는 가능하고
        /// 능력 전체가 취소되는 처리라 여기서 막지 않는다.
        /// </summary>
        public string HeroAttackTargetBlockedReason(Card target)
        {
            if (target == null || !Enemies.Contains(target)) return "공격 대상이 없습니다";
            // 공격자(히어로) 쪽 공격 불가 — 공격 이벤트 플레이 차단과 같은 조건.
            if (VisionCannotAttack) return "비실체 상태라 공격할 수 없습니다";
            if (W105CannotAttack()) return "평화주의 때문에 공격할 수 없습니다";
            if (W6CannotAttack) return "영구 위상 상태라 공격할 수 없습니다";
            if (W63CannotAttack) return "잃어버린 바이저 때문에 공격할 수 없습니다";
            if (W113CannotThwartOrAttack()) return "투옥됨 상태라 공격할 수 없습니다";
            if (W92AttackBlocked(Identity, target, silent: true))
                return "기절 그물·A.I.M. 과학자 조건 때문에 공격할 수 없습니다";
            if (W98EncasedBlocksAttack(Identity, target, silent: true))
                return "얼음에 갇혀 있어 얼음에 갇히다가 아닌 적을 공격할 수 없습니다";
            if (ValkyrieAttackBlocked(Identity, target, announce: false))
                return "아더월드의 문제 때문에 죽음의 빛이 장착된 적을 공격할 수 없습니다";
            bool isVillain = target == Villain || IsCrewVillain(target);
            if (isVillain)
            {
                if (GuardMinionInPlay && !Wave4IgnoresGuard)
                    return "경호 하수인과 교전 중이라 빌런을 공격할 수 없습니다";
                if (target == Villain && Play.Any(c => c.Def != null && c.Def.Code == "11049"))
                    return "캉에 대한 두려움 때문에 빌런을 공격할 수 없습니다";
                if (target == Villain && W6MystiqueBlocksVillain)
                    return "미스티크가 플레이에 있어 빌런을 공격할 수 없습니다";
                if (target == Villain && W84CannotAttackVillain(Active))
                    return "과거와 대면 때문에 이번 단계 빌런을 공격할 수 없습니다";
                if (IsCrewVillain(target) && CrewAttackBlocked(target, silent: true))
                    return "도발·팀을 위한 희생 때문에 이 빌런을 공격할 수 없습니다";
            }
            else
            {
                if (!KangCardInActiveZone(target)) return "다른 시간대의 적은 공격할 수 없습니다";
                if (W115CannotBeAttacked(target))
                    return "독기 어린 속삭임 때문에 [[서펜트 소사이어티]] 하수인은 공격받을 수 없습니다";
            }
            if (W84ShawCannotBeAttacked(target))
                return "세바스찬 쇼는 이번 단계 다시 공격받을 수 없습니다";
            return null;
        }

        /// <summary>
        /// 정리2 묶음1 C4 — 카운터 펀치(01077·21062·19014) 공용 처리.
        /// Response (attack): 히어로가 방어한 뒤 그 적에게 히어로 공격력만큼 피해.
        /// 세 코드가 같은 효과라 손패 취급 영역(조캐스타 등 장착 이벤트 포함)의
        /// 사본마다 offer를 만들고, 경호 중에는 빌런을 대상으로 쓸 수 없으며,
        /// 기절 상태면 비용을 낸 뒤 기절만 제거하고 피해는 없다. 결제는
        /// PayThenDiscard 공용 경로(비용 보정·플레이한 카드 반응)를 탄다 —
        /// 전에는 01077·21062가 버리기만 해 그 반응들을 건너뛰었다.
        /// </summary>
        public List<ReactionOffer> CounterPunchOffers(Card attacker)
        {
            var offers = new List<ReactionOffer>();
            if (attacker == null) return offers;
            foreach (Card cp in HandLikeCards()
                         .Where(c => c.Def != null &&
                                     (c.Def.Code == "01077" || c.Def.Code == "21062" || c.Def.Code == "19014"))
                         .ToList())
            {
                Card card = cp;
                offers.Add(new ReactionOffer
                {
                    Name = "카운터 펀치",
                    Label = attacker.Name + "에게 피해 " + HeroAtk,
                    Detail = "카운터 펀치 (손패)",
                    Code = card.Def.Code,
                    Card = card,
                    Title = "카운터 펀치",
                    // 큰 변경 — 능력 단위 라벨 명시(이 능력은 (attack)이다).
                    AbilityAttackLabel = true,
                    AbilityThwartLabel = false,
                    MessageOf = () => $"방어한 상대에게 피해 {HeroAtk}점을 줄까요?" +
                        (HeroAttackTargetBlockedReason(attacker) is string blocked
                            ? $" ({blocked})" : ""),
                    Available = () => !GameEnded && Enemies.Contains(attacker) && IsHandLike(card) &&
                        CanAfford(ComputeCost(card.Def)) &&
                        HeroAttackTargetBlockedReason(attacker) == null,
                    Use = () =>
                    {
                        if (!IsHandLike(card) || !Enemies.Contains(attacker)) return false;
                        // 큰 변경 — 제시 뒤 조건이 바뀌었으면 비용을 내기 전에 막는다.
                        if (HeroAttackTargetBlockedReason(attacker) != null) return false;
                        if (!PayThenDiscard(card, "카운터 펀치", ComputeCost(card.Def))) return false;
                        if (Identity != null && Identity.Stunned)
                        {
                            Identity.Status &= ~Status.Stunned;
                            Say("카운터 펀치: 기절 상태라 피해를 주지 못하고 기절만 제거합니다.");
                            Ui.Animate(AnimKind.Status, Identity.Uid, "기절!");
                            return true;
                        }
                        int dmg = HeroAtk;
                        Say($"카운터 펀치! {attacker.Name}에게 피해 {dmg}점");
                        Ui.Animate(AnimKind.HeroStrike, attacker.Uid, dmg.ToString());
                        Ui.Pause(240);
                        StrikeAndRetaliate(Identity, attacker, dmg, "카운터 펀치", true);
                        return true;
                    }
                });
            }
            return offers;
        }

        // ══════════════════════════════════════════ 전 플레이어 난입 창 (v3.15.22 항목 18)

        /// <summary>
        /// 격발 조건이 '당신(you)'이 아니라 '히어로/아군 캐릭터(a hero·a friendly character)'인
        /// 피해 방지 난입은 피해 받는 플레이어만이 아니라 전 플레이어가 자기 손패·필드에서
        /// 쓸 수 있다(RRG v1.8 난입은 조건을 만족하는 어느 플레이어든 개시 가능).
        /// 후보 순서: 지금 처리 중인 플레이어(피해 대상) 먼저, 그다음 선 플레이어 순서.
        /// 탈락한 플레이어는 제외한다. 1인 게임에서는 기존 동작과 같다.
        /// </summary>
        private IEnumerable<PlayerState> InterruptOwnersInOrder()
        {
            if (Players.Count == 0) yield break;
            if (!Active.Defeated) yield return Active;
            foreach (PlayerState p in LivingPlayersFromFirst())
                if (p != Active) yield return p;
        }

        /// <summary>
        /// 웨이브4 확인 필요 12 — 조캐스타(26013)·블랙 팬서(23012)에게 뒷면으로 장착된
        /// 이벤트는 "손에 있는 것처럼 플레이할 수 있다". 손패 기준 수집(방어 난입 창 등)에
        /// 이 장착 이벤트도 포함한다. 동료 본문이 무효면 포함하지 않는다.
        /// </summary>
        public List<Card> AttachedPlayableEvents(PlayerState p)
        {
            var list = new List<Card>();
            if (p == null) return list;
            foreach (Card ally in p.Play)
            {
                if (ally == null || ally.Def == null) continue;
                // 웨이브5 검수 A — 27007 조지 스테이시(서포트) 장착 이벤트도 손에 있는 것처럼 플레이 가능.
                if (ally.Def.Code != "26013" && ally.Def.Code != "23012" && ally.Def.Code != "27007") continue;
                if (IsTextBlanked(ally)) continue;
                foreach (Card a in ally.Attachments)
                    if (a != null && a.Def != null && a.Def.Kind == CardType.Event && !list.Contains(a))
                        list.Add(a);
            }
            return list;
        }

        /// <summary>손패 + 장착 이벤트(손에 있는 것처럼 플레이 가능) 목록. p가 null이면 Active.</summary>
        public List<Card> HandLikeCards(PlayerState p = null)
        {
            p = p ?? Active;
            var list = new List<Card>(p.Hand);
            foreach (Card c in AttachedPlayableEvents(p))
                if (!list.Contains(c)) list.Add(c);
            return list;
        }

        /// <summary>그 카드가 지금 Active 기준으로 손에 있는 것처럼 플레이 가능한가.</summary>
        public bool IsHandLike(Card c)
        {
            if (c == null) return false;
            if (Hand.Contains(c)) return true;
            return AttachedPlayableEvents(Active).Contains(c);
        }

        /// <summary>손패/장착 이벤트에서 그 코드를 찾는다(없으면 null).</summary>
        public Card FindHandLikeCard(string code, PlayerState p = null)
        {
            return HandLikeCards(p).FirstOrDefault(c => c.Def != null && c.Def.Code == code);
        }

        /// <summary>
        /// 전 플레이어 손패에서 난입 카드를 찾는다 — 비용은 그 카드 소유 플레이어 기준으로
        /// 낼 수 있어야 한다. requireHeroForm이면 소유 플레이어가 히어로 형태여야 한다
        /// (Hero Interrupt). 찾으면 owner에 소유 플레이어를 담는다. Use에서는
        /// using (As(owner)) 안에서 결제·버리기를 해야 소유자 손패/자원에서 나간다.
        /// </summary>
        private Card FindInterruptHandCard(string code, bool requireHeroForm, out PlayerState owner)
        {
            owner = null;
            foreach (PlayerState p in InterruptOwnersInOrder())
            {
                if (requireHeroForm && p.Form != Form.Hero) continue;
                // 웨이브4 확인 필요 12 — 장착 이벤트(조캐스타·블랙 팬서)도 손패처럼 수집한다.
                Card card = FindHandLikeCard(code, p);
                if (card == null) continue;
                using (As(p))
                {
                    if (!CanAfford(ComputeCost(card.Def))) continue;
                }
                owner = p;
                return card;
            }
            return null;
        }

        /// <summary>전 플레이어 필드에서 난입 준비 카드를 찾는다(마법 방패 15008 등).</summary>
        private Card FindInterruptPlayCard(string code, bool requireHeroForm, out PlayerState owner)
        {
            owner = null;
            foreach (PlayerState p in InterruptOwnersInOrder())
            {
                if (requireHeroForm && p.Form != Form.Hero) continue;
                Card card = p.Play.FirstOrDefault(c => c.Def.Code == code && !IsTextBlanked(c));   // 구간14 — 본문 무효면 제시하지 않음
                if (card == null) continue;
                owner = p;
                return card;
            }
            return null;
        }

        // ══════════════════════════════════════════ 공격 피해를 줄이는 난입 목록 (v1.8.6)

        /// <summary>
        /// 공격을 받으려 할 때 쓸 수 있는 난입 카드 전부를 한 목록으로 — 방패 방어 · 여유 공간 · 에너지 배리어 ·
        /// 노바 · 방어 태세 · 경고. 여러 장이 있으면 한 창에서 골라 이어서 쓸 수 있다.
        /// </summary>
        /// <summary>
        /// v3.13.3 — 간접 피해처럼 '공격이 아닌 피해'에 쓰는 "피해를 받으려 할 때" 난입.
        /// 공격 전용 난입(역장 투사·충격 흡수 슈트 등)은 넣지 않고, 인쇄문이 "당신이 피해를 받으려 할 때"인
        /// 카드만 모은다 — 에너지 배리어(05017/31018) · 방어 태세(08032) · 경고(09021) · 역장 발생기(31019).
        /// </summary>
        public int OfferIndirectDamagePrevention(int amount, Card target, Card attacker = null)
        {
            if (amount <= 0 || GameEnded) return amount;
            if (target != null && target.Tough) return amount;   // 강인함이 방지 난입보다 먼저 막는다
            var box = new int[] { amount };
            var usedBarriers = new HashSet<string>();
            var offers = new List<ReactionOffer>();
            // v3.15.19 — 방패 방어(03005)·여유 공간(05005)는 '<i>(defense)</i>' 난입이지만 발동 조건이
            //  "피해를 받으려 할 때"라 간접 피해에도 쓸 수 있다(RRG 방어 능력). 아이덴티티가
            //  대상일 때만 제시한다. (전에는 간접 피해에 제시되지 않았다.)
            offers.AddRange(Wave1DamagePreventionOffers(box, usedBarriers, target == Identity, target == Identity));   // 정리1A C9 — 배리어는 아이덴티티 피해에만
            // 방어 태세 · 경고 · 사이드 스텝 — '당신'이 피해를 받을 때만
            if (target == Identity) offers.AddRange(Wave1BDamagePreventionOffers(box, target));
            // 웨이브4 재검사(26) — 옆걸음(26019)은 "피해를 받으려 할 때"라 비공격 피해에도 쓸 수 있다.
            if (target == Identity) offers.AddRange(V38AttackInterruptOffers(box, null).Where(o => o.Code == "26019"));
            // 웨이브5 검수 A — 27014 공중제비는 "when you would take any amount of damage"라
            //   간접 피해 등 비공격 피해에도 쓸 수 있다.
            if (target == Identity) offers.AddRange(SmAttackInterruptOffers(box, null));
            // 웨이브5 재검사 — 카툰 물리학(30009)도 "아이덴티티가 피해를 받으려 할 때"라
            //   비공격 피해에 쓸 수 있다(전에는 공격 피해 창에만 있었다).
            if (target == Identity) offers.AddRange(W5FAttackInterruptOffers(box, null).Where(o => o.Code == "30009"));
            // v3.15.11 — 반격(18004)·받아넘기기(19006): 인쇄대로 '어떤 피해든' 막을 수 있다.
            if (target == Identity) offers.AddRange(Wave3AnyDamageInterruptOffers(box));
            // 구간41 E4 — 간접 "공격" 피해면 공격자를 넘겨 공중 개입(42014)을 제시한다.
            // 비공격 간접 피해는 공격자가 없어 제시되지 않는다. 공중 민첩성은 공격 개시 창 전용이라 제외.
            offers.AddRange(W73AttackInterruptOffers(box, attacker ?? StandTogetherIndirectAttacker, target,
                excludeAerialAgility: true));
            // v3.16.3 — 데드풀 긁힌 것도 아님(44017)
            offers.AddRange(W74AttackInterruptOffers(box, attacker ?? StandTogetherIndirectAttacker, target));   // 구간42 E2 — 간접 공격 피해만
            // Wave 10 — 고양이 같은 반사신경(56006): "피해를 받으려 할 때"라 간접 피해에도 제시
            offers.AddRange(W101DamagePreventionOffers(box, target, null));
            // 웨이브3 확인 필요 5 — 장갑판(16162)은 DealDamage 공용 경로에서 묻는다
            // (간접 피해도 결국 DealDamage를 타므로 여기서 따로 제시하면 이중 창이 된다).
            // 정리1A C9 — 에너지 배리어(31018)는 Wave1DamagePreventionOffers 공용 offer로 이동했다.
            // 역장 발생기(31019) — 강제 난입, 받을 피해만큼 에너지 카운터 제거.
            // v3.15.16 — 원문 "Forced Interrupt: When you would take any amount of damage..."
            //   (cards.json 31019 textEn). 강제라 선택 창 없이 자동 해결한다.
            offers.Add(new ReactionOffer
            {
                Name = "역장 발생기",
                Label = "피해를 에너지 카운터로 막는다",
                Detail = "역장 발생기 (필드)",
                Code = "31019",
                Kind = TriggerKind.Interrupt,
                IsForced = true,
                Title = "역장 발생기",
                MessageOf = () => $"피해 {box[0]}점을 에너지 카운터로 막을까요?",
                Available = () => !GameEnded && box[0] > 0 && target == Identity &&
                    Play.Any(c => c.Def.Code == "31019" && c.Counters > 0),
                Use = () =>
                {
                    Card fg = Play.FirstOrDefault(c => c.Def.Code == "31019" && c.Counters > 0);
                    if (fg == null) return false;
                    int use = Math.Min(fg.Counters, box[0]);
                    fg.Counters -= use;
                    box[0] -= use;
                    Say($"역장 발생기: 에너지 카운터 {use}개 제거 → 피해 {use}점 방지 (남은 피해 {box[0]})");
                    if (fg.Counters <= 0) DiscardFromPlay(fg, "에너지 카운터 소진");
                    return true;
                }
            });
            if (offers.Count == 0) return amount;
            // v3.15.16 — "피해를 받으려 할 때" 난입 창을 공용 큐로 해결한다(RRG p.5 2단계).
            //   강제 난입(역장 발생기 31019)은 선택 창 없이 먼저 자동 해결되고, 나머지는
            //   한 창에 모아 묻는다. offer 생성처가 여러 파일에 흩어져 있어 종류 태그는
            //   여기서 choke point로 단다(31019는 코드로 식별 — Wave5Final 쪽 생성분도 포함).
            var queue = new TriggerQueue();
            foreach (ReactionOffer o in offers)
            {
                if (W6WrappedBlocksOffer(o)) continue;   // 결정8-8 — 금속 라벨 난입 제시 금지
                o.Kind = TriggerKind.Interrupt;
                if (o.Code == "31019") o.IsForced = true;
                queue.EnqueueOffer(o, "피해를 받으려 할 때");
            }
            ResolveTriggerQueue(queue, "피해 방지 난입!",
                () => $"피해 {box[0]}점을 받으려 합니다. 쓸 난입 카드를 고르세요.");
            return box[0];
        }

        public int OfferAttackInterrupts(int amount, Card attacker, bool heroTarget = true)
        {
            // 구간41 E2/E4 — 기본 공격력 0이어도 지연 부스트가 있으면 난입 창을 연다.
            if (GameEnded || (amount <= 0 && !HasPendingAttackBoostFor(attacker))) return amount;
            W82ClearEnergyConversion();   // 웨이브8 검수 — 이전 공격의 에너지 전환 상한이 새 공격으로 새지 않게 한다
            var box = new int[] { amount };
            var usedBarriers = new HashSet<string>();
            var offers = new List<ReactionOffer>();
            offers.AddRange(Wave1DamagePreventionOffers(box, usedBarriers, true, heroTarget));   // 정리1A C9 — 동료 대상 공격에는 배리어 미제시
            offers.AddRange(Wave1BDamagePreventionOffers(box, Identity));
            offers.AddRange(GmwDamagePreventionOffers(box, attacker, heroTarget));   // v2.7 부스터 부츠 · 장갑판 (구간15 E8 — 공격 피해만)
            offers.AddRange(Wave3AttackInterruptOffers(box, attacker));   // v2.8 배드 보이·제트 부츠·반격·받아넘기기·튕겨내기·휘감는 촉수
            offers.AddRange(MtsAttackInterruptOffers(box, attacker, heroTarget));     // v3.0 수호 주문·트롤 핍 (펄서 실드는 방어 선언 뒤)
            offers.AddRange(SmAttackInterruptOffers(box, attacker));      // v3.3 공중제비
            offers.AddRange(W5FAttackInterruptOffers(box, attacker));     // v3.4 역장 투사 · 카툰 물리학 · 에너지 배리어 · 역장 발생기
            // 구간22 재검수 E7 — 함께 맞선다(23034)는 방어 선언 전이 아니라 실제
            // 피해 대상이 정해진 시점에 한 번만 제시한다(OfferStandTogetherInterrupt).
            offers.AddRange(V38AttackInterruptOffers(box, attacker).Where(o => o.Code != "23034"));   // v3.8 옆걸음
            offers.AddRange(W6AttackInterruptOffers(box, attacker));     // v3.9 나이트크롤러 · 강력한 펀치 · 뮤턴트 수호자들 · 그림자와 강철 · 퀵 시프트
            offers.AddRange(W65AttackInterruptOffers(box, attacker));    // v3.14 갬빗의 스태프 · 방탄 미녀
            if (attacker != null && Play.Any(c => c.Def.Code == "05012")) offers.Add(NovaInterruptOffer(attacker));
            // v3.16.2 — 사일록 사이오닉 전환 · 엔젤 공중 민첩성/공중 개입.
            offers.AddRange(W73AttackInterruptOffers(box, attacker, Identity));
            // v3.16.3 — 데드풀 긁힌 것도 아님(44017)
            offers.AddRange(W74AttackInterruptOffers(box, attacker, Identity));
            offers.AddRange(W82AttackInterruptOffers(box, attacker));   // v3.16.9 — 매직 장벽·에너지 전환
            offers.AddRange(W84AttackInterruptOffers(box, attacker));   // v3.16.11 — 강력한 펀치·되받아치기
            offers.AddRange(W98AttackInterruptOffers(box, attacker));   // Wave 9 — 팔 방어(54004)
            offers.AddRange(W101DamagePreventionOffers(box, Identity, attacker));   // Wave 10 — 고양이 같은 반사신경(56006)
            offers.AddRange(W101DefenseInterruptOffers(box, attacker));   // Wave 10 — 중장갑 방어(56038)·양날의 검(56050)
            // v3.15.16 — 공격 피해 방지 난입을 공용 큐로 해결한다(RRG p.5 2단계 — OfferIndirectDamagePrevention과 동일).
            //   강제 난입(역장 발생기 31019, Forced Interrupt)은 선택 창 없이 먼저 자동 해결된다.
            var queue = new TriggerQueue();
            foreach (ReactionOffer o in offers)
            {
                if (W6WrappedBlocksOffer(o)) continue;   // 결정8-8 — 금속 라벨 난입 제시 금지
                o.Kind = TriggerKind.Interrupt;
                if (o.Code == "31019") o.IsForced = true;
                // 구간11: (defense) 라벨 난입 사용 기록(사이드 스텝 등)
                var def = o.Code != null ? CardDatabase.Get(o.Code) : null;
                if (def != null && def.TextEn != null && def.TextEn.Contains("(defense)") && o.Use != null)
                {
                    Func<bool> orig = o.Use;
                    PlayerState offerOwner = o.Owner;
                    o.Use = () => { bool ok = orig(); if (ok) MarkDefenseLabelDefended(offerOwner); return ok; };   // 구간11 재검수 A — 공격 스코프 안에서만 기록, 구간43 E3 — 실제 사용자 기준
                }
                queue.EnqueueOffer(o, "피해를 받으려 할 때");
            }
            // 구간14 재검수 B — 강인함인 아이덴티티는 강인함이 먼저 피해를 막으므로
            // 마법 방패(15008) 방지 창을 열지 않는다. 관통 공격이면 강인함이 벗겨져
            // 피해가 들어가므로 예외로 제시한다(V193DamagePreventionOffers가 이 값을 본다).
            bool prevPiercing = AttackPiercingForPrevention;
            AttackPiercingForPrevention = attacker != null && EnemyAttackHasPiercing(attacker);
            try
            {
                ResolveTriggerQueue(queue, StageLabel + " 난입!",
                    () => HasPendingAttackBoostFor(attacker)
                        ? $"공격 피해 {box[0]}점 + 부스트(공개 전)를 받으려 합니다. 쓸 난입 카드를 고르세요."
                        : $"피해 {box[0]}점을 받으려 합니다. 쓸 난입 카드를 고르세요.");
            }
            finally { AttackPiercingForPrevention = prevPiercing; }
            return box[0];
        }
    }
}
