namespace BangBang.Domain;

// Source: multiplayer_rooms.py. Process coordination/IO live in Application.
// A room never accepts combat stats or ownership from a client.
public sealed record RoomPlayer(long AccountId, string Name, int AvatarId, OwnedTank Tank, long Joined, bool Bot = false, int MilitaryStars = 0, int DecorateId = 0);
public sealed class RoomSeat(RoomPlayer player, int slot, bool ready)
{
    public RoomPlayer Player { get; set; } = player;
    public int Slot { get; set; } = slot;
    public int Camp => Slot < 5 ? 1 : 2;
    public bool Ready { get; set; } = ready;
    public bool Connected { get; set; } = true;
}
public sealed class MatchRoom(int id, string name, int mapId, int mode, int roomType, long owner)
{
    public int Id { get; } = id;
    public string Name { get; } = name;
    public int MapId { get; } = mapId;
    public int Mode { get; } = mode;
    public int RoomType { get; } = roomType;
    public long Owner { get; private set; } = owner;
    public long Revision { get; private set; } = 1;
    public string Phase { get; private set; } = "waiting";
    public long SelectionDeadline { get; private set; }
    public RoomSeat?[] Seats { get; } = new RoomSeat?[10];
    public HashSet<long> Locked { get; } = [];
    public Dictionary<string, string> Policies { get; } = new() { ["1"] = "legacy", ["2"] = "legacy" };
    /// <summary>"pvp" (human-only) or "bot" (co-op same-team vs bots).</summary>
    public string RoomMode { get; set; } = "pvp";
    /// <summary>Target per-side team size (1..5 for 1v1..5v5; 0 = legacy flexible PvP).</summary>
    public int TeamSize { get; set; }
    public bool IsBotMode => string.Equals(RoomMode, "bot", StringComparison.Ordinal);
    public bool IsPvpMode => !IsBotMode;
    public int AutoFillTeamSize { get; set; }
    public bool AutoFillAllyBots
    {
        get => AutoFillTeamSize > 0;
        set => AutoFillTeamSize = value ? 5 : 0;
    }
    public string BotDifficulty { get; set; } = "normal";
    public bool HasPassword { get; set; }
    public IEnumerable<RoomSeat> Occupied => Seats.OfType<RoomSeat>();
    public IEnumerable<RoomSeat> Humans => Occupied.Where(s => !s.Player.Bot);
    public IEnumerable<RoomSeat> Bots => Occupied.Where(s => s.Player.Bot);
    public RoomSeat Seat(long account) => Occupied.SingleOrDefault(s => s.Player.AccountId == account)
        ?? throw new ArgumentException("Bạn không thuộc phòng này.");
    public void Waiting() { if (Phase != "waiting") throw new InvalidOperationException("Phòng đã bắt đầu chọn tank hoặc vào trận."); }
    public void RequireOwner(long account) { if (Owner != account) throw new UnauthorizedAccessException("Chỉ chủ phòng được thực hiện thao tác này."); }
    public void RequireRevision(long revision) { if (Revision != revision) throw new InvalidOperationException("Vị trí đã thay đổi. Hãy kiểm tra lại phòng."); }
    public void Changed(bool resetReady = false)
    {
        Revision++;
        if (resetReady) foreach (var human in Humans) human.Ready = human.Player.AccountId == Owner;
    }
    public int MaxSlotsPerCamp => TeamSize is >= 1 and <= 5 ? TeamSize : 5;
    public int EmptySlot(int camp, bool replaceBot = false, int? maxPerCamp = null)
    {
        if (camp is not (1 or 2)) throw new ArgumentException("Phe phải là 1 hoặc 2.");
        int cap = Math.Clamp(maxPerCamp ?? 5, 1, 5);
        int start = camp == 1 ? 0 : 5;
        for (int i = start; i < start + cap; i++) if (Seats[i] is null) return i;
        if (replaceBot) for (int i = start + cap - 1; i >= start; i--) if (Seats[i]?.Player.Bot == true) return i;
        return -1;
    }
    public int JoinSlot(int? camp = null)
    {
        if (IsBotMode)
        {
            if (camp == 2) throw new InvalidOperationException("Phòng cùng phe đấu bot chỉ cho người chơi ở Phe 1.");
            int cap = Math.Clamp(TeamSize > 0 ? TeamSize : (AutoFillTeamSize > 0 ? AutoFillTeamSize : 5), 1, 5);
            int slot = EmptySlot(1, replaceBot: true, maxPerCamp: cap);
            if (slot < 0) throw new InvalidOperationException($"Phòng đấu bot {cap}v{cap} đã đủ người chơi ở Phe 1.");
            return slot;
        }
        int pvpCap = MaxSlotsPerCamp;
        if (camp is not null)
        {
            int slot = EmptySlot(camp.Value, replaceBot: true, maxPerCamp: pvpCap);
            if (slot < 0) throw new InvalidOperationException($"Phe {camp.Value} đã đủ {pvpCap} vị trí.");
            return slot;
        }
        if (AutoFillTeamSize > 0)
        {
            int cap = Math.Clamp(AutoFillTeamSize, 1, 5);
            for (int i = 0; i < cap; i++)
                if (Seats[i] is null) return i;
            for (int i = cap - 1; i >= 0; i--)
                if (Seats[i]!.Player.Bot) return i;
        }
        var camps = new[] { 1, 2 }.OrderBy(c => Humans.Count(s => s.Camp == c)).ThenBy(c => Occupied.Count(s => s.Camp == c)).ThenBy(c => c);
        foreach (int candidate in camps) { int slot = EmptySlot(candidate, replaceBot: true, maxPerCamp: pvpCap); if (slot >= 0) return slot; }
        throw new InvalidOperationException("Phòng đã đủ người chơi.");
    }
    private static int NeedSlot(int slot) => slot >= 0 ? slot : throw new InvalidOperationException("Phe này đã đủ vị trí.");
    public void Add(RoomPlayer player, int? camp = null)
    {
        Waiting();
        if (Occupied.Any(s => s.Player.AccountId == player.AccountId)) throw new InvalidOperationException("Nhân vật đã ở trong phòng.");
        int slot = player.Bot ? NeedSlot(EmptySlot(camp ?? 2, false, MaxSlotsPerCamp)) : JoinSlot(camp);
        Seats[slot] = new(player, slot, player.Bot || player.AccountId == Owner); Changed(true);
    }
    public void Move(long actor, long target, int camp, long revision)
    {
        Waiting(); RequireRevision(revision); if (actor != target) RequireOwner(actor);
        var seat = Seat(target); if (seat.Player.Bot) throw new ArgumentException("Lệnh đổi phe chỉ dùng cho người chơi.");
        if (IsBotMode && camp == 2) throw new InvalidOperationException("Phòng cùng phe đấu bot không hỗ trợ đổi sang phe bot.");
        if (seat.Camp == camp) return;
        int slot = EmptySlot(camp, replaceBot: true, maxPerCamp: MaxSlotsPerCamp);
        if (slot < 0) throw new InvalidOperationException($"Phe {camp} đã đủ {MaxSlotsPerCamp} vị trí.");
        Seats[seat.Slot] = null; seat.Slot = slot; Seats[slot] = seat; Changed(true);
    }
    public void ClearBots()
    {
        for (int i = 0; i < Seats.Length; i++)
            if (Seats[i]?.Player.Bot == true) Seats[i] = null;
    }
    public void Remove(long target)
    {
        var seat = Seat(target); Seats[seat.Slot] = null; Locked.Remove(target);
        if (target == Owner) Owner = Humans.OrderBy(s => s.Player.Joined).ThenBy(s => s.Slot).FirstOrDefault()?.Player.AccountId ?? 0;
        Changed(true);
    }
    public void Ready(long account, bool value) { Waiting(); Seat(account).Ready = value; Changed(); }
    public void ValidateBeforeBegin()
    {
        Waiting();
        if (IsPvpMode)
        {
            if (Bots.Any())
                throw new InvalidOperationException("Phòng PvP toàn người không được có bot.");
            int c1 = Humans.Count(s => s.Camp == 1);
            int c2 = Humans.Count(s => s.Camp == 2);
            if (TeamSize is >= 1 and <= 5)
            {
                if (c1 != TeamSize || c2 != TeamSize)
                    throw new InvalidOperationException($"Phòng PvP {TeamSize}v{TeamSize} cần đủ {TeamSize} người mỗi phe (hiện {c1} vs {c2}).");
            }
            else if (c1 < 1 || c1 != c2)
            {
                throw new InvalidOperationException($"Phòng PvP cần chia đều số người thật ở hai phe (hiện {c1} vs {c2}).");
            }
        }
        else
        {
            int humanCount = Humans.Count();
            int camp2Humans = Humans.Count(s => s.Camp == 2);
            if (humanCount is < 1 or > 5 || camp2Humans > 0)
                throw new InvalidOperationException("Phòng cùng phe đấu bot chỉ hỗ trợ 1–5 người thật ở cùng Phe 1.");
            int targetSize = TeamSize is >= 1 and <= 5
                ? TeamSize
                : Math.Max(Occupied.Count(s => s.Camp == 1), Occupied.Count(s => s.Camp == 2));
            if (humanCount == 1 && targetSize != 1)
                throw new InvalidOperationException("1 người chỉ được đấu bot 1v1 (1 bot). Hãy chọn đội hình 1v1 hoặc mời thêm bạn bè.");
            if (humanCount == 2 && targetSize != 2)
                throw new InvalidOperationException("2 người chỉ được đấu bot 2v2 (2 bot). Hãy chọn đội hình 2v2 hoặc mời thêm bạn bè.");
            if (humanCount >= 3 && (targetSize < humanCount || targetSize > 5))
                throw new InvalidOperationException($"Với {humanCount} người chơi, hãy chọn đội hình từ {humanCount}v{humanCount} đến 5v5.");
            int c1Total = Occupied.Count(s => s.Camp == 1);
            int c2Total = Occupied.Count(s => s.Camp == 2);
            int c2Bots = Bots.Count(s => s.Camp == 2);
            if (c1Total != targetSize || c2Total != targetSize || c2Bots != targetSize)
                throw new InvalidOperationException($"Đội hình đấu bot {targetSize}v{targetSize} chưa đủ xe ({c1Total} vs {c2Total}).");
        }
        if (Humans.Any(s => !s.Connected || !s.Ready))
            throw new InvalidOperationException("Hãy chờ tất cả người chơi sẵn sàng.");
    }
    public void Begin(long account, long now)
    {
        Waiting(); RequireOwner(account);
        ValidateBeforeBegin();
        Phase = "selecting"; SelectionDeadline = checked(now + 60_000); Locked.Clear();
        foreach (var human in Humans) human.Ready = false; Changed();
    }
    public void Select(long account, OwnedTank tank, long now)
    {
        if (Phase != "selecting" || Locked.Contains(account) || now >= SelectionDeadline) throw new InvalidOperationException("Lượt chọn tank đã khóa.");
        var seat = Seat(account); seat.Player = seat.Player with { Tank = tank }; Changed();
    }
    public void Lock(long account)
    {
        if (Phase != "selecting") throw new InvalidOperationException("Phòng không ở bước chọn tank.");
        if (Locked.Add(account)) { Seat(account).Ready = true; Changed(); }
    }
    public bool SelectionDone(long now) => Phase == "selecting" && (now >= SelectionDeadline || Humans.All(s => Locked.Contains(s.Player.AccountId)));
    public void Start(long now)
    {
        if (!SelectionDone(now)) throw new InvalidOperationException("Chưa hoàn tất chọn tank.");
        Phase = "battle"; Changed();
    }
    public void End()
    {
        Phase = "waiting"; SelectionDeadline = 0; Locked.Clear(); Changed(true);
    }
    public IReadOnlyDictionary<long, int> RuntimeIds() => Occupied.OrderBy(s => s.Player.AccountId != Owner).ThenBy(s => s.Slot)
        .Select((s, i) => (s.Player.AccountId, Id: i + 1)).ToDictionary(x => x.AccountId, x => x.Id);
}
