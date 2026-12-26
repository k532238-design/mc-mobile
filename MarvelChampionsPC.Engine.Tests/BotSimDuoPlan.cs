using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 듀오(2인) 봇 상호 영향 스윕 — 2026-12-26 문서
    /// (workspace/proactivity/madak-2p-bot-20261226/마딱_2인봇_상호영향_영웅쌍_20261226.md)의
    /// 쌍 표 36쌍 · 덱 추가 표 · 시나리오 배정 65판을 그대로 옮긴 실행 계획이다.
    ///
    ///   dotnet MarvelChampionsPC.EngineTests.dll --botsim --duo-plan [--duo-game N]
    ///          [--seed S] [--exact-seed S] [--difficulty normal|expert|both]
    ///          [--rounds R] [--duo-out FILE.tsv] [--logdir DIR]
    ///
    /// 덱 추가는 기본 덱 40장에 상호 영향 카드를 더 넣는 방식(41~44장)이다.
    /// 예외는 네뷸라 덱뿐이다 — 타노스의 딸들 22022가 기본 덱에 2장 들어 있어
    /// "Max 1 per deck" 위반이라 1장으로 줄이고 명예 가디언 22035 1장을 더해 40장으로 맞춘다.
    /// 추가 카드는 쌍마다 적용한다(예: 캡틴 아메리카의 슈퍼 솔저스는 윈터 솔저와 짝일 때만).
    /// 판마다 팀업 사용 횟수 · 교차 방어 횟수 · 상호 영향 카드 사용 여부를 집계한다.
    /// </summary>
    public static partial class BotSim
    {
        private sealed class DuoSpec
        {
            public int GameNo, PairNo;
            public string PairLabel = "", Hero = "", Hero2 = "", Scenario = "";
            public List<string> Deck1, Deck2;
            public string DeckAddLabel = "", DeckSizes = "", DeckCheckLabel = "";
            public HashSet<string> Watch = new HashSet<string>();
            public List<string> AddedCodes = new List<string>();
        }

        private sealed class DuoPair
        {
            public int No;
            public string Label, Hero, Hero2;
            public string Adds1 = "", Adds2 = "", Removes1 = "", Removes2 = "";
            public string Watch = "";
        }

        // 쌍 표 36쌍 — Adds는 "코드" 또는 "코드x장수" 쉼표 목록, Watch는 사용 여부를 셀 상호 영향 카드.
        private static readonly DuoPair[] DuoPairs =
        {
            new DuoPair { No = 1, Label = "앤트맨+와스프", Hero = "ant-man", Hero2 = "wasp",
                Watch = "12020,13020,12002,13002" },
            new DuoPair { No = 2, Label = "퀵실버+스칼렛 위치", Hero = "quicksilver", Hero2 = "scarlet-witch",
                Watch = "14018,15018,15008" },
            new DuoPair { No = 3, Label = "그루트+로켓 라쿤", Hero = "groot", Hero2 = "rocket",
                Watch = "16020,16048,16006" },
            new DuoPair { No = 4, Label = "가모라+네뷸라", Hero = "gamora", Hero2 = "nebula",
                Adds1 = "22022", Adds2 = "22035", Removes2 = "22022", Watch = "22022,22035" },
            new DuoPair { No = 5, Label = "아이언맨+워 머신", Hero = "iron-man", Hero2 = "war-machine",
                Adds1 = "23024", Watch = "23024,01034" },
            new DuoPair { No = 6, Label = "고스트 스파이더+스파이더맨(마일스 모랄레스)", Hero = "ghost-spider", Hero2 = "miles-morales",
                Watch = "27019,27050" },
            new DuoPair { No = 7, Label = "콜로서스+섀도우캣", Hero = "colossus", Hero2 = "shadowcat",
                Watch = "32021,32050,32017,32020" },
            new DuoPair { No = 8, Label = "사이클롭스+피닉스", Hero = "cyclops", Hero2 = "phoenix",
                Watch = "33023,34023,34007" },
            new DuoPair { No = 9, Label = "피닉스+스톰", Hero = "phoenix", Hero2 = "storm",
                Adds1 = "34035", Adds2 = "34035", Watch = "34035,36023" },
            new DuoPair { No = 10, Label = "콜로서스+울버린", Hero = "colossus", Hero2 = "wolverine",
                Adds1 = "35023", Watch = "35023" },
            new DuoPair { No = 11, Label = "갬빗+로그", Hero = "gambit", Hero2 = "rogue",
                Watch = "37019,38020,38002,38009" },
            new DuoPair { No = 12, Label = "케이블+데드풀", Hero = "cable", Hero2 = "deadpool",
                Watch = "40026,44031,40018,40019,40027" },
            new DuoPair { No = 13, Label = "엔젤+사일록", Hero = "angel", Hero2 = "psylocke",
                Watch = "41020,42021,42011,42017" },
            new DuoPair { No = 14, Label = "주빌리+울버린", Hero = "jubilee", Hero2 = "wolverine",
                Adds2 = "47022", Watch = "47022,47016" },
            new DuoPair { No = 15, Label = "마리아 힐+닉 퓨리", Hero = "maria-hill", Hero2 = "nick-fury",
                Watch = "50024,50008,50014" },
            new DuoPair { No = 16, Label = "블랙 팬서(티찰라)+블랙 팬서(슈리)", Hero = "black-panther", Hero2 = "black-panther-shuri",
                Adds1 = "51025", Watch = "51025" },
            new DuoPair { No = 17, Label = "실크+스파이더맨(피터 파커)", Hero = "silk", Hero2 = "spider-man",
                Adds2 = "52024", Watch = "52024,01091,01092" },
            new DuoPair { No = 18, Label = "캡틴 아메리카+윈터 솔저", Hero = "captain-america", Hero2 = "winter-soldier",
                Adds1 = "54022", Watch = "54022,03025" },
            new DuoPair { No = 19, Label = "블랙 위도우+윈터 솔저", Hero = "bwid", Hero2 = "winter-soldier",
                Adds1 = "54023", Adds2 = "54033x2", Watch = "54023,54033" },
            new DuoPair { No = 20, Label = "헤라클레스+토르", Hero = "hercules", Hero2 = "thor",
                Adds2 = "59026", Watch = "59026,59022,59028" },
            new DuoPair { No = 21, Label = "데어데블+엘렉트라", Hero = "daredevil", Hero2 = "elektra",
                Watch = "60031,63027" },
            new DuoPair { No = 22, Label = "데어데블+에코", Hero = "daredevil", Hero2 = "echo",
                Adds1 = "60055", Watch = "60055" },
            new DuoPair { No = 23, Label = "제시카 존스+루크 케이지", Hero = "jessica-jones", Hero2 = "luke-cage",
                Watch = "61027,62024,61026,62022,61020,61028,61029" },
            new DuoPair { No = 24, Label = "아이언 피스트+루크 케이지", Hero = "iron-fist", Hero2 = "luke-cage",
                Adds1 = "64033x2", Adds2 = "64033x2", Watch = "62023,64024,64033" },
            new DuoPair { No = 25, Label = "호크아이+스파이더우먼", Hero = "hawkeye", Hero2 = "spider-woman",
                Watch = "04006,04018,04022" },
            new DuoPair { No = 26, Label = "캡틴 아메리카+그루트", Hero = "captain-america", Hero2 = "groot",
                Adds2 = "22035x2", Watch = "03025,22035" },
            new DuoPair { No = 27, Label = "스타로드+워 머신", Hero = "star-lord", Hero2 = "war-machine",
                Adds1 = "26035x2,25036x2", Adds2 = "26035x2,25036x2", Watch = "26035,25036" },
            new DuoPair { No = 28, Label = "마리아 힐+팔콘", Hero = "maria-hill", Hero2 = "falcon",
                Adds2 = "54033x2", Watch = "50008,50014,53008,53019,54033" },
            new DuoPair { No = 29, Label = "로그+피닉스", Hero = "rogue", Hero2 = "phoenix",
                Adds1 = "33035x2", Watch = "38002,38009,34007,33035" },
            new DuoPair { No = 30, Label = "팔콘+엔젤", Hero = "falcon", Hero2 = "angel",
                Adds1 = "42031x2", Watch = "42031,53008,42011,42017" },
            new DuoPair { No = 31, Label = "사이클롭스+데드풀", Hero = "cyclops", Hero2 = "deadpool",
                Adds1 = "47028x2,33035x2", Adds2 = "42032x2", Watch = "47028,33035,42032" },
            new DuoPair { No = 32, Label = "에코+제시카 존스", Hero = "echo", Hero2 = "jessica-jones",
                Watch = "61026,61020,61028,61029" },
            new DuoPair { No = 33, Label = "나이트크롤러+콜로서스", Hero = "ncrawler", Hero2 = "colossus",
                Watch = "48006,32017,32020,48012" },
            new DuoPair { No = 34, Label = "미즈 마블+노바", Hero = "ms-marvel", Hero2 = "nova",
                Watch = "28003,05022,05012" },
            new DuoPair { No = 35, Label = "케이블+도미노", Hero = "cable", Hero2 = "domino",
                Watch = "40053,40018,40019,40027,40023" },
            new DuoPair { No = 36, Label = "스파이더햄+고스트 스파이더", Hero = "spider-ham", Hero2 = "ghost-spider",
                Adds1 = "30029x2", Adds2 = "30029x2", Watch = "30029,27023,30023" },
        };

        // 시나리오 배정 65판 — 시나리오 키(문서 배정표 순서)와 쌍 번호.
        private static readonly string[] DuoScenarios =
        {
            "rhino", "klaw", "ultron", "risky_business", "mutagen_formula", "wrecking_crew",
            "crossbones", "absorbing_man", "taskmaster", "zola", "red_skull", "kang",
            "drang", "collector1", "collector2", "nebula", "ronan", "ebony_maw",
            "tower_defense", "thanos", "hela", "loki", "the_hood", "sandman",
            "venom", "mysterio", "sinister_six", "venom_goblin", "sabretooth",
            "project_wideawake", "master_mold", "mansion_attack", "magneto", "magog",
            "spiral", "mojo", "morlock_siege", "on_the_run", "juggernaut",
            "mister_sinister", "stryfe", "unus", "four_horsemen", "apocalypse",
            "dark_beast", "en_sabah_nur", "black_widow_villain", "batroc", "modok",
            "thunderbolts", "baron_zemo", "enchantress_villain", "god_of_lies",
            "iron_man_leader", "captain_marvel_leader", "captain_america_leader",
            "spider_woman_leader", "she_hulk_leader", "vision_leader",
            "protection_racket", "raft_breakout", "art_museum_heist", "the_getaway",
            "stop_the_presses", "kingpin",
        };
        private static readonly int[] DuoAssignment =
        {
            1, 2, 3, 4, 5, 18, 6, 7, 8, 9, 10, 15, 27, 11, 12, 3, 26, 13, 24, 14,
            20, 16, 17, 19, 36, 21, 22, 23, 29, 31, 33, 35, 8, 25, 30, 32, 28, 34,
            10, 11, 12, 7, 31, 9, 29, 13, 15, 1, 5, 27, 18, 2, 20, 24, 26, 19, 17,
            23, 30, 21, 22, 16, 6, 4, 14,
        };

        private static void FillDuoResult(Result r, DuoSpec duo)
        {
            r.GameNo = duo.GameNo;
            r.PairNo = duo.PairNo;
            r.PairLabel = duo.PairLabel;
            r.DeckAddLabel = duo.DeckAddLabel;
            r.DeckSizes = duo.DeckSizes;
            r.DeckCheckLabel = duo.DeckCheckLabel;
        }

        private static int DuoGameNoOf(Result r) => r.GameNo;

        private static List<(string code, int count)> ParseCodeList(string text)
        {
            var list = new List<(string, int)>();
            foreach (string part in (text ?? "").Split(','))
            {
                string t = part.Trim();
                if (t == "") continue;
                int x = t.IndexOf('x');
                if (x > 0 && int.TryParse(t.Substring(x + 1), out int n))
                    list.Add((t.Substring(0, x), n));
                else list.Add((t, 1));
            }
            return list;
        }

        private static string CardKo(string code)
        {
            return CardDatabase.All.TryGetValue(code, out CardDef d) ? d.Ko : code;
        }

        private static string HeroKo(string key)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(key);
            return h != null && h.Key == key ? h.Ko : key;
        }

        /// <summary>기본 덱 40장에 추가 카드를 더 넣고(네뷸라만 1장 제거) 덱 규칙으로 검증한다.</summary>
        private static List<string> BuildDuoDeck(string heroKey, string adds, string removes,
                                                 out string checkLabel)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            var codes = h != null && h.Key == heroKey
                ? CardDatabase.DeckCards(h.Deck) : new List<string>();
            foreach (var (code, count) in ParseCodeList(removes))
                for (int i = 0; i < count; i++) codes.Remove(code);
            foreach (var (code, count) in ParseCodeList(adds))
                for (int i = 0; i < count; i++) codes.Add(code);

            // DeckRules.Check 검증 — 고유 15장을 빼고 성향·공용 항목만 남긴다.
            var def = new DeckDefinition { Name = "듀오 플랜", HeroKey = heroKey };
            var counts = new Dictionary<string, int>();
            foreach (string c in codes)
            {
                counts.TryGetValue(c, out int n);
                counts[c] = n + 1;
            }
            foreach (DeckEntry sig in DeckRules.Signature(heroKey))
            {
                if (counts.TryGetValue(sig.Code, out int n))
                {
                    if (n <= sig.Count) counts.Remove(sig.Code);
                    else counts[sig.Code] = n - sig.Count;
                }
            }
            foreach (var kv in counts.OrderBy(kv => kv.Key))
                def.Cards.Add(new DeckEntry(kv.Key, kv.Value));
            if (!def.IsDoubleAgent)
            {
                // 주 성향은 가장 많은 성향으로 고정한다(가모라·마리아 힐 등 타 성향 허용 카드 때문).
                Faction best = Faction.Basic;
                int bestCount = 0;
                foreach (Faction f in new[] { Faction.Justice, Faction.Leadership,
                                              Faction.Aggression, Faction.Protection, Faction.Pool })
                {
                    int n = def.AspectCount(f);
                    if (n > bestCount) { bestCount = n; best = f; }
                }
                def.AspectKey = DeckDefinition.AspectKeyOf(best);
            }
            DeckCheck chk = DeckRules.Check(def);
            checkLabel = chk.Valid ? "통과" : string.Join(" / ", chk.Problems);
            return codes;
        }

        private static DuoSpec MakeDuoSpec(int gameNo)
        {
            int pairNo = DuoAssignment[gameNo - 1];
            DuoPair pair = DuoPairs.First(p => p.No == pairNo);
            List<string> deck1 = BuildDuoDeck(pair.Hero, pair.Adds1, pair.Removes1, out string check1);
            List<string> deck2 = BuildDuoDeck(pair.Hero2, pair.Adds2, pair.Removes2, out string check2);

            string Describe(string heroKey, string adds, string removes)
            {
                var parts = new List<string>();
                foreach (var (code, count) in ParseCodeList(adds))
                    parts.Add($"{CardKo(code)} {code}" + (count > 1 ? $" {count}장" : " 1장"));
                foreach (var (code, count) in ParseCodeList(removes))
                    parts.Add($"{CardKo(code)} {code} {count}장 제거");
                return parts.Count == 0 ? null
                    : HeroKo(heroKey) + " 덱에 " + string.Join(", ", parts);
            }
            var addParts = new[] { Describe(pair.Hero, pair.Adds1, pair.Removes1),
                                   Describe(pair.Hero2, pair.Adds2, pair.Removes2) }
                           .Where(x => x != null).ToList();

            var spec = new DuoSpec
            {
                GameNo = gameNo,
                PairNo = pair.No,
                PairLabel = pair.Label,
                Hero = pair.Hero,
                Hero2 = pair.Hero2,
                Scenario = DuoScenarios[gameNo - 1],
                Deck1 = deck1,
                Deck2 = deck2,
                DeckAddLabel = addParts.Count == 0 ? "추가 없음(양쪽 기본 40장)"
                                                   : string.Join(" · ", addParts),
                DeckSizes = deck1.Count + "/" + deck2.Count,
                DeckCheckLabel = check1 == "통과" && check2 == "통과"
                    ? "양쪽 통과"
                    : HeroKo(pair.Hero) + ": " + check1 + " | " + HeroKo(pair.Hero2) + ": " + check2,
                Watch = new HashSet<string>(ParseCodeList(pair.Watch).Select(x => x.code)),
                AddedCodes = ParseCodeList(pair.Adds1).Concat(ParseCodeList(pair.Adds2))
                             .Select(x => x.code).ToList(),
            };
            foreach (string c in spec.AddedCodes) spec.Watch.Add(c);
            return spec;
        }

        private static int RunDuoPlan(Opts o)
        {
            if (DuoScenarios.Length != 65 || DuoAssignment.Length != 65 || DuoPairs.Length != 36)
            {
                Console.WriteLine("듀오 플랜 표가 깨졌습니다(시나리오/배정/쌍 개수).");
                return 2;
            }
            var gameNos = o.DuoGame >= 1 && o.DuoGame <= 65
                ? new List<int> { o.DuoGame }
                : Enumerable.Range(1, 65).ToList();
            int baseSeed = o.Seed == 1 ? 20261226 : o.Seed;

            // 덱 검증 요약 — 쌍 36개 전부의 추가 덱이 규칙을 지키는지 먼저 찍는다.
            var deckProblems = new List<string>();
            foreach (DuoPair pair in DuoPairs)
            {
                BuildDuoDeck(pair.Hero, pair.Adds1, pair.Removes1, out string c1);
                BuildDuoDeck(pair.Hero2, pair.Adds2, pair.Removes2, out string c2);
                if (c1 != "통과") deckProblems.Add($"{pair.No}번 쌍 {HeroKo(pair.Hero)}: {c1}");
                if (c2 != "통과") deckProblems.Add($"{pair.No}번 쌍 {HeroKo(pair.Hero2)}: {c2}");
            }
            Console.WriteLine($"botsim 듀오 플랜 — {gameNos.Count}판 (쌍 36개 · 시나리오 65개 배정, " +
                              $"난이도 {o.Difficulty}, 최대 {o.Rounds}라운드, 기준 시드 {baseSeed}" +
                              (o.Strong ? ", 강화 봇" : ", 기본 봇") + ")");
            Console.WriteLine(deckProblems.Count == 0
                ? "  덱 검증 — 쌍 36개 추가 덱 전부 DeckRules.Check 통과"
                : "  덱 검증 문제 " + deckProblems.Count + "건:\n    " + string.Join("\n    ", deckProblems));

            var results = new List<Result>();
            var sw = Stopwatch.StartNew();
            foreach (int gameNo in gameNos)
            {
                DuoSpec duo = MakeDuoSpec(gameNo);
                string diff = o.Difficulty == "both"
                    ? (gameNo % 2 == 1 ? "normal" : "expert") : o.Difficulty;
                int seed = o.ExactSeed ?? (baseSeed + gameNo * 7919);
                ScenarioInfo sc = CardDatabase.Scenario(duo.Scenario);
                string scKo = sc != null && sc.Key == duo.Scenario ? sc.Ko : duo.Scenario;
                Console.WriteLine($"  ▶ [{gameNo}] {duo.PairNo}번 쌍 {duo.PairLabel} vs {scKo}({duo.Scenario}) " +
                                  $"({diff}, seed {seed}, 덱 {duo.DeckSizes})");
                Console.Out.Flush();
                Result r = PlayOneTimed(o, duo.Hero, duo.Hero2, duo.Scenario, diff, seed, duo);
                results.Add(r);
                string mark = r.Status == "ok" ? "·" : "✗";
                Console.WriteLine($"  {mark} [{gameNo}] {duo.PairLabel} vs {scKo} ({diff}, seed {seed}) " +
                                  $"round={r.Rounds} {(r.Ended ? (r.Won ? "승리" : "패배") : "미종료")} " +
                                  $"팀업 {r.TeamUpUses}회 · 교차방어 {r.CrossDefenses}회 · " +
                                  $"상호카드 [{string.Join(", ", r.MutualUses)}] {r.Ms}ms" +
                                  (r.Ended && !r.Won && r.EndReason != "" ? $" ({r.EndReason})" : "") +
                                  (r.Status == "ok" ? "" : $"  ** {r.Status}: {r.Detail}"));
            }
            sw.Stop();

            int bad = results.Count(r => r.Status != "ok" && r.Status != "unfinished");
            int unfinished = results.Count(r => r.Status == "unfinished");
            int wins = results.Count(r => r.Ended && r.Won);
            int ended = results.Count(r => r.Ended);
            Console.WriteLine();
            Console.WriteLine($"듀오 플랜 결과 — {results.Count}판 / 종료 {ended} (승 {wins} · 패 {ended - wins}) / " +
                              $"미종료 {unfinished} / 문제 {bad} / 총 {sw.Elapsed.TotalSeconds:F1}초");
            Console.WriteLine($"  팀업 사용 총 {results.Sum(r => r.TeamUpUses)}회 · " +
                              $"교차 방어 총 {results.Sum(r => r.CrossDefenses)}회 · " +
                              $"팀업 1회 이상 쓴 판 {results.Count(r => r.TeamUpUses > 0)}판 · " +
                              $"교차 방어 1회 이상 판 {results.Count(r => r.CrossDefenses > 0)}판");
            foreach (Result r in results.Where(r => r.Status != "ok"))
                Console.WriteLine($"  ✗ [{r.GameNo}] {r.PairLabel} vs {r.Scenario} ({r.Difficulty}, seed {r.Seed}) " +
                                  $"{r.Status}: {r.Detail}" + (r.LogFile != "" ? $"  → {r.LogFile}" : ""));

            if (!string.IsNullOrEmpty(o.DuoOut))
            {
                var sb = new StringBuilder();
                sb.AppendLine(string.Join("\t", new[]
                {
                    "game", "pair", "pairLabel", "hero", "hero2", "scenario", "scenarioKo",
                    "difficulty", "seed", "deckAdd", "deckSizes", "deckCheck", "status",
                    "ended", "won", "rounds", "endReason", "teamUpUses", "crossDefenses",
                    "mutualUses", "addedUsed", "detail", "logFile", "ms",
                }));
                foreach (Result r in results)
                {
                    ScenarioInfo sc = CardDatabase.Scenario(r.Scenario);
                    string scKo = sc != null && sc.Key == r.Scenario ? sc.Ko : r.Scenario;
                    string[] fields =
                    {
                        r.GameNo.ToString(), r.PairNo.ToString(), r.PairLabel, r.Hero, r.Hero2,
                        r.Scenario, scKo, r.Difficulty, r.Seed.ToString(), r.DeckAddLabel,
                        r.DeckSizes, r.DeckCheckLabel, r.Status, r.Ended ? "1" : "0",
                        r.Won ? "1" : "0", r.Rounds.ToString(), r.EndReason ?? "",
                        r.TeamUpUses.ToString(), r.CrossDefenses.ToString(),
                        string.Join(",", r.MutualUses), string.Join(",", r.AddedUsed),
                        r.Detail ?? "", r.LogFile ?? "", r.Ms.ToString(),
                    };
                    sb.AppendLine(string.Join("\t",
                        fields.Select(f => (f ?? "").Replace("\t", " ").Replace("\n", " "))));
                }
                File.WriteAllText(o.DuoOut, sb.ToString(), Encoding.UTF8);
                Console.WriteLine("  TSV 결과: " + o.DuoOut);
            }
            return bad == 0 ? 0 : 1;
        }
    }
}
