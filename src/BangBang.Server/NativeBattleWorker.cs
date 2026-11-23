using BangBang.Application;

namespace BangBang.Server;

public sealed class NativeBattleWorker(NativeRooms rooms, ILogger<NativeBattleWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(20));
        while (await tick.WaitForNextTickAsync(stoppingToken))
        {
            try { rooms.Tick(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), error => log.LogError(error, "A native test match was stopped safely.")); }
            catch (Exception error) when (error is not OutOfMemoryException)
            { log.LogError(error, "Native battle worker failed; process remains available."); }
        }
    }
}
