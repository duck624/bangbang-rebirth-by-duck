namespace BangBang.Domain;

/// <summary>Local source Sát Thủ: roll/recast stab, stealth, isolation damage and instance-bound marks.</summary>
public sealed class AssassinSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 322100, [1] = 322201, [2] = 322301, [10] = 322401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 2 };
    private sealed record Ready(int Generation, MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed record Warn(int Generation, int Version) : SourceKitEvent;
    private sealed class Mark(ActorLife target, int sourceGeneration, SourceDecimal power, int version, long end, SourceDecimal multiplier)
    {
        public readonly ActorLife Target = target;
        public readonly int SourceGeneration = sourceGeneration, Version = version;
        public readonly SourceDecimal Power = power, Multiplier = multiplier;
        public readonly long End = end;
        public bool First = true;
    }
    private sealed record MarkEnd(int Target, Mark Mark) : SourceKitEvent;
    private enum DashKind { Roll, Track, Pierce }
    private sealed record Dash(int Generation, MapPoint Start, SourceDecimal Power, bool Critical, ActorLife? Target, MapPoint Aim) : SourceKitEvent
    { public DashKind Kind; public long Previous; public readonly HashSet<ActorLife> Hits = []; }
    private Ready? _ready;
    private Dash? _dash;
    private readonly Dictionary<int, Mark> _marks = [];
    private int _spaceCount = 3;
    private long _spaceNextCharge;
    public override bool CastLocked => _ready is not null || _dash is not null;
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 1 || slot == 2 && Self.HasBuff(322302, now);
    internal bool BotReady => _ready is not null;
    internal bool BotDash => _dash is not null;
    internal bool BotHasMark(SourceActorState target, long now) =>
        _marks.TryGetValue(target.Id, out var m) &&
        m.Target.Generation == target.Generation &&
        target.HasBuff(322404, now);
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(2,_spaceCount,_spaceNextCharge)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==2){_spaceCount=s.Count;_spaceNextCharge=s.NextCharge;}}}
public override SkillStatus Status(int slot, long now) => slot == 2 && Self.HasBuff(322302, now)
        ? new(322311, slot, -1, 0, 0) : new(Slots[slot], slot, slot == 2 ? _spaceCount : -1, Self.Cooldowns[slot], slot == 2 ? _spaceNextCharge : 0);
    private void Slot(int slot, long now) { Cooldown(slot, now, true); Cooldown(slot, now); }
    private bool Isolated(long now) => !Arena.Actors.Any(a => a.Id != Self.Id && a.Alive && a.Camp == Self.Camp && SourceBattleMap.Distance(Self.PositionAt(now), a.PositionAt(now)) <= 300);
    public override SourceDecimal StatBonus(string key, SourceDecimal bonus, long now) => key is "iAttack" or "iEgAtk" && Self.HasBuff(322101, now) ? bonus - D(".25") : bonus;
    public override int WalkingSpeed(int speed, long now) => Math.Max(0, speed - (Self.HasBuff(322113, now) && Self.HasBuff(322203, now) ? checked((int)(Self.BaseStat("iSpeed") * D(".25")).RoundEvenInt64()) : 0));
    private void Visibility(long now)
    { var types = Arena.Controls.Types(Self.ControlState(), now); Self.Hidden = types.Contains(26) && !types.Contains(32); }
    public override void Spawn(long now)
    { Self.Buff(322102, now); Self.Buff(322103, now); Visibility(now); Slot(0, now); Slot(2, now); }
    internal override void BorrowUpdate(long now){Self.Hidden=Self.HasBuff(322202,now)&&!Arena.Controls.Types(Self.ControlState(),now).Contains(32);Self.SyncSpeed(now);}
    public override void Update(long now)
    {
        if (_dash is not null && Self.Motion is null) EndDash(now);
        bool isolated = Self.Alive && Isolated(now);
        if (isolated && !Self.HasBuff(322101, now)) Self.Buff(322101, now);
        else if (!isolated && Self.HasBuff(322101, now)) Self.RemoveBuff(322101, now);
        Visibility(now);
        if (_spaceNextCharge == 0 || now < _spaceNextCharge) return;
        while (_spaceCount < 3 && now >= _spaceNextCharge) { _spaceCount++; _spaceNextCharge += Self.SkillCooldown(6000); }
        if (_spaceCount == 3) _spaceNextCharge = 0;
        Cooldown(2, now);
    }
    public override void BuffRemovedState(int template, bool existed, long now)
    {
        if (template == 322201 && existed)
        {
            foreach (int other in new[] { 322202, 322203, 322204 }) Self.RemoveBuff(other, now);
            if (Self.Alive) foreach (int other in new[] { 322211, 322212, 322213, 322214 }) Self.Buff(other, now, duration: 3000);
        }
        if (template == 322302 && existed) Slot(2, now);
        if (template is 322201 or 322202 or 322303) Visibility(now);
    }
    private void Reveal(long now) { Self.RemoveBuff(322201, now); Self.RemoveBuff(322303, now); }
    private void EndDash(long now)
    {
        var pos = Self.PositionAt(now);
        if (_dash is { } dash) pos = Self.Stasis ? dash.Start : Arena.ClipMotion(dash.Start, pos);
        Self.Position = pos; Self.Motion = null; Self.ForcedUntil = now; _dash = null;
        Arena.Emit(new PositionFact(Self.Id, pos));
        foreach (int buff in new[] { 322311, 322312, 322341, 50353 }) Self.RemoveBuff(buff, now);
        Self.SyncSpeed(now);
    }
    public override void Interrupt(long now)
    {
        if (_dash is not null) EndDash(now);
        if (_ready is not null) { _ready = null; Arena.Emit(new InterruptFact(Self.Id, 322401)); }
        if (!Self.Alive) Self.Hidden = false;
    }
    public override void TargetDied(SourceActorState target, long now) => _marks.Remove(target.Id);
    private void Deal(SourceDecimal raw, SourceActorState target, long now, int generation, bool basic = false, string school = "physical", SourceDecimal? multiplier = null, bool critical = false)
    {
        bool wasAlive = target.Alive;
        Self.Damage(target, raw * (multiplier ?? (Isolated(now) ? D("1.25") : 1)), now, basic: basic, school: school, criticalHandled: critical, criticalDisplay: critical);
        if (wasAlive && !target.Alive && Self.Alive && generation == Self.Generation)
        { Self.Cooldowns[1] = Self.Cooldowns[10] = 0; Cooldown(1, now); Cooldown(10, now); Self.Buff(322113, now); }
    }
    private void ApplyMark(SourceActorState target, SourceDecimal power, int generation, long now)
    {
        if (!target.Alive || target.Kit.RejectBuff(Self, 322404)) return;
        foreach (int buff in new[] { 322402, 322403, 322404, 322405, 322406, 322407, 322409 }) Self.Buff(buff, now, target);
        if (!target.HasBuff(322404, now) || target.Buffs.LastCaster(322404) != Self.Id) return;
        var mark = new Mark(target.Life, generation, power, target.Buffs.Version(322404), now + 3000, Isolated(now) ? D("1.25") : 1);
        _marks[target.Id] = mark; Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, new MarkEnd(target.Id, mark)));
    }
    private Mark? OwnMark(SourceActorState target, long now) => _marks.TryGetValue(target.Id, out var mark) && mark.End > now && mark.Target == target.Life && target.HasBuff(322404, now) && target.Buffs.Version(322404) == mark.Version ? mark : null;
    private void BasicHit(SourceActorState target, SourceDecimal power, int generation, long now, bool stab = false, bool critical = false)
    {
        var mark = OwnMark(target, now); var amp = mark is not null ? D(".25") : 0;
        if (stab && target.HasBuff(322322, now) && target.Buffs.LastCaster(322322) == Self.Id) amp += D(".25") * target.Buffs.Get(322322, now)!.Stacks;
        Deal(power * (stab ? D("1.8") : 1) * (1 + amp) * (critical ? D("1.5") : 1), target, now, generation, basic: true, critical: critical);
        if (mark is not null && mark.First && generation == mark.SourceGeneration && generation == Self.Generation && Self.Alive)
        { mark.First = false; Self.RestoreHp(power * D("1.5"), now); Self.Buff(322422, now); Self.Buff(322431, now, target); }
        if (stab)
        { Self.Buff(322322, now, target); Self.Buff(322323, now, target); Arena.Emit(new SkillFact(Self.Id, 322321, Self.PositionAt(now), target.PositionAt(now), target.Id)); }
    }
    private SourceActorState? StabTarget(MapPoint start, MapPoint cursor, long now)
    {
        var candidates = Arena.Actors.Where(a => a.Camp is 1 or 2 && a.Camp != Self.Camp && a.Alive && !a.Untargetable && Arena.TeamVisible(Self, a, now))
            .Select(a => (Actor: a, Distance: SourceBattleMap.Distance(start, a.PositionAt(now)), Cursor: SourceBattleMap.Distance(cursor, a.PositionAt(now))))
            .Where(a => a.Distance > 0 && a.Distance <= 300).ToArray();
        var near = candidates.Where(a => a.Cursor <= 72).OrderBy(a => a.Cursor).ThenBy(a => a.Distance).ThenBy(a => a.Actor.Id).FirstOrDefault();
        return near.Actor ?? candidates.OrderBy(a => a.Actor.Hp / a.Actor.MaxHp).ThenBy(a => a.Distance).ThenBy(a => a.Actor.Id).Select(a => a.Actor).FirstOrDefault();
    }
    private void StartDash(MapPoint start, MapPoint dest, long now, DashKind kind, SourceDecimal power = default, bool critical = false, ActorLife? target = null)
    {
        Self.SetMotion(start, dest, 720, now, kind == DashKind.Roll ? 4 : 3); Self.ForcedUntil = Self.Motion!.Value.End;
        _dash = new(Self.Generation, start, power, critical, target, dest) { Kind = kind, Previous = now };
        Arena.Schedule(now + Math.Min(20, Self.Motion.Value.End - now), new KitTickEvent(Self.Id, _dash));
        Self.Buff(50353, now); Arena.Emit(new PositionFact(Self.Id, start)); Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 720, Self.Motion.Value.Kind));
    }
    private void DashStep(Dash dash, long now)
    {
        if (!ReferenceEquals(_dash, dash) || !Self.Alive || Self.Generation != dash.Generation) return;
        if (Self.Motion is null) { EndDash(now); return; }
        var start = Self.PositionAt(dash.Previous); var end = Self.PositionAt(now); bool touched = false;
        if (dash.Kind != DashKind.Roll)
            foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !dash.Hits.Contains(a.Life)).ToArray())
            {
                if (SourceProjectileRules.ActorContact(start, end, target.ProjectileView(dash.Previous,now)) is null) continue;
                dash.Hits.Add(target.Life); BasicHit(target, dash.Power, dash.Generation, now, true, dash.Critical);
                if (!ReferenceEquals(_dash, dash)) return;
                if (Self.Motion is null) { EndDash(now); return; }
                touched |= target.Id == dash.Target?.ObjectId;
            }
        if (dash.Kind == DashKind.Track)
        {
            var target = Arena.Actor(dash.Target!.Value.ObjectId)!;
            if (touched || now >= Self.Motion!.Value.End || !target.Alive || target.Life != dash.Target)
            {
                var direction = Self.Motion.Value.Destination; if (direction == start) direction = dash.Aim;
                var dest = SourceGeometry.PointAt(start, direction, (SourceBattleMap.Distance(start, end) + 240) / Math.Max(1, SourceBattleMap.Distance(start, direction)));
                dash.Kind = DashKind.Pierce; Self.SetMotion(end, dest, 720, now, 4); Self.ForcedUntil = Self.Motion!.Value.End;
                Self.RemoveBuff(322312, now); Self.Buff(322332, now); Self.Buff(322341, now); Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 720, 4));
            }
            else if (target.PositionAt(now) != Self.Motion.Value.Destination)
            { Self.SetMotion(end, target.PositionAt(now), 720, now, 3); Self.ForcedUntil = Self.Motion!.Value.End; Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 720, 3)); }
        }
        else if (now >= Self.Motion!.Value.End) { EndDash(now); return; }
        dash.Previous = now; Arena.Schedule(Math.Min(now + 20, Self.Motion!.Value.End), new KitTickEvent(Self.Id, dash));
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Dash dash: DashStep(dash, now); break;
            case Warn warn:
                if (Self.Generation != warn.Generation || !Self.HasBuff(322201, now) || Self.Buffs.Version(322201) != warn.Version) return;
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(Self.PositionAt(now), a.PositionAt(now)) <= 600).ToArray()) Self.Buff(305221, now, target);
                Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, warn)); break;
            case Ready ready:
                if (!ReferenceEquals(_ready, ready) || !Self.Alive || Self.Generation != ready.Generation) return;
                _ready = null; Arena.Shoot(Self, 322401, Self.PositionAt(now), ready.Destination, ready.Power * D("1.25"), "physical", power: ready.Power, throughWalls: true); break;
            case MarkEnd ended:
                if (!_marks.TryGetValue(ended.Target, out var mark) || !ReferenceEquals(mark, ended.Mark)) return;
                _marks.Remove(ended.Target); var victim = Arena.Actor(ended.Target)!;
                if (!victim.Alive || victim.Life != mark.Target || victim.Buffs.Version(322404) != mark.Version) return;
                Deal((victim.MaxHp - victim.Hp) * D(".2"), victim, now, mark.SourceGeneration, school: "true", multiplier: mark.Multiplier); Self.Buff(322412, now, victim); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => BasicHit(target, flight.Power, flight.SourceLife.Generation, now, critical: flight.Proc);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        double? wall = path.Template == 322100 ? Arena.Map.WallContact(start, end) : null;
        var contacts = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !flight.Hits.Contains(a.Life))
            .Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous,now))))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).ToArray();
        foreach (var (target, hit) in contacts)
        {
            if (wall.HasValue && hit >= wall) break;
            flight.Hits.Add(target.Life);
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)))
            { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            if (path.Template == 322100) { BasicHit(target, flight.Power, flight.SourceLife.Generation, now, critical: flight.Proc); Arena.EndFlight(flight.Id, true); return true; }
            Deal(flight.Raw, target, now, flight.SourceLife.Generation); ApplyMark(target, flight.Power, flight.SourceLife.Generation, now);
        }
        if (now >= path.Finish || wall.HasValue) Arena.EndFlight(flight.Id, wall.HasValue);
        else { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        bool recast = slot == 2 && Self.HasBuff(322302, now);
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || !recast && Self.Cooldowns[slot] > now) return;
        if (slot == 1)
        {
            if (Self.HasBuff(322201, now)) return;
            Self.Cooldowns[1] = now + Self.SkillCooldown(10000, 1);
            foreach (int buff in new[] { 322201, 322202, 322203, 322204 }) Self.Buff(buff, now);
            Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Warn(Self.Generation, Self.Buffs.Version(322201))));
            Visibility(now); Cooldown(1, now); Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id)); return;
        }
        if (recast)
        {
            var target = StabTarget(start, dest, now); if (target is null) return;
            dest = target.PositionAt(now); Reveal(now); Self.RemoveBuff(322302, now); Self.RemoveBuff(322307, now); Self.Buff(322312, now);
            Arena.Emit(new SkillFact(Self.Id, 322311, start, dest, target.Id));
            StartDash(start, dest, now, DashKind.Track, Self.Stat("iAttack", now), Self.HasBuff(322212, now), target.Life); return;
        }
        if (!Arena.Map.Inside(dest) || start == dest || slot == 2 && _spaceCount <= 0) return;
        if (slot is 0 or 10) Reveal(now);
        var power = Self.Stat("iAttack", now);
        if (slot == 0)
        { Self.Cooldowns[0] = now + Self.FireInterval(now); Arena.Shoot(Self, skill, start, dest, power, "physical", basic: true, power: power, proc: Self.HasBuff(322212, now)); return; }
        if (slot == 10)
        {
            Self.Cooldowns[10] = now + Self.SkillCooldown(8000, 10); _ready = new(Self.Generation, dest, power);
            Arena.Schedule(now + 100, new KitTickEvent(Self.Id, _ready));
            var (origin, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false, cancelMotion: true);
            Self.Position = stopped ? origin : start; Self.Motion = null; Cooldown(10, now); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); return;
        }
        _spaceCount--; if (_spaceNextCharge == 0) _spaceNextCharge = now + Self.SkillCooldown(6000);
        Self.Cooldowns[2] = now + Self.SkillCooldown(1000, 2);
        dest = Self.Stasis ? start : Arena.ClipMotion(start, SourceGeometry.PointAt(start, dest, 240 / SourceBattleMap.Distance(start, dest)));
        foreach (int buff in new[] { 322302, 322303, 322304, 322305, 322306, 322307, 322311 }) Self.Buff(buff, now, duration: buff == 322303 ? 500 : null);
        Visibility(now); Slot(2, now);
        uint id = Arena.NewId(2); Arena.Emit(new ProjectileFact(id, Self.Id, 322301, start, dest, 720)); Arena.Emit(new ProjectileEndFact(id, false));
        StartDash(start, dest, now, DashKind.Roll);
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
