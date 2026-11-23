using System.Net.WebSockets;
using System.Threading.Channels;
using BangBang.Application;
using BangBang.Contracts;

namespace BangBang.Server;

public static class NativeGameSocket
{
    public static async Task Handle(HttpContext context, NativeRooms rooms, ILoggerFactory logging)
    {
        if (!context.WebSockets.IsWebSocketRequest || context.Request.Query["role"] != "GATE") { context.Response.StatusCode = 400; return; }
        // Cookie auth replaces captured AUTH tokens. Binary GATE framing/payloads remain native.
        var peer = rooms.Connect(context.User.Identity!.Name!, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        try
        {
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            await socket.SendAsync(new byte[] { 0, 0 }, WebSocketMessageType.Binary, true, stop.Token);
            var send = Send(socket, peer.Output.Reader, stop.Token);
            var receive = Receive(socket, rooms, peer, stop.Token);
            try { await Task.WhenAny(send, receive); }
            finally
            {
                await stop.CancelAsync();
                try { await Task.WhenAll(send, receive); }
                catch (Exception e) when (e is OperationCanceledException or WebSocketException or InvalidDataException or IOException or ChannelClosedException)
                { logging.CreateLogger("NativeGameSocket").LogDebug("Native room connection ended: {Type}", e.GetType().Name); }
                if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                {
                    using var close = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    try { await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Session ended", close.Token); }
                    catch (Exception e) when (e is WebSocketException or OperationCanceledException) { }
                }
            }
        }
        finally { rooms.Disconnect(peer, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()); }
    }
    private static async Task Send(WebSocket socket, ChannelReader<SixcubeFrame> output, CancellationToken ct)
    {
        await foreach (var packet in output.ReadAllAsync(ct))
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(3));
            await socket.SendAsync(SixcubeDecoder.Encode(packet.MessageId, packet.Payload), WebSocketMessageType.Binary, true, deadline.Token);
        }
    }
    private static async Task Receive(WebSocket socket, NativeRooms rooms, NativePeer peer, CancellationToken ct)
    {
        var decoder = new SixcubeDecoder(); decoder.Push([0, 0]); // Browser consumes server handshake and sends framed commands directly.
        byte[] buffer = new byte[8192]; long window = System.Diagnostics.Stopwatch.GetTimestamp(); int frames = 0;
        while (!ct.IsCancellationRequested && socket.State == WebSocketState.Open)
        {
            var message = await socket.ReceiveAsync(buffer.AsMemory(), ct);
            if (message.MessageType == WebSocketMessageType.Close) return;
            if (message.MessageType != WebSocketMessageType.Binary) throw new InvalidDataException("Expected native binary input.");
            foreach (var frame in decoder.Push(buffer.AsSpan(0, message.Count)))
            {
                if (frame.Payload.Length > 8192) throw new InvalidDataException("Native room input too large.");
                if (System.Diagnostics.Stopwatch.GetElapsedTime(window) >= TimeSpan.FromSeconds(1)) { window = System.Diagnostics.Stopwatch.GetTimestamp(); frames = 0; }
                if (++frames > 100) throw new InvalidDataException("Native input rate exceeded.");
                rooms.Handle(peer, frame, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            }
        }
    }
}
