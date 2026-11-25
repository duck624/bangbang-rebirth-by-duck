namespace BangBang.Domain;

/// <summary>Local Python Groot: regrowth, delayed field, movement marks and signed, expiring stat loans.</summary>
public sealed class GrootSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 416100, [1] = 416201, [2] = 416301, [10] = 416401 };
    private static readonly string[] BorrowKeys = ["iAttack", "iEgAtk", "iArmor", "iEgArmor"];
    private sealed record Regrowth(int Generation, int Version) : SourceKitEvent;
    private sealed record Drain(int Generation, long End, SourceDecimal Power) : SourceKitEvent;
    private sealed record FieldOpen(uint Token) : SourceKitEvent;
    private sealed record FieldTick(uint Token) : SourceKitEvent;
    private sealed record ObjectExpire(uint Id) : SourceKitEvent;
    private sealed class Field(uint id, MapPoint pos, SourceDecimal power, long end)
    {
        public uint Id = id;
        public readonly MapPoint Position = pos;
        public readonly SourceDecimal Power = power;
        public readonly long End = end;
        public readonly Dictionary<ActorLife, Mark> Marks = [];
    }
    private sealed class Mark(MapPoint pos, long now)
    {
        public MapPoint Position = pos;
        public long End = now + 2000;
        public int Stage;
        public bool Done;
        public List<(long End, double Distance)> Steps = [];
    }
    private sealed record MovementMark(Field Field, ActorLife Target, Mark Mark) : SourceKitEvent;
    private readonly Dictionary<uint, Field> _fields = [];
    private Drain? _drain;
    private long _passiveReady;
    internal bool BotDrain => _drain is not null;
    internal bool BotHasFields => _fields.Count > 0;
    public override void Spawn(long now) => Self.Buff(416101, now);
    public override void DamageReceived(SourceActorState source, SourceHit hit, string school, bool reflected, SourceDecimal attackerAttack, long now)
    {
        if (!Self.Alive || hit.HpLoss == 0 || Self.Hp >= Self.MaxHp * D(".8") || _passiveReady > now) return;
        _passiveReady = now + 10000;
        var pos = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, 416111, pos, pos, Self.Id));
        Self.RestoreHp(Self.MaxHp * D(".05"), now); Self.Buff(416102, now, duration: 3000); Self.Cleanse(now);
        Self.Buff(416104, now); Self.Buff(416105, now, duration: 3000);
        var tick = new Regrowth(Self.Generation, Self.Buffs.Version(416102));
        foreach (int offset in new[] { 1000, 2000, 3000 }) Arena.Schedule(now + offset, new KitTickEvent(Self.Id, tick));
    }
    public override void Interrupt(long now)
    {
        if (Self.Alive) return;
        if (_drain is not null) { _drain = null; Self.Cooldowns[10] = now + Self.SkillCooldown(8000, 10); Cooldown(10, now); }
        foreach (var field in _fields.Values) Arena.RemoveObject(field.Id);
        _fields.Clear();
    }
    private void Borrow(SourceActorState target, long now)
    {
        var key = (Self.Life, target.Life); Self.StatLoans.TryGetValue(key, out var old);
        bool continuing = old is not null && old.End > now && Self.HasBuff(416413, now);
        var basis = continuing ? old!.Basis! : BorrowKeys.ToDictionary(k => k, k => target.Stat(k, now));
        int stacks = continuing ? Math.Min(10, old!.Stacks + 1) : 1;
        var values = basis.ToDictionary(p => p.Key, p => ((p.Value * D(".05")).RoundSignificantEven(28) * stacks).RoundSignificantEven(28));
        foreach (int buff in new[] { 416412, 416413 }) Self.Buff(buff, now);
        foreach (int buff in new[] { 416415, 416416 }) Self.Buff(buff, now, target);
        Self.StatLoans[key] = new(values, now + 2000, 416412, 416413, basis, stacks);
        target.StatLoans[key] = new(values.ToDictionary(p => p.Key, p => -p.Value), now + 2000, 416415, 416416);
    }
    private void TickField(Field field, long now)
    {
        foreach (var target in Arena.Actors.Where(a => a.Alive && SourceBattleMap.Distance(field.Position, a.PositionAt(now)) <= 264).ToArray())
        {
            if (target.Camp == Self.Camp)
            { foreach (int buff in new[] { 416321, 416322, 416325 }) Self.Buff(buff, now, target); }
            else
            {
                target.StripDefenses(now); Self.Buff(416323, now, target); Self.Buff(416324, now, target);
                if (!field.Marks.TryGetValue(target.Life, out var mark) || mark.End <= now)
                {
                    mark = new(target.PositionAt(now), now); field.Marks[target.Life] = mark;
                    Arena.Schedule(now + 20, new KitTickEvent(Self.Id, new MovementMark(field, target.Life, mark)));
                }
                mark.End = now + 2000;
            }
        }
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Regrowth tick:
                if (Self.Alive && Self.Generation == tick.Generation && Self.Buffs.Version(416102) == tick.Version) Self.RestoreHp(Self.MaxHp * D(".02"), now);
                break;
            case Drain drain:
                if (!ReferenceEquals(_drain, drain) || !Self.Alive || Self.Generation != drain.Generation) return;
                var pos = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, 416411, pos, pos, Self.Id));
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 192).ToArray())
                    if (Self.Damage(target, drain.Power * D(".42"), now, school: "energy"))
                    { Borrow(target, now); Self.RestoreHp(drain.Power * D(".26"), now); }
                if (now == drain.End)
                { _drain = null; Self.RemoveBuff(416403, now); Self.Buff(416421, now); Self.Cooldowns[10] = now + Self.SkillCooldown(8000, 10); Cooldown(10, now); }
                break;
            case FieldOpen open:
                if (!_fields.TryGetValue(open.Token, out var field)) return;
                Arena.RemoveObject(field.Id, true); field.Id = Arena.AddObject(Self, 416311, field.Position);
                foreach (var target in Arena.Actors.Where(a => a.Alive && SourceBattleMap.Distance(field.Position, a.PositionAt(now)) <= 264).ToArray())
                    if (target.Camp == Self.Camp) { target.RestoreHp(field.Power * D("1.95"), now); Self.Buff(416313, now, target); }
                    else { Self.Damage(target, field.Power * D("2.47"), now, school: "energy"); target.StripDefenses(now); Self.Buff(416315, now, target); }
                Arena.Schedule(now, new KitTickEvent(Self.Id, new FieldTick(open.Token)));
                break;
            case FieldTick tick:
                if (!_fields.TryGetValue(tick.Token, out var active)) return;
                if (now >= active.End) { _fields.Remove(tick.Token); Arena.RemoveObject(active.Id, true); return; }
                Arena.Schedule(Math.Min(now + 500, active.End), new KitTickEvent(Self.Id, tick)); TickField(active, now);
                break;
            case MovementMark movement:
                var actor = Arena.Actor(movement.Target.ObjectId); var mark = movement.Mark;
                if (actor is null || !actor.Alive || actor.Life != movement.Target || now >= mark.End || !actor.HasBuff(416324, now) || mark.Done) return;
                var current = actor.PositionAt(now); mark.Steps.Add((now, SourceBattleMap.Distance(mark.Position, current)));
                mark.Steps.RemoveAll(s => s.End <= now - 2000); mark.Position = current;
                double distance = mark.Steps.Sum(s => s.Distance); int stage = Math.Min(3, (int)Math.Floor(distance / 90));
                if (stage != mark.Stage)
                {
                    foreach (int buff in new[] { 416341, 416342, 416343 }) actor.RemoveBuff(buff, now);
                    if (stage > 0) Self.Buff(416340 + stage, now, actor); mark.Stage = stage;
                }
                if (distance >= 360)
                { mark.Done = true; foreach (int buff in new[] { 416351, 416352 }) Self.Buff(buff, now, actor); Self.Damage(actor, actor.Hp * D(".25"), now, school: "true"); }
                else Arena.Schedule(Math.Min(now + 20, mark.End), new KitTickEvent(Self.Id, movement));
                break;
            case ObjectExpire expire: Arena.RemoveObject(expire.Id); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: flight.School,
        basic: flight.Basic, sourceLife: flight.SourceLife, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; if (path.Template != 416201) return false;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        double? wall = Arena.Map.WallContact(start, end);
        foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp).ToArray())
        {
            if (!(target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now)) && !target.HasBuff(351401, now) && !new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now))) continue;
            double? hit = SourceProjectileRules.ActorContact(start, end, target.ProjectileView(path.Previous, now));
            if (hit is null || wall.HasValue && hit.Value >= wall.Value) continue;
            if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now);
            Arena.EndFlight(flight.Id, false); return true;
        }
        if (wall is null && now < path.Finish)
        { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); return true; }
        var pos = wall.HasValue ? SourceGeometry.PointAt(start, end, wall.Value) : end;
        Arena.EndFlight(flight.Id, true);
        foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 168).ToArray())
        { Self.Damage(target, flight.Raw, now, school: "energy"); foreach (int buff in new[] { 416202, 416203 }) Self.Buff(buff, now, target); }
        uint id = Arena.AddObject(Self, 416204, pos); Arena.Schedule(now + 800, new KitTickEvent(Self.Id, new ObjectExpire(id))); return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot == 10 && _drain is not null) return;
        if (slot is 0 or 1 or 2 && (!Arena.Map.Inside(dest) || slot != 2 && start == dest)) return;
        if (slot is 1 or 2 && SourceBattleMap.Distance(start, dest) > (slot == 1 ? 480 : 360)) return;
        var power = Self.Stat("iEgAtk", now);
        Self.Cooldowns[slot] = now + (slot switch { 0 => Self.FireInterval(now), 1 => Self.SkillCooldown(6000, 1), 2 => Self.SkillCooldown(30000, 2), _ => 5000 });
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true);
        else if (slot == 1)
        {
            var bonus = Arena.Controls.AttributeBonus(Self.ControlState(), new HashSet<int> { 37 }, now, Self.CrystalBonus(37));
            int speed = checked((int)((SourceDecimal)600 * (1 + bonus)).RoundEvenInt64());
            long duration = Math.Max(1, (long)Math.Round(SourceBattleMap.Distance(start, dest) * 1000 / speed, MidpointRounding.ToEven));
            Arena.RegisterSourceFlight(Self, new(skill, start, dest, now, now + duration, speed, now, start), power * D("1.89"), "energy", power);
        }
        else if (slot == 2)
        {
            uint id = Arena.AddObject(Self, skill, dest); _fields[id] = new(id, dest, power, now + 5000);
            Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new FieldOpen(id))); Arena.Emit(new SkillFact(Self.Id, skill, start, dest));
        }
        else
        {
            _drain = new(Self.Generation, now + 5000, power); Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id));
            foreach (int buff in new[] { 416401, 416402, 416403 }) Self.Buff(buff, now);
            for (int offset = 500; offset <= 5000; offset += 500) Arena.Schedule(now + offset, new KitTickEvent(Self.Id, _drain));
        }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
