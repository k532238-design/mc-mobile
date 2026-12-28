#nullable enable
using System;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MarvelChampionsPC.Relay
{
    /// <summary>
    /// 릴레이 봉투 공통 필드(지시서 2단계 §5):
    ///   { "type": "...", "roomId": "K7QM"|null, "seq": 12, "ts": 1766830000123, "payload": { ... } }
    /// · seq: 방 단위 단조 증가(릴레이가 직렬 처리 중에 찍는다). 인증 전 오류는 0.
    /// · ts : 릴레이 서버 시각(Unix epoch ms).
    /// · payload: 종류별 객체. 릴레이는 전달·로그 대상 종류의 payload를 해석하지 않고 그대로 통과시킨다.
    /// </summary>
    public sealed class RelayEnvelope
    {
        public string Type { get; init; } = "";
        public string? RoomId { get; init; }
        public long Seq { get; init; }
        public long Ts { get; init; }
        public JsonNode? Payload { get; init; }

        public static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = false,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public string ToJson()
        {
            var obj = new JsonObject
            {
                ["type"] = Type,
                ["roomId"] = RoomId is null ? null : JsonValue.Create(RoomId),
                ["seq"] = Seq,
                ["ts"] = Ts,
                ["payload"] = Payload is null ? new JsonObject() : Payload.DeepClone(),
            };
            return obj.ToJsonString(JsonOptions);
        }

        public JsonObject ToJsonObject()
        {
            return new JsonObject
            {
                ["type"] = Type,
                ["roomId"] = RoomId is null ? null : JsonValue.Create(RoomId),
                ["seq"] = Seq,
                ["ts"] = Ts,
                ["payload"] = Payload is null ? new JsonObject() : Payload.DeepClone(),
            };
        }

        /// <summary>
        /// 클라이언트 프레임 파싱. 루트는 JSON 객체, type은 비어 있지 않은 문자열이어야 한다.
        /// payload가 있으면 JSON 객체여야 한다. seq/ts/roomId는 클라이언트 값이 있으면 읽되 릴레이가 다시 찍는다.
        /// </summary>
        public static bool TryParse(string json, out RelayEnvelope? envelope, out string? error)
        {
            envelope = null;
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "빈 프레임입니다.";
                return false;
            }
            JsonNode? node;
            try
            {
                node = JsonNode.Parse(json);
            }
            catch (JsonException ex)
            {
                error = "JSON 파싱 실패: " + ex.Message;
                return false;
            }
            if (node is not JsonObject obj)
            {
                error = "루트는 JSON 객체여야 합니다.";
                return false;
            }
            string? type = null;
            if (obj.TryGetPropertyValue("type", out var typeNode) && typeNode is JsonValue tv && tv.TryGetValue<string>(out var t))
                type = t;
            if (string.IsNullOrWhiteSpace(type))
            {
                error = "type 문자열이 필요합니다.";
                return false;
            }
            string? roomId = null;
            if (obj.TryGetPropertyValue("roomId", out var roomNode) && roomNode != null)
            {
                if (roomNode is JsonValue rv && rv.TryGetValue<string>(out var rs)) roomId = rs;
                else
                {
                    error = "roomId는 문자열 또는 null이어야 합니다.";
                    return false;
                }
            }
            JsonNode? payload = null;
            if (obj.TryGetPropertyValue("payload", out var payloadNode))
            {
                if (payloadNode == null) payload = new JsonObject();
                else if (payloadNode is JsonObject) payload = payloadNode.DeepClone();
                else
                {
                    error = "payload는 JSON 객체여야 합니다.";
                    return false;
                }
            }
            else
            {
                payload = new JsonObject();
            }
            envelope = new RelayEnvelope
            {
                Type = type!,
                RoomId = roomId,
                Seq = 0,
                Ts = 0,
                Payload = payload,
            };
            return true;
        }
    }
}
