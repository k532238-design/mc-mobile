using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 카드 이미지 기기 캐시 로더 (v3.17.7, 이미지 번들 제거 전환).
    ///
    /// 앱 안에 카드 이미지를 넣지 않고, EmbeddedResource 매핑표
    /// (Data/card_image_sources.json)의 URL에서 필요할 때 받아 기기 캐시 폴더에
    /// 저장한 뒤 재사용한다. PC·iOS·Android 공통.
    ///
    ///  · 우선순위: 기기 캐시 → duplicate_of_code 원본 재사용 → MarvelCDB →
    ///    Hall of Heroes → quincarter ZIP(의무·네메시스 10장) → 실패 시 null
    ///    (호출부가 기존 텍스트 폴백을 표시한다. 예외는 밖으로 던지지 않는다.)
    ///  · 코드별 in-flight 중복 방지, 동시 다운로드 제한(HoH는 더 좁게),
    ///    .tmp 원자적 저장, 매직 바이트로 확장자·MIME 판정.
    ///  · 전체 받기 2패스(2026-12-28): 1차 패스(동시 4장 · 20초 타임아웃)에서 실패·타임아웃된
    ///    카드는 실패로 세지 않고 보류했다가, 2차 패스(동시 2장 · 30초 타임아웃 · 백오프
    ///    2초→4초 · 최대 2회)에서만 재시도한다. 2차까지 실패한 카드만 실패로 집계·로그한다.
    ///    중지 버튼은 취소 토큰을 진행 중인 HTTP 요청·대기·파일 쓰기까지 전달해 즉시 끊는다.
    ///  · 연결 고착 수정(2026-12-28): 요청마다 HTTP/1.1 고정(HttpPool) + 45초 연결 교체 +
    ///    성공 80회마다 Connection: close + 타임아웃·오류 뒤 새 연결 강제로, ~200장 받은 뒤
    ///    멈추던 문제(marvelcdb.com Apache keep-alive 고착)를 앱 재시작 없이 없앤다.
    ///  · 속도 제한 자동 대응(2026-12-28): 1차 패스 동시 2장 · 요청 시작 간격 200ms, 2차 패스는
    ///    1장씩 · 300ms로 나눠 보내고, 직결 카드 요청 실패(타임아웃·연결 오류)가 연속 3회면 공유
    ///    8초 쿨다운 · 6회 이상이면 15초 쿨다운에 들어가 모든 워커의 다음 요청을 늦춘다(성공 1건이면
    ///    해제). 쿨다운 중에는 단계 문구가 " · 서버 제한 대기 중 (Ns)"를 우선 표시한다.
    /// </summary>
    public static class CardImageCache
    {
        private static string _cacheDirectory;

        /// <summary>
        /// 캐시 폴더. 호스트가 플랫폼 경로로 바꿀 수 있다
        /// (iOS: Library/Caches/cards, Android: CacheDir/cards).
        /// 기본값은 LocalApplicationData/MarvelChampionsPC/cards
        /// (PC에서는 %LocalAppData%\MarvelChampionsPC\cards).
        /// </summary>
        public static string CacheDirectory
        {
            get
            {
                if (_cacheDirectory == null)
                {
                    string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (string.IsNullOrEmpty(root)) root = Path.GetTempPath();
                    _cacheDirectory = Path.Combine(root, "MarvelChampionsPC", "cards");
                }
                return _cacheDirectory;
            }
            set { _cacheDirectory = value; }
        }

        private sealed class Source
        {
            public string Kind;        // duplicate | marvelcdb | hoh | quincarter
            public string Url;         // marvelcdb/hoh 직결 URL, quincarter는 ZIP URL
            public string DuplicateOf; // duplicate일 때 원본 코드
            public string ZipEntry;    // quincarter일 때 ZIP 안 엔트리명(있으면)
        }

        private static readonly Lazy<Dictionary<string, Source>> Sources =
            new Lazy<Dictionary<string, Source>>(LoadSources);

        // 2026-12-28 — 1차 패스는 20초 타임아웃(Http)으로 빠르게 훑고,
        // 보류된 카드만 2차 패스에서 30초 타임아웃(RetryHttp)으로 다시 받는다.
        // quincarter ZIP은 180초 타임아웃(ZipHttp) 그대로.
        private static readonly HttpPool Http = new HttpPool(TimeSpan.FromSeconds(20));
        private static readonly HttpPool RetryHttp = new HttpPool(TimeSpan.FromSeconds(30));
        private static readonly HttpPool ZipHttp = new HttpPool(TimeSpan.FromSeconds(180));
        private static readonly SemaphoreSlim DownloadGate = new SemaphoreSlim(4);
        private static readonly SemaphoreSlim HohGate = new SemaphoreSlim(2);
        private static readonly SemaphoreSlim ZipGate = new SemaphoreSlim(1);
        private static readonly object LogLock = new object();
        private static readonly ConcurrentDictionary<string, Task<string>> InFlight =
            new ConcurrentDictionary<string, Task<string>>();

        // 2차 패스 재시도 정책: 최대 2회 시도, 실패 사이 대기 2초 → 4초.
        private const int RetryPassAttempts = 2;
        private static readonly int[] RetryPassBackoffMs = { 2000, 4000 };

        // 2026-12-28 — marvelcdb.com이 연속 동시 요청(4장)에 PC 공인 IP를 일시 쓰로틀링(타임아웃)하므로
        // 배치 동시 수와 요청 간격을 줄이고, 연속 실패가 쌓이면 공유 쿨다운(서킷 브레이커)에 들어간다.
        private const int FirstPassConcurrency = 2;
        private const int RetryPassConcurrency = 1;
        private const int FirstPassRequestGapMs = 200;
        private const int RetryPassRequestGapMs = 300;
        private const int CooldownFailThresholdShort = 3;    // 연속 3회 실패 → 8초 쿨다운
        private const int CooldownFailThresholdLong = 6;     // 연속 6회 이상 실패 → 15초 쿨다운(최대 15초)
        private const int CooldownShortMs = 8000;
        private const int CooldownLongMs = 15000;
        private const int CooldownTickIntervalMs = 500;   // 쿨다운 중 남은 초 표시 갱신 간격
        private static int _consecutiveDirectFailures;   // Interlocked — 직결 카드 요청 연속 타임아웃·연결 실패 수
        private static long _cooldownUntilUtcTicks;      // Interlocked — 공유 쿨다운 만료 시각(UTC Ticks, 0 = 없음)
        private static long _nextRequestStartUtcTicks;   // Interlocked — 다음 직결 요청을 시작해도 되는 시각(UTC Ticks)

        private static HttpClient CreateHttp(TimeSpan timeout)
        {
            // 기본 SocketsHttpHandler(연결 무한 유지 · HTTP/2 멀티플렉싱)로는 marvelcdb.com
            // (Apache/2.4)의 오래된 연결이 ~100~200요청마다 고착됐다. 연결 수명·유휴 시간을
            // 짧게 잡고, 요청은 HTTP/1.1로만 보내며(HttpPool), 실패하면 새 연결로 갈아탄다.
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromSeconds(45),
                PooledConnectionIdleTimeout = TimeSpan.FromSeconds(20),
                ConnectTimeout = TimeSpan.FromSeconds(10),
                MaxConnectionsPerServer = 4,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };
            var http = new HttpClient(handler, disposeHandler: true) { Timeout = timeout };
            http.DefaultRequestHeaders.UserAgent.ParseAdd(
                "MarvelChampionsPC/" + AppVersion.Display + " (fan-made card image cache)");
            return http;
        }

        /// <summary>
        /// HTTP/1.1 연결 풀(2026-12-28). 카드 받기가 ~200장쯤에서 멈추던 연결 고착을 막는다.
        ///  · 모든 요청을 HTTP/1.1(Version11 · RequestVersionExact)로 보내 HTTP/2 멀티플렉싱을 쓰지 않는다.
        ///  · 성공 80회마다 한 번 Connection: close를 붙여 Apache MaxKeepAliveRequests 한도(100) 전에
        ///    미리 연결을 끊고 새 TCP/TLS 연결을 연다.
        ///  · 타임아웃·네트워크 오류 뒤에는 다음 요청에 Connection: close를 붙여 반쯤 죽은 연결을 버리고,
        ///    연속 2회 실패하면 HttpClient 자체를 새로 만든다(이전 인스턴스는 dispose하지 않고 GC에 맡겨
        ///    진행 중인 다른 요청이 끊기지 않게 한다). 앱을 껐다 켤 필요 없이 즉시 복구된다.
        /// </summary>
        private sealed class HttpPool
        {
            private const int RecycleAfterSuccesses = 80;      // Apache MaxKeepAliveRequests(기본 100) 전에 교체
            private const int RotateAfterConsecutiveFailures = 2;

            public readonly TimeSpan Timeout;
            private volatile HttpClient _client;
            private readonly object _rotateLock = new object();
            private int _consecutiveFailures;   // Interlocked — 연속 타임아웃·네트워크 오류 수
            private int _successSinceClose;     // Interlocked — 마지막 연결 교체 뒤 성공 수
            private int _closeNext;             // 1이면 다음 요청 한 번에 Connection: close

            public HttpPool(TimeSpan timeout)
            {
                Timeout = timeout;
                _client = CreateHttp(timeout);
            }

            public HttpClient Client => _client;

            /// <summary>요청을 만들며 HTTP/1.1 고정, 필요하면 Connection: close로 새 연결을 연다.</summary>
            public HttpRequestMessage CreateRequest(string url)
            {
                var req = new HttpRequestMessage(HttpMethod.Get, url)
                {
                    Version = HttpVersion.Version11,
                    VersionPolicy = HttpVersionPolicy.RequestVersionExact
                };

                bool close;
                int failures = Volatile.Read(ref _consecutiveFailures);
                if (failures >= RotateAfterConsecutiveFailures)
                {
                    RotateClient();
                    close = true;
                }
                else if (failures > 0)
                {
                    close = true;   // 직전 요청 실패 → 반쯤 죽은 keep-alive 연결은 쓰지 않는다.
                }
                else
                {
                    close = Interlocked.Exchange(ref _closeNext, 0) == 1;
                    if (close) Interlocked.Exchange(ref _successSinceClose, 0);
                }
                if (close) req.Headers.ConnectionClose = true;
                return req;
            }

            public void ReportSuccess()
            {
                Interlocked.Exchange(ref _consecutiveFailures, 0);
                if (Interlocked.Increment(ref _successSinceClose) >= RecycleAfterSuccesses)
                    Interlocked.Exchange(ref _closeNext, 1);
            }

            public void ReportFailure()
            {
                Interlocked.Increment(ref _consecutiveFailures);
                Interlocked.Exchange(ref _successSinceClose, 0);
            }

            private void RotateClient()
            {
                lock (_rotateLock)
                {
                    if (Volatile.Read(ref _consecutiveFailures) < RotateAfterConsecutiveFailures) return;
                    _client = CreateHttp(Timeout);
                    Interlocked.Exchange(ref _consecutiveFailures, 0);
                    Interlocked.Exchange(ref _closeNext, 0);
                    Interlocked.Exchange(ref _successSinceClose, 0);
                }
            }
        }

        /// <summary>
        /// 풀을 거쳐 GET 요청을 보낸다. HTTP 응답을 받으면 연결 정상으로, 타임아웃·네트워크 오류는
        /// 실패로 기록해 다음 요청이 새 연결을 열게 한다. 사용자 취소(token)는 실패로 세지 않는다.
        /// </summary>
        private static async Task<HttpResponseMessage> SendGetAsync(HttpPool pool, string url, HttpCompletionOption completion, CancellationToken token)
        {
            // 직결 카드 요청(ZIP 제외)은 공유 쿨다운이 끝날 때까지 기다린 뒤 보낸다(취소 시 즉시 종료).
            bool direct = !ReferenceEquals(pool, ZipHttp);
            if (direct) await WaitForCooldownAsync(token).ConfigureAwait(false);

            HttpRequestMessage req = pool.CreateRequest(url);
            try
            {
                HttpResponseMessage resp = await pool.Client.SendAsync(req, completion, token).ConfigureAwait(false);
                pool.ReportSuccess();
                if (direct) RegisterDirectSuccess();
                return resp;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;   // 사용자 중지 — 연결 실패로 세지 않는다.
            }
            catch
            {
                // HttpClient.Timeout 초과(OperationCanceledException) · HttpRequestException · IOException
                pool.ReportFailure();
                if (direct) RegisterDirectFailure();
                throw;
            }
            finally
            {
                req.Dispose();
            }
        }

        /// <summary>
        /// 직결 카드 요청 성공: 연속 실패 수를 0으로 되돌리고 공유 쿨다운을 해제한다.
        /// </summary>
        private static void RegisterDirectSuccess()
        {
            Interlocked.Exchange(ref _consecutiveDirectFailures, 0);
            Interlocked.Exchange(ref _cooldownUntilUtcTicks, 0);
        }

        /// <summary>
        /// 직결 카드 요청 실패(타임아웃·연결 실패): 연속 실패 수를 올리고, 3회부터 8초 ·
        /// 6회부터 15초 공유 쿨다운을 건다. 여러 워커가 동시에 실패해도 만료 시각은 가장 늦은
        /// 쪽으로만 늘어나 대기 시간이 중복 누적되지 않는다(Interlocked).
        /// </summary>
        private static void RegisterDirectFailure()
        {
            int fail = Interlocked.Increment(ref _consecutiveDirectFailures);
            if (fail < CooldownFailThresholdShort) return;
            int cooldownMs = fail >= CooldownFailThresholdLong ? CooldownLongMs : CooldownShortMs;
            long until = DateTime.UtcNow.Ticks + TimeSpan.FromMilliseconds(cooldownMs).Ticks;
            while (true)
            {
                long current = Volatile.Read(ref _cooldownUntilUtcTicks);
                long next = current > until ? current : until;
                if (Interlocked.CompareExchange(ref _cooldownUntilUtcTicks, next, current) == current) break;
            }
        }

        /// <summary>연속 실패 누적·공유 쿨다운·요청 간격을 새 전체 다운로드 시작 시 초기화한다.</summary>
        private static void ResetDirectThrottle()
        {
            Interlocked.Exchange(ref _consecutiveDirectFailures, 0);
            Interlocked.Exchange(ref _cooldownUntilUtcTicks, 0);
            Interlocked.Exchange(ref _nextRequestStartUtcTicks, 0);
        }

        /// <summary>남은 공유 쿨다운(없으면 0).</summary>
        private static TimeSpan GetRemainingCooldown()
        {
            long until = Volatile.Read(ref _cooldownUntilUtcTicks);
            if (until == 0) return TimeSpan.Zero;
            long remainingTicks = until - DateTime.UtcNow.Ticks;
            return remainingTicks > 0 ? TimeSpan.FromTicks(remainingTicks) : TimeSpan.Zero;
        }

        /// <summary>
        /// 공유 쿨다운 만료 시각까지 대기한다. 대기 중에도 남은 초 표시가 줄어들도록 진행 스냅샷을
        /// 주기적으로 알리고, 성공으로 해제되면 바로 빠져나온다. 취소 토큰은 즉시 전파한다.
        /// </summary>
        private static async Task WaitForCooldownAsync(CancellationToken token)
        {
            while (true)
            {
                TimeSpan remaining = GetRemainingCooldown();
                if (remaining <= TimeSpan.Zero) return;
                // Task.Delay(TimeSpan)은 1ms 미만을 0으로 잘라 즉시 반환하므로 정수 ms로 올림해 최소 1ms를 기다린다.
                int waitMs = (int)Math.Ceiling(remaining.TotalMilliseconds);
                if (waitMs > CooldownTickIntervalMs) waitMs = CooldownTickIntervalMs;
                if (waitMs < 1) waitMs = 1;
                await Task.Delay(waitMs, token).ConfigureAwait(false);
                EmitCooldownTick();
            }
        }

        /// <summary>쿨다운 중 메뉴의 " · 서버 제한 대기 중 (Ns)" 표시를 갱신하기 위한 진행 스냅샷 알림.</summary>
        private static void EmitCooldownTick()
        {
            DownloadAllProgress snap;
            lock (AllLock)
            {
                if (!_allRunning) return;
                snap = new DownloadAllProgress(true, false, _allDone, _allTotal, _allFailed);
            }
            EmitProgress(snap);
        }

        /// <summary>
        /// 요청 시작 간격 페이스메이커(배치 패스 전용). 직전 요청 시작 시각에서 gapMs가 지날 때까지
        /// 기다린 뒤 슬롯을 차지한다. 여러 워커가 동시에 깨어나도 CAS로 한 요청만 슬롯을 얻으므로
        /// 요청 시작 간격이 gapMs 이상으로 유지된다. 취소 토큰은 즉시 전파한다.
        /// </summary>
        private static async Task WaitRequestPacingAsync(int gapMs, CancellationToken token)
        {
            long gapTicks = TimeSpan.FromMilliseconds(gapMs).Ticks;
            while (true)
            {
                long now = DateTime.UtcNow.Ticks;
                long prev = Volatile.Read(ref _nextRequestStartUtcTicks);
                long waitTicks = prev + gapTicks - now;
                if (waitTicks <= 0)
                {
                    if (Interlocked.CompareExchange(ref _nextRequestStartUtcTicks, now, prev) == prev) return;
                    continue;
                }
                int waitMs = (int)((waitTicks + TimeSpan.TicksPerMillisecond - 1) / TimeSpan.TicksPerMillisecond);
                if (waitMs < 1) waitMs = 1;
                await Task.Delay(waitMs, token).ConfigureAwait(false);
            }
        }

        private static void LogFailure(string code, string reason)
        {
            try
            {
                string parent = Path.GetDirectoryName(CacheDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (string.IsNullOrEmpty(parent)) parent = CacheDirectory;
                Directory.CreateDirectory(parent);
                string logPath = Path.Combine(parent, "cards_failed.log");
                string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {code}: {reason}{Environment.NewLine}";
                lock (LogLock)
                {
                    File.AppendAllText(logPath, line);
                }
            }
            catch { }
        }

        // ───────────────────────── 매핑표 ─────────────────────────

        private static Dictionary<string, Source> LoadSources()
        {
            var map = new Dictionary<string, Source>(StringComparer.Ordinal);
            try
            {
                Assembly asm = typeof(CardImageCache).Assembly;
                Stream stream = null;
                foreach (string name in asm.GetManifestResourceNames())
                {
                    if (name.EndsWith("card_image_sources.json", StringComparison.Ordinal))
                    {
                        stream = asm.GetManifestResourceStream(name);
                        break;
                    }
                }
                if (stream == null) return map;
                using (stream)
                using (JsonDocument doc = JsonDocument.Parse(stream))
                {
                    JsonElement root = doc.RootElement;
                    JsonElement cards = root;
                    JsonElement nested;
                    if (root.ValueKind == JsonValueKind.Object &&
                        root.TryGetProperty("cards", out nested) &&
                        nested.ValueKind == JsonValueKind.Object)
                        cards = nested;
                    if (cards.ValueKind != JsonValueKind.Object) return map;
                    foreach (JsonProperty prop in cards.EnumerateObject())
                    {
                        Source src = ParseSource(prop.Value);
                        if (src != null) map[prop.Name] = src;
                    }
                }
            }
            catch { /* 매핑표가 깨져도 앱은 텍스트 폴백으로 돈다 */ }
            return map;
        }

        private static Source ParseSource(JsonElement el)
        {
            if (el.ValueKind == JsonValueKind.String)
            {
                string url = el.GetString();
                return string.IsNullOrEmpty(url) ? null
                    : new Source { Kind = KindForUrl(url), Url = url };
            }
            if (el.ValueKind != JsonValueKind.Object) return null;
            var src = new Source
            {
                Kind = GetStr(el, "source") ?? GetStr(el, "kind"),
                Url = GetStr(el, "url") ?? GetStr(el, "zip_url"),
                DuplicateOf = GetStr(el, "duplicate_of") ?? GetStr(el, "duplicate_of_code"),
                ZipEntry = GetStr(el, "zip_entry") ?? GetStr(el, "entry")
            };
            if (src.DuplicateOf != null && src.Kind == null) src.Kind = "duplicate";
            if (src.Kind == null && src.Url != null) src.Kind = KindForUrl(src.Url);
            if (src.Kind == null) return null;
            return src;
        }

        private static string GetStr(JsonElement el, string name)
        {
            JsonElement v;
            return el.TryGetProperty(name, out v) && v.ValueKind == JsonValueKind.String
                ? v.GetString() : null;
        }

        private static string KindForUrl(string url)
        {
            if (url.IndexOf("hallofheroes", StringComparison.OrdinalIgnoreCase) >= 0) return "hoh";
            if (url.IndexOf("quincarter", StringComparison.OrdinalIgnoreCase) >= 0) return "quincarter";
            return "marvelcdb";
        }

        /// <summary>매핑표에 소스가 있는 코드 수(진단용).</summary>
        public static int MappedCount => Sources.Value.Count;

        /// <summary>
        /// v3.17.8 — 이 카드의 최종 소스가 Hall of Heroes(HoH)인지.
        /// duplicate 체인을 끝까지 따라가 판정하므로, HoH 원본을 재사용하는 duplicate 카드도 true다.
        /// marvelcdb · quincarter 카드는 절대 흰 테두리를 자르지 않는다.
        /// </summary>
        public static bool IsHohSource(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            string resolved = ResolveDuplicate(code);
            Source src;
            return Sources.Value.TryGetValue(resolved, out src) && src.Kind == "hoh";
        }

        // ───────────────────────── 캐시 조회 ─────────────────────────

        private static readonly string[] Exts = { ".png", ".jpg", ".webp", ".gif" };

        /// <summary>캐시에 이미 있으면 파일 경로, 없으면 null. 네트워크를 쓰지 않는다.</summary>
        public static string TryGetCachedPath(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            string resolved = ResolveDuplicate(code);
            foreach (string ext in Exts)
            {
                string path = Path.Combine(CacheDirectory, resolved + ext);
                try { if (File.Exists(path) && new FileInfo(path).Length > 0) return path; }
                catch { }
            }
            return null;
        }

        private static string ResolveDuplicate(string code)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string cur = code;
            while (cur != null && seen.Add(cur))
            {
                Source src;
                if (!Sources.Value.TryGetValue(cur, out src)) break;
                if (src.Kind == "duplicate" && !string.IsNullOrEmpty(src.DuplicateOf))
                {
                    cur = src.DuplicateOf;
                    continue;
                }
                break;
            }
            return cur ?? code;
        }

        /// <summary>
        /// 캐시에 있으면 즉시, 없으면 매핑표 URL에서 받아 캐시에 저장한 뒤 경로를 준다.
        /// 실패(오프라인·404·깨진 바이트)하면 null. 같은 코드 동시 요청은 1회만 받는다.
        /// </summary>
        public static Task<string> GetOrDownloadAsync(string code)
        {
            if (string.IsNullOrEmpty(code)) return Task.FromResult<string>(null);
            string cached = TryGetCachedPath(code);
            if (cached != null) return Task.FromResult(cached);
            string resolved = ResolveDuplicate(code);
            return InFlight.GetOrAdd(resolved, c => DownloadAndCacheAsync(c, CancellationToken.None));
        }

        /// <summary>여러 코드를 미리 받아 둔다(덱 이미지 미리 받기). 실패는 무시한다.</summary>
        public static async Task PrefetchAsync(IEnumerable<string> codes)
        {
            if (codes == null) return;
            var tasks = new List<Task>();
            foreach (string code in codes) tasks.Add(GetOrDownloadAsync(code));
            try { await Task.WhenAll(tasks).ConfigureAwait(false); } catch { }
        }

        /// <summary>캐시 폴더의 카드 이미지를 전부 지운다. 진행 중인 전체 다운로드가 있으면 먼저 중지한다.</summary>
        public static void ClearCache()
        {
            CancelDownloadAll();
            try
            {
                if (!Directory.Exists(CacheDirectory)) return;
                foreach (string file in Directory.GetFiles(CacheDirectory))
                {
                    try { File.Delete(file); } catch { }
                }
                try
                {
                    if (Directory.Exists(TrimmedCacheDirectory))
                        Directory.Delete(TrimmedCacheDirectory, true);
                }
                catch { }
            }
            catch { }
            ResetDownloadAllStats();
        }

        // ───────────────────────── 전체 백그라운드 다운로드(이어받기) ─────────────────────────

        public readonly struct DownloadAllProgress
        {
            public readonly bool Running;
            public readonly bool Canceled;
            public readonly int Done;
            public readonly int Total;
            public readonly int Failed;

            public DownloadAllProgress(bool running, bool canceled, int done, int total, int failed)
            {
                Running = running;
                Canceled = canceled;
                Done = done;
                Total = total;
                Failed = failed;
            }
        }

        /// <summary>전체 다운로드 진행률 변경 알림(백그라운드 스레드에서 호출됨).</summary>
        public static event Action<DownloadAllProgress> DownloadAllProgressChanged;

        private static readonly object AllLock = new object();
        private static CancellationTokenSource _allCts;
        private static int _allRunId;       // 세대 번호 — 이전 실행이 새 실행의 상태를 뒤늦게 덮어쓰지 못하게 한다.
        private static bool _allRunning;
        private static bool _allCanceled;
        private static int _allDone;
        private static int _allTotal;
        private static int _allFailed;
        private static string _downloadAllPhase = "";   // 진행 단계 문구(" · 2차 재시도 중 (남은 12)" 등). AllLock으로 보호.

        /// <summary>전체 다운로드 한 번의 실행 동안만 쓰는 진행 카운터(세대별로 분리).</summary>
        private sealed class DownloadAllRun
        {
            public int RunId;
            public int Total;
            public int Already;
            public int Done;
            public int Failed;
            public int LastEmit;
        }

        /// <summary>
        /// AllLock 안에서 호출. 현재 세대의 실행이 아직 진행 중일 때만 카운트·상태를 갱신하고,
        /// 진행률 알림 간격(30장 이후는 5장 단위)에 도달했거나 alwaysEmit이면 스냅샷을 만든다.
        /// </summary>
        private static DownloadAllProgress? CountLocked(DownloadAllRun run, bool success, bool alwaysEmit)
        {
            if (run.RunId != _allRunId || !_allRunning) return null;
            if (success) run.Done++;
            else run.Failed++;
            _allDone = run.Done;
            _allFailed = run.Failed;
            int count = run.Done + run.Failed;
            int step = (count - run.Already) <= 30 ? 1 : 5;
            if (!alwaysEmit && count - run.LastEmit < step && count < run.Total) return null;
            run.LastEmit = count;
            return new DownloadAllProgress(true, false, run.Done, run.Total, run.Failed);
        }

        private static List<string> GetUniqueDownloadCodes()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var list = new List<string>();
            foreach (string code in Sources.Value.Keys)
            {
                string resolved = ResolveDuplicate(code);
                if (string.IsNullOrEmpty(resolved) || !seen.Add(resolved)) continue;
                Source src;
                if (!Sources.Value.TryGetValue(resolved, out src)) continue;
                if (src.Kind == "duplicate") continue;
                list.Add(resolved);
            }
            return list;
        }

        private static void ResetDownloadAllStats()
        {
            DownloadAllProgress snap;
            lock (AllLock)
            {
                if (_allRunning) return;
                _allRunId++;   // 이전 세대의 실행이 뒤늦게 상태를 덮어쓰지 못하게 한다.
                _allCanceled = false;
                _allDone = 0;
                _allFailed = 0;
                _downloadAllPhase = "";
                _allTotal = GetUniqueDownloadCodes().Count;
                snap = new DownloadAllProgress(false, false, 0, _allTotal, 0);
            }
            EmitProgress(snap);
        }

        /// <summary>현재 전체 다운로드 상태(진행 중이 아니면 이미 캐시된 수 기준으로 계산).</summary>
        public static DownloadAllProgress GetDownloadAllStatus()
        {
            lock (AllLock)
            {
                if (_allRunning || _allDone > 0 || _allFailed > 0 || _allCanceled)
                    return new DownloadAllProgress(_allRunning, _allCanceled, _allDone, _allTotal, _allFailed);
            }
            List<string> codes = GetUniqueDownloadCodes();
            int cached = 0;
            foreach (string code in codes)
            {
                if (TryGetCachedPath(code) != null) cached++;
            }
            return new DownloadAllProgress(false, false, cached, codes.Count, 0);
        }

        /// <summary>
        /// 진행 중인 전체 다운로드의 현재 단계 문구(예: " · 재시도 대기 37", " · 특수 ZIP 받는 중",
        /// " · 2차 재시도 중 (남은 37)"). 진행 중이 아니거나 단계 문구가 없으면 빈 문자열.
        /// Menu의 진행률 텍스트 뒤에 그대로 붙여 쓴다(DownloadAllProgress 시그니처는 그대로 유지).
        /// </summary>
        public static string GetDownloadAllPhaseText()
        {
            lock (AllLock)
            {
                if (!_allRunning) return "";
                // 쿨다운 중이면 다른 단계 문구보다 "서버 제한 대기 중 (Ns)"를 우선 표시한다(남은 초는 올림).
                TimeSpan cooldown = GetRemainingCooldown();
                if (cooldown > TimeSpan.Zero)
                {
                    int sec = (int)((cooldown.Ticks + TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond);
                    return " · 서버 제한 대기 중 (" + sec + "s)";
                }
                return _downloadAllPhase ?? "";
            }
        }

        /// <summary>
        /// 현재 세대가 진행 중일 때만 단계 문구를 바꾸고, Done/Failed는 그대로 둔 진행 스냅샷을 한 번 알린다.
        /// </summary>
        private static void SetPhaseAndEmit(DownloadAllRun run, string phase)
        {
            DownloadAllProgress? snap = null;
            lock (AllLock)
            {
                if (run.RunId != _allRunId || !_allRunning) return;
                _downloadAllPhase = phase ?? "";
                snap = new DownloadAllProgress(true, false, run.Done, run.Total, run.Failed);
            }
            if (snap.HasValue) EmitProgress(snap.Value);
        }

        /// <summary>
        /// 모든 고유 카드 이미지를 백그라운드로 받는다(이미 캐시된 카드는 건너뛰므로 이어받기 가능).
        /// 이미 실행 중이면 아무것도 하지 않는다.
        /// </summary>
        public static bool StartDownloadAll()
        {
            CancellationToken token;
            CancellationTokenSource cts;
            List<string> codes;
            DownloadAllProgress startSnap;
            int runId;
            lock (AllLock)
            {
                if (_allRunning) return false;
                codes = GetUniqueDownloadCodes();
                cts = new CancellationTokenSource();
                _allCts = cts;
                token = cts.Token;
                runId = ++_allRunId;
                _allRunning = true;
                _allCanceled = false;
                _allTotal = codes.Count;
                _allDone = 0;
                _allFailed = 0;
                _downloadAllPhase = "";
                ResetDirectThrottle();   // 새 실행은 이전 실행의 실패 누적·쿨다운·요청 간격을 이어받지 않는다.
                startSnap = new DownloadAllProgress(true, false, 0, _allTotal, 0);
            }
            EmitProgress(startSnap);

            Task.Run(() => RunDownloadAllAsync(runId, cts, codes, token));
            return true;
        }

        /// <summary>
        /// 전체 다운로드 본체. 세대 번호(runId)가 현재와 같을 때만 상태·알림을 건드린다.
        ///  1) 1차 패스: 동시 2장 · Http(20초) · 요청 시작 간격 200ms. 실패·타임아웃은 failed로 세지 않고 retryCodes에 모은다.
        ///  2) quincarter ZIP: 기존 180초 타임아웃(ZipHttp) 그대로.
        ///  3) 2차 패스: 보류 카드만 1장씩 · RetryHttp(30초) · 300ms 간격 · 백오프 2→4초(최대 2회).
        ///     직결 요청 연속 실패가 3회면 8초 · 6회 이상이면 15초 공유 쿨다운(성공 1건이면 해제).
        ///     이 단계까지 실패한 카드만 failed로 세고 LogFailure를 남긴다.
        /// </summary>
        private static async Task RunDownloadAllAsync(int runId, CancellationTokenSource cts, List<string> codes, CancellationToken token)
        {
            try
            {
                var run = new DownloadAllRun { RunId = runId, Total = codes.Count };
                var pending = new List<string>(codes.Count);
                int already = 0;
                foreach (string code in codes)
                {
                    if (TryGetCachedPath(code) != null) already++;
                    else pending.Add(code);
                }
                run.Already = already;
                run.Done = already;
                run.LastEmit = already;

                DownloadAllProgress? startSnap = null;
                lock (AllLock)
                {
                    if (runId == _allRunId && _allRunning)
                    {
                        _allDone = run.Done;
                        _allTotal = run.Total;
                        startSnap = new DownloadAllProgress(true, false, run.Done, run.Total, run.Failed);
                    }
                }
                if (!startSnap.HasValue) return;
                EmitProgress(startSnap.Value);

                // 일반 직결 카드를 먼저 받아 시작 직후부터 진행률이 바로 올라가게 하고,
                // quincarter ZIP(약 38MB, 10장)은 전용 180초 타임아웃 + 재시도로 뒤에서 처리한다.
                var quincarterCodes = new List<string>();
                var directCodes = new List<string>(pending.Count);
                foreach (string code in pending)
                {
                    Source src;
                    if (Sources.Value.TryGetValue(code, out src) && src.Kind == "quincarter")
                        quincarterCodes.Add(code);
                    else
                        directCodes.Add(code);
                }

                // ── 1차 패스 ── 동시 2장(workerGate) · Http 20초 · 요청 시작 간격 200ms · 1회 시도(429·5xx만 1초 뒤 1회 더).
                // 기존 DownloadGate(4) · HohGate(2)는 다운로드 함수 안에서 그대로 탄다.
                var retryCodes = new List<string>();
                using (var workerGate = new SemaphoreSlim(FirstPassConcurrency))
                {
                    var tasks = new List<Task>(directCodes.Count);
                    foreach (string code in directCodes)
                    {
                        if (token.IsCancellationRequested) break;
                        try { await workerGate.WaitAsync(token).ConfigureAwait(false); }
                        catch (OperationCanceledException) { break; }

                        string c = code;
                        tasks.Add(Task.Run(async () =>
                        {
                            try
                            {
                                if (token.IsCancellationRequested) return;
                                string path;
                                try
                                {
                                    // 요청 간 200ms 간격 — 직전 요청 시작 뒤 200ms가 지나야 다음 요청을 보낸다.
                                    await WaitRequestPacingAsync(FirstPassRequestGapMs, token).ConfigureAwait(false);
                                    path = await DownloadForBatchAsync(c, token, false).ConfigureAwait(false);
                                }
                                catch (OperationCanceledException) when (token.IsCancellationRequested)
                                {
                                    return;   // 사용자 중지 — 실패로 세지 않고 로그도 남기지 않는다.
                                }
                                catch
                                {
                                    path = null;
                                }
                                if (token.IsCancellationRequested) return;

                                if (path != null || TryGetCachedPath(c) != null)
                                {
                                    DownloadAllProgress? emit = null;
                                    lock (AllLock) { emit = CountLocked(run, true, false); }
                                    if (emit.HasValue) EmitProgress(emit.Value);
                                }
                                else
                                {
                                    lock (retryCodes)
                                    {
                                        retryCodes.Add(c);   // 2차 패스로 보류
                                        SetPhaseAndEmit(run, " · 재시도 대기 " + retryCodes.Count);
                                    }
                                }
                            }
                            finally { workerGate.Release(); }
                        }));
                    }
                    try { await Task.WhenAll(tasks).ConfigureAwait(false); } catch { }
                }

                if (quincarterCodes.Count > 0 && !token.IsCancellationRequested)
                {
                    SetPhaseAndEmit(run, " · 특수 ZIP 받는 중");
                    try
                    {
                        await DownloadForBatchAsync(quincarterCodes[0], token, false).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { }

                    if (!token.IsCancellationRequested)
                    {
                        int qDone = 0, qFailed = 0;
                        foreach (string code in quincarterCodes)
                        {
                            if (TryGetCachedPath(code) != null) qDone++;
                            else qFailed++;
                        }
                        DownloadAllProgress? emit = null;
                        lock (AllLock)
                        {
                            if (runId == _allRunId && _allRunning)
                            {
                                run.Done += qDone;
                                run.Failed += qFailed;
                                run.LastEmit = run.Done + run.Failed;
                                _allDone = run.Done;
                                _allFailed = run.Failed;
                                _downloadAllPhase = retryCodes.Count > 0 ? " · 재시도 대기 " + retryCodes.Count : "";
                                emit = new DownloadAllProgress(true, false, run.Done, run.Total, run.Failed);
                            }
                        }
                        if (emit.HasValue) EmitProgress(emit.Value);
                    }
                }

                // ── 2차 패스 ── 1차 보류 카드만 1장씩(retryGate) · RetryHttp 30초 · 요청 간격 300ms · 백오프 2→4초(최대 2회).
                if (retryCodes.Count > 0 && !token.IsCancellationRequested)
                {
                    int retryRemaining = retryCodes.Count;
                    SetPhaseAndEmit(run, " · 2차 재시도 중 (남은 " + retryRemaining + ")");
                    using (var retryGate = new SemaphoreSlim(RetryPassConcurrency))
                    {
                        var tasks = new List<Task>(retryCodes.Count);
                        foreach (string code in retryCodes)
                        {
                            if (token.IsCancellationRequested) break;
                            try { await retryGate.WaitAsync(token).ConfigureAwait(false); }
                            catch (OperationCanceledException) { break; }

                            string c = code;
                            tasks.Add(Task.Run(async () =>
                            {
                                bool ok = false;
                                try
                                {
                                    if (token.IsCancellationRequested) return;
                                    try
                                    {
                                        // 2차 패스는 한 장씩 300ms 간격 — 직전 요청 시작 뒤 300ms가 지나야 다음 요청을 보낸다.
                                        await WaitRequestPacingAsync(RetryPassRequestGapMs, token).ConfigureAwait(false);
                                        string path = await DownloadForBatchAsync(c, token, true).ConfigureAwait(false);
                                        ok = path != null || TryGetCachedPath(c) != null;
                                    }
                                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                                    {
                                        return;   // 사용자 중지 — 실패로 세지 않는다.
                                    }
                                    catch
                                    {
                                        ok = false;
                                    }
                                    if (token.IsCancellationRequested) return;

                                    int left = Interlocked.Decrement(ref retryRemaining);
                                    if (left < 0) left = 0;
                                    DownloadAllProgress? emit = null;
                                    lock (AllLock)
                                    {
                                        if (run.RunId == _allRunId && _allRunning)
                                            _downloadAllPhase = left > 0 ? " · 2차 재시도 중 (남은 " + left + ")" : "";
                                        emit = CountLocked(run, ok, true);
                                    }
                                    if (emit.HasValue) EmitProgress(emit.Value);
                                }
                                catch (OperationCanceledException) when (token.IsCancellationRequested)
                                {
                                    return;   // 대기 간격 도중 사용자 중지 — 실패로 세지 않는다.
                                }
                                finally { retryGate.Release(); }
                            }));
                        }
                        try { await Task.WhenAll(tasks).ConfigureAwait(false); } catch { }
                    }
                }

                DownloadAllProgress? finalSnap = null;
                lock (AllLock)
                {
                    if (runId == _allRunId && _allRunning)
                    {
                        _allRunning = false;
                        _allCanceled = false;
                        _allDone = run.Done;
                        _allFailed = run.Failed;
                        _allTotal = run.Total;
                        _downloadAllPhase = "";
                        finalSnap = new DownloadAllProgress(false, false, run.Done, run.Total, run.Failed);
                    }
                }
                if (finalSnap.HasValue) EmitProgress(finalSnap.Value);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // CancelDownloadAll이 이미 즉시 중지 스냅샷을 보냈다.
            }
            catch
            {
                // 예기치 못한 예외로 상태가 진행 중으로 남지 않게 한다.
                DownloadAllProgress? snap = null;
                lock (AllLock)
                {
                    if (runId == _allRunId && _allRunning)
                    {
                        _allRunning = false;
                        _allCanceled = false;
                        _downloadAllPhase = "";
                        snap = new DownloadAllProgress(false, false, _allDone, _allTotal, _allFailed);
                    }
                }
                if (snap.HasValue) EmitProgress(snap.Value);
            }
            finally
            {
                try { cts.Dispose(); } catch { }
            }
        }

        /// <summary>
        /// 진행 중인 전체 백그라운드 다운로드를 중지한다(이미 받은 파일은 유지되어 이어받기 가능).
        /// 취소 토큰으로 진행 중인 HTTP 요청·대기·파일 쓰기를 즉시 끊고,
        /// 버튼이 바로 '카드 전부 받기'로 돌아오도록 중지 상태를 곧바로 알린다.
        /// </summary>
        public static void CancelDownloadAll()
        {
            CancellationTokenSource cts = null;
            DownloadAllProgress snap = default;
            lock (AllLock)
            {
                if (!_allRunning) return;
                _allRunning = false;
                _allCanceled = true;
                _downloadAllPhase = "";
                cts = _allCts;
                snap = new DownloadAllProgress(false, true, _allDone, _allTotal, _allFailed);
            }
            try { cts?.Cancel(); } catch { }
            EmitProgress(snap);
        }

        private static void EmitProgress(DownloadAllProgress p)
        {
            Action<DownloadAllProgress> handler = DownloadAllProgressChanged;
            if (handler == null) return;
            try { handler(p); } catch { }
        }

        // ───────────────────────── 다운로드 ─────────────────────────

        /// <summary>
        /// 개별 카드 로딩(GetOrDownloadAsync · PrefetchAsync)용. 전체 다운로드 취소와 분리되어
        /// CancellationToken.None으로 돌고, 기존 재시도 동작(Http 20초 · 최대 4회)을 유지한다.
        /// </summary>
        private static async Task<string> DownloadAndCacheAsync(string code, CancellationToken token)
        {
            try
            {
                string cached = TryGetCachedPath(code);
                if (cached != null) return cached;
                Source src;
                if (!Sources.Value.TryGetValue(code, out src)) return null;
                if (src.Kind == "quincarter")
                    return await ExtractFromQuincarterZipAsync(code, src, token).ConfigureAwait(false);
                if (string.IsNullOrEmpty(src.Url)) return null;

                bool hoh = src.Kind == "hoh";
                await DownloadGate.WaitAsync(token).ConfigureAwait(false);
                try
                {
                    if (hoh) await HohGate.WaitAsync(token).ConfigureAwait(false);
                    try
                    {
                        byte[] bytes = await GetBytesWithBackoffAsync(code, src.Url, token).ConfigureAwait(false);
                        if (bytes == null) return null;
                        return SaveToCache(code, bytes);
                    }
                    finally { if (hoh) HohGate.Release(); }
                }
                finally { DownloadGate.Release(); }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return null; }
            catch { return null; }
            finally
            {
                Task<string> ignored;
                InFlight.TryRemove(code, out ignored);
            }
        }

        /// <summary>
        /// 전체 다운로드 워커용 단건 다운로드. InFlight를 거치지 않으므로 다른 화면의 개별 카드 로딩과
        /// 섞이지 않고, 취소 토큰이 HTTP 요청·대기·파일 쓰기까지 끝까지 전달된다.
        ///  · retryPass=false → 1차 패스(Http 20초, 1회 시도 + 429·5xx만 1초 뒤 1회 더). 실패 시 null, 로그 없음.
        ///  · retryPass=true  → 2차 패스(RetryHttp 30초, 최대 2회, 대기 2→4초). 최종 실패만 LogFailure.
        /// 사용자 취소(token)는 OperationCanceledException으로 그대로 전파한다.
        /// </summary>
        private static async Task<string> DownloadForBatchAsync(string code, CancellationToken token, bool retryPass)
        {
            string cached = TryGetCachedPath(code);
            if (cached != null) return cached;
            Source src;
            if (!Sources.Value.TryGetValue(code, out src)) return null;
            if (src.Kind == "quincarter")
                return await ExtractFromQuincarterZipAsync(code, src, token).ConfigureAwait(false);
            if (string.IsNullOrEmpty(src.Url)) return null;

            bool hoh = src.Kind == "hoh";
            await DownloadGate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (hoh) await HohGate.WaitAsync(token).ConfigureAwait(false);
                try
                {
                    byte[] bytes = retryPass
                        ? await GetBytesRetryPassAsync(code, src.Url, token).ConfigureAwait(false)
                        : await GetBytesFirstPassAsync(code, src.Url, token).ConfigureAwait(false);
                    if (bytes == null) return null;
                    return SaveToCache(code, bytes);
                }
                finally { if (hoh) HohGate.Release(); }
            }
            finally { DownloadGate.Release(); }
        }

        private static async Task<byte[]> GetBytesWithBackoffAsync(string code, string url, CancellationToken token)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    using (HttpResponseMessage resp = await SendGetAsync(Http, url, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false))
                    {
                        int status = (int)resp.StatusCode;
                        if (status == 429 || status >= 500)
                        {
                            if (attempt == 3)
                            {
                                LogFailure(code, $"HTTP {status} ({url})");
                                return null;
                            }
                            await Task.Delay(1000 * (attempt + 1) * (attempt + 1), token).ConfigureAwait(false);
                            continue;
                        }
                        if (!resp.IsSuccessStatusCode)
                        {
                            LogFailure(code, $"HTTP {status} ({url})");
                            return null;
                        }
                        byte[] bytes = await resp.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
                        if (!IsImageBytes(bytes))
                        {
                            LogFailure(code, $"non-image response ({bytes?.Length ?? 0}B, {url})");
                            return null;
                        }
                        return bytes;
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    if (attempt == 3)
                    {
                        LogFailure(code, $"{ex.GetType().Name}: {ex.Message} ({url})");
                        return null;
                    }
                    await Task.Delay(500 * (attempt + 1), token).ConfigureAwait(false);
                }
            }
            return null;
        }

        /// <summary>
        /// 1차 패스: Http(20초)로 1회 시도하고, 429·5xx만 1초 뒤 1회 더 시도한다.
        /// 실패·타임아웃은 null로 돌려 보류 목록(retryCodes)으로 넘긴다(이 단계에서는 LogFailure를 남기지 않는다).
        /// 사용자 취소(token)는 OperationCanceledException으로 그대로 전파한다.
        /// </summary>
        private static async Task<byte[]> GetBytesFirstPassAsync(string code, string url, CancellationToken token)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    using (HttpResponseMessage resp = await SendGetAsync(Http, url, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false))
                    {
                        int status = (int)resp.StatusCode;
                        if (status == 429 || status >= 500)
                        {
                            if (attempt == 0)
                            {
                                await Task.Delay(1000, token).ConfigureAwait(false);
                                continue;
                            }
                            return null;   // 2차 패스로 보류
                        }
                        if (!resp.IsSuccessStatusCode) return null;   // 2차 패스에서 영구 실패 확인·기록
                        byte[] bytes = await resp.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
                        if (!IsImageBytes(bytes)) return null;
                        return bytes;
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                catch
                {
                    return null;   // 타임아웃·네트워크 오류 → 2차 패스로 보류
                }
            }
            return null;
        }

        /// <summary>
        /// 2차 패스: RetryHttp(30초)로 최대 2회 시도, 실패 사이 대기 2초 → 4초.
        /// 429·5xx·예외·타임아웃은 재시도하고, 404 같은 영구 실패와 최종 실패만 LogFailure를 남긴다.
        /// 사용자 취소(token)는 OperationCanceledException으로 그대로 전파한다.
        /// </summary>
        private static async Task<byte[]> GetBytesRetryPassAsync(string code, string url, CancellationToken token)
        {
            string lastReason = null;
            for (int attempt = 0; attempt < RetryPassAttempts; attempt++)
            {
                try
                {
                    using (HttpResponseMessage resp = await SendGetAsync(RetryHttp, url, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false))
                    {
                        int status = (int)resp.StatusCode;
                        if (status == 429 || status >= 500)
                        {
                            lastReason = $"HTTP {status}";
                        }
                        else if (!resp.IsSuccessStatusCode)
                        {
                            LogFailure(code, $"HTTP {status} ({url})");
                            return null;
                        }
                        else
                        {
                            byte[] bytes = await resp.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
                            if (IsImageBytes(bytes)) return bytes;
                            LogFailure(code, $"non-image response ({bytes?.Length ?? 0}B, {url})");
                            return null;
                        }
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    lastReason = $"{ex.GetType().Name}: {ex.Message}";
                }

                if (attempt + 1 < RetryPassAttempts && attempt < RetryPassBackoffMs.Length)
                    await Task.Delay(RetryPassBackoffMs[attempt], token).ConfigureAwait(false);
            }
            LogFailure(code, $"{lastReason} ({url})");
            return null;
        }

        /// <summary>
        /// quincarter fallback 10장: ZIP을 임시 경로에 1회만 받아 해당 코드들만
        /// 캐시로 추출하고 ZIP은 즉시 지운다. 동시 요청은 ZipGate로 1회만 수행한다.
        /// 약 38MB 파일이라 전용 180초 타임아웃(ZipHttp) + 최대 3회 시도를 사용한다.
        /// 사용자 취소(token)는 다운로드·복사·대기·추출 도중 즉시 끊고 임시 ZIP을 지운 뒤 전파한다.
        /// </summary>
        private static async Task<string> ExtractFromQuincarterZipAsync(string code, Source src, CancellationToken token)
        {
            await ZipGate.WaitAsync(token).ConfigureAwait(false);
            string zipPath = null;
            try
            {
                string cached = TryGetCachedPath(code);
                if (cached != null) return cached;
                if (string.IsNullOrEmpty(src.Url)) return null;

                Directory.CreateDirectory(CacheDirectory);
                bool downloaded = false;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    zipPath = Path.Combine(CacheDirectory, ".quincarter-" + Guid.NewGuid().ToString("N") + ".tmp");
                    try
                    {
                        using (HttpResponseMessage resp = await SendGetAsync(ZipHttp, src.Url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
                        {
                            if (!resp.IsSuccessStatusCode)
                            {
                                LogFailure(code, $"ZIP HTTP {(int)resp.StatusCode} ({src.Url})");
                                if ((int)resp.StatusCode < 500 && (int)resp.StatusCode != 429) return null;
                            }
                            else
                            {
                                using (Stream input = await resp.Content.ReadAsStreamAsync(token).ConfigureAwait(false))
                                using (FileStream output = File.Create(zipPath))
                                    await input.CopyToAsync(output, 81920, token).ConfigureAwait(false);
                                downloaded = true;
                                break;
                            }
                        }
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                    catch (Exception ex)
                    {
                        LogFailure(code, $"ZIP attempt {attempt + 1} {ex.GetType().Name}: {ex.Message}");
                    }
                    try { if (zipPath != null && File.Exists(zipPath)) File.Delete(zipPath); } catch { }
                    if (attempt < 2) await Task.Delay(1500 * (attempt + 1), token).ConfigureAwait(false);
                }
                if (!downloaded || zipPath == null || !File.Exists(zipPath)) return null;

                // 이 ZIP으로 채울 수 있는 코드 전부(매핑표의 quincarter 항목)를 한 번에 추출한다.
                using (ZipArchive zip = ZipFile.OpenRead(zipPath))
                {
                    foreach (KeyValuePair<string, Source> kv in Sources.Value)
                    {
                        if (token.IsCancellationRequested) throw new OperationCanceledException(token);
                        if (kv.Value.Kind != "quincarter") continue;
                        if (TryGetCachedPath(kv.Key) != null) continue;
                        ZipArchiveEntry entry = FindZipEntry(zip, kv.Key, kv.Value.ZipEntry);
                        if (entry == null) continue;
                        using (Stream input = entry.Open())
                        using (var ms = new MemoryStream())
                        {
                            await input.CopyToAsync(ms, 81920, token).ConfigureAwait(false);
                            byte[] bytes = ms.ToArray();
                            if (IsImageBytes(bytes)) SaveToCache(kv.Key, bytes);
                        }
                    }
                }
                return TryGetCachedPath(code);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch { return null; }
            finally
            {
                if (zipPath != null) { try { File.Delete(zipPath); } catch { } }
                ZipGate.Release();
            }
        }

        private static ZipArchiveEntry FindZipEntry(ZipArchive zip, string code, string entryName)
        {
            ZipArchiveEntry byCode = null;
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                if (!string.IsNullOrEmpty(entryName) &&
                    string.Equals(entry.FullName, entryName, StringComparison.OrdinalIgnoreCase))
                    return entry;
                string name = Path.GetFileNameWithoutExtension(entry.Name);
                if (string.Equals(name, code, StringComparison.OrdinalIgnoreCase))
                    byCode = entry;
            }
            return byCode;
        }

        private static string SaveToCache(string code, byte[] bytes)
        {
            try
            {
                Directory.CreateDirectory(CacheDirectory);
                string ext = ExtensionForBytes(bytes);
                if (ext == null) return null;
                string finalPath = Path.Combine(CacheDirectory, code + ext);
                string tmpPath = finalPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllBytes(tmpPath, bytes);
                File.Move(tmpPath, finalPath, true);
                return finalPath;
            }
            catch { return null; }
        }

        // ───────────────────────── HoH 흰 테두리 자동 트림 (v3.17.8) ─────────────────────────

        /// <summary>
        /// 잘라낸 HoH 표시용 이미지 캐시 폴더(기기 캐시 아래 trimmed/).
        /// 원본은 CacheDirectory 루트에 그대로 두고(초상화 추출은 원본 좌표를 쓴다),
        /// 화면 표시용으로만 흰 테두리를 자른 JPEG 를 여기에 따로 둔다.
        /// </summary>
        public static string TrimmedCacheDirectory
        {
            get { return Path.Combine(CacheDirectory, "trimmed"); }
        }

        /// <summary>HoH 카드의 잘라낸 표시용 캐시 파일. 없으면 null. 네트워크를 쓰지 않는다.</summary>
        public static string TryGetTrimmedCachedPath(string code)
        {
            if (string.IsNullOrEmpty(code) || !IsHohSource(code)) return null;
            string resolved = ResolveDuplicate(code);
            string path = Path.Combine(TrimmedCacheDirectory, resolved + ".jpg");
            try
            {
                if (File.Exists(path) && new FileInfo(path).Length > 0) return path;
            }
            catch { }
            return null;
        }

        /// <summary>잘라낸 HoH 표시용 이미지를 trimmed/ 에 원자적으로 저장한다.</summary>
        public static string SaveTrimmedToCache(string code, byte[] jpegBytes)
        {
            if (string.IsNullOrEmpty(code) || jpegBytes == null || jpegBytes.Length == 0) return null;
            try
            {
                string resolved = ResolveDuplicate(code);
                Directory.CreateDirectory(TrimmedCacheDirectory);
                string finalPath = Path.Combine(TrimmedCacheDirectory, resolved + ".jpg");
                string tmpPath = finalPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllBytes(tmpPath, jpegBytes);
                File.Move(tmpPath, finalPath, true);
                return finalPath;
            }
            catch { return null; }
        }

        /// <summary>
        /// 화면 표시용 카드 바이트를 준다.
        ///  · raw=true 이거나 HoH 가 아니면 원본을 그대로 준다(초상화 추출은 raw=true 를 쓴다).
        ///  · HoH 카드는 trimmed/{code}.jpg 캐시가 있으면 그것을, 없으면 원본을 trimEncoder 로
        ///    흰 테두리만 잘라 만들어 캐시한 뒤 준다. 자르기 실패 시 원본을 그대로 준다.
        /// trimEncoder 는 플랫폼별 디코더/인코더(PC WPF · iOS CoreGraphics · Android Bitmap)가 맡는다.
        /// 픽셀 판정·탐색 규칙은 ComputeWhiteBorderTrim 하나를 공유한다.
        /// </summary>
        public static async Task<byte[]> GetDisplayBytesAsync(string code, bool raw, Func<byte[], byte[]> trimEncoder)
        {
            if (string.IsNullOrEmpty(code)) return null;
            string file = await GetOrDownloadAsync(code).ConfigureAwait(false);
            if (file == null) return null;
            if (raw || trimEncoder == null || !IsHohSource(code))
            {
                try { return File.ReadAllBytes(file); } catch { return null; }
            }

            string trimmedFile = TryGetTrimmedCachedPath(code);
            if (trimmedFile != null)
            {
                try
                {
                    byte[] cached = File.ReadAllBytes(trimmedFile);
                    if (cached != null && cached.Length > 0) return cached;
                }
                catch { }
            }

            byte[] rawBytes;
            try { rawBytes = File.ReadAllBytes(file); } catch { return null; }
            try
            {
                byte[] trimmed = trimEncoder(rawBytes);
                if (trimmed != null && trimmed.Length > 0)
                {
                    SaveTrimmedToCache(code, trimmed);
                    return trimmed;
                }
            }
            catch { }
            return rawBytes;
        }

        /// <summary>
        /// BGRA32 픽셀 버퍼에서 HoH 카드 스캔의 흰 테두리 여백을 계산한다(공용 단일 구현).
        ///  · 흰 픽셀: R·G·B 모두 235 이상(알파 무시)
        ///  · 행/열의 80% 이상이 흰 픽셀이면 테두리로 판정
        ///  · 네 변에서 안쪽으로 너비/높이의 최대 7% 까지만 탐색
        ///  · 잘라낼 양이 모두 0 이거나 남는 크기가 0 이하이면 모두 0 을 돌려준다(원본 유지)
        /// bgra 는 행 우선(row-major) BGRA32, 한 픽셀당 4바이트(B,G,R,A)다.
        /// </summary>
        public static void ComputeWhiteBorderTrim(byte[] bgra, int width, int height,
            out int left, out int top, out int right, out int bottom)
        {
            left = 0;
            top = 0;
            right = 0;
            bottom = 0;
            if (bgra == null || width <= 0 || height <= 0) return;
            if ((long)width * height * 4 > bgra.Length) return;

            int maxX = (int)(width * MaxWhiteBorderTrimRatio);
            int maxY = (int)(height * MaxWhiteBorderTrimRatio);
            if (maxX < 0) maxX = 0;
            if (maxY < 0) maxY = 0;

            for (int x = 0; x < maxX; x++)
            {
                if (!IsWhiteBorderColumn(bgra, width, height, x)) break;
                left = x + 1;
            }
            for (int x = 0; x < maxX; x++)
            {
                if (!IsWhiteBorderColumn(bgra, width, height, width - 1 - x)) break;
                right = x + 1;
            }
            for (int y = 0; y < maxY; y++)
            {
                if (!IsWhiteBorderRow(bgra, width, height, y)) break;
                top = y + 1;
            }
            for (int y = 0; y < maxY; y++)
            {
                if (!IsWhiteBorderRow(bgra, width, height, height - 1 - y)) break;
                bottom = y + 1;
            }

            if (width - left - right <= 0 || height - top - bottom <= 0)
            {
                left = 0;
                top = 0;
                right = 0;
                bottom = 0;
            }
        }

        private const int WhiteBorderThreshold = 235;
        private const int WhiteBorderPercent = 80;
        private const double MaxWhiteBorderTrimRatio = 0.07;

        private static bool IsNearWhitePixel(byte[] bgra, int i)
        {
            // BGRA32: [B, G, R, A]
            return bgra[i + 2] >= WhiteBorderThreshold &&
                   bgra[i + 1] >= WhiteBorderThreshold &&
                   bgra[i] >= WhiteBorderThreshold;
        }

        private static bool IsWhiteBorderColumn(byte[] bgra, int width, int height, int x)
        {
            int stride = width * 4;
            int white = 0;
            int i = x * 4;
            for (int y = 0; y < height; y++, i += stride)
            {
                if (IsNearWhitePixel(bgra, i)) white++;
            }
            return (long)white * 100 >= (long)height * WhiteBorderPercent;
        }

        private static bool IsWhiteBorderRow(byte[] bgra, int width, int height, int y)
        {
            int rowStart = y * width * 4;
            int white = 0;
            for (int x = 0; x < width; x++)
            {
                if (IsNearWhitePixel(bgra, rowStart + x * 4)) white++;
            }
            return (long)white * 100 >= (long)width * WhiteBorderPercent;
        }

        // ───────────────────────── 매직 바이트 ─────────────────────────

        public static bool IsImageBytes(byte[] b) => ExtensionForBytes(b) != null;

        /// <summary>실제 바이트 기준 확장자(.png/.jpg/.webp/.gif). 이미지가 아니면 null.</summary>
        public static string ExtensionForBytes(byte[] b)
        {
            if (b == null || b.Length < 12) return null;
            if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return ".png";
            if (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ".jpg";
            if (b[0] == 0x52 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x46 &&
                b[8] == 0x57 && b[9] == 0x45 && b[10] == 0x42 && b[11] == 0x50) return ".webp";
            if (b[0] == 0x47 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x38) return ".gif";
            return null;
        }

        /// <summary>실제 바이트 기준 MIME. 이미지가 아니면 application/octet-stream.</summary>
        public static string MimeForBytes(byte[] b)
        {
            switch (ExtensionForBytes(b))
            {
                case ".png": return "image/png";
                case ".jpg": return "image/jpeg";
                case ".webp": return "image/webp";
                case ".gif": return "image/gif";
                default: return "application/octet-stream";
            }
        }
    }
}
