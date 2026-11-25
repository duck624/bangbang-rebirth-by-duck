namespace BangBang.Domain;

/// <summary>
/// quicksand_map.evade: né lốc xoáy từ quan sát đã lấy mẫu trước đó.
/// Không đọc trực tiếp vị trí lốc sống từ arena.
/// </summary>
public static class SourcePvpBotQuicksandHazard
{
    public static SourcePvpBotWalkOverride? Evade(
        MapPoint position,
        IReadOnlyList<SourcePvpBotWindObservation> winds,
        long now,
        Func<MapPoint, MapPoint, bool> canWalk)
    {
        ArgumentNullException.ThrowIfNull(winds);
        ArgumentNullException.ThrowIfNull(canWalk);

        foreach (var wind in winds)
        {
            double age = (now - wind.ObservedAt) / 1000d;

            // Chỉ phản ứng với quan sát có độ trễ trong khoảng (0, 1) giây như nguồn.
            if (age <= 0 || age >= 1)
                continue;

            var center = new MapPoint(
                wind.Position.X + wind.Velocity.X * (age + .4),
                wind.Position.Y + wind.Velocity.Y * (age + .4));

            if (SourceBattleMap.Distance(position, center) > 210)
                continue;

            double angle = Math.Atan2(
                position.Y - center.Y,
                position.X - center.X);

            foreach (double offset in new[] { 0d, .8, -.8 })
            {
                var dest = new MapPoint(
                    Math.Round(
                        position.X + Math.Cos(angle + offset) * 144,
                        MidpointRounding.ToEven),
                    Math.Round(
                        position.Y + Math.Sin(angle + offset) * 144,
                        MidpointRounding.ToEven));

                if (canWalk(position, dest))
                    return new(dest, ForceRepath: true);
            }
        }

        return null;
    }
}