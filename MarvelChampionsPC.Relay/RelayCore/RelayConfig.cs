#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace MarvelChampionsPC.Relay
{
    /// <summary>
    /// 릴레이 상수·옵션 (2단계 — 마딱 멀티모드).
    /// · 엔진 참조 0개. 값은 전부 여기 한 곳에서 조정한다.
    /// · 제약(HostGraceSeconds &lt; IdleCloseSeconds)은 Validate()에서 생성 시점에 강제한다.
    /// · 기본값은 '제안값'이다(사용자 확정 전 — 프로토콜 명세 §7 미결 참조).
    /// </summary>
    public sealed class RelayConfig
    {
        // ---- 제안 기본값 (초) ----
        public const int DefaultHostGraceSeconds = 300;            // 호스트 오프라인 유예 5분 (지시서 3~5분 범위)
        public const int DefaultIdleCloseSeconds = 600;            // 릴레이 소켓 유휴 close 10분 (지시서 6~10분 범위, > 그레이스)
        public const int DefaultPingIntervalSeconds = 20;          // 클라이언트 ping 주기 20초
        public const int DefaultAuthTimeoutSeconds = 10;           // 첫 프레임 인증 제한 10초
        public const int DefaultHostFirstConnectGraceSeconds = 180; // REST로 방 만든 뒤 호스트 첫 연결 유예 180초
        public const int DefaultRoomTtlSeconds = 12 * 60 * 60;      // 방 수명 12시간
        public const int DefaultTombstoneSeconds = 3600;            // 만료 방 코드 기억(ROOM_EXPIRED 구분용) 1시간

        // ---- 방 코드 ----
        public const int DefaultRoomCodeLength = 4;
        public const int DefaultRoomCodeExtendedLength = 6;
        public const int DefaultRoomCodeMaxAttempts = 32;
        // 혼동 문자 제외: I, L, O, 0, 1 없음 (31자)
        public const string DefaultRoomCodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

        // ---- 좌석 ----
        public const int FixedSeatCount = 2; // 2인 고정 (M-20)

        // ---- 입력 로그 ----
        public const int DefaultMaxLogEntries = 100_000;

        public static readonly string[] DefaultLoggableTypes =
        {
            RelayMessageTypes.Action,
            RelayMessageTypes.Restart,
            RelayMessageTypes.BreakTimer,
            RelayMessageTypes.Help,
        };

        public int HostGraceSeconds { get; set; } = DefaultHostGraceSeconds;
        public int IdleCloseSeconds { get; set; } = DefaultIdleCloseSeconds;
        public int PingIntervalSeconds { get; set; } = DefaultPingIntervalSeconds;
        public int AuthTimeoutSeconds { get; set; } = DefaultAuthTimeoutSeconds;
        public int HostFirstConnectGraceSeconds { get; set; } = DefaultHostFirstConnectGraceSeconds;
        public int RoomTtlSeconds { get; set; } = DefaultRoomTtlSeconds;
        public int TombstoneSeconds { get; set; } = DefaultTombstoneSeconds;

        public int RoomCodeLength { get; set; } = DefaultRoomCodeLength;
        public int RoomCodeExtendedLength { get; set; } = DefaultRoomCodeExtendedLength;
        public int RoomCodeMaxAttempts { get; set; } = DefaultRoomCodeMaxAttempts;
        public string RoomCodeAlphabet { get; set; } = DefaultRoomCodeAlphabet;

        public int MaxLogEntries { get; set; } = DefaultMaxLogEntries;

        /// <summary>입력 로그에 남길 메시지 종류(양방향). 기본: action, restart, breakTimer, help.</summary>
        public HashSet<string> LoggableTypes { get; set; } = new(DefaultLoggableTypes, StringComparer.Ordinal);

        public bool IsLoggable(string type) => LoggableTypes.Contains(type);

        public TimeSpan HostGrace => TimeSpan.FromSeconds(HostGraceSeconds);
        public TimeSpan IdleClose => TimeSpan.FromSeconds(IdleCloseSeconds);
        public TimeSpan AuthTimeout => TimeSpan.FromSeconds(AuthTimeoutSeconds);
        public TimeSpan HostFirstConnectGrace => TimeSpan.FromSeconds(HostFirstConnectGraceSeconds);
        public TimeSpan RoomTtl => TimeSpan.FromSeconds(RoomTtlSeconds);

        /// <summary>상수 제약 검증. 어기면 ArgumentException.</summary>
        public void Validate()
        {
            if (HostGraceSeconds <= 0)
                throw new ArgumentException("HostGraceSeconds는 1 이상이어야 합니다.");
            if (IdleCloseSeconds <= 0)
                throw new ArgumentException("IdleCloseSeconds는 1 이상이어야 합니다.");
            // 핵심 제약: 릴레이 유휴 close > 호스트 오프라인 그레이스
            // (유휴 close가 먼저 일어나도 그보다 긴 그레이스 동안 같은 토큰으로 복귀할 수 있어야 한다)
            if (IdleCloseSeconds <= HostGraceSeconds)
                throw new ArgumentException(
                    $"IdleCloseSeconds({IdleCloseSeconds})는 HostGraceSeconds({HostGraceSeconds})보다 커야 합니다. " +
                    "유휴 close가 그레이스보다 먼저/같이 끝나면 백그라운드 복귀 전에 방이 먼저 잘린다.");
            if (PingIntervalSeconds <= 0)
                throw new ArgumentException("PingIntervalSeconds는 1 이상이어야 합니다.");
            if (PingIntervalSeconds >= IdleCloseSeconds)
                throw new ArgumentException(
                    $"PingIntervalSeconds({PingIntervalSeconds})는 IdleCloseSeconds({IdleCloseSeconds})보다 작아야 합니다.");
            if (AuthTimeoutSeconds <= 0)
                throw new ArgumentException("AuthTimeoutSeconds는 1 이상이어야 합니다.");
            if (HostFirstConnectGraceSeconds <= 0)
                throw new ArgumentException("HostFirstConnectGraceSeconds는 1 이상이어야 합니다.");
            if (RoomTtlSeconds <= HostGraceSeconds)
                throw new ArgumentException(
                    $"RoomTtlSeconds({RoomTtlSeconds})는 HostGraceSeconds({HostGraceSeconds})보다 커야 합니다.");
            if (RoomCodeLength < 3)
                throw new ArgumentException("RoomCodeLength는 3 이상이어야 합니다.");
            if (RoomCodeExtendedLength <= RoomCodeLength)
                throw new ArgumentException("RoomCodeExtendedLength는 RoomCodeLength보다 커야 합니다.");
            if (RoomCodeMaxAttempts < 1)
                throw new ArgumentException("RoomCodeMaxAttempts는 1 이상이어야 합니다.");
            if (string.IsNullOrEmpty(RoomCodeAlphabet) || RoomCodeAlphabet.Length < 16)
                throw new ArgumentException("RoomCodeAlphabet은 16자 이상이어야 합니다.");
            var seen = new HashSet<char>();
            foreach (var ch in RoomCodeAlphabet)
            {
                if (ch <= 0x20 || ch > 0x7E)
                    throw new ArgumentException("RoomCodeAlphabet에는 공백 없는 ASCII 문자만 허용합니다.");
                if (char.IsLetter(ch) && char.IsLower(ch))
                    throw new ArgumentException("RoomCodeAlphabet은 대문자/숫자만 허용합니다.");
                if (!seen.Add(ch))
                    throw new ArgumentException("RoomCodeAlphabet에 중복 문자가 있습니다: " + ch);
            }
            foreach (var excluded in new[] { 'I', 'L', 'O', '0', '1' })
            {
                if (RoomCodeAlphabet.IndexOf(excluded) >= 0)
                    throw new ArgumentException("RoomCodeAlphabet에 혼동 문자(" + excluded + ")가 들어 있습니다.");
            }
            if (MaxLogEntries < 1)
                throw new ArgumentException("MaxLogEntries는 1 이상이어야 합니다.");
            if (TombstoneSeconds < 0)
                throw new ArgumentException("TombstoneSeconds는 0 이상이어야 합니다.");
            if (LoggableTypes == null)
                throw new ArgumentException("LoggableTypes는 null일 수 없습니다.");
        }

        /// <summary>created / welcome에 싣는 타이머 안내 블록(클라이언트가 ping 주기·유예를 안다).</summary>
        public JsonObject BuildTimersJson()
        {
            return new JsonObject
            {
                ["hostGraceSeconds"] = HostGraceSeconds,
                ["idleCloseSeconds"] = IdleCloseSeconds,
                ["pingIntervalSeconds"] = PingIntervalSeconds,
                ["authTimeoutSeconds"] = AuthTimeoutSeconds,
                ["hostFirstConnectGraceSeconds"] = HostFirstConnectGraceSeconds,
                ["roomTtlSeconds"] = RoomTtlSeconds,
                ["seatCount"] = FixedSeatCount,
            };
        }

        /// <summary>환경 변수(RELAY_*)에서 읽어 옵션을 덮어쓴다(RelayHost에서 사용).</summary>
        public static RelayConfig FromEnvironment()
        {
            var c = new RelayConfig();
            c.HostGraceSeconds = EnvInt("RELAY_HOST_GRACE_SECONDS", c.HostGraceSeconds);
            c.IdleCloseSeconds = EnvInt("RELAY_IDLE_CLOSE_SECONDS", c.IdleCloseSeconds);
            c.PingIntervalSeconds = EnvInt("RELAY_PING_INTERVAL_SECONDS", c.PingIntervalSeconds);
            c.AuthTimeoutSeconds = EnvInt("RELAY_AUTH_TIMEOUT_SECONDS", c.AuthTimeoutSeconds);
            c.HostFirstConnectGraceSeconds = EnvInt("RELAY_HOST_FIRST_CONNECT_GRACE_SECONDS", c.HostFirstConnectGraceSeconds);
            c.RoomTtlSeconds = EnvInt("RELAY_ROOM_TTL_SECONDS", c.RoomTtlSeconds);
            c.TombstoneSeconds = EnvInt("RELAY_TOMBSTONE_SECONDS", c.TombstoneSeconds);
            c.RoomCodeLength = EnvInt("RELAY_ROOM_CODE_LENGTH", c.RoomCodeLength);
            c.RoomCodeExtendedLength = EnvInt("RELAY_ROOM_CODE_EXTENDED_LENGTH", c.RoomCodeExtendedLength);
            c.RoomCodeMaxAttempts = EnvInt("RELAY_ROOM_CODE_MAX_ATTEMPTS", c.RoomCodeMaxAttempts);
            c.MaxLogEntries = EnvInt("RELAY_MAX_LOG_ENTRIES", c.MaxLogEntries);
            c.Validate();
            return c;
        }

        private static int EnvInt(string name, int fallback)
        {
            var raw = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            return int.TryParse(raw.Trim(), out var v) ? v : fallback;
        }
    }
}
