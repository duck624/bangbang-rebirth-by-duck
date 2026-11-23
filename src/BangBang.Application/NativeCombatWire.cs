using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

public sealed record NativeBuffInfo(int TemplateId, long InstanceId, int Stacks, long CasterId);
public sealed record NativeSkillProps(int SkillId, int Slot, int Count = -1, ulong EndTime = 0, ulong NextChargeTime = 0);
public sealed record NativeActorSnapshot(int ObjectId, long AccountId, string Name, int TankLevel, int Camp, MapPoint Position,
    int Hp, int MaxHp, int Mp, int MaxMp, int Shield = 0, int BattleLevel = 1, int BattleExp = 0, int Lives = -1,
    IReadOnlyList<NativeBuffInfo>? Buffs = null);

/// <summary>Pure source battle_entry.py/combat_protocol.py serializers. They do not start a match or calculate damage.</summary>
public static class NativeCombatWire
{
    private static int Coordinate(double v)
    {
        if (!double.IsFinite(v)) throw new ArgumentException("Tọa độ không hữu hạn.");
        return checked((short)Math.Round(v, MidpointRounding.ToEven));
    }
    public static byte[] Props(NativeSkillProps p)
    { using var w = new NativeWriter(); return w.U32(p.SkillId).U8(p.Slot).I8(p.Count).U64(p.EndTime).U64(p.NextChargeTime).Bytes(); }
    public static SixcubeFrame Cooldown(int owner, NativeSkillProps p)
    { using var w = new NativeWriter(); return new(1572, w.Raw(Props(p)).U32(owner).Bytes()); }
    public static byte[] Move(int owner, MapPoint position, int speed, int kind, int direction = 8)
    { using var w = new NativeWriter(); return w.U32(owner).I16(Coordinate(position.X)).I16(Coordinate(position.Y)).I16(speed).U8(direction).U8(kind).Bytes(); }
    public static byte[] Fire(long id, int owner, MapPoint start, MapPoint dest, int speed, int template)
    { using var w = new NativeWriter(); return w.U32(id).U32(owner).I16(Coordinate(start.X)).I16(Coordinate(start.Y)).I16(Coordinate(dest.X)).I16(Coordinate(dest.Y)).I16(speed).U32(template).Bytes(); }
    public static byte[] Skill(int owner, int template, MapPoint start, MapPoint dest, int target = 0, int ready = 0)
    { using var w = new NativeWriter(); return w.U32(owner).U32(target).U32(template).I16(Coordinate(start.X)).I16(Coordinate(start.Y)).I16(Coordinate(dest.X)).I16(Coordinate(dest.Y)).U8(ready).U8(1).Bytes(); }
    public static byte[] Value(int owner, int value)
    { using var w = new NativeWriter(); return w.U32(owner).I32(value).Bytes(); }
    public static byte[] Identifier(long id) { using var w = new NativeWriter(); return w.U32(id).Bytes(); }
    public static SixcubeFrame Stop(int scene, int owner, MapPoint position)
    { using var w = new NativeWriter(); return new(1554, w.U32(scene).U32(owner).I16(Coordinate(position.X)).I16(Coordinate(position.Y)).Bytes()); }
    public static SixcubeFrame Scene(IReadOnlyList<byte[]>? moves = null, IReadOnlyList<byte[]>? fires = null, IReadOnlyList<byte[]>? skills = null,
        IReadOnlyList<byte[]>? hp = null, IReadOnlyList<byte[]>? mp = null, IReadOnlyList<byte[]>? blown = null, IReadOnlyList<byte[]>? removed = null,
        IReadOnlyList<byte[]>? expired = null, IReadOnlyList<byte[]>? shields = null)
    {
        using var w = new NativeWriter();
        foreach (var vector in new[] { moves, fires, skills, hp, null, mp, blown, removed, expired, shields })
        { w.U16(vector?.Count ?? 0); if (vector is not null) foreach (var record in vector) w.Raw(record); }
        return new(1564, w.Bytes());
    }
    public static byte[] Actor(NativeActorSnapshot a)
    {
        using var w = new NativeWriter();
        var buffs = a.Buffs ?? (a.TankLevel == 6 ? [new NativeBuffInfo(15001, (7L << 26) - 1 - a.ObjectId, 1, a.ObjectId)] : []);
        w.U32(a.ObjectId).U32(a.AccountId).I16(Coordinate(a.Position.X)).I16(Coordinate(a.Position.Y)).I32(a.Hp).I32(a.MaxHp).U8(0).U8(a.Camp).String(a.Name).U16(buffs.Count);
        foreach (var b in buffs) w.U32(b.TemplateId).U32(b.InstanceId).U8(b.Stacks).U32(b.CasterId);
        return w.I16(a.Lives).U32(a.BattleExp).U8(a.BattleLevel).U8(a.TankLevel).I32(a.Mp).I32(a.MaxMp).I32(a.Shield).Bytes();
    }
    public static IReadOnlyList<SixcubeFrame> Self(NativeActorSnapshot a, int fireInterval, int speed, IReadOnlyList<NativeSkillProps> skills, int kills = 0, int deaths = 0, int assists = 0)
    {
        using var w = new NativeWriter(); w.Raw(Actor(a)).I16(Math.Clamp(fireInterval, short.MinValue, short.MaxValue)).I16(speed).U16(skills.Count);
        foreach (var p in skills) w.Raw(Props(p));
        w.U16(0).U8(Math.Min(255, kills)).U8(Math.Min(255, deaths)).U8(Math.Min(255, assists));
        var packets = new List<SixcubeFrame> { new(1550, w.Bytes()) };
        if (fireInterval < short.MinValue || fireInterval > short.MaxValue)
        { using var correction = new NativeWriter(); packets.Add(new(1560, correction.U32(a.AccountId).U8(4).I32(fireInterval).Bytes())); }
        return packets;
    }
    public static SixcubeFrame Others(IReadOnlyList<NativeActorSnapshot> actors)
    { using var w = new NativeWriter(); w.U16(actors.Count); foreach (var actor in actors) w.Raw(Actor(actor)); return new(1551, w.Bytes()); }
    public static SixcubeFrame Entered(long startSeconds)
    { using var w = new NativeWriter(); return new(1586, w.U32(startSeconds).U8(0).Bytes()); }
}
