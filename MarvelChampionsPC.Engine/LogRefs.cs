using System;
using System.Collections.Generic;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 로그 한 줄에서 실제로 쓰인 카드 한 장의 참조(2026-12-17).
    /// Start/Length 는 로그 줄 안 이름이 적힌 자리, Code/Uid 는 그 이름이
    /// 가리키는 실제 카드다. UI 는 이름으로 다시 찾지 않고 이 참조로만 태그한다.
    /// </summary>
    public sealed class LogCardRef
    {
        public int Start;
        public int Length;
        public string Code = "";
        public string Uid = "";
    }

    /// <summary>
    /// 로그 카드 참조 추적기.
    ///
    /// 예전에는 UI 가 로그 문장에서 카드 이름을 찾아 태그했다. 그래서
    /// ① 지금 판에 없는 카드(버려졌거나 격파된 카드)는 태그가 안 됐고
    /// ② 동명 카드는 어느 것인지 갈리지 않아 태그를 포기했다.
    ///
    /// 이제는 로그 문구가 만들어지는 순간 실제로 쓰인 카드를 기록한다.
    /// 로그 문구는 거의 항상 <see cref="Card.Name"/> 보간으로 만들어지므로,
    /// Name 게터가 그 카드 인스턴스를 여기에 남기고 <see cref="Game.Say(string)"/>
    /// 가 직전 기록들을 그 줄의 이름 자리에 맞춰 참조로 확정한다.
    /// 이름이 하드코딩된 핸들러 로그("쇼커 공개: …")는 카드 효과 실행
    /// 범위(<see cref="Scope"/>)의 현재 카드로 확정한다.
    ///
    /// 기록은 스레드별이다. 엔진 스레드의 기록만 Say 가 소비하고, UI 스레드에서
    /// 이름 표시용으로 읽은 Name 은 그 스레드에만 쌓였다가 상한에서 버려진다.
    /// </summary>
    public static class LogNameTracker
    {
        private sealed class Entry
        {
            public string Name;
            public string Code;
            public string Uid;
        }

        [ThreadStatic] private static List<Entry> _pending;
        [ThreadStatic] private static List<Card> _scopes;

        private const int PendingCap = 256;

        private static List<Entry> Pending => _pending ?? (_pending = new List<Entry>());
        private static List<Card> Scopes => _scopes ?? (_scopes = new List<Card>());

        /// <summary>카드 이름이 로그/안내 문구에 쓰였다 — 실제 인스턴스를 남긴다.</summary>
        public static void Note(Card card)
        {
            if (card == null || card.Def == null) return;
            Note(card.Def.Ko, card.Def.Code, card.Uid);
        }

        /// <summary>인스턴스 없이 정의만 아는 경우(히어로 이름 등).</summary>
        public static void NoteDef(CardDef def, string uid = null)
        {
            if (def == null) return;
            Note(def.Ko, def.Code, uid ?? "");
        }

        private static void Note(string name, string code, string uid)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(code)) return;
            var list = Pending;
            // 같은 카드를 연달아 읽은 기록은 하나로 접는다(표시용 반복 읽기).
            if (list.Count > 0)
            {
                Entry last = list[list.Count - 1];
                if (last.Code == code && last.Uid == (uid ?? "") && last.Name == name) return;
            }
            list.Add(new Entry { Name = name, Code = code, Uid = uid ?? "" });
            if (list.Count > PendingCap) list.RemoveRange(0, list.Count - PendingCap);
        }

        /// <summary>
        /// 카드 효과 실행 범위 — 이 안에서 나온 하드코딩 이름 로그는
        /// 이 카드의 것으로 확정한다. 중첩 가능.
        /// </summary>
        public static IDisposable Scope(Card card)
        {
            if (card == null || card.Def == null) return NullScope.Instance;
            Scopes.Add(card);
            return new ScopeHandle(card);
        }

        private sealed class ScopeHandle : IDisposable
        {
            private readonly Card _card;
            public ScopeHandle(Card card) { _card = card; }
            public void Dispose()
            {
                var list = Scopes;
                for (int i = list.Count - 1; i >= 0; i--)
                    if (ReferenceEquals(list[i], _card)) { list.RemoveAt(i); return; }
            }
        }

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new NullScope();
            public void Dispose() { }
        }

        /// <summary>쌓인 기록을 버린다(판 시작·되감기 등).</summary>
        public static void Clear()
        {
            if (_pending != null) _pending.Clear();
        }

        // 카드 이름이면서 일반 룰 단어이기도 한 이름 — 카드 이름 문맥일 때만 태그한다.
        private static readonly HashSet<string> AmbiguousNames =
            new HashSet<string> { "쇄도", "강타", "돌진" };

        // 이름 다음 글자가 조사/어미일 때만 이름의 끝으로 인정한다(단어 일부 오매칭 방지).
        private const string TailChars =
            "을를이가은는의에로와과도만께부까한처시랑나야여보라며서고다하되했받합으" +
            "입였인일었겠네요죠지만면마씩째";

        /// <summary>
        /// 로그 한 줄이 확정되는 순간 호출된다. 직전까지 기록된 실제 카드들과
        /// 실행 범위·명시 참조를 그 줄의 이름 자리에 맞춰 참조 목록을 만든다.
        /// 기록은 이 줄에서 소비되고 비워진다.
        /// </summary>
        // 판에 있어도 일반 단어라 ambient 후보에서 빼는 이름(자원·행동 용어).
        private static readonly HashSet<string> GenericNames = new HashSet<string>
        {
            "에너지", "회복", "조종", "감마", "포톤", "펄서", "스톤", "예지",
            "공격", "방어", "저지", "집중", "힘", "심", "독", "돈"
        };

        internal static List<LogCardRef> Consume(string line, Card[] explicitCards, List<Card> ambientCards = null)
        {
            var result = new List<LogCardRef>();
            var entries = _pending != null ? new List<Entry>(_pending) : new List<Entry>();
            Clear();
            if (string.IsNullOrEmpty(line)) return result;
            // 단계 전환·구분선 줄에는 카드 태그를 달지 않는다.
            if (line.StartsWith("──", StringComparison.Ordinal) ||
                line.StartsWith("══", StringComparison.Ordinal)) return result;

            // 후보 이름: 기록된 실제 카드 + 명시 참조 + 실행 범위 카드.
            var names = new HashSet<string>();
            foreach (Entry e in entries) if (e.Name.Length >= 2) names.Add(e.Name);
            if (explicitCards != null)
                foreach (Card c in explicitCards)
                    if (c != null && c.Def != null && !string.IsNullOrEmpty(c.Def.Ko)) names.Add(c.Def.Ko);
            foreach (Card c in Scopes)
                if (c.Def != null && !string.IsNullOrEmpty(c.Def.Ko)) names.Add(c.Def.Ko);
            // 판에 실제로 있는 카드(하드코딩 셋업·시나리오 로그용, 최하위 우선순위).
            if (ambientCards != null)
                foreach (Card c in ambientCards)
                    if (c != null && c.Def != null && c.Def.Ko.Length >= 2 && !GenericNames.Contains(c.Def.Ko))
                        names.Add(c.Def.Ko);
            if (names.Count == 0) return result;

            // 줄에서 이름이 적힌 자리를 찾는다(긴 이름 우선, 경계 검사).
            var occurrences = new List<(int start, string name)>();
            int pos = 0;
            while (pos < line.Length)
            {
                string best = null;
                foreach (string name in names)
                {
                    if (name.Length > line.Length - pos) continue;
                    if (string.CompareOrdinal(line, pos, name, 0, name.Length) != 0) continue;
                    if (best != null && name.Length <= best.Length) continue;
                    if (!IsBoundary(line, pos, name.Length)) continue;
                    if (AmbiguousNames.Contains(name) && !IsCardNameContext(line, pos, name)) continue;
                    if (name == "멀리건" && !LogCardNames.IsMulliganCardContext(line, pos)) continue;
                    best = name;
                }
                if (best == null) { pos++; continue; }
                occurrences.Add((pos, best));
                pos += best.Length;
            }
            if (occurrences.Count == 0) return result;

            // 이름별 등장 횟수 — 같은 이름이 여러 번 나오면 기록 순서대로 나눠 준다.
            var totals = new Dictionary<string, int>();
            foreach (var o in occurrences)
                totals[o.name] = (totals.TryGetValue(o.name, out int t) ? t : 0) + 1;
            var seen = new Dictionary<string, int>();

            foreach (var (start, name) in occurrences)
            {
                int index = seen.TryGetValue(name, out int s) ? s : 0;
                seen[name] = index + 1;
                int total = totals[name];

                LogCardRef r = null;

                // ① 명시 참조가 가장 확실하다.
                if (explicitCards != null)
                {
                    foreach (Card c in explicitCards)
                    {
                        if (c != null && c.Def != null && c.Def.Ko == name)
                        {
                            r = new LogCardRef { Start = start, Length = name.Length, Code = c.Def.Code, Uid = c.Uid ?? "" };
                            break;
                        }
                    }
                }

                // ② 문구를 만들며 실제로 읽힌 카드 기록. 보간은 등장 순서대로 읽히므로,
                //    등장 횟수만큼의 가장 최근 기록을 순서대로 배정한다(스냅샷·선택지
                //    표시용으로 먼저 읽힌 동명 카드는 그보다 오래된 기록이라 밀려난다).
                if (r == null)
                {
                    var accesses = new List<Entry>();
                    foreach (Entry e in entries) if (e.Name == name) accesses.Add(e);
                    if (accesses.Count > 0)
                    {
                        Entry chosen;
                        if (accesses.Count >= total) chosen = accesses[accesses.Count - total + index];
                        else chosen = accesses[Math.Min(index, accesses.Count - 1)];
                        r = new LogCardRef { Start = start, Length = name.Length, Code = chosen.Code, Uid = chosen.Uid };
                    }
                }

                // ③ 하드코딩 이름 — 실행 중인 카드 효과의 현재 카드.
                if (r == null)
                {
                    for (int i = Scopes.Count - 1; i >= 0; i--)
                    {
                        Card c = Scopes[i];
                        if (c.Def != null && c.Def.Ko == name)
                        {
                            r = new LogCardRef { Start = start, Length = name.Length, Code = c.Def.Code, Uid = c.Uid ?? "" };
                            break;
                        }
                    }
                }

                // ④ 판에 실제로 있는 카드 — 하드코딩 이름이 그 카드를 가리킬 때만.
                //    같은 이름이 판에 여럿이면 어느 것인지 모르므로 태그하지 않는다.
                if (r == null && ambientCards != null && !GenericNames.Contains(name))
                {
                    Card found = null;
                    bool ambiguous = false;
                    foreach (Card c in ambientCards)
                    {
                        if (c == null || c.Def == null || c.Def.Ko != name) continue;
                        if (found != null && found.Def.Code != c.Def.Code) { ambiguous = true; break; }
                        found = c;
                    }
                    if (found != null && !ambiguous)
                        r = new LogCardRef { Start = start, Length = name.Length, Code = found.Def.Code, Uid = found.Uid ?? "" };
                }

                if (r != null && !string.IsNullOrEmpty(r.Code)) result.Add(r);
            }
            return result;
        }

        private static bool IsBoundary(string line, int start, int length)
        {
            // 앞 경계 — 이름은 띄어쓰기·문장부호 뒤에 나온다. 한글 단어 중간이면 버린다.
            if (start > 0)
            {
                char prev = line[start - 1];
                if (prev >= '가' && prev <= '힣') return false;
            }
            int tail = start + length;
            if (tail >= line.Length) return true;
            char next = line[tail];
            if (next < '가' || next > '힣') return true;
            return TailChars.IndexOf(next) >= 0;
        }

        /// <summary>쇄도·강타·돌진이 룰 단어가 아니라 카드 이름으로 쓰였는가.</summary>
        private static bool IsCardNameContext(string line, int start, string name)
        {
            int end = start + name.Length;
            int colon = line.LastIndexOf("공개:", start, StringComparison.Ordinal);
            if (colon >= 0 && colon + 3 <= start &&
                line.Substring(colon + 3, start - (colon + 3)).Trim().Length == 0) return true;
            if (start > 0 && end <= line.Length)
            {
                char prev = line[start - 1];
                char nextCh = end < line.Length ? line[end] : '\0';
                if ((prev == '\'' || prev == '“' || prev == '「' || prev == '‘' || prev == '[') &&
                    (nextCh == '\'' || nextCh == '”' || nextCh == '」' || nextCh == '’' || nextCh == ']'))
                    return true;
            }
            if (end < line.Length && line.Substring(end).TrimStart().StartsWith("카드", StringComparison.Ordinal))
                return true;
            if (start == 0 && end < line.Length && line[end] == ':') return true;
            return false;
        }
    }
}
