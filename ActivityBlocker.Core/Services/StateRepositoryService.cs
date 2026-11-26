using System.Text.Json;
using System.Text.Json.Serialization;
using ActivityBlocker.Core.Models;

namespace ActivityBlocker.Core.Services;

public sealed class StateRepositoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _dataDirectory;
    private readonly string _stateFilePath;
    private readonly string _legacyRootDirectory;

    public StateRepositoryService(string? dataDirectory = null, string? legacyRootDirectory = null)
    {
        _dataDirectory = dataDirectory
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ActivityBlocker");
        _stateFilePath = Path.Combine(_dataDirectory, "state.json");
        _legacyRootDirectory = legacyRootDirectory ?? AppContext.BaseDirectory;
    }

    public PersistedAppState LoadState()
    {
        Directory.CreateDirectory(_dataDirectory);

        if (File.Exists(_stateFilePath))
        {
            try
            {
                var json = File.ReadAllText(_stateFilePath);
                var loaded = JsonSerializer.Deserialize<PersistedAppState>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.Timers ??= new();
                    loaded.TimerUsage ??= new();
                    loaded.AppUsage = new Dictionary<string, AppUsageRecord>(
                        loaded.AppUsage ?? new Dictionary<string, AppUsageRecord>(),
                        StringComparer.OrdinalIgnoreCase);
                    loaded.BlockedForToday ??= new();
                    loaded.KeywordRulesByTimer ??= new();
                    loaded.BackgroundConfigsByTimer ??= new();
                    loaded.Schedules ??= new();
                    return loaded;
                }
            }
            catch
            {
                // Fall back to fresh state if file is unreadable
            }
        }

        // First run: attempt non-destructive migration of legacy Python JSON files if present
        var migrated = TryImportLegacyPythonState();
        if (migrated is not null)
        {
            SaveState(migrated);
            return migrated;
        }

        return new PersistedAppState();
    }

    public void SaveState(PersistedAppState state)
    {
        Directory.CreateDirectory(_dataDirectory);
        var tempPath = _stateFilePath + ".tmp";
        var json = JsonSerializer.Serialize(state, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _stateFilePath, overwrite: true);
    }

    public static string ExportBackupJson(PersistedAppState state, AppSettings settings)
    {
        var bundle = new ConfigurationBackupBundle
        {
            SchemaVersion = 1,
            ExportedAtUtc = DateTimeOffset.UtcNow,
            Settings = new AppSettings
            {
                AfkEnabled = settings.AfkEnabled,
                AfkTimeoutSeconds = settings.AfkTimeoutSeconds,
                DailyResetEnabled = settings.DailyResetEnabled,
                DailyResetHour = settings.DailyResetHour,
                DailyResetMinute = settings.DailyResetMinute,
                PasswordEnabled = settings.PasswordEnabled,
                HashedPassword = settings.HashedPassword,
                NotificationsEnabled = settings.NotificationsEnabled,
                WarningWidgetEnabled = settings.WarningWidgetEnabled,
                NotificationTimesMinutes = settings.NotificationTimesMinutes.ToList(),
                SoundEnabled = settings.SoundEnabled,
                DelayEnabled = settings.DelayEnabled,
                DelayDurationSeconds = settings.DelayDurationSeconds,
                Language = settings.Language,
                DarkModeEnabled = settings.DarkModeEnabled,
                IncludePreviousUsage = settings.IncludePreviousUsage,
                StartWithWindows = settings.StartWithWindows,
                RunInBackground = settings.RunInBackground,
                WatchdogEnabled = settings.WatchdogEnabled
            },
            Timers = new Dictionary<string, AppTimer>(state.Timers),
            KeywordRulesByTimer = new Dictionary<string, KeywordRuleConfig>(state.KeywordRulesByTimer),
            BackgroundConfigsByTimer = new Dictionary<string, BackgroundDetectionConfig>(state.BackgroundConfigsByTimer),
            Schedules = state.Schedules.ToList()
        };

        return JsonSerializer.Serialize(bundle, JsonOptions);
    }

    public static bool TryImportBackupJson(
        string json,
        out ConfigurationBackupBundle? bundle,
        out string? error)
    {
        bundle = null;
        error = null;

        if (string.IsNullOrWhiteSpace(json))
        {
            error = "Selected backup file is empty.";
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                (!doc.RootElement.TryGetProperty("settings", out _) &&
                 !doc.RootElement.TryGetProperty("Settings", out _)))
            {
                error = "The selected file is not a valid ActivityBlocker configuration backup.";
                return false;
            }

            var parsed = JsonSerializer.Deserialize<ConfigurationBackupBundle>(json, JsonOptions);
            if (parsed is null || parsed.Settings is null)
            {
                error = "The selected file could not be parsed as an ActivityBlocker backup.";
                return false;
            }

            parsed.Settings.AfkTimeoutSeconds = Math.Clamp(parsed.Settings.AfkTimeoutSeconds, 5, 3600);
            parsed.Settings.DailyResetHour = Math.Clamp(parsed.Settings.DailyResetHour, 0, 23);
            parsed.Settings.DailyResetMinute = Math.Clamp(parsed.Settings.DailyResetMinute, 0, 59);
            parsed.Settings.DelayDurationSeconds = Math.Clamp(parsed.Settings.DelayDurationSeconds, 1, 600);
            parsed.Settings.NotificationTimesMinutes = (parsed.Settings.NotificationTimesMinutes ?? new List<int>())
                .Where(m => m >= 1 && m <= 1440)
                .Distinct()
                .OrderBy(m => m)
                .ToList();
            if (parsed.Settings.NotificationTimesMinutes.Count == 0)
            {
                parsed.Settings.NotificationTimesMinutes.Add(5);
            }
            if (string.IsNullOrWhiteSpace(parsed.Settings.Language))
            {
                parsed.Settings.Language = "en";
            }

            parsed.Timers ??= new();
            parsed.KeywordRulesByTimer ??= new();
            parsed.BackgroundConfigsByTimer ??= new();
            parsed.Schedules ??= new();

            // Clean any invalid schedule items
            parsed.Schedules = parsed.Schedules
                .Where(s => s is not null && s.AppNames is not null && s.AppNames.Count > 0 && s.StartTime < s.EndTime)
                .Select(s =>
                {
                    s.Id = string.IsNullOrWhiteSpace(s.Id) ? Guid.NewGuid().ToString() : s.Id;
                    s.ColorHex = string.IsNullOrWhiteSpace(s.ColorHex)
                        ? ScheduleEvaluatorService.PickColorForApps(s.AppNames)
                        : s.ColorHex;
                    return s;
                })
                .ToList();

            bundle = parsed;
            return true;
        }
        catch (JsonException)
        {
            error = "The selected file contains invalid JSON.";
            return false;
        }
        catch (Exception ex)
        {
            error = $"Failed to read configuration backup: {ex.Message}";
            return false;
        }
    }

    private PersistedAppState? TryImportLegacyPythonState()
    {
        var usagePath = Path.Combine(_legacyRootDirectory, "usage_data.json");
        var schedulesPath = Path.Combine(_legacyRootDirectory, "schedules.json");
        var keywordPath = Path.Combine(_legacyRootDirectory, "keyword_configs.json");
        var backgroundPath = Path.Combine(_legacyRootDirectory, "background_configs.json");

        if (!File.Exists(usagePath) && !File.Exists(schedulesPath) &&
            !File.Exists(keywordPath) && !File.Exists(backgroundPath))
        {
            return null;
        }

        var state = new PersistedAppState();

        try
        {
            if (File.Exists(usagePath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(usagePath));
                if (doc.RootElement.TryGetProperty("apps", out var appsElem) && appsElem.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in appsElem.EnumerateObject())
                    {
                        var totalSeconds = prop.Value.TryGetProperty("total_seconds", out var ts) ? ts.GetDouble() : 0;
                        state.AppUsage[prop.Name] = new AppUsageRecord
                        {
                            TotalSeconds = totalSeconds,
                            LastUsed = DateTimeOffset.UtcNow
                        };
                    }
                }
            }

            if (File.Exists(keywordPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(keywordPath));
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    var enabled = prop.Value.TryGetProperty("enabled", out var e) && e.GetBoolean();
                    var reverse = prop.Value.TryGetProperty("reverse_matching", out var r) && r.GetBoolean();
                    var caseSensitive = prop.Value.TryGetProperty("case_sensitive", out var cs) && cs.GetBoolean();
                    var modeStr = prop.Value.TryGetProperty("block_mode", out var bm) ? bm.GetString() : "full_app";
                    var keywords = new List<string>();
                    if (prop.Value.TryGetProperty("keywords", out var kws) && kws.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var kw in kws.EnumerateArray())
                        {
                            var s = kw.GetString();
                            if (!string.IsNullOrWhiteSpace(s)) keywords.Add(s);
                        }
                    }

                    state.KeywordRulesByTimer[prop.Name] = new KeywordRuleConfig
                    {
                        Enabled = enabled,
                        ReverseMatching = reverse,
                        CaseSensitive = caseSensitive,
                        BlockMode = string.Equals(modeStr, "keyword_only", StringComparison.OrdinalIgnoreCase)
                            ? KeywordBlockMode.KeywordOnly
                            : KeywordBlockMode.FullApp,
                        Keywords = keywords
                    };
                }
            }

            if (File.Exists(backgroundPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(backgroundPath));
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    var enabled = prop.Value.TryGetProperty("enabled", out var e) && e.GetBoolean();
                    state.BackgroundConfigsByTimer[prop.Name] = new BackgroundDetectionConfig { Enabled = enabled };
                }
            }

            if (File.Exists(schedulesPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(schedulesPath));
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in doc.RootElement.EnumerateArray())
                    {
                        var apps = new List<string>();
                        if (item.TryGetProperty("apps", out var appsArr) && appsArr.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var a in appsArr.EnumerateArray())
                            {
                                var name = a.GetString();
                                if (!string.IsNullOrWhiteSpace(name)) apps.Add(name);
                            }
                        }

                        if (!item.TryGetProperty("date", out var dProp) ||
                            !DateOnly.TryParse(dProp.GetString(), out var date))
                        {
                            continue;
                        }

                        var startStr = item.TryGetProperty("start_time", out var st) ? st.GetString() : "09:00";
                        var endStr = item.TryGetProperty("end_time", out var et) ? et.GetString() : "17:00";
                        if (!TimeOnly.TryParse(startStr, out var startTime)) startTime = new TimeOnly(9, 0);
                        if (!TimeOnly.TryParse(endStr, out var endTime)) endTime = new TimeOnly(17, 0);

                        state.Schedules.Add(new ScheduleBlock
                        {
                            Id = item.TryGetProperty("id", out var idProp) ? idProp.GetString() ?? Guid.NewGuid().ToString() : Guid.NewGuid().ToString(),
                            AppNames = apps,
                            Date = date,
                            StartTime = startTime,
                            EndTime = endTime,
                            IsRecurring = item.TryGetProperty("is_recurring", out var rec) && rec.GetBoolean(),
                            RecurringGroupId = item.TryGetProperty("recurring_group_id", out var rg) ? rg.GetString() : null,
                            ColorHex = ScheduleEvaluatorService.PickColorForApps(apps)
                        });
                    }
                }
            }
        }
        catch
        {
            return null;
        }

        return state;
    }
}
