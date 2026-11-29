using System.Globalization;

namespace BangBang.Domain;

/// <summary>Source actor HP, movement, buffs and life ledger. Optional match/objective hooks
/// preserve trial behavior and keep map-specific rules in their own controllers.</summary>
public sealed class SourceActorState
{
    public SourceBattleArena Arena { get; }
    private ActorLife? _damageCredit;
    internal ActorLife? CurrentDamageCredit => _damageCredit;
    internal long SpawnSafeUntil { get; set; }
    internal int MapShieldHits { get; set; }
    internal (int Template, int Remaining, string? Attack)? MapAmmo { get; set; }
    public SourceActorInfo Info { get; }
    public int Id => Info.ObjectId;
    public int Camp => Info.Camp;
    public int Generation { get; private set; }
    public ActorLife Life => new(Id, Generation);
    public bool InRoom { get; set; } = true;
    public bool Alive => Hp > 0 && InRoom && (BorrowExecution is null || Generation == BorrowExecution.Generation);
    internal SourceBorrowSession? BorrowExecution { get; set; }
    internal bool TryBorrowResource(int delta, long now) { if (BorrowExecution is not { } b) return false; if (b.TankId == 10000033 && delta > 0) return true; b.Host.Resource(delta, now); return true; }
    public SourceDecimal Hp { get; private set; }
    public SourceDecimal MaxHp { get; private set; }
    public int BattleLevel { get; internal set; } = 1;
    public int BattleExperience { get; internal set; }
    public int Mp { get; set; }
    public MapPoint Position { get; set; }
    public SourceMotion? Motion { get; set; }
    public long ForcedUntil { get; set; }
    public bool Hidden { get; set; }
    public bool Immune { get; set; }
    internal ISourceActorHold? NoelBox { get; set; }
    internal SourceKitEvent? DoraTravel { get; set; }
    internal SourceKitEvent? DraculaRitual { get; set; }
    internal SourceKitEvent? CaoCaoHostage { get; set; }
    internal long PortalSafeUntil { get; set; }
    public bool Stasis => NoelBox is not null || DoraTravel is not null || HasBuff(357402, Arena.Now);
    public bool Untargetable => Stasis || Hidden || HasBuff(358902, Arena.Now) && !Arena.Controls.Types(ControlState(), Arena.Now).Contains(32) || (BorrowExecution?.Kit ?? Kit).ExtraUntargetable(Arena.Now);
    public SourceBuffLedger Buffs { get; } = new();
    public Dictionary<int, long> Cooldowns { get; internal set; } = new() { [0] = 0, [1] = 0, [2] = 0, [10] = 0 };
    public IReadOnlyList<SourceShield> Shields { get; private set; } = [];
    public SourceBattleKit Kit { get; internal set; } = null!;
    internal sealed class AthenaGrant(ActorLife owner, SourceDecimal step) { public readonly ActorLife Owner = owner; public readonly SourceDecimal Step = step; public SourceDecimal Absorbed; }
    internal AthenaGrant? AthenaShield { get; set; }
    internal int? FreezeConsumedVersion { get; set; }
    internal SourceMotion? WaterMotionOrigin { get; set; }
    internal SourceMotion? WaterReclippedMotion { get; set; }
    internal int WaterMotionGeneration { get; set; }
    private readonly Dictionary<string, SourceDecimal> _stats;
    private readonly Dictionary<string, bool> _critical = [];
    private int _lastSpeed, _lastInterval;
    private int? _speedLock;
    private long _regenAt;
    internal sealed record StatLoan(IReadOnlyDictionary<string, SourceDecimal> Values, long End, int ArmorBuff, int AttackBuff,
        IReadOnlyDictionary<string, SourceDecimal>? Basis = null, int Stacks = 0);
    internal Dictionary<(ActorLife Source, ActorLife Target), StatLoan> StatLoans { get; } = [];
    internal (long Begin, int Template, uint Id)? LastAttack { get; set; }
    public SourceActorState(SourceBattleArena arena, SourceActorInfo info)
    {
        Arena = arena; Info = info;
        _stats = arena.Data.TankStats(info.TankId, info.TankLevel, info.Strengthen).Where(p =>
            p.Key is "iHp" or "iAttack" or "iEgAtk" or "iArmor" or "iEgArmor" or "iCentesis" or "iEgCtsis" or "iSpeed" or "iFireInterv" or "iMp")
            .ToDictionary(p => p.Key, p => SourceDecimal.Parse(p.Value));
        if (info.Summon is not null) _stats = new(info.Summon.Stats);
        if (info.Crystals is not null) FrozenBuildRules.ApplyCrystals(_stats, info.Crystals);
        if (info.Military is not null) FrozenBuildRules.ApplyMilitary(_stats, info.Military);
        if (arena.Pve201 && info.Human && info.Summon is null) info.PveHelper?.Apply(_stats, arena.Map.Id);
        Hp = MaxHp = _stats["iHp"]; Mp = checked((int)_stats.GetValueOrDefault("iMp").TruncateInt64()); Position = info.Spawn;
        _lastSpeed = checked((int)_stats["iSpeed"].TruncateInt64()); _lastInterval = checked((int)_stats["iFireInterv"].TruncateInt64()); _regenAt = arena.Now + 5000;
    }
    public SourceFlightActor ProjectileView(long previous, long now) => new(Life, Camp, true, PositionAt(previous), PositionAt(now), MapRectangle: Info.MapNpc?.Rectangle);
    public MapPoint PositionAt(long now) => Kit?.PositionOverride(now) ?? Motion?.PositionAt(now) ?? Position;
    public SourceDecimal BaseStat(string key) => _stats.GetValueOrDefault(key);
    internal IReadOnlyDictionary<string, SourceDecimal> BaseStats() => _stats;
    internal void SetBattleStats(IReadOnlyDictionary<string, SourceDecimal> values) { foreach (var pair in values) _stats[pair.Key] = pair.Value; }

    internal long DoraNextTick { get; set; }
    public SourceActorView View(long now) => new(Info, PositionAt(now), checked((int)Hp.CeilingInt64()), checked((int)MaxHp.CeilingInt64()), Mp,
        checked((int)BaseStat("iMp").TruncateInt64()), checked((int)Shields.Where(s => s.ExpiresMs > now).Aggregate((SourceDecimal)0, (sum, s) => sum + s.Remaining).CeilingInt64()),
        FireInterval(now), Speed(now), Array.AsReadOnly(Kit.Slots.Keys.Select(slot => Kit.Status(slot, now)).ToArray()));
    public SourceControlState ControlState() => new()
    {
        ActorId = Id,
        TankId = Info.TankId,
        MapId = Arena.Map.Id,
        Buffs = Buffs,
        Alive = Alive,
        Stasis = Stasis,
        DoraTravel = DoraTravel is not null,
        DraculaRitual = DraculaRitual is not null,
        CaoCaoHostage = CaoCaoHostage is not null,
        ForcedUntil = ForcedUntil,
        ForcedBasicActor = Arena.ForcedBasicActor,
        BaseSpeed = checked((int)_stats["iSpeed"].TruncateInt64()),
        BaseFireInterval = checked((int)_stats["iFireInterv"].TruncateInt64()),
        CrystalSpeedBonus = CrystalBonus(11),
        CrystalAttackSpeedBonus = CrystalBonus(10) + (Kit?.AttackSpeedAdjustment(Arena.Now) ?? 0)
    };
    private static readonly HashSet<int> AttackAttrs = [1, 4];
    private static readonly HashSet<int> EgAtkAttrs = [1, 5];
    private static readonly HashSet<int> ArmorAttrs = [2, 6];
    private static readonly HashSet<int> EgArmorAttrs = [2, 7];
    private static readonly HashSet<int> CentesisAttrs = [3, 8];
    private static readonly HashSet<int> EgCtsisAttrs = [3, 9];
    private static readonly HashSet<int> PercentPenAttrs = [34];
    public SourceDecimal CrystalBonus(int attribute)
    {
        var crystals = Info.Crystals;
        if (crystals is null || crystals.Count == 0) return 0;
        SourceDecimal sum = 0;
        for (int i = 0; i < crystals.Count; i++)
        { var a = crystals[i]; if (a.ValueType == 2 && a.Attribute == attribute) sum += a.Value; }
        return sum;
    }
    public SourceDecimal CrystalBonus(int attr1, int attr2)
    {
        var crystals = Info.Crystals;
        if (crystals is null || crystals.Count == 0) return 0;
        SourceDecimal sum = 0;
        for (int i = 0; i < crystals.Count; i++)
        { var a = crystals[i]; if (a.ValueType == 2 && (a.Attribute == attr1 || a.Attribute == attr2)) sum += a.Value; }
        return sum;
    }
    public SourceDecimal CrystalBonus(params int[] attributes)
    {
        var crystals = Info.Crystals;
        if (crystals is null || crystals.Count == 0) return 0;
        SourceDecimal sum = 0;
        for (int i = 0; i < crystals.Count; i++)
        { var a = crystals[i]; if (a.ValueType == 2 && Array.IndexOf(attributes, a.Attribute) >= 0) sum += a.Value; }
        return sum;
    }
    public SourceDecimal Stat(string key, long now)
    {
        var (attrs, a1, a2) = key switch
        {
            "iAttack" => (AttackAttrs, 1, 4),
            "iEgAtk" => (EgAtkAttrs, 1, 5),
            "iArmor" => (ArmorAttrs, 2, 6),
            "iEgArmor" => (EgArmorAttrs, 2, 7),
            "iCentesis" => (CentesisAttrs, 3, 8),
            "iEgCtsis" => (EgCtsisAttrs, 3, 9),
            _ => throw new ArgumentException("Chỉ số chiến đấu chưa có ánh xạ.")
        };
        var bonus = Arena.Controls.AttributeBonus(ControlState(), attrs, now, CrystalBonus(a1, a2));
        var value = Kit.FinalCombatStat(_stats[key] * Kit.FinalCombatStat(1 + Kit.StatBonus(key, bonus, now)));
        if (StatLoans.Count > 0)
        {
            SourceDecimal loans = 0;
            bool isArmor = key is "iArmor" or "iEgArmor";
            foreach (var link in StatLoans.Values)
                if (link.End > now && HasBuff(isArmor ? link.ArmorBuff : link.AttackBuff, now))
                    loans = Kit.FinalCombatStat(loans + link.Values.GetValueOrDefault(key));
            value = Kit.FinalCombatStat(value + loans);
        }
        else value = Kit.FinalCombatStat(value);
        value = Kit.AdjustCombatStat(key, value, now);
        return key is "iArmor" or "iEgArmor" ? value : SourceDecimal.Max(0, value);
    }
    public int Speed(long now) => Kit?.WalkingLocked == true ? 0 : Kit?.WalkingSpeed(Arena.Controls.Speed(ControlState(), now), now) ?? Arena.Controls.Speed(ControlState(), now);
    public int FireInterval(long now) => Kit.FireInterval(Arena.Controls.FireInterval(ControlState(), now), now);
    public bool Blocked(string action, long now) => Kit.BlocksAction(action) || Arena.Controls.Blocked(ControlState(), action, now);
    public bool Sealed(int slot, long now) => Arena.Controls.Sealed(ControlState(), slot, now);
    public long SkillCooldown(int duration, int? slot = null)
    {
        SourceDecimal rate = CrystalBonus(16) + (Info.Military?.Attributes ?? []).Where(a => a.Attribute == 14 && a.ValueType == 2).Aggregate((SourceDecimal)0, (sum, a) => sum + a.Value);
        if (slot == 0 || slot.HasValue && (BorrowExecution?.Kit ?? Kit).ChargedSlots.Contains(slot.Value)) return duration;
        return SourceBattleLevels.Cooldown(this, duration, rate);

    }
    public bool HasBuff(int template, long now) => Buffs.Get(template, now) is not null;
    public void SetMotion(MapPoint start, MapPoint dest, double speed, long now, int kind)
    {
        if (Info.Summon is not null && !Kit.MovableSummon) { Position = Info.Spawn; Motion = new(Info.Spawn, Info.Spawn, now, now + 1, kind); return; }
        if (Stasis) dest = start; start = Arena.Map.Clamp(start); dest = Arena.ClipMotion(start, dest);
        Position = dest; Motion = SourceMotion.Create(start, dest, speed, now, kind);
    }
    public MapPoint StopPosition(long now, MapPoint? at = null)
    { var current = at ?? PositionAt(now); return Arena.ClipMotion(Motion?.Start ?? current, current); }
    public void StopAt(MapPoint position, long now)
    { Position = position; Motion = null; Arena.Emit(new PositionFact(Id, position)); }
    public MapPoint MoveDestination(MapPoint start, MapPoint dest) => Stasis || Info.Summon is not null && !Kit.MovableSummon ? start : Arena.ClipMotion(start, dest);
    public MapPoint BlinkDestination(MapPoint start, MapPoint dest)
    {
        if (Stasis || Info.Summon is not null && !Kit.MovableSummon) return start; dest = Arena.Map.ClearLanding(Arena.Map.Clamp(start), Arena.Map.ClipMotion(start, dest));
        return SourceGeometry.RectangleContact(dest, dest, Arena.WaterRectangles(Arena.Now), 35.999) is null ? dest : Arena.FreePosition(dest, Arena.Now) ?? start;
    }
    public void Buff(int template, long now, SourceActorState? target = null, int? duration = null, int? stacks = null, bool refresh = false)
    {
        if (BorrowExecution?.SuppressBuff(template) == true) return;
        target ??= this; if (!target.Alive || target.Stasis || target.Kit.RejectBuff(this, template)) return;
        var row = Arena.Data.Row("BuffTemplate_table", ("nBuffId", template)); int effect = row.Int("nEffectType");
        if (DefenseBuff(template) && (target.HasBuff(416315, now) || target.HasBuff(416323, now))) return;
        bool harmful = Camp != target.Camp;
        bool cc = effect is 30 or 35 or 36 or 39 or 62 or 66 or 88 || template is 357402 or 381203 ||
            effect == 201 && row.Int("nTypeParam") == 11 && D(row.Text("fEffectValA")) < 0;
        if (harmful && cc && (target.Kit.CcImmune(effect == 201) || Arena.Controls.CcImmune(target.ControlState(), now, effect == 201))) return;
        int time = duration ?? row.Int("iPersistTime");
        foreach (var (id, factor) in new[] { (357103, 1.25), (323402, .5), (321304, .5), (326316, .25), (365404, .7), (308603, .5), (356111, .5), (318117, .75), (391308, .75), (367407, .5) })
            if (harmful && cc && time > 0 && target.HasBuff(id, now)) time = checked((int)Math.Round(time * factor, MidpointRounding.ToEven));
        int instance = checked((int)Arena.NewId(6));
        var change = target.Buffs.Attach(template, Id, now, time, row.Int("iStackCount", 1), instance, stacks, refresh);
        if (!change.Reused && change.Replaced is not null) Arena.Emit(new BuffRemovedFact(target.Id, (uint)change.Replaced.Instance));
        if (!change.Reused) Arena.Emit(new BuffAddedFact(target.Id, template, (uint)change.Current.Instance, change.Current.Stacks, Id, time));
        else if (target.Info.Human) Arena.Emit(new BuffRefreshedFact((uint)change.Current.Instance, time, change.Current.Stacks), only: target.Id);
        if (BorrowExecution is { } borrow && target == this) borrow.Host.BorrowedBuff(template, change.Current.Version, borrow);
        if (time >= 0) Arena.Schedule(now + time, new UnbuffEvent(target.Id, template, change.Current.Instance));
        if (effect is 30 or 36 || template == 357402)
        { target.StopAt(target.StopPosition(now), now); if (effect == 30) target.Kit.Stunned(now); else if (template == 357402) target.Kit.Interrupt(now); }
        target.SyncSpeed(now);
        bool receivedControl = effect is 30 or 36 || effect is 35 or 66 && (row.Int("fEffectValB") == 0 || (row.Int("fEffectValB") & 8) != 0);
        if (harmful && (receivedControl || target.Info.TankId is 10000106 or 10000111 or 10000054 or 10000057 or 10000080 or 10000091 or 10000115 or 10000055 && effect is 35 or 66)) target.Kit.Controlled(this, template, now);
    }
    public void RemoveBuff(int template, long now, bool expired = false, int? expectedInstance = null)
    {
        if (template == 30101) MapShieldHits = 0;
        if (BorrowExecution is { } borrow && !borrow.Host.CanRemoveBorrowedBuff(template, borrow)) return;
        if (expectedInstance.HasValue && Buffs.GetRaw(template)?.Instance != expectedInstance.Value) return;
        var old = Buffs.Remove(template, expired, expectedInstance);
        if (template == 359201) AthenaShield = null;
        Shields = Shields.Where(s => s.Id != template.ToString(CultureInfo.InvariantCulture)).ToArray();
        if (old is not null) Arena.Emit(new BuffRemovedFact(Id, (uint)old.Instance));
        SyncSpeed(now); Kit.BuffRemoved(template, now);
        Kit.BuffRemovedState(template, old is not null, now);
        if (expired) Kit.BuffExpired(template, now);
        int[] dependents = template switch { 323301 => [323302, 323303], 311201 => [311202, 311203, 311204], 30102 => [30108, 30109], _ => [] };
        foreach (int dependent in dependents) RemoveBuff(dependent, now);
    }
    public void Cleanse(long now)
    {
        foreach (var b in Buffs.Active(now))
            if (Arena.Data.Row("BuffTemplate_table", ("nBuffId", b.Template)).Int("iAspect") == -1 ||
                b.Template is 344207 or 344211 or 368305 or 368405 && b.Caster != Id) RemoveBuff(b.Template, now);
        foreach (var actor in Arena.Actors.Where(a => a.Info.Summon is null)) actor.Kit.TargetCleansed(this, now);
    }
    internal bool DefenseBuff(int template)
    {
        var row = Arena.Data.Row("BuffTemplate_table", ("nBuffId", template));
        return row.Int("nEffectType") == 201 && row.Int("nTypeParam") is 2 or 6 or 7 && D(row.Text("fEffectValA")) > 0 ||
            new[] { 350302, 367406, 368302, 314101, 383323, 381307, 331224, 363309, 304302, 304312, 307303, 323122, 321302, 322214,
                322305, 338105, 338306, 364303, 365403, 380147, 380401, 311312, 347104, 347303, 339204, 339113, 318202, 336401, 336503,
                344110, 344113, 335315, 8190103, 8190421, 8190422, 356112 }.Contains(template) ||
            template is >= 328231 and <= 328235 or >= 316311 and <= 316314 or >= 316321 and <= 316324 or >= 316331 and <= 316334;
    }
    internal void StripDefenses(long now)
    { foreach (var buff in Buffs.All().Where(b => DefenseBuff(b.Template)).ToArray()) RemoveBuff(buff.Template, now); Kit.DefensesStripped(now); }
    internal void ExpireStatLoans(long now)
    {
        if (StatLoans.Count == 0) return;
        foreach (var key in StatLoans.Where(p => p.Value.End <= now).Select(p => p.Key).ToArray()) StatLoans.Remove(key);
    }
    public void SyncSpeed(long now)
    {
        if (Info.Summon is not null && Info.Robot?.Role != SourceRobotRole.Mascot) return;
        int speed = Speed(now);
        if (speed != _lastSpeed)
        {
            _lastSpeed = speed;
            if (speed == 0 && Alive)
            {
                if (!Arena.Controls.Types(ControlState(), now).Contains(45)) { Buff(50353, now); _speedLock = Buffs.Get(50353, now)?.Instance; }
                var pos = PositionAt(now); var motion = Motion;
                if (motion.HasValue && motion.Value.Kind == 0 && ForcedUntil > now && motion.Value.End > now) pos = StopPosition(now);
                Arena.Emit(new PositionFact(Id, pos));
                if (motion.HasValue && motion.Value.Kind != 0 && motion.Value.End > now)
                {
                    var m = motion.Value; int velocity = Math.Max(1, checked((int)Math.Round(SourceBattleMap.Distance(m.Start, m.Destination) * 1000 / Math.Max(1, m.End - m.Begin), MidpointRounding.ToEven)));
                    Arena.Emit(new PositionFact(Id, m.Destination, velocity, m.Kind));
                }
                else if (motion.HasValue) { Position = pos; Motion = null; }
            }
            Arena.Emit(new AttributeFact(Info.AccountId, 1, speed));
        }
        if (speed > 0 && _speedLock.HasValue && (!Motion.HasValue || Motion.Value.End <= now))
        { int instance = _speedLock.Value; _speedLock = null; if (Buffs.GetRaw(50353)?.Instance == instance) RemoveBuff(50353, now); }
        int interval = FireInterval(now); if (interval != _lastInterval) { _lastInterval = interval; Arena.Emit(new AttributeFact(Info.AccountId, 4, interval)); }
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(string.IsNullOrEmpty(value) ? "0" : value);
    private DamageParticipant DamageState(long now, string school = "", bool periodic = false) => new()
    {
        Id = Id,
        TankId = Info.TankId,
        Hp = Hp,
        MaxHp = MaxHp,
        Mp = Mp,
        Buffs = Buffs.Active(now).Select(b => b.Template).ToHashSet(),
        Stacks = Buffs.Active(now).ToDictionary(b => b.Template, b => b.Stacks),
        Sources = Buffs.Active(now).ToDictionary(b => b.Template, b => b.Caster),
        Armor = Stat("iArmor", now),
        EnergyArmor = Stat("iEgArmor", now),
        Penetration = Stat("iCentesis", now),
        EnergyPenetration = Stat("iEgCtsis", now),
        PercentPenetration = Kit.PercentPenetration(Arena.Controls.AttributeBonus(ControlState(), PercentPenAttrs, now, CrystalBonus(34)), now),
        DamageImmune = Immune || Kit.DamageImmune(school, now, periodic),
        PveArmorConstant = Kit.PveArmorConstant,
        SkillDamageMultiplier = Info.MapNpc?.SkillDamageMultiplier ?? 1,
        EscortedBombCart = Kit is SourceBombCartKit cart && cart.Escorted(now),
        PortalSafeUntil = PortalSafeUntil,
        SpawnSafeUntil = SpawnSafeUntil,
        BurningCount = Kit.BurningCount(now)
    };
    public bool Damage(SourceActorState target, SourceDecimal raw, long now, string school = "physical", bool basic = false, SourceDecimal lifesteal = default,
        bool reflected = false, ActorLife? sourceLife = null, string? attackKey = null, bool criticalDisplay = false, SourceDecimal? attackerAttack = null, bool periodic = false, bool criticalHandled = false, bool ignoreArmor = false, bool crystalVamp = true, bool ignoreReductions = false, SourceDecimal hpSwapLoss = default, SourceDecimal? resolvedDamage = null, SourceDecimal? percentPenetration = null, ActorLife? creditOverride = null, bool allowFriendly = false)
    {
        if (Arena.Match?.Finished == true || !target.Alive || target.Stasis || !allowFriendly && (target.Info.MapNpc is not null || target.Info.Objective?.Kind is SourceObjectiveKind.Totem or SourceObjectiveKind.Energy or SourceObjectiveKind.BombCart) && target.Camp == Camp) return false;
        if (BorrowExecution is { } borrow) { sourceLife ??= new(Id, borrow.Generation); criticalDisplay = false; if (borrow.TankId is 10000033 or 10000074 || Generation != borrow.Generation) lifesteal = 0; if (borrow.TankId == 10000044) basic = true; if (borrow.TankId == 10000095 && basic && HasBuff(370207, now)) raw /= 2; }
        raw = Kit.OutgoingRaw(target, raw, basic, school, now);
        attackKey ??= Arena.DamageContext?.ObjectId == Id ? Arena.DamageContextKey : null;
        bool crit = false; var chance = CrystalBonus(27);
        if (basic && school != "true" && !reflected && !criticalHandled && chance > 0)
        {
            attackKey ??= $"{Id}:{Arena.NewId(2)}";
            if (!_critical.TryGetValue(attackKey, out crit)) _critical[attackKey] = crit = Arena.Random() < double.Parse(SourceDecimal.Min(1, chance).ToString(), CultureInfo.InvariantCulture);
        }
        var sourceState = DamageState(now); var capturedPen = percentPenetration ?? (Arena.CurrentFlight?.Owner == this ? Arena.CurrentFlight.KakashiPen : null); if (capturedPen.HasValue) sourceState = sourceState with { PercentPenetration = Arena.Controls.AttributeBonus(ControlState(), new HashSet<int> { 34 }, now, CrystalBonus(34)) + capturedPen.Value };
        var amount = SourceCombatMath.Damage(raw, SourceDamageConditions.Options(sourceState, target.DamageState(now, school, periodic), school, basic, now, critical: crit, periodic: periodic, ignoreArmor: ignoreArmor, ignoreReductions: ignoreReductions, inverseArmor: Kit.InverseArmorSchool(school, basic, now)));
        amount = SourceDecimal.Max(0, amount - hpSwapLoss);
        if (resolvedDamage.HasValue) amount = SourceDamageConditions.Immune(target.DamageState(now, school, periodic), school, now, periodic) ? 0 : resolvedDamage.Value;
        if (!resolvedDamage.HasValue && !basic && target.HasBuff(416313, now)) { target.RestoreHp(amount, now); return false; }
        var origin = sourceLife ?? (Arena.DamageContext?.ObjectId == Id ? Arena.DamageContext : null) ?? Life;
        if (amount > 0) Kit.Combat(origin, now);
        attackKey ??= Arena.DamageContext?.ObjectId == Id ? Arena.DamageContextKey : null;
        attackKey ??= $"{Id}:{Arena.NewId(2)}";
        if (!resolvedDamage.HasValue) amount = target.Kit.LimitHit(attackKey, amount, now);
        if (amount > 0 && target.Info.MapNpc is { } obstacle && SourceMapObjectKit.Ordinary(obstacle)) amount = target.MaxHp / 4;
        if (!resolvedDamage.HasValue && target.Kit.BlockIncomingHit(this, attackKey, amount, basic, periodic, now)) return false;
        if (amount > 0 && basic && target.HasBuff(30101, now) && target.MapShieldHits > 0 && !HasBuff(30102, now)) { target.MapShieldHits--; if (target.MapShieldHits == 0) target.RemoveBuff(30101, now); return false; }
        if (!resolvedDamage.HasValue) amount = target.Kit.RedirectDamage(amount, school, now);
        var floor = SourceDecimal.Min(target.Hp, SourceDecimal.Max(target.Kit.DamageFloor, target.HasBuff(359301, now) ? 1 : 0));
        var hit = SourceCombatMath.ApplyDamage(amount, target.Hp, target.Shields, school, now, floor);
        hit = target.Kit.DeferHit(hit, this, origin, now, resolvedDamage.HasValue);
        if (target.Kit.PreventLethalHit(hit, now)) return false;
        var old = target.Shields; target.Shields = hit.Shields;
        if (target.AthenaShield is { } grant && target.HasBuff(359201, now))
        {
            var absorbed = old.Where(s => s.Id == "359201" && s.ExpiresMs > now).Aggregate((SourceDecimal)0, (sum, s) => sum + s.Remaining) - hit.Shields.Where(s => s.Id == "359201").Aggregate((SourceDecimal)0, (sum, s) => sum + s.Remaining);
            var owner = Arena.Actor(grant.Owner.ObjectId);
            if (absorbed > 0 && owner?.Alive == true && owner.Life == grant.Owner && owner.Kit is AthenaSourceKit athena)
            { grant.Absorbed += absorbed; int count = (int)(grant.Absorbed / grant.Step).TruncateInt64(); grant.Absorbed -= count * grant.Step; if (count > 0) athena.Resource(15 * count); }
        }
        bool wasAlive = target.Alive;
        var previousCredit = target._damageCredit; target._damageCredit = hit.HpLoss > 0 ? creditOverride ?? origin : null;
        try { target.CommitHp(hit.HpAfter, now, creditOverride?.ObjectId ?? Id, (crit || criticalDisplay) && school != "true" && !reflected); }
        finally { target._damageCredit = previousCredit; }
        if (hit.HpLoss > 0 && target.HasBuff(358902, now)) target.RemoveBuff(358902, now);
        if (hit.Potential > 0 && target.Buffs.Get(389202, now) is { } sleep && now - sleep.Started >= 1000) { target.RemoveBuff(389202, now); target.RemoveBuff(389203, now); }
        if (!old.SequenceEqual(target.Shields)) target.EmitShield(now);
        foreach (string id in hit.Broken)
        { int template = int.Parse(id, CultureInfo.InvariantCulture); target.RemoveBuff(template, now); target.Kit.ShieldBroken(template, now); }
        var vamp = lifesteal + Kit.ExtraLifesteal(basic, origin, now) + (crystalVamp && !reflected && !resolvedDamage.HasValue && Camp != target.Camp ? CrystalBonus(basic ? 28 : 29) : 0);
        if (vamp != 0) RestoreHp(hit.HpLoss * vamp, now);
        target.Kit.DamageReceived(this, hit, school, reflected, attackerAttack ?? Stat("iAttack", now), now);
        if (!basic) target.Kit.SkillDamageReceived(this, hit, now);
        if (basic && hit.HpLoss > 0) target.Kit.BasicDamageReceived(this, hit, now);
        Kit.AfterDamage(target, origin, hit.HpLoss > 0, basic, reflected, now);
        if (wasAlive && !target.Alive && target.Info.MapNpc is null) Kit.Killed(target, origin, now);
        foreach (var actor in Arena.Actors.ToArray()) actor.Kit.Emergency(now);
        return hit.HpLoss > 0;
    }
    private void CommitHp(SourceDecimal hp, long now, int credit, bool critical = false)
    {
        if (Arena.Match?.Finished == true || Info.MapNpc is not null && !Alive) return;
        hp = Kit.HealthBeforeCommit(hp, now);
        if (Hp > 0 && hp == 0 && Kit.InterceptLethal(now)) return;
        var before = Hp; Hp = SourceDecimal.Min(MaxHp, hp.Quantize());
        if (before > 0 && Hp == 0 && Info.MapNpc is null) Kit.BeforeDeath(now);
        Arena.Emit(new HpFact(Id, checked((int)Hp.CeilingInt64()), checked((int)(Hp.CeilingInt64() - before.CeilingInt64())), credit, critical));
        Arena.Match?.HealthCommitted(this, before, _damageCredit, now);
        if (before <= 0 || Hp != 0) return;
        if (Info.MapNpc is not null) { SourceBattleLevels.RewardDeath(this, now); if (!Info.MapNpc.Base) Arena.Emit(new ObjectRemovedFact((uint)Id, true)); Kit.DeathCommitted(now); return; }
        SourceBattleLevels.RewardDeath(this, now);
        MapAmmo = null; MapShieldHits = 0;
        Position = PositionAt(now); Motion = null; Kit.Interrupt(now);
        foreach (var b in Buffs.All()) Arena.Emit(new BuffRemovedFact(Id, (uint)b.Instance));
        Buffs.ClearOnDeath(); Kit.Died(now);
        foreach (var actor in Arena.Actors.ToArray()) actor.Kit.TargetDied(this, now);
        Shields = []; AthenaShield = null; EmitShield(now);
        Arena.Match?.Died(this, _damageCredit, now);
        int? delay = Arena.Match is null ? 2000 : Arena.Match.RespawnDelay(this, now);
        if (delay.HasValue) Arena.Schedule(now + delay.Value, new RespawnEvent(Life));
        if (Info.Summon is null && delay.HasValue) Arena.Emit(new DeathDelayFact(Info.AccountId, delay.Value));
        else if (Info.Summon is not null) Arena.Emit(new ObjectRemovedFact((uint)Id, true));
        Kit.DeathCommitted(now);
    }
    internal void EnvironmentHit(SourceDecimal amount, long now)
    {
        if (!Alive || Stasis || SourceDamageConditions.Immune(DamageState(now, "true", true), "true", now, true)) return;
        var hit = SourceCombatMath.ApplyDamage(amount, Hp, Shields, "true", now, SourceDecimal.Min(Hp, SourceDecimal.Max(Kit.DamageFloor, HasBuff(359301, now) ? 1 : 0)));
        if (Kit.PreventLethalHit(hit, now)) return; var old = Shields; Shields = hit.Shields; _damageCredit = null; CommitHp(hit.HpAfter, now, Id); if (!old.SequenceEqual(Shields)) EmitShield(now); foreach (string id in hit.Broken) { int t = int.Parse(id, CultureInfo.InvariantCulture); RemoveBuff(t, now); Kit.ShieldBroken(t, now); }
    }
    internal void SetHealthPool(SourceDecimal maximum, SourceDecimal hp, long now, bool emitHp = true)
    {
        MaxHp = maximum; Arena.Emit(new AttributeFact(Info.AccountId, 3, checked((int)MaxHp.CeilingInt64())));
        if (emitHp) { Hp = hp; Arena.Emit(new HpFact(Id, checked((int)Hp.CeilingInt64()), 0, Id)); }
    }
    internal void DespawnMapObject(long now)
    { if (Info.MapNpc is null) throw new InvalidOperationException("Thiếu vật thể map."); Hp = 0; Motion = null; Arena.Emit(new ObjectRemovedFact((uint)Id, false)); }
    internal void DespawnSummon(long now)
    { if (Info.Summon is null) throw new InvalidOperationException("Only a summon may despawn silently"); if (!Alive) return; Position = PositionAt(now); Motion = null; Hp = 0; foreach (var b in Buffs.All().ToArray()) RemoveBuff(b.Template, now); Arena.Emit(new ObjectRemovedFact((uint)Id, false)); Arena.Schedule(now + 2000, new RespawnEvent(Life)); }
    internal void RestoreObjective(long now)
    { Generation++; Hp = MaxHp; Position = Info.Spawn; Motion = null; ForcedUntil = 0; _damageCredit = null; _lastSpeed=(int)BaseStat("iSpeed").TruncateInt64(); _speedLock=null; }
    internal void SetSummonHealth(SourceDecimal hp) { if (Info.Summon is null) throw new InvalidOperationException("Only newly constructed summon health may be initialized"); Hp = SourceDecimal.Min(MaxHp, hp); }
    internal void CommitFormHealth(SourceDecimal hp, long now) => CommitHp(hp, now, Id);
    internal void AdoptShields(IReadOnlyList<SourceShield> shields, long now) { Shields = shields; EmitShield(now); }
    internal void CommitExternalHealth(SourceDecimal hp, long now, int credit) => CommitHp(hp, now, credit);
    public void RestoreHp(SourceDecimal amount, long now)
    {
        if (!Alive || Stasis || Kit.HealingSuppressed || HasBuff(510610, now)) return;
        amount = Kit.AdjustHealing(amount, now);
        if (HasBuff(510901, now)) amount *= D("1.3");
        int[] wounds = [.. Enumerable.Range(343111, 10), 364102, 364105, 364106, 364107, 334111, 368102, 368311, 305100, 305101, 305102, 305301, .. Enumerable.Range(380121, 5)];
        var poison = wounds.Any(t => HasBuff(t, now)) ? D(".3") : 0;
        var rate = Arena.Controls.AttributeBonus(ControlState(), new HashSet<int> { 21 }, now, CrystalBonus(21)) + Kit.HealingBonus(now);
        var result = SourceCombatMath.Heal(amount * SourceDecimal.Max(0, 1 + rate), Hp, MaxHp, wounds: [poison]);
        if (Kit.DeferHealing(result.Potential, now)) return;
        if (result.Effective != 0) CommitHp(result.HpAfter, now, Id);
    }
    public void AddShield(int template, SourceDecimal amount, long now, SourceActorState? caster = null, int? duration = null)
    {
        if (BorrowExecution?.TankId == 10000109 && template == 384111) return;
        if (!Alive || Stasis || Kit.ShieldsSuppressed || HasBuff(382213, now)) return;
        foreach (int b in new[] { 321114, 375309, 376421, 356322 }) if (HasBuff(b, now)) amount *= D(".5");
        if (HasBuff(361112, now)) amount *= D(".7"); int version = Buffs.Version(template);
        (caster ?? this).Buff(template, now, this, duration); if (Buffs.Version(template) == version) return;
        var buff = Buffs.GetRaw(template)!; Shields = Shields.Where(s => s.Id != template.ToString(CultureInfo.InvariantCulture))
            .Append(new(template.ToString(CultureInfo.InvariantCulture), amount.Quantize(), ExpiresMs: buff.End)).ToArray(); EmitShield(now);
    }
    private void EmitShield(long now) => Arena.Emit(new ShieldFact(Id, checked((int)Shields.Where(s => s.ExpiresMs > now).Aggregate((SourceDecimal)0, (sum, s) => sum + s.Remaining).CeilingInt64())));
    internal void DecayShield(int template, SourceDecimal amount, long now)
    {
        string id = template.ToString(CultureInfo.InvariantCulture); var shield = Shields.FirstOrDefault(s => s.Id == id); if (shield is null) return;
        var remaining = SourceDecimal.Max(0, shield.Remaining - amount).Quantize();
        if (remaining == 0) RemoveBuff(template, now);
        else Shields = Shields.Select(s => ReferenceEquals(s, shield) ? s with { Remaining = remaining } : s).ToArray();
        EmitShield(now); if (remaining != 0) SyncSpeed(now);
    }
    internal SourceDecimal ConvertShield(int template, SourceDecimal amount, long now, bool quantize = false)
    {
        string id = template.ToString(CultureInfo.InvariantCulture); var shield = Shields.FirstOrDefault(s => s.Id == id && s.ExpiresMs >= now); if (shield is null) return 0;
        amount = SourceDecimal.Min(shield.Remaining, amount);
        Shields = Shields.Select(s => ReferenceEquals(s, shield) ? s with { Remaining = quantize ? (s.Remaining - amount).Quantize() : s.Remaining - amount } : s).ToArray(); EmitShield(now); return amount;
    }
    public void Respawn(ActorLife life, long now)
    {
        if (Kit.Respawn(life, now)) return;
        if (Info.Summon is not null) { if (!Arena.RetireSummon(this)) Arena.Schedule(now + 1000, new RespawnEvent(Life)); return; }
        if (life != Life || Alive || !InRoom) return; Generation++; Hp = MaxHp; Position = Arena.Match is null ? Info.Spawn : Arena.Map.Spawn(Camp, Info.SpawnIndex, respawn: true); Motion = null; ForcedUntil = 0;
        if (Arena.Match is not null) { SpawnSafeUntil = now + 2000; Mp = checked((int)BaseStat("iMp").TruncateInt64()); }
        _lastSpeed = checked((int)_stats["iSpeed"].TruncateInt64());
        if (Arena.Match is SourcePkController pk) pk.ApplyActorMapBonuses(this, now);
        Arena.Emit(new ActorRespawnFact(View(now)));
        foreach (int slot in Cooldowns.Keys) Arena.Emit(new CooldownFact(Id, Kit.Status(slot, now))); Kit.Spawn(now);
    }
    public void Regenerate(long now)
    {
        var amount = (Info.Crystals ?? []).Where(a => a.Attribute == 26 && a.ValueType == 1).Aggregate((SourceDecimal)0, (sum, a) => sum + a.Value);
        if (amount == 0) return; if (!Alive || Stasis) { _regenAt = now + 5000; return; }
        while (_regenAt <= now) { RestoreHp(amount, _regenAt); _regenAt += 5000; }
    }
}
