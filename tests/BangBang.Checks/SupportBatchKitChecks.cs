using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

static class SupportBatchKitChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates")); var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);
        SourceActorInfo A(int id, int tank, int camp, int x, int y = 612) => new(id, 30000000 + id, "Support " + id, tank, 6, camp, new(x, y));
        SourceBattleArena W(params SourceActorInfo[] actors) => new(new(maps.Get(101)), data, actors, 1000, SourceKitRegistry.Create, () => .5);
        SourceBattleArena Pair(int tank, int enemy = 10000032, int x = 588) => W(A(1, tank, 1, 444), A(2, enemy, 2, x));
        bool ObjectPacket(SixcubeFrame frame, uint id, int template)
        { if (frame.MessageId != 1556) return false; var r = new NativeReader(frame.Payload); r.U32(); return r.U32() == id && r.U32() == template; }

        var hulu = W(A(1, 10000037, 1, 444), A(2, 10000032, 1, 492), A(3, 10000032, 2, 732)); var owner = hulu.Actor(1)!; var ally = hulu.Actor(2)!;
        hulu.Actor(3)!.Damage(ally, 1000, 1000, school: "true"); var hurt = ally.Hp;
        hulu.Cast(1, 1, ally.PositionAt(1001), 2, 1001); var fullShield = ally.Shields.Single().Remaining; hulu.Advance(2201);
        check(ally.Hp > hurt && ally.Shields.Single().Remaining < fullShield && ally.HasBuff(311202, 2201), "Hulu allied shield converts its remaining amount to healing while retaining dependent protection");
        ally.RemoveBuff(311201, 2201); var cleansedHp = ally.Hp; hulu.Advance(3401);
        check(ally.Hp == cleansedHp && !ally.HasBuff(311202, 3401), "Hulu removed shield version cancels conversion and its dependent protection");
        var summon = Pair(10000037, x: 732); summon.Drain(); summon.Cast(1, 10, new(636, 612), 0, 1001); var turret = summon.Actors.Single(a => a.Info.Summon is not null); uint turretId = (uint)turret.Id;
        check(turret.MaxHp == summon.Actor(1)!.MaxHp * D(".5") && turret.Cooldowns.Count == 0 && turret.Speed(1001) == 0, "Hulu turret has its own half-health source stats and no player hotbar or walking speed");
        turret.SetMotion(turret.PositionAt(1001), new(924, 612), 720, 1001, 1); summon.Advance(2001);
        check(turret.PositionAt(2001) == new MapPoint(636, 612) && summon.Actor(2)!.Hp < summon.Actor(2)!.MaxHp, "Hulu fixed turret resists external movement and actually attacks nearby visible enemies");
        var entry = NativeBattlePresentation.Entry(summon, 2, 1, 1001);
        check(entry.Count(f => ObjectPacket(f, turretId, 20017)) == 1, "Hulu reconnect presents the existing NPC once rather than recreating it as a player tank");
        summon.Advance(14001); check(!summon.Actors.Any(a => a.Id == turretId), "Hulu expired turret keeps only needed delayed references and eventually retires its tombstone");

        var bay = W(A(1, 10000073, 1, 444), A(2, 10000032, 1, 684), A(3, 10000032, 2, 564)); var medic = bay.Actor(1)!; var friend = bay.Actor(2)!;
        bay.Cast(1, 2, friend.PositionAt(1001), 2, 1001); check(friend.HasBuff(347303, 1001) && medic.Kit.CastLocked, "Baymax guard applies to the chosen ally before the rescue flight starts");
        bay.Advance(2001); check(!medic.Kit.CastLocked && medic.Shields.Count > 0 && friend.Shields.Count > 0 && !friend.HasBuff(347303, 2001), "Baymax arrival removes temporary guard and grants both source shields");
        var tether = W(A(1, 10000073, 1, 444), A(2, 10000032, 1, 588), A(3, 10000032, 2, 924)); var b = tether.Actor(1)!; var recipient = tether.Actor(2)!;
        tether.Actor(3)!.Damage(recipient, 1000, 1000, school: "true"); var before = recipient.Hp; tether.Cast(1, 10, recipient.PositionAt(1001), 2, 1001); int mp = b.Mp; tether.Advance(2001);
        check(recipient.Hp > before && b.Mp < mp && b.Kit.Status(10, 2001).Skill == 347421, "Baymax ally tether heals on its own clock, spends MP and exposes the recast button");
        recipient.Position = new(1188, 804); recipient.Motion = null; tether.Advance(2002); var detachedHp = recipient.Hp; tether.Advance(3001);
        check(!recipient.HasBuff(347401, 3001) && b.Kit.Status(10, 3001).Skill == 347401 && recipient.Hp == detachedHp, "Baymax out-of-range tether cancels old ticks and restores the normal hotbar");
        var emergency = W(A(1, 10000073, 1, 444), A(2, 10000032, 1, 492), A(3, 10000032, 2, 780)); var low = emergency.Actor(2)!;
        emergency.Actor(3)!.Damage(low, low.MaxHp * D(".75"), 1000, school: "true"); check(low.Hp > low.MaxHp * D(".25") && low.HasBuff(347104, 1000), "Baymax emergency rescue reacts immediately after real incoming damage to an allied tank");

        var athena = W(A(1, 10000085, 1, 444), A(2, 10000032, 1, 492), A(3, 10000032, 2, 924)); var goddess = athena.Actor(1)!; goddess.Mp = 0;
        athena.Cast(1, 1, new(492, 612), 2, 1001); athena.Advance(1051); athena.Actor(3)!.Damage(athena.Actor(2)!, goddess.MaxHp * D(".061"), 1051, school: "true");
        check(goddess.Mp == 30 && athena.Actor(2)!.Hp == athena.Actor(2)!.MaxHp, "Athena returns15MP per three-percent owner-max-HP absorbed by her own shield");
        athena.Actor(2)!.RemoveBuff(359201, 1051); athena.Actor(2)!.AddShield(304111, 1000, 1051); athena.Actor(3)!.Damage(athena.Actor(2)!, 500, 1051, school: "true"); check(goddess.Mp == 30, "Athena does not refund absorption from a different shield after hers is removed");
        var blessing = Pair(10000085); var protectedActor = blessing.Actor(1)!; blessing.Cast(1, 2, new(444, 612), 1, 1001); blessing.Actor(2)!.Damage(protectedActor, 1000000, 1002, school: "true");
        check(protectedActor.Hp == 1 && protectedActor.Generation == 0, "Athena blessing preserves a living actor at one HP without recording a death or respawn");
        blessing.Advance(4001); check(protectedActor.Hp > 1 && !protectedActor.HasBuff(359301, 4001), "Athena three-second death floor ends and pays its versioned delayed heal");
        var visibility = Pair(10000085); visibility.Actor(2)!.Hidden = true; int initialMp = visibility.Actor(1)!.Mp; visibility.Cast(1, 10, new(588, 612), 2, 1001);
        check(visibility.Actor(1)!.Mp == initialMp && visibility.Actor(1)!.Kit.Status(10, 1001).Count == 3, "Athena cannot spend R charges or MP by acquiring an unobservable enemy");

        var hulk = Pair(10000034); var brute = hulk.Actor(1)!; hulk.Cast(1, 2, new(444, 612), 1, 1001); brute.Cooldowns[1] = brute.Cooldowns[10] = 11001;
        hulk.Actor(2)!.Damage(brute, 100, 1002, school: "true", basic: true); var reduced = brute.Cooldowns[1];
        check(reduced < 11001 && brute.HasBuff(308631, 1002), "Hulk rage reacts to actual basic HP loss by healing missing health and reducing leap/strike cooldown");
        brute.AddShield(304111, 10000, 1002); hulk.Actor(2)!.Damage(brute, 100, 1002, school: "true", basic: true);
        check(brute.Cooldowns[1] == reduced, "Hulk shield-only absorption does not trigger another basic-HP-loss cooldown refund");
        var leap = Pair(10000034); leap.Cast(1, 1, new(684, 612), 2, 1001); leap.Actor(1)!.Kit.Interrupt(1051); leap.Advance(1801);
        check(!leap.Actor(1)!.Kit.CastLocked && leap.Objects.Count == 0, "Hulk cancelled leap clears its warning and cannot land a delayed impact");

        var rewind = Pair(10000050); var hunter = rewind.Actor(1)!; var hpSnapshot = hunter.Hp; rewind.Cast(1, 1, new(444, 612), 1, 1001); rewind.Actor(2)!.Damage(hunter, 500, 1002, school: "true"); hunter.Position = new(780, 804); hunter.Motion = null; rewind.Advance(4501);
        check(hunter.Hp == hpSnapshot && hunter.PositionAt(4501) == new MapPoint(444, 612), "Time Hunter rewind restores the absolute saved HP and position rather than adding a heal amount");
        var portal = Pair(10000050, x: 732); portal.Cast(1, 10, new(636, 612), 2, 1001); portal.Advance(1301); portal.Drain(); portal.Cast(1, 10, new(636, 612), 2, 1302); portal.Advance(1352);
        check(portal.Actor(1)!.PositionAt(1352) == new MapPoint(636, 612) && !portal.Actor(1)!.Kit.CastLocked, "Time Hunter existing wormhole recast uses its successful50ms warp and releases input");
        portal.Advance(4801); var portalFacts = portal.Drain(); check(portal.Actor(2)!.Hp < portal.Actor(2)!.MaxHp && portalFacts.Count(f => f.Fact is ObjectRemovedFact { Destroyed: true }) == 1, "Time Hunter used wormhole still explodes exactly once at its source lifetime");
        var pull = Pair(10000050, x: 636); pull.Cast(1, 2, new(444, 612), 1, 1001); pull.Advance(1201); var pulled = pull.Actor(2)!;
        check(pulled.Motion?.Kind == 1 && pulled.HasBuff(325607, 1201), "Time Hunter channel creates a real owned pull segment");
        pull.Actor(1)!.Kit.Interrupt(1201); check(pulled.Motion is null && !pull.Actor(1)!.Kit.CastLocked && !pulled.HasBuff(325607, 1201), "Time Hunter cancellation stops only its owned pull and removes the channel lock");

        var peg = Pair(10000035); var pegasus = peg.Actor(1)!; var striker = peg.Actor(2)!; var shieldHp = pegasus.Hp;
        striker.Damage(pegasus, 100, 1000, school: "true", attackKey: "pellet-group"); striker.Damage(pegasus, 100, 1000, school: "true", attackKey: "pellet-group"); striker.Damage(pegasus, 100, 1000, school: "true", attackKey: "second"); striker.Damage(pegasus, 100, 1000, school: "true", attackKey: "third");
        check(pegasus.Hp == shieldHp && !pegasus.HasBuff(309111, 1000), "Pegasus three wards count attack identities; a shared pellet group cannot consume two wards");
        striker.Damage(pegasus, 100, 1000, school: "true", attackKey: "fourth"); check(pegasus.Hp == shieldHp - 100, "Pegasus fourth distinct hit deals damage after all wards are consumed");
        peg.Advance(6000); check(pegasus.HasBuff(309111, 6000), "Pegasus only renews its idle ward from the current five-second combat epoch");
        peg.Cast(1, 1, new(444, 612), 1, 6001); check(pegasus.Hidden && pegasus.Immune, "Pegasus vanish installs the source untargetable protection"); peg.Cast(1, 1, new(444, 612), 1, 6501); check(pegasus.Hidden, "Pegasus cannot reappear before the one-second recast gate"); peg.Cast(1, 1, new(444, 612), 1, 7001); check(!pegasus.Hidden && !pegasus.Immune && pegasus.Cooldowns[1] == 15001, "Pegasus reappearance clears protection and starts its normal cooldown");

        var phoenix = Pair(10000059, x: 924); var bird = phoenix.Actor(1)!; phoenix.Actor(2)!.Damage(bird, 1000, 1000, school: "true"); phoenix.Cast(1, 2, new(444, 612), 1, 1001); phoenix.Advance(3501);
        check(bird.Hp == bird.MaxHp && bird.Shields.Count == 0 && !bird.Kit.CastLocked && bird.Cooldowns[1] == 3501 && bird.Cooldowns[10] == 3501, "Phoenix egg's fifth tick completes before shield expiry, fully heals and resets E/R");
        var brokenEgg = Pair(10000059, x: 924); var eggBird = brokenEgg.Actor(1)!; brokenEgg.Cast(1, 2, new(444, 612), 1, 1001); var shield = eggBird.Shields.Single().Remaining; brokenEgg.Actor(2)!.Damage(eggBird, shield, 1002, school: "true");
        var eggHp = eggBird.Hp; bool failedEgg = eggBird.HasBuff(334321, 1002); brokenEgg.Advance(3501); check(eggBird.Hp == eggHp && !eggBird.Kit.CastLocked && failedEgg, "Phoenix broken egg cancels completion instead of healing after its shield was destroyed");
        var dashBird = Pair(10000059); dashBird.Cast(1, 1, new(588, 612), 2, 1001); dashBird.Advance(1801); check(dashBird.Actor(1)!.Kit.Status(1, 1801).Skill == 334023, "Phoenix first dash contact grants exactly the source E recast window");

        var diao = Pair(10000074); var dancer = diao.Actor(1)!; for (int i = 0; i < 5; i++) { dancer.Cooldowns[10] = 0; diao.Cast(1, 10, new(588, 612), 2, 1001 + i * 1500); diao.Advance(2301 + i * 1500); diao.Actor(2)!.Position = new(588, 612); diao.Actor(2)!.Motion = null; }
        check(diao.Drain().Count(f => f.Fact is BuffAddedFact { Template: 348122, Owner: 2 }) == 1 && !Enumerable.Range(348111, 4).Any(t => diao.Actor(2)!.HasBuff(t, 8301)), "Diao Chan fifth mark consumes all four stages and applies a nonrecursive detonation");
        var charm = Pair(10000074, x: 732); charm.Cast(1, 10, new(732, 612), 2, 1001); charm.Advance(1801); var charmed = charm.Actor(2)!; check(charmed.HasBuff(348402, 1801) && charmed.PositionAt(1801).X < 732, "Diao Chan charm moves its actual victim toward the caster rather than only adding a buff icon");
        var fans = Pair(10000074); fans.Drain(); fans.Cast(1, 2, new(588, 612), 2, 1001); fans.Advance(7001); var fanFacts = fans.Drain();
        check(fanFacts.Count(f => f.Fact is ProjectileFact { Template: 348301 }) == 3 && fanFacts.Count(f => f.Fact is ProjectileFact { Template: 348311 }) == 3, "Diao Chan fan launches three outward and three real returning projectiles");

        var thuy = Pair(10000079, x: 924); var water = thuy.Actor(1)!; thuy.Actor(2)!.Damage(water, 1000000, 1000, school: "true"); check(water.Hp == 1 && water.Generation == 0 && water.Kit.WalkingLocked, "Thuy Tinh lethal passive preserves its life at one HP and enters protected ice"); thuy.Advance(3000);
        check(water.Hp > 1 && !water.Kit.WalkingLocked && water.HasBuff(353131, 3000), "Thuy Tinh four ice heals finish and release movement without a respawn");
        var wallWorld = Pair(10000079, x: 924); wallWorld.Cast(1, 1, new(684, 612), 0, 1001);
        check(wallWorld.WaterRectangles(1001).Count > 0 && wallWorld.ClipMotion(new(444, 612), new(924, 612)).X <= 612, "Thuy Tinh native wall blocks forced movement using its actual rectangle footprint");
        wallWorld.Drain(); wallWorld.Cast(2, 0, new(444, 612), 1, 1002); wallWorld.Advance(2002);
        check(wallWorld.Actor(1)!.Hp == wallWorld.Actor(1)!.MaxHp && wallWorld.Drain().Any(f => f.Fact is ProjectileEndFact { Blown: false }), "Thuy Tinh water wall stops an incoming projectile before it can damage the tank behind it");
        wallWorld.Cast(1, 1, new(444, 612), 1, 2003); check(wallWorld.WaterRectangles(2003).Count == 0 && wallWorld.ClipMotion(new(444, 612), new(924, 612)).X == 924, "Thuy Tinh cancel removes every obstacle and immediately restores the original route");
        var marks = Pair(10000079); var mage = marks.Actor(1)!; var frozen = marks.Actor(2)!; mage.Buff(353204, 1000, frozen); marks.Cast(1, 10, frozen.PositionAt(1001), 2, 1001);
        check(frozen.HasBuff(353601, 1001) && mage.Cooldowns[10] == 1001, "Thuy Tinh fifth mark freezes and grants one R refund tied to that freeze version");
        marks.Cast(1, 10, frozen.PositionAt(1002), 2, 1002); check(mage.Cooldowns[10] == 7002, "Thuy Tinh cannot reuse the same freeze version for repeated R cooldown resets");

        var transform = Pair(10000049); var mech = transform.Actor(1)!; transform.Cast(1, 1, new(588, 612), 2, 1001); transform.Advance(1601); check(transform.Actor(2)!.HasBuff(324203, 1601), "Transformer E leaves its owned reaction mark after the real projectile splash");
        transform.Cast(1, 10, new(588, 612), 2, 1602); transform.Advance(2202); check(transform.Actor(2)!.HasBuff(324413, 2202) && !transform.Actor(2)!.HasBuff(324203, 2202) && mech.Cooldowns[1] < 9001, "Transformer opposite skill consumes the owned mark, applies reaction damage and refunds cooldown");
        var cancelled = Pair(10000049); cancelled.Cast(1, 2, new(588, 612), 2, 1001); cancelled.Actor(1)!.Kit.Interrupt(1051); cancelled.Advance(2201);
        check(cancelled.Objects.Count == 0 && cancelled.Actor(2)!.Hp == cancelled.Actor(2)!.MaxHp && !cancelled.Actor(1)!.Kit.CastLocked, "Transformer interrupted beam preparation creates no impact object or delayed damage");
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
