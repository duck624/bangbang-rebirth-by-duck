namespace BangBang.Domain;

/// <summary>mulan_actions.py: three scheduled sweeps, persistent sword and one observed-target recast.</summary>
public sealed class MulanSourceKit(SourceActorState self) : SourceBatchKit(self)
{
    public override bool BorrowChainPending => _ready is not null || _dash is not null;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 374100, [1] = 374201, [2] = 374301, [10] = 374401 };
    private sealed record Charge(long Begin, MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed record class Dash(int Slot, long Previous, long End, SourceDecimal Power, int Generation, MapPoint Direction, int Target) : SourceKitEvent { public long Prev = Previous, Until = End; public bool Second; public HashSet<ActorLife> Hits = []; public HashSet<ActorLife>[] Swings = [[], [], []]; }
    private sealed record Swing(Dash Cast, int Index) : SourceKitEvent;
    private sealed record class Field(uint Id, MapPoint Position, SourceDecimal Power, int Generation) : SourceKitEvent { public uint Object = Id; public bool Landed; public long End, Next; }
    private Charge? _ready; private Dash? _dash; private long _window;
    public override bool AcceptsOutsideAim(int slot, long now) => slot != 10 || _window > now;
    public override bool CastLocked => _ready is not null || _dash is not null;
    internal (long Begin, MapPoint Destination)? BotReady =>
    _ready is { } r ? (r.Begin, r.Destination) : null;
    internal long BotRWindowEnd => _window;
    public override bool WalkingLocked => _ready is not null;
    public override bool CcImmune(bool slow) => CastLocked || Self.HasBuff(374125, Arena.Now) || Self.HasBuff(374414, Arena.Now);
    public override SkillStatus Status(int slot, long now) { int skill = slot == 2 && _ready is not null ? 374321 : slot == 10 && _window > now ? 374411 : Slots[slot]; return new(skill, slot, -1, skill is 374321 or 374411 ? 0 : Self.Cooldowns[slot], 0); }
    public override void Spawn(long now) { _ready = null; _dash = null; _window = 0; Buffs(now, 374101, 374102); Cooldown(2, now, true); Cooldown(10, now, true); }
    private void Mark(SourceActorState t, long now) { if (Self.BorrowExecution is not null) return; if (!t.Alive || t.Kit.RejectBuff(Self, 374111)) return; int count = Enumerable.Range(374111, 4).Where(b => t.HasBuff(b, now) && t.Buffs.LastCaster(b) == Self.Id).Select(b => b - 374110).DefaultIfEmpty(0).Max(); foreach (int b in Enumerable.Range(374111, 4)) t.RemoveBuff(b, now); if (count < 4) { Self.Buff(374111 + count, now, t); return; } Self.Damage(t, t.MaxHp * D(".08"), now); Self.Buff(374122, now, t); Self.Buff(374123, now, t, duration: 2000); Self.Buff(374124, now, t, duration: 2000); Buffs(now, 374125, 374126); }
    private void Impact(SourceActorState t, SourceDecimal raw, int generation, long now, bool basic = false, bool periodic = false) { if (Self.Damage(t, raw, now, basic: basic, periodic: periodic) && Self.Alive && Self.Generation == generation) Mark(t, now); }
    public override void Hit(SourceFlight f, SourceActorState t, long now) => Impact(t, f.Raw, f.SourceLife.Generation, now, true);
    private void EndDash(long now) { _dash = null; Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = now; Remove(now, 374204, 374205, 374206, 374207, 374211, 374431); }
    private void Clear(long now) { Remove(now, 374311, 374312, 374313, 374314, 374315); Cooldown(2, now, true); Self.SyncSpeed(now); }
    public override void Interrupt(long now) { if (Self.Alive) return; _ready = null; _window = 0; EndDash(now); Clear(now); Cooldown(10, now, true); }
    public override void Update(long now) { if (_window != 0 && now >= _window) { _window = 0; Cooldown(10, now, true); } }
    private void Displace(SourceActorState t, MapPoint dest, int speed, long now) { if (!t.Alive || ImmuneCc(t, now)) return; var origin = SourceMeleeRules.PrepareDisplacement(t, now).Position; Move(t, origin, dest, speed, now, 1); }
    private void HitSwing(SourceActorState t, Dash c, int index, long now) { if (!c.Swings[index].Add(t.Life)) return; Impact(t, c.Power * new[] { D("1.27"), D("1.59"), D("1.98") }[index], c.Generation, now); Self.Buff(374213, now, t); if (index == 2) { Self.Damage(t, t.MaxHp * D(".03"), now, "true"); Self.Buff(374233, now, t); } }
    private void Release(Charge c, long now) { if (!ReferenceEquals(_ready, c) || !Self.Alive) return; _ready = null; double fraction = Math.Clamp((now - c.Begin) / 3000.0, 0, 1); double length = 120 + 360 * fraction; var power = c.Power * D("2.23") * (1 + D(fraction.ToString("R", System.Globalization.CultureInfo.InvariantCulture))); var start = Self.PositionAt(now); Clear(now); Arena.Emit(new InterruptFact(Self.Id, 374301)); Skill(374301, start, c.Destination); foreach (var t in Enemies().Where(t => SourceMeleeRules.InStrip(t.PositionAt(now), start, c.Destination, length, 300))) { Impact(t, power, Self.Generation, now); Self.Buff(374213, now, t); var origin = t.PositionAt(now); Displace(t, SourceMeleeRules.Aimed(origin, new(origin.X + c.Destination.X - start.X, origin.Y + c.Destination.Y - start.Y), 120, true), 360, now); } }
    public override void Event(SourceKitEvent value, long now)
    {
        if (value is Charge ch) { Release(ch, now); return; }
        if (value is Swing sw) { if (!ReferenceEquals(_dash, sw.Cast) || !Self.Alive) return; Self.Buff(sw.Index == 1 ? 374222 : 374232, now); foreach (var t in Enemies().Where(t => SourceBattleMap.Distance(Self.PositionAt(now), t.PositionAt(now)) <= 144)) { HitSwing(t, sw.Cast, sw.Index, now); Displace(t, Self.Motion?.Destination ?? Self.PositionAt(now), 240, now); } return; }
        if (value is Field f)
        {
            if (!f.Landed) { Arena.RemoveObject(f.Object, true); f.Object = Arena.AddObject(Self, 374402, f.Position); f.End = now + 4000; f.Next = now + 1000; f.Landed = true; bool hit = false; foreach (var t in Enemies().Where(t => SourceBattleMap.Distance(f.Position, t.PositionAt(now)) <= 144)) { hit = true; Impact(t, f.Power * D("1.34"), f.Generation, now); Self.Buff(374404, now, t, duration: 2000); Self.Buff(374405, now, t); } if (hit && Self.Alive && Self.Generation == f.Generation) { _window = now + 2000; Self.Buff(374406, now); Cooldown(10, now, true); } Queue(now + 250, f); return; }
            bool damage = now >= f.Next; if (damage) f.Next += 1000; foreach (var t in Enemies().Where(t => SourceBattleMap.Distance(f.Position, t.PositionAt(now)) <= 144)) { if (damage) Impact(t, f.Power * D(".67"), f.Generation, now, periodic: true); if (now < f.End) { int count = t.Buffs.Get(374422, now) is { } b && b.Caster == Self.Id ? b.Stacks : 0; Self.Buff(374422, now, t, stacks: Math.Min(5, Math.Max(1, count + (damage ? 1 : 0))), duration: (int)Math.Min(550, f.End - now)); } }
            if (now >= f.End) Arena.RemoveObject(f.Object, true); else Queue(Math.Min(now + 250, f.End), f); return;
        }
        if (value is not Dash c || !ReferenceEquals(_dash, c) || !Self.Alive) return; var begin = Self.PositionAt(c.Prev); var end = Self.PositionAt(now); foreach (var t in Enemies(false)) { if (c.Hits.Contains(t.Life) || SourceProjectileRules.ActorContact(begin, end, t.ProjectileView(c.Prev, now), 36) is null) continue; c.Hits.Add(t.Life); if (c.Slot == 1) { HitSwing(t, c, 0, now); Displace(t, Self.Motion?.Destination ?? end, 240, now); } else { Impact(t, c.Power * D("1.62"), c.Generation, now); var origin = t.PositionAt(now); Displace(t, SourceMeleeRules.Aimed(origin, new(origin.X + c.Direction.X, origin.Y + c.Direction.Y), t.Id == c.Target ? 360 : 180, true), 600, now); Self.Buff(374434, now, t); Self.Buff(374435, now, t); } }
        bool done = c.Slot == 1 ? now >= c.Until : Self.Motion is not { } motion || now >= motion.End || now >= c.Until; if (done && c.Slot == 10 && !c.Second) { c.Second = true; Move(Self, end, SourceMeleeRules.Aimed(end, new(end.X + c.Direction.X, end.Y + c.Direction.Y), 168, true), 720, now, 3); c.Until = Self.ForcedUntil; done = false; }
        if (done) EndDash(now); else { c.Prev = now; Queue(Math.Min(now + 20, c.Until), c); }
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (slot == 2 && _ready is { } ready && Self.Alive) { Release(ready, now); return; }
        bool second = slot == 10 && _window > now; if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || !second && Self.Cooldowns[slot] > now || slot is 0 or 1 or 2 && start == dest || slot == 10 && !second && (!Arena.Map.Inside(dest) || SourceBattleMap.Distance(start, dest) > 480)) return;
        SourceActorState? target = null; if (second) { target = Enemies(false).Where(t => SourceBattleMap.Distance(start, t.PositionAt(now)) <= 600 && t.HasBuff(374405, now) && t.Buffs.LastCaster(374405) == Self.Id && Arena.TeamVisible(Self, t, now) && Arena.Actors.Any(a => a.Alive && a.Camp == Self.Camp && a.Info.Summon is null && SourceBattleMap.Distance(a.PositionAt(now), t.PositionAt(now)) <= 960 && Arena.Map.WallContact(a.PositionAt(now), t.PositionAt(now)) is null)).OrderBy(t => t.Hp).ThenBy(t => t.Id).FirstOrDefault(); if (target is null) return; dest = target.PositionAt(now); }
        var power = Self.Stat("iAttack", now); if (!second) Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, 2 => 20000, _ => 6000 }, slot);
        if (slot == 0) { Arena.Shoot(Self, skill, start, dest, power, "physical", basic: true); Cooldown(slot, now); return; }
        if (slot == 2) { Stop(now, start); _ready = new(now, dest, power); Buffs(now, 374311, 374312, 374313, 374314, 374315); Queue(now + 3000, _ready); Cooldown(2, now, true); Skill(374301, start, dest, 1); Self.SyncSpeed(now); return; }
        if (slot == 10 && !second) { Queue(now + 500, new Field(Arena.AddObject(Self, 374401, dest), dest, power, Self.Generation)); Cooldown(slot, now); return; }
        var direction = new MapPoint(dest.X - start.X, dest.Y - start.Y); int speed = slot == 1 ? 240 : 720; Move(Self, start, slot == 1 ? SourceMeleeRules.Aimed(start, dest, 360, true) : dest, speed, now, 3); _dash = new(slot, now, Self.ForcedUntil, power, Self.Generation, direction, target?.Id ?? 0); if (slot == 1) { _dash.Until = now + 1500; Self.Buff(374203, now); foreach (int b in new[] { 374204, 374205, 374206, 374207, 374211 }) Self.Buff(b, now, duration: 1500); Queue(now + 650, new Swing(_dash, 1)); Queue(now + 1300, new Swing(_dash, 2)); } else { _window = 0; Self.RemoveBuff(374406, now); Cooldown(10, now, true); foreach (int b in new[] { 374412, 374413, 374414, 374431 }) Self.Buff(b, now, duration: 2000); }
        Queue(now + Math.Min(20, Self.ForcedUntil - now), _dash); Cooldown(slot, now);
    }
}
