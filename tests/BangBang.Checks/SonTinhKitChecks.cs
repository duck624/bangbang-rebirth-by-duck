using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class SonTinhKitChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates")); var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);
        SourceActorInfo Actor(int id, int tank, int camp, int x, int y = 612) => new(id, 30000000 + id, "Son Tinh " + id, tank, 6, camp, new(x, y));
        SourceBattleArena World(params SourceActorInfo[] actors) => new(new(maps.Get(101)), data, actors, 1000, SourceKitRegistry.Create, () => .5);
        var scatter = World(Actor(1, 10000051, 1, 444), Actor(2, 10000032, 2, 516));
        var reference = World(Actor(1, 10000051, 1, 444), Actor(2, 10000032, 2, 516));
        scatter.Cast(1, 1, new(444, 612), 1, 1001); scatter.Drain(); scatter.Cast(1, 0, new(516, 612), 2, 1002); var fired = scatter.Drain(); scatter.Advance(1502);
        reference.Cast(1, 1, new(444, 612), 1, 1001); reference.Advance(1002); var source = reference.Actor(1)!;
        var single = new SourceFlight(100, source, new(326100, new(444, 612), new(516, 612), 1002, 1702, 800, 1002, new(444, 612)), source.Stat("iAttack", 1002) * SourceDecimal.Parse("1.5"), "physical", true, source.Stat("iAttack", 1002)) { Lifesteal = SourceDecimal.Parse(".5") };
        source.Kit.Hit(single, reference.Actor(2)!, 1102);
        check(fired.Count(e => e.Fact is ProjectileFact { Template: 326100 }) == 3 && scatter.Actor(2)!.Hp == reference.Actor(2)!.Hp,
            "Son Tinh rage fires three fan projectiles but one victim receives exactly one shared volley hit and passive");
        scatter.Advance(5001);
        check(scatter.Actor(1)!.Cooldowns[1] == 13001 && !scatter.Actor(1)!.HasBuff(326201, 5001), "Son Tinh rage ends after four seconds and starts its eight-second cooldown at the actual end");

        var form = World(Actor(1, 10000051, 1, 444), Actor(2, 10000032, 2, 588)); var son = form.Actor(1)!; var enemy = form.Actor(2)!;
        enemy.Damage(son, 1000, 1000, school: "true"); var saved = son.Hp; form.Cast(1, 2, new(540, 612), 2, 1001); form.Advance(1101);
        check(son.Hidden && son.Hp == son.MaxHp && son.Speed(1101) == 0 && son.Generation == 0, "Son Tinh gathering uses a separate full-health form and locks movement without a death or respawn");
        enemy.Damage(son, 1000000, 1101, school: "true");
        check(son.Alive && son.Hp == 1 && son.Generation == 0, "Son Tinh gathering preserves its source one-HP death floor under lethal incoming damage");
        form.Advance(3701); var currentSlots = son.View(3701).Skills;
        check(!son.Hidden && son.Speed(3701) > 0 && currentSlots.Single(s => s.Slot == 0).Skill == 326331 && currentSlots.Single(s => s.Slot == 2).Skill == 326371,
            "Son Tinh becomes an active stone form only after landing and gathering, with the real replacement hotbar skills");
        form.Drain(); enemy.Damage(son, 1000000, 3701, school: "true"); var endFacts = form.Drain();
        check(son.Alive && son.Hp == saved && son.Generation == 0 && son.Kit.Status(0, 3701).Skill == 326100 && son.Cooldowns[2] == 33701 && !endFacts.Any(e => e.Fact is DeathDelayFact),
            "Son Tinh lethal stone-form damage restores saved original HP and original skills without kill credit or a respawn timer");
        check(NativeBattlePresentation.ForViewer(form, 1, 1001, endFacts).Any(p => p.MessageId == 1579) && !NativeBattlePresentation.ForViewer(form, 2, 1001, endFacts).Any(p => p.MessageId == 1579),
            "Son Tinh form teardown publishes replacement hotbar changes only to its owner");

        var expiry = World(Actor(1, 10000051, 1, 444), Actor(2, 10000032, 2, 900, 804)); var expiring = expiry.Actor(1)!;
        expiry.Actor(2)!.Damage(expiring, 700, 1000, school: "true"); var originalHp = expiring.Hp;
        expiry.Cast(1, 2, new(540, 612), 2, 1001); expiry.Advance(15701);
        check(expiring.Hp == originalHp && expiring.Generation == 0 && expiring.Cooldowns[2] == 45701 && expiry.Objects.Count == 0,
            "Son Tinh natural form expiry returns the saved HP after twelve active seconds and leaves no gathering objects");

        var curse = World(Actor(1, 10000051, 1, 444), Actor(2, 10000032, 2, 588));
        curse.Cast(1, 10, new(588, 612), 2, 1001); curse.Actor(2)!.Damage(curse.Actor(1)!, 1000000, 1001, school: "true");
        curse.Advance(2001); check(!curse.Actor(1)!.Alive && curse.Actor(2)!.HasBuff(326403, 2001), "Son Tinh released curse still activates its one-second area after the caster dies");
        curse.Advance(4501); check(curse.Actor(2)!.HasBuff(326411, 4501), "Son Tinh curse petrifies at its source2500ms mark timer");
        var beforeBurst = curse.Actor(2)!.Hp; curse.Advance(5001);
        check(curse.Actor(2)!.Hp < beforeBurst && curse.Actor(2)!.HasBuff(326422, 5001), "Son Tinh curse burst remains generation-bound to its victim and damages after caster respawn");

        var cleansed = World(Actor(1, 10000051, 1, 444), Actor(2, 10000032, 2, 588));
        cleansed.Cast(1, 10, new(588, 612), 2, 1001); cleansed.Advance(2001); cleansed.Actor(2)!.RemoveBuff(326403, 2001); var beforeCleanse = cleansed.Actor(2)!.Hp;
        cleansed.Advance(5501);
        check(cleansed.Actor(2)!.Hp == beforeCleanse && !cleansed.Actor(2)!.HasBuff(326411, 5501), "Son Tinh removed curse version cannot petrify or explode later from a stale scheduled event");
    }
}
