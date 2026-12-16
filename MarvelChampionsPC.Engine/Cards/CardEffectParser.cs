using System;
using System.Collections.Generic;
using System.Text.Json;

namespace MarvelChampionsPC.Engine.Cards
{
    /// <summary>`card_effects.json` → CardEffectDef 목록 파서.</summary>
    public static class CardEffectParser
    {
        public const int SupportedSchema = 1;

        public static Dictionary<string, CardEffectDef> Parse(string json)
        {
            var result = new Dictionary<string, CardEffectDef>(StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(json)) return result;

            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                JsonElement root = doc.RootElement;
                int schema = 0;
                if (root.TryGetProperty("schema", out JsonElement se) && se.ValueKind == JsonValueKind.Number)
                    se.TryGetInt32(out schema);
                if (schema != 0 && schema != SupportedSchema)
                    throw new InvalidOperationException("card_effects.json schema " + schema + " 은 이 엔진이 모릅니다(지원: " + SupportedSchema + ").");

                if (!root.TryGetProperty("cards", out JsonElement cards) || cards.ValueKind != JsonValueKind.Object)
                    return result;

                foreach (JsonProperty p in cards.EnumerateObject())
                {
                    if (p.Value.ValueKind != JsonValueKind.Object) continue;
                    var def = new CardEffectDef
                    {
                        Code = p.Name,
                        Note = Str(p.Value, "note") ?? "",
                        PlayBlock = Str(p.Value, "playBlock") ?? ""
                    };
                    ParseLimits(p.Value, def);
                    Append(def.Event, ParseList(p.Value, "event"));
                    Append(def.AllyEnter, ParseList(p.Value, "allyEnter"));
                    Append(def.Activate, ParseList(p.Value, "activate"));
                    Append(def.Treachery, ParseList(p.Value, "treachery"));
                    Append(def.Boost, ParseList(p.Value, "boost"));
                    Append(def.MinionEnter, ParseList(p.Value, "minionEnter"));
                    Append(def.MinionDefeat, ParseList(p.Value, "minionDefeat"));
                    Append(def.SideSchemeEnter, ParseList(p.Value, "sideSchemeEnter"));
                    Append(def.SideSchemeDefeat, ParseList(p.Value, "sideSchemeDefeat"));
                    Append(def.Attach, ParseList(p.Value, "attach"));
                    Append(def.Obligation, ParseList(p.Value, "obligation"));
                    Append(def.Interrupt, ParseList(p.Value, "interrupt"));
                    result[def.Code] = def;
                }
            }
            return result;
        }

        private static void Append(List<EffectNode> target, List<EffectNode> more)
        {
            if (more == null) return;
            target.AddRange(more);
        }

        /// <summary>
        /// v3.15.16 — 선택 필드 "limit"을 읽는다. 스키마 1 그대로이며, 필드가 없으면 아무 일도
        /// 일어나지 않으므로 기존 JSON·기존 파서가 깨지지 않는다.
        /// 형태: "limit": {"ability": "event", "trigger": "event", "period": "round"|"phase"|"turn"|"game",
        /// "max": 1, "scope": "title"|"instance"|"player"|"aspect", "note": "..."}
        /// 또는 그런 객체들의 배열(한 카드에 한도가 다른 능력이 여럿 있을 때).
        /// </summary>
        private static void ParseLimits(JsonElement obj, CardEffectDef def)
        {
            if (obj.ValueKind != JsonValueKind.Object) return;
            if (!obj.TryGetProperty("limit", out JsonElement lim)) return;
            if (lim.ValueKind == JsonValueKind.Object) AddLimit(def, lim);
            else if (lim.ValueKind == JsonValueKind.Array)
                foreach (JsonElement e in lim.EnumerateArray())
                    if (e.ValueKind == JsonValueKind.Object) AddLimit(def, e);
        }

        private static void AddLimit(CardEffectDef def, JsonElement e)
        {
            int max = 1;
            if (e.TryGetProperty("max", out JsonElement m) && m.ValueKind == JsonValueKind.Number
                && m.TryGetInt32(out int v) && v > 0) max = v;
            def.Limits.Add(new LimitRule
            {
                Code = def.Code,
                Ability = Str(e, "ability") ?? "event",
                Trigger = LimitRegistry.ParseTrigger(Str(e, "trigger") ?? "event"),
                Period = LimitRegistry.ParsePeriod(Str(e, "period")),
                Max = max,
                Scope = LimitRegistry.ParseScope(Str(e, "scope")),
                Note = Str(e, "note") ?? ""
            });
        }

        public static List<EffectNode> ParseList(JsonElement parent, string name)
        {
            var list = new List<EffectNode>();
            if (parent.ValueKind != JsonValueKind.Object) return list;
            if (!parent.TryGetProperty(name, out JsonElement arr) || arr.ValueKind != JsonValueKind.Array) return list;
            foreach (JsonElement e in arr.EnumerateArray()) list.Add(ParseNode(e));
            return list;
        }

        public static EffectNode ParseNode(JsonElement e)
        {
            if (e.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("카드 효과 항목이 객체가 아닙니다.");
            var node = new EffectNode
            {
                Op = Str(e, "op") ?? "",
                Data = e.Clone()
            };
            if (node.Op.Length == 0)
                throw new InvalidOperationException("카드 효과 항목에 op 가 없습니다: " + e.GetRawText());

            if (node.Op == "if")
            {
                node.Then = ParseList(e, "then");
                node.Else = ParseList(e, "else");
            }
            else if (node.Op == "choose")
            {
                node.Branches = new List<EffectBranch>();
                if (e.TryGetProperty("options", out JsonElement opts) && opts.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement o in opts.EnumerateArray())
                    {
                        var b = new EffectBranch { Label = Str(o, "label") ?? "" };
                        b.Effects.AddRange(ParseList(o, "effects"));
                        node.Branches.Add(b);
                    }
                }
            }
            return node;
        }

        private static string Str(JsonElement e, string name)
        {
            if (e.ValueKind != JsonValueKind.Object) return null;
            if (!e.TryGetProperty(name, out JsonElement v)) return null;
            return v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        }
    }
}
