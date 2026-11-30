using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

public sealed class NativePeer(PlayerProfileSnapshot profile, long? sessionVersion = null)
{
    public PlayerProfileSnapshot Profile { get; set; } = profile;
    public long Id => Profile.AccountId;
    public long? SessionVersion { get; } = sessionVersion;
    public string Generation { get; } = Guid.NewGuid().ToString("N");
    public NativeOutputQueue Output { get; } = new();
    internal Dictionary<string, string> Requests { get; } = [];
    public bool Connected { get; internal set; } = true;
    internal long DisconnectedAt { get; set; }
}

/// <summary>Single authority for native rooms; no socket, database or timer in the room model.</summary>
public sealed class NativeRooms(
    IPlayerProfiles profiles,
    IContentRepository catalog,
    ISourceTables tables,
    ISourceMaps maps,
    SourceCombatData battleData,
    FrozenBuildRules builds,
    IPresentationCatalog? visuals = null,
    BetaRuntimeOptions? beta = null,
    MaintenanceState? maintenance = null,
    RuntimeMetrics? metrics = null,
    MatchStatsService? matchStats = null)
{
    private readonly BetaRuntimeOptions _beta = beta ?? new();
    private readonly MaintenanceState _maintenance = maintenance ?? new();
    private readonly RuntimeMetrics? _metrics = metrics;
    private readonly MatchStatsService? _matchStats = matchStats;
    private readonly object _guard = new();
    private readonly Dictionary<long, NativePeer> _peers = [];
    private readonly Dictionary<int, MatchRoom> _rooms = [];
    private readonly Dictionary<long, int> _membership = [];
    private readonly Dictionary<string, Invitation> _invites = [];
    private readonly Dictionary<int, NativeBattleSession> _matches = [];
    private readonly Dictionary<int, long> _matchFinishedAt = [];
    private readonly Dictionary<string, long> _minSessionVersion = new(StringComparer.Ordinal);
    private readonly ChatRingBuffer _lobbyChat = new(NativeChatRules.HistoryCapacity);
    private readonly Dictionary<int, ChatRingBuffer> _roomChats = [];
    private readonly Dictionary<string, long> _lastChatAt = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _lastHostInviteAt = new(StringComparer.Ordinal);
    private readonly Dictionary<int, long> _lastRoomInviteAt = [];
    private long _chatSeq;
    private long _joinOrder;
    private long _botId = 88_900_000;
    private sealed record Invitation(string Id, int RoomId, long From, long To, string Generation, string Name, int Camp, long Expires);
    private bool IsMatchFinished(MatchRoom room) =>
        _matches.TryGetValue(room.Id, out var match) && match.World?.Match?.Finished == true;
    private bool IsActivePlayingRoom(MatchRoom room) =>
        room.Phase == "selecting" || (room.Phase == "battle" && !IsMatchFinished(room));
    private int ReservedHumanSlots() =>
        _peers.Values.Count(p => p.Connected || (RoomFor(p.Id) is { } r && IsActivePlayingRoom(r)));
    private int ReservedActiveBots() =>
        _rooms.Values.Where(IsActivePlayingRoom).Sum(r => r.Bots.Count());
    private int MaxHumansFor(MatchRoom room) =>
        room.IsBotMode
            ? Math.Min(_beta.EffectiveMaxHumansPerBotRoom, room.MaxSlotsPerCamp)
            : Math.Min(_beta.EffectiveMaxHumansPerPvpRoom, room.MaxSlotsPerCamp * 2);
    public NativePeer Connect(string username, long now, long? sessionVersion = null)
    {
        var profile = profiles.Get(username);
        lock (_guard)
        {
            Sweep(now);
            if (sessionVersion is { } sv && _minSessionVersion.TryGetValue(username, out long minVer) && sv < minVer)
                throw new UnauthorizedAccessException("Phiên đăng nhập đã hết hiệu lực. Vui lòng đăng nhập lại.");
            if (_peers.TryGetValue(profile.AccountId, out var old) && old.Connected) throw new InvalidOperationException("Nhân vật đang mở trong phiên khác.");
            var room = RoomFor(profile.AccountId);
            // Players disconnected mid-match keep their reserved slot during reconnect grace;
            // new players cannot steal that slot, so connected humans never exceed MaxConnectedPlayers.
            bool holdsReservedSlot = room is not null && IsActivePlayingRoom(room);
            if (!holdsReservedSlot && ReservedHumanSlots() >= _beta.MaxConnectedPlayers)
            {
                _metrics?.OnRejectedHumans();
                throw new InvalidOperationException("Máy chủ đã đủ người chơi.");
            }
            var peer = new NativePeer(profile, sessionVersion); _peers[peer.Id] = peer;
            if (room is not null)
            {
                var seat = room.Seat(peer.Id); seat.Connected = true;
                if (room.Phase == "waiting") seat.Player = Human(peer) with { Joined = seat.Player.Joined };
                room.Changed();
                if (room.Phase == "battle" && _matches.TryGetValue(room.Id, out var match))
                { match.Reconnecting(peer.Id); if (match.World?.Actor(match.ActorId(peer.Id)) is { } a) a.InRoom = true; Publish(peer, NativeRoomWire.Start(room)); }
                else Publish(peer, room.Phase == "selecting" ? NativeRoomWire.Selection(room, now) : NativeRoomWire.Enter(room));
            }
            Publish(peer, Clock(now));
            if (room is null || room.Phase == "waiting")
            {
                PushLobbyChatHistory(peer);
                if (room is not null) PushRoomChatHistory(peer, room.Id);
            }
            Notify(); return peer;
        }
    }
    public void Disconnect(NativePeer peer, long now)
    {
        lock (_guard)
        {
            if (!Current(peer) || !peer.Connected) return;
            peer.Connected = false; peer.DisconnectedAt = now; peer.Output.TryComplete();
            var room = RoomFor(peer.Id);
            if (room?.Phase == "waiting") Detach(peer.Id);
            else if (room is not null) { room.Seat(peer.Id).Connected = false; room.Changed(); }
            foreach (var key in _invites.Where(i => i.Value.From == peer.Id || i.Value.To == peer.Id).Select(i => i.Key).ToArray()) _invites.Remove(key);
            Notify();
        }
    }
    public (bool InRoom, bool Running) Presence(string username)
    {
        lock (_guard)
        {
            var peer = _peers.Values.SingleOrDefault(p => p.Profile.Username == username);
            var room = peer is null ? null : RoomFor(peer.Id); return (room is not null, room?.Phase is "selecting" or "battle");
        }
    }
    public NativeRoomsMetricsSnapshot MetricsSnapshot()
    {
        lock (_guard)
        {
            int connectedHumans = _peers.Values.Count(p => p.Connected);
            int reservedHumanSlots = ReservedHumanSlots();
            int totalRooms = _rooms.Count;
            int waitingRooms = _rooms.Values.Count(r => r.Phase == "waiting");
            int selectingRooms = _rooms.Values.Count(r => r.Phase == "selecting");
            int activeMatches = _rooms.Values.Count(r => r.Phase == "battle" && !IsMatchFinished(r));
            int postMatchRooms = _rooms.Values.Count(r => r.Phase == "battle" && IsMatchFinished(r));
            int reservedActiveMatches = selectingRooms + activeMatches;
            int activeBots = ReservedActiveBots();
            int previewBots = _rooms.Values.Where(r => r.Phase == "waiting").Sum(r => r.Bots.Count());
            int pvpRooms = _rooms.Values.Count(r => r.IsPvpMode);
            int botRooms = _rooms.Values.Count(r => r.IsBotMode);
            long pendingBytes = _peers.Values.Where(p => p.Connected).Sum(p => p.Output.PendingBytes);
            return new(connectedHumans, reservedHumanSlots, waitingRooms, selectingRooms, activeMatches, postMatchRooms,
                activeBots, pendingBytes, totalRooms, reservedActiveMatches, previewBots, pvpRooms, botRooms);
        }
    }
    public T Outside<T>(string username, bool shopMutation, Func<T> execute, bool harmless = false)
    {
        if (harmless)
        {
            // Commands allowed during an active match (shop status, settings C79/C88) do not mutate
            // combat build/room state; run outside _guard and only apply strictly newer profile revisions.
            long dbStart = System.Diagnostics.Stopwatch.GetTimestamp();
            T result;
            PlayerProfileSnapshot refreshed;
            try
            {
                result = execute();
                refreshed = profiles.Get(username);
            }
            finally
            {
                _metrics?.RecordOutsideUnlockedDb(System.Diagnostics.Stopwatch.GetElapsedTime(dbStart).TotalMilliseconds);
            }
            lock (_guard)
            {
                var peer = _peers.Values.SingleOrDefault(p => p.Profile.Username == username);
                if (peer is not null && refreshed.State.Revision > peer.Profile.State.Revision)
                    peer.Profile = refreshed;
            }
            return result;
        }

        long waitStart = System.Diagnostics.Stopwatch.GetTimestamp();
        double waitMs = 0, holdMs = 0, dbMs = 0;
        lock (_guard)
        {
            long holdStart = System.Diagnostics.Stopwatch.GetTimestamp();
            waitMs = System.Diagnostics.Stopwatch.GetElapsedTime(waitStart, holdStart).TotalMilliseconds;
            try
            {
                var peer = _peers.Values.SingleOrDefault(p => p.Profile.Username == username);
                var room = peer is null ? null : RoomFor(peer.Id);
                if (room is not null && (room.Phase != "waiting" || shopMutation)) throw new InvalidOperationException("Hãy rời phòng và về sảnh để đổi trang bị hoặc mua sắm.");
                long dbStart = System.Diagnostics.Stopwatch.GetTimestamp();
                T result;
                PlayerProfileSnapshot? refreshed = null;
                try
                {
                    result = execute();
                    if (peer is not null)
                        refreshed = profiles.Get(username);
                }
                finally
                {
                    dbMs = System.Diagnostics.Stopwatch.GetElapsedTime(dbStart).TotalMilliseconds;
                }
                if (peer is not null && refreshed is not null)
                {
                    if (refreshed.State.Revision >= peer.Profile.State.Revision)
                        peer.Profile = refreshed;
                    if (room is not null && room.Phase == "waiting")
                    { var seat = room.Seat(peer.Id); seat.Player = Human(peer) with { Joined = seat.Player.Joined }; room.Changed(true); Broadcast(room, NativeRoomWire.Enter(room)); Notify(); }
                }
                return result;
            }
            finally
            {
                holdMs = System.Diagnostics.Stopwatch.GetElapsedTime(holdStart).TotalMilliseconds;
                _metrics?.RecordOutsideLocked(waitMs, holdMs, dbMs);
            }
        }
    }
    public string? ActiveRoomPhase(string username)
    {
        lock (_guard)
        {
            foreach (var peer in _peers.Values.Where(p => p.Profile.Username == username))
            {
                var room = RoomFor(peer.Id);
                if (room is not null)
                    return room.Phase;
            }
            return null;
        }
    }
    public void Logout(string username, long? minSessionVersion = null)
    {
        lock (_guard)
        {
            if (minSessionVersion is { } minVer)
            {
                long existing = _minSessionVersion.GetValueOrDefault(username);
                if (minVer > existing) _minSessionVersion[username] = minVer;
            }
            var matches = _peers.Values.Where(p => p.Profile.Username == username).ToArray();
            if (matches.Length == 0) return;
            foreach (var peer in matches)
            {
                Detach(peer.Id);
                peer.Connected = false;
                peer.Output.TryComplete();
                _peers.Remove(peer.Id);
                foreach (string key in _invites.Where(i => i.Value.From == peer.Id || i.Value.To == peer.Id).Select(i => i.Key).ToArray())
                    _invites.Remove(key);
            }
            Notify();
        }
    }
    public void Refresh(string username)
    {
        var profile = profiles.Get(username);
        lock (_guard)
        {
            if (!_peers.TryGetValue(profile.AccountId, out var peer)) return;
            var room = RoomFor(peer.Id);
            if (room?.Phase is "selecting" or "battle") throw new InvalidOperationException("Không thể đổi trang bị khi đã chọn tank hoặc trong trận.");
            peer.Profile = profile;
            if (room is not null) { var seat = room.Seat(peer.Id); seat.Player = Human(peer) with { Joined = seat.Player.Joined }; room.Changed(true); Broadcast(room, NativeRoomWire.Enter(room)); }
            Notify();
        }
    }
    public void Handle(NativePeer peer, SixcubeFrame frame, long now)
    {
        lock (_guard)
        {
            if (!Current(peer) || !peer.Connected) throw new UnauthorizedAccessException("Phiên phòng đã hết hiệu lực.");
            Sweep(now);
            try { Dispatch(peer, frame, now); }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or UnauthorizedAccessException or KeyNotFoundException or JsonException or OverflowException)
            { Publish(peer, NativeRoomWire.Error(frame.MessageId, e.Message)); }
        }
    }
    private bool Current(NativePeer p) =>
        _peers.TryGetValue(p.Id, out var current) && ReferenceEquals(p, current) &&
        !(p.SessionVersion is { } sv && _minSessionVersion.TryGetValue(p.Profile.Username, out long minVer) && sv < minVer);
    private MatchRoom? RoomFor(long id) => _membership.TryGetValue(id, out int room) ? _rooms.GetValueOrDefault(room) : null;
    private MatchRoom NeedRoom(NativePeer p) => RoomFor(p.Id) ?? throw new InvalidOperationException("Bạn chưa ở trong phòng.");
    private RoomPlayer Human(NativePeer p)
    {
        var state = p.Profile.State;
        var tank = state.Tanks.Single(t => t.ContainerType == 0 && t.TankId == state.SelectedTankId);
        return new(p.Id, state.Name, state.AvatarId, Copy(tank), ++_joinOrder, MilitaryStars: FrozenBuildRules.CountStars(state.Tanks), DecorateId: state.DecorateId);
    }
    private static OwnedTank Copy(OwnedTank tank) => JsonSerializer.Deserialize<OwnedTank>(JsonSerializer.Serialize(tank, CatalogJson.Options), CatalogJson.Options)!;
    private void Publish(NativePeer peer, SixcubeFrame frame)
    {
        if (peer.Connected && !peer.Output.TryWrite(frame))
        { peer.Output.TryComplete(new IOException("Người chơi nhận dữ liệu quá chậm. Hãy kết nối lại.")); }
    }
    private void PublishBatch(NativePeer peer, IReadOnlyList<SixcubeFrame> frames)
    { if (peer.Connected && !peer.Output.TryWriteBatch(frames)) peer.Output.TryComplete(new IOException("Người chơi nhận dữ liệu quá chậm. Hãy kết nối lại.")); }
    private static SixcubeFrame Clock(long now)
    { using var w = new NativeWriter(); return new(1003, w.U64(checked((ulong)now)).U32(now / 1000).Bytes()); }
    private void Broadcast(MatchRoom room, SixcubeFrame packet)
    { foreach (var seat in room.Humans) if (_peers.TryGetValue(seat.Player.AccountId, out var peer)) Publish(peer, packet); }
    private object? PublicRoom(MatchRoom? r) => r is null ? null : new
    {
        room_id = r.Id,
        code = r.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
        owner_id = r.Owner,
        revision = r.Revision,
        phase = r.Phase,
        ranked = false,
        map_id = r.MapId,
        mode = r.Mode,
        name = r.Name,
        room_type = r.RoomType,
        room_mode = r.RoomMode,
        team_size = r.TeamSize,
        max_humans = MaxHumansFor(r),
        bot_ai_camps = r.Policies,
        bot_difficulty = r.BotDifficulty,
        auto_fill_team_size = r.AutoFillTeamSize,
        seats = Enumerable.Range(0, 10).Select(i =>
        {
            var s = r.Seats[i]; var p = s?.Player;
            return new
            {
                slot = i,
                camp = i < 5 ? 1 : 2,
                kind = p is null ? "empty" : p.Bot ? "bot" : "human",
                account_id = p?.AccountId ?? 0,
                name = p?.Name ?? "",
                level = p is null ? 0 : 1,
                avatar_id = p?.AvatarId ?? 0,
                tank_id = p?.Tank.TankId ?? 0,
                tank_level = p?.Tank.Level ?? 0,
                external_id = p?.Tank.ExternalId ?? 0,
                ready = s?.Ready ?? false,
                connected = s?.Connected ?? false
            };
        }).ToArray(),
        human_count = r.Humans.Count(),
        bot_count = r.Occupied.Count(s => s.Player.Bot)
    };
    private SixcubeFrame Snapshot(NativePeer peer, string requestId, string action, long now, string? error = null, string? errorCode = null)
    {
        var data = new
        {
            v = 1,
            request_id = requestId,
            action,
            ok = error is null,
            room = PublicRoom(RoomFor(peer.Id)),
            server_time_ms = now,
            online = _peers.Values.Where(p => p.Connected).OrderBy(p => p.Id).Select(p => new
            {
                account_id = p.Id,
                name = p.Profile.State.Name,
                avatar_id = p.Profile.State.AvatarId,
                level = 1,
                status = RoomFor(p.Id)?.Phase ?? "lobby",
                can_invite = p.Id != peer.Id && RoomFor(p.Id) is null
            }).ToArray(),
            invites = _invites.Values.Where(i => i.To == peer.Id && i.Generation == peer.Generation).Select(i => new
            {
                invite_id = i.Id,
                room_id = i.RoomId,
                code = i.RoomId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                from_id = i.From,
                from_name = i.Name,
                camp = i.Camp,
                expires_at_ms = i.Expires
            }).ToArray(),
            queue = new { active = false, status = "idle", wait_remaining_ms = 0 },
            error = error is null ? null : new { code = errorCode ?? "room_rejected", message = error }
        };
        using var w = new NativeWriter(); return new(60007, w.String(JsonSerializer.Serialize(data, CatalogJson.Options)).Bytes());
    }
    private bool IsInActiveMatchOrSelection(long accountId) => RoomFor(accountId)?.Phase is "selecting" or "battle";
    private static SixcubeFrame ChatPushFrame(object payload)
    {
        using var w = new NativeWriter();
        return new(NativeChatRules.ChatPushMessageId, w.String(JsonSerializer.Serialize(payload, CatalogJson.Options)).Bytes());
    }
    private void PushLobbyChatHistory(NativePeer peer) =>
        Publish(peer, ChatPushFrame(new { type = "history", channel = "lobby", messages = _lobbyChat.Snapshot() }));
    private void PushRoomChatHistory(NativePeer peer, int roomId) =>
        Publish(peer, ChatPushFrame(new { type = "history", channel = "room", room_id = roomId, messages = _roomChats.TryGetValue(roomId, out var buf) ? buf.Snapshot() : [] }));
    private void BroadcastLobbyChat(ChatMessageItem message)
    {
        var frame = ChatPushFrame(new { type = "message", channel = "lobby", message });
        foreach (var peer in _peers.Values)
            if (peer.Connected && !IsInActiveMatchOrSelection(peer.Id))
                Publish(peer, frame);
    }
    private void BroadcastRoomChat(MatchRoom room, ChatMessageItem message)
    {
        var frame = ChatPushFrame(new { type = "message", channel = "room", room_id = room.Id, message });
        foreach (var seat in room.Humans)
            if (_peers.TryGetValue(seat.Player.AccountId, out var peer) && peer.Connected)
                Publish(peer, frame);
    }
    private void CleanupRoomChat(int roomId)
    {
        _roomChats.Remove(roomId);
        _lastRoomInviteAt.Remove(roomId);
    }
    public bool HasRoomChatBuffer(int roomId) { lock (_guard) return _roomChats.ContainsKey(roomId); }
    public int LobbyChatCount() { lock (_guard) return _lobbyChat.Count; }
    internal void SetRoomPasswordForTests(int roomId, bool hasPassword)
    {
        lock (_guard)
        {
            if (_rooms.TryGetValue(roomId, out var room))
                room.HasPassword = hasPassword;
        }
    }
    private string MapDisplayName(int mapId)
    {
        if (mapId == 7) return "Sân tập sa mạc";
        if (mapId == 19) return "Robo";
        if (mapId == 20) return "Dắt bò";
        try
        {
            var row = tables.Rows("MapInfo_table").LastOrDefault(r => r.Int("nMapId") == mapId);
            string name = row?.Text("szName").Trim() ?? "";
            if (name.Length > 0) return name;
        }
        catch { }
        return $"Bản đồ #{mapId}";
    }
    private long _now;
    private void Notify() { foreach (var p in _peers.Values.Where(p => p.Connected)) Publish(p, Snapshot(p, "", "changed", _now)); }
    private void Sweep(long now)
    {
        _now = now;
        foreach (var key in _invites.Where(i => i.Value.Expires <= now || !_rooms.ContainsKey(i.Value.RoomId)).Select(i => i.Key).ToArray()) _invites.Remove(key);
        foreach (var peer in _peers.Values.Where(p => !p.Connected && now - p.DisconnectedAt >= 120_000).ToArray())
        { if (RoomFor(peer.Id) is not null) Detach(peer.Id); _peers.Remove(peer.Id); }
        long postMatchTtlMs = _beta.PostMatchRetentionSeconds * 1000L;
        foreach (var (roomId, finishedAt) in _matchFinishedAt.ToArray())
        {
            if (now - finishedAt < postMatchTtlMs) continue;
            if (_rooms.TryGetValue(roomId, out var finishedRoom))
                DissolveRoom(finishedRoom, null);
            else
                _matchFinishedAt.Remove(roomId);
        }
    }
    private void RemoveMatch(int roomId)
    {
        _matchFinishedAt.Remove(roomId);
        if (_matches.Remove(roomId, out var match))
            match.Stop();
    }
    private void DissolveRoom(MatchRoom room, string? errorMessage)
    {
        var humanIds = room.Humans.Select(s => s.Player.AccountId).ToArray();
        foreach (long accountId in humanIds)
        {
            _membership.Remove(accountId);
            if (_peers.TryGetValue(accountId, out var peer) && peer.Connected)
            {
                if (!string.IsNullOrEmpty(errorMessage))
                    Publish(peer, NativeRoomWire.Error(610, errorMessage));
                Publish(peer, new(1017, []));
            }
        }
        _rooms.Remove(room.Id);
        RemoveMatch(room.Id);
        CleanupRoomChat(room.Id);
    }

    private void Detach(long id, bool kicked = false)
    {
        var room = RoomFor(id);
        if (room is null)
            return;

        if (room.Phase == "selecting")
        {
            int otherWaiting = _rooms.Values.Count(r => r.Id != room.Id && r.Phase == "waiting");
            if (otherWaiting >= _beta.MaxWaitingRooms)
            {
                DissolveRoom(room, "Một người chơi đã rời trong lúc chọn tank.");
                return;
            }
            room.End();

            foreach (var seat in room.Humans.Where(
                seat => seat.Player.AccountId != id))
            {
                if (_peers.TryGetValue(seat.Player.AccountId, out var other))
                    Publish(other, new(1017, []));
            }
        }

        if (_matches.TryGetValue(room.Id, out var active))
            active.Leave(id);

        room.Remove(id);
        _membership.Remove(id);

        if (_peers.TryGetValue(id, out var peer))
        {
            Publish(peer, NativeRoomWire.Operation(kicked ? 20 : 1, id, id));
            Publish(peer, new(1017, []));
        }

        if (!room.Humans.Any())
        {
            _rooms.Remove(room.Id);
            RemoveMatch(room.Id);
            CleanupRoomChat(room.Id);
        }
        else if (room.Phase == "waiting")
        {
            if (room.AutoFillAllyBots)
                RefillCoopBots(room);

            Broadcast(room, NativeRoomWire.Enter(room));
        }
    }

    private void Join(NativePeer peer, MatchRoom room, int? camp)
    {
        if (RoomFor(peer.Id) is not null) throw new InvalidOperationException("Hãy rời phòng hiện tại trước.");
        if (room.IsBotMode && camp == 2)
        {
            _metrics?.OnRejectedFormation();
            throw new InvalidOperationException("Phòng cùng phe đấu bot chỉ cho người chơi ở Phe 1.");
        }
        int maxHumans = MaxHumansFor(room);
        if (room.Humans.Count() >= maxHumans)
        {
            _metrics?.OnRejectedRoomCapacity();
            throw new InvalidOperationException(room.IsBotMode
                ? $"Phòng đấu bot đã đủ số người chơi tối đa ({maxHumans})."
                : $"Phòng PvP đã đủ số người chơi tối đa ({maxHumans}).");
        }
        room.Add(Human(peer), camp); _membership[peer.Id] = room.Id; Broadcast(room, NativeRoomWire.Enter(room)); PushRoomChatHistory(peer, room.Id);
    }
    private void StartBattle(MatchRoom room, long now)
    {
        var snapshots = room.Humans.ToDictionary(s => s.Player.AccountId, s => profiles.Get(_peers[s.Player.AccountId].Profile.Username));
        var match = new NativeBattleSession(room, snapshots, maps, battleData, builds, now);
        room.Start(now); _matches.Add(room.Id, match); Broadcast(room, NativeRoomWire.Start(room));
    }
    private void PublishBattle(MatchRoom room, NativeBattleSession match)
    {
        if (match.World is not { } world) return;
        var facts = world.Drain(); if (facts.Count == 0) return;
        foreach (var seat in room.Humans)
            if (_peers.TryGetValue(seat.Player.AccountId, out var peer) && peer.Connected)
                PublishBatch(peer, NativeBattlePresentation.ForViewer(world, match.ActorId(peer.Id), room.Id, facts, visuals));
    }
    private void CancelSelectionOrMatch(MatchRoom room, string message)
    {
        RemoveMatch(room.Id);
        int otherWaiting = _rooms.Values.Count(r => r.Id != room.Id && r.Phase == "waiting");
        if (otherWaiting >= _beta.MaxWaitingRooms)
        {
            // Keep MaxWaitingRooms invariant strict when another room already took the waiting slot.
            DissolveRoom(room, message);
            return;
        }
        room.End();
        Broadcast(room, NativeRoomWire.Error(610, message));
        Broadcast(room, new(1017, []));
        Broadcast(room, NativeRoomWire.Enter(room));
    }

    public void Tick(long now, Action<Exception>? fault = null) => _ = TickWithMetrics(now, fault);

    public (double SimMs, double PresentMs) TickWithMetrics(long now, Action<Exception>? fault = null)
    {
        double simMs = 0, presentMs = 0;
        lock (_guard)
        {
            Sweep(now); bool changed = false;
            foreach (var room in _rooms.Values.ToArray())
            {
                if (room.Phase == "selecting" && room.SelectionDone(now))
                {
                    try { StartBattle(room, now); }
                    catch (Exception e) when (e is ArgumentException or InvalidOperationException or KeyNotFoundException or InvalidDataException)
                    { CancelSelectionOrMatch(room, e.Message); }
                    changed = true;
                }
                if (!_matches.TryGetValue(room.Id, out var match)) continue;
                if (!match.Running)
                { if (now - match.Created > 60000) { CancelSelectionOrMatch(room, "Hết thời gian chờ tải map. Phòng đã trở lại bước chờ."); changed = true; } continue; }
                try
                {
                    long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    match.Advance(now);
                    long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
                    PublishBattle(room, match);
                    long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
                    double mSim = System.Diagnostics.Stopwatch.GetElapsedTime(t0, t1).TotalMilliseconds;
                    double mPres = System.Diagnostics.Stopwatch.GetElapsedTime(t1, t2).TotalMilliseconds;
                    simMs += mSim;
                    presentMs += mPres;
                    _metrics?.RecordMatchTick(mSim + mPres);
                    if (match.World?.Match?.Finished == true)
                    {
                        if (_matchFinishedAt.TryAdd(room.Id, now))
                        {
                            changed = true;
                            // Enqueue atomically under _guard (pure in-memory non-blocking channel write, zero DB I/O)
                            // so PendingWrites increments before ActiveMatches drops to 0 (no safeToStop race gap).
                            if (_matchStats is not null && match.BuildHistoryRecord(room, now) is { } rec)
                                _matchStats.EnqueueMatch(rec);
                        }
                    }
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                { fault?.Invoke(e); CancelSelectionOrMatch(room, "Trận thử đã dừng do lỗi xử lý. Phòng được đưa về bước chờ; dữ liệu tài khoản được giữ nguyên."); changed = true; }
            }
            if (changed) Notify();
        }
        return (simMs, presentMs);
    }
    private void RefillCoopBots(MatchRoom room)
    {
        int target = Math.Clamp(room.AutoFillTeamSize, 0, 5);
        if (target == 0) return;

        while (room.Occupied.Count(s => s.Camp == 1) < target && room.EmptySlot(1) >= 0)
            room.Add(Bot(room, 6, 1), 1);

        while (room.Occupied.Count(s => s.Camp == 2) < target && room.EmptySlot(2) >= 0)
            room.Add(Bot(room, 6, 2), 2);
    }
    private RoomPlayer Bot(
    MatchRoom room,
    int level,
    int camp,
    int fixedTankId = 0)
    {
        if (level is < 1 or > 6)
            throw new ArgumentException("Cấp bot không hợp lệ.");

        if (fixedTankId != 0 && !SourcePvpBotTankRegistry.Supports(fixedTankId))
        {
            throw new ArgumentException(
                "Tank bot được chọn chưa được hỗ trợ chính sách AI.");
        }

        var used = room.Occupied
            .Where(seat => seat.Camp == camp)
            .Select(seat => seat.Player.Tank.TankId)
            .ToHashSet();

        var pool = catalog.Catalog.Tanks
            .Where(tank => SourcePvpBotTankRegistry.Supports(tank.Id))
            .Where(tank => !used.Contains(tank.Id))
            .Where(tank => fixedTankId == 0 || tank.Id == fixedTankId)
            .ToArray();

        if (pool.Length == 0)
        {
            throw new ArgumentException(
                "Tank bot không tồn tại hoặc đã được chọn trong phe này.");
        }

        var selected = fixedTankId == 0
            ? pool[RandomNumberGenerator.GetInt32(pool.Length)]
            : pool[0];

        var row = SourceRules.Require(
            tables,
            "TankUpTemplate_table",
            ("nTankId", selected.Id),
            ("nLevel", level));

        return new(
            ++_botId,
            selected.Name,
            0,
            new()
            {
                Uuid = $"room-bot-{_botId}",
                TankId = selected.Id,
                Level = level,
                ExternalId = SourceKitRegistry.NormalizeDefaultExternalId(selected.Id, row.Int("nExternal"))
            },
            ++_joinOrder,
            true);
    }
    private void Dispatch(NativePeer p, SixcubeFrame f, long now)
    {
        var r = new NativeReader(f.Payload);
        switch (f.MessageId)
        {
            case 61: r.End(); Publish(p, Clock(now)); break;
            case 607:
                if (r.U8() != 1 || r.I32() != 0) throw new ArgumentException("Sảnh không hợp lệ."); r.End(); Publish(p, NativeRoomWire.Hall(_rooms.Values)); break;
            case 600:
                {
                    int type = r.U8(), mode = r.U8(); r.Id(); int password = r.Id(); string name = r.String(240); r.Id(); r.End();
                    if (type == 4 || password != 0 || mode is < 1 or > 255) throw new ArgumentException("Phòng PvE hoặc mật khẩu chưa chuyển xong.");
                    if (_maintenance.Enabled) throw new InvalidOperationException(_maintenance.Snapshot().Reason);
                    if (RoomFor(p.Id) is not null) throw new InvalidOperationException("Hãy rời phòng hiện tại trước.");
                    if (_rooms.Values.Count(rm => rm.Phase == "waiting") >= _beta.MaxWaitingRooms)
                    {
                        _metrics?.OnRejectedTotalRooms();
                        throw new InvalidOperationException("Máy chủ đang đủ phòng chờ.");
                    }
                    if (_rooms.Count >= _beta.MaxTotalRooms)
                    {
                        _metrics?.OnRejectedTotalRooms();
                        throw new InvalidOperationException($"Máy chủ đã đạt giới hạn tối đa {_beta.MaxTotalRooms} phòng.");
                    }
                    int id; do { id = RandomNumberGenerator.GetInt32(100000, 1000000); } while (_rooms.ContainsKey(id));
                    var setup = p.Profile.State.BotSetup; setup.Validate();
                    string roomMode = setup.EffectiveRoomMode();
                    int teamSize = setup.EffectiveTeamSize();
                    var room = new MatchRoom(id, string.IsNullOrWhiteSpace(name) ? "Phòng chơi cùng" : name, setup.MapId, setup.Mode == "test" ? 1 : 3, 2, p.Id)
                    {
                        RoomMode = roomMode,
                        TeamSize = teamSize,
                        AutoFillTeamSize = roomMode == "bot" ? Math.Clamp(teamSize, 1, 5) : 0,
                        BotDifficulty = setup.Bot_difficulty
                    };
                    room.Policies["1"] = setup.Bot_ai_allies; room.Policies["2"] = setup.Bot_ai_enemies;
                    room.Add(Human(p), 1);
                    if (roomMode == "bot")
                    {
                        for (int i = 0; i < setup.Enemies.Length; i++)
                        {
                            int tankId = setup.EnemyTankIds.Length == 0 ? 0 : setup.EnemyTankIds[i];
                            room.Add(Bot(room, setup.Enemies[i], 2, tankId), 2);
                        }
                        for (int i = 0; i < setup.Allies.Length; i++)
                        {
                            int tankId = setup.AllyTankIds.Length == 0 ? 0 : setup.AllyTankIds[i];
                            room.Add(Bot(room, setup.Allies[i], 1, tankId), 1);
                        }
                        RefillCoopBots(room);
                    }
                    _rooms.Add(id, room); _membership.Add(p.Id, id); Publish(p, NativeRoomWire.Enter(room)); PushRoomChatHistory(p, id); Notify(); break;
                }
            case 601:
                {
                    int id = r.Id(); r.U8(); r.U8(); r.Id(); int password = r.Id(); r.Id(); r.End(); if (password != 0) throw new ArgumentException("Mật khẩu không hợp lệ.");
                    Join(p, _rooms.GetValueOrDefault(id) ?? throw new ArgumentException("Không tìm thấy phòng."), null); Notify(); break;
                }
            case 602:
                {
                    int op = r.U8(); long target = r.U32(); r.End(); var room = NeedRoom(p);
                    if (op == 1) { room.Waiting(); Detach(p.Id); }
                    else if (op is 2 or 3) { room.Ready(p.Id, op == 2); Broadcast(room, NativeRoomWire.Operation(op, p.Id, target)); }
                    else throw new ArgumentException("Thao tác phòng này chưa chuyển xong."); Notify(); break;
                }
            case 610:
                {
                    int type = r.U8(); r.End(); var room = NeedRoom(p); if (type != room.RoomType) throw new ArgumentException("Loại phòng đã thay đổi.");
                    if (_maintenance.Enabled) throw new InvalidOperationException(_maintenance.Snapshot().Reason);
                    room.Waiting(); room.RequireOwner(p.Id);
                    if (_rooms.Values.Count(IsActivePlayingRoom) >= _beta.MaxActiveMatches)
                    {
                        _metrics?.OnRejectedActiveMatches();
                        throw new InvalidOperationException("Máy chủ đang đủ trận hoạt động. Vui lòng thử lại sau.");
                    }
                    if (room.IsBotMode && room.AutoFillAllyBots) RefillCoopBots(room);
                    try { room.ValidateBeforeBegin(); }
                    catch (InvalidOperationException)
                    {
                        _metrics?.OnRejectedFormation();
                        throw;
                    }
                    int neededBots = room.Bots.Count();
                    int reservedBots = ReservedActiveBots();
                    if (neededBots > 0 && reservedBots + neededBots > _beta.MaxActiveBots)
                    {
                        _metrics?.OnRejectedBots();
                        throw new InvalidOperationException($"Máy chủ đã hết suất bot ({reservedBots}/{_beta.MaxActiveBots}, cần thêm {neededBots} bot). Vui lòng chờ trận khác kết thúc hoặc chuyển sang PvP toàn người.");
                    }
                    room.Begin(p.Id, now); Broadcast(room, NativeRoomWire.Selection(room, now)); Notify(); break;
                }
            case 215:
                {
                    int scene = r.Id(), tankId = r.Id(), container = r.Id(), type = r.U8(); r.End(); var room = NeedRoom(p);
                    if (scene != room.Id || type != room.RoomType || container != 0) throw new ArgumentException("Lượt chọn tank không khớp phòng.");
                    var tank = p.Profile.State.Tanks.SingleOrDefault(t => t.ContainerType == 0 && t.TankId == tankId) ?? throw new ArgumentException("Bạn không sở hữu tank này.");
                    room.Select(p.Id, Copy(tank), now); Broadcast(room, NativeRoomWire.Selected(room.Seat(p.Id))); Notify(); break;
                }
            case 614:
                {
                    int scene = r.Id(); r.End(); var room = NeedRoom(p);
                    if (scene != room.Id || room.Phase != "selecting") throw new ArgumentException("Lượt chốt tank không khớp phòng.");
                    NativeBattleSession.Preflight(room); room.Lock(p.Id); Broadcast(room, NativeRoomWire.Locked(room.Seat(p.Id)));
                    if (room.SelectionDone(now)) StartBattle(room, now); Notify(); break;
                }
            case 605:
                {
                    int scene = r.Id(); long account = r.U32(); int delay = r.Id(), loaded = r.Id(); r.End(); var room = NeedRoom(p);
                    if (scene != room.Id || account != p.Id || !_matches.TryGetValue(room.Id, out var match)) throw new ArgumentException("Tiến độ tải không thuộc trận của bạn.");
                    Broadcast(room, match.Loaded(account, delay, loaded)); break;
                }
            case 552:
                {
                    int scene = r.Id(); r.End(); var room = NeedRoom(p);
                    if (scene != room.Id || !_matches.TryGetValue(room.Id, out var match)) throw new ArgumentException("Không tìm thấy trận đang tải.");
                    foreach (long account in match.Enter(p.Id, now)) if (_peers.TryGetValue(account, out var peer))
                        PublishBatch(peer, match.Entry(account, visuals));
                    break;
                }
            case 501:
            case 503:
            case 510:
            case 514:
                {
                    var room = NeedRoom(p); if (!_matches.TryGetValue(room.Id, out var match)) throw new InvalidOperationException("Trận chưa bắt đầu.");
                    match.Input(p.Id, f.MessageId, r, now); PublishBattle(room, match); break;
                }
            case 613:
                {
                    r.End(); var room = RoomFor(p.Id);
                    if (room is null) { Publish(p, new(1017, [])); break; }
                    if (!_matches.TryGetValue(room.Id, out var match) || match.World?.Match?.Finished != true) throw new InvalidOperationException("Trận chưa có kết quả chính thức.");
                    Detach(p.Id); Notify(); break;
                }
            case 509:
                { int scene = r.Id(); r.End(); var room = NeedRoom(p); if (scene != room.Id) throw new ArgumentException("Scene không hợp lệ."); Detach(p.Id); Notify(); break; }
            case 60006: Extension(p, f.Payload, now); break;
            default: throw new ArgumentException($"Lệnh trận C{f.MessageId} chưa chuyển sang C#.");
        }
    }
    private void Extension(NativePeer peer, byte[] bytes, long now)
    {
        var r = new NativeReader(bytes); string text = r.String(4096); r.End();
        using var doc = JsonDocument.Parse(text); var data = doc.RootElement;
        if (data.ValueKind != JsonValueKind.Object || data.EnumerateObject().GroupBy(p => p.Name).Any(g => g.Count() > 1)) throw new ArgumentException("Gói phòng không hợp lệ.");
        string action = data.GetProperty("action").GetString() ?? "", request = data.GetProperty("request_id").GetString() ?? "";
        if (data.GetProperty("v").GetInt32() != 1 || request.Length is < 1 or > 64 || request.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')))
            throw new ArgumentException("Mã yêu cầu phòng không hợp lệ.");
        string[] fields = action switch
        {
            "status" or "subscribe" or "list" or "leave" or "rank_queue" or "rank_cancel" or "chat_invite" => [],
            "join" => ["code", "camp"],
            "ready" => ["ready"],
            "team" => ["camp", "account_id", "revision"],
            "kick" or "remove_bot" => ["slot", "expected_account_id", "revision"],
            "add_bot" => ["camp", "level", "revision"],
            "bot_policy" => ["camp", "bot_ai", "revision"],
            "bot_difficulty" => ["difficulty", "revision"],
            "room_config" => ["room_mode", "team_size", "revision"],
            "invite" => ["account_id", "camp", "revision"],
            "accept" or "decline" => ["invite_id"],
            "chat_history" => ["channel"],
            "chat_send" => ["channel", "text"],
            "chat_join_invite" => ["room_id"],
            _ => throw new ArgumentException("Thao tác phòng không hợp lệ.")
        };
        if (data.EnumerateObject().Any(p => p.Name is not ("v" or "action" or "request_id") && !fields.Contains(p.Name))) throw new ArgumentException("Gói phòng chứa trường không được phép.");
        string fingerprint = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        bool isChatAction = action is "chat_history" or "chat_send" or "chat_invite" or "chat_join_invite";
        if (peer.Requests.TryGetValue(request, out string? previous))
        {
            string? dupErr = previous == fingerprint ? null : "Mã yêu cầu đã dùng cho thao tác khác.";
            if (isChatAction)
                Publish(peer, ChatPushFrame(new { type = "reply", v = 1, request_id = request, action, ok = dupErr is null, room = PublicRoom(RoomFor(peer.Id)), error = dupErr is null ? null : new { code = "room_rejected", message = dupErr } }));
            else
                Publish(peer, Snapshot(peer, request, action, now, dupErr));
            return;
        }
        string? error = null;
        string? errorCode = null;
        bool shouldNotify = true;
        try
        {
            int Camp() => data.GetProperty("camp").GetInt32() is int camp && camp is 1 or 2 ? camp : throw new ArgumentException("Phe không hợp lệ.");
            long Target() => data.TryGetProperty("account_id", out var id) ? id.GetInt64() : peer.Id;
            MatchRoom Waiting(bool owner = false, bool revision = false)
            { var room = NeedRoom(peer); room.Waiting(); if (owner) room.RequireOwner(peer.Id); if (revision) room.RequireRevision(data.GetProperty("revision").GetInt64()); return room; }
            switch (action)
            {
                case "status": case "subscribe": case "list": break;
                case "join":
                    {
                        string code = data.GetProperty("code").GetString() ?? ""; if (code.Length != 6 || !code.All(char.IsAsciiDigit)) throw new ArgumentException("Mã phòng gồm 6 chữ số.");
                        Join(peer, _rooms.GetValueOrDefault(int.Parse(code, System.Globalization.CultureInfo.InvariantCulture)) ?? throw new ArgumentException("Không tìm thấy phòng."), data.TryGetProperty("camp", out _) ? Camp() : null); break;
                    }
                case "ready":
                    { var room = Waiting(); bool ready = data.GetProperty("ready").GetBoolean(); room.Ready(peer.Id, ready); Broadcast(room, NativeRoomWire.Operation(ready ? 2 : 3, peer.Id, 0)); break; }
                case "leave": Waiting(); Detach(peer.Id); break;
                case "team":
                    { var room = Waiting(revision: true); room.Move(peer.Id, Target(), Camp(), room.Revision); Broadcast(room, NativeRoomWire.Enter(room)); break; }
                case "kick":
                case "remove_bot":
                    {
                        var room = Waiting(true, true); int slot = data.GetProperty("slot").GetInt32();
                        var seat = slot is >= 0 and < 10 ? room.Seats[slot] : null;
                        if (seat is null || seat.Player.AccountId != data.GetProperty("expected_account_id").GetInt64()) throw new InvalidOperationException("Vị trí đã đổi người.");
                        if ((action == "remove_bot") != seat.Player.Bot || seat.Player.AccountId == peer.Id) throw new ArgumentException("Không thể xóa vị trí này.");
                        if (seat.Player.Bot) room.Remove(seat.Player.AccountId); else Detach(seat.Player.AccountId, true);
                        Broadcast(room, NativeRoomWire.Enter(room)); break;
                    }
                case "add_bot":
                    {
                        var room = Waiting(true, true);
                        if (room.IsPvpMode)
                        {
                            _metrics?.OnRejectedFormation();
                            throw new InvalidOperationException("Phòng PvP toàn người không dùng bot.");
                        }
                        int camp = Camp(), level = data.GetProperty("level").GetInt32(); if (level is < 1 or > 6) throw new ArgumentException("Cấp bot không hợp lệ.");
                        if (room.EmptySlot(camp, false, room.MaxSlotsPerCamp) < 0) throw new InvalidOperationException($"Phe đã đủ {room.MaxSlotsPerCamp} vị trí.");
                        room.Add(Bot(room, level, camp), camp); Broadcast(room, NativeRoomWire.Enter(room)); break;
                    }
                case "room_config":
                    {
                        var room = Waiting(true, true);
                        string nextMode = data.GetProperty("room_mode").GetString() ?? "";
                        int nextSize = data.GetProperty("team_size").GetInt32();
                        if (nextMode is not ("pvp" or "bot")) throw new ArgumentException("Chế độ phòng phải là pvp hoặc bot.");
                        if (nextSize is < 1 or > 5) throw new ArgumentException("Đội hình phải từ 1v1 đến 5v5.");
                        var humans = room.Humans.OrderBy(s => s.Player.Joined).ThenBy(s => s.Slot).ToArray();
                        if (nextMode == "bot")
                        {
                            int maxBotHumans = _beta.EffectiveMaxHumansPerBotRoom;
                            if (humans.Length > maxBotHumans)
                            {
                                _metrics?.OnRejectedRoomCapacity();
                                throw new InvalidOperationException($"Phòng đấu bot tối đa {maxBotHumans} người chơi.");
                            }
                            if (nextSize < humans.Length)
                            {
                                _metrics?.OnRejectedFormation();
                                throw new InvalidOperationException($"Không thể thu nhỏ xuống {nextSize}v{nextSize} khi phòng đang có {humans.Length} người.");
                            }
                            room.RoomMode = "bot";
                            room.TeamSize = nextSize;
                            room.AutoFillTeamSize = nextSize;
                            room.ClearBots();
                            for (int i = 0; i < room.Seats.Length; i++) room.Seats[i] = null;
                            for (int i = 0; i < humans.Length; i++)
                            {
                                humans[i].Slot = i;
                                room.Seats[i] = humans[i];
                            }
                            RefillCoopBots(room);
                            room.Changed(true);
                        }
                        else
                        {
                            int maxPvpHumans = Math.Min(_beta.EffectiveMaxHumansPerPvpRoom, nextSize * 2);
                            if (humans.Length > maxPvpHumans)
                            {
                                _metrics?.OnRejectedRoomCapacity();
                                throw new InvalidOperationException($"Đội hình PvP {nextSize}v{nextSize} tối đa {maxPvpHumans} người chơi.");
                            }
                            room.RoomMode = "pvp";
                            room.TeamSize = nextSize;
                            room.AutoFillTeamSize = 0;
                            room.ClearBots();
                            for (int i = 0; i < room.Seats.Length; i++) room.Seats[i] = null;
                            int c1 = 0, c2 = 0;
                            foreach (var h in humans)
                            {
                                bool preferCamp2 = h.Camp == 2 && c2 < nextSize;
                                int slot = preferCamp2 ? 5 + c2++ : (c1 < nextSize ? c1++ : 5 + c2++);
                                h.Slot = slot;
                                room.Seats[slot] = h;
                            }
                            room.Changed(true);
                        }
                        Broadcast(room, NativeRoomWire.Enter(room)); break;
                    }
                case "bot_policy":
                    {
                        var room = Waiting(true, true); int camp = Camp(); string policy = data.GetProperty("bot_ai").GetString() ?? "";
                        if (policy is not ("legacy" or "elite_v1")) throw new ArgumentException("AI bot không hợp lệ."); room.Policies[camp.ToString(System.Globalization.CultureInfo.InvariantCulture)] = policy; room.Changed(true); break;
                    }
                case "bot_difficulty":
                    {
                        var room = Waiting(true, true); string difficulty = data.GetProperty("difficulty").GetString() ?? "";
                        if (!SourcePvpBotDifficulty.IsValid(difficulty)) throw new ArgumentException("Độ khó bot không hợp lệ."); room.BotDifficulty = difficulty; room.Changed(true); break;
                    }
                case "invite":
                    {
                        var room = Waiting(true); long target = Target();
                        if (target == peer.Id || !_peers.TryGetValue(target, out var recipient) || !recipient.Connected || RoomFor(target) is not null) throw new InvalidOperationException("Người chơi đang bận.");
                        int slot = room.JoinSlot(data.TryGetProperty("camp", out _) ? Camp() : null);
                        if (!_invites.Values.Any(i => i.RoomId == room.Id && i.To == target))
                        {
                            if (_invites.Values.Count(i => i.To == target) >= 10) throw new InvalidOperationException("Người chơi có quá nhiều lời mời.");
                            string id = "inv-" + Guid.NewGuid().ToString("N"); _invites.Add(id, new(id, room.Id, peer.Id, target, recipient.Generation, peer.Profile.State.Name, slot < 5 ? 1 : 2, checked(now + 60000)));
                        }
                        break;
                    }
                case "accept":
                case "decline":
                    {
                        string id = data.GetProperty("invite_id").GetString() ?? "";
                        if (!_invites.TryGetValue(id, out var invite) || invite.To != peer.Id || invite.Generation != peer.Generation || invite.Expires <= now) throw new InvalidOperationException("Lời mời hết hạn hoặc không thuộc phiên này.");
                        if (action == "accept") Join(peer, _rooms[invite.RoomId], invite.Camp); _invites.Remove(id); break;
                    }
                case "chat_history":
                    {
                        shouldNotify = false;
                        string channel = data.GetProperty("channel").GetString() ?? "";
                        if (channel == "lobby")
                        {
                            if (IsInActiveMatchOrSelection(peer.Id))
                                throw new InvalidOperationException("Không thể mở chat khi đang chọn tank hoặc trong trận.");
                            PushLobbyChatHistory(peer);
                        }
                        else if (channel == "room")
                        {
                            var room = Waiting();
                            PushRoomChatHistory(peer, room.Id);
                        }
                        else throw new ArgumentException("Kênh chat không hợp lệ.");
                        break;
                    }
                case "chat_send":
                    {
                        shouldNotify = false;
                        string channel = data.GetProperty("channel").GetString() ?? "";
                        if (channel is not ("lobby" or "room")) throw new ArgumentException("Kênh chat không hợp lệ.");
                        string cleanText = NativeChatRules.NormalizeAndValidateText(data.GetProperty("text").GetString());
                        if (channel == "lobby" && IsInActiveMatchOrSelection(peer.Id))
                            throw new InvalidOperationException("Không thể gửi chat sảnh khi đang chọn tank hoặc trong trận.");
                        MatchRoom? targetRoom = null;
                        if (channel == "room")
                        {
                            targetRoom = RoomFor(peer.Id) ?? throw new InvalidOperationException("Bạn chưa ở trong phòng.");
                            if (targetRoom.Phase != "waiting")
                                throw new ChatValidationException("CH-10", "Phòng đã bắt đầu trận đấu.");
                        }

                        string userKey = peer.Profile.Username;
                        if (_lastChatAt.TryGetValue(userKey, out long prevChatAt) && now - prevChatAt < NativeChatRules.ChatCooldownMs)
                            throw new ChatValidationException("CH-03", "Bạn gửi tin quá nhanh. Vui lòng chờ vài giây.");

                        _lastChatAt[userKey] = now;
                        var msg = new ChatMessageItem(
                            $"msg-{++_chatSeq}",
                            channel,
                            "text",
                            targetRoom?.Id,
                            peer.Id,
                            NativeChatRules.SenderDisplayName(peer.Profile),
                            cleanText,
                            now);

                        if (channel == "lobby")
                        {
                            _lobbyChat.Add(msg);
                            BroadcastLobbyChat(msg);
                        }
                        else
                        {
                            if (!_roomChats.TryGetValue(targetRoom!.Id, out var buf))
                                _roomChats[targetRoom.Id] = buf = new(NativeChatRules.HistoryCapacity);
                            buf.Add(msg);
                            BroadcastRoomChat(targetRoom, msg);
                        }
                        break;
                    }
                case "chat_invite":
                    {
                        shouldNotify = false;
                        var room = RoomFor(peer.Id) ?? throw new ChatValidationException("CH-08", "Phòng không còn tồn tại hoặc đã giải tán.");
                        if (room.Phase != "waiting")
                            throw new ChatValidationException("CH-10", "Phòng đã bắt đầu trận đấu.");
                        if (room.Owner != peer.Id)
                            throw new ChatValidationException("CH-04", "Chỉ chủ phòng mới có thể gửi lời mời ra sảnh.");
                        if (room.HasPassword)
                            throw new ChatValidationException("CH-07", "Phòng có mật khẩu không hỗ trợ gửi lời mời công khai ra sảnh.");
                        int maxHumans = MaxHumansFor(room);
                        int currentHumans = room.Humans.Count();
                        if (currentHumans >= maxHumans)
                            throw new ChatValidationException("CH-06", "Phòng đã đủ người, không thể gửi thêm lời mời.");

                        string hostKey = peer.Profile.Username;
                        if ((_lastRoomInviteAt.TryGetValue(room.Id, out long prevRoomInv) && now - prevRoomInv < NativeChatRules.InviteCooldownMs) ||
                            (_lastHostInviteAt.TryGetValue(hostKey, out long prevHostInv) && now - prevHostInv < NativeChatRules.InviteCooldownMs))
                            throw new ChatValidationException("CH-05", "Vui lòng chờ 10 giây trước khi gửi lời mời tiếp theo.");

                        _lastRoomInviteAt[room.Id] = now;
                        _lastHostInviteAt[hostKey] = now;

                        var card = new ChatInviteCard(
                            room.Id,
                            room.Name,
                            room.MapId,
                            MapDisplayName(room.MapId),
                            NativeChatRules.ModeLabel(room),
                            room.RoomMode,
                            room.TeamSize is >= 1 and <= 5 ? room.TeamSize : room.MaxSlotsPerCamp,
                            currentHumans,
                            maxHumans);
                        string hostName = NativeChatRules.SenderDisplayName(peer.Profile);
                        var msg = new ChatMessageItem(
                            $"inv-{++_chatSeq}",
                            "lobby",
                            "invite",
                            room.Id,
                            peer.Id,
                            hostName,
                            $"{hostName} mời vào phòng #{room.Id} ({card.MapName} · {card.ModeLabel})",
                            now,
                            card);
                        _lobbyChat.Add(msg);
                        BroadcastLobbyChat(msg);
                        break;
                    }
                case "chat_join_invite":
                    {
                        if (RoomFor(peer.Id) is not null)
                            throw new InvalidOperationException("Hãy rời phòng hiện tại trước.");
                        int roomId = data.GetProperty("room_id").GetInt32();
                        if (!_rooms.TryGetValue(roomId, out var room))
                            throw new ChatValidationException("CH-08", "Phòng không còn tồn tại hoặc đã giải tán.");
                        if (room.Phase != "waiting")
                            throw new ChatValidationException("CH-10", "Phòng đã bắt đầu trận đấu.");
                        if (room.HasPassword)
                            throw new ChatValidationException("CH-07", "Phòng có mật khẩu không hỗ trợ gửi lời mời công khai ra sảnh.");
                        if (room.Humans.Count() >= MaxHumansFor(room))
                            throw new ChatValidationException("CH-09", "Phòng đã đầy người chơi.");
                        Join(peer, room, null);
                        break;
                    }
                default: throw new ArgumentException("Ghép hạng và thao tác này chưa chuyển xong.");
            }
            peer.Requests[request] = fingerprint;
            if (peer.Requests.Count > 128) peer.Requests.Remove(peer.Requests.Keys.First());
        }
        catch (ChatValidationException ce) { error = ce.Message; errorCode = ce.Code; }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or UnauthorizedAccessException or KeyNotFoundException or FormatException or OverflowException) { error = e.Message; }
        if (isChatAction)
        {
            Publish(peer, ChatPushFrame(new
            {
                type = "reply",
                v = 1,
                request_id = request,
                action,
                ok = error is null,
                room = PublicRoom(RoomFor(peer.Id)),
                server_time_ms = now,
                error = error is null ? null : new { code = errorCode ?? "room_rejected", message = error }
            }));
        }
        else
        {
            Publish(peer, Snapshot(peer, request, action, now, error, errorCode));
        }
        if (shouldNotify) Notify();
    }
}
