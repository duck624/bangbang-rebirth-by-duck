using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

// Verified field order: sixcube_server.py168-389 / prebattle_selection.py.
public static class NativeRoomWire
{
    public static byte[] Player(RoomPlayer p)
    {
        using var w = new NativeWriter();
        return w.U32(p.AccountId).String(p.Bot ? $"robot-pk-{p.AccountId}" : $"csharp:{p.AccountId}")
            .String(p.Name).U8(1).U8(1).U8(0).U8(1).U8(1).U32(p.AvatarId).U32(p.DecorateId).U16(0).I16(1200)
            .U32(0).U32(0).U32(p.MilitaryStars).U32(0).String("").Bytes();
    }
    public static byte[] Other(OwnedTank t)
    {
        using var w = new NativeWriter();
        return w.U32(t.TankId).U8(t.Level).U8(0).U32(0).U8(0).U8(0).U8(0).U32(0).U32(0).U32(0)
            .U32(SourceKitRegistry.NormalizeDefaultExternalId(t.TankId, t.ExternalId)).U32(t.HaloId).U8(0).U32(0).U32(0).U32(0).U32(0).Bytes();
    }
    public static byte[] Character(RoomSeat s, bool room = false)
    {
        using var w = new NativeWriter(); if (room) w.U8(s.Ready ? 1 : 0).U8(0);
        return w.Raw(Player(s.Player)).Raw(Other(s.Player.Tank)).U32(299001).U32(0).U8(s.Camp).U16(0).Bytes();
    }
    public static SixcubeFrame Enter(MatchRoom room)
    {
        using var w = new NativeWriter();
        w.U32(room.Id).U32(room.Owner).U8(10).U8(2).U8(0).U32(0).String(room.Name).U8(0).U8(room.RoomType).U32(room.Mode)
            .U32(room.MapId).U8(0).U8(0).U8(0).U8(0).U16(room.Occupied.Count());
        foreach (var seat in room.Occupied) w.Raw(Character(seat, true));
        return new(1700, w.U16(0).Bytes());
    }
    public static SixcubeFrame Hall(IEnumerable<MatchRoom> rooms)
    {
        using var w = new NativeWriter(); var items = rooms.Where(r => r.Phase == "waiting").OrderBy(r => r.Id).ToArray(); w.U16(items.Length);
        foreach (var r in items) w.U32(r.Id).U32(r.Occupied.Count()).U32(10).U32(r.MapId).U32(r.Mode).U8(0).U8(1).U8(r.RoomType).String(r.Name).U32(0);
        return new(1724, w.U16(0).I32(0).U8(1).Bytes());
    }
    public static SixcubeFrame Operation(int op, long start, long target)
    { using var w = new NativeWriter(); return new(1701, w.U8(op).U32(start).U32(target).Bytes()); }
    public static SixcubeFrame Selection(MatchRoom room, long now)
    {
        using var w = new NativeWriter(); w.U32(room.Id).U32(room.MapId).U8(room.RoomType).U16(room.Occupied.Count());
        foreach (var seat in room.Occupied) w.Raw(Character(seat)); w.U16(room.Locked.Count);
        foreach (long account in room.Locked.Order()) w.U32(account);
        return new(1721, w.U32(Math.Max(0, (room.SelectionDeadline - now + 999) / 1000)).Bytes());
    }
    public static SixcubeFrame Selected(RoomSeat seat)
    { using var w = new NativeWriter(); return new(1727, w.U32(seat.Player.AccountId).U32(seat.Player.Tank.TankId).U32(0).U32(SourceKitRegistry.NormalizeDefaultExternalId(seat.Player.Tank.TankId, seat.Player.Tank.ExternalId)).U32(0).U32(0).Bytes()); }
    public static SixcubeFrame Locked(RoomSeat seat)
    { using var w = new NativeWriter(); return new(1728, w.U32(seat.Player.AccountId).U32(seat.Player.Tank.TankId).U32(0).Bytes()); }
    public static SixcubeFrame Start(MatchRoom room)
    {
        using var w = new NativeWriter(); w.U32(room.Id).U32(room.MapId).U8(room.RoomType).U16(room.Occupied.Count());
        foreach (var seat in room.Occupied) w.Raw(Character(seat));
        return new(1705, w.U16(0).U8(0).Bytes());
    }
    public static SixcubeFrame Error(ushort request, string message)
    {
        // cosmetic_shop.tip: S1501 uint request, int error3997, string vector.
        using var w = new NativeWriter(); return new(1501, w.U32(request).I32(3997).U16(1).String(message).Bytes());
    }
}
