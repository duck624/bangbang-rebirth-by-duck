using System.Collections.Concurrent;
using System.Numerics;
using System.Threading.Channels;
using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

public sealed class MatchSession
{
    private readonly Channel<(string User, InputMessage Input)> _inputs = Channel.CreateBounded<(string, InputMessage)>(
        new BoundedChannelOptions(256) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
    private readonly ConcurrentDictionary<Guid, Channel<MatchView>> _subscribers = new();
    private readonly Dictionary<string, int> _actors;
    private readonly TrainingMatch _simulation;
    private readonly string _roomId;
    private MatchView _latest;
    public MatchSession(string roomId, IReadOnlyList<(string User, TankDefinition Tank)> members)
    {
        _roomId = roomId;
        _actors = members.Select((m, i) => (m.User, Id: i + 1)).ToDictionary(x => x.User, x => x.Id, StringComparer.Ordinal);
        _simulation = new(members.Select(m => (m.User, m.Tank)).ToArray(), members[0].Tank);
        _latest = Snapshot();
    }
    public MatchView Latest => Volatile.Read(ref _latest);
    public bool IsMember(string user) => _actors.ContainsKey(user);
    public bool Enqueue(string user, InputMessage input) => IsMember(user) && _inputs.Writer.TryWrite((user, input));
    public (Guid Id, ChannelReader<MatchView> Reader) Subscribe()
    {
        var channel = Channel.CreateBounded<MatchView>(new BoundedChannelOptions(1)
        {
            SingleReader = true,
            FullMode = BoundedChannelFullMode.DropOldest
        });
        Guid id = Guid.NewGuid(); _subscribers[id] = channel; channel.Writer.TryWrite(Latest);
        return (id, channel.Reader);
    }
    public void Unsubscribe(Guid id) { if (_subscribers.TryRemove(id, out var channel)) channel.Writer.TryComplete(); }
    public void Step()
    {
        // Bounded per-tick budget. Work cannot grow without limit from a noisy socket.
        for (int i = 0; i < 256 && _inputs.Reader.TryRead(out var command); i++)
            _simulation.Apply(_actors[command.User], new(command.Input.Sequence,
                new Vector2(command.Input.MoveX, command.Input.MoveY), command.Input.Fire,
                new Vector2(command.Input.AimX, command.Input.AimY)));
        _simulation.Step();
        var snapshot = Snapshot(); Volatile.Write(ref _latest, snapshot);
        foreach (var channel in _subscribers.Values) channel.Writer.TryWrite(snapshot);
    }
    private MatchView Snapshot() => new("snapshot", _roomId, _simulation.Tick, _simulation.TimeMs,
        _simulation.Finished ? "finished" : "running",
        _simulation.Actors.Select(a => new ActorView(a.Id, a.Name, a.Tank.Id, a.Position.X, a.Position.Y,
            a.Hp, a.Tank.Stats.Hp, a.Tank.Stats.Attack, a.NextFireAt, a.Bot)).ToArray(),
        _simulation.Events.Select(e => new ShotView(e.Id, e.Owner, e.Start.X, e.Start.Y, e.Target.X, e.Target.Y, e.Damage)).ToArray());
}

public sealed class RoomRegistry(IContentRepository content)
{
    private sealed class Room(string id, string host)
    {
        public string Id { get; } = id;
        public string Host { get; } = host;
        public Dictionary<string, int> Members { get; } = new(StringComparer.Ordinal);
        public MatchSession? Match;
        public DateTimeOffset Touched = DateTimeOffset.UtcNow;
    }
    private readonly object _gate = new();
    private readonly Dictionary<string, Room> _rooms = new(StringComparer.Ordinal);
    private static RoomView View(Room r) => new(r.Id, r.Host, r.Match is null ? "waiting" : r.Match.Latest.Phase,
        r.Members.Select(x => new MemberView(x.Key, x.Value)).ToArray());
    public (bool InRoom, bool Running) Presence(string user)
    {
        lock (_gate)
        {
            var room = _rooms.Values.FirstOrDefault(r => r.Members.ContainsKey(user));
            return (room is not null, room?.Match is not null && room.Match.Latest.Phase == "running");
        }
    }
    public RoomView Create(string user, int tank)
    {
        RequireTrainingTank(tank);
        lock (_gate)
        {
            Prune();
            if (_rooms.Count >= 32) throw new InvalidOperationException("Máy chủ đã đủ phòng.");
            if (_rooms.Values.Any(r => r.Members.ContainsKey(user))) throw new InvalidOperationException("Rời phòng hiện tại trước.");
            string id; do id = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4)); while (_rooms.ContainsKey(id));
            var room = new Room(id, user); room.Members[user] = tank; _rooms.Add(id, room); return View(room);
        }
    }
    public RoomView Join(string id, string user, int tank)
    {
        RequireTrainingTank(tank);
        lock (_gate)
        {
            var room = Find(id);
            if (room.Members.ContainsKey(user)) return View(room);
            if (room.Match is not null || room.Members.Count >= 2) throw new InvalidOperationException("Phòng đã bắt đầu hoặc đủ người.");
            if (_rooms.Values.Any(r => r.Members.ContainsKey(user))) throw new InvalidOperationException("Rời phòng hiện tại trước.");
            room.Members.Add(user, tank); room.Touched = DateTimeOffset.UtcNow; return View(room);
        }
    }
    public RoomView Get(string id, string user) { lock (_gate) { var r = FindMember(id, user); r.Touched = DateTimeOffset.UtcNow; return View(r); } }
    public RoomView Start(string id, string user)
    {
        lock (_gate)
        {
            var r = FindMember(id, user);
            if (r.Host != user) throw new UnauthorizedAccessException("Chỉ chủ phòng được bắt đầu.");
            if (r.Match is not null) throw new InvalidOperationException("Trận đang tồn tại.");
            r.Match = new(r.Id, r.Members.Select(x => (x.Key, content.GetTank(x.Value))).ToArray()); return View(r);
        }
    }
    public RoomView Rematch(string id, string user)
    {
        lock (_gate)
        {
            var r = FindMember(id, user);
            if (r.Host != user) throw new UnauthorizedAccessException("Chỉ chủ phòng được đấu lại.");
            if (r.Match?.Latest.Phase != "finished") throw new InvalidOperationException("Trận chưa kết thúc.");
            r.Match = null; return View(r);
        }
    }
    public void Leave(string id, string user)
    {
        lock (_gate)
        {
            var r = FindMember(id, user);
            if (r.Host == user) _rooms.Remove(id);
            else { r.Members.Remove(user); r.Match = null; }
        }
    }
    public MatchSession Match(string id, string user)
    { lock (_gate) return FindMember(id, user).Match ?? throw new InvalidOperationException("Trận chưa bắt đầu."); }
    public IReadOnlyList<MatchSession> ActiveMatches()
    { lock (_gate) return _rooms.Values.Where(r => r.Match is not null).Select(r => r.Match!).ToArray(); }
    private void RequireTrainingTank(int id)
    { if (!content.GetTank(id).TrainingEnabled) throw new InvalidOperationException("Tank chưa port chiến đấu; hiện chỉ mở lab Zoro/Ichigo."); }
    private Room Find(string id) => _rooms.TryGetValue(id, out var r) ? r : throw new KeyNotFoundException("Không tìm thấy phòng.");
    private Room FindMember(string id, string user)
    { var r = Find(id); return r.Members.ContainsKey(user) ? r : throw new UnauthorizedAccessException("Bạn không ở trong phòng."); }
    private void Prune()
    { foreach (var id in _rooms.Where(x => x.Value.Touched < DateTimeOffset.UtcNow.AddHours(-2)).Select(x => x.Key).ToArray()) _rooms.Remove(id); }
}
