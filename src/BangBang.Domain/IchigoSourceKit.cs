namespace BangBang.Domain;

/// <summary>ichigo_actions.py: charged steps, Bankai, empowered blade and generation-bound four-cut sequence.
/// Staged runtime, not a claim that other tank scripts/mode controllers are migrated.</summary>
public sealed class IchigoSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override bool BorrowChainPending => _ready is not null;
    public override void Resource(int delta, long now) => Resource(delta);
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 339100, [1] = 339201, [2] = 339301, [10] = 339401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 1 };
    private sealed record Step(int Target, int TargetGeneration, SourceDecimal Power) : SourceKitEvent;
    private sealed record Form : SourceKitEvent;
    private sealed record Energy(int Generation) : SourceKitEvent;
    private sealed record Cuts(SourceDecimal Power, IReadOnlyList<ActorLife> Targets, uint Object, bool WasHidden, bool WasImmune);
    private sealed record CutEvent(Cuts Cast, int Index) : SourceKitEvent;
    private SourceKitEvent? _ready;
    private Cuts? _vanish;
    private int _eCount = 3;
    private long _eNextCharge, _nextStackAt;
    public bool BotReady => _ready is not null;
    public bool BotVanish => _vanish is not null;
    public override bool CastLocked => _vanish is not null;
    public override bool WalkingLocked => _vanish is not null;
    public override bool CcImmune(bool slow) => _vanish is not null;
    public override bool RejectBuff(SourceActorState caster, int template) => _vanish is not null && caster.Camp != Self.Camp;
    private int Skill(int slot, long now)
    {
        if (slot == 0) return Self.HasBuff(339111, now) ? 339121 : Self.HasBuff(339308, now) ? 339106 : 339100;
        if (slot == 2 && Self.HasBuff(339303, now)) return 339306;
        if (slot == 10 && Self.HasBuff(339302, now)) return 339305;
        return Slots[slot];
    }

    public override IReadOnlyList<SourceStockState> StockState() => [new(1, _eCount, _eNextCharge)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks) { foreach (var s in stocks) { if (s.Slot == 1) { _eCount = s.Count; _eNextCharge = s.NextCharge; } } }
    public override SkillStatus Status(int slot, long now)
    { int skill = Skill(slot, now); return new(skill, slot, slot == 1 ? _eCount : -1, skill == 339306 ? 0 : Self.Cooldowns[slot], slot == 1 ? _eNextCharge : 0); }
    private void Resource(int delta)
    {
        if (Self.TryBorrowResource(delta, Arena.Now)) return;
        if (Self.Stasis) return; int old = Self.Mp; Self.Mp = Math.Clamp(Self.Mp + delta, 0, 150); if (old != Self.Mp) Arena.Emit(new MpFact(Self.Id, Self.Mp));
    }
    public override void Spawn(long now)
    {
        Self.Mp = 150; _ready = null; _vanish = null; _nextStackAt = 0;
        Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, new Energy(Self.Generation)));
        Self.Buff(339101, now); Self.Buff(339102, now); Arena.Emit(new MpFact(Self.Id, Self.Mp));
        foreach (int slot in new[] { 0, 2, 10 }) Cooldown(slot, now, true);
    }
    private void Empower(long now) { if (Self.BorrowExecution is not null) return; Self.Buff(339111, now); Cooldown(0, now, true); }
    private void HitSkill(SourceActorState target, SourceDecimal power, long now, bool criticalDisplay = false)
    {
        if (Self.BorrowExecution is not null) { Self.Damage(target, power, now); return; }
        bool lost = Self.Damage(target, power, now, criticalDisplay: criticalDisplay);
        if (lost && Self.Alive && now >= _nextStackAt)
        { _nextStackAt = now + 500; foreach (int template in new[] { 339112, 339113, 339114 }) Self.Buff(template, now); }
    }
    public override void BuffRemoved(int template, long now)
    {
        int? slot = template switch { 339111 or 339308 => 0, 339303 => 2, 339302 => 10, _ => null };
        if (slot.HasValue) { Cooldown(slot.Value, now, true); Cooldown(slot.Value, now); }
    }
    private void Cleanse(long now)
    {
        Self.Cleanse(now);
        foreach (var b in Self.Buffs.All())
        {
            var source = Arena.Actor(b.Caster);
            if (source is not null && source.Camp != Self.Camp && Arena.Data.Row("BuffTemplate_table", ("nBuffId", b.Template)).Int("nEffectType") is 30 or 35 or 36 or 39 or 62 or 66)
                Self.RemoveBuff(b.Template, now);
        }
    }
    private void EndVanish(long now)
    {
        var cast = _vanish; _vanish = null; if (cast is null) return;
        Self.Hidden = cast.WasHidden; Self.Immune = cast.WasImmune;
        Self.RemoveBuff(339336, now); Self.RemoveBuff(339346, now); Arena.RemoveObject(cast.Object); Self.SyncSpeed(now);
    }
    public override void Interrupt(long now)
    {
        if (Self.Alive && _vanish is not null) return; _ready = null; if (!Self.Alive) EndVanish(now);
    }
    public override void Update(long now)
    {
        while (_eNextCharge != 0 && _eNextCharge <= now)
        { _eCount = Math.Min(3, _eCount + 1); _eNextCharge = _eCount < 3 ? _eNextCharge + Self.SkillCooldown(6000) : 0; Cooldown(1, now); }
    }
    public override bool Piercing(SourceFlight flight) => !flight.Basic;
    public override bool VisualOnly(SourceFlight flight) => flight.Path.Template == 339201;
    private IEnumerable<SourceActorState> Enemies(bool area = false) => Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable);
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    {
        if (flight.Basic)
        {
            var targets = flight.Path.Template == 339100 ? [target] : Enemies(true).Where(t => SourceBattleMap.Distance(target.PositionAt(now), t.PositionAt(now)) <= 96).ToArray();
            foreach (var actor in targets) Self.Damage(actor, flight.Raw, now, basic: true, attackKey: flight.AttackKey); return;
        }
        bool current = Self.Alive && Self.Generation == flight.SourceLife.Generation;
        if (current) HitSkill(target, flight.Raw, now); else Self.Damage(target, flight.Raw, now, sourceLife: flight.SourceLife);
        Self.Buff(flight.Path.Template == 339305 ? 339315 : 339402, now, target);
    }
    private void Enhanced(MapPoint start, MapPoint dest, long now)
    {
        var power = Self.Stat("iAttack", now); bool landed = false;
        foreach (var target in Enemies(true).ToArray())
        {
            var pos = target.PositionAt(now); if (!SourceMeleeRules.InStrip(pos, start, dest, 408, 72)) continue;
            bool tip = !SourceMeleeRules.InStrip(pos, start, dest, 240, 72);
            landed |= Self.Damage(target, power * (tip ? SourceDecimal.Parse("1.5") : 1), now, basic: true);
            if (tip) Self.Buff(339122, now, target);
            if (target.Buffs.LastCaster(339210) == Self.Id) target.RemoveBuff(339210, now); Self.Buff(339127, now, target);
        }
        if (landed) { Self.RestoreHp(power, now); Resource(15); }
        Arena.Emit(new SkillFact(Self.Id, 339121, start, dest)); Self.RemoveBuff(339111, now);
    }
    private bool Airborne(SourceActorState target, long now) => target.Buffs.Active(now).Any(b => Arena.Data.Row("BuffTemplate_table", ("nBuffId", b.Template)).Int("nBuffShowType") == 1);
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Step cast:
                if (!ReferenceEquals(_ready, cast) || !Self.Alive) return;
                _ready = null; var target = Arena.Actor(cast.Target);
                if (target is null || !target.Alive || target.Generation != cast.TargetGeneration) return;
                var start = Self.PositionAt(now); var aim = target.PositionAt(now); var dest = Self.BlinkDestination(start, aim);
                Self.Position = dest; Self.Motion = null; Self.ForcedUntil = now;
                Arena.Shoot(Self, 339201, start, aim, 0, "physical", target: target, throughWalls: true, fixedDestination: true); Arena.Emit(new PositionFact(Self.Id, dest));
                if (target.Camp != Self.Camp) { HitSkill(target, cast.Power * SourceDecimal.Parse("1.25"), now); Self.Buff(339210, now, target); }
                foreach (int template in new[] { 339204, 339205, 339206 }) Self.Buff(template, now); Empower(now); break;
            case Energy energy:
                if (!Self.Alive || energy.Generation != Self.Generation) return;
                Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, energy)); Resource(5); break;
            case Form form:
                if (!ReferenceEquals(_ready, form) || !Self.Alive) return;
                _ready = null; Cleanse(now); Resource(75); Self.Cooldowns[10] = 0;
                foreach (int t in new[] { 339301, 339302, 339303, 339308, 339309 }) Self.Buff(t, now);
                Empower(now); foreach (int slot in new[] { 0, 2, 10 }) Cooldown(slot, now, true); Cooldown(10, now); break;
            case CutEvent cut:
                if (!ReferenceEquals(_vanish, cut.Cast) || !Self.Alive) return;
                foreach (var life in cut.Cast.Targets)
                { var victim = Arena.Actor(life.ObjectId); if (victim is not null && victim.Alive && victim.Life == life) HitSkill(victim, cut.Cast.Power * SourceDecimal.Parse("1.5"), now, true); }
                if (cut.Index < 3) Arena.Schedule(now + 375, new KitTickEvent(Self.Id, cut with { Index = cut.Index + 1 })); else EndVanish(now); break;
        }
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.ContainsKey(slot) || !Self.Alive || _vanish is not null) return;
        int skill = Skill(slot, now);
        if ((slot != 2 || skill == 339306) && (Self.Blocked("attack", now) || Self.Sealed(slot, now))) return;
        if (skill != 339306 && Self.Cooldowns[slot] > now || slot is 0 or 10 && start == dest || _ready is not null) return;
        var target = Arena.Actor(targetId);
        if (slot == 1)
        {
            if (_eCount == 0 || Self.Mp < 40 || target is null || target == Self || !target.Alive || target.Untargetable || SourceBattleMap.Distance(start, target.PositionAt(now)) > 432) return;
            if (target.Buffs.Get(339210, now)?.Caster == Self.Id || target.Camp != Self.Camp && !Arena.TeamVisible(Self, target, now)) return;
        }
        if (slot == 10 && Self.Mp < 30) return;
        if (skill == 339306)
        {
            target = Enemies().Where(t => Airborne(t, now) && SourceBattleMap.Distance(start, t.PositionAt(now)) <= 600 && Arena.TeamVisible(Self, t, now))
                .OrderBy(t => SourceBattleMap.Distance(start, t.PositionAt(now))).ThenBy(t => t.Id).FirstOrDefault();
            if (target is null) return;
        }
        var power = Self.Stat("iAttack", now);
        if (slot == 0)
        {
            Self.Cooldowns[0] = now + Self.FireInterval(now);
            if (skill == 339121) Enhanced(start, dest, now); else Arena.Shoot(Self, skill, start, dest, power, "physical", basic: true);
        }
        else if (slot == 1)
        {
            _eCount--; if (_eNextCharge == 0) _eNextCharge = now + Self.SkillCooldown(6000);
            Self.Cooldowns[1] = now + Self.SkillCooldown(1500, 1); _ready = new Step(target!.Id, target.Generation, power);
            Arena.Schedule(now + 50, new KitTickEvent(Self.Id, _ready)); Resource(-40); Self.Buff(339207, now); Cooldown(1, now); return;
        }
        else if (slot == 10)
        {
            Self.Cooldowns[10] = now + Self.SkillCooldown(8000, 10); Resource(-30);
            Arena.Shoot(Self, skill, start, dest, power * SourceDecimal.Parse("1.65"), "physical", throughWalls: true);
            if (skill == 339305) Self.RemoveBuff(339302, now); Empower(now);
        }
        else if (skill == 339301)
        {
            Self.Cooldowns[2] = now + Self.SkillCooldown(25000, 2); _ready = new Form(); Arena.Schedule(now + 50, new KitTickEvent(Self.Id, _ready));
            Arena.Emit(new SkillFact(Self.Id, skill, start, start));
        }
        else
        {
            var center = target!.PositionAt(now); var targets = Enemies(true).Where(t => SourceBattleMap.Distance(center, t.PositionAt(now)) <= 96).ToArray();
            Self.Position = Self.BlinkDestination(start, center); Self.Motion = null; Self.RemoveBuff(339303, now);
            uint obj = Arena.AddObject(Self, 339327, center);
            _vanish = new(power, targets.Select(t => t.Life).ToArray(), obj, Self.Hidden, Self.Immune); Self.Hidden = true; Self.Immune = true;
            foreach (var t in targets) Self.Buff(339306, now, t);
            foreach (int t in new[] { 339336, 339346 }) Self.Buff(t, now);
            Empower(now); Self.SyncSpeed(now); Arena.Emit(new PositionFact(Self.Id, Self.Position)); Arena.Schedule(now + 375, new KitTickEvent(Self.Id, new CutEvent(_vanish, 0)));
        }
        Cooldown(slot, now);
    }
}
