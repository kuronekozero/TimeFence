namespace TimeFence.Core.Models;

public enum TimerScheduleType
{
    EveryDay,
    DaysOfWeek,
    SpecificDate
}

public enum TimerTargetType
{
    App,
    Group
}

public enum ScheduleRuleMode
{
    FullBlock,
    TimeLimit
}

public sealed class AppGroup
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public List<string> AppNames { get; set; } = new();
    public Dictionary<string, KeywordRuleConfig> MemberKeywordRules { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string ColorHex { get; set; } = "#2563EB";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AppTimer
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string AppName { get; set; } = string.Empty;
    public TimerTargetType TargetType { get; set; } = TimerTargetType.App;
    public string? GroupId { get; set; }
    public int LimitSeconds { get; set; }
    public double UsageOffsetSeconds { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public TimerScheduleType ScheduleType { get; set; } = TimerScheduleType.EveryDay;
    public List<DayOfWeek> ActiveDays { get; set; } = new();
    public DateOnly? SpecificDate { get; set; }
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
    public List<string> ExcludeKeywords { get; set; } = new();
}

public sealed class BackgroundDetectionConfig
{
    public bool Enabled { get; set; }
}

public sealed class ScheduleBlock
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public List<string> AppNames { get; set; } = new();
    public List<string> GroupIds { get; set; } = new();
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsRecurring { get; set; }
    public string? RecurringGroupId { get; set; }
    public string ColorHex { get; set; } = "#356FE3";
    public ScheduleRuleMode RuleMode { get; set; } = ScheduleRuleMode.FullBlock;
    public int TimeLimitSeconds { get; set; }
    public Dictionary<string, KeywordRuleConfig> AppKeywordRules { get; set; } = new(StringComparer.OrdinalIgnoreCase);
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

public enum AppCategory
{
    Work,
    Browser,
    Games,
    Social,
    Media,
    Other
}

public enum StatsRangeMode
{
    Day,
    Week,
    Month
}

public sealed class DailyAppStat
{
    public string App { get; set; } = string.Empty;
    public AppCategory Category { get; set; } = AppCategory.Other;
    public double Seconds { get; set; }
    public string? LastTitle { get; set; }
}

public sealed class DailyWebsiteStat
{
    public string Site { get; set; } = string.Empty;
    public string Browser { get; set; } = string.Empty;
    public double Seconds { get; set; }
    public string? LastTitle { get; set; }
}

public sealed class DailyUsageSnapshot
{
    public string Date { get; set; } = string.Empty;
    public double TotalSeconds { get; set; }
    public double[] HourlySeconds { get; set; } = new double[24];
    public Dictionary<string, DailyAppStat> Apps { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, DailyWebsiteStat> Websites { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class PersistedAppState
{
    public Dictionary<string, AppTimer> Timers { get; set; } = new();
    public Dictionary<string, AppGroup> Groups { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, TimerUsageState> TimerUsage { get; set; } = new();
    public Dictionary<string, TimerUsageState> ScheduleLimitUsage { get; set; } = new();
    public Dictionary<string, AppUsageRecord> AppUsage { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> BlockedForToday { get; set; } = new();
    public Dictionary<string, KeywordRuleConfig> KeywordRulesByTimer { get; set; } = new();
    public Dictionary<string, BackgroundDetectionConfig> BackgroundConfigsByTimer { get; set; } = new();
    public List<ScheduleBlock> Schedules { get; set; } = new();
    public Dictionary<string, DailyUsageSnapshot> DailyHistory { get; set; } = new(StringComparer.Ordinal);
    public string? LastDailyResetDate { get; set; }
    public DateTimeOffset? LastDailyResetAtUtc { get; set; }
}
