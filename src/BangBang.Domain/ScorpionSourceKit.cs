namespace BangBang.Domain;

/// <summary>Local source Scorpion: a single refreshed poison clock per victim and one-time Space consumption.</summary>
public sealed class ScorpionSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 343100, [1] = 343201, [2] = 343301, [10] = 343401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 2 };
    private static readonly int[] PoisonBuffs = Enumerable.Range(343111, 10).ToArray();
    private static readonly SourceDecimal[] Dot = new[] { ".10", ".13", ".16", ".20", ".24", ".31", ".38", ".48", ".60", ".75" }.Select(SourceDecimal.Parse).ToArray();
    private sealed class Mark(ActorLife target) { public readonly ActorLife Target = target; public int Stacks, Template, Version, SourceGeneration; public long End; public SourceDecimal Power; }
    private sealed record PoisonTick(int Target, Mark Mark) : SourceKitEvent;
    private sealed record Spray(int Generation, SourceDecimal Power, MapPoint Direction);
    private sealed record SprayTick(Spray Cast, int Index) : SourceKitEvent;
    private sealed record Expire(uint Id) : SourceKitEvent;
    private readonly Dictionary<int, Mark> _marks = [];
    private Spray? _spray;
    private int _spaceCount = 2;
    private long _spaceNext;
    public override bool AcceptsOutsideAim(int slot, long now) => slot is 1 or 2;
    internal bool BotSpray => _spray is not null;
    internal int BotMarkStacks(SourceActorState target, long now) =>
        _marks.TryGetValue(target.Id, out var mark) &&
        mark.SourceGeneration == Self.Generation &&
        Valid(target, mark, now)
            ? mark.Stacks
            : 0;

    public override IReadOnlyList<SourceStockState> StockState() => [new(2, _spaceCount, _spaceNext)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks) { foreach (var s in stocks) { if (s.Slot == 2) { _spaceCount = s.Count; _spaceNext = s.NextCharge; } } }
    public override SkillStatus Status(int slot, long now) => new(slot == 0 && Self.HasBuff(343201, now) ? 343211 : Slots[slot], slot, slot == 2 ? _spaceCount : -1, Self.Cooldowns[slot], slot == 2 ? _spaceNext : 0);
    private void BasicSlot(long now) { Cooldown(0, now, true); Cooldown(0, now); }
    public override void Spawn(long now) { Self.Buff(343101, now); Self.Buff(343102, now); BasicSlot(now); }
    public override void BuffRemovedState(int template, bool existed, long now) { if (template == 343201 && existed) BasicSlot(now); }
    public override void Update(long now)
    {
        if (_spaceNext == 0 || now < _spaceNext) return;
        while (_spaceCount < 2 && now >= _spaceNext) { _spaceCount++; _spaceNext += Self.SkillCooldown(15000); }
        if (_spaceCount == 2) _spaceNext = 0; Cooldown(2, now);
    }
    public override void Interrupt(long now) => _spray = null;
    public override void TargetDied(SourceActorState target, long now) => _marks.Remove(target.Id);
    private bool Valid(SourceActorState target, Mark mark, long now, bool final = false) => _marks.TryGetValue(target.Id, out var live) && ReferenceEquals(live, mark) && target.Alive && target.Life == mark.Target && target.Buffs.Version(mark.Template) == mark.Version && (final ? now <= mark.End : now < mark.End && target.HasBuff(mark.Template, now));
    private void Poison(SourceActorState target, SourceDecimal power, int generation, long now)
    {
        if (Self.BorrowExecution is not null) return;
        if (!target.Alive || target.Kit.RejectBuff(Self, 343111)) return;
        _marks.TryGetValue(target.Id, out var old); bool valid = old is not null && old.SourceGeneration == generation && Valid(target, old, now);
        int count = valid ? Math.Min(10, old!.Stacks + 1) : 1;
        foreach (int buff in PoisonBuffs) if (target.HasBuff(buff, now)) target.RemoveBuff(buff, now);
        int template = PoisonBuffs[count - 1]; Self.Buff(template, now, target);
        var mark = valid ? old! : new Mark(target.Life);
        mark.Stacks = count; mark.Template = template; mark.Version = target.Buffs.Version(template); mark.End = now + 5000; mark.Power = power; mark.SourceGeneration = generation;
        _marks[target.Id] = mark; if (!valid) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new PoisonTick(target.Id, mark)));
    }
    private void Consume(SourceActorState target, long now)
    { if (_marks.Remove(target.Id, out var mark) && target.HasBuff(mark.Template, now) && target.Buffs.LastCaster(mark.Template) == Self.Id) target.RemoveBuff(mark.Template, now); }
    private void Explode(SourceActorState target, MapPoint center, int stacks, SourceDecimal power, long now)
    {
        var raw = power * (1 + D(".5") * ((stacks - 1) / 3));
        foreach (var victim in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(center, a.PositionAt(now)) <= 120).ToArray()) Self.Damage(victim, raw, now, school: "energy", lifesteal: D(".25"));
        if (stacks == 10) { Self.Buff(343321, now, target); Self.Buff(343322, now, target); }
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Expire expire: Arena.RemoveObject(expire.Id); break;
            case PoisonTick tick:
                var target = Arena.Actor(tick.Target)!; var mark = tick.Mark;
                if (!Valid(target, mark, now, true)) { if (_marks.TryGetValue(target.Id, out var current) && ReferenceEquals(current, mark)) _marks.Remove(target.Id); return; }
                var steal = Self.Alive && Self.Generation == mark.SourceGeneration ? D(".5") : 0;
                Self.Damage(target, mark.Power * Dot[mark.Stacks - 1], now, school: "energy", lifesteal: steal, periodic: true);
                if (_marks.TryGetValue(target.Id, out var active) && ReferenceEquals(active, mark))
                { if (now < mark.End) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, tick)); else _marks.Remove(target.Id); }
                break;
            case SprayTick tick:
                var cast = tick.Cast; if (!ReferenceEquals(_spray, cast) || !Self.Alive || Self.Generation != cast.Generation) return;
                var center = Self.PositionAt(now); var dest = Rounded(new(center.X + cast.Direction.X * 480, center.Y + cast.Direction.Y * 480)); Arena.Emit(new SkillFact(Self.Id, 343401, center, dest));
                foreach (var victim in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable).ToArray())
                {
                    var pos = victim.PositionAt(now); double distance = SourceBattleMap.Distance(center, pos), dot = (pos.X - center.X) * cast.Direction.X + (pos.Y - center.Y) * cast.Direction.Y;
                    if (distance <= 480 && (distance == 0 || dot >= distance * Math.Cos(Math.PI / 12)))
                    { Self.Damage(victim, cast.Power * D(".58"), now, school: "energy"); Poison(victim, cast.Power, cast.Generation, now); }
                }
                if (tick.Index < 4 && ReferenceEquals(_spray, cast)) Arena.Schedule(now + 300, new KitTickEvent(Self.Id, new SprayTick(cast, tick.Index + 1)));
                else if (ReferenceEquals(_spray, cast)) _spray = null;
                break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) { Self.Damage(target, flight.Raw, now, school: "energy", basic: true, attackKey: flight.AttackKey); Poison(target, flight.Power, flight.SourceLife.Generation, now); }
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; bool enhanced = path.Template == 343211;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        double? wall = enhanced ? null : Arena.Map.WallContact(start, end);
        var contacts = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && !flight.Hits.Contains(a.Life))
            .Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous, now), enhanced ? 60 : 36)))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).ToArray();
        foreach (var (target, hit) in contacts)
        {
            if (wall.HasValue && hit >= wall) break; flight.Hits.Add(target.Life);
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)))
            { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            Hit(flight, target, now); if (!enhanced) { Arena.EndFlight(flight.Id, true); return true; }
        }
        if (now >= path.Finish || wall.HasValue) Arena.EndFlight(flight.Id, wall.HasValue);
        else { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot == 2 && _spaceCount == 0) return;
        if (slot is 0 or 10 && (!Arena.Map.Inside(dest) || start == dest)) return;
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 6000, 2 => 5000, _ => 8000 }, slot);
        if (slot == 0) Arena.Shoot(Self, Self.HasBuff(343201, now) ? 343211 : skill, start, dest, power, "energy", basic: true, power: power);
        else if (slot == 1) { foreach (int buff in new[] { 343201, 343202, 343203 }) Self.Buff(buff, now); BasicSlot(now); }
        else if (slot == 10)
        { double length = SourceBattleMap.Distance(start, dest); _spray = new(Self.Generation, power, new((dest.X - start.X) / length, (dest.Y - start.Y) / length)); Event(new SprayTick(_spray, 0), now); }
        else
        {
            if (_spaceCount == 2) _spaceNext = now + Self.SkillCooldown(15000); _spaceCount--;
            var targets = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && SourceBattleMap.Distance(start, a.PositionAt(now)) <= 600).ToArray();
            var explosions = new List<(SourceActorState Target, MapPoint Position, int Stacks)>();
            foreach (var target in targets) if (_marks.TryGetValue(target.Id, out var mark) && Valid(target, mark, now)) { explosions.Add((target, target.PositionAt(now), mark.Stacks)); Consume(target, now); }
            Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id)); uint id = Arena.AddObject(Self, 343303, start); Arena.Schedule(now + 300, new KitTickEvent(Self.Id, new Expire(id)));
            foreach (var target in targets) { Self.Damage(target, power * D("2.37"), now, school: "energy", lifesteal: D(".5")); foreach (int buff in new[] { 343302, 343304, 343305 }) Self.Buff(buff, now, target); }
            foreach (var (target, center, stacks) in explosions) Explode(target, center, stacks, power, now);
        }
        Cooldown(slot, now);
    }
    private static MapPoint Rounded(MapPoint p) => new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven));
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
