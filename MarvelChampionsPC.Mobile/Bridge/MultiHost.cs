using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace MarvelChampionsPC.Mobile.Bridge
{
    /// <summary>
    /// 멀티 호스트 전송 통로. 릴레이 봉투의 type/payload 만 넘긴다.
    /// 모바일에서는 JS(multi-lobby.js)가 실제 WebSocket 을 들고 있어
    /// <see cref="JsMultiTransport"/> 가 화면으로 되돌려 보내고, 헤드리스 테스트에서는
    /// 릴레이 코어(RelayServer)에 직접 붙는 인메모리 구현을 쓴다.
    /// </summary>
    public interface IMultiTransport
    {
        void Send(string type, JsonObject payload);
    }

    /// <summary>호스트 화면 JS 를 경유해 릴레이로 보내는 전송.</summary>
    public sealed class JsMultiTransport : IMultiTransport
    {
        private readonly IWebPresenter _web;
        public JsMultiTransport(IWebPresenter web) { _web = web; }

        public void Send(string type, JsonObject payload)
        {
            JsonObject o = new JsonObject();
            o["t"] = "multi";
            o["kind"] = "send";
            o["type"] = type ?? "";
            o["payload"] = payload != null ? payload.DeepClone() : new JsonObject();
            _web.Post(o.ToJsonString());
        }
    }

    /// <summary>
    /// 멀티 호스트 세션 상태(좌석 0 = 호스트, 좌석 1 = 게스트).
    /// 엔진 입력 분기(선택 창 주인)와 게스트 스냅샷 방송이 이 상태를 본다.
    /// </summary>
    public sealed class MultiHostState
    {
        public IMultiTransport Transport;
        public const int HostSeat = 0;
        public const int GuestSeat = 1;
        public bool PeerOnline = true;
        public int StateVersion;
        public string LastGuestSnapshot = "";
        public string RoomId = "";
        // 대납(M-7)·재시작(M-14) 상태 — 스냅샷 help/restartRequest 블록의 진실.
        public string HelpPhase = "idle";
        public int HelpRequester = -1;
        public int HelpHelper = -1;
        public string HelpTitle = "";
        public int HelpNeed;
        public int HelpPaid;
        public int HelpSeq;
        // W-3 — 지원 후보·결과(스냅샷 help.options/available/result/picked 의 진실).
        public List<SnapshotHelpOption> HelpOptions = new List<SnapshotHelpOption>();
        public bool HelpAvailable = true;
        public string HelpResult = "";
        public List<int> HelpPicked = new List<int>();
        public string RestartState = "none";
        public int RestartFrom = -1;
        public int RestartSeq;

        public bool Active { get { return Transport != null; } }

        public void SendSnapshot(JsonObject state)
        {
            if (Transport == null || state == null) return;
            JsonObject p = new JsonObject();
            p["kind"] = "state";
            p["state"] = state.DeepClone();
            Transport.Send("snapshot", p);
        }

        public void SendPrompt(JsonObject prompt)
        {
            if (Transport == null || prompt == null) return;
            Transport.Send("prompt", (JsonObject)prompt.DeepClone());
        }

        public void SendFrame(string type, JsonObject payload)
        {
            if (Transport == null) return;
            Transport.Send(type, payload != null ? (JsonObject)payload.DeepClone() : new JsonObject());
        }

        public void SendAck(string actionId, bool ok, string reason)
        {
            if (Transport == null) return;
            JsonObject p = new JsonObject();
            p["kind"] = "action_ack";
            p["actionId"] = actionId ?? "";
            p["ok"] = ok;
            if (!string.IsNullOrEmpty(reason)) p["reason"] = reason;
            Transport.Send("action", p);
        }
    }
}
