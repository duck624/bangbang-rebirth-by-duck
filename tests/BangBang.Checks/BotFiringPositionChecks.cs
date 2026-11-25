using BangBang.Domain;

static class BotFiringPositionChecks
{
    private static readonly MapRectangle TargetRectangle =
        new(636, 324, 684, 372);

    private static readonly MapRectangle Divider =
        new(444, 0, 468, 1200);

    private static SourcePvpBotTargetObservation Target() =>
        new(
            100,
            0,
            new(660, 348),
            new(0, 0),
            1,
            1000,
            1000,
            false,
            true,
            false,
            false,
            false,
            false,
            Barrier: true,
            Rectangle: TargetRectangle);

    private static SourceBattleMap Map(
        bool divider = false,
        bool narrow = false)
    {
        MapRectangle[] walls = divider
            ? [TargetRectangle, Divider]
            : [TargetRectangle];

        // Fixture lối hẹp cố ý tách lớp di chuyển và lớp chặn đạn.
        // Chỉ còn một ô di chuyển hợp lệ tại (588,348).
        MapRectangle[] movement = narrow
            ?
            [
                TargetRectangle,
                new(0, 0, 552, 1200),
                new(0, 0, 2400, 312),
                new(0, 384, 2400, 1200),
                new(624, 0, 2400, 1200)
            ]
            : walls;

        var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
        {
            [1] = new[] { new MapPoint(84, 348) },
            [2] = new[] { new MapPoint(2100, 348) }
        };

        return new(new SourceMapDefinition(
            19,
            2400,
            1200,
            new(36, 36, 2364, 1164),
            walls,
            movement,
            movement,
            spawns,
            spawns));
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

    public static void Run(Action<bool, string> check)
    {
        var map = Map();
        var navigation = new SourceNpcNavigation(map);
        var finder = new SourcePvpBotFiringPosition(map, navigation);
        var target = Target();
        var start = new MapPoint(84, 348);

        // Các tọa độ kỳ vọng được đối chiếu bằng firing_position
        // và Navigation lấy từ Python bằng AST.
        check(
            finder.Find(start, target, 336) == new MapPoint(348, 348),
            "bot firing: source approach position at range 336");

        check(
            finder.Find(start, target, 408) == new MapPoint(300, 348),
            "bot firing: source extended range uses separate cache entry");

        check(
            finder.Find(
                start,
                target,
                336,
                new[] { new MapPoint(348, 348) }) ==
                    new MapPoint(372, 228),
            "bot firing: live friend crowding changes preferred cell");

        check(
            finder.Find(start, target, 336) == new MapPoint(348, 348),
            "bot firing: friend positions are not cached as geometry");

        check(
            finder.Find(new(348, 348), target, 336) ==
                new MapPoint(348, 348),
            "bot firing: valid current firing position stays still");

        check(
            finder.Find(
                new(348, 348),
                target,
                336,
                new[] { new MapPoint(348, 348) }) ==
                    new MapPoint(444, 348),
            "bot firing: occupied current position uses source crowding score");

        var blockedMap = Map(divider: true);
        var blockedNavigation = new SourceNpcNavigation(blockedMap);
        var blockedFinder = new SourcePvpBotFiringPosition(
            blockedMap, blockedNavigation);

        check(
            blockedFinder.Find(start, target, 336) is null,
            "bot firing: sealed divider has no reachable firing cell");

        blockedMap.RemoveObjects(new[] { Divider });

        check(
            blockedFinder.Find(start, target, 336) ==
                new MapPoint(348, 348),
            "bot firing: obstacle removal invalidates firing and navigation caches");

        var narrowMap = Map(narrow: true);
        var narrowFinder = new SourcePvpBotFiringPosition(
            narrowMap, new SourceNpcNavigation(narrowMap));

        check(
            narrowFinder.Find(new(588, 348), target, 336) ==
                new MapPoint(588, 348),
            "bot firing: full grid fallback finds narrow reachable cell");

        check(
            finder.Find(new(660, 348), target, 336) is null,
            "bot firing: actor inside solid target has no legal navigation source");

        check(
            Rejects<ArgumentException>(() =>
                finder.Find(
                    start,
                    target with { Barrier = false },
                    336)),
            "bot firing: mobile combat target cannot use barrier positioning");

        check(
            Rejects<ArgumentException>(() =>
                finder.Find(
                    start,
                    target with { Rectangle = null },
                    336)),
            "bot firing: missing barrier rectangle is rejected");

        check(
            Rejects<ArgumentOutOfRangeException>(() =>
                finder.Find(start, target, 0)),
            "bot firing: invalid attack range is rejected");

        check(
            Rejects<ArgumentException>(() =>
                finder.Find(new(double.NaN, 348), target, 336)),
            "bot firing: nonfinite actor position is rejected");

        finder.Reset();

        check(
            finder.Find(start, target, 336) == new MapPoint(348, 348),
            "bot firing: reset rebuilds source-equivalent candidates");
    }
}