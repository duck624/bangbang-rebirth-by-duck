using System.Text.Json;
using BangBang.Domain;

static class BotSkillPolicyChecks
{
    private static MapPoint Point(JsonElement row) =>
        new(row[0].GetDouble(), row[1].GetDouble());

    private static bool Truth(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.Number => value.GetDouble() != 0,
        JsonValueKind.String => !string.IsNullOrEmpty(value.GetString()),
        JsonValueKind.Array => value.GetArrayLength() > 0,
        JsonValueKind.Object => value.EnumerateObject().Any(),
        _ => false
    };

    private static bool Flag(
        JsonElement row, string key, bool fallback = false) =>
        row.TryGetProperty(key, out var value) ? Truth(value) : fallback;

    private static SourcePvpBotTargetObservation Observation(JsonElement row) =>
        new(
            row.GetProperty("id").GetInt32(),
            row.TryGetProperty("generation", out var generation)
                ? generation.GetInt32() : 0,
            Point(row.GetProperty("pos")),
            row.TryGetProperty("velocity", out var velocity)
                ? Point(velocity) : new(0, 0),
            row.GetProperty("hp").GetDouble(),
            row.TryGetProperty("hp_raw", out var hp)
                ? hp.GetDouble() : row.GetProperty("hp").GetDouble() * 1000,
            row.GetProperty("observed_at").GetInt64(),
            Flag(row, "robo"),
            Flag(row, "objective"),
            Flag(row, "ai11_tank", true),
            Flag(row, "ai05_mark"),
            Flag(row, "ichigo_mark"),
            Flag(row, "airborne"),
            Flag(row, "barrier"));

    private static bool Same(
        IReadOnlyList<SourcePvpBotSkillChoice> actual,
        JsonElement expected)
    {
        var rows = expected.EnumerateArray().ToArray();

        return actual.Count == rows.Length &&
            actual.Zip(rows).All(pair =>
                pair.First.Slot == pair.Second[0].GetInt32() &&
                pair.First.Destination == Point(pair.Second[1]) &&
                pair.First.TargetId == pair.Second[2].GetInt32());
    }

    public static void Run(string root, Action<bool, string> check)
    {
        using var fixture = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "tests/fixtures/python-bot-policy-golden.json")));

        using var manifest = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "docs/BOT-REFERENCE-MANIFEST.json")));

        var hashes = manifest.RootElement.GetProperty("files")
            .EnumerateArray()
            .Where(row => row.GetProperty("role").GetString() == "python-reference")
            .ToDictionary(
                row => row.GetProperty("path").GetString()!,
                row => row.GetProperty("sha256").GetString());

        var vectors = fixture.RootElement.GetProperty("vectors")
            .EnumerateArray()
            .Where(row =>
                row.GetProperty("group").GetString() is "zoro" or "ichigo")
            .ToArray();

        check(
            vectors.Length == 56 &&
            vectors.Count(row => row.GetProperty("group").GetString() == "zoro") == 23 &&
            vectors.Count(row => row.GetProperty("group").GetString() == "ichigo") == 33,
            "bot policy: includes all 23 Zoro and 33 Ichigo vectors");

        check(
            vectors.All(row =>
            {
                var source = row.GetProperty("source");
                string file = source.GetProperty("file").GetString()!;

                return hashes.TryGetValue(file, out var hash) &&
                       source.GetProperty("sha256").GetString() == hash;
            }),
            "bot policy: vectors match reviewed source identities");

        foreach (var vector in vectors)
        {
            string id = vector.GetProperty("id").GetString()!;
            bool zoro = vector.GetProperty("group").GetString() == "zoro";
            long now = vector.GetProperty("clock").GetProperty("nowMs").GetInt64();

            var input = vector.GetProperty("input");
            var actor = input.GetProperty("actor");
            var brain = input.GetProperty("brain");
            var geometry = input.GetProperty("geometry");
            var expected = vector.GetProperty("expected");

            var buffs = actor.GetProperty("buffs").EnumerateArray()
                .Where(row =>
                    (!row.TryGetProperty("start", out var start) ||
                     start.GetInt64() <= now) &&
                    (!row.TryGetProperty("end", out var end) ||
                     end.GetInt64() > now))
                .Select(row => row.GetProperty("id").GetInt32())
                .ToHashSet();

            int skill2 = actor.GetProperty("skills")
                .TryGetProperty("2", out var skill)
                    ? skill.GetInt32()
                    : buffs.Contains(339303) ? 339303 : 339301;

            var self = new SourcePvpBotSkillSelf(
                actor.GetProperty("id").GetInt32(),
                actor.GetProperty("camp").GetInt32(),
                vector.GetProperty("tankId").GetInt32(),
                Point(actor.GetProperty("position")),
                actor.GetProperty("hp").GetDouble() /
                    actor.GetProperty("maxHp").GetDouble(),
                actor.GetProperty("mp").GetInt32(),
                actor.GetProperty("stats").GetProperty("nFireRange").GetInt32(),
                buffs,
                actor.GetProperty("blockedActions").EnumerateArray()
                    .Any(row => row.GetString() == "attack"),
                Flag(actor, "ready"),
                Flag(actor, "vanish"),
                actor.GetProperty("scatterCount").GetInt32(),
                skill2);

            var allies = new List<SourcePvpBotSkillAlly>
            {
                new(self.Id, self.Camp, self.Position)
            };

            foreach (var ally in input.GetProperty("allies").EnumerateArray())
            {
                allies.Add(new(
                    ally.TryGetProperty("id", out var allyId)
                        ? allyId.GetInt32() : 1,
                    ally.TryGetProperty("camp", out var camp)
                        ? camp.GetInt32() : 1,
                    ally.TryGetProperty("position", out var position)
                        ? Point(position) : new(0, 0),
                    Flag(ally, "alive", true),
                    !Flag(ally, "npcTemplate"),
                    Flag(ally, "untargetable")));
            }

            var boundsRow = geometry.GetProperty("bounds");
            var bounds = new MapRectangle(
                boundsRow[0].GetDouble(), boundsRow[1].GetDouble(),
                boundsRow[2].GetDouble(), boundsRow[3].GetDouble());

            MapPoint Blink(MapPoint start, MapPoint requested)
            {
                foreach (var endpoint in geometry
                    .GetProperty("blinkEndpoints").EnumerateArray())
                {
                    if (Point(endpoint.GetProperty("start")) == start &&
                        Point(endpoint.GetProperty("requested")) == requested)
                    {
                        return Point(endpoint.GetProperty("end"));
                    }
                }

                return SourceGeometry.Clamp(requested, bounds);
            }

            var context = new SourcePvpBotSkillContext(
                self,
                bounds,
                allies.GroupBy(ally => ally.Id)
                    .Select(group => group.Last()).ToArray(),
                Blink,
                brain.TryGetProperty("objective", out var objective) &&
                    objective.ValueKind == JsonValueKind.String
                        ? objective.GetString() : null,
                brain.TryGetProperty("goal", out var goal) &&
                    goal.ValueKind == JsonValueKind.Array
                        ? Point(goal) : null);

            var observed = input.GetProperty("observation");
            var target = Observation(observed.GetProperty("target"));
            var seen = observed.GetProperty("seen")
                .EnumerateArray().Select(Observation).ToArray();

            var bullets = brain.GetProperty("bullets").EnumerateArray()
                .Select(row => new SourcePvpBotBulletObservation(
                    0,
                    Point(row.GetProperty("pos")),
                    Point(row.GetProperty("velocity")),
                    row.GetProperty("observed_at").GetInt64()))
                .ToArray();

            var destination = Point(input.GetProperty("dest"));

            var choices = SourcePvpBotSkillPolicy.Choices(
                context, target, seen, bullets, destination,
                input.GetProperty("retreat").GetBoolean(),
                input.GetProperty("blocked").GetBoolean(),
                now);

            bool match =
                SourcePvpBotSkillPolicy.BasicRange(self) ==
                    expected.GetProperty("basicRange").GetInt32() &&
                SourcePvpBotSkillPolicy.DesiredRange(self) ==
                    expected.GetProperty("desiredRange").GetInt32() &&
                Same(choices, expected.GetProperty("choices"));

            if (zoro)
            {
                match &= SourcePvpBotSkillPolicy.Incoming(self, bullets, now) ==
                         expected.GetProperty("incoming").GetBoolean();

                if (input.GetProperty("steer").GetBoolean())
                {
                    match &= SourcePvpBotSkillPolicy.SteerZoro(self, destination) ==
                        Point(expected.GetProperty("steer").GetProperty("brainAim"));
                }
            }
            else
            {
                match &=
                    SourcePvpBotSkillPolicy.RecastSlot2(self) ==
                        expected.GetProperty("recastSlot2").GetBoolean() &&
                    SourcePvpBotSkillPolicy.CleanseSlot2(self) ==
                        expected.GetProperty("cleanseSlot2").GetBoolean() &&
                    SourcePvpBotSkillPolicy.CanRecover(self) ==
                        expected.GetProperty("canRecover").GetBoolean() &&
                    Same(
                        SourcePvpBotSkillPolicy.SupportChoices(context, seen),
                        expected.GetProperty("supportChoices"));
            }

            match &= vector.GetProperty("randomTape").GetArrayLength() == 0 &&
                     expected.GetProperty("randomTapeConsumed").GetInt32() == 0;

            check(match, "bot policy: " + id + " matches Python decisions");
        }

        // Kiểm bổ sung nhánh thoát về đồng đội, ngoài 56 golden hiện có.
        var escapeSelf = new SourcePvpBotSkillSelf(
            1, 1, 10000064, new(0, 0), .2, 100, 300,
            new HashSet<int> { 339308 });

        var escapeBounds = new MapRectangle(0, 0, 1600, 1200);

        var escapeContext = new SourcePvpBotSkillContext(
            escapeSelf,
            escapeBounds,
            new[]
            {
                new SourcePvpBotSkillAlly(1, 1, new(0, 0)),
                new SourcePvpBotSkillAlly(3, 1, new(300, 0))
            },
            (_, requested) => SourceGeometry.Clamp(requested, escapeBounds),
            Goal: new(1000, 0));

        SourcePvpBotTargetObservation[] threat =
        [
            new(
                2, 0, new(100, 0), new(0, 0), 1, 1000, 10000,
                false, false, true, false, false, false)
        ];

        var escape = SourcePvpBotSkillPolicy.SupportChoices(
            escapeContext, threat, recovering: true);

        check(
            escape.Count == 1 &&
            escape[0] == new SourcePvpBotSkillChoice(1, new(300, 0), 3),
            "bot policy: Ichigo escape approaches goal and separates from enemy");

        var unsafeAlly = escapeContext with
        {
            Allies = new[]
            {
                new SourcePvpBotSkillAlly(1, 1, new(0, 0)),
                new SourcePvpBotSkillAlly(
                    3, 1, new(300, 0), Untargetable: true)
            }
        };

        check(
            SourcePvpBotSkillPolicy.SupportChoices(
                unsafeAlly, threat, recovering: true).Count == 0,
            "bot policy: escape rejects untargetable ally");

        check(
            SourcePvpBotSkillPolicy.SupportChoices(
                escapeContext with { Goal = new(0, 0) },
                threat,
                recovering: true).Count == 0,
            "bot policy: escape cannot move away from its goal");
    }
}