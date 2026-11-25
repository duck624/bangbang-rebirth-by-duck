namespace BangBang.Domain;

/// <summary>Local source Panther: two-stage carry, mouse-directed bombs and a single scheduled Space finale.</summary>
public sealed class PantherSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override bool BorrowChainPending=>false;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 375100, [1] = 375201, [2] = 375301, [10] = 375401 };
    private static readonly int[] OwnBuffs = [375202, 375211, 375220, 375404, 375405, 375406, 375407, 375302, 375305, 375306, 375313, 375321, 375330];
    private sealed class Combo(int slot, int generation, MapPoint start, MapPoint aim, SourceDecimal power)
    {
        public readonly int Slot = slot, Generation = generation;
        public readonly MapPoint Start = start;
        public MapPoint Aim = aim;
        public readonly SourceDecimal Power = power;
        public string Phase = "";
        public long Previous;
        public ActorLife? Target;
        public bool WasHidden, WasImmune, Resolving, Final;
        public readonly HashSet<ActorLife> Hits = [];
        public readonly Dictionary<int, (ActorLife Life, SourceMotion? Motion)> Held = [];
    }
    private sealed record Tick(Combo Cast, string Kind, int Index = 0) : SourceKitEvent;
    private sealed record RemoveObject(uint Id, bool Destroyed) : SourceKitEvent;
    private Combo? _combo;
    private readonly Dictionary<uint, Combo> _rFlights = [];
    public override bool CastLocked => _combo is not null;
    public override bool WalkingLocked => _combo is not null;
    public override bool CcImmune(bool slow) => _combo?.Slot == 2;
    public override bool AcceptsOutsideAim(int slot, long now) => slot is 2 or 10;
    internal bool BotCombo => _combo is not null;
    internal bool BotComboR => _combo is { Slot: 10 };
    public override void Spawn(long now) { Self.Buff(375101, now); Self.Buff(375102, now); }
    private bool Valid(Combo cast) => ReferenceEquals(_combo, cast) && Self.Alive && Self.Generation == cast.Generation;
    private SourceActorState[] Enemies(MapPoint pos, double radius, long now) => Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= radius && Arena.TeamVisible(Self, a, now)).ToArray();
    private void Object(int template, MapPoint pos, int duration, long now)
    { uint id = Arena.AddObject(Self, template, pos); Arena.Schedule(now + duration, new KitTickEvent(Self.Id, new RemoveObject(id, template == 375326))); }
    private void Finish(long now)
    {
        var cast = _combo; _combo = null; if (cast is null) return;
        Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = now;
        if (cast.Slot == 2) { Self.Hidden = cast.WasHidden; Self.Immune = cast.WasImmune; }
        Arena.Emit(new PositionFact(Self.Id, Self.Position));
        foreach (var (id, held) in cast.Held)
        {
            var actor = Arena.Actor(id)!;
            if (actor.Life == held.Life && actor.Motion == held.Motion)
            { actor.Position = actor.PositionAt(now); actor.Motion = null; actor.ForcedUntil = now; Arena.Emit(new PositionFact(id, actor.Position)); }
        }
        foreach (int buff in OwnBuffs) if (Self.Buffs.GetRaw(buff) is not null) Self.RemoveBuff(buff, now);
        Self.SyncSpeed(now);
    }
    public override void Interrupt(long now) => Finish(now);
    public override void CacheAim(MapPoint dest, long now)
    { if (_combo is { Slot: 10 } cast && Self.Alive && dest != Self.PositionAt(now)) cast.Aim = dest; }
    private void Motion(Combo cast, MapPoint start, MapPoint dest, int speed, long now, int kind)
    {
        Self.SetMotion(start, dest, speed, now, kind); Self.ForcedUntil = Self.Motion!.Value.End; cast.Previous = now;
        Queue(Math.Min(now + 20, Self.Motion.Value.End), cast, "dash"); Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, speed, kind));
    }
    private void Queue(long due, Combo cast, string kind, int index = 0) => Arena.Schedule(due, new KitTickEvent(Self.Id, new Tick(cast, kind, index)));
    private bool CcImmune(SourceActorState a, long now) => a.Kit.CcImmune(false) || Arena.Controls.CcImmune(a.ControlState(), now);
    private void Dash(Combo cast, long now)
    {
        if (!Valid(cast)) return; if (Self.Motion is null) { Finish(now); return; }
        var start = Self.PositionAt(cast.Previous); var end = Self.PositionAt(now);
        if (cast.Phase is "e_first" or "e_second")
        {
            var contacts = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && !cast.Hits.Contains(a.Life))
                .Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(cast.Previous,now))))
                .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).ToArray();
            foreach (var (target, hit) in contacts)
            {
                cast.Hits.Add(target.Life);
                if (cast.Phase == "e_first")
                {
                    var impact = Rounded(SourceGeometry.PointAt(start, end, hit!.Value));
                    Self.Position = Self.StopPosition(now, impact); Self.Motion = null; Self.ForcedUntil = now;
                    cast.Phase = "e_wait"; cast.Target = target.Life; Self.RemoveBuff(375202, now);
                    Arena.Emit(new PositionFact(Self.Id, Self.Position)); Arena.Emit(new PositionFact(Self.Id, Self.Position));
                    Arena.Emit(new SkillFact(Self.Id, 375210, impact, target.PositionAt(now), target.Id)); Self.Damage(target, cast.Power * D("1.25"), now);
                    if (!Valid(cast)) return; Self.Buff(375211, now); Queue(now + 200, cast, "second"); return;
                }
                if (!CcImmune(target, now))
                {
                    target.Kit.Interrupt(now); target.SetMotion(target.PositionAt(now), Self.Motion!.Value.Destination, 792, now, 1);
                    target.ForcedUntil = target.Motion!.Value.End; cast.Held[target.Id] = (target.Life, target.Motion);
                    Arena.Emit(new PositionFact(target.Id, target.Motion.Value.Destination, 792, 1));
                }
                Self.Damage(target, cast.Power * D("1.65"), now); if (!Valid(cast)) return;
            }
        }
        if (now >= Self.Motion!.Value.End)
        {
            if (cast.Phase == "r_jump") { Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = now; cast.Phase = "r_wait_bombs"; Arena.Emit(new PositionFact(Self.Id, Self.Position)); return; }
            Finish(now); return;
        }
        cast.Previous = now; Queue(Math.Min(now + 20, Self.Motion.Value.End), cast, "dash");
    }
    private void Second(Combo cast, long now)
    {
        var target = Arena.Actor(cast.Target!.Value.ObjectId)!; var start = Self.PositionAt(now);
        if (!target.Alive || target.Life != cast.Target || target.Untargetable)
        { target = Enemies(start, 336, now).OrderBy(a => SourceBattleMap.Distance(start, a.PositionAt(now))).ThenBy(a => a.Id).FirstOrDefault(); if (target is null) { Finish(now); return; } }
        var direction = target.PositionAt(now); if (direction == start) direction = cast.Aim;
        var dest = SourceGeometry.PointAt(start, direction, 240 / Math.Max(1, SourceBattleMap.Distance(start, direction)));
        cast.Phase = "e_second"; cast.Hits.Clear(); cast.Held.Clear(); Self.RemoveBuff(375211, now); Self.Buff(375220, now); Motion(cast, start, dest, 792, now, 3);
    }
    private void RHit(Combo cast, SourceActorState target, long now)
    {
        var start = Self.PositionAt(now); Self.Position = Self.Stasis ? start : Arena.ClipMotion(start, target.PositionAt(now)); Self.Motion = null;
        Arena.Emit(new PositionFact(Self.Id, Self.Position)); Self.Damage(target, cast.Power * D("1.45"), now); if (!Valid(cast)) return;
        Self.Buff(375430, now, target); foreach (int buff in new[] { 375404, 375405, 375407 }) Self.Buff(buff, now, duration: buff == 375407 ? -1 : null);
        cast.Phase = "r_jump"; var pos = Self.Position; double dx = cast.Start.X - pos.X, dy = cast.Start.Y - pos.Y, distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        var dest = Self.Stasis ? pos : Arena.ClipMotion(pos, new(pos.X + 336 * dx / distance, pos.Y + 336 * dy / distance));
        int speed = Math.Max(1, (int)Math.Round(SourceBattleMap.Distance(pos, dest) * 1000 / 700, MidpointRounding.ToEven));
        Motion(cast, pos, dest, speed, now, 4); Queue(now + 300, cast, "aim"); Queue(now + 800, cast, "bombs");
    }
    private void Bombs(Combo cast, long now)
    {
        var start = Self.PositionAt(now); var dest = cast.Aim == start ? new(start.X + 1, start.Y) : cast.Aim; double angle = Math.Atan2(dest.Y - start.Y, dest.X - start.X);
        foreach (double offset in new[] { -45, -22.5, 0, 22.5, 45 })
        { double rad = angle + offset * Math.PI / 180; Arena.Shoot(Self, 375420, start, Rounded(new(start.X + 336 * Math.Cos(rad), start.Y + 336 * Math.Sin(rad))), cast.Power * D("1.94"), "physical", power: cast.Power); }
        Finish(now);
    }
    private void SpaceFinal(Combo cast, long now)
    {
        if (!Valid(cast) || cast.Final) return; cast.Final = true; var center = Self.PositionAt(now); Finish(now);
        Object(375323, center, 300, now); Object(375326, center, 100, now);
        foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(center, a.PositionAt(now)) <= 144).ToArray())
        {
            Self.Damage(target, cast.Power * D("3.5") + (target.MaxHp - target.Hp) * D(".15"), now);
            if (target.Alive && !CcImmune(target, now))
            {
                target.Kit.Interrupt(now); var pos = target.PositionAt(now); var aim = pos != center ? pos : cast.Aim; if (aim == center) aim = new(center.X + 1, center.Y);
                double dx = aim.X - center.X, dy = aim.Y - center.Y, length = Math.Sqrt(dx * dx + dy * dy);
                target.SetMotion(pos, new(pos.X + 144 * dx / length, pos.Y + 144 * dy / length), 720, now, 1); target.ForcedUntil = target.Motion!.Value.End;
                Arena.Emit(new PositionFact(target.Id, target.Motion.Value.Destination, 720, 1));
            }
            Self.Buff(375309, now, target);
        }
    }
    private void SpaceHit(Combo cast, int index, long now)
    {
        var center = Self.PositionAt(now); var target = Arena.Actor(cast.Target!.Value.ObjectId)!;
        if (index != 0 || !target.Alive || target.Life != cast.Target)
        { var candidates = Enemies(center, 408, now); if (candidates.Length == 0) { SpaceFinal(cast, now); return; } target = candidates[Math.Min(candidates.Length - 1, (int)(Arena.Random() * candidates.Length))]; }
        if (target.Untargetable) { SpaceFinal(cast, now); return; }
        var pos = target.PositionAt(now); Self.Position = Self.BlinkDestination(center, pos); Self.Motion = null; cast.Target = target.Life; cast.Resolving = true; Arena.Emit(new PositionFact(Self.Id, Self.Position));
        if (index == 0) { Self.RemoveBuff(375302, now); Self.Buff(375305, now); Self.Buff(375306, now, duration: 3800); }
        else Arena.Shoot(Self, 375310, center, pos, 0, "physical", target: target);
        Self.Buff(index == 0 ? 375304 : 375312, now, target);
        foreach (var victim in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 72).ToArray())
        { Self.Damage(victim, cast.Power * D("2.22"), now); Self.Buff(375309, now, victim); }
        cast.Resolving = false; if (Valid(cast) && Enemies(pos, 408, now).Length == 0) SpaceFinal(cast, now);
    }
    public override void TargetDied(SourceActorState target, long now)
    { if (_combo is { Slot: 2, Resolving: false } cast && cast.Target?.ObjectId == target.Id && Enemies(Self.PositionAt(now), 408, now).Length == 0) SpaceFinal(cast, now); }
    public override void Event(SourceKitEvent value, long now)
    {
        if (value is RemoveObject remove) { Arena.RemoveObject(remove.Id, remove.Destroyed); return; }
        if (value is not Tick tick || !Valid(tick.Cast)) return; var cast = tick.Cast;
        switch (tick.Kind)
        {
            case "dash": Dash(cast, now); break;
            case "second": Second(cast, now); break;
            case "aim": Self.Buff(375406, now); break;
            case "bombs": Bombs(cast, now); break;
            case "hit": SpaceHit(cast, tick.Index, now); break;
            case "final_ready": Self.Buff(375313, now); break;
            case "final": SpaceFinal(cast, now); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, basic: flight.Basic, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; if (path.Template == 375100) return false;
        if (path.Template == 375310) { if (now >= path.Finish) Arena.EndFlight(flight.Id, false); else Arena.Schedule(path.Finish, new ProjectileTickEvent(flight.Id)); return true; }
        if (path.Template == 375401)
        {
            _rFlights.TryGetValue(flight.Id, out var cast); var target = Arena.Actor(path.Target!.Value.ObjectId)!;
            if (cast is null || !Valid(cast) || !target.Alive || target.Untargetable || target.Life != path.Target)
            { if (cast is not null && ReferenceEquals(_combo, cast)) Finish(now); _rFlights.Remove(flight.Id); Arena.EndFlight(flight.Id, false); return true; }
            var start = path.Position; var dest = target.PositionAt(now); var end = SourceGeometry.PointAt(start, dest, Math.Min(1, path.Speed * (now - path.Previous) / 1000d / Math.Max(1, SourceBattleMap.Distance(start, dest))));
            if (dest != path.Destination) Arena.Emit(new ProjectileAimFact(flight.Id, start, dest));
            if (SourceGeometry.CircleContact(start, end, target.PositionAt(path.Previous), dest, 36) is not null)
            {
                if (Blocked(target, flight, now)) Finish(now); else RHit(cast, target, now);
                _rFlights.Remove(flight.Id); Arena.EndFlight(flight.Id, false); return true;
            }
            if (now >= path.Finish) { Finish(now); _rFlights.Remove(flight.Id); Arena.EndFlight(flight.Id, false); return true; }
            flight.Path = path with { Position = end, Destination = dest, Previous = now };
        }
        else
        {
            var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
            var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
            double? wall = Arena.Map.WallContact(start, end);
            var contact = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp).Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous,now))))
                .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).FirstOrDefault();
            bool atTarget = contact.Actor is not null && (!wall.HasValue || contact.Hit < wall);
            if (atTarget && Blocked(contact.Actor!, flight, now)) { Arena.EndFlight(flight.Id, false); return true; }
            if (atTarget || wall.HasValue || now >= path.Finish)
            {
                var pos = Rounded(SourceGeometry.PointAt(start, end, atTarget ? contact.Hit!.Value : wall ?? 1)); Object(375420, pos, 100, now);
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 96).ToArray())
                { Self.Damage(target, flight.Raw, now); Self.Buff(375421, now, target); }
                Arena.EndFlight(flight.Id, true); return true;
            }
            flight.Path = path with { Previous = now };
        }
        Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); return true;
    }
    private bool Blocked(SourceActorState target, SourceFlight flight, long now)
    { if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now)) { target.Kit.Reflect(flight, now); return true; } return new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)); }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        var target = Arena.Actor(targetId);
        if (slot is 2 or 10)
        { if (target is null || !target.Alive || target.Camp == Self.Camp || target.Untargetable || SourceBattleMap.Distance(start, target.PositionAt(now)) > (slot == 2 ? 240 : 408) || !Arena.TeamVisible(Self, target, now)) return; }
        else if (!Arena.Map.Inside(dest) || start == dest) return;
        var power = Self.Stat("iAttack", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, 2 => 25000, _ => 6000 }, slot); Cooldown(slot, now);
        if (slot == 0) { Arena.Shoot(Self, skill, start, dest, power, "physical", basic: true, power: power); return; }
        var body = start; if (slot == 1) { var handoff = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); if (handoff.Corrected) body = handoff.Position; }
        var cast = _combo = new(slot, Self.Generation, start, dest, power); Self.Position = body; Self.Motion = null;
        if (slot == 1) { cast.Phase = "e_first"; Self.Buff(375202, now); Motion(cast, body, SourceGeometry.PointAt(start, dest, 408 / SourceBattleMap.Distance(start, dest)), 840, now, 3); }
        else if (slot == 10)
        { cast.Phase = "r_flight"; var flight = Arena.Shoot(Self, skill, start, target!.PositionAt(now), 0, "physical", target: target, power: power, throughWalls: true); if (flight is not null) _rFlights[flight.Id] = cast; }
        else
        {
            cast.Target = target!.Life; cast.WasImmune = Self.Immune; cast.WasHidden = Self.Hidden; Self.Position = start; Self.Hidden = Self.Immune = true;
            Self.Buff(375302, now); Self.Buff(375308, now, target); Object(375307, start, 700, now);
            for (int i = 0; i < 6; i++) Queue(now + 600 + i * 500, cast, "hit", i);
            Queue(now + 3800, cast, "final_ready"); Queue(now + 4400, cast, "final");
        }
        Self.SyncSpeed(now);
    }
    private static MapPoint Rounded(MapPoint p) => new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven));
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
