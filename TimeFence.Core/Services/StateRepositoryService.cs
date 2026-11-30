using System.Text.Json;
using System.Text.Json.Serialization;
using TimeFence.Core.Models;

namespace TimeFence.Core.Services;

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
        _dataDirectory = dataDirectory ?? AppDataPaths.DefaultDataDirectory;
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
                    loaded.Groups = new Dictionary<string, AppGroup>(
                        loaded.Groups ?? new Dictionary<string, AppGroup>(),
                        StringComparer.OrdinalIgnoreCase);
                    foreach (var g in loaded.Groups.Values)
                    {
                        g.AppNames ??= new();
                        g.MemberKeywordRules = new Dictionary<string, KeywordRuleConfig>(
                            g.MemberKeywordRules ?? new Dictionary<string, KeywordRuleConfig>(),
                            StringComparer.OrdinalIgnoreCase);
                        foreach (var kw in g.MemberKeywordRules.Values)
                        {
                            kw.Keywords ??= new();
                            kw.ExcludeKeywords ??= new();
                        }
                    }
                    loaded.TimerUsage ??= new();
                    loaded.ScheduleLimitUsage ??= new();
                    loaded.AppUsage = new Dictionary<string, AppUsageRecord>(
                        loaded.AppUsage ?? new Dictionary<string, AppUsageRecord>(),
                        StringComparer.OrdinalIgnoreCase);
                    loaded.BlockedForToday ??= new();
                    loaded.KeywordRulesByTimer ??= new();
                    foreach (var kw in loaded.KeywordRulesByTimer.Values)
                    {
                        kw.Keywords ??= new();
                        kw.ExcludeKeywords ??= new();
                    }
                    loaded.BackgroundConfigsByTimer ??= new();
                    loaded.Schedules ??= new();
                    loaded.DailyHistory = new Dictionary<string, DailyUsageSnapshot>(
                        loaded.DailyHistory ?? new Dictionary<string, DailyUsageSnapshot>(),
                        StringComparer.Ordinal);
                    foreach (var snap in loaded.DailyHistory.Values)
                    {
                        snap.Apps = new Dictionary<string, DailyAppStat>(
                            snap.Apps ?? new Dictionary<string, DailyAppStat>(),
                            StringComparer.OrdinalIgnoreCase);
                        snap.Websites = new Dictionary<string, DailyWebsiteStat>(
                            snap.Websites ?? new Dictionary<string, DailyWebsiteStat>(),
                            StringComparer.OrdinalIgnoreCase);
                        if (snap.HourlySeconds is null || snap.HourlySeconds.Length != 24)
                        {
                            snap.HourlySeconds = new double[24];
                        }
                    }
                    foreach (var t in loaded.Timers.Values)
                    {
                        t.ActiveDays ??= new();
                    }
                    foreach (var s in loaded.Schedules)
                    {
                        s.AppNames ??= new();
                        s.GroupIds ??= new();
                        s.AppKeywordRules = new Dictionary<string, KeywordRuleConfig>(
                            s.AppKeywordRules ?? new Dictionary<string, KeywordRuleConfig>(),
                            StringComparer.OrdinalIgnoreCase);
                        foreach (var kw in s.AppKeywordRules.Values)
                        {
                            kw.Keywords ??= new();
                            kw.ExcludeKeywords ??= new();
                        }
                    }
                    return loaded;
                }
            }
            catch (Exception ex)
            {
                AppDiagnosticLogService.LogWarning("StateRepository", "Failed to load state.json; falling back.", ex);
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

        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, _stateFilePath, overwrite: true);
                return;
            }
            catch (IOException ex) when (attempt < 2)
            {
                AppDiagnosticLogService.LogWarning("StateRepository", $"Transient IO lock saving state (attempt {attempt + 1})", ex);
                Thread.Sleep(30);
            }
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
