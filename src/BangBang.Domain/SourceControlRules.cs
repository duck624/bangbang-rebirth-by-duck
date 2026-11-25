using System.Globalization;

namespace BangBang.Domain;

public sealed record SourceControlState
{
    public required int ActorId { get; init; }
    public required int TankId { get; init; }
    public int MapId { get; init; } = 19;
    public required SourceBuffLedger Buffs { get; init; }
    public bool Alive { get; init; } = true;
    public bool Stasis { get; init; }
    public bool DraculaRitual { get; init; }
    public bool CaoCaoHostage { get; init; }
    public bool WorldBossBeam { get; init; }
    public bool DoraTravel { get; init; }
    public int ForcedBasicActor { get; init; }
    public long ForcedUntil { get; init; }
    public int BaseSpeed { get; init; }
    public int BaseFireInterval { get; init; }
    public SourceDecimal CrystalSpeedBonus { get; init; }
    public SourceDecimal CrystalAttackSpeedBonus { get; init; }
    public SourceDecimal GuildSpeedFactor { get; init; } = 1;
    public SourceDecimal GuildAttackSpeedFactor { get; init; } = 1;
    public bool PveNpc { get; init; }
    // Explicit source facts supplied by the PvE controller, not inferred from matching art names.
    internal static readonly IReadOnlySet<int> EmptyIntSet = new HashSet<int>();
    public IReadOnlySet<int> LocalDookuSlowCasters { get; init; } = EmptyIntSet;
    public IReadOnlySet<int> NuclearPveCasters { get; init; } = EmptyIntSet;
}

/// <summary>Pure common TankActions control/speed policy. Kit-specific overrides still execute separately.</summary>
public sealed class SourceControlRules(SourceCombatData data)
{
    private static readonly HashSet<int> AttackSpeedAttr = [10];
    private static readonly SourceDecimal MinFireDenominator = SourceDecimal.Parse(".01");
    private static readonly HashSet<int> ExcludedAttributeBuffs =
    [
        416412, 416413, 416415, 416416, 388112, 336106, 344207, 358923,
        305110, 305111, 305112, 305314, 381203, 381204, 391103, 391104, 391105, 330122
    ];
    private static SourceDecimal D(string value) => SourceDecimal.Parse(string.IsNullOrEmpty(value) ? "0" : value);
    private SourceRow Row(int id) => data.Row("BuffTemplate_table", ("nBuffId", id));
    public IReadOnlySet<int> Types(SourceControlState state, long now)
    {
        var active = state.Buffs.Active(now);
        if (active.Count == 0) return SourceControlState.EmptyIntSet;
        var set = new HashSet<int>(active.Count);
        for (int i = 0; i < active.Count; i++) set.Add(data.BuffEffectType(active[i].Template));
        return set;
    }
    public bool Blocked(SourceControlState s, string action, long now)
    {
        if (s.WorldBossBeam || !s.Alive || s.Stasis || s.DraculaRitual || s.CaoCaoHostage) return true;
        var types = Types(s, now); bool forcedBasic = action == "attack" && s.ForcedBasicActor == s.ActorId;
        bool charm = forcedBasic ? s.Buffs.Active(now).Any(b => data.BuffEffectType(b.Template) == 62 && b.Template != 314304) : types.Contains(62);
        return types.Contains(30) || charm || action == "attack" && s.Buffs.Get(320311, now) is not null || action == "move" && (now < s.ForcedUntil || types.Contains(36));
    }
    public bool Sealed(SourceControlState s, int slot, long now)
    {
        if (s.WorldBossBeam || s.Stasis || s.DraculaRitual || s.CaoCaoHostage) return true;
        if (s.Buffs.Get(314303, now) is not null && !(slot == 0 && s.ForcedBasicActor == s.ActorId)) return true;
        int mask = slot switch { 0 => 1, 1 => 2, 2 => 4, 10 => 8, 4 => 16, _ => 0 };
        var active = s.Buffs.Active(now);
        for (int i = 0; i < active.Count; i++)
        {
            var b = active[i];
            int effect = data.BuffEffectType(b.Template);
            if (mask != 0 && (effect == 66 || effect == 35 && slot != 0))
            { int bits = Row(b.Template).Int("fEffectValB"); if (bits == 0 || (bits & mask) != 0) return true; }
        }
        return false;
    }
    public bool CcImmune(SourceControlState s, long now, bool slow = false) => s.DoraTravel || s.Buffs.Get(311313, now) is not null ||
        s.Buffs.Get(510711, now) is not null || !slow && Types(s, now).Contains(54);
    public int Speed(SourceControlState s, long now)
    {
        if (s.Stasis || s.DraculaRitual || s.CaoCaoHostage || Types(s, now).Contains(36)) return 0;
        double bonusSum = s.CrystalSpeedBonus == 0 ? 0d : double.Parse(s.CrystalSpeedBonus.ToString(), CultureInfo.InvariantCulture);
        double minSlow = 0d; bool hasSlow = false; double flat = 0;
        var active = s.Buffs.Active(now);
        for (int i = 0; i < active.Count; i++)
        {
            var b = active[i];
            int t = b.Template;
            if (t is >= 500101 and <= 508109 or >= 510801 and <= 510839) continue;
            if (t == 30106) { flat += 72; continue; }
            var row = Row(t);
            if (t == 50347 && s.LocalDookuSlowCasters.Contains(b.Caster) && row.Int("nEffectType") == 201 && row.Int("nTypeParam") == 11 && row.Int("iValType") == 1)
            { flat += double.Parse(row.Text("fEffectValA"), CultureInfo.InvariantCulture); continue; }
            if (t == 247 && s.PveNpc || t == 50311 && s.NuclearPveCasters.Contains(b.Caster)) { flat -= Math.Min(100, s.BaseSpeed); continue; }
            if (t is 391103 or 391104 or 391105 or 330122) continue;
            if (row.Int("nEffectType") != 201 || row.Int("nTypeParam") != 11 && t != 381203 || t == 358607) continue;
            double N(string key) => double.Parse(row.Text(key) is "" ? "0" : row.Text(key), CultureInfo.InvariantCulture);
            double value = N("fEffectValA") + N("iStackAdd") * (b.Stacks - 1);
            value = t switch { 310122 => -.4, 341212 => -.3 * Math.Min(2, b.Stacks), 384223 or 362107 => -.5, 350112 => .05 * b.Stacks, _ => value };
            if (t is not (362107 or 384223) && row.Text("fTimeEffectValA") != "" && row.Int("iCoolTime") > 0)
            { double changed = value + N("fTimeEffectValA") * ((now - b.Started) / row.Int("iCoolTime")); value = value > 0 ? Math.Max(0, changed) : Math.Min(0, changed); }
            if (value < 0) { if (!hasSlow || value < minSlow) { minSlow = value; hasSlow = true; } }
            else bonusSum += value;
        }
        double guildFactor = s.GuildSpeedFactor == 1 ? 1d : double.Parse(s.GuildSpeedFactor.ToString(), CultureInfo.InvariantCulture);
        double speed = Math.Max(0, s.BaseSpeed * Math.Max(0, 1 + bonusSum + (hasSlow ? minSlow : 0d)) + flat) * guildFactor;
        return checked((int)Math.Round(speed, MidpointRounding.ToEven));
    }
    public int FireInterval(SourceControlState s, long now)
    {
        var bonus = AttributeBonus(s, AttackSpeedAttr, now, s.CrystalAttackSpeedBonus);
        var denominator = SourceDecimal.Max(MinFireDenominator, (1 + bonus) * s.GuildAttackSpeedFactor);
        return checked((int)Math.Max(1, ((SourceDecimal)s.BaseFireInterval / denominator).RoundEvenInt64()));
    }
    public SourceDecimal AttributeBonus(SourceControlState s, IReadOnlySet<int> attributes, long now, SourceDecimal frozenBonus = default)
    {
        var value = frozenBonus;
        var active = s.Buffs.Active(now);
        for (int i = 0; i < active.Count; i++)
        {
            var b = active[i];
            int t = b.Template;
            if (s.MapId == 40002 && t is >= 483 and <= 489) continue;
            if (t is >= 500101 and <= 508109 or >= 510801 and <= 510839 || ExcludedAttributeBuffs.Contains(t)) continue;
            if (data.BuffEffectType(t) != 201) continue;
            var row = Row(t); int attr = t == 358607 ? 10 : row.Int("nTypeParam");
            if (!attributes.Contains(attr)) continue;
            var amount = D(row.Text("fEffectValA")) + D(row.Text("iStackAdd")) * (b.Stacks - 1);
            if (row.Text("fTimeEffectValA") != "" && row.Int("iCoolTime") > 0)
            { var changed = amount + D(row.Text("fTimeEffectValA")) * ((now - b.Started) / row.Int("iCoolTime")); amount = amount > 0 ? SourceDecimal.Max(0, changed) : SourceDecimal.Min(0, changed); }
            value += amount;
        }
        return value;
    }
}
