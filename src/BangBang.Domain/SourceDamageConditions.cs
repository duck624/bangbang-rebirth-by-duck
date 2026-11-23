namespace BangBang.Domain;

/// <summary>Immutable input sampled at the damage event, not at cast time.
/// Only unexpired buffs belong here. Generation/expiry/activation remain executor responsibilities.</summary>
public sealed record DamageParticipant
{
    public required int Id { get; init; }
    public int TankId { get; init; }
    public SourceDecimal Hp { get; init; }
    public SourceDecimal MaxHp { get; init; } = 1;
    public int Mp { get; init; }
    public IReadOnlySet<int> Buffs { get; init; } = new HashSet<int>();
    public IReadOnlyDictionary<int, int> Stacks { get; init; } = new Dictionary<int, int>();
    public IReadOnlyDictionary<int, int> Sources { get; init; } = new Dictionary<int, int>();
    public int BurningCount { get; init; }
    public SourceDecimal SkillDamageMultiplier { get; init; } = 1;
    public bool EscortedBombCart { get; init; }
    public SourceDecimal Armor { get; init; }
    public SourceDecimal EnergyArmor { get; init; }
    public SourceDecimal Penetration { get; init; }
    public SourceDecimal EnergyPenetration { get; init; }
    public SourceDecimal PercentPenetration { get; init; }
    public SourceDecimal DamageBonus { get; init; } = 1;
    public SourceDecimal PveArmorConstant { get; init; } = 300;
    public bool DamageImmune { get; init; }
    public bool WorldBossBeam { get; init; }
    public long SpawnSafeUntil { get; init; }
    public long PortalSafeUntil { get; init; }
    public bool Has(int template) => Buffs.Contains(template);
    public int Stack(int template) => Stacks.GetValueOrDefault(template, 1);
    public bool From(int template, DamageParticipant other) => Has(template) && Sources.GetValueOrDefault(template) == other.Id;
}

/// <summary>Exact ordered buff coefficients from TankActions.damage / damage_immune.
/// Does not bypass limit-hit, redirects, death prevention, shield-break, passives or credit hooks.</summary>
public static class SourceDamageConditions
{
    private static SourceDecimal D(string n) => SourceDecimal.Parse(n);
    public static bool Immune(DamageParticipant target, string school, long now, bool periodic)
    {
        return target.WorldBossBeam || target.DamageImmune || target.Has(511202) || now < target.SpawnSafeUntil || now < target.PortalSafeUntil ||
            school == "physical" && target.Has(332205) || school == "true" && target.Has(330305) || school == "energy" && target.Has(333301) ||
            !periodic && target.Has(303111) || new[] { 330132, 303136, 386312, 312111, 320101, 326341, 338103, 348202, 353121, 371111,
                336108, 336507, 336301, 336311, 344103, 327222, 379202, 379207 }.Any(target.Has);
    }
    public static SourceDamageOptions Options(DamageParticipant source, DamageParticipant target, string school, bool basic, long now,
        bool periodic = false, bool ignoreArmor = false, bool inverseArmor = false, bool ignoreReductions = false, bool critical = false)
    {
        var reductions = new List<SourceDecimal>();
        void Add(bool condition, string amount) { if (condition) reductions.Add(D(amount)); }
        Add(!basic && target.Has(331224), ".5");
        Add(!basic && target.Has(510720), ".5");
        Add(target.EscortedBombCart, ".9");
        if (!basic && target.SkillDamageMultiplier != 1) reductions.Add(1 - target.SkillDamageMultiplier);
        Add(target.Has(330305), ".99");
        Add(source.Has(381204), ".25"); Add(target.Has(381307), ".25");
        if (!basic && target.Has(384101)) reductions.Add(D(".6") * (1 - target.Hp / target.MaxHp));
        Add(target.Has(384205), ".25");
        if (basic && target.Has(314101)) reductions.Add(D(".6") * (1 - target.Hp / target.MaxHp));
        if (target.Has(383323)) reductions.Add(D(".1") * target.Stack(383323));
        Add(source.From(383404, target), ".25"); Add(basic && target.Has(358915), ".15"); Add(source.Has(358923), ".3");
        Add(school == "energy" && target.Has(363309), ".5"); Add(target.Has(304302), ".5"); Add(!basic && target.Has(304312), ".25");
        Add(target.Has(307303), ".25"); Add(basic && target.Has(323122), ".25"); Add(target.Has(321302), ".5"); Add(target.Has(322214), ".25");
        Add(target.Has(322305), ".5"); Add(!basic && target.Has(325202), ".5"); Add(target.Has(325605), ".5"); Add(target.Has(334252), ".5");
        Add(target.Has(310203), ".5"); Add(target.Has(341313), ".3"); Add(!basic && target.Has(342403), ".5"); Add(!basic && target.Has(352504), ".5");
        Add(new[] { 374126, 374207, 374315, 374412 }.Any(target.Has), ".75");
        Add(target.Has(377122) || target.Has(377325), ".5"); Add(target.Has(339204), ".25");
        if (!basic && target.Has(339113)) reductions.Add(D(".15") * target.Stack(339113));
        Add(target.Has(335315), ".25");
        if (target.Has(8190103)) reductions.Add(D(".5") * target.Mp / 200);
        if (target.Has(8190421)) reductions.Add(D(".5")); else if (target.Has(8190422)) reductions.Add(D(".25"));
        Add(!basic && target.Has(356112), ".5"); Add(target.Has(318202), ".5");
        Add(target.Has(336401) || target.Has(336503), ".25"); Add(target.Has(344110), ".5");
        if (target.Has(344113)) reductions.Add(D(".15") * target.Stack(344113));
        Add(source.Has(344207), ".5"); Add(target.Has(367406), ".5"); Add(target.Has(368302), ".25"); Add(source.From(367102, target), ".3");
        for (int i = 0; i < 4; i++) Add(target.Has(316321 + i), new[] { ".1", ".2", ".4", ".6" }[i]);
        Add(source.From(355406, target), ".25"); Add(source.From(351113, target), ".25");
        for (int t = 328231; t < 328236; t++) if (target.Has(t)) reductions.Add(D(".15") * Math.Min(4, t - 328230));
        Add(source.From(360203, target), ".3"); Add(source.From(334313, target), ".5"); Add(!basic && target.Has(338105), ".5");
        Add(target.Has(338306), ".25"); Add(source.From(321213, target), ".5");
        Add(Enumerable.Range(343111, 10).Any(t => source.From(t, target)), ".2"); Add(source.From(343304, target), ".25");
        Add(target.Has(364303), ".25"); Add(target.Has(365403), ".3"); Add(target.Has(311312), ".25");
        Add(target.Has(347104) || target.Has(347303), ".5"); Add(source.From(340104, target), ".25");
        Add(!basic && source.Has(378302), ".5"); Add(source.From(388411, target), ".25");
        if (school == "physical" && source.Has(388112)) reductions.Add(D(".05") * source.Stack(388112));
        Add(basic && target.Has(380401), ".5");
        if (target.TankId == 10000105 && target.Has(380147)) reductions.Add(SourceDecimal.Min(1, D(".1") * target.BurningCount));
        Add(target.Has(387302), ".25");
        if (target.Has(387314)) reductions.Add(D(".05") * target.Stack(387314));
        Add(!basic && target.Has(389305), ".25");
        if (target.Has(306341) || ignoreReductions) reductions.Clear();
        SourceDecimal armorReduction = 0;
        foreach (int t in school == "physical" ? new[] { 306101, 306311 } : new[] { 306102, 306321 })
            if (target.Has(t)) armorReduction += t is 306101 or 306102 ? D(".2") : D(".4");
        SourceDecimal incoming = 0;
        if (target.Has(303305)) incoming += D(".3"); if (target.Has(510841)) incoming += D(".15");
        if (target.Has(381131) && target.Has(381132) || target.Has(381412) && target.Has(381415)) incoming += D(".1");
        if (target.Has(321113)) incoming += D(".25"); if (basic && target.Has(379412)) incoming += D(".25");
        if (target.Has(358505)) incoming += D(".15"); if (basic && target.Has(384337)) incoming += D(".5");
        return new()
        {
            School = school, Armor = ignoreArmor ? 0 : school == "physical" ? target.Armor : target.EnergyArmor,
            ArmorConstant = target.PveArmorConstant, Critical = critical, CanCritical = basic && school != "true",
            ReductionPercent = armorReduction, PenetrationFlat = school == "physical" ? source.Penetration : source.EnergyPenetration,
            PenetrationPercent = SourceDecimal.Max(0, source.PercentPenetration - (school == "physical" && source.Has(358913) ? D(".15") : 0) + (school == "physical" && source.Has(377121) ? D(".5") : 0)),
            InverseArmor = inverseArmor, SourceConditionMultiplier = source.DamageBonus * (source.TankId == 10000105 ? 1 + D(".1") * source.BurningCount : 1),
            IncomingBonus = incoming, Reductions = reductions.AsReadOnly(), Immune = Immune(target, school, now, periodic)
        };
    }
}
