namespace BangBang.Domain;

/// <summary>Định nghĩa tĩnh có kiểu; mỗi arena tự giữ trạng thái mutable, không sửa bản đồ cache.</summary>
public sealed record SourceMapNpc(int Instance, int Template, MapPoint Position, int Camp, int Hp, int Type, MapRectangle Rectangle,
    bool Base = false, bool ScriptOnly = false, bool PveGate = false, bool PveAmbush = false, int SpiderNest = 0, SourceMapExplosion? Explosion = null,
    SourceDecimal? SkillDamageMultiplier = null, IReadOnlyList<int>? Removes = null, IReadOnlyList<int>? Unlocks = null, IReadOnlyList<SourcePveCommand>? PveCommands = null);
public sealed record SourceMapExplosion(SourceDecimal Damage, double Radius);
public sealed record SourceMapScript(IReadOnlyList<SourceMapNpc> Npcs, IReadOnlyList<SourceFlagDefinition> Flags,
    IReadOnlyList<SourcePortalDefinition> Portals, IReadOnlyList<MapPoint> AirDrops, IReadOnlyList<SourceObjectiveDefinition>? Objectives = null, IReadOnlyList<SourceRobotDefinition>? Robots = null, IReadOnlyList<SourceRobotDefinition>? BaseWaves = null, IReadOnlyList<SourceWindDefinition>? Winds = null, IReadOnlyList<SourceRobotDefinition>? Mascots = null, IReadOnlyList<SourceRobotDefinition>? SpiderNests = null, IReadOnlyDictionary<int, int>? Bushes = null, SourcePveDefinition? Pve = null);

public enum SourceObjectiveKind { Totem, Cow, Barn, Energy, Electric, BombCart }
public sealed record SourceObjectiveDefinition(SourceObjectiveKind Kind, int Template, int Camp, MapPoint Position, IReadOnlyList<MapPoint> Route, int BarnCamp = 0);

public sealed record SourceRouteEdge(int From, int To, IReadOnlyList<MapPoint> Points);
public sealed record SourceRouteNode(int Id, IReadOnlyList<int> Next);
public sealed record SourceRobotDefinition(int Template, int Camp, MapPoint Position, int Point, IReadOnlyList<SourceRouteEdge> Paths,
    IReadOnlyList<SourceRouteNode> Logic, bool Base = false, int BeginSeconds = 0, int IntervalSeconds = 0, SourceRobotRole Role = SourceRobotRole.Robo);
public sealed record SourceWindDefinition(int Template, MapPoint Position, int SpawnMs, IReadOnlyList<MapPoint> Route);

public enum SourceRobotRole { Robo, Chief, Mascot, Spider }
