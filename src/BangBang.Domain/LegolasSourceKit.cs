namespace BangBang.Domain;

/// <summary>Local source Legolas: owner-specific consumable marks, piercing arrows and delayed root/rain fields.</summary>
public sealed class LegolasSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 315100, [1] = 315201, [2] = 315301, [10] = 315401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 1 };
    private static readonly int[] Marks = [315101, 315102, 315103];
    private enum FieldKind { MarkBlast, RootStart, RainStart, RootTick, RainTick }
    private sealed record Rain(int Generation, MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed class Field(uint id, MapPoint pos, SourceDecimal power, long end, FieldKind kind, int generation)
    {
        public uint Id = id;
        public readonly MapPoint Position = pos;
        public readonly SourceDecimal Power = power;
        public long End = end;
        public FieldKind Kind = kind;
        public readonly int Generation = generation;
    }
    private sealed record FieldTick(uint Token) : SourceKitEvent;
    private readonly Dictionary<uint, Field> _fields = [];
    private Rain? _ready;
    private int _eCount = 3;
    private long _eNextCharge;
    public override bool CastLocked => _ready is not null;
    internal bool BotReady => _ready is not null;
    internal int BotECount => _eCount;
    internal int BotMarkStage(SourceActorState target, long now) => Stage(target, now);
    internal bool BotHasRootNear(MapPoint point) =>
        _fields.Values.Any(f =>
            f.Kind is FieldKind.RootStart or FieldKind.RootTick &&
            SourceBattleMap.Distance(f.Position, point) <= 144);

    public override IReadOnlyList<SourceStockState> StockState() => [new(1, _eCount, _eNextCharge)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks) { foreach (var s in stocks) { if (s.Slot == 1) { _eCount = s.Count; _eNextCharge = s.NextCharge; } } }
    public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 1 ? _eCount : -1, Self.Cooldowns[slot], slot == 1 ? _eNextCharge : 0);
    public override void Update(long now)
    {
        if (_eNextCharge == 0 || now < _eNextCharge) return;
        while (_eCount < 3 && now >= _eNextCharge) { _eCount++; _eNextCharge += Self.SkillCooldown(6000); }
        if (_eCount == 3) _eNextCharge = 0;
        Cooldown(1, now);
    }
    public override void Interrupt(long now)
    { if (_ready is not null) { _ready = null; Arena.Emit(new InterruptFact(Self.Id, 315401)); } }
    private int Stage(SourceActorState target, long now) => Marks.Select((t, index) => target.HasBuff(t, now) && target.Buffs.LastCaster(t) == Self.Id ? index + 1 : 0).Max();
    private void BasicMark(SourceFlight flight, SourceActorState target, long now)
    {
        if (Self.BorrowExecution is not null) return;
        if (flight.Path.Template != 315100 || Self.Life != flight.SourceLife || !Self.Alive || !target.Alive) return;
        int stage = Math.Min(3, Stage(target, now) + 1);
        foreach (int mark in Marks) if (target.HasBuff(mark, now)) target.RemoveBuff(mark, now);
        Self.Buff(Marks[stage - 1], now, target); Self.Buff(315121, now);
    }
    private void AddField(int template, MapPoint pos, SourceDecimal power, long now, int duration, FieldKind kind, int generation)
    {
        uint id = Arena.AddObject(Self, template, pos); _fields[id] = new(id, pos, power, now + duration, kind, generation);
        Arena.Schedule(now + duration, new KitTickEvent(Self.Id, new FieldTick(id)));
    }
    private void Detonate(SourceActorState target, SourceDecimal power, int generation, long now)
    {
        int stage = Stage(target, now); if (stage == 0 || !target.Alive) return;
        foreach (int mark in Marks) if (target.HasBuff(mark, now)) target.RemoveBuff(mark, now);
        Self.Buff(315112, now, target);
        if (stage == 3) { AddField(315104, target.PositionAt(now), power, now, 400, FieldKind.MarkBlast, generation); return; }
        var vamp = Self.Alive && Self.Generation == generation ? D(".5") : 0;
        Self.Damage(target, power * (stage == 1 ? D(".5") : 1), now, school: "physical", lifesteal: vamp);
    }
    private void Push(SourceActorState target, MapPoint start, long now)
    {
        if (target.Kit.CcImmune(false) || Arena.Controls.CcImmune(target.ControlState(), now)) return;
        var current = target.PositionAt(now); double distance = SourceBattleMap.Distance(start, current); if (distance == 0) return;
        var origin = target.StopPosition(now); double safeDistance = SourceBattleMap.Distance(start, origin);
        var dest = Arena.Map.Clamp(safeDistance != 0 ? SourceGeometry.PointAt(start, origin, 1 + 72 / safeDistance) : SourceGeometry.PointAt(start, current, 72 / distance));
        double? wall = Arena.Map.WallContact(origin, dest, 36);
        if (wall.HasValue) dest = SourceGeometry.PointAt(origin, dest, Math.Max(0, wall.Value - .001));
        dest = new(Math.Round(dest.X, MidpointRounding.ToEven), Math.Round(dest.Y, MidpointRounding.ToEven));
        if (origin != current) { target.Position = origin; target.Motion = null; }
        target.Kit.Interrupt(now); if (origin != current) Arena.Emit(new PositionFact(target.Id, origin));
        target.SetMotion(origin, dest, 720, now, 3); target.ForcedUntil = target.Motion!.Value.End;
        Arena.Emit(new PositionFact(target.Id, target.Motion.Value.Destination, 720, 3));
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Rain rain:
                if (!ReferenceEquals(_ready, rain) || !Self.Alive || Self.Generation != rain.Generation) return;
                _ready = null;
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(rain.Destination, a.PositionAt(now)) <= 144).ToArray()) Detonate(target, rain.Power, rain.Generation, now);
                AddField(315402, rain.Destination, rain.Power, now, 500, FieldKind.RainStart, rain.Generation); break;
            case FieldTick tick:
                if (!_fields.TryGetValue(tick.Token, out var field)) return;
                if (field.Kind is FieldKind.RootStart or FieldKind.RainStart)
                {
                    bool root = field.Kind == FieldKind.RootStart; _fields.Remove(field.Id); Arena.RemoveObject(field.Id, true);
                    field.Id = Arena.AddObject(Self, root ? 315304 : 315403, field.Position); field.End = now + (root ? 2000 : 3000);
                    field.Kind = root ? FieldKind.RootTick : FieldKind.RainTick; _fields[field.Id] = field;
                    Arena.Schedule(root ? now : now + 750, new KitTickEvent(Self.Id, new FieldTick(field.Id))); return;
                }
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(field.Position, a.PositionAt(now)) <= 144).ToArray())
                {
                    if (field.Kind == FieldKind.RootTick)
                    { if (now < field.End) Self.Buff(315305, now, target, duration: checked((int)Math.Min(750, field.End - now))); }
                    else
                    {
                        var vamp = field.Kind == FieldKind.MarkBlast && Self.Alive && Self.Generation == field.Generation ? D(".5") : 0;
                        Self.Damage(target, field.Power * (field.Kind == FieldKind.MarkBlast ? 2 : D(".75")), now, school: "physical", lifesteal: vamp, periodic: field.Kind == FieldKind.RainTick);
                        if (field.Kind == FieldKind.RainTick) { Self.Buff(315405, now, target); Detonate(target, field.Power, field.Generation, now); }
                    }
                }
                if (field.Kind == FieldKind.MarkBlast || now >= field.End) { _fields.Remove(field.Id); Arena.RemoveObject(field.Id, true); }
                else Arena.Schedule(Math.Min(now + 750, field.End), new KitTickEvent(Self.Id, new FieldTick(field.Id)));
                break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    { Self.Damage(target, flight.Raw, now, school: "physical", basic: flight.Basic, attackKey: flight.AttackKey); BasicMark(flight, target, now); }
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; if (path.Template is not (315100 or 315201 or 315301)) return false;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        var contacts = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !flight.Hits.Contains(a.Life))
            .Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous, now), flight.Basic ? 36 : 84)))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).ToArray();
        foreach (var (target, _) in contacts)
        {
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)))
            { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            flight.Hits.Add(target.Life); var pos = target.PositionAt(now);
            Self.Damage(target, flight.Raw, now, school: "physical", basic: flight.Basic, attackKey: flight.AttackKey);
            if (flight.Basic) { BasicMark(flight, target, now); Arena.EndFlight(flight.Id, true); return true; }
            Detonate(target, flight.Power, flight.SourceLife.Generation, now);
            if (path.Template == 315301)
            { AddField(315303, pos, flight.Power, now, 200, FieldKind.RootStart, flight.SourceLife.Generation); Arena.EndFlight(flight.Id, true); return true; }
            if (!target.Alive) continue;
            if (target.HasBuff(315203, now) && target.Buffs.LastCaster(315203) == Self.Id) { target.RemoveBuff(315203, now); Push(target, path.Start, now); }
            else Self.Buff(315203, now, target);
        }
        if (now >= path.Finish) Arena.EndFlight(flight.Id, false);
        else { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (!Arena.Map.Inside(dest) || slot != 10 && dest == start || slot == 1 && _eCount == 0 || slot == 10 && SourceBattleMap.Distance(start, dest) > 600) return;
        var power = Self.Stat("iAttack", now);
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 1000, 2 => 25000, _ => 10000 }, slot);
        if (slot == 10)
        {
            _ready = new(Self.Generation, dest, power);
            var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false, cancelMotion: true);
            Self.Position = stopped ? body : start; Self.Motion = null;
            Arena.Schedule(now + 200, new KitTickEvent(Self.Id, _ready)); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); Self.Buff(315411, now);
        }
        else
        {
            if (slot == 1) { _eCount--; if (_eNextCharge == 0) _eNextCharge = now + Self.SkillCooldown(6000); }
            Arena.Shoot(Self, skill, start, dest, power * (slot switch { 0 => D("1.5"), 1 => D("2.01"), _ => D("4.37") }), "physical", basic: slot == 0,
                speedMultiplier: slot == 0 ? 1.5 : 1, power: power, throughWalls: true);
        }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
