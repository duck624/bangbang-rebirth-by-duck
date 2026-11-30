using System.Diagnostics;
using BangBang.Application;

namespace BangBang.Server;

public sealed class NativeBattleWorker(NativeRooms rooms, RuntimeMetrics metrics, MatchStatsService matchStats, ILogger<NativeBattleWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var statsDrain = Task.Run(() => matchStats.DrainQueueAsync(stoppingToken), stoppingToken);
        using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(20));
        long lastTickStamp = Stopwatch.GetTimestamp();
        try
        {
            while (await tick.WaitForNextTickAsync(stoppingToken))
            {
                long startStamp = Stopwatch.GetTimestamp();
                double intervalMs = Stopwatch.GetElapsedTime(lastTickStamp, startStamp).TotalMilliseconds;
                lastTickStamp = startStamp;
                double lateMs = Math.Max(0, intervalMs - 20.0);
                try
                {
                    var (simMs, presentMs) = rooms.TickWithMetrics(
                        DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                        error => log.LogError(error, "A native match was stopped safely."));
                    double totalMs = Stopwatch.GetElapsedTime(startStamp).TotalMilliseconds;
                    metrics.RecordTick(totalMs, simMs, presentMs, lateMs);
                }
                catch (Exception error) when (error is not OutOfMemoryException)
                {
                    double totalMs = Stopwatch.GetElapsedTime(startStamp).TotalMilliseconds;
                    metrics.RecordTick(totalMs, 0, 0, lateMs);
                    log.LogError(error, "Native battle worker failed; process remains available.");
                }
            }
        }
        finally
        {
            try { await statsDrain; } catch (OperationCanceledException) { }
            using var flushTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await matchStats.CompleteAndFlushAsync(flushTimeout.Token); }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                log.LogError(error, "Failed to flush pending match stats during graceful shutdown.");
            }
        }
    }
}
