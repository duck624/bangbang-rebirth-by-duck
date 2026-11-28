using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class TurretBalanceChecks
{
    private sealed class Probe(SourceActorState actor) : SourceBattleKit(actor)
    {
        public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>();
        public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { }
        public override void Event(SourceKitEvent value, long now) { }
        public override bool Piercing(SourceFlight flight) => false;
        public override void Hit(SourceFlight flight, SourceActorState target, long now) { }
    }

    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates"));
        var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        var turrets = NativeBattleSession.MapIds.Where(id => id != 101)
            .SelectMany(id => maps.Get(id).Script?.Npcs ?? Array.Empty<SourceMapNpc>())
            .Where(n => n.Type == 4 && n.Hp > 0 && !n.ScriptOnly)
            .GroupBy(n => n.Template).Select(g => g.First()).ToArray();
        check(turrets.Length > 0, "turret tuning: inventory includes real turret templates from supported PvP maps");

        foreach (var sourceNpc in turrets)
        {
            var npcRow = data.Row("NpcTemplate_table", ("nTemplateId", sourceNpc.Template));
            int skill = npcRow.Int("nPropsId"), interval = npcRow.Int("nInterval");
            double distance = Math.Min(240, npcRow.Int("iAlertRange") * .75);
            var targetPosition = new MapPoint(600 + distance, 600);
            // Isolate each real template from terrain and other turrets. This tests
            // the shared firing/flight/collision pipeline, not a new map layout.
            SourceBattleArena World(double multiplier)
            {
                var npc = sourceNpc with
                {
                    Instance = 1, Position = new(600, 600), Camp = 1,
                    Rectangle = new(564, 564, 636, 636), Base = false,
                    ScriptOnly = false, PveGate = false, PveAmbush = false,
                    SpiderNest = 0, Explosion = null, Removes = null, Unlocks = null
                };
                var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
                { [1] = new[] { new MapPoint(200, 200) }, [2] = new[] { targetPosition } };
                var definition = new SourceMapDefinition(19, 2000, 2000, new(36, 36, 1964, 1964),
                    [], [], [], spawns, spawns, new(new[] { npc }, [], [], []));
                SourceActorInfo[] actors =
                [new(1, 30000001, "Friendly", 10000019, 6, 1, new(200, 200)),
                 new(2, 30000002, "Target", 10000019, 6, 2, targetPosition)];
                var world = new SourceBattleArena(new(definition), data, actors, 1000,
                    a => new Probe(a), () => .9,
                    a => new SourcePkController(a, installObjects: true), multiplier);
                var tower = world.Actors.Single(a => a.Info.MapNpc?.Type == 4);
                ((SourceMapObjectKit)tower.Kit).MapTick(world.Now);
                return world;
            }

            var reference = World(1);
            var tuned = World(SourceBattleBalance.MapTurretProjectileSpeedMultiplier);
            ProjectileFact Shot(SourceBattleArena world) => world.Drain().Select(e => e.Fact).OfType<ProjectileFact>().Single();
            var oldShot = Shot(reference);
            var slowShot = Shot(tuned);
            check(Math.Abs(slowShot.Speed - oldShot.Speed * .65) <= 1,
                $"turret tuning {sourceNpc.Template}: physical projectile speed reduced35percent with integer rounding");
            check(slowShot.Template == oldShot.Template && slowShot.Template == skill &&
                  slowShot.Destination == oldShot.Destination,
                $"turret tuning {sourceNpc.Template}: skill and destination unchanged");
            if (skill != 301)
            {
                var missed = World(.65);
                var missedShot = Shot(missed);
                missed.Actor(2)!.Position = new(1500, 1500);
                var lifetime = data.Row("SkillTemplate_table", ("nId", skill)).Int("iLifeTime");
                missed.Advance(1000 + lifetime + 20);
                check(missed.PresentationSnapshot().Any(e => e.Fact is ProjectileFact p && p.Id == missedShot.Id),
                    $"turret tuning {sourceNpc.Template}: slower free shot retains its range beyond former lifetime");
            }
            var tower = tuned.Actors.Single(a => a.Info.MapNpc?.Type == 4);
            check(((SourceMapObjectKit)tower.Kit).TurretState?.Next == 1000 + interval,
                $"turret tuning {sourceNpc.Template}: source firing interval unchanged");
            check(tuned.PresentationSnapshot().Any(e => e.Fact is ProjectileFact p && p.Id == slowShot.Id && p.Speed == slowShot.Speed),
                $"turret tuning {sourceNpc.Template}: published native projectile uses the slower simulation speed");

            long hitAt = 1000;
            while (reference.Actor(2)!.Hp == reference.Actor(2)!.MaxHp && hitAt < 4000)
            { hitAt += 20; reference.Advance(hitAt); }
            check(reference.Actor(2)!.Hp < reference.Actor(2)!.MaxHp,
                $"turret tuning {sourceNpc.Template}: reference shot reaches real target");
            tuned.Advance(hitAt);
            check(tuned.Actor(2)!.Hp == tuned.Actor(2)!.MaxHp,
                $"turret tuning {sourceNpc.Template}: target remains unharmed at former hit time");
            long later = hitAt;
            while (tuned.Actor(2)!.Hp == tuned.Actor(2)!.MaxHp && later < 5000)
            { later += 20; tuned.Advance(later); }
            check(later > hitAt && tuned.Actor(2)!.Hp < tuned.Actor(2)!.MaxHp,
                $"turret tuning {sourceNpc.Template}: hit is committed later by collision, not merely slowed artwork");

            check(tuned.Actor(2)!.MaxHp - tuned.Actor(2)!.Hp == reference.Actor(2)!.MaxHp - reference.Actor(2)!.Hp,
                $"turret tuning {sourceNpc.Template}: first real impact preserves damage");
            var tankShot = tuned.Shoot(tuned.Actor(1)!, skill, new(200, 200), targetPosition,
                1, "physical", target: skill == 301 ? tuned.Actor(2) : null)!;
            var row = data.Row("SkillTemplate_table", ("nId", skill));
            var rawPath = SourceProjectileRules.Launch(new(skill, row.Int("iLifeTime"), row.Int("iFlyRange")),
                new(200, 200), targetPosition, tuned.Now, skill == 301 ? tuned.Actor(2)!.Life : null)!;
            check(tankShot.Path.Speed == rawPath.Speed,
                $"turret tuning {sourceNpc.Template}: tank shots sharing that template retain their original speed");
        }
    }
}
