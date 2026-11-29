using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;

static class NativeRoomChecks
{
    public static void Domain(Action<bool, string> check)
    {
        var room = new MatchRoom(123456, "Phòng kiểm thử", 19, 3, 2, 1);
        RoomPlayer P(long id, bool bot = false) => new(id, "Người " + id, 0, new() { TankId = 10000064, ExternalId = 463 }, id, bot);
        room.Add(P(1), 1); room.Add(P(2), 2); room.Ready(2, true); room.Begin(1, 1000);
        check(room.Phase == "selecting" && room.SelectionDeadline == 61000, "native selection deadline and all-ready barrier");
        bool denied = false; try { room.Add(P(3)); } catch (InvalidOperationException) { denied = true; }
        check(denied, "join cannot cross selection barrier");
        room.Lock(1); room.Lock(2); room.Start(2000); room.End();
        check(room.Phase == "waiting" && room.Locked.Count == 0 && room.Seat(1).Ready && !room.Seat(2).Ready, "native room can start again after battle teardown");
        room.Remove(1); check(room.Owner == 2 && room.Seat(2).Ready, "native room transfers host to remaining player");
        for (long i = 10; i < 15; i++) room.Add(P(i, true), 1);
        check(room.JoinSlot(1) == 4, "human replaces last bot seat exactly like Python");
        room.Add(P(3), 1); check(room.Seats[4]!.Player.AccountId == 3 && room.Occupied.Count() == 6, "bot replacement does not exceed ten seats");
        bool stale = false; try { room.Move(2, 3, 2, room.Revision - 1); } catch (InvalidOperationException) { stale = true; }
        check(stale, "stale room revision cannot move another player");
        var wire = NativeRoomWire.Enter(room); var reader = new NativeReader(wire.Payload);
        check(wire.MessageId == 1700 && reader.Id() == 123456 && reader.U32() == 2, "native room header has authoritative room and owner");
    }
    public static async Task Http(string url, Action<bool, string> check)
    {
        var cookies = new CookieContainer();
        using var handler = new HttpClientHandler { CookieContainer = cookies };
        using var http = new HttpClient(handler) { BaseAddress = new(url) };
        string user = "room_" + Guid.NewGuid().ToString("N")[..12];
        var credentials = new { username = user, password = "Native-room-test-534" };
        (await http.PostAsJsonAsync("/api/auth/register", credentials)).EnsureSuccessStatusCode();
        (await http.PostAsJsonAsync("/api/auth/login", credentials)).EnsureSuccessStatusCode();
        using var socket = new ClientWebSocket(); socket.Options.Cookies = cookies;
        socket.Options.SetRequestHeader("Origin", url);
        await socket.ConnectAsync(new Uri(url.Replace("http", "ws", StringComparison.Ordinal) + "/html5/ws?role=GATE"), default);
        var decoder = new SixcubeDecoder(); var inbox = new List<SixcubeFrame>();
        async Task<SixcubeFrame> Receive(ushort id)
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(8)); byte[] buffer = new byte[65535];
            while (true)
            {
                int index = inbox.FindIndex(f => f.MessageId == id);
                if (index >= 0) { var found = inbox[index]; inbox.RemoveAt(index); return found; }
                var message = await socket.ReceiveAsync(buffer.AsMemory(), deadline.Token);
                if (message.MessageType != WebSocketMessageType.Binary) throw new Exception("Native socket closed while waiting for S" + id);
                inbox.AddRange(decoder.Push(buffer.AsSpan(0, message.Count)));
            }
        }
        async Task Send(ushort id, NativeWriter writer) => await socket.SendAsync(SixcubeDecoder.Encode(id, writer.Bytes()), WebSocketMessageType.Binary, true, default);
        using (var r = new NativeWriter())
        {
            r.String(JsonSerializer.Serialize(new { v = 1, action = "status", request_id = "initial" })); await Send(60006, r);
            var reply = new NativeReader((await Receive(60007)).Payload); using var doc = JsonDocument.Parse(reply.String(60000));
            check(doc.RootElement.GetProperty("room").ValueKind == JsonValueKind.Null, "native room socket authenticates own cookie without captured AUTH");
        }
        // The public transport must reject PvE before creating membership or consuming room quota.
        using (var w = new NativeWriter()) await Send(600, w.U8(4).U8(1).U32(201).U32(0).String("PvE pending").U32(0));
        var pveRejected = new NativeReader((await Receive(1501)).Payload);
        check(pveRejected.U32() == 600 && pveRejected.I32() == 3997,
            "public C600 rejects PvE room before allocation; ordinary PvP can still be created next");
        // A fresh isolated profile defaults to 1v1 vs 1 bot (community rule: solo = 1v1). This creates real seats only.
        using (var w = new NativeWriter()) { await Send(600, w.U8(1).U8(1).U32(101).U32(0).String("Phòng kiểm thử").U32(0)); }
        var enter = new NativeReader((await Receive(1700)).Payload); int roomId = enter.Id(); uint owner = enter.U32();
        check(roomId is >= 100000 and <= 999999 && owner > 0, "native create emits real six-digit shared room");
        using (var w = new NativeWriter()) await Send(610, w.U8(2));
        var selection = new NativeReader((await Receive(1721)).Payload);
        check(selection.Id() == roomId && selection.Id() == 19 && selection.U8() == 2 && selection.U16() == 2,
            "native prebattle preserves configured map and solo 1v1 two-member roster");
        using (var w = new NativeWriter()) await Send(215, w.U32(roomId).U32(10000064).U32(0).U8(2));
        var selected = new NativeReader((await Receive(1727)).Payload);
        check(selected.U32() == owner && selected.Id() == 10000064, "native match selection confirms owned Ichigo without changing garage primary");
        using (var w = new NativeWriter()) await Send(614, w.U32(roomId));
        var rejection = new NativeReader((await Receive(1501)).Payload);
        check(rejection.U32() == 614 && rejection.I32() == 3997, "unported battle cannot masquerade as a working original match");
        using (var w = new NativeWriter()) await Send(509, w.U32(roomId));
        await Receive(1017);
        using (var w = new NativeWriter()) await Send(600, w.U8(1).U8(1).U32(101).U32(0).String("Trận kế tiếp").U32(0));
        var next = new NativeReader((await Receive(1700)).Payload);
        check(next.Id() != roomId, "leave selection and create next room without restarting game");
        using (var w = new NativeWriter()) await Send(602, w.U8(1).U32(0));
        await Receive(1017);
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Test complete", default);
    }
}
