using BangBang.Domain;

static class BotReactionChecks
{
    // Record chỉ chứa giá trị, không giữ actor hoặc collection thay đổi.
    private sealed record Sample(int TargetId, MapPoint Position);

    public static void Run(Action<bool, string> check)
    {
        int draws = 0;
        int observations = 0;

        var order = new List<string>();
        var decisions = new List<Sample>();

        var live = new Sample(99, new(108, 348));

        var reaction = new SourcePvpBotLegacyReaction<Sample>(
            () => new(0, new(0, 0)));

        int MinimumDelay(int min, int max)
        {
            if (min != 180 || max != 350)
                throw new Exception("Unexpected legacy delay bounds.");

            draws++;
            return min;
        }

        void Decide(Sample sample)
        {
            order.Add("decide");
            decisions.Add(sample);
        }

        Sample Observe()
        {
            order.Add("observe");
            observations++;
            return live;
        }

        check(
            !reaction.Tick(
                0, 1000, true, MinimumDelay, Decide, Observe) &&
            reaction.NextNoticeAt == 1180 &&
            draws == 1 &&
            observations == 0 &&
            decisions.Count == 0,
            "bot reaction: first tick schedules delay without observation");

        check(
            !reaction.Tick(
                0, 1179, true, MinimumDelay, Decide, Observe) &&
            draws == 1 &&
            observations == 0,
            "bot reaction: no early decision or extra RNG draw");

        check(
            reaction.Tick(
                0, 1180, true, MinimumDelay, Decide, Observe) &&
            decisions.Count == 1 &&
            decisions[0].TargetId == 0 &&
            observations == 1 &&
            reaction.NextNoticeAt == 1360,
            "bot reaction: first reaction acts on empty prior observation");

        check(
            order.SequenceEqual(new[] { "decide", "observe" }),
            "bot reaction: decision precedes fresh observation");

        check(
            !reaction.Tick(
                0, 1180, true, MinimumDelay, Decide, Observe) &&
            decisions.Count == 1 &&
            observations == 1,
            "bot reaction: duplicate tick cannot react twice");

        // Thế giới thay đổi sau lần quan sát.
        // Đổi record không làm bản chụp cũ đổi theo.
        live = live with { Position = new(300, 348) };

        reaction.Tick(
            0, 1360, true, MinimumDelay, Decide, Observe);

        check(
            decisions.Count == 2 &&
            decisions[1].TargetId == 99 &&
            decisions[1].Position == new MapPoint(108, 348),
            "bot reaction: uses previous position instead of current position");

        int drawsBeforeRespawn = draws;
        int decisionsBeforeRespawn = decisions.Count;
        int observationsBeforeRespawn = observations;

        check(
            !reaction.Tick(
                1, 1361, true, MinimumDelay, Decide, Observe) &&
            reaction.NextNoticeAt == 1611 &&
            draws == drawsBeforeRespawn &&
            decisions.Count == decisionsBeforeRespawn &&
            observations == observationsBeforeRespawn,
            "bot reaction: new generation waits 250ms without RNG or sensing");

        check(
            !reaction.Tick(
                1, 1610, true, MinimumDelay, Decide, Observe),
            "bot reaction: respawn delay cannot be bypassed");

        reaction.Tick(
            1, 1611, true, MinimumDelay, Decide, Observe);

        check(
            decisions[^1].TargetId == 0,
            "bot reaction: respawn discards previous-life observation");

        int deadDraws = draws;
        int deadDecisions = decisions.Count;
        int deadObservations = observations;

        check(
            !reaction.Tick(
                1, 1900, false, MinimumDelay, Decide, Observe) &&
            draws == deadDraws &&
            decisions.Count == deadDecisions &&
            observations == deadObservations,
            "bot reaction: dead actor does not decide, sense or consume RNG");

        reaction.Reset();

        check(
            reaction.NextNoticeAt is null,
            "bot reaction: reset removes old deadline");

        // Reset cho trận mới cho phép đồng hồ trận bắt đầu lại.
        reaction.Tick(
            0, 10, true, MinimumDelay, Decide, Observe);

        check(
            reaction.NextNoticeAt == 190 &&
            draws == deadDraws + 1,
            "bot reaction: next match starts with fresh initialization");

        check(
            Rejects<ArgumentException>(() =>
                reaction.Tick(
                    0, 9, true, MinimumDelay, Decide, Observe)),
            "bot reaction: reject backwards time without reset");

        var maximum = new SourcePvpBotLegacyReaction<Sample>(
            () => new(0, new(0, 0)));

        maximum.Tick(
            0, 1000, true,
            (_, _) => 350,
            _ => { },
            () => live);

        check(
            maximum.NextNoticeAt == 1350,
            "bot reaction: inclusive maximum legacy delay is accepted");

        var badRandom = new SourcePvpBotLegacyReaction<Sample>(
            () => new(0, new(0, 0)));

        check(
            Rejects<InvalidOperationException>(() =>
                badRandom.Tick(
                    0, 1000, true,
                    (_, _) => 179,
                    _ => { },
                    () => live)),
            "bot reaction: reject RNG outside source delay bounds");

        var nested = new SourcePvpBotLegacyReaction<Sample>(
            () => new(0, new(0, 0)));

        nested.Tick(
            0, 1000, true,
            (_, _) => 180,
            _ => { },
            () => live);

        check(
            Rejects<InvalidOperationException>(() =>
                nested.Tick(
                    0, 1180, true,
                    (_, _) => 180,
                    _ =>
                    {
                        nested.Tick(
                            0, 1180, true,
                            (_, _) => 180,
                            _ => { },
                            () => live);
                    },
                    () => live)),
            "bot reaction: reject reentrant decision processing");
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