using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class ControlChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var data = new SourceCombatData(new SourceTables(Path.Combine(root, "content", "templates"))); var rules = new SourceControlRules(data);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests", "fixtures", "python-control-golden.json"))); int count = 0;
        foreach (var v in doc.RootElement.GetProperty("vectors").EnumerateArray())
        {
            var x = v.GetProperty("input"); var e = v.GetProperty("expected"); bool B(string key) => x.GetProperty(key).GetBoolean(); int N(string key) => x.GetProperty(key).GetInt32();
            SourceDecimal D(string key) => SourceDecimal.Parse(x.GetProperty(key).GetString()!);
            IReadOnlySet<int> Set(string key) => x.GetProperty(key).EnumerateArray().Select(a => a.GetInt32()).ToHashSet();
            var ledger = new SourceBuffLedger();
            foreach (var b in x.GetProperty("buffs").EnumerateArray())
            {
                int id = b.GetProperty("template").GetInt32(); int stacks = b.GetProperty("stacks").GetInt32();
                ledger.Attach(id, b.GetProperty("caster").GetInt32(), b.GetProperty("started").GetInt64(), b.GetProperty("end").GetInt32() - b.GetProperty("started").GetInt32(), stacks, b.GetProperty("instance").GetInt32(), stacks);
            }
            var state = new SourceControlState
            {
                ActorId = N("actorId"), TankId = N("tankId"), Buffs = ledger, Alive = B("alive"), Stasis = B("stasis"), DraculaRitual = B("draculaRitual"), CaoCaoHostage = B("caoCaoHostage"),
                WorldBossBeam = B("worldBossBeam"), MapId = B("worldBossBeam") ? 40002 : 19, DoraTravel = B("doraTravel"), ForcedBasicActor = N("forcedBasicActor"), ForcedUntil = x.GetProperty("forcedUntil").GetInt64(),
                BaseSpeed = N("baseSpeed"), BaseFireInterval = N("baseFireInterval"), CrystalSpeedBonus = D("crystalSpeedBonus"), CrystalAttackSpeedBonus = D("crystalAttackSpeedBonus"),
                GuildSpeedFactor = D("guildSpeedFactor"), GuildAttackSpeedFactor = D("guildAttackSpeedFactor"), PveNpc = B("pveNpc"), LocalDookuSlowCasters = Set("localDookuSlowCasters"), NuclearPveCasters = Set("nuclearPveCasters")
            };
            bool Match(string field, IEnumerable<bool> actual) => actual.SequenceEqual(e.GetProperty(field).EnumerateArray().Select(a => a.GetBoolean()));
            if (rules.Speed(state, 3000) != e.GetProperty("speed").GetInt32() || rules.FireInterval(state, 3000) != e.GetProperty("interval").GetInt32() ||
                !Match("blocked", new[] { "move", "attack" }.Select(a => rules.Blocked(state, a, 3000))) ||
                !Match("sealed", new[] { 0, 1, 2, 10, 4 }.Select(slot => rules.Sealed(state, slot, 3000))) ||
                !Match("immune", new[] { false, true }.Select(slow => rules.CcImmune(state, 3000, slow))))
                throw new Exception($"Control vector{count} differs, speed {rules.Speed(state, 3000)}/{e.GetProperty("speed")}, interval {rules.FireInterval(state, 3000)}/{e.GetProperty("interval")}");
            count++;
        }
        check(count == 1200, "1200 Python control vectors: strongest slow, source-specific flat slows, time growth, attack speed, silence masks and forced charm exception");
        var timeline = new SourceTimeline<string>(); timeline.Schedule(30, "later"); timeline.Schedule(20, "first"); timeline.Schedule(20, "second");
        var events = new List<string>(); while (timeline.TryDequeue(30, out var value, out _)) events.Add(value);
        check(events.SequenceEqual(["first", "second", "later"]), "source timeline processes equal-time events in insertion order");
        timeline.Schedule(40, "obsolete flight"); timeline.Schedule(40, "other flight"); timeline.RemoveWhere(v => v == "obsolete flight");
        check(timeline.TryDequeue(40, out var keep, out _) && keep == "other flight", "water interruption removes only its own scheduled projectile");
        check(timeline.NewId(2) == (2u << 26) + 1 && timeline.NewId(6) == (6u << 26) + 2, "source object IDs share monotonic serial across kinds");
        var motion = SourceMotion.Create(new(100, 100), new(124, 124), 175, 1000);
        check(motion.PositionAt(1000) == new MapPoint(100, 100) && motion.PositionAt(motion.End + 100) == new MapPoint(124, 124), "source motion clamps interpolation without overwriting dash origin");
        var buffs = new SourceBuffLedger(); var old = buffs.Attach(351112, 1, 0, 3000, 1, (6 << 26) + 1);
        var newer = buffs.Attach(351112, 2, 1000, 3000, 1, (6 << 26) + 2);
        check(buffs.Remove(351112, true, old.Current.Instance) is null && buffs.Get(351112, 3500)?.Caster == 2,
            "obsolete unbuff event cannot erase a new caster's refreshed mark");
        int version = buffs.Version(351112); buffs.Remove(351112); check(buffs.Version(351112) == version + 1, "explicit cleanse invalidates pending mark callbacks");
        var permanent = buffs.Attach(351101, 1, 0, -1, 1, (6 << 26) + 3);
        check(permanent.Current.End == long.MaxValue && buffs.Get(351101, long.MaxValue - 1) is not null, "permanent buff duration stays independent of sprite loop length");
    }
}
