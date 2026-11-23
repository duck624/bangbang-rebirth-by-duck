using BangBang.Domain;
using BangBang.Infrastructure;

static class LegolasKitChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates")); var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);
        SourceActorInfo Actor(int id, int tank, int camp, int x, int y = 612) => new(id, 30000000 + id, "Legolas test " + id, tank, 6, camp, new(x, y));
        SourceBattleArena World(params SourceActorInfo[] actors) => new(new(maps.Get(101)), data, actors, 1000, SourceKitRegistry.Create, () => .5);
        var marks = World(Actor(1, 10000041, 1, 444), Actor(2, 10000041, 1, 444, 660), Actor(3, 10000032, 2, 588), Actor(4, 10000032, 2, 660));
        var bow = marks.Actor(1)!; var target = marks.Actor(3)!; var neighbor = marks.Actor(4)!;
        marks.Actor(2)!.Buff(315103, 1000, target); marks.Cast(1, 1, new(588, 612), 3, 1001); marks.Advance(1501);
        check(target.HasBuff(315103, 1501) && target.Buffs.LastCaster(315103) == 2 && !marks.Objects.Values.Any(o => o.Template == 315104),
            "Legolas E does not consume or detonate another allied archer's marks");
        marks.Cast(1, 0, new(588, 612), 3, 1502); marks.Advance(2002);
        check(!target.HasBuff(315103, 2002) && target.HasBuff(315101, 2002) && target.Buffs.LastCaster(315101) == 1,
            "Legolas primary takeover starts at its own first mark rather than inheriting another archer's third mark");
        bow.Buff(315103, 2002, target); neighbor.Damage(bow, 1000, 2002, school: "true");
        marks.Cast(1, 1, new(588, 612), 3, 2503); marks.Advance(2603); var beforeBlast = neighbor.Hp; var hurt = bow.Hp;
        check(marks.Objects.Values.Any(o => o.Template == 315104), "Legolas consumed third mark creates its delayed400ms blast object");
        marks.Advance(3103);
        check(!marks.Objects.Values.Any(o => o.Template == 315104) && neighbor.Hp < beforeBlast && bow.Hp > hurt,
            "Legolas third-mark blast damages nearby enemies and grants source50percent lifesteal once at its impact event");

        var rootField = World(Actor(1, 10000041, 1, 444), Actor(2, 10000032, 2, 540));
        rootField.Cast(1, 2, new(540, 612), 2, 1001); rootField.Advance(1301);
        check(rootField.Objects.Values.Any(o => o.Template == 315304) && rootField.Actor(2)!.HasBuff(315305, 1301),
            "Legolas Space transitions its hit object into the actual root field after200ms");
        rootField.Actor(2)!.Damage(rootField.Actor(1)!, 1000000, 1301, school: "true"); rootField.Advance(2001);
        check(!rootField.Actor(1)!.Alive && rootField.Actor(2)!.HasBuff(315305, 2001), "Legolas existing root refreshes remain active when the caster dies");
        rootField.Advance(4001);
        check(rootField.Objects.Count == 0 && !rootField.Actor(2)!.HasBuff(315305, 4001), "Legolas root ends without leaving a permanent immobilize or stale field");

        var cancelled = World(Actor(1, 10000041, 1, 444), Actor(2, 10000032, 2, 540));
        cancelled.Cast(1, 10, new(540, 612), 2, 1001); cancelled.Advance(1101); cancelled.Actor(1)!.Kit.Interrupt(1101); cancelled.Advance(5001);
        check(cancelled.Objects.Count == 0 && cancelled.Actor(2)!.Hp == cancelled.Actor(2)!.MaxHp,
            "Legolas cancelled200ms rain windup never creates the delayed field or damages its former target");

        var rain = World(Actor(1, 10000041, 1, 444), Actor(2, 10000032, 2, 540));
        rain.Cast(1, 10, new(540, 612), 2, 1001); rain.Advance(1301);
        rain.Actor(2)!.Damage(rain.Actor(1)!, 1000000, 1301, school: "true"); var hpBeforeRain = rain.Actor(2)!.Hp;
        rain.Advance(2501);
        check(!rain.Actor(1)!.Alive && rain.Actor(2)!.Hp < hpBeforeRain && rain.Objects.Values.Any(o => o.Template == 315403),
            "Legolas successfully released rain continues its delayed damage after its owner's death");
        rain.Advance(5001); var afterRain = rain.Actor(2)!.Hp; rain.Advance(10001);
        check(rain.Objects.Count == 0 && rain.Actor(2)!.Hp == afterRain, "Legolas rain removes its source object and stops damage after its final tick");
    }
}
