using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards
{
    /// <summary>
    /// 정형 효과 해석기 — `card_effects.json` 에 선언된 효과 목록을 실제 게임 동작으로 옮긴다.
    ///
    /// 설계 원칙:
    ///  · 모든 동작은 CardRuntime 을 거쳐 기존 게임 함수를 **그대로** 호출한다. 그래서 이관한 카드의
    ///    로그·상태가 예전 switch 판과 1비트도 달라지지 않는다.
    ///  · op 는 "한 가지 일"만 한다. 카드 하나가 여러 일을 하면 op 를 나열한다(순서 = 실행 순서).
    ///  · 카드별 예외 문구·연출은 데이터 필드(say·animate·pause)로 옮긴다 — 코드에 카드 이름을 박지 않는다.
    /// </summary>
    public static class CardEffectInterpreter
    {
        /// <summary>효과 목록을 순서대로 실행한다. "그만" 신호가 오면 남은 효과를 건너뛴다.</summary>
        public static void Run(CardRuntime rt, CardEventContext ctx, IList<EffectNode> ops)
        {
            // 코어 확인 필요 정리 — 01011 스파이더우먼·01067 마리아 힐·01083 모킹버드는
            // 선택 반응("Response", RRG v1.8 p.38)이라 자동 해결하지 않고 거절할 수 있게 묻는다.
            // (모킹버드는 대상 선택 취소가 동료 플레이 롤백으로 이어질 수 있어 여기서 먼저 묻는다.
            //  정형 효과 데이터에 optional 플래그가 없어 코드 쪽에서 우회한다.)
            // 2026-12-24 사용자 결정 — 재판 모킹버드(03020)·에이전트 13(03002)도 사전 질문을
            // 넣어 통일한다. 사전 선택을 수락한 뒤 대상을 취소하면 효과만 취소되고
            // 동료 플레이 전체가 롤백되지 않는다(SuppressPlayCancelDepth).
            // 2026-12-24 구간5 — 스쿼럴 걸(03013)도 같은 선택 반응이라 사전 질문을 넣는다
            // (팔콘 03011은 핸들러 쪽에서 같은 방식으로 묻는다).
            // 구간5 재검수 — 정형 효과 동료 등장 선택 반응도 공개 과정 중이면
            // 공개 1~4단계 뒤로 미룬다(팔콘 등 핸들러 동료와 통일).
            if (ctx != null && ctx.Trigger == CardTrigger.AllyEnter && ctx.Card != null && ctx.Card.Def != null
                && !ctx.Flags.ContainsKey("revealDeferred")
                && (ctx.Card.Def.Code == "01011" || ctx.Card.Def.Code == "01067" || ctx.Card.Def.Code == "01083"
                    || ctx.Card.Def.Code == "03020" || ctx.Card.Def.Code == "03002"
                    || ctx.Card.Def.Code == "03013" || ctx.Card.Def.Code == "06002"))
            {
                ctx.Flags["revealDeferred"] = true;
                if (rt.Game.TryDeferRevealResponse(ctx.Card.Def.Ko, "동료가 들어온 뒤",
                        () => { Run(rt, ctx, ops); return true; })) return;
            }
            // 구간8 재검수 — 본문이 무효인 동료는 등장 반응이 없다(레이디 시프 포함).
            if (ctx != null && ctx.Trigger == CardTrigger.AllyEnter && ctx.Card != null
                && rt.Game.IsTextBlanked(ctx.Card)) return;
            bool preChosen = false;
            if (ctx != null && ctx.Trigger == CardTrigger.AllyEnter && ctx.Card != null && ctx.Card.Def != null
                && (ctx.Card.Def.Code == "01011" || ctx.Card.Def.Code == "01067" || ctx.Card.Def.Code == "01083"
                    || ctx.Card.Def.Code == "03020" || ctx.Card.Def.Code == "03002"
                    || ctx.Card.Def.Code == "03013" || ctx.Card.Def.Code == "06002"))
            {
                string what = ctx.Card.Def.Code == "01011" ? "빌런을 혼란시킬까요?"
                    : ctx.Card.Def.Code == "01067" ? "각 플레이어가 카드 1장을 뽑을까요?"
                    : ctx.Card.Def.Code == "03002" ? "음모 하나에서 위협 2를 제거할까요?"
                    : ctx.Card.Def.Code == "03013" ? "각 적에게 피해 1점을 입힐까요?"
                    : ctx.Card.Def.Code == "06002" ? "토르를 준비시킬까요?"
                    : "적 하나를 기절시킬까요?";
                var offer = new ChoicePrompt
                {
                    Title = ctx.Card.Def.Ko,
                    Message = Josa.Iga(ctx.Card.Def.Ko) + " 플레이 영역에 들어왔습니다. 반응으로 " + what,
                    PreviewCode = ctx.Card.Def.Code
                };
                offer.Add("반응 사용");
                offer.Add("넘어간다");
                if (rt.Choose(offer) != 0) return;
                preChosen = ctx.Card.Def.Code == "01083" || ctx.Card.Def.Code == "03020"
                    || ctx.Card.Def.Code == "03002" || ctx.Card.Def.Code == "03013" || ctx.Card.Def.Code == "06002";
            }
            // 구간8 재검수 — 레이디 시프(06002)는 "ready Thor or Odinson"이라
            // 지금 플레이어의 아이덴티티가 아니라 토르/오딘손 캐릭터를 준비시킨다.
            // 조종권이 넘어가 다른 플레이어가 써도 토르 플레이어(또는 토르 동료)가 대상이다.
            if (preChosen && ctx.Card.Def.Code == "06002")
            {
                Game g = rt.Game;
                var candidates = new List<Card>();
                foreach (PlayerState pl in g.Players)
                    if (pl.Identity != null && pl.HeroDef != null && pl.HeroDef.Code == "06001a")
                        candidates.Add(pl.Identity);
                candidates.AddRange(g.AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally
                    && (c.Def.En == "Thor" || c.Def.En == "Odinson") && !candidates.Contains(c)));
                if (candidates.Count == 0) return;
                Card target = candidates[0];
                if (candidates.Count > 1)
                {
                    var pick = new ChoicePrompt
                    {
                        Title = "레이디 시프",
                        Message = "준비시킬 토르/오딘손을 고르세요.",
                        PreviewCode = "06002",
                        CancelLabel = "넘어간다"
                    };
                    foreach (Card c in candidates) pick.Add(c.Name, c);
                    int i = rt.Choose(pick);
                    if (i < 0 || i >= pick.Options.Count) return;
                    target = (Card)pick.Options[i].Tag;
                }
                g.SuppressPlayCancelDepth++;
                try { g.TryReady(target, "레이디 시프"); }
                finally { g.SuppressPlayCancelDepth--; }
                return;
            }
            var state = new RunState();
            if (preChosen) rt.Game.SuppressPlayCancelDepth++;
            try
            {
                foreach (EffectNode node in ops)
                {
                    if (state.Aborted || rt.GameEnded) break;
                    Execute(rt, ctx, node, state);
                }
            }
            finally
            {
                if (preChosen) rt.Game.SuppressPlayCancelDepth--;
            }
        }

        private sealed class RunState
        {
            public bool Aborted;
            public readonly Dictionary<string, bool> Flags = new Dictionary<string, bool>(StringComparer.Ordinal);
        }

        private static void Execute(CardRuntime rt, CardEventContext ctx, EffectNode node, RunState st)
        {
            if (node == null) return;
            switch (node.Op)
            {
                case "attack": Attack(rt, ctx, node, st); break;
                case "damage": Damage(rt, ctx, node, st); break;
                case "thwart": Thwart(rt, ctx, node, st); break;
                case "heal": Heal(rt, ctx, node, st); break;
                case "draw": Draw(rt, ctx, node, st); break;
                case "status": ApplyStatus(rt, ctx, node, st); break;
                case "pick": Pick(rt, ctx, node, st); break;
                case "require":
                    if (!Condition.IsTrue(node.Str("when"), rt, ctx))
                    {
                        if (node.Has("say")) rt.Say(Fill(node.Str("say"), rt, ctx, 0, null));
                        if (node.Has("sound")) rt.Sound(ParseSound(node.Str("sound")));
                        st.Aborted = true;
                    }
                    break;
                case "lead": Lead(rt, ctx, node); break;
                case "stat": Stat(rt, ctx, node); break;
                case "counter": Counter(rt, ctx, node, st); break;
                case "setCounter": SetCounter(rt, ctx, node); break;
                case "discardIfEmpty":
                    if (ctx.Card != null && rt.Game.W91UsableCounters(ctx.Card) <= 0) rt.DiscardFromPlay(ctx.Card, node.Str("reason"));   // v3.16.14 — 다목적 카운터가 남아 있으면 버리지 않는다
                    break;
                case "costBonus": CostBonus(rt, ctx, node, st); break;
                case "avengerDiscount":
                    // UX 2차 섹션 5 전수 점검 — 다른 인쇄본 핸들러(04021·21020)와 같이 누적한다.
                    // 덮어쓰면 준비 후 재사용·다른 할인원과 겹칠 때 할인이 사라졌다.
                    rt.AvengerAllyDiscount += node.Int("value", 1);
                    if (node.Has("say")) rt.Say(node.Str("say"));
                    break;
                case "ready": Ready(rt, ctx, node); break;
                // 웨이브2 재검사 — 이 op 의 유일한 사용처인 자가 추진 활공(04039)는
                //  "gains [[aerial]] until the end of the round"라 단계가 아닌 라운드 끝까지다.
                case "aerial": rt.AerialRoundTemp = true; break;
                case "banner": rt.Animate(AnimKind.Banner, null, node.Str("text")); break;
                case "say": Say(rt, ctx, node); break;
                case "choose": Choose(rt, ctx, node, st); break;
                case "if":
                    if (Condition.IsTrue(node.Str("when"), rt, ctx)) Run(rt, ctx, node.Then ?? new List<EffectNode>());
                    else if (node.Else != null) Run(rt, ctx, node.Else);
                    break;
                case "capture": Capture(rt, ctx, node, st); break;
                case "discardSource": rt.DiscardFromPlay(ctx.Card, node.Str("reason")); break;
                case "exhaust": if (ctx.Card != null) ctx.Card.Exhausted = true; break;
                case "sound": rt.Sound(ParseSound(node.Str("kind"))); break;
                case "note": break;
                default:
                    throw new InvalidOperationException("알 수 없는 카드 효과 op: " + node.Op);
            }
        }

        // ────────────────────────────────────────────────────────── 공격

        private static void Attack(CardRuntime rt, CardEventContext ctx, EffectNode node, RunState st)
        {
            Card target = ctx.Target != null && node.Bool("useContextTarget", false)
                ? ctx.Target
                : rt.PickEnemy(node.Str("title", ctx.Card != null ? ctx.Card.Def.Ko : "공격 대상"),
                    node.Bool("allowVillain", true), node.Bool("allowMinions", true), node.Bool("ignoreGuard", false));
            if (target == null)
            {
                NoTarget(rt, node);
                // 정리2 묶음1 C3 — optional 공격(치고 빠지기 18020)은 대상이 없어도
                // 뒤의 위협 제거까지 건너뛰지 않는다. 대상 선택 취소는 PickEnemy가
                // 플레이 롤백으로 처리하므로, 여기 null은 유효 대상이 없는 경우다.
                if (!node.Bool("optional", false)) st.Aborted = true;
                return;
            }
            ctx.Target = target;
            if (node.Bool("captureStatus", false))
                st.Flags["targetHadStatus"] = target.Stunned || target.Confused;

            int amount = node.Value("amount").Eval(rt, ctx);
            bool heavy = node.Bool("heavy", false);
            string source = SourceText(rt, ctx, node);
            bool piercing = node.Bool("piercing", false);

            if (!node.Bool("silent", false))
            {
                rt.Animate(AnimKind.HeroStrike, target.Uid,
                    node.Has("animate") && node.Str("animate") != null
                        ? node.Str("animate")
                        : amount.ToString(CultureInfo.InvariantCulture));
                int pause = node.Int("pause", 0);
                if (pause > 0) rt.Pause(pause);
            }
            // v3.15.17 — 관통 벗기기는 StrikeAndRetaliate 안에서 피해 직전에 한다
            //   (미리 벗기면 0피해 공격에서도 강인함이 날아간다 — RRG Piercing p.32).
            //   strike=false(공격 아닌 피해)일 때는 여기서 스냅샷·복원한다.
            if (node.Bool("strike", true)) rt.StrikeAndRetaliate(rt.Identity, target, amount, source, heavy, node.Bool("overkill", false), piercing);
            else if (piercing)
            {
                int toughBefore = 0;
                if (amount > 0 && target.Tough)
                {
                    toughBefore = rt.Game.SnapshotToughCards(target);
                    rt.StripToughForPlayerAttack(target, true);
                }
                int dealt = rt.Game.DealDamage(target, amount, false, source, heavy);
                if (toughBefore > 0 && dealt <= 0) rt.Game.RestoreToughCards(target, toughBefore);
            }
            else rt.DealDamage(target, amount, source, heavy);

            bool hadStatus = st.Flags.ContainsKey("targetHadStatus") && st.Flags["targetHadStatus"];
            if (node.Bool("drawIfTargetHadStatus", false) && hadStatus)
            {
                if (node.Has("sayIfStatus")) rt.Say(Fill(node.Str("sayIfStatus"), rt, ctx, amount, target));
                rt.Draw(node.Int("drawIfStatus", 1));
            }
            if (node.Has("say")) rt.Say(Fill(node.Str("say"), rt, ctx, amount, target));
            if (node.Has("banner")) rt.Animate(AnimKind.Banner, null, node.Str("banner"));
        }

        // ────────────────────────────────────────────────────────── 피해(공격 아님)

        private static void Damage(CardRuntime rt, CardEventContext ctx, EffectNode node, RunState st)
        {
            string spec = node.Str("target", "enemy");
            int amount = node.Value("amount").Eval(rt, ctx);
            string source = SourceText(rt, ctx, node);
            bool heavy = node.Bool("heavy", false);

            if (spec == "enemies" || spec == "allEnemies")
            {
                rt.Game.BeginEnemyDamageBatch();   // v3.12.1 — 동시 피해(울트론 III)
                foreach (Card e in rt.Enemies.ToList())
                {
                    if (rt.GameEnded) break;
                    if (e == null) continue;
                    rt.DealDamage(e, amount, source, heavy);
                }
                rt.Game.EndEnemyDamageBatch();
                if (node.Has("animateBanner")) rt.Animate(AnimKind.Banner, null, node.Str("animateBanner"));
                if (node.Has("say")) rt.Say(Fill(node.Str("say"), rt, ctx, amount, null));
                return;
            }

            Card target = node.Bool("useContextTarget", false) && ctx.Target != null
                ? ctx.Target
                : SingleTarget(rt, ctx, node, spec, amount);
            if (target == null) { NoTarget(rt, node); st.Aborted = true; return; }
            ctx.Target = target;

            if (node.Has("animate"))
                rt.Animate(AnimKind.HeroStrike, target.Uid, node.Str("animate", amount.ToString(CultureInfo.InvariantCulture)));
            int pause = node.Int("pause", 0);
            if (pause > 0) rt.Pause(pause);
            if (node.Has("say")) rt.Say(Fill(node.Str("say"), rt, ctx, amount, target));
            rt.DealDamage(target, amount, source, heavy);
            // 피해 비용(집중된 분노 01027 등)은 강인함이 막아도 지불한 것으로
            //   인정한다(2026-12-15 오상님 결정) — 방지 시 중단(구 abortIfPrevented) 없음.

            bool hadStatus = st.Flags.ContainsKey("targetHadStatus") && st.Flags["targetHadStatus"];
            if (node.Bool("drawIfTargetHadStatus", false) && hadStatus)
            {
                if (node.Has("sayIfStatus")) rt.Say(Fill(node.Str("sayIfStatus"), rt, ctx, amount, target));
                rt.Draw(node.Int("drawIfStatus", 1));
            }
        }

        // ────────────────────────────────────────────────────────── 위협 제거

        private static void Thwart(CardRuntime rt, CardEventContext ctx, EffectNode node, RunState st)
        {
            int amount = node.Value("amount").Eval(rt, ctx);
            // 2026-12-24 전수조사 구간2: (thwart) 분류 카드는 순찰 필터를 우회하지 않는다.
            // asThwart=false(직접 제거)인 경우에만 순찰이 막지 않는다.
            Card scheme = node.Bool("useContextTarget", false) && ctx.Target != null && ctx.Target.Def != null && ctx.Target.Def.IsScheme
                ? ctx.Target
                : rt.PickSchemeForThreatRemoval(amount, node.Bool("asThwart", true));
            if (scheme == null)
            {
                if (!node.Bool("optional", false)) st.Aborted = true;
                return;
            }
            ctx.Target = scheme;
            int before = scheme == rt.MainScheme ? rt.Threat : scheme.Threat;
            string source = SourceText(rt, ctx, node);
            rt.RemoveThreat(scheme, amount, source, node.Bool("asThwart", true));
            if (node.Bool("drawIfLastThreat", false))
            {
                int after = scheme == rt.MainScheme ? rt.Threat : scheme.Threat;
                if (before > 0 && after == 0)
                {
                    if (node.Has("sayIfLastThreat")) rt.Say(Fill(node.Str("sayIfLastThreat"), rt, ctx, amount, scheme));
                    rt.Draw(node.Int("drawIfLastThreatCount", 1));
                }
            }
            if (node.Has("say")) rt.Say(Fill(node.Str("say"), rt, ctx, amount, scheme));
        }

        // ────────────────────────────────────────────────────────── 회복

        private static void Heal(CardRuntime rt, CardEventContext ctx, EffectNode node, RunState st)
        {
            int amount = node.Value("amount").Eval(rt, ctx);
            Card target = node.Bool("useContextTarget", false) && ctx.Target != null
                ? ctx.Target
                : SingleTarget(rt, ctx, node, node.Str("target", "identity"), amount);
            if (target == null) { NoTarget(rt, node); st.Aborted = true; return; }
            ctx.Target = target;
            rt.Heal(target, amount);
            if (node.Bool("ready", false)) rt.Game.TryReady(target, "준비");
            if (node.Has("say")) rt.Say(Fill(node.Str("say"), rt, ctx, amount, target));
        }

        // ────────────────────────────────────────────────────────── 드로우

        private static void Draw(CardRuntime rt, CardEventContext ctx, EffectNode node, RunState st)
        {
            int amount = node.Int("amount", 1);
            if (node.Bool("eachPlayerIfMulti", false) && rt.PlayerCount > 1)
            {
                if (node.Has("sayMulti")) rt.Say(Fill(node.Str("sayMulti"), rt, ctx, amount, null));
                rt.ForEachPlayer(p => rt.DrawFor(p, amount));
                return;
            }
            if (node.Bool("choosePlayer", false) && rt.PlayerCount > 1)
            {
                PlayerState tgt = rt.ChooseOnePlayer(Fill(node.Str("title", ""), rt, ctx, amount, null), node.Str("message"));
                if (tgt == null) tgt = rt.Active;
                if (node.Has("sayChosen"))
                    rt.Say(Fill(node.Str("sayChosen"), rt, ctx, amount, null).Replace("{player}", tgt.Label));
                rt.DrawFor(tgt, amount);
                return;
            }
            if (node.Has("say") && !node.Bool("sayAfter", false)) rt.Say(Fill(node.Str("say"), rt, ctx, amount, null));
            rt.Draw(amount);
            if (node.Has("say") && node.Bool("sayAfter", false)) rt.Say(Fill(node.Str("say"), rt, ctx, amount, null));
        }

        // ────────────────────────────────────────────────────────── 상태이상

        private static void ApplyStatus(CardRuntime rt, CardEventContext ctx, EffectNode node, RunState st)
        {
            Card target = node.Bool("useContextTarget", false) && ctx.Target != null
                ? ctx.Target
                : SingleTarget(rt, ctx, node, node.Str("target", "enemy"), 0);
            if (target == null) { NoTarget(rt, node); st.Aborted = true; return; }
            ctx.Target = target;
            string s = node.Str("status", "stunned");
            rt.AddStatus(target, ParseStatus(s), StatusName(s));
            if (node.Has("say")) rt.Say(Fill(node.Str("say"), rt, ctx, 0, target));
        }

        // ────────────────────────────────────────────────────────── 대상 미리 고르기

        private static void Pick(CardRuntime rt, CardEventContext ctx, EffectNode node, RunState st)
        {
            string spec = node.Str("target", "enemy");
            Card target = SingleTarget(rt, ctx, node, spec, node.Int("amount", 0));
            if (target == null)
            {
                NoTarget(rt, node);
                if (node.Has("sound")) rt.Sound(ParseSound(node.Str("sound")));
                st.Aborted = true;
                return;
            }
            ctx.Target = target;
        }

        // ────────────────────────────────────────────────────────── 지휘(선두)

        private static void Lead(CardRuntime rt, CardEventContext ctx, EffectNode node)
        {
            if (rt.PlayerCount > 1)
            {
                PlayerState tgt = rt.ChooseOnePlayer(node.Str("title", "대상 플레이어"), node.Str("message"));
                if (tgt == null) tgt = rt.Active;
                tgt.LeadFromTheFront++;
                rt.Say(Fill(node.Str("sayMulti", ""), rt, ctx, 0, null).Replace("{player}", tgt.Label));
            }
            else
            {
                rt.LeadFromTheFront++;
                if (node.Has("say")) rt.Say(Fill(node.Str("say"), rt, ctx, 0, null));
            }
            if (node.Has("animate")) rt.Animate(AnimKind.Banner, null, node.Str("animate"));
        }

        // ────────────────────────────────────────────────────────── 스탯 보너스

        private static void Stat(CardRuntime rt, CardEventContext ctx, EffectNode node)
        {
            string spec = node.Str("target", "identity");
            int atk = node.Int("atk", 0), thw = node.Int("thw", 0), def = node.Int("def", 0);
            IEnumerable<Card> targets;
            switch (spec)
            {
                case "characters":
                    targets = rt.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally)
                        .Concat(rt.Identity != null ? new[] { rt.Identity } : new Card[0]);
                    break;
                case "allies":
                    targets = rt.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally);
                    break;
                case "hero":
                    // v3.15.19 — "Choose a hero"(사기 진작 05032): 다른 플레이어의 히어로도 고를 수 있다.
                    var heroes = rt.Game.Players
                        .Where(p => !p.Defeated && p.Form == Form.Hero && p.Identity != null)
                        .Select(p => p.Identity).ToList();
                    Card chosen = heroes.Count <= 1 ? heroes.FirstOrDefault()
                        : rt.Game.PickCharacter("대상 히어로", heroes, true) ?? rt.Identity;
                    targets = chosen != null ? new[] { chosen } : new Card[0];
                    break;
                default:
                    targets = rt.Identity != null ? new[] { rt.Identity } : new Card[0];
                    break;
            }
            // 구간5B — duration:"phase"면 단계 끝까지(03003 불굴의 결의), 없으면 라운드 끝까지(05032 사기 진작).
            bool phase = node.Str("duration", "") == "phase";
            foreach (Card c in targets.ToList())
            {
                if (phase) rt.Game.W5FAddPhaseTemp(c, atk, thw, def);
                else { c.TempAtk += atk; c.TempThw += thw; c.TempDef += def; }
            }
            if (node.Has("say")) rt.Say(Fill(node.Str("say"), rt, ctx, 0, null));
            if (node.Has("animate")) rt.Animate(AnimKind.Banner, null, node.Str("animate"));
        }

        // ────────────────────────────────────────────────────────── 카운터

        private static void Counter(CardRuntime rt, CardEventContext ctx, EffectNode node, RunState st)
        {
            Card c = ctx.Card;
            if (c == null) return;
            // v3.16.14 — 다목적 카운터도 활성화 비용으로 제거할 수 있다(인쇄 카운터 우선 소비).
            if (node.Bool("require", true) && rt.Game.W91UsableCounters(c) <= 0)
            {
                if (node.Has("sayEmpty")) rt.Say(node.Str("sayEmpty"));
                if (node.Has("soundEmpty")) rt.Sound(ParseSound(node.Str("soundEmpty")));
                st.Aborted = true;
                return;
            }
            if (node.Bool("exhaust", true)) c.Exhausted = true;
            int delta = node.Int("delta", -1);
            if (delta < 0)
            {
                for (int i = 0; i < -delta; i++) rt.Game.W91SpendCounter(c);
            }
            else c.Counters += delta;
            if (c.Counters < 0) c.Counters = 0;
            if (node.Has("say"))
                rt.Say(Fill(node.Str("say"), rt, ctx, 0, null)
                    .Replace("{counters}", rt.Game.W91UsableCounters(c).ToString(CultureInfo.InvariantCulture)));
            if (node.Bool("discardWhenEmpty", false) && rt.Game.W91UsableCounters(c) <= 0) rt.DiscardFromPlay(c, node.Str("discardReason"));
        }

        private static void SetCounter(CardRuntime rt, CardEventContext ctx, EffectNode node)
        {
            Card c = ctx.Card;
            if (c == null) return;
            if (node.Bool("onlyIfZero", false) && c.Counters > 0) return;
            c.Counters = node.Int("value", 0);
            if (node.Has("say"))
                rt.Say(Fill(node.Str("say"), rt, ctx, 0, null)
                    .Replace("{counters}", c.Counters.ToString(CultureInfo.InvariantCulture)));
        }

        // ────────────────────────────────────────────────────────── 비용 · 준비

        private static void CostBonus(CardRuntime rt, CardEventContext ctx, EffectNode node, RunState st)
        {
            int value = node.Int("value", 1);
            if (rt.PlayerCount > 1 && node.Bool("choosePlayer", false))
            {
                // 정리1B B3 — 헬리캐리어(01092·10024)는 대상 선택이 개시 단계라 소진 전에
                //   고르고, 취소하면 소진도 보너스도 없다(29026 뒤군 기준). cancelable 노드는
                //   취소 시 남은 op(소진)를 건너뛴다.
                bool cancelable = node.Bool("cancelable", false);
                PlayerState tgt = rt.ChooseOnePlayer(node.Str("title", "대상 플레이어"), node.Str("message"), cancelable);
                if (tgt == null && cancelable) { st.Aborted = true; return; }
                if (tgt == null) tgt = rt.Active;
                tgt.HelicarrierBonus += value;   // 코어 확인 필요 정리 — 비용 감소는 누적된다(RRG v1.8 p.29 Modifiers)
                if (node.Has("sayChosen"))
                    rt.Say(Fill(node.Str("sayChosen"), rt, ctx, 0, null).Replace("{player}", tgt.Label));
                return;
            }
            rt.HelicarrierBonus += value;   // assign 플래그가 있어도 덮어쓰지 않고 누적한다(헬리캐리어 2장 중첩)
            if (node.Has("say")) rt.Say(Fill(node.Str("say"), rt, ctx, 0, null));
        }

        private static void Ready(CardRuntime rt, CardEventContext ctx, EffectNode node)
        {
            string spec = node.Str("target", "identity");
            Card target;
            if (spec == "identity") target = rt.Identity;
            else target = SingleTarget(rt, ctx, node, spec, 0);
            if (target == null) { NoTarget(rt, node); return; }
            ctx.Target = target;
            rt.Game.TryReady(target, "준비");
            if (node.Has("say")) rt.Say(Fill(node.Str("say"), rt, ctx, 0, target));
            if (node.Has("animate")) rt.Animate(AnimKind.Banner, null, node.Str("animate"));
        }

        // ────────────────────────────────────────────────────────── 로그 · 선택 · 캡처

        private static void Say(CardRuntime rt, CardEventContext ctx, EffectNode node)
        {
            if (node.Has("when") && !Condition.IsTrue(node.Str("when"), rt, ctx)) return;
            rt.Say(Fill(node.Str("text", ""), rt, ctx, node.Value("amount").Eval(rt, ctx), ctx.Target));
        }

        private static void Choose(CardRuntime rt, CardEventContext ctx, EffectNode node, RunState st)
        {
            var p = new ChoicePrompt
            {
                Title = node.Str("title", ctx.Card != null ? ctx.Card.Def.Ko : "선택"),
                Message = node.Str("message", ""),
                PreviewCode = node.Str("preview", ctx.Card != null ? ctx.Card.Def.Code : null)
            };
            if (node.Branches == null) return;
            foreach (EffectBranch b in node.Branches) p.Add(b.Label);
            int i = rt.Choose(p);
            if (i < 0 || i >= node.Branches.Count)
            {
                if (node.Bool("abortOnCancel", false)) st.Aborted = true;
                return;
            }
            Run(rt, ctx, node.Branches[i].Effects);
        }

        private static void Capture(CardRuntime rt, CardEventContext ctx, EffectNode node, RunState st)
        {
            if (!string.Equals(node.Str("what", "status"), "status", StringComparison.Ordinal)) return;
            bool any = false;
            if (ctx.Target != null)
                foreach (string n in (node.Str("status", "stunned") ?? "").Split(','))
                    if ((ctx.Target.Status & ParseStatus(n.Trim())) != 0) any = true;
            st.Flags[node.Str("as", "targetHadStatus")] = any;
        }

        // ────────────────────────────────────────────────────────── 대상 · 문구

        private static Card SingleTarget(CardRuntime rt, CardEventContext ctx, EffectNode node, string spec, int amount)
        {
            switch (spec)
            {
                case "enemy":
                    return rt.PickEnemy(node.Str("title", ctx.Card != null ? ctx.Card.Def.Ko : "대상"),
                        node.Bool("allowVillain", true), node.Bool("allowMinions", true), node.Bool("ignoreGuard", false));
                case "minion":
                    return rt.PickEnemy(node.Str("title", ctx.Card != null ? ctx.Card.Def.Ko : "대상"),
                        false, true, node.Bool("ignoreGuard", true));
                case "villain":
                    return rt.Villain;
                case "identity":
                    return rt.Identity;
                case "source":
                    return ctx.Card;
                case "scheme":
                    return rt.PickSchemeForThreatRemoval(amount);
                case "ally":
                    return rt.PickAlly(node.Str("title", ctx.Card != null ? ctx.Card.Def.Ko : "동료"),
                        node.Bool("requireReady", false));
                case "character":
                    {
                        var list = new List<Card>();
                        bool hurtOnly = node.Bool("hurtOnly", false);
                        bool allyHurtOnly = node.Bool("allyHurtOnly", false);
                        string ctxCode = ctx.Card != null && ctx.Card.Def != null ? ctx.Card.Def.Code : "";
                        // 코어 확인 필요 정리 — 01080 의료팀 "a friendly character"는 다른 플레이어의
                        // 캐릭터도 포함하고(RRG v1.8 p.21 "Friendly"), 01086 응급처치 "any character"는
                        // 거기에 적(빌런·하수인)까지 포함한다. 데이터에 anyPlayer가 없어 코드로 우회한다
                        // (재판본 09018 의료팀은 이미 anyPlayer가 붙어 있다).
                        bool anyPlayer = node.Bool("anyPlayer", false) || ctxCode == "01080" || ctxCode == "01086";
                        // 전수 재검사 — anyPlayer 면 다른 플레이어의 아이덴티티·동료도 포함
                        //   (09018 의료팀 "a friendly character").
                        if (anyPlayer)
                        {
                            foreach (PlayerState p in rt.Game.PlayersInPlayerOrder())
                            {
                                if (p.Defeated || p.Identity == null) continue;
                                if (!hurtOnly || p.Identity.Damage > 0) list.Add(p.Identity);
                                foreach (Card a in p.Play)
                                {
                                    if (a.Def == null || a.Def.Kind != CardType.Ally) continue;
                                    if ((hurtOnly || allyHurtOnly) && a.Damage <= 0) continue;
                                    list.Add(a);
                                }
                            }
                        }
                        else
                        {
                            if (rt.Identity != null && (!hurtOnly || rt.Identity.Damage > 0)) list.Add(rt.Identity);
                            foreach (Card a in rt.Play)
                            {
                                if (a.Def == null || a.Def.Kind != CardType.Ally) continue;
                                if ((hurtOnly || allyHurtOnly) && a.Damage <= 0) continue;
                                list.Add(a);
                            }
                        }
                        if (ctxCode == "01086")
                        {
                            // "any character" — 빌런·하수인도 치료 대상이다. 2026-12-24 전수조사 구간2:
                            // 피해 0인 동료·적도 후보에 포함한다(회복 개시 판정, allyHurtOnly 제거와 짝).
                            if (rt.Villain != null) list.Add(rt.Villain);
                            foreach (Card m in rt.Game.Minions)
                                if (m != null) list.Add(m);
                        }
                        if (list.Count == 0) return null;
                        if (list.Count == 1 && !node.Bool("forceChoose", false)) return list[0];
                        return rt.PickCharacter(node.Str("title", ctx.Card != null ? ctx.Card.Def.Ko : "대상"), list);
                    }
                case "none":
                    return ctx.Card;
                default:
                    throw new InvalidOperationException("알 수 없는 대상: " + spec);
            }
        }

        private static void NoTarget(CardRuntime rt, EffectNode node)
        {
            string s = node.Str("noTarget");
            if (string.IsNullOrEmpty(s) || s == "silent") return;
            if (s.StartsWith("say:", StringComparison.Ordinal)) rt.Say(s.Substring(4));
        }

        private static string SourceText(CardRuntime rt, CardEventContext ctx, EffectNode node)
        {
            string src = node.Str("source", ctx.Card != null ? ctx.Card.Def.Ko : "");
            foreach (string c in node.StrList("sourceSuffixWhen"))
            {
                int bar = c.IndexOf('|');
                if (bar <= 0) continue;
                if (Condition.IsTrue(c.Substring(0, bar), rt, ctx)) src += c.Substring(bar + 1);
            }
            return src;
        }

        private static string Fill(string text, CardRuntime rt, CardEventContext ctx, int amount, Card target)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return text
                .Replace("{name}", ctx != null && ctx.Card != null ? ctx.Card.Name : "")
                .Replace("{target}", target != null ? target.Name : (ctx != null && ctx.Target != null ? ctx.Target.Name : ""))
                .Replace("{amount}", amount.ToString(CultureInfo.InvariantCulture))
                .Replace("{hero}", rt.HeroName ?? "")
                .Replace("{counters}", ctx != null && ctx.Card != null ? ctx.Card.Counters.ToString(CultureInfo.InvariantCulture) : "0");
        }

        public static Status ParseStatus(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "stunned": return Status.Stunned;
                case "confused": return Status.Confused;
                case "tough": return Status.Tough;
                default: return Status.None;
            }
        }

        public static string StatusName(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "stunned": return "기절";
                case "confused": return "혼란";
                case "tough": return "강인함";
                default: return "";
            }
        }

        private static SoundKind ParseSound(string s)
        {
            SoundKind k;
            return Enum.TryParse(s, out k) ? k : SoundKind.Click;
        }
    }
}
