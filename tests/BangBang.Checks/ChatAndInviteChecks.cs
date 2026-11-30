using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

static class ChatAndInviteChecks
{
    public static void Run(string repoRoot, Action<bool, string> check)
    {
        var catalog = new FileCatalog(Path.Combine(repoRoot, "content", "catalog.json"));
        var tables = new SourceTables(Path.Combine(repoRoot, "content", "templates"));
        tables.Reload();
        var combatData = new SourceCombatData(tables);
        var builds = new FrozenBuildRules(tables, new CrystalRules(tables), new HelperRules(tables));
        var maps = new SourceMaps(Path.Combine(repoRoot, "client", "reference", "battle-maps-source.json"), tables);

        var profiles = new Dictionary<string, PlayerProfileSnapshot>();
        PlayerProfileSnapshot MakeProfile(int idx, string username, string displayName, string roomMode = "bot", int teamSize = 5)
        {
            var st = new PlayerState
            {
                Name = displayName,
                SelectedTankId = 10000077,
                Tanks = [new OwnedTank { Uuid = $"ch-t-{idx}", TankId = 10000077, Level = 6, ExternalId = 463 }],
                BotSetup = new BotSetup
                {
                    Mode = "pk_robo",
                    RoomMode = roomMode,
                    TeamSize = teamSize,
                    Allies = roomMode == "bot" ? Enumerable.Repeat(6, Math.Max(0, teamSize - 1)).ToArray() : [],
                    Enemies = roomMode == "bot" ? Enumerable.Repeat(6, teamSize).ToArray() : []
                }
            };
            st.Bag(10);
            return new(98_000 + idx, username, st);
        }

        profiles["ch_u1"] = MakeProfile(1, "ch_u1", "Anh Hung 1", "bot", 5);
        profiles["ch_u2"] = MakeProfile(2, "ch_u2", "Ban Be 2", "pvp", 1);
        profiles["ch_u3"] = MakeProfile(3, "ch_u3", "", "pvp", 1); // empty display name -> fallback username
        profiles["ch_u4"] = MakeProfile(4, "ch_u4", "Nguoi Choi 4", "pvp", 1);

        var rooms = new NativeRooms(new TestProfiles(profiles), catalog, tables, maps, combatData, builds);

        static List<SixcubeFrame> Drain(NativePeer p)
        {
            var list = new List<SixcubeFrame>();
            while (p.Output.Reader.TryRead(out var f)) list.Add(f);
            return list;
        }
        static JsonElement? LastReply(List<SixcubeFrame> frames, string reqId)
        {
            foreach (var f in frames.Where(x => x.MessageId == NativeChatRules.ChatPushMessageId))
            {
                var doc = JsonDocument.Parse(new NativeReader(f.Payload).String(65535));
                if (doc.RootElement.TryGetProperty("type", out var tp) && tp.GetString() == "reply"
                    && doc.RootElement.TryGetProperty("request_id", out var r) && r.GetString() == reqId)
                    return doc.RootElement.Clone();
            }
            return null;
        }
        static List<JsonElement> ChatPushes(List<SixcubeFrame> frames)
        {
            var res = new List<JsonElement>();
            foreach (var f in frames.Where(x => x.MessageId == NativeChatRules.ChatPushMessageId))
            {
                var doc = JsonDocument.Parse(new NativeReader(f.Payload).String(65535));
                if (doc.RootElement.TryGetProperty("type", out var tp) && tp.GetString() is "history" or "message")
                    res.Add(doc.RootElement.Clone());
            }
            return res;
        }
        void SendExt(NativePeer peer, object payload, long now)
        {
            using var w = new NativeWriter();
            rooms.Handle(peer, new(60006, w.String(JsonSerializer.Serialize(payload)).Bytes()), now);
        }

        long t = 100_000;
        var p1 = rooms.Connect("ch_u1", t);
        var p2 = rooms.Connect("ch_u2", t);
        Drain(p1); Drain(p2);

        // TC-CH-01: Lobby chat realtime + 50-message RAM ring buffer history for late joiner
        SendExt(p1, new { v = 1, action = "chat_send", request_id = "c1", channel = "lobby", text = "  Chào mọi người!  " }, t += 2500);
        var p1Push = ChatPushes(Drain(p1));
        var p2Push = ChatPushes(Drain(p2));
        check(p1Push.Count == 1 && p2Push.Count == 1
            && p2Push[0].GetProperty("message").GetProperty("sender_name").GetString() == "Anh Hung 1"
            && p2Push[0].GetProperty("message").GetProperty("text").GetString() == "Chào mọi người!",
            "TC-CH-01: lobby chat delivered realtime with trimmed text and authoritative sender name");

        // Send 54 more messages to exceed 50 -> verify ring buffer caps strictly at 50
        for (int i = 2; i <= 55; i++)
        {
            SendExt(p1, new { v = 1, action = "chat_send", request_id = $"ring-{i}", channel = "lobby", text = $"Tin {i}" }, t += 2500);
            Drain(p1); Drain(p2);
        }
        var p3 = rooms.Connect("ch_u3", t += 100);
        var p3Hist = ChatPushes(Drain(p3)).FirstOrDefault(x => x.GetProperty("type").GetString() == "history" && x.GetProperty("channel").GetString() == "lobby");
        check(p3Hist.ValueKind == JsonValueKind.Object
            && p3Hist.GetProperty("messages").GetArrayLength() == 50
            && p3Hist.GetProperty("messages")[0].GetProperty("text").GetString() == "Tin 6"
            && p3Hist.GetProperty("messages")[49].GetProperty("text").GetString() == "Tin 55",
            "TC-CH-01: late joiner receives strictly latest 50 lobby messages from RAM ring buffer");

        // BR-CH-01: fallback to username when character name is empty
        SendExt(p3, new { v = 1, action = "chat_send", request_id = "fb1", channel = "lobby", text = "Hello" }, t += 2500);
        var fbPush = ChatPushes(Drain(p2)).FirstOrDefault();
        Drain(p1); Drain(p3);
        check(fbPush.ValueKind == JsonValueKind.Object && fbPush.GetProperty("message").GetProperty("sender_name").GetString() == "ch_u3",
            "BR-CH-01: empty character name falls back to authenticated username");

        // TC-CH-03: Empty (CH-01), >200 chars (CH-02), 200 chars OK, 2s cooldown (CH-03)
        SendExt(p1, new { v = 1, action = "chat_send", request_id = "empty1", channel = "lobby", text = "   \t\r\n  " }, t += 3000);
        var emptyRep = LastReply(Drain(p1), "empty1");
        check(emptyRep is not null && !emptyRep.Value.GetProperty("ok").GetBoolean() && emptyRep.Value.GetProperty("error").GetProperty("code").GetString() == "CH-01",
            "TC-CH-03 [CH-01]: whitespace/control-only message rejected");

        SendExt(p1, new { v = 1, action = "chat_send", request_id = "long201", channel = "lobby", text = new string('a', 201) }, t += 3000);
        var longRep = LastReply(Drain(p1), "long201");
        check(longRep is not null && !longRep.Value.GetProperty("ok").GetBoolean() && longRep.Value.GetProperty("error").GetProperty("code").GetString() == "CH-02",
            "TC-CH-03 [CH-02]: 201-character message rejected");

        SendExt(p1, new { v = 1, action = "chat_send", request_id = "ok200", channel = "lobby", text = new string('b', 200) }, t += 3000);
        var ok200 = LastReply(Drain(p1), "ok200");
        Drain(p2); Drain(p3);
        check(ok200 is not null && ok200.Value.GetProperty("ok").GetBoolean(),
            "TC-CH-03: exact 200-character message accepted");

        SendExt(p1, new { v = 1, action = "chat_send", request_id = "spam1", channel = "lobby", text = "spam" }, t + 500);
        var spamRep = LastReply(Drain(p1), "spam1");
        check(spamRep is not null && !spamRep.Value.GetProperty("ok").GetBoolean() && spamRep.Value.GetProperty("error").GetProperty("code").GetString() == "CH-03",
            "TC-CH-03 [CH-03]: rapid chat within 2s rejected by server cooldown");

        // TC-CH-04: XSS text preserved verbatim as plain text + control chars normalized
        string xss = "<img src=x onerror=alert(1)>\r\n<script>alert(1)</script>\0";
        SendExt(p1, new { v = 1, action = "chat_send", request_id = "xss1", channel = "lobby", text = xss }, t += 3000);
        var xssPush = ChatPushes(Drain(p2)).FirstOrDefault();
        Drain(p1); Drain(p3);
        string deliveredXss = xssPush.GetProperty("message").GetProperty("text").GetString() ?? "";
        check(deliveredXss.Contains("<img src=x onerror=alert(1)>") && !deliveredXss.Any(char.IsControl),
            "TC-CH-04: XSS payload kept as literal text and control characters stripped");

        // TC-CH-05 & TC-CH-06: Host creates 5v5 Bot room (1 human + 4 allied bots vs 5 enemy bots) -> sends invite -> p2 joins Camp 1 replacing allied bot
        using (var w = new NativeWriter()) rooms.Handle(p1, new(600, w.U8(3).U8(2).U32(0).U32(0).String("Phong 5v5").U32(0).Bytes()), t += 100);
        int roomA = new NativeReader(Drain(p1).First(f => f.MessageId == 1700).Payload).Id();
        Drain(p2); Drain(p3);

        SendExt(p1, new { v = 1, action = "chat_invite", request_id = "inv-ok-1" }, t += 100);
        var invAck = LastReply(Drain(p1), "inv-ok-1");
        var invPushes = ChatPushes(Drain(p2));
        Drain(p3);
        check(invAck is not null && invAck.Value.GetProperty("ok").GetBoolean()
            && invPushes.Count == 1
            && invPushes[0].GetProperty("message").GetProperty("kind").GetString() == "invite"
            && invPushes[0].GetProperty("message").GetProperty("invite").GetProperty("room_id").GetInt32() == roomA
            && invPushes[0].GetProperty("message").GetProperty("invite").GetProperty("humans").GetInt32() == 1
            && invPushes[0].GetProperty("message").GetProperty("invite").GetProperty("capacity").GetInt32() == 5,
            "TC-CH-05: host 5v5 bot room invite broadcasts authoritative card to lobby");

        // Second invite within 10s blocked (CH-05)
        SendExt(p1, new { v = 1, action = "chat_invite", request_id = "inv-cd" }, t + 2000);
        var invCd = LastReply(Drain(p1), "inv-cd");
        check(invCd is not null && !invCd.Value.GetProperty("ok").GetBoolean() && invCd.Value.GetProperty("error").GetProperty("code").GetString() == "CH-05",
            "TC-CH-03 [CH-05]: second room invite within 10s rejected");

        // Player 2 clicks "Vào phòng" via chat_join_invite -> enters Room A Camp 1 replacing allied bot
        SendExt(p2, new { v = 1, action = "chat_join_invite", request_id = "join-inv-1", room_id = roomA }, t += 100);
        var joinAck = LastReply(Drain(p2), "join-inv-1");
        Drain(p1); Drain(p3);
        check(joinAck is not null && joinAck.Value.GetProperty("ok").GetBoolean()
            && joinAck.Value.GetProperty("room").GetProperty("room_id").GetInt32() == roomA
            && joinAck.Value.GetProperty("room").GetProperty("human_count").GetInt32() == 2,
            "TC-CH-05: lobby player joins 5v5 bot room via invite card replacing allied bot");

        // TC-CH-06: Guest (p2) cannot send room invite (CH-04)
        SendExt(p2, new { v = 1, action = "chat_invite", request_id = "guest-inv" }, t += 11_000);
        var guestInv = LastReply(Drain(p2), "guest-inv");
        check(guestInv is not null && !guestInv.Value.GetProperty("ok").GetBoolean() && guestInv.Value.GetProperty("error").GetProperty("code").GetString() == "CH-04",
            "TC-CH-06 [CH-04]: non-host room member cannot broadcast room invite");

        // TC-CH-02: Room chat isolation (Room A vs Lobby p3 vs Room B p4) + RAM cleanup when Room A empties
        var p4 = rooms.Connect("ch_u4", t += 100);
        Drain(p4);
        using (var w = new NativeWriter()) rooms.Handle(p4, new(600, w.U8(3).U8(2).U32(0).U32(0).String("Phong B").U32(0).Bytes()), t += 100);
        int roomB = new NativeReader(Drain(p4).First(f => f.MessageId == 1700).Payload).Id();
        Drain(p1); Drain(p2); Drain(p3);

        SendExt(p1, new { v = 1, action = "chat_send", request_id = "rm-msg-1", channel = "room", text = "Chiến thuật riêng phòng A" }, t += 3000);
        var rA1 = ChatPushes(Drain(p1));
        var rA2 = ChatPushes(Drain(p2));
        var leakLobby = ChatPushes(Drain(p3));
        var leakRoomB = ChatPushes(Drain(p4));
        check(rA1.Count == 1 && rA2.Count == 1 && leakLobby.Count == 0 && leakRoomB.Count == 0
            && rooms.HasRoomChatBuffer(roomA),
            "TC-CH-02: room chat delivered strictly to Room A members with zero leak to lobby or Room B");

        // Both leave Room A -> Room A dissolves and chat RAM buffer is freed; stale invite returns CH-08
        SendExt(p1, new { v = 1, action = "leave", request_id = "lv1" }, t += 100);
        SendExt(p2, new { v = 1, action = "leave", request_id = "lv2" }, t += 100);
        Drain(p1); Drain(p2); Drain(p3); Drain(p4);
        check(!rooms.HasRoomChatBuffer(roomA),
            "TC-CH-02: dissolved Room A chat RAM buffer cleaned up immediately");

        SendExt(p3, new { v = 1, action = "chat_join_invite", request_id = "join-gone", room_id = roomA }, t += 100);
        var goneAck = LastReply(Drain(p3), "join-gone");
        check(goneAck is not null && !goneAck.Value.GetProperty("ok").GetBoolean() && goneAck.Value.GetProperty("error").GetProperty("code").GetString() == "CH-08",
            "TC-CH-06 [CH-08]: joining dissolved room via old invite returns CH-08");

        // TC-CH-06 [CH-07]: Password-locked room blocks BOTH public invite AND joining via public invite
        rooms.SetRoomPasswordForTests(roomB, true);
        SendExt(p4, new { v = 1, action = "chat_invite", request_id = "inv-pw" }, t += 11_000);
        var pwInv = LastReply(Drain(p4), "inv-pw");
        check(pwInv is not null && !pwInv.Value.GetProperty("ok").GetBoolean() && pwInv.Value.GetProperty("error").GetProperty("code").GetString() == "CH-07",
            "TC-CH-06 [CH-07 invite]: password-locked room host cannot send public lobby invite");

        SendExt(p3, new { v = 1, action = "chat_join_invite", request_id = "join-pw", room_id = roomB }, t += 100);
        var pwJoin = LastReply(Drain(p3), "join-pw");
        check(pwJoin is not null && !pwJoin.Value.GetProperty("ok").GetBoolean() && pwJoin.Value.GetProperty("error").GetProperty("code").GetString() == "CH-07",
            "TC-CH-06 [CH-07 join]: lobby player cannot join password-locked room via public invite");
        rooms.SetRoomPasswordForTests(roomB, false);

        // TC-CH-06 [CH-06, CH-09, CH-10] & TC-CH-07: Room B (PvP 1v1, capacity 2)
        // p3 joins Room B -> now Room B is full (2/2) -> host p4 invite returns CH-06; p1 join returns CH-09
        SendExt(p3, new { v = 1, action = "chat_join_invite", request_id = "join-b", room_id = roomB }, t += 100);
        Drain(p3); Drain(p4);
        SendExt(p4, new { v = 1, action = "chat_invite", request_id = "inv-full" }, t += 100);
        var fullInv = LastReply(Drain(p4), "inv-full");
        check(fullInv is not null && !fullInv.Value.GetProperty("ok").GetBoolean() && fullInv.Value.GetProperty("error").GetProperty("code").GetString() == "CH-06",
            "TC-CH-06 [CH-06]: full room host cannot send invite");

        SendExt(p1, new { v = 1, action = "chat_join_invite", request_id = "join-full", room_id = roomB }, t += 100);
        var fullJoin = LastReply(Drain(p1), "join-full");
        check(fullJoin is not null && !fullJoin.Value.GetProperty("ok").GetBoolean() && fullJoin.Value.GetProperty("error").GetProperty("code").GetString() == "CH-09",
            "TC-CH-06 [CH-09]: joining full room via invite returns CH-09");

        // Start Room B -> selecting phase -> p1 joining returns CH-10, and p4/p3 do NOT receive lobby chat pushes!
        using (var w = new NativeWriter()) rooms.Handle(p3, new(602, w.U8(2).U32(0).Bytes()), t += 100);
        using (var w = new NativeWriter()) rooms.Handle(p4, new(610, w.U8(2).Bytes()), t += 100);
        Drain(p1); Drain(p2); Drain(p3); Drain(p4);

        SendExt(p1, new { v = 1, action = "chat_join_invite", request_id = "join-started", room_id = roomB }, t += 100);
        var startedJoin = LastReply(Drain(p1), "join-started");
        check(startedJoin is not null && !startedJoin.Value.GetProperty("ok").GetBoolean() && startedJoin.Value.GetProperty("error").GetProperty("code").GetString() == "CH-10",
            "TC-CH-06 [CH-10]: joining started/selecting room via invite returns CH-10");

        SendExt(p1, new { v = 1, action = "chat_send", request_id = "lobby-while-sel", channel = "lobby", text = "Tin sảnh không vào trận" }, t += 3000);
        var p2Got = ChatPushes(Drain(p2));
        var p4Got = ChatPushes(Drain(p4));
        Drain(p1); Drain(p3);
        check(p2Got.Count == 1 && p4Got.Count == 0,
            "TC-CH-07: players in selecting/match do not receive lobby chat noise");

        SendExt(p4, new { v = 1, action = "chat_send", request_id = "sel-send", channel = "room", text = "chat trong selecting" }, t += 3000);
        var selSend = LastReply(Drain(p4), "sel-send");
        check(selSend is not null && !selSend.Value.GetProperty("ok").GetBoolean() && selSend.Value.GetProperty("error").GetProperty("code").GetString() == "CH-10",
            "TC-CH-07: sending room chat during selecting/match rejected");
    }

    private sealed class TestProfiles(Dictionary<string, PlayerProfileSnapshot> map) : IPlayerProfiles
    {
        public PlayerProfileSnapshot Get(string username) => map[username];
        public IReadOnlyList<NativeNotification>? Receipt(string username, string operationId) => null;
        public ProfileCommandResult Execute(string username, ProfileCommand command, string fingerprint, Func<PlayerState, IReadOnlyList<NativeNotification>> mutate) =>
            throw new NotSupportedException();
    }
}
