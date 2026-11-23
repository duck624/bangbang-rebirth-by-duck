namespace BangBang.Domain;

/// <summary>battle_levels.py: progression belongs to this match, never the garage/profile.</summary>
public static class SourceBattleLevels
{
    public static bool Enabled(SourceActorState actor) => actor.Info.Summon is null && actor.Arena.Map.Id is 12 or 14 or 50 or 169;
    private static SourceRow Row(SourceActorState a, int level) => a.Arena.Data.Row("BattleExpTemplate_table", ("nMode", 1), ("nLevel", level));
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
    public static long Cooldown(SourceActorState a, long duration, SourceDecimal buildRate = default)
    {
        var levelRate = Enabled(a) ? D(Row(a, a.BattleLevel).Text("fSkillCoolTimeReduceRate")) : 0;
        return Math.Max(0, ((SourceDecimal)duration * SourceDecimal.Max(0, 1 - levelRate + buildRate)).RoundEvenInt64());
    }

    public static void Grant(SourceActorState actor, int amount, long now, MapPoint? position = null, bool kill = false)
    {
        if (!Enabled(actor) || amount <= 0 || actor.BattleLevel >= 20) return;
        int level = actor.BattleLevel, old = level, exp = checked(actor.BattleExperience + amount); var pos = position ?? actor.PositionAt(now);
        while (level < 20 && exp >= Row(actor, level).Int("nExp"))
        {
            exp -= Row(actor, level).Int("nExp"); level++; actor.Arena.Emit(new BattleLevelFact(actor.Id, level));
            if (actor.Info.Human) actor.Arena.Emit(new BattleExperienceFact(0, pos, kill), actor.Id);
        }
        actor.BattleLevel = level; actor.BattleExperience = level < 20 ? exp : 0;
        if (level != old)
        {
            var bonus = Row(actor, level); var factor = ((1 + D(bonus.Text("fMaxHpAddRate"))) / (1 + D(Row(actor, old).Text("fMaxHpAddRate")))).RoundSignificantEven(28);
            actor.Kit.BattleLevelChanged(factor);
            var stats = actor.Arena.Data.TankStats(actor.Info.TankId, actor.Info.TankLevel, actor.Info.Strengthen).Where(p => p.Key is "iHp" or "iAttack" or "iEgAtk" or "iArmor" or "iEgArmor" or "iCentesis" or "iEgCtsis" or "iSpeed" or "iFireInterv" or "iMp").ToDictionary(p => p.Key, p => D(p.Value));
            if (actor.Info.Crystals is not null) FrozenBuildRules.ApplyCrystals(stats, actor.Info.Crystals);
            if (actor.Info.Military is not null) FrozenBuildRules.ApplyMilitary(stats, actor.Info.Military);
            foreach (string key in new[] { "iHp", "iAttack", "iEgAtk" }) stats[key] = (stats[key] * (1 + D(bonus.Text(key == "iHp" ? "fMaxHpAddRate" : "fAtkAddRate")))).RoundSignificantEven(28);
            actor.SetBattleStats(stats.Where(p => p.Key is "iHp" or "iAttack" or "iEgAtk").ToDictionary(p => p.Key, p => p.Value)); actor.SetHealthPool((actor.MaxHp * factor).RoundSignificantEven(28), (actor.Hp * factor).RoundSignificantEven(28), now);
        }
        if (actor.Info.Human) actor.Arena.Emit(new BattleExperienceFact(actor.BattleExperience, pos, kill), actor.Id);
    }
    internal static void RewardDeath(SourceActorState victim, long now)
    {
        var arena = victim.Arena; if (arena.Map.Id is not (12 or 14 or 50 or 169) || arena.Match?.Finished == true) return;
        var credit = victim.CurrentDamageCredit; var source = credit.HasValue ? arena.Actor(credit.Value.ObjectId) : null;
        if (source is null || source.Life != credit || source.Camp is not (1 or 2) || source.Camp == victim.Camp) return;
        var pos = victim.PositionAt(now);
        if (victim.Info.Summon is null) { Grant(source, 50, now, pos, true); return; }
        SourceRow row;
        if (victim.Info.MapNpc is { } npc) row = arena.Data.Row("NpcTemplate_table", ("nTemplateId", npc.Template));
        else if (victim.Info.Robot is { Base: true } robot) row = arena.Data.Row("AINpcTemplate_table", ("nTemplateId", robot.Template));
        else return;
        int common = row.Int("nCampBattleExp"), single = row.Int("nSingleBattleExp"), radius = row.Int("nCampBattleRadius");
        var targets = arena.Actors.Where(a => Enabled(a) && a.Alive && a.Camp == source.Camp && SourceBattleMap.Distance(a.PositionAt(now), pos) <= radius).OrderBy(a => a.Id).ToArray();
        if (common > 0 && targets.Length > 0) for (int i = 0; i < targets.Length; i++) Grant(targets[i], common / targets.Length + (i < common % targets.Length ? 1 : 0), now, pos);
        Grant(source, single, now, pos, true);
    }
}
