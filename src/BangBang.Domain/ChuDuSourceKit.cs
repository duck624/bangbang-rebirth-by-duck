namespace BangBang.Domain;

/// <summary>Local source Chu Du: bounded contagion, untargeted fire orbs and a server-clock channel.</summary>
public sealed class ChuDuSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override void Resource(int delta, long now) => Resource(delta);
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 388100, [1] = 388201, [2] = 388301, [10] = 388401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 1 };
    private static readonly int[] ChannelBuffs = [388401, 388402, 388403, 388404, 388405, 388406, 388421];
    private sealed class CastState(int slot, int generation, MapPoint destination, SourceDecimal power) { public readonly int Slot = slot, Generation = generation; public readonly SourceDecimal Power = power; public MapPoint Destination = destination; }
    private sealed class Mark(ActorLife target) { public ActorLife Target = target; public int Generation, Version; public long End; public SourceDecimal Power; }
    private sealed class Orb(uint id, uint prop, MapPoint position, SourceDecimal power, int generation) { public readonly uint Id = id, Prop = prop; public readonly MapPoint Position = position; public readonly SourceDecimal Power = power; public readonly int Generation = generation; public bool Ignited; }
    private sealed record ResourceTick(int Generation, bool Regen) : SourceKitEvent;
    private sealed record Dot(int Target, Mark Mark) : SourceKitEvent;
    private sealed record Spread(int Target, Mark Mark, HashSet<ActorLife> Chain) : SourceKitEvent;
    private sealed record OrbTick(Orb Orb) : SourceKitEvent;
    private sealed record Ground(Orb Orb, uint Id, int Index) : SourceKitEvent;
    private sealed record Ready(CastState Cast) : SourceKitEvent;
    private sealed record Warning(CastState Cast, MapPoint Position) : SourceKitEvent;
    private sealed record SpaceImpact(CastState Cast, MapPoint Position, uint Id) : SourceKitEvent;
    private sealed record ChannelTick(CastState Cast, bool Cost) : SourceKitEvent;
    private readonly Dictionary<int, Mark> _marks = []; private readonly Dictionary<uint, Orb> _orbs = []; private readonly HashSet<ActorLife> _rewarded = [];
    private CastState? _ready, _channel; private int _eCount = 3; private long _eNext;
    public override bool CastLocked => _ready is not null;
    public override bool WalkingLocked => CastLocked;
    public override bool CcImmune(bool slow) => _channel is not null;
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 2;
    internal bool BotChanneling => _channel is not null;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(1,_eCount,_eNext)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==1){_eCount=s.Count;_eNext=s.NextCharge;}}}
public override SkillStatus Status(int slot, long now) => new(slot == 10 && _channel is not null ? 388431 : Slots[slot], slot, slot == 1 ? _eCount : -1, slot == 10 && _channel is not null ? 0 : Self.Cooldowns[slot], slot == 1 ? _eNext : 0);
    private void Resource(int delta) { if(Self.TryBorrowResource(delta,Arena.Now))return; if (Self.Stasis) return; int before = Self.Mp; Self.Mp = Math.Clamp(Self.Mp + delta, 0, (int)Self.BaseStat("iMp").TruncateInt64()); if (before != Self.Mp) Arena.Emit(new MpFact(Self.Id, Self.Mp)); }
    private void RSlot(long now) { Cooldown(10, now, true); Cooldown(10, now); }
    public override void Spawn(long now)
    {
        Self.Mp = (int)Self.BaseStat("iMp").TruncateInt64(); _rewarded.Clear(); Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, new ResourceTick(Self.Generation, true))); Arena.Emit(new MpFact(Self.Id, Self.Mp));
        foreach (int buff in new[] { 388101, 388102, 388103, 388104, 388141 }) Self.Buff(buff, now); RSlot(now);
    }
    private bool Silenced(long now) => Self.Buffs.Active(now).Any(b => b.Caster != Self.Id && IsSilence(b.Template));
    private bool IsSilence(int template) { var row = Arena.Data.Row("BuffTemplate_table", ("nBuffId", template)); return row.Int("nEffectType") is 35 or 66 && (row.Int("fEffectValB") == 0 || (row.Int("fEffectValB") & 8) != 0); }
    private void EndChannel(long now)
    { if (_channel is null) return; _channel = null; Self.Cooldowns[10] = now + Self.SkillCooldown(6000, 10); foreach (int buff in ChannelBuffs) Self.RemoveBuff(buff, now); Self.Buff(388435, now); RSlot(now); Self.SyncSpeed(now); }
    public override void Interrupt(long now)
    { if (_ready is { } cast) { _ready = null; if (cast.Slot == 10) Self.Cooldowns[10] = now + Self.SkillCooldown(6000, 10); Arena.Emit(new InterruptFact(Self.Id, Slots[cast.Slot])); Cooldown(cast.Slot, now); } EndChannel(now); Self.SyncSpeed(now); }
    public override void Update(long now)
    {
        if (_ready is { } cast && Self.Sealed(cast.Slot, now)) Interrupt(now); if (_channel is not null && Silenced(now)) EndChannel(now);
        while (_eNext != 0 && _eNext <= now) { _eCount = Math.Min(3, _eCount + 1); _eNext = _eCount < 3 ? _eNext + Self.SkillCooldown(8000) : 0; Cooldown(1, now); }
    }
    public override void CacheAim(MapPoint destination, long now) { if (Self.Alive && _channel is not null && double.IsFinite(destination.X) && double.IsFinite(destination.Y) && destination != Self.PositionAt(now)) _channel.Destination = destination; }
    private SourceActorState[] Enemies(MapPoint pos, double radius, long now) => Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= radius).ToArray();
    private bool Valid(SourceActorState target, Mark mark, long now, bool final = false) => _marks.GetValueOrDefault(target.Id) == mark && target.Alive && target.Life == mark.Target && target.Buffs.Version(388113) == mark.Version && (final ? now <= mark.End : now < mark.End && target.HasBuff(388113, now));
    private void Burn(SourceActorState target, SourceDecimal power, int generation, long now, HashSet<ActorLife>? chain = null)
    { if(Self.BorrowExecution is not null)return;
        if (!target.Alive || target.Kit.RejectBuff(Self, 388113)) return; bool direct = chain is null; if (chain is not null && chain.Contains(target.Life)) return; chain ??= []; chain.Add(target.Life);
        _marks.TryGetValue(target.Id, out var old); bool valid = old is not null && old.Generation == generation && Valid(target, old, now); var mark = valid ? old! : new Mark(target.Life);
        Self.Buff(388113, now, target, duration: 2000); mark.Version = target.Buffs.Version(388113); mark.End = now + 2000; mark.Power = power; mark.Generation = generation; _marks[target.Id] = mark;
        if (direct) { Self.Buff(388111, now, target, duration: 2000); Self.Buff(388112, now, target, duration: 2000); int stacks = target.Buffs.Get(388111, now)?.Stacks ?? 1; foreach (int buff in Enumerable.Range(388115, 5)) if (target.HasBuff(buff, now)) target.RemoveBuff(buff, now); Self.Buff(388114 + stacks, now, target, duration: 2000); }
        if (!valid) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Dot(target.Id, mark))); Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Spread(target.Id, mark, chain)));
    }
    private void Reward(SourceActorState target, int generation, long now)
    { if(Self.BorrowExecution is not null)return;
        if (!Self.Alive || Self.Generation != generation || !_rewarded.Add(target.Life)) return; Resource(15); Self.Buff(388121, now); if (_eNext != 0) _eNext = Math.Max(now, _eNext - 400);
        Self.Cooldowns[2] = Math.Max(now, Self.Cooldowns[2] - 1500); if (_channel is null) Self.Cooldowns[10] = Math.Max(now, Self.Cooldowns[10] - 300); foreach (int slot in new[] { 1, 2, 10 }) Cooldown(slot, now);
    }
    public override void TargetDied(SourceActorState target, long now) { if (_marks.Remove(target.Id, out var mark) && target.Life == mark.Target && now <= mark.End && target.Buffs.Version(388113) == mark.Version) Reward(target, mark.Generation, now); }
    private bool Hurt(SourceActorState target, SourceDecimal raw, SourceDecimal power, int generation, long now, bool burn = true, bool periodic = false, SourceDecimal steal = default)
    { bool alive = target.Alive; bool lost = Self.Damage(target, raw, now, school: "energy", periodic: periodic, lifesteal: generation == Self.Generation ? steal : 0); if (alive && !target.Alive) Reward(target, generation, now); if (lost && burn) Burn(target, power, generation, now); return lost; }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    { Self.Damage(target, flight.Raw, now, school: "energy", basic: true, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack); if (Self.Generation == flight.SourceLife.Generation) Self.RemoveBuff(388141, now); if (!target.Alive) Reward(target, flight.SourceLife.Generation, now); }
    private void NewOrb(MapPoint pos, SourceDecimal power, int generation, long now)
    { uint id = Arena.AddUntargetedOrb(Self, 388201, pos, 388205, 388206), prop = Arena.AddObject(Self, 388206, pos); var orb = new Orb(id, prop, pos, power, generation); _orbs[id] = orb; Arena.Schedule(now + 8000, new KitTickEvent(Self.Id, new OrbTick(orb))); }
    private void Ignite(Orb orb, long now, bool immediate = false) { if (_orbs.GetValueOrDefault(orb.Id) != orb) return; if (immediate) Explode(orb, now); else if (!orb.Ignited) { orb.Ignited = true; Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new OrbTick(orb))); } }
    private void Explode(Orb orb, long now)
    {
        if (!_orbs.Remove(orb.Id)) return; Arena.RemoveObject(orb.Id, true); Arena.RemoveObject(orb.Prop); Arena.Emit(new SkillFact(Self.Id, 388211, orb.Position, orb.Position, Self.Id)); bool hit = false;
        foreach (var target in Enemies(orb.Position, 168, now)) { hit |= Hurt(target, orb.Power * D("1.26"), orb.Power, orb.Generation, now); Self.Buff(388212, now, target); }
        if (hit && Self.Alive && Self.Generation == orb.Generation && _eNext != 0) { _eNext = now + ((SourceDecimal)Math.Max(0, _eNext - now) * D(".75")).RoundEvenInt64(); Cooldown(1, now); }
        uint id = Arena.AddObject(Self, 388213, orb.Position); Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Ground(orb, id, 1)));
    }
    private static bool InCone(MapPoint start, MapPoint dest, MapPoint pos)
    { double distance = SourceBattleMap.Distance(start, pos), length = SourceBattleMap.Distance(start, dest); return distance == 0 || distance <= 456 && length > 0 && ((dest.X - start.X) * (pos.X - start.X) + (dest.Y - start.Y) * (pos.Y - start.Y)) / (length * distance) >= Math.Cos(Math.PI / 24); }
    public override bool FlightStep(SourceFlight flight, long now)
    {
        if (flight.Path.Template == 388100) return false; if (now < flight.Path.Finish) { Arena.Schedule(flight.Path.Finish, new ProjectileTickEvent(flight.Id)); return true; }
        var pos = flight.Path.Destination; Arena.EndFlight(flight.Id, true); bool hit = false; foreach (var target in Enemies(pos, 168, now)) { hit |= Hurt(target, flight.Power * D("1.47"), flight.Power, flight.SourceLife.Generation, now); Self.Buff(388203, now, target); }
        if (Self.Alive && Self.Life == flight.SourceLife)
        {
            if (hit) { Self.Buff(388202, now); for (int i = 1; i <= 5; i++) Arena.Schedule(now + i * 400, new KitTickEvent(Self.Id, new ResourceTick(Self.Generation, false))); }
            var start = Self.PositionAt(now); double distance = SourceBattleMap.Distance(start, pos); if (distance > 0 && distance <= 168 && !CcImmune(false) && !Arena.Controls.CcImmune(Self.ControlState(), now)) { var dest = SourceGeometry.PointAt(pos, start, 1 + 240 / distance); Self.SetMotion(start, dest, 720, now, 1); Self.ForcedUntil = Self.Motion!.Value.End; Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 720, 1)); }
        }
        NewOrb(pos, flight.Power, flight.SourceLife.Generation, now); return true;
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case ResourceTick r: if (Self.Alive && Self.Generation == r.Generation) { if (r.Regen) Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, r)); Resource(r.Regen ? 10 : 5); } break;
            case Dot tick:
                var target = Arena.Actor(tick.Target)!; var mark = tick.Mark; if (!Valid(target, mark, now, true)) { if (_marks.GetValueOrDefault(target.Id) == mark) _marks.Remove(target.Id); return; }
                Hurt(target, (target.MaxHp - target.Hp) * D(".025"), mark.Power, mark.Generation, now, false, true);
                if (_marks.GetValueOrDefault(target.Id) == mark) { if (now < mark.End) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, tick)); else _marks.Remove(target.Id); }
                break;
            case Spread spread:
                var host = Arena.Actor(spread.Target)!; if (Valid(host, spread.Mark, now)) foreach (var victim in Enemies(host.PositionAt(now), 120, now)) Burn(victim, spread.Mark.Power, spread.Mark.Generation, now, spread.Chain); break;
            case OrbTick tick: if (_orbs.GetValueOrDefault(tick.Orb.Id) == tick.Orb) Explode(tick.Orb, now); break;
            case Ground ground:
                foreach (var victim in Enemies(ground.Orb.Position, 168, now)) Hurt(victim, ground.Orb.Power * D(".3"), ground.Orb.Power, ground.Orb.Generation, now);
                if (ground.Index < 3) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, ground with { Index = ground.Index + 1 })); else Arena.RemoveObject(ground.Id); break;
            case Ready ready:
                var cast = ready.Cast; if (!ReferenceEquals(_ready, cast) || !Self.Alive || Self.Generation != cast.Generation) return; if (Self.Sealed(cast.Slot, now)) { Interrupt(now); return; }
                _ready = null; Self.SyncSpeed(now); var pos = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, Slots[cast.Slot], pos, cast.Destination));
                if (cast.Slot == 10) { _channel = cast; foreach (int buff in ChannelBuffs[..^1]) Self.Buff(buff, now); Arena.Schedule(now + 300, new KitTickEvent(Self.Id, new ChannelTick(cast, false))); Arena.Schedule(now + 400, new KitTickEvent(Self.Id, new ChannelTick(cast, true))); RSlot(now); }
                else { Self.Buff(388302, now); foreach (var victim in Enemies(pos, 10000, now)) if (Arena.TeamVisible(Self, victim, now)) { Self.Buff(388301, now, victim); Arena.Schedule(now + 100, new KitTickEvent(Self.Id, new Warning(cast, victim.PositionAt(now)))); } }
                break;
            case Warning warning: uint id = Arena.AddObject(Self, 388311, warning.Position); Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new SpaceImpact(warning.Cast, warning.Position, id))); break;
            case SpaceImpact impact:
                Arena.RemoveObject(impact.Id, true); foreach (var victim in Enemies(impact.Position, 120, now)) { Hurt(victim, impact.Cast.Power * D("3.23"), impact.Cast.Power, impact.Cast.Generation, now); Self.Buff(388322, now, victim); }
                foreach (var orb in _orbs.Values.ToArray()) if (SourceBattleMap.Distance(impact.Position, orb.Position) <= 120) Ignite(orb, now, true); break;
            case ChannelTick tick:
                if (!ReferenceEquals(_channel, tick.Cast) || !Self.Alive || Self.Generation != tick.Cast.Generation) return; if (Silenced(now)) { EndChannel(now); return; }
                if (tick.Cost) { if (Self.Mp < 10) { EndChannel(now); return; } Resource(-10); Self.Buff(388421, now); if (Self.Mp == 0) { EndChannel(now); return; } }
                else
                {
                    var start = Self.PositionAt(now); var dest = tick.Cast.Destination; Arena.Emit(new SkillFact(Self.Id, 388411, start, dest));
                    foreach (var victim in Enemies(start, 456, now)) if (InCone(start, dest, victim.PositionAt(now))) { Self.Buff(388411, now, victim); Hurt(victim, tick.Cast.Power * D(".375") * (SourceBattleMap.Distance(start, victim.PositionAt(now)) > 408 ? D("1.5") : 1), tick.Cast.Power, tick.Cast.Generation, now, steal: D(".25")); }
                    foreach (var orb in _orbs.Values.ToArray()) if (InCone(start, dest, orb.Position)) Ignite(orb, now);
                }
                Arena.Schedule(now + (tick.Cost ? 400 : 300), new KitTickEvent(Self.Id, tick)); break;
        }
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (slot == 10 && _channel is not null && Self.Alive && !Self.Sealed(slot, now)) { EndChannel(now); return; }
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot == 1 && _eCount == 0 || slot == 10 && Self.Mp < 10 || slot != 2 && (!Arena.Map.Inside(dest) || start == dest)) return;
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 2000, 2 => 30000, _ => 6000 }, slot);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true);
        else if (slot == 1) { _eCount--; if (_eNext == 0) _eNext = now + Self.SkillCooldown(8000); var distance = Math.Min(480, SourceBattleMap.Distance(start, dest)); Arena.Shoot(Self, skill, start, dest, power * D("1.47"), "energy", power: power, rangeMultiplier: D(distance.ToString("R", System.Globalization.CultureInfo.InvariantCulture)) / 480, throughWalls: true); }
        else { _ready = new(slot, Self.Generation, dest, power); var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); Self.Position = stopped ? body : start; Self.Motion = null; Arena.Schedule(now + (slot == 2 ? 100 : 300), new KitTickEvent(Self.Id, new Ready(_ready))); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); Self.SyncSpeed(now); }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
