using System.Text.Json;
using System.Text.Json.Serialization;
using TimeFence.Core.Models;

namespace TimeFence.Core.Services;

public enum BackupImportMode
{
    Replace = 0,
    Merge = 1
}

public sealed class BackupSelection
{
    public bool IncludeSettings { get; set; } = true;
    public bool IncludeTimers { get; set; } = true;
    public bool IncludeGroups { get; set; } = true;
    public bool IncludeKeywordAndBackgroundRules { get; set; } = true;
    public bool IncludeSchedules { get; set; } = true;
    public bool IncludeDailyHistory { get; set; } = true;

    public static BackupSelection All => new();
}

public sealed class TimeFenceBackupPackage
{
    public string Format { get; set; } = "TimeFenceBackup";
    public int SchemaVersion { get; set; } = 2;
    public DateTimeOffset ExportedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public AppSettings? Settings { get; set; } = new();
    public Dictionary<string, AppTimer> Timers { get; set; } = new();
    public Dictionary<string, AppGroup> Groups { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, KeywordRuleConfig> KeywordRulesByTimer { get; set; } = new();
    public Dictionary<string, BackgroundDetectionConfig> BackgroundConfigsByTimer { get; set; } = new();
    public List<ScheduleBlock> Schedules { get; set; } = new();
    public Dictionary<string, DailyUsageSnapshot> DailyHistory { get; set; } = new(StringComparer.Ordinal);
}

public sealed class BackupInspectionResult
{
    public TimeFenceBackupPackage Package { get; init; } = new();
    public bool HasSettings { get; init; }
    public int TimersCount { get; init; }
    public int GroupsCount { get; init; }
    public int RulesCount { get; init; }
    public int SchedulesCount { get; init; }
    public int HistoryDaysCount { get; init; }
    public string? HistoryDateRange { get; init; }
    public bool TimersOrSchedulesReferenceGroups { get; init; }
}

public sealed class ConfigBackupService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string ExportJson(AppSettings settings, PersistedAppState state) =>
        ExportJson(settings, state, BackupSelection.All);

    public string ExportJson(AppSettings settings, PersistedAppState state, BackupSelection selection)
    {
        var package = new TimeFenceBackupPackage
        {
            Format = "TimeFenceBackup",
            SchemaVersion = 2,
            ExportedAtUtc = DateTimeOffset.UtcNow,
            Settings = selection.IncludeSettings ? CloneSettings(settings) : null,
            Timers = selection.IncludeTimers
                ? state.Timers.ToDictionary(
                    kvp => kvp.Key,
                    kvp => CloneTimer(kvp.Value))
                : new Dictionary<string, AppTimer>(),
            Groups = selection.IncludeGroups
                ? state.Groups.ToDictionary(
                    kvp => kvp.Key,
                    kvp => CloneGroup(kvp.Value),
                    StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, AppGroup>(StringComparer.OrdinalIgnoreCase),
            KeywordRulesByTimer = selection.IncludeKeywordAndBackgroundRules
                ? state.KeywordRulesByTimer.ToDictionary(
                    kvp => kvp.Key,
                    kvp => CloneKeywordRule(kvp.Value))
                : new Dictionary<string, KeywordRuleConfig>(),
            BackgroundConfigsByTimer = selection.IncludeKeywordAndBackgroundRules
                ? state.BackgroundConfigsByTimer.ToDictionary(
                    kvp => kvp.Key,
                    kvp => new BackgroundDetectionConfig { Enabled = kvp.Value.Enabled })
                : new Dictionary<string, BackgroundDetectionConfig>(),
            Schedules = selection.IncludeSchedules
                ? state.Schedules.Select(CloneSchedule).ToList()
                : new List<ScheduleBlock>(),
            DailyHistory = selection.IncludeDailyHistory
                ? state.DailyHistory.ToDictionary(
                    kvp => kvp.Key,
                    kvp => CloneSnapshot(kvp.Value),
                    StringComparer.Ordinal)
                : new Dictionary<string, DailyUsageSnapshot>(StringComparer.Ordinal)
        };

        return JsonSerializer.Serialize(package, JsonOptions);
    }

    public bool TryInspectJson(
        string json,
        out BackupInspectionResult? inspection,
        out string? error)
    {
        inspection = null;
        if (!TryImportJson(json, out var package, out error) || package is null)
        {
            return false;
        }

        var dates = package.DailyHistory.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        var range = dates.Count > 0 ? $"{dates[0]} — {dates[^1]}" : null;
        var refsGroups = package.Timers.Values.Any(t => t.TargetType == TimerTargetType.Group && !string.IsNullOrWhiteSpace(t.GroupId)) ||
                         package.Schedules.Any(s => s.GroupIds is { Count: > 0 });

        inspection = new BackupInspectionResult
        {
            Package = package,
            HasSettings = package.Settings is not null,
            TimersCount = package.Timers.Count,
            GroupsCount = package.Groups.Count,
            RulesCount = package.KeywordRulesByTimer.Count(k => k.Value.Enabled) +
                         package.BackgroundConfigsByTimer.Count(b => b.Value.Enabled) +
                         package.Groups.Values.Sum(g => g.MemberKeywordRules.Count(kv => kv.Value.Enabled)) +
                         package.Schedules.Sum(s => s.AppKeywordRules?.Count(kv => kv.Value.Enabled) ?? 0),
            SchedulesCount = package.Schedules.Count,
            HistoryDaysCount = package.DailyHistory.Count,
            HistoryDateRange = range,
            TimersOrSchedulesReferenceGroups = refsGroups && package.Groups.Count > 0
        };
        return true;
    }

    public bool TryImportJson(
        string json,
        out TimeFenceBackupPackage? package,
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
            using var doc = JsonDocument.Parse(json);
            var hasSettingsProp = doc.RootElement.TryGetProperty("Settings", out _) ||
                                  doc.RootElement.TryGetProperty("settings", out _);

            var parsed = JsonSerializer.Deserialize<TimeFenceBackupPackage>(json, JsonOptions);
            var isValidFormat = parsed is not null &&
                string.Equals(parsed.Format, "TimeFenceBackup", StringComparison.OrdinalIgnoreCase);
            if (!isValidFormat || parsed is null)
            {
                error = "Invalid backup format.";
                return false;
            }

            parsed.Settings = hasSettingsProp && parsed.Settings is not null
                ? SanitizeSettings(parsed.Settings)
                : null;
            parsed.Timers ??= new();
            parsed.Groups = new Dictionary<string, AppGroup>(
                parsed.Groups ?? new Dictionary<string, AppGroup>(),
                StringComparer.OrdinalIgnoreCase);
            parsed.KeywordRulesByTimer ??= new();
            parsed.BackgroundConfigsByTimer ??= new();
            parsed.Schedules ??= new();
            parsed.DailyHistory = new Dictionary<string, DailyUsageSnapshot>(
                parsed.DailyHistory ?? new Dictionary<string, DailyUsageSnapshot>(),
                StringComparer.Ordinal);

            var validGroups = new Dictionary<string, AppGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (var (gKey, grp) in parsed.Groups)
            {
                if (grp is null || string.IsNullOrWhiteSpace(grp.Name)) continue;
                var gid = string.IsNullOrWhiteSpace(grp.Id) ? gKey : grp.Id;
                if (string.IsNullOrWhiteSpace(gid)) gid = Guid.NewGuid().ToString();

                var cleanAppNames = (grp.AppNames ?? new List<string>())
                    .Where(a => !string.IsNullOrWhiteSpace(a))
                    .Select(a => a.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var cleanMemberRules = new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase);
                if (grp.MemberKeywordRules is not null)
                {
                    foreach (var (appKey, rule) in grp.MemberKeywordRules)
                    {
                        if (string.IsNullOrWhiteSpace(appKey) || rule is null) continue;
                        var normApp = appKey.Trim();
                        if (!cleanAppNames.Contains(normApp, StringComparer.OrdinalIgnoreCase)) continue;
                        cleanMemberRules[normApp] = new KeywordRuleConfig
                        {
                            Enabled = rule.Enabled,
                            ReverseMatching = rule.ReverseMatching,
                            CaseSensitive = rule.CaseSensitive,
                            BlockMode = rule.BlockMode,
                            Keywords = (rule.Keywords ?? new List<string>())
                                .Where(k => !string.IsNullOrWhiteSpace(k))
                                .Select(k => k.Trim())
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .ToList(),
                            ExcludeKeywords = (rule.ExcludeKeywords ?? new List<string>())
                                .Where(k => !string.IsNullOrWhiteSpace(k))
                                .Select(k => k.Trim())
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .ToList()
                        };
                    }
                }

                validGroups[gid] = new AppGroup
                {
                    Id = gid,
                    Name = grp.Name.Trim(),
                    AppNames = cleanAppNames,
                    MemberKeywordRules = cleanMemberRules,
                    ColorHex = string.IsNullOrWhiteSpace(grp.ColorHex) ? "#2563EB" : grp.ColorHex.Trim(),
                    CreatedAtUtc = grp.CreatedAtUtc == default ? DateTimeOffset.UtcNow : grp.CreatedAtUtc
                };
            }
            parsed.Groups = validGroups;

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
                    TargetType = timer.TargetType,
                    GroupId = string.IsNullOrWhiteSpace(timer.GroupId) ? null : timer.GroupId.Trim(),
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
                kw.ExcludeKeywords = (kw.ExcludeKeywords ?? new List<string>())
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
                var groupIds = (sched.GroupIds ?? new List<string>())
                    .Where(g => !string.IsNullOrWhiteSpace(g))
                    .Select(g => g.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (apps.Count == 0 && groupIds.Count == 0) continue;

                var cleanScheduleRules = new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase);
                if (sched.AppKeywordRules is not null)
                {
                    foreach (var (appKey, rule) in sched.AppKeywordRules)
                    {
                        if (string.IsNullOrWhiteSpace(appKey) || rule is null) continue;
                        var normApp = appKey.Trim();
                        if (!apps.Contains(normApp, StringComparer.OrdinalIgnoreCase)) continue;
                        cleanScheduleRules[normApp] = new KeywordRuleConfig
                        {
                            Enabled = rule.Enabled,
                            ReverseMatching = rule.ReverseMatching,
                            CaseSensitive = rule.CaseSensitive,
                            BlockMode = rule.BlockMode,
                            Keywords = (rule.Keywords ?? new List<string>())
                                .Where(k => !string.IsNullOrWhiteSpace(k))
                                .Select(k => k.Trim())
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .ToList(),
                            ExcludeKeywords = (rule.ExcludeKeywords ?? new List<string>())
                                .Where(k => !string.IsNullOrWhiteSpace(k))
                                .Select(k => k.Trim())
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .ToList()
                        };
                    }
                }

                validSchedules.Add(new ScheduleBlock
                {
                    Id = string.IsNullOrWhiteSpace(sched.Id) ? Guid.NewGuid().ToString() : sched.Id,
                    AppNames = apps,
                    GroupIds = groupIds,
                    Date = sched.Date,
                    StartTime = sched.StartTime,
                    EndTime = sched.EndTime,
                    IsRecurring = sched.IsRecurring,
                    RecurringGroupId = sched.RecurringGroupId,
                    ColorHex = string.IsNullOrWhiteSpace(sched.ColorHex)
                        ? ScheduleEvaluatorService.PickColorForApps(apps.Count > 0 ? apps : groupIds)
                        : sched.ColorHex,
                    RuleMode = sched.RuleMode,
                    TimeLimitSeconds = sched.RuleMode == ScheduleRuleMode.TimeLimit
                        ? Math.Max(1, sched.TimeLimitSeconds)
                        : 0,
                    AppKeywordRules = cleanScheduleRules
                });
            }
            parsed.Schedules = validSchedules;

            var validHistory = new Dictionary<string, DailyUsageSnapshot>(StringComparer.Ordinal);
            foreach (var (dateKey, snap) in parsed.DailyHistory)
            {
                if (snap is null || string.IsNullOrWhiteSpace(dateKey) || !DateOnly.TryParse(dateKey, out _)) continue;
                validHistory[dateKey] = CloneSnapshot(snap, dateKey);
            }
            parsed.DailyHistory = validHistory;

            package = parsed;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public (AppSettings NextSettings, PersistedAppState NextState) ApplyImport(
        AppSettings currentSettings,
        PersistedAppState currentState,
        TimeFenceBackupPackage package,
        BackupSelection selection,
        BackupImportMode mode)
    {
        var nextSettings = (selection.IncludeSettings && package.Settings is not null)
            ? CloneSettings(package.Settings)
            : CloneSettings(currentSettings);

        var nextState = new PersistedAppState
        {
            Timers = currentState.Timers.ToDictionary(k => k.Key, k => CloneTimer(k.Value)),
            Groups = currentState.Groups.ToDictionary(k => k.Key, k => CloneGroup(k.Value), StringComparer.OrdinalIgnoreCase),
            TimerUsage = currentState.TimerUsage.ToDictionary(k => k.Key, k => new TimerUsageState { TotalSeconds = k.Value.TotalSeconds, LastUpdate = k.Value.LastUpdate }),
            ScheduleLimitUsage = currentState.ScheduleLimitUsage.ToDictionary(k => k.Key, k => new TimerUsageState { TotalSeconds = k.Value.TotalSeconds, LastUpdate = k.Value.LastUpdate }, StringComparer.OrdinalIgnoreCase),
            AppUsage = currentState.AppUsage.ToDictionary(k => k.Key, k => new AppUsageRecord { TotalSeconds = k.Value.TotalSeconds, LastUsed = k.Value.LastUsed }, StringComparer.OrdinalIgnoreCase),
            BlockedForToday = new Dictionary<string, string>(currentState.BlockedForToday, StringComparer.OrdinalIgnoreCase),
            KeywordRulesByTimer = currentState.KeywordRulesByTimer.ToDictionary(k => k.Key, k => CloneKeywordRule(k.Value)),
            BackgroundConfigsByTimer = currentState.BackgroundConfigsByTimer.ToDictionary(k => k.Key, k => new BackgroundDetectionConfig { Enabled = k.Value.Enabled }),
            Schedules = currentState.Schedules.Select(CloneSchedule).ToList(),
            DailyHistory = currentState.DailyHistory.ToDictionary(k => k.Key, k => CloneSnapshot(k.Value), StringComparer.Ordinal),
            LastDailyResetDate = currentState.LastDailyResetDate,
            LastDailyResetAtUtc = currentState.LastDailyResetAtUtc
        };

        // Ensure referenced groups exist if user selects timers or schedules that rely on groups present in the backup
        var effectiveIncludeGroups = selection.IncludeGroups;
        if (!effectiveIncludeGroups && package.Groups.Count > 0 &&
            ((selection.IncludeTimers && package.Timers.Values.Any(t => t.TargetType == TimerTargetType.Group)) ||
             (selection.IncludeSchedules && package.Schedules.Any(s => s.GroupIds.Count > 0))))
        {
            effectiveIncludeGroups = true;
        }

        if (effectiveIncludeGroups)
        {
            if (mode == BackupImportMode.Replace)
            {
                nextState.Groups = package.Groups.ToDictionary(k => k.Key, k => CloneGroup(k.Value), StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                foreach (var (gid, grp) in package.Groups)
                {
                    if (nextState.Groups.TryGetValue(gid, out var existing))
                    {
                        existing.Name = grp.Name;
                        existing.ColorHex = grp.ColorHex;
                        existing.AppNames = existing.AppNames
                            .Concat(grp.AppNames)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToList();
                        foreach (var (appKey, rule) in grp.MemberKeywordRules)
                        {
                            existing.MemberKeywordRules[appKey] = CloneKeywordRule(rule);
                        }
                    }
                    else
                    {
                        nextState.Groups[gid] = CloneGroup(grp);
                    }
                }
            }
        }

        if (selection.IncludeTimers)
        {
            if (mode == BackupImportMode.Replace)
            {
                nextState.Timers = package.Timers.ToDictionary(k => k.Key, k => CloneTimer(k.Value));
            }
            else
            {
                foreach (var (tid, timer) in package.Timers)
                {
                    nextState.Timers[tid] = CloneTimer(timer);
                }
            }

            // Drop group timers whose groups do not exist in resulting state
            var orphanGroupTimers = nextState.Timers.Values
                .Where(t => t.TargetType == TimerTargetType.Group &&
                            (string.IsNullOrWhiteSpace(t.GroupId) || !nextState.Groups.ContainsKey(t.GroupId)))
                .Select(t => t.Id)
                .ToList();
            foreach (var orphanId in orphanGroupTimers)
            {
                nextState.Timers.Remove(orphanId);
            }
        }

        if (selection.IncludeKeywordAndBackgroundRules)
        {
            if (mode == BackupImportMode.Replace)
            {
                nextState.KeywordRulesByTimer = package.KeywordRulesByTimer.ToDictionary(k => k.Key, k => CloneKeywordRule(k.Value));
                nextState.BackgroundConfigsByTimer = package.BackgroundConfigsByTimer.ToDictionary(k => k.Key, k => new BackgroundDetectionConfig { Enabled = k.Value.Enabled });
            }
            else
            {
                foreach (var (tid, kw) in package.KeywordRulesByTimer)
                {
                    nextState.KeywordRulesByTimer[tid] = CloneKeywordRule(kw);
                }
                foreach (var (tid, bg) in package.BackgroundConfigsByTimer)
                {
                    nextState.BackgroundConfigsByTimer[tid] = new BackgroundDetectionConfig { Enabled = bg.Enabled };
                }
            }
        }

        if (selection.IncludeSchedules)
        {
            var importedSchedules = package.Schedules.Select(s =>
            {
                var copy = CloneSchedule(s);
                copy.GroupIds = copy.GroupIds.Where(gid => nextState.Groups.ContainsKey(gid)).ToList();
                return copy;
            }).Where(s => s.AppNames.Count > 0 || s.GroupIds.Count > 0).ToList();

            if (mode == BackupImportMode.Replace)
            {
                nextState.Schedules = importedSchedules;
            }
            else
            {
                var existingById = nextState.Schedules.ToDictionary(s => s.Id, StringComparer.Ordinal);
                foreach (var sched in importedSchedules)
                {
                    existingById[sched.Id] = sched;
                }
                nextState.Schedules = existingById.Values.ToList();
            }
        }

        if (selection.IncludeDailyHistory)
        {
            if (mode == BackupImportMode.Replace)
            {
                nextState.DailyHistory = package.DailyHistory.ToDictionary(k => k.Key, k => CloneSnapshot(k.Value), StringComparer.Ordinal);
            }
            else
            {
                foreach (var (dateKey, incomingSnap) in package.DailyHistory)
                {
                    if (!nextState.DailyHistory.TryGetValue(dateKey, out var existingSnap))
                    {
                        nextState.DailyHistory[dateKey] = CloneSnapshot(incomingSnap, dateKey);
                    }
                    else
                    {
                        nextState.DailyHistory[dateKey] = MergeSnapshots(existingSnap, incomingSnap);
                    }
                }
            }
        }

        return (nextSettings, nextState);
    }

    private static DailyUsageSnapshot MergeSnapshots(DailyUsageSnapshot existing, DailyUsageSnapshot incoming)
    {
        var mergedApps = existing.Apps.ToDictionary(
            kvp => kvp.Key,
            kvp => new DailyAppStat
            {
                App = kvp.Value.App,
                Category = kvp.Value.Category,
                Seconds = kvp.Value.Seconds,
                LastTitle = kvp.Value.LastTitle
            },
            StringComparer.OrdinalIgnoreCase);

        foreach (var (appKey, inApp) in incoming.Apps)
        {
            if (mergedApps.TryGetValue(appKey, out var cur))
            {
                cur.Seconds = Math.Max(cur.Seconds, inApp.Seconds);
                if (!string.IsNullOrWhiteSpace(inApp.LastTitle)) cur.LastTitle = inApp.LastTitle;
            }
            else
            {
                mergedApps[appKey] = new DailyAppStat
                {
                    App = inApp.App,
                    Category = inApp.Category,
                    Seconds = inApp.Seconds,
                    LastTitle = inApp.LastTitle
                };
            }
        }

        var mergedSites = existing.Websites.ToDictionary(
            kvp => kvp.Key,
            kvp => new DailyWebsiteStat
            {
                Site = kvp.Value.Site,
                Browser = kvp.Value.Browser,
                Seconds = kvp.Value.Seconds,
                LastTitle = kvp.Value.LastTitle
            },
            StringComparer.OrdinalIgnoreCase);

        foreach (var (siteKey, inSite) in incoming.Websites)
        {
            if (mergedSites.TryGetValue(siteKey, out var cur))
            {
                cur.Seconds = Math.Max(cur.Seconds, inSite.Seconds);
                if (!string.IsNullOrWhiteSpace(inSite.LastTitle)) cur.LastTitle = inSite.LastTitle;
            }
            else
            {
                mergedSites[siteKey] = new DailyWebsiteStat
                {
                    Site = inSite.Site,
                    Browser = inSite.Browser,
                    Seconds = inSite.Seconds,
                    LastTitle = inSite.LastTitle
                };
            }
        }

        var mergedHourly = new double[24];
        for (var h = 0; h < 24; h++)
        {
            var eVal = existing.HourlySeconds is { Length: 24 } ? existing.HourlySeconds[h] : 0;
            var iVal = incoming.HourlySeconds is { Length: 24 } ? incoming.HourlySeconds[h] : 0;
            mergedHourly[h] = Math.Max(eVal, iVal);
        }

        return new DailyUsageSnapshot
        {
            Date = existing.Date,
            TotalSeconds = Math.Max(Math.Max(existing.TotalSeconds, incoming.TotalSeconds), mergedApps.Values.Sum(a => a.Seconds)),
            HourlySeconds = mergedHourly,
            Apps = mergedApps,
            Websites = mergedSites
        };
    }

    private static AppGroup CloneGroup(AppGroup g) => new()
    {
        Id = g.Id,
        Name = g.Name,
        AppNames = new List<string>(g.AppNames ?? new List<string>()),
        MemberKeywordRules = (g.MemberKeywordRules ?? new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase))
            .ToDictionary(k => k.Key, k => CloneKeywordRule(k.Value), StringComparer.OrdinalIgnoreCase),
        ColorHex = g.ColorHex,
        CreatedAtUtc = g.CreatedAtUtc
    };

    private static AppTimer CloneTimer(AppTimer t) => new()
    {
        Id = t.Id,
        AppName = t.AppName,
        TargetType = t.TargetType,
        GroupId = t.GroupId,
        LimitSeconds = t.LimitSeconds,
        UsageOffsetSeconds = t.UsageOffsetSeconds,
        DisplayName = t.DisplayName,
        ScheduleType = t.ScheduleType,
        ActiveDays = new List<DayOfWeek>(t.ActiveDays ?? new List<DayOfWeek>()),
        SpecificDate = t.SpecificDate
    };

    private static KeywordRuleConfig CloneKeywordRule(KeywordRuleConfig k) => new()
    {
        Enabled = k.Enabled,
        ReverseMatching = k.ReverseMatching,
        CaseSensitive = k.CaseSensitive,
        BlockMode = k.BlockMode,
        Keywords = new List<string>(k.Keywords ?? new List<string>()),
        ExcludeKeywords = new List<string>(k.ExcludeKeywords ?? new List<string>())
    };

    private static ScheduleBlock CloneSchedule(ScheduleBlock s) => new()
    {
        Id = s.Id,
        AppNames = new List<string>(s.AppNames ?? new List<string>()),
        GroupIds = new List<string>(s.GroupIds ?? new List<string>()),
        Date = s.Date,
        StartTime = s.StartTime,
        EndTime = s.EndTime,
        IsRecurring = s.IsRecurring,
        RecurringGroupId = s.RecurringGroupId,
        ColorHex = s.ColorHex,
        RuleMode = s.RuleMode,
        TimeLimitSeconds = s.TimeLimitSeconds,
        AppKeywordRules = (s.AppKeywordRules ?? new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase))
            .ToDictionary(k => k.Key, k => CloneKeywordRule(k.Value), StringComparer.OrdinalIgnoreCase)
    };

    private static DailyUsageSnapshot CloneSnapshot(DailyUsageSnapshot s, string? overrideDate = null)
    {
        var hourly = new double[24];
        if (s.HourlySeconds is { Length: 24 })
        {
            Array.Copy(s.HourlySeconds, hourly, 24);
        }
        return new DailyUsageSnapshot
        {
            Date = overrideDate ?? s.Date,
            TotalSeconds = s.TotalSeconds,
            HourlySeconds = hourly,
            Apps = (s.Apps ?? new Dictionary<string, DailyAppStat>()).ToDictionary(
                k => k.Key,
                k => new DailyAppStat
                {
                    App = k.Value.App,
                    Category = k.Value.Category,
                    Seconds = k.Value.Seconds,
                    LastTitle = k.Value.LastTitle
                },
                StringComparer.OrdinalIgnoreCase),
            Websites = (s.Websites ?? new Dictionary<string, DailyWebsiteStat>()).ToDictionary(
                k => k.Key,
                k => new DailyWebsiteStat
                {
                    Site = k.Value.Site,
                    Browser = k.Value.Browser,
                    Seconds = k.Value.Seconds,
                    LastTitle = k.Value.LastTitle
                },
                StringComparer.OrdinalIgnoreCase)
        };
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
