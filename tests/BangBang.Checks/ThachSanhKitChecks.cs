using BangBang.Domain;
using BangBang.Infrastructure;

static class ThachSanhKitChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates")); var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);
        SourceActorInfo Actor(int id, int tank, int camp, int x, int y = 612) => new(id, 30000000 + id, "Thach Sanh " + id, tank, 6, camp, new(x, y));
        SourceBattleArena World(params SourceActorInfo[] actors) => new(new(maps.Get(101)), data, actors, 1000, SourceKitRegistry.Create, () => .9);
        var volley = World(Actor(1, 10000063, 1, 444), Actor(2, 10000029, 2, 516));
        var reference = World(Actor(1, 10000063, 1, 444), Actor(2, 10000029, 2, 516));
        volley.Actor(2)!.AddShield(304111, 10000, 1000); reference.Actor(2)!.AddShield(304111, 10000, 1000);
        volley.Drain(); volley.Cast(1, 1, new(516, 612), 2, 1001); var arrowFacts = volley.Drain(); volley.Advance(1501);
        reference.Advance(1001); var power = reference.Actor(1)!.Stat("iAttack", 1001);
        reference.Actor(1)!.Damage(reference.Actor(2)!, power * D("1.5"), 1101); reference.Actor(1)!.Damage(reference.Actor(2)!, power * D(".75"), 1101);
        check(arrowFacts.Count(e => e.Fact is ProjectileFact { Template: 338201 }) == 5 && volley.Actor(2)!.Hp == volley.Actor(2)!.MaxHp && volley.Actor(2)!.Shields.Single().Remaining == reference.Actor(2)!.Shields.Single().Remaining,
            "Thach Sanh five-arrow fan shares exactly225percent raw per-victim budget, consumed even before a shield absorbs it");

        int randomCalls = 0;
        var critInfo = Actor(1, 10000063, 1, 444) with { Crystals = new[] { new FrozenAttribute(27, 2, D("1")), new FrozenAttribute(28, 2, D(".1")) } };
        var crit = new SourceBattleArena(new(maps.Get(101)), data, [critInfo, Actor(2, 10000032, 2, 540)], 1000, SourceKitRegistry.Create, () => { randomCalls++; return .2; });
        var shooter = crit.Actor(1)!; var victim = crit.Actor(2)!; victim.Damage(shooter, 1000, 1000, school: "true"); var beforeHeal = shooter.Hp;
        crit.Drain(); crit.Cast(1, 0, new(540, 612), 2, 1001); crit.Advance(1501); var critFacts = crit.Drain(); var lost = victim.MaxHp - victim.Hp;
        check(randomCalls == 1 && critFacts.Any(e => e.Fact is HpFact { Owner: 2, Critical: true }), "Thach Sanh primary snapshots its own critical result once without a second crystal roll on impact");
        check(shooter.Hp == (beforeHeal + lost * D(".1")).Quantize(), "Thach Sanh snapshotted basic lifesteal does not add the same crystal vamp a second time");

        var extend = World(Actor(1, 10000063, 1, 444), Actor(2, 10000032, 2, 516), Actor(3, 10000032, 2, 540)); var killer = extend.Actor(1)!;
        foreach (var target in extend.Actors.Where(a => a.Camp == 2)) killer.Damage(target, target.Hp - 1, 1000, school: "true");
        extend.Cast(1, 2, killer.PositionAt(1001), 1, 1001); long initialEnd = killer.Buffs.Get(338302, 1001)!.End;
        killer.Cooldowns[10] = 99999; extend.Cast(1, 0, new(540, 612), 2, 1002); extend.Advance(1502);
        check(!extend.Actor(2)!.Alive && !extend.Actor(3)!.Alive && killer.Buffs.Get(338302, 1502)!.End == initialEnd + 10000 && killer.Cooldowns[10] == 0,
            "Thach Sanh piercing Space arrow grants five extra seconds per kill to the existing form and resets roll cooldown");
        check(killer.Kit.Status(0, 1502).Skill == 338311, "Thach Sanh form extensions retain the same empowered primary skill rather than stacking separate forms");
        extend.Advance(initialEnd + 10001);
        check(killer.Kit.Status(0, initialEnd + 10001).Skill == 338100 && !killer.HasBuff(338302, initialEnd + 10001), "Thach Sanh extended Space finally expires and restores the original primary slot");

        var roll = World(Actor(1, 10000063, 1, 444), Actor(2, 10000032, 2, 780)); var roller = roll.Actor(1)!;
        roll.Actor(2)!.Buff(313133, 1000, roller); roll.Actor(2)!.Buff(322404, 1000, roller); roller.Cooldowns[1] = 99999;
        roll.Cast(1, 10, new(684, 612), 2, 1001);
        check(!roller.HasBuff(313133, 1001) && roller.HasBuff(322404, 1001) && roller.Motion?.Kind == 4 && roller.Cooldowns[1] == 0,
            "Thach Sanh can roll under hard control, cleanses control only, preserves unrelated marks and resets E");
        roll.Advance(1501);
        check(roller.Motion is null && !roller.HasBuff(338106, 1501) && !roller.Kit.CastLocked, "Thach Sanh roll end clears its motion and temporary lock instead of freezing later controls");
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
