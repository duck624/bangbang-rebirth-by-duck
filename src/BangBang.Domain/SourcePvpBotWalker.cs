namespace BangBang.Domain;

public enum SourcePvpBotWalkKind
{
    None,
    Stop,
    Move
}

/// <summary>
/// Dữ liệu đầu vào của một lần lập lệnh.
/// Bộ điều khiển sẽ tạo dữ liệu này từ trạng thái hợp lệ của bot.
/// Allies phải loại chính bot và chỉ chứa vị trí đồng đội.
/// </summary>
public sealed record SourcePvpBotWalkInput(
    int Generation,
    long Now,
    MapPoint Position,
    MapPoint Goal,
    bool Alive = true,
    bool CanMove = true,
    bool MotionActive = false,
    IReadOnlyList<MapPoint>? Allies = null,
    IReadOnlyList<MapRectangle>? Water = null,
    IReadOnlyList<MapPoint>? RepairThreats = null);

/// <summary>
/// Ý định di chuyển, chưa được áp dụng vào thế giới.
/// BlockedAt báo vị trí bị kẹt để bộ điều khiển xử lý sau.
/// </summary>
public readonly record struct SourcePvpBotWalkDecision(
    SourcePvpBotWalkKind Kind,
    int Direction,
    MapPoint Start,
    MapPoint Destination,
    MapPoint? BlockedAt = null);

/// <summary>Wrapper PvP giữ nguyên guard map và API cũ; không mở PvE qua đường bot PvP.</summary>
public sealed class SourcePvpBotWalker : SourceNpcWalkerCore
{
    public SourcePvpBotWalker(SourceBattleMap map, SourceNpcNavigation navigation,
        Func<MapPoint, MapPoint, IReadOnlyList<MapPoint>, IReadOnlyList<MapPoint>>? routeAdjuster = null)
        : base(Require(map), navigation, routeAdjuster) { }
    private static SourceBattleMap Require(SourceBattleMap map)
    { SourcePvpBotMapScope.Require(map); return map; }
}

/// <summary>Chỉ mở đi bộ NPC map201 đã có tuyến nguồn; các chương khác cần kiểm riêng.</summary>
public sealed class SourcePveNpcWalker : SourceNpcWalkerCore
{
    public SourcePveNpcWalker(SourceBattleMap map, SourceNpcNavigation navigation) : base(Require(map), navigation) { }
    private static SourceBattleMap Require(SourceBattleMap map)
    {
        if (map.Id != 201 || map.Script?.Pve is null) throw new UnresolvedFormulaException("Đi bộ NPC phụ bản này chưa được kiểm.");
        return map;
    }
}
