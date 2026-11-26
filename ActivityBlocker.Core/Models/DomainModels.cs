namespace ActivityBlocker.Core.Models;

public sealed class AppTimer
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string AppName { get; set; } = string.Empty;
    public int LimitSeconds { get; set; }
    public double UsageOffsetSeconds { get; set; }
    public string DisplayName { get; set; } = string.Empty;
}

public sealed class TimerUsageState
{
    public double TotalSeconds { get; set; }
    public DateTimeOffset LastUpdate { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AppUsageRecord
{
    public double TotalSeconds { get; set; }
    public DateTimeOffset LastUsed { get; set; } = DateTimeOffset.UtcNow;
}

public enum KeywordBlockMode
{
    FullApp,
    KeywordOnly
}

public sealed class KeywordRuleConfig
{
    public bool Enabled { get; set; }
    public bool ReverseMatching { get; set; }
    public bool CaseSensitive { get; set; }
    public KeywordBlockMode BlockMode { get; set; } = KeywordBlockMode.FullApp;
    public List<string> Keywords { get; set; } = new();
}

public sealed class BackgroundDetectionConfig
{
    public bool Enabled { get; set; }
}

public sealed class ScheduleBlock
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public List<string> AppNames { get; set; } = new();
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsRecurring { get; set; }
    public string? RecurringGroupId { get; set; }
    public string ColorHex { get; set; } = "#356FE3";
}

public sealed class AppSettings
{
    public bool AfkEnabled { get; set; } = true;
    public int AfkTimeoutSeconds { get; set; } = 60;
    public bool DailyResetEnabled { get; set; } = true;
    public int DailyResetHour { get; set; } = 0;
    public int DailyResetMinute { get; set; } = 0;
    public bool PasswordEnabled { get; set; }
    public string? HashedPassword { get; set; }
    public bool NotificationsEnabled { get; set; } = true;
    public bool WarningWidgetEnabled { get; set; } = true;
    public List<int> NotificationTimesMinutes { get; set; } = new() { 5 };
    public bool SoundEnabled { get; set; } = true;
    public bool DelayEnabled { get; set; }
    public int DelayDurationSeconds { get; set; } = 30;
    public string Language { get; set; } = "en";
    public bool DarkModeEnabled { get; set; }
    public bool IncludePreviousUsage { get; set; }
    public bool StartWithWindows { get; set; }
    public bool RunInBackground { get; set; } = true;
    public bool WatchdogEnabled { get; set; }
}

public enum ActivityStatusKind
{
    WarningShown,
    Monitoring,
    Settings,
    System,
    Active,
    Blocked
}

public sealed class ActivityLogEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;
    public string Message { get; set; } = string.Empty;
    public ActivityStatusKind Status { get; set; } = ActivityStatusKind.Monitoring;
}

public sealed class PersistedAppState
{
    public Dictionary<string, AppTimer> Timers { get; set; } = new();
    public Dictionary<string, TimerUsageState> TimerUsage { get; set; } = new();
    public Dictionary<string, AppUsageRecord> AppUsage { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> BlockedForToday { get; set; } = new();
    public Dictionary<string, KeywordRuleConfig> KeywordRulesByTimer { get; set; } = new();
    public Dictionary<string, BackgroundDetectionConfig> BackgroundConfigsByTimer { get; set; } = new();
    public List<ScheduleBlock> Schedules { get; set; } = new();
    public string? LastDailyResetDate { get; set; }
}

public sealed class ConfigurationBackupBundle
{
    public int SchemaVersion { get; set; } = 1;
    public DateTimeOffset ExportedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public AppSettings Settings { get; set; } = new();
    public Dictionary<string, AppTimer> Timers { get; set; } = new();
    public Dictionary<string, KeywordRuleConfig> KeywordRulesByTimer { get; set; } = new();
    public Dictionary<string, BackgroundDetectionConfig> BackgroundConfigsByTimer { get; set; } = new();
    public List<ScheduleBlock> Schedules { get; set; } = new();
}
