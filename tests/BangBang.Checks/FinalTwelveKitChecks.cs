using BangBang.Domain;
using BangBang.Infrastructure;

static class FinalTwelveKitChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates")); var data = new SourceCombatData(tables); var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);
        SourceActorInfo A(int id, int tank, int camp, int x) => new(id, 30000000 + id, "Batch91 " + id, tank, 6, camp, new(x, 612));
        SourceBattleArena W(params SourceActorInfo[] actors) => new(new(maps.Get(101)), data, actors, 1000, SourceKitRegistry.Create, () => .9);
        SourceBattleArena Pair(int tank) => W(A(1, tank, 1, 444), A(2, 10000032, 2, 588));
        void Cast(SourceBattleArena w, int slot, long now = 1001) => w.Cast(1, slot, w.Actor(2)!.PositionAt(now), 2, now);
        foreach (int tank in new[] { 10000094, 10000097, 10000113, 10000056, 10000084, 10000087, 10000054, 10000057, 10000080, 10000091, 10000115, 10000055 })
        { var w = Pair(tank); w.Drain(); var bank = w.Actor(1)!.Cooldowns.ToArray(); w.Cast(1, 1, new(double.NaN, 612), 2, 1001); check(w.Actor(1)!.Cooldowns.SequenceEqual(bank) && w.Objects.Count == 0, $"Tank{tank}: rejects nonfinite aim before consuming skill state"); }
        var guardian = Pair(10000113); Cast(guardian, 10); var npc = guardian.Actors.Single(a => a.Info.Summon?.Template == 389401); check(npc.MaxHp == guardian.Actor(1)!.MaxHp / 2, "Time Goddess guardian captures half of the caster health pool"); guardian.Advance(14001); check(!npc.Alive, "Time Goddess guardian has finite autonomous decay");
        var reserves = Pair(10000056); check(reserves.Actor(1)!.Kit.Status(10, 1000).Count == 3, "Quan Vu retains three independent R reserves"); reserves.Actor(1)!.Damage(reserves.Actor(2)!, reserves.Actor(2)!.Hp - 1, 1000, "true"); Cast(reserves, 2); check(!reserves.Actor(2)!.Alive && reserves.Actor(1)!.Kit.Status(10, 1001).Count == 3 && reserves.Actor(1)!.Cooldowns[1] == 0, "Quan Vu execute awards its own kill and restores E/R reserves");
        var dog = Pair(10000087); Cast(dog, 1); check(dog.Actor(1)!.Kit.Status(1, 1001).Skill == 361801, "Erlang exposes the live dog recast"); dog.Advance(10001); check(dog.Actor(1)!.Kit.Status(1, 10001).Skill == 361201, "Erlang dog expiry restores the native E button");
        var bat = Pair(10000057); Cast(bat, 1); var batHp = bat.Actor(1)!.Hp; bat.Drain(); bat.Actor(2)!.Kit.Cast(0, bat.Actor(2)!.PositionAt(1002), bat.Actor(1)!.PositionAt(1002), 1, 1002); bat.Advance(1600); check(bat.Actor(1)!.Hp == batHp, "Dracula bat blocks ordinary projectiles before on-hit callbacks"); Cast(bat, 1, 1601); check(bat.Actor(1)!.Kit.Status(1, 1601).Skill == 332201, "Dracula manual bat exit restores the original E");
        var ledger = Pair(10000115); Cast(ledger, 1); var hp = ledger.Actor(1)!.Hp; ledger.Actor(2)!.Damage(ledger.Actor(1)!, 100, 1002, "true"); check(ledger.Actor(1)!.Hp == hp, "Daredevil queues post-shield damage without immediate HP loss"); ledger.Advance(2001); check(ledger.Actor(1)!.Hp == hp - 75, "Daredevil settles 75 percent of deferred true damage exactly once"); ledger.Advance(3001); check(ledger.Actor(1)!.Hp == hp - 75, "Daredevil expired ledger never settles twice");
        var stocks = W(A(1, 10000054, 1, 444), A(2, 10000031, 2, 588), A(3, 10000032, 2, 1100)); stocks.Cast(2, 1, new(900, 612), 3, 1001); stocks.Cast(1, 2, new(588, 612), 2, 1002); stocks.Advance(2200); var captain = stocks.Actor(2)!; check(captain.Stasis, "Noel box puts an enemy charged-skill actor in stasis"); var before = captain.Kit.Status(1, 2200); stocks.Advance(7000); var frozen = captain.Kit.Status(1, 7000); check(frozen.Count == before.Count && frozen.NextCharge - 7000 == before.NextCharge - 2200, "Noel box pauses the actor's reserve count and recharge clock"); stocks.Advance(11000); check(!captain.Stasis, "Noel box releases control and its clock on expiry");
        var copy = Pair(10000055); var ownR = copy.Actor(1)!.Cooldowns[10]; copy.Cast(1, 1, copy.Actor(2)!.PositionAt(1001), 2, 1001); check(copy.Actor(1)!.Mp == 140 && copy.Actor(1)!.Cooldowns.ContainsKey(10) && copy.Actor(1)!.Cooldowns[10] == ownR, "Kakashi copying a two-active donor preserves native R and charges only ten chakra"); copy.Cast(1, 1, new(588, 612), 2, 1002); copy.Advance(2002); check(copy.Actor(1)!.Kit.Status(1, 2002).Skill == 330201, "Kakashi consumed donor chain returns the copy button");
        var locks = Pair(10000055); Cast(locks, 10); locks.Advance(2500); check(!locks.Actor(1)!.Kit.CastLocked, "Kakashi source dash releases input without leaving a stale movement lock");
    }
}
