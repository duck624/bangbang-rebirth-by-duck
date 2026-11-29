namespace BangBang.Domain;

public sealed record SourcePveGradingProfile(int MapId, int RequestedMapId, int Difficulty,
    long HelperPower, long RecommendedPower, int TargetSeconds)
{
    public void Validate()
    {
        var request = SourcePveCatalog.Resolve(RequestedMapId);
        if (request.LayoutId != MapId || request.Difficulty != Difficulty || HelperPower is < 0 or > uint.MaxValue ||
            RecommendedPower is < 1 or > uint.MaxValue || TargetSeconds is < 1 or > 900)
            throw new ArgumentException("Hồ sơ đánh giá phụ bản không hợp lệ.");
    }
    public static SourcePveGradingProfile Freeze(SourcePveBalance balance, long helperPower, int nativePassSeconds)
    {
        if (nativePassSeconds <= 0) throw new ArgumentException("Thời gian gợi ý của map không hợp lệ.");
        var profile = new SourcePveGradingProfile(balance.Request.LayoutId, balance.Request.RequestId,
            balance.Request.Difficulty, helperPower, balance.RecommendedPower, Math.Clamp(nativePassSeconds, 180, 360));
        profile.Validate(); return profile;
    }
}
public sealed record SourcePveGrades(IReadOnlyList<int> Grades, int Points, bool EligibleSss,
    int HelperPoints, int HarmPoints, int DeadPoints, int TimePoints, SourceDecimal Damage, SourceDecimal TotalHp);

/// <summary>Luật đánh giá M29 offline từ pve_scoring.py, không phải công thức server thương mại.</summary>
public static class SourcePveGrading
{
    public static SourcePveGrades Evaluate(SourcePveGradingProfile profile, bool won,
        SourceDecimal damage, SourceDecimal totalHp, int deaths, int elapsedSeconds)
    {
        profile.Validate();
        if (damage < 0 || totalHp < 0 || deaths < 0 || elapsedSeconds < 0)
            throw new ArgumentException("Số liệu đánh giá phụ bản không hợp lệ.");
        damage = SourceDecimal.Min(damage, totalHp);
        (int Grade, int Points) helper = profile.HelperPower == 0 ? (3, 0) :
            new (int Percent, int Grade, int Points)[] { (125, 7, 20), (100, 6, 18), (80, 5, 14), (50, 4, 10), (0, 3, 5) }
            .Where(r => profile.HelperPower * 100 >= profile.RecommendedPower * r.Percent).Select(r => (r.Grade, r.Points)).First();
        var harm = new (int Percent, int Grade, int Points)[] { (85, 5, 35), (65, 4, 25), (0, 3, 10) }
            .First(r => totalHp > 0 && damage * 100 >= totalHp * r.Percent || r.Percent == 0);
        (int Grade, int Points) dead = deaths == 0 ? (5, 25) : deaths == 1 ? (4, 12) : (3, 0);
        (int Grade, int Points) time = new (int Percent, int Grade, int Points)[] { (100, 5, 20), (150, 4, 16), (200, 3, 8) }
            .Where(r => (long)elapsedSeconds * 100 <= (long)profile.TargetSeconds * r.Percent)
            .Select(r => (r.Grade, r.Points)).DefaultIfEmpty((3, 0)).First();
        int points = helper.Points + harm.Points + dead.Points + time.Points;
        bool sss = won && totalHp > 0 && damage * 100 >= totalHp * 85 && deaths == 0 && (long)elapsedSeconds * 100 <= (long)profile.TargetSeconds * 150;
        int total = points >= 90 ? 7 : points >= 80 ? 6 : points >= 65 ? 5 : points >= 50 ? 4 : 3;
        if (!sss) total = Math.Min(total, 6);
        return new(Array.AsReadOnly(won ? new[] { total, harm.Grade, dead.Grade, time.Grade, helper.Grade } : new int[5]),
            won ? points : 0, sss, helper.Points, harm.Points, dead.Points, time.Points, damage, totalHp);
    }
}

/// <summary>Ngân sách HP theo ID spawn. Hồi máu không tái tạo điểm, damage không được ghi công vẫn hạ mốc thấp nhất.</summary>
public sealed class SourcePveHpLedger
{
    private sealed class Budget(SourceDecimal maximum, SourceDecimal before)
    {
        public readonly SourceDecimal Maximum = maximum;
        public SourceDecimal Lowest = SourceDecimal.Min(maximum, SourceDecimal.Max(0, before));
    }
    private readonly Dictionary<int, Budget> _budgets = [];
    public SourceDecimal CreditedDamage { get; private set; }
    private Budget Entry(int id, SourceDecimal maximum, SourceDecimal before)
    {
        if (id <= 0 || maximum <= 0) throw new ArgumentException("Danh tính/ngân sách HP NPC không hợp lệ.");
        if (!_budgets.TryGetValue(id, out var budget)) _budgets[id] = budget = new(maximum, before);
        return budget;
    }
    public void Include(int id, SourceDecimal maximum, SourceDecimal current, bool eligible)
    { if (eligible) Entry(id, maximum, current); }
    public void Record(int id, SourceDecimal maximum, SourceDecimal before, SourceDecimal after, bool credited, bool eligible)
    {
        if (!eligible) return;
        var row = Entry(id, maximum, before);
        var remaining = SourceDecimal.Min(row.Maximum, SourceDecimal.Max(0, after));
        var fresh = SourceDecimal.Max(0, row.Lowest - remaining);
        row.Lowest = SourceDecimal.Min(row.Lowest, remaining);
        if (credited) CreditedDamage += fresh;
    }
    public (SourceDecimal Damage, SourceDecimal Total) Totals()
    {
        SourceDecimal total = 0; foreach (var row in _budgets.Values) total += row.Maximum;
        return (SourceDecimal.Min(total, CreditedDamage), total);
    }
}
