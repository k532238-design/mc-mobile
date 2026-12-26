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
    /// 자동 봇 시뮬레이션 러너(개발용 CLI). 테스트 개수에는 들어가지 않는다.
    ///
    ///   dotnet MarvelChampionsPC.EngineTests.dll --botsim [옵션]
    ///
    /// 엔진만(UI 없이 StubUi)으로 영웅×시나리오 조합을 자동 플레이해
    /// 크래시(예외)·무한 루프·턴 멈춤·불변식 위반을 로그로 잡는다. 승패는 묻지 않는다.
    ///
    /// 옵션:
    ///   --games N        돌릴 판 수 (기본 20). --all 이면 전 조합
    ///   --all            영웅×시나리오 전 조합 (수천 판 — 오래 걸림)
    ///   --seed S         조합 섞기·봇 선택 시드 (기본 1). 같은 시드 = 같은 재현
    ///   --exact-seed S   판 시드를 그대로 고정 — 실패 로그의 재현 줄이 이걸 쓴다.
    ///                    조합 인덱스가 섞이지 않으므로 --heroes/--scenarios 로 좁혀도
    ///                    같은 판이 100% 재현된다 (보통 --games 1 과 함께)
    ///   --rounds R       판당 최대 라운드 (기본 40, 도달하면 "미종료"로 기록)
    ///   --heroes a,b     영웅 키 목록 (기본 전체)   예: --heroes spider-man,thor
    ///   --hero2 KEY      2인전 두 번째 영웅 고정 (기본: 판 시드로 무작위 선택)
    ///   --scenarios x,y  시나리오 키 목록 (기본 전체)
    ///   --difficulty normal|expert|both   (기본 both — 판마다 번갈아)
    ///   --players 1|2    (기본 1. 2면 시드 기반 무작위 영웅과 듀오)
    ///   --strong         강화 봇 — 후반 커버리지용. 방어·카드 플레이 판단을 보강하고,
    ///                    생존 보조(빌런 페이즈 전 히어로 체력 하한·최종 메인 음모 위협 상한)와
    ///                    단계 진행 보조(같은 빌런/메인 단계가 오래 머물면 빌런 피해·위협 하한)를
    ///                    건다. 엔진 규칙을 바꾸는 게 아니라 봇 하네스가 수치만 조정하므로,
    ///                    이상이 나오면 보조로 만든 도달 불가능 상태인지 먼저 의심해야 한다
    ///   --isolate        판마다 자식 프로세스로 분리 실행 — 엔진 내부 무한 루프도
    ///                    타임아웃으로 끊어 잡는다. 전 조합은 프로세스 부팅 오버헤드가
    ///                    크므로, 평소엔 --isolate 없이 돌리고 걸린 조합만 분리 확인 권장
    ///   --timeout SEC    판당 제한 시간 (기본 30초). --isolate 면 자식 프로세스를
    ///                    죽이고, 아니면 Task 타임아웃으로 그 판만 timeout 기록 후 계속
    ///   --offset N       섞인 조합 목록에서 N번째부터 시작 (크래시로 죽은 실행 재개용.
    ///                    조합 인덱스를 유지하므로 시드·난이도가 원래 실행과 같다)
    ///   --skip-index I,J 건너뛸 조합 인덱스(0-based, 쉼표 구분) — 스택 오버플로처럼
    ///                    프로세스를 죽이는 판을 빼고 나머지를 마저 돌릴 때
    ///   --logdir DIR     실패 로그 폴더 (기본 ./botsim-logs)
    ///   --list           영웅/시나리오 키 목록만 출력하고 종료
    ///   --duo-plan       상호 영향 영웅 쌍 36쌍·시나리오 배정 65판(2026-12-26 문서)을
    ///                    덱 추가(기본 40장에 더 넣기)까지 적용해 2인으로 돌린다.
    ///                    --duo-game N 이면 배정표 N판만, --duo-out FILE 이면 TSV 결과 파일.
    ///                    팀업 사용·교차 방어·상호 영향 카드 사용 횟수를 판마다 집계한다
    ///
    /// 종료 코드: 0 = 문제 없음, 1 = 크래시/멈춤/이상 발견.
    /// </summary>
    public static partial class BotSim
    {
        private sealed class Opts
        {
            public int Games = 20;
            public bool All;
            public int Seed = 1;
            public int? ExactSeed;
            public int Rounds = 40;
            public List<string> Heroes;
            public string Hero2;
            public List<string> Scenarios;
            public string Difficulty = "both";
            public int Players = 1;
            public bool Strong;
            public bool Isolate;
            public int TimeoutSec = 30;
            public string LogDir = "botsim-logs";
            public int Offset;
            public HashSet<int> SkipIndexes = new HashSet<int>();
            public bool List;
            public bool DuoPlan;
            public int DuoGame;
            public string DuoOut;
        }

        private sealed class Result
        {
            public string Hero, Hero2, Scenario, Difficulty;
            public bool Strong;
            public int Seed, Rounds, RoundsLimit;
            public bool Ended, Won;
            public string Status = "ok";       // ok | crash | stall | anomaly | timeout | unfinished
            public string Detail = "";
            public string EndReason = "";
            public int MaxVillainStage, MaxMainStage;   // 도달한 최대 단계 index (후반 커버리지 지표)
            public long Ms;
            public string LogFile = "";
            // 듀오 플랜(--duo-plan) 전용 집계
            public int PairNo;
            public int GameNo;
            public string PairLabel = "", DeckAddLabel = "", DeckSizes = "", DeckCheckLabel = "";
            public int TeamUpUses, CrossDefenses;
            public List<string> MutualUses = new List<string>();
            public List<string> AddedUsed = new List<string>();
        }

        public static int Run(string[] args)
        {
            Opts o = Parse(args.Skip(1).ToArray());
            if (o == null) return 2;
            if (o.DuoPlan) return RunDuoPlan(o);

            var heroes = CardDatabase.HeroDecks.Select(h => h.Key).ToList();
            var scenarios = CardDatabase.Scenarios.Select(s => s.Key).ToList();
            if (o.List)
            {
                Console.WriteLine("영웅 " + heroes.Count + ": " + string.Join(", ", heroes));
                Console.WriteLine();
                Console.WriteLine("시나리오 " + scenarios.Count + ": " + string.Join(", ", scenarios));
                return 0;
            }
            if (o.Heroes != null) heroes = Filter(heroes, o.Heroes, "영웅");
            if (o.Scenarios != null) scenarios = Filter(scenarios, o.Scenarios, "시나리오");
            if (heroes.Count == 0 || scenarios.Count == 0) return 2;

            // 조합 생성: 전 조합을 시드로 섞어 앞에서부터 — 같은 시드면 항상 같은 순서/재현
            var combos = new List<(string hero, string scenario)>();
            foreach (string h in heroes)
                foreach (string s in scenarios)
                    combos.Add((h, s));
            var rng = new Random(o.Seed);
            for (int i = combos.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (combos[i], combos[j]) = (combos[j], combos[i]);
            }
            int total = o.All ? combos.Count : Math.Min(o.Games, combos.Count);
            var indexed = combos.Select((c, idx) => (idx, c.hero, c.scenario))
                                .Skip(Math.Max(0, o.Offset))
                                .Where(x => !o.SkipIndexes.Contains(x.idx))
                                .Take(o.All ? int.MaxValue : total)
                                .ToList();
            total = indexed.Count;

            Console.WriteLine($"botsim — {total}판 (영웅 {heroes.Count} × 시나리오 {scenarios.Count} 중, " +
                              $"{o.Players}인, 난이도 {o.Difficulty}, 최대 {o.Rounds}라운드, 시드 {o.Seed}" +
                              (o.Strong ? ", 강화 봇" : "") +
                              (o.Isolate ? $", 프로세스 분리·판당 {o.TimeoutSec}초" : "") + ")");

            var results = new List<Result>();
            var sw = Stopwatch.StartNew();
            for (int n = 0; n < indexed.Count; n++)
            {
                int i = indexed[n].idx;
                string hero = indexed[n].hero, scenario = indexed[n].scenario;
                string diff = o.Difficulty == "both" ? (i % 2 == 0 ? "normal" : "expert") : o.Difficulty;
                // --exact-seed 면 조합 인덱스를 섞지 않는다 — 좁혀서 다시 돌려도 같은 판 재현
                int seed = o.ExactSeed ?? (o.Seed * 1000003 + i * 7919 + 17);
                string hero2 = "";
                if (o.Players >= 2)
                {
                    if (!string.IsNullOrEmpty(o.Hero2)) hero2 = o.Hero2;
                    else
                    {
                        // 시드 기반 무작위 파트너 — 고정 "다음 영웅"보다 상호작용이 다양하다.
                        // 판 시드에서 파생하므로 --exact-seed 재현 시에도 같은 파트너가 나온다.
                        var partnerRng = new Random(seed ^ 0x2b2b);
                        do { hero2 = heroes[partnerRng.Next(heroes.Count)]; }
                        while (heroes.Count > 1 && hero2 == hero);
                    }
                }

                Console.WriteLine($"  ▶ [{i + 1}] {hero}{(hero2 != "" ? "+" + hero2 : "")} vs {scenario} ({diff}, seed {seed})");
                Console.Out.Flush();
                Result r = o.Isolate
                    ? RunIsolated(o, hero, hero2, scenario, diff, seed)
                    : PlayOneTimed(o, hero, hero2, scenario, diff, seed);
                results.Add(r);

                string mark = r.Status == "ok" ? "·" : "✗";
                Console.WriteLine($"  {mark} [{i + 1}] {hero}{(hero2 != "" ? "+" + hero2 : "")} vs {scenario} ({diff}, seed {seed}) " +
                                  $"round={r.Rounds} {(r.Ended ? (r.Won ? "승리" : "패배") : "미종료")} {r.Ms}ms" +
                                  (r.Ended && !r.Won && r.EndReason != "" ? $" ({r.EndReason})" : "") +
                                  (r.Status == "ok" ? "" : $"  ** {r.Status}: {r.Detail}"));
            }
            sw.Stop();

            int bad = results.Count(r => r.Status != "ok" && r.Status != "unfinished");
            int unfinished = results.Count(r => r.Status == "unfinished");
            int wins = results.Count(r => r.Ended && r.Won);
            int ended = results.Count(r => r.Ended);
            Console.WriteLine();
            Console.WriteLine($"botsim 결과 — {results.Count}판 / 종료 {ended} (승 {wins} · 패 {ended - wins}) / " +
                              $"미종료 {unfinished} / 문제 {bad} / 총 {sw.Elapsed.TotalSeconds:F1}초");
            if (results.Count > 0)
                Console.WriteLine($"  라운드 — 평균 {results.Average(r => r.Rounds):F1} · 최대 {results.Max(r => r.Rounds)} · " +
                                  $"10라운드 이상 {results.Count(r => r.Rounds >= 10)}판 · 15라운드 이상 {results.Count(r => r.Rounds >= 15)}판");
                Console.WriteLine($"  단계 — 빌런 2단계 이상 {results.Count(r => r.MaxVillainStage >= 1)}판 · " +
                                  $"빌런 3단계 이상 {results.Count(r => r.MaxVillainStage >= 2)}판 · " +
                                  $"메인 2단계 이상 {results.Count(r => r.MaxMainStage >= 1)}판 · " +
                                  $"메인 3단계 이상 {results.Count(r => r.MaxMainStage >= 2)}판");
            foreach (Result r in results.Where(r => r.Status != "ok"))
                Console.WriteLine($"  ✗ {r.Hero} vs {r.Scenario} ({r.Difficulty}, seed {r.Seed}) {r.Status}: {r.Detail}" +
                                  (r.LogFile != "" ? $"  → {r.LogFile}" : ""));
            if (bad > 0) Console.WriteLine("실패 판은 로그 파일의 재현 줄(--exact-seed 포함)을 그대로 복사해 재현할 수 있습니다.");
            return bad == 0 ? 0 : 1;
        }

        /// <summary>자식 프로세스 1판 모드 — 결과 한 줄(JSON-ish)을 stdout 마지막 줄에 찍는다.</summary>
        public static int RunOne(string[] args)
        {
            // --botsim-one hero hero2 scenario difficulty seed rounds logdir [strong]
            string hero = args[1], hero2 = args[2], scenario = args[3], diff = args[4];
            int seed = int.Parse(args[5]), rounds = int.Parse(args[6]);
            string logDir = args.Length > 7 ? args[7] : "botsim-logs";
            bool strong = args.Length > 8 && args[8] == "strong";
            Result r = PlayOne(hero, hero2 == "-" ? "" : hero2, scenario, diff, seed, rounds, logDir, strong);
            Console.WriteLine("RESULT|" + r.Status + "|" + r.Rounds + "|" + (r.Ended ? 1 : 0) + "|" +
                              (r.Won ? 1 : 0) + "|" + r.Ms + "|" + r.LogFile + "|" +
                              r.Detail.Replace("\n", " ").Replace("|", "/"));
            return r.Status == "ok" || r.Status == "unfinished" ? 0 : 1;
        }

        /// <summary>
        /// --isolate 없이 빠르게 돌리되 판당 타임아웃만 거는 경로.
        /// 엔진 내부 무한 루프면 Task 가 안 끝나므로 그 판만 timeout 으로 기록하고 계속 간다
        /// (좀비 스레드는 프로세스 종료 시 함께 죽는다). 걸린 조합은 --isolate 로 좁혀 확인.
        /// </summary>
        private static Result PlayOneTimed(Opts o, string hero, string hero2, string scenario, string diff, int seed, DuoSpec duo = null)
        {
            if (o.TimeoutSec <= 0)
                return PlayOne(hero, hero2, scenario, diff, seed, o.Rounds, o.LogDir, o.Strong, duo);
            var task = System.Threading.Tasks.Task.Run(
                () => PlayOne(hero, hero2, scenario, diff, seed, o.Rounds, o.LogDir, o.Strong, duo));
            if (task.Wait(o.TimeoutSec * 1000)) return task.Result;
            var r = new Result
            {
                Hero = hero, Hero2 = hero2, Scenario = scenario, Difficulty = diff, Strong = o.Strong,
                Seed = seed, RoundsLimit = o.Rounds, Status = "timeout",
                Detail = o.TimeoutSec + "초 안에 안 끝남 (엔진 내부 무한 루프 의심 — --isolate 로 확인)",
                Ms = o.TimeoutSec * 1000L,
            };
            if (duo != null) FillDuoResult(r, duo);
            r.LogFile = WriteLog(o.LogDir, r, null, r.Detail);
            return r;
        }

        private static Result RunIsolated(Opts o, string hero, string hero2, string scenario, string diff, int seed)
        {
            var r = new Result { Hero = hero, Hero2 = hero2, Scenario = scenario, Difficulty = diff, Strong = o.Strong, Seed = seed, RoundsLimit = o.Rounds };
            string dll = typeof(BotSim).Assembly.Location;
            var psi = new ProcessStartInfo("dotnet",
                $"\"{dll}\" --botsim-one {hero} {(hero2 == "" ? "-" : hero2)} {scenario} {diff} {seed} {o.Rounds} \"{o.LogDir}\"" +
                (o.Strong ? " strong" : ""))
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            var sw = Stopwatch.StartNew();
            using (Process p = Process.Start(psi))
            {
                string stdout = p.StandardOutput.ReadToEndAsync().GetAwaiter().GetResult();
                if (!p.WaitForExit(o.TimeoutSec * 1000))
                {
                    try { p.Kill(entireProcessTree: true); } catch { }
                    r.Status = "timeout";
                    r.Detail = o.TimeoutSec + "초 안에 안 끝남 (엔진 내부 무한 루프 의심)";
                    r.Ms = sw.ElapsedMilliseconds;
                    r.LogFile = WriteLog(o.LogDir, r, null, "timeout\n" + stdout);
                    return r;
                }
                string line = stdout.Split('\n').Select(l => l.Trim())
                                    .LastOrDefault(l => l.StartsWith("RESULT|"));
                if (line == null)
                {
                    r.Status = "crash";
                    r.Detail = "자식 프로세스 비정상 종료 (exit " + p.ExitCode + ")";
                    r.LogFile = WriteLog(o.LogDir, r, null, stdout + "\n" + p.StandardError.ReadToEnd());
                }
                else
                {
                    string[] f = line.Split(new[] { '|' }, 8);
                    r.Status = f[1];
                    int.TryParse(f[2], out r.Rounds);
                    r.Ended = f[3] == "1";
                    r.Won = f[4] == "1";
                    long.TryParse(f[5], out r.Ms);
                    r.LogFile = f[6];
                    r.Detail = f.Length > 7 ? f[7] : "";
                }
            }
            return r;
        }

        // ────────────────────────────────────────────── 1판 자동 플레이

        private sealed class StallException : Exception
        {
            public StallException(string msg) : base(msg) { }
        }

        private static Result PlayOne(string hero, string hero2, string scenario, string diff,
                                      int seed, int maxRounds, string logDir, bool strong = false,
                                      DuoSpec duo = null)
        {
            var r = new Result { Hero = hero, Hero2 = hero2, Scenario = scenario, Difficulty = diff, Strong = strong, Seed = seed, RoundsLimit = maxRounds };
            if (duo != null) FillDuoResult(r, duo);
            var sw = Stopwatch.StartNew();
            // 봇 결제에서는 팀업 카드를 만능 자원 재료로 먼저 버리지 않는다(StubUi 보호).
            var ui = new StubUi { ProtectTeamUpCards = true };
            var rng = new Random(seed ^ 0x5eed);
            var promptCounts = new Dictionary<string, int>();
            int promptTotal = 0;
            Game g = null;
            HashSet<Card> auditBaseline = null;
            bool auditEach = Environment.GetEnvironmentVariable("BOTSIM_AUDIT_EACH") == "1";
            string lastAnomaly = null, lastAnomalyPrompt = null;
            try
            {
                g = new Game(ui, seed);
                // Progress 를 비워 두면 해금·캠페인 순서 잠금 검사를 건너뛴다
                // (엔진의 잠금 자체는 그대로 — 봇이 전 조합을 돌리기 위한 우회).

                // ── 듀오 플랜 집계 — 감시 카드(팀업·추가·상호 영향)의 구역 전이로 사용을 센다.
                // 선택 창·결제·턴 경계마다 체크포인트를 찍어, 손패에서 플레이 영역으로
                // 들어가거나(업그레이드·동료·서포트) 결제 대상 카드로 버려지면(이벤트) 사용으로 본다.
                // 결제 재료로 버려진 카드는 사용으로 세지 않되, 자원 카드는 재료로 쓰는 것 자체가 사용이다.
                var watchPrev = new Dictionary<Card, Zone>();
                var watchUses = new Dictionary<string, int>();
                Card lastPlayingCard = null;
                bool paymentSinceCheckpoint = false;
                string pendingPromptTitle = null;
                void DuoCheckpoint()
                {
                    if (duo == null || g == null) return;
                    foreach (var (card, zone) in CollectAllCards(g))
                    {
                        if (card.Def == null || !duo.Watch.Contains(card.Def.Code)) continue;
                        if (!watchPrev.TryGetValue(card, out Zone prev))
                        {
                            watchPrev[card] = card.Zone;
                            continue;
                        }
                        Zone now = card.Zone;
                        if (now != prev)
                        {
                            bool used = false;
                            if (now == Zone.Play && prev != Zone.Play) used = true;
                            else if (prev == Zone.Hand && now == Zone.Discard)
                            {
                                if (card == lastPlayingCard) used = true;
                                else if (card.Def.Kind == CardType.Resource && paymentSinceCheckpoint) used = true;
                                else if (card.Def.Cost <= 0 && !paymentSinceCheckpoint) used = true;
                                else if (pendingPromptTitle != null && pendingPromptTitle == card.Name) used = true;
                            }
                            else if (prev == Zone.Hand && now == Zone.Removed) used = true;
                            if (used)
                            {
                                watchUses.TryGetValue(card.Def.Code, out int u);
                                watchUses[card.Def.Code] = u + 1;
                            }
                            watchPrev[card] = now;
                        }
                    }
                    lastPlayingCard = null;
                    paymentSinceCheckpoint = false;
                    pendingPromptTitle = null;
                    r.TeamUpUses = watchUses.Where(kv => DeckRules.IsTeamUpCard(kv.Key)).Sum(kv => kv.Value);
                    r.MutualUses = watchUses.OrderBy(kv => kv.Key)
                        .Select(kv => kv.Key + "×" + kv.Value).ToList();
                    r.AddedUsed = duo.AddedCodes.Distinct()
                        .Where(c => watchUses.ContainsKey(c)).ToList();
                }
                if (duo != null)
                {
                    ui.PayOverride = req =>
                    {
                        DuoCheckpoint();
                        lastPlayingCard = req.PlayingCard;
                        paymentSinceCheckpoint = true;
                        return null;   // 기본 자동 결제로 넘긴다
                    };
                }

                ui.Chooser = p =>
                {
                    DuoCheckpoint();
                    // 선택 창 폭주 = 무한 루프 신호. 같은 창이 비정상적으로 반복되면 멈춤으로 판정.
                    promptTotal++;
                    string sig = p.Title + "|" + p.Options.Count;
                    promptCounts.TryGetValue(sig, out int n);
                    promptCounts[sig] = n + 1;
                    if (promptTotal > 60000 || n > 4000)
                        throw new StallException($"선택 창 폭주: '{p.Title}' {n}회 (총 {promptTotal}회)");
                    if (auditEach && auditBaseline != null)
                    {
                        // 공개 중인 조우 카드는 잠시 어느 구역에도 없어 오탐이 난다.
                        // 같은 이상이 다른 선택 창에서도 이어질 때만 진짜로 본다.
                        string an = g.IsRevealing ? null : CheckInvariants(g, auditBaseline);
                        // BOTSIM_AUDIT_FIRST=1 — 첫 이상에서 즉시 멈춰 발생 지점을 특정한다(잔여 이상 추적용).
                        if (an != null && Environment.GetEnvironmentVariable("BOTSIM_AUDIT_FIRST") == "1" &&
                            (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BOTSIM_AUDIT_MATCH")) ||
                             an.Contains(Environment.GetEnvironmentVariable("BOTSIM_AUDIT_MATCH"))))
                            throw new StallException("AUDIT-FIRST " + an + " prompt=" + p.Title +
                                " logtail=" + string.Join(" / ", g.Log.Skip(Math.Max(0, g.Log.Count - 12))));
                        if (an != null && an == lastAnomaly && p.Title != lastAnomalyPrompt)
                            throw new StallException("AUDIT-EACH " + an + " prompt=" + p.Title +
                                " logtail=" + string.Join(" / ", g.Log.Skip(Math.Max(0, g.Log.Count - 8))));
                        if (an != lastAnomaly) { lastAnomaly = an; lastAnomalyPrompt = p.Title; }
                    }
                    int picked = Choose(ui, g, rng, p, strong);
                    if (duo != null)
                    {
                        pendingPromptTitle = p.Title;
                        if ((p.Title == "방어 선택" || p.Mode == ChoiceMode.Defense) &&
                            picked >= 0 && picked < p.Options.Count &&
                            (p.Options[picked].Tag as string ?? "").StartsWith("cross", StringComparison.Ordinal))
                            r.CrossDefenses++;
                    }
                    return picked;
                };
                ui.MultiChooser = p =>
                {
                    // 난입 다중 선택: 쓸 수 있는 것 중 첫 장만 (반응 경로를 실제로 태운다)
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Enabled) return new List<int> { i };
                    return new List<int>();
                };

                ScenarioInfo sc = CardDatabase.Scenario(scenario);
                string module = sc != null && !string.IsNullOrEmpty(sc.Recommend) ? sc.Recommend : null;
                var setup = new GameSetup(scenario,
                    diff == "expert" ? Difficulty.Expert : Difficulty.Normal, module, hero);
                if (!string.IsNullOrEmpty(hero2)) { setup.PlayerCount = 2; setup.HeroKey2 = hero2; }
                if (duo != null)
                {
                    setup.CustomDeck = duo.Deck1;
                    setup.CustomDeckName = "듀오 플랜 " + duo.PairNo + "번 쌍";
                    setup.CustomDeck2 = duo.Deck2;
                    setup.CustomDeck2Name = "듀오 플랜 " + duo.PairNo + "번 쌍";
                }
                g.NewGame(setup);
                DuoCheckpoint();
                // 카드 총량 보존 검사용 기준선 — 셋업 직후 존재하는 카드 인스턴스 전부
                var baseline = new HashSet<Card>(CollectAllCards(g).Select(x => x.card));
                auditBaseline = baseline;

                int guard = 0;
                var strongState = new StrongState();
                while (!g.GameEnded && g.Round <= maxRounds)
                {
                    if (++guard > maxRounds * 4 + 40)
                        throw new StallException($"턴 가드 초과 (round={g.Round}, phase={g.Phase})");
                    if (g.Phase != Phase.Player)
                        throw new StallException($"플레이어 페이즈로 안 돌아옴 (round={g.Round}, phase={g.Phase})");

                    int roundBefore = g.Round, activeBefore = g.ActiveIndex;
                    if (strong) ApplyStrongAssist(g, strongState, preVillainPhase: false);
                    RunTurn(g, rng, strong);
                    DuoCheckpoint();
                    // 빌런 페이즈 직전 보조 — 체력 하한으로 한 페이즈 버스트에 죽지 않게 하고,
                    // 메인 음모 위협은 최종 단계면 상한, 오래 머문 단계면 하한을 건다.
                    if (strong && !g.GameEnded && g.Phase == Phase.Player)
                        ApplyStrongAssist(g, strongState, preVillainPhase: true);
                    if (!g.GameEnded && g.Phase == Phase.Player) g.EndPlayerPhase();
                    DuoCheckpoint();
                    // 2인은 한 명 턴 종료 시 라운드가 아니라 다음 플레이어로 넘어간다
                    if (!g.GameEnded && g.Round == roundBefore && g.ActiveIndex == activeBefore &&
                        g.Phase == Phase.Player)
                        throw new StallException($"턴이 안 넘어감 (round={g.Round}, active={g.ActiveIndex})");

                    r.MaxVillainStage = Math.Max(r.MaxVillainStage, g.VillainStage);
                    r.MaxMainStage = Math.Max(r.MaxMainStage, g.MainStageIndex);
                    string anomaly = CheckInvariants(g, baseline);
                    if (anomaly != null)
                    {
                        r.Status = "anomaly";
                        r.Detail = anomaly + $" (round={g.Round})";
                        break;
                    }
                }

                DuoCheckpoint();
                r.Rounds = g.Round;
                r.Ended = g.GameEnded;
                r.Won = g.PlayerWon;
                r.EndReason = g.EndReason ?? "";
                if (r.Status == "ok" && !g.GameEnded) r.Status = "unfinished";
                if (r.Status == "unfinished") r.Detail = maxRounds + "라운드 도달";
            }
            catch (StallException ex)
            {
                r.Status = "stall";
                r.Detail = ex.Message;
                if (g != null) r.Rounds = g.Round;
                r.LogFile = WriteLog(logDir, r, g, ex.ToString(), promptCounts);
            }
            catch (Exception ex)
            {
                r.Status = "crash";
                r.Detail = ex.GetType().Name + ": " + ex.Message;
                if (g != null) r.Rounds = g.Round;
                r.LogFile = WriteLog(logDir, r, g, ex.ToString(), promptCounts);
            }
            r.Ms = sw.ElapsedMilliseconds;
            if (r.Status == "anomaly")
                r.LogFile = WriteLog(logDir, r, g, r.Detail, promptCounts);
            return r;
        }

        /// <summary>강화 봇 단계 추적 — 같은 빌런/메인 단계에 몇 라운드 머물렀는지.</summary>
        private sealed class StrongState
        {
            public string VillainKey = "";
            public int VillainSince;
            public string MainKey = "";
            public int MainSince;
        }

        /// <summary>
        /// 강화 봇 생존·진행 보조(--strong 전용). 엔진 규칙은 건드리지 않고 봇 하네스가
        /// 수치만 조정한다 — 목적은 약한 봇이 초반에 죽어 못 밟는 후반 단계(빌런 2·3단계,
        /// 메인 음모 후반, 조우 덱 재셔플 이후)를 밟는 것이다.
        ///  · 턴 시작: 히어로 체력이 8 미만으로 안 떨어지게(플레이 중 자해 사망 방지),
        ///    같은 빌런 단계 4라운드째부터 빌런 누적 피해 하한(격파는 봇 공격으로).
        ///  · 빌런 페이즈 직전: 히어로 체력 완전 회복(한 페이즈 버스트 생존),
        ///    최종(패배) 메인 단계는 위협 0으로 상한, 오래 머문 비최종 단계는
        ///    위협 하한(임계치-2 → 에스컬레이션으로 자연 진행).
        /// 직접 대입이라 피해/위협 트리거를 우회한다 — 이상이 나오면 보조가 만든
        /// 도달 불가능 상태인지 먼저 의심할 것.
        /// </summary>
        private static void ApplyStrongAssist(Game g, StrongState st, bool preVillainPhase)
        {
            if (g.GameEnded) return;

            // 단계 추적 갱신
            string villainKey = g.VillainStage + "|" + (g.Villain != null ? g.Villain.Def.Code : "-") +
                                "|" + string.Join(",", g.CrewVillains.Select(c => c.Def.Code));
            if (villainKey != st.VillainKey) { st.VillainKey = villainKey; st.VillainSince = g.Round; }
            string mainKey = g.MainStageIndex + "|" + (g.MainScheme != null ? g.MainScheme.Def.Code : "-");
            if (mainKey != st.MainKey) { st.MainKey = mainKey; st.MainSince = g.Round; }

            // 히어로 체력 하한
            int hpFloor = preVillainPhase ? 99 : 8;
            foreach (PlayerState p in g.Players)
            {
                if (p.Defeated || p.Identity == null || p.Identity.MaxHp <= 0) continue;
                int leave = Math.Min(hpFloor, p.Identity.MaxHp);
                if (p.Identity.Damage > p.Identity.MaxHp - leave)
                    p.Identity.Damage = Math.Max(0, p.Identity.MaxHp - leave);
                // 빌런 페이즈 버스트(빌런+하수인 무리+배신)가 최대 체력을 넘는 판이 많아
                // 강인함 1장을 쥐여 첫 피해 인스턴스를 막는다(합법 상태라 부작용이 적다).
                if (preVillainPhase && !p.Identity.Tough)
                {
                    p.Identity.Status |= Status.Tough;
                    if (p.Identity.ToughCards < 1) p.Identity.ToughCards = 1;
                }
            }

            if (!preVillainPhase)
            {
                // 빌런 피해 하한 — 같은 단계에 오래 머물면 격파 직전까지만 밀어 준다.
                int villainAge = g.Round - st.VillainSince;
                if (villainAge >= 3)
                {
                    var targets = g.CrewVillains.Count > 0 ? g.CrewVillains.ToList()
                        : g.Villain != null ? new List<Card> { g.Villain } : new List<Card>();
                    int remain = villainAge >= 5 ? 2 : 4;
                    foreach (Card v in targets)
                    {
                        if (v == null || v.NoHitPoints || v.MaxHp <= remain) continue;
                        if (v.Damage < v.MaxHp - remain) v.Damage = v.MaxHp - remain;
                    }
                }
                return;
            }

            // 메인 음모 위협 조정 — 베놈 고블린(음모 3장)·타워 디펜스는 전용 진행이라 제외.
            if (g.IsVenomGoblin || g.IsTowerDefense) return;
            int max = g.MainSchemeMax;
            if (max <= 0 || max >= 999 || g.MainScheme == null) return;
            MainStageInfo stage = g.CurrentMainStage;
            if (stage != null && stage.Lose)
            {
                int cap = 0;
                if (g.Threat > cap) g.Threat = cap;
            }
            else if (g.Round - st.MainSince >= 3)
            {
                int floor = Math.Max(0, max - 2);
                if (g.Threat < floor) g.Threat = floor;
            }
        }

        /// <summary>선택 창 자동 응답 — 방어만 조금 똑똑하게, 나머지는 시드 무작위(경로 다양화).
        /// 테스트가 봇 선택을 직접 검증할 수 있게 internal 로 둔다.</summary>
        internal static int Choose(StubUi ui, Game g, Random rng, ChoicePrompt p, bool strong = false)
        {
            var enabled = new List<int>();
            for (int i = 0; i < p.Options.Count; i++)
                // 정리1D — 39065 규칙 찾아보기 선언은 봇이 하지 않는다(봇은 규칙을 찾아보지 않음).
                if (p.Options[i].Enabled && (p.Options[i].Tag as string) != "ruleLookup39065" &&
                    (p.Options[i].Tag as string) != "ruleLookup39065Confirm")
                    enabled.Add(i);
            if (enabled.Count == 0)
                // 선언만 남아 있으면 그만두고(-1), 전부 비활성인 강제 창은 예전처럼 첫 후보.
                return p.Options.Any(o => o.Enabled) ? -1 : (p.Options.Count > 0 ? 0 : -1);
            if (p.Title == "손패 버림") return -1;   // 선택 버림은 봇이 하지 않는다(손패 유지)

            // 팀업 교체(셋업) — 상호 영향 카드를 실제로 쓰게 항상 교체한다.
            // 예전에는 무작위라 절반은 '그대로 둔다'를 골라 팀업 카드가 덱에 안 들어갔다.
            if (p.Title != null && p.Title.StartsWith("팀업 교체"))
            {
                foreach (int i in enabled)
                    if ((p.Options[i].Tag as string) == "swap") return i;
            }
            // 탐사 보도(52024) 일상 난입 — 형태를 맞춰 기다린 카드라 무작위 거절 없이 쓴다.
            if (p.Title == "탐사 보도") return enabled[0];

            if (p.Title == "방어 선택" || p.Mode == ChoiceMode.Defense)
            {
                int dmg = p.Amount;
                string Tag(int i) => p.Options[i].Tag as string ?? "";
                int Find(string tag)
                {
                    foreach (int i in enabled) if (Tag(i) == tag) return i;
                    return -1;
                }
                int FindPrefix(string prefix)
                {
                    foreach (int i in enabled)
                        if (Tag(i).StartsWith(prefix, StringComparison.Ordinal)) return i;
                    return -1;
                }

                // ── 교차 방어 — 다른 플레이어가 대신 막는 선택지(crosshero/crossally 등).
                // 예전에는 태그가 "hero"/"ally"와 정확히 같은 것만 찾아 교차 방어를
                // 한 번도 고르지 않았다. 맞는 쪽이 스스로 못 막거나(소진·일상 형태)
                // 막아도 죽는 상황이고, 대신 막는 쪽이 살아남을 때만 고른다
                // (상대까지 같이 위험하면 그냥 맞는 기존 판단으로 떨어진다).
                PlayerState target = p.PlayerIndex >= 0 && p.PlayerIndex < g.Players.Count
                    ? g.Players[p.PlayerIndex] : g.Active;
                int targetHp = target != null && target.Identity != null
                    ? target.Identity.MaxHp - target.Identity.Damage : 99;
                int ownHero = Find("hero"), ownAlly = Find("ally");
                bool ownHeroSaves = ownHero >= 0 && target != null &&
                                    dmg - target.HeroDef_ < targetHp;
                bool needCross = ownAlly < 0 && !ownHeroSaves && (dmg >= 3 || dmg >= targetHp);
                // 맞는 쪽 체력이 낮고 상대가 훨씬 건강하면, 스스로 막을 수 있어도
                // 상대가 대신 막아 맞는 쪽을 살려 둔다(강화 봇은 기준을 조금 낮춘다).
                if (!needCross && ownAlly < 0 && dmg >= 3 && targetHp <= (strong ? 4 : 3))
                    needCross = true;
                if (needCross)
                {
                    // 소진 없이 막는 교차 방어(밤프!·하루 종일 할 수도 있어)가 있으면 먼저.
                    int crossFree = FindPrefix("crossbamf:");
                    if (crossFree < 0) crossFree = FindPrefix("crossallday:");
                    if (crossFree >= 0) return crossFree;
                    // 큰 피해는 상대 동료 희생이 상대 히어로 소진보다 싸다.
                    if (dmg >= 5)
                    {
                        int crossAllyBig = FindPrefix("crossally:");
                        if (crossAllyBig >= 0) return crossAllyBig;
                    }
                    int crossHero = FindPrefix("crosshero:");
                    if (crossHero >= 0)
                    {
                        int hi = p.Options[crossHero].PlayerIndex;
                        PlayerState helper = hi >= 0 && hi < g.Players.Count ? g.Players[hi] : null;
                        int helperHp = helper != null && helper.Identity != null
                            ? helper.Identity.MaxHp - helper.Identity.Damage : 0;
                        int helperTakes = helper != null ? Math.Max(0, dmg - helper.HeroDef_) : dmg;
                        // 대신 막고도 살아남고, 맞는 쪽보다 건강할 때만 대신 막는다.
                        if (helperHp > helperTakes && helperHp > targetHp) return crossHero;
                    }
                    int crossAlly = FindPrefix("crossally:");
                    if (crossAlly >= 0 && dmg >= targetHp) return crossAlly;   // 죽을 위기면 동료 희생
                }

                if (strong)
                {
                    // 강화 봇: 큰 피해는 동료 희생, 중간은 히어로 방어, 1점도 히어로 체력이
                    // 낮으면 막는다. 그냥 맞기(첫 선택지)는 마지막 수단.
                    if (dmg >= 5 && ownAlly >= 0) return ownAlly;
                    if ((dmg >= 2 || targetHp <= 5) && ownHero >= 0) return ownHero;
                    if (ownAlly >= 0) return ownAlly;
                    return enabled[0];
                }
                // 큰 피해는 히어로가 막고, 중간은 동료, 작으면 그냥 맞는다
                if (dmg >= 3 && ownHero >= 0) return ownHero;
                if (dmg >= 2 && ownAlly >= 0) return ownAlly;
                return enabled[0];
            }
            if (strong && p.Mode == ChoiceMode.TargetEnemy)
            {
                // 강화 봇: 하수인 무리가 쌓여 한 페이즈에 죽는 게 조기 패배의 주원인이라
                // 남은 체력이 가장 적은 하수인부터 정리한다(빌런이 격파 직전이면 빌런).
                var cards = enabled.Select(i => (i, c: p.Options[i].Tag as Card))
                                   .Where(x => x.c != null).ToList();
                var villain = cards.FirstOrDefault(x => x.c.Def.Kind == CardType.Villain);
                if (villain.c != null && villain.c.MaxHp - villain.c.Damage <= 2) return villain.i;
                var minion = cards.Where(x => x.c.Def.Kind == CardType.Minion)
                                  .OrderBy(x => x.c.MaxHp - x.c.Damage)
                                  .ThenByDescending(x => x.c.Def.Atk)
                                  .FirstOrDefault();
                if (minion.c != null) return minion.i;
                if (cards.Count > 0) return cards[0].i;
            }
            if (strong && p.Mode == ChoiceMode.TargetScheme)
            {
                // 강화 봇: 부가 음모부터 격파해 위기/가속/위험 아이콘을 지운다.
                // 메인 음모는 최종 단계 위협을 보조가 상한으로 잡으므로 후순위.
                var cards = enabled.Select(i => (i, c: p.Options[i].Tag as Card))
                                   .Where(x => x.c != null).ToList();
                var side = cards.Where(x => x.c.Def.Kind == CardType.SideScheme)
                                .OrderBy(x => x.c.Threat)
                                .FirstOrDefault();
                if (side.c != null) return side.i;
                if (cards.Count > 0) return cards[0].i;
            }
            // 취소 가능한 난입/반응 창: 70%(강화 봇 85%)는 실제로 써서 반응 경로를 태운다
            if (p.Cancelable && rng.NextDouble() < (strong ? 0.15 : 0.3)) return -1;
            // '안 쓴다/취소/넘기기' 선택지는 대안이 있으면 무작위 풀에서 뺀다(봇이 너무 빨리 무너지는 것 방지)
            var active = enabled.Where(i =>
            {
                string l = p.Options[i].Label ?? "";
                return !l.Contains("안 쓴다") && !l.Contains("안쓰") && !l.Contains("취소") &&
                       !l.Contains("넘기") && !l.Contains("하지 않");
            }).ToList();
            if (active.Count > 0) enabled = active;
            return enabled[rng.Next(enabled.Count)];
        }

        /// <summary>일상 형태여야 쓰는 팀업(어린 사랑·탐사 보도)을 어느 한쪽이 들고 있고
        /// 두 캐릭터가 플레이에 있어, 이 플레이어가 일상 형태로 맞춰야 하는가.
        /// 어린 사랑은 일상 행동, 탐사 보도는 일상 난입이라 둘 다 일상 형태가 전제다.
        /// 상대 손패까지 보는 건 봇 하네스의 협동 판단이다(사람 플레이어 정보 은닉과 무관).</summary>
        internal static bool WantsAlterEgoTeamUp(Game g, PlayerState p)
        {
            if (g == null || p == null || p.HeroDeck == null) return false;
            foreach (PlayerState q in g.Players)
            {
                if (q == null || q.Defeated) continue;
                foreach (Card c in q.Hand)
                {
                    if (c == null || c.Def == null) continue;
                    string code = c.Def.Code;
                    if (code != "27019" && code != "27050" && code != "52024") continue;
                    // 이 플레이어가 지명된 두 캐릭터 중 한쪽 아이덴티티일 때만 형태를 맞춘다
                    // (동료판으로 조건을 채우는 경우 아이덴티티 형태는 무관하다).
                    if (!DeckRules.TeamUpHeroMatches(p.HeroDeck.Key, code)) continue;
                    if (g.W63TeamUpCharactersInPlay(code)) return true;
                }
            }
            return false;
        }

        /// <summary>상대가 빌런 페이즈에 교차 방어가 필요할 만큼 위험한가.
        /// 체력이 낮거나, 일상 형태라 스스로 막을 수 없는데 체력도 넉넉하지 않은 경우.
        /// 이럴 때 봇은 기본 행동으로 소진하지 않고 히어로를 세워 둬야
        /// 방어 창에 교차 방어 선택지가 실제로 생긴다(둘 다 소진하면 선택지 자체가 없다).</summary>
        internal static bool PartnerNeedsCrossDefense(Game g, PlayerState p)
        {
            if (g == null || p == null || g.Players.Count < 2) return false;
            int myHp = p.Identity != null ? p.Identity.MaxHp - p.Identity.Damage : 0;
            foreach (PlayerState q in g.Players)
            {
                if (q == null || q == p || q.Defeated || q.Identity == null) continue;
                int qHp = q.Identity.MaxHp - q.Identity.Damage;
                if (myHp <= qHp) continue;   // 내가 더 위험하면 내 행동을 아끼지 않는다
                if (qHp <= 4) return true;
                if (q.Form == Form.AlterEgo && qHp <= 6) return true;
            }
            return false;
        }

        /// <summary>플레이어 턴 하나 — 형태·카드 플레이·동료·지원 활성화·기본 행동.
        /// 테스트가 봇 턴을 직접 검증할 수 있게 internal 로 둔다.</summary>
        internal static void RunTurn(Game g, Random rng, bool strong = false)
        {
            PlayerState p = g.Active;
            int saved = g.ActiveIndex;
            try
            {
                g.ActiveIndex = p.Index;
                if (p.Defeated) return;

                // 의무 카드는 일상 형태 소진 제거가 많아, 히어로로 뒤집기 전에 먼저 시도한다
                if (g.Form == Form.AlterEgo) TryEncounterActivations(g, p, obligationsOnly: true);

                // 형태: 체력 여유 있으면 히어로, 위험하면 일상으로 내려가 회복
                // (강화 봇은 더 오래 히어로로 버틴다 — 생존 보조가 뒤를 받친다)
                // 단, 어린 사랑·탐사 보도처럼 둘 다 일상 형태여야 쓰는 팀업을
                // 어느 한쪽이 들고 있으면 히어로로 뒤집지 않고 일상 형태로 맞춘다.
                // 들고 있는 쪽은 그 턴에 쓰고, 상대는 자기 턴에 일상으로 남아
                // 다음 라운드/빌런 페이즈(탐사 보도 난입)까지 형태가 이어진다.
                int hpLeft = p.Identity.MaxHp - p.Identity.Damage;
                int flipAt = strong ? 2 : 3;
                bool wantAlterTeamUp = WantsAlterEgoTeamUp(g, p);
                if (wantAlterTeamUp)
                {
                    if (g.Form == Form.Hero && !p.FormChangedThisRound) g.FlipForm();
                }
                else if (g.Form == Form.AlterEgo && !p.FormChangedThisRound && hpLeft > flipAt) g.FlipForm();
                else if (g.Form == Form.Hero && !p.FormChangedThisRound && hpLeft <= flipAt) g.FlipForm();
                if (g.Form == Form.AlterEgo && !p.Identity.Exhausted && p.Identity.Damage > 0) g.Recover();

                // 손패 플레이: 진전(손패/보드/로그 변화)이 없을 때까지 반복.
                // 자원 카드는 결제용으로 남기고, 나머지는 비용 비싼 순으로 시도한다
                // (못 내면 결제 취소로 손에 남으므로 다음 카드로 넘어간다).
                for (int iter = 0; iter < 30; iter++)
                {
                    if (g.GameEnded || g.Phase != Phase.Player) break;
                    // 강화 봇: 보드에 남는 카드(동료·업그레이드·서포트)를 먼저 깔아
                    // 후반까지 전력을 쌓고, 이벤트는 그다음. 기본 봇은 비용 비싼 순.
                    // 팀업 카드는 다른 카드 결제에 재료로 버려지기 전에 먼저 시도한다
                    // (결제 쪽 보호와 짝 — 조건이 안 맞아 못 내면 손에 남는다).
                    var candidates = strong
                        ? p.Hand.Where(c => c.Def.Kind != CardType.Resource)
                            .OrderBy(c => DeckRules.IsTeamUpCard(c.Def.Code) ? 0 : 1)
                            .ThenBy(c => c.Def.Kind == CardType.Event ? 1 : 0)
                            .ThenBy(c => c.Def.Cost)
                            .ToList()
                        : p.Hand.Where(c => c.Def.Kind != CardType.Resource)
                            .OrderBy(c => DeckRules.IsTeamUpCard(c.Def.Code) ? 0 : 1)
                            .ThenByDescending(c => c.Def.Cost)
                            .ToList();
                    bool progressed = false;
                    foreach (Card c in candidates)
                    {
                        if (g.GameEnded || g.Phase != Phase.Player) break;
                        if (!p.Hand.Contains(c)) continue;
                        int handBefore = p.Hand.Count, logBefore = g.Log.Count;
                        g.PlayCard(c);
                        if (p.Hand.Count != handBefore || g.Log.Count != logBefore) progressed = true;
                    }
                    if (!progressed) break;
                }

                // 보드의 지원/업그레이드 활성화 시도 (소진 비용 행동 등)
                foreach (Card c in p.Play.Where(x => !x.Exhausted && x.Def.Kind != CardType.Ally).ToList())
                {
                    if (g.GameEnded || g.Phase != Phase.Player) break;
                    if (p.Play.Contains(c) && !c.Exhausted) g.ActivateCard(c);
                }

                // 조우 영역 카드 행동 — 의무(소진 제거)·빌런/하수인/음모 부착물(자원 지불 제거 등).
                // p.Play 만 돌면 이 경로를 한 번도 안 밟는다.
                TryEncounterActivations(g, p, obligationsOnly: false);

                // 동료: 위협이 높거나 부가 음모가 깔려 있으면 저지, 아니면 공격
                // (부가 음모 격파/보상 경로를 밟기 위해 메인 위협이 낮아도 저지한다)
                // 강화 봇은 임계치 비율로 판단해 위협이 낮을 땐 빌런을 때려 단계를 진행시킨다.
                bool wantThwart = strong
                    ? g.SideSchemes.Count > 0 ||
                      (g.MainSchemeMax > 0 && g.MainSchemeMax < 999 && g.Threat * 2 >= g.MainSchemeMax)
                    : g.Threat >= 4 || g.SideSchemes.Count > 0;
                bool threatHigh = g.MainSchemeMax > 0 && g.MainSchemeMax < 999 &&
                                  g.Threat * 2 >= g.MainSchemeMax;
                // 상대가 위험하면 교차 방어용으로 세워 둘 자원을 남긴다.
                // 내 히어로가 서 있으면 그걸로 대신 막고, 히어로가 소진/일상이면
                // 동료 한 명을 남겨 crossally 선택지가 생기게 한다.
                bool partnerNeedsCross = PartnerNeedsCrossDefense(g, p);
                bool reserveAlly = partnerNeedsCross &&
                                   (p.Form != Form.Hero || p.Identity.Exhausted);
                int allyActed = 0;
                var readyAllies = p.Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted).ToList();
                foreach (Card a in readyAllies)
                {
                    if (g.GameEnded || g.Phase != Phase.Player) break;
                    if (!p.Play.Contains(a) || a.Exhausted) continue;
                    if (reserveAlly && a == readyAllies[readyAllies.Count - 1]) continue;
                    // 강화 봇: 부가 음모 저지는 첫 동료만 맡고 나머지는 적을 때린다
                    bool thwart = strong ? (threatHigh || (wantThwart && allyActed == 0)) : wantThwart;
                    allyActed++;
                    if (thwart) g.AllyThwart(a); else g.AllyAttack(a);
                }

                // 기본 행동 — 상대가 위험하고 내가 히어로로 서 있으면 소진하지 않고
                // 빌런 페이즈 교차 방어를 위해 준비 상태를 유지한다.
                if (!g.GameEnded && g.Phase == Phase.Player && !p.Identity.Exhausted)
                {
                    if (g.Form == Form.Hero)
                    {
                        if (partnerNeedsCross) { /* 교차 방어 대기 — 기본 행동 생략 */ }
                        else if (strong ? wantThwart : g.Threat >= 5 || g.SideSchemes.Count > 0) g.HeroBasicThwart();
                        else g.HeroBasicAttack();
                    }
                    else if (p.Identity.Damage > 0) g.Recover();
                }
            }
            finally
            {
                if (g.ActiveIndex != saved) g.ActiveIndex = saved;
            }
        }

        /// <summary>
        /// 조우 영역 카드의 클릭 행동 시도 — 의무 카드, 빌런·하수인·음모 부착물, 부가 음모 자체.
        /// 행동이 없는 카드는 ActivateCard 가 거부 메시지만 남기므로 한 번씩 눌러 봐도 안전하다.
        /// </summary>
        private static void TryEncounterActivations(Game g, PlayerState p, bool obligationsOnly)
        {
            var targets = new List<Card>();
            targets.AddRange(p.Play.Where(c => c.Def.Kind == CardType.Obligation));
            if (!obligationsOnly)
            {
                if (p.Identity != null) targets.AddRange(p.Identity.Attachments);
                if (g.Villain != null) targets.AddRange(g.Villain.Attachments);
                foreach (Card v in g.CrewVillains) targets.AddRange(v.Attachments);
                foreach (Card m in g.Minions) targets.AddRange(m.Attachments);
                foreach (Card s in g.SideSchemes) { targets.Add(s); targets.AddRange(s.Attachments); }
                if (g.MainScheme != null) targets.AddRange(g.MainScheme.Attachments);
            }
            foreach (Card c in targets.Distinct().ToList())
            {
                if (g.GameEnded || g.Phase != Phase.Player) break;
                g.ActivateCard(c);
            }
        }

        /// <summary>
        /// 열거 가능한 모든 구역의 카드 인스턴스 + 구역 이름.
        /// 부착물은 재귀로 따라간다(장착 업그레이드는 Play 가 아니라 호스트 Attachments 에만 있다).
        /// 빌런/메인 음모는 CrewVillains·SmMains 등과 겹칠 수 있어 별칭 중복은 여기서 제거한다.
        /// 설계상 두 목록에 함께 들어가는 카드는 아래 좁은 조건(IsDesignAlias)으로만 허용한다 —
        /// 같은 카드가 제3의 구역에도 있으면 그 구역에서 중복으로 잡힌다.
        /// </summary>
        private static List<(Card card, string zone)> CollectAllCards(Game g)
        {
            // 구역 열거는 엔진 ZoneRootsForAudit가 정본이다 — 전용 덱·보관소가
            // 늘어도 봇 쪽 목록을 따로 고치지 않아 유실 오탐이 재발하지 않는다.
            var list = new List<(Card, string)>();
            var firstZone = new Dictionary<Card, string>();
            var firstAlias = new HashSet<Card>();
            // 설계상 별칭인 중복만 허용한다. 조건은 카드 코드·첫 등장 구역·두 번째 구역·
            // 호스트까지 전부 맞아야 하며, 하나라도 어긋나면 진짜 중복으로 보고한다.
            bool IsDesignAlias(Card c, string first, string zone, Card host)
            {
                // ① 로버트 켈리(32066) — 플레이 영역 동료이면서 '의원 찾기'(32065a)
                //    부가 음모의 부착물이다(Wave6Scenarios.W6SetupSabretooth).
                if (c.Def.Code == "32066" &&
                    ((zone == "부가음모 부착물" && first.EndsWith(" 플레이")) ||
                     (zone.EndsWith(" 플레이") && first == "부가음모 부착물")) &&
                    c.Host != null && c.Host.Def.Code == "32065a" &&
                    g.SideSchemes.Contains(c.Host) &&
                    g.Players.Any(p => p.Play.Contains(c)))
                    return true;
                // ② 썬더볼트 지원대(50131b)에 장착된 하수인 — 지원대 부착물이면서
                //    Minions 에도 들어 있다(Wave93.W93AttachToSupport). 첫 등장은
                //    플레이 영역 지원대의 부착물, 두 번째 등장은 하수인 목록이다.
                if (((zone == "하수인" && first.EndsWith(" 플레이 부착물")) ||
                     (zone.EndsWith(" 플레이 부착물") && first == "하수인")) &&
                    c.Host != null && c.Host.Def.Code == "50131b" &&
                    g.W93Support == c.Host && g.W93SupportMinion == c &&
                    c.Host.Attachments.Contains(c) && g.Minions.Contains(c))
                    return true;
                return false;
            }
            void Add(Card c, string zone, bool aliasOk = false, Card host = null)
            {
                if (c == null) return;
                if (firstZone.TryGetValue(c, out string first))
                {
                    // 별칭 구역에서 먼저 본 카드는 정본 구역 등장이 중복이 아니다
                    // (페이즈종료버릴 추적 목록이 플레이보다 먼저 열거되는 경우).
                    if (firstAlias.Contains(c) && !aliasOk)
                    {
                        firstAlias.Remove(c);
                        firstZone[c] = zone;
                        return;
                    }
                    if (!aliasOk && !IsDesignAlias(c, first, zone, host))
                        list.Add((c, zone + $"(중복, 첫 등장: {first})"));
                    return;
                }
                firstZone[c] = zone;
                if (aliasOk) firstAlias.Add(c);
                list.Add((c, zone));
                foreach (Card a in c.Attachments) Add(a, zone + " 부착물", aliasOk, c);
                foreach (Card f in c.FacedownBoosts) Add(f, zone + " 뒷면부스트", aliasOk, c);
                // 뒷면 하수인(울트론 드론·지배됨 등)의 원본 카드 — 살아 있는 동안
                // 어느 구역 목록에도 없고 Origin 으로만 닿으므로 함께 수집한다.
                if (c.Origin != null) Add(c.Origin, zone + " 원본카드", aliasOk, c);
            }
            foreach (var (card, zone, alias) in g.ZoneRootsForAudit())
                Add(card, zone, alias);
            return list;
        }

        private static string CheckInvariants(Game g, HashSet<Card> baseline)
        {
            if (g.Threat < 0) return "메인 음모 위협 음수 " + g.Threat;
            if (!g.GameEnded && g.MainSchemeMax > 0 && g.Threat > g.MainSchemeMax)
                return $"위협 임계치 초과 {g.Threat}/{g.MainSchemeMax}";
            foreach (PlayerState p in g.Players)
                // 탈락한 플레이어는 최대 체력 보정 카드가 정리되며 MaxHp가 줄어
                // 피해가 최대치를 넘는 표시가 될 수 있다(듀오 봇 65판 43판 데드풀 10/9).
                // 살아 있는 히어로의 피해 초과만 이상으로 본다.
                if (!p.Defeated && p.Identity != null && p.Identity.Damage > p.Identity.MaxHp)
                    return $"히어로 피해 초과 {p.Identity.Name} {p.Identity.Damage}/{p.Identity.MaxHp}";
            if (g.Villain != null && !g.Villain.NoHitPoints && g.Villain.MaxHp > 0 && g.Villain.Damage > g.Villain.MaxHp && !g.GameEnded)
                return $"빌런 피해 초과 {g.Villain.Name} {g.Villain.Damage}/{g.Villain.MaxHp}";
            foreach (Card a in g.Play)
                if (a.Def.Kind == CardType.Ally && !a.NoHitPoints && a.MaxHp > 0 && a.Damage > a.MaxHp)
                    return $"동료 피해 초과 {a.Name} {a.Damage}/{a.MaxHp}";
            foreach (Card m in g.Minions)
                if (!m.NoHitPoints && m.MaxHp > 0 && m.Damage > m.MaxHp)
                    return $"하수인 피해 초과 {m.Name} {m.Damage}/{m.MaxHp}";

            var all = CollectAllCards(g);

            // 1) 카드 총량 보존 — 같은 인스턴스가 두 구역에 있으면 복제, 기준선 카드가
            //    어느 구역에도 없으면 유실. 단 게임에서 제외된 카드(Zone.Removed)와
            //    열거 못 하는 비공개 보관 구역으로 간 카드는 제외 표식으로 구분한다.
            //    새로 생성되는 카드(드론 등 복제 토큰)는 총량 증가를 허용한다.
            foreach (var (card, zone) in all)
                if (zone.Contains("(중복,"))
                    return $"카드 인스턴스 중복 {card.Name}({card.Def.Code}) — {zone}";
            var present = new HashSet<Card>(all.Select(x => x.card));
            foreach (Card c in baseline)
            {
                if (present.Contains(c)) continue;
                // 빌런·메인 음모 단계 카드는 단계가 진행되면 새 인스턴스로 교체되고
                // 옛 단계는 게임에서 빠지는 설계라 유실로 보지 않는다. 그 밖의 조우
                // 카드(조우 덱·부가 음모·하수인·환경 등)는 플레이어 카드와 똑같이
                // 유실을 잡는다 — 부스트 카드는 활성화 뒤 조우 버린 더미로 가는
                // 공용 정리(DiscardBoostCards)가 있어 증발하면 진짜 버그다.
                if (c.Def.Kind == CardType.Villain || c.Def.Kind == CardType.MainScheme) continue;
                if (c.Zone == Zone.Removed || c.Zone == Zone.SetAside || c.Zone == Zone.Collection)
                    continue;   // 제외/따로 빼둠은 비공개 보관 구역일 수 있다
                return $"카드 유실 {c.Name}({c.Def.Code}) — 셋업 때 있었으나 어느 구역에도 없음 (Zone={c.Zone})";
            }

            // 2) 영역 오염 — 플레이어 구역에 조우 카드, 조우 덱에 플레이어 카드.
            //    예외: 미스테리오 시나리오는 환영·표준 조우·의무 카드까지 효과로
            //    플레이어 덱에 섞어 넣는 설계라 손패/덱 잔류를 허용한다(빌런·메인
            //    음모는 조우 덱에 없으므로 예외에서 뺀다).
            //    버린더미는 [[환영]] 특성 카드만 예외다 — 미스테리오 (I)(27084) 원문이
            //    "부스트 카드가 [[환영]]이면 당신의 버린 카드 더미에 놓습니다"라 버린더미
            //    잔류 자체가 설계다(덱에서 뽑거나 버릴 때만 거울의 미로로 뒷면 조우
            //    카드가 된다). 환영이 아닌 조우 카드가 버린더미에 있으면 여전히
            //    미로 우회 버그로 잡는다(전 세계 물류 27093 사례).
            //    침투형 카드(잠입 32082·변신자의 기습 32083·속아 넘어감 38027)는
            //    원문이 "당신의 덱에 섞어 넣습니다"라 어느 시나리오에서든 정상이고,
            //    38027은 손에서 버리는 것까지 원문이 명시해 버린더미도 정상이다.
            bool ContaminationExempt(Card c, bool inDiscard)
            {
                if (c.Def.Code == "32082" || c.Def.Code == "32083" || c.Def.Code == "38027")
                    return true;
                if (g.Scenario == null || g.Scenario.Key != "mysterio") return false;
                if (inDiscard) return g.HasTrait(c, "Illusion");
                return c.Def.Kind != CardType.Villain && c.Def.Kind != CardType.MainScheme;
            }
            foreach (PlayerState p in g.Players)
            {
                foreach (Card c in p.Hand.Concat(p.Deck))
                    if (c.Def.Faction == Faction.Encounter && !ContaminationExempt(c, false) &&
                        (c.Def.Kind == CardType.Villain || c.Def.Kind == CardType.MainScheme ||
                         c.Def.Kind == CardType.SideScheme || c.Def.Kind == CardType.Minion ||
                         c.Def.Kind == CardType.Treachery || c.Def.Kind == CardType.Obligation))
                        return $"영역 오염 P{p.Index + 1} 손패/덱에 조우 카드 {c.Name}({c.Def.Code})";
                foreach (Card c in p.Discard)
                    if (c.Def.Faction == Faction.Encounter && !ContaminationExempt(c, true) &&
                        (c.Def.Kind == CardType.Villain || c.Def.Kind == CardType.MainScheme ||
                         c.Def.Kind == CardType.SideScheme || c.Def.Kind == CardType.Minion ||
                         c.Def.Kind == CardType.Treachery))
                        return $"영역 오염 P{p.Index + 1} 버린더미에 조우 카드 {c.Name}({c.Def.Code})";
            }
            foreach (Card c in g.EncounterDeck.Concat(g.EncounterDiscard))
                // 코스믹 존재 이벤트 4종(21042·21048·21054·21060)은 원문상 플레이 후
                // 조우 덱에 섞어 넣는 설계라 조우 덱 잔류가 정상이다. 안젤라
                // (18011·25015)도 격파 시 조우 덱에 섞어 넣는 원문이라 정상이다.
                // 버린 더미까지 검사해야 재섞기 전에 오염 지점을 특정할 수 있다.
                if (c.Def.Code != "21042" && c.Def.Code != "21048" &&
                    c.Def.Code != "21054" && c.Def.Code != "21060" &&
                    c.Def.Code != "18011" && c.Def.Code != "25015" &&
                    c.Def.Faction != Faction.Encounter && c.Def.Faction != Faction.Campaign &&
                    (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Event ||
                     c.Def.Kind == CardType.Resource))
                    return $"영역 오염 조우덱/버린더미에 플레이어 카드 {c.Name}({c.Def.Code})";

            // 3) 고유 카드 중복 — 플레이 영역에 같은 고유 타이틀(영문명+부제) 2장 이상.
            //    21020 어벤져스 타워는 타워 디펜스 예외가 엔진에 있어 제외한다.
            var inPlay = new List<Card>();
            inPlay.AddRange(g.AllPlay);
            foreach (PlayerState p in g.Players) if (p.Identity != null) inPlay.Add(p.Identity);
            inPlay.AddRange(g.Minions);
            inPlay.AddRange(g.SideSchemes);
            inPlay.AddRange(g.CrewVillains);
            if (g.Villain != null && !inPlay.Contains(g.Villain)) inPlay.Add(g.Villain);
            var withAttachments = new List<Card>();
            void Expand(Card c)
            {
                if (c == null || withAttachments.Contains(c)) return;
                withAttachments.Add(c);
                foreach (Card a in c.Attachments) Expand(a);
            }
            foreach (Card c in inPlay) Expand(c);
            var uniqueGroups = withAttachments
                // 빌런은 엔진 고유 판정에서 제외된다(Encounter.cs — 시니스터 식스 빌런 스콜피온과
                // 하수인 스콜피온 공존 등). 21020도 타워 디펜스 예외라 제외.
                .Where(c => c.Def.Unique && !c.FaceDown && c.Def.Code != "21020" &&
                            c.Def.Kind != CardType.Villain)
                .GroupBy(c => (c.Def.En ?? "") + "|" + (c.Def.Subname ?? "").Trim());
            foreach (var grp in uniqueGroups)
                if (grp.Count() > 1)
                    return $"고유 카드 중복 {grp.First().Name}({grp.Key}) {grp.Count()}장 — " +
                           string.Join(", ", grp.Select(c => c.Def.Code));
            return null;
        }

        // ────────────────────────────────────────────── 로그/옵션

        private static string WriteLog(string logDir, Result r, Game g, string error,
                                       Dictionary<string, int> promptCounts = null)
        {
            try
            {
                Directory.CreateDirectory(logDir);
                string name = $"{DateTime.Now:yyyyMMdd-HHmmss}-{r.Hero}-vs-{r.Scenario}-{r.Difficulty}-seed{r.Seed}.log";
                string path = Path.Combine(logDir, name);
                var sb = new StringBuilder();
                sb.AppendLine($"botsim 실패 로그 — {r.Hero}{(string.IsNullOrEmpty(r.Hero2) ? "" : "+" + r.Hero2)} vs {r.Scenario} ({r.Difficulty}, seed {r.Seed})");
                sb.AppendLine($"상태: {r.Status} / 라운드: {r.Rounds}");
                if (r.PairNo > 0)
                    sb.AppendLine("재현: --botsim --duo-plan --duo-game " + DuoGameNoOf(r) +
                                  " --difficulty " + r.Difficulty + " --games 1" +
                                  (r.Strong ? " --strong" : "") +
                                  " --exact-seed " + r.Seed +
                                  (r.RoundsLimit > 0 ? " --rounds " + r.RoundsLimit : ""));
                sb.AppendLine("재현: --botsim --heroes " + r.Hero +
                              (string.IsNullOrEmpty(r.Hero2) ? " --players 1"
                                  : " --players 2 --hero2 " + r.Hero2) +
                              " --scenarios " + r.Scenario +
                              " --difficulty " + r.Difficulty + " --games 1" +
                              (r.Strong ? " --strong" : "") +
                              " --exact-seed " + r.Seed +
                              (r.RoundsLimit > 0 ? " --rounds " + r.RoundsLimit : ""));
                sb.AppendLine();
                sb.AppendLine(error);
                if (g != null)
                {
                    // 유실·중복 카드가 실제로 어느 구역 목록에 있는지 덤프한다.
                    var m = System.Text.RegularExpressions.Regex.Match(error ?? "", @"\((\d{5}[a-z]?)\)");
                    if (m.Success)
                    {
                        sb.AppendLine();
                        sb.AppendLine("── 구역 덤프 (" + m.Groups[1].Value + ") ──");
                        foreach (var (card, zone) in CollectAllCards(g))
                            if (card.Def != null && card.Def.Code == m.Groups[1].Value)
                                sb.AppendLine($"  {zone} — {card.Name} Zone={card.Zone} Host={(card.Host != null ? card.Host.Name + "(" + card.Host.Def.Code + "," + card.Host.Uid + ")" : "-")} Uid={card.Uid} Engaged={(card.EngagedWith != null ? card.EngagedWith.Label : "-")} W93Support={(g.W93Support != null ? g.W93Support.Uid : "-")} W93SupportMinion={(g.W93SupportMinion != null ? g.W93SupportMinion.Name + "(" + g.W93SupportMinion.Uid + ")" : "-")}");
                    }
                }
                if (promptCounts != null && promptCounts.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("── 선택 창 횟수 상위 20 ──");
                    foreach (var kv in promptCounts.OrderByDescending(kv => kv.Value).Take(20))
                        sb.AppendLine($"  {kv.Value,6}  {kv.Key}");
                }
                if (g != null && g.Log.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine($"── 게임 로그 마지막 200줄 (전체 {g.Log.Count}줄) ──");
                    foreach (string l in g.Log.Skip(Math.Max(0, g.Log.Count - 200)))
                        sb.AppendLine(l);
                }
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
                return path;
            }
            catch
            {
                return "";
            }
        }

        private static List<string> Filter(List<string> all, List<string> wanted, string what)
        {
            var missing = wanted.Where(w => !all.Contains(w)).ToList();
            if (missing.Count > 0)
                Console.WriteLine($"경고: 없는 {what} 키 무시 — {string.Join(", ", missing)} (--list 로 확인)");
            return all.Where(all.Contains).Where(wanted.Contains).ToList();
        }

        private static Opts Parse(string[] a)
        {
            var o = new Opts();
            for (int i = 0; i < a.Length; i++)
            {
                string Next() => i + 1 < a.Length ? a[++i] : null;
                switch (a[i])
                {
                    case "--games": if (int.TryParse(Next(), out int gv)) o.Games = gv; break;
                    case "--all": o.All = true; break;
                    case "--seed": if (int.TryParse(Next(), out int sv)) o.Seed = sv; break;
                    case "--exact-seed": if (int.TryParse(Next(), out int esv)) o.ExactSeed = esv; break;
                    case "--rounds": if (int.TryParse(Next(), out int rv)) o.Rounds = rv; break;
                    case "--heroes": o.Heroes = (Next() ?? "").Split(',').Select(s => s.Trim()).Where(s => s != "").ToList(); break;
                    case "--hero2": o.Hero2 = Next(); break;
                    case "--scenarios": o.Scenarios = (Next() ?? "").Split(',').Select(s => s.Trim()).Where(s => s != "").ToList(); break;
                    case "--difficulty": o.Difficulty = (Next() ?? "both").ToLowerInvariant(); break;
                    case "--players": if (int.TryParse(Next(), out int pv)) o.Players = Math.Clamp(pv, 1, 2); break;
                    case "--strong": o.Strong = true; break;
                    case "--isolate": o.Isolate = true; break;
                    case "--timeout": if (int.TryParse(Next(), out int tv)) o.TimeoutSec = tv; break;
                    case "--logdir": o.LogDir = Next() ?? o.LogDir; break;
                    case "--offset": if (int.TryParse(Next(), out int ov)) o.Offset = ov; break;
                    case "--skip-index":
                        foreach (string part in (Next() ?? "").Split(','))
                            if (int.TryParse(part.Trim(), out int si)) o.SkipIndexes.Add(si);
                        break;
                    case "--list": o.List = true; break;
                    case "--duo-plan": o.DuoPlan = true; o.Players = 2; break;
                    case "--duo-game": if (int.TryParse(Next(), out int dg)) o.DuoGame = dg; break;
                    case "--duo-out": o.DuoOut = Next(); break;
                    case "--help": case "-h":
                        Console.WriteLine("사용법: --botsim [--games N|--all] [--seed S] [--exact-seed S] [--rounds R] " +
                                          "[--heroes a,b] [--hero2 KEY] [--scenarios x,y] [--difficulty normal|expert|both] " +
                                          "[--players 1|2] [--strong] [--isolate] [--timeout SEC] [--logdir DIR] " +
                                          "[--offset N] [--skip-index I,J] [--list] [--duo-plan [--duo-game N] [--duo-out FILE]]");
                        return null;
                    default:
                        Console.WriteLine("모르는 옵션: " + a[i] + " (--help 참고)");
                        return null;
                }
            }
            if (o.Difficulty != "normal" && o.Difficulty != "expert" && o.Difficulty != "both")
            {
                Console.WriteLine("--difficulty 는 normal|expert|both 중 하나여야 합니다.");
                return null;
            }
            return o;
        }
    }
}
