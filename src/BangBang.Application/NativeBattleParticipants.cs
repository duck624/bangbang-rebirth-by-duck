using BangBang.Domain;

namespace BangBang.Application;

/// <summary>
/// Chốt danh sách nhân vật và theo dõi người thật tải/vào trận.
/// Không tạo tài khoản bot, không truy vấn DB và không chạy AI.
/// </summary>
public sealed class NativeBattleParticipants
{
    // Chỉ chứa tài khoản người thật được phép gửi lệnh.
    private readonly Dictionary<long, int> _humanBindings;

    private readonly Dictionary<long, int> _loaded = [];
    private readonly HashSet<long> _entered = [];

    // Gồm cả người thật và bot, dùng để dựng thế giới chiến đấu.
    public IReadOnlyList<SourceActorInfo> Actors { get; }

    // Chỉ người thật cần nhận packet và xác nhận tải.
    public IReadOnlyCollection<long> Accounts { get; }

    public bool AllEntered => _entered.Count == _humanBindings.Count;

    public NativeBattleParticipants(
        MatchRoom room,
        IReadOnlyDictionary<long, PlayerProfileSnapshot> profiles,
        SourceMapDefinition definition,
        FrozenBuildRules builds)
    {
        if (definition.Id != room.MapId)
            throw new ArgumentException("Bản đồ không khớp phòng.");

        var seats = room.Occupied.ToArray();
        var humans = room.Humans
            .Select(seat => seat.Player.AccountId)
            .ToHashSet();

        if (humans.Count == 0)
            throw new ArgumentException("Trận cần ít nhất một người thật.");

        // ID nhân vật được cấp chung cho cả người thật lẫn bot.
        // Không tạo một hệ ID riêng có thể trùng với ID hiện có.
        var allBindings = room.RuntimeIds();

        _humanBindings = allBindings
            .Where(pair => humans.Contains(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value);

        Accounts = Array.AsReadOnly(_humanBindings.Keys.ToArray());

        if (seats.Any(seat => seat.Player.Bot))
        {
            if (!profiles.TryGetValue(room.Owner, out var owner) ||
                owner.AccountId != room.Owner)
            {
                throw new ArgumentException("Thiếu hồ sơ chủ phòng.");
            }

            var setup = owner.State.BotSetup;

            // Chưa chuyển bộ trang bị bot từ Python.
            // Từ chối thay vì âm thầm bỏ qua lựa chọn của chủ phòng.
            if (setup.Bot_guild || setup.Bot_crystals || setup.Bot_military)
            {
                throw new InvalidOperationException(
                    "Trang bị bang hội, tinh thể và quân hàm cho bot chưa được chuyển.");
            }
        }

        // Tính vị trí xuất phát theo tất cả thành viên trong mỗi phe.
        // Nếu chỉ đếm người thật, bot có thể bị xếp trùng chỉ số vị trí.
        var indexes = seats
            .GroupBy(seat => seat.Camp)
            .SelectMany(group => group
                .OrderBy(seat => seat.Slot)
                .Select((seat, index) =>
                    (Account: seat.Player.AccountId, Index: index)))
            .ToDictionary(pair => pair.Account, pair => pair.Index);

        var map = new SourceBattleMap(definition);

        var actors = seats.Select(seat =>
        {
            var player = seat.Player;
            var tank = player.Tank;
            int index = indexes[player.AccountId];
            int objectId = allBindings[player.AccountId];
            var spawn = map.Spawn(seat.Camp, index);

            if (player.Bot)
            {
                // Giai đoạn đầu chỉ dựng bot với chỉ số tank gốc.
                // Không tự bỏ qua cường hóa nếu cấu hình khác được đưa vào.
                if (tank.StrengthenLevel != 0)
                {
                    throw new InvalidOperationException(
                        "Cường hóa tank bot chưa được chuyển.");
                }

                return new SourceActorInfo(
                    objectId,
                    player.AccountId,
                    player.Name,
                    tank.TankId,
                    tank.Level,
                    seat.Camp,
                    spawn,
                    Human: false,
                    SpawnIndex: index);
            }

            if (!profiles.TryGetValue(player.AccountId, out var profile) ||
                profile.AccountId != player.AccountId)
            {
                throw new ArgumentException("Thiếu hồ sơ người chơi trong trận.");
            }

            // Người thật tiếp tục dùng đúng cách tính trang bị hiện có.
            var state = profile.State;

            return new SourceActorInfo(
                objectId,
                player.AccountId,
                player.Name,
                tank.TankId,
                tank.Level,
                seat.Camp,
                spawn,
                tank.StrengthenLevel,
                true,
                builds.Crystals(state, tank),
                builds.Military(FrozenBuildRules.CountStars(state.Tanks)),
                SpawnIndex: index,
                ExternalId: tank.ExternalId);
        }).ToArray();

        Actors = Array.AsReadOnly(actors);
    }

    public int ActorId(long account)
    {
        // Bot có nhân vật nhưng không có quyền gửi lệnh qua kết nối.
        if (!_humanBindings.TryGetValue(account, out int id))
            throw new UnauthorizedAccessException(
                "Tài khoản không có quyền điều khiển trận này.");

        return id;
    }

    public void SetLoaded(long account, int delay, int loaded)
    {
        ActorId(account);

        if (delay is < 0 or > 60000 || loaded is < 0 or > 100)
            throw new ArgumentException("Tiến độ tải map không hợp lệ.");

        _loaded[account] = loaded;
    }

    public void MarkEntered(long account)
    {
        ActorId(account);

        if (_loaded.GetValueOrDefault(account) != 100)
            throw new InvalidOperationException(
                "Hãy tải xong map trước khi vào trận.");

        // HashSet giúp gửi lại xác nhận không bị tính thành hai người.
        _entered.Add(account);
    }

    public bool HasEntered(long account) => _entered.Contains(account);

    public void Reconnecting(long account)
    {
        ActorId(account);

        // Kết nối mới phải tự tải và xác nhận lại.
        _loaded.Remove(account);
        _entered.Remove(account);
    }
}