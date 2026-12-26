using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Mobile.Bridge
{
    /// <summary>
    /// 엔진 상태를 모바일 화면(JS)이 바로 그릴 수 있는 한 덩어리 JSON 으로 만든다.
    ///
    /// 시안(가로 시안.html)의 카드 표현(이름·부제·종류·문구·수치·아이콘·색·소진)을 그대로 따르되,
    /// 값은 전부 <see cref="Game"/> 의 실제 상태에서 읽는다. 화면 쪽은 이 JSON 만 알면 되고
    /// 엔진 타입을 몰라도 된다(브릿지 경계를 여기서 자른다).
    /// </summary>
    public static class BoardSnapshot
    {
        // ─────────────────────────────────────────── 카드 하나

        /// <summary>카드 한 장 → 화면용 JSON. role 은 hand / play / ally / upgrade / support / minion / scheme / main / villain / attachment / victory / deck / missionAlly / missionMinion.</summary>
        public static JsonObject Card(Card c, Game g, string role, string noteOverride = null)
        {
            if (c == null) return null;
            CardDef d = c.Def;
            JsonObject o = new JsonObject();
            o["uid"] = c.Uid;
            o["code"] = d != null ? d.Code : "";
            o["name"] = d != null ? d.Ko : "";
            o["en"] = d != null ? d.En : "";
            o["sub"] = SubOf(d);
            o["type"] = d != null ? d.TypeName : "";
            o["kind"] = d != null ? d.Kind.ToString() : "";
            o["faction"] = d != null ? d.FactionName : "";
            o["set"] = d != null ? d.Set : "";
            o["text"] = d != null ? (d.Text ?? "") : "";
            o["boostText"] = d != null ? (d.BoostText ?? "") : "";
            o["flavor"] = d != null ? (d.Flavor ?? "") : "";
            o["traits"] = TraitsKo(c, g);
            // 인쇄 공격/암약 보너스(장착 카드 왼쪽 아래 +1 아이콘) — 본문에 안 적혀
            // 있어 상세 맨 아래에 크게 표시한다(2026-12-18). 캐릭터의 공격/암약
            // 수치와 섞이지 않게 장착 카드만, 부호 그대로(음수도 있다).
            o["atkBonus"] = AtkBonusOf(d);
            o["schBonus"] = SchBonusOf(d);
            o["icon"] = IconOf(d);
            o["color"] = ColorOf(d);
            o["role"] = role;

            o["cost"] = d != null ? d.Cost : -1;
            o["atk"] = AtkOf(c, g);
            o["thw"] = ThwOf(c, g);
            o["def"] = d != null ? d.Def : 0;
            o["sch"] = SchOf(c, g);
            o["maxHp"] = c.MaxHp;
            o["hp"] = c.MaxHp - c.Damage;
            o["infiniteHp"] = c.NoHitPoints;   // 구간15 — 컬렉터 B면 ∞ 표시
            o["damage"] = c.Damage;
            o["threat"] = c.Threat;
            // 구간65 P5 — 인당 시작 위협 부가 음모는 분모도 인원수를 곱한 총량.
            o["threatMax"] = d != null && g != null &&
                             (d.Kind == CardType.SideScheme || d.Kind == CardType.PlayerSideScheme)
                ? g.SideSchemeBaseThreat(c)
                : d != null ? d.BaseThreat : 0;
            o["counters"] = c.Counters + c.BombCounters;   // 구간31 A5 — 폭탄 카운터도 표시 합산
            o["counterName"] = d != null ? (d.CounterName ?? "") : "";
            o["exhausted"] = c.Exhausted;
            o["ready"] = !c.Exhausted;
            o["faceDown"] = c.FaceDown;
            o["stunned"] = c.Stunned;
            o["confused"] = c.Confused;
            o["tough"] = c.Tough;
            o["pendingStun"] = c.PendingStun;
            o["pendingConfuse"] = c.PendingConfuse;
            // 경호는 인쇄 키워드만이 아니라 동적 부여(방어 프로그래밍 장착·환경·음모 등)와
            // 상실(사냥당함)까지 엔진 단일 판정으로 보낸다(PC판 경호 마크와 동일, 2026-12-18).
            // 플레이 영역 밖 카드(버린 더미 등)는 인쇄 경호만 본다.
            // 구간45 — 임무 지역 하수인은 경호가 작동하지 않으므로 인쇄 경호도 보내지 않는다.
            o["guard"] = role == "missionMinion" ? false
                : g != null && g.Minions.Contains(c)
                    ? g.MinionHasGuard(c)
                    : d != null && d.Guard;
            o["patrol"] = d != null && d.PatrolKeyword;
            o["unique"] = d != null && d.Unique;
            // v3 — 카드에 인쇄된 심볼(위기·가속·증폭·수렁). 화면은 ui/symbols/*.png 를 얹는다.
            o["crisis"] = d != null && d.Crisis;
            // 결정8 — 캉 2B(11008)의 가속 표시는 인쇄 아이콘이 아니라 카드 위에
            // 모인 가속 토큰 수다(다른 음모로 갈 토큰이 강제 난입으로 이곳에 온다).
            o["accel"] = d != null && d.Code == "11008" && g != null && g.Kang2BInPlay
                ? g.Kang2BAccel
                : (d != null ? d.Accel : 0) + (g != null && g.IsTowerDefense ? g.TdAccelOf(c) : 0);
            // 타워 디펜스 — 이 음모에 놓인 가속 토큰 수(인쇄 아이콘과 별도).
            o["accelTokens"] = g != null && g.IsTowerDefense ? g.TdAccelOf(c) : 0;
            o["hazard"] = d != null ? d.Hazard : 0;
            o["amplify"] = d != null ? d.Amplify : 0;
            o["revealed"] = !c.FaceDown;
            // 보드 카드 클릭 행동(2026-12-18) — 빌런 장착물 히어로 행동 해제,
            // GMW 음모·환경의 첫 번째 플레이어 행동(밀라노) 등. 전에는 플레이어
            // 카드(동료·업그레이드·서포트)에만 activatable을 실어, 장착·음모 카드는
            // 눌러도 확대 창만 열리고 행동을 쓸 방법이 없었다. 상세는 롱프레스.
            if (role == "attachment" || role == "main" || role == "scheme" ||
                role == "env" || role == "minion" || role == "villain" || role == "special")
            {
                bool playerPhase = g != null && !g.GameEnded &&
                    g.Phase == MarvelChampionsPC.Engine.Phase.Player;
                o["activatable"] = playerPhase && ActivatableOf(g, c);
                o["blockReason"] = SafeAbilityBlock(g, c);
            }
            // 카드 밑에 쌓인/붙은 카드 보기(2026-12-18) — 뒷면으로 끼운 카드,
            // 따로 둠(SetAside)으로 붙인 카드(브루노 카렐리), 장착이 아닌
            // 종류가 음모 아래 놓인 경우(포로 동료 등)를 tucked로 표시한다.
            o["tucked"] = c.Host != null && (c.FaceDown || c.Zone == Zone.SetAside ||
                (d != null && d.Kind != CardType.Attachment && d.Kind != CardType.Upgrade));
            o["attachments"] = AttachmentsOf(c, g);
            o["note"] = noteOverride ?? NoteOf(c, d);

            JsonArray stats = new JsonArray();
            foreach (string s in StatsOf(c, g, role)) stats.Add(s);
            o["stats"] = stats;
            // 양면 아이덴티티 상세(2026-12-17) — PC판 CardHover 처럼 현재 폼을
            // 먼저(밝게), 반대 폼을 뒤에(흐리게) 보여 주기 위한 양면 정보.
            JsonArray forms = IdentityForms(c, d);
            if (forms != null) o["forms"] = forms;
            return o;
        }

        /// <summary>장착 카드 인쇄 공격 보너스(+1 아이콘). 그 외 종류는 0.</summary>
        public static int AtkBonusOf(CardDef d)
        {
            return d != null && d.Kind == CardType.Attachment ? d.Atk : 0;
        }

        /// <summary>장착 카드 인쇄 암약 보너스(+1 아이콘). 그 외 종류는 0.</summary>
        public static int SchBonusOf(CardDef d)
        {
            return d != null && d.Kind == CardType.Attachment ? d.Sch : 0;
        }

        /// <summary>상세 표시용 한국어 특성 — 인쇄 특성 + 부여된 특성(2026-12-18).</summary>
        public static string TraitsKo(CardDef d)
        {
            if (d == null) return "";
            var list = new List<string>();
            foreach (string t in Game.TraitList(d.Traits))
            {
                string ko = Game.TraitNameKo(t);
                if (!string.IsNullOrEmpty(ko) && !list.Contains(ko)) list.Add(ko);
            }
            return string.Join(" · ", list);
        }

        public static string TraitsKo(Card c, Game g)
        {
            if (c == null || c.Def == null) return "";
            if (g == null) return TraitsKo(c.Def);
            var list = new List<string>();
            foreach (string t in g.GetTraits(c))
            {
                string ko = Game.TraitNameKo(t);
                if (!string.IsNullOrEmpty(ko) && !list.Contains(ko)) list.Add(ko);
            }
            return string.Join(" · ", list);
        }

        /// <summary>
        /// 아이덴티티 카드의 일상·히어로 두 면 — 현재 폼이 첫 번째다.
        /// 짝짓기는 PC판 CardHover 와 동일(다면 영웅은 지금 보고 있는 면 기준).
        /// </summary>
        private static JsonArray IdentityForms(Card c, CardDef d)
        {
            if (c == null || d == null) return null;
            if (d.Kind != CardType.Hero && d.Kind != CardType.AlterEgo) return null;
            // 구간41 — 엔젤 3면(엔젤·아크엔젤·일상): 현재 면 먼저, 나머지 두 면 뒤에.
            if (d.Code == "42001a" || d.Code == "42001b" || d.Code == "42001c")
            {
                string currentCode = c.Owner != null && c.Owner.Form == Form.AlterEgo ? "42001b"
                    : c.Owner != null && c.Owner.HeroDef != null ? c.Owner.HeroDef.Code : d.Code;
                var secs = new List<JsonObject>();
                foreach (var (code, form, label) in new[]
                {
                    ("42001a", "hero", "엔젤"), ("42001c", "hero", "아크엔젤"), ("42001b", "alter", "일상")
                })
                {
                    CardDef fd = null;
                    try { fd = CardDatabase.Get(code); } catch { }
                    if (fd == null) continue;
                    secs.Add(new JsonObject
                    {
                        ["form"] = form,
                        ["label"] = label,
                        ["code"] = fd.Code,
                        ["name"] = fd.Ko ?? "",
                        ["stats"] = form == "hero"
                            ? $"공격 {fd.Atk} · 저지 {fd.Thw} · 방어 {fd.Def} · 손패 {fd.Hand}"
                            : $"회복 {fd.Rec} · 손패 {fd.Hand}",
                        ["text"] = fd.Text ?? "",
                        ["traits"] = TraitsKo(fd),
                        ["current"] = fd.Code == currentCode
                    });
                }
                if (secs.Count == 3)
                {
                    JsonArray arr = new JsonArray();
                    foreach (JsonObject sec in secs.OrderByDescending(x => (bool)x["current"])) arr.Add(sec);
                    return arr;
                }
            }
            HeroDeckInfo self = null;
            try { self = CardDatabase.HeroDeckOfCard(d.Code); } catch { }
            if (self == null) return null;
            string heroCode = self.Hero, alterCode = self.Alter;
            if (d.Kind == CardType.Hero)
            {
                heroCode = d.Code;
                if (d.Code.Length == 6)
                {
                    string pair = d.Code.Substring(0, 5) + "b";
                    if (CardDatabase.All.ContainsKey(pair)) alterCode = pair;
                }
            }
            else if (d.Code.Length == 6 && d.Code.EndsWith("b", StringComparison.Ordinal))
            {
                string pair = d.Code.Substring(0, 5) + "a";
                if (CardDatabase.All.ContainsKey(pair)) { heroCode = pair; alterCode = d.Code; }
            }
            CardDef hd = null, ad = null;
            try { hd = CardDatabase.Get(heroCode); } catch { }
            try { ad = CardDatabase.Get(alterCode); } catch { }
            if (hd == null || ad == null) return null;
            // 현재 폼: 소유 플레이어의 폼이 있으면 그걸, 없으면 지금 면(Def) 종류로 본다.
            bool heroNow = c.Owner != null ? c.Owner.Form == Form.Hero : d.Kind == CardType.Hero;
            JsonObject heroSec = new JsonObject
            {
                ["form"] = "hero",
                ["label"] = "히어로",
                ["code"] = hd.Code,
                ["name"] = hd.Ko ?? "",
                ["stats"] = $"공격 {hd.Atk} · 저지 {hd.Thw} · 방어 {hd.Def} · 손패 {hd.Hand}",
                ["text"] = hd.Text ?? "",
                ["traits"] = TraitsKo(hd),
                ["current"] = heroNow
            };
            JsonObject alterSec = new JsonObject
            {
                ["form"] = "alter",
                ["label"] = "일상",
                ["code"] = ad.Code,
                ["name"] = ad.Ko ?? "",
                ["stats"] = $"회복 {ad.Rec} · 손패 {ad.Hand}",
                ["text"] = ad.Text ?? "",
                ["traits"] = TraitsKo(ad),
                ["current"] = !heroNow
            };
            JsonArray a = new JsonArray();
            if (heroNow) { a.Add(heroSec); a.Add(alterSec); }
            else { a.Add(alterSec); a.Add(heroSec); }
            return a;
        }

        /// <summary>
        /// 붙은 카드 목록. 실크·에코처럼 아이덴티티 아래 끼운 카드를 별도
        /// 목록(W96TuckedOf·W111EchoTucked)에 보관하는 경우도 합쳐 보낸다.
        /// </summary>
        private static JsonArray AttachmentsOf(Card c, Game g)
        {
            var list = new List<Card>();
            if (c.Attachments != null) list.AddRange(c.Attachments);
            if (g != null && c.Owner != null &&
                (c.Def != null && (c.Def.Kind == CardType.Hero || c.Def.Kind == CardType.AlterEgo)))
            {
                foreach (Card t in g.W96TuckedOf(c.Owner))
                    if (t != null && !list.Contains(t)) list.Add(t);
                foreach (Card t in g.W111EchoTucked(c.Owner))
                    if (t != null && t.Host == c && !list.Contains(t)) list.Add(t);
            }
            JsonArray a = CardList(list, g, "attachment");
            // 별도 목록 카드는 Host가 비어 있을 수 있어 tucked를 강제한다.
            for (int i = 0; i < list.Count && i < a.Count; i++)
                if (c.Attachments == null || !c.Attachments.Contains(list[i]))
                    ((JsonObject)a[i])["tucked"] = true;
            return a;
        }

        private static JsonArray CardList(List<Card> list, Game g, string role)
        {
            JsonArray a = new JsonArray();
            if (list == null) return a;
            for (int i = 0; i < list.Count; i++)
            {
                JsonObject o = Card(list[i], g, role);
                if (o != null) a.Add(o);
            }
            return a;
        }

        public static string SubOf(CardDef d)
        {
            if (d == null) return "";
            if (!string.IsNullOrEmpty(d.Subname)) return Game.SubnameKo(d.Subname);
            if (!string.IsNullOrEmpty(d.Stage)) return d.Stage;
            return d.TypeName;
        }

        /// <summary>표시용 한 줄 설명 — 시안의 카드 메모(카운터·소진) 자리에 들어간다.</summary>
        private static string NoteOf(Card c, CardDef d)
        {
            if (c == null) return "";
            if (c.FaceDown) return "뒷면";
            if (c.BombCounters > 0) return "폭탄 카운터 " + c.BombCounters;   // 구간31 A5
            if (c.Counters > 0 && d != null && !string.IsNullOrEmpty(d.CounterName)) return d.CounterName + " " + c.Counters;
            if (c.Counters > 0) return "카운터 " + c.Counters;
            if (c.Exhausted) return "소진됨";
            return "준비됨";
        }

        /// <summary>수치 묶음(시안 카드 하단과 상세 창에 쓴다).</summary>
        private static List<string> StatsOf(Card c, Game g, string role)
        {
            List<string> s = new List<string>();
            CardDef d = c.Def;
            if (d == null) return s;
            switch (d.Kind)
            {
                case CardType.Villain:
                    s.Add("음모 " + Val(g != null ? g.VillainScheme : d.Sch));
                    s.Add("공격 " + Val(g != null ? g.VillainAtk : d.Atk));
                    s.Add(c.NoHitPoints ? "체력 ∞" : "체력 " + (c.MaxHp - c.Damage) + " / " + c.MaxHp);
                    break;
                case CardType.Minion:
                    s.Add("음모 " + Val(d.Sch));
                    s.Add("공격 " + Val(AtkOf(c, g)));
                    s.Add("체력 " + (c.MaxHp - c.Damage) + " / " + c.MaxHp);
                    break;
                case CardType.Ally:
                    s.Add("저지 " + Val(ThwOf(c, g)));
                    s.Add("공격 " + Val(AtkOf(c, g)));
                    s.Add("체력 " + (c.MaxHp - c.Damage) + " / " + c.MaxHp);
                    if (d.AtkConseq > 0) s.Add("결과 피해 " + d.AtkConseq);
                    break;
                case CardType.Hero:
                    s.Add("저지 " + Val(ThwOf(c, g)));
                    s.Add("공격 " + Val(AtkOf(c, g)));
                    s.Add("방어 " + Val(d.Def));
                    s.Add("체력 " + (c.MaxHp - c.Damage) + " / " + c.MaxHp);
                    break;
                case CardType.AlterEgo:
                    s.Add("회복 " + Val(d.Rec));
                    s.Add("손패 " + Val(d.Hand));
                    s.Add("체력 " + (c.MaxHp - c.Damage) + " / " + c.MaxHp);
                    break;
                case CardType.MainScheme:
                    // 결정8 — 2B는 시작/목표 위협이 "—"라 분모 없이 위협·가속만 보인다.
                    if (d.Code == "11008" && g != null && g.Kang2BInPlay)
                    {
                        s.Add("위협 " + c.Threat);
                        s.Add("가속 " + g.Kang2BAccel);
                    }
                    else
                    {
                        s.Add("위협 " + c.Threat + " / " + (g != null ? g.MainSchemeMax : d.BaseThreat));
                        int accelTokens = g != null && g.IsTowerDefense ? g.TdAccelOf(c)
                            : g != null ? g.MainAccel : 0;
                        if (accelTokens > 0) s.Add("가속 " + accelTokens);
                    }
                    break;
                case CardType.SideScheme:
                case CardType.PlayerSideScheme:
                    s.Add("위협 " + c.Threat);
                    break;
                default:
                    if (c.Counters > 0) s.Add((string.IsNullOrEmpty(d.CounterName) ? "카운터" : d.CounterName) + " " + c.Counters + (d.DefaultCounters > 0 ? " / " + d.DefaultCounters : ""));
                    break;
            }
            if (c.BombCounters > 0) s.Add("폭탄 카운터 " + c.BombCounters);   // 구간31 A5
            if (c.Tough) s.Add("강인함");
            if (c.Stunned) s.Add("기절");
            if (c.Confused) s.Add("혼란");
            return s;
        }

        private static string Val(int v) { return v.ToString(); }

        private static int AtkOf(Card c, Game g)
        {
            if (c == null || c.Def == null) return 0;
            if (c.Def.Kind == CardType.Villain && g != null)
            {
                try { return Math.Max(0, g.VillainAtk); } catch { }
            }
            if (c.Def.Kind == CardType.Ally && g != null)
            {
                try { return Math.Max(0, g.AllyAtk(c)); } catch { }
            }
            // 구간31 A3·A4 — 하수인도 엔진 MinionAtk(안뜰·미스티크 등)로 표시한다.
            if (c.Def.Kind == CardType.Minion && g != null)
            {
                try { return Math.Max(0, g.MinionAtk(c) + c.TempAtk); } catch { }
            }
            return Math.Max(0, c.Def.Atk + c.TempAtk);
        }

        /// <summary>암약 수치 — 빌런·하수인 모두 보정이 반영된 실시간 값(구간64 E5 퍼플 맨 ★암약).</summary>
        private static int SchOf(Card c, Game g)
        {
            if (c == null || c.Def == null) return 0;
            if (c.Def.Kind == CardType.Villain && g != null)
            {
                try { return Math.Max(0, g.VillainScheme); } catch { }
            }
            if (c.Def.Kind == CardType.Minion && g != null)
            {
                try { return Math.Max(0, g.EnemySchemeValue(c)); } catch { }
            }
            return Math.Max(0, c.Def.Sch);
        }

        private static int ThwOf(Card c, Game g)
        {
            if (c == null || c.Def == null) return 0;
            if (c.Def.Kind == CardType.Ally && g != null)
            {
                try { return Math.Max(0, g.AllyThw(c)); } catch { }
            }
            return Math.Max(0, c.Def.Thw + c.TempThw);
        }

        /// <summary>시안의 아이콘 이름(SVG 심볼 id).</summary>
        public static string IconOf(CardDef d)
        {
            if (d == null) return "i-cards";
            switch (d.Kind)
            {
                case CardType.Villain: return "i-skull";
                case CardType.Minion: return "i-skull";
                case CardType.Ally: return "i-person";
                case CardType.Hero: return d.Code != null && d.Code.StartsWith("01001") ? "i-spider" : "i-bolt";
                case CardType.AlterEgo: return "i-person";
                case CardType.MainScheme:
                case CardType.SideScheme:
                case CardType.PlayerSideScheme: return "i-target";
                case CardType.Upgrade: return "i-gear";
                case CardType.Support: return "i-home";
                case CardType.Attachment: return "i-shield";
                case CardType.Event: return "i-fist";
                case CardType.Resource: return "i-bolt";
                case CardType.Treachery: return "i-eye";
                default: return "i-cards";
            }
        }

        /// <summary>시안의 카드 아트 색(2D 플랫 톤). PC판 테마 색을 기본으로 쓴다.</summary>
        public static string ColorOf(CardDef d)
        {
            if (d == null) return "linear-gradient(150deg,#2C3242,#171A23)";
            switch (d.Kind)
            {
                case CardType.Villain: return "linear-gradient(150deg,#6b5b95,#33294f)";
                case CardType.Minion: return "linear-gradient(150deg,#6b4fa1,#38255e)";
                case CardType.Ally: return "linear-gradient(150deg,#2b6cb0,#1a365d)";
                case CardType.Hero: return "linear-gradient(150deg,#E2545C,#7c1622)";
                case CardType.AlterEgo: return "linear-gradient(150deg,#4EA3F2,#173a7c)";
                case CardType.MainScheme: return "linear-gradient(150deg,#9b2226,#4a0e10)";
                case CardType.SideScheme:
                case CardType.PlayerSideScheme: return "linear-gradient(150deg,#b45309,#5c2b05)";
                case CardType.Attachment: return "linear-gradient(150deg,#4a4266,#262038)";
                default: return "linear-gradient(150deg," + FactionColor(d.Faction) + ",#171A23)";
            }
        }

        private static string FactionColor(Faction f)
        {
            switch (f)
            {
                case Faction.Hero: return "#E2545C";
                case Faction.Justice: return "#E9C349";
                case Faction.Aggression: return "#E2545C";
                case Faction.Leadership: return "#4EA3F2";
                case Faction.Protection: return "#57BE8C";
                case Faction.Basic: return "#98A0B3";
                default: return "#2C3242";
            }
        }

        // ─────────────────────────────────────────── 보드 전체

        /// <summary>게임 상태 한 판 전체 → 화면용 JSON.</summary>
        public static JsonObject Build(Game g, int pendingId, bool mulliganOpen)
        {
            JsonObject o = new JsonObject();
            o["t"] = "snapshot";
            if (g == null)
            {
                o["loaded"] = false;
                return o;
            }
            o["loaded"] = true;
            o["round"] = g.Round;
            o["phase"] = g.Phase.ToString();
            o["stage"] = g.StageLabel ?? "";
            o["mulligan"] = mulliganOpen;
            o["pendingId"] = pendingId;
            o["gameOver"] = g.GameEnded;
            o["win"] = g.PlayerWon;
            o["endReason"] = g.EndReason ?? "";
            VictoryReport rep = g.PlayerWon ? g.LastVictory : null;
            o["unlockScenario"] = rep != null && rep.HasUnlock;
            o["unlockHero"] = rep != null && (rep.UnlockedHeroes.Count > 0 || rep.HeroChoicePending);
            o["activePlayer"] = g.ActiveIndex;
            o["playerCount"] = g.PlayerCount;
            o["scenario"] = g.Scenario != null ? g.Scenario.Ko : "";
            o["scenarioKey"] = g.Setup != null ? g.Setup.ScenarioKey : "";
            o["difficulty"] = DifficultyRules.Key(g.Setup != null ? g.Setup.Difficulty : Difficulty.Normal);

            PlayerState p = g.Players != null && g.Players.Count > 0 ? g.Players[Math.Max(0, Math.Min(g.ActiveIndex, g.Players.Count - 1))] : null;

            // 빌런
            JsonObject villain = null;
            if (g.Villain != null) villain = Card(g.Villain, g, "villain");
            o["villain"] = villain;

            // 메인 음모
            JsonObject main = null;
            if (g.MainScheme != null)
            {
                main = Card(g.MainScheme, g, "main");
            }
            o["mainScheme"] = main;
            o["mainThreat"] = g.Threat;
            o["mainMax"] = g.MainSchemeMax;
            o["mainAccel"] = g.IsTowerDefense ? g.TdAccelOf(g.MainScheme) : g.MainAccel;
            // 타워 디펜스 음모별 가속 토큰 [1B, 2B].
            o["tdAccel"] = new JsonArray(g.TdAccel[0], g.TdAccel[1]);

            // v6 — 뒷면 조우 카드(활성 플레이어 앞, PC판 MainWindow 메인 음모 아래 선반과 같은 원본)와
            // 다중 빌런(렉킹 크루·타워 디펜스·시니스터 식스·네 기사). 기존 단일 villain/mainScheme 필드는 그대로 둔다.
            o["facedownEncounters"] = FacedownEncountersOf(g, p);
            o["multiVillain"] = MultiVillainOf(g);

            // 조우 영역
            o["minions"] = CardList(g.Minions, g, "minion");
            // 구간45 8절 — 캠페인 임무 지역 동료·감독관·아포칼립스의 요원.
            // Play/Minions 밖의 별도 목록이라 전에는 스냅샷에 없어 화면에 안 보였다.
            // role을 ally/minion과 나눠 탭 조준·공격 대상 판정에 섞이지 않게 한다.
            o["missionAllies"] = CardList(g.W83MissionAllies, g, "missionAlly");
            o["missionMinions"] = CardList(g.W83MissionMinions, g, "missionMinion");
            // 구간11 근사6 — 음모 목록에 든 자기 시간대 3B는 메인 음모와 같은 카드라 빼고,
            // 다른 시간대 3B는 부가 음모 칸에 보인다.
            // 결정8 — 캉 2B(중앙 영역 메인 음모)도 메인 음모 옆 음모 더미 맨 앞에
            // 실물 카드로 보인다(위협 숫자 + 가속 아이콘). 엔진 SideSchemes에는 없다.
            var sideList = g.SideSchemes.Where(s => s != g.MainScheme).ToList();
            Card kang2b = g.Kang2BCardInPlay();
            if (kang2b != null && !sideList.Contains(kang2b)) sideList.Insert(0, kang2b);
            o["sideSchemes"] = CardList(sideList, g, "scheme");
            o["kang2bAccel"] = g.Kang2BInPlay ? g.Kang2BAccel : 0;
            // 구간11 근사5 — 게임에서 제거 영역 장수(확인 버튼 없음).
            o["removedCount"] = g.RemovedFromGame != null ? g.RemovedFromGame.Count : 0;
            var envList = new List<Card>();
            // UI 버튼 전수 점검(2026-12-26) — 환경 카드는 공개된 플레이어 영역에 들어가므로
            // 활성 플레이어 영역(g.Play)만 보면 2인 게임에서 상대 턴에 사라진다. 전 영역에서 모은다.
            foreach (Card c in g.AllPlay)
                if (c != null && c.Def != null && c.Def.Kind == CardType.Environment && !envList.Contains(c))
                    envList.Add(c);
            o["environments"] = CardList(envList, g, "env");
            var spList = new List<Card>();
            if (g.InvocationTop != null) spList.Add(g.InvocationTop);
            if (g.OutOfDeckPlayerCards != null)
                foreach (Card c in g.OutOfDeckPlayerCards)
                    if (c != null) spList.Add(c);
            o["specialCards"] = CardList(spList, g, "special");
            o["invocationCount"] = p != null && p.InvocationDeck != null ? p.InvocationDeck.Count : 0;
            o["encounterCount"] = g.EncounterDeck != null ? g.EncounterDeck.Count : 0;
            // 구간28 근사5 — 구역 스캔(29008): 이번 라운드 조우 덱 맨 위를 모바일에서도 볼 수 있게.
            // 구간52 A1 — 팔콘(53001a) 앞면 공개도 같은 맨 위 카드 표시를 쓴다.
            bool sectorScan = (g.Players != null && g.Players.Any(pl => pl != null && pl.SectorScanThisRound))
                              || g.W97EncounterTopFaceUp();
            o["sectorScanTop"] = sectorScan && g.EncounterDeck != null && g.EncounterDeck.Count > 0
                ? CardList(new List<Card> { g.EncounterDeck[0] }, g, "sector") : new JsonArray();
            o["encounterDiscard"] = g.EncounterDiscard != null ? g.EncounterDiscard.Count : 0;
            // 버린 조우 카드 목록(공개 정보) — 조우 칩을 누르면 버린 더미처럼 나열한다.
            o["encounterDiscardCards"] = CardList(g.EncounterDiscard, g, "encdiscard");
            o["victory"] = CardList(g.VictoryDisplay, g, "victory");
            o["victoryCount"] = g.VictoryDisplay != null ? g.VictoryDisplay.Count : 0;
            // 컬렉터 수집품 — 전에는 스냅샷에 없어 화면에서 볼 방법이 없었다.
            o["collection"] = CardList(g.Collection, g, "collection");
            o["collectionCount"] = g.Collection != null ? g.Collection.Count : 0;

            // 플레이어 영역
            JsonObject hero = null;
            JsonArray hand = new JsonArray();
            JsonArray allies = new JsonArray();
            JsonArray upgrades = new JsonArray();
            JsonArray supports = new JsonArray();
            JsonArray events = new JsonArray();
            int deckCount = 0, discardCount = 0;
            string heroName = "", alterName = "";
            bool heroForm = true, exhausted = false;
            int heroThw = 0, heroAtk = 0, heroDef = 0, heroRec = 0, handSize = 0;
            if (p != null)
            {
                hero = p.Identity != null ? Card(p.Identity, g, "hero") : null;
                heroName = p.HeroDef != null ? p.HeroDef.Ko : "";
                alterName = p.AlterDef != null ? p.AlterDef.Ko : "";
                heroForm = p.Form == Form.Hero;
                exhausted = p.Identity != null && p.Identity.Exhausted;
                try { heroThw = p.HeroThw; } catch { }
                try { heroAtk = p.HeroAtk; } catch { }
                try { heroDef = p.HeroDef_; } catch { }
                try { heroRec = p.HeroRec; } catch { }
                try { handSize = p.MaxHandSize; } catch { }
                deckCount = p.Deck != null ? p.Deck.Count : 0;
                discardCount = p.Discard != null ? p.Discard.Count : 0;
                if (p.Hand != null)
                    foreach (Card c in p.Hand)
                    {
                        JsonObject co = Card(c, g, "hand");
                        if (co != null)
                        {
                            co["playable"] = PlayableOf(g, c);
                            co["blockReason"] = SafePlayBlock(g, c);
                            // 할인(헬리캐리어 등)·비용 증가까지 반영한 최종 비용과 지불 가능 여부.
                            // 화면이 인쇄 비용(cost)만 보고 '자원 부족'을 판단하면 할인된 카드를
                            // 잘못 막으므로, 엔진 ComputeCost/CanAfford 판정을 그대로 내려준다.
                            int eff = EffectiveCostOf(g, c, p);   // 헬리캐리어 할인은 손패 주인 기준
                            co["effectiveCost"] = eff;
                            co["costDiscount"] = c.Def != null && c.Def.Cost >= 0 && eff >= 0
                                ? c.Def.Cost - eff : 0;
                            co["availableResources"] = AvailableResourcesOf(g, c);
                            co["canAfford"] = CanAffordOf(g, c, eff);
                            hand.Add(co);
                        }
                    }
                if (p.Play != null)
                    foreach (Card c in p.Play)
                    {
                        if (c.Def == null) continue;
                        // 환경 카드는 위쪽 envShelf(environments)에만 표시한다.
                        // p.Play에도 들어 있어 여기서 거르지 않으면 else 분기로
                        // 업그레이드 더미(히어로 왼쪽)에도 중복 표시됐다(2026-12-18).
                        if (c.Def.Kind == CardType.Environment) continue;
                        string role = "upgrade";
                        if (c.Def.Kind == CardType.Ally) role = "ally";
                        else if (c.Def.Kind == CardType.Support) role = "support";
                        else if (c.Def.Kind == CardType.Event) role = "event";
                        JsonObject co = Card(c, g, role);
                        if (co == null) continue;
                        co["activatable"] = ActivatableOf(g, c);
                        co["blockReason"] = SafeAbilityBlock(g, c);
                        if (role == "ally") allies.Add(co);
                        else if (role == "support") supports.Add(co);
                        else if (role == "event") events.Add(co);
                        else upgrades.Add(co);
                    }
                // 아이덴티티(히어로)에게 장착된 업그레이드(명예 어벤져 03025 ·
                // 명예 엑스맨 33035 · 명예 가디언 22035 · 위대한 거미줄의 전사 30029 등)는
                // 장착 시 p.Play에 들어가지 않고 Identity.Attachments에만 들어가는데,
                // 화면은 히어로 장착물을 끼운 카드(tucked)만 배지로 보여줘서
                // 히어로에게 달면 카드가 사라져 보였다(2026-12-18).
                // PC판처럼 업그레이드 더미에 함께 실어 보낸다.
                // 동료에게 붙은 장착 업그레이드는 동료 장착으로 그대로 둔다.
                if (p.Identity != null && p.Identity.Attachments != null)
                    foreach (Card c in p.Identity.Attachments)
                    {
                        // UI 버튼 전수 점검(2026-12-26) — 업그레이드가 아닌 아이덴티티 장착물
                        // (유혹 25032·동력 흡수 21029·억제 목걸이 40092 같은 조우 장착물)은
                        // hero.attachments에만 실리고 화면이 그리지 않아 모바일에서 보이지도
                        // 눌리지도 않았다. 업그레이드와 같은 더미에 함께 실어 발동하게 한다.
                        if (c == null || c.Def == null) continue;
                        if (c.Def.Kind != CardType.Upgrade && c.Def.Kind != CardType.Attachment) continue;
                        if (c.FaceDown) continue;   // 뒷면으로 끼운 카드는 히어로 밑 배지로
                        if (p.Play != null && p.Play.Contains(c)) continue;   // 중복 방지
                        JsonObject co = Card(c, g, "upgrade");
                        if (co == null) continue;
                        co["activatable"] = ActivatableOf(g, c);
                        co["blockReason"] = SafeAbilityBlock(g, c);
                        upgrades.Add(co);
                    }
            }
            o["hero"] = hero;
            o["heroName"] = heroName;
            o["alterName"] = alterName;
            o["heroForm"] = heroForm;
            o["heroExhausted"] = exhausted;
            // 현재 폼에 직접 발동하는 영능(행동 능력)이 있는가 — 없으면 화면이 영능 버튼을 숨긴다.
            // heroPowerAvailable 은 '존재'만 본다.
            // powerUsed 는 이번 기간(라운드/단계)에 이미 써서 다시 못 쓰는가(2026-12-18 —
            //   사령관처럼 소진 없이 라운드 1회인 영능을 쓰고도 버튼이 밝게 남던 문제).
            // canPower 는 존재 + 플레이어 단계 + 미사용을 합친 값(화면 비활성 판정용).
            string powerName;
            bool powerExists = HeroPowerOf(p, out powerName);
            bool powerUsed = powerExists && PowerUsedOf(g, p);
            o["heroPowerAvailable"] = powerExists;
            o["heroPowerName"] = powerName;
            o["powerUsed"] = powerUsed;
            // 주의: Phase 를 맨이름으로 쓰면 iOS(Microsoft.iOS.dll)의 Apple Phase 프레임워크
            // 네임스페이스가 엔진 Phase 열거형을 가려 CS0234 로 빌드가 깨진다. 반드시 전체 이름으로 쓸 것.
            o["canPower"] = powerExists && !powerUsed
                && g.Phase == MarvelChampionsPC.Engine.Phase.Player && !g.GameEnded;
            o["flippedThisTurn"] = p != null && p.FormChangedThisRound;
            o["canFlip"] = CanFlipOf(g, p);
            o["heroStats"] = new JsonObject
            {
                ["thw"] = heroThw,
                ["atk"] = heroAtk,
                ["def"] = heroDef,
                ["rec"] = heroRec,
                ["hand"] = handSize
            };
            o["hand"] = hand;
            o["allies"] = allies;
            o["upgrades"] = upgrades;
            o["supports"] = supports;
            o["events"] = events;
            o["deckCount"] = deckCount;
            // 구간43 모바일 패리티 — 매직(45030a) 덱 맨 위 앞면 표시(PC MainWindow와 동일 조건).
            o["magikTop"] = p != null && p.Deck != null && p.Deck.Count > 0 && g.W82MagikTopFaceup(p)
                ? Card(p.Deck[0], g, "magiktop") : null;
            o["discardCount"] = discardCount;
            o["playerLabel"] = p != null ? p.Label : "";
            o["playerDefeated"] = p != null && p.Defeated;

            // 버린 더미는 누르면 목록을 본다. 내 덱은 목록을 싣지 않고 남은 장수(deckCount)만 보낸다.
            JsonArray discard = new JsonArray();
            if (p != null && p.Discard != null)
            {
                foreach (Card c in p.Discard)
                {
                    JsonObject co = Card(c, g, "discard");
                    if (co != null)
                    {
                        // PC판 버린 카드 창과 동일 — 록죠처럼 버린 더미에서 바로
                        // 플레이할 수 있는 카드는 강조하고 탭하면 플레이한다.
                        try { co["playableFromDiscard"] = g.CanPlayFromDiscard(c); }
                        catch { co["playableFromDiscard"] = false; }
                        discard.Add(co);
                    }
                }
            }
            o["discard"] = discard;
            // 인보케이션 버린 더미도 PC판처럼 버린 카드 창 아래 칸으로 붙인다.
            JsonArray invocationDiscard = new JsonArray();
            if (p != null && p.InvocationDiscard != null)
            {
                foreach (Card c in p.InvocationDiscard)
                {
                    JsonObject co = Card(c, g, "discard");
                    if (co != null) invocationDiscard.Add(co);
                }
            }
            o["invocationDiscard"] = invocationDiscard;
            o["deckCards"] = new JsonArray();   // 내 덱 목록 보기 삭제 — 항상 비어 있다

            // v3 — 듀오: 플레이어별 요약 + (멀리건 때) 두 사람의 첫 손패.
            JsonArray players = new JsonArray();
            JsonArray mulliganHands = new JsonArray();
            if (g.Players != null)
            {
                for (int i = 0; i < g.Players.Count; i++)
                {
                    PlayerState q = g.Players[i];
                    if (q == null) continue;
                    JsonObject po = new JsonObject
                    {
                        ["i"] = i,
                        ["label"] = q.Label ?? "",
                        ["heroKo"] = q.HeroDef != null ? q.HeroDef.Ko : "",
                        ["alterKo"] = q.AlterDef != null ? q.AlterDef.Ko : "",
                        ["heroForm"] = q.Form == Form.Hero,
                        ["hp"] = q.Identity != null ? q.Identity.MaxHp - q.Identity.Damage : 0,
                        ["maxHp"] = q.Identity != null ? q.Identity.MaxHp : 0,
                        ["handCount"] = q.Hand != null ? q.Hand.Count : 0,
                        ["deckCount"] = q.Deck != null ? q.Deck.Count : 0,
                        ["defeated"] = q.Defeated,
                        ["active"] = i == g.ActiveIndex
                    };
                    players.Add(po);

                    if (mulliganOpen && q.Hand != null)
                    {
                        JsonArray handCards = new JsonArray();
                        foreach (Card c in q.Hand)
                        {
                            JsonObject co = Card(c, g, "hand");
                            if (co != null) handCards.Add(co);
                        }
                        JsonObject mo = new JsonObject
                        {
                            ["i"] = i,
                            ["label"] = q.Label ?? "",
                            ["heroKo"] = q.HeroDef != null ? q.HeroDef.Ko : "",
                            ["alterKo"] = q.AlterDef != null ? q.AlterDef.Ko : "",
                            ["hand"] = handCards
                        };
                        mulliganHands.Add(mo);
                    }
                }
            }
            o["players"] = players;
            o["mulliganHands"] = mulliganHands;

            // 로그(최근 160줄 — PC판 LogShownLines와 동일).
            // 카드 참조가 있는 줄은 {t, refs:[{s,l,code,uid}]} 로 보내고, 참조된
            // 카드의 상세는 logCards 에 코드별로 한 번씩만 싣는다(2026-12-17).
            // 화면은 이름으로 찾지 않고 이 참조로만 태그한다 — 버려졌거나 격파돼
            // 판에 없는 카드도, 동명 카드도 실제 쓰인 카드 그대로 열린다.
            JsonArray log = new JsonArray();
            JsonObject logCards = new JsonObject();
            if (g.Log != null)
            {
                int from = Math.Max(0, g.Log.Count - 160);
                for (int i = from; i < g.Log.Count; i++)
                {
                    var refs = g.LogRefsAt(i);
                    if (refs.Count == 0) { log.Add(g.Log[i]); continue; }
                    JsonArray ra = new JsonArray();
                    foreach (LogCardRef r in refs)
                    {
                        ra.Add(new JsonObject
                        {
                            ["s"] = r.Start,
                            ["l"] = r.Length,
                            ["code"] = r.Code,
                            ["uid"] = r.Uid
                        });
                        if (!string.IsNullOrEmpty(r.Code) && !logCards.ContainsKey(r.Code))
                        {
                            try
                            {
                                JsonObject co = Card(new Card(CardDatabase.Get(r.Code)), g, "log");
                                if (co != null) logCards[r.Code] = co;
                            }
                            catch { }
                        }
                    }
                    log.Add(new JsonObject { ["t"] = g.Log[i], ["refs"] = ra });
                }
            }
            o["log"] = log;
            o["logCards"] = logCards;
            return o;
        }

        // ─────────────────────────────────────────── v6 뒷면 조우 · 다중 빌런

        /// <summary>
        /// 뒷면 조우 카드 — 원본은 플레이어별 <see cref="PlayerState.FacedownEncounters"/>
        /// (PC판은 활성 플레이어 것만 메인 음모 아래 선반에 뒷면으로 그린다).
        /// 뒷면이라 코드·이름은 내려주지 않는다(공개 전 정보 누출 방지). uid 로만 장수를 센다.
        /// 구조: { count, totalCount, activePlayerIndex, cards[], players[{i,label,count,cards[]}] }
        /// count/cards 는 활성 플레이어 것, players 는 전원(듀오 표시용).
        /// </summary>
        private static JsonObject FacedownEncountersOf(Game g, PlayerState active)
        {
            JsonArray players = new JsonArray();
            int total = 0;
            if (g.Players != null)
            {
                for (int i = 0; i < g.Players.Count; i++)
                {
                    PlayerState q = g.Players[i];
                    JsonArray cards = FacedownCardsOf(q, i);
                    total += cards.Count;
                    players.Add(new JsonObject
                    {
                        ["i"] = i,
                        ["label"] = q != null ? (q.Label ?? "") : "",
                        ["count"] = cards.Count,
                        ["cards"] = cards
                    });
                }
            }
            JsonArray activeCards = FacedownCardsOf(active, g.ActiveIndex);
            return new JsonObject
            {
                ["count"] = activeCards.Count,
                ["totalCount"] = total,
                ["activePlayerIndex"] = g.ActiveIndex,
                ["cards"] = activeCards,
                ["players"] = players
            };
        }

        private static JsonArray FacedownCardsOf(PlayerState p, int ownerIndex)
        {
            JsonArray a = new JsonArray();
            if (p == null || p.FacedownEncounters == null) return a;
            foreach (Card c in p.FacedownEncounters)
            {
                if (c == null) continue;
                a.Add(new JsonObject
                {
                    ["uid"] = c.Uid,
                    ["faceDown"] = true,
                    ["role"] = "facedownEncounter",
                    ["ownerIndex"] = ownerIndex,
                    ["ownerLabel"] = p.Label ?? ""
                });
            }
            return a;
        }

        /// <summary>
        /// 다중 빌런 — 렉킹 크루(<see cref="Game.IsWreckingCrew"/>)/타워 디펜스
        /// (<see cref="Game.IsTowerDefense"/>)/시니스터 식스(<see cref="Game.IsSinisterSix"/>)
        /// /네 기사(<see cref="Game.IsFourHorsemen"/>).
        /// 빌런 목록은 넷 모두 <see cref="Game.CrewVillains"/>, 활성 빌런은
        /// <see cref="Game.ActiveCrewIndex"/>/<see cref="Game.ActiveCrewVillain"/>
        /// (네 기사는 활성 카운터가 놓인 기사).
        /// 연결 음모는 같은 인덱스: 렉킹 크루는 CrewSchemes(부가 음모), 타워 디펜스는
        /// TdSchemes(메인 음모 2장), 시니스터 식스·네 기사는 빌런별 음모가 없어 null.
        /// 구조: { enabled, mode, isWreckingCrew, isTowerDefense, isSinisterSix, isFourHorsemen,
        ///         activeIndex(-1=없음), activeUid(null=없음), villains[] }
        /// villains[i] 는 Card(role="villain") 전체 + index/active/portraitCode(=code)/
        /// boost/boostText/facedownBoostCount/facedownBoosts[]/scheme(Card 또는 null).
        /// scheme 은 Card 전체 + index/villainIndex/villainUid/baseThreat/mainAccel,
        /// threat/threatMax 는 PC판 위협바 분모로 덮는다(크루 10, 타워 TdSchemeCap).
        /// </summary>
        private static JsonObject MultiVillainOf(Game g)
        {
            bool wrecking = SafeFlag(() => g.IsWreckingCrew);
            bool tower = SafeFlag(() => g.IsTowerDefense);
            bool sinister = SafeFlag(() => g.IsSinisterSix);
            bool horsemen = SafeFlag(() => g.IsFourHorsemen);
            bool enabled = wrecking || tower || sinister || horsemen;
            string mode = wrecking ? "wreckingCrew" : tower ? "towerDefense" : sinister ? "sinisterSix"
                : horsemen ? "fourHorsemen" : "";

            JsonArray villains = new JsonArray();
            int activeIndex = -1;
            JsonObject o = new JsonObject
            {
                ["enabled"] = enabled,
                ["mode"] = mode,
                ["isWreckingCrew"] = wrecking,
                ["isTowerDefense"] = tower,
                ["isSinisterSix"] = sinister,
                ["isFourHorsemen"] = horsemen
            };
            if (enabled && g.CrewVillains != null)
            {
                Card activeVillain = null;
                try { activeVillain = g.ActiveCrewVillain; } catch { }
                for (int i = 0; i < g.CrewVillains.Count; i++)
                {
                    Card v = g.CrewVillains[i];
                    if (v == null) continue;
                    bool isActive = activeVillain != null ? v == activeVillain : i == g.ActiveCrewIndex;
                    if (isActive) activeIndex = i;
                    JsonObject vo = Card(v, g, "villain");
                    if (vo == null) continue;
                    // Card() 의 atk/sch/stats 는 활성 빌런(g.Villain) 기준이라 빌런별로 다시 계산한다.
                    int atk = CrewAtkOf(g, v, sinister);
                    int sch = CrewSchOf(g, v, sinister);
                    vo["atk"] = atk;
                    vo["sch"] = sch;
                    vo["stats"] = VillainStatsOf(v, atk, sch);
                    vo["index"] = i;
                    vo["active"] = isActive;
                    vo["portraitCode"] = v.Def != null ? v.Def.Code : "";
                    vo["boost"] = v.Def != null ? v.Def.Boost : 0;
                    vo["boostText"] = v.Def != null ? (v.Def.BoostText ?? "") : "";
                    JsonArray boosts = new JsonArray();
                    if (v.FacedownBoosts != null)
                        foreach (Card b in v.FacedownBoosts)
                        {
                            if (b == null) continue;
                            boosts.Add(new JsonObject
                            {
                                ["uid"] = b.Uid,
                                ["faceDown"] = true,
                                ["role"] = "facedownBoost"
                            });
                        }
                    vo["facedownBoostCount"] = boosts.Count;
                    vo["facedownBoosts"] = boosts;
                    vo["scheme"] = CrewSchemeOf(g, v, i, wrecking, tower);
                    // 익스트림 — A 아래 B가 있으면 배지 표시용 코드.
                    Card underB = g.CrewUnderVillains != null && i < g.CrewUnderVillains.Count
                        ? g.CrewUnderVillains[i] : null;
                    vo["underCode"] = underB != null && underB.Def != null ? underB.Def.Code : "";
                    villains.Add(vo);
                }
            }
            o["activeIndex"] = activeIndex;
            o["activeUid"] = activeIndex >= 0 && g.CrewVillains != null && activeIndex < g.CrewVillains.Count
                && g.CrewVillains[activeIndex] != null
                ? JsonValue.Create(g.CrewVillains[activeIndex].Uid) : null;
            o["villains"] = villains;
            return o;
        }

        private static bool SafeFlag(Func<bool> f)
        {
            try { return f(); } catch { return false; }
        }

        /// <summary>빌런별 연결 음모(같은 인덱스). 시니스터 식스·네 기사는 null.</summary>
        private static JsonObject CrewSchemeOf(Game g, Card villain, int index, bool wrecking, bool tower)
        {
            Card scheme = null;
            if (tower && g.TdSchemes != null && index < g.TdSchemes.Count) scheme = g.TdSchemes[index];
            else if (wrecking && g.CrewSchemes != null && index < g.CrewSchemes.Count) scheme = g.CrewSchemes[index];
            if (scheme == null) return null;
            JsonObject so = Card(scheme, g, tower ? "main" : "scheme");
            if (so == null) return null;
            // PC판 위협바와 같은 값: 타워 1번째 음모 위협은 g.Threat, 분모는 TdSchemeCap.
            // 크루 부가 음모 분모는 강타자 임계치(CrewHardHitterThreshold=10).
            int threat = tower && index == 0 ? g.Threat : scheme.Threat;
            int threatMax = tower ? SafeInt(() => g.TdSchemeCap) : Game.CrewHardHitterThreshold;
            so["threat"] = threat;
            so["threatMax"] = threatMax;
            so["baseThreat"] = scheme.Def != null ? scheme.Def.BaseThreat : 0;
            so["mainAccel"] = tower ? g.TdAccelOf(scheme) : 0;
            so["accelTokens"] = tower ? g.TdAccelOf(scheme) : 0;
            so["index"] = index;
            so["villainIndex"] = index;
            so["villainUid"] = villain != null ? villain.Uid : -1;
            JsonArray stats = new JsonArray();
            stats.Add("위협 " + threat + " / " + threatMax);
            if (tower && g.TdAccelOf(scheme) > 0) stats.Add("가속 " + g.TdAccelOf(scheme));
            so["stats"] = stats;
            return so;
        }

        private static int SafeInt(Func<int> f)
        {
            try { return f(); } catch { return 0; }
        }

        /// <summary>
        /// 빌런 한 명의 공격. 지금 g.Villain 인 빌런은 엔진 실시간 값(VillainAtk, 각종 보정 포함),
        /// 시니스터 식스의 나머지는 엔진 VillainAtkOfSm, 그 외는 인쇄값+임시 보정+장착 보정.
        /// </summary>
        private static int CrewAtkOf(Game g, Card v, bool sinister)
        {
            if (v == null || v.Def == null) return 0;
            try
            {
                if (v == g.Villain) return Math.Max(0, g.VillainAtk);
                if (sinister) return Math.Max(0, g.VillainAtkOfSm(v));
            }
            catch { }
            int atk = v.Def.Atk + v.TempAtk;
            if (v.Attachments != null)
                foreach (Card a in v.Attachments)
                {
                    if (a == null || a.Def == null || a.Def.Kind != CardType.Attachment) continue;
                    if (SafeFlag(() => g.IsTextBlanked(a))) continue;
                    // 데이터 atk 가 인쇄 보정과 다른 두 장은 VillainAtk 와 같은 예외 처리.
                    if (a.Def.Code == "39006" || a.Def.Code == "39027") { atk += 1; continue; }
                    atk += a.Def.Atk;
                }
            return Math.Max(0, atk);
        }

        /// <summary>빌런 한 명의 암약. CrewAtkOf 와 같은 기준(VillainScheme/VillainSchOfSm/인쇄+장착).</summary>
        private static int CrewSchOf(Game g, Card v, bool sinister)
        {
            if (v == null || v.Def == null) return 0;
            try
            {
                if (v == g.Villain) return Math.Max(0, g.VillainScheme);
                if (sinister) return Math.Max(0, g.VillainSchOfSm(v));
            }
            catch { }
            int sch = v.Def.Sch;
            if (v.Attachments != null)
                foreach (Card a in v.Attachments)
                {
                    if (a == null || a.Def == null) continue;
                    if (SafeFlag(() => g.IsTextBlanked(a))) continue;
                    if (a.Def.Code == "39006" || a.Def.Code == "39027") { sch += 1; continue; }
                    sch += a.Def.Sch;
                }
            return Math.Max(0, sch);
        }

        private static JsonArray VillainStatsOf(Card v, int atk, int sch)
        {
            JsonArray s = new JsonArray();
            s.Add("음모 " + sch);
            s.Add("공격 " + atk);
            s.Add(v.NoHitPoints ? "체력 ∞" : "체력 " + Math.Max(0, v.MaxHp - v.Damage) + " / " + v.MaxHp);
            if (v.Tough) s.Add("강인함");
            if (v.Stunned) s.Add("기절");
            if (v.Confused) s.Add("혼란");
            return s;
        }

        /// <summary>
        /// 손패 카드의 최종 비용 — 엔진 ComputeCost 그대로(헬리캐리어 할인·각종 비용 감소/증가 반영).
        /// 인쇄 비용이 없는 카드(자원 카드 등, cost=-1)는 -1 을 유지한다.
        /// </summary>
        private static int EffectiveCostOf(Game g, Card c, PlayerState payer = null)
        {
            if (c == null || c.Def == null || c.Def.Cost < 0) return -1;
            try { return Math.Max(0, g.ComputeCost(c.Def, null, payer)); }
            catch { return c.Def.Cost; }
        }

        /// <summary>
        /// 이 카드를 낼 때 쓸 수 있는 자원 총량 — 엔진 BuildPaymentOptions(낼 카드 제외,
        /// 조건부 2배 자원·과학자/웹슈터 등 자원 생성원 포함)의 Value 합.
        /// </summary>
        private static int AvailableResourcesOf(Game g, Card c)
        {
            try
            {
                int total = 0;
                foreach (ResourceOption opt in g.BuildPaymentOptions(c))
                    if (opt != null) total += Math.Max(0, opt.Value);
                return total;
            }
            catch { return 0; }
        }

        /// <summary>최종 비용을 지금 자원으로 낼 수 있는가 — 엔진 CanAfford 그대로.</summary>
        private static bool CanAffordOf(Game g, Card c, int effectiveCost)
        {
            if (effectiveCost <= 0) return true;
            try { return g.CanAfford(effectiveCost, c); }
            catch { return false; }
        }

        /// <summary>
        /// 현재 폼 아이덴티티에 직접 눌러 발동하는 영능이 있는가와 그 이름.
        /// 본문의 &lt;b&gt;행동&lt;/b&gt;/&lt;b&gt;히어로 행동&lt;/b&gt;/&lt;b&gt;일상 행동&lt;/b&gt; 표기가 기준이다.
        /// 반응·난입·자원 능력만 있는 폼(스파이더맨/피터 파커 등)은 false — 자원 능력은
        /// 결제 창 자원 선택지로 이미 들어가므로 영능 버튼이 따로 필요 없다.
        /// 매직(45030a)은 행동 표기 없이 '단계당 1회 덱 맨 위 플레이'라 예외로 넣는다.
        /// </summary>
        private static bool HeroPowerOf(PlayerState p, out string name)
        {
            name = "";
            if (p == null || p.Identity == null || p.Identity.Def == null) return false;
            CardDef d = p.Identity.Def;
            if (d.Code == "45030a") { name = "덱 맨 위 플레이"; return true; }
            if (d.Code == "48001b") { name = "밤프! 찾기"; return true; }   // 구간47 E1 — 본문에 능력 이름이 없어 빈 버튼이 되던 것
            if (d.Code == "50001b") { name = "탐색"; return true; }   // 구간48 E10 — 마리아 힐 일상 행동은 본문에 능력 이름이 없다
            if (d.Code == "52001b") { name = "끼워 넣은 카드 버리기"; return true; }   // 구간51 E11 — 신디 문 행동도 이름이 없다
            string text = d.Text ?? "";
            int tag = -1;
            foreach (string t in new[] { "<b>행동</b>", "<b>히어로 행동</b>", "<b>일상 행동</b>" })
            {
                int i = text.IndexOf(t, StringComparison.Ordinal);
                if (i >= 0 && (tag < 0 || i < tag)) tag = i;
            }
            if (tag < 0) return false;
            // 능력 이름은 보통 "이름 — <b>행동</b>:" 꼴이라 태그 앞 마지막 문단에서 뽑는다.
            string before = text.Substring(0, tag);
            int nl = before.LastIndexOf('\n');
            if (nl >= 0) before = before.Substring(nl + 1);
            int dash = before.LastIndexOf('—');
            if (dash > 0) before = before.Substring(0, dash);
            name = before.Replace("<i>", "").Replace("</i>", "")
                         .Replace("<b>", "").Replace("</b>", "").Trim();
            return true;
        }

        /// <summary>
        /// 지금 폼 영능을 이번 기간에 이미 썼는가 — 화면 버튼 비활성 표시용.
        /// 판정은 PC판 능력 버튼의 Used 표시와 같은 플래그를 보고, 거기에
        /// Limit once per 공용 추적기(LimitUsage)에서 행동 능력 한도가 찬 경우를 더한다.
        /// 반응·난입·자원 능력의 한도는 영능 버튼과 무관하므로 제외한다
        /// (예: 가모라 기교/정밀함 반응을 썼다고 영능 버튼이 꺼지면 안 된다).
        /// </summary>
        private static bool PowerUsedOf(Game g, PlayerState p)
        {
            if (g == null || p == null || p.Identity == null || p.Identity.Def == null) return false;
            string code = p.Identity.Def.Code ?? "";
            bool exhausted = p.Identity.Exhausted;
            switch (code)
            {
                // 소진이 비용인 영능 — 소진 중이면 못 쓴다(PC판 Used 와 동일).
                case "04001a":   // 호크아이 쾌속 사격
                case "09001a":   // 닥터 스트레인지 주문 숙련
                case "37001b":   // 레미 르보 뛰어난 도둑
                case "50001b":   // 마리아 힐 — 소진해서 S.H.I.E.L.D. 서포트 탐색
                case "51001b":   // 슈리 발명가 — 소진해서 업그레이드 탐색
                    if (exhausted) return true;
                    break;
                case "01001b": if (p.ScientistUsed) return true; break;
                case "01029b": if (p.FuturistUsed) return true; break;
                case "04001b": if (p.WeaponOfChoiceUsed) return true; break;
                case "04031b": if (p.Wave2PhaseUsed) return true; break;
                case "06001b": if (p.OdinsonUsed) return true; break;
                case "09001b": if (p.Wave1BPhaseUsed) return true; break;
                case "10001b": if (p.BannerResearchUsed) return true; break;
                case "13001b": if (p.WspGirlUsed) return true; break;
                case "14001b":
                case "15001b": if (p.W2SiblingsUsed) return true; break;
                case "21031a": if (p.BattleMageUsed) return true; break;
                case "23001b": if (p.WmAlterUsed) return true; break;
                case "26001a": if (p.VisionDensityUsed) return true; break;
                case "32030b": if (p.W6PhaseControlUsed) return true; break;
                case "33001a": if (p.W63OpticBlastUsed) return true; break;
                case "33001b": if (p.W63TrainingUsed) return true; break;
                case "36001a": if (p.W64WeatherUsed) return true; break;
                case "37001a": if (p.W65ChargeUsed) return true; break;
                case "38001a": if (p.W65SkinContactUsed) return true; break;
                // 구간48 E10 — 마리아 힐 재배치(라운드당 1회) · 닉 퓨리 잠입(이미 은신이면 완료)
                case "50001a":
                    int rr;
                    if (g.W91ReassignmentRound.TryGetValue(p, out rr) && rr == g.Round) return true;
                    break;
                case "50034b": if (g.W91InStealth(p)) return true; break;
                // 구간51 E11 — 신디 문 행동(라운드당 1회) 사용 표시.
                case "52001b":
                    int cindyRound;
                    if (g.W96CindyActionRound.TryGetValue(p, out cindyRound) && cindyRound == g.Round) return true;
                    break;
                // 구간53 E1 — 버키 반스 사이버네틱 강화: 팔이 이미 플레이 영역에
                // 있거나 덱·버린 더미에 없으면 사용 완료 표시(PC 버튼 Used와 동일).
                case "54001b":
                    if (g.W98BuckyActionUnavailable(p)) return true;
                    break;
                // 구간55 E11 — 그리어 넬슨 잠복 근무(56001b) · 테디 알트먼
                // 형태 변환자(56029b, 라운드당 1회) 사용 표시. 공용 한도
                // 추적기(LimitRegistry 등록분)를 직접 본다(아래 공용 조회와 동일).
                case "56001b":
                    if (!g.LimitUsage.CanUse(MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("56001b", "undercover-work"), p.Identity, p)) return true;
                    break;
                case "56029b":
                    if (!g.LimitUsage.CanUse(MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("56029b", "shape-changer"), p.Identity, p)) return true;
                    break;
                // 구간65 E6 — 대니 랜드 명상(페이즈당 1회) 사용 표시.
                case "64001b":
                    if (g.W117MeditationUsed(p)) return true;
                    break;
            }
            // 주의: 공용 플래그 HeroAbilityUsed 는 일상/히어로 영능이 공유하므로 쓰지 않는다.
            // (사령관을 쓰고 전환하면 재충전까지 꺼져 버린다 — 둘은 별개 능력이라 각각
            //  라운드 1회다. 해당 영능들은 전부 아래 공용 한도 추적기에 규칙이 있다.)
            // 공용 한도 추적기 — 행동 능력 한도가 찼으면 사용 완료다.
            // (매직 덱 맨 위 플레이·나이트크롤러 순간이동·매그니토 끌어당기기·
            //  주빌리 몰 타운·커트 바그너 밤프! 찾기처럼 플래그가 없는 영능 포함)
            try
            {
                List<MarvelChampionsPC.Engine.Cards.LimitRule> rules;
                if (MarvelChampionsPC.Engine.Cards.LimitRegistry.ByCode.TryGetValue(code, out rules))
                    foreach (MarvelChampionsPC.Engine.Cards.LimitRule r in rules)
                    {
                        if (r == null || !r.Enforced) continue;
                        if (NonActionLimitAbilities.Contains(r.Ability ?? "")) continue;
                        if (!g.LimitUsage.CanUse(r, p.Identity, p)) return true;
                    }
            }
            catch { }
            return false;
        }

        // 영능 버튼(행동 능력)이 아닌 한도 — 반응·난입·자원·전환 반응이라 버튼 표시와 무관하다.
        private static readonly HashSet<string> NonActionLimitAbilities = new HashSet<string>
        {
            "scientist",        // 피터 파커 자원
            "object",           // 제니퍼 월터스 난입
            "have-at-thee",     // 토르 반응
            "super-speed",      // 퀵실버 반응
            "chaos-control",    // 스칼렛 위치 난입
            "finesse",          // 가모라 반응
            "precision",        // 가모라 반응
            "symbiotic-bond",   // 베놈 자원
            "cybernetic-upgrades", // 네뷸라 반응
            "dizzying-reflexes",   // 고스트 스파이더 반응
            "superhuman-agility",  // 스파이더우먼 반응
            "hero-form",        // 일리아나 라스푸틴 전환 반응
        };

        /// <summary>
        /// 지금 폼체인지(기본 전환)를 할 수 있는가 — 화면 버튼 비활성 표시용.
        /// FlipForm 의 차단 조건 중 비용 지불이 필요한 것(외출 금지·워라밸)은
        /// 눌러서 결제 창이 뜨는 경로라 여기서 막지 않는다.
        /// </summary>
        private static bool CanFlipOf(Game g, PlayerState p)
        {
            if (g == null || p == null) return false;
            // 주의: Phase 전체 이름 필수(iOS Phase 네임스페이스 충돌 — 위 canPower 주석 참조).
            if (g.Phase != MarvelChampionsPC.Engine.Phase.Player || g.GameEnded) return false;
            if (p.FormChangedThisRound) return false;
            if (p.SmFormLockedNextTurn || p.V192FormLockedNextTurn) return false;
            try
            {
                if (g.TiedUpInPlay) return false;                    // 꽁꽁 묶인
                if (g.W64CannotChangeToHero()) return false;         // 폐소공포증
                // 구간41 — 엔젤 히어로 면에서는 일상 전환만 막혀도 엔젤↔아크엔젤은 가능하다.
                bool angelHeroFace = p.IsAngelThreeForm && p.Form == Form.Hero;
                if (!angelHeroFace && g.W6TargetedBlocksFlip()) return false;          // 제거 대상 지정
                if (!angelHeroFace && g.Form == Form.Hero && g.W113CannotChangeForm()) return false; // 투옥됨·베어 허그
                // 잠행 모드 복귀 금지 — W114FormChangeBlocked()는 안내 문구를 내므로 직접 본다.
                if (!angelHeroFace && g.Form == Form.Hero && g.W114NoChangeBack.Contains(p)) return false;
            }
            catch { }
            return true;
        }

        private static bool PlayableOf(Game g, Card c)
        {
            try { return string.IsNullOrEmpty(g.PlayBlockReason(c)); }
            catch { return false; }
        }

        private static string SafePlayBlock(Game g, Card c)
        {
            try { return g.PlayBlockReason(c) ?? ""; }
            catch { return ""; }
        }

        private static bool ActivatableOf(Game g, Card c)
        {
            try { return g.CanActivate(c) && string.IsNullOrEmpty(g.AbilityBlockReason(c)); }
            catch { return false; }
        }

        private static string SafeAbilityBlock(Game g, Card c)
        {
            try { return g.AbilityBlockReason(c) ?? ""; }
            catch { return ""; }
        }

        // ─────────────────────────────────────────── 카탈로그(시작 화면)

        /// <summary>시작 화면용 시나리오·영웅·모듈러 목록.</summary>
        public static JsonObject Catalog()
        {
            JsonObject o = new JsonObject();
            o["t"] = "catalog";
            JsonArray sc = new JsonArray();
            try
            {
                foreach (ScenarioInfo s in CardDatabase.Scenarios)
                {
                    JsonObject so = new JsonObject
                    {
                        ["key"] = s.Key,
                        ["ko"] = s.Ko,
                        ["en"] = s.En,
                        ["pack"] = s.Pack,
                        ["recommend"] = s.Recommend,
                        ["campaign"] = s.IsCampaign,
                        ["order"] = s.CampaignOrder
                    };
                    sc.Add(so);
                }
            }
            catch { }
            o["scenarios"] = sc;

            JsonArray heroes = new JsonArray();
            try
            {
                foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                {
                    JsonObject ho = new JsonObject
                    {
                        ["key"] = h.Key,
                        ["ko"] = h.Ko,
                        ["sub"] = h.Sub,
                        ["faction"] = h.Faction,
                        ["pack"] = h.Pack
                    };
                    heroes.Add(ho);
                }
            }
            catch { }
            o["heroes"] = heroes;

            JsonArray mods = new JsonArray();
            try
            {
                foreach (ModuleInfo m in CardDatabase.Modules)
                {
                    JsonObject mo = new JsonObject { ["key"] = m.Key, ["ko"] = m.Ko };
                    mods.Add(mo);
                }
            }
            catch { }
            o["modules"] = mods;
            return o;
        }
    }
}
