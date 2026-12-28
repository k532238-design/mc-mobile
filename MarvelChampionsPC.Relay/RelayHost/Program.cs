#nullable enable
using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using MarvelChampionsPC.Relay;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace MarvelChampionsPC.Relay.Host
{
    /// <summary>
    /// 2단계 릴레이 WebSocketHost 어댑터 (ASP.NET Core Kestrel 최소 API, 엔진 참조 0개).
    ///   GET    /health            → 상태
    ///   POST   /room              → 방 생성(REST 보조; 응답은 created와 같은 payload)
    ///   DELETE /room/{code}       → 방 삭제(X-Seat-Token: 호스트 토큰)
    ///   GET    /ws                → WebSocket. 첫 프레임은 create 또는 join (토큰은 쿼리·헤더가 아니라 첫 프레임 본문)
    /// 시간 만료는 1초 주기 TickAsync가 RelayServer에 맡긴다(Durable Object alarm에 대응).
    /// </summary>
    public static class RelayHostProgram
    {
        public const int MaxFrameBytes = 4 * 1024 * 1024; // 스냅샷 전체본 수용 (4MB)

        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Logging.ClearProviders();
            builder.Logging.AddSimpleConsole(o => { o.SingleLine = true; });
            builder.Logging.SetMinimumLevel(LogLevel.Warning);
            var url = Environment.GetEnvironmentVariable("RELAY_URL");
            if (string.IsNullOrWhiteSpace(url)) url = "http://127.0.0.1:5088";
            builder.WebHost.UseUrls(url);

            var app = builder.Build();
            var config = RelayConfig.FromEnvironment();
            var server = new RelayServer(config);

            app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });

            using var stopping = new CancellationTokenSource();
            app.Lifetime.ApplicationStopping.Register(() => { try { stopping.Cancel(); } catch { } });

            // 1초 주기 만료 정리 (인증 제한·TTL·호스트 그레이스·유휴 close)
            _ = Task.Run(async () =>
            {
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
                try
                {
                    while (await timer.WaitForNextTickAsync(stopping.Token))
                    {
                        try { await server.TickAsync(); }
                        catch (Exception ex) { Console.Error.WriteLine("[relay] tick error: " + ex.Message); }
                    }
                }
                catch (OperationCanceledException) { }
            });

            app.MapGet("/health", (HttpContext ctx) =>
            {
                var o = new JsonObject
                {
                    ["status"] = "ok",
                    ["rooms"] = server.RoomCount,
                    ["connections"] = server.ConnectionCount,
                    ["time"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    ["timers"] = config.BuildTimersJson(),
                };
                return Json(ctx, o, 200);
            });

            app.MapPost("/room", async (HttpContext ctx) =>
            {
                string body;
                using (var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8))
                    body = await reader.ReadToEndAsync();
                JsonNode? node;
                try { node = string.IsNullOrWhiteSpace(body) ? new JsonObject() : JsonNode.Parse(body); }
                catch (JsonException)
                {
                    return Json(ctx, ErrorJson(RelayErrorCodes.BadMessage, "JSON 본문을 해석할 수 없습니다."), 400);
                }
                if (node is not JsonObject p)
                    return Json(ctx, ErrorJson(RelayErrorCodes.BadMessage, "본문은 JSON 객체여야 합니다."), 400);

                string? version = null;
                if (p.TryGetPropertyValue("version", out var vn) && vn is JsonValue vv && vv.TryGetValue<string>(out var vs)) version = vs;
                int? protocol = null;
                if (p.TryGetPropertyValue("protocol", out var pn) && pn != null)
                {
                    if (pn is JsonValue pv && pv.TryGetValue<int>(out var pi)) protocol = pi;
                    else return Json(ctx, ErrorJson(RelayErrorCodes.BadMessage, "protocol은 정수여야 합니다."), 400);
                }
                JsonNode? seed = p.TryGetPropertyValue("seed", out var sn) ? sn?.DeepClone() : null;

                var outcome = server.CreateRoomFromRest(version, protocol, seed);
                if (!outcome.Ok || outcome.Payload == null)
                    return Json(ctx, ErrorJson(outcome.ErrorCode ?? RelayErrorCodes.BadMessage, outcome.ErrorMessage ?? "방을 만들지 못했습니다."), 400);
                return Json(ctx, outcome.Payload, 201);
            });

            app.MapDelete("/room/{code}", async (HttpContext ctx) =>
            {
                var code = ctx.Request.RouteValues["code"]?.ToString() ?? "";
                string? token = ctx.Request.Headers["X-Seat-Token"].Count > 0 ? ctx.Request.Headers["X-Seat-Token"].ToString() : null;
                var status = await server.DeleteRoomAsync(code, token);
                return status switch
                {
                    DeleteRoomStatus.Deleted => Results.Text("", "application/json", Encoding.UTF8, 204),
                    DeleteRoomStatus.Forbidden => Json(ctx, ErrorJson(RelayErrorCodes.InvalidToken, "호스트 좌석 토큰이 필요합니다."), 403),
                    _ => Json(ctx, ErrorJson(RelayErrorCodes.RoomNotFound, "해당 방 코드를 찾을 수 없습니다."), 404),
                };
            });

            app.Map("/ws", async (HttpContext ctx) =>
            {
                if (!ctx.WebSockets.IsWebSocketRequest)
                {
                    ctx.Response.StatusCode = 400;
                    await ctx.Response.WriteAsync("WebSocket upgrade required");
                    return;
                }
                using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
                var sink = new WebSocketSink(ws);
                var conn = server.RegisterConnection(sink);
                sink.Start();
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted, sink.AbortToken);
                var buffer = new byte[64 * 1024];
                using var ms = new MemoryStream();
                try
                {
                    while (ws.State == WebSocketState.Open && !linked.IsCancellationRequested)
                    {
                        WebSocketReceiveResult result;
                        try
                        {
                            result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), linked.Token);
                        }
                        catch (OperationCanceledException) { break; }
                        catch (WebSocketException) { break; }

                        if (result.MessageType == WebSocketMessageType.Close) break;
                        if (result.MessageType != WebSocketMessageType.Text) continue;

                        ms.Write(buffer, 0, result.Count);
                        if (ms.Length > MaxFrameBytes)
                        {
                            await sink.CloseAsync(1009, "MESSAGE_TOO_BIG");
                            break;
                        }
                        if (!result.EndOfMessage) continue;

                        var text = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
                        ms.SetLength(0);
                        try
                        {
                            await server.HandleTextAsync(conn.Id, text);
                        }
                        catch (Exception ex)
                        {
                            Console.Error.WriteLine("[relay] handle error: " + ex.Message);
                        }
                    }
                }
                finally
                {
                    sink.Complete();
                    try { await sink.WaitWriterAsync(); } catch { }
                    await server.UnregisterConnectionAsync(conn.Id);
                    await DrainCloseAsync(ws);
                }
            });

            await app.RunAsync();
        }

        private static IResult Json(HttpContext ctx, JsonObject body, int status)
        {
            return Results.Text(body.ToJsonString(RelayEnvelope.JsonOptions), "application/json; charset=utf-8", Encoding.UTF8, status);
        }

        private static JsonObject ErrorJson(string code, string message)
        {
            return new JsonObject { ["error"] = new JsonObject { ["code"] = code, ["message"] = message } };
        }

        private static async Task DrainCloseAsync(WebSocket ws)
        {
            try
            {
                if (ws.State == WebSocketState.CloseReceived)
                {
                    await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
                }
                else if (ws.State == WebSocketState.CloseSent)
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    var buf = new byte[256];
                    try { await ws.ReceiveAsync(new ArraySegment<byte>(buf), cts.Token); } catch { }
                }
            }
            catch { }
        }
    }

    /// <summary>WebSocket당 단일 쓰기 루프 — SendAsync/CloseAsync 호출 순서를 그대로 보존한다.</summary>
    internal sealed class WebSocketSink : IRelaySink
    {
        private readonly WebSocket _ws;
        private readonly Channel<Outbound> _channel = Channel.CreateUnbounded<Outbound>(
            new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
        private readonly CancellationTokenSource _abort = new();
        private Task _writer = Task.CompletedTask;

        public WebSocketSink(WebSocket ws) { _ws = ws; }
        public CancellationToken AbortToken => _abort.Token;

        public void Start() { _writer = Task.Run(WriteLoopAsync); }

        public ValueTask SendAsync(RelayEnvelope envelope)
        {
            _channel.Writer.TryWrite(Outbound.Frame(envelope.ToJson()));
            return ValueTask.CompletedTask;
        }

        public ValueTask CloseAsync(int closeCode, string reason)
        {
            _channel.Writer.TryWrite(Outbound.Close(closeCode, reason));
            _channel.Writer.TryComplete();
            return ValueTask.CompletedTask;
        }

        public void Complete() { _channel.Writer.TryComplete(); }

        public Task WaitWriterAsync() => _writer;

        private async Task WriteLoopAsync()
        {
            try
            {
                await foreach (var item in _channel.Reader.ReadAllAsync())
                {
                    if (item.IsClose)
                    {
                        try
                        {
                            if (_ws.State == WebSocketState.Open || _ws.State == WebSocketState.CloseReceived)
                                await _ws.CloseOutputAsync((WebSocketCloseStatus)item.Code, item.Reason, CancellationToken.None);
                        }
                        catch { }
                        try { _abort.Cancel(); } catch { }
                        return;
                    }
                    var bytes = Encoding.UTF8.GetBytes(item.Text ?? "");
                    await _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
                }
            }
            catch
            {
                try { _abort.Cancel(); } catch { }
            }
        }

        private readonly struct Outbound
        {
            private Outbound(string? text, bool isClose, int code, string reason)
            {
                Text = text; IsClose = isClose; Code = code; Reason = reason;
            }

            public string? Text { get; }
            public bool IsClose { get; }
            public int Code { get; }
            public string Reason { get; }

            public static Outbound Frame(string text) => new(text, false, 0, "");
            public static Outbound Close(int code, string reason) => new(null, true, code, reason ?? "");
        }
    }
}
