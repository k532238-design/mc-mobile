#nullable enable
using System.Collections.Generic;

namespace MarvelChampionsPC.Relay
{
    /// <summary>릴레이 메시지 종류(type). 봉투 형식: { type, roomId, seq, ts, payload }.</summary>
    public static class RelayMessageTypes
    {
        // 접속·방
        public const string Create = "create";       // 클라이언트 → 릴레이 (호스트 새 방)
        public const string Created = "created";     // 릴레이 → 호스트 (방 생성 결과, welcome과 같은 payload 구조)
        public const string Join = "join";           // 클라이언트 → 릴레이 (신규 참가 또는 seatToken 재접속)
        public const string Welcome = "welcome";     // 릴레이 → 클라이언트 (좌석 상태 seats[] 포함)

        // 게임 중계 (릴레이는 payload를 해석하지 않는다)
        public const string Action = "action";       // 게스트 행동/답 (또는 호스트 입력 기록) — 로그 보관
        public const string Snapshot = "snapshot";   // 호스트 → 게스트 스냅샷 — 로그 X
        public const string Prompt = "prompt";       // 호스트 → 게스트 확인 창(대기 프롬프트) — 로그 X
        public const string Resync = "resync";       // 게스트 → 호스트 전체본 재요청 — 로그 X
        public const string Restart = "restart";     // 양방향 재시작 동의/거절(M-14) — 로그 O
        public const string BreakTimer = "breakTimer"; // 양방향 쉬는 시간 타이머 동기(M-21) — 로그 O
        public const string Help = "help";           // 양방향 대납 요청/지원/반환(M-7) 프로토콜 자리 — 로그 O

        // 전송 제어
        public const string Ping = "ping";           // 클라이언트 → 릴레이
        public const string Pong = "pong";           // 릴레이 → 클라이언트 (nonce 되돌림)
        public const string Error = "error";         // 릴레이 → 클라이언트

        // 릴레이 자발 통지 (좌석 상태 변화 푸시; welcome.seats[] 조회로 복구 가능)
        public const string Seat = "seat";

        public static readonly IReadOnlyCollection<string> All = new[]
        {
            Create, Created, Join, Welcome, Action, Snapshot, Prompt, Ping, Pong, Resync, Restart, BreakTimer, Help, Error, Seat
        };

        /// <summary>클라이언트가 보낼 수 있는 종류.</summary>
        public static readonly IReadOnlyCollection<string> FromClient = new[]
        {
            Create, Join, Action, Snapshot, Prompt, Ping, Resync, Restart, BreakTimer, Help
        };

        /// <summary>호스트(좌석 0)만 보낼 수 있는 종류.</summary>
        public static readonly IReadOnlyCollection<string> HostOnly = new[] { Snapshot, Prompt };

        /// <summary>게스트(좌석 1)만 보낼 수 있는 종류.</summary>
        public static readonly IReadOnlyCollection<string> GuestOnly = new[] { Resync };

        /// <summary>릴레이가 보내는 종류(클라이언트가 보내면 BAD_MESSAGE).</summary>
        public static readonly IReadOnlyCollection<string> FromRelay = new[] { Created, Welcome, Pong, Error, Seat };
    }

    /// <summary>릴레이 error 메시지의 payload.code 값.</summary>
    public static class RelayErrorCodes
    {
        public const string RoomNotFound = "ROOM_NOT_FOUND";           // 없는 방 코드 (fatal)
        public const string RoomExpired = "ROOM_EXPIRED";              // 만료·삭제된 방 (fatal, reason 동반)
        public const string RoomFull = "ROOM_FULL";                    // 3번째 접속 거절 (fatal)
        public const string VersionMismatch = "VERSION_MISMATCH";      // AppVersion.Display 완전 일치 실패 (fatal, expected/actual)
        public const string ProtocolMismatch = "PROTOCOL_MISMATCH";    // protocol(int)을 함께 보낸 경우의 불일치 (fatal)
        public const string InvalidToken = "INVALID_TOKEN";            // seatToken이 어느 좌석과도 불일치 (fatal)
        public const string UnauthorizedSender = "UNAUTHORIZED_SENDER"; // 이 연결(좌석)으로는 보낼 수 없는 송신 (fatal)
        public const string NotAuthenticated = "NOT_AUTHENTICATED";    // create/join 전 메시지 (비fatal — AuthTimeout까지 대기)
        public const string NotHost = "NOT_HOST";                      // 호스트 전용(snapshot/prompt)을 게스트가 송신 (비fatal)
        public const string NotGuest = "NOT_GUEST";                    // 게스트 전용(resync)을 호스트가 송신 (비fatal)
        public const string BadMessage = "BAD_MESSAGE";                // JSON 오류·필드 누락·알 수 없는 종류 (인증 전이면 fatal)
        public const string PeerOffline = "PEER_OFFLINE";              // 상대 좌석 오프라인 (비fatal 경고, delivered/logged 동반)
        public const string Replaced = "REPLACED";                     // 같은 좌석의 새 연결이 이 소켓을 대체 (fatal, close 4004)
        public const string AuthTimeout = "AUTH_TIMEOUT";              // 첫 프레임 인증 제한 초과 (fatal, close 4008)
        public const string IdleTimeout = "IDLE_TIMEOUT";              // 소켓 유휴 close (fatal, close 4009)
        public const string RoomCodeExhausted = "ROOM_CODE_EXHAUSTED"; // 방 코드 생성 실패(극단적 충돌) (fatal)
    }

    /// <summary>WebSocket close code 매핑. 4xxx = 방/인증 사유, 1000 = 정상, 1008 = 정책.</summary>
    public static class RelayCloseCodes
    {
        public const int Normal = 1000;
        public const int PolicyViolation = 1008;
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

    /// <summary>seat 통지 payload.reason 값.</summary>
    public static class SeatNoticeReasons
    {
        public const string Joined = "joined";
        public const string Reconnected = "reconnected";
        public const string GuestOffline = "guestOffline";
        public const string HostOffline = "hostOffline";
        public const string GuestIdleTimeout = "guestIdleTimeout";
        public const string HostIdleTimeout = "hostIdleTimeout";
    }

    /// <summary>ROOM_EXPIRED reason 값.</summary>
    public static class RoomExpireReasons
    {
        public const string HostGraceExpired = "HOST_GRACE_EXPIRED";
        public const string HostFirstConnectTimeout = "HOST_FIRST_CONNECT_TIMEOUT";
        public const string RoomTtlExpired = "TTL_EXPIRED";
        public const string RoomDeleted = "ROOM_DELETED";
    }
}
