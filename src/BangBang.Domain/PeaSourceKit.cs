namespace BangBang.Domain;

/// <summary>pea_actions.py: resource/charges, stationary photosynthesis, private armed traps and carried bombs.</summary>
public sealed class PeaSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override bool BorrowChainPending=>false;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 307100, [1] = 307201, [2] = 307301, [10] = 307401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 1 };
    private static readonly int[] GatlingBuffs = [307301, 307302, 307303, 307304, 307305, 307306];
    private static readonly int[] PhotoBuffs = [307131, 307132, 307133];
    private sealed record Regen(int Generation) : SourceKitEvent;
    private sealed record Photo(int Generation, int Epoch, bool Begin = false) : SourceKitEvent;
    private sealed record Arm(uint Token) : SourceKitEvent;
    private sealed record CheckTrap(uint Token) : SourceKitEvent;
    private sealed record Detonate(uint Token) : SourceKitEvent;
    private sealed class Trap(uint id, MapPoint position, SourceDecimal power)
    {
        public uint Id { get; set; } = id;
        public MapPoint Position { get; } = position;
        public SourceDecimal Power { get; } = power;
        public long Previous { get; set; }
        public long End { get; set; }
    }
    private sealed record Bomb(ActorLife Carrier, SourceDecimal Power, int BuffId);
    private readonly Dictionary<uint, Trap> _traps = [];
    private readonly Dictionary<uint, Bomb> _bombs = [];
    private int _eCount = 2, _photoEpoch;
    private long _eNextCharge;
    private bool _gatling, _photosynthesis;
    internal bool BotGatling => _gatling;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(1,_eCount,_eNextCharge)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==1){_eCount=s.Count;_eNextCharge=s.NextCharge;}}}
public override SkillStatus Status(int slot, long now) => new(_gatling && slot is 0 or 2 ? slot == 0 ? 307321 : 307311 : Slots[slot], slot,
        slot == 1 ? _eCount : -1, _gatling && slot == 2 ? 0 : Self.Cooldowns[slot], slot == 1 ? _eNextCharge : 0);
    private void FireRate(long now) => Arena.Emit(new AttributeFact(Self.Info.AccountId, 4, Self.FireInterval(now)));
    public override void Resource(int delta, long now)
    { if(Self.TryBorrowResource(delta,now))return;
        if (Self.Stasis) return;
        int old = Self.Mp; Self.Mp = Math.Clamp(Self.Mp + delta, 0, checked((int)Self.BaseStat("iMp").TruncateInt64()));
        if (old != Self.Mp) Arena.Emit(new MpFact(Self.Id, Self.Mp));
        if (_gatling && Self.Mp == 0) EndGatling(now);
    }
    public override void ClearHiddenTraps(MapPoint center, double radius)
    { foreach (var pair in _traps.Where(p => p.Value.End != 0 && SourceBattleMap.Distance(center,p.Value.Position)<=radius).ToArray()) { _traps.Remove(pair.Key); Arena.RemoveObject(pair.Value.Id); } }
    private void Activity(long now)
    { if(Self.BorrowExecution is not null)return;
        _photoEpoch++; _photosynthesis = false; Self.Hidden = false;
        foreach (int t in PhotoBuffs) Self.RemoveBuff(t, now);
        Arena.Schedule(Math.Max(now, Self.Motion?.End ?? now) + 2500, new KitTickEvent(Self.Id, new Photo(Self.Generation, _photoEpoch, true)));
    }
    public override void Moved(long now) => Activity(now);
    public override void Spawn(long now)
    {
        Self.Mp = checked((int)Self.BaseStat("iMp").TruncateInt64()); _gatling = false; Activity(now);
        Arena.Schedule(now + StatInt("iMpRecInterv"), new KitTickEvent(Self.Id, new Regen(Self.Generation)));
        FireRate(now); Arena.Emit(new MpFact(Self.Id, Self.Mp));
    }
    private int StatInt(string key) => int.Parse(Arena.Data.TankStats(Self.Info.TankId, Self.Info.TankLevel, Self.Info.Strengthen)[key], System.Globalization.CultureInfo.InvariantCulture);
    private void EndGatling(long now)
    {
        _gatling = false; foreach (int t in GatlingBuffs) Self.RemoveBuff(t, now);
        foreach (int slot in new[] { 0, 2 }) { Cooldown(slot, now, true); Cooldown(slot, now); }
        FireRate(now);
    }
    public override void Interrupt(long now)
    {
        if (_photosynthesis) Activity(now);
        if (Self.Alive) return;
        if (_gatling) EndGatling(now);
        foreach (var trap in _traps.Values) Arena.RemoveObject(trap.Id);
        _traps.Clear();
        foreach (var bomb in _bombs.Values)
        {
            var target = Arena.Actor(bomb.Carrier.ObjectId)!;
            if (target.Buffs.GetRaw(307401)?.Instance == bomb.BuffId) target.RemoveBuff(307401, now);
        }
        _bombs.Clear();
    }
    public override void Died(long now) { _gatling = _photosynthesis = false; _photoEpoch++; Self.Hidden = false; }
    public override void TargetDied(SourceActorState target, long now)
    { foreach (uint key in _bombs.Where(b => b.Value.Carrier.ObjectId == target.Id).Select(b => b.Key).ToArray()) _bombs.Remove(key); }
    public override void Update(long now)
    {
        Self.Hidden = _photosynthesis && !Arena.Controls.Types(Self.ControlState(), now).Contains(32);
        if (_eNextCharge == 0 || now < _eNextCharge) return;
        while (_eCount < 2 && now >= _eNextCharge) { _eCount++; _eNextCharge += Self.SkillCooldown(8000); }
        if (_eCount == 2) _eNextCharge = 0; Cooldown(1, now);
    }
    public override SourceDecimal OutgoingRaw(SourceActorState target, SourceDecimal raw, bool basic, string school, long now) =>
        basic && target.Buffs.Get(307121, now) is { } mark && mark.Caster == Self.Id ? raw * (1 + D(".05") * mark.Stacks) : raw;
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    {
        Self.Damage(target, flight.Raw, now, school: flight.School, basic: flight.Basic, attackKey: flight.AttackKey, sourceLife: flight.SourceLife, attackerAttack: flight.AttackerAttack);
        if (!Self.Alive || Self.Generation != flight.SourceLife.Generation) return;
        Resource(5, now); foreach (int t in new[] { 307121, 307122 }) Self.Buff(t, now, target);
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Regen regen:
                if (!Self.Alive || Self.Generation != regen.Generation) return;
                Arena.Schedule(now + StatInt("iMpRecInterv"), new KitTickEvent(Self.Id, regen)); Resource(StatInt("iMpRecover"), now); break;
            case Photo photo:
                if (!Self.Alive || Self.Generation != photo.Generation || _photoEpoch != photo.Epoch) return;
                if (Self.Motion is { } motion && motion.End > now) { Activity(now); return; }
                if (photo.Begin) { _photosynthesis = true; Self.Hidden = true; foreach (int t in PhotoBuffs) Self.Buff(t, now); }
                else { Self.RestoreHp(Self.MaxHp * D(".025"), now); Resource(5, now); }
                Arena.Schedule(now + 500, new KitTickEvent(Self.Id, photo with { Begin = false })); break;
            case Arm arm:
                if (!_traps.TryGetValue(arm.Token, out var planted)) return;
                Arena.RemoveObject(planted.Id); planted.Id = Arena.AddObject(Self, 307211, planted.Position, alliesOnly: true);
                planted.Previous = now; planted.End = now + 45000; Arena.Schedule(now, new KitTickEvent(Self.Id, new CheckTrap(arm.Token))); break;
            case CheckTrap tick:
                if (!_traps.TryGetValue(tick.Token, out var trap)) return;
                if (now >= trap.End) { _traps.Remove(tick.Token); Arena.RemoveObject(trap.Id); return; }
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp).ToArray())
                {
                    if (SourceProjectileRules.ActorContact(trap.Position, trap.Position, target.ProjectileView(trap.Previous,now), 72) is null) continue;
                    _traps.Remove(tick.Token); Arena.RemoveObject(trap.Id, destroyed: true);
                    bool lost = Self.Damage(target, trap.Power * D("1.57"), now, school: "energy", lifesteal: D(".5"));
                    if (lost) Resource(25, now); Self.Buff(307231, now, target, duration: 1500); Self.Buff(307232, now, target); return;
                }
                trap.Previous = now; Arena.Schedule(Math.Min(now + 20, trap.End), new KitTickEvent(Self.Id, tick)); break;
            case Detonate detonate:
                if (!_bombs.Remove(detonate.Token, out var bomb)) return;
                var carrier = Arena.Actor(bomb.Carrier.ObjectId)!;
                if (!Self.Alive || !carrier.Alive || carrier.Life != bomb.Carrier) return;
                var center = carrier.PositionAt(now); Self.Buff(307403, now, carrier);
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(center, a.PositionAt(now)) <= 144).ToArray())
                    if (Self.Damage(target, bomb.Power * D("2.78"), now, school: "energy", lifesteal: D(".5"))) Resource(25, now);
                break;
        }
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now)) return;
        if (slot == 2 && _gatling) { EndGatling(now); return; }
        if (Self.Cooldowns[slot] > now || slot == 1 && _eCount == 0) return;
        if (slot is 0 or 1 && !Arena.Map.Inside(dest) || slot == 0 && (start == dest || _gatling && Self.Mp < 10) || slot == 1 && SourceBattleMap.Distance(start, dest) > 360) return;
        var target = Arena.Actor(targetId);
        if (slot == 10 && (target is null || !target.Alive || target.Camp != Self.Camp && (target.Untargetable || !Arena.TeamVisible(Self, target, now)) || SourceBattleMap.Distance(start, target.PositionAt(now)) > 480)) return;
        if (slot == 2 && Self.Mp < 10) return;
        Activity(now); var power = Self.Stat("iEgAtk", now);
        if (slot == 0)
        {
            bool gatling = _gatling; Self.Cooldowns[0] = now + Self.FireInterval(now);
            Arena.Shoot(Self, gatling ? 307321 : 307100, start, dest, power * D("1.5"), "energy", basic: true, speedMultiplier: gatling ? 1 : 1.5, throughWalls: gatling);
            if (gatling) Resource(-10, now);
        }
        else if (slot == 1)
        {
            Self.Cooldowns[1] = now + Self.SkillCooldown(1000, 1); _eCount--; if (_eNextCharge == 0) _eNextCharge = now + Self.SkillCooldown(8000);
            uint id = Arena.AddObject(Self, 307201, dest); _traps.Add(id, new(id, dest, power)); Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Arm(id)));
            Arena.Emit(new SkillFact(Self.Id, skill, start, dest));
        }
        else if (slot == 2)
        {
            Self.Cooldowns[2] = now + Self.SkillCooldown(20000, 2); _gatling = true;
            foreach (int t in GatlingBuffs) Self.Buff(t, now);
            foreach (int changed in new[] { 0, 2 }) { Cooldown(changed, now, true); Cooldown(changed, now); } FireRate(now);
        }
        else
        {
            Self.Cooldowns[10] = now + Self.SkillCooldown(10000, 10); Self.Buff(307401, now, target);
            if (target!.Buffs.Get(307401, now) is { } buff)
            { uint token = (uint)buff.Instance; _bombs[token] = new(target.Life, power, buff.Instance); Arena.Schedule(now + 2000, new KitTickEvent(Self.Id, new Detonate(token))); }
        }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
