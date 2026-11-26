using System.Collections.Concurrent;

namespace ActivityBlocker.Core.Services;

public sealed class DelayManagerService
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _graceDeadlines =
        new(StringComparer.OrdinalIgnoreCase);

    public bool IsEnabled { get; set; }
    public int DelayDurationSeconds { get; set; } = 30;

    public void Configure(bool enabled, int durationSeconds)
    {
        IsEnabled = enabled;
        DelayDurationSeconds = Math.Clamp(durationSeconds, 1, 3600);
        if (!enabled)
        {
            _graceDeadlines.Clear();
        }
    }

    /// <summary>
    /// Returns true if the application is currently allowed to run under an active grace period
    /// (or starts a new grace period when enabled and not yet started for this reopen).
    /// </summary>
    public bool TryAllowDuringGracePeriod(string appName, out double remainingSeconds)
    {
        remainingSeconds = 0;
        if (!IsEnabled || string.IsNullOrWhiteSpace(appName))
        {
            return false;
        }

        var now = DateTimeOffset.UtcNow;
        var key = appName.Trim();

        if (_graceDeadlines.TryGetValue(key, out var deadline))
        {
            var remaining = (deadline - now).TotalSeconds;
            if (remaining > 0)
            {
                remainingSeconds = remaining;
                return true;
            }

            return false;
        }

        var newDeadline = now.AddSeconds(DelayDurationSeconds);
        _graceDeadlines[key] = newDeadline;
        remainingSeconds = DelayDurationSeconds;
        return true;
    }

    public bool HasExpiredGracePeriod(string appName)
    {
        if (!IsEnabled || string.IsNullOrWhiteSpace(appName))
        {
            return false;
        }

        return _graceDeadlines.TryGetValue(appName.Trim(), out var deadline)
            && DateTimeOffset.UtcNow >= deadline;
    }

    public void ClearApp(string appName)
    {
        if (!string.IsNullOrWhiteSpace(appName))
        {
            _graceDeadlines.TryRemove(appName.Trim(), out _);
        }
    }

    public void ClearAll()
    {
        _graceDeadlines.Clear();
    }
}
