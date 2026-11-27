namespace BangBang.Application;

public sealed record MaintenanceSnapshot(
    bool Enabled,
    string Reason,
    string? EnabledAtUtc,
    string? DeadlineUtc,
    bool DrainTimedOut);

/// <summary>
/// Thread-safe server maintenance switch with an explicit drain deadline.
/// When enabled, new rooms and new matches are rejected while active matches
/// and reconnections for players in active matches continue normally.
/// </summary>
public sealed class MaintenanceState
{
    private readonly object _lock = new();
    private bool _enabled;
    private string _reason = "";
    private DateTimeOffset? _enabledAtUtc;
    private DateTimeOffset? _deadlineUtc;

    public bool Enabled { get { lock (_lock) return _enabled; } }

    public MaintenanceSnapshot Snapshot()
    {
        lock (_lock)
        {
            bool timedOut = _enabled && _deadlineUtc.HasValue && DateTimeOffset.UtcNow >= _deadlineUtc.Value;
            return new(_enabled, _reason, _enabledAtUtc?.ToString("O"), _deadlineUtc?.ToString("O"), timedOut);
        }
    }

    public MaintenanceSnapshot Set(bool enabled, string? reason = null, int drainTimeoutSeconds = 300)
    {
        lock (_lock)
        {
            _enabled = enabled;
            if (enabled)
            {
                int timeout = Math.Clamp(drainTimeoutSeconds, 10, 3600);
                _reason = string.IsNullOrWhiteSpace(reason) ? "Máy chủ đang bảo trì, tạm ngưng mở trận mới." : reason.Trim();
                var now = DateTimeOffset.UtcNow;
                _enabledAtUtc ??= now;
                _deadlineUtc = now.AddSeconds(timeout);
            }
            else
            {
                _reason = "";
                _enabledAtUtc = null;
                _deadlineUtc = null;
            }
            return new(_enabled, _reason, _enabledAtUtc?.ToString("O"), _deadlineUtc?.ToString("O"), false);
        }
    }
}
