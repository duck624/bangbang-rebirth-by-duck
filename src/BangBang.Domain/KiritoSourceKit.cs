namespace BangBang.Domain;

/// <summary>kirito_actions.py: precommit lethal rejection, carried dash and divided fifteen-cut damage.</summary>
public sealed class KiritoSourceKit(SourceActorState self) : SourceBatchKit(self)
{
    public override bool BorrowChainPending => _ready is not null || _dash is not null;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 371100, [1] = 371201, [2] = 371301, [10] = 371401 };
    private sealed record class CastState(int Slot, int Skill, MapPoint Start, MapPoint Destination, SourceDecimal Power) : SourceKitEvent { public MapPoint Dest = Destination; public long Prev, End; public bool Wall, Hidden, Immune; public uint Visual; public List<uint> Objects = []; public HashSet<ActorLife> Hits = []; }
    private sealed record Tick(CastState Cast, int Index, int Phase) : SourceKitEvent;
    private sealed record Expire(uint Id) : SourceKitEvent;
    private CastState? _ready, _dash, _vanish; private long _passiveAt;
    public override bool AcceptsOutsideAim(int slot, long now) => slot != 10;
    public override bool CastLocked => _ready is not null || _dash is not null || _vanish is not null;
    internal bool BotVanishSpace => _vanish is { Slot: 2 };
    public override bool WalkingLocked => _ready is not null || _vanish is not null;
    public override bool CcImmune(bool slow) => _vanish is not null;
    public override bool RejectBuff(SourceActorState caster, int template) => _vanish is not null && caster.Camp != Self.Camp;
    public override SkillStatus Status(int slot, long now) => new(slot == 0 && Self.HasBuff(371121, now) ? 371131 : Slots[slot], slot, -1, Self.Cooldowns[slot], 0);
    public override void Spawn(long now) { Buffs(now, 371101, 371102); Cooldown(0, now, true); }
    private bool Rescue(long now) { if (!Self.Alive || now < _passiveAt) return false; _passiveAt = now + 30000; Self.Cooldowns[1] = Self.Cooldowns[10] = 0; Buffs(now, 371111, 371113); Cooldown(1, now); Cooldown(10, now); Arena.Emit(new HpFact(Self.Id, (int)Self.Hp.CeilingInt64(), 0, Self.Id)); return true; }
    public override bool PreventLethalHit(SourceHit hit, long now) => hit.HpAfter == 0 && Rescue(now);
    public override bool InterceptLethal(long now) => Rescue(now);
    private void Empower(long now) { if (Self.BorrowExecution is not null) return; Buffs(now, 371121, 371122, 371123, 371124); Cooldown(0, now, true); }
    public override void BuffRemoved(int template, long now) { if (template == 371121) { Self.RemoveBuff(371122, now); Cooldown(0, now, true); } }
    public override void BuffExpired(int template, long now) { if (template == 371111 && Self.Alive) Self.Buff(371114, now); }
    private void Impact(SourceActorState target, SourceDecimal raw, long now, string school = "physical") { if (Self.Damage(target, raw, now, school) && Self.Alive) Empower(now); }
    private void EndVanish(long now) { var c = _vanish; _vanish = null; if (c is null) return; Self.Hidden = c.Hidden; Self.Immune = c.Immune; Remove(now, 371306, 371401, 371302); foreach (uint id in c.Objects) Arena.RemoveObject(id, true); Self.SyncSpeed(now); }
    public override void Interrupt(long now) { if (_vanish is not null && Self.Alive) return; if (_ready is { } c) { Arena.Emit(new InterruptFact(Self.Id, c.Skill)); _ready = null; } if (_dash is not null) { _dash = null; Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = now; Self.RemoveBuff(371201, now); } if (!Self.Alive) EndVanish(now); Self.SyncSpeed(now); }
    public override void Update(long now) { if (_ready is { } c && Self.Sealed(c.Slot, now)) Interrupt(now); }
    public override void CacheAim(MapPoint dest, long now) { if (_vanish is { Slot: 2 } c) c.Dest = dest; }
    public override void Hit(SourceFlight f, SourceActorState t, long now) { bool current = Self.Alive && Self.Life == f.SourceLife; bool lost = Self.Damage(t, f.Raw, now, basic: true, lifesteal: f.Path.Template == 371131 && current ? D(".25") : 0, attackKey: f.AttackKey); if (lost && current && f.Path.Template == 371131) Self.Buff(371132, now); }
    public override void Event(SourceKitEvent value, long now)
    {
        if (value is Expire ex) { Arena.RemoveObject(ex.Id); return; }
        if (value is WallPush w) { if (FinishWall(w, now, out var t) && w.HitWall) { Self.Damage(t, w.Power * D("1.45"), now); Self.Buff(371232, now, t); if (Self.Alive && Self.Generation == w.Generation) { Self.RestoreHp(w.Power, now); Empower(now); } } return; }
        if (value is not Tick e) return; var c = e.Cast;
        if (e.Phase == 5) { Arena.RemoveObject(c.Visual, ReferenceEquals(_vanish, c) && Self.Alive); return; }
        if (e.Phase == 0) { if (!ReferenceEquals(_dash, c) || !Self.Alive) return; var begin = Self.PositionAt(c.Prev); var end = Self.PositionAt(now); if (Self.Motion is { } motion && motion.Destination != c.Dest) { c.Dest = motion.Destination; c.Wall = true; } foreach (var t in Enemies(false)) { if (c.Hits.Contains(t.Life) || SourceProjectileRules.ActorContact(begin, end, t.ProjectileView(c.Prev, now), 36) is null) continue; c.Hits.Add(t.Life); Impact(t, c.Power, now); PushWall(t, c.Dest, 1200, 371221, now, c.Power, c.Wall); } if (Self.Motion is not { } m || now >= m.End || now >= c.End) { _dash = null; Self.RemoveBuff(371201, now); } else { c.Prev = now; Queue(Math.Min(now + 20, c.End), e); } return; }
        if (e.Phase == 1) { if (!ReferenceEquals(_ready, c) || !Self.Alive) return; _ready = null; var start = Self.PositionAt(now); Self.StopAt(Self.BlinkDestination(start, c.Dest), now); Self.ForcedUntil = now; c.Dest = Self.Position; c.Hidden = Self.Hidden; c.Immune = Self.Immune; _vanish = c; Self.Hidden = Self.Immune = true; Self.Buff(371401, now); Queue(now + 700, new Expire(Arena.AddObject(Self, 371402, start))); c.Objects.Add(Arena.AddObject(Self, 371404, c.Dest)); Queue(now + 500, new Tick(c, 0, 2)); Self.SyncSpeed(now); return; }
        if (!ReferenceEquals(_vanish, c) || !Self.Alive) return;
        if (e.Phase == 2) { EndVanish(now); foreach (var t in Enemies().Where(t => SourceBattleMap.Distance(c.Dest, t.PositionAt(now)) <= 144)) { Self.Buff(371405, now, t); Impact(t, c.Power * D("1.27"), now); } return; }
        if (e.Phase == 3) { var targets = Enemies().Where(t => SourceBattleMap.Distance(c.Start, t.PositionAt(now)) <= 216).ToArray(); foreach (var t in targets) { Impact(t, c.Power * D(".4") / targets.Length, now); foreach (int b in new[] { 371312, 371313, 371314 }) Self.Buff(b, now, t); } if (e.Index < 14) Queue(now + 100, e with { Index = e.Index + 1 }); if (e.Index == 14) Skill(371321, c.Start, c.Dest, 1); return; }
        EndVanish(now); var victims = Enemies().Where(t => SourceMeleeRules.InStrip(t.PositionAt(now), c.Start, c.Dest, 224, 300)).ToArray(); Skill(371321, c.Start, c.Dest); foreach (var t in victims) { var missing = t.MaxHp - t.Hp; Impact(t, c.Power * D("1.75") / victims.Length, now); Impact(t, missing * D(".2") / victims.Length, now, "true"); Self.Buff(371305, now, t); Self.Buff(371307, now, t); }
        Queue(now + 100, new Expire(Arena.AddObject(Self, 371308, c.Start)));
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot is 0 or 1 && start == dest || slot == 10 && (!Arena.Map.Inside(dest) || SourceBattleMap.Distance(start, dest) > 360)) return; var power = Self.Stat("iAttack", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 6000, 2 => 25000, _ => 8000 }, slot);
        if (slot == 0) { bool enhanced = Self.HasBuff(371121, now); string key = $"{Self.Id}:kirito:{Arena.NewId(2)}"; var basic = Arena.Shoot(Self, 371100, start, dest, power, "physical", basic: true); if (basic is not null) basic.AttackKey = key; if (enhanced) { double angle = Math.Atan2(dest.Y - start.Y, dest.X - start.X); foreach (int degrees in new[] { -144, -72, 72, 144 }) { double a = angle + degrees * Math.PI / 180; var end = new MapPoint(Math.Round(start.X + 480 * Math.Cos(a), MidpointRounding.ToEven), Math.Round(start.Y + 480 * Math.Sin(a), MidpointRounding.ToEven)); var f = Arena.Shoot(Self, 371131, start, end, power * D(".75"), "physical", basic: true); if (f is not null) f.AttackKey = key; } Self.RemoveBuff(371121, now); } Cooldown(slot, now); return; }
        var body = Stop(now, start); var c = new CastState(slot, skill, start, dest, power);
        if (slot == 1) { dest = SourceMeleeRules.Aimed(start, dest, 336, true); var wall = Arena.Map.WallContact(body, dest, 36); if (wall.HasValue) dest = SourceGeometry.PointAt(body, dest, Math.Max(0, wall.Value - .0001)); var requested = dest; Move(Self, body, dest, 1200, now, 3); c.Prev = now; c.End = Self.ForcedUntil; c.Dest = Self.Motion!.Value.Destination; c.Wall = wall.HasValue || SourceBattleMap.Distance(requested, c.Dest) > .1; _dash = c; Self.Buff(371201, now, duration: (int)(c.End - now)); Queue(now + Math.Min(20, c.End - now), new Tick(c, 0, 0)); }
        else if (slot == 2) { c.Dest = dest != start && dest != new MapPoint(0, 0) ? dest : new(start.X + 224, start.Y); c.Hidden = Self.Hidden; c.Immune = Self.Immune; _vanish = c; Self.Hidden = Self.Immune = true; Self.Buff(371306, now); Self.Buff(371302, now, duration: 1500); c.Objects.Add(Arena.AddObject(Self, 371301, start)); Queue(now, new Tick(c, 0, 3)); Queue(now + 1500, new Tick(c, 0, 4)); Self.SyncSpeed(now); }
        else { _ready = c; c.Visual = Arena.AddObject(Self, 371411, dest); Queue(now + 450, new Tick(c, 0, 5)); Queue(now + 50, new Tick(c, 0, 1)); Skill(skill, start, dest, 1); Self.SyncSpeed(now); }
        Cooldown(slot, now);
    }
}
