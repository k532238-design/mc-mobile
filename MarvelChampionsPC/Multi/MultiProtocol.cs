using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MarvelChampionsPC.Multi
{
    /// <summary>
    /// 멀티모드 PC 게스트(M-2) — 릴레이 프로토콜 상수·공용 도우미 (순수 C#, WPF 비의존).
    /// 2단계 프로토콜 명세(마딱_멀티모드_2단계_프로토콜명세_20261227.md)와 모바일 5단계
    /// multi-lobby.js 의 계약을 그대로 따른다.
    /// </summary>
    public static class MultiMsg
    {
        // 클라이언트 → 릴레이 / 방
        public const string Create = "create";
        public const string Created = "created";
        public const string Join = "join";
        public const string Welcome = "welcome";
        public const string Seat = "seat";
        public const string Action = "action";
        public const string Snapshot = "snapshot";
        public const string Prompt = "prompt";
        public const string Resync = "resync";
        public const string Restart = "restart";
        public const string BreakTimer = "breakTimer";
        public const string Help = "help";
        public const string Ping = "ping";
        public const string Pong = "pong";
        public const string Error = "error";
    }

    /// <summary>릴레이 error payload.code — RelayCore.RelayErrorCodes 와 같은 문자열.</summary>
    public static class MultiErr
    {
        public const string RoomNotFound = "ROOM_NOT_FOUND";
        public const string RoomExpired = "ROOM_EXPIRED";
        public const string RoomDeleted = "ROOM_DELETED";
        public const string RoomFull = "ROOM_FULL";
        public const string VersionMismatch = "VERSION_MISMATCH";
        public const string ProtocolMismatch = "PROTOCOL_MISMATCH";
        public const string InvalidToken = "INVALID_TOKEN";
        public const string UnauthorizedSender = "UNAUTHORIZED_SENDER";
        public const string NotAuthenticated = "NOT_AUTHENTICATED";
        public const string NotHost = "NOT_HOST";
        public const string NotGuest = "NOT_GUEST";
        public const string BadMessage = "BAD_MESSAGE";
        public const string PeerOffline = "PEER_OFFLINE";
        public const string Replaced = "REPLACED";
        public const string AuthTimeout = "AUTH_TIMEOUT";
        public const string IdleTimeout = "IDLE_TIMEOUT";
        public const string RoomCodeExhausted = "ROOM_CODE_EXHAUSTED";
    }

    /// <summary>WebSocket close code (4xxx = 방/인증 사유).</summary>
    public static class MultiClose
    {
        public const int Normal = 1000;
        public const int PolicyViolation = 1008;
        public const int TooBig = 1009;
        public const int RoomNotFound = 4001;
        public const int RoomFull = 4002;
        public const int VersionMismatch = 4003;
        public const int Replaced = 4004;
        public const int InvalidToken = 4005;
        public const int ProtocolMismatch = 4006;
        public const int BadMessage = 4007;
        public const int AuthTimeout = 4008;
        public const int IdleTimeout = 4009;
        public const int RoomExpired = 4010;
        public const int RoomCodeExhausted = 4011;
        public const int NotAuthenticated = 4012;
    }

    /// <summary>Send 결과 — 모바일 relay.send 반환값(true / "queued" / false)과 같은 뜻.</summary>
    public enum MultiSendResult
    {
        Failed = 0,
        Sent = 1,
        Queued = 2,
    }

    /// <summary>릴레이 주소·방 코드·시각 규칙 (multi-lobby.js 36~62행 · 147~157행과 동일).</summary>
    public static class MultiRules
    {
        /// <summary>31자 — 혼동 문자(I·L·O·0·1) 제외 (RelayConfig.RoomCodeAlphabet 과 동일).</summary>
        public const string RoomCodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        public const int CodeMin = 4;
        public const int CodeMax = 6;
        public const int Protocol = 1;
        public const string AppVersionDefault = "3.17.20";
        public const int PingIntervalSec = 20;
        public const int HostGraceFallbackSec = 300;
        public const int ReconnectBaseMs = 400;
        public const int ReconnectMaxMs = 15000;

        private static readonly Regex SchemeHttp = new Regex("^http(s?)://", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SchemeWs = new Regex("^wss?://", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex HostPath = new Regex("^(wss?://[^/]+)(/.*)?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex MockWords = new Regex("^(mock|off|none|local)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>릴레이 주소 정규화 — http(s)→ws(s), 스킴 없으면 ws://, 경로가 없거나 "/"면 /ws. 빈 값/mock/off → "".</summary>
        public static string NormalizeRelayUrl(string u)
        {
            string s = (u ?? "").Trim();
            if (s.Length == 0 || MockWords.IsMatch(s)) return "";
            s = SchemeHttp.Replace(s, m => "ws" + m.Groups[1].Value + "://");
            if (!SchemeWs.IsMatch(s)) s = "ws://" + s;
            Match m2 = HostPath.Match(s);
            if (m2.Success)
            {
                string path = m2.Groups[2].Success ? m2.Groups[2].Value : "";
                if (path.Length == 0 || path == "/") s = m2.Groups[1].Value + "/ws";
            }
            return s;
        }

        /// <summary>ws 주소 → HTTP 기준 주소(POST /room · DELETE /room/{code} 용).</summary>
        public static string ToHttpBase(string relayUrl)
        {
            string s = (relayUrl ?? "").Trim();
            if (s.Length == 0) return "";
            Match m = HostPath.Match(s);
            if (!m.Success) return "";
            string host = m.Groups[1].Value;
            if (host.StartsWith("wss://", StringComparison.OrdinalIgnoreCase)) host = "https://" + host.Substring(6);
            else if (host.StartsWith("ws://", StringComparison.OrdinalIgnoreCase)) host = "http://" + host.Substring(5);
            return host;
        }

        /// <summary>방 코드 입력 정리 — 대문자, 31자 알파벳만, 최대 6자.</summary>
        public static string SanitizeRoomCode(string v)
        {
            string s = (v ?? "").ToUpperInvariant();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length && sb.Length < CodeMax; i++)
            {
                char c = s[i];
                // JS: toUpperCase().replace(/[^A-Z0-9]/g, "") 뒤 31자 알파벳만 남긴다
                if (c >= 'A' && c <= 'Z' || c >= '0' && c <= '9')
                {
                    if (RoomCodeAlphabet.IndexOf(c) >= 0) sb.Append(c);
                }
            }
            return sb.ToString();
        }

        public static long NowMs()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        /// <summary>재접속 대기(ms) — 400ms × 2^n, 상한 15초 (n ≤ 8).</summary>
        public static int ReconnectDelayMs(int attempt, int baseMs = ReconnectBaseMs, int maxMs = ReconnectMaxMs)
        {
            int n = Math.Max(0, Math.Min(8, attempt));
            long d = (long)baseMs * (1L << n);
            if (d > maxMs) d = maxMs;
            return (int)d;
        }
    }

    /// <summary>릴레이 봉투 1개 — { type, roomId, seq, ts, payload } (2단계 명세 §2.2).</summary>
    public sealed class RelayFrame
    {
        public string Type { get; set; } = "";
        public string RoomId { get; set; }
        public long Seq { get; set; }
        public long Ts { get; set; }
        public JsonObject Payload { get; set; } = new JsonObject();

        public static bool TryParse(string json, out RelayFrame frame)
        {
            frame = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            JsonNode node;
            try { node = JsonNode.Parse(json); }
            catch (JsonException) { return false; }
            JsonObject obj = node as JsonObject;
            if (obj == null) return false;
            string type = J.Str(obj, "type");
            if (string.IsNullOrEmpty(type)) return false;
            frame = new RelayFrame
            {
                Type = type,
                RoomId = J.Has(obj, "roomId") ? J.Str(obj, "roomId", null) : null,
                Seq = J.Long(obj, "seq"),
                Ts = J.Long(obj, "ts"),
                Payload = J.Obj(obj, "payload") ?? new JsonObject(),
            };
            return true;
        }

        public string ToJson()
        {
            var o = new JsonObject
            {
                ["type"] = Type,
                ["roomId"] = RoomId == null ? null : JsonValue.Create(RoomId),
                ["seq"] = Seq,
                ["ts"] = Ts,
                ["payload"] = Payload == null ? new JsonObject() : Payload.DeepClone(),
            };
            return o.ToJsonString();
        }
    }

    /// <summary>JsonObject 안전 읽기 도우미 (없거나 형식이 다르면 기본값).</summary>
    public static class J
    {
        public static bool Has(JsonObject o, string key)
        {
            if (o == null) return false;
            JsonNode n;
            return o.TryGetPropertyValue(key, out n) && n != null;
        }

        public static JsonNode Node(JsonObject o, string key)
        {
            if (o == null) return null;
            JsonNode n;
            return o.TryGetPropertyValue(key, out n) ? n : null;
        }

        public static string Str(JsonObject o, string key, string def = "")
        {
            JsonNode n = Node(o, key);
            JsonValue v = n as JsonValue;
            if (v == null) return def;
            string s;
            if (v.TryGetValue<string>(out s)) return s ?? def;
            bool b;
            if (v.TryGetValue<bool>(out b)) return b ? "true" : "false";
            double d;
            if (v.TryGetValue<double>(out d)) return d.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return def;
        }

        public static int Int(JsonObject o, string key, int def = 0)
        {
            JsonNode n = Node(o, key);
            JsonValue v = n as JsonValue;
            if (v == null) return def;
            int i;
            if (v.TryGetValue<int>(out i)) return i;
            long l;
            if (v.TryGetValue<long>(out l)) return (int)l;
            double d;
            if (v.TryGetValue<double>(out d)) return (int)d;
            string s;
            if (v.TryGetValue<string>(out s) && int.TryParse(s, out i)) return i;
            return def;
        }

        public static long Long(JsonObject o, string key, long def = 0)
        {
            JsonNode n = Node(o, key);
            JsonValue v = n as JsonValue;
            if (v == null) return def;
            long l;
            if (v.TryGetValue<long>(out l)) return l;
            int i;
            if (v.TryGetValue<int>(out i)) return i;
            double d;
            if (v.TryGetValue<double>(out d)) return (long)d;
            return def;
        }

        public static bool Bool(JsonObject o, string key, bool def = false)
        {
            JsonNode n = Node(o, key);
            JsonValue v = n as JsonValue;
            if (v == null) return def;
            bool b;
            if (v.TryGetValue<bool>(out b)) return b;
            int i;
            if (v.TryGetValue<int>(out i)) return i != 0;
            string s;
            if (v.TryGetValue<string>(out s))
            {
                if (s == "true") return true;
                if (s == "false") return false;
            }
            return def;
        }

        public static bool HasBool(JsonObject o, string key)
        {
            JsonNode n = Node(o, key);
            JsonValue v = n as JsonValue;
            if (v == null) return false;
            bool b;
            return v.TryGetValue<bool>(out b);
        }

        public static bool HasNumber(JsonObject o, string key)
        {
            JsonNode n = Node(o, key);
            JsonValue v = n as JsonValue;
            if (v == null) return false;
            double d;
            return v.TryGetValue<double>(out d);
        }

        public static JsonObject Obj(JsonObject o, string key)
        {
            return Node(o, key) as JsonObject;
        }

        public static JsonArray Arr(JsonObject o, string key)
        {
            return Node(o, key) as JsonArray;
        }

        public static JsonObject Clone(JsonObject o)
        {
            return o == null ? null : (JsonObject)o.DeepClone();
        }

        public static List<string> StrList(JsonArray a)
        {
            var list = new List<string>();
            if (a == null) return list;
            for (int i = 0; i < a.Count; i++)
            {
                JsonValue v = a[i] as JsonValue;
                if (v == null) continue;
                string s;
                if (v.TryGetValue<string>(out s) && s != null) list.Add(s);
            }
            return list;
        }

        public static int[] IntList(JsonArray a)
        {
            var list = new List<int>();
            if (a == null) return list.ToArray();
            for (int i = 0; i < a.Count; i++)
            {
                JsonValue v = a[i] as JsonValue;
                if (v == null) continue;
                int n;
                if (v.TryGetValue<int>(out n)) list.Add(n);
            }
            return list.ToArray();
        }
    }
}
