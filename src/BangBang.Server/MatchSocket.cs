using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;

namespace BangBang.Server;

public static class MatchSocket
{
    private static readonly ConcurrentDictionary<string, byte> Connections = new(StringComparer.Ordinal);
    public static async Task Handle(HttpContext context, string id, RoomRegistry rooms)
    {
        if (!context.WebSockets.IsWebSocketRequest) { context.Response.StatusCode = 400; return; }
        string user = context.User.Identity!.Name!;
        var match = rooms.Match(id, user);
        if (!Connections.TryAdd(user, 0)) { context.Response.StatusCode = 409; return; }
        try
        {
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            var subscription = match.Subscribe();
            try
            {
                var send = Send(socket, match, rooms, id, user, subscription.Reader, stop.Token);
                var receive = Receive(socket, match, user, stop.Token);
                await Task.WhenAny(send, receive);
                await stop.CancelAsync();
                try { await Task.WhenAll(send, receive); }
                catch (OperationCanceledException) { }
                catch (WebSocketException) { }
                if (socket.State == WebSocketState.Open)
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Session ended", CancellationToken.None);
            }
            finally { match.Unsubscribe(subscription.Id); }
        }
        finally { Connections.TryRemove(user, out _); }
    }
    private static async Task Send(WebSocket socket, MatchSession match, RoomRegistry rooms, string id, string user,
        System.Threading.Channels.ChannelReader<MatchView> reader, CancellationToken ct)
    {
        await foreach (var snapshot in reader.ReadAllAsync(ct))
        {
            try { if (!ReferenceEquals(rooms.Match(id, user), match)) return; }
            catch (KeyNotFoundException) { return; }
            catch (UnauthorizedAccessException) { return; }
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(snapshot, JsonSerializerOptions.Web);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(3));
            await socket.SendAsync(bytes, WebSocketMessageType.Text, true, deadline.Token);
            if (snapshot.Phase == "finished") return;
        }
    }
    private static async Task Receive(WebSocket socket, MatchSession match, string user, CancellationToken ct)
    {
        byte[] buffer = new byte[2048];
        long windowStart = System.Diagnostics.Stopwatch.GetTimestamp(); int received = 0;
        while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            if (System.Diagnostics.Stopwatch.GetElapsedTime(windowStart) >= TimeSpan.FromSeconds(1))
            { windowStart = System.Diagnostics.Stopwatch.GetTimestamp(); received = 0; }
            if (++received > 100) { await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, "Input rate exceeded", ct); return; }
            int size = 0; ValueWebSocketReceiveResult result;
            do
            {
                if (size == buffer.Length) { await socket.CloseOutputAsync(WebSocketCloseStatus.MessageTooBig, "Input too large", ct); return; }
                result = await socket.ReceiveAsync(buffer.AsMemory(size), ct);
                if (result.MessageType == WebSocketMessageType.Close) return;
                if (result.MessageType != WebSocketMessageType.Text) { await socket.CloseOutputAsync(WebSocketCloseStatus.InvalidMessageType, "Expected JSON input", ct); return; }
                size += result.Count;
            } while (!result.EndOfMessage);
            InputMessage? message;
            try { message = JsonSerializer.Deserialize<InputMessage>(buffer.AsSpan(0, size), JsonSerializerOptions.Web); }
            catch (JsonException) { await socket.CloseOutputAsync(WebSocketCloseStatus.InvalidPayloadData, "Invalid input", ct); return; }
            if (message is null || message.Sequence < 0 || !float.IsFinite(message.MoveX) || !float.IsFinite(message.MoveY) ||
                !float.IsFinite(message.AimX) || !float.IsFinite(message.AimY) || Math.Abs(message.AimX) > 100_000 || Math.Abs(message.AimY) > 100_000)
            { await socket.CloseOutputAsync(WebSocketCloseStatus.InvalidPayloadData, "Invalid input", ct); return; }
            if (!match.Enqueue(user, message)) { await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, "Input limit reached", ct); return; }
        }
    }
}
