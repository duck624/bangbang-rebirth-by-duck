namespace BangBang.Domain;

/// <summary>maya_map: persistent dormant spider identities and90s chief challenge.</summary>
public sealed class SourceMayaController
{
    private readonly SourceBattleArena _arena;
    private readonly SourcePkController _mode;
    private readonly HashSet<int> _opened = [];
    private readonly SourceActorState[] _spiders;
    public int Hunter { get; }
    public int Kills { get; private set; }
    public bool Finished { get; private set; }
    private bool _announced;
    private readonly long _due;
    public SourceMayaController(SourceBattleArena arena, SourcePkController mode)
    {
        _arena = arena; _mode = mode; var rows = new List<SourceActorState>();
        foreach (var d in arena.Map.Script!.SpiderNests ?? []) for (int i = 0; i < 2; i++) rows.Add(arena.AddMapRobot(d));
        _spiders = rows.ToArray(); Hunter = arena.Random() < .5 ? 1 : 2; _due = mode.IntroUntil + 90000;
    }
    public void OpenNest(int point, long now)
    {
        _opened.Add(point); var occupied = _arena.Actors.Where(a => a.Alive && a.Info.MapNpc is null).Select(a => a.PositionAt(now)).ToList();
        foreach (var a in _spiders.Where(a => a.Info.Robot!.Point == point && !((SourceRobotKit)a.Kit).Activated))
        {
            var c = a.Info.Spawn; var legal = (from x in Enumerable.Range(-6, 13) from y in Enumerable.Range(-6, 13) select new MapPoint(c.X + x * 24, c.Y + y * 24)).Where(p => _arena.Map.CanWalkTo(p) && _arena.Map.WallContact(p, p, 35.999) is null && SourceGeometry.RectangleContact(p, p, _arena.WaterRectangles(now), 36) is null && occupied.All(q => SourceBattleMap.Distance(p, q) >= 72)).OrderBy(p => SourceBattleMap.Distance(c, p)).ThenBy(p => p.X).ThenBy(p => p.Y).Cast<MapPoint?>().FirstOrDefault();
            if (!legal.HasValue) continue; ((SourceRobotKit)a.Kit).Activate(legal.Value, now); occupied.Add(legal.Value);
        }
    }
    private void Reward(int camp, long now) { if (Finished) return; Finished = true; _mode.AddQuestPoints(camp, 3, now); _arena.Emit(new BattleNoticeFact($"Phe {(camp == 1 ? "xanh" : "đỏ")} hoàn thành thử thách Tù Trưởng: +3 điểm!")); }
    public void ChiefDied(SourceActorState a, long now)
    { if (Finished) return; if (now > _due) { Reward(3 - Hunter, now); return; } if (a.Camp == Hunter) return; if (++Kills >= 2) Reward(Hunter, now); }
    public void Tick(long now)
    {
        foreach (int p in _opened.ToArray()) if (_spiders.Any(a => a.Info.Robot!.Point == p && !((SourceRobotKit)a.Kit).Activated)) OpenNest(p, now);
        if (!_announced) { _announced = true; _arena.Emit(new BattleNoticeFact($"Thử thách 90s: phe {(Hunter == 1 ? "xanh" : "đỏ")} hạ 2 Tù Trưởng địch; phe kia bảo vệ. Bên hoàn thành +3 điểm.")); }
        if (!Finished && now >= _due) { Reward(3 - Hunter, now); _mode.PublishQuestScore(now); }
    }
    public static bool Visible(SourceBattleArena arena, SourceActorState from, SourceActorState target, long now)
    {
        if (arena.Map.Id is not (1 or 40)) return true; var bushes = arena.Map.Script?.Bushes;
        int Bush(MapPoint p) => bushes?.GetValueOrDefault((int)p.Y / 24 * (arena.Map.Width / 24) + (int)p.X / 24) ?? 0;
        int b = Bush(target.PositionAt(now)); return b == 0 || Bush(from.PositionAt(now)) == b;
    }
}
