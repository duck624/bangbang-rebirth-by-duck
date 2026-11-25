namespace BangBang.Domain;

/// <summary>
/// Phạm vi map PvP đã có chính sách bot legacy được kiểm tra.
/// Map 170 giữ đóng cho tới khi chuyển quan sát/né hazard từ quicksand_map.py.
/// </summary>
public static class SourcePvpBotMapScope
{
    public static bool IsSingleCapture(int mapId) =>
        mapId is 7 or 37;

    public static bool IsMultiCapture(int mapId) =>
        mapId is 9 or 10 or 170;

    public static bool IsCapture(int mapId) =>
    IsSingleCapture(mapId) || IsMultiCapture(mapId);

    public static bool IsClearPath(int mapId) =>
        mapId is 34 or 35;

    public static bool IsMayaOrTotem(int mapId) =>
        mapId is 1 or 18;

    public static bool IsCowOrEnergy(int mapId) =>
        mapId is 20 or 21 or 36;

    public static bool IsBase(int mapId) =>
        mapId is 12 or 14 or 50 or 169;

    public static bool IsSurvival(int mapId) =>
        mapId is 30 or 40;

    public static bool IsEscort(int mapId) =>
        mapId == 70;

    public static bool Supports(int mapId) =>
        mapId is 4 or 17 or 19 ||
        IsCapture(mapId) ||
        IsClearPath(mapId) ||
        IsMayaOrTotem(mapId) ||
        IsCowOrEnergy(mapId) ||
        IsBase(mapId) ||
        IsSurvival(mapId) ||
        IsEscort(mapId);

    public static void Require(SourceBattleMap map)
    {
        ArgumentNullException.ThrowIfNull(map);

        if (!Supports(map.Id))
        {
            throw new NotSupportedException(
                "Map này chưa mở AI bot legacy.");
        }

        if (IsSingleCapture(map.Id) &&
            map.Script?.Flags.Count != 1)
        {
            throw new NotSupportedException(
                "AI giữ cứ điểm đơn hiện cần map có đúng một cứ điểm.");
        }

        if (IsMultiCapture(map.Id) &&
            (map.Script?.Flags.Count ?? 0) < 2)
        {
            throw new NotSupportedException(
                "AI phân công nhiều cứ điểm cần map có ít nhất hai cứ điểm.");
        }

        if (map.Id == 18 &&
            !(map.Script?.Objectives?.Any(
                row => row.Kind == SourceObjectiveKind.Totem) ?? false))
        {
            throw new NotSupportedException(
                "AI Vật Tổ cần định nghĩa vật tổ trên bản đồ.");
        }
        if (IsEscort(map.Id) &&
            (map.Script?.Objectives?.Count(
                row => row.Kind == SourceObjectiveKind.BombCart) ?? 0) < 2)
        {
            throw new NotSupportedException(
                "AI Hộ Tống Bom cần đủ hai xe bom trên bản đồ.");
        }
    }
}