using System.Collections.Concurrent;
using BangBang.Application;
using BangBang.Domain;

namespace BangBang.Server;

public sealed class MatchWorker(RoomRegistry registry, ILogger<MatchWorker> logger) : BackgroundService
{
    private readonly Dictionary<MatchSession, (Task Task, CancellationTokenSource Stop)> _workers = [];
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var active = registry.ActiveMatches().ToHashSet();
                foreach (var pair in _workers.Where(p => !active.Contains(p.Key)).ToArray())
                { await pair.Value.Stop.CancelAsync(); await pair.Value.Task; pair.Value.Stop.Dispose(); _workers.Remove(pair.Key); }
                foreach (var match in active.Where(m => !_workers.ContainsKey(m)))
                {
                    var stop = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                    _workers[match] = (RunMatch(match, stop.Token), stop);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally
        {
            foreach (var worker in _workers.Values) await worker.Stop.CancelAsync();
            await Task.WhenAll(_workers.Values.Select(w => w.Task));
            foreach (var worker in _workers.Values) worker.Stop.Dispose();
        }
    }
    private async Task RunMatch(MatchSession match, CancellationToken ct)
    {
        try
        {
            // Timer coalesces missed ticks: no unbounded catch-up burst.
            // If CPU cannot keep 50Hz, game time slows; expose this in metrics later.
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(TrainingMatch.StepMs));
            while (await timer.WaitForNextTickAsync(ct))
            {
                match.Step();
                if (match.Latest.Phase == "finished") return;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex) { logger.LogError(ex, "A training room stopped; other rooms continue."); }
    }
}
