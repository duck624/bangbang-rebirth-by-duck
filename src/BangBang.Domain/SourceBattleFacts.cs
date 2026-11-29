namespace BangBang.Domain;

// Domain output facts carry no network bytes. The Application serializer owns the native ABI.
public abstract record SourceBattleFact;
public sealed record BuffAddedFact(int Owner, int Template, uint Instance, int Stacks, int Caster, int Duration) : SourceBattleFact;
public sealed record BuffRemovedFact(int Owner, uint Instance) : SourceBattleFact;
public sealed record BuffRefreshedFact(uint Instance, int Duration, int Stacks) : SourceBattleFact;
public sealed record PositionFact(int Owner, MapPoint Position, int Speed = 0, int Kind = 5, int Direction = 8) : SourceBattleFact;
public sealed record SkillFact(int Owner, int Skill, MapPoint Start, MapPoint Destination, int Target = 0, int Ready = 0) : SourceBattleFact;
public sealed record ProjectileFact(uint Id, int Owner, int Template, MapPoint Start, MapPoint Destination, int Speed) : SourceBattleFact;
public sealed record ProjectileEndFact(uint Id, bool Blown) : SourceBattleFact;
public sealed record ProjectileAimFact(uint Id, MapPoint Start, MapPoint Destination) : SourceBattleFact;
public sealed record HpFact(int Owner, int Hp, int Delta, int Credit, bool Critical = false) : SourceBattleFact;
public sealed record MpFact(int Owner, int Mp) : SourceBattleFact;
public sealed record ShieldFact(int Owner, int Amount) : SourceBattleFact;
public sealed record AttributeFact(long Account, int Field, int Value) : SourceBattleFact;
public sealed record SkillStatus(int Skill, int Slot, int Count, long End, long NextCharge);
public sealed record CooldownFact(int Owner, SkillStatus Status, bool Changed = false) : SourceBattleFact;
public sealed record InterruptFact(int Owner, int Skill) : SourceBattleFact;
public sealed record AutoBulletFact : SourceBattleFact;
public sealed record DeathDelayFact(long Account, int Delay) : SourceBattleFact;
public sealed record SourceActorView(SourceActorInfo Info, MapPoint Position, int Hp, int MaxHp, int Mp, int MaxMp, int Shield,
    int FireInterval, int Speed, IReadOnlyList<SkillStatus> Skills);
public sealed record ActorRespawnFact(SourceActorView Snapshot) : SourceBattleFact;
public sealed record SourceObjectBuff(int Template, uint Instance);
public sealed record ObjectAddedFact(uint Id, int Owner, int Template, MapPoint Position, int Camp, bool AlliesOnly = false,
    int Hp = 0, IReadOnlyList<SourceObjectBuff>? Buffs = null, int? MaxHp = null, int Shield = 0) : SourceBattleFact;
public sealed record ObjectRemovedFact(uint Id, bool Destroyed = false) : SourceBattleFact;
public sealed record BattleFactEnvelope(SourceBattleFact Fact, int? OnlyViewer = null, int? ExcludeViewer = null);

public abstract record SourceBattleEvent;
public sealed record UnbuffEvent(int Target, int Template, int Instance) : SourceBattleEvent;
public sealed record RespawnEvent(ActorLife Life) : SourceBattleEvent;
public sealed record ProjectileTickEvent(uint Id) : SourceBattleEvent;
public sealed record SourceMapAmmoEvent(SourceFlight Flight) : SourceBattleEvent;
public sealed record KitTickEvent(int Owner, SourceKitEvent Payload) : SourceBattleEvent;
public abstract record SourceKitEvent;
internal sealed record BorrowedSourceEvent(SourceBorrowSession Session, SourceKitEvent Payload, SourceDecimal Pen, SourceDecimal Multiplier) : SourceKitEvent;
public sealed record SourceStockState(int Slot, int Count, long NextCharge);
internal interface ISourceActorHold { void Hold(long now); }
public sealed record SourceSummonInfo(int Template, int Owner, IReadOnlyDictionary<string, SourceDecimal> Stats, int BorrowSerial = 0);
public sealed record SourceActorInfo(int ObjectId, long AccountId, string Name, int TankId, int TankLevel, int Camp, MapPoint Spawn,
    int Strengthen = 0, bool Human = true, IReadOnlyList<FrozenAttribute>? Crystals = null, MilitaryBuild? Military = null, SourceSummonInfo? Summon = null, int SpawnIndex = 0, SourceMapNpc? MapNpc = null, SourceObjectiveDefinition? Objective = null, SourceRobotDefinition? Robot = null, SourceWindDefinition? Wind = null, int ExternalId = 0, SourcePveNpcInfo? PveNpc = null, SourcePveHelperBuild? PveHelper = null);
public sealed class SourceFlight(uint id, SourceActorState owner, SourceProjectilePath path, SourceDecimal raw, string school, bool basic, SourceDecimal power)
{
    public uint Id { get; } = id;
    public SourceActorState Owner { get; } = owner;
    public ActorLife SourceLife { get; internal set; } = owner.Life;
    public SourceProjectilePath Path { get; set; } = path;
    public SourceDecimal Raw { get; } = raw;
    public string School { get; } = school;
    public bool Basic { get; } = basic;
    public SourceDecimal Power { get; } = power;
    public SourceDecimal AttackerAttack { get; init; }
    public bool Reflected { get; init; }
    public bool Proc { get; init; }
    public SourceDecimal Lifesteal { get; init; }
    public HashSet<ActorLife> Hits { get; init; } = [];
    public HashSet<int> ObjectHits { get; } = [];
    public Dictionary<ActorLife, SourceDecimal>? RawBudget { get; set; }
    internal SourceBorrowSession? BorrowSession { get; init; }
    internal SourceDecimal? KakashiPen { get; init; }
    internal SourceDecimal BorrowMultiplier { get; init; } = 1;
    public bool CriticalDisplay { get; set; }
    public string AttackKey { get; set; } = "";
    internal SourceTurretShot? TurretShot { get; set; }
}

/// <summary>No default/generic implementation is registered for an unported tank.</summary>
public abstract class SourceBattleKit(SourceActorState actor)
{
    protected SourceActorState Self { get; } = actor;
    protected SourceBattleArena Arena => Self.Arena;
    public abstract IReadOnlyDictionary<int, int> Slots { get; }
    public virtual IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int>();
    public virtual bool Respawn(ActorLife life, long now) => false;
    public virtual ObjectAddedFact? NpcSnapshot(long now) => null;
    public virtual bool CastLocked => false;
    public virtual bool BorrowChainPending => CastLocked;
    internal virtual void ShareBorrowState(SourceBattleKit previous) { }
    public virtual bool WalkingLocked => false;
    public virtual bool CcImmune(bool slow) => false;
    public virtual bool RejectBuff(SourceActorState caster, int template) => false;
    public virtual void Spawn(long now) { }
    public virtual void BattleLevelChanged(SourceDecimal hpFactor) { }
    public virtual void Update(long now) { }
    public virtual void Died(long now) { }
    public virtual void TargetDied(SourceActorState target, long now) { }
    public virtual void TargetCleansed(SourceActorState target, long now) { }
    public virtual void Interrupt(long now) { }
    public virtual void BuffRemoved(int template, long now) { }
    public virtual void BuffRemovedState(int template, bool existed, long now) { }
    public virtual void ShieldBroken(int template, long now) { }
    public virtual void DamageReceived(SourceActorState source, SourceHit hit, string school, bool reflected, SourceDecimal attackerAttack, long now) { }
    public virtual void DamageDealt(SourceActorState target, bool hpLost, bool basic, long now) { }
    public virtual void AfterDamage(SourceActorState target, ActorLife origin, bool hpLost, bool basic, bool reflected, long now) => DamageDealt(target, hpLost, basic, now);
    public virtual void SkillDamageReceived(SourceActorState source, SourceHit hit, long now) { }
    public virtual SourceDecimal HealthBeforeCommit(SourceDecimal hp, long now) => hp;
    public virtual SourceDecimal ExtraLifesteal(bool basic, ActorLife origin, long now) => 0;
    public virtual bool InverseArmor(bool basic, long now) => false;
    public virtual bool InverseArmorSchool(string school, bool basic, long now) => InverseArmor(basic, now);
    public virtual bool PreventLethalHit(SourceHit hit, long now) => false;
    public virtual int FireInterval(int interval, long now) => interval;
    public virtual void DefensesStripped(long now) { }
    public virtual void TauntAttack(SourceActorState target, long now, MapPoint start, MapPoint dest) { if (Self.Info.Summon is null) Cast(0, start, dest, target.Id, now); }
    public virtual MapPoint? PositionOverride(long now) => null;
    public virtual bool MovableSummon => false;
    public virtual SourceDecimal AttackSpeedAdjustment(long now) => 0;
    public virtual SourceDecimal PercentPenetration(SourceDecimal bonus, long now) => bonus;
    public virtual bool ExtraUntargetable(long now) => false;
    public virtual bool BlockIncomingHit(SourceActorState source, string key, SourceDecimal amount, bool basic, bool periodic, long now) => BlockHit(key, amount, now);
    public virtual SourceDecimal LimitHit(string key, SourceDecimal amount, long now) => amount;
    public virtual SourceDecimal AdjustCombatStat(string key, SourceDecimal value, long now) => value;
    public virtual bool EffectsBlocked => Self.Stasis || Self.DraculaRitual is not null || Self.CaoCaoHostage is not null;
    public virtual SourceDecimal PveArmorConstant => 300;
    public virtual bool AvoidInstantProjectile(long now) => false;
    public virtual bool DamageImmune(string school, long now, bool periodic) => false;
    internal virtual void BorrowUpdate(long now) => Update(now);
    public virtual bool HealingSuppressed => false;
    public virtual bool ShieldsSuppressed => false;
    public virtual SourceDecimal AdjustHealing(SourceDecimal amount, long now) => amount;
    public virtual bool DeferHealing(SourceDecimal adjusted, long now) => false;
    public virtual SourceHit DeferHit(SourceHit hit, SourceActorState source, ActorLife origin, long now, bool transferred) => hit;
    public virtual SourceDecimal RedirectDamage(SourceDecimal amount, string school, long now) => amount;
    public virtual IReadOnlyList<SourceStockState> StockState() => [];
    public virtual void RestoreStocks(IReadOnlyList<SourceStockState> stocks) { }
    public virtual void Controlled(SourceActorState source, int template, long now) { }
    public virtual void Stunned(long now) => Interrupt(now);
    public virtual void ClearHiddenTraps(MapPoint pos, double radius) { }
    public virtual void Resource(int delta, long now) { }
    public virtual void BasicDamageReceived(SourceActorState source, SourceHit hit, long now) { }
    public virtual void Combat(ActorLife sourceLife, long now) { }
    public virtual bool BlockHit(string attackKey, SourceDecimal amount, long now) => false;
    public virtual void Killed(SourceActorState target, ActorLife sourceLife, long now) { }
    public virtual void Emergency(long now) { }
    public virtual SourceDecimal HealingBonus(long now) => 0;
    public virtual void BuffExpired(int template, long now) { }
    public virtual IReadOnlyList<MapRectangle> WaterRectangles(long now) => [];
    public virtual bool InterceptLethal(long now) => false;
    public virtual SourceDecimal DamageFloor => 0;
    public virtual void BeforeDeath(long now) { }
    public virtual void DeathCommitted(long now) { }
    public virtual bool BlocksAction(string action) => CastLocked;
    public virtual bool AcceptsOutsideAim(int slot, long now) => false;
    public virtual void AutoAim(MapPoint destination, long now) { }
    public virtual void CacheAim(MapPoint destination, long now) { }
    public virtual void Moved(long now) { }
    public virtual SourceDecimal OutgoingRaw(SourceActorState target, SourceDecimal raw, bool basic, string school, long now) => raw;
    // battle_runtime.combat_stat is outside combat_math.deterministic: Python default28digits/half-even.
    public virtual SourceDecimal FinalCombatStat(SourceDecimal value) => value.RoundSignificantEven(28);
    public virtual bool AreaTargetable => !Self.Untargetable;
    public virtual SourceDecimal StatBonus(string key, SourceDecimal bonus, long now) => bonus;
    public virtual int BurningCount(long now) => 0;
    public virtual int WalkingSpeed(int speed, long now) => speed;
    public virtual IReadOnlyList<BattleFactEnvelope> Presentation(long now) => [];
    public abstract void Cast(int slot, MapPoint start, MapPoint dest, int target, long now);
    public abstract void Event(SourceKitEvent value, long now);
    public abstract bool Piercing(SourceFlight flight);
    public virtual bool VisualOnly(SourceFlight flight) => false;
    public virtual bool FlightStep(SourceFlight flight, long now) => false;
    public abstract void Hit(SourceFlight flight, SourceActorState target, long now);
    public virtual bool ProjectileTargetable(SourceFlight flight, SourceActorState target, long now) => !target.Untargetable;
    public virtual bool AvoidProjectile(SourceFlight flight, long now) => flight.Basic && Self.HasBuff(332206, now);
    public virtual bool TryReflectProjectile(SourceFlight flight, long now) => false;
    public virtual void Reflect(SourceFlight flight, long now) { }
    public virtual SkillStatus Status(int slot, long now) => new(Slots[slot], slot, -1, Self.Cooldowns[slot], 0);
    protected void Cooldown(int slot, long now, bool changed = false) => Arena.Emit(new CooldownFact(Self.Id, Status(slot, now), changed));
}

public sealed record BattleLevelFact(int Owner, int Level) : SourceBattleFact;
public sealed record BattleExperienceFact(int Experience, MapPoint Position, bool Kill) : SourceBattleFact;
public sealed record BattleNoticeFact(string Text) : SourceBattleFact;
public sealed record MapNpcTickEvent : SourceBattleEvent;
