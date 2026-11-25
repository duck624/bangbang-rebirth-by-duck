using System.Security.Cryptography;
using System.Text.Json;
using BangBang.Domain;

static class BotTargetingChecks
{
    private static SourcePvpBotTargetObservation Target(
        int id,
        double x,
        double hp = .5,
        bool objective = false,
        bool barrier = false,
        int generation = 0) =>
        new(
            id,
            generation,
            new(x, 0),
            new(0, 0),
            hp,
            100,
            9000,
            false,
            objective || barrier,
            !objective && !barrier,
            false,
            false,
            false,
            barrier,
            barrier ? new MapRectangle(x - 12, -12, x + 12, 12) : null);

    public static void Run(string root, Action<bool, string> check)
    {
        var origin = new MapPoint(0, 0);

        check(
            SourcePvpBotTargeting.SelectRobo(
                origin, Array.Empty<SourcePvpBotTargetObservation>())
                .Target is null,
            "bot targeting: empty observations have no target");

        check(
            SourcePvpBotTargeting.SelectRobo(
                origin, new[] { Target(2, 960) }).Target is null,
            "bot targeting: decision range excludes exact 960 boundary");

        check(
            SourcePvpBotTargeting.SelectRobo(
                origin, new[] { Target(2, 959) }).Target?.Id == 2,
            "bot targeting: target inside decision range is eligible");

        check(
            SourcePvpBotTargeting.SelectRobo(
                origin,
                new[] { Target(2, 200, 1), Target(3, 300, .1) })
                .Target?.Id == 3,
            "bot targeting: source HP weighting can favor a farther target");

        check(
            SourcePvpBotTargeting.SelectRobo(
                origin,
                new[] { Target(2, 200), Target(3, 250) },
                allyFocusTargets: new[] { 3, 3 })
                .Target?.Id == 3,
            "bot targeting: counts every allied focus entry");

        check(
            SourcePvpBotTargeting.SelectRobo(
                origin,
                new[] { Target(9, 200), Target(2, 200) })
                .Target?.Id == 9,
            "bot targeting: equal scores preserve observation order");

        check(
            SourcePvpBotTargeting.SelectRobo(
                origin,
                new[]
                {
                    Target(4, 20, .1, objective: true),
                    Target(2, 900, 1)
                }).Target?.Id == 2,
            "bot targeting: combat target takes priority over objective");

        check(
            SourcePvpBotTargeting.SelectRobo(
                origin,
                new[] { Target(4, 100, objective: true) })
                .Target?.Id == 4,
            "bot targeting: ordinary objective remains eligible without combat target");

        var barrier = Target(77, 100, barrier: true, generation: 4);
        var hint = new SourcePvpBotRouteBlockerHint(new(77, 4), origin);

        check(
            SourcePvpBotTargeting.SelectRobo(
                origin, new[] { barrier }).Target is null,
            "bot targeting: visible scenery alone is not a confirmed blocker");

        check(
            SourcePvpBotTargeting.SelectRobo(
                origin, new[] { barrier }, routeBlocker: hint)
                .Target?.Id == 77,
            "bot targeting: matching blocker hint permits scenery selection");

        var stale = SourcePvpBotTargeting.SelectRobo(
            origin,
            new[] { barrier },
            routeBlocker: hint with { Target = new(77, 3) });

        check(
            stale.Target is null && stale.RouteBlocker is null,
            "bot targeting: stale blocker generation is cleared");

        var moved = SourcePvpBotTargeting.SelectRobo(
            new(97, 0), new[] { barrier }, routeBlocker: hint);

        check(
            moved.Target is null && moved.RouteBlocker is null,
            "bot targeting: moving beyond 96 clears blocker hint");

        check(
            SourcePvpBotTargeting.SelectRobo(
                new(96, 0), new[] { barrier }, routeBlocker: hint)
                .Target?.Id == 77,
            "bot targeting: exact 96 boundary retains blocker hint");

        var recovering = SourcePvpBotTargeting.SelectRobo(
            origin,
            new[] { barrier },
            recovering: true,
            routeBlocker: hint);

        check(
            recovering.Target is null && recovering.RouteBlocker is not null,
            "bot targeting: recovery suppresses scenery without inventing hint removal");

        var priority = SourcePvpBotTargeting.SelectRobo(
            origin,
            new[] { barrier, Target(2, 900) },
            routeBlocker: hint);

        check(
            priority.Target?.Id == 2 && priority.RouteBlocker is not null,
            "bot targeting: combat priority does not erase valid blocker hint");

        var missing = SourcePvpBotTargeting.SelectRobo(
            origin, new[] { Target(2, 200) }, routeBlocker: hint);

        check(
            missing.RouteBlocker is null,
            "bot targeting: missing observed blocker clears hint");

        // Dùng bộ golden có sẵn từ Python, không sinh kết quả kỳ vọng bằng C#.
        string manifestPath = Path.Combine(
            root, "docs/BOT-REFERENCE-MANIFEST.json");

        using var manifest = JsonDocument.Parse(
            File.ReadAllText(manifestPath));

        using var fixture = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "tests/fixtures/python-bot-policy-golden.json")));

        string manifestHash = Convert.ToHexStringLower(
            SHA256.HashData(File.ReadAllBytes(manifestPath)));

        check(
            manifestHash == fixture.RootElement
                .GetProperty("sourceManifest")
                .GetProperty("sha256").GetString(),
            "bot aim: golden references the current source manifest bytes");

        string? sourceHash = manifest.RootElement.GetProperty("files")
            .EnumerateArray()
            .Single(row =>
                row.GetProperty("role").GetString() == "python-reference" &&
                row.GetProperty("path").GetString() == "bot_ai.py")
            .GetProperty("sha256").GetString();

        var vectors = fixture.RootElement.GetProperty("vectors")
            .EnumerateArray()
            .Where(row => row.GetProperty("group").GetString() == "legacyAim")
            .ToArray();

        check(
            vectors.Length == 24 &&
            vectors.All(row =>
                row.GetProperty("source").GetProperty("file").GetString()
                    == "bot_ai.py" &&
                row.GetProperty("source").GetProperty("symbol").GetString()
                    == "_legacy_aim" &&
                row.GetProperty("source").GetProperty("sha256").GetString()
                    == sourceHash),
            "bot aim: all 24 cases identify reviewed Python legacy aim");

        static MapPoint Point(JsonElement value) =>
            new(value[0].GetDouble(), value[1].GetDouble());

        foreach (var vector in vectors)
        {
            string id = vector.GetProperty("id").GetString()!;
            var input = vector.GetProperty("input");
            var observation = input.GetProperty("observation");
            var bounds = input.GetProperty("geometry").GetProperty("bounds");

            var sample = Target(
                observation.GetProperty("id").GetInt32(), 0) with
            {
                Position = Point(observation.GetProperty("pos")),
                Velocity = Point(observation.GetProperty("velocity"))
            };

            var tape = vector.GetProperty("randomTape")
                .EnumerateArray().ToArray();

            int consumed = 0;

            double Consume(string method, double a, double b)
            {
                if (consumed >= tape.Length)
                    throw new Exception(id + ": unexpected RNG call");

                var row = tape[consumed++];
                var arguments = row.GetProperty("args");

                if (row.GetProperty("method").GetString() != method ||
                    Math.Abs(arguments[0].GetDouble() - a) > 1e-9 ||
                    Math.Abs(arguments[1].GetDouble() - b) > 1e-9)
                {
                    throw new Exception(id + ": RNG method/arguments mismatch");
                }

                return row.GetProperty("result").GetDouble();
            }

            var actual = SourcePvpBotLegacyAim.Sample(
                new(
                    bounds[0].GetDouble(), bounds[1].GetDouble(),
                    bounds[2].GetDouble(), bounds[3].GetDouble()),
                Point(input.GetProperty("actor").GetProperty("position")),
                sample,
                (a, b) => Consume("uniform", a, b),
                (a, b) => Consume("gauss", a, b));

            var expected = vector.GetProperty("expected");

            check(
                actual == Point(expected.GetProperty("aim")) &&
                consumed == tape.Length &&
                consumed == expected.GetProperty("randomTapeConsumed").GetInt32(),
                "bot aim: " + id + " matches Python aim and RNG tape");
        }
    }
}