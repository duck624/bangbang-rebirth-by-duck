namespace BangBang.Domain;

public sealed class UnresolvedFormulaException(string message) : ArgumentException(message);
public sealed record SourceShield(string Id, SourceDecimal Remaining, string School = "all", long ExpiresMs = long.MaxValue);
public sealed record SourceHit(SourceDecimal Potential, SourceDecimal Absorbed, SourceDecimal HpLoss, SourceDecimal HpAfter,
    SourceDecimal Overkill, bool Killed, IReadOnlyList<SourceShield> Shields, IReadOnlyList<string> Broken);
public sealed record SourceHeal(SourceDecimal Potential, SourceDecimal Effective, SourceDecimal HpAfter, SourceDecimal Overheal);
public sealed record OwnedSourceSkin(string TankId, int Quality, bool Owned, bool ActivityValid);
public sealed record SourceSkinRow(string TankId, int ActiveType, int Row, string Kind, int Attribute = 0, int ValueType = 0,
    SourceDecimal Amount = default, string BuffId = "");
public sealed record SourceSkinBonus(IReadOnlyDictionary<int, SourceDecimal> Percent, IReadOnlyDictionary<int, SourceDecimal> Flat, IReadOnlyList<string> Buffs);
public sealed record SourceDamageOptions
{
    public required string School { get; init; }
    public SourceDecimal Armor { get; init; }
    public SourceDecimal ReductionPercent { get; init; }
    public SourceDecimal ReductionFlat { get; init; }
    public SourceDecimal PenetrationPercent { get; init; }
    public SourceDecimal PenetrationFlat { get; init; }
    public SourceDecimal SourceConditionMultiplier { get; init; } = 1;
    public SourceDecimal TargetClassMultiplier { get; init; } = 1;
    public SourceDecimal OutgoingBonus { get; init; }
    public SourceDecimal IncomingBonus { get; init; }
    public IReadOnlyList<SourceDecimal> Reductions { get; init; } = [];
    public bool Critical { get; init; }
    public bool CanCritical { get; init; }
    public SourceDecimal CriticalMultiplier { get; init; } = 2;
    public bool Immune { get; init; }
    public bool InverseArmor { get; init; }
    public SourceDecimal ArmorConstant { get; init; } = 300;
}
/// <summary>combat_math.py balance_v1_provisional. These are the supplied Python rules,
/// not a claim that the original commercial server was recovered.</summary>
public static class SourceCombatMath
{
    public static SourceDecimal Positive(SourceDecimal n, bool zero = true) => n < 0 || (!zero && n == 0) ? throw new ArgumentOutOfRangeException(nameof(n)) : n;
    public static SourceDecimal Fraction(SourceDecimal n) => n is var value && value >= 0 && value <= 1 ? n : throw new ArgumentOutOfRangeException(nameof(n));
    public static long Milliseconds(long n, bool positive = false) => n < (positive ? 1 : 0) ? throw new ArgumentOutOfRangeException(nameof(n)) : n;
    private static SourceDecimal Sum(IEnumerable<SourceDecimal>? values) => (values ?? []).Aggregate((SourceDecimal)0, (a, b) => a + b);
    public static SourceDecimal Stat(SourceDecimal basis, IEnumerable<SourceDecimal>? flatPre = null, IEnumerable<SourceDecimal>? percentAdd = null,
        IEnumerable<SourceDecimal>? multipliers = null, IEnumerable<SourceDecimal>? flatPost = null, SourceDecimal? lower = null, bool unclamped = false)
    {
        var value = (basis + Sum(flatPre)) * SourceDecimal.Max(0, 1 + Sum(percentAdd));
        foreach (var multiplier in multipliers ?? []) value *= Positive(multiplier);
        value += Sum(flatPost); return unclamped ? value : SourceDecimal.Max(lower ?? 0, value);
    }
    public static SourceDecimal EffectiveArmor(SourceDecimal armor, SourceDecimal reductionPercent = default, SourceDecimal reductionFlat = default,
        SourceDecimal penetrationPercent = default, SourceDecimal penetrationFlat = default)
    {
        var a = armor * (1 - Fraction(reductionPercent)) - Positive(reductionFlat);
        var pp = Fraction(penetrationPercent); var pf = Positive(penetrationFlat);
        return a < 0 ? a : SourceDecimal.Max(0, a * (1 - pp) - pf);
    }
    public static SourceDecimal ArmorMultiplier(SourceDecimal effective, SourceDecimal? armorConstant = null)
    { var k = Positive(armorConstant ?? 300, false); return effective >= 0 ? k / (k + effective) : 2 - k / (k - effective); }
    public static SourceDecimal Damage(SourceDecimal raw, SourceDamageOptions o)
    {
        if (o.School is not ("physical" or "energy" or "true")) throw new ArgumentException("Loại sát thương không hợp lệ.");
        Positive(raw); var k = Positive(o.ArmorConstant, false); var cm = Positive(o.CriticalMultiplier);
        if (cm < 1 || (o.Critical && (!o.CanCritical || o.School == "true"))) throw new ArgumentException("Đòn đánh không thể chí mạng.");
        var armor = EffectiveArmor(o.Armor, o.ReductionPercent, o.ReductionFlat, o.PenetrationPercent, o.PenetrationFlat);
        var reductions = o.Reductions.Select(Fraction).ToArray();
        var value = raw * Positive(o.SourceConditionMultiplier) * Positive(o.TargetClassMultiplier);
        var outgoing = SourceDecimal.Max(0, 1 + o.OutgoingBonus); var incoming = SourceDecimal.Max(0, 1 + o.IncomingBonus);
        if (o.Immune) return 0;
        if (o.School != "true")
        {
            value *= o.Critical ? cm : 1;
            var a = SourceDecimal.Max(0, EffectiveArmor(o.Armor, o.ReductionPercent, o.ReductionFlat));
            var factor = o.InverseArmor ? 1 + a / (k + a) : ArmorMultiplier(armor, k);
            value *= outgoing * factor * incoming;
            foreach (var reduction in reductions) value *= 1 - reduction;
        }
        return value.Quantize();
    }
    public static SourceHit ApplyDamage(SourceDecimal amount, SourceDecimal hp, IEnumerable<SourceShield>? shields, string school, long now = 0, SourceDecimal floor = default)
    {
        if (school is not ("physical" or "energy" or "true")) throw new ArgumentException("Loại sát thương không hợp lệ.");
        Milliseconds(now); var potential = Positive(amount).Quantize(); var health = Positive(hp).Quantize(); floor = Positive(floor).Quantize();
        if (health > 0 && floor > health) throw new ArgumentException("Mức máu tối thiểu không thể làm tăng máu hiện tại.");
        var remaining = new Dictionary<string, SourceShield>(StringComparer.Ordinal); var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in shields ?? [])
        {
            if (string.IsNullOrEmpty(s.Id) || !seen.Add(s.Id) || s.School is not ("all" or "physical" or "energy" or "true")) throw new ArgumentException("Khiên không hợp lệ hoặc trùng mã.");
            Milliseconds(s.ExpiresMs); var value = Positive(s.Remaining).Quantize();
            if (s.ExpiresMs > now && value > 0) remaining.Add(s.Id, s with { Remaining = value });
        }
        if (health == 0) return new(potential, 0, 0, health, 0, false, remaining.Values.ToArray(), []);
        var matching = remaining.Values.Where(s => s.School == "all" || s.School == school).OrderBy(s => s.School == "all").ThenBy(s => s.ExpiresMs).ThenBy(s => s.Id, StringComparer.Ordinal).ToArray();
        var left = potential; SourceDecimal absorbed = 0; var broken = new List<string>();
        foreach (var s in matching)
        {
            var used = SourceDecimal.Min(s.Remaining, left); left -= used; absorbed += used; var after = s.Remaining - used;
            if (after == 0 && used > 0) { broken.Add(s.Id); remaining.Remove(s.Id); }
            else remaining[s.Id] = s with { Remaining = after };
            if (left == 0) break;
        }
        var lost = SourceDecimal.Min(left, SourceDecimal.Max(0, health - floor)); var hpAfter = health - lost;
        return new(potential, absorbed, lost, hpAfter, left - lost, hpAfter == 0 && health > 0, remaining.Values.ToArray(), broken);
    }
    public static SourceHeal Heal(SourceDecimal raw, SourceDecimal hp, SourceDecimal maxHp, SourceDecimal outgoing = default, SourceDecimal incoming = default, IEnumerable<SourceDecimal>? wounds = null)
    {
        var amount = Positive(raw); var current = Positive(hp).Quantize(); var maximum = Positive(maxHp, false).Quantize();
        if (maximum <= 0 || current > maximum) throw new ArgumentException("Trạng thái máu không hợp lệ.");
        amount *= SourceDecimal.Max(0, 1 + outgoing) * SourceDecimal.Max(0, 1 + incoming);
        foreach (var wound in wounds ?? []) amount *= 1 - Fraction(wound);
        amount = amount.Quantize(); var effective = current > 0 ? SourceDecimal.Min(amount, maximum - current) : 0;
        return new(amount, effective, current + effective, amount - effective);
    }
    public static SourceDecimal HealConversion(SourceDecimal hpLoss, SourceDecimal ratio) => Positive(hpLoss) * Positive(ratio);
    public static SourceDecimal HpAfterMaxChange(SourceDecimal hp, SourceDecimal oldMax, SourceDecimal newMax)
    {
        Positive(hp); Positive(oldMax, false); Positive(newMax, false); if (hp > oldMax) throw new ArgumentException("Máu vượt giới hạn cũ.");
        return SourceDecimal.Min(newMax.Quantize(), (hp / oldMax * newMax).Quantize());
    }
    public static (SourceDecimal A, SourceDecimal B) AtomicRatioSwap(SourceDecimal a, SourceDecimal maxA, SourceDecimal b, SourceDecimal maxB)
    {
        Positive(a, false); Positive(maxA, false); Positive(b, false); Positive(maxB, false);
        if (a > maxA || b > maxB) throw new ArgumentException("Máu vượt giới hạn.");
        return (SourceDecimal.Min(maxA.Quantize(), SourceDecimal.Max(SourceDecimal.Min(1, maxA), (b / maxB * maxA).Quantize())),
            SourceDecimal.Min(maxB.Quantize(), SourceDecimal.Max(SourceDecimal.Min(1, maxB), (a / maxA * maxB).Quantize())));
    }
    public static IReadOnlyList<SourceDecimal> SplitTotal(SourceDecimal total, int count)
    {
        if (count is < 1 or > 100000) throw new ArgumentOutOfRangeException(nameof(count));
        var units = Positive(total).MilliUnits();
        return Enumerable.Range(0, count).Select(i => SourceDecimal.FromInteger(units / count + (i < units % count ? 1 : 0)) * SourceDecimal.Parse(".001")).ToArray();
    }
    public static IReadOnlyList<long> TickOffsets(long duration, long interval, bool immediate = false)
    {
        Milliseconds(duration); Milliseconds(interval, true); if (duration / interval > 100000) throw new ArgumentOutOfRangeException(nameof(duration));
        var result = new List<long>(); if (immediate) result.Add(0); for (long i = 1; i <= duration / interval; i++) result.Add(checked(i * interval)); return result;
    }
    public static long Cooldown(long basis, IEnumerable<SourceDecimal>? bonuses = null)
    { Milliseconds(basis); var cdr = SourceDecimal.Min(SourceDecimal.Parse(".50"), SourceDecimal.Max(0, Sum(bonuses))); return ((SourceDecimal)basis * (1 - cdr)).CeilingInt64(); }
    public static long FireInterval(long basis, IEnumerable<SourceDecimal>? bonuses = null)
    { Milliseconds(basis, true); var factor = SourceDecimal.Min(3, SourceDecimal.Max(SourceDecimal.Parse(".25"), 1 + Sum(bonuses))); return Math.Max(1, ((SourceDecimal)basis / factor).CeilingInt64()); }
    public static long ReduceFlat(long remaining, long amount) => Math.Max(0, Milliseconds(remaining) - Milliseconds(amount));
    public static long ReducePercent(long remaining, SourceDecimal ratio, string basis, long? baseMs = null)
    {
        Milliseconds(remaining); Fraction(ratio); long b = basis == "remaining" ? remaining : basis == "base" && baseMs.HasValue ? Milliseconds(baseMs.Value)
            : throw new UnresolvedFormulaException("Cần xác định giảm theo hồi chiêu gốc hay thời gian còn lại.");
        return SourceDecimal.Max(0, remaining - (SourceDecimal)b * ratio).CeilingInt64();
    }
    public static IReadOnlySet<int> ActiveSkinTypes(string tank, IEnumerable<OwnedSourceSkin> skins)
    {
        var q = skins.Where(s => s.TankId == tank && s.Owned && s.ActivityValid && s.Quality is 2 or 3 or 4 or 5).Select(s => s.Quality).ToHashSet();
        var active = q.Select(value => value - 1).ToHashSet(); if (q.Count >= 1) active.Add(11); if (q.Count >= 2) active.Add(12);
        if (q.Count >= 3 && q.Contains(5)) active.Add(13); if (q.Count == 4) active.Add(14); return active;
    }
    public static SourceSkinBonus SkinBonuses(string tank, IEnumerable<int> activeTypes, IEnumerable<SourceSkinRow> rows)
    {
        var active = activeTypes.ToHashSet(); var seen = new HashSet<int>(); var buffs = new HashSet<string>(StringComparer.Ordinal);
        var percent = new Dictionary<int, SourceDecimal>(); var flat = new Dictionary<int, SourceDecimal>();
        foreach (var row in rows.Where(r => r.TankId == tank && active.Contains(r.ActiveType)))
        {
            if (!seen.Add(row.Row)) throw new ArgumentException("Không thể tính trùng dòng chỉ số skin.");
            if (row.Kind == "born_buff_reference") buffs.Add(row.BuffId);
            else if (row.Kind == "stat_modifier")
            {
                var bucket = row.ValueType == 1 ? flat : row.ValueType == 2 ? percent : throw new UnresolvedFormulaException("Chưa xác định kiểu chỉ số skin.");
                bucket[row.Attribute] = bucket.GetValueOrDefault(row.Attribute) + row.Amount;
            }
            else throw new UnresolvedFormulaException("Nhánh kích hoạt skin chưa có bộ xử lý được đối chiếu.");
        }
        return new(percent, flat, buffs.Order(StringComparer.Ordinal).ToArray());
    }
}
public sealed record SourceCharges
{
    public int Maximum { get; }
    public int Available { get; }
    public long RechargeMs { get; }
    public long? RemainingMs { get; }
    public long GapMs { get; }
    public SourceCharges(int maximum, int available, long rechargeMs, long? remainingMs = null, long gapMs = 0)
    {
        if (maximum < 1 || available < 0 || available > maximum || (available == maximum ? remainingMs is not null : remainingMs is null)) throw new ArgumentException("Số lần tích trữ không hợp lệ.");
        SourceCombatMath.Milliseconds(rechargeMs, true); SourceCombatMath.Milliseconds(gapMs); if (remainingMs is not null) SourceCombatMath.Milliseconds(remainingMs.Value, true);
        Maximum = maximum; Available = available; RechargeMs = rechargeMs; RemainingMs = remainingMs; GapMs = gapMs;
    }
    public SourceCharges Spend(long gap)
    {
        SourceCombatMath.Milliseconds(gap); if (Available == 0 || GapMs > 0) throw new InvalidOperationException("Skill chưa sẵn sàng.");
        return new(Maximum, Available - 1, RechargeMs, Available == Maximum ? RechargeMs : RemainingMs, gap);
    }
    public SourceCharges Advance(long elapsed)
    {
        long dt = SourceCombatMath.Milliseconds(elapsed), gap = Math.Max(0, GapMs - dt); int available = Available; long? timer = RemainingMs;
        while (available < Maximum && timer.HasValue && dt >= timer.Value)
        { dt -= timer.Value; available++; timer = available < Maximum ? RechargeMs : null; }
        if (timer.HasValue) timer -= dt; return new(Maximum, available, RechargeMs, timer, gap);
    }
    public SourceCharges Reset(bool clearGap) => new(Maximum, Maximum, RechargeMs, null, clearGap ? 0 : GapMs);
}
