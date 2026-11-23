namespace BangBang.Domain;

/// <summary>kaneki_actions.py: health costs, per-logical-hit cap and finite healing windows.</summary>
public sealed class KanekiSourceKit(SourceActorState a) : SourceBatchKit(a)
{
    public override bool BorrowChainPending=>false;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 350100, [1] = 350201, [2] = 350301, [10] = 350401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 10 };
    private sealed record Regen(int Generation, int Version, int Index) : SourceKitEvent;
    private int _count = 2; private long _next, _passive; private readonly Dictionary<string, SourceDecimal> _caps = [];
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(10,_count,_next)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==10){_count=s.Count;_next=s.NextCharge;}}}
public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 10 ? _count : -1, Self.Cooldowns[slot], slot == 10 ? _next : 0);
    public override void Spawn(long now) { _caps.Clear(); _passive = 0; Self.Buff(350101, now); }
    public override SourceDecimal LimitHit(string key, SourceDecimal amount, long now) { if (!Self.HasBuff(350302, now)) return amount; var remaining = _caps.GetValueOrDefault(key, (Self.MaxHp * D(".05")).Quantize()); var allowed = SourceDecimal.Min(amount, remaining); _caps[key] = remaining - allowed; return allowed; }
    private void Proc(long now, ActorLife life) { if(Self.BorrowExecution is not null)return; if (Self.Alive && Self.Life == life && now >= _passive) { _passive = now + 100; Buffs(now, 350111, 350112); } }
    public override void Update(long now) { while (_next != 0 && _next <= now) { _count = Math.Min(2, _count + 1); _next = _count < 2 ? _next + Self.SkillCooldown(10000) : 0; Cooldown(10, now); } var live = Arena.LiveAttackKeys; foreach (var key in _caps.Keys.Where(k => !live.Contains(k)).ToArray()) _caps.Remove(key); }
    public override void Hit(SourceFlight f, SourceActorState t, long now) { if (f.Path.Template != 350211) { base.Hit(f, t, now); return; } if (!Self.Alive || Self.Life != f.SourceLife) return; var raw = f.Power * D("1.47") + (Self.MaxHp - Self.Hp) * D(".1"); if (Self.Damage(t, raw, now)) Proc(now, f.SourceLife); Self.RestoreHp(Self.MaxHp * D(".1"), now); Self.Cooldowns[1] = now + Self.SkillCooldown(1500, 1); Cooldown(1, now); Self.Buff(350215, now, t); }
    public override bool FlightStep(SourceFlight f, long now) { if (f.Path.Template == 350211 && (!Self.Alive || Self.Life != f.SourceLife)) { Arena.EndFlight(f.Id, false); return true; } return false; }
    public override void Event(SourceKitEvent value, long now) { if (value is Regen e && Self.Alive && Self.Generation == e.Generation && Self.Buffs.Version(350301) == e.Version) { Self.RestoreHp((Self.MaxHp - Self.Hp) * D(".05"), now); if (e.Index < 10) Queue(now + 500, e with { Index = e.Index + 1 }); } }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { if (!Slots.TryGetValue(slot, out int skill) || !Self.Alive || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot != 2 && Self.Blocked("attack", now) || slot == 10 && _count == 0 || slot is 0 or 1 or 10 && start == dest) return; var power = Self.Stat("iAttack", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 6000, 2 => 20000, _ => 5000 }, slot); if (slot == 0) { Arena.Shoot(Self, skill, start, dest, power, "physical", basic: true); Cooldown(0, now); return; } Skill(skill, start, dest); if (slot is 1 or 10) Self.CommitFormHealth(SourceDecimal.Min(Self.Hp, SourceDecimal.Max(1, Self.Hp * D(slot == 1 ? ".85" : ".8"))), now); if (slot == 1) Arena.Shoot(Self, 350211, start, dest, 0, "physical", power: power, throughWalls: true); else if (slot == 10) { _count--; if (_next == 0) _next = now + Self.SkillCooldown(10000); var raw = power * D("1.64") + (Self.MaxHp - Self.Hp) * D(".1"); foreach (var t in Enemies().Where(t => SourceMeleeRules.InCone(t.PositionAt(now), start, dest, 408, 60))) { if (Self.Damage(t, raw, now)) Proc(now, Self.Life); Self.RestoreHp(Self.MaxHp * D(".1"), now); Self.Buff(350405, now, t); } } else { _caps.Clear(); Buffs(now, 350301, 350302, 350303); Queue(now + 500, new Regen(Self.Generation, Self.Buffs.Version(350301), 1)); } Cooldown(slot, now); }
}
