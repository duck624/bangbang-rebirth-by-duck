namespace BangBang.Domain;

/// <summary>Dữ liệu phụ bản có kiểu, không thực thi chuỗi script từ tài nguyên.</summary>
public sealed record SourcePveCommand(int Kind, int Argument, double Value, string Text);
public sealed record SourcePveWave(int Number, IReadOnlyList<SourcePveCommand> Commands);
public sealed record SourcePveZone(int Id, MapRectangle Area, IReadOnlyList<SourcePveCommand> Commands);
public sealed record SourcePveSpawn(int Index, int Point, int Wave, int DelaySeconds,
    int IntervalSeconds, int Repeat, int Logic, int Camp, MapPoint Position, IReadOnlyList<int> Templates);
public sealed record SourcePveRoute(int Id, IReadOnlyList<SourceRouteNode> Points);
public sealed record SourcePveBarrier(int Point, MapRectangle Area);
public sealed record SourcePveProp(IReadOnlyList<int> Fields);
public sealed record SourcePveRespawn(int Point, MapPoint Position, int Wave);
public sealed record SourcePveDefinition(IReadOnlyList<SourcePveSpawn> Spawns,
    IReadOnlyList<SourcePveWave> Waves, IReadOnlyList<SourcePveZone> Zones,
    IReadOnlyList<SourcePveRoute> Routes, IReadOnlyList<SourceRouteEdge> Paths,
    IReadOnlyList<SourcePveBarrier> Barriers, IReadOnlyList<SourcePveProp> Props,
    IReadOnlyList<SourcePveRespawn> Respawns, MapRectangle? AmbushArea);

/// <summary>Cấu hình được đóng băng cho một lượt; không đọc lại file/DB trong tick.</summary>
public sealed record SourcePveBalanceSettings(int Version, SourceDecimal Hp, SourceDecimal Attack,
    SourceDecimal Armor, SourceDecimal Penetration, SourceDecimal EnemyHp,
    SourceDecimal EnemyDamage, int BombPuzzlesVersion)
{
    public void Validate()
    {
        if (Version is not (1 or 2) || BombPuzzlesVersion != (Version == 2 ? 1 : 0))
            throw new ArgumentException("Phiên bản cân bằng phụ bản không được hỗ trợ.");
        foreach (var value in new[] { Hp, Attack, Armor, Penetration, EnemyHp, EnemyDamage })
            if (value <= 0 || value > 16) throw new ArgumentException("Hệ số cân bằng phụ bản không hợp lệ.");
    }
}

public sealed class SourcePveBalance
{
    private readonly IReadOnlyDictionary<int, IReadOnlyDictionary<string, SourceDecimal>> _levels;
    private readonly SourceCombatData _data;
    public SourcePveBalanceSettings Settings { get; }
    public SourcePveRequest Request { get; }
    public int Quality { get; }
    public int RecommendedPower { get; }
    public int MinimumPower { get; }
    private static readonly string[] LevelFields =
        ["iHp", "iBdAtk", "iEgAtk", "iBdArmor", "iEgArmor", "iBdCtsis", "iEgCtsis", "iK"];

    public SourcePveBalance(SourceCombatData data, int requestedMap, SourcePveBalanceSettings settings)
    {
        settings.Validate(); Request = SourcePveCatalog.Resolve(requestedMap); Settings = settings; _data = data;
        var map = data.Row("MapTemplate_table", ("nMapId", requestedMap));
        Quality = map.Int("nQuality");
        if (Quality is < 0 or > 100) throw new ArgumentException("Chất lượng map PvE vượt bảng nguồn.");
        RecommendedPower = OptionalInt(map, "nBoosterAttack", 489);
        MinimumPower = OptionalInt(map, "nBoosterAttackMin", 489);
        var levels = new Dictionary<int, IReadOnlyDictionary<string, SourceDecimal>>();
        for (int role = 1; role <= 5; role++)
        {
            var row = data.Row("AINpcLevelTemplate_table", ("nLevelId", role * 100000 + Quality));
            var values = LevelFields.ToDictionary(key => key, key => SourceDecimal.Parse(row.Text(key)));
            if (values.Any(p => p.Value < 0) || values["iK"] <= 0)
                throw new ArgumentException("Chỉ số cấp NPC phụ bản không hợp lệ.");
            levels[role] = new System.Collections.ObjectModel.ReadOnlyDictionary<string, SourceDecimal>(values);
        }
        _levels = new System.Collections.ObjectModel.ReadOnlyDictionary<int, IReadOnlyDictionary<string, SourceDecimal>>(levels);
    }
    private static int OptionalInt(SourceRow row, string key, int fallback) =>
        row.Text(key) is "" ? fallback : row.Int(key);
    private SourceRow Arms(int template) => _data.Row("AINpcArmsTemplate_table",
        ("nTemplateId", _data.Row("AINpcTemplate_table", ("nTemplateId", template)).Int("nArmsId")));
    private IReadOnlyDictionary<string, SourceDecimal> Level(int template)
    {
        int role = _data.Row("AINpcTemplate_table", ("nTemplateId", template)).Int("nLevelId");
        return _levels.GetValueOrDefault(role) ?? throw new ArgumentException("Vai trò NPC phụ bản chưa hỗ trợ.");
    }
    public SourceDecimal ArmorConstant(int template) => Level(template)["iK"];
    public SourceDecimal EnemyMultiplier(int template, int camp, bool damage) =>
        camp == 1 || Coef(Arms(template), "fHpCoef") <= 0 ? 1 : damage ? Settings.EnemyDamage : Settings.EnemyHp;
    private static SourceDecimal Coef(SourceRow row, string key) =>
        row.Text(key) is "" ? 1 : SourceDecimal.Parse(row.Text(key));
    public IReadOnlyDictionary<string, SourceDecimal> Stats(int template, int camp = 0)
    {
        var level = Level(template); var arms = Arms(template);
        (string Stat, string Field, string Coef, SourceDecimal Scale)[] fields =
        [("iHp", "iHp", "fHpCoef", Settings.Hp),
         ("iAttack", "iBdAtk", "fBdAtkCoef", Settings.Attack),
         ("iEgAtk", "iEgAtk", "fEgAtkCoef", Settings.Attack),
         ("iArmor", "iBdArmor", "fBdArmorCoef", Settings.Armor),
         ("iEgArmor", "iEgArmor", "fEgArmorCoef", Settings.Armor),
         ("iCentesis", "iBdCtsis", "fBdCtsisCoef", Settings.Penetration),
         ("iEgCtsis", "iEgCtsis", "fEgCtsisCoef", Settings.Penetration)];
        var result = new Dictionary<string, SourceDecimal>();
        foreach (var f in fields)
        {
            // pve_balance.py uses the ambient Decimal context (28 digits, half-even).
            var value = (level[f.Field] * Coef(arms, f.Coef)).RoundSignificantEven(28);
            if (f.Stat != "iHp" || value > 0) value = (value * f.Scale).RoundSignificantEven(28);
            if (f.Stat == "iHp" && value > 0) value = (value * EnemyMultiplier(template, camp, false)).RoundSignificantEven(28);
            if (f.Stat != "iHp" && value < 0) throw new ArgumentException("Chỉ số NPC âm không hợp lệ.");
            result.Add(f.Stat, value);
        }
        return new System.Collections.ObjectModel.ReadOnlyDictionary<string, SourceDecimal>(result);
    }
    public SourceDecimal Health(int template, int camp = 0) => SourceDecimal.Max(0, Stats(template, camp)["iHp"]);
}
