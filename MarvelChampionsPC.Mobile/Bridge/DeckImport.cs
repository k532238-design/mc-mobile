using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Mobile.Bridge
{
    /// <summary>
    /// 덱 가져오기 — PC판 <c>Ui/DeckBuilder.cs</c> 의 'MarvelCDB' 창을 모바일 브릿지로 옮긴 것.
    ///
    ///  · 주소(marvelcdb.com/decklist/view/… · /deck/view/… · 덱 ID 숫자)를 주면
    ///    엔진의 <see cref="MarvelCdb"/> 가 읽는 API JSON 을 내려받아 <see cref="MarvelCdb.Import"/> 로 덱을 만든다.
    ///  · 덱 텍스트를 붙여넣으면 "2x 카드이름" / "2 카드이름" 줄을 카드 데이터(한글·영문 이름)와 맞춰 담는다.
    ///
    /// 엔진은 고치지 않는다 — 파싱·가져오기 규칙은 엔진의 MarvelCdb 를 그대로 쓰고, 여기서는
    /// (1) 네트워크, (2) 텍스트 파싱만 맡는다. iOS 의 HttpClient 는 https 만 쓰므로 ATS 추가 설정이 필요 없다.
    /// </summary>
    public static class DeckImport
    {
        private static readonly HttpClient Http = CreateHttp();

        private static HttpClient CreateHttp()
        {
            HttpClient c = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            try { c.DefaultRequestHeaders.Add("User-Agent", "MarvelChampionsPC.Mobile/3.0"); } catch { }
            return c;
        }

        // ─────────────────────────────────────────── 주소인가, 텍스트인가

        /// <summary>입력이 MarvelCDB 주소/덱 ID 인가(아니면 덱 텍스트로 본다).</summary>
        public static bool LooksLikeUrl(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            if (Regex.IsMatch(s, @"^\d{1,9}$")) return true;
            if (s.IndexOf("marvelcdb", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return Regex.IsMatch(s, @"/deck(?:list)?/", RegexOptions.IgnoreCase);
        }

        /// <summary>MarvelCDB 주소/ID 를 내려받아 덱으로 만든다. (호출 스레드에서 블로킹)</summary>
        public static DeckImportResult FromUrl(string input, Progress progress)
        {
            int? id = MarvelCdb.ParseDeckId(input);
            if (id == null) return Fail("주소나 덱 ID를 확인해 주세요. 예: https://marvelcdb.com/decklist/view/12345 또는 12345");

            string json = null;
            string error = null;
            try { json = Http.GetStringAsync(MarvelCdb.ApiUrl(id.Value)).GetAwaiter().GetResult(); }
            catch (Exception ex1)
            {
                try { json = Http.GetStringAsync(MarvelCdb.ApiUrlFallback(id.Value)).GetAwaiter().GetResult(); }
                catch (Exception ex2) { error = ex1.Message + " / " + ex2.Message; }
            }
            if (string.IsNullOrEmpty(json))
            {
                if (!string.IsNullOrEmpty(error))
                    return Fail("MarvelCDB에서 불러오지 못했습니다. 인터넷 연결과 덱 주소를 확인해 주세요. (" + error + ")");
                return Fail("MarvelCDB에 그런 덱이 없습니다(빈 응답). 덱 주소나 ID를 확인해 주세요.");
            }

            DeckImportResult result;
            try { result = MarvelCdb.Import(MarvelCdb.Parse(json), progress); }
            catch (Exception ex) { return Fail("응답을 해석하지 못했습니다: " + ex.Message); }
            if (result == null) return Fail("덱을 읽지 못했습니다.");
            if (result.Ok) result.Message = "MarvelCDB #" + id.Value + " — " + result.Message;
            return result;
        }

        private static DeckImportResult Fail(string message)
        {
            DeckImportResult r = new DeckImportResult();
            r.Ok = false;
            r.Message = message;
            return r;
        }

        // ─────────────────────────────────────────── 텍스트 붙여넣기

        /// <summary>덱 텍스트("2x 카드이름" 줄들)를 카드 데이터와 맞춰 덱으로 만든다.</summary>
        public static DeckImportResult FromText(string text, Progress progress)
        {
            if (string.IsNullOrWhiteSpace(text)) return Fail("덱 텍스트를 붙여넣어 주세요.");

            Dictionary<string, string> byName = BuildNameIndex();
            MarvelCdbDeck src = new MarvelCdbDeck { Name = "" };
            string heroCode = "";
            List<string> unknown = new List<string>();

            foreach (string rawLine in text.Replace("\r", "").Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#") || line.StartsWith("//")) continue;

                // "2x 이름" · "2 이름" · "2×이름"
                Match m = Regex.Match(line, @"^(\d{1,2})\s*(?:[xX×]\s*)?(.+)$");
                if (m.Success)
                {
                    int count;
                    if (!int.TryParse(m.Groups[1].Value, out count) || count <= 0) continue;
                    string name = CleanName(m.Groups[2].Value);
                    if (name.Length == 0) continue;
                    string code = Lookup(byName, name);
                    if (code == null)
                    {
                        // 덱 이름·머리말이 숫자로 시작하는 경우를 걸러 내기 위해 조용히 넘긴다.
                        unknown.Add(name);
                        continue;
                    }
                    src.Slots.Add(new DeckEntry(code, count));
                    continue;
                }

                // 머리말(덱 이름)과 영웅 줄 — 숫자가 없는 줄.
                if (src.Name.Length == 0 && !IsSectionLabel(line)) src.Name = line;
                string hero = LookupHero(line);
                if (!string.IsNullOrEmpty(hero)) heroCode = hero;
            }

            if (src.Slots.Count == 0)
                return Fail("카드 줄을 찾지 못했습니다. '2x 카드이름' 형식으로 붙여넣어 주세요. (예: 2x 웹슈터)");

            if (string.IsNullOrEmpty(heroCode))
            {
                // 영웅 줄이 없으면 카드 목록에서 영웅을 추정하지 않고 안내한다.
                return Fail("덱 텍스트에서 영웅을 찾지 못했습니다. 첫 줄에 영웅 이름(예: 스파이더맨 / Spider-Man)을 넣어 주세요.");
            }

            src.HeroCode = heroCode;
            src.Slots.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
            if (string.IsNullOrWhiteSpace(src.Name)) src.Name = "붙여넣은 덱";

            DeckImportResult result;
            try { result = MarvelCdb.Import(src, progress); }
            catch (Exception ex) { return Fail("덱을 만들지 못했습니다: " + ex.Message); }
            if (result == null) return Fail("덱을 읽지 못했습니다.");
            if (result.Ok)
            {
                string msg = result.Message;
                if (unknown.Count > 0)
                    msg += "\n이름을 찾지 못한 줄 " + unknown.Count + "개: " + string.Join(", ", unknown.GetRange(0, Math.Min(8, unknown.Count)));
                result.Message = msg;
            }
            return result;
        }

        private static bool IsSectionLabel(string line)
        {
            string l = line.Trim().TrimEnd(':').ToLowerInvariant();
            return l == "cards" || l == "identity" || l == "aspect" || l == "packs" ||
                   l == "카드" || l == "영웅" || l == "성향";
        }

        /// <summary>"웹슈터 (코어)" · "Web-Shooter" 같은 표기를 이름만 남긴다.</summary>
        private static string CleanName(string s)
        {
            string t = s.Trim();
            int p = t.IndexOf(" (", StringComparison.Ordinal);
            if (p > 0) t = t.Substring(0, p);
            p = t.IndexOf(" [", StringComparison.Ordinal);
            if (p > 0) t = t.Substring(0, p);
            return t.Trim();
        }

        private static string Key(string s)
        {
            if (s == null) return "";
            StringBuilder b = new StringBuilder(s.Length);
            foreach (char ch in s)
                if (char.IsLetterOrDigit(ch)) b.Append(char.ToLowerInvariant(ch));
            return b.ToString();
        }

        private static Dictionary<string, string> BuildNameIndex()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                foreach (KeyValuePair<string, CardDef> kv in CardDatabase.All)
                {
                    CardDef d = kv.Value;
                    if (d == null) continue;
                    string k1 = Key(d.Ko);
                    if (k1.Length > 0 && !map.ContainsKey(k1)) map[k1] = d.Code;
                    string k2 = Key(d.En);
                    if (k2.Length > 0 && !map.ContainsKey(k2)) map[k2] = d.Code;
                }
            }
            catch { }
            return map;
        }

        private static string Lookup(Dictionary<string, string> map, string name)
        {
            string k = Key(name);
            if (k.Length == 0) return null;
            string code;
            if (map.TryGetValue(k, out code)) return code;
            return null;
        }

        /// <summary>영웅 이름(한글·영문, "이름 / 본명" 형태 포함)을 영웅 카드 코드로.</summary>
        private static string LookupHero(string line)
        {
            try
            {
                string[] parts = line.Split('/');
                foreach (string raw in parts)
                {
                    string key = Key(CleanName(raw));
                    if (key.Length == 0) continue;
                    foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                    {
                        if (Key(h.Ko) == key) return h.Hero;
                        CardDef hero = null;
                        try { hero = CardDatabase.Get(h.Hero); } catch { }
                        if (hero != null && Key(hero.En) == key) return h.Hero;
                        if (hero != null && Key(hero.Ko) == key) return h.Hero;
                        CardDef alter = null;
                        try { alter = CardDatabase.Get(h.Alter); } catch { }
                        if (alter != null && (Key(alter.En) == key || Key(alter.Ko) == key)) return h.Hero;
                    }
                }
            }
            catch { }
            return "";
        }
    }
}
