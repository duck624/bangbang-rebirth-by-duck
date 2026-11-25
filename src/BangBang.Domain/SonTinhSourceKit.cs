namespace BangBang.Domain;

/// <summary>Local source Sơn Tinh: shared scatter hits, saved original health and version-bound persistent curses.</summary>
public sealed class SonTinhSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 326100, [1] = 326201, [2] = 326301, [10] = 326401 };
    private static readonly int[] RageBuffs = [326201, 326202, 326203, 326204, 326205];
    private static readonly int[] FormBuffs = [326301, 326304, 326305, 326306, 326307, 326308, 326309, 326310, 326316, 326321, 326322];
    private sealed record Ready(int Slot, int Generation, MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed class Form(SourceDecimal savedHp, int generation)
    { public readonly SourceDecimal SavedHp = savedHp; public readonly int Generation = generation; public bool Active; }
    private sealed record RageEnd(int Generation) : SourceKitEvent;
    private sealed record Land(Form Form, uint Id, MapPoint Position, SourceDecimal Power) : SourceKitEvent;
    private sealed record Activate(Form Form, uint Id) : SourceKitEvent;
    private sealed record FormEnd(Form Form) : SourceKitEvent;
    private sealed record ObjectExpire(uint Id) : SourceKitEvent;
    private sealed record CurseArea(uint Id, MapPoint Position, SourceDecimal Power, int Generation) : SourceKitEvent;
    private sealed record Curse(ActorLife Target, SourceDecimal Power, int SourceGeneration, int Token, int Version);
    private sealed record CurseTick(Curse Curse, bool Petrify) : SourceKitEvent;
    private Ready? _ready;
    private Form? _form;
    private long _rageUntil;
    private readonly Dictionary<int, Curse> _curses = [];
    internal bool BotReady => _ready is not null;
    internal bool BotHasForm => _form is not null;
    internal bool BotFormActive => _form is { Active: true };
    internal long BotRageUntil => _rageUntil;
    public override bool CastLocked => _ready is not null || _form is { Active: false };
    public override bool WalkingLocked => CastLocked;
    public override SourceDecimal DamageFloor => _form is { Active: false } ? 1 : 0;
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 1;
    public override SkillStatus Status(int slot, long now) => new(slot == 0 && _form is { Active: true } ? 326331 : slot == 2 && _form is not null ? 326371 : Slots[slot], slot, -1, Self.Cooldowns[slot], 0);
    private void SlotsChanged(long now) { foreach (int slot in new[] { 0, 2 }) { Cooldown(slot, now, true); Cooldown(slot, now); } }
    public override void Spawn(long now) => Self.Buff(326101, now);
    public override void Interrupt(long now)
    {
        if (!Self.Alive) EndRage(now);
        var ready = _ready; if (ready is null) return; _ready = null;
        if (ready.Slot == 2) Self.Cooldowns[2] = now + Self.SkillCooldown(30000, 2);
        Arena.Emit(new InterruptFact(Self.Id, ready.Slot == 2 ? 326301 : 326331)); Cooldown(ready.Slot, now);
    }
    private void EndRage(long now)
    {
        if (_rageUntil == 0) return;
        _rageUntil = 0; Self.Cooldowns[1] = now + Self.SkillCooldown(8000, 1);
        foreach (int buff in RageBuffs) Self.RemoveBuff(buff, now);
        Self.Buff(326211, now); Cooldown(1, now);
    }
    private void EndForm(long now)
    {
        var form = _form; _form = null; if (form is null) return;
        var (position, _) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false);
        Self.Hidden = false; Self.Position = position; Self.Motion = null; Self.ForcedUntil = now;
        Self.Cooldowns[2] = now + Self.SkillCooldown(30000, 2); Arena.Emit(new PositionFact(Self.Id, position));
        foreach (int buff in FormBuffs) Self.RemoveBuff(buff, now);
        Self.CommitFormHealth(form.SavedHp, now); SlotsChanged(now);
        foreach (int buff in new[] { 326341, 326343, 326344 }) Self.Buff(buff, now);
        Self.SyncSpeed(now);
    }
    public override bool InterceptLethal(long now)
    { if (_form is not { Active: true }) return false; EndForm(now); return true; }
    public override void Died(long now) => _ready = null;
    public override void TargetDied(SourceActorState target, long now)
    { foreach (int token in _curses.Where(c => c.Value.Target.ObjectId == target.Id).Select(c => c.Key).ToArray()) _curses.Remove(token); }
    private void Fire(MapPoint start, MapPoint dest, long now, SourceDecimal power)
    {
        bool stone = _form is { Active: true }, rage = _rageUntil > now; int template = stone ? 326331 : 326100;
        var shared = new HashSet<ActorLife>(); double angle = Math.Atan2(dest.Y - start.Y, dest.X - start.X);
        foreach (int offset in rage ? new[] { 0, -15, 15 } : new[] { 0 })
        {
            double direction = angle + offset * Math.PI / 180;
            var aim = new MapPoint(Math.Round(start.X + 600 * Math.Cos(direction), MidpointRounding.ToEven), Math.Round(start.Y + 600 * Math.Sin(direction), MidpointRounding.ToEven));
            Arena.Shoot(Self, Self.BorrowExecution is null?template:330100, start, aim, Self.BorrowExecution is null?(stone ? power : power * D("1.5")):Self.Stat("iEgAtk",now), Self.BorrowExecution is null?"physical":"energy", basic: true, power: power, speedMultiplier: Self.BorrowExecution is null?1.5:1,
                lifesteal: Self.BorrowExecution is null&&rage ? D(".5") : D(".25"), sharedHits: rage ? shared : null);
        }
    }
    private void Impact(SourceFlight flight, SourceActorState target, long now)
    {
        if (flight.Hits.Contains(target.Life) || !target.Alive) return; flight.Hits.Add(target.Life);
        var steal = flight.SourceLife.Generation == Self.Generation ? flight.Lifesteal : 0;
        if(Self.BorrowExecution is not null){Self.Damage(target,flight.Raw,now,flight.School,basic:true,lifesteal:steal);return;}
        Self.Damage(target, flight.Raw, now, basic: true, ignoreArmor: flight.Path.Template == 326331, lifesteal: steal, attackKey: flight.AttackKey);
        if (!target.Alive) return;
        Self.Damage(target, (target.MaxHp - target.Hp) * D(".03"), now, basic: true, ignoreArmor: true, lifesteal: steal, attackKey: flight.AttackKey);
        Self.Buff(326112, now, target); if (flight.Path.Template == 326331) Self.Buff(326332, now, target);
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Impact(flight, target, now);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; if (path.Template is not (326100 or 326331)) return false;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        double? wall = Arena.Map.WallContact(start, end);
        var contact = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp)
            .Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous,now))))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).FirstOrDefault();
        if (contact.Actor is { } target && (!wall.HasValue || contact.Hit < wall))
        {
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)))
            { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            var victims = path.Template == 326331 ? Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(a.PositionAt(now), target.PositionAt(now)) <= 120).ToArray() : [target];
            foreach (var victim in victims) Impact(flight, victim, now);
            Arena.EndFlight(flight.Id, true); return true;
        }
        if (wall.HasValue || now >= path.Finish) Arena.EndFlight(flight.Id, wall.HasValue);
        else { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case RageEnd rage: if (Self.Generation == rage.Generation && _rageUntil == now) EndRage(now); break;
            case Ready ready:
                if (!ReferenceEquals(_ready, ready) || !Self.Alive || Self.Generation != ready.Generation) return;
                _ready = null;
                if (ready.Slot == 0) { Fire(Self.PositionAt(now), ready.Destination, now, ready.Power); return; }
                _form = new(Self.Hp, Self.Generation); Self.CommitFormHealth(Self.MaxHp, now); Self.Hidden = true;
                var dest = Self.BlinkDestination(Self.PositionAt(now), ready.Destination); Self.Position = dest; Self.Motion = null; Arena.Emit(new PositionFact(Self.Id, dest));
                foreach (int buff in new[] { 326301, 326304, 326305, 326306, 326307, 326308, 326316 }) Self.Buff(buff, now);
                uint id = Arena.AddObject(Self, 326309, dest); Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Land(_form, id, dest, ready.Power))); SlotsChanged(now); Self.SyncSpeed(now); break;
            case Land land:
                Arena.RemoveObject(land.Id); if (!ReferenceEquals(_form, land.Form)) return;
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(land.Position, a.PositionAt(now)) <= 168).ToArray())
                { Self.Damage(target, land.Power * D("3.51"), now); Self.Buff(326312, now, target); }
                uint landed = Arena.AddObject(Self, 326313, land.Position); Arena.Schedule(now + 1600, new KitTickEvent(Self.Id, new Activate(land.Form, landed))); break;
            case Activate activate:
                Arena.RemoveObject(activate.Id); if (!ReferenceEquals(_form, activate.Form)) return;
                _form!.Active = true; Self.Hidden = false; Self.RemoveBuff(326304, now); Self.RemoveBuff(326305, now);
                foreach (int buff in new[] { 326309, 326310, 326316, 326321, 326322 }) Self.Buff(buff, now, duration: 12000);
                Arena.Schedule(now + 12000, new KitTickEvent(Self.Id, new FormEnd(_form))); SlotsChanged(now); Self.SyncSpeed(now); break;
            case FormEnd end: if (ReferenceEquals(_form, end.Form)) EndForm(now); break;
            case ObjectExpire expire: Arena.RemoveObject(expire.Id); break;
            case CurseArea area:
                Arena.RemoveObject(area.Id, true);
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(area.Position, a.PositionAt(now)) <= 168).ToArray())
                {
                    foreach (int buff in new[] { 326402, 326403, 326404 }) Self.Buff(buff, now, target);
                    if (!target.HasBuff(326403, now)) continue;
                    var buffState = target.Buffs.GetRaw(326403)!;
                    var curse = new Curse(target.Life, area.Power, area.Generation, buffState.Instance, target.Buffs.Version(326403)); _curses[curse.Token] = curse;
                    Arena.Schedule(now + 2500, new KitTickEvent(Self.Id, new CurseTick(curse, true))); Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, new CurseTick(curse, false)));
                }
                break;
            case CurseTick tick:
                var cursed = tick.Curse; var victim = Arena.Actor(cursed.Target.ObjectId)!;
                if (!_curses.TryGetValue(cursed.Token, out var live) || !ReferenceEquals(live, cursed) || !victim.Alive || victim.Life != cursed.Target || victim.Buffs.Version(326403) != cursed.Version)
                { _curses.Remove(cursed.Token); return; }
                if (tick.Petrify) Self.Buff(326411, now, victim);
                else { _curses.Remove(cursed.Token); Self.Damage(victim, cursed.Power * D("2.23"), now); Self.Buff(326422, now, victim); }
                break;
        }
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (slot == 1)
        {
            if (_rageUntil != 0) return;
            _rageUntil = now + 4000; Arena.Schedule(_rageUntil, new KitTickEvent(Self.Id, new RageEnd(Self.Generation)));
            foreach (int buff in RageBuffs) Self.Buff(buff, now); return;
        }
        if (!Arena.Map.Inside(dest) || start == dest) return;
        var power = Self.Stat("iAttack", now);
        if (slot == 0)
        {
            Self.Cooldowns[0] = now + Self.FireInterval(now);
            if (_form is null) { Fire(start, dest, now, power); return; }
            _ready = new(0, Self.Generation, dest, power); Arena.Schedule(now + 100, new KitTickEvent(Self.Id, _ready));
            uint cue = Arena.AddObject(Self, 326351, dest); Arena.Schedule(now + 500, new KitTickEvent(Self.Id, new ObjectExpire(cue)));
            Arena.Emit(new SkillFact(Self.Id, 326331, start, dest, Ready: 1)); Self.SyncSpeed(now); return;
        }
        if (slot == 2 && _form is not null) return;
        dest = SourceMeleeRules.Aimed(start, dest, 480);
        if (slot == 2)
        {
            dest = Self.BlinkDestination(start, dest); var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false);
            _ready = new(2, Self.Generation, dest, power); Self.Position = stopped ? body : start; Self.Motion = null;
            Arena.Schedule(now + 100, new KitTickEvent(Self.Id, _ready)); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); Self.SyncSpeed(now); return;
        }
        Self.Cooldowns[10] = now + Self.SkillCooldown(10000, 10);
        uint id = Arena.AddObject(Self, 326401, dest); Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new CurseArea(id, dest, power, Self.Generation))); Cooldown(10, now);
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
