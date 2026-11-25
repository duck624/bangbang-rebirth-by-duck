namespace BangBang.Domain;

// Trạng thái hiện tại của chính bot, do server dựng.
// Buffs phải là tập buff đang có hiệu lực tại thời điểm quyết định.
public sealed record SourcePvpBotSkillSelf(
    int Id,
    int Camp,
    int TankId,
    MapPoint Position,
    double HpRatio,
    int Mp,
    int FireRange,
    IReadOnlySet<int> Buffs,
    bool AttackBlocked = false,
    bool Ready = false,
    bool Vanish = false,
    int ScatterCount = 0,
    int Slot2Skill = 339301);

// Danh sách đồng minh dùng cho việc kiểm điểm đáp.
// Phải gồm cả chính bot, tương ứng arena.actors trong nguồn.
public sealed record SourcePvpBotSkillAlly(
    int Id,
    int Camp,
    MapPoint Position,
    bool Alive = true,
    bool IsTank = true,
    bool Untargetable = false);

// Slot: 0 = đánh thường, 1 = E, 2 = Space, 10 = R.
// Đây là đề xuất, không phải lệnh đã được thi triển.
public readonly record struct SourcePvpBotSkillChoice(
    int Slot,
    MapPoint Destination,
    int TargetId);

public sealed record SourcePvpBotSkillContext(
    SourcePvpBotSkillSelf Self,
    MapRectangle Bounds,
    IReadOnlyList<SourcePvpBotSkillAlly> Allies,
    Func<MapPoint, MapPoint, MapPoint> BlinkDestination,
    string? Objective = null,
    MapPoint? Goal = null,
    SourceActorState? Actor = null);