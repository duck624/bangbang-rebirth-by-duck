using System.Buffers;
using System.Globalization;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Threading.Channels;
using BangBang.Application;
using BangBang.Contracts;

namespace BangBang.Server;

public static class NativeGameSocket
{
    public static async Task Handle(HttpContext context, NativeRooms rooms, RuntimeMetrics metrics, RateLimitOptions rateLimits, ILoggerFactory logging)
    {
        if (!context.WebSockets.IsWebSocketRequest || context.Request.Query["role"] != "GATE") { context.Response.StatusCode = 400; return; }
        string? username = context.User.Identity?.Name;
        string? rawSessionVer = context.User.FindFirstValue("session_ver");
        if (string.IsNullOrEmpty(username) || !long.TryParse(rawSessionVer, CultureInfo.InvariantCulture, out long sessionVer))
        {
            context.Response.StatusCode = 401;
            return;
        }
        // Cookie auth replaces captured AUTH tokens. Binary GATE framing/payloads remain native.
        NativePeer peer;
        try
        {
            peer = rooms.Connect(username, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), sessionVer);
        }
        catch (UnauthorizedAccessException)
        {
            context.Response.StatusCode = 401;
            return;
        }
        metrics.OnSocketConnect();
        try
        {
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            await socket.SendAsync(new byte[] { 0, 0 }, WebSocketMessageType.Binary, true, stop.Token);
            var send = Send(socket, peer.Output.Reader, metrics, stop.Token);
            var receive = Receive(socket, rooms, peer, metrics, rateLimits.GateFramesPerSecond, stop.Token);
            Exception? failure = null;
            try
            {
                var ended = await Task.WhenAny(send, receive);
                // Remove presence and finish the producer before draining/closing its socket.
                rooms.Disconnect(peer, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                try { await ended; }
                catch (Exception e) when (ExpectedEnd(e)) { failure = e; }
                // A WebSocket allows one sender. Never overlap CloseOutput with the send pump.
                if (!send.IsCompleted)
                    try { await send.WaitAsync(TimeSpan.FromSeconds(3)); }
                    catch (Exception e) when (ExpectedEnd(e)) { failure ??= e; }
                if (failure is not null && !context.RequestAborted.IsCancellationRequested)
                    logging.CreateLogger("NativeGameSocket").LogWarning(failure,
                        "Native GATE ended ({Direction}); pending bytes {PendingBytes}; socket {SocketState}.",
                        ReferenceEquals(ended, send) ? "send" : "receive", peer.Output.PendingBytes, socket.State);
                if (send.IsCompleted && socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                {
                    using var close = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    var status = failure switch
                    {
                        InvalidDataException => WebSocketCloseStatus.InvalidPayloadData,
                        UnauthorizedAccessException => WebSocketCloseStatus.PolicyViolation,
                        IOException or TimeoutException => WebSocketCloseStatus.EndpointUnavailable,
                        _ => WebSocketCloseStatus.NormalClosure
                    };
                    try
                    {
                        // Cancelling a pending ReceiveAsync aborts ManagedWebSocket. Send the
                        // close frame FIRST and give the peer a bounded opportunity to reply.
                        await socket.CloseOutputAsync(status, failure is null ? "Session ended" : "Reconnect required", close.Token);
                        if (!receive.IsCompleted) await receive.WaitAsync(close.Token);
                    }
                    catch (Exception e) when (ExpectedEnd(e)) { }
                }
            }
            finally
            {
                await stop.CancelAsync();
                try { await Task.WhenAll(send, receive); }
                catch (Exception e) when (ExpectedEnd(e)) { }
            }
        }
        finally
        {
            rooms.Disconnect(peer, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            metrics.OnSocketDisconnect();
        }
    }
    private static bool ExpectedEnd(Exception e) => e is OperationCanceledException or WebSocketException
        or InvalidDataException or IOException or ChannelClosedException or TimeoutException or UnauthorizedAccessException;
    private static async Task Send(WebSocket socket, ChannelReader<SixcubeFrame> output, RuntimeMetrics metrics, CancellationToken ct)
    {
        // Flush available native frames together, with no batching timer or packet loss.
        // The source client consumes a byte stream; WebSocket message boundaries are not native frame boundaries.
        const int batchBytes = 32 * 1024;
        var buffer = new ArrayBufferWriter<byte>(batchBytes);
        byte[]? carry = null;
        while (carry is not null || await output.WaitToReadAsync(ct))
        {
            buffer.Clear();
            if (carry is not null) { buffer.Write(carry); carry = null; }
            else if (output.TryRead(out var first)) buffer.Write(SixcubeDecoder.Encode(first.MessageId, first.Payload));
            else continue;
            while (output.TryRead(out var packet))
            {
                var encoded = SixcubeDecoder.Encode(packet.MessageId, packet.Payload);
                if (buffer.WrittenCount + encoded.Length > batchBytes) { carry = encoded; break; }
                buffer.Write(encoded);
            }
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(3));
            try { await socket.SendAsync(buffer.WrittenMemory, WebSocketMessageType.Binary, true, deadline.Token); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                metrics.OnSocketSendTimeout();
                throw new TimeoutException("Native GATE send exceeded its deadline.");
            }
        }
    }
    private static async Task Receive(WebSocket socket, NativeRooms rooms, NativePeer peer, RuntimeMetrics metrics, int maxFramesPerSecond, CancellationToken ct)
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
                if (++frames > maxFramesPerSecond)
                {
                    metrics.OnSocketRateExceeded();
                    throw new InvalidDataException("Native input rate exceeded.");
                }
                rooms.Handle(peer, frame, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            }
        }
    }
}
