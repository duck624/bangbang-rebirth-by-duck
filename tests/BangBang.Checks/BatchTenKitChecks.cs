using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BatchTenKitChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates")); var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);
        SourceActorInfo A(int id, int tank, int camp, int x, int y = 612) => new(id, 30000000 + id, "Batch " + id, tank, 6, camp, new(x, y));
        SourceBattleArena W(params SourceActorInfo[] actors) => new(new(maps.Get(101)), data, actors, 1000, SourceKitRegistry.Create, () => .5);
        SourceBattleArena Pair(int tank) => W(A(1, tank, 1, 444), A(2, 10000032, 2, 588));

        var panther = Pair(10000100); panther.Cast(1, 1, new(852, 612), 2, 1001); panther.Advance(1401);
        check(panther.Actor(1)!.Kit.CastLocked && panther.Actor(2)!.Motion is not null, "Panther E holds the actual contacted victim in its own carrying motion");
        panther.Actor(1)!.Kit.Interrupt(1401);
        check(!panther.Actor(1)!.Kit.CastLocked && panther.Actor(1)!.Motion is null && panther.Actor(2)!.Motion is null, "Panther interrupted carry releases both motions and the cast lock");
        var pspace = Pair(10000100); pspace.Drain(); pspace.Cast(1, 2, new(588, 612), 2, 1001); pspace.Advance(5501); var pf = pspace.Drain();
        check(!pspace.Actor(1)!.Hidden && !pspace.Actor(1)!.Immune && !pspace.Actor(1)!.Kit.CastLocked, "Panther completed Space restores targetability and movement");
        check(pf.Any(f => f.Fact is ProjectileFact { Template: 375310 }) && pspace.Actor(2)!.Hp < pspace.Actor(2)!.MaxHp, "Panther Space emits native visual flights alongside committed melee damage");

        var sponge = W(A(1, 10000045, 1, 444), A(2, 10000032, 2, 588), A(3, 10000032, 2, 612));
        sponge.Drain(); sponge.Cast(1, 0, new(588, 612), 2, 1001); sponge.Advance(1501);
        check(!sponge.Drain().Any(f => f.Fact is ProjectileFact { Template: 319102 }), "Sponge primary does not invent a soap passive proc");
        sponge.Cast(1, 2, new(444, 612), 1, 1502); var sf = sponge.Drain();
        check(sf.Count(f => f.Fact is ProjectileFact { Template: 319102 }) == 1 && sponge.Actor(2)!.Hp < sponge.Actor(2)!.MaxHp && sponge.Actor(3)!.Hp < sponge.Actor(3)!.MaxHp,
            "Sponge multi-victim Space creates one soap per damaging cast, not one per victim");
        check(!sponge.Actor(1)!.Kit.Slots.ContainsKey(10), "Sponge preserves the source two-active kit with no fabricated R");
        sponge.Actor(2)!.Damage(sponge.Actor(1)!, 1000000, 1502, school: "true"); sponge.Advance(2502);
        check(sponge.Objects.Values.Any(o => o.Template == 319102), "Sponge released soap still lands after its caster dies");

        var scorpion = Pair(10000069); scorpion.Cast(1, 1, new(588, 612), 2, 1001); scorpion.Cast(1, 0, new(588, 612), 2, 1002); scorpion.Advance(1402);
        var poisoned = scorpion.Actor(2)!; check(poisoned.HasBuff(343111, 1402), "Scorpion enhanced primary applies its first real poison stack");
        poisoned.RemoveBuff(343111, 1402); var cleansedHp = poisoned.Hp; scorpion.Advance(3002);
        check(poisoned.Hp == cleansedHp, "Scorpion removed poison version cannot execute a delayed DOT");
        var scspace = Pair(10000069); scspace.Cast(1, 2, new(444, 612), 1, 1001); scspace.Cast(1, 2, new(444, 612), 1, 6001);
        check(scspace.Actor(1)!.Kit.Status(2, 6001).Count == 0 && scspace.Actor(1)!.Kit.Status(2, 6001).NextCharge == 16001, "Scorpion consumes two stored Space charges with one independent refill clock");

        var star = Pair(10000089); star.Cast(1, 2, new(444, 612), 1, 1001); star.Advance(1101); star.Actor(1)!.Kit.Interrupt(1101); var beforeSweep = star.Actor(2)!.Hp; star.Advance(1751);
        check(star.Actor(2)!.Hp < beforeSweep && !star.Actor(1)!.Kit.WalkingLocked && star.Actor(1)!.Blocked("attack", 1751), "Star Lord mobile sweep survives ordinary interruption while blocking only attacks");
        star.Actor(2)!.Damage(star.Actor(1)!, 1000000, 1751, school: "true"); star.Drain(); star.Advance(1901);
        check(!star.Drain().Any(f => f.Fact is SkillFact { Skill: 364301 }), "Star Lord death stops future sweep hits immediately");
        var jump = Pair(10000089); jump.Cast(1, 10, new(684, 612), 2, 1001); jump.Advance(1051);
        check(jump.Actor(1)!.Hidden && jump.Actor(1)!.Immune, "Star Lord jump installs its temporary airborne protection only after takeoff");
        jump.Advance(1601); check(!jump.Actor(1)!.Hidden && !jump.Actor(1)!.Immune && !jump.Actor(1)!.Kit.CastLocked, "Star Lord landing clears protection and locks");

        var natsu = Pair(10000090); var n = natsu.Actor(1)!;
        for (int i = 0; i < 3; i++) { n.Cooldowns[1] = 0; natsu.Cast(1, 1, new(588, 612), 2, 1001 + 200 * i); natsu.Advance(1101 + 200 * i); }
        check(n.HasBuff(365108, 1501), "Natsu stores exactly three active casts before consuming its passive");
        n.Cooldowns[1] = 0; natsu.Cast(1, 1, new(588, 612), 2, 1601);
        check(!n.HasBuff(365108, 1601) && n.HasBuff(365109, 1601) && n.Cooldowns[1] == 1601, "Natsu fourth active consumes stacks and reduces that skill cooldown by six seconds");
        var aura = Pair(10000090); aura.Cast(1, 2, new(444, 612), 1, 1001);
        check(aura.Actor(1)!.Kit.Status(1, 1001).Skill == 365501 && aura.Actor(1)!.Kit.Status(10, 1001).Skill == 365601, "Natsu aura switches both native enhanced skill slots");
        aura.Actor(2)!.Damage(aura.Actor(1)!, 1000000, 1002, school: "true"); aura.Advance(3002);
        check(aura.Actor(1)!.Kit.Status(1, 3002).Skill == 365201 && aura.Actor(1)!.Kit.Status(10, 3002).Skill == 365301, "Natsu death and respawn cannot retain stale enhanced slots");

        var mermaid = W(A(1, 10000065, 1, 444), A(2, 10000032, 2, 588), A(3, 10000032, 2, 612)); mermaid.Cast(1, 10, new(588, 612), 2, 1001); mermaid.Advance(1301);
        check(mermaid.Actor(1)!.Shields.Count == 1 && mermaid.Actor(1)!.Cooldowns[10] == 4001, "Mermaid R multi-victim burst refunds cooldown and adds its shield once per cast");
        check(mermaid.Actor(2)!.HasBuff(340103, 1301) && mermaid.Actor(3)!.HasBuff(340103, 1301), "Mermaid splash marks all affected enemies with its actual source ownership");
        var geyser = Pair(10000065); geyser.Cast(1, 1, new(588, 612), 2, 1001); geyser.Actor(2)!.Damage(geyser.Actor(1)!, 1000000, 1001, school: "true"); geyser.Drain(); geyser.Advance(1801);
        check(geyser.Actor(2)!.Hp < geyser.Actor(2)!.MaxHp && geyser.Drain().Any(f => f.Fact is ObjectRemovedFact { Destroyed: true }), "Mermaid committed geyser survives caster death and emits its native impact removal");

        var ox = Pair(10000103); var bull = ox.Actor(1)!; bull.AddShield(304111, 10000, 1000); ox.Drain(); ox.Actor(2)!.Damage(bull, 1000, 1000, school: "true");
        check(!ox.Drain().Any(f => f.Fact is SkillFact { Skill: 378501 }), "Ox shield absorption does not count as HP loss for its cry passive");
        bull.RemoveBuff(304111, 1000); ox.Drain(); ox.Actor(2)!.Damage(bull, bull.MaxHp * D(".21"), 1000, school: "true");
        check(ox.Drain().Count(f => f.Fact is SkillFact { Skill: 378501 }) == 2, "Ox actual HP loss crosses two ten-percent thresholds and triggers two cries");
        var oready = Pair(10000103); oready.Cast(1, 2, new(588, 612), 2, 1001); oready.Actor(1)!.Kit.Interrupt(1101);
        check(!oready.Actor(1)!.Kit.CastLocked && oready.Actor(1)!.Cooldowns[2] == 6101, "Ox interrupted Space releases control and uses its source five-second recovery cooldown");

        var hikari = W(A(1, 10000107, 1, 444), A(2, 10000032, 1, 492), A(3, 10000032, 2, 588)); hikari.Cast(1, 1, new(588, 612), 3, 1001); hikari.Advance(1301);
        check(hikari.Actor(2)!.HasBuff(382121, 1301) && !hikari.Actor(3)!.HasBuff(382121, 1301), "Hikari inspire grants projectile wards to allies, never enemies");
        check(hikari.Actor(3)!.HasBuff(382213, 1301), "Hikari E applies the source shield-suppression debuff on its actual impact");
        hikari.Actor(3)!.AddShield(304111, 1000, 1301); check(hikari.Actor(3)!.Shields.Count == 0, "Hikari suppression prevents a new shield instead of just hiding its display");
        var temple = Pair(10000107); temple.Cast(1, 2, new(444, 612), 1, 1001); temple.Advance(2001);
        check(temple.Actor(1)!.Kit.Status(2, 2001).End == 0 && !temple.Actor(1)!.Kit.WalkingLocked, "Hikari temple permits walking and presents the active-state cooldown after its windup");
        temple.Advance(5001); check(temple.Actor(1)!.Cooldowns[2] == 35001 && temple.Actor(1)!.HasBuff(382331, 5001), "Hikari thirty-second cooldown starts after the third temple pulse");

        var fire = Pair(10000105); fire.Cast(1, 10, new(444, 612), 1, 1001); var fg = fire.Actor(1)!;
        check(fg.Kit.Status(0, 1001).Skill == 380141, "Fire God R enables the first native melee stage");
        for (int i = 0; i < 3; i++) { fire.Cast(1, 0, new(588, 612), 2, 1002 + i * 1100); check(fg.Kit.Status(0, 1002 + i * 1100).Skill == (i == 2 ? 380100 : 380142 + i), "Fire God melee stage advances once per primary and ends after its third strike"); }
        var burns = Pair(10000105); burns.Cast(1, 2, new(444, 612), 1, 1001); burns.Advance(3001);
        check(burns.Actor(1)!.Kit.BurningCount(3001) == 1 && burns.Actor(2)!.HasBuff(380121, 3001), "Fire God damage condition counts an actual owned burning victim");
        burns.Actor(2)!.RemoveBuff(380121, 3001); check(burns.Actor(1)!.Kit.BurningCount(3001) == 0, "Fire God cleansed burn immediately stops contributing damage and defense bonuses");

        var chu = Pair(10000112); chu.Cast(1, 10, new(588, 612), 2, 1001); chu.Advance(2401); var caster = chu.Actor(1)!;
        check(caster.Kit.Status(10, 2401).Skill == 388431 && caster.Mp < caster.BaseStat("iMp"), "Chu Du active channel exposes its recast slot and drains actual MP on its own clock");
        chu.Cast(1, 10, new(588, 612), 2, 2402); int stoppedMp = caster.Mp; chu.Advance(2802);
        check(caster.Kit.Status(10, 2802).Skill == 388401 && caster.Mp == stoppedMp && caster.Cooldowns[10] == 8402, "Chu Du manual channel stop invalidates pending beam/cost timers and starts cooldown");
        var orbs = Pair(10000112); orbs.Drain(); orbs.Cast(1, 1, new(732, 612), 2, 1001); orbs.Advance(2001); var orb = orbs.Objects.Values.Single(o => o.Template == 388201);
        check(orb.Hp == 10 && orb.Buffs?.Select(b => b.Template).SequenceEqual(new[] { 388205, 388206 }) == true && !orbs.Actors.Any(a => a.Id == orb.Id), "Chu Du orb retains native ten HP/buffs and is deliberately absent from targetable tank actors");
        var packets = NativeBattlePresentation.Entry(orbs, 2, 1, 1001); bool ReadOrb(SixcubeFrame frame) { if (frame.MessageId != 1556) return false; var r = new NativeReader(frame.Payload); r.U32(); if (r.U32() != orb.Id) return false; return r.U32() == 388201; }
        check(packets.Any(ReadOrb), "Chu Du reconnect replays the same living orb identity without spawning or exploding it again");
        orbs.Advance(11001); check(!orbs.Objects.Values.Any(o => o.Template == 388201) && orbs.Drain().Count(f => f.Fact is ObjectRemovedFact o && o.Id == orb.Id && o.Destroyed) == 1, "Chu Du orb timeout explodes exactly once and invalidates duplicate expiry callbacks");
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
