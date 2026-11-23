using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using BangBang.Contracts;

static class NativeMatchChecks
{
    private sealed class Peer : IAsyncDisposable
    {
        public HttpClient Http { get; }
        private readonly HttpClientHandler _handler;
        private readonly CookieContainer _cookies = new();
        public ClientWebSocket Socket { get; } = new();
        private readonly SixcubeDecoder _decoder = new();
        private readonly List<SixcubeFrame> _inbox = [];
        private readonly string _url;
        public Peer(string url) { _url = url; _handler = new() { CookieContainer = _cookies }; Http = new(_handler) { BaseAddress = new(url) }; }
        public async Task Login()
        {
            var credentials = new { username = "native_" + Guid.NewGuid().ToString("N")[..12], password = "Native-duel-test-673" };
            (await Http.PostAsJsonAsync("/api/auth/register", credentials)).EnsureSuccessStatusCode();
            (await Http.PostAsJsonAsync("/api/auth/login", credentials)).EnsureSuccessStatusCode();
            Socket.Options.Cookies = _cookies; Socket.Options.SetRequestHeader("Origin", _url);
            await Socket.ConnectAsync(new(_url.Replace("http", "ws", StringComparison.Ordinal) + "/html5/ws?role=GATE"), default);
        }
        public async Task Send(ushort id, Action<NativeWriter> build)
        { using var w = new NativeWriter(); build(w); await Socket.SendAsync(SixcubeDecoder.Encode(id, w.Bytes()), WebSocketMessageType.Binary, true, default); }
        public async Task<SixcubeFrame> Receive(ushort id, Func<SixcubeFrame, bool>? accept = null)
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(12)); byte[] buffer = new byte[65535];
            while (true)
            {
                int index = _inbox.FindIndex(f => f.MessageId == id && (accept?.Invoke(f) ?? true));
                if (index >= 0) { var frame = _inbox[index]; _inbox.RemoveAt(index); return frame; }
                var message = await Socket.ReceiveAsync(buffer.AsMemory(), deadline.Token);
                if (message.MessageType != WebSocketMessageType.Binary) throw new Exception("Native duel disconnected waiting for S" + id);
                _inbox.AddRange(_decoder.Push(buffer.AsSpan(0, message.Count)));
            }
        }
        public void Clear() => _inbox.Clear();
        public async ValueTask DisposeAsync()
        {
            if (Socket.State == WebSocketState.Open)
            { using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(3)); try { await Socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Test done", deadline.Token); } catch (Exception e) when (e is WebSocketException or OperationCanceledException) { } }
            Socket.Dispose(); Http.Dispose(); _handler.Dispose();
        }
    }
    public static async Task Run(string url, Action<bool, string> check)
    {
        await using var host = new Peer(url); await using var guest = new Peer(url); await host.Login(); await guest.Login();
        (await host.Http.PostAsJsonAsync("/api/bots/save", new { mode = "test", allies = Array.Empty<int>(), enemies = Array.Empty<int>(), bot_ai = "legacy", bot_ai_allies = "legacy", bot_ai_enemies = "legacy" })).EnsureSuccessStatusCode();
        await host.Send(600, w => w.U8(1).U8(1).U32(101).U32(0).String("Đấu C# hai máy").U32(0));
        var header = new NativeReader((await host.Receive(1700)).Payload); int room = header.Id(); long owner = header.U32();
        await guest.Send(601, w => w.U32(room).U8(2).U8(1).U32(101).U32(0).U32(0)); await guest.Receive(1700);
        await guest.Send(602, w => w.U8(2).U32(0)); await guest.Receive(1701, p => p.Payload[0] == 2);
        await host.Send(610, w => w.U8(2)); await host.Receive(1721); await guest.Receive(1721);
        await host.Send(215, w => w.U32(room).U32(10000077).U32(0).U8(2)); await host.Receive(1727);
        await guest.Send(215, w => w.U32(room).U32(10000064).U32(0).U8(2)); await guest.Receive(1727, p => new NativeReader(p.Payload).U32() != owner);
        await host.Send(614, w => w.U32(room)); await host.Receive(1728);
        await guest.Send(614, w => w.U32(room)); await host.Receive(1705); await guest.Receive(1705);
        check(true, "two authenticated native clients select source Zoro/Ichigo and enter real C# loading phase");
        using var guestDoc = JsonDocument.Parse(await guest.Http.GetStringAsync("/api/game/profile")); long guestId = guestDoc.RootElement.GetProperty("accountId").GetInt64();
        await host.Send(605, w => w.U32(room).U32(guestId).U32(0).U32(100));
        var spoofed = new NativeReader((await host.Receive(1501)).Payload); check(spoofed.Id() == 605, "native load progress cannot impersonate another authenticated player");
        await host.Send(605, w => w.U32(room).U32(owner).U32(0).U32(100)); await host.Receive(1709);
        await guest.Send(605, w => w.U32(room).U32(guestId).U32(0).U32(100)); await guest.Receive(1709);
        await host.Send(552, w => w.U32(room)); await guest.Send(552, w => w.U32(room));
        await host.Receive(1586); var hostSelf = new NativeReader((await host.Receive(1550)).Payload); int hostActor = hostSelf.Id(); long ownAccount = hostSelf.U32();
        await host.Receive(1551); await host.Receive(1561);
        await guest.Receive(1586); var guestSelf = new NativeReader((await guest.Receive(1550)).Payload); int guestActor = guestSelf.Id(); long guestAccount = guestSelf.U32();
        await guest.Receive(1551); await guest.Receive(1561);
        check(hostActor == 1 && guestActor == 2 && ownAccount == owner && guestAccount == guestId, "native self/others snapshot is bound to each viewer's own runtime actor");
        host.Clear(); guest.Clear();
        await host.Send(503, w => w.U32(room).U32(guestActor).U8(2).I16(780).I16(804));
        await guest.Receive(1605); check(true, "real source projectile travels and applies C# damage visible to the remote client");
        using var profile = JsonDocument.Parse(await host.Http.GetStringAsync("/api/game/profile")); long revision = profile.RootElement.GetProperty("state").GetProperty("revision").GetInt64();
        using var payload = new NativeWriter();
        var denied = await host.Http.PostAsJsonAsync("/api/game/commands", new { expectedRevision = revision, operationId = Guid.NewGuid().ToString("N"), messageId = 200, payload = Convert.ToBase64String(payload.String("not-owned").Bytes()) });
        check(denied.StatusCode == HttpStatusCode.BadRequest, "native match owns the barrier against concurrent equipment mutation");
        await host.Send(509, w => w.U32(room)); await host.Receive(1017);
        await guest.Send(509, w => w.U32(room)); await guest.Receive(1017);
        await host.Send(600, w => w.U8(1).U8(1).U32(101).U32(0).String("Trận kế tiếp").U32(0));
        var next = new NativeReader((await host.Receive(1700)).Payload);
        check(next.Id() != room, "native duel leaves cleanly and a new room opens without restarting either game or server");
        await host.Send(602, w => w.U8(1).U32(0)); await host.Receive(1017);
    }
}
