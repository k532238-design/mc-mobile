using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 전투 로그의 카드 이름 → 카드 정의 판정.
    ///
    /// 같은 한글 이름의 카드가 많다(동명 532종·1,470장 — 캡틴 마블만 해도
    /// 히어로 01010a · 동료 04032 · 동료 23013). 예전 로그 태그는 이름→코드 표에
    /// **첫 코드만** 남겨서, 동료 캡틴 마블이 나와도 히어로 캡틴 마블 상세가 떴다.
    ///
    /// 그래서 이름만으로 정하지 않고, 지금 판에 실제로 있는 카드(구역)와
    /// 로그 줄의 문맥(동료/빌런/하수인…·명시된 카드 코드)으로 가른다.
    /// 그래도 갈리지 않으면 null 을 돌려준다 — 틀린 카드 상세를 보여주는 것보다
    /// 태그를 달지 않는 편이 낫다. 단, 재인쇄본처럼 종류·본문·수치가 전부 같은
    /// 동명 카드는 어느 것을 보여줘도 같으므로 그중 하나를 돌려준다.
    /// </summary>
    public static class LogCardNames
    {
        private static Dictionary<string, List<CardDef>> _byName;

        private static Dictionary<string, List<CardDef>> ByName
        {
            get
            {
                if (_byName == null)
                {
                    _byName = new Dictionary<string, List<CardDef>>();
                    foreach (CardDef d in CardDatabase.All.Values)
                    {
                        if (string.IsNullOrEmpty(d.Ko)) continue;
                        if (!_byName.TryGetValue(d.Ko, out List<CardDef> list))
                            _byName[d.Ko] = list = new List<CardDef>();
                        list.Add(d);
                    }
                }
                return _byName;
            }
        }

        /// <summary>로그 태그 후보가 되는 카드 이름 전부(UI 정규식용).</summary>
        public static IEnumerable<string> Names => ByName.Keys;

        /// <summary>같은 이름의 카드 정의 전부(없으면 빈 목록).</summary>
        public static IReadOnlyList<CardDef> Candidates(string name)
        {
            if (name != null && ByName.TryGetValue(name, out List<CardDef> list)) return list;
            return Array.Empty<CardDef>();
        }

        /// <summary>
        /// 로그 한 줄에서 <paramref name="index"/> 위치의 <paramref name="name"/> 이
        /// 가리키는 카드를 정한다. 갈리지 않으면 null(태그 없음).
        /// </summary>
        public static CardDef Resolve(Game g, string line, string name, int index)
        {
            IReadOnlyList<CardDef> cands = Candidates(name);
            if (cands.Count == 0) return null;
            line = line ?? "";
            // '멀리건'은 셋업 용어이면서 데드풀 이벤트(44048) 이름이기도 하다.
            // 셋업 로그("멀리건을 고르세요", "멀리건: ○○을(를) 버립니다")까지
            // 카드로 태그하면 안 되므로, 실제 카드가 나온 문맥일 때만 인정한다.
            if (name == "멀리건" && !IsMulliganCardContext(line, index)) return null;
            if (cands.Count == 1) return cands[0];

            Dictionary<string, int> presence = PresenceScores(g);
            CardDef best = null;
            int bestScore = int.MinValue, secondScore = int.MinValue;
            foreach (CardDef d in cands)
            {
                int score = 0;
                if (presence.TryGetValue(d.Code, out int p)) score += p;
                score += ContextScore(line, name, index, d);
                if (score > bestScore) { secondScore = bestScore; bestScore = score; best = d; }
                else if (score > secondScore) secondScore = score;
            }
            if (bestScore > secondScore) return best;

            // 동점 — 종류·본문·수치가 전부 같은 재인쇄본끼리면 어느 쪽이든 같다.
            var tied = cands.Where(d =>
                (presence.TryGetValue(d.Code, out int p) ? p : 0) + ContextScore(line, name, index, d) == bestScore).ToList();
            if (tied.Count > 1 && tied.All(d => SamePrintedCard(tied[0], d))) return tied[0];
            return null;
        }

        /// <summary>
        /// 로그의 '멀리건'이 셋업 용어가 아니라 실제 카드(44048)를 가리키는가.
        /// 허용: 카드 효과 머리글의 실제 효과 문구, 플레이/사용/버리기 대상,
        /// 따옴표로 감싼 이름, '멀리건 카드', 코드(44048) 명시.
        /// 그 외(셋업 안내·추가 멀리건·멀리건으로 버리는 다른 카드)는 태그 없음.
        /// </summary>
        internal static bool IsMulliganCardContext(string line, int index)
        {
            if (index < 0 || index + 3 > line.Length) return false;
            string after = line.Substring(index + 3);
            string trimmed = after.TrimStart();

            // 코드가 명시되면 그 카드다.
            if (line.IndexOf("44048", StringComparison.Ordinal) >= 0) return true;
            // 따옴표·괄호로 감싼 이름.
            if (index > 0 && after.Length > 0)
            {
                char prev = line[index - 1];
                char next = after[0];
                if ((prev == '\'' || prev == '“' || prev == '「' || prev == '‘' || prev == '[') &&
                    (next == '\'' || next == '”' || next == '」' || next == '’' || next == ']')) return true;
            }
            // '멀리건 카드' / '멀리건을 버립니다·플레이합니다·사용합니다' 등 카드가 대상인 문맥.
            if (trimmed.StartsWith("카드", StringComparison.Ordinal)) return true;
            foreach (string tail in new[]
                     {
                         "을 버", "를 버", "을(를) 버", "을 플레이", "를 플레이", "을(를) 플레이",
                         "을 사용", "를 사용", "을(를) 사용", "을 자원", "를 자원", "을(를) 자원을",
                         "이 공개", "가 공개", "을 공개", "를 공개", "을 뽑", "를 뽑",
                         "을 찾", "를 찾", "이 버려", "가 버려", "의 효과", "의 비용"
                     })
                if (after.StartsWith(tail, StringComparison.Ordinal)) return true;
            // 효과 머리글 — 실제 카드 효과/플레이 시도 문구만. 셋업의
            // "멀리건: ○○을(를) 버립니다"(버려지는 건 다른 카드)는 여기서 걸리지 않는다.
            if (after.StartsWith(":", StringComparison.Ordinal))
            {
                string body = after.Substring(1).TrimStart();
                foreach (string head in new[]
                         {
                             "손패를 버리고 새로 뽑습니다",
                             "이번 단계에 다른 카드를 플레이했다면 쓸 수 없습니다",
                             "사용을 취소했습니다",
                             "비용 ", "요구 자원"
                         })
                    if (body.StartsWith(head, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static bool SamePrintedCard(CardDef a, CardDef b)
        {
            return a.Kind == b.Kind && a.Faction == b.Faction && a.Cost == b.Cost &&
                   a.Atk == b.Atk && a.Thw == b.Thw && a.Def == b.Def && a.Hp == b.Hp &&
                   a.Rec == b.Rec && a.Sch == b.Sch && a.Boost == b.Boost &&
                   a.Text == b.Text && a.BoostText == b.BoostText && a.Traits == b.Traits;
        }

        // ── 문맥 점수 ─────────────────────────────────────────────

        private static readonly (string word, CardType[] kinds)[] KindWords =
        {
            ("동료", new[] { CardType.Ally }),
            ("하수인", new[] { CardType.Minion }),
            ("빌런", new[] { CardType.Villain }),
            ("메인 음모", new[] { CardType.MainScheme }),
            ("부가 음모", new[] { CardType.SideScheme, CardType.PlayerSideScheme }),
            ("의무", new[] { CardType.Obligation }),
            ("배반", new[] { CardType.Treachery }),
            ("업그레이드", new[] { CardType.Upgrade }),
            ("서포트", new[] { CardType.Support }),
            ("이벤트", new[] { CardType.Event }),
            ("환경", new[] { CardType.Environment }),
            ("장착물", new[] { CardType.Attachment }),
            ("자원 카드", new[] { CardType.Resource }),
            ("일상", new[] { CardType.AlterEgo }),
            ("영웅", new[] { CardType.Hero }),
            ("히어로", new[] { CardType.Hero }),
            ("아이덴티티", new[] { CardType.Hero, CardType.AlterEgo }),
        };

        private static int ContextScore(string line, string name, int index, CardDef d)
        {
            int score = 0;
            int end = index + name.Length;

            // 줄 안에 카드 코드가 명시돼 있으면 그것이 정답이다(예: "캡틴 마블(23013)").
            int codeAt = line.IndexOf(d.Code, StringComparison.Ordinal);
            if (codeAt >= 0 && Math.Abs(codeAt - index) <= 40) score += 1000;

            // 이름 앞뒤 가까운 곳의 종류 단어(예: "동료 캡틴 마블", "캡틴 마블 동료").
            int from = Math.Max(0, index - 16);
            int to = Math.Min(line.Length, end + 16);
            string window = line.Substring(from, to - from);
            foreach ((string word, CardType[] kinds) in KindWords)
            {
                if (window.IndexOf(word, StringComparison.Ordinal) < 0) continue;
                if (kinds.Contains(d.Kind)) score += 35;
            }

            // "조우 카드 공개: …" 문맥이면 조우 카드 쪽이다.
            if (line.IndexOf("공개", StringComparison.Ordinal) >= 0 && d.Faction == Faction.Encounter)
                score += 15;
            return score;
        }

        // ── 지금 판에 있는 카드 ───────────────────────────────────
        // 구역별 점수: 플레이 중 > 손패 > 아이덴티티(항상 있음) > 버린 더미 > 덱.
        // 아이덴티티를 손패보다 낮게 두는 이유: 히어로와 같은 이름의 동료가
        // 손패에 있어 그 동료를 버리는 로그("스파이더맨을 버립니다")에서
        // 아이덴티티가 이기면 안 된다.

        private static Dictionary<string, int> PresenceScores(Game g)
        {
            var scores = new Dictionary<string, int>();
            if (g == null) return scores;
            var seen = new HashSet<Card>();

            void Add(Card c, int score)
            {
                if (c == null || !seen.Add(c)) return;
                if (c.Def != null && !string.IsNullOrEmpty(c.Def.Code))
                    scores[c.Def.Code] = Math.Max(scores.TryGetValue(c.Def.Code, out int old) ? old : 0, score);
                // 정신 지배 등으로 종류가 바뀐 카드의 원래 정의도 같은 카드다.
                if (c.OriginalDef != null && !string.IsNullOrEmpty(c.OriginalDef.Code))
                    scores[c.OriginalDef.Code] = Math.Max(scores.TryGetValue(c.OriginalDef.Code, out int old2) ? old2 : 0, score);
                foreach (Card a in c.Attachments) Add(a, score);
                foreach (Card f in c.FacedownBoosts) Add(f, Math.Min(score, 55));
                if (c.Origin != null) Add(c.Origin, score);
            }
            void AddAll(IEnumerable<Card> cards, int score)
            {
                if (cards == null) return;
                foreach (Card c in cards.ToList()) Add(c, score);
            }
            void AddDef(CardDef d, int score)
            {
                if (d == null || string.IsNullOrEmpty(d.Code)) return;
                scores[d.Code] = Math.Max(scores.TryGetValue(d.Code, out int old) ? old : 0, score);
            }

            foreach (PlayerState p in g.Players)
            {
                AddAll(p.Play, 80);
                AddAll(p.Hand, 55);
                Add(p.Identity, 45);
                AddDef(p.HeroDef, 45);
                AddDef(p.AlterDef, 45);
                AddDef(p.TinyHeroDef, 45);
                AddDef(p.GiantHeroDef, 45);
                AddDef(p.ArchangelDef, 45);
                AddAll(p.Discard, 40);
                AddAll(p.FacedownEncounters, 55);
                AddAll(p.Deck, 25);
                AddAll(p.InvocationDeck, 25);
                AddAll(p.InvocationDiscard, 40);
                AddAll(p.W64WeatherDeck, 25);
                AddAll(p.SmIdentityBoosts, 40);
                AddAll(g.W96TuckedOf(p), 40);
                AddAll(g.W106LaborDeck(p), 25);
                AddAll(g.W106GiftDeck(p), 25);
                AddAll(g.W116NinjaDeck(p), 25);
            }
            Add(g.Villain, 80);
            AddAll(g.CrewVillains, 80);
            Add(g.MainScheme, 80);
            AddAll(g.SmMains, 80);
            AddAll(g.CrewSchemes, 80);
            AddAll(g.SideSchemes, 80);
            AddAll(g.Minions, 80);
            AddAll(g.BoostCards, 55);
            Add(g.BoostCard, 55);
            AddAll(g.EncounterDiscard, 40);
            AddAll(g.SetAside, 40);
            AddAll(g.Collection, 40);
            AddAll(g.VictoryDisplay, 40);
            AddAll(g.RemovedFromGame, 40);
            AddAll(g.EncounterDeck, 25);
            AddAll(g.CrewInactiveDeckCards(), 25);
            return scores;
        }
    }
}
