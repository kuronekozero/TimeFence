using System.Text.Json;
using System.Text.Json.Serialization;
using ActivityBlocker.Core.Models;

namespace ActivityBlocker.Core.Services;

public sealed class ActivityBlockerBackupPackage
{
    public string Format { get; set; } = "TimeFenceBackup";
    public int SchemaVersion { get; set; } = 1;
    public DateTimeOffset ExportedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public AppSettings Settings { get; set; } = new();
    public Dictionary<string, AppTimer> Timers { get; set; } = new();
    public Dictionary<string, KeywordRuleConfig> KeywordRulesByTimer { get; set; } = new();
    public Dictionary<string, BackgroundDetectionConfig> BackgroundConfigsByTimer { get; set; } = new();
    public List<ScheduleBlock> Schedules { get; set; } = new();
}

public sealed class ConfigBackupService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string ExportJson(AppSettings settings, PersistedAppState state)
    {
        var package = new ActivityBlockerBackupPackage
        {
            Format = "TimeFenceBackup",
            SchemaVersion = 1,
            ExportedAtUtc = DateTimeOffset.UtcNow,
            Settings = CloneSettings(settings),
            Timers = state.Timers.ToDictionary(
                kvp => kvp.Key,
                kvp => new AppTimer
                {
                    Id = kvp.Value.Id,
                    AppName = kvp.Value.AppName,
                    LimitSeconds = kvp.Value.LimitSeconds,
                    UsageOffsetSeconds = kvp.Value.UsageOffsetSeconds,
                    DisplayName = kvp.Value.DisplayName,
                    ScheduleType = kvp.Value.ScheduleType,
                    ActiveDays = new List<DayOfWeek>(kvp.Value.ActiveDays ?? new List<DayOfWeek>()),
                    SpecificDate = kvp.Value.SpecificDate
                }),
            KeywordRulesByTimer = state.KeywordRulesByTimer.ToDictionary(
                kvp => kvp.Key,
                kvp => new KeywordRuleConfig
                {
                    Enabled = kvp.Value.Enabled,
                    ReverseMatching = kvp.Value.ReverseMatching,
                    CaseSensitive = kvp.Value.CaseSensitive,
                    BlockMode = kvp.Value.BlockMode,
                    Keywords = new List<string>(kvp.Value.Keywords ?? new List<string>())
                }),
            BackgroundConfigsByTimer = state.BackgroundConfigsByTimer.ToDictionary(
                kvp => kvp.Key,
                kvp => new BackgroundDetectionConfig { Enabled = kvp.Value.Enabled }),
            Schedules = state.Schedules.Select(s => new ScheduleBlock
            {
                Id = s.Id,
                AppNames = new List<string>(s.AppNames ?? new List<string>()),
                Date = s.Date,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                IsRecurring = s.IsRecurring,
                RecurringGroupId = s.RecurringGroupId,
                ColorHex = s.ColorHex,
                RuleMode = s.RuleMode,
                TimeLimitSeconds = s.TimeLimitSeconds
            }).ToList()
        };

        return JsonSerializer.Serialize(package, JsonOptions);
    }

    public bool TryImportJson(
        string json,
        out ActivityBlockerBackupPackage? package,
        out string? error)
    {
        package = null;
        error = null;

        if (string.IsNullOrWhiteSpace(json))
        {
            error = "Backup file is empty.";
            return false;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<ActivityBlockerBackupPackage>(json, JsonOptions);
            var isValidFormat = parsed is not null &&
                (string.Equals(parsed.Format, "TimeFenceBackup", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(parsed.Format, "ActivityBlockerBackup", StringComparison.OrdinalIgnoreCase));
            if (!isValidFormat || parsed is null)
            {
                error = "Invalid backup format.";
                return false;
            }

            parsed.Settings = SanitizeSettings(parsed.Settings ?? new AppSettings());
            parsed.Timers ??= new();
            parsed.KeywordRulesByTimer ??= new();
            parsed.BackgroundConfigsByTimer ??= new();
            parsed.Schedules ??= new();

            var validTimers = new Dictionary<string, AppTimer>();
            foreach (var (key, timer) in parsed.Timers)
            {
                if (timer is null || string.IsNullOrWhiteSpace(timer.AppName)) continue;
                var id = string.IsNullOrWhiteSpace(timer.Id) ? key : timer.Id;
                if (string.IsNullOrWhiteSpace(id)) id = Guid.NewGuid().ToString();

                validTimers[id] = new AppTimer
                {
                    Id = id,
                    AppName = timer.AppName.Trim(),
                    LimitSeconds = Math.Max(1, timer.LimitSeconds),
                    UsageOffsetSeconds = 0,
                    DisplayName = string.IsNullOrWhiteSpace(timer.DisplayName) ? timer.AppName.Trim() : timer.DisplayName,
                    ScheduleType = timer.ScheduleType,
                    ActiveDays = (timer.ActiveDays ?? new List<DayOfWeek>()).Distinct().ToList(),
                    SpecificDate = timer.SpecificDate
                };
            }
            parsed.Timers = validTimers;

            foreach (var kw in parsed.KeywordRulesByTimer.Values)
            {
                kw.Keywords = (kw.Keywords ?? new List<string>())
                    .Where(k => !string.IsNullOrWhiteSpace(k))
                    .Select(k => k.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            var validSchedules = new List<ScheduleBlock>();
            foreach (var sched in parsed.Schedules)
            {
                if (sched is null || sched.StartTime >= sched.EndTime) continue;
                var apps = (sched.AppNames ?? new List<string>())
                    .Where(a => !string.IsNullOrWhiteSpace(a))
                    .Select(a => a.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (apps.Count == 0) continue;

                validSchedules.Add(new ScheduleBlock
                {
                    Id = string.IsNullOrWhiteSpace(sched.Id) ? Guid.NewGuid().ToString() : sched.Id,
                    AppNames = apps,
                    Date = sched.Date,
                    StartTime = sched.StartTime,
                    EndTime = sched.EndTime,
                    IsRecurring = sched.IsRecurring,
                    RecurringGroupId = sched.RecurringGroupId,
                    ColorHex = string.IsNullOrWhiteSpace(sched.ColorHex)
                        ? ScheduleEvaluatorService.PickColorForApps(apps)
                        : sched.ColorHex,
                    RuleMode = sched.RuleMode,
                    TimeLimitSeconds = sched.RuleMode == ScheduleRuleMode.TimeLimit
                        ? Math.Max(1, sched.TimeLimitSeconds)
                        : 0
                });
            }
            parsed.Schedules = validSchedules;

            package = parsed;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static AppSettings CloneSettings(AppSettings s) => new()
    {
        AfkEnabled = s.AfkEnabled,
        AfkTimeoutSeconds = s.AfkTimeoutSeconds,
        DailyResetEnabled = s.DailyResetEnabled,
        DailyResetHour = s.DailyResetHour,
        DailyResetMinute = s.DailyResetMinute,
        PasswordEnabled = s.PasswordEnabled,
        HashedPassword = s.HashedPassword,
        NotificationsEnabled = s.NotificationsEnabled,
        WarningWidgetEnabled = s.WarningWidgetEnabled,
        NotificationTimesMinutes = new List<int>(s.NotificationTimesMinutes ?? new List<int> { 5 }),
        SoundEnabled = s.SoundEnabled,
        DelayEnabled = s.DelayEnabled,
        DelayDurationSeconds = s.DelayDurationSeconds,
        Language = s.Language,
        DarkModeEnabled = s.DarkModeEnabled,
        IncludePreviousUsage = s.IncludePreviousUsage,
        StartWithWindows = s.StartWithWindows,
        RunInBackground = s.RunInBackground,
        WatchdogEnabled = s.WatchdogEnabled
    };

    private static AppSettings SanitizeSettings(AppSettings s) => new()
    {
        AfkEnabled = s.AfkEnabled,
        AfkTimeoutSeconds = Math.Clamp(s.AfkTimeoutSeconds, 5, 3600),
        DailyResetEnabled = s.DailyResetEnabled,
        DailyResetHour = Math.Clamp(s.DailyResetHour, 0, 23),
        DailyResetMinute = Math.Clamp(s.DailyResetMinute, 0, 59),
        PasswordEnabled = s.PasswordEnabled && !string.IsNullOrWhiteSpace(s.HashedPassword),
        HashedPassword = s.PasswordEnabled ? s.HashedPassword : null,
        NotificationsEnabled = s.NotificationsEnabled,
        WarningWidgetEnabled = s.WarningWidgetEnabled,
        NotificationTimesMinutes = (s.NotificationTimesMinutes is { Count: > 0 }
            ? s.NotificationTimesMinutes.Where(m => m is >= 1 and <= 1440).Distinct().OrderBy(m => m).ToList()
            : new List<int> { 5 }),
        SoundEnabled = s.SoundEnabled,
        DelayEnabled = s.DelayEnabled,
        DelayDurationSeconds = Math.Clamp(s.DelayDurationSeconds, 1, 600),
        Language = string.IsNullOrWhiteSpace(s.Language) ? "en" : s.Language.Trim().ToLowerInvariant(),
        DarkModeEnabled = s.DarkModeEnabled,
        IncludePreviousUsage = s.IncludePreviousUsage,
        StartWithWindows = s.StartWithWindows,
        RunInBackground = s.RunInBackground,
        WatchdogEnabled = s.WatchdogEnabled
    };
}
