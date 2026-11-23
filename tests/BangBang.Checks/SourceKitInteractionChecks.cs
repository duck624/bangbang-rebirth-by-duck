using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

static class SourceKitInteractionChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates")); var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);
        SourceBattleArena World(params SourceActorInfo[] actors) => new(new(maps.Get(101)), data, actors, 1000, SourceKitRegistry.Create, () => .5);
        var support = World(new(1, 30000001, "Teddy", 10000032, 6, 1, new(444, 612)),
            new(2, 30000002, "Ally near", 10000064, 6, 1, new(492, 612)), new(3, 30000003, "Ally middle", 10000064, 6, 1, new(540, 612)),
            new(4, 30000004, "Ally far", 10000064, 6, 1, new(780, 804)), new(5, 30000005, "Enemy", 10000077, 6, 2, new(780, 804)));
        foreach (var ally in support.Actors.Where(a => a.Camp == 1)) support.Actor(5)!.Damage(ally, 1000, 1000, school: "true");
        var before = support.Actors.ToDictionary(a => a.Id, a => a.Hp); support.Cast(1, 1, new(444, 612), 1, 1001);
        check(support.Actors.Where(a => a.Camp == 1 && a.Id != 4).All(a => a.Hp > before[a.Id]) && support.Actor(4)!.Hp == before[4] && support.Actor(5)!.Hp == before[5],
            "Teddy E heals self and exactly two nearest living allies without healing the enemy or a third ally");

        var chopper = World(new(1, 30000001, "Chopper", 10000029, 6, 1, new(444, 612)),
            new(2, 30000002, "Ally", 10000064, 6, 1, new(492, 612)), new(3, 30000003, "Enemy", 10000077, 6, 2, new(780, 804)));
        chopper.Actor(3)!.Damage(chopper.Actor(2)!, 1000, 1000, school: "true"); var hurt = chopper.Actor(2)!.Hp;
        chopper.Cast(1, 1, new(492, 612), 2, 1001);
        check(chopper.Actor(2)!.Hp > hurt && chopper.Actor(2)!.HasBuff(304202, 1001), "Chopper E applies its real heal/buff to the selected allied actor");

        var pea = World(new(1, 30000001, "Pea", 10000033, 6, 1, new(444, 612)), new(2, 30000002, "Enemy", 10000077, 6, 2, new(780, 804)));
        pea.Cast(1, 1, new(444, 612), 1, 1001); pea.Drain(); pea.Advance(2001); var facts = pea.Drain();
        bool Armed(SixcubeFrame p)
        { if (p.MessageId != 1556) return false; var r = new NativeReader(p.Payload); r.U32(); r.U32(); return r.U32() == 307211; }
        check(NativeBattlePresentation.ForViewer(pea, 1, 1001, facts).Any(Armed) && !NativeBattlePresentation.ForViewer(pea, 2, 1001, facts).Any(Armed),
            "armed Pea trap is sent only to its own camp during live packet publication");
        check(NativeBattlePresentation.Entry(pea, 1, 1, 1001).Any(Armed) && !NativeBattlePresentation.Entry(pea, 2, 1, 1001).Any(Armed),
            "reconnect snapshot cannot reveal an armed enemy Pea trap");
        pea.Actor(2)!.Damage(pea.Actor(1)!, 1000000, 2001, school: "true");
        check(pea.Objects.Count == 0, "Pea death removes its planted traps without detonating them");
        check(SourceKitRegistry.Capabilities.Count == 91 && SourceKitRegistry.Capabilities.Sum(c => c.ActiveSkills) == 268 && !SourceKitRegistry.Ready(10000999),
            "explicit ninety-one-kit allowlist does not enable other catalog tanks or invent missing native R slots");
        var captain = World(new(1, 30000001, "Captain", 10000031, 6, 1, new(444, 612)), new(2, 30000002, "Enemy", 10000064, 6, 2, new(780, 804)));
        captain.Cast(1, 2, new(444, 612), 1, 1001); captain.Advance(1501); var capt = captain.Actor(1)!;
        check(capt.HasBuff(323302, 1501) && capt.HasBuff(323303, 1501) && capt.Shields.Count > 0, "Captain courage installs dependent guard and speed only after its shield succeeds");
        capt.RemoveBuff(323301, 1501);
        check(!capt.HasBuff(323302, 1501) && !capt.HasBuff(323303, 1501) && capt.Shields.Count == 0, "Captain shield removal also removes its dependent guard/speed rather than leaving stale advantages");

        var groot = World(new(1, 30000001, "Groot", 10000002, 6, 1, new(444, 612)),
            new(2, 30000002, "Ally", 10000064, 6, 1, new(492, 612)), new(3, 30000003, "Enemy", 10000031, 6, 2, new(540, 612)));
        var tree = groot.Actor(1)!; var allyTree = groot.Actor(2)!; var foeTree = groot.Actor(3)!;
        foeTree.Damage(allyTree, 1000, 1000, school: "true"); var damagedAlly = allyTree.Hp;
        groot.Cast(3, 2, new(540, 612), 3, 1001); groot.Advance(1501);
        check(foeTree.Shields.Count > 0, "Groot interaction fixture establishes a real Captain shield before stripping");
        foeTree.Buff(323122, 1501);
        groot.Cast(1, 2, new(540, 612), 3, 1502); groot.Advance(2502);
        check(!foeTree.HasBuff(323122, 2502) && foeTree.HasBuff(416315, 2502) && foeTree.Shields.Count > 0,
            "Groot strips source-listed defensive buffs while retaining Captain's shield excluded by source defense policy");
        check(allyTree.Hp > damagedAlly && allyTree.HasBuff(416313, 2502), "Groot field heals nearby allies and attaches source skill-conversion protection");
        foeTree.Buff(323122, 2502);
        check(!foeTree.HasBuff(323122, 2502), "Groot defense suppression rejects a new source-listed defense buff rather than only hiding its icon");
        foeTree.Damage(allyTree, 500, 2502, school: "true", basic: true); var hpBeforeSkill = allyTree.Hp;
        bool hpLost = foeTree.Damage(allyTree, 100, 2502, school: "energy");
        check(!hpLost && allyTree.Hp > hpBeforeSkill, "Groot skill protection converts resolved non-basic damage into healing without triggering damage credit");
        groot.Cast(1, 10, tree.PositionAt(2503), 1, 2503); groot.Advance(3003);
        check(tree.Stat("iEgAtk", 3003) == tree.BaseStat("iEgAtk"), "Groot drain does not borrow stats when its damage was fully absorbed by a shield");
        foeTree.RemoveBuff(323301, 3003); groot.Advance(3503); var attackWithLoan = tree.Stat("iEgAtk", 3503);
        check(attackWithLoan > tree.BaseStat("iEgAtk") && foeTree.Stat("iEgAtk", 3503) < foeTree.BaseStat("iEgAtk"),
            "Groot drain adds and subtracts signed flat loans using original victim stats");
        tree.RemoveBuff(416413, 3503);
        check(tree.Stat("iEgAtk", 3503) == tree.BaseStat("iEgAtk"), "Groot attack loan becomes inactive immediately when its enabling buff is removed");
        groot.Advance(10003);
        check(tree.Stat("iEgAtk", 10003) == tree.BaseStat("iEgAtk") && foeTree.Stat("iEgAtk", 10003) == foeTree.BaseStat("iEgAtk"),
            "Groot temporary stat loans expire without mutating either actor's base stats");

        var spider = World(new(1, 30000001, "Spider", 10000008, 6, 1, new(444, 612)),
            new(2, 30000002, "Enemy", 10000064, 6, 2, new(780, 804)));
        var webber = spider.Actor(1)!; webber.Mp = 0; spider.Drain(); spider.Cast(1, 1, new(636, 612), 2, 1001);
        check(webber.Cooldowns[1] == 0 && webber.Motion is null && !spider.Drain().Any(f => f.Fact is SkillFact { Skill: 303201 }),
            "Spider without25MP cannot dash, consume cooldown or publish a fake dash animation");
        spider.Cast(1, 10, new(636, 612), 2, 1002); var webFacts = spider.Drain();
        check(webber.Kit.Status(10, 1002).Count == 2 && webber.Kit.Status(0, 1002).Skill == 303131 &&
            NativeBattlePresentation.ForViewer(spider, 1, 1001, webFacts).Any(p => p.MessageId == 1579) &&
            !NativeBattlePresentation.ForViewer(spider, 2, 1001, webFacts).Any(p => p.MessageId == 1579),
            "Spider R spends one charge and publishes empowered-primary hotbar replacement only to its owner");
        spider.Cast(1, 2, new(636, 612), 2, 1003); spider.Advance(2203);
        check(spider.Objects.Count >= 2, "Spider field and launched web create their actual timed objects");
        spider.Actor(2)!.Damage(webber, 1000000, 2203, school: "true", periodic: true);
        check(!webber.Alive && spider.Objects.Count == 0, "Spider death removes field/web objects and their pending damage ownership");
        spider.Advance(5203);
        check(webber.Alive && spider.Objects.Count == 0 && webber.Mp > 0, "Spider respawns with resources without reviving old field/web objects");

        var ghost = World(new(1, 30000001, "Ghost", 10000038, 6, 1, new(444, 612)),
            new(2, 30000002, "Enemy", 10000064, 6, 2, new(540, 612)));
        var rider = ghost.Actor(1)!; var opponent = ghost.Actor(2)!; ghost.Drain();
        opponent.Damage(rider, 1000000, 1000, school: "true"); var soulFacts = ghost.Drain();
        int formMaximum = checked((int)(rider.BaseStat("iHp") * SourceDecimal.Parse("1.5")).CeilingInt64());
        check(rider.Alive && rider.Generation == 0 && rider.Hp == rider.MaxHp && rider.View(1000).MaxHp == formMaximum &&
            soulFacts.Any(f => f.Fact is AttributeFact { Field: 3 } max && max.Value == formMaximum) && !soulFacts.Any(f => f.Fact is DeathDelayFact),
            "Ghost lethal interception publishes150percent max/currentHP while retaining the same live generation and no respawn delay");
        ghost.Move(1, rider.PositionAt(1001), 3, 1001); ghost.Cast(1, 1, opponent.PositionAt(1002), 2, 1002);
        check(rider.Motion is not null && rider.Cooldowns[1] == 0, "Ghost soul form can walk while manual attacks remain sealed");
        ghost.Advance(4000);
        check(rider.Alive && rider.Generation == 0 && rider.MaxHp == rider.BaseStat("iHp") && rider.HasBuff(312161, 4000),
            "Ghost ten successful hellfire embers revive the living form without incrementing respawn generation");
        ghost.Advance(12000); opponent.Position = new(900, 804); opponent.Motion = null;
        opponent.Damage(rider, 1000000, 12000, school: "true"); rider.RemoveBuff(312111, 12000);
        opponent.Damage(rider, 1000000, 12000, school: "true");
        check(!rider.Alive && rider.MaxHp == rider.BaseStat("iHp") && ghost.Objects.Values.Any(o => o.Template == 312411),
            "Ghost actual vulnerable-form death restores base maxHP and creates its delayed death flame");
        ghost.Advance(12500); check(ghost.Objects.Count == 0, "Ghost death flame expires once after its410ms source event");
        ghost.Advance(14000); check(rider.Alive && rider.Generation == 1 && rider.MaxHp == rider.BaseStat("iHp"), "Ghost real death alone schedules a new respawn generation");

        var judge = World(new(1, 30000001, "Ghost", 10000038, 6, 1, new(444, 612)), new(2, 30000002, "Enemy", 10000064, 6, 2, new(540, 612)));
        judge.Cast(1, 2, new(540, 612), 2, 1001);
        check(judge.Actor(1)!.Speed(1001) == 0, "Ghost judgment channel holds walking only while an actual target is bound");
        judge.Actor(1)!.Damage(judge.Actor(2)!, 1000000, 1002, school: "true");
        check(judge.Actor(1)!.Speed(1002) > 0 && !judge.Actor(1)!.HasBuff(312331, 1002), "Ghost judgment target death releases the channel and dependent control immediately");
    }
}
