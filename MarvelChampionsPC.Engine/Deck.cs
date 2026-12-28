using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MarvelChampionsPC.Engine
{
    /// <summary>커스텀 덱의 한 줄 — 카드 코드와 장수.</summary>
    public sealed class DeckEntry
    {
        public string Code { get; set; } = "";
        public int Count { get; set; }

        public DeckEntry() { }
        public DeckEntry(string code, int count) { Code = code; Count = count; }
    }

    /// <summary>
    /// 덱 빌딩 상태. 영웅 고유 15장은 <see cref="DeckRules.Signature"/> 로 자동으로 붙고,
    /// 여기 담기는 것은 성향 + 공용 카드뿐이다(공식 룰: 아이덴티티 + 고유 15장 + 성향·공용 = 40~50장).
    /// </summary>
    public sealed class DeckDefinition
    {
        public string Name { get; set; } = "새 덱";
        public string HeroKey { get; set; } = "spider-man";
        public List<DeckEntry> Cards { get; } = new List<DeckEntry>();

        /// <summary>
        /// v3.7 (3-4) — 주 성향을 덱에 **저장**한다. 예전에는 담긴 카드에서 유추했기 때문에,
        /// 가모라처럼 타 성향 공격/저지 이벤트를 섞는 덱에서 그 장수가 주 성향을 넘어서면
        /// 성향이 바뀌어 모든 카드가 선택 가능해졌다. 이제 처음 담은 성향 카드로 고정된다.
        /// </summary>
        public string AspectKey { get; set; } = "";

        public int EntryTotal => Cards.Sum(c => c.Count);

        public int SignatureTotal => DeckRules.Signature(HeroKey).Sum(e => e.Count);

        /// <summary>공식 덱 장수 — 영웅 고유 15장 + 성향·공용.</summary>
        public int Total => SignatureTotal + EntryTotal;

        /// <summary>지금 담긴 성향(공용뿐이면 Basic).</summary>
        public Faction Aspect
        {
            get
            {
                // v3.7 (3-4) — 저장된 주 성향이 있으면 그것을 쓴다(카드 장수로 성향이 바뀌지 않는다).
                Faction stored = AspectFromKey(AspectKey);
                if (stored != Faction.Basic && !DeckRules.IsDoubleAgent(HeroKey)) return stored;
                foreach (DeckEntry e in Cards)
                {
                    if (!CardDatabase.All.TryGetValue(e.Code, out CardDef d)) continue;
                    if (d.Faction != Faction.Basic) return d.Faction;
                }
                return Faction.Basic;
            }
        }

        /// <summary>덱에 저장된 성향 키("justice" 등)를 Faction 으로.</summary>
        public static Faction AspectFromKey(string key)
        {
            switch ((key ?? "").Trim().ToLowerInvariant())
            {
                case "justice": case "정의": return Faction.Justice;
                case "leadership": case "지휘": return Faction.Leadership;
                case "aggression": case "공격": return Faction.Aggression;
                case "protection": case "보호": return Faction.Protection;
                case "pool": case "Pool": return Faction.Pool;   // v3.16.3 — 'Pool 성향(다섯 번째 성향)
                default: return Faction.Basic;
            }
        }

        /// <summary>Faction 을 저장 키로.</summary>
        public static string AspectKeyOf(Faction f)
        {
            switch (f)
            {
                case Faction.Justice: return "justice";
                case Faction.Leadership: return "leadership";
                case Faction.Aggression: return "aggression";
                case Faction.Protection: return "protection";
                case Faction.Pool: return "pool";   // v3.16.3 — 'Pool 성향
                default: return "";
            }
        }

        /// <summary>v1.9.0 — 스파이더우먼(이중 요원)은 성향을 두 개 고른다.</summary>
        public bool IsDoubleAgent => DeckRules.IsDoubleAgent(HeroKey);

        /// <summary>지금 덱에 들어 있는 성향(공용 제외, 중복 없이).</summary>
        public List<Faction> AspectsUsed
        {
            get
            {
                var list = new List<Faction>();
                foreach (DeckEntry e in Cards)
                {
                    if (!CardDatabase.All.TryGetValue(e.Code, out CardDef d)) continue;
                    if (d.Faction == Faction.Basic || d.Faction == Faction.Hero || d.Faction == Faction.Encounter) continue;
                    if (!list.Contains(d.Faction)) list.Add(d.Faction);
                }
                return list;
            }
        }

        /// <summary>그 성향 카드의 장수.</summary>
        public int AspectCount(Faction f)
        {
            int n = 0;
            foreach (DeckEntry e in Cards)
            {
                if (!CardDatabase.All.TryGetValue(e.Code, out CardDef d)) continue;
                if (d.Faction == f) n += e.Count;
            }
            return n;
        }

        public string AspectName
        {
            get
            {
                if (IsDoubleAgent)
                {
                    List<Faction> used = AspectsUsed;
                    if (used.Count == 0) return "공용";
                    return string.Join("+", used.Select(DeckRules.FactionKo));
                }
                return DeckRules.FactionKo(Aspect);
            }
        }

        public int CountOf(string code)
        {
            foreach (DeckEntry e in Cards) if (e.Code == code) return e.Count;
            return 0;
        }

        public void Set(string code, int count)
        {
            DeckEntry found = null;
            foreach (DeckEntry e in Cards) if (e.Code == code) { found = e; break; }
            // v3.7 (3-4) — 주 성향이 비어 있으면 처음 담은 성향 카드로 고정한다.
            if (count > 0 && string.IsNullOrEmpty(AspectKey) && CardDatabase.All.TryGetValue(code, out CardDef def))
            {
                string key = AspectKeyOf(def.Faction);
                if (!string.IsNullOrEmpty(key)) AspectKey = key;
            }
            if (count <= 0)
            {
                if (found != null) Cards.Remove(found);
                return;
            }
            if (found == null) Cards.Add(new DeckEntry(code, count));
            else found.Count = count;
        }

        public void Clear() => Cards.Clear();

        /// <summary>플레이에 쓸 카드 코드 목록(영웅 고유 15장 포함, 장수만큼 펼침).</summary>
        public List<string> Expand()
        {
            var list = new List<string>();
            foreach (DeckEntry e in DeckRules.Signature(HeroKey))
                for (int i = 0; i < e.Count; i++) list.Add(e.Code);
            foreach (DeckEntry e in Cards)
                for (int i = 0; i < e.Count; i++) list.Add(e.Code);
            return list;
        }
    }

    /// <summary>덱 유효성 검사 결과.</summary>
    public sealed class DeckCheck
    {
        public bool Valid { get; set; }
        public int Total { get; set; }
        public string Aspect { get; set; } = "공용";
        public List<string> Problems { get; } = new List<string>();

        public string Summary => Valid ? $"{Total}장 · 플레이 가능" : string.Join(" / ", Problems);
    }

    /// <summary>덱 빌딩 규칙 — 공식 룰(영웅 고유 15장 + 성향 1개 + 공용, 40~50장, 비고유 최대 3장·고유 1장).</summary>
    public static class DeckRules
    {
        public const int MinSize = 40;
        public const int MaxSize = 50;
        public const int MinEntries = 25;   // 40 - 고유 15장
        public const int MaxEntries = 35;   // 50 - 고유 15장
        public const int MaxCopies = 3;

        public static string FactionKo(Faction f)
        {
            switch (f)
            {
                case Faction.Justice: return "정의";
                case Faction.Leadership: return "지휘";
                case Faction.Aggression: return "공격";
                case Faction.Protection: return "보호";
                case Faction.Basic: return "공용";
                case Faction.Hero: return "히어로";
                case Faction.Pool: return "Pool";   // v3.16.3 — 'Pool 성향
                default: return "조우";
            }
        }

        public static List<Faction> Aspects
        {
            get
            {
                return new List<Faction>
                {
                    Faction.Justice, Faction.Leadership, Faction.Aggression, Faction.Protection, Faction.Pool, Faction.Basic
                };
            }
        }

        /// <summary>덱 빌딩에서 고를 수 있는 카드인가(성향·공용 카드 중 영웅 고유 카드 제외).</summary>
        public static bool IsBuildable(CardDef d)
        {
            if (d == null) return false;
            if (d.Linked) return false;   // v3.16.3 — 연결 카드는 덱에 넣지 못한다(셋업에서 따로 빼 둔다)
            // 멀티 M-5a — 캠페인 추가 카드는 교체 덱에 넣는 카드가 아니라
            // 캠페인 기록에서 셋업 때 따로 얹는다. 덱에도 넣으면 중복된다.
            if (d.CampaignOnly || d.Faction == Faction.Campaign) return false;
            if (d.Faction == Faction.Hero || d.Faction == Faction.Encounter) return false;
            switch (d.Kind)
            {
                case CardType.Ally:
                case CardType.Event:
                case CardType.Upgrade:
                case CardType.Support:
                case CardType.Resource:
                case CardType.PlayerSideScheme:   // v3.16 — 플레이어 부가 음모도 덱에 넣는다(NE)
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>덱 빌딩 카드 풀 — 성향·공용 카드 전체(재판 카드는 대표 1종만, 코드 순).</summary>
        public static List<CardDef> Pool()
        {
            return Pool(null);
        }

        /// <summary>덱 빌딩 카드 풀 — progress 를 주면 해금된 팩의 카드만(v1.8.1).</summary>
        public static List<CardDef> Pool(Progress progress)
        {
            var list = new List<CardDef>();
            foreach (CardDef d in CardDatabase.All.Values)
            {
                if (!IsBuildable(d) || CardDatabase.Canonical(d.Code) != d.Code) continue;
                if (progress != null && !progress.IsCardAvailable(d.Code)) continue;
                list.Add(d);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
            return list;
        }

        /// <summary>
        /// 덱 빌더 웨이브 필터에 보여 줄 웨이브 — 해금 연동 카드 풀에 실제로 들어 있는
        /// 웨이브만 오름차순으로 돌려준다. 전체 필터도 같은 Pool(progress)를 쓰므로
        /// 미해금 웨이브 카드는 전체에서도 보이지 않는다. progress가 없으면 전체 풀 기준이다.
        /// </summary>
        public static List<int> UnlockedWaves(Progress progress)
        {
            List<int> waves = Pool(progress)
                .Where(d => !IsIdentitySpecific(d))
                .Select(WaveOf)
                .Where(w => w >= 1 && w <= 11)
                .Distinct()
                .OrderBy(w => w)
                .ToList();
            if (waves.Count == 0) waves.Add(1);
            return waves;
        }

        /// <summary>해금 전인데 이 카드를 쓰려 할 때의 안내 문구(사용 가능하면 null).</summary>
        public static string LockedReason(Progress progress, string code)
        {
            if (progress == null) return null;
            if (progress.IsCardAvailable(code)) return null;
            string reason = progress.CardLockReason(code);
            return string.IsNullOrEmpty(reason) ? "미해금 팩 카드입니다." : reason;
        }

        /// <summary>
        /// 카드팩(코드 앞 두 자리) 기준 웨이브 구분 — 덱 빌더 Wave1~Wave11 필터가 쓴다.
        ///   · Wave 1 = 01~03, 05~10 (코어·그린 고블린·캡틴 아메리카·미즈 마블·토르·렉킹 크루·
        ///             블랙 위도우·닥터 스트레인지·헐크)
        ///   · Wave 2 = 04(레드 스컬의 부상, 호크아이·스파이더우먼 포함), 11~15(캉·앤트맨·와스프·
        ///             퀵실버·스칼렛 위치)
        ///   · Wave 3 = 16~20 · Wave 4 = 21~26 · Wave 5 = 27~31 · Wave 6 = 32~39(모조 포함)
        ///   · Wave 7 = 40~44 · Wave 8 = 45~49 · Wave 9 = 50~55 · Wave 10 = 56~59 · Wave 11 = 60~64
        /// </summary>
        public static int WaveOf(CardDef d)
        {
            if (d == null) return 1;
            int pack;
            if (d.Code.Length >= 2 && int.TryParse(d.Code.Substring(0, 2), out pack))
            {
                if (pack == 4 || (pack >= 11 && pack <= 15)) return 2;
                if (pack >= 16 && pack <= 20) return 3;
                if (pack >= 21 && pack <= 26) return 4;
                if (pack >= 27 && pack <= 31) return 5;
                if (pack >= 32 && pack <= 39) return 6;
                if (pack >= 40 && pack <= 44) return 7;
                if (pack >= 45 && pack <= 49) return 8;
                if (pack >= 50 && pack <= 55) return 9;
                if (pack >= 56 && pack <= 59) return 10;
                if (pack >= 60 && pack <= 64) return 11;
                return 1;
            }
            return WaveOfSet(d.Set);
        }

        public static int WaveOf(string code)
        {
            return CardDatabase.All.TryGetValue(code, out CardDef d) ? WaveOf(d) : 1;
        }

        /// <summary>세트 이름으로만 판단하는 예외 경로 — 코드 앞 두 자리가 숫자가 아닐 때만 쓴다.
        /// 아래 세트들은 팩 04·11~15(Wave 2)와 16~20(Wave 3) 소속이라 팩 번호 판정과 일치한다.</summary>
        public static int WaveOfSet(string set)
        {
            switch (set ?? "")
            {
                case "hawkeye": case "hawkeye_nemesis":
                case "spider_woman": case "spider_woman_nemesis":
                case "crossbones": case "exper_weapon":
                case "absorbing_man": case "taskmaster": case "zola": case "red_skull":
                case "hydra_assault": case "weap_master": case "hydra_patrol": case "hydra_camp": case "expcamp":
                case "kang": case "temporal": case "exp_kang": case "anachronauts": case "mot":
                case "ant": case "ant_nemesis": case "wsp": case "wsp_nemesis":
                case "qsv": case "qsv_nemesis": case "scw": case "scw_nemesis":
                    return 2;
                // v2.6 — 갤럭시의 수배자들
                case "groot": case "groot_nemesis": case "rocket": case "rocket_nemesis":
                case "stld": case "stld_nemesis": case "gam": case "gam_nemesis":
                case "drax": case "drax_nemesis": case "vnm": case "vnm_nemesis":
                case "brotherhood_of_badoon": case "infiltrate_the_museum": case "escape_the_museum":
                case "nebula": case "ronan": case "the_market": case "challenge":
                case "band_of_badoon": case "galactic_artifacts": case "kree_militant":
                case "menagerie_medley": case "space_pirates": case "ship_command":
                case "power_stone": case "badoon_headhunter":
                    return 3;
                default:
                    return 1;
            }
        }

        /// <summary>한 덱에 넣을 수 있는 최대 장수(고유 1장, 그 외 인쇄된 덱 제한·최대 3장).</summary>
        public static int LimitOf(CardDef d)
        {
            if (d == null) return 0;
            if (d.Unique) return 1;
            int lim = d.DeckLimit > 0 ? d.DeckLimit : MaxCopies;
            return Math.Min(MaxCopies, lim);
        }

        public static int LimitOf(string code)
        {
            return CardDatabase.All.TryGetValue(code, out CardDef d) ? LimitOf(d) : 0;
        }

        /// <summary>
        /// v3.15.14 — RRG v1.8 Unique Icon(p45): 두 고유 카드가 "매칭"되는가.
        ///  · 제목이 같고 양쪽 모두 부제·일상 타이틀이 없을 때, 또는
        ///  · 한쪽의 부제/일상 타이틀이 다른 쪽의 제목/부제/일상 타이틀 중 하나와 같을 때.
        /// 제목은 영문명(En), 부제는 Subname, 일상 타이틀은 그 영웅의 AlterDef.En이다.
        /// (예: '스파이더맨(피터 파커)' 동료는 스파이더맨 아이덴티티와 매칭되지만,
        ///  '스파이더맨(마일스 모랄레스)' 동료는 매칭되지 않는다. 제목·부제·수치가 같은
        ///  재판본은 Canonical로 이미 하나로 모이므로 여기서는 따로 처리하지 않는다.)
        /// </summary>
        public static bool UniqueMatches(string aTitle, string aSub, string aAlter,
                                         string bTitle, string bSub, string bAlter)
        {
            aTitle = (aTitle ?? "").Trim(); aSub = (aSub ?? "").Trim(); aAlter = (aAlter ?? "").Trim();
            bTitle = (bTitle ?? "").Trim(); bSub = (bSub ?? "").Trim(); bAlter = (bAlter ?? "").Trim();
            if (aTitle.Length > 0 && string.Equals(aTitle, bTitle, StringComparison.OrdinalIgnoreCase)
                && aSub.Length == 0 && bSub.Length == 0 && aAlter.Length == 0 && bAlter.Length == 0)
                return true;
            foreach (string n in new[] { aSub, aAlter })
            {
                if (n.Length == 0) continue;
                if (string.Equals(n, bTitle, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, bSub, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, bAlter, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            foreach (string n in new[] { bSub, bAlter })
            {
                if (n.Length == 0) continue;
                if (string.Equals(n, aTitle, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, aSub, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, aAlter, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>아이덴티티의 제목·일상 타이틀(알 수 없으면 빈 문자열).</summary>
        private static void IdentityTitles(string heroKey, out string title, out string alter)
        {
            title = ""; alter = "";
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            if (h == null) return;
            if (!string.IsNullOrEmpty(h.Hero) && CardDatabase.All.TryGetValue(h.Hero, out CardDef hd)) title = hd.En ?? "";
            if (!string.IsNullOrEmpty(h.Alter) && CardDatabase.All.TryGetValue(h.Alter, out CardDef ad)) alter = ad.En ?? "";
        }

        /// <summary>
        /// 이 고유 카드를 덱에 새로 담을 때 매칭 때문에 막히는 이유(막히지 않으면 null).
        /// 아이덴티티 + 자동 포함되는 고유 15장 + 이미 담긴 항목을 본다.
        /// </summary>
        private static string UniqueMatchBlockReason(DeckDefinition deck, CardDef d)
        {
            if (deck == null || d == null || !d.Unique) return null;
            IdentityTitles(deck.HeroKey, out string idTitle, out string idAlter);
            if (idTitle.Length > 0 && UniqueMatches(idTitle, "", idAlter, d.En, d.Subname, ""))
                return $"{d.Ko}: 아이덴티티와 매칭되는 고유 카드라 덱에 넣을 수 없습니다.";
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (DeckEntry e in Signature(deck.HeroKey))
            {
                if (!seen.Add(e.Code)) continue;
                if (e.Code == d.Code) continue;
                if (!CardDatabase.All.TryGetValue(e.Code, out CardDef other) || !other.Unique) continue;
                if (UniqueMatches(other.En, other.Subname, "", d.En, d.Subname, ""))
                    return $"{d.Ko}: {Josa.Wa(other.Ko)} 매칭되는 고유 카드라 함께 넣을 수 없습니다.";
            }
            foreach (DeckEntry e in deck.Cards)
            {
                if (!seen.Add(e.Code)) continue;
                if (e.Code == d.Code) continue;
                if (!CardDatabase.All.TryGetValue(e.Code, out CardDef other) || !other.Unique) continue;
                if (UniqueMatches(other.En, other.Subname, "", d.En, d.Subname, ""))
                    return $"{d.Ko}: {Josa.Wa(other.Ko)} 매칭되는 고유 카드라 함께 넣을 수 없습니다.";
            }
            return null;
        }

        /// <summary>
        /// 영웅 고유 15장(장수 포함). 아이덴티티 카드·의무 카드·셋업 카드는 빠진다.
        /// v3.13.12 — 원작(RRG · 공식 팩 구성): 영웅 고유 세트는 아이덴티티와 의무를 뺀 15장이고,
        /// 그중 게임 시작 때 미리 놓는 카드(Permanent · 발키리 '죽음의 빛')는 덱에 섞지 않는다.
        /// 그래서 41명 모두 15장이 된다(스펙트럼 18장 중 형태 3장, 섀도우캣 고체 상태/위상 상태,
        /// 피닉스 포스, 울버린의 발톱, 비전 비실체/밀집, 스톰 날씨 4종은 셋업 카드).
        /// </summary>
        public static List<DeckEntry> Signature(string heroKey)
        {
            var list = new List<DeckEntry>();
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            // 영웅을 아직 고르지 않은 덱(HeroKey "")에는 고유 카드가 없다.
            if (h == null || h.Key != heroKey) return list;
            CardDef hero = CardDatabase.All.TryGetValue(h.Hero, out CardDef hd) ? hd : null;
            if (hero == null || string.IsNullOrEmpty(hero.Set)) return list;
            foreach (CardDef d in CardDatabase.All.Values)
            {
                if (d.Set != hero.Set) continue;
                if (d.Kind == CardType.Hero || d.Kind == CardType.AlterEgo || d.Kind == CardType.Obligation) continue;
                if (IsSignatureSideboard(d)) continue;
                if (!IsBuildable(d) && d.Faction != Faction.Hero) continue;
                list.Add(new DeckEntry(d.Code, Math.Max(1, d.Qty)));
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
            return list;
        }

        /// <summary>
        /// v3.13.12 — 고유 세트에 들어 있지만 덱에 섞지 않고 셋업에서 미리 놓는 카드인가.
        ///  · Permanent(게임 시작 때 플레이 영역에 놓인다): 스펙트럼 감마·포톤·펄서(21002~21004),
        ///    비전 비실체/밀집(26002·26002b), 섀도우캣 고체 상태/위상 상태(32031a·32031b),
        ///    피닉스 포스(34002a·34002b), 울버린의 발톱(35002), 스톰의 날씨 4종(36002~36005).
        ///  · 발키리 '죽음의 빛'(25002)은 인쇄에 Permanent가 없지만 셋업에서 게임 밖에 따로 놓는다.
        /// 이 카드들의 장수를 고유 15장에 넣으면 덱이 16~19장으로 부풀고, 셋업이 만든 카드와 중복된다.
        /// </summary>
        public static bool IsSignatureSideboard(CardDef d)
        {
            if (d == null) return false;
            if (d.Permanent) return true;
            // v3.14 — 로그의 접촉(38002)은 셋업에서 따로 빼 두는 카드다(덱에 섞지 않는다).
            return d.Code == "25002" || d.Code == "38002";
        }

        /// <summary>
        /// v3.13.11 — 영웅 고유(아이덴티티 전용) 카드가 어느 영웅의 것인지. 고유 카드가 아니면 null.
        /// 공식 룰(RRG: Identity-Specific Card)에서 아이덴티티 전용 카드는 그 세트 아이콘을 가진
        /// 아이덴티티와 함께만 쓸 수 있다 — 다른 영웅의 덱에도, 카드 풀에도 나오면 안 된다.
        /// 대부분은 `hero` 성향으로 인쇄되지만, 스파이더우먼의 성향 이벤트 4장(04035~04038)처럼
        /// 성향으로 인쇄된 고유 카드도 있다. 그런 카드는 그 세트의 `hero` 성향 장수가 15장에
        /// 모자란 만큼을 코드 순서로 채워 찾는다(고유 세트는 아이덴티티를 뺀 15장).
        /// </summary>
        public static string IdentityOwner(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            code = CardDatabase.Canonical(code);
            return IdentityOwners().TryGetValue(code, out string heroKey) ? heroKey : null;
        }

        /// <summary>v3.13.11 — 영웅 고유 카드인가(그 영웅의 덱에 자동으로 들어가고 다른 영웅은 못 쓴다).</summary>
        public static bool IsIdentitySpecific(CardDef d)
        {
            return d != null && IdentityOwner(d.Code) != null;
        }

        /// <summary>
        /// 히어로/아이덴티티 전용 카드인가 — 카드 본문의 "hero-specific/identity-specific" 판정용.
        /// 성향(faction)만 보면 안 된다: 스파이더우먼 고유 이벤트 4장(04035 베놈 블라스트·
        /// 04036 페로몬·04037 감염 면역·04038 눈에 띄지 않기)은 각 성향으로 인쇄돼 있어
        /// Faction.Hero 검사에서 빠졌다(캉 능력 상실(11020)이 이 카드들을 막지 못하던 버그).
        /// 반대로 인보케이션·동상 등 부속 덱 카드는 hero 성향이지만 고유 세트 판정
        /// (IsIdentitySpecific)에는 안 잡히므로, 두 판정의 합집합으로 본다.
        /// </summary>
        public static bool IsHeroSpecific(CardDef d)
        {
            return d != null && (d.Faction == Faction.Hero || IsIdentitySpecific(d));
        }

        private static Dictionary<string, string> _identityOwners;

        /// <summary>카드 코드 → 그 카드를 고유 카드로 가진 영웅 키(한 번만 만든다).</summary>
        private static Dictionary<string, string> IdentityOwners()
        {
            if (_identityOwners != null) return _identityOwners;
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
            {
                if (h == null || string.IsNullOrEmpty(h.Key) || string.IsNullOrEmpty(h.Hero)) continue;
                if (!CardDatabase.All.TryGetValue(h.Hero, out CardDef hero)) continue;
                if (string.IsNullOrEmpty(hero.Set)) continue;
                map[hero.Code] = h.Key;

                var aspectPrinted = new List<CardDef>();
                int qty = 0;
                foreach (CardDef d in CardDatabase.All.Values)
                {
                    if (d.Set != hero.Set) continue;
                    if (d.Kind == CardType.Hero || d.Kind == CardType.AlterEgo || d.Kind == CardType.Obligation) continue;
                    if (d.Faction == Faction.Hero) { map[d.Code] = h.Key; qty += Math.Max(1, d.Qty); }
                    else if (d.Faction != Faction.Encounter) aspectPrinted.Add(d);
                }

                // 성향·공용으로 인쇄된 고유 카드 — 15장에서 모자란 만큼을 코드 순서로 채운다.
                // (그 세트의 나머지 성향·공용 카드는 그 팩의 일반 카드라 모든 영웅이 쓸 수 있다.)
                if (qty >= 15) continue;
                aspectPrinted.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
                var picked = new List<CardDef>();
                int filled = qty;
                foreach (CardDef d in aspectPrinted)
                {
                    if (filled >= 15) break;
                    picked.Add(d);
                    filled += Math.Max(1, d.Qty);
                }
                if (filled != 15) continue;   // 15장이 딱 맞지 않으면(데이터 이상) 아무것도 막지 않는다
                foreach (CardDef d in picked) map[d.Code] = h.Key;
            }
            _identityOwners = map;
            return map;
        }

        /// <summary>이 영웅이 두 성향 덱(스파이더우먼)을 쓰는가.</summary>
        public static bool IsDoubleAgent(string heroKey)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            return h != null && h.Key == heroKey && h.Hero == "04031a";
        }

        /// <summary>
        /// v3.12 — 사이클롭스(33001b): 덱을 만들 때 성향에 관계없이 [[엑스맨]] 동료를 넣을 수 있다.
        /// </summary>
        public static bool IsCyclops(string heroKey)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            return h != null && h.Key == heroKey && h.Hero == "33001a";
        }

        /// <summary>웨이브7 검수(40001b) — 네이선 서머스: 아무 성향의 플레이어 부가 음모를 덱에 넣을 수 있다.</summary>
        public static bool IsCableDeck(string heroKey)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            return h != null && h.Key == heroKey && h.Hero == "40001a";
        }

        /// <summary>사이클롭스의 덱 규칙으로 성향을 무시하고 넣을 수 있는 카드 — [[엑스맨]] 동료.</summary>
        public static bool IsAnyAspectXMenAlly(CardDef d)
        {
            if (d == null || d.Kind != CardType.Ally) return false;
            return TraitsContain(d.Traits ?? "", "X-Men");
        }

        /// <summary>
        /// v3.12 — 팀업 카드의 두 캐릭터. 그중 한 명이 아이덴티티인 영웅만 덱에 넣을 수 있다.
        /// (원작: "your chosen identity must match one of the named characters")
        /// v3.15.17 — Wave 6 이전 팩의 팀업 카드도 빠짐없이 넣었다(cards.json 본문 "Team-Up (A and B)" 전수 —
        ///   12020/13020 군집 전술, 14018/15018 질서와 혼돈, 16020/16048 식물군과 동물군,
        ///   22022 타노스의 딸들, 23024 둘이서 세상을 마주하다, 27019/27050 어린 사랑).
        ///   예전에는 이 카드들이 표에 없어서 아무 영웅의 덱에나 들어갔다(RRG Team-Up 위반).
        /// </summary>
        private static readonly Dictionary<string, string[]> TeamUpPairs =
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                { "12020", new[] { "ant-man", "wasp" } },
                { "13020", new[] { "ant-man", "wasp" } },
                { "14018", new[] { "quicksilver", "scarlet-witch" } },
                { "15018", new[] { "quicksilver", "scarlet-witch" } },
                { "16020", new[] { "groot", "rocket" } },
                { "16048", new[] { "groot", "rocket" } },
                { "22022", new[] { "gamora", "nebula" } },
                { "23024", new[] { "iron-man", "war-machine" } },
                { "27019", new[] { "ghost-spider", "miles-morales" } },
                { "27050", new[] { "ghost-spider", "miles-morales" } },
                { "32021", new[] { "colossus", "shadowcat" } },
                { "32050", new[] { "colossus", "shadowcat" } },
                { "33023", new[] { "cyclops", "phoenix" } },
                { "34023", new[] { "cyclops", "phoenix" } },
                { "34035", new[] { "phoenix", "storm" } },   // 구간33 E3 — 팀업은 이름 있는 캐릭터 중 한 명이 아이덴티티면 된다(RRG TEAM-UP).
                { "35023", new[] { "colossus", "wolverine" } },   // v3.13 패스트볼 스페셜
                { "37019", new[] { "gambit", "rogue" } },   // v3.14 미녀와 도둑
                { "38020", new[] { "gambit", "rogue" } },   // v3.14 미녀와 도둑(로그 팩 재판)
                { "40026", new[] { "cable", "deadpool" } },   // 웨이브7 검수 — 프레너미 팀업(케이블·데드풀)
                { "44031", new[] { "cable", "deadpool" } },   // 웨이브7 감사 B — 프레너미 재판(데드풀 팩)
                { "41020", new[] { "angel", "psylocke" } },   // 웨이브7 감사 B — 비상하는 마음(사일록 팩)
                { "42021", new[] { "angel", "psylocke" } },   // 웨이브7 감사 B — 비상하는 마음(엔젤 팩 재판)
                { "47022", new[] { "jubilee", "wolverine" } },   // 주빌리 팩 검수 — 뜻밖의 콤비 팀업(주빌리·울버린)
                { "50024", new[] { "maria-hill", "nick-fury" } },   // v3.16.14 — 슈퍼 스파이들 팀업(마리아 힐·닉 퓨리)
                { "54022", new[] { "captain-america", "winter-soldier" } },   // Wave 9 — 슈퍼 솔저스 팀업
                { "54023", new[] { "bwid", "winter-soldier" } },   // Wave 9 — 겨울, 과부, 병사, 스파이 팀업(블랙 위도우 영웅 키는 bwid)
                { "52024", new[] { "silk", "spider-man" } },   // Wave 9 — 탐사 보도 팀업(신디 문·피터 파커)
                { "51025", new[] { "black-panther", "black-panther-shuri" } },   // Wave 9 — 팬서의 심장 팀업(티찰라·슈리)
                { "59026", new[] { "hercules", "thor" } },   // Wave 10 — 오래된 라이벌 팀업(헤라클레스·토르)
                { "60031", new[] { "daredevil", "elektra" } },   // Wave 11 — 데어데블·엘렉트라 팀업
                { "60055", new[] { "daredevil", "echo" } },      // Wave 11 — 데어데블·에코 팀업
                { "61027", new[] { "jessica-jones", "luke-cage" } },   // Wave 11 구간 D — 제시카 존스·루크 케이지 팀업
                { "62023", new[] { "iron-fist", "luke-cage" } },       // Wave 11 구간 E — 아이언 피스트·루크 케이지 팀업
                { "62024", new[] { "jessica-jones", "luke-cage" } },   // Wave 11 구간 E — 제시카 존스·루크 케이지 팀업
                { "63027", new[] { "daredevil", "elektra" } },   // Wave 11 구간 F — 데어데블·엘렉트라 팀업(재판)
                { "64024", new[] { "iron-fist", "luke-cage" } },   // Wave 11 구간 G — 아이언 피스트·루크 케이지 팀업(재판)
            };

        public static bool IsTeamUpCard(string code)
        {
            return code != null && TeamUpPairs.ContainsKey(code);
        }

        /// <summary>이 영웅의 덱에 이 팀업 카드를 넣을 수 있는가.</summary>
        public static bool TeamUpHeroMatches(string heroKey, string code)
        {
            if (!IsTeamUpCard(code)) return true;
            return Array.IndexOf(TeamUpPairs[code], heroKey ?? "") >= 0;
        }

        /// <summary>팀업 카드가 요구하는 캐릭터 이름(안내 문구용).</summary>
        public static string TeamUpNames(string code)
        {
            switch (code)
            {
                case "12020": case "13020": return "앤트맨과 와스프";
                case "14018": case "15018": return "퀵실버와 스칼렛 위치";
                case "16020": case "16048": return "그루트와 로켓 라쿤";
                case "22022": return "가모라와 네뷸라";
                case "23024": return "아이언맨과 워 머신";
                case "27019": case "27050": return "그웬 스테이시와 마일스 모랄레스";
                case "32021": case "32050": return "콜로서스와 섀도우캣";
                case "33023": case "34023": return "사이클롭스와 피닉스";
                case "34035": return "피닉스와 스톰";
                case "35023": return "콜로서스와 울버린";
                case "37019": case "38020": return "갬빗과 로그";
                case "40026": case "44031": return "케이블과 데드풀";   // 웨이브7 검수·감사 B — 프레너미
                case "41020": case "42021": return "엔젤과 사일록";   // 웨이브7 감사 B — 비상하는 마음(플레이 판정은 W73SoaringHeartsBlock)
                case "47022": return "주빌리와 울버린";   // 주빌리 팩 검수 — 뜻밖의 콤비
                case "50024": return "마리아 힐과 닉 퓨리";   // v3.16.14 — 슈퍼 스파이들
                case "54022": return "캡틴 아메리카와 윈터 솔저";   // Wave 9 — 슈퍼 솔저스
                case "54023": return "블랙 위도우와 윈터 솔저";   // Wave 9 — 겨울, 과부, 병사, 스파이
                case "52024": return "신디 문과 피터 파커";   // Wave 9 — 탐사 보도
                case "51025": return "블랙 팬서/티찰라와 블랙 팬서/슈리";   // Wave 9 — 팬서의 심장
                case "59026": return "헤라클레스와 토르";   // Wave 10 — 오래된 라이벌
                case "60031": case "63027": return "데어데블과 엘렉트라";   // Wave 11 · 구간 F 재판
                case "60055": return "데어데블과 에코";       // Wave 11
                case "61027": case "62024": return "제시카 존스와 루크 케이지";   // Wave 11 구간 D·E
                case "62023": case "64024": return "아이언 피스트와 루크 케이지";   // Wave 11 구간 E·G 재판
                default: return "";
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  v3.15.17 — 팀업 교체(RRG v1.8 Appendix I p.50, 항목 K)
        //
        //  "If a player's deck includes an identity-specific card that is considered to
        //   'match' an identity chosen by another player during setup, that player may
        //   replace the matching card in their deck with a card with the Team-Up keyword
        //   that names both their own identity and the other player's identity."
        //
        //  · 교체 대상: 내 고유 카드(IdentityOwner == 내 영웅)이면서 고유(Unique)이고,
        //    상대 아이덴티티와 UniqueMatches(기존 v3.15.14 고유 매칭 — 덱 빌딩 검증과 같은 기준).
        //  · 교체 카드: cards.json 본문 "Team-Up (A and B)"에서 두 이름을 읽는다(하드코딩 표 없음).
        //    이름은 히어로명 또는 일상명 중 하나와 같아야 한다("Gwen Stacy and Miles Morales"처럼
        //    일상명으로 적힌 팀업 카드가 있다). 재판본이 둘 있으면 바꾸는 플레이어의 팩 코드를 우선한다.
        //  · 실제 교체(물어보고 1장 바꾸기)는 Duo.cs ApplyTeamUpSwap이 셋업 시점에 한다 —
        //    DeckDefinition은 단일 HeroKey만 가져 상대 정체성을 모르기 때문이다.
        // ══════════════════════════════════════════════════════════════════

        /// <summary>두 영웅을 함께 이름으로 하는 팀업 카드 코드. 없으면 null.</summary>
        public static string FindTeamUpCard(string heroKeyA, string heroKeyB)
        {
            if (string.IsNullOrEmpty(heroKeyA) || string.IsNullOrEmpty(heroKeyB)
                || string.Equals(heroKeyA, heroKeyB, StringComparison.Ordinal)) return null;
            HeroNames(heroKeyA, out string aHero, out string aAlter);
            HeroNames(heroKeyB, out string bHero, out string bAlter);
            if (aHero.Length == 0 || bHero.Length == 0) return null;
            HeroDeckInfo ha = CardDatabase.HeroDeck(heroKeyA);
            string packPrefix = ha != null && !string.IsNullOrEmpty(ha.Hero) && ha.Hero.Length >= 2
                ? ha.Hero.Substring(0, 2) : "";
            string best = null;
            int bestScore = -1;
            var codes = new List<string>(CardDatabase.All.Keys);
            codes.Sort(StringComparer.Ordinal);
            foreach (string code in codes)
            {
                if (!CardDatabase.All.TryGetValue(code, out CardDef d)) continue;
                if (!TryParseTeamUpNames(d.TextEn, out string n1, out string n2)) continue;
                bool ab = (NameEq(n1, aHero) || NameEq(n1, aAlter)) && (NameEq(n2, bHero) || NameEq(n2, bAlter));
                bool ba = (NameEq(n1, bHero) || NameEq(n1, bAlter)) && (NameEq(n2, aHero) || NameEq(n2, aAlter));
                if (!ab && !ba) continue;
                int score = 0;
                if (packPrefix.Length > 0 && code.Length >= 2 && code.Substring(0, 2) == packPrefix) score += 100;
                if (string.Equals(CardDatabase.Canonical(code), code, StringComparison.Ordinal)) score += 10;
                if (score > bestScore) { bestScore = score; best = code; }
            }
            return best;
        }

        /// <summary>덱 코드 목록에서 상대 아이덴티티와 매칭되는 내 고유 카드(교체 대상). 없으면 null.</summary>
        public static string FindTeamUpSwapTarget(string myHeroKey, string otherHeroKey, IEnumerable<string> deckCodes)
        {
            if (string.IsNullOrEmpty(myHeroKey) || string.IsNullOrEmpty(otherHeroKey)
                || string.Equals(myHeroKey, otherHeroKey, StringComparison.Ordinal)
                || deckCodes == null) return null;
            IdentityTitles(otherHeroKey, out string oTitle, out string oAlter);
            if (oTitle.Length == 0) return null;
            foreach (string code in deckCodes)
            {
                if (string.IsNullOrEmpty(code)) continue;
                string canon = CardDatabase.Canonical(code);
                // 고유 카드만 교체 대상이다 — 성향·공용 동료(예: 피닉스 덱의 스톰 동료 34021,
                // 울버린 덱의 콜로서스 동료 35021)는 identity-specific이 아니라 교체할 수 없다.
                if (!string.Equals(IdentityOwner(canon), myHeroKey, StringComparison.Ordinal)) continue;
                if (!CardDatabase.All.TryGetValue(canon, out CardDef d) || !d.Unique) continue;
                if (UniqueMatches(oTitle, "", oAlter, d.En, d.Subname, "")) return code;
            }
            return null;
        }

        /// <summary>영웅의 히어로명·일상명(영문). 없으면 빈 문자열.</summary>
        private static void HeroNames(string heroKey, out string heroName, out string alterName)
        {
            heroName = ""; alterName = "";
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            if (h == null) return;
            if (!string.IsNullOrEmpty(h.Hero) && CardDatabase.All.TryGetValue(h.Hero, out CardDef hd))
                heroName = hd.En ?? "";
            if (!string.IsNullOrEmpty(h.Alter) && CardDatabase.All.TryGetValue(h.Alter, out CardDef ad))
                alterName = ad.En ?? "";
        }

        private static bool NameEq(string a, string b)
        {
            return !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b)
                && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>본문에서 "Team-Up (이름 1 and 이름 2)"를 읽는다. 팀업 카드가 아니면 false.</summary>
        private static bool TryParseTeamUpNames(string textEn, out string name1, out string name2)
        {
            name1 = ""; name2 = "";
            if (string.IsNullOrEmpty(textEn)) return false;
            const string marker = "Team-Up (";
            int start = textEn.IndexOf(marker, StringComparison.Ordinal);
            if (start < 0) return false;
            int open = start + marker.Length;
            int close = textEn.IndexOf(')', open);
            if (close <= open) return false;
            string inside = textEn.Substring(open, close - open);
            int and = inside.IndexOf(" and ", StringComparison.Ordinal);
            if (and <= 0 || and + 5 >= inside.Length) return false;
            name1 = inside.Substring(0, and).Trim();
            name2 = inside.Substring(and + 5).Trim();
            return name1.Length > 0 && name2.Length > 0;
        }

        /// <summary>가모라 — 주 성향 외의 공격/저지 이벤트를 최대 6장까지 넣을 수 있다(18001b).</summary>
        public static bool IsGamora(string heroKey)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            return h != null && h.Key == heroKey && h.Hero == "18001a";
        }

        public const int GamoraOffAspectLimit = 6;

        /// <summary>
        /// v3.7 (4-2) — 아담 워록(21031b): 덱은 4개 성향의 카드를 같은 수만큼 포함해야 하고,
        /// 아담 워록 카드가 아닌 카드는 1장까지만 넣을 수 있다.
        /// </summary>
        public static bool IsAdamWarlock(string heroKey)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            return h != null && h.Key == heroKey && h.Hero == "21031a";
        }

        /// <summary>아담 워록의 고유 카드(시그니처 15장 — 세트 `warlock`)인가.</summary>
        public static bool IsAdamSignature(string code)
        {
            if (!CardDatabase.All.TryGetValue(code, out CardDef d)) return false;
            return d.Set == "warlock";
        }

        /// <summary>아담 워록 덱에 넣을 수 있는 4개 성향인가.</summary>
        public static bool IsAdamAspect(Faction f)
        {
            return f == Faction.Justice || f == Faction.Leadership || f == Faction.Aggression || f == Faction.Protection;
        }

        /// <summary>지금 담긴 카드로 주 성향을 정한다(저장 키가 없을 때만) — 가모라는 장수가 가장 많은 성향.</summary>
        public static Faction PrimaryAspectOf(DeckDefinition deck)
        {
            if (deck == null) return Faction.Basic;
            if (IsGamora(deck.HeroKey))
            {
                Faction best = Faction.Basic;
                int bestN = 0;
                foreach (Faction f in new[] { Faction.Justice, Faction.Leadership, Faction.Aggression, Faction.Protection })
                {
                    int n = deck.AspectCount(f);
                    if (n > bestN) { bestN = n; best = f; }
                }
                if (bestN > 0) return best;
            }
            foreach (DeckEntry e in deck.Cards)
            {
                if (!CardDatabase.All.TryGetValue(e.Code, out CardDef d)) continue;
                if (d.Faction != Faction.Basic) return d.Faction;
            }
            return Faction.Basic;
        }

        /// <summary>가모라 덱에서 '타 성향 공격/저지 이벤트'로 허용되는 카드인가.</summary>
        public static bool IsGamoraAllowedOffAspect(CardDef d)
        {
            if (d == null) return false;
            if (d.Kind != CardType.Event) return false;
            string t = d.Traits ?? "";
            return TraitsContain(t, "Attack") || TraitsContain(t, "Thwart");
        }

        /// <summary>가모라 덱에 지금 들어 있는 타 성향 공격/저지 이벤트 수.</summary>
        public static int GamoraOffAspectCount(DeckDefinition deck)
        {
            if (deck == null) return 0;
            Faction main = deck.Aspect;
            int n = 0;
            foreach (DeckEntry e in deck.Cards)
            {
                if (!CardDatabase.All.TryGetValue(e.Code, out CardDef d)) continue;
                if (d.Faction == Faction.Basic || d.Faction == main) continue;
                if (IsGamoraAllowedOffAspect(d)) n += e.Count;
            }
            return n;
        }

        /// <summary>마리아 힐 — 타 성향 [[S.H.I.E.L.D.]] 서포트 3종까지 최대 장수 허용(50001b).</summary>
        public static bool IsMariaHill(string heroKey)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            return h != null && h.Key == heroKey && h.Hero == "50001a";
        }

        public const int MariaOffAspectSupportLimit = 3;

        /// <summary>원더맨 — 인쇄된 [energy] 자원이 있는 이벤트를 성향 무관하게 넣을 수 있다(58001b).</summary>
        public static bool IsWonderManDeck(string heroKey)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            return h != null && h.Key == heroKey && h.Hero == "58001a";
        }

        /// <summary>원더맨 덱에서 성향을 무시하고 넣을 수 있는 카드인가(인쇄 [energy] 이벤트).</summary>
        public static bool IsWonderManAllowedOffAspect(CardDef d)
        {
            return Game.W105DeckbuildingAllows(d);
        }

        /// <summary>마리아 힐 덱에서 '타 성향 S.H.I.E.L.D. 서포트'로 허용되는 카드인가.</summary>
        public static bool IsMariaAllowedOffAspect(CardDef d)
        {
            if (d == null) return false;
            if (d.Kind != CardType.Support) return false;
            return TraitsContain(d.Traits ?? "", "S.H.I.E.L.D.");
        }

        /// <summary>마리아 힐 덱에 지금 들어 있는 타 성향 S.H.I.E.L.D. 서포트 종류 수(카드 종류 기준).</summary>
        public static int MariaOffAspectSupportKinds(DeckDefinition deck)
        {
            if (deck == null) return 0;
            Faction main = deck.Aspect;
            var kinds = new HashSet<string>(StringComparer.Ordinal);
            foreach (DeckEntry e in deck.Cards)
            {
                if (!CardDatabase.All.TryGetValue(e.Code, out CardDef d)) continue;
                if (d.Faction == Faction.Basic || d.Faction == main) continue;
                if (IsMariaAllowedOffAspect(d)) kinds.Add(e.Code);
            }
            return kinds.Count;
        }

        private static bool TraitsContain(string traits, string want)
        {
            return MarvelChampionsPC.Engine.Game.TraitsContain(traits, want);
        }

        /// <summary>
        /// 성향 규칙만으로 이 카드를 넣을 수 없는 이유(넣을 수 있으면 null).
        /// 덱 빌더 흑백 표시(모바일 풀 카드)와 실제 담기 차단이 같은 판정을 쓰게 분리했다.
        /// 다중 성향 영웅 예외(스파이더우먼 2성향·아담 워록 4성향·가모라/마리아 힐/
        /// 사이클롭스/케이블/원더맨 타 성향 허용)도 여기서 한 번에 판정한다.
        /// </summary>
        public static string AspectBlockReason(DeckDefinition deck, CardDef d)
        {
            if (deck == null || d == null) return null;
            if (IsAdamWarlock(deck.HeroKey))
            {
                // 4개 성향을 모두 쓸 수 있고, 성향을 바꾸라고 묻지 않는다(덱이 초기화되던 버그 수정).
                if (d.Faction != Faction.Basic && !IsAdamAspect(d.Faction))
                    return $"{d.Ko}: 아담 워록은 정·지·공·보 4개 성향 카드만 넣을 수 있습니다.";
                return null;
            }
            if (IsDoubleAgent(deck.HeroKey))
            {
                if (d.Faction != Faction.Basic && d.Faction != Faction.Hero && d.Faction != Faction.Encounter)
                {
                    List<Faction> used = deck.AspectsUsed;
                    if (!used.Contains(d.Faction) && used.Count >= 2)
                        return $"스파이더우먼은 성향을 두 개만 씁니다. 지금은 {FactionKo(used[0])}·{FactionKo(used[1])}입니다.";
                }
                return null;
            }
            Faction aspect = deck.Aspect;
            if (IsCyclops(deck.HeroKey) && IsAnyAspectXMenAlly(d)) return null;
            if (IsCableDeck(deck.HeroKey) && d.Kind == CardType.PlayerSideScheme) return null;
            if (IsWonderManDeck(deck.HeroKey) && IsWonderManAllowedOffAspect(d)) return null;
            if (d.Faction == Faction.Basic || aspect == Faction.Basic || d.Faction == aspect) return null;
            if (IsGamora(deck.HeroKey) && IsGamoraAllowedOffAspect(d))
            {
                int used = GamoraOffAspectCount(deck);
                if (used + 1 > GamoraOffAspectLimit)
                    return $"가모라는 타 성향 공격/저지 이벤트를 최대 {GamoraOffAspectLimit}장까지 넣을 수 있습니다. (현재 {used}장)";
                return null;
            }
            if (IsMariaHill(deck.HeroKey) && IsMariaAllowedOffAspect(d))
            {
                // v3.16.14 — 마리아 힐(50001b): 타 성향 S.H.I.E.L.D. 서포트 3종까지.
                int kinds = MariaOffAspectSupportKinds(deck);
                if (deck.CountOf(d.Code) == 0 && kinds + 1 > MariaOffAspectSupportLimit)
                    return $"마리아 힐은 타 성향 S.H.I.E.L.D. 서포트를 최대 {MariaOffAspectSupportLimit}종까지 넣을 수 있습니다. (현재 {kinds}종)";
                return null;
            }
            return $"이 덱은 {FactionKo(aspect)} 성향입니다. {FactionKo(d.Faction)} 카드를 넣으려면 성향을 바꿔야 합니다.";
        }

        /// <summary>지금 덱에 이 카드를 1장 더 넣을 수 없는 이유(넣을 수 있으면 null).</summary>
        public static string AddBlockReason(DeckDefinition deck, string code)
        {
            return AddBlockReason(deck, code, null);
        }

        /// <summary>progress 를 주면 미해금 팩 카드를 막는다.</summary>
        public static string AddBlockReason(DeckDefinition deck, string code, Progress progress)
        {
            if (deck == null) return "덱이 없습니다.";
            code = CardDatabase.Canonical(code);
            if (!CardDatabase.All.TryGetValue(code, out CardDef d)) return "알 수 없는 카드입니다.";
            string locked = LockedReason(progress, code);
            if (locked != null) return $"카드 풀에 없습니다 — {locked}.";
            // v3.13.11 — 영웅 고유 카드는 그 영웅의 덱에 자동으로 들어간다(다른 영웅은 쓸 수 없다).
            string owner = IdentityOwner(code);
            if (owner != null)
            {
                if (owner == deck.HeroKey) return $"{d.Ko}: 영웅 고유 카드라 자동으로 포함됩니다.";
                HeroDeckInfo oh = CardDatabase.HeroDeck(owner);
                string ownerKo = oh != null && oh.Key == owner && !string.IsNullOrEmpty(oh.Ko) ? oh.Ko : "다른 영웅";
                return $"{d.Ko}: {ownerKo} 전용 고유 카드입니다.";
            }
            if (!IsBuildable(d)) return $"{Josa.Eun(d.Ko)} 덱에 넣을 수 없는 카드입니다.";
            // v3.12 — 팀업 카드는 그 두 캐릭터 중 한 명이 아이덴티티인 영웅만 넣을 수 있다.
            if (!TeamUpHeroMatches(deck.HeroKey, code))
                return $"{d.Ko}: 팀업({TeamUpNames(code)}) 카드는 이 영웅의 덱에 넣을 수 없습니다.";
            int have = deck.CountOf(code);
            int limit = LimitOf(d);
            // v3.7 (4-2) — 아담 워록: 아담 워록 카드가 아닌 카드는 1장까지만.
            if (IsAdamWarlock(deck.HeroKey) && !IsAdamSignature(code)) limit = Math.Min(limit, 1);
            if (have >= limit)
                return d.Unique
                    ? $"{Josa.Eun(d.Ko)} 고유 카드라 1장만 넣을 수 있습니다."
                    : $"{Josa.Eun(d.Ko)} 덱당 최대 {limit}장입니다.";
            // v3.15.14 — RRG Unique Icon(p45): 아이덴티티나 이미 담긴 고유 카드와 매칭되면 담을 수 없다.
            if (d.Unique)
            {
                string uniqueBlock = UniqueMatchBlockReason(deck, d);
                if (uniqueBlock != null) return uniqueBlock;
            }
            string aspectBlock = AspectBlockReason(deck, d);
            if (aspectBlock != null) return aspectBlock;
            if (deck.EntryTotal >= MaxEntries)
                return $"덱은 최대 {MaxSize}장까지입니다.";
            return null;
        }

        /// <summary>
        /// 뮤턴트 제네시스 역할 빌딩 후보 — 역할의 두 성향에서 이벤트·업그레이드를
        /// 각각 최대 1장 골라 덱에 얹는다(원작 Role-Building). 덱빌딩 풀과 같은
        /// 기준이라 해금된 팩 카드만, 영웅 전용(고유) 성향 카드는 빼고, 팀업은
        /// 그 영웅이 낄 수 있을 때만, 이미 덱에 든 카드와 고유 매칭으로 막히는
        /// 카드는 후보에서 뺀다. 얹은 카드는 덱 장수 계산 밖에 있어 최대 장수
        /// 제한은 보지 않는다.
        /// </summary>
        public static List<CardDef> RoleBuildCandidates(string heroKey, IEnumerable<Faction> aspects,
                                                        IEnumerable<string> deckCodes, Progress progress)
        {
            var aspectSet = new HashSet<Faction>(aspects ?? Enumerable.Empty<Faction>());
            var inDeck = new HashSet<string>(StringComparer.Ordinal);
            var probe = new DeckDefinition { HeroKey = heroKey ?? "" };
            foreach (string code in deckCodes ?? Enumerable.Empty<string>())
            {
                string canon = CardDatabase.Canonical(code);
                inDeck.Add(canon);
                DeckEntry e = probe.Cards.FirstOrDefault(x => x.Code == canon);
                if (e == null) probe.Cards.Add(new DeckEntry(canon, 1));
                else e.Count++;
            }
            var list = new List<CardDef>();
            foreach (CardDef d in Pool(progress))
            {
                if (!aspectSet.Contains(d.Faction)) continue;
                if (d.Kind != CardType.Event && d.Kind != CardType.Upgrade) continue;
                // 스파이더우먼 고유 이벤트처럼 성향으로 인쇄된 영웅 전용 카드는 제외.
                if (IsIdentitySpecific(d)) continue;
                if (!TeamUpHeroMatches(heroKey, d.Code)) continue;
                // 원작: 덱에 이미 든 카드는 얹지 않는다.
                if (inDeck.Contains(d.Code)) continue;
                if (d.Unique && UniqueMatchBlockReason(probe, d) != null) continue;
                list.Add(d);
            }
            list.Sort((a, b) =>
            {
                int ca = a.Cost < 0 ? 99 : a.Cost, cb = b.Cost < 0 ? 99 : b.Cost;
                if (ca != cb) return ca.CompareTo(cb);
                return string.CompareOrdinal(a.Ko ?? "", b.Ko ?? "");
            });
            return list;
        }

        /// <summary>성향을 바꾸면 제거되는 카드(지금 성향과 다른 성향 카드) 목록.</summary>
        public static List<DeckEntry> CardsOfOtherAspects(DeckDefinition deck, Faction newAspect)
        {
            var list = new List<DeckEntry>();
            if (deck == null) return list;
            var sig = new HashSet<string>(StringComparer.Ordinal);
            try { foreach (DeckEntry e in Signature(deck.HeroKey)) sig.Add(e.Code); } catch { }
            foreach (DeckEntry e in deck.Cards)
            {
                if (sig.Contains(e.Code)) continue;
                if (!CardDatabase.All.TryGetValue(e.Code, out CardDef d)) continue;
                if (d.Faction == Faction.Basic || d.Faction == Faction.Hero ||
                    d.Faction == Faction.Encounter) continue;
                // 가모라의 타 성향 공격/저지 이벤트는 성향을 바꿔도 남는다.
                if (IsGamora(deck.HeroKey) && IsGamoraAllowedOffAspect(d)) continue;
                // v3.12 — 사이클롭스의 [[엑스맨]] 동료는 성향을 바꿔도 남는다.
                if (IsCyclops(deck.HeroKey) && IsAnyAspectXMenAlly(d)) continue;
                // 웨이브7 검수(40001b) — 케이블의 플레이어 부가 음모는 성향을 바꿔도 남는다.
                if (IsCableDeck(deck.HeroKey) && d.Kind == CardType.PlayerSideScheme) continue;
                // v3.16.14 — 마리아 힐의 타 성향 S.H.I.E.L.D. 서포트는 성향을 바꿔도 남는다.
                if (IsMariaHill(deck.HeroKey) && IsMariaAllowedOffAspect(d)) continue;
                // Wave 10 — 원더맨의 인쇄 [energy] 이벤트는 성향을 바꿔도 남는다.
                if (IsWonderManDeck(deck.HeroKey) && IsWonderManAllowedOffAspect(d)) continue;
                if (newAspect == Faction.Basic || d.Faction != newAspect) list.Add(e);
            }
            return list;
        }

        /// <summary>다른 성향 탭을 눌렀을 때 확인창이 필요한가 — 바꿀 때 빠지는 카드 장수.
        /// 스파이더우먼(2성향)·아담 워록(4성향)은 탭이 풀 보기일 뿐이라 0이다.</summary>
        public static int AspectSwitchRemoveCount(DeckDefinition deck, Faction newAspect)
        {
            if (deck == null || newAspect == Faction.Basic || newAspect == Faction.Hero ||
                newAspect == Faction.Encounter) return 0;
            if (IsDoubleAgent(deck.HeroKey) || IsAdamWarlock(deck.HeroKey)) return 0;
            if (deck.Aspect == Faction.Basic || deck.Aspect == newAspect) return 0;
            int n = 0;
            foreach (DeckEntry e in CardsOfOtherAspects(deck, newAspect)) n += e.Count;
            return n;
        }

        /// <summary>성향 변경 실행 — 기존 성향 카드를 빼고 새 성향으로 고정한다.
        /// 공용·고유·예외 허용 카드는 남는다. 빠진 장수를 돌려준다.</summary>
        public static int SwitchAspect(DeckDefinition deck, Faction newAspect)
        {
            if (deck == null || newAspect == Faction.Basic || newAspect == Faction.Hero ||
                newAspect == Faction.Encounter) return 0;
            if (IsDoubleAgent(deck.HeroKey) || IsAdamWarlock(deck.HeroKey)) return 0;
            int removed = 0;
            foreach (DeckEntry e in CardsOfOtherAspects(deck, newAspect).ToList())
            {
                removed += e.Count;
                deck.Set(e.Code, 0);
            }
            deck.AspectKey = DeckDefinition.AspectKeyOf(newAspect);
            return removed;
        }

        /// <summary>덱 편집 검색 — 이름(한/영)·본문(한/영)·부스트 본문·특성(한/영/옛 표기)·종류·성향.
        /// 특성 데이터는 영문("Item. Tech.")이라 이름·본문만 보면 "테크"가 걸리지 않았다(2026-12-26).</summary>
        public static bool SearchMatches(CardDef d, string query)
        {
            if (d == null) return false;
            string q = (query ?? "").Trim().Trim('[', ']');
            if (q.Length == 0) return true;
            bool Hit(string v) => !string.IsNullOrEmpty(v) &&
                v.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
            if (Hit(d.Ko) || Hit(d.En) || Hit(d.Text) || Hit(d.TextEn) ||
                Hit(d.BoostText) || Hit(d.BoostTextEn) || Hit(d.Traits) ||
                Hit(d.TypeName) || Hit(d.FactionName) || Hit(d.Code)) return true;
            foreach (string t in Game.TraitList(d.Traits))
                foreach (string term in Game.TraitSearchTerms(t))
                    if (Hit(term)) return true;
            return false;
        }

        public static DeckCheck Check(DeckDefinition deck)
        {
            return Check(deck, null);
        }

        /// <summary>progress 를 주면 미해금 팩 카드를 문제로 표시한다(v1.8.1).</summary>
        public static DeckCheck Check(DeckDefinition deck, Progress progress)
        {
            var r = new DeckCheck { Total = deck == null ? 0 : deck.Total, Aspect = deck == null ? "공용" : deck.AspectName };
            if (deck == null) { r.Problems.Add("덱이 없습니다."); return r; }
            HeroDeckInfo heroInfo = CardDatabase.HeroDeck(deck.HeroKey);
            if (heroInfo == null) r.Problems.Add("알 수 없는 영웅입니다.");
            // v3.15.14 — RRG Identity-Specific Card(p23)·Appendix I(p50): 고유 세트는 정확히 15장이다.
            //  (현재 데이터 43명 전원 15장이라, 이 검사는 데이터가 깨졌을 때만 울린다.)
            else if (deck.SignatureTotal != 15)
                r.Problems.Add($"영웅 고유 카드가 15장이 아닙니다 (현재 {deck.SignatureTotal}장).");

            if (r.Total < MinSize) r.Problems.Add($"{MinSize}장보다 적습니다 ({r.Total}장).");
            else if (r.Total > MaxSize) r.Problems.Add($"{MaxSize}장을 넘었습니다 ({r.Total}장).");

            Faction aspect = deck.Aspect;
            List<Faction> doubleUsed = deck.IsDoubleAgent ? deck.AspectsUsed : null;
            if (IsAdamWarlock(deck.HeroKey))
            {
                int j = deck.AspectCount(Faction.Justice), l = deck.AspectCount(Faction.Leadership);
                int a = deck.AspectCount(Faction.Aggression), p = deck.AspectCount(Faction.Protection);
                if (j == 0 || l == 0 || a == 0 || p == 0)
                    r.Problems.Add($"아담 워록: 4개 성향(정의 {j}·지휘 {l}·공격 {a}·보호 {p})을 모두 넣어야 합니다");
                else if (j != l || l != a || a != p)
                    r.Problems.Add($"아담 워록: 4개 성향의 장수가 같아야 합니다 (정의 {j}·지휘 {l}·공격 {a}·보호 {p})");
                // v3.15.12 — C24: "아담 워록 카드가 아닌 카드는 1장까지만"도 검사한다.
                foreach (DeckEntry e in deck.Cards)
                {
                    if (e.Count <= 1) continue;
                    if (!CardDatabase.All.TryGetValue(e.Code, out CardDef ad)) continue;
                    if (ad.Faction == Faction.Hero) continue;   // 아담 워록 본인의 카드(히어로 세트)
                    r.Problems.Add($"{ad.Ko}: 아담 워록은 아담 워록 카드가 아닌 카드를 2장 이상 넣을 수 없습니다");
                }
            }
            if (deck.IsDoubleAgent)
            {
                // 이중 요원 — 두 성향을 고르고, 두 성향의 장수가 정확히 같아야 한다.
                if (doubleUsed.Count != 2)
                    r.Problems.Add(doubleUsed.Count == 0 ? "성향 두 개를 골라야 합니다." : "성향을 두 개 골라야 합니다.");
                else
                {
                    int a = deck.AspectCount(doubleUsed[0]);
                    int b = deck.AspectCount(doubleUsed[1]);
                    if (a != b)
                        r.Problems.Add($"{FactionKo(doubleUsed[0])} {a}장 · {FactionKo(doubleUsed[1])} {b}장 — 두 성향의 장수가 같아야 합니다.");
                }
            }
            foreach (DeckEntry e in deck.Cards)
            {
                if (!CardDatabase.All.TryGetValue(e.Code, out CardDef d)) { r.Problems.Add($"알 수 없는 카드 {e.Code}"); continue; }
                if (!IsBuildable(d)) { r.Problems.Add($"{d.Ko}: 덱에 넣을 수 없는 카드"); continue; }
                string locked = LockedReason(progress, e.Code);
                if (locked != null) { r.Problems.Add($"{d.Ko}: {locked}"); continue; }
                if (!TeamUpHeroMatches(deck.HeroKey, e.Code))
                    r.Problems.Add($"{d.Ko}: 팀업({TeamUpNames(e.Code)}) 카드는 이 영웅의 덱에 넣을 수 없습니다");
                if (deck.IsDoubleAgent)
                {
                    if (d.Faction != Faction.Basic && !doubleUsed.Contains(d.Faction))
                        r.Problems.Add($"{d.Ko}: {FactionKo(d.Faction)} 카드가 두 성향 밖에 있습니다");
                }
                else if (IsCyclops(deck.HeroKey) && IsAnyAspectXMenAlly(d)) { /* 사이클롭스 — 성향 무관 엑스맨 */ }
                else if (IsCableDeck(deck.HeroKey) && d.Kind == CardType.PlayerSideScheme) { /* 웨이브7 검수(40001b) — 케이블 성향 무관 플레이어 부가 음모 */ }
                else if (IsWonderManDeck(deck.HeroKey) && IsWonderManAllowedOffAspect(d)) { /* Wave 10 — 원더맨 인쇄 [energy] 이벤트 성향 무관 */ }
                else if (d.Faction != Faction.Basic && aspect != Faction.Basic && d.Faction != aspect)
                {
                    if (IsAdamWarlock(deck.HeroKey) && IsAdamAspect(d.Faction)) { /* 아담 워록은 4개 성향 모두 허용 */ }
                    else if (!(IsGamora(deck.HeroKey) && IsGamoraAllowedOffAspect(d)) &&
                             !(IsMariaHill(deck.HeroKey) && IsMariaAllowedOffAspect(d)))
                        r.Problems.Add($"{d.Ko}: {FactionKo(d.Faction)} 카드가 섞여 있습니다");
                }
                int limit = LimitOf(d);
                if (IsAdamWarlock(deck.HeroKey) && !IsAdamSignature(e.Code)) limit = Math.Min(limit, 1);
                if (e.Count > limit) r.Problems.Add($"{d.Ko}: 최대 {limit}장 (현재 {e.Count}장)");
            }
            if (IsGamora(deck.HeroKey))
            {
                int off = GamoraOffAspectCount(deck);
                if (off > GamoraOffAspectLimit)
                    r.Problems.Add($"가모라: 타 성향 공격/저지 이벤트 {off}장 — 최대 {GamoraOffAspectLimit}장");
            }
            if (IsMariaHill(deck.HeroKey))
            {
                int kinds = MariaOffAspectSupportKinds(deck);
                if (kinds > MariaOffAspectSupportLimit)
                    r.Problems.Add($"마리아 힐: 타 성향 S.H.I.E.L.D. 서포트 {kinds}종 — 최대 {MariaOffAspectSupportLimit}종");
            }
            // v3.15.14 — RRG Unique Icon(p45)·Appendix I(p50): 매칭되는 고유 카드는 덱에 2장 이상 넣을 수 없다(아이덴티티 포함).
            //  고유 15장(자동 포함)과 성향·공용 항목을 합쳐 검사한다. 같은 코드의 중복은 위 장수 검사에서 이미 걸러진다.
            if (heroInfo != null)
            {
                IdentityTitles(deck.HeroKey, out string idTitle, out string idAlter);
                var uniques = new List<KeyValuePair<string, CardDef>>();
                var seenUnique = new HashSet<string>(StringComparer.Ordinal);
                foreach (DeckEntry e in Signature(deck.HeroKey))
                {
                    if (!seenUnique.Add(e.Code)) continue;
                    if (CardDatabase.All.TryGetValue(e.Code, out CardDef sd) && sd.Unique)
                        uniques.Add(new KeyValuePair<string, CardDef>(e.Code, sd));
                }
                foreach (DeckEntry e in deck.Cards)
                {
                    if (!seenUnique.Add(e.Code)) continue;
                    if (CardDatabase.All.TryGetValue(e.Code, out CardDef ed) && ed.Unique)
                        uniques.Add(new KeyValuePair<string, CardDef>(e.Code, ed));
                }
                foreach (KeyValuePair<string, CardDef> u in uniques)
                {
                    if (idTitle.Length > 0 && UniqueMatches(idTitle, "", idAlter, u.Value.En, u.Value.Subname, ""))
                        r.Problems.Add($"{u.Value.Ko}: 아이덴티티와 매칭되는 고유 카드라 덱에 넣을 수 없습니다");
                }
                for (int i = 0; i < uniques.Count; i++)
                {
                    for (int j = i + 1; j < uniques.Count; j++)
                    {
                        CardDef a = uniques[i].Value, b = uniques[j].Value;
                        if (UniqueMatches(a.En, a.Subname, "", b.En, b.Subname, ""))
                            r.Problems.Add($"{a.Ko} / {b.Ko}: 매칭되는 고유 카드라 함께 넣을 수 없습니다");
                    }
                }
            }
            r.Valid = r.Problems.Count == 0;
            return r;
        }
    }

    /// <summary>decks/*.json 저장·불러오기.</summary>
    public static class DeckStore
    {
        public static string DefaultDirectory
        {
            // 실행 파일 옆 decks 폴더(단일 EXE 임시 추출 폴더가 아니다 — SavePaths 참고).
            get { return Path.Combine(SavePaths.ExeDirectory, "decks"); }
        }

        private static string Dir(string dir)
        {
            string d = string.IsNullOrEmpty(dir) ? DefaultDirectory : dir;
            if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            return d;
        }

        public static string FileName(DeckDefinition deck)
        {
            string name = deck.Name ?? "";
            var sb = new System.Text.StringBuilder();
            foreach (char ch in name)
            {
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
                else if (ch == ' ' || ch == '-' || ch == '_') sb.Append('_');
            }
            string slug = sb.ToString().Trim('_');
            if (slug.Length == 0) slug = "deck";
            if (slug.Length > 40) slug = slug.Substring(0, 40);
            return slug + ".json";
        }

        /// <summary>
        /// 덱 저장. existingPath 가 있으면(기존 덱을 열어 수정한 경우) 이름을 바꿨어도
        /// 그 파일에 그대로 덮어쓴다 — 이름으로 새 파일을 만들어 옛 덱이 남지 않게.
        /// existingPath 가 없으면(새 덱·가져오기) 새 파일로 추가하되, 같은 이름의
        /// 파일이 이미 있으면 _2, _3 … 을 붙여 다른 덱을 덮어쓰지 않는다.
        /// </summary>
        public static string Save(DeckDefinition deck, string dir = null, string existingPath = null)
        {
            string d = Dir(dir);
            string path = null;
            if (!string.IsNullOrEmpty(existingPath))
            {
                try
                {
                    string full = Path.GetFullPath(existingPath);
                    string parent = Path.GetDirectoryName(full);
                    if (string.Equals(parent, Path.GetFullPath(d), StringComparison.OrdinalIgnoreCase)
                        && string.Equals(Path.GetExtension(full), ".json", StringComparison.OrdinalIgnoreCase))
                        path = full;
                }
                catch { path = null; }
            }
            if (path == null)
            {
                path = Path.Combine(d, FileName(deck));
                if (File.Exists(path))
                {
                    string stem = Path.GetFileNameWithoutExtension(path);
                    for (int i = 2; ; i++)
                    {
                        string cand = Path.Combine(d, stem + "_" + i + ".json");
                        if (!File.Exists(cand)) { path = cand; break; }
                    }
                }
            }
            using (var stream = File.Create(path))
            using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                w.WriteStartObject();
                w.WriteString("name", deck.Name);
                w.WriteString("hero", deck.HeroKey);
                w.WriteNumber("total", deck.Total);
                w.WriteString("aspect", deck.AspectName);
                if (!string.IsNullOrEmpty(deck.AspectKey)) w.WriteString("aspectKey", deck.AspectKey);
                w.WriteString("savedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                w.WriteStartArray("cards");
                foreach (DeckEntry e in deck.Cards)
                {
                    w.WriteStartObject();
                    w.WriteString("code", e.Code);
                    w.WriteNumber("n", e.Count);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            return path;
        }


        /// <summary>
        /// 멀티 M-4 — 게스트가 지참한 덱 JSON을 엄격히 검증한다.
        /// 형식은 DeckStore.Save와 같다: { name, hero, aspectKey, cards:[{code,n}] }
        /// (cards는 영웅 고유 15장을 뺀 성향·공용 항목만 담는다).
        /// 로컬 Load와 달리 알 수 없는 영웅을 기본 영웅으로 바꾸거나 깨진 항목을
        /// 조용히 건너뛰지 않는다 — 전부 문제 목록으로 돌려줘 호스트가 거절할 수 있게 한다.
        /// expectedHeroKey를 주면 선택한 영웅과 덱 영웅이 같은지도 본다.
        /// progress를 주면 게스트 본인 해금(M-18) 기준으로 미해금 카드도 문제로 표시한다.
        /// </summary>
        public static DeckCheck ParseGuestDeckJson(string json, out DeckDefinition deck,
                                                   string expectedHeroKey = null, Progress progress = null)
        {
            deck = null;
            var r = new DeckCheck();
            if (string.IsNullOrWhiteSpace(json)) { r.Problems.Add("덱 JSON이 비어 있습니다."); return r; }
            JsonDocument doc;
            try { doc = JsonDocument.Parse(json); }
            catch (Exception ex) { r.Problems.Add("덱 JSON을 읽을 수 없습니다: " + ex.Message); return r; }
            using (doc)
            {
                JsonElement root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                { r.Problems.Add("덱 JSON 최상위가 객체가 아닙니다."); return r; }
                string hero = Str(root, "hero");
                if (string.IsNullOrEmpty(hero)) r.Problems.Add("덱 JSON에 영웅(hero)이 없습니다.");
                else if (CardDatabase.HeroDeck(hero) == null) r.Problems.Add($"알 수 없는 영웅입니다: {hero}");
                else if (!string.IsNullOrEmpty(expectedHeroKey) && hero != expectedHeroKey)
                    r.Problems.Add($"선택한 영웅({expectedHeroKey})과 덱 영웅({hero})이 다릅니다.");
                if (!root.TryGetProperty("cards", out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
                { r.Problems.Add("덱 JSON에 카드 목록(cards)이 없습니다."); return r; }

                deck = new DeckDefinition
                {
                    Name = Str(root, "name"),
                    HeroKey = hero,
                    AspectKey = Str(root, "aspectKey")
                };
                if (string.IsNullOrEmpty(deck.Name)) deck.Name = "게스트 덱";
                foreach (JsonElement e in arr.EnumerateArray())
                {
                    if (e.ValueKind != JsonValueKind.Object)
                    { r.Problems.Add("카드 항목이 객체가 아닙니다."); continue; }
                    string code = Str(e, "code");
                    if (string.IsNullOrEmpty(code)) { r.Problems.Add("카드 코드가 없는 항목이 있습니다."); continue; }
                    if (!e.TryGetProperty("n", out JsonElement ne) || ne.ValueKind != JsonValueKind.Number ||
                        !ne.TryGetInt32(out int n))
                    { r.Problems.Add($"{code}: 장수(n)가 정수가 아닙니다."); continue; }
                    if (n <= 0) { r.Problems.Add($"{code}: 장수는 1 이상이어야 합니다 (현재 {n})."); continue; }
                    // 재판 카드는 대표 카드로 모은다(로컬 Load와 같은 규칙).
                    code = CardDatabase.Canonical(code);
                    if (!CardDatabase.All.ContainsKey(code))
                    { r.Problems.Add($"알 수 없는 카드 {code}"); continue; }
                    deck.Set(code, deck.CountOf(code) + n);
                }
                if (string.IsNullOrEmpty(deck.AspectKey) && !deck.IsDoubleAgent)
                    deck.AspectKey = DeckDefinition.AspectKeyOf(DeckRules.PrimaryAspectOf(deck));
                DeckCheck chk = DeckRules.Check(deck, progress);
                r.Total = chk.Total;
                r.Aspect = chk.Aspect;
                foreach (string prob in chk.Problems)
                    if (!r.Problems.Contains(prob)) r.Problems.Add(prob);
                r.Valid = r.Problems.Count == 0;
                return r;
            }
        }

        public static DeckDefinition Load(string path)
        {
            using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path)))
            {
                JsonElement root = doc.RootElement;
                var deck = new DeckDefinition
                {
                    Name = Str(root, "name"),
                    HeroKey = Str(root, "hero"),
                    AspectKey = Str(root, "aspectKey")
                };
                if (string.IsNullOrEmpty(deck.Name)) deck.Name = Path.GetFileNameWithoutExtension(path);
                if (string.IsNullOrEmpty(deck.HeroKey) || CardDatabase.HeroDeck(deck.HeroKey) == null)
                    deck.HeroKey = "spider-man";
                if (root.TryGetProperty("cards", out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement e in arr.EnumerateArray())
                    {
                        string code = Str(e, "code");
                        int n = e.TryGetProperty("n", out JsonElement ne) && ne.ValueKind == JsonValueKind.Number ? ne.GetInt32() : 1;
                        if (string.IsNullOrEmpty(code)) continue;
                        // 재판 카드로 저장된 옛 덱은 대표 카드 하나로 모는다(v1.8.1).
                        code = CardDatabase.Canonical(code);
                        deck.Set(code, deck.CountOf(code) + n);
                    }
                }
                // v3.7 (3-4) — 옛 덱 파일(aspectKey 없음)은 지금 담긴 성향으로 한 번 정해 둔다.
                //  가모라 덱은 장수가 가장 많은 성향을 주 성향으로 본다(예전 방식 그대로).
                if (string.IsNullOrEmpty(Str(root, "aspectKey")) && !deck.IsDoubleAgent)
                    deck.AspectKey = DeckDefinition.AspectKeyOf(DeckRules.PrimaryAspectOf(deck));
                return deck;
            }
        }

        /// <summary>저장된 덱 목록(최근 저장 순).</summary>
        public static List<SavedDeck> List(string dir = null)
        {
            var list = new List<SavedDeck>();
            string d = string.IsNullOrEmpty(dir) ? DefaultDirectory : dir;
            if (!Directory.Exists(d)) return list;
            foreach (string path in Directory.GetFiles(d, "*.json"))
            {
                try
                {
                    DeckDefinition deck = Load(path);
                    list.Add(new SavedDeck
                    {
                        Path = path,
                        Deck = deck,
                        Name = deck.Name,
                        HeroKey = deck.HeroKey,
                        Total = deck.Total,
                        Check = DeckRules.Check(deck),
                        SavedAt = File.GetLastWriteTime(path)
                    });
                }
                catch (Exception) { /* 깨진 파일은 건너뛴다 */ }
            }
            list.Sort((a, b) => b.SavedAt.CompareTo(a.SavedAt));
            return list;
        }

        public static void Delete(string path)
        {
            if (File.Exists(path)) File.Delete(path);
        }

        private static string Str(JsonElement e, string name)
        {
            if (!e.TryGetProperty(name, out JsonElement v) || v.ValueKind != JsonValueKind.String) return "";
            return v.GetString() ?? "";
        }

        /// <summary>영웅 이름(표시용).</summary>
        public static string HeroName(string heroKey)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            return h == null ? heroKey : h.Ko;
        }
    }

    public sealed class SavedDeck
    {
        public string Path { get; set; } = "";
        public DeckDefinition Deck { get; set; }
        public string Name { get; set; } = "";
        public string HeroKey { get; set; } = "";
        public int Total { get; set; }
        public DeckCheck Check { get; set; }
        public DateTime SavedAt { get; set; }

        public string HeroName => DeckStore.HeroName(HeroKey);

        public string Title
        {
            get
            {
                string aspect = Deck != null ? Deck.AspectName : "공용";
                return $"{HeroName} ({aspect})";
            }
        }
    }

    /// <summary>MarvelCDB 덱 JSON.</summary>
    public sealed class MarvelCdbDeck
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string HeroCode { get; set; } = "";
        public List<DeckEntry> Slots { get; } = new List<DeckEntry>();
        public int Total => Slots.Sum(s => s.Count);
    }

    /// <summary>MarvelCDB 불러오기 결과.</summary>
    public sealed class DeckImportResult
    {
        public bool Ok { get; set; }
        public string Message { get; set; } = "";
        public DeckDefinition Deck { get; set; }
        /// <summary>구현되지 않아 제외한 카드 설명(이름/코드).</summary>
        public List<string> Skipped { get; } = new List<string>();
        public int SkippedCount { get; set; }
        /// <summary>장수 제한을 넘어 줄인 카드 설명.</summary>
        public List<string> Clamped { get; } = new List<string>();
        public int OriginalTotal { get; set; }
    }

    /// <summary>
    /// MarvelCDB 주소/덱 ID 해석과 덱 JSON 파싱.
    /// · https://marvelcdb.com/decklist/view/12345/...
    /// · https://marvelcdb.com/deck/view/12345
    /// · 12345
    /// </summary>
    public static class MarvelCdb
    {
        public const string ApiDecklist = "https://marvelcdb.com/api/public/decklist/{0}.json";
        public const string ApiDeck = "https://marvelcdb.com/api/public/deck/{0}.json";
        public const string ImageUrl = "https://marvelcdb.com/bundles/cards/{0}.png";

        /// <summary>주소/ID 문자열에서 덱 ID를 뽑는다. 못 찾으면 null.</summary>
        public static int? ParseDeckId(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            string s = input.Trim();
            // 주소에서 /decklist/view/{id} 또는 /deck/view/{id} 를 찾는다
            var m = System.Text.RegularExpressions.Regex.Match(s, @"/deck(?:list)?/(?:view|edit)?/?(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success && int.TryParse(m.Groups[1].Value, out int viaUrl)) return viaUrl;
            // 그 밖의 주소 형태 — 마지막 숫자 덩어리
            m = System.Text.RegularExpressions.Regex.Match(s, @"(\d{1,9})");
            if (m.Success && int.TryParse(m.Groups[1].Value, out int any)) return any;
            return null;
        }

        public static string ApiUrl(int id) => string.Format(ApiDecklist, id);
        public static string ApiUrlFallback(int id) => string.Format(ApiDeck, id);

        /// <summary>MarvelCDB 덱 JSON을 읽는다. 실패하면 예외.</summary>
        public static MarvelCdbDeck Parse(string json)
        {
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                JsonElement root = doc.RootElement;
                var deck = new MarvelCdbDeck
                {
                    Name = Str(root, "name"),
                    HeroCode = Str(root, "hero_code")
                };
                if (string.IsNullOrEmpty(deck.HeroCode)) deck.HeroCode = Str(root, "investigator_code");
                if (root.TryGetProperty("id", out JsonElement idEl) && idEl.ValueKind == JsonValueKind.Number)
                    deck.Id = idEl.GetInt32();
                if (root.TryGetProperty("slots", out JsonElement slots) && slots.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty p in slots.EnumerateObject())
                    {
                        if (p.Value.ValueKind != JsonValueKind.Number) continue;
                        deck.Slots.Add(new DeckEntry(p.Name, p.Value.GetInt32()));
                    }
                }
                deck.Slots.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
                return deck;
            }
        }

        /// <summary>MarvelCDB 덱을 이 게임의 덱으로 바꾼다 — 미구현 카드는 제외하고 안내한다.</summary>
        public static DeckImportResult Import(MarvelCdbDeck src)
        {
            return Import(src, null);
        }

        /// <summary>progress 를 주면 미해금 팩 카드는 제외하고 안내한다(v1.8.1).</summary>
        public static DeckImportResult Import(MarvelCdbDeck src, Progress progress)
        {
            var result = new DeckImportResult();
            if (src == null) { result.Message = "덱 데이터가 없습니다."; return result; }
            if (string.IsNullOrEmpty(src.HeroCode)) { result.Message = "덱에서 영웅을 찾지 못했습니다."; return result; }

            HeroDeckInfo hero = null;
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                if (h.Hero == src.HeroCode || h.Alter == src.HeroCode)
                    hero = h;
            if (hero == null)
            {
                result.Message = $"아직 구현하지 않은 영웅입니다 ({src.HeroCode}). 지금은 스파이더맨 · 캡틴 마블만 불러올 수 있습니다.";
                return result;
            }

            var deck = new DeckDefinition
            {
                Name = string.IsNullOrWhiteSpace(src.Name) ? "MarvelCDB 덱" : src.Name,
                HeroKey = hero.Key
            };
            var signature = new Dictionary<string, int>();
            foreach (DeckEntry e in DeckRules.Signature(hero.Key)) signature[e.Code] = e.Count;

            result.OriginalTotal = src.Total;
            foreach (DeckEntry slot in src.Slots)
            {
                // 재판 카드(에너지·심문실 등)는 코어 대표 카드 하나로 매칭한다(v1.8.1).
                string slotCode = CardDatabase.Canonical(slot.Code);
                if (signature.ContainsKey(slotCode))
                {
                    // 영웅 고유 카드는 자동으로 들어가므로 담지 않는다.
                    if (slot.Count > signature[slotCode])
                        result.Clamped.Add($"{NameOf(slotCode)} {slot.Count}장 → 고유 {signature[slotCode]}장");
                    continue;
                }
                if (!CardDatabase.All.TryGetValue(slotCode, out CardDef def))
                {
                    result.Skipped.Add($"{slot.Code} (알 수 없는 카드)");
                    result.SkippedCount += slot.Count;
                    continue;
                }
                if (!DeckRules.IsBuildable(def))
                {
                    result.Skipped.Add($"{def.Ko} ({def.Code})");
                    result.SkippedCount += slot.Count;
                    continue;
                }
                if (progress != null && !progress.IsCardAvailable(slotCode))
                {
                    result.Skipped.Add($"{def.Ko} ({progress.CardLockReason(slotCode)})");
                    result.SkippedCount += slot.Count;
                    continue;
                }
                int limit = DeckRules.LimitOf(def);
                int n = Math.Min(slot.Count, limit);
                if (n < slot.Count) result.Clamped.Add($"{def.Ko} {slot.Count}장 → {n}장");
                deck.Set(slotCode, deck.CountOf(slotCode) + n);
            }

            result.Deck = deck;
            result.Ok = true;
            var parts = new List<string>();
            parts.Add($"{hero.Ko} — '{deck.Name}' 불러왔습니다. ({deck.Total}장)");
            if (result.SkippedCount > 0)
                parts.Add($"미지원/미해금 카드 {result.SkippedCount}장 제외됨: {string.Join(", ", result.Skipped)}");
            if (result.Clamped.Count > 0)
                parts.Add("장수 조정: " + string.Join(", ", result.Clamped));
            DeckCheck chk = DeckRules.Check(deck, progress);
            if (!chk.Valid) parts.Add("확인: " + chk.Summary);
            result.Message = string.Join("\n", parts);
            return result;
        }

        private static string NameOf(string code)
        {
            return CardDatabase.All.TryGetValue(code, out CardDef d) ? d.Ko : code;
        }

        private static string Str(JsonElement e, string name)
        {
            if (!e.TryGetProperty(name, out JsonElement v) || v.ValueKind != JsonValueKind.String) return "";
            return v.GetString() ?? "";
        }
    }
}
