namespace BangBang.Domain;

/// <summary>Source Ghost Rider: lethal interception is a live form, not a tank death/respawn.</summary>
public sealed class GhostSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 312100, [1] = 312201, [2] = 312301, [10] = 312401 };
    private static readonly int[] FormBuffs = [312111, 312114, 312115, 312116, 312117, 312118, 312121];
    private static readonly int[] Embers = Enumerable.Range(312151, 9).ToArray();
    private sealed record Soul(int Generation, SourceDecimal Power) : SourceKitEvent;
    private sealed record Judgment(ActorLife Target, SourceDecimal Power, long End) : SourceKitEvent;
    private sealed record DeathFlame(uint Id, MapPoint Position, SourceDecimal Power, int Generation) : SourceKitEvent;
    private Soul? _soul;
    private Judgment? _channel;
    private (MapPoint Position, SourceDecimal Power)? _deathFlame;
    private long _passiveReady;
    internal bool BotSoul => _soul is not null;
    internal bool BotChanneling => _channel is not null;
    public override bool CastLocked => _soul is not null || _channel is not null;
    public override bool BlocksAction(string action) => _channel is not null || action == "attack" && _soul is not null;
    public override bool WalkingLocked => _channel is not null;
    public override bool CcImmune(bool slow) => _channel is not null || _soul is not null;
    public override void Spawn(long now) => Self.Buff(312101, now);
    public override void Interrupt(long now)
    {
        var cast = _channel; _channel = null; if (cast is null) return;
        Arena.Emit(new InterruptFact(Self.Id, 312301));
        foreach (int template in new[] { 312331, 312341 }) if (Self.Buffs.LastCaster(template) == Self.Id) Self.RemoveBuff(template, now);
        var target = Arena.Actor(cast.Target.ObjectId);
        if (target is not null) foreach (int template in new[] { 312311, 312321 }) if (target.Buffs.LastCaster(template) == Self.Id) target.RemoveBuff(template, now);
        Self.SyncSpeed(now);
    }
    private void ClearForm(long now)
    {
        _soul = null;
        foreach (int buff in FormBuffs.Concat(Embers)) if (Self.HasBuff(buff, now)) Self.RemoveBuff(buff, now);
        Self.SetHealthPool(Self.BaseStat("iHp"), Self.Hp, now, emitHp: false);
    }
    public override bool InterceptLethal(long now)
    {
        if (_soul is null && now >= _passiveReady)
        {
            SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); Interrupt(now);
            Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = 0;
            _passiveReady = now + 10000; _soul = new(Self.Generation, Self.Stat("iEgAtk", now));
            // Preserve the source's explicit150%health form; no respawn generation or death credit.
            Self.SetHealthPool(Self.BaseStat("iHp") * D("1.5"), Self.BaseStat("iHp") * D("1.5"), now);
            foreach (var buff in Self.Buffs.All().ToArray())
            {
                var row = Arena.Data.Row("BuffTemplate_table", ("nBuffId", buff.Template));
                bool control = row.Int("nEffectType") is 30 or 35 or 36 or 66 || row.Int("nEffectType") == 201 && row.Int("nTypeParam") == 11 && D(row.Text("fEffectValA")) < 0;
                if (row.Int("iAspect") == -1 && control) Self.RemoveBuff(buff.Template, now);
            }
            foreach (int buff in FormBuffs) Self.Buff(buff, now);
            Arena.Schedule(now + 300, new KitTickEvent(Self.Id, _soul)); return true;
        }
        if (_soul is not null)
        { _deathFlame = (Self.PositionAt(now), Self.Stat("iEgAtk", now)); ClearForm(now); }
        return false;
    }
    public override void DeathCommitted(long now)
    {
        if (_deathFlame is not { } flame) return; _deathFlame = null;
        uint id = Arena.AddObject(Self, 312411, flame.Position);
        Arena.Schedule(now + 410, new KitTickEvent(Self.Id, new DeathFlame(id, flame.Position, flame.Power, Self.Generation)));
    }
    private void Ember(long now)
    {
        int stage = Embers.Select((t, i) => Self.HasBuff(t, now) ? i + 1 : 0).Max();
        foreach (int buff in Embers) if (Self.HasBuff(buff, now)) Self.RemoveBuff(buff, now);
        if (stage < 9) { Self.Buff(Embers[stage], now, duration: 4000); return; }
        var hp = Self.Hp + Self.BaseStat("iHp") * D(".5"); ClearForm(now);
        Self.CommitFormHealth(SourceDecimal.Min(Self.MaxHp, hp), now); Self.Buff(312161, now);
    }
    private void Flame(MapPoint pos, SourceDecimal power, long now, bool death = false)
    {
        bool lostAny = false;
        foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 192).ToArray())
        {
            var missing = target.MaxHp - target.Hp;
            var factor = death && target.HasBuff(312124, now) ? 1 + D(".1") * target.Buffs.Get(312124, now)!.Stacks : 1;
            bool first = Self.Damage(target, power * D("2.21") * factor, now, school: "energy");
            bool second = Self.Damage(target, missing * D(".15") * factor, now, school: "true");
            lostAny |= first || second; Self.Buff(312403, now, target);
        }
        if (lostAny && !death) { Self.Cooldowns[10] = Math.Max(now, Self.Cooldowns[10] - 2000); Cooldown(10, now); }
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Soul soul:
                if (!ReferenceEquals(_soul, soul) || !Self.Alive) return;
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(Self.PositionAt(now), a.PositionAt(now)) <= 168).ToArray())
                {
                    bool lost = Self.Damage(target, soul.Power * D(".75"), now, school: "energy", periodic: true); Self.Buff(312122, now, target);
                    if (lost) { Self.Buff(312124, now, target); Ember(now); if (!ReferenceEquals(_soul, soul)) break; }
                }
                if (ReferenceEquals(_soul, soul)) Arena.Schedule(now + 300, new KitTickEvent(Self.Id, soul)); break;
            case DeathFlame flame:
                Arena.RemoveObject(flame.Id, true); if (flame.Generation == Self.Generation) Flame(flame.Position, flame.Power, now, true); break;
            case Judgment judgment:
                if (!ReferenceEquals(_channel, judgment) || !Self.Alive) return;
                var victim = Arena.Actor(judgment.Target.ObjectId);
                if (victim is null || !victim.Alive || victim.Life != judgment.Target || SourceBattleMap.Distance(Self.PositionAt(now), victim.PositionAt(now)) > 264) { Interrupt(now); return; }
                Self.Damage(victim, judgment.Power * D("1.5"), now, school: "energy", periodic: true);
                if (now >= judgment.End || !victim.Alive) Interrupt(now);
                else Arena.Schedule(now + 500, new KitTickEvent(Self.Id, judgment)); break;
        }
    }
    public override void TargetDied(SourceActorState target, long now)
    { if (_channel?.Target.ObjectId == target.Id) Interrupt(now); }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: flight.School,
        basic: flight.Basic, sourceLife: flight.SourceLife, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; if (path.Template != 312201) return false;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        // Source hook flies through walls; only the actual tank contact chooses its pull victim.
        var contact = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp).Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous,now), 54)))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).FirstOrDefault();
        if (contact.Actor is { } target)
        {
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)))
            { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            var center = Self.PositionAt(now); var origin = target.PositionAt(now); double distance = SourceBattleMap.Distance(center, origin);
            if (Self.Alive && Self.Life == flight.SourceLife && distance > 72 && !target.Kit.CcImmune(false) && !Arena.Controls.CcImmune(target.ControlState(), now))
            {
                var (body, corrected) = SourceMeleeRules.PrepareDisplacement(target, now, interrupt: false); if (!corrected) body = origin;
                target.Position = target.BlinkDestination(body, SourceGeometry.PointAt(center, origin, 72 / distance)); target.Motion = null; target.Kit.Interrupt(now);
                Arena.Emit(new PositionFact(target.Id, target.Position));
            }
            Self.Damage(target, flight.Raw, now, school: "energy"); Self.Buff(312212, now, target); Arena.EndFlight(flight.Id, true); return true;
        }
        if (now >= path.Finish) Arena.EndFlight(flight.Id, false);
        else { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (slot is 0 or 1 && (!Arena.Map.Inside(dest) || start == dest)) return;
        var target = Arena.Actor(targetId);
        if (slot == 2 && (target is null || !target.Alive || target.Camp == Self.Camp || target.Untargetable || SourceBattleMap.Distance(start, target.PositionAt(now)) > 264 || !Arena.TeamVisible(Self, target, now))) return;
        var power = Self.Stat("iEgAtk", now);
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, 2 => 25000, _ => 6000 }, slot);
        if (slot is 0 or 1) Arena.Shoot(Self, skill, start, dest, power * (slot == 1 ? D("2.35") : 1), "energy", basic: slot == 0);
        else if (slot == 10) { Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id)); Flame(start, power, now); }
        else
        {
            _channel = new(target!.Life, power, now + 2500); Self.Position = start; Self.Motion = null;
            Arena.Emit(new SkillFact(Self.Id, skill, start, target.PositionAt(now), target.Id)); Arena.Emit(new PositionFact(Self.Id, start));
            foreach (int buff in new[] { 312311, 312321 }) Self.Buff(buff, now, target, duration: 2500);
            foreach (int buff in new[] { 312331, 312341 }) Self.Buff(buff, now, duration: 2500);
            Self.SyncSpeed(now); Arena.Schedule(now + 500, new KitTickEvent(Self.Id, _channel));
        }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(string.IsNullOrEmpty(value) ? "0" : value);
}
