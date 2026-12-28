#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace MarvelChampionsPC.Relay.Tests
{
    /// <summary>수동 시계 — TickAsync·만료 검증을 결정적으로 만든다.</summary>
    public sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now;
        public ManualClock(DateTimeOffset start) { _now = start; }
        public override DateTimeOffset GetUtcNow() => _now;
        public DateTimeOffset Now => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
        public void AdvanceSeconds(double seconds) => _now = _now.AddSeconds(seconds);
    }

    /// <summary>보낸 프레임·닫기 호출을 순서대로 기록하는 테스트 싱크.</summary>
    public sealed class RecordingSink : IRelaySink
    {
        private readonly object _lock = new();
        private readonly List<RelayEnvelope> _sent = new();
        private readonly List<(int Code, string Reason)> _closes = new();
        private readonly List<string> _timeline = new();
        public string Name { get; }
        public RecordingSink(string name = "sink") { Name = name; }

        public ValueTask SendAsync(RelayEnvelope envelope)
        {
            lock (_lock) { _sent.Add(envelope); _timeline.Add("send:" + envelope.Type + "#" + envelope.Seq); }
            return ValueTask.CompletedTask;
        }

        public ValueTask CloseAsync(int closeCode, string reason)
        {
            lock (_lock) { _closes.Add((closeCode, reason)); _timeline.Add("close:" + closeCode + ":" + reason); }
            return ValueTask.CompletedTask;
        }

        public List<RelayEnvelope> All() { lock (_lock) return _sent.ToList(); }
        public List<RelayEnvelope> Of(string type) { lock (_lock) return _sent.Where(e => e.Type == type).ToList(); }
        public RelayEnvelope Last(string type)
        {
            var list = Of(type);
            if (list.Count == 0) throw new Exception($"[{Name}] '{type}' 메시지가 없습니다.");
            return list[list.Count - 1];
        }
        public RelayEnvelope? LastOrNull(string type)
        {
            var list = Of(type);
            return list.Count == 0 ? null : list[list.Count - 1];
        }
        public List<string> Timeline() { lock (_lock) return _timeline.ToList(); }
        public bool Closed { get { lock (_lock) return _closes.Count > 0; } }
        public (int Code, string Reason) FirstClose { get { lock (_lock) return _closes[0]; } }
        public int CloseCount { get { lock (_lock) return _closes.Count; } }
        public void ClearTimeline() { lock (_lock) _timeline.Clear(); }
    }

    /// <summary>스크립트 난수 — 방 코드 생성기(int 소비)를 결정적으로 만든다.</summary>
    public sealed class ScriptedRandom : IRelayRandom
    {
        private readonly Queue<int> _values;
        public ScriptedRandom(IEnumerable<int> values) { _values = new Queue<int>(values); }
        public int Calls { get; private set; }
        public int NextInt(int exclusiveUpperBound)
        {
            Calls++;
            if (_values.Count == 0) return 0;
            var v = _values.Dequeue();
            if (v < 0 || v >= exclusiveUpperBound)
                throw new Exception($"ScriptedRandom 값 {v}가 범위 0..{exclusiveUpperBound - 1} 밖입니다.");
            return v;
        }
        public static IEnumerable<int> Repeat(int value, int count) => Enumerable.Repeat(value, count);
    }

    public sealed class HostSession
    {
        public Guid ConnId { get; init; }
        public RecordingSink Sink { get; init; } = null!;
        public string RoomId { get; init; } = "";
        public string SeatToken { get; init; } = "";
    }

    public sealed class GuestSession
    {
        public Guid ConnId { get; init; }
        public RecordingSink Sink { get; init; } = null!;
        public string RoomId { get; init; } = "";
        public string SeatToken { get; init; } = "";
    }

    /// <summary>테스트 세계 — 수동 시계 + 릴레이 서버 + 연결 도우미.</summary>
    public sealed class TestWorld
    {
        public ManualClock Clock { get; }
        public RelayConfig Config { get; }
        public RelayServer Server { get; }

        public TestWorld(Action<RelayConfig>? configure = null, IRelayRandom? random = null)
        {
            Clock = new ManualClock(new DateTimeOffset(2026, 12, 27, 10, 0, 0, TimeSpan.Zero));
            Config = new RelayConfig();
            configure?.Invoke(Config);
            Server = new RelayServer(Config, Clock, random);
        }

        public (Guid Id, RecordingSink Sink) Connect(string name = "conn")
        {
            var sink = new RecordingSink(name);
            var conn = Server.RegisterConnection(sink);
            return (conn.Id, sink);
        }

        public Task SendRawAsync(Guid id, string text) => Server.HandleTextAsync(id, text);

        public Task SendAsync(Guid id, string type, string payloadJson = "{}", string? roomId = null)
        {
            var roomPart = roomId == null ? "" : ",\"roomId\":" + JsonSerializer.Serialize(roomId);
            var text = "{\"type\":" + JsonSerializer.Serialize(type) + roomPart + ",\"payload\":" + payloadJson + "}";
            return Server.HandleTextAsync(id, text);
        }

        public async Task<HostSession> CreateHostAsync(string version = "3.17.20", string? seedJson = null, int? protocol = null, string name = "host")
        {
            var (id, sink) = Connect(name);
            var p = new JsonObject { ["version"] = version };
            if (protocol.HasValue) p["protocol"] = protocol.Value;
            if (seedJson != null) p["seed"] = JsonNode.Parse(seedJson);
            await SendAsync(id, "create", p.ToJsonString());
            var created = sink.Last("created");
            var roomId = created.Payload!["roomId"]!.GetValue<string>();
            var token = created.Payload!["seatToken"]!.GetValue<string>();
            return new HostSession { ConnId = id, Sink = sink, RoomId = roomId, SeatToken = token };
        }

        public async Task<GuestSession> JoinGuestAsync(string roomId, string version = "3.17.20", string name = "guest", int? protocol = null)
        {
            var (id, sink) = Connect(name);
            var p = new JsonObject { ["roomId"] = roomId, ["version"] = version };
            if (protocol.HasValue) p["protocol"] = protocol.Value;
            await SendAsync(id, "join", p.ToJsonString());
            var welcome = sink.Last("welcome");
            var token = welcome.Payload!["seatToken"]!.GetValue<string>();
            return new GuestSession { ConnId = id, Sink = sink, RoomId = roomId, SeatToken = token };
        }

        public async Task<(Guid Id, RecordingSink Sink)> ReconnectAsync(string roomId, string version, string seatToken, string name = "reconnect")
        {
            var (id, sink) = Connect(name);
            var p = new JsonObject { ["roomId"] = roomId, ["version"] = version, ["seatToken"] = seatToken };
            await SendAsync(id, "join", p.ToJsonString());
            return (id, sink);
        }
    }

    public static class J
    {
        public static string Str(RelayEnvelope e, string key) => e.Payload![key]!.GetValue<string>();
        public static string? StrOrNull(RelayEnvelope e, string key) => e.Payload![key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

        public static long Lng(JsonNode? node)
        {
            if (node is null) throw new Exception("값이 null입니다(long 기대).");
            return long.Parse(node.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture);
        }

        public static long Lng(RelayEnvelope e, string key) => Lng(e.Payload![key]);
        public static long Lng(JsonNode n, string key) => Lng(n[key]);
        public static bool Bool(JsonNode n, string key) => n[key]!.GetValue<bool>();
        public static bool Bool(RelayEnvelope e, string key) => Bool(e.Payload!, key);
        public static string Str(JsonNode n, string key) => n[key]!.GetValue<string>();
        public static JsonNode? Node(RelayEnvelope e, string key) => e.Payload![key];
        public static JsonNode? Node(JsonNode n, string key) => n[key];

        public static JsonArray Arr(RelayEnvelope e, string key) => e.Payload![key]!.AsArray();
        public static JsonArray Arr(JsonNode n, string key) => n[key]!.AsArray();

        public static string Code(RelayEnvelope error) => Str(error, "code");
        public static bool Fatal(RelayEnvelope error) => Bool(error, "fatal");

        public static string[] Keys(RelayEnvelope e)
        {
            var obj = e.ToJsonObject();
            return obj.Select(kv => kv.Key).ToArray();
        }
    }

    public static class Assert
    {
        public static void True(bool condition, string message)
        {
            if (!condition) throw new Exception("assert 실패: " + message);
        }
        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception($"assert 실패: {what} — expected=[{expected}] actual=[{actual}]");
        }
        public static void NotNull(object? value, string what)
        {
            if (value == null) throw new Exception("assert 실패: " + what + " 가 null");
        }
        public static void SeqEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string what)
        {
            var e = expected.ToList();
            var a = actual.ToList();
            if (e.Count != a.Count || !e.SequenceEqual(a))
                throw new Exception($"assert 실패: {what} — expected=[{string.Join(",", e)}] actual=[{string.Join(",", a)}]");
        }
        public static void Contains(string needle, string haystack, string what)
        {
            if (haystack == null || haystack.IndexOf(needle, StringComparison.Ordinal) < 0)
                throw new Exception($"assert 실패: {what} — '{needle}' 없음 (전체: {haystack})");
        }
        public static void SeqStrictlyIncreasing(IEnumerable<long> seqs, string what)
        {
            long prev = long.MinValue;
            foreach (var s in seqs)
            {
                if (s <= prev) throw new Exception($"assert 실패: {what} — seq 비단조 {prev} 다음 {s}");
                prev = s;
            }
        }
    }

    public static class TestRunner
    {
        private static readonly List<(string Name, Func<Task> Body)> Tests = new();
        public static void Add(string name, Func<Task> body) => Tests.Add((name, body));

        public static async Task<int> RunAllAsync()
        {
            int pass = 0, fail = 0;
            foreach (var (name, body) in Tests)
            {
                try
                {
                    await body();
                    pass++;
                    Console.WriteLine("PASS  " + name);
                }
                catch (Exception ex)
                {
                    fail++;
                    Console.WriteLine("FAIL  " + name);
                    Console.WriteLine("      " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            Console.WriteLine();
            Console.WriteLine($"TOTAL {pass + fail}  PASS {pass}  FAIL {fail}");
            return fail == 0 ? 0 : 1;
        }
    }
}
