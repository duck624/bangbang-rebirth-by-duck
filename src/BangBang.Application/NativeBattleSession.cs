using System.Security.Cryptography;
using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

/// <summary>
/// Quản lý tải, vào trận và định danh người gửi lệnh.
/// Chỉ mở các tổ hợp map/kit/AI đã được chấp nhận.
/// </summary>
public sealed class NativeBattleSession
{
    private readonly NativeBattleParticipants _participants;
    private readonly SourceCombatData _data;
    private readonly SourceMapDefinition _map;
    private readonly List<SourcePvpBotRuntime> _bots = [];
    private readonly SourcePvpBotDifficulty _botDifficulty;
    private readonly Dictionary<long, (string Username, string DisplayName, int TankId, int Camp)> _humanMeta;
    private readonly int _initialBotCount;
    private readonly int _initialCamp1Count;
    private readonly int _initialCamp2Count;
    private SourceBattleMap? _botMap;
    private bool _closed;

    public string MatchId { get; } = $"match-{Guid.NewGuid():N}";
    public SourceBattleArena? World { get; private set; }
    public int SceneId { get; }
    public long Created { get; }
    public long StartSeconds { get; private set; }
    public bool Running => !_closed && World is not null;
    public bool Closed => _closed;


    // Danh sách nhận packet chỉ gồm người thật.
    public IReadOnlyCollection<long> Accounts => _participants.Accounts;

    public static IReadOnlyList<int> MapIds { get; } =
        Array.AsReadOnly(new[]
        {
            1, 4, 7, 9, 10, 12, 14, 17, 18, 19, 20, 21,
            30, 34, 35, 36, 37, 40, 50, 70, 101, 169, 170
        });

    public static bool KitReady(int id) => SourceKitRegistry.Ready(id);

    public NativeBattleSession(
        MatchRoom room,
        IReadOnlyDictionary<long, PlayerProfileSnapshot> profiles,
        ISourceMaps maps,
        SourceCombatData data,
        FrozenBuildRules builds,
        long now)
    {
        Preflight(room);

        SceneId = room.Id;
        Created = now;
        _data = data;
        _map = maps.Get(room.MapId);
        _botDifficulty = SourcePvpBotDifficulty.Parse(room.BotDifficulty);
        _initialBotCount = room.Bots.Count();
        _initialCamp1Count = room.Occupied.Count(s => s.Camp == 1);
        _initialCamp2Count = room.Occupied.Count(s => s.Camp == 2);
        _humanMeta = room.Humans.ToDictionary(
            seat => seat.Player.AccountId,
            seat =>
            {
                string uname = profiles.TryGetValue(seat.Player.AccountId, out var prof) ? prof.Username : seat.Player.Name;
                string dname = !string.IsNullOrWhiteSpace(seat.Player.Name) ? seat.Player.Name.Trim() : uname;
                return (uname, dname, seat.Player.Tank.TankId, seat.Camp);
            });

        _participants = new(room, profiles, _map, builds);
    }

    public MatchHistoryRecord? BuildHistoryRecord(MatchRoom room, long finishedAtMs)
    {
        if (World?.Match is not SourcePkController pk || pk.Result is not { } res) return null;
        var rowsByAccount = res.Rows.ToDictionary(r => r.Account);
        var humans = new List<MatchParticipantRecord>(_humanMeta.Count);
        foreach (var (accountId, meta) in _humanMeta)
        {
            rowsByAccount.TryGetValue(accountId, out var row);
            int deaths = row?.Stats[0] ?? 0;
            int kills = row?.Stats[1] ?? 0;
            int assists = row?.Stats[3] ?? 0;
            humans.Add(new(
                accountId,
                meta.Username,
                meta.DisplayName,
                meta.TankId,
                meta.Camp,
                kills,
                deaths,
                assists,
                MatchStatsRules.ResultForCamp(meta.Camp, res.Winner)));
        }

        int actualTeamSize = room.TeamSize is >= 1 and <= 5
            ? room.TeamSize
            : Math.Clamp(Math.Max(_initialCamp1Count, _initialCamp2Count), 1, 5);

        return MatchStatsRules.TryBuildRecord(
            MatchId,
            res.MapId,
            actualTeamSize,
            res.Winner,
            res.Seconds,
            finishedAtMs / 1000L,
            humans,
            _initialBotCount);
    }

    public static void Preflight(MatchRoom room)
    {
        var seats = room.Occupied.ToArray();
        var humans = room.Humans.ToArray();
        var bots = seats.Where(seat => seat.Player.Bot).ToArray();

        if (!MapIds.Contains(room.MapId) ||
            !humans.All(seat => KitReady(seat.Player.Tank.TankId)))
        {
            throw new InvalidOperationException(
                "Map hoặc tank chưa có bộ xử lý chiến đấu.");
        }

        if (bots.Length > 0)
        {
            bool supported =
                SourcePvpBotMapScope.Supports(room.MapId) &&
                room.Mode == 3 &&
                room.RoomType == 2 &&
                seats.Length is >= 2 and <= 10 &&
                humans.Length >= 1 &&
                seats.Select(seat => seat.Camp).Distinct().Count() == 2 &&
                seats.Count(seat => seat.Camp == 1) <= 5 &&
                seats.Count(seat => seat.Camp == 2) <= 5 &&
                SourcePvpBotDifficulty.IsValid(room.BotDifficulty) &&
                humans.All(seat =>
                    KitReady(seat.Player.Tank.TankId)) &&
                bots.All(seat =>
                    SourcePvpBotTankRegistry.Supports(seat.Player.Tank.TankId) &&
                    seat.Player.Tank.Level == 6 &&
                    seat.Player.Tank.StrengthenLevel == 0 &&
                    room.Policies.GetValueOrDefault(
                        seat.Camp == 1 ? "1" : "2", "legacy") == "legacy");

            if (!supported)
            {
                throw new InvalidOperationException(
                    "Phòng đấu bot hỗ trợ tối đa 5v5 (ít nhất 1 người thật) với bot cấp 6 " +
                    "trên 22 map PvP đã mở, dùng AI legacy và tank bot đã mở chính sách.");
            }

            return;
        }


        if (seats.Length < 2 ||
            humans.GroupBy(seat => seat.Camp).Count() != 2)
        {
            throw new InvalidOperationException(
                "Mỗi phe cần ít nhất một người chơi.");
        }

        if (room.MapId == 101 && seats.Length != 2)
        {
            throw new InvalidOperationException(
                "Map101 chỉ dành cho hai người kiểm backend.");
        }
    }

    public void Advance(long now)
    {
        if (_closed || World is not { } world)
            return;

        world.Advance(Math.Max(world.Now, now));

        if (world.Match?.Finished == true)
        {
            StopBots();
            return;
        }

        // BO3 Sinh Tồn dựng lại map và actor mới ở ResetRound; tái tạo runtime bot sạch cho vòng mới.
        if (_bots.Count > 0 && !ReferenceEquals(_botMap, world.Map))
        {
            StopBots();
            _bots.AddRange(CreateBots(world, _botDifficulty));
            _botMap = world.Map;
        }

        foreach (var bot in _bots)
        {
            if (world.Match?.Finished == true)
                break;

            bot.Tick();
        }

        if (world.Match?.Finished == true)
            StopBots();
    }

    public void Stop()
    {
        if (_closed)
            return;

        _closed = true;
        StopBots();
    }

    private void StopBots()
    {
        foreach (var bot in _bots)
            bot.Stop();

        _bots.Clear();
        _botMap = null;
    }

    private static List<SourcePvpBotRuntime> CreateBots(
        SourceBattleArena world,
        SourcePvpBotDifficulty difficulty)
    {
        var actors = world.Actors
            .Where(actor => !actor.Info.Human && actor.Info.Summon is null)
            .ToArray();

        var bots = new List<SourcePvpBotRuntime>();

        if (actors.Length == 0)
            return bots;

        var navigation = new SourceNpcNavigation(world.Map);
        var random = new SourceNpcRandom(world.Random);

        var captureOrders = new SourcePvpBotCaptureOrders();
        var strategies = new List<SourcePvpRoboStrategy>();

        foreach (var actor in actors)
        {
            var strategy = new SourcePvpRoboStrategy(
                world,
                actor.Id,
                navigation,
                (low, high) => low + (high - low) * random.Next(),
                (mean, sigma) => mean + random.Gauss(sigma * difficulty.AimErrorScale),
                () => strategies,
                captureOrders);

            strategies.Add(strategy);

            bots.Add(new(
                world, actor.Id, navigation, strategy,
                (low, high) => random.Int(low, high),
                difficulty));
        }

        return bots;
    }

    private void RequireOpen()
    {
        if (_closed)
            throw new InvalidOperationException("Phiên đấu đã kết thúc.");
    }

    public int ActorId(long account)
    {
        RequireOpen();
        return _participants.ActorId(account);
    }


    public SixcubeFrame Loaded(long account, int delay, int loaded)
    {
        RequireOpen();
        _participants.SetLoaded(account, delay, loaded);

        using var writer = new NativeWriter();

        return new(
            1709,
            writer.U32(account).U32(delay).U32(loaded).Bytes());
    }

    public IReadOnlyList<long> Enter(long account, long now)
    {
        RequireOpen();
        _participants.MarkEntered(account);

        // Người kết nối lại nhận snapshot của trận hiện có.
        if (World is not null)
            return [account];

        // Chờ người thật; không đợi bot gửi xác nhận tải.
        if (!_participants.AllEntered)
            return [];

        var world = new SourceBattleArena(
            new(_map),
            _data,
            _participants.Actors,
            now,
            SourceKitRegistry.Create,
            () => RandomNumberGenerator.GetInt32(1 << 24) /
                  (double)(1 << 24),
            _map.Id == 101
                ? null
                : arena => new SourcePkController(
                    arena,
                    _map.Script!.Flags,
                    _map.Script.Portals,
                    installObjects: true),
            mapTurretProjectileSpeedMultiplier: SourceBattleBalance.MapTurretProjectileSpeedMultiplier);

        var bots = CreateBots(world, _botDifficulty);
        world.Drain();
        _bots.AddRange(bots);
        _botMap = world.Map;
        World = world;
        StartSeconds = now / 1000;

        return Accounts.ToArray();
    }

    public void Reconnecting(long account)
    {
        RequireOpen();
        _participants.Reconnecting(account);
    }


    public IReadOnlyList<SixcubeFrame> Entry(long account, IPresentationCatalog? visuals = null)
    {
        var world = World ?? throw new InvalidOperationException(
            "Đang chờ người chơi còn lại tải map.");

        var packets = NativeBattlePresentation.Entry(
            world, ActorId(account), StartSeconds, SceneId, visuals).ToList();

        // Map thử 101 không có danh sách NPC tĩnh của renderer HTML5.
        if (_map.Id == 101)
        {
            using var marker = new NativeWriter();
            packets.Add(new(1561, marker.U16(0).Bytes()));
        }

        return packets;
    }

    public void Leave(long account)
    {
        int id = ActorId(account);

        if (World?.Actor(id) is { } actor)
        {
            actor.InRoom = false;
            actor.Motion = null;
        }

        _participants.Reconnecting(account);
    }

    public void Input(
        long account,
        ushort message,
        NativeReader reader,
        long now)
    {
        int actor = ActorId(account);
        var world = World;

        if (world is null || !_participants.HasEntered(account))
        {
            throw new InvalidOperationException(
                "Trận chưa sẵn sàng nhận điều khiển.");
        }

        now = Math.Max(now, world.Now);

        switch (message)
        {
            case 501:
                {
                    int x = reader.U16(), y = reader.U16();
                    int direction = reader.U8(), scene = reader.Id();
                    reader.End();

                    if (scene != SceneId)
                        throw new ArgumentException(
                            "Lệnh di chuyển thuộc trận khác.");

                    world.Move(actor, new(x, y), direction, now);
                    break;
                }

            case 503:
                {
                    int scene = reader.Id(), target = reader.Id();
                    int slot = reader.U8();
                    int x = reader.I16(), y = reader.I16();
                    reader.End();

                    if (scene != SceneId)
                        throw new ArgumentException(
                            "Lệnh skill thuộc trận khác.");

                    world.Cast(actor, slot, new(x, y), target, now);
                    break;
                }

            case 510:
                {
                    int scene = reader.Id();
                    reader.I16();
                    reader.I16();
                    int x = reader.I16(), y = reader.I16();
                    reader.End();

                    if (scene != SceneId || !world.Map.Inside(new(x, y)))
                        throw new ArgumentException(
                            "Hướng phản đạn không hợp lệ.");

                    world.Advance(now);

                    if (world.InputAllowed)
                        world.Actor(actor)!.Kit.AutoAim(new(x, y), now);

                    break;
                }

            case 514:
                {
                    int scene = reader.Id();
                    int x = reader.I16(), y = reader.I16();
                    reader.End();

                    if (scene != SceneId)
                        throw new ArgumentException(
                            "Lệnh ngắm thuộc trận khác.");

                    world.Advance(now);

                    if (world.InputAllowed)
                        world.Actor(actor)!.Kit.CacheAim(new(x, y), now);

                    break;
                }

            default:
                throw new ArgumentException(
                    "Lệnh điều khiển trận chưa hỗ trợ.");
        }
    }
}