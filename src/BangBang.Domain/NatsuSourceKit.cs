namespace BangBang.Domain;

/// <summary>Local source Natsu: three stored casts, enhanced native slots and a moving500ms aura.</summary>
public sealed class NatsuSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 365100, [1] = 365201, [2] = 365401, [10] = 365301 };
    private static readonly int[][] Stages = [[365102, 365103], [365104, 365105], [365106, 365107]];
    private static readonly int[] AuraBuffs = [365402, 365403, 365404, 365405, 365406, 365407];
    private sealed record Ready(int Skill, int Generation, MapPoint Destination, SourceDecimal Power, bool Enhanced) : SourceKitEvent;
    private sealed record Dash(int Generation, SourceDecimal Power, bool Enhanced, int Buff) : SourceKitEvent;
    private sealed record Aura(int Generation, SourceDecimal Power);
    private sealed record AuraTick(Aura Cast, int Index) : SourceKitEvent;
    private Ready? _ready; private Dash? _dash; private Aura? _aura; private int _powerStacks;
    internal bool BotReady => _ready is not null;
    internal bool BotDash => _dash is not null;
    internal bool BotAura => _aura is not null;
    public override bool CastLocked => _ready is not null || _dash is not null;
    public override bool WalkingLocked => CastLocked;
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 2;
    private int Skill(int slot, long now) => slot is 1 or 10 && Self.HasBuff(slot == 1 ? 365405 : 365406, now) ? slot == 1 ? 365501 : 365601 : Slots[slot];
    public override SkillStatus Status(int slot, long now) => new(Skill(slot, now), slot, -1, Self.Cooldowns[slot], 0);
    private void Slot(int slot, long now) { Cooldown(slot, now, true); Cooldown(slot, now); }
    public override void Spawn(long now) { Self.Buff(365101, now); Slot(1, now); Slot(10, now); }
    public override void Died(long now) { _powerStacks = 0; _aura = null; }
    public override void BuffRemovedState(int template, bool existed, long now) { if (existed && template is 365405 or 365406) Slot(template == 365405 ? 1 : 10, now); }
    private void Passive(int slot, long now)
    { if(Self.BorrowExecution is not null)return;
        foreach (int buff in Stages.SelectMany(s => s)) if (Self.Buffs.GetRaw(buff) is not null) Self.RemoveBuff(buff, now);
        if (_powerStacks == 3)
        { _powerStacks = 0; Self.RemoveBuff(365108, now); Self.Cooldowns[slot] = Math.Max(now, Self.Cooldowns[slot] - 6000); Self.Buff(365109, now); Self.Buff(365110, now); }
        else { _powerStacks++; foreach (int buff in Stages[_powerStacks - 1]) Self.Buff(buff, now); if (_powerStacks == 3) Self.Buff(365108, now); }
    }
    public override void Interrupt(long now)
    {
        if (_ready is { } ready) { Arena.Emit(new InterruptFact(Self.Id, ready.Skill)); _ready = null; }
        if (_dash is { } dash) { _dash = null; Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = now; Self.RemoveBuff(dash.Buff, now); }
        Self.SyncSpeed(now);
    }
    private SourceActorState[] Enemies(MapPoint center, int radius, long now) => Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && SourceBattleMap.Distance(center, a.PositionAt(now)) <= radius).ToArray();
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Ready ready:
                if (!ReferenceEquals(_ready, ready) || !Self.Alive || Self.Generation != ready.Generation) return;
                _ready = null; var center = Self.PositionAt(now); Self.SyncSpeed(now); Arena.Emit(new SkillFact(Self.Id, ready.Skill, center, ready.Destination));
                double length = SourceBattleMap.Distance(center, ready.Destination); if (length == 0) return;
                var direction = new MapPoint((ready.Destination.X - center.X) / length, (ready.Destination.Y - center.Y) / length);
                foreach (var target in Enemies(center, (ready.Enhanced ? 528 : 480) + 36, now))
                {
                    var pos = target.PositionAt(now); double dx = pos.X - center.X, dy = pos.Y - center.Y, distance = SourceBattleMap.Distance(center, pos), along = dx * direction.X + dy * direction.Y, across = Math.Abs(dx * direction.Y - dy * direction.X);
                    bool contact = ready.Enhanced ? distance <= 528 && along >= distance * Math.Cos(Math.PI / 8) : along >= 0 && along <= 480 && across <= 84;
                    if (!contact) continue;
                    Self.Damage(target, ready.Power * (ready.Enhanced ? D("1.66") : D("1.28")), now, school: "energy", lifesteal: ready.Enhanced ? D(".3") : 0);
                    Self.Buff(365202, now, target); if (ready.Enhanced) Self.Buff(365503, now, target);
                }
                break;
            case Dash dash:
                if (!ReferenceEquals(_dash, dash) || !Self.Alive || Self.Generation != dash.Generation) return;
                _dash = null; var arrived = Self.PositionAt(now); Self.Position = arrived; Self.Motion = null; Self.ForcedUntil = now; Self.RemoveBuff(dash.Buff, now); Self.SyncSpeed(now);
                var targets = Enemies(arrived, dash.Enhanced ? 240 : 192, now).Select(t => (Target: t, Missing: t.MaxHp - t.Hp)).ToArray();
                foreach (var (target, missing) in targets)
                {
                    Self.Damage(target, dash.Power * (dash.Enhanced ? D("2.29") : D("1.76")), now, school: "energy", lifesteal: dash.Enhanced ? D(".3") : 0);
                    if (dash.Enhanced && target.Alive) Self.Damage(target, missing * D(".06"), now, school: "true");
                }
                foreach (int buff in dash.Enhanced ? new[] { 365604, 365303 } : new[] { 365303, 365304, 365305 }) Self.Buff(buff, now);
                break;
            case AuraTick tick:
                var aura = tick.Cast; if (!ReferenceEquals(_aura, aura) || !Self.Alive || Self.Generation != aura.Generation) return;
                var auraCenter = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, 365801, auraCenter, auraCenter, Self.Id));
                foreach (var target in Enemies(auraCenter, 240, now)) Self.Damage(target, aura.Power * (SourceBattleMap.Distance(auraCenter, target.PositionAt(now)) <= 120 ? D(".75") : D(".5")), now, school: "energy", periodic: true);
                Self.RestoreHp((Self.MaxHp - Self.Hp) * D(".03"), now);
                if (tick.Index == 16) _aura = null; else Arena.Schedule(now + 500, new KitTickEvent(Self.Id, new AuraTick(aura, tick.Index + 1)));
                break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: "energy", basic: flight.Basic, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.ContainsKey(slot) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot != 2 && (!Arena.Map.Inside(dest) || start == dest)) return;
        var power = Self.Stat("iEgAtk", now); int skill = Skill(slot, now); bool enhanced = skill is 365501 or 365601;
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 6000, 2 => 25000, _ => 8000 }, slot); if (slot != 0) Passive(slot, now);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true, power: power);
        else if (slot == 1)
        {
            _ready = new(skill, Self.Generation, dest, power, enhanced); var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false);
            Self.Position = stopped ? body : start; Self.Motion = null; Arena.Schedule(now + 100, new KitTickEvent(Self.Id, _ready)); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); Self.SyncSpeed(now);
        }
        else if (slot == 10)
        {
            if (SourceBattleMap.Distance(start, dest) > 336) dest = SourceGeometry.PointAt(start, dest, 336 / SourceBattleMap.Distance(start, dest));
            var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); if (!stopped) body = start;
            Self.SetMotion(body, dest, 600, now, 3); Self.ForcedUntil = Self.Motion!.Value.End; _dash = new(Self.Generation, power, enhanced, enhanced ? 365601 : 365301);
            Arena.Schedule(Self.Motion.Value.End, new KitTickEvent(Self.Id, _dash)); Self.Buff(_dash.Buff, now, duration: checked((int)(Self.Motion.Value.End - now)));
            Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 600, 3)); Self.SyncSpeed(now);
        }
        else
        { _aura = new(Self.Generation, power); foreach (int buff in AuraBuffs) Self.Buff(buff, now); Slot(1, now); Slot(10, now); Arena.Schedule(now + 500, new KitTickEvent(Self.Id, new AuraTick(_aura, 1))); }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
