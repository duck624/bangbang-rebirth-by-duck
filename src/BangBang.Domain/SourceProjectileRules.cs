namespace BangBang.Domain;

public sealed record SourceProjectileDefinition(int Template, int LifeTimeMs, int FlyRange);
public sealed record SourceProjectilePath(int Template, MapPoint Start, MapPoint Destination, long Begin, long Finish,
    int Speed, long Previous, MapPoint Position, ActorLife? Target = null, bool ThroughWalls = false);
public sealed record SourceFlightActor(ActorLife Life, int Camp, bool Alive, MapPoint Previous, MapPoint Current,
    bool Targetable = true, MapRectangle? MapRectangle = null);
public sealed record SourceFlightContact(double Fraction, ActorLife Target);
public sealed record SourceFlightTrace(MapPoint Start, MapPoint End, MapPoint Aim, bool AimChanged, bool TargetExpired,
    double? Wall, IReadOnlyList<SourceFlightContact> Contacts, long NextDue);

/// <summary>Source shoot/flight/piercing geometry only. The executor still owns target policies,
/// reflection/block callbacks, damage credit, passives and publication of native events.</summary>
public static class SourceProjectileRules
{
    private static MapPoint Round(MapPoint p) => new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven));
    public static SourceProjectilePath? Launch(SourceProjectileDefinition definition, MapPoint start, MapPoint aim, long now,
        ActorLife? target = null, double speedMultiplier = 1, SourceDecimal launchSpeedBonus = default, SourceDecimal? rangeMultiplier = null,
        bool fixedDestination = false, bool throughWalls = false)
    {
        SourceCombatMath.Milliseconds(now);
        if (definition.LifeTimeMs <= 0 || !double.IsFinite(speedMultiplier)) throw new ArgumentException("Thông số đạn nguồn không hợp lệ.");
        double factor = Math.Max(.01, double.Parse((1 + launchSpeedBonus).ToString(), System.Globalization.CultureInfo.InvariantCulture));
        int duration = definition.LifeTimeMs;
        int speed = Math.Max(1, checked((int)Math.Round((double)definition.FlyRange * 1000 / duration * (speedMultiplier * factor), MidpointRounding.ToEven)));
        var dest = aim;
        if (fixedDestination)
        {
            speed = Math.Max(1, checked((int)Math.Round(SourceBattleMap.Distance(start, aim) * 1000 / duration * factor, MidpointRounding.ToEven)));
            duration = Math.Max(1, checked((int)Math.Round(duration / factor, MidpointRounding.ToEven)));
        }
        else if (target is not null) duration = Math.Max(1, checked((int)Math.Round(duration / factor, MidpointRounding.ToEven)));
        else
        {
            double distance = double.Parse(((SourceDecimal)definition.FlyRange * (rangeMultiplier ?? 1)).ToString(), System.Globalization.CultureInfo.InvariantCulture);
            double length = SourceBattleMap.Distance(start, aim); if (length == 0) return null;
            dest = SourceGeometry.PointAt(start, aim, distance / length);
            duration = Math.Max(1, checked((int)Math.Round(distance * 1000 / speed, MidpointRounding.ToEven)));
        }
        return new(definition.Template, start, Round(dest), now, checked(now + duration), speed, now, start, target, throughWalls);
    }
    public static double? ActorContact(MapPoint start, MapPoint end, SourceFlightActor actor, double radius = 36)
    {
        if (actor.MapRectangle is MapRectangle rectangle)
        {
            double? hit = SourceGeometry.RectangleContact(start, end, [rectangle], Math.Max(0, radius - 36));
            return hit.HasValue ? Math.Max(0, hit.Value - 1e-7) : null;
        }
        return SourceGeometry.CircleContact(start, end, actor.Previous, actor.Current, radius);
    }
    public static SourceFlightTrace Trace(SourceProjectilePath flight, int ownerCamp, long now, IReadOnlyList<SourceFlightActor> actors,
        SourceBattleMap map, IReadOnlySet<ActorLife>? alreadyHit = null, bool piercing = false, double radius = 36, IReadOnlySet<MapRectangle>? excludeWalls = null)
    {
        if (now < flight.Previous || flight.Finish <= flight.Begin) throw new ArgumentException("Thời điểm bay không hợp lệ.");
        MapPoint start, end, aim = flight.Destination; bool changed = false;
        SourceFlightActor? homing = flight.Target.HasValue ? actors.SingleOrDefault(a => a.Life.ObjectId == flight.Target.Value.ObjectId) : null;
        if (flight.Target.HasValue && (homing is null || !homing.Alive || homing.Life != flight.Target.Value))
            return new(flight.Position, flight.Position, aim, false, true, null, [], 0);
        if (homing is not null)
        {
            start = flight.Position; aim = homing.Current;
            double fraction = Math.Min(1, (double)flight.Speed * (now - flight.Previous) / 1000 / Math.Max(1, SourceBattleMap.Distance(start, aim)));
            end = SourceGeometry.PointAt(start, aim, fraction); changed = aim != flight.Destination;
        }
        else
        {
            start = SourceGeometry.PointAt(flight.Start, flight.Destination, (double)(flight.Previous - flight.Begin) / (flight.Finish - flight.Begin));
            end = SourceGeometry.PointAt(flight.Start, flight.Destination, Math.Min(1, (double)(now - flight.Begin) / (flight.Finish - flight.Begin)));
        }
        double? wall = flight.ThroughWalls ? null : map.WallContact(start, end, exclude: excludeWalls);
        var candidates = homing is null ? actors.Where(a => a.Camp != ownerCamp) : [homing];
        var contacts = new List<SourceFlightContact>();
        foreach (var actor in candidates)
        {
            if (!actor.Alive || !actor.Targetable || (alreadyHit?.Contains(actor.Life) ?? false)) continue;
            double? hit = ActorContact(start, end, actor, radius);
            if (hit.HasValue && (wall is null || hit.Value < wall.Value)) contacts.Add(new(hit.Value, actor.Life));
        }
        var ordered = contacts.OrderBy(c => c.Fraction).ThenBy(c => c.Target.ObjectId);
        var selected = (piercing ? ordered : ordered.Take(1)).ToArray();
        long next = wall is not null || now >= flight.Finish || !piercing && selected.Length != 0 ? 0 : Math.Min(checked(now + 20), flight.Finish);
        return new(start, end, aim, changed, false, wall, selected, next);
    }
    public static long? WaterStopTime(SourceProjectilePath flight, long due, IReadOnlyList<MapRectangle> water, SourceFlightActor? target = null)
    {
        if (flight.Template == 352501 || water.Count == 0) return null;
        MapPoint start, end;
        if (target is not null)
        {
            start = flight.Position; var dest = target.Current;
            double f = Math.Min(1, (double)flight.Speed * (due - flight.Previous) / 1000 / Math.Max(1, SourceBattleMap.Distance(start, dest)));
            end = SourceGeometry.PointAt(start, dest, f);
        }
        else
        {
            start = SourceGeometry.PointAt(flight.Start, flight.Destination, (double)(flight.Previous - flight.Begin) / Math.Max(1, flight.Finish - flight.Begin));
            end = SourceGeometry.PointAt(flight.Start, flight.Destination, Math.Min(1, (double)(due - flight.Begin) / Math.Max(1, flight.Finish - flight.Begin)));
        }
        double? hit = SourceGeometry.RectangleContact(start, end, water, flight.Template == 386301 ? 96 : 0);
        return hit is null ? null : Math.Max(flight.Previous, Math.Min(flight.Finish - 1, checked(flight.Previous + (long)Math.Floor((due - flight.Previous) * hit.Value))));
    }
    public static SourceProjectilePath Advance(SourceProjectilePath flight, SourceFlightTrace trace, long now) => flight with
    { Previous = now, Position = flight.Target.HasValue ? trace.End : flight.Position, Destination = trace.Aim };
}
