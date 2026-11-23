using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BattleRecoveryChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates"));
        var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);
        SourceBattleArena World()
        {
            var map = new SourceBattleMap(maps.Get(101));
            return new(map, data, [new(1, 30000001, "Zoro", 10000077, 6, 1, map.Spawn(1)),
                new(2, 30000002, "Ichigo", 10000064, 6, 2, map.Spawn(2))], 1000,
                actor => actor.Id == 1 ? new ZoroSourceKit(actor) : new IchigoSourceKit(actor), () => .5);
        }
        var world = World(); var control = World(); world.Drain(); control.Drain();
        SourceFlight Seed(SourceBattleArena arena)
        {
            var actor = arena.Actor(1)!; var target = arena.Actor(2)!;
            arena.AddObject(target, 339327, target.PositionAt(arena.Now));
            return arena.Shoot(actor, 351301, actor.PositionAt(arena.Now), target.PositionAt(arena.Now), 250, "physical", throughWalls: true)!;
        }
        var flight = Seed(world); Seed(control); world.Advance(1005); control.Advance(1005);
        var pending = world.Drain(); control.Drain();
        var first = world.PresentationSnapshot(); var second = world.PresentationSnapshot();
        var resumed = first.Select(e => e.Fact).OfType<ProjectileFact>().Single();
        check(resumed.Id == flight.Id && resumed.Start != flight.Path.Start && resumed.Destination == flight.Path.Destination &&
            first.SequenceEqual(second) && world.Drain().Count == 0,
            "recovery reuses the live projectile identity/current position without scheduling or emitting another attack");
        var packets = NativeBattlePresentation.Entry(world, 2, 1, 1001);
        check(packets.Count(p => p.MessageId == 1556) == 1 && packets.Any(p => p.MessageId == 1564) && world.Objects.Count == 1,
            "native recovery restores existing Ichigo cut object and in-flight presentation before the ready marker");
        world.Advance(2000); control.Advance(2000);
        check(world.Actor(2)!.Hp == control.Actor(2)!.Hp && world.Actor(2)!.Hp < world.Actor(2)!.MaxHp &&
            world.NewId(4) == control.NewId(4),
            "repeated recovery snapshots preserve damage, event order and object allocation");

        var guarded = World(); guarded.Drain();
        var incoming = Seed(guarded); guarded.Drain();
        guarded.Actor(1)!.Kit.Reflect(incoming, guarded.Now); guarded.Advance(guarded.Now); guarded.Drain();
        var ownerPackets = NativeBattlePresentation.Entry(guarded, 1, 1, 1001);
        var otherPackets = NativeBattlePresentation.Entry(guarded, 2, 1, 1001);
        check(ownerPackets.Count(p => p.MessageId == 1590) == 1 && otherPackets.All(p => p.MessageId != 1590) && guarded.Drain().Count == 0,
            "pending Zoro reflection aim is restored only to its owner and remains unconsumed");
        guarded.Actor(1)!.Kit.AutoAim(guarded.Actor(2)!.PositionAt(guarded.Now), guarded.Now);
        check(guarded.Drain().Any(e => e.Fact is ProjectileFact p && p.Template == 351411) &&
            guarded.PresentationSnapshot().All(e => e.Fact is not AutoBulletFact),
            "recovered reflection still consumes exactly one real aim request");

        var respawn = World(); respawn.Drain();
        var killer = respawn.Actor(1)!; var victim = respawn.Actor(2)!;
        killer.Damage(victim, victim.MaxHp * 100, 1000, school: "true"); respawn.Drain();
        respawn.Advance(3000);
        var facts = respawn.Drain(); var frozen = facts.Select(e => e.Fact).OfType<ActorRespawnFact>().Single().Snapshot;
        killer.Damage(victim, 100, 3000, school: "true");
        check(frozen.Hp == frozen.MaxHp && victim.Hp < victim.MaxHp && victim.Generation == 1,
            "respawn wire fact freezes event-time HP even when a later catch-up event damages the new life");
    }
}
