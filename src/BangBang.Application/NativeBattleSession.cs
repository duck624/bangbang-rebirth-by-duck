using System.Security.Cryptography;
using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

/// <summary>Load barrier / actor binding for explicitly accepted source maps.
/// Deliberately refuses every unported kit, AI and PK/PvE controller instead of substituting mechanics.</summary>
public sealed class NativeBattleSession
{
    private readonly Dictionary<long, int> _bindings;
    private readonly Dictionary<long, int> _loaded = [];
    private readonly HashSet<long> _entered = [];
    private readonly IReadOnlyList<SourceActorInfo> _actors;
    private readonly SourceCombatData _data;
    private readonly SourceMapDefinition _map;
    public SourceBattleArena? World { get; private set; }
    public int SceneId { get; }
    public long Created { get; }
    public long StartSeconds { get; private set; }
    public bool Running => World is not null;
    public IReadOnlyCollection<long> Accounts => _bindings.Keys;
    public static IReadOnlyList<int> MapIds { get; } = Array.AsReadOnly(new[] { 1, 4, 7, 9, 10, 12, 14, 17, 18, 19, 20, 21, 30, 34, 35, 36, 37, 40, 50, 70, 101, 169, 170 });
    public static bool KitReady(int id) => SourceKitRegistry.Ready(id);
    public NativeBattleSession(MatchRoom room, IReadOnlyDictionary<long, PlayerProfileSnapshot> profiles, ISourceMaps maps,
        SourceCombatData data, FrozenBuildRules builds, long now)
    {
        Preflight(room); SceneId = room.Id; Created = now; _data = data; _map = maps.Get(room.MapId);
        _bindings = new(room.RuntimeIds());
        var map = new SourceBattleMap(_map);
        var indexes = room.Humans.GroupBy(s => s.Camp).SelectMany(g => g.OrderBy(s => s.Slot).Select((s, i) => (s.Player.AccountId, Index: i))).ToDictionary(p => p.AccountId, p => p.Index);
        _actors = room.Humans.Select(seat =>
        {
            var state = profiles[seat.Player.AccountId].State; var tank = seat.Player.Tank;
            return new SourceActorInfo(_bindings[seat.Player.AccountId], seat.Player.AccountId, seat.Player.Name, tank.TankId, tank.Level, seat.Camp,
                map.Spawn(seat.Camp, indexes[seat.Player.AccountId]), tank.StrengthenLevel, true, builds.Crystals(state, tank), builds.Military(FrozenBuildRules.CountStars(state.Tanks)), SpawnIndex: indexes[seat.Player.AccountId]);
        }).ToArray();
    }
    public static void Preflight(MatchRoom room)
    {
        if (!MapIds.Contains(room.MapId) || room.Occupied.Any(s => s.Player.Bot) || !room.Humans.All(s => KitReady(s.Player.Tank.TankId)))
            throw new InvalidOperationException("Map/chế độ hoặc AI bot còn đang chuyển tiếp. Hiện mở 22 map PvP cho người với người; map101 chỉ kiểm backend. Không dùng luật giả thay cho phần chưa chuyển.");
        if (room.Occupied.Count() < 2 || room.Humans.GroupBy(s => s.Camp).Count() != 2) throw new InvalidOperationException("Mỗi phe cần ít nhất một người chơi.");
        if (room.MapId == 101 && room.Occupied.Count() != 2) throw new InvalidOperationException("Map101 chỉ dành cho hai người kiểm backend.");
    }
    public int ActorId(long account) => _bindings.GetValueOrDefault(account) is int id && id > 0 ? id : throw new UnauthorizedAccessException("Bạn không thuộc trận này.");
    public SixcubeFrame Loaded(long account, int delay, int loaded)
    {
        ActorId(account); if (delay is < 0 or > 60000 || loaded is < 0 or > 100) throw new ArgumentException("Tiến độ tải map không hợp lệ.");
        _loaded[account] = loaded; using var w = new NativeWriter(); return new(1709, w.U32(account).U32(delay).U32(loaded).Bytes());
    }
    public IReadOnlyList<long> Enter(long account, long now)
    {
        ActorId(account);
        if (_loaded.GetValueOrDefault(account) != 100) throw new InvalidOperationException("Hãy tải xong map trước khi vào trận.");
        _entered.Add(account);
        if (World is not null) return [account];
        if (_entered.Count != _bindings.Count) return [];
        var world = new SourceBattleArena(new(_map), _data, _actors, now, SourceKitRegistry.Create,
            () => RandomNumberGenerator.GetInt32(1 << 24) / (double)(1 << 24),
            _map.Id == 101 ? null : a => new SourcePkController(a, _map.Script!.Flags, _map.Script.Portals, installObjects: true));
        world.Drain(); World = world; StartSeconds = now / 1000; return _bindings.Keys.ToArray();
    }
    public void Reconnecting(long account) { ActorId(account); _loaded.Remove(account); _entered.Remove(account); }
    public IReadOnlyList<SixcubeFrame> Entry(long account)
    {
        var world = World ?? throw new InvalidOperationException("Đang chờ người chơi còn lại tải map.");
        var packets = NativeBattlePresentation.Entry(world, ActorId(account), StartSeconds, SceneId).ToList();
        // Local adapter completion marker for the existing HTML5 renderer. No scoreboard/result is fabricated.
        // The legacy Python map101 entry predates the HTML5 object's-ready barrier and has no static NPC list.
        if (_map.Id == 101) { using var marker = new NativeWriter(); packets.Add(new(1561, marker.U16(0).Bytes())); }
        return packets;
    }
    public void Leave(long account)
    {
        int id = ActorId(account); if (World?.Actor(id) is { } actor) { actor.InRoom = false; actor.Motion = null; }
        _entered.Remove(account); _loaded.Remove(account);
    }
    public void Input(long account, ushort message, NativeReader reader, long now)
    {
        int actor = ActorId(account); var world = World;
        if (world is null || !_entered.Contains(account)) throw new InvalidOperationException("Trận chưa sẵn sàng nhận điều khiển.");
        now = Math.Max(now, world.Now);
        switch (message)
        {
            case 501:
                {
                    int x = reader.U16(), y = reader.U16(), direction = reader.U8(), scene = reader.Id(); reader.End();
                    if (scene != SceneId) throw new ArgumentException("Lệnh di chuyển thuộc trận khác."); world.Move(actor, new(x, y), direction, now); break;
                }
            case 503:
                {
                    int scene = reader.Id(), target = reader.Id(), slot = reader.U8(), x = reader.I16(), y = reader.I16(); reader.End();
                    if (scene != SceneId) throw new ArgumentException("Lệnh skill thuộc trận khác."); world.Cast(actor, slot, new(x, y), target, now); break;
                }
            case 510:
                {
                    int scene = reader.Id(); reader.I16(); reader.I16(); int x = reader.I16(), y = reader.I16(); reader.End();
                    if (scene != SceneId || !world.Map.Inside(new(x, y))) throw new ArgumentException("Hướng phản đạn không hợp lệ.");
                    world.Advance(now); if (world.InputAllowed) world.Actor(actor)!.Kit.AutoAim(new(x, y), now); break;
                }
            case 514:
                {
                    int scene = reader.Id(); int x = reader.I16(), y = reader.I16(); reader.End();
                    if (scene != SceneId) throw new ArgumentException("Lệnh ngắm thuộc trận khác.");
                    world.Advance(now); if (world.InputAllowed) world.Actor(actor)!.Kit.CacheAim(new(x, y), now); break;
                }
            default: throw new ArgumentException("Lệnh điều khiển trận chưa hỗ trợ.");
        }
    }
}
