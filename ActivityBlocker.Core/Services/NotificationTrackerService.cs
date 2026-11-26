namespace ActivityBlocker.Core.Services;

public sealed record WarningTrigger(string TimerId, string AppName, int MinutesRemaining);

public sealed class NotificationTrackerService
{
    private readonly Dictionary<string, HashSet<int>> _sentToday = new(StringComparer.Ordinal);
    private DateOnly _trackedDate = DateOnly.FromDateTime(DateTime.Now);
    private readonly object _sync = new();

    public WarningTrigger? CheckThreshold(
        string timerId,
        string appName,
        double usedSeconds,
        int limitSeconds,
        bool notificationsEnabled,
        IReadOnlyList<int> warningMinutesList)
    {
        if (!notificationsEnabled || limitSeconds <= 0 || warningMinutesList.Count == 0)
        {
            return null;
        }

        var remainingSeconds = limitSeconds - usedSeconds;
        if (remainingSeconds <= 0)
        {
            return null;
        }

        lock (_sync)
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            if (today != _trackedDate)
            {
                _sentToday.Clear();
                _trackedDate = today;
            }

            if (!_sentToday.TryGetValue(timerId, out var sentMinutes))
            {
                sentMinutes = new HashSet<int>();
                _sentToday[timerId] = sentMinutes;
            }

            // Trigger the tightest threshold reached and mark all larger passed thresholds as sent
            foreach (var minutes in warningMinutesList.OrderBy(m => m))
            {
                if (minutes <= 0) continue;
                var thresholdSeconds = minutes * 60.0;
                if (remainingSeconds <= thresholdSeconds && !sentMinutes.Contains(minutes))
                {
                    foreach (var passed in warningMinutesList.Where(m => m >= minutes))
                    {
                        sentMinutes.Add(passed);
                    }
                    return new WarningTrigger(timerId, appName, minutes);
                }
            }
        }

        return null;
    }

    public void ResetForTimer(string timerId)
    {
        lock (_sync)
        {
            _sentToday.Remove(timerId);
        }
    }

    public void ResetAll()
    {
        lock (_sync)
        {
            _sentToday.Clear();
            _trackedDate = DateOnly.FromDateTime(DateTime.Now);
        }
    }
}
