using BangBang.Domain;
using BangBang.Infrastructure;

static class LightningKitChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates")); var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);
        SourceBattleArena World(params SourceActorInfo[] actors) => new(new(maps.Get(101)), data, actors, 1000, SourceKitRegistry.Create, () => .5);
        SourceActorInfo Actor(int id, int tank, int camp, int x, int y = 612) => new(id, 30000000 + id, "Lightning test " + id, tank, 6, camp, new(x, y));
        var chain = World(Actor(1, 10000039, 1, 444), Actor(2, 10000032, 2, 540), Actor(3, 10000032, 2, 612),
            Actor(4, 10000032, 2, 684), Actor(5, 10000032, 2, 756), Actor(6, 10000032, 2, 828), Actor(7, 10000032, 2, 900), Actor(8, 10000032, 1, 576));
        var hp = chain.Actors.ToDictionary(a => a.Id, a => a.Hp);
        chain.Cast(1, 1, new(540, 612), 2, 1001); chain.Advance(5001);
        check(chain.Actors.Count(a => a.Camp == 2 && a.Hp < hp[a.Id]) == 5 && chain.Actor(7)!.Hp == hp[7] && chain.Actor(8)!.Hp == hp[8],
            "Thor chain visits at most five distinct enemies and never an ally or a sixth victim");

        var shield = World(Actor(1, 10000039, 1, 444), Actor(2, 10000029, 2, 540)); var protectedActor = shield.Actor(2)!; var protectedHp = protectedActor.Hp;
        shield.Cast(1, 1, new(540, 612), 2, 1001); shield.Advance(1501);
        check(protectedActor.Hp == protectedHp && !protectedActor.HasBuff(313131, 1501), "Thor fully shielded lightning does not trigger the extra3percentHP hit or a shock mark");

        var cue = World(Actor(1, 10000039, 1, 444), Actor(2, 10000032, 2, 540)); var cueVictimHp = cue.Actor(2)!.Hp;
        cue.Cast(1, 10, new(540, 612), 2, 1001); cue.Advance(1501);
        check(cue.Objects.Count == 1 && cue.Objects.Values.Single().Template == 313402 && cue.Actor(2)!.Hp == cueVictimHp,
            "Thor500ms lightning cue removal is presentation only, before the600ms damaging strike");
        cue.Advance(1601);
        check(cue.Objects.Count == 0 && cue.Actor(2)!.Hp < cueVictimHp, "Thor strike damages once at600ms and removes its separate source object");

        var field = World(Actor(1, 10000039, 1, 444), Actor(2, 10000032, 2, 540));
        field.Cast(1, 2, new(540, 612), 2, 1001); field.Advance(2001);
        check(field.Objects.Values.Any(o => o.Template == 313302), "Thor successful hammer creates its real persistent thunder field");
        field.Actor(2)!.Damage(field.Actor(1)!, 1000000, 2001, school: "true"); var hpAtDeath = field.Actor(2)!.Hp;
        field.Advance(2901);
        check(!field.Actor(1)!.Alive && field.Actor(2)!.Hp < hpAtDeath && field.Objects.Values.Any(o => o.Template == 313302),
            "Thor already-created field keeps its source damage schedule while its owner is dead");
        field.Advance(7001); check(field.Objects.Count == 0, "Thor surviving field expires normally after its four-second lifetime");

        var cancel = World(Actor(1, 10000039, 1, 444), Actor(2, 10000032, 2, 540));
        cancel.Cast(1, 2, new(540, 612), 2, 1001); cancel.Advance(1051); cancel.Actor(1)!.Kit.Interrupt(1051); cancel.Advance(2001);
        check(cancel.Actor(1)!.Cooldowns[2] == 11051 && cancel.Objects.Count == 0, "Thor interrupted150ms hammer uses source10second replacement cooldown and never spawns a field");

        var pierce = World(Actor(1, 10000047, 1, 444), Actor(2, 10000032, 2, 540), Actor(3, 10000032, 2, 612), Actor(4, 10000032, 1, 576));
        var allyHp = pierce.Actor(4)!.Hp; pierce.Cast(1, 10, new(720, 612), 2, 1001); pierce.Advance(2001);
        var status = pierce.Actor(1)!.Kit.Status(10, 2001);
        check(status.Count == 1 && status.NextCharge == 5001 && pierce.Actor(4)!.Hp == allyHp && pierce.Actor(2)!.HasBuff(321121, 2001) && pierce.Actor(3)!.HasBuff(321121, 2001),
            "Pikachu R pierces two enemies, grants one-second refill credit per victim and ignores its ally");
        pierce.Advance(3001);
        check(pierce.Actor(1)!.Kit.Status(10, 3001).NextCharge == 5001, "Pikachu R never awards duplicate refill credit for an already-hit life");

        var marks = World(Actor(1, 10000047, 1, 444), Actor(2, 10000032, 2, 540));
        marks.Actor(1)!.Buff(321124, 1000, marks.Actor(2)); marks.Cast(1, 0, new(540, 612), 2, 1001); marks.Advance(1501);
        check(!marks.Actor(2)!.HasBuff(321124, 1501) && marks.Actor(2)!.HasBuff(321111, 1501) && marks.Actor(2)!.HasBuff(321114, 1501),
            "Pikachu fifth mark consumes the four-mark state and activates its real detonation and wound debuffs");

        var aura = World(Actor(1, 10000047, 1, 444), Actor(2, 10000032, 2, 540));
        aura.Actor(2)!.Damage(aura.Actor(1)!, 1000, 1000, school: "true"); var hurt = aura.Actor(1)!.Hp;
        aura.Cast(1, 2, new(540, 612), 2, 1001); aura.Advance(6001); var hpAfterAura = aura.Actor(2)!.Hp;
        check(aura.Actor(1)!.Hp > hurt && hpAfterAura < aura.Actor(2)!.MaxHp, "Pikachu five-second Space applies real periodic damage and source30percent lifesteal");
        aura.Advance(10001); check(aura.Actor(2)!.Hp == hpAfterAura, "Pikachu Space stops its damage after the last five-second tick");

        var death = World(Actor(1, 10000047, 1, 444), Actor(2, 10000032, 2, 540));
        death.Cast(1, 2, new(540, 612), 2, 1001); death.Advance(1501);
        death.Actor(2)!.Damage(death.Actor(1)!, 1000000, 1501, school: "true"); var enemyHp = death.Actor(2)!.Hp; death.Advance(2501);
        check(death.Actor(2)!.Hp == enemyHp, "Pikachu death cancels its mobile discharge rather than damaging from a stale cast");
    }
}
