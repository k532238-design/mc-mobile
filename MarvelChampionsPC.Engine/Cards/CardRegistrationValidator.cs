using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards
{
    public enum IssueSeverity { Error, Warning }

    public sealed class CardRegistrationIssue
    {
        public IssueSeverity Severity { get; set; }
        public string Code { get; set; } = "";
        public string Message { get; set; } = "";

        public override string ToString()
        {
            return (Severity == IssueSeverity.Error ? "[오류] " : "[경고] ") +
                   (string.IsNullOrEmpty(Code) ? "" : Code + " ") + Message;
        }
    }

    /// <summary>
    /// 카드 등록 검증기 — 새 시스템에 카드를 등록할 때 사람이 놓치기 쉬운 것을 기계가 먼저 잡는다.
    ///
    /// 검사 항목:
    ///  1. cards.json 에 없는 코드 / 효과 항목의 op·필드 오타 / 잘못된 조건식
    ///  2. 카드 종류와 트리거 불일치(이벤트 효과는 이벤트 카드만, 등장 효과는 동료만 …)
    ///  3. 같은 카드·같은 시점을 정형 효과와 핸들러가 동시에 맡는 충돌
    ///  4. 핸들러가 그 시점의 인터페이스를 구현하지 않음
    ///  5. 카드 데이터 정합성 — unique / 플레이어당 최대 1장 / defaultCounters / [per_hero]
    ///  6. 이관된 카드의 옛 switch case 가 남아 있는지(중복 처리 위험)
    /// </summary>
    public static class CardRegistrationValidator
    {
        /// <summary>이벤트 효과에서 쓸 수 있는 op 와 그 필드 화이트리스트.</summary>
        private static readonly Dictionary<string, string[]> OpFields = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "attack", new[] { "op", "title", "amount", "heavy", "piercing", "strike", "animate", "pause", "silent",
                                 "allowVillain", "allowMinions", "ignoreGuard", "noTarget", "source", "sourceSuffixWhen",
                                 "captureStatus", "useContextTarget", "drawIfTargetHadStatus", "drawIfStatus", "sayIfStatus",
                                 "optional", "say", "banner" } },
            { "damage", new[] { "op", "target", "title", "amount", "heavy", "animate", "animateBanner", "pause",
                                 "allowVillain", "allowMinions", "ignoreGuard", "noTarget", "source", "say",
                                 "useContextTarget", "drawIfTargetHadStatus", "drawIfStatus", "sayIfStatus" } },
            { "thwart", new[] { "op", "amount", "source", "sourceSuffixWhen", "asThwart", "optional", "useContextTarget",
                                 "drawIfLastThreat", "drawIfLastThreatCount", "sayIfLastThreat", "say" } },
            { "heal", new[] { "op", "target", "amount", "hurtOnly", "allyHurtOnly", "forceChoose", "title", "ready",
                                 "useContextTarget", "noTarget", "say" } },
            { "draw", new[] { "op", "amount", "eachPlayerIfMulti", "choosePlayer", "title", "message", "say", "sayMulti", "sayChosen", "sayAfter" } },
            { "status", new[] { "op", "target", "status", "title", "allowVillain", "allowMinions", "ignoreGuard",
                                 "useContextTarget", "noTarget", "requireReady", "say" } },
            { "pick", new[] { "op", "target", "title", "amount", "allowVillain", "allowMinions", "ignoreGuard",
                                 "hurtOnly", "allyHurtOnly", "anyPlayer", "forceChoose", "requireReady", "noTarget", "sound" } },
            { "require", new[] { "op", "when", "say", "sound" } },
            { "lead", new[] { "op", "title", "message", "say", "sayMulti", "animate" } },
            { "stat", new[] { "op", "target", "atk", "thw", "def", "say", "animate", "duration" } },   // 구간5B — duration:"phase"
            { "counter", new[] { "op", "delta", "require", "exhaust", "sayEmpty", "soundEmpty", "say",
                                  "discardWhenEmpty", "discardReason" } },
            { "setCounter", new[] { "op", "value", "onlyIfZero", "say" } },
            { "discardIfEmpty", new[] { "op", "reason" } },
            { "costBonus", new[] { "op", "value", "assign", "choosePlayer", "title", "message", "say", "sayChosen", "cancelable" } },
            { "avengerDiscount", new[] { "op", "value", "say" } },
            { "ready", new[] { "op", "target", "title", "requireReady", "say", "animate", "noTarget" } },
            { "aerial", new[] { "op" } },
            { "banner", new[] { "op", "text" } },
            { "say", new[] { "op", "text", "when", "amount" } },
            { "choose", new[] { "op", "title", "message", "preview", "options", "abortOnCancel" } },
            { "if", new[] { "op", "when", "then", "else" } },
            { "capture", new[] { "op", "what", "status", "as" } },
            { "discardSource", new[] { "op", "reason" } },
            { "exhaust", new[] { "op" } },
            { "sound", new[] { "op", "kind" } },
            { "note", new[] { "op", "text" } },
        };

        private static readonly HashSet<string> KnownConditionHeads = new HashSet<string>(StringComparer.Ordinal)
        {
            "form", "paid", "aerial", "leadFromTheFront", "trait", "counter", "status", "target", "gameEnded",
            "exhausted", "enemyAlive"
        };

        public static List<CardRegistrationIssue> Validate()
        {
            var issues = new List<CardRegistrationIssue>();
            CardSystem.Reset();
            if (CardSystem.LoadError != null)
                issues.Add(Error("", "카드 효과 데이터 로드 실패: " + CardSystem.LoadError));

            var table = CardDatabase.All;
            foreach (KeyValuePair<string, CardEffectDef> kv in CardSystem.Effects)
            {
                CardEffectDef def = kv.Value;
                CardDef card;
                if (!table.TryGetValue(def.Code, out card))
                {
                    issues.Add(Error(def.Code, "cards.json 에 없는 카드 코드입니다."));
                    continue;
                }

                CheckKind(def, card, CardTrigger.Event, "event", issues);
                CheckKind(def, card, CardTrigger.AllyEnter, "allyEnter", issues);
                CheckKind(def, card, CardTrigger.Activate, "activate", issues);
                CheckKind(def, card, CardTrigger.Treachery, "treachery", issues);
                CheckKind(def, card, CardTrigger.Boost, "boost", issues);
                CheckKind(def, card, CardTrigger.MinionEnter, "minionEnter", issues);
                CheckKind(def, card, CardTrigger.MinionDefeat, "minionDefeat", issues);
                CheckKind(def, card, CardTrigger.SideSchemeEnter, "sideSchemeEnter", issues);
                CheckKind(def, card, CardTrigger.SideSchemeDefeat, "sideSchemeDefeat", issues);
                CheckKind(def, card, CardTrigger.Attach, "attach", issues);
                CheckKind(def, card, CardTrigger.Obligation, "obligation", issues);
                CheckKind(def, card, CardTrigger.Interrupt, "interrupt", issues);
                CheckKind(def, card, CardTrigger.VillainReveal, "villainReveal", issues);
                CheckKind(def, card, CardTrigger.MainSchemeReveal, "mainSchemeReveal", issues);
                CheckKind(def, card, CardTrigger.EnvironmentResponse, "environmentResponse", issues);

                foreach (CardTrigger t in CardEffectDef.AllTriggers)
                {
                    List<EffectNode> ops = def.For(t);
                    if (ops.Count == 0) continue;
                    if (HandlerRegistered(def.Code, t))
                        issues.Add(Error(def.Code, "같은 카드·같은 시점(" + t + ")을 정형 효과와 핸들러가 동시에 맡고 있습니다."));
                    foreach (EffectNode n in ops) CheckNode(def.Code, n, issues);
                }

                if (def.Has(CardTrigger.Event) && card.Kind != CardType.Event)
                    issues.Add(Warning(def.Code, "이벤트 효과를 선언했지만 카드 종류가 " + card.Kind + " 입니다."));

                CheckCardData(def, card, issues);
            }

            foreach (string reg in CardSystem.HandlerRegistrations())
            {
                string[] parts = reg.Split('|');
                if (parts.Length < 2) continue;
                string code = parts[0];
                CardTrigger trigger;
                if (!Enum.TryParse(parts[1], out trigger)) continue;
                if (!table.ContainsKey(code))
                    issues.Add(Error(code, "핸들러가 cards.json 에 없는 카드를 맡고 있습니다."));
                if (CardSystem.EffectDef(code) != null && CardSystem.EffectDef(code).Has(trigger))
                    issues.Add(Error(code, "핸들러와 정형 효과가 같은 시점(" + trigger + ")을 중복 등록했습니다."));
            }

            foreach (ICardHandler h in CardSystem.HandlerInstances())
            {
                foreach (CardHandlerAttribute a in h.GetType().GetCustomAttributes(typeof(CardHandlerAttribute), false).Cast<CardHandlerAttribute>())
                {
                    switch (a.Trigger)
                    {
                        case CardTrigger.Event:
                            if (!(h is IEventCardHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 이벤트 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.AllyEnter:
                            if (!(h is IAllyEnterHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 동료 등장 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.Activate:
                            if (!(h is IActivateHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 발동 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.Treachery:
                            if (!(h is ITreacheryHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 배반 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.Boost:
                            if (!(h is IBoostHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 부스트 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.MinionEnter:
                            if (!(h is IMinionEnterHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 하수인 등장 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.MinionDefeat:
                            if (!(h is IMinionDefeatHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 하수인 격파 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.SideSchemeEnter:
                            if (!(h is ISideSchemeEnterHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 부가 음모 등장 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.SideSchemeDefeat:
                            if (!(h is ISideSchemeDefeatHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 부가 음모 격파 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.Attach:
                            if (!(h is IAttachHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 장착 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.Obligation:
                            if (!(h is IObligationHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 의무 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.Interrupt:
                            if (!(h is IInterruptHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 난입 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.Resource:
                            if (!(h is IResourceHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 자원 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.VillainReveal:
                            if (!(h is IVillainRevealHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 빌런 공개 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.MainSchemeReveal:
                            if (!(h is IMainSchemeRevealHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 메인 음모 공개 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.EnvironmentResponse:
                            if (!(h is IEnvironmentResponseHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 환경 반응 핸들러 인터페이스가 없습니다."));
                            break;
                        case CardTrigger.HardHitter:
                            if (!(h is IHardHitterHandler)) issues.Add(Error(a.Code, h.GetType().Name + " 는 강타자 반응 핸들러 인터페이스가 없습니다."));
                            break;
                    }
                }
            }

            CheckLegacyDuplicates(issues);
            return issues;
        }

        public static bool HandlerRegistered(string code, CardTrigger trigger)
        {
            return CardSystem.HandlerRegistrations().Any(r => r.StartsWith(code + "|" + trigger + "|", StringComparison.Ordinal));
        }

        /// <summary>테스트용 — 이 코드에 대해 주어진 문구를 포함하는 오류가 있는가.</summary>
        public static bool IssueExists(string code, string messagePart)
        {
            return Validate().Any(i => i.Code == code && i.Severity == IssueSeverity.Error &&
                                       i.Message.IndexOf(messagePart, StringComparison.Ordinal) >= 0);
        }

        private static void CheckKind(CardEffectDef def, CardDef card, CardTrigger trigger, string name, List<CardRegistrationIssue> issues)
        {
            List<EffectNode> ops = def.For(trigger);
            if (ops.Count == 0) return;
            switch (trigger)
            {
                case CardTrigger.AllyEnter:
                    if (card.Kind != CardType.Ally)
                        issues.Add(Error(def.Code, name + " 효과는 동료 카드에만 쓸 수 있습니다(현재 " + card.Kind + ")."));
                    break;
                case CardTrigger.Activate:
                    if (card.Kind != CardType.Upgrade && card.Kind != CardType.Support && card.Kind != CardType.Ally)
                        issues.Add(Error(def.Code, name + " 효과는 업그레이드·서포트·동료에만 쓸 수 있습니다(현재 " + card.Kind + ")."));
                    break;
                case CardTrigger.Treachery:
                    if (card.Kind != CardType.Treachery)
                        issues.Add(Error(def.Code, name + " 효과는 배반 카드에만 쓸 수 있습니다(현재 " + card.Kind + ")."));
                    break;
                case CardTrigger.MinionEnter:
                case CardTrigger.MinionDefeat:
                    if (card.Kind != CardType.Minion)
                        issues.Add(Error(def.Code, name + " 효과는 하수인 카드에만 쓸 수 있습니다(현재 " + card.Kind + ")."));
                    break;
                case CardTrigger.SideSchemeEnter:
                case CardTrigger.SideSchemeDefeat:
                    if (card.Kind != CardType.SideScheme)
                        issues.Add(Error(def.Code, name + " 효과는 부가 음모 카드에만 쓸 수 있습니다(현재 " + card.Kind + ")."));
                    break;
                case CardTrigger.Attach:
                    if (card.Kind != CardType.Attachment)
                        issues.Add(Error(def.Code, name + " 효과는 장착 카드에만 쓸 수 있습니다(현재 " + card.Kind + ")."));
                    break;
                case CardTrigger.Obligation:
                    if (card.Kind != CardType.Obligation)
                        issues.Add(Error(def.Code, name + " 효과는 의무 카드에만 쓸 수 있습니다(현재 " + card.Kind + ")."));
                    break;
                case CardTrigger.VillainReveal:
                    if (card.Kind != CardType.Villain)
                        issues.Add(Error(def.Code, name + " 효과는 빌런 카드에만 쓸 수 있습니다(현재 " + card.Kind + ")."));
                    break;
                case CardTrigger.MainSchemeReveal:
                    if (card.Kind != CardType.MainScheme)
                        issues.Add(Error(def.Code, name + " 효과는 메인 음모 카드에만 쓸 수 있습니다(현재 " + card.Kind + ")."));
                    break;
                case CardTrigger.EnvironmentResponse:
                    if (card.Kind != CardType.Environment)
                        issues.Add(Error(def.Code, name + " 효과는 환경 카드에만 쓸 수 있습니다(현재 " + card.Kind + ")."));
                    break;
            }
        }

        private static void CheckNode(string code, EffectNode n, List<CardRegistrationIssue> issues)
        {
            if (n == null) return;
            string[] allowed;
            if (!OpFields.TryGetValue(n.Op, out allowed))
            {
                issues.Add(Error(code, "알 수 없는 op: '" + n.Op + "'"));
                return;
            }

            if (n.Data.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                foreach (System.Text.Json.JsonProperty p in n.Data.EnumerateObject())
                    if (!allowed.Contains(p.Name))
                        issues.Add(Error(code, n.Op + " 에 없는 필드: '" + p.Name + "'"));

                if (n.Data.TryGetProperty("when", out System.Text.Json.JsonElement w) && w.ValueKind == System.Text.Json.JsonValueKind.String)
                    CheckCondition(code, n.Op, w.GetString(), issues);

                if (n.Has("status"))
                {
                    foreach (string s in n.Str("status").Split(','))
                        if (CardEffectInterpreter.ParseStatus(s.Trim()) == Status.None)
                            issues.Add(Error(code, "알 수 없는 상태이상: '" + s.Trim() + "'"));
                }

                if (n.Has("target"))
                {
                    // "hero" — stat 대상(사기 진작 05032 "Choose a hero", 인터프리터 Stat 이 지원).
                    string[] targets = { "enemy", "minion", "villain", "identity", "hero", "source", "scheme", "ally", "character", "none", "enemies", "allEnemies" };
                    if (!targets.Contains(n.Str("target")))
                        issues.Add(Error(code, "알 수 없는 대상: '" + n.Str("target") + "'"));
                }

                if (n.Has("amount") && n.Data.GetProperty("amount").ValueKind == System.Text.Json.JsonValueKind.Object)
                {
                    System.Text.Json.JsonElement a = n.Data.GetProperty("amount");
                    if (a.TryGetProperty("from", out System.Text.Json.JsonElement f) && f.ValueKind == System.Text.Json.JsonValueKind.String)
                    {
                        string[] froms = { "heroAtk", "heroThw", "heroDamage", "villainStage", "counters", "handSize" };
                        if (!froms.Contains(f.GetString()))
                            issues.Add(Error(code, "알 수 없는 amount.from: '" + f.GetString() + "'"));
                    }
                    if (a.TryGetProperty("bonus", out System.Text.Json.JsonElement bo) && bo.ValueKind == System.Text.Json.JsonValueKind.Array)
                        foreach (System.Text.Json.JsonElement b in bo.EnumerateArray())
                            if (b.TryGetProperty("when", out System.Text.Json.JsonElement bw) && bw.ValueKind == System.Text.Json.JsonValueKind.String)
                                CheckCondition(code, "amount.bonus", bw.GetString(), issues);
                }
            }

            if (n.Then != null) foreach (EffectNode c in n.Then) CheckNode(code, c, issues);
            if (n.Else != null) foreach (EffectNode c in n.Else) CheckNode(code, c, issues);
            if (n.Branches != null) foreach (EffectBranch b in n.Branches) foreach (EffectNode c in b.Effects) CheckNode(code, c, issues);

            // 수치가 반드시 필요한 op
            if ((n.Op == "attack" || n.Op == "damage" || n.Op == "thwart" || n.Op == "heal") && !n.Has("amount"))
                issues.Add(Warning(code, n.Op + " 에 amount 가 없습니다(0 으로 처리)."));
        }

        private static void CheckCondition(string code, string where, string expr, List<CardRegistrationIssue> issues)
        {
            if (string.IsNullOrWhiteSpace(expr)) return;
            string e = expr.Trim();
            if (e.StartsWith("!", StringComparison.Ordinal)) { CheckCondition(code, where, e.Substring(1), issues); return; }
            foreach (string part in e.Split(new[] { " or " }, StringSplitOptions.None))
            {
                if (part.Contains(" and "))
                {
                    foreach (string sub in part.Split(new[] { " and " }, StringSplitOptions.None))
                        CheckCondition(code, where, sub, issues);
                }
                else CheckConditionAtom(code, where, part, issues);
            }
        }

        private static void CheckConditionAtom(string code, string where, string expr, List<CardRegistrationIssue> issues)
        {
            if (string.IsNullOrWhiteSpace(expr)) return;
            string e = expr.Trim();
            if (e.StartsWith("!", StringComparison.Ordinal)) { CheckConditionAtom(code, where, e.Substring(1), issues); return; }
            int cmp = e.IndexOf('>');
            if (cmp < 0) cmp = e.IndexOf('<');
            if (cmp > 0) return;   // 수 비교식은 실행 시점에 검사한다
            int colon = e.IndexOf(':');
            string head = colon > 0 ? e.Substring(0, colon) : e;
            if (!KnownConditionHeads.Contains(head))
                issues.Add(Error(code, where + " 의 조건 '" + expr + "' 을 알 수 없습니다."));
        }

        private static void CheckCardData(CardEffectDef def, CardDef card, List<CardRegistrationIssue> issues)
        {
            string text = (card.Text ?? "") + " " + (card.TextEn ?? "");

            // 카운터를 쓰는 카드는 시작 카운터가 데이터에 있어야 한다.
            bool usesCounter = CardEffectDef.AllTriggers.Any(t => def.For(t).Any(n => n.Op == "counter" || n.Op == "setCounter"));
            bool decrementsCounter = CardEffectDef.AllTriggers.Any(t => def.For(t).Any(n => n.Op == "counter" && n.Int("delta", -1) < 0));
            if (decrementsCounter && card.DefaultCounters <= 0 &&
                !CardEffectDef.AllTriggers.Any(t => def.For(t).Any(n => n.Op == "setCounter")))
                issues.Add(Warning(def.Code, "카운터를 쓰는데 cards.json 의 defaultCounters 가 0 입니다."));

            // 플레이어당 최대 1장 — 인쇄 문구와 데이터 플래그가 어긋나면 알린다.
            bool printedMaxOne = text.Contains("플레이어당 최대 1장") || text.IndexOf("Max 1 per player", StringComparison.OrdinalIgnoreCase) >= 0;
            if (printedMaxOne && !card.MaxOnePerPlayer)
                issues.Add(Error(def.Code, "인쇄 문구는 '플레이어당 최대 1장'인데 cards.json 의 maxOnePerPlayer 가 없습니다."));
            if (!printedMaxOne && card.MaxOnePerPlayer && !card.MaxOneFromText)
                issues.Add(Warning(def.Code, "maxOnePerPlayer 가 켜져 있는데 인쇄 문구에 근거가 없습니다."));

            // 고유 — 같은 이름의 카드가 여럿이면 데이터에 unique 가 있어야 한다.
            if (!card.Unique && card.Kind == CardType.Ally && text.Contains("고유"))
                issues.Add(Warning(def.Code, "인쇄 문구에 '고유'가 있는데 unique 플래그가 없습니다."));

            // [per_hero] — 인쇄에 [per_hero] 가 있으면 수치가 플레이어 수를 따라야 한다.
            bool perHeroPrinted = (card.Text ?? "").Contains("[per_hero]") || (card.TextEn ?? "").Contains("[per_hero]");
            bool perHeroModeled = CardEffectDef.AllTriggers.Any(t => def.Has(t));
            if (perHeroPrinted && !perHeroModeled)
                issues.Add(Warning(def.Code, "[per_hero] 카드인데 효과가 등록되지 않았습니다."));

            // 다인 태그 — "각 플레이어"·"플레이어 하나를 정해" 가 인쇄됐는데 2인 분기 op 가 없으면 알린다.
            bool multiPrinted = text.Contains("각 플레이어") || text.Contains("플레이어 하나를 정해") ||
                                text.Contains("플레이어 1명을 정해") || text.Contains("플레이어를 정해");
            if (multiPrinted)
            {
                bool multiModeled = AllNodes(def).Any(n => n.Bool("eachPlayerIfMulti", false) || n.Bool("choosePlayer", false));
                if (!multiModeled)
                    issues.Add(Warning(def.Code, "'각 플레이어'·'플레이어를 정해' 문구가 있는데 2인 분기(eachPlayerIfMulti/choosePlayer)가 없습니다."));
            }
        }

        /// <summary>노드를 평탄하게(중첩 선택지·조건 포함) 열거한다.</summary>
        private static IEnumerable<EffectNode> AllNodes(CardEffectDef def)
        {
            foreach (CardTrigger t in CardEffectDef.AllTriggers)
                foreach (EffectNode n in def.For(t))
                    foreach (EffectNode x in Flatten(n)) yield return x;
        }

        private static IEnumerable<EffectNode> Flatten(EffectNode n)
        {
            if (n == null) yield break;
            yield return n;
            if (n.Then != null) foreach (EffectNode c in n.Then) foreach (EffectNode x in Flatten(c)) yield return x;
            if (n.Else != null) foreach (EffectNode c in n.Else) foreach (EffectNode x in Flatten(c)) yield return x;
            if (n.Branches != null) foreach (EffectBranch b in n.Branches) foreach (EffectNode c in b.Effects) foreach (EffectNode x in Flatten(c)) yield return x;
        }

        /// <summary>이관된 카드의 옛 switch case 가 남아 있는지 — 소스를 찾을 수 있을 때만 검사한다.
        /// 한 카드가 "공개될 때"(Treachery)와 "부스트"(Boost)처럼 두 시점에 걸치는 것은 정상이므로,
        /// case 가 들어 있는 메서드가 어느 시점의 디스패처인지 보고 같은 시점만 중복으로 잡는다.</summary>
        private static void CheckLegacyDuplicates(List<CardRegistrationIssue> issues)
        {
            string dir = FindEngineSourceDir();
            if (dir == null)
            {
                issues.Add(Warning("", "엔진 소스 폴더를 찾지 못해 옛 switch case 중복 검사를 건너뜁니다."));
                return;
            }

            // (카드 코드) → legacy case 들. 각 항목은 그 case 를 감싼 메서드의 시점(모르면 null).
            var legacy = new Dictionary<string, List<LegacyCase>>(StringComparer.Ordinal);
            foreach (string f in Directory.GetFiles(dir, "*.cs", SearchOption.TopDirectoryOnly))
            {
                string name = Path.GetFileName(f);
                if (name.StartsWith("Card", StringComparison.Ordinal)) continue;
                string[] lines = File.ReadAllLines(f);
                string method = null;
                for (int i = 0; i < lines.Length; i++)
                {
                    string raw = lines[i];
                    string decl = MethodName(raw);
                    if (decl != null) method = decl;

                    string t = raw.Trim();
                    if (!t.StartsWith("case \"", StringComparison.Ordinal)) continue;
                    int q1 = t.IndexOf('"');
                    int q2 = t.IndexOf('"', q1 + 1);
                    if (q2 <= q1) continue;
                    string code = t.Substring(q1 + 1, q2 - q1 - 1);
                    List<LegacyCase> where;
                    if (!legacy.TryGetValue(code, out where)) { where = new List<LegacyCase>(); legacy[code] = where; }
                    CardTrigger? tr = null;
                    CardTrigger parsed;
                    if (TriggerOfMethod(method, out parsed)) tr = parsed;
                    where.Add(new LegacyCase { Where = name + ":" + (i + 1), Trigger = tr });
                }
            }

            var registered = new Dictionary<string, List<CardTrigger>>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, CardEffectDef> kv in CardSystem.Effects)
            {
                var list = new List<CardTrigger>();
                foreach (CardTrigger t in CardEffectDef.AllTriggers) if (kv.Value.Has(t)) list.Add(t);
                registered[kv.Key] = list;
            }
            foreach (string reg in CardSystem.HandlerRegistrations())
            {
                string[] parts = reg.Split('|');
                if (parts.Length < 2) continue;
                CardTrigger t;
                if (!Enum.TryParse(parts[1], out t)) continue;
                List<CardTrigger> list;
                if (!registered.TryGetValue(parts[0], out list)) { list = new List<CardTrigger>(); registered[parts[0]] = list; }
                if (!list.Contains(t)) list.Add(t);
            }

            foreach (KeyValuePair<string, List<CardTrigger>> kv in registered)
            {
                List<LegacyCase> where;
                if (!legacy.TryGetValue(kv.Key, out where)) continue;
                foreach (CardTrigger trigger in kv.Value)
                {
                    var hits = where.Where(x => x.Trigger.HasValue && x.Trigger.Value == trigger).ToList();
                    if (hits.Count == 0) continue;
                    issues.Add(Error(kv.Key, "이관했는데 " + trigger + " 시점의 옛 switch case 가 남아 있습니다: " +
                                          string.Join(", ", hits.Select(h => h.Where))));
                }
            }
        }

        private sealed class LegacyCase
        {
            public string Where;
            public CardTrigger? Trigger;
        }

        /// <summary>메서드 선언 줄이면 이름을 돌려준다(8칸 들여쓰기, 본문과 구분).</summary>
        private static string MethodName(string line)
        {
            string t = line.TrimStart();
            if (line.Length - t.Length != 8) return null;
            if (!(t.StartsWith("public ", StringComparison.Ordinal) || t.StartsWith("private ", StringComparison.Ordinal) ||
                  t.StartsWith("internal ", StringComparison.Ordinal) || t.StartsWith("protected ", StringComparison.Ordinal))) return null;
            if (t.Contains(" class ") || t.Contains(" interface ") || t.Contains(" struct ") || t.Contains(" enum ")) return null;
            int paren = t.IndexOf('(');
            if (paren < 0) return null;
            string head = t.Substring(0, paren).TrimEnd();
            int sp = head.LastIndexOf(' ');
            if (sp < 0) return null;
            string name = head.Substring(sp + 1).Trim();
            if (name.Length == 0 || !char.IsLetter(name[0])) return null;
            if (name == "return" || name == "new") return null;
            return name;
        }

        /// <summary>switch case 를 품은 메서드 이름 → 그 메서드가 해결하는 시점.</summary>
        private static readonly Dictionary<string, CardTrigger> DispatchMethods = new Dictionary<string, CardTrigger>(StringComparer.Ordinal)
        {
            { "ResolveEvent", CardTrigger.Event }, { "ResolveV192Event", CardTrigger.Event },
            { "ResolveWave1Event", CardTrigger.Event }, { "ResolveWave1BEvent", CardTrigger.Event },
            { "ResolveWave2Event", CardTrigger.Event },
            { "ActivateCardCore", CardTrigger.Activate }, { "ActivateV192", CardTrigger.Activate },
            { "ActivateWave1", CardTrigger.Activate }, { "ActivateWave1B", CardTrigger.Activate },
            { "ActivateWave2", CardTrigger.Activate }, { "ActivateAttachment", CardTrigger.Activate },
            { "OnAllyEnter", CardTrigger.AllyEnter }, { "V192OnAllyEnter", CardTrigger.AllyEnter },
            { "OnWave1AllyEnter", CardTrigger.AllyEnter }, { "OnWave1BAllyEnter", CardTrigger.AllyEnter },
            { "OnWave2AllyEnter", CardTrigger.AllyEnter },
            { "ResolveTreachery", CardTrigger.Treachery }, { "ResolveV192Encounter", CardTrigger.Treachery },
            { "ResolveWave1Treachery", CardTrigger.Treachery }, { "ResolveWave1BTreachery", CardTrigger.Treachery },
            { "ResolveWave2Treachery", CardTrigger.Treachery }, { "ResolveCrewTreachery", CardTrigger.Treachery },
            // DuoEachPlayer* 메서드는 2인 "각 플레레이어" 전용 과정(별도 층)이라 여기에 넣지 않는다.
            // 같은 코드라도 1인과 2인이 다른 본문을 쓰므로, 남아 있는 case 는 정상이다(CARD_SYSTEM.md §9).
            { "ResolveBoostEffects", CardTrigger.Boost }, { "ResolveV192Boost", CardTrigger.Boost },
            { "ResolveWave1Boost", CardTrigger.Boost }, { "ResolveWave1BBoost", CardTrigger.Boost },
            { "ResolveWave2Boost", CardTrigger.Boost },
            { "ResolveGmwBoost", CardTrigger.Boost },   // v3.15.11 은하의 수배자들 ★부스트
            { "ResolveMtsBoost", CardTrigger.Boost },   // v3.15.12 매드 타이탄의 그림자 ★부스트
            { "ResolveWave4BBoost", CardTrigger.Boost },   // v3.15.12 네뷸라~비전·더 후드 ★부스트
            { "ResolveCrewBoost", CardTrigger.Boost },
            { "PutMinion", CardTrigger.MinionEnter }, { "OnWave1MinionEnter", CardTrigger.MinionEnter },
            { "OnWave2MinionEnter", CardTrigger.MinionEnter },
            { "OnWave1MinionDefeated", CardTrigger.MinionDefeat },
            { "PutSideScheme", CardTrigger.SideSchemeEnter }, { "OnWave1SideSchemeEnter", CardTrigger.SideSchemeEnter },
            { "OnWave2SideSchemeEnter", CardTrigger.SideSchemeEnter },
            { "OnWave1SideSchemeDefeated", CardTrigger.SideSchemeDefeat }, { "OnWave2SideSchemeDefeated", CardTrigger.SideSchemeDefeat },
            { "V192KangSideSchemeDefeated", CardTrigger.SideSchemeDefeat },
            { "AttachEncounter", CardTrigger.Attach }, { "AttachWave1", CardTrigger.Attach },
            { "AttachWave2", CardTrigger.Attach }, { "V192AttachEncounter", CardTrigger.Attach },
            { "AttachWreckingCrew", CardTrigger.Attach },
            { "ResolveObligation", CardTrigger.Obligation }, { "ResolveWave1Obligation", CardTrigger.Obligation },
            { "ResolveWave1BObligation", CardTrigger.Obligation }, { "ResolveWave2Obligation", CardTrigger.Obligation },
            { "AddWave1BResourceOptions", CardTrigger.Resource },
            { "OnVillainRevealed", CardTrigger.VillainReveal }, { "Wave2OnVillainRevealed", CardTrigger.VillainReveal },
            { "Wave2OnMainSchemeRevealed", CardTrigger.MainSchemeReveal },
            { "Wave2AfterUndefendedAttack", CardTrigger.EnvironmentResponse },
            { "TriggerHardHitter", CardTrigger.HardHitter },
        };

        private static bool TriggerOfMethod(string method, out CardTrigger trigger)
        {
            trigger = CardTrigger.Event;
            return method != null && DispatchMethods.TryGetValue(method, out trigger);
        }

        public static string FindEngineSourceDir()
        {
            string env = Environment.GetEnvironmentVariable("MC_ENGINE_SOURCE_DIR");
            var candidates = new List<string>();
            if (!string.IsNullOrEmpty(env)) candidates.Add(env);
            candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), "MarvelChampionsPC.Engine"));
            candidates.Add(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "work", "MarvelChampionsPC", "MarvelChampionsPC.Engine")));
            candidates.Add(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "work", "MarvelChampionsPC", "MarvelChampionsPC.Engine")));
            foreach (string c in candidates)
                if (Directory.Exists(c) && File.Exists(Path.Combine(c, "Game.cs"))) return c;
            return null;
        }

        private static CardRegistrationIssue Error(string code, string message)
        {
            return new CardRegistrationIssue { Severity = IssueSeverity.Error, Code = code, Message = message };
        }

        private static CardRegistrationIssue Warning(string code, string message)
        {
            return new CardRegistrationIssue { Severity = IssueSeverity.Warning, Code = code, Message = message };
        }
    }
}
