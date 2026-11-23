using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BambooAssassinChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates")); var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);
        SourceActorInfo Actor(int id, int tank, int camp, int x, int y = 612) => new(id, 30000000 + id, "Bamboo/assassin " + id, tank, 6, camp, new(x, y));
        SourceBattleArena World(params SourceActorInfo[] actors) => new(new(maps.Get(101)), data, actors, 1000, SourceKitRegistry.Create, () => .5);
        var shots = World(Actor(1, 10000043, 1, 444), Actor(2, 10000032, 2, 780, 804)); shots.Drain();
        var templates = new List<int>();
        foreach (long at in new long[] { 1001, 2001, 3001 })
        { shots.Cast(1, 0, new(444, 400), 0, at); templates.AddRange(shots.Drain().Select(e => e.Fact).OfType<ProjectileFact>().Select(f => f.Template)); }
        check(templates.SequenceEqual(new[] { 317100, 317100, 317102 }), "Giong third-shot bamboo counts casts even when earlier shots miss");
        shots.Cast(1, 10, new(444, 400), 0, 4001); shots.Advance(4051); shots.Drain();
        shots.Cast(1, 0, new(444, 400), 0, 4052); var enhanced = shots.Drain().Select(e => e.Fact).OfType<ProjectileFact>().Single();
        check(enhanced.Template == 317100 && SourceBattleMap.Distance(enhanced.Start, enhanced.Destination) == 725,
            "Giong R leaves the basic shot counter unchanged and grants exactly25percent extra range");
        shots.Cast(1, 0, new(444, 400), 0, 5002); shots.Cast(1, 0, new(444, 400), 0, 5952);
        check(!shots.Actor(1)!.HasBuff(317402, 5952) && !shots.Actor(1)!.HasBuff(317403, 5952), "Giong consumes and removes enhanced attack/range buffs after exactly three basics");

        var intercept = World(Actor(1, 10000043, 1, 444), Actor(2, 10000032, 2, 780), Actor(3, 10000032, 2, 540), Actor(4, 10000032, 1, 500));
        var locked = intercept.Actor(2)!; var blocker = intercept.Actor(3)!; var allyHp = intercept.Actor(4)!.Hp;
        intercept.Cast(1, 2, locked.PositionAt(1001), 2, 1001); intercept.Advance(2501);
        check(locked.Hp == locked.MaxHp && blocker.Hp < blocker.MaxHp && blocker.HasBuff(317304, 2501) && intercept.Actor(4)!.Hp == allyHp,
            "Giong homing Space can explode on an intervening enemy without damaging a distant locked target or an ally");
        var cancelled = World(Actor(1, 10000043, 1, 444), Actor(2, 10000032, 2, 540));
        cancelled.Cast(1, 2, new(540, 612), 2, 1001); cancelled.Advance(1101); cancelled.Actor(1)!.Damage(cancelled.Actor(2)!, 1000000, 1101, school: "true"); cancelled.Drain(); cancelled.Advance(2501);
        check(cancelled.Actor(1)!.Cooldowns[2] == 7101 && !cancelled.Drain().Any(e => e.Fact is ProjectileFact { Template: 317301 }),
            "Giong target death interrupts its one-second windup and installs the source six-second replacement cooldown");

        var isolation = World(Actor(1, 10000048, 1, 444), Actor(2, 10000032, 2, 588), Actor(3, 10000032, 1, 924));
        isolation.Advance(1001); var assassin = isolation.Actor(1)!;
        check(assassin.HasBuff(322101, 1001) && assassin.Stat("iAttack", 1001) == assassin.BaseStat("iAttack") && assassin.Stat("iEgAtk", 1001) == assassin.BaseStat("iEgAtk"),
            "Assassin isolation is a damage multiplier and never inflates attack/energy stats or healing strength");
        isolation.Cast(1, 1, new(-500, -500), 0, 1002); isolation.Advance(1802);
        check(assassin.Hidden && assassin.HasBuff(322201, 1802), "Assassin self-stealth ignores cursor bounds and becomes untargetable after the source reveal window");
        isolation.Cast(1, 0, new(588, 612), 2, 1803); isolation.Advance(2303);
        check(!assassin.Hidden && !assassin.HasBuff(322201, 2303) && assassin.HasBuff(322212, 2303), "Assassin attacking reveals stealth and grants the source post-stealth critical buff");
        isolation.Actor(3)!.Position = new(492, 612); isolation.Actor(3)!.Motion = null; isolation.Advance(2304);
        check(!assassin.HasBuff(322101, 2304), "Assassin isolation advantage is removed as soon as a living ally enters300range");

        var roll = World(Actor(1, 10000048, 1, 444), Actor(2, 10000032, 2, 780));
        roll.Drain(); roll.Cast(1, 2, new(684, 612), 2, 1001); var rolling = roll.Actor(1)!; var facts = roll.Drain();
        check(rolling.Kit.Status(2, 1001).Skill == 322311 && rolling.Motion?.Kind == 4 && rolling.HasBuff(50353, 1001) &&
            NativeBattlePresentation.ForViewer(roll, 1, 1001, facts).Any(p => p.MessageId == 1579) && !NativeBattlePresentation.ForViewer(roll, 2, 1001, facts).Any(p => p.MessageId == 1579),
            "Assassin roll exposes the owner-only recast hotbar and uses the source forced movement kind with auto-walk lock");
        roll.Advance(1101); roll.Actor(2)!.Buff(301204, 1101, rolling); roll.Advance(1102);
        check(rolling.Motion is null && !rolling.HasBuff(50353, 1102) && !rolling.HasBuff(322311, 1102), "Assassin root during a roll clears stale dash/tween locks instead of leaving permanent frozen controls");
        rolling.RemoveBuff(301204, 1102); roll.Advance(1601);
        int chargeBeforeRecast = 2; roll.Cast(1, 2, new(780, 612), 2, 1602); roll.Advance(2702);
        check(roll.Actor(2)!.Hp < roll.Actor(2)!.MaxHp && rolling.Motion is null && !rolling.HasBuff(50353, 2702) && rolling.Kit.Status(2, 2702).Count == chargeBeforeRecast,
            "Assassin recast tracks and stabs then safely ends the pierce without consuming a second roll charge");

        var marks = World(Actor(1, 10000048, 1, 444), Actor(2, 10000032, 2, 588), Actor(3, 10000048, 1, 444, 660));
        marks.Cast(1, 10, new(588, 612), 2, 1001); marks.Advance(1501);
        var marked = marks.Actor(2)!; check(marked.HasBuff(322404, 1501) && marked.Buffs.LastCaster(322404) == 1, "Assassin R installs a caster-owned three-second mark after its actual projectile hit");
        marks.Actor(3)!.Buff(322404, 1501, marked); var beforeStale = marked.Hp; marks.Advance(5001);
        check(marked.Hp == beforeStale, "Assassin stale mark callback cannot execute after another caster replaced the mark instance");

        var reset = World(Actor(1, 10000048, 1, 444), Actor(2, 10000032, 2, 540));
        reset.Cast(1, 10, new(540, 612), 2, 1001); reset.Advance(1501); reset.Cast(1, 1, new(444, 612), 0, 1502);
        reset.Actor(1)!.Damage(reset.Actor(2)!, reset.Actor(2)!.Hp - 1, 1502, school: "true");
        reset.Cast(1, 0, new(540, 612), 2, 2303); reset.Advance(2803);
        check(!reset.Actor(2)!.Alive && reset.Actor(1)!.Cooldowns[1] == 0 && reset.Actor(1)!.Cooldowns[10] == 0 && reset.Actor(1)!.HasBuff(322113, 2803),
            "Assassin credited skill-path kill resets E/R and grants sprint only for a living current-generation caster");
    }
}
