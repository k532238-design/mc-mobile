#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace MarvelChampionsPC.Relay
{
    /// <summary>릴레이가 프레임을 보내고 소켓을 닫는 통로(WebSocketHost 어댑터·테스트 싱크가 구현).</summary>
    public interface IRelaySink
    {
        /// <summary>프레임 1개 전송. 호출 순서대로 도착해야 한다(어댑터는 큐에 넣어 순서대로 보낸다).</summary>
        ValueTask SendAsync(RelayEnvelope envelope);

        /// <summary>소켓 닫기. 앞서 호출한 SendAsync 프레임을 모두 보낸 뒤 닫아야 한다.</summary>
        ValueTask CloseAsync(int closeCode, string reason);
    }

    public enum RelayConnectionState
    {
        Pending,   // 소켓 열림, create/join 전
        Active,    // 방 좌석에 붙음
        Closed,    // 닫힘·제거됨
        Replaced,  // 같은 좌석의 새 연결로 대체됨
    }

    /// <summary>연결 1개(소켓 1개)의 릴레이 쪽 상태.</summary>
    public sealed class RelayConnection
    {
        internal RelayConnection(Guid id, IRelaySink sink, DateTimeOffset registeredAt)
        {
            Id = id;
            Sink = sink;
            RegisteredAt = registeredAt;
        }

        public Guid Id { get; }
        public IRelaySink Sink { get; }
        public DateTimeOffset RegisteredAt { get; }
        public RelayConnectionState State { get; internal set; } = RelayConnectionState.Pending;
        internal RelayRoom? Room { get; set; }
        internal int SeatIndex { get; set; } = -1;
        public string? RoomId => Room?.RoomId;
        public int Seat => SeatIndex;
    }

    /// <summary>좌석 1개. 0 = host, 1 = guest (2인 고정).</summary>
    public sealed class RelaySeat
    {
        internal RelaySeat(int seatIndex, string role)
        {
            SeatIndex = seatIndex;
            Role = role;
        }

        public int SeatIndex { get; }
        public string Role { get; }
        public string? Token { get; internal set; }
        public bool Connected { get; internal set; }
        public Guid? ConnectionId { get; internal set; }
        public string? Version { get; internal set; }
        public int? Protocol { get; internal set; }
        public DateTimeOffset? JoinedAt { get; internal set; }
        public DateTimeOffset? ConnectedAt { get; internal set; }
        public DateTimeOffset? LastSeenAt { get; internal set; }
        public bool EverConnected { get; internal set; }
        public bool Occupied => Token != null;
    }

    /// <summary>입력 로그 1건(순번 = 릴레이가 그 메시지에 찍은 봉투 seq).</summary>
    public sealed class InputLogEntry
    {
        public long Seq { get; init; }
        public long Ts { get; init; }
        public int Seat { get; init; }
        public string Type { get; init; } = "";
        public JsonNode? Payload { get; init; }

        public JsonObject ToJson()
        {
            return new JsonObject
            {
                ["seq"] = Seq,
                ["ts"] = Ts,
                ["seat"] = Seat,
                ["type"] = Type,
                ["payload"] = Payload is null ? new JsonObject() : Payload.DeepClone(),
            };
        }
    }

    /// <summary>방 1개. Gate(세마포어)로 같은 방 메시지를 보낸 순서대로 하나씩 처리한다.</summary>
    public sealed class RelayRoom
    {
        internal RelayRoom(string roomId, string version, int? protocol, DateTimeOffset createdAt, DateTimeOffset expiresAt)
        {
            RoomId = roomId;
            Version = version;
            Protocol = protocol;
            CreatedAt = createdAt;
            ExpiresAt = expiresAt;
            Seats = new[]
            {
                new RelaySeat(0, "host"),
                new RelaySeat(1, "guest"),
            };
        }

        public string RoomId { get; }
        public string Version { get; }
        public int? Protocol { get; }
        public DateTimeOffset CreatedAt { get; }
        public DateTimeOffset ExpiresAt { get; }
        public RelaySeat[] Seats { get; }
        public List<InputLogEntry> Log { get; } = new();
        public bool LogComplete { get; internal set; } = true;
        public int LogDropped { get; internal set; }
        public long Seq { get; internal set; }
        public JsonNode? Seed { get; internal set; }
        public bool HostEverConnected { get; internal set; }
        public DateTimeOffset? HostOfflineSince { get; internal set; }
        public bool Closed { get; internal set; }
        public string? CloseReason { get; internal set; }

        internal SemaphoreSlim Gate { get; } = new(1, 1);
    }

    /// <summary>만료된 방 코드 기억(ROOM_NOT_FOUND와 ROOM_EXPIRED 구분용).</summary>
    public sealed class RoomTombstone
    {
        public RoomTombstone(string roomId, DateTimeOffset expiredAt, string reason)
        {
            RoomId = roomId;
            ExpiredAt = expiredAt;
            Reason = reason;
        }

        public string RoomId { get; }
        public DateTimeOffset ExpiredAt { get; }
        public string Reason { get; }
    }

    /// <summary>방 상태 조회 결과(진단·테스트용).</summary>
    public sealed class RelayRoomInfo
    {
        public string RoomId { get; init; } = "";
        public string Version { get; init; } = "";
        public int? Protocol { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
        public DateTimeOffset ExpiresAt { get; init; }
        public bool HostConnected { get; init; }
        public bool GuestConnected { get; init; }
        public bool GuestOccupied { get; init; }
        public bool HostEverConnected { get; init; }
        public DateTimeOffset? HostOfflineSince { get; init; }
        public bool Closed { get; init; }
        public string? CloseReason { get; init; }
        public int LogCount { get; init; }
        public bool LogComplete { get; init; }
        public int LogDropped { get; init; }
        public long LogLastSeq { get; init; }
        public long Seq { get; init; }
        public string? SeedJson { get; init; }
    }
}
