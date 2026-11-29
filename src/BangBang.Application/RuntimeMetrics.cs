using System.Diagnostics;

namespace BangBang.Application;

public sealed record NativeRoomsMetricsSnapshot(
    int ConnectedHumans,
    int ReservedHumanSlots,
    int WaitingRooms,
    int SelectingRooms,
    int ActiveMatches,
    int PostMatchRooms,
    int ActiveBots,
    long TotalPendingQueueBytes,
    int TotalRooms = 0,
    int ReservedActiveMatches = 0,
    int PreviewBots = 0,
    int PvpRooms = 0,
    int BotRooms = 0);

public sealed record LatencyPercentiles(double AvgMs, double P50Ms, double P95Ms, double P99Ms, double MaxMs, int Samples);

/// <summary>
/// Fixed-memory rolling metrics for the 50 Hz battle worker, per-match tick time,
/// lock wait vs. lock hold vs. DB time, CPU/allocation rate, and socket counters.
/// Zero per-account or per-operation labels so memory stays strictly bounded.
/// </summary>
public sealed class RuntimeMetrics
{
    private const int WindowSize = 1024;
    private readonly object _windowLock = new();
    private readonly DateTimeOffset _startedAtUtc = DateTimeOffset.UtcNow;

    private readonly double[] _tickTotalMs = new double[WindowSize];
    private readonly double[] _tickSimMs = new double[WindowSize];
    private readonly double[] _tickPresentMs = new double[WindowSize];
    private readonly double[] _tickLateMs = new double[WindowSize];
    private readonly double[] _perMatchMs = new double[WindowSize];
    private int _tickIndex, _tickCount;
    private int _matchIndex, _matchCount;

    private readonly double[] _outsideWaitMs = new double[WindowSize];
    private readonly double[] _outsideHoldMs = new double[WindowSize];
    private readonly double[] _outsideDbMs = new double[WindowSize];
    private int _outsideIndex, _outsideCount;

    private readonly double[] _unlockedDbMs = new double[WindowSize];
    private int _unlockedDbIndex, _unlockedDbCount;

    private long _totalTicks;
    private long _ticksOverBudget20Ms;
    private long _outsideLockedCalls;
    private long _outsideHoldOver5Ms;
    private long _outsideUnlockedDbCalls;
    private long _socketConnects;
    private long _socketDisconnects;
    private long _socketSendTimeouts;
    private long _socketRateExceeded;
    private long _rejectedTotalRooms;
    private long _rejectedActiveMatches;
    private long _rejectedHumans;
    private long _rejectedBots;
    private long _rejectedRoomCapacity;
    private long _rejectedFormation;

    private long _lastAllocBytes = GC.GetTotalAllocatedBytes(false);
    private double _lastCpuMs = Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;
    private long _lastSampleStamp = Stopwatch.GetTimestamp();

    public void RecordTick(double totalMs, double simMs, double presentMs, double lateMs)
    {
        Interlocked.Increment(ref _totalTicks);
        if (totalMs > 20.0) Interlocked.Increment(ref _ticksOverBudget20Ms);
        lock (_windowLock)
        {
            _tickTotalMs[_tickIndex] = totalMs;
            _tickSimMs[_tickIndex] = simMs;
            _tickPresentMs[_tickIndex] = presentMs;
            _tickLateMs[_tickIndex] = Math.Max(0, lateMs);
            _tickIndex = (_tickIndex + 1) % WindowSize;
            if (_tickCount < WindowSize) _tickCount++;
        }
    }

    public void RecordMatchTick(double matchMs)
    {
        lock (_windowLock)
        {
            _perMatchMs[_matchIndex] = matchMs;
            _matchIndex = (_matchIndex + 1) % WindowSize;
            if (_matchCount < WindowSize) _matchCount++;
        }
    }

    public void RecordOutsideLocked(double waitMs, double holdMs, double dbMs)
    {
        Interlocked.Increment(ref _outsideLockedCalls);
        if (holdMs > 5.0) Interlocked.Increment(ref _outsideHoldOver5Ms);
        lock (_windowLock)
        {
            _outsideWaitMs[_outsideIndex] = waitMs;
            _outsideHoldMs[_outsideIndex] = holdMs;
            _outsideDbMs[_outsideIndex] = dbMs;
            _outsideIndex = (_outsideIndex + 1) % WindowSize;
            if (_outsideCount < WindowSize) _outsideCount++;
        }
    }

    public void RecordOutsideUnlockedDb(double dbMs)
    {
        Interlocked.Increment(ref _outsideUnlockedDbCalls);
        lock (_windowLock)
        {
            _unlockedDbMs[_unlockedDbIndex] = dbMs;
            _unlockedDbIndex = (_unlockedDbIndex + 1) % WindowSize;
            if (_unlockedDbCount < WindowSize) _unlockedDbCount++;
        }
    }

    public void OnSocketConnect() => Interlocked.Increment(ref _socketConnects);
    public void OnSocketDisconnect() => Interlocked.Increment(ref _socketDisconnects);
    public void OnSocketSendTimeout() => Interlocked.Increment(ref _socketSendTimeouts);
    public void OnSocketRateExceeded() => Interlocked.Increment(ref _socketRateExceeded);
    public void OnRejectedTotalRooms() => Interlocked.Increment(ref _rejectedTotalRooms);
    public void OnRejectedActiveMatches() => Interlocked.Increment(ref _rejectedActiveMatches);
    public void OnRejectedHumans() => Interlocked.Increment(ref _rejectedHumans);
    public void OnRejectedBots() => Interlocked.Increment(ref _rejectedBots);
    public void OnRejectedRoomCapacity() => Interlocked.Increment(ref _rejectedRoomCapacity);
    public void OnRejectedFormation() => Interlocked.Increment(ref _rejectedFormation);

    public object Snapshot(NativeRoomsMetricsSnapshot rooms, MaintenanceSnapshot maintenance, BetaRuntimeOptions? limits = null)
    {
        LatencyPercentiles total, sim, present, late, perMatch, wait, hold, lockedDb, unlockedDb;
        double allocKbPerSec, cpuPercent;
        lock (_windowLock)
        {
            total = Compute(_tickTotalMs, _tickCount);
            sim = Compute(_tickSimMs, _tickCount);
            present = Compute(_tickPresentMs, _tickCount);
            late = Compute(_tickLateMs, _tickCount);
            perMatch = Compute(_perMatchMs, _matchCount);
            wait = Compute(_outsideWaitMs, _outsideCount);
            hold = Compute(_outsideHoldMs, _outsideCount);
            lockedDb = Compute(_outsideDbMs, _outsideCount);
            unlockedDb = Compute(_unlockedDbMs, _unlockedDbCount);

            long nowStamp = Stopwatch.GetTimestamp();
            double elapsedSec = Math.Max(0.001, Stopwatch.GetElapsedTime(_lastSampleStamp, nowStamp).TotalSeconds);
            long allocNow = GC.GetTotalAllocatedBytes(false);
            double cpuNowMs = Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;
            allocKbPerSec = Math.Round((allocNow - _lastAllocBytes) / 1024.0 / elapsedSec, 1);
            cpuPercent = Math.Round((cpuNowMs - _lastCpuMs) / (elapsedSec * 1000.0 * Environment.ProcessorCount) * 100.0, 2);
            _lastSampleStamp = nowStamp;
            _lastAllocBytes = allocNow;
            _lastCpuMs = cpuNowMs;
        }

        using var proc = Process.GetCurrentProcess();
        return new
        {
            uptimeSeconds = Math.Round((DateTimeOffset.UtcNow - _startedAtUtc).TotalSeconds, 1),
            maintenance,
            rooms,
            limits = limits is null ? null : new
            {
                limits.MaxTotalRooms,
                limits.MaxActiveMatches,
                limits.MaxWaitingRooms,
                limits.MaxConnectedPlayers,
                limits.MaxHumansPerPvpRoom,
                limits.MaxHumansPerBotRoom,
                limits.MaxActiveBots,
                limits.PostMatchRetentionSeconds
            },
            rejections = new
            {
                totalRooms = Interlocked.Read(ref _rejectedTotalRooms),
                activeMatches = Interlocked.Read(ref _rejectedActiveMatches),
                humans = Interlocked.Read(ref _rejectedHumans),
                bots = Interlocked.Read(ref _rejectedBots),
                roomCapacity = Interlocked.Read(ref _rejectedRoomCapacity),
                formation = Interlocked.Read(ref _rejectedFormation)
            },
            ticks = new
            {
                totalTicks = Interlocked.Read(ref _totalTicks),
                over20MsCount = Interlocked.Read(ref _ticksOverBudget20Ms),
                totalMs = total,
                simulationMs = sim,
                presentationMs = present,
                perMatchMs = perMatch,
                latenessMs = late
            },
            guardLockOutside = new
            {
                lockedCalls = Interlocked.Read(ref _outsideLockedCalls),
                holdOver5MsCount = Interlocked.Read(ref _outsideHoldOver5Ms),
                lockWaitMs = wait,
                lockHoldMs = hold,
                dbInsideLockMs = lockedDb,
                unlockedDbCalls = Interlocked.Read(ref _outsideUnlockedDbCalls),
                dbOutsideLockMs = unlockedDb
            },
            sockets = new
            {
                connects = Interlocked.Read(ref _socketConnects),
                disconnects = Interlocked.Read(ref _socketDisconnects),
                sendTimeouts = Interlocked.Read(ref _socketSendTimeouts),
                rateExceeded = Interlocked.Read(ref _socketRateExceeded)
            },
            process = new
            {
                cpuCores = Environment.ProcessorCount,
                cpuPercent,
                allocKbPerSec,
                workingSetMb = Math.Round(proc.WorkingSet64 / (1024.0 * 1024.0), 2),
                gcHeapMb = Math.Round(GC.GetTotalMemory(false) / (1024.0 * 1024.0), 2),
                gen0 = GC.CollectionCount(0),
                gen1 = GC.CollectionCount(1),
                gen2 = GC.CollectionCount(2)
            }
        };
    }

    private static LatencyPercentiles Compute(double[] buffer, int count)
    {
        if (count == 0) return new(0, 0, 0, 0, 0, 0);
        var copy = new double[count];
        Array.Copy(buffer, copy, count);
        Array.Sort(copy);
        double sum = 0;
        for (int i = 0; i < count; i++) sum += copy[i];
        static double Pct(double[] sorted, double p) => sorted[Math.Clamp((int)Math.Ceiling(sorted.Length * p) - 1, 0, sorted.Length - 1)];
        return new(
            Math.Round(sum / count, 3),
            Math.Round(Pct(copy, 0.50), 3),
            Math.Round(Pct(copy, 0.95), 3),
            Math.Round(Pct(copy, 0.99), 3),
            Math.Round(copy[^1], 3),
            count);
    }
}
