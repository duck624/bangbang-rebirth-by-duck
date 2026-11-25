namespace BangBang.Domain;

/// <summary>Local source Pegasus: counted wards, timed disappearance and per-victim meteor decay.</summary>
public sealed class PegasusSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 309100, [1] = 309201, [2] = 309301, [10] = 309401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 10 };
    private sealed class Meteor(MapPoint destination, SourceDecimal power, int generation) { public readonly MapPoint Destination = destination; public readonly SourceDecimal Power = power; public readonly int Generation = generation; public Dictionary<ActorLife, int> Counts = []; }
    private sealed class Vanish(long begin, SourceDecimal power, int generation) { public readonly long Begin = begin; public readonly SourceDecimal Power = power; public readonly int Generation = generation; public MapPoint Position; }
    private sealed record CombatState(long End, int Generation) : SourceKitEvent;
    private sealed record Appear(Vanish Cast) : SourceKitEvent;
    private sealed record Impact(Vanish Cast) : SourceKitEvent;
    private sealed record Meteors(Meteor Cast) : SourceKitEvent;
    private Meteor? _ready; private Vanish? _vanish; private CombatState? _combat; private int _wards, _rCount = 2; private long _rNext;
    internal bool BotReady => _ready is not null;
    internal long? BotVanishBegin => _vanish?.Begin;
    internal int BotWardCount => _wards;
    private readonly HashSet<string> _blocked = []; private readonly Dictionary<ActorLife, (long End, int Generation)> _assists = []; private readonly HashSet<ActorLife> _rewarded = []; private readonly Dictionary<uint, Dictionary<ActorLife, int>> _meteors = [];
    public override bool CastLocked => _ready is not null;
    public override bool WalkingLocked => CastLocked;
    public override bool CcImmune(bool slow) => _vanish is not null;
    public override bool RejectBuff(SourceActorState caster, int template) => _vanish is not null && caster.Camp != Self.Camp;
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 1;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(10,_rCount,_rNext)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==10){_rCount=s.Count;_rNext=s.NextCharge;}}}
public override SkillStatus Status(int slot, long now) => new(slot == 1 && _vanish is not null ? 309211 : Slots[slot], slot, slot == 10 ? _rCount : -1, slot == 1 && _vanish is not null ? _vanish.Begin + 1000 : Self.Cooldowns[slot], slot == 10 ? _rNext : 0);
    private void Ward(long now, bool skill = false) { if(Self.BorrowExecution is not null)return; _wards = 3; Self.RemoveBuff(309111, now); Self.RemoveBuff(309131, now); Self.Buff(skill ? 309131 : 309111, now); }
    public override void BuffExpired(int template, long now) { if (template == 309131 && Self.Alive && _combat is null) Ward(now); }
    public override void Spawn(long now) { _assists.Clear(); _rewarded.Clear(); _blocked.Clear(); _combat = null; foreach (int buff in Enumerable.Range(309101, 5)) Self.Buff(buff, now); Ward(now); Cooldown(1, now, true); }
    private void Engage(long now) { if(Self.BorrowExecution is not null)return; _combat = new(now + 5000, Self.Generation); Arena.Schedule(now + 5000, new KitTickEvent(Self.Id, _combat)); }
    public override void Combat(ActorLife sourceLife, long now) { if (Self.Alive && sourceLife == Self.Life) Engage(now); }
    public override bool BlockHit(string attackKey, SourceDecimal amount, long now)
    { if (amount <= 0) return false; Engage(now); if (_blocked.Contains(attackKey)) return true; if (_wards == 0 || !Self.HasBuff(309111, now) && !Self.HasBuff(309131, now)) return false; _wards--; _blocked.Add(attackKey); if (_wards == 0) { Self.RemoveBuff(309111, now); Self.RemoveBuff(309131, now); } return true; }
    public override void Killed(SourceActorState target, ActorLife sourceLife, long now) { if (Self.Alive && sourceLife == Self.Life) Ward(now); }
    private void AppearNow(long now, bool dead = false)
    {
        var cast = _vanish; _vanish = null; if (cast is null) return; Self.Hidden = Self.Immune = false; Self.Cooldowns[1] = now + Self.SkillCooldown(8000, 1); foreach (int buff in Enumerable.Range(309201, 10)) Self.RemoveBuff(buff, now);
        if (!dead) { cast.Position = Self.PositionAt(now); Arena.Schedule(now + 200, new KitTickEvent(Self.Id, new Impact(cast))); foreach (int buff in new[] { 309211, 309214, 309215 }) Self.Buff(buff, now); Ward(now, true); Arena.Emit(new SkillFact(Self.Id, 309211, cast.Position, cast.Position, Self.Id)); }
        Cooldown(1, now, true); Cooldown(1, now); Self.SyncSpeed(now);
    }
    public override void Interrupt(long now) { if (_ready is not null) { _ready = null; Arena.Emit(new InterruptFact(Self.Id, 309301)); } if (!Self.Alive) AppearNow(now, true); Self.SyncSpeed(now); }
    public override void Update(long now) { if (_ready is not null && Self.Sealed(2, now)) Interrupt(now); while (_rNext != 0 && _rNext <= now) { _rCount = Math.Min(2, _rCount + 1); _rNext = _rCount < 2 ? _rNext + Self.SkillCooldown(6000) : 0; Cooldown(10, now); } _blocked.IntersectWith(Arena.LiveAttackKeys); }
    public override void TargetDied(SourceActorState target, long now) { if (!_assists.Remove(target.Life, out var assist) || !Self.Alive || assist.Generation != Self.Generation || assist.End < now || !_rewarded.Add(target.Life)) return; Self.Cooldowns[1] = now; Cooldown(1, now); }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case CombatState c: if (ReferenceEquals(_combat, c) && Self.Alive && Self.Generation == c.Generation) { _combat = null; Ward(now); } break;
            case Appear a: if (ReferenceEquals(_vanish, a.Cast) && Self.Alive) AppearNow(now); break;
            case Impact i:
                if (!Self.Alive || Self.Generation != i.Cast.Generation) return; foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(i.Cast.Position, a.PositionAt(now)) <= 144).ToArray()) { Self.Damage(target, i.Cast.Power * D("2.17"), now, school: "energy"); Self.Buff(309222, now, target); }
                break;
            case Meteors m:
                if (!ReferenceEquals(_ready, m.Cast)) return; if (!Self.Alive || Self.Sealed(2, now)) { Interrupt(now); return; }
                _ready = null; var start = Self.PositionAt(now); double theta = Math.Atan2(m.Cast.Destination.Y - start.Y, m.Cast.Destination.X - start.X); Arena.Emit(new SkillFact(Self.Id, 309301, start, m.Cast.Destination));
                for (int i = 0; i < 12; i++) { double angle = theta + i * Math.PI / 6; var dest = new MapPoint(start.X + Math.Round(480 * Math.Cos(angle), MidpointRounding.ToEven), start.Y + Math.Round(480 * Math.Sin(angle), MidpointRounding.ToEven)); var flight = Arena.Shoot(Self, 309301, start, dest, m.Cast.Power * D("2.1"), "energy", throughWalls: true); if (flight is not null) { flight.AttackKey = $"meteor:{Self.Id}:{m.Cast.Generation}:{flight.Id}"; _meteors[flight.Id] = m.Cast.Counts; } }
                Self.SyncSpeed(now); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: "energy", basic: true, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    private void EndFlight(SourceFlight flight, bool blown = false) { _meteors.Remove(flight.Id); Arena.EndFlight(flight.Id, blown); }
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var p = flight.Path; if (p.Template == 309100) return false; var start = SourceGeometry.PointAt(p.Start, p.Destination, (double)(p.Previous - p.Begin) / (p.Finish - p.Begin)); var end = SourceGeometry.PointAt(p.Start, p.Destination, Math.Min(1, (double)(now - p.Begin) / (p.Finish - p.Begin)));
        foreach (var target in Arena.Actors.ToArray())
        {
            if (!target.Alive || target.Camp == Self.Camp || target.Untargetable || flight.Hits.Contains(target.Life) || SourceProjectileRules.ActorContact(start, end, target.ProjectileView(p.Previous,now), p.Template == 309401 ? 84 : 36) is null) continue;
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now))) { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); EndFlight(flight); return true; }
            flight.Hits.Add(target.Life); var raw = flight.Raw;
            if (p.Template == 309301) { var counts = _meteors[flight.Id]; int count = counts.GetValueOrDefault(target.Life); for (int i = 0; i < count; i++) raw *= D(".95"); counts[target.Life] = count + 1; if (Self.Alive && Self.Life == flight.SourceLife) _assists[target.Life] = (now + 5000, Self.Generation); }
            Self.Damage(target, raw, now, school: "energy", attackKey: flight.AttackKey); if (p.Template == 309401) Self.Buff(309402, now, target);
        }
        if (now >= p.Finish) EndFlight(flight); else { flight.Path = p with { Previous = now }; Arena.Schedule(Math.Min(now + 20, p.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now)) return; if (slot == 1 && _vanish is not null) { if (now >= _vanish.Begin + 1000) AppearNow(now); return; }
        if (_vanish is not null || Self.Cooldowns[slot] > now || slot == 10 && _rCount == 0 || slot is 0 or 2 or 10 && (start == dest || !Arena.Map.Inside(dest))) return;
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 0, 2 => 20000, _ => 3000 }, slot);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true);
        else
        {
            Ward(now, true); if (slot == 1) { _vanish = new(now, power, Self.Generation); Self.Hidden = Self.Immune = true; Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, new Appear(_vanish))); foreach (int buff in Enumerable.Range(309201, 10)) Self.Buff(buff, now); Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id)); Cooldown(1, now, true); }
            else if (slot == 10) { _rCount--; if (_rNext == 0) _rNext = now + Self.SkillCooldown(6000); Arena.Shoot(Self, skill, start, dest, power * D("2.26"), "energy", throughWalls: true); }
            else { SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); _ready = new(dest, power, Self.Generation); Arena.Schedule(now + 150, new KitTickEvent(Self.Id, new Meteors(_ready))); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); }
        }
        Cooldown(slot, now); Self.SyncSpeed(now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
