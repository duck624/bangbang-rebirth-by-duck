namespace BangBang.Domain;

/// <summary>minion_actions.py: captured persistent turrets, owner-life pickups and two E reserves.</summary>
public sealed class MinionSourceKit(SourceActorState self) : SourceBatchKit(self)
{
    internal override void ShareBorrowState(SourceBattleKit previous){_marks=((MinionSourceKit)previous)._marks;}
 public override bool BorrowChainPending=>_ready is not null;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 335100, [1] = 335201, [2] = 335301, [10] = 335401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 1 };
    private sealed record Energy(int Generation) : SourceKitEvent;
    private sealed record Laser(MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed record Component(uint Id, MapPoint Position, int Generation, long End) : SourceKitEvent;
    private sealed record ShieldDecay(int Generation, int Version, SourceDecimal Amount) : SourceKitEvent;
    private sealed record class Device(uint Prepare, uint Visual, MapPoint Position, SourceDecimal Power, int Generation) : SourceKitEvent { public uint Id; public long End; }
    private readonly Dictionary<uint, Component> _components = []; private Dictionary<(int Generation, ActorLife Target), (int Stacks, long End)> _marks = [];
    private Laser? _ready; private int _count = 2; private long _next;
    internal bool BotReady => _ready is not null;
    internal int BotECount => _count;
    internal IReadOnlyList<(MapPoint Position, int Generation, long End)> BotComponents => _components.Values.Select(c => (c.Position, c.Generation, c.End)).ToArray();
    public override bool CastLocked => _ready is not null;
    public override bool WalkingLocked => CastLocked;
    public override bool AcceptsOutsideAim(int slot, long now) => slot is 0 or 10;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(1,_count,_next)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==1){_count=s.Count;_next=s.NextCharge;}}}
public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 1 ? _count : -1, Self.Cooldowns[slot], slot == 1 ? _next : 0);
    public override void Resource(int delta, long now) { if(Self.TryBorrowResource(delta,now))return; if (Self.Stasis) return; int old = Self.Mp; Self.Mp = Math.Clamp(Self.Mp + delta, 0, 100); if (old != Self.Mp) Arena.Emit(new MpFact(Self.Id, Self.Mp)); }
    public override void Spawn(long now) { Self.Mp = 100; _ready = null; Queue(now + 1000, new Energy(Self.Generation)); Arena.Emit(new MpFact(Self.Id, 100)); Cooldown(1, now); }
    public override SourceDecimal OutgoingRaw(SourceActorState t, SourceDecimal raw, bool basic, string school, long now) => basic && t.HasBuff(335311, now) && t.Buffs.LastCaster(335311) == Self.Id ? raw * D("1.25") : raw;
    public override void Interrupt(long now) { if (_ready is null) return; _ready = null; Self.Cooldowns[10] = now + Self.SkillCooldown(3000, 10); Arena.Emit(new InterruptFact(Self.Id, 335401)); Cooldown(10, now); Self.SyncSpeed(now); }
    public override void Update(long now) { foreach (var k in _marks.Where(x => x.Value.End <= now).Select(x => x.Key).ToArray()) _marks.Remove(k); if (_ready is not null && (Arena.Controls.Blocked(Self.ControlState(), "attack", now) || Self.Sealed(10, now))) Interrupt(now); while (_next != 0 && _next <= now) { _count = Math.Min(2, _count + 1); _next = _count < 2 ? _next + Self.SkillCooldown(6000) : 0; Cooldown(1, now); } }
    internal void Drop(MapPoint pos, int generation, long now) { if(Self.BorrowExecution is not null)return; uint id = Arena.AddObject(Self, 335101, pos); var item = new Component(id, pos, generation, now + 5000); _components[id] = item; Queue(now + 100, item); }
    internal SourceDecimal TurretRaw(int generation, SourceActorState t, SourceDecimal raw, long now) { var mark = _marks.GetValueOrDefault((generation, t.Life)); int stacks = mark.End > now ? mark.Stacks : 0; raw *= 1 + D(".025") * stacks; if (t.HasBuff(335312, now) && t.Buffs.LastCaster(335312) == Self.Id) raw *= D("1.25"); return raw; }
    internal void TurretMark(SourceActorState turret, int generation, SourceActorState t, long now) { if (!t.Alive) return; var key = (generation, t.Life); var old = _marks.GetValueOrDefault(key); int count = Math.Min(40, (old.End > now ? old.Stacks : 0) + 1); _marks[key] = (count, now + 1500); turret.Buff(335212, now, t, stacks: count); }
    private void DeviceArea(Device c, long now) { foreach (var t in Enemies()) { double distance = SourceBattleMap.Distance(c.Position, t.PositionAt(now)); if (distance <= 240) { Self.Buff(335311, now, t); Self.Buff(335312, now, t); } if (distance >= 240 && distance <= 264) { Self.Buff(335313, now, t); Self.Buff(335314, now, t); } } if (Self.Alive && Self.Generation == c.Generation && SourceBattleMap.Distance(c.Position, Self.PositionAt(now)) <= 264) Self.Buff(335315, now); }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Energy en: if (Self.Alive && Self.Generation == en.Generation) { Queue(now + 1000, en); Resource(5, now); } break;
            case Laser c: if (!ReferenceEquals(_ready, c) || !Self.Alive) return; if (Arena.Controls.Blocked(Self.ControlState(), "attack", now) || Self.Sealed(10, now)) { Interrupt(now); return; } _ready = null; var start = Self.PositionAt(now); Skill(335401, start, c.Destination); Self.SyncSpeed(now); foreach (var t in Enemies().Where(t => SourceMeleeRules.InStrip(t.PositionAt(now), start, c.Destination, 600, 96))) { Self.Damage(t, c.Power * D("1.99"), now); Self.Buff(335402, now, t); } break;
            case Component c: if (!_components.TryGetValue(c.Id, out var item) || !ReferenceEquals(c, item)) return; if (now >= c.End) { _components.Remove(c.Id); Arena.RemoveObject(c.Id); return; } if (Self.Alive && Self.Generation == c.Generation && SourceBattleMap.Distance(Self.PositionAt(now), c.Position) <= 72) { _components.Remove(c.Id); Arena.RemoveObject(c.Id); Resource(10, now); foreach (int s in new[] { 2, 10 }) { Self.Cooldowns[s] = Math.Max(now, Self.Cooldowns[s] - 4000); Cooldown(s, now); } if (_next != 0) _next = Math.Max(now, _next - 4000); Update(now); Cooldown(1, now); var power = Self.Stat("iAttack", now); Self.AddShield(335103, power, now); if (Self.HasBuff(335103, now)) { int v = Self.Buffs.Version(335103); for (int i = 1; i <= 4; i++) Queue(now + i * 1000, new ShieldDecay(Self.Generation, v, power * D(".1"))); } return; } Queue(Math.Min(now + 100, c.End), c); break;
            case ShieldDecay sd: if (Self.Alive && Self.Generation == sd.Generation && Self.Buffs.Version(335103) == sd.Version) Self.ConvertShield(335103, sd.Amount, now, true); break;
            case Device d: if (d.Id == 0) { Arena.RemoveObject(d.Prepare); foreach (var t in Enemies().Where(t => SourceBattleMap.Distance(d.Position, t.PositionAt(now)) <= 240)) Self.Damage(t, d.Power * D("3.98"), now); d.Id = Arena.AddSourceObject(Self, 20007, d.Position, 5, 1, 335321); d.End = now + 3000; DeviceArea(d, now); Queue(now + 100, d); } else if (now >= d.End) { Arena.RemoveObject(d.Id, true); Arena.RemoveObject(d.Visual); Drop(d.Position, d.Generation, now); } else { DeviceArea(d, now); Queue(now + 100, d); } break;
        }
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot is 0 or 10 && start == dest || slot is 1 or 2 && (!Arena.Map.Inside(dest) || SourceBattleMap.Distance(start, dest) > (slot == 1 ? 480 : 600))) return;
        if (slot == 1 && (_count < 1 || Self.Mp < 30 || Arena.Map.Clamp(dest) != dest || Arena.Map.WallContact(dest, dest, 36) is not null || SourceGeometry.RectangleContact(dest, dest, Arena.WaterRectangles(now), 36) is not null)) return;
        var power = Self.Stat("iAttack", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 1000, 2 => 25000, _ => 8000 }, slot);
        if (slot == 0) { Arena.Shoot(Self, skill, start, dest, power, "physical", basic: true); Cooldown(0, now); return; }
        if (slot == 10) { Stop(now, start); _ready = new(dest, power); Queue(now + 600, _ready); Skill(skill, start, dest, 1); Cooldown(10, now); Self.SyncSpeed(now); return; }
        Skill(skill, start, dest);
        if (slot == 1) { _count--; if (_next == 0) _next = now + Self.SkillCooldown(6000); Resource(-30, now); Arena.AddMinionTurret(Self, dest, now); } else Queue(now + 1000, new Device(Arena.AddObject(Self, 335301, dest), Arena.AddObject(Self, 335304, dest), dest, power, Self.Generation)); Cooldown(slot, now);
    }
}

public sealed class MinionTurretSourceKit : SourceBatchKit
{
    private readonly ActorLife _owner; private long _attackAt; private bool _dropped;
    public MinionTurretSourceKit(SourceActorState a, ActorLife owner) : base(a) { _owner = owner; a.Cooldowns.Clear(); }
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>();
    private sealed record Tick(int Index) : SourceKitEvent;
    private SourceBorrowSession? BorrowOwner=>(Arena.Actor(_owner.ObjectId)?.Kit as KakashiSourceKit)?.BorrowSession(Self.Info.Summon!.BorrowSerial);
    private MinionSourceKit? Owner => BorrowOwner?.Kit as MinionSourceKit??Arena.Actor(_owner.ObjectId)?.Kit as MinionSourceKit;
    public override void Spawn(long now) { _attackAt = now + 1000; Self.Buff(335221, now); Queue(now + 1000, new Tick(1)); }
    public override void DeathCommitted(long now) { if (_dropped) return; _dropped = true;if(BorrowOwner is not null)return; Owner?.Drop(Self.PositionAt(now), _owner.Generation, now); }
    public override void Hit(SourceFlight f, SourceActorState target, long now) { var owner = Owner; var raw = owner?.TurretRaw(_owner.Generation, target, f.Raw, now) ?? f.Raw; Self.Damage(target, raw, now, basic: true, attackKey: f.AttackKey, attackerAttack: f.AttackerAttack); owner?.TurretMark(Self, _owner.Generation, target, now); }
    public override void TauntAttack(SourceActorState target, long now, MapPoint start, MapPoint dest)
    { start = Self.PositionAt(now); dest = target.PositionAt(now); if (!Self.Alive || !target.Alive || target.Untargetable || Self.Blocked("attack", now) || Self.Sealed(0, now) || now < _attackAt || SourceBattleMap.Distance(start, dest) > 480 || Arena.Map.WallContact(start, dest) is not null || SourceGeometry.RectangleContact(start, dest, Arena.WaterRectangles(now), 0) is not null) return; _attackAt = now + 1000; Arena.Shoot(Self, 335211, start, dest, Self.Stat("iAttack", now) * D(".5"), "physical", basic: true, target: target); }
    public override void Event(SourceKitEvent value, long now) { if (value is not Tick t || !Self.Alive) return; Self.CommitFormHealth(t.Index >= 20 ? 0 : SourceDecimal.Max(0, Self.Hp - Self.MaxHp * D(".05")), now); if (!Self.Alive) return; var start = Self.PositionAt(now); var target = Enemies(false).Where(a => SourceBattleMap.Distance(start, a.PositionAt(now)) <= 480 && (Arena.Observable(Self, a, now) || Arena.TeamVisible(Self, a, now)) && Arena.Map.WallContact(start, a.PositionAt(now)) is null && SourceGeometry.RectangleContact(start, a.PositionAt(now), Arena.WaterRectangles(now), 0) is null).OrderBy(a => SourceBattleMap.Distance(start, a.PositionAt(now))).ThenBy(a => a.Id).FirstOrDefault(); if (target is not null && !Self.Blocked("attack", now) && !Self.Sealed(0, now) && now >= _attackAt) { _attackAt = now + 1000; Arena.Shoot(Self, 335211, start, target.PositionAt(now), Self.Stat("iAttack", now) * D(".5"), "physical", basic: true, target: target); } Queue(now + 1000, t with { Index = t.Index + 1 }); }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now) { }
}
