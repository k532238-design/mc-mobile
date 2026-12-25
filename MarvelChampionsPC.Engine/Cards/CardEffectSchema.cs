using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace MarvelChampionsPC.Engine.Cards
{
    /// <summary>카드 효과가 실행되는 시점.</summary>
    public enum CardTrigger
    {
        /// <summary>이벤트 카드를 사용했을 때(ResolveEvent).</summary>
        Event,
        /// <summary>동료가 플레이 영역에 들어왔을 때(OnAllyEnter).</summary>
        AllyEnter,
        /// <summary>업그레이드·서포트·동료를 클릭해 발동했을 때(ActivateCardCore).</summary>
        Activate,
        /// <summary>배반 카드가 공개되어 '공개될 때' 효과를 해결할 때(ResolveTreachery).</summary>
        Treachery,
        /// <summary>부스트 카드로 뒤집혔을 때의 ★ 효과(ResolveBoostEffects).</summary>
        Boost,
        /// <summary>하수인이 플레이 영역에 등장했을 때(OnWave1MinionEnter 등).</summary>
        MinionEnter,
        /// <summary>하수인이 격파되었을 때(OnWave1MinionDefeated 등).</summary>
        MinionDefeat,
        /// <summary>부가 음모가 등장했을 때(OnWave1SideSchemeEnter 등).</summary>
        SideSchemeEnter,
        /// <summary>부가 음모가 격파되었을 때(OnWave1SideSchemeDefeated 등).</summary>
        SideSchemeDefeat,
        /// <summary>장착 카드의 부착 대상을 정할 때(AttachEncounter).</summary>
        Attach,
        /// <summary>의무 카드의 두 번째 선택지(ResolveObligation).</summary>
        Obligation,
        /// <summary>조우 카드 공개에 끼어들어 효과를 취소하는 난입(손패의 카드).</summary>
        Interrupt,
        /// <summary>결제할 때 그 카드를 자원으로 쓸 수 있는지(BuildPaymentOptions).</summary>
        Resource,
        /// <summary>빌런 단계가 새로 공개될 때(Game.OnVillainRevealed).</summary>
        VillainReveal,
        /// <summary>메인 음모가 다음 단계로 공개될 때(Wave2OnMainSchemeRevealed).</summary>
        MainSchemeReveal,
        /// <summary>빌런의 방어되지 않은 공격 뒤 환경 카드의 강제 반응(Wave2AfterUndefendedAttack).</summary>
        EnvironmentResponse,
        /// <summary>
        /// 렉킹 크루 부가 음모의 위협이 임계치(10) 이상일 때의 강타자 계열 강제 반응(WreckingCrew.TriggerHardHitter).
        /// 이 시점은 정형 효과(JSON)로 선언하지 않는다 — 핸들러 전용이다.
        /// </summary>
        HardHitter,
        /// <summary>
        /// v3.7 (0-17) — 플레이 전 조건만 판정하는 핸들러(IPlayBlockHandler 전용 시점).
        /// 이 시점으로 등록하면 카드를 실제로 냈을 때 효과 처리기에 끼어들지 않는다.
        /// </summary>
        PlayBlock
    }

    /// <summary>
    /// `Data/card_effects.json` 의 카드 한 장 — 정형 효과 선언.
    /// 코드마다 트리거별 효과 목록을 가진다. 특수 카드는 여기 대신 ICardHandler 로 등록한다
    /// (같은 코드·같은 트리거에 둘 다 있으면 검증기가 오류로 잡는다).
    /// </summary>
    public sealed class CardEffectDef
    {
        public string Code { get; set; } = "";
        public string Note { get; set; } = "";

        /// <summary>이 카드를 지금 낼 수 없는 이유(선택). 없으면 검사하지 않는다.</summary>
        public string PlayBlock { get; set; } = "";

        /// <summary>
        /// v3.15.16 — 이 카드의 Limit once per 선언. card_effects.json 의 선택 필드 "limit"에서 온다
        /// (없으면 비어 있고, 기존 파서는 모르는 필드를 무시하므로 스키마 1과 호환된다).
        /// 카드마다 여러 능력(가모라 기교·정밀함)이 각자 한도를 가질 수 있어 목록이다.
        /// 비어 있으면 코드 표(LimitRegistry)의 규칙을 쓴다.
        /// </summary>
        public readonly List<LimitRule> Limits = new List<LimitRule>();

        /// <summary>이 시점에 강제할 Limit 규칙(없으면 null).</summary>
        public LimitRule LimitFor(CardTrigger trigger)
        {
            foreach (LimitRule r in Limits)
                if (r.Trigger.HasValue && r.Trigger.Value == trigger && r.Enforced) return r;
            return null;
        }

        public readonly List<EffectNode> Event = new List<EffectNode>();
        public readonly List<EffectNode> AllyEnter = new List<EffectNode>();
        public readonly List<EffectNode> Activate = new List<EffectNode>();
        public readonly List<EffectNode> Treachery = new List<EffectNode>();
        public readonly List<EffectNode> Boost = new List<EffectNode>();
        public readonly List<EffectNode> MinionEnter = new List<EffectNode>();
        public readonly List<EffectNode> MinionDefeat = new List<EffectNode>();
        public readonly List<EffectNode> SideSchemeEnter = new List<EffectNode>();
        public readonly List<EffectNode> SideSchemeDefeat = new List<EffectNode>();
        public readonly List<EffectNode> Attach = new List<EffectNode>();
        public readonly List<EffectNode> Obligation = new List<EffectNode>();
        public readonly List<EffectNode> Interrupt = new List<EffectNode>();
        public readonly List<EffectNode> Resource = new List<EffectNode>();
        public readonly List<EffectNode> VillainReveal = new List<EffectNode>();
        public readonly List<EffectNode> MainSchemeReveal = new List<EffectNode>();
        public readonly List<EffectNode> EnvironmentResponse = new List<EffectNode>();
        /// <summary>강타자 계열(핸들러 전용 — JSON 선언 없음).</summary>
        public readonly List<EffectNode> HardHitter = new List<EffectNode>();

        /// <summary>모든 시점의 효과 목록(검증기·통계용).</summary>
        public static readonly CardTrigger[] AllTriggers =
        {
            CardTrigger.Event, CardTrigger.AllyEnter, CardTrigger.Activate, CardTrigger.Treachery,
            CardTrigger.Boost, CardTrigger.MinionEnter, CardTrigger.MinionDefeat, CardTrigger.SideSchemeEnter,
            CardTrigger.SideSchemeDefeat, CardTrigger.Attach, CardTrigger.Obligation, CardTrigger.Interrupt,
            CardTrigger.Resource, CardTrigger.VillainReveal, CardTrigger.MainSchemeReveal,
            CardTrigger.EnvironmentResponse
        };

        public List<EffectNode> For(CardTrigger trigger)
        {
            switch (trigger)
            {
                case CardTrigger.Event: return Event;
                case CardTrigger.AllyEnter: return AllyEnter;
                case CardTrigger.Treachery: return Treachery;
                case CardTrigger.Boost: return Boost;
                case CardTrigger.MinionEnter: return MinionEnter;
                case CardTrigger.MinionDefeat: return MinionDefeat;
                case CardTrigger.SideSchemeEnter: return SideSchemeEnter;
                case CardTrigger.SideSchemeDefeat: return SideSchemeDefeat;
                case CardTrigger.Attach: return Attach;
                case CardTrigger.Obligation: return Obligation;
                case CardTrigger.Interrupt: return Interrupt;
                case CardTrigger.Resource: return Resource;
                case CardTrigger.VillainReveal: return VillainReveal;
                case CardTrigger.MainSchemeReveal: return MainSchemeReveal;
                case CardTrigger.EnvironmentResponse: return EnvironmentResponse;
                case CardTrigger.HardHitter: return HardHitter;
                default: return Activate;
            }
        }

        public bool Has(CardTrigger trigger) { return For(trigger).Count > 0; }
    }

    /// <summary>"choose" 가지 하나 — 선택지 문구와 그 선택의 효과.</summary>
    public sealed class EffectBranch
    {
        public string Label { get; set; } = "";
        public List<EffectNode> Effects { get; } = new List<EffectNode>();
    }

    /// <summary>
    /// 효과 노드 하나. 원본 JSON 을 그대로 들고 있어 필드가 늘어도 파서를 고칠 필요가 없다
    /// (해석기는 필요한 필드만 이름으로 읽는다). 검증기는 알려진 op·필드만 허용해 오타를 잡는다.
    /// </summary>
    public sealed class EffectNode
    {
        public string Op { get; set; } = "";
        public JsonElement Data { get; set; }

        /// <summary>"if" op 의 조건이 거짓일 때 실행할 효과들.</summary>
        public List<EffectNode> Else { get; set; }

        /// <summary>"if" op 의 조건이 참일 때 실행할 효과들.</summary>
        public List<EffectNode> Then { get; set; }

        /// <summary>"choose" op 의 선택지들.</summary>
        public List<EffectBranch> Branches { get; set; }

        // ── 필드 읽기 도우미 ─────────────────────────────────────────

        public bool Has(string name)
        {
            return Data.ValueKind == JsonValueKind.Object && Data.TryGetProperty(name, out _);
        }

        public string Str(string name, string dflt = null)
        {
            if (Data.ValueKind != JsonValueKind.Object) return dflt;
            if (!Data.TryGetProperty(name, out JsonElement e)) return dflt;
            if (e.ValueKind == JsonValueKind.String) return e.GetString();
            return dflt;
        }

        public int Int(string name, int dflt = 0)
        {
            if (Data.ValueKind != JsonValueKind.Object) return dflt;
            if (!Data.TryGetProperty(name, out JsonElement e)) return dflt;
            if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out int v)) return v;
            return dflt;
        }

        public bool Bool(string name, bool dflt = false)
        {
            if (Data.ValueKind != JsonValueKind.Object) return dflt;
            if (!Data.TryGetProperty(name, out JsonElement e)) return dflt;
            if (e.ValueKind == JsonValueKind.True) return true;
            if (e.ValueKind == JsonValueKind.False) return false;
            return dflt;
        }

        public List<string> StrList(string name)
        {
            var list = new List<string>();
            if (Data.ValueKind != JsonValueKind.Object) return list;
            if (!Data.TryGetProperty(name, out JsonElement e) || e.ValueKind != JsonValueKind.Array) return list;
            foreach (JsonElement x in e.EnumerateArray())
                if (x.ValueKind == JsonValueKind.String) list.Add(x.GetString());
            return list;
        }

        /// <summary>수치 필드 — 숫자 또는 {"base":..,"from":..,"perHero":..,"cap":..} 식.</summary>
        public ValueSpec Value(string name, int dflt = 0)
        {
            var spec = new ValueSpec { Base = dflt };
            if (Data.ValueKind != JsonValueKind.Object) return spec;
            if (!Data.TryGetProperty(name, out JsonElement e)) return spec;
            if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out int v)) { spec.Base = v; return spec; }
            if (e.ValueKind != JsonValueKind.Object) return spec;
            if (e.TryGetProperty("base", out JsonElement b) && b.ValueKind == JsonValueKind.Number && b.TryGetInt32(out int bv)) spec.Base = bv;
            if (e.TryGetProperty("from", out JsonElement f) && f.ValueKind == JsonValueKind.String) spec.From = f.GetString();
            if (e.TryGetProperty("perHero", out JsonElement ph))
            {
                if (ph.ValueKind == JsonValueKind.True) spec.PerHero = 1;
                else if (ph.ValueKind == JsonValueKind.Number && ph.TryGetInt32(out int pv)) spec.PerHero = pv;
            }
            if (e.TryGetProperty("cap", out JsonElement cap) && cap.ValueKind == JsonValueKind.Number && cap.TryGetInt32(out int cv))
                spec.Cap = cv;
            if (e.TryGetProperty("min", out JsonElement mn) && mn.ValueKind == JsonValueKind.Number && mn.TryGetInt32(out int mv))
                spec.Min = mv;
            if (e.TryGetProperty("bonus", out JsonElement bo) && bo.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement x in bo.EnumerateArray())
                {
                    if (x.ValueKind != JsonValueKind.Object) continue;
                    string when = x.TryGetProperty("when", out JsonElement w) && w.ValueKind == JsonValueKind.String ? w.GetString() : "";
                    int add = x.TryGetProperty("add", out JsonElement a) && a.ValueKind == JsonValueKind.Number && a.TryGetInt32(out int av) ? av : 0;
                    if (when.Length > 0 && add != 0) spec.Bonuses.Add(new ValueBonus { When = when, Add = add });
                }
            }
            return spec;
        }
    }

    public sealed class ValueBonus
    {
        public string When { get; set; } = "";
        public int Add { get; set; }
    }

    /// <summary>
    /// 수치 하나를 게임 상태로부터 계산한다. 예: {"base":3,"bonus":[{"when":"paid:mental","add":1}]}
    /// — 정의를 위해! 의 3/4 위협 제거처럼 "지불한 자원에 따라 달라지는 수치"를 데이터로 표현한다.
    /// </summary>
    public sealed class ValueSpec
    {
        public int Base { get; set; }
        public string From { get; set; }
        public int PerHero { get; set; }
        public int Cap { get; set; } = int.MaxValue;
        public int Min { get; set; }
        public List<ValueBonus> Bonuses { get; } = new List<ValueBonus>();

        public int Eval(CardRuntime rt, CardEventContext ctx)
        {
            int v = Base;
            switch (From)
            {
                case null:
                case "": break;
                case "heroAtk": v += rt.HeroAtk; break;
                case "heroThw": v += rt.HeroThw; break;
                case "heroDamage": v += rt.Identity != null ? rt.Identity.Damage : 0; break;
                case "villainStage": v += rt.VillainStage; break;
                case "counters": v += ctx.Card != null ? ctx.Card.Counters : 0; break;
                case "handSize": v += rt.Hand.Count; break;
                default: throw new InvalidOperationException("알 수 없는 from: " + From);
            }
            if (PerHero != 0) v += PerHero * rt.PlayerCount;
            foreach (ValueBonus b in Bonuses)
                if (Condition.IsTrue(b.When, rt, ctx)) v += b.Add;
            if (v > Cap) v = Cap;
            if (v < Min) v = Min;
            return v;
        }
    }

    /// <summary>효과 한 번의 실행 문맥(플레이한 카드·지불 결과).</summary>
    public sealed class CardEventContext
    {
        public Card Card;
        public PaymentResult Pay;
        public CardTrigger Trigger;

        /// <summary>방금 고른 대상(효과 op 사이에서 이어 쓰기).</summary>
        public Card Target;

        /// <summary>시점별 보조 값(예: 부스트 효과의 '공격이 피해를 입혔는가').</summary>
        public readonly Dictionary<string, bool> Flags = new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>
        /// v3.15.8 — 이번 하수인·부가 음모 배치가 '공개(reveal)'인가.
        /// 원작 RRG: 카드의 <b>When Revealed(공개될 때)</b> 능력은 그 카드가 **공개**될 때만 실행한다.
        /// 다른 카드의 효과로 <b>put into play(플레이에 놓기)</b> 된 경우에는 공개가 아니므로 실행하지 않는다
        /// (쇄도·선동·Hinder 같은 '공개될 때' 키워드도 같다).
        /// 기본값 true — 공개 경로가 압도적으로 많고, 시점을 넘기지 않는 옛 호출은 공개로 본다.
        /// </summary>
        public bool IsRevealed = true;
    }

    /// <summary>
    /// 조건 문자열 — "form:hero", "paid:mental", "aerial", "playerCount>1", "trait:Avenger",
    /// "counter>0", "heroDamage>0", "noAllies", "status:stunned" 등.
    /// 카드 효과 데이터가 조건을 선언적으로 표현할 수 있게 하는 최소 문법이다.
    /// </summary>
    public static class Condition
    {
        public static bool IsTrue(string expr, CardRuntime rt, CardEventContext ctx)
        {
            if (string.IsNullOrWhiteSpace(expr)) return true;
            string e = expr.Trim();

            // 논리연산 — "A and B", "A or B" (괄호는 쓰지 않는다: 카드 하나에서 필요한 만큼만).
            int or = e.IndexOf(" or ", StringComparison.Ordinal);
            if (or > 0)
            {
                foreach (string part in e.Split(new[] { " or " }, StringSplitOptions.None))
                    if (IsTrue(part, rt, ctx)) return true;
                return false;
            }
            int and = e.IndexOf(" and ", StringComparison.Ordinal);
            if (and > 0)
            {
                foreach (string part in e.Split(new[] { " and " }, StringSplitOptions.None))
                    if (!IsTrue(part, rt, ctx)) return false;
                return true;
            }
            if (e.StartsWith("!", StringComparison.Ordinal)) return !IsTrue(e.Substring(1), rt, ctx);

            int op = e.IndexOf('>');
            if (op > 0)
            {
                string left = e.Substring(0, op).Trim();
                string right = e.Substring(op + 1).Trim();
                int rv = ParseInt(right, rt, ctx);
                return ParseInt(left, rt, ctx) > rv;
            }
            op = e.IndexOf('<');
            if (op > 0)
            {
                string left = e.Substring(0, op).Trim();
                string right = e.Substring(op + 1).Trim();
                return ParseInt(left, rt, ctx) < ParseInt(right, rt, ctx);
            }

            int colon = e.IndexOf(':');
            string head = colon > 0 ? e.Substring(0, colon) : e;
            string arg = colon > 0 ? e.Substring(colon + 1) : "";

            switch (head)
            {
                case "form":
                    {
                        Form want = string.Equals(arg, "hero", StringComparison.OrdinalIgnoreCase) ? Form.Hero
                                  : string.Equals(arg, "alter", StringComparison.OrdinalIgnoreCase) || string.Equals(arg, "alterego", StringComparison.OrdinalIgnoreCase) ? Form.AlterEgo
                                  : rt.Form;
                        return rt.Form == want;
                    }
                case "paid":
                    return HasPayment(rt, ctx, arg);
                case "aerial":
                    return rt.Aerial;
                case "leadFromTheFront":
                    return rt.LeadFromTheFront > 0;
                case "trait":
                    return rt.Identity != null && rt.HasTrait(rt.Identity, arg);
                case "counter":
                    return ParseInt("counter", rt, ctx) > 0;
                case "status":
                    return ctx.Target != null && HasStatus(ctx.Target, arg);
                case "target":
                    return ctx.Target != null && string.Equals(TargetKind(ctx.Target), arg, StringComparison.OrdinalIgnoreCase);
                case "gameEnded":
                    return rt.GameEnded;
                case "exhausted":
                    return ctx != null && ctx.Card != null && ctx.Card.Exhausted;
                case "enemyAlive":
                    // 빌런 단계가 넘어가도 제목이 같으면 같은 캐릭터라 살아 있는 것으로 본다
                    // (영웅적 일격 03004 — 피해로 단계를 넘긴 뒤 기절이 새 단계에 걸린다).
                    return ctx != null && ctx.Target != null && rt.Game.EnemyAsSameCharacter(ctx.Target) != null;
                // v3.15.8 — 원작 RRG의 '공개' 구분. When Revealed 능력을 데이터로 선언할 때 쓴다.
                //  "revealed" = 이번 배치가 공개, "putIntoPlay" = 다른 효과로 플레이에 놓임.
                case "revealed":
                    return ctx == null || ctx.IsRevealed;
                case "putIntoPlay":
                    return ctx != null && !ctx.IsRevealed;
                default:
                    throw new InvalidOperationException("알 수 없는 조건: " + expr);
            }
        }

        private static bool HasStatus(Card c, string name)
        {
            switch ((name ?? "").Trim().ToLowerInvariant())
            {
                case "stunned": return c.Stunned;
                case "confused": return c.Confused;
                case "tough": return c.Tough;
                default: return false;
            }
        }

        private static string TargetKind(Card c)
        {
            if (c == null) return "";
            if (c.Def != null && (c.Def.Kind == CardType.Minion || c.Def.Kind == CardType.Villain)) return "enemy";
            if (c.Def != null && c.Def.IsScheme) return "scheme";
            if (c.Def != null && c.Def.Kind == CardType.Ally) return "ally";
            return "character";
        }

        private static bool HasPayment(CardRuntime rt, CardEventContext ctx, string type)
        {
            if (ctx == null || ctx.Pay == null) return false;
            string t = (type ?? "").Trim().ToLowerInvariant();
            if (t == "any") return ctx.Pay.Used != null && ctx.Pay.Used.Count > 0;
            return ctx.Pay.HasType(t);
        }

        private static int ParseInt(string expr, CardRuntime rt, CardEventContext ctx)
        {
            string e = (expr ?? "").Trim();
            switch (e)
            {
                case "playerCount": return rt.PlayerCount;
                case "villainStage": return rt.VillainStage;
                case "heroDamage": return rt.Identity != null ? rt.Identity.Damage : 0;
                case "heroAtk": return rt.HeroAtk;
                case "heroThw": return rt.HeroThw;
                case "counter": return ctx != null && ctx.Card != null ? rt.Game.W91UsableCounters(ctx.Card) : 0;   // 정리1A Uses — 인쇄+다목적 총량
                case "handSize": return rt.Hand.Count;
                case "threat": return rt.Threat;
                case "allies": return rt.Play.Count(c => c.Def != null && c.Def.Kind == CardType.Ally);
                case "hurtAllies": return rt.Play.Count(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Damage > 0);
                case "minions": return rt.Minions.Count;
                case "sideSchemes": return rt.SideSchemes.Count;
            }
            int v;
            if (int.TryParse(e, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            throw new InvalidOperationException("수를 읽을 수 없는 조건식: " + expr);
        }
    }
}
