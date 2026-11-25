namespace BangBang.Domain;

/// <summary>Source Spider: resource-gated dash, charged webs, empowered pull and field clocks.</summary>
public sealed class SpiderSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override bool BorrowChainPending=>_dash is not null;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 303100, [1] = 303201, [2] = 303301, [10] = 303401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 10 };
    private sealed record Regen(int Generation) : SourceKitEvent;
    private sealed record Shot(int Generation, int Template, MapPoint Start, MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed record Web(uint Id, MapPoint Position, SourceDecimal Power, long End);
    private sealed record WebTick(uint Token) : SourceKitEvent;
    private sealed class Dot(long end, SourceDecimal power, int version)
    { public long End = end; public SourceDecimal Power = power; public int Version = version; }
    private sealed record DotTick(ActorLife Target, Dot Dot) : SourceKitEvent;
    private sealed record Dash(SourceDecimal Power, long End) : SourceKitEvent
    { public long Previous; public readonly HashSet<ActorLife> Hits = []; }
    private sealed record Pull(ActorLife Target, long End) : SourceKitEvent
    { public long Previous; public bool Rooted; }
    private sealed class Field(uint id, MapPoint pos, SourceDecimal power, long begin, long end)
    { public uint Id = id; public readonly MapPoint Position = pos; public readonly SourceDecimal Power = power; public readonly long Begin = begin, End = end; public long Previous = begin; }
    private sealed record FieldOpen(uint Token) : SourceKitEvent;
    private sealed record FieldPresence(uint Token) : SourceKitEvent;
    private sealed record FieldDamage(uint Token) : SourceKitEvent;
    private sealed record FieldClock(uint Token, bool Ending = false) : SourceKitEvent;
    private int _rCount = 3;
    private long _rNextCharge;
    private Dash? _dash;
    private readonly Dictionary<uint, Web> _webs = [];
    private readonly Dictionary<uint, Field> _fields = [];
    private readonly Dictionary<ActorLife, Dot> _dots = [];
    internal bool BotDash => _dash is not null;
    internal IReadOnlyList<(MapPoint Position, long End)> BotFields =>
        _fields.Values.Select(f => (f.Position, f.End)).ToArray();
    internal MapPoint BotClipped(MapPoint start, MapPoint dest) => Clipped(start, dest);
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(10,_rCount,_rNextCharge)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==10){_rCount=s.Count;_rNextCharge=s.NextCharge;}}}
public override SkillStatus Status(int slot, long now) => new(slot == 0 && Self.HasBuff(303113, now) ? 303131 : Slots[slot], slot,
        slot == 10 ? _rCount : -1, Self.Cooldowns[slot], slot == 10 ? _rNextCharge : 0);
    public override void Resource(int delta, long now)
    { if(Self.TryBorrowResource(delta,now))return;
        if (Self.Stasis) return;
        int old = Self.Mp; Self.Mp = Math.Clamp(Self.Mp + delta, 0, checked((int)Self.BaseStat("iMp").TruncateInt64()));
        if (Self.Mp != old) Arena.Emit(new MpFact(Self.Id, Self.Mp));
    }
    public override void Spawn(long now)
    {
        Self.Mp = checked((int)Self.BaseStat("iMp").TruncateInt64()); Arena.Emit(new MpFact(Self.Id, Self.Mp));
        Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Regen(Self.Generation)));
        Self.Buff(303101, now); Self.Buff(303102, now);
    }
    public override void BuffRemoved(int template, long now)
    { if (template == 303113) { Cooldown(0, now, true); Cooldown(0, now); } }
    private void Deal(SourceActorState target, SourceDecimal raw, long now, bool basic = false, bool periodic = false, SourceFlight? flight = null)
    {
        Self.Damage(target, raw, now, school: "energy", basic: basic, periodic: periodic,
            sourceLife: flight?.SourceLife, attackKey: flight?.AttackKey, attackerAttack: flight?.AttackerAttack);
    }
    public override void DamageDealt(SourceActorState target, bool hpLost, bool basic, long now)
    { if (hpLost && !basic && Self.Alive) { Self.Buff(303121, now); Self.Buff(303122, now); } }
    public override void Update(long now)
    {
        if (_rNextCharge == 0 || now < _rNextCharge) return;
        while (_rCount < 3 && now >= _rNextCharge) { _rCount++; _rNextCharge += Self.SkillCooldown(6000); }
        if (_rCount == 3) _rNextCharge = 0;
        Cooldown(10, now);
    }
    public override void Interrupt(long now)
    {
        if (_dash is not null) { _dash = null; Self.RemoveBuff(303202, now); Self.RemoveBuff(303203, now); }
        if (Self.Alive) return;
        foreach (var web in _webs.Values) Arena.RemoveObject(web.Id);
        foreach (var field in _fields.Values) Arena.RemoveObject(field.Id);
        _webs.Clear(); _fields.Clear(); _dots.Clear();
    }
    private MapPoint Clipped(MapPoint start, MapPoint dest)
    {
        dest = Arena.Map.Clamp(dest); double? wall = Arena.Map.WallContact(start, dest, 36);
        if (wall.HasValue) dest = SourceGeometry.PointAt(start, dest, Math.Max(0, wall.Value - .001));
        return new(Math.Round(dest.X, MidpointRounding.ToEven), Math.Round(dest.Y, MidpointRounding.ToEven));
    }
    private void AddWeb(MapPoint pos, SourceDecimal power, long now)
    {
        uint id = Arena.AddObject(Self, 303402, pos); _webs[id] = new(id, pos, power, now + 8000);
        Arena.Schedule(now, new KitTickEvent(Self.Id, new WebTick(id)));
    }
    private void WebContact(SourceActorState target, Web web, long now)
    {
        if (target.Kit.RejectBuff(Self, 303403)) return;
        _dots.TryGetValue(target.Life, out var dot);
        bool valid = dot is not null && dot.End >= now && target.Buffs.Version(303403) == dot.Version;
        foreach (int buff in new[] { 303403, 303404, 303405 }) Self.Buff(buff, now, target);
        Self.Buff(303406, now);
        if (!target.HasBuff(303403, now) || target.Buffs.LastCaster(303403) != Self.Id) return;
        if (!valid)
        {
            dot = new(now + 2000, web.Power, target.Buffs.Version(303403)); _dots[target.Life] = dot;
            Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new DotTick(target.Life, dot)));
        }
        dot!.End = now + 2000; dot.Power = web.Power; dot.Version = target.Buffs.Version(303403);
    }
    private void PullOnHit(SourceFlight flight, SourceActorState target, long now)
    {
        if (flight.Path.Template != 303131 || !Self.Alive || !target.Alive || Self.Life != flight.SourceLife) return;
        Self.Buff(303136, now);
        var a = Self.PositionAt(now); var b = target.PositionAt(now); double distance = SourceBattleMap.Distance(a, b);
        if (distance <= 72 || target.Kit.CcImmune(false) || Arena.Controls.CcImmune(target.ControlState(), now)) return;
        double half = (distance - 72) / 2;
        var ends = new[] { (Actor: Self, Dest: Clipped(a, SourceGeometry.PointAt(a, b, half / distance))),
            (Actor: target, Dest: Clipped(b, SourceGeometry.PointAt(b, a, half / distance))) };
        foreach (var (actor, destination) in ends)
        {
            actor.SetMotion(actor.PositionAt(now), destination, 720, now, 3); actor.ForcedUntil = actor.Motion!.Value.End;
            actor.Kit.Interrupt(now); Arena.Emit(new PositionFact(actor.Id, actor.Motion.Value.Destination, 720, 3));
            if (actor != target) continue;
            int duration = checked((int)(actor.Motion.Value.End - now));
            foreach (int buff in new[] { 303132, 303133, 303134, 303135 }) Self.Buff(buff, now, target, duration: duration);
            var pull = new Pull(target.Life, now + duration) { Previous = now };
            Arena.Schedule(now + Math.Min(20, duration), new KitTickEvent(Self.Id, pull));
        }
    }
    private void ClockField(uint token, bool ending, long now)
    {
        if (!_fields.TryGetValue(token, out var field)) return;
        if (SourceBattleMap.Distance(field.Position, Self.PositionAt(now)) <= 300)
        {
            long extra = (now - field.Previous) * 2;
            foreach (int slot in new[] { 1, 10 }) if (Self.Cooldowns[slot] > now) Self.Cooldowns[slot] = Math.Max(now, Self.Cooldowns[slot] - extra);
            if (_rNextCharge != 0) _rNextCharge -= extra;
            Self.ExpireStatLoans(now); Update(now); Self.SyncSpeed(now); Self.Regenerate(now);
            if ((now - field.Begin) % 500 == 0) { Cooldown(1, now); Cooldown(10, now); }
        }
        field.Previous = now;
        if (now < field.End) Arena.Schedule(Math.Min(now + 20, field.End), new KitTickEvent(Self.Id, new FieldClock(token)));
        if (ending) { _fields.Remove(token); Arena.RemoveObject(field.Id, true); }
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Regen regen:
                if (!Self.Alive || Self.Generation != regen.Generation) return;
                Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, regen));
                Resource(int.Parse(Arena.Data.TankStats(Self.Info.TankId, Self.Info.TankLevel, Self.Info.Strengthen)["iMpRecover"], System.Globalization.CultureInfo.InvariantCulture), now); break;
            case Shot shot:
                if (!Self.Alive || Self.Generation != shot.Generation || Self.Blocked("attack", now)) return;
                Arena.Shoot(Self, shot.Template, shot.Start, shot.Destination, shot.Power * (shot.Template == 303401 ? D("1.05") : D("1.5")), "energy", basic: shot.Template == 303131, power: shot.Power); break;
            case Pull pull:
                var pulled = Arena.Actor(pull.Target.ObjectId);
                if (pulled is null || !pulled.Alive || pulled.Life != pull.Target || pull.Rooted) return;
                var pstart = pulled.PositionAt(pull.Previous); var pend = pulled.PositionAt(now);
                foreach (var web in _webs.Values)
                    if (SourceGeometry.CircleContact(pstart, pend, web.Position, web.Position, 72) is not null)
                    { pull.Rooted = true; Self.Buff(303141, now, pulled); return; }
                pull.Previous = now; if (now < pull.End) Arena.Schedule(Math.Min(now + 20, pull.End), new KitTickEvent(Self.Id, pull)); break;
            case Dash dash:
                if (!ReferenceEquals(_dash, dash) || !Self.Alive) return;
                var start = Self.PositionAt(dash.Previous); var end = Self.PositionAt(now);
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !dash.Hits.Contains(a.Life)).ToArray())
                {
                    if (SourceProjectileRules.ActorContact(start, end, target.ProjectileView(dash.Previous,now), 72) is null) continue;
                    dash.Hits.Add(target.Life); Deal(target, dash.Power * D("2.46"), now);
                    foreach (int buff in new[] { 303213, 303214, 303215 }) Self.Buff(buff, now, target);
                    Resource(25, now); Self.RestoreHp(dash.Power * D(".75"), now);
                }
                foreach (var (token, web) in _webs.ToArray())
                    if (SourceGeometry.CircleContact(start, end, web.Position, web.Position, 144) is not null)
                    { _webs.Remove(token); Arena.RemoveObject(web.Id, true); Self.Cooldowns[1] = now; Cooldown(1, now); }
                if (now >= dash.End) { _dash = null; Self.RemoveBuff(303202, now); Self.RemoveBuff(303203, now); }
                else { dash.Previous = now; Arena.Schedule(Math.Min(now + 20, dash.End), new KitTickEvent(Self.Id, dash)); }
                break;
            case WebTick tick:
                if (!_webs.TryGetValue(tick.Token, out var activeWeb)) return;
                if (now >= activeWeb.End) { _webs.Remove(tick.Token); Arena.RemoveObject(activeWeb.Id); return; }
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(activeWeb.Position, a.PositionAt(now)) <= 72).ToArray()) WebContact(target, activeWeb, now);
                Arena.Schedule(Math.Min(now + 100, activeWeb.End), new KitTickEvent(Self.Id, tick)); break;
            case DotTick tick:
                var victim = Arena.Actor(tick.Target.ObjectId);
                if (victim is null || !_dots.TryGetValue(tick.Target, out var dot) || !ReferenceEquals(tick.Dot, dot) || !victim.Alive || victim.Life != tick.Target || now > dot.End || victim.Buffs.Version(303403) != dot.Version) return;
                Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, tick)); Deal(victim, dot.Power * D(".5"), now, periodic: true); break;
            case FieldOpen open:
                if (!_fields.TryGetValue(open.Token, out var field)) return;
                Arena.RemoveObject(field.Id, true); field.Id = Arena.AddObject(Self, 303301, field.Position); field.Previous = now;
                for (int offset = 1000; offset <= 6000; offset += 1000) Arena.Schedule(now + offset, new KitTickEvent(Self.Id, new FieldDamage(open.Token)));
                Arena.Schedule(now + 20, new KitTickEvent(Self.Id, new FieldClock(open.Token)));
                Arena.Schedule(now, new KitTickEvent(Self.Id, new FieldPresence(open.Token)));
                Arena.Schedule(now + 6000, new KitTickEvent(Self.Id, new FieldClock(open.Token, true))); break;
            case FieldPresence presence:
                if (!_fields.TryGetValue(presence.Token, out var presentField) || now >= presentField.End) return;
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(presentField.Position, a.PositionAt(now)) <= 300).ToArray())
                { Self.Buff(303303, now, target); Self.Buff(303305, now, target); }
                Arena.Schedule(now + 500, new KitTickEvent(Self.Id, presence)); break;
            case FieldDamage damage:
                if (!_fields.TryGetValue(damage.Token, out var hurtField)) return;
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(hurtField.Position, a.PositionAt(now)) <= 300).ToArray()) Deal(target, hurtField.Power * D(".6"), now, periodic: true);
                if (SourceBattleMap.Distance(hurtField.Position, Self.PositionAt(now)) <= 300) Resource(20, now); break;
            case FieldClock clock: ClockField(clock.Token, clock.Ending, now); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    { Deal(target, flight.Raw, now, flight.Basic, flight: flight); PullOnHit(flight, target, now); }
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; if (path.Template != 303401) return false;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        double? wall = Arena.Map.WallContact(start, end);
        var contact = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp).Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous,now))))
            .Where(c => c.Hit.HasValue && (!wall.HasValue || c.Hit.Value < wall.Value)).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).FirstOrDefault();
        if (contact.Actor is not null)
        {
            if (contact.Actor.Kit.AvoidProjectile(flight, now) || contact.Actor.Kit.TryReflectProjectile(flight, now) || contact.Actor.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => contact.Actor.HasBuff(t, now)))
            { if (contact.Actor.HasBuff(351401, now)) contact.Actor.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            Deal(contact.Actor, flight.Raw, now);
        }
        if (contact.Actor is not null || wall.HasValue || now >= path.Finish)
        {
            var pos = SourceGeometry.PointAt(start, end, contact.Hit ?? wall ?? 1); Arena.EndFlight(flight.Id, true);
            if (Self.Alive && Self.Life == flight.SourceLife) AddWeb(new(Math.Round(pos.X, MidpointRounding.ToEven), Math.Round(pos.Y, MidpointRounding.ToEven)), flight.Power, now);
        }
        else { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (slot != 2 && (!Arena.Map.Inside(dest) || start == dest)) return;
        if (slot == 1 && (Self.Mp < 25 || _dash is not null) || slot == 10 && _rCount == 0 || slot == 0 && Self.HasBuff(303112, now)) return;
        var power = Self.Stat("iEgAtk", now);
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, 2 => 25000, _ => 1500 }, slot);
        if (slot != 0) Self.Buff(303111, now);
        if (slot == 0)
        {
            if (Self.HasBuff(303113, now)) { Self.RemoveBuff(303113, now); Arena.Schedule(now + 100, new KitTickEvent(Self.Id, new Shot(Self.Generation, 303131, start, dest, power))); }
            else Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true);
        }
        else if (slot == 10)
        {
            _rCount--; if (_rNextCharge == 0) _rNextCharge = now + Self.SkillCooldown(6000);
            Self.Buff(303112, now); Self.Buff(303113, now); Cooldown(0, now, true); Cooldown(0, now);
            Arena.Schedule(now + 100, new KitTickEvent(Self.Id, new Shot(Self.Generation, skill, start, dest, power)));
        }
        else if (slot == 1)
        {
            Resource(-25, now); dest = Clipped(start, SourceGeometry.PointAt(start, dest, 360 / SourceBattleMap.Distance(start, dest)));
            Self.SetMotion(start, dest, 720, now, 3); Self.ForcedUntil = Self.Motion!.Value.End;
            _dash = new(power, Self.Motion.Value.End) { Previous = now }; int duration = checked((int)(_dash.End - now));
            Self.Buff(303202, now, duration: duration); Self.Buff(303203, now, duration: duration);
            Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 720, 3)); Arena.Emit(new SkillFact(Self.Id, skill, start, Self.Motion.Value.Destination));
            Arena.Schedule(now + Math.Min(20, duration), new KitTickEvent(Self.Id, _dash));
        }
        else
        {
            uint id = Arena.AddObject(Self, 303311, start); _fields[id] = new(id, start, power, now + 500, now + 6500);
            Arena.Schedule(now + 500, new KitTickEvent(Self.Id, new FieldOpen(id))); Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id));
        }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
