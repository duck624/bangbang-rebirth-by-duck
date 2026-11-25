using BangBang.Domain;

static class BotWalkChecks
{
    private static SourceBattleMap Map(
        IReadOnlyList<MapRectangle>? walls = null)
    {
        walls ??= [];

        var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
        {
            [1] = new[] { new MapPoint(84, 348) },
            [2] = new[] { new MapPoint(636, 348) }
        };

        return new(new SourceMapDefinition(
            19,
            720,
            720,
            new(36, 36, 684, 684),
            walls,
            walls,
            Array.Empty<MapRectangle>(),
            spawns,
            spawns));
    }

    private static SourcePvpBotWalker Walker(SourceBattleMap map) =>
        new(map, new SourceNpcNavigation(map));

    private static (
        MapPoint Position,
        bool Reached,
        bool Legal,
        bool Blocked) Follow(
            SourceBattleMap map,
            MapPoint start,
            MapPoint goal)
    {
        var walker = Walker(map);
        var position = start;
        bool legal = true;
        bool blocked = false;

        // Chỉ mô phỏng việc nhận các ý định bước đi.
        // Không mô phỏng tốc độ, animation hoặc scheduler chiến đấu.
        for (int i = 0; i < 220; i++)
        {
            var decision = walker.Next(new(
                0, 1000 + i * 100, position, goal));

            blocked |= decision.BlockedAt.HasValue;

            if (decision.Kind == SourcePvpBotWalkKind.Move)
            {
                legal &= map.WalkEnd(position, decision.Destination) ==
                         decision.Destination;

                double dx = Math.Abs(decision.Destination.X - position.X);
                double dy = Math.Abs(decision.Destination.Y - position.Y);

                legal &= Math.Max(dx, dy) == 24;
                position = decision.Destination;
            }

            if (SourceBattleMap.Distance(position, goal) < 20)
                return (position, true, legal, blocked);
        }

        return (position, false, legal, blocked);
    }

    public static void Run(Action<bool, string> check)
    {
        var open = Map();
        var walker = Walker(open);
        var input = new SourcePvpBotWalkInput(
            0, 1000, new(84, 348), new(636, 348));

        var east = walker.Next(input);

        check(
            east.Kind == SourcePvpBotWalkKind.Move &&
            east.Direction == 3 &&
            east.Destination == new MapPoint(108, 348),
            "bot walk: native east direction and 24-unit step");

        var moving = Walker(open).Next(input with
        {
            MotionActive = true
        });

        check(
            moving.Kind == SourcePvpBotWalkKind.None,
            "bot walk: active motion does not receive another step");

        var locked = Walker(open).Next(input with
        {
            CanMove = false
        });

        check(
            locked.Kind == SourcePvpBotWalkKind.None,
            "bot walk: movement lock prevents new commands");

        var dead = Walker(open).Next(input with
        {
            Alive = false
        });

        check(
            dead.Kind == SourcePvpBotWalkKind.None,
            "bot walk: dead actor receives no movement command");

        var arrived = Walker(open).Next(input with
        {
            Goal = new(90, 348)
        });

        check(
            arrived.Kind == SourcePvpBotWalkKind.Stop,
            "bot walk: goal within source arrival radius requests stop");

        var crowded = Walker(open);
        var crowdStop = crowded.Next(input with
        {
            Allies = new[] { new MapPoint(144, 348) }
        });

        check(
            crowdStop.Kind == SourcePvpBotWalkKind.Stop,
            "bot walk: do not step closer into allied spacing");

        var respawnInput = input with
        {
            Generation = 1,
            Now = 1001
        };

        var afterRespawn = crowded.Next(respawnInput);
        var fresh = Walker(open).Next(respawnInput);

        check(
            afterRespawn == fresh,
            "bot walk: new generation discards old detour and timers");

        var straight = Follow(open, new(84, 348), new(636, 348));

        check(
            straight.Reached && straight.Legal,
            "bot walk: follows an open route using legal steps");

        var obstacleMap = Map(new[]
        {
            new MapRectangle(300, 240, 348, 480)
        });

        var detour = Follow(
            obstacleMap, new(132, 372), new(588, 372));

        check(
            detour.Reached && detour.Legal,
            "bot walk: routes around cover without teleporting");

        var sealedMap = Map(new[]
        {
            new MapRectangle(300, 36, 348, 684)
        });

        var sealedRoute = Follow(
            sealedMap, new(132, 348), new(588, 348));

        check(
            !sealedRoute.Reached &&
            sealedRoute.Legal &&
            sealedRoute.Blocked &&
            sealedRoute.Position.X < 300,
            "bot walk: unreachable destination never crosses sealed cover");

        var clock = Walker(open);
        clock.Next(input);

        check(
            Rejects<ArgumentException>(
                () => clock.Next(input with { Now = 999 })),
            "bot walk: reject backwards clock within one generation");

        check(
            Rejects<ArgumentException>(
                () => Walker(open).Next(input with
                {
                    Goal = new(double.NaN, 348)
                })),
            "bot walk: reject nonfinite goal");

        var threats = new[]
        {
            new MapPoint(300, 348),
            new MapPoint(324, 348),
            new MapPoint(348, 348),
            new MapPoint(372, 348),
            new MapPoint(396, 348)
        };

        var navigation = new SourceNpcNavigation(open);
        var plain = navigation.Path(input.Position, input.Goal);
        var cautious = navigation.Path(
            input.Position, input.Goal, threats: threats);

        double Cost(IReadOnlyList<MapPoint> path)
        {
            double total = 0;

            for (int i = 1; i < path.Count; i++)
            {
                total += SourceBattleMap.Distance(path[i - 1], path[i]);

                foreach (var threat in threats)
                {
                    total += Math.Max(
                        0,
                        1 - SourceBattleMap.Distance(path[i], threat) / 360d
                    ) * 48;
                }
            }

            return total;
        }

        check(
            plain.Count > 0 &&
            cautious.Count > 0 &&
            cautious[^1] == plain[^1] &&
            Cost(cautious) < Cost(plain),
            "bot navigation: danger cost selects a safer route");
    }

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
}