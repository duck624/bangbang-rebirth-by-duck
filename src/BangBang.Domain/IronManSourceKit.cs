namespace BangBang.Domain;

/// <summary>Human IronMan source executor. Bot beam rotation needs the separate source AI controller.</summary>
public sealed class IronManSourceKit : SourceBattleKit
{
    public IronManSourceKit(SourceActorState self) : base(self)
    { if (!self.Info.Human) throw new UnresolvedFormulaException("Bộ điều khiển tia của bot Iron Man chưa được chuyển."); }
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 363100, [1] = 363201, [2] = 363301, [10] = 363401 };
    private static readonly int[] ChannelBuffs = [363301, 363303, 363304, 363302, 363308, 363309];
    private sealed record SkillCast(int Slot, MapPoint Start, MapPoint Destination, SourceDecimal Power, int Generation);
    private sealed record Prepared(SkillCast Cast) : SourceKitEvent;
    private sealed record ShieldReturn(int Generation, int Epoch) : SourceKitEvent;
    private sealed record AreaStart(uint Object, MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed record AreaTick(MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed record AreaEnd(uint Object) : SourceKitEvent;
    private sealed record ChannelTick(SkillCast Cast, int Kind) : SourceKitEvent;
    private SkillCast? _ready, _channel;
    private MapPoint _channelDestination;
    private bool _cancelAvailable;
    private int _shieldEpoch;
    public override bool CastLocked => _ready is not null || _channel is not null;
    public override bool WalkingLocked => _channel is not null;
    public override SkillStatus Status(int slot, long now) => new(slot == 2 && _cancelAvailable ? 363601 : Slots[slot], slot, -1,
        slot == 2 && _cancelAvailable ? 0 : Self.Cooldowns[slot], 0);
    public override void Spawn(long now) { _shieldEpoch++; Self.AddShield(363102, Self.MaxHp * D(".3"), now); }
    public override void ShieldBroken(int template, long now)
    {
        if (template != 363102) return;
        _shieldEpoch++; Self.Buff(363104, now);
        if (Self.Alive)
        { Self.Buff(363103, now); Arena.Schedule(now + 15000, new KitTickEvent(Self.Id, new ShieldReturn(Self.Generation, _shieldEpoch))); }
        foreach (var target in Enemies().Where(a => SourceBattleMap.Distance(Self.PositionAt(now), a.PositionAt(now)) <= 300).ToArray())
            Self.Damage(target, Self.Stat("iAttack", now) * D("2.36"), now);
    }
    private IEnumerable<SourceActorState> Enemies() => Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable);
    public override void Interrupt(long now)
    {
        if (_ready is { } ready) { _ready = null; Arena.Emit(new InterruptFact(Self.Id, Slots[ready.Slot])); }
        if (_channel is null) return;
        _channel = null; _cancelAvailable = false;
        foreach (int template in ChannelBuffs.Append(363601)) Self.RemoveBuff(template, now);
        Cooldown(2, now, true); Cooldown(2, now);
    }
    public override void Died(long now) { _ready = _channel = null; _cancelAvailable = false; _shieldEpoch++; }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    {
        Self.Damage(target, flight.Raw, now, school: flight.School, basic: flight.Basic, reflected: flight.Reflected, sourceLife: flight.SourceLife, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
        if (flight.Path.Template != 363401) return;
        if (target.HasBuff(363206, now)) Self.Buff(363203, now, target);
        Self.Buff(363402, now, target); Self.Buff(363403, now, target);
    }
    public override void CacheAim(MapPoint destination, long now)
    { if (_channel is not null && Self.Alive && destination != Self.PositionAt(now)) _channelDestination = destination; }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case ShieldReturn shield:
                if (Self.Alive && shield.Generation == Self.Generation && shield.Epoch == _shieldEpoch) Spawn(now);
                break;
            case Prepared prepared:
                var cast = prepared.Cast;
                if (!ReferenceEquals(_ready, cast) || !Self.Alive || cast.Generation != Self.Generation) return;
                _ready = null; Arena.Emit(new SkillFact(Self.Id, Slots[cast.Slot], cast.Start, cast.Destination));
                if (cast.Slot == 1)
                {
                    uint obj = Arena.AddObject(Self, 363201, cast.Destination);
                    Arena.Schedule(now + 50, new KitTickEvent(Self.Id, new AreaStart(obj, cast.Destination, cast.Power)));
                }
                else if (cast.Slot == 10) Arena.Shoot(Self, 363401, cast.Start, cast.Destination, cast.Power * D("2.67"), "physical");
                else
                {
                    _channel = cast; _channelDestination = cast.Destination; _shieldEpoch++;
                    Self.RemoveBuff(363103, now); Self.AddShield(363102, Self.MaxHp * D(".3"), now);
                    foreach (int template in ChannelBuffs) Self.Buff(template, now);
                    for (int offset = 200; offset <= 4000; offset += 200) Arena.Schedule(now + offset, new KitTickEvent(Self.Id, new ChannelTick(cast, 0)));
                    Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new ChannelTick(cast, 1)));
                    Arena.Schedule(now + 4000, new KitTickEvent(Self.Id, new ChannelTick(cast, 2)));
                }
                break;
            case AreaStart area:
                Arena.RemoveObject(area.Object, destroyed: true);
                uint next = Arena.AddObject(Self, 363204, area.Destination);
                for (int offset = 500; offset <= 3000; offset += 500) Arena.Schedule(now + offset, new KitTickEvent(Self.Id, new AreaTick(area.Destination, area.Power)));
                Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, new AreaEnd(next))); break;
            case AreaEnd area: Arena.RemoveObject(area.Object, destroyed: true); break;
            case AreaTick area:
                foreach (var target in Enemies().Where(a => SourceBattleMap.Distance(area.Destination, a.PositionAt(now)) <= 144).ToArray())
                {
                    Self.Damage(target, area.Power * D(".75"), now);
                    if (target.HasBuff(363402, now)) Self.Buff(363203, now, target);
                    Self.Buff(363206, now, target);
                }
                break;
            case ChannelTick beam:
                if (!ReferenceEquals(_channel, beam.Cast) || !Self.Alive) return;
                if (beam.Kind == 2) { Interrupt(now); return; }
                if (beam.Kind == 1) { _cancelAvailable = true; Cooldown(2, now, true); Cooldown(2, now); return; }
                var start = Self.PositionAt(now); var dest = _channelDestination;
                double dx = dest.X - start.X, dy = dest.Y - start.Y, length = Math.Sqrt(dx * dx + dy * dy);
                if (length == 0) return;
                Arena.Emit(new SkillFact(Self.Id, 363501, start, dest));
                foreach (var target in Enemies().ToArray())
                {
                    var p = target.PositionAt(now); double ax = p.X - start.X, ay = p.Y - start.Y;
                    double along = (ax * dx + ay * dy) / length, side = (-ax * dy + ay * dx) / length;
                    double x = Math.Max(0, Math.Max(-along, along - 600)), y = Math.Max(0, Math.Abs(side) - 24);
                    if (Math.Sqrt(x * x + y * y) <= 36) Self.Damage(target, beam.Cast.Power * D("1.25"), now, lifesteal: D(".25"));
                }
                break;
        }
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now)
    {
        if (slot == 2 && _channel is not null && _cancelAvailable && Self.Alive) { Interrupt(now); return; }
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (!Arena.Map.Inside(dest) || start == dest && slot != 1) return;
        var row = Arena.Data.Row("SkillTemplate_table", ("nId", skill));
        if (slot == 1 && SourceBattleMap.Distance(start, dest) > row.Int("iRange")) return;
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot == 0 ? Self.FireInterval(now) : row.Int("iCoolTime"), slot);
        var power = Self.Stat("iAttack", now);
        if (slot == 0) Arena.Shoot(Self, 363100, start, dest, power, "physical", basic: true);
        else
        {
            var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false);
            Self.Position = stopped ? body : start; Self.Motion = null;
            _ready = new(slot, start, dest, power, Self.Generation);
            Arena.Schedule(now + row.Int("iReadyTime"), new KitTickEvent(Self.Id, new Prepared(_ready)));
            Arena.Emit(new PositionFact(Self.Id, start)); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1));
        }
        Cooldown(slot, now);
    }
    public override IReadOnlyList<BattleFactEnvelope> Presentation(long now) => _ready is { } cast && Self.Alive
        ? [new(new SkillFact(Self.Id, Slots[cast.Slot], cast.Start, cast.Destination, Ready: 1))] : [];
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
