namespace BangBang.Domain;

/// <summary>
/// Công thức bot_ai._legacy_aim.
/// RNG được truyền từ ngoài; không tạo Random riêng cho từng lần ngắm.
/// </summary>
public static class SourcePvpBotLegacyAim
{
    public static MapPoint Sample(
        MapRectangle bounds,
        MapPoint start,
        SourcePvpBotTargetObservation target,
        Func<double, double, double> uniform,
        Func<double, double, double> gauss)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(uniform);
        ArgumentNullException.ThrowIfNull(gauss);

        if (!Finite(start) ||
            !Finite(target.Position) ||
            !Finite(target.Velocity))
        {
            throw new ArgumentException("Dữ liệu hướng ngắm không hợp lệ.");
        }

        double distance = SourceBattleMap.Distance(start, target.Position);
        double travel = Math.Min(.65, distance / 850d);

        // Giữ nguyên thứ tự lấy RNG của Python.
        // Kể cả khi start trùng vị trí mục tiêu vẫn phải lấy đủ hai mẫu.
        double lead = uniform(.5, .95);

        if (!double.IsFinite(lead) || lead < .5 || lead > .95)
        {
            throw new InvalidOperationException(
                "RNG hệ số đón đầu phải nằm trong khoảng 0.5–0.95.");
        }

        double error = gauss(0, 8 + distance * .025);

        if (!double.IsFinite(error))
            throw new InvalidOperationException("Sai số ngắm không hợp lệ.");

        double angle = Math.Atan2(
            target.Position.Y - start.Y,
            target.Position.X - start.X);

        var aim = new MapPoint(
            target.Position.X +
            target.Velocity.X * travel * lead -
            Math.Sin(angle) * error,

            target.Position.Y +
            target.Velocity.Y * travel * lead +
            Math.Cos(angle) * error);

        // Clamp rồi làm tròn half-even theo clamp_tank_position của nguồn.
        return SourceGeometry.Clamp(aim, bounds);
    }

    private static bool Finite(MapPoint point) =>
        double.IsFinite(point.X) && double.IsFinite(point.Y);
}