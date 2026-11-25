namespace BangBang.Domain;

/// <summary>edwina_actions.py: paid mobile aura, protected sword windup and owner-death-surviving field.</summary>
public sealed class EdwinaSourceKit(SourceActorState self) : SourceBatchKit(self)
{
    public override bool BorrowChainPending => _ready is not null;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 341100, [1] = 341201, [2] = 341301, [10] = 341401 };
    private sealed record class Channel(int generation) : SourceKitEvent { public int Generation = generation; public Dictionary<ActorLife, (int Count, long End)> Slows = []; }
    private sealed record Aura(Channel Cast, int Index) : SourceKitEvent;
    private sealed record Idle(int Generation) : SourceKitEvent;
    private sealed record Guard(int Generation, int Version) : SourceKitEvent;
    private sealed record Sword(MapPoint Start, MapPoint Destination, SourceDecimal Power, int Generation) : SourceKitEvent;
    private sealed record Field(Sword Cast, uint Id, long End, int Index) : SourceKitEvent;
    private Channel? _channel; private Sword? _ready; private long _combatEnd;
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 1;
    public override bool CastLocked => _ready is not null;
    internal bool BotChanneling => _channel is not null;
    public override bool WalkingLocked => CastLocked;
    public override bool CcImmune(bool slow) => CastLocked;
    public override bool RejectBuff(SourceActorState caster, int template) => CastLocked && caster.Camp != Self.Camp;
    public override SkillStatus Status(int slot, long now) => new(slot == 1 && _channel is not null ? 341221 : Slots[slot], slot, -1, Self.Cooldowns[slot], 0);
    public override void Spawn(long now) { Self.Mp = (int)Self.BaseStat("iMp").TruncateInt64(); _combatEnd = 0; Queue(now + 1000, new Idle(Self.Generation)); Buffs(now, 341101, 341102, 341103, 341104); Cooldown(1, now, true); }
    public override void Combat(ActorLife origin, long now) { if (Self.Alive) _combatEnd = now + 5000; }
    public override bool BlockHit(string key, SourceDecimal amount, long now) { if (amount > 0) Combat(Self.Life, now); return false; }
    private void EndChannel(long now) { if (_channel is null) return; _channel = null; Self.Cooldowns[1] = now + Self.SkillCooldown(1000, 1); Remove(now, 341201, 341202, 341203, 341204); Cooldown(1, now, true); Cooldown(1, now); Self.SyncSpeed(now); }
    public override void Interrupt(long now) { if (Self.Alive) return; _ready = null; Self.Immune = false; EndChannel(now); Self.SyncSpeed(now); }
    public override void Hit(SourceFlight f, SourceActorState target, long now) { base.Hit(f, target, now); if (Self.Alive && Self.Life == f.SourceLife) Resource(5, now); }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Idle idle:
                if (!Self.Alive || Self.Generation != idle.Generation) return; Queue(now + 1000, idle); bool active = _channel is null && _ready is null && !Self.HasBuff(341401, now) && now >= _combatEnd;
                foreach (int b in new[] { 341111, 341112 }) { if (active && !Self.HasBuff(b, now)) Self.Buff(b, now); if (!active) Self.RemoveBuff(b, now); }
                if (active) { Self.RestoreHp(Self.MaxHp * D(".03"), now); Resource(5, now); }
                break;
            case Aura a:
                if (!ReferenceEquals(_channel, a.Cast) || !Self.Alive) return; if (Self.Mp < 10) { EndChannel(now); return; }
                Resource(-10, now);
                if (a.Index % 2 == 0) foreach (var t in Enemies().Where(t => SourceBattleMap.Distance(Self.PositionAt(now), t.PositionAt(now)) <= 144)) { Self.Damage(t, Self.Stat("iEgAtk", now) * D("1.52"), now, "energy", lifesteal: D(".3")); var last = a.Cast.Slows.GetValueOrDefault(t.Life); int count = last.End >= now ? last.Count : 0; Self.Buff(341212, now, t, duration: 1000, stacks: Math.Min(2, count + 1)); if (t.HasBuff(341212, now)) a.Cast.Slows[t.Life] = (Math.Min(2, count + 1), now + 1000); }
                Queue(now + 500, new Aura(a.Cast, a.Index + 1)); break;
            case Guard g:
                if (Self.Alive && Self.Generation == g.Generation && Self.Buffs.Version(341401) == g.Version) { Self.RestoreHp(Self.MaxHp * D(".03"), now); Resource(10, now); }
                break;
            case Sword s:
                if (!ReferenceEquals(_ready, s) || !Self.Alive) return; _ready = null; Self.Immune = false; Self.RemoveBuff(341321, now); Skill(341301, s.Start, s.Destination); foreach (var t in Enemies().Where(t => SourceMeleeRules.InStrip(t.PositionAt(now), s.Start, s.Destination, 600, 150))) Self.Damage(t, s.Power * D("2.23"), now, "energy"); uint id = Arena.AddObject(Self, 341302, s.Start); for (int i = 1; i <= 12; i++) Queue(now + i * 500, new Field(s, id, now + 6000, i)); Self.SyncSpeed(now); break;
            case Field f:
                foreach (var t in Enemies().Where(t => SourceMeleeRules.InStrip(t.PositionAt(now), f.Cast.Start, f.Cast.Destination, 600, 150))) { Self.Damage(t, f.Cast.Power * D(".82"), now, "energy", periodic: true); Self.Buff(341311, now, t, duration: 550); Self.Buff(341312, now, t, duration: 550); }
                if (Self.Alive && Self.Generation == f.Cast.Generation && SourceMeleeRules.InStrip(Self.PositionAt(now), f.Cast.Start, f.Cast.Destination, 600, 150)) { Self.Buff(341313, now, duration: (int)Math.Min(550, Math.Max(1, f.End - now))); if (f.Index % 2 == 0) { Self.RestoreHp(Self.MaxHp * D(".03"), now); Resource(15, now); } }
                if (f.Index == 12) Arena.RemoveObject(f.Id); break;
        }
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || !Self.Alive || CastLocked || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot != 10 && Self.Blocked("attack", now)) return;
        if (slot == 1 && _channel is not null) { EndChannel(now); return; }
        if (slot is 0 or 2 or 10 && (start == dest || !Arena.Map.Inside(dest))) return;
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + (slot switch { 0 => Self.FireInterval(now), 1 => 1000, 2 => Self.SkillCooldown(25000, 2), _ => Self.SkillCooldown(10000, 10) }); if (slot == 1 && Self.Mp < 10) { Self.Cooldowns[1] = now; return; }
        Cooldown(slot, now);
        if (slot == 0) { Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true); return; }
        if (slot == 1) { _channel = new(Self.Generation); Buffs(now, 341201, 341202, 341203, 341204); Queue(now + 500, new Aura(_channel, 1)); Cooldown(1, now, true); return; }
        if (slot == 10) { var body = Stop(now, start); Move(Self, body, SourceMeleeRules.Aimed(start, dest, 336, true), 600, now, 3); int version = Self.Buffs.Version(341401) + 1; for (int i = 500; i <= 2500; i += 500) Queue(now + i, new Guard(Self.Generation, version)); Buffs(now, 341401, 341402, 341403, 341404); return; }
        var origin = Stop(now, start); _ready = new(start, SourceMeleeRules.Aimed(start, dest, 600, true), power, Self.Generation); Self.Immune = true; Queue(now + 500, _ready); Self.Buff(341321, now, duration: 500); Skill(skill, start, _ready.Destination, 1); Self.StopAt(origin, now); Self.SyncSpeed(now);
    }
}
