using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

/// <summary>Turns committed domain facts into native presentation packets; never computes gameplay damage.</summary>
public static class NativeBattlePresentation
{
    public static NativeActorSnapshot Actor(SourceActorState a, long now) => new(a.Id, a.Info.AccountId, a.Info.Name, a.Info.TankLevel, a.Camp, a.PositionAt(now),
        checked((int)a.Hp.CeilingInt64()), checked((int)a.MaxHp.CeilingInt64()), a.Mp, checked((int)a.BaseStat("iMp").TruncateInt64()),
        checked((int)a.Shields.Where(s => s.ExpiresMs > now).Aggregate((SourceDecimal)0, (sum, s) => sum + s.Remaining).CeilingInt64()), a.BattleLevel, a.BattleExperience);
    public static NativeSkillProps Props(SkillStatus status) => new(status.Skill, status.Slot, status.Count, checked((ulong)status.End), checked((ulong)status.NextCharge));
    public static IReadOnlyList<NativeSkillProps> Skills(SourceActorState a, long now)
    {
        var rows = new List<NativeSkillProps>(); var stats = a.Arena.Data.TankStats(a.Info.TankId, a.Info.TankLevel, a.Info.Strengthen);
        var basis = a.Arena.Data.Row("TankBaseTemplate_table", ("nTankId", a.Info.TankId));
        foreach (var (field, slot) in new[] { ("nBullet", 0), ("nSkill1", 1), ("nSkill2", 2), ("nSkill3", 3), ("nSkill4", 10) })
        {
            int id = int.Parse(stats.GetValueOrDefault(field) is not (null or "" or "0") ? stats[field] : basis.Text(field) is "" ? "0" : basis.Text(field), System.Globalization.CultureInfo.InvariantCulture);
            // battle_entry.py: Kurumi's virtual370101 has no SkillTemplate row;
            // its real passive is part of R370401, so there is no separate UI slot.
            if (a.Info.TankId == 10000095 && slot == 3 && id == 370101) continue;
            if (id == 0) continue;
            if (a.Kit.Slots.ContainsKey(slot)) rows.Add(Props(a.Kit.Status(slot, now)));
            else rows.Add(new(id, slot, a.Arena.Data.Row("SkillTemplate_table", ("nId", id)).Int("iStackCount")));
        }
        return rows;
    }
    public static IReadOnlyList<SixcubeFrame> Entry(SourceBattleArena arena, int viewerId, long startSeconds, int scene)
    {
        var viewer = arena.Actor(viewerId) ?? throw new ArgumentException("Không tìm thấy người xem trận.");
        var result = new List<SixcubeFrame> { NativeCombatWire.Entered(startSeconds) };
        result.AddRange(NativeCombatWire.Self(Actor(viewer, arena.Now), viewer.FireInterval(arena.Now), viewer.Speed(arena.Now), Skills(viewer, arena.Now)));
        result.Add(NativeCombatWire.Others(arena.Actors.Where(a => a != viewer && a.InRoom && a.Info.Summon is null).Select(a => Actor(a, arena.Now)).ToArray()));
        var recovery = arena.PresentationSnapshot();
        // Dựng NPC trước khi gửi buff/motion tham chiếu nó; bộ giảm trạng thái JS thay buff vector khi NPC_ADD.
        result.AddRange(ForViewer(arena, viewerId, scene, recovery.Where(e => e.Fact is ObjectAddedFact).ToArray()));
        foreach (var a in arena.Actors.Where(a => a.InRoom)) foreach (var b in a.Buffs.Active(arena.Now))
            result.Add(BuffAdded(new(a.Id, b.Template, (uint)b.Instance, b.Stacks, b.Caster, b.End == long.MaxValue ? -1 : checked((int)Math.Max(0, b.End - arena.Now)))));
        result.AddRange(ForViewer(arena, viewerId, scene, recovery.Where(e => e.Fact is not ObjectAddedFact).ToArray()));
        // Source map101 has no PK score marker or invented PvE result data.
        return result;
    }
    private static SixcubeFrame BuffAdded(BuffAddedFact b)
    { using var w = new NativeWriter(); return new(1558, w.U32(b.Owner).U32(b.Template).U32(b.Instance).U8(b.Stacks).U32(b.Caster).U32(unchecked((uint)b.Duration)).Bytes()); }
    public static IReadOnlyList<SixcubeFrame> ForViewer(SourceBattleArena arena, int viewerId, int scene, IReadOnlyList<BattleFactEnvelope> facts)
    {
        var viewer = arena.Actor(viewerId) ?? throw new ArgumentException("Không tìm thấy người xem trận.");
        var result = new List<SixcubeFrame>();
        foreach (var envelope in facts)
        {
            if (envelope.OnlyViewer.HasValue && envelope.OnlyViewer != viewerId || envelope.ExcludeViewer == viewerId) continue;
            using var w = new NativeWriter();
            switch (envelope.Fact)
            {
                case BuffAddedFact b: result.Add(BuffAdded(b)); break;
                case BuffRemovedFact b: result.Add(new(1559, w.U32(b.Owner).U32(b.Instance).Bytes())); break;
                case BuffRefreshedFact b: result.Add(new(1581, w.U32(b.Instance).U32(unchecked((uint)b.Duration)).U8(b.Stacks).Bytes())); break;
                case MatchRoundResetFact reset:
                    foreach (var b in reset.Buffs) { using var remove = new NativeWriter(); result.Add(new(1559, remove.U32(b.Owner).U32(b.Instance).Bytes())); }
                    result.Add(NativeCombatWire.Scene(removed: reset.Objects.Select(id => NativeCombatWire.Identifier(id)).ToArray()));
                    result.AddRange(Entry(arena, viewerId, scene: scene, startSeconds: 0).Where(f => f.MessageId != 1586)); break;
                case PositionFact p:
                    result.Add(p.Speed == 0 && p.Kind == 5 && p.Direction == 8 ? NativeCombatWire.Stop(scene, p.Owner, p.Position)
                        : NativeCombatWire.Scene(moves: [NativeCombatWire.Move(p.Owner, p.Position, p.Speed, p.Kind, p.Direction)])); break;
                case SkillFact s: result.Add(NativeCombatWire.Scene(skills: [NativeCombatWire.Skill(s.Owner, s.Skill, s.Start, s.Destination, s.Target, s.Ready)])); break;
                case ProjectileFact b: result.Add(NativeCombatWire.Scene(fires: [NativeCombatWire.Fire(b.Id, b.Owner, b.Start, b.Destination, b.Speed, b.Template)])); break;
                case ProjectileEndFact b:
                    result.Add(b.Blown ? NativeCombatWire.Scene(blown: [NativeCombatWire.Identifier(b.Id)]) : NativeCombatWire.Scene(expired: [NativeCombatWire.Identifier(b.Id)])); break;
                case ProjectileAimFact b:
                    result.Add(new(1562, w.U32(b.Id).I16(checked((short)Math.Round(b.Start.X, MidpointRounding.ToEven))).I16(checked((short)Math.Round(b.Start.Y, MidpointRounding.ToEven)))
                        .I16(checked((short)Math.Round(b.Destination.X, MidpointRounding.ToEven))).I16(checked((short)Math.Round(b.Destination.Y, MidpointRounding.ToEven))).Bytes())); break;
                case HpFact h:
                    if (h.Delta != 0) result.Add(new(1605, w.U16(1).U32(h.Owner).I32(h.Delta).U8(h.Critical && h.Delta < 0 ? 1 : 0).U32(h.Credit).Bytes()));
                    result.Add(NativeCombatWire.Scene(hp: [NativeCombatWire.Value(h.Owner, h.Hp)])); break;
                case MpFact m: result.Add(NativeCombatWire.Scene(mp: [NativeCombatWire.Value(m.Owner, m.Mp)])); break;
                case ShieldFact s: result.Add(NativeCombatWire.Scene(shields: [NativeCombatWire.Value(s.Owner, s.Amount)])); break;
                case AttributeFact a: result.Add(new(1560, w.U32(a.Account).U8(a.Field).I32(a.Value).Bytes())); break;
                case CooldownFact c:
                    {
                        var owner = arena.Actor(c.Owner);
                        if (owner is null || c.Owner != viewerId && (c.Status.Slot != 2 || !owner.InRoom || owner.Camp != viewer.Camp)) break;
                        var status = c.Status;
                        if (c.Changed && c.Owner == viewerId) { result.Add(new(1579, NativeCombatWire.Props(Props(status)))); break; }
                        if (c.Owner != viewerId && status.Count == 0) status = status with { End = Math.Max(status.End, status.NextCharge) };
                        result.Add(NativeCombatWire.Cooldown(c.Owner, Props(status))); break;
                    }
                case InterruptFact i: result.Add(new(1583, w.U32(i.Owner).U32(i.Skill).Bytes())); break;
                case AutoBulletFact: result.Add(new(1590, [])); break;
                case DeathDelayFact d: result.Add(new(1553, w.U32(d.Account).I32(d.Delay).Bytes())); break;
                case ActorRespawnFact r:
                    {
                        var snapshot = r.Snapshot; var actor = arena.Actor(snapshot.Info.ObjectId)!;
                        var view = new NativeActorSnapshot(snapshot.Info.ObjectId, snapshot.Info.AccountId, snapshot.Info.Name, snapshot.Info.TankLevel, snapshot.Info.Camp,
                            snapshot.Position, snapshot.Hp, snapshot.MaxHp, snapshot.Mp, snapshot.MaxMp, snapshot.Shield, actor.BattleLevel, actor.BattleExperience);
                        if (snapshot.Info.ObjectId == viewerId)
                        {
                            var bySlot = snapshot.Skills.ToDictionary(s => s.Slot);
                            var skills = Skills(actor, arena.Now).Select(s => bySlot.TryGetValue(s.Slot, out var frozen) ? Props(frozen) : s).ToArray();
                            result.AddRange(NativeCombatWire.Self(view, snapshot.FireInterval, snapshot.Speed, skills));
                        }
                        else result.Add(new(1552, NativeCombatWire.Actor(view)));
                        break;
                    }
                case ObjectAddedFact o:
                    if (o.AlliesOnly && o.Camp != viewer.Camp) break;
                    w.U32(scene).U32(o.Id).U32(o.Template).I16(checked((short)Math.Round(o.Position.X, MidpointRounding.ToEven))).I16(checked((short)Math.Round(o.Position.Y, MidpointRounding.ToEven)))
                        .I32(o.Hp).U8(o.Camp).I32(o.MaxHp ?? o.Hp).U32(o.Owner).I32(o.Shield).U16(o.Buffs?.Count ?? 0);
                    foreach (var buff in o.Buffs ?? []) w.U32(buff.Template).U32(buff.Instance).U8(1).U32(o.Owner);
                    result.Add(new(1556, w.Bytes())); break;
                case ObjectRemovedFact o:
                    result.Add(o.Destroyed ? NativeCombatWire.Scene(removed: [NativeCombatWire.Identifier(o.Id)]) : NativeCombatWire.Scene(expired: [NativeCombatWire.Identifier(o.Id)])); break;
                default:
                    var match = NativeMatchPresentation.Serialize(envelope.Fact, scene);
                    if (match is null) throw new InvalidOperationException("Chưa có serializer cho hiệu ứng chiến đấu này.");
                    result.Add(match); break;
            }
        }
        return result;
    }
}
