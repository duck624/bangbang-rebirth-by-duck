using System.Security.Cryptography;
using System.Text.Json;
using BangBang.Domain;

static class BotRoboMovementChecks
{
    private static MapPoint Point(JsonElement value) =>
        new(value[0].GetDouble(), value[1].GetDouble());

    private static bool Near(MapPoint a, MapPoint b) =>
        Math.Abs(a.X - b.X) < 1e-8 &&
        Math.Abs(a.Y - b.Y) < 1e-8;

    private static bool Rejects<T>(Action action) where T : Exception
    {
        try
        {
            action();
            return false;
        }
        catch (T)
        {
            return true;
        }
    }

    private static SourceBattleMap Map(JsonElement geometry)
    {
        var bounds = geometry.GetProperty("bounds");
        var starts = geometry.GetProperty("spawns");
        var returns = geometry.GetProperty("respawns");

        var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
        {
            [1] = new[] { Point(starts[0]) },
            [2] = new[] { Point(starts[1]) }
        };

        var respawns = new Dictionary<int, IReadOnlyList<MapPoint>>
        {
            [1] = new[] { Point(returns[0]) },
            [2] = new[] { Point(returns[1]) }
        };

        return new(new SourceMapDefinition(
            19,
            geometry.GetProperty("width").GetInt32(),
            geometry.GetProperty("height").GetInt32(),
            new(
                bounds[0].GetDouble(),
                bounds[1].GetDouble(),
                bounds[2].GetDouble(),
                bounds[3].GetDouble()),
            Array.Empty<MapRectangle>(),
            Array.Empty<MapRectangle>(),
            Array.Empty<MapRectangle>(),
            spawns,
            respawns));
    }

    private static SourcePvpBotTargetObservation Target(MapPoint position) =>
        new(
            2,
            0,
            position,
            new(0, 0),
            .5,
            1000,
            1000,
            false,
            false,
            true,
            false,
            false,
            false);

    public static void Run(string root, Action<bool, string> check)
    {
        string manifestPath = Path.Combine(
            root, "docs/BOT-REFERENCE-MANIFEST.json");

        byte[] manifestBytes = File.ReadAllBytes(manifestPath);

        using var manifest = JsonDocument.Parse(
            File.ReadAllText(manifestPath));

        using var fixture = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(
                root,
                "tests/fixtures/python-bot-movement-golden.json")));

        var data = fixture.RootElement;

        string actualManifestHash = Convert.ToHexString(
            SHA256.HashData(manifestBytes)).ToLowerInvariant();

        check(
            data.GetProperty("sourceManifestSha256").GetString() ==
            actualManifestHash,
            "bot movement: golden belongs to current reference manifest");

        var hashes = manifest.RootElement.GetProperty("files")
            .EnumerateArray()
            .Where(row =>
                row.GetProperty("role").GetString() == "python-reference")
            .ToDictionary(
                row => row.GetProperty("path").GetString()!,
                row => row.GetProperty("sha256").GetString());

        var sources = data.GetProperty("sources")
            .EnumerateArray()
            .ToArray();

        check(
            sources.Length == 2 &&
            sources.Any(row =>
                row.GetProperty("file").GetString() == "bot_ai.py") &&
            sources.Any(row =>
                row.GetProperty("file").GetString() == "combat_geometry.py") &&
            sources.All(row =>
            {
                string file = row.GetProperty("file").GetString()!;
                string hash = row.GetProperty("sha256").GetString()!;

                if (hash.Length != 64)
                    return false;

                if (hashes.TryGetValue(file, out var expected))
                    return hash == expected;

                return file == "combat_geometry.py";
            }),
            "bot movement: source identities match reviewed references");

        var map = Map(data.GetProperty("geometry"));

        var patrolCases = data.GetProperty("patrol")
            .EnumerateArray()
            .ToArray();

        var evadeCases = data.GetProperty("evade")
            .EnumerateArray()
            .ToArray();

        check(
            patrolCases.Length == 28 && evadeCases.Length == 17,
            "bot movement: all 28 patrol and 17 evade vectors present");

        foreach (var row in patrolCases)
        {
            string name = row.GetProperty("name").GetString()!;

            var result = SourcePvpRoboMovement.Patrol(
                map,
                row.GetProperty("actorId").GetInt32(),
                row.GetProperty("camp").GetInt32(),
                Point(row.GetProperty("position")),
                row.GetProperty("stage").GetInt32());

            check(
                Near(result.Goal, Point(row.GetProperty("expectedGoal"))) &&
                result.NextStage ==
                    row.GetProperty("expectedStage").GetInt32(),
                $"bot movement: Python patrol {name}");
        }

        foreach (var row in evadeCases)
        {
            string name = row.GetProperty("name").GetString()!;
            var position = Point(row.GetProperty("position"));

            var bullets = row.GetProperty("bullets")
                .EnumerateArray()
                .Select((shot, index) =>
                    new SourcePvpBotBulletObservation(
                        (uint)(index + 1),
                        Point(shot.GetProperty("pos")),
                        Point(shot.GetProperty("velocity")),
                        shot.GetProperty("observed_at").GetInt64()))
                .ToArray();

            var allowed = row.GetProperty("walkAllowed")
                .EnumerateArray()
                .Select(value => value.GetBoolean())
                .ToArray();

            var attempted = new List<MapPoint>();
            bool correctStart = true;

            bool CanWalk(MapPoint start, MapPoint destination)
            {
                correctStart &= Near(start, position);

                int index = attempted.Count;
                attempted.Add(destination);

                return index >= allowed.Length || allowed[index];
            }

            var result = SourcePvpRoboMovement.Evade(
                row.GetProperty("actorId").GetInt32(),
                position,
                bullets,
                row.GetProperty("now").GetInt64(),
                CanWalk);

            var expectedGoal = row.GetProperty("expectedGoal");

            bool matchingGoal = expectedGoal.ValueKind == JsonValueKind.Null
                ? result is null
                : result is not null &&
                  Near(result.Goal, Point(expectedGoal));

            check(
                matchingGoal &&
                (result?.ForceRepath ?? false) ==
                    row.GetProperty("expectedForceRepath").GetBoolean(),
                $"bot movement: Python evade {name}");

            var expectedChecks = row.GetProperty("expectedWalkChecks")
                .EnumerateArray()
                .Select(Point)
                .ToArray();

            check(
                correctStart &&
                attempted.Count == expectedChecks.Length &&
                attempted.Zip(expectedChecks)
                    .All(pair => Near(pair.First, pair.Second)),
                $"bot movement: Python evade attempt order {name}");
        }

        var self = new SourcePvpBotSkillSelf(
            1,
            1,
            10000077,
            new(600, 600),
            .8,
            2000,
            336,
            new HashSet<int>());

        // Các ca khoảng cách dưới đây kiểm trực tiếp công thức
        // nhánh combat spacing đã đối chiếu trong bot_ai.py.
        // Không gắn nhãn chúng là golden thực thi Python.
        void Combat(
            string name,
            SourcePvpBotSkillSelf actor,
            MapPoint enemy,
            MapPoint expected,
            bool retreat = false,
            bool blocked = false)
        {
            var result = SourcePvpRoboMovement.CombatGoal(
                map,
                actor,
                Target(enemy),
                retreat,
                blocked);

            check(
                Near(result, expected),
                $"bot movement: combat spacing {name}");
        }

        Combat(
            "approach distant target",
            self, new(1200, 600), new(940, 600));

        Combat(
            "upper boundary keeps lateral movement",
            self, new(910, 600), new(600, 672));

        Combat(
            "above upper boundary approaches",
            self, new(911, 600), new(651, 600));

        Combat(
            "below lower boundary retreats 120",
            self, new(789, 600), new(480, 600));

        Combat(
            "lower boundary keeps lateral movement",
            self, new(790, 600), new(600, 672));

        Combat(
            "even actor uses opposite lateral side",
            self with { Id = 2 },
            new(860, 600), new(600, 528));

        Combat(
            "blocked aim approaches observed target",
            self, new(860, 600), new(860, 600),
            blocked: true);

        Combat(
            "retreat uses respawn instead of initial spawn",
            self, new(860, 600), new(204, 624),
            retreat: true);

        Combat(
            "short-range Ichigo does not use backward branch",
            self with { TankId = 10000064, FireRange = 236 },
            new(650, 600), new(600, 672));

        check(
            Rejects<NotSupportedException>(() =>
                SourcePvpRoboMovement.CombatGoal(
                    map,
                    self,
                    Target(new(860, 600)) with { Barrier = true },
                    false,
                    false)),
            "bot movement: barrier cannot bypass pending firing-position logic");

        check(
            Rejects<ArgumentOutOfRangeException>(() =>
                SourcePvpRoboMovement.Patrol(
                    map, 1, 1, self.Position, 2)),
            "bot movement: invalid patrol stage rejected");

        check(
            Rejects<NotSupportedException>(() =>
                SourcePvpRoboMovement.CombatGoal(
                    map,
                    self with { TankId = 99999999 },
                    Target(new(860, 600)),
                    false,
                    false)),
            "bot movement: unsupported tank cannot use Zoro/Ichigo spacing");
    }
}