namespace BangBang.Domain;

public static class SourceMeleeRules
{
    public static MapPoint Aimed(MapPoint start, MapPoint dest, double distance, bool fixedLength = false)
    {
        double length = SourceBattleMap.Distance(start, dest); if (length == 0) return start;
        var p = SourceGeometry.PointAt(start, dest, fixedLength ? distance / length : Math.Min(1, distance / length));
        return new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven));
    }
    public static bool InStrip(MapPoint pos, MapPoint start, MapPoint dest, double length, double width)
    {
        double dx = dest.X - start.X, dy = dest.Y - start.Y, distance = Math.Sqrt(dx * dx + dy * dy); if (distance == 0) return false;
        double x = pos.X - start.X, y = pos.Y - start.Y, along = (x * dx + y * dy) / distance;
        return along >= 0 && along <= length && Math.Abs(x * dy - y * dx) / distance <= width / 2;
    }
    public static bool InCone(MapPoint pos, MapPoint start, MapPoint dest, double radius, double degrees)
    {
        if (SourceBattleMap.Distance(start, pos) > radius) return false;
        double angle = Math.Atan2(pos.Y - start.Y, pos.X - start.X) - Math.Atan2(dest.Y - start.Y, dest.X - start.X);
        return Math.Abs(Math.Atan2(Math.Sin(angle), Math.Cos(angle))) <= degrees / 2 * Math.PI / 180;
    }
    public static (MapPoint Position, bool Corrected) PrepareDisplacement(SourceActorState target, long now, bool interrupt = true, bool cancelMotion = false)
    {
        var motion = target.Motion; long forced = target.ForcedUntil; bool corrected = false;
        if (cancelMotion && motion.HasValue)
        {
            var pos = target.PositionAt(now);
            if ((motion.Value.Kind != 0 || forced > now) && motion.Value.End > now) pos = target.StopPosition(now);
            target.StopAt(pos, now); corrected = true;
            if (forced > now && forced == motion.Value.End) target.ForcedUntil = now;
        }
        else if (motion.HasValue && (motion.Value.Kind != 0 || forced > now) && motion.Value.End > now)
        {
            var current = target.PositionAt(now); var stopped = target.StopPosition(now);
            if (stopped != current) { target.StopAt(stopped, now); corrected = true; }
        }
        if (interrupt) target.Kit.Interrupt(now); return (target.PositionAt(now), corrected);
    }
}
