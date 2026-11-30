using System.Collections.ObjectModel;
using TimeFence.Core.Models;
using TimeFence.Core.Services;
using Microsoft.UI.Dispatching;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace TimeFence.WinUI.Services;

public sealed record TimeLimitWarningArgs(string AppName, int MinutesRemaining);

public sealed record ActiveLimitSaveRequest(
    string? ExistingTimerId,
    TimerTargetType TargetType,
    string AppName,
    string? GroupId,
    int LimitSeconds,
    bool IncludePreviousUsage,
    TimerScheduleType ScheduleType,
    IReadOnlyCollection<DayOfWeek>? ActiveDays,
    DateOnly? SpecificDate,
    KeywordRuleConfig? KeywordRule,
    bool BackgroundEnabled);

public sealed class MonitoringCoordinatorService : IDisposable
{
    private readonly StateRepositoryService _stateRepository;
    private readonly CryptoSettingsService _cryptoSettings;
    private readonly ProcessMonitorService _processMonitor;
    private readonly BrowserInspectorService _browserInspector;
    private readonly KeywordMatcherService _keywordMatcher;
    private readonly ScheduleEvaluatorService _scheduleEvaluator;
    private readonly RuleEngineService _ruleEngine;
    private readonly DelayManagerService _delayManager;
    private readonly NotificationTrackerService _notificationTracker;
    private readonly GlobalInputHookService _inputHook;
    private readonly StartupRegistryService _startupRegistry;
    private readonly WatchdogClientService _watchdogClient;
    private readonly ConfigBackupService _backupService;
    private readonly LocalizationService _localization;
    private readonly ThemeService _themeService;

    private DispatcherQueue? _uiDispatcher;
    private PeriodicTimer? _monitorTimer;
    private CancellationTokenSource? _cts;
    private MediaPlayer? _soundPlayer;
    private DateTimeOffset _lastPersistUtc = DateTimeOffset.UtcNow;
    private DateTimeOffset _lastSoundPlayedUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _lastLoopErrorLogUtc = DateTimeOffset.MinValue;
    private readonly Dictionary<string, DateTimeOffset> _lastScheduleLogUtc = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _stateLock = new();
    private readonly object _audioLock = new();
    private IReadOnlyList<string> _cachedRunningAppNames = Array.Empty<string>();
    private volatile bool _isDisposed;
    private long _stateVersion = 1;

    public PersistedAppState State { get; private set; }
    public AppSettings Settings { get; private set; }
    public ObservableCollection<ActivityLogEntry> ActivityLogs { get; } = new();
    public DateTimeOffset SessionStarted { get; } = DateTimeOffset.Now;
    public bool IsMonitoringActive { get; private set; }
    public bool IsAfkPaused { get; private set; }
    public string? LastForegroundApp { get; private set; }
    public long StateVersion => Volatile.Read(ref _stateVersion);

    public event EventHandler? StateUpdated;
    public event EventHandler<TimeLimitWarningArgs>? WarningTriggered;
    public event EventHandler? LogsChanged;

    public MonitoringCoordinatorService(
        StateRepositoryService stateRepository,
        CryptoSettingsService cryptoSettings,
        ProcessMonitorService processMonitor,
        BrowserInspectorService browserInspector,
        KeywordMatcherService keywordMatcher,
        ScheduleEvaluatorService scheduleEvaluator,
        RuleEngineService ruleEngine,
        DelayManagerService delayManager,
        NotificationTrackerService notificationTracker,
        GlobalInputHookService inputHook,
        StartupRegistryService startupRegistry,
        WatchdogClientService watchdogClient,
        ConfigBackupService backupService,
        LocalizationService localization,
        ThemeService themeService)
    {
        _stateRepository = stateRepository;
        _cryptoSettings = cryptoSettings;
        _processMonitor = processMonitor;
        _browserInspector = browserInspector;
        _keywordMatcher = keywordMatcher;
        _scheduleEvaluator = scheduleEvaluator;
        _ruleEngine = ruleEngine;
        _delayManager = delayManager;
        _notificationTracker = notificationTracker;
        _inputHook = inputHook;
        _startupRegistry = startupRegistry;
        _watchdogClient = watchdogClient;
        _backupService = backupService;
        _localization = localization;
        _themeService = themeService;

        State = _stateRepository.LoadState();
        Settings = _cryptoSettings.LoadSettings();
        _delayManager.Configure(Settings.DelayEnabled, Settings.DelayDurationSeconds);

        var initOutcome = RuleEngineService.EvaluateAndApplyDailyReset(State, Settings, DateTime.Now);
        if (initOutcome == DailyResetEvaluationResult.ResetApplied)
        {
            _delayManager.ClearAll();
            _notificationTracker.ResetAll();
            _lastScheduleLogUtc.Clear();
            _stateRepository.SaveState(State);
            AppendLog("Daily usage counters reset", ActivityStatusKind.System);
        }
        else if (initOutcome == DailyResetEvaluationResult.BaselineInitialized)
        {
            _stateRepository.SaveState(State);
        }
    }

    public void InitializeAndStart(DispatcherQueue dispatcherQueue)
    {
        _uiDispatcher = dispatcherQueue;
        if (IsMonitoringActive)
        {
            return;
        }

        _inputHook.Start();
        if (Settings.WatchdogEnabled)
        {
            var ok = _watchdogClient.Start();
            AppendLog(
                ok ? "Protection service connected" : "Watchdog service unavailable; monitoring active",
                ok ? ActivityStatusKind.Active : ActivityStatusKind.System);
        }

        AppendLog("TimeFence started successfully", ActivityStatusKind.System);
        AppDiagnosticLogService.RecordBreadcrumb("Coordinator", $"Monitoring started (watchdog={Settings.WatchdogEnabled})");
        IsMonitoringActive = true;

        _cts = new CancellationTokenSource();
        _monitorTimer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        _ = Task.Run(() => MonitorLoopAsync(_cts.Token));
    }

    public void UpdateSettings(AppSettings updated)
    {
        var watchdogAttempted = false;
        var watchdogConnected = false;
        var didReset = false;

        lock (_stateLock)
        {
            var previousSettings = Settings;
            var previousWatchdog = Settings.WatchdogEnabled;
            Settings = updated;
            _cryptoSettings.SaveSettings(Settings);
            _delayManager.Configure(Settings.DelayEnabled, Settings.DelayDurationSeconds);
            _startupRegistry.SetEnabled(Settings.StartWithWindows);
            _themeService.SetDarkMode(Settings.DarkModeEnabled);

            var now = DateTime.Now;
            var baselineAdjusted = RuleEngineService.AdjustDailyResetBaselineOnSettingsChanged(
                State,
                previousSettings,
                Settings,
                now);
            didReset = ApplyDailyResetIfDueLocked(now, forceSaveOnBaselineInit: false);
            if (baselineAdjusted && !didReset)
            {
                _stateRepository.SaveState(State);
            }

            if (Settings.WatchdogEnabled && (!previousWatchdog || !_watchdogClient.IsRunning))
            {
                watchdogAttempted = true;
                watchdogConnected = _watchdogClient.Start();
            }
            else if (!Settings.WatchdogEnabled && previousWatchdog)
            {
                _watchdogClient.StopCleanly();
            }
        }

        if (didReset)
        {
            AppendLog("Daily usage counters reset", ActivityStatusKind.System);
        }

        if (watchdogAttempted)
        {
            AppendLog(
                watchdogConnected ? "Protection service connected" : "Watchdog service unavailable; monitoring active",
                watchdogConnected ? ActivityStatusKind.Active : ActivityStatusKind.System);
        }

        AppendLog("Settings saved", ActivityStatusKind.Settings);
        RaiseStateUpdated();
    }

    public void SetDarkMode(bool enabled)
    {
        lock (_stateLock)
        {
            if (Settings.DarkModeEnabled == enabled)
            {
                _themeService.SetDarkMode(enabled);
                return;
            }

            Settings.DarkModeEnabled = enabled;
            _cryptoSettings.SaveSettings(Settings);
        }

        _themeService.SetDarkMode(enabled);
        RaiseStateUpdated();
    }

    public void SetIncludePreviousUsage(bool includePreviousUsage)
    {
        lock (_stateLock)
        {
            if (Settings.IncludePreviousUsage == includePreviousUsage)
            {
                return;
            }

            Settings.IncludePreviousUsage = includePreviousUsage;
            _cryptoSettings.SaveSettings(Settings);
        }
    }

    public string ExportConfigurationJson(BackupSelection? selection = null)
    {
        lock (_stateLock)
        {
            return _backupService.ExportJson(Settings, State, selection ?? BackupSelection.All);
        }
    }

    public bool TryInspectBackupJson(string json, out BackupInspectionResult? inspection, out string? error)
    {
        return _backupService.TryInspectJson(json, out inspection, out error);
    }

    public bool TryImportConfigurationJson(string json, out string? error) =>
        TryImportConfigurationJson(json, BackupSelection.All, BackupImportMode.Replace, out error);

    public bool TryImportConfigurationJson(
        string json,
        BackupSelection selection,
        BackupImportMode mode,
        out string? error)
    {
        if (!_backupService.TryImportJson(json, out var package, out error) || package is null)
        {
            return false;
        }

        var didResetOnImport = false;
        lock (_stateLock)
        {
            var previousSettings = Settings;
            var (nextSettings, nextState) = _backupService.ApplyImport(Settings, State, package, selection, mode);
            Settings = nextSettings;
            State = nextState;

            _delayManager.ClearAll();
            _delayManager.Configure(Settings.DelayEnabled, Settings.DelayDurationSeconds);
            _notificationTracker.ResetAll();
            _lastScheduleLogUtc.Clear();
            _startupRegistry.SetEnabled(Settings.StartWithWindows);

            var now = DateTime.Now;
            RuleEngineService.AdjustDailyResetBaselineOnSettingsChanged(
                State,
                previousSettings,
                Settings,
                now);
            didResetOnImport = RuleEngineService.EvaluateAndApplyDailyReset(State, Settings, now) ==
                               DailyResetEvaluationResult.ResetApplied;

            if (Settings.WatchdogEnabled && !_watchdogClient.IsRunning)
            {
                _watchdogClient.Start();
            }
            else if (!Settings.WatchdogEnabled && _watchdogClient.IsRunning)
            {
                _watchdogClient.StopCleanly();
            }

            _cryptoSettings.SaveSettings(Settings);
            _stateRepository.SaveState(State);
        }

        _localization.SetLanguage(Settings.Language);
        _themeService.SetDarkMode(Settings.DarkModeEnabled);
        if (didResetOnImport)
        {
            AppendLog("Daily usage counters reset", ActivityStatusKind.System);
        }
        AppendLog("Configuration imported from backup", ActivityStatusKind.Settings);
        RaiseStateUpdated();
        return true;
    }

    public T ReadState<T>(Func<PersistedAppState, T> reader)
    {
        lock (_stateLock)
        {
            return reader(State);
        }
    }

    public Dictionary<string, DailyUsageSnapshot> GetDailyHistorySnapshot()
    {
        lock (_stateLock)
        {
            return new Dictionary<string, DailyUsageSnapshot>(State.DailyHistory, StringComparer.Ordinal);
        }
    }

    public IReadOnlyList<AppGroup> GetGroupsSnapshot()
    {
        lock (_stateLock)
        {
            return State.Groups.Values
                .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => new AppGroup
                {
                    Id = g.Id,
                    Name = g.Name,
                    AppNames = new List<string>(g.AppNames),
                    MemberKeywordRules = g.MemberKeywordRules.ToDictionary(
                        k => k.Key,
                        k => new KeywordRuleConfig
                        {
                            Enabled = k.Value.Enabled,
                            ReverseMatching = k.Value.ReverseMatching,
                            CaseSensitive = k.Value.CaseSensitive,
                            BlockMode = k.Value.BlockMode,
                            Keywords = new List<string>(k.Value.Keywords ?? new List<string>()),
                            ExcludeKeywords = new List<string>(k.Value.ExcludeKeywords ?? new List<string>())
                        },
                        StringComparer.OrdinalIgnoreCase),
                    ColorHex = g.ColorHex,
                    CreatedAtUtc = g.CreatedAtUtc
                })
                .ToList();
        }
    }

    public string SaveGroup(
        string? existingGroupId,
        string name,
        IEnumerable<string> appNames,
        string? colorHex = null,
        IReadOnlyDictionary<string, KeywordRuleConfig>? memberKeywordRules = null)
    {
        var cleanName = name.Trim();
        var cleanApps = appNames
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .Select(a => a.Trim())
            .Where(a => !_keywordMatcher.IsProtectedSelfProgram(a))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(a => a, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var cleanMemberRules = new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase);
        if (memberKeywordRules is not null)
        {
            foreach (var (appKey, rule) in memberKeywordRules)
            {
                if (string.IsNullOrWhiteSpace(appKey) || rule is null) continue;
                var matchingApp = cleanApps.FirstOrDefault(a => string.Equals(a, appKey.Trim(), StringComparison.OrdinalIgnoreCase));
                if (matchingApp is null) continue;
                cleanMemberRules[matchingApp] = new KeywordRuleConfig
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

        var groupId = string.IsNullOrWhiteSpace(existingGroupId) ? Guid.NewGuid().ToString() : existingGroupId.Trim();

        lock (_stateLock)
        {
            var group = new AppGroup
            {
                Id = groupId,
                Name = cleanName,
                AppNames = cleanApps,
                MemberKeywordRules = cleanMemberRules,
                ColorHex = string.IsNullOrWhiteSpace(colorHex) ? "#2563EB" : colorHex.Trim(),
                CreatedAtUtc = State.Groups.TryGetValue(groupId, out var prev) ? prev.CreatedAtUtc : DateTimeOffset.UtcNow
            };

            State.Groups[groupId] = group;

            foreach (var timer in State.Timers.Values.Where(t =>
                         t.TargetType == TimerTargetType.Group &&
                         string.Equals(t.GroupId, groupId, StringComparison.OrdinalIgnoreCase)))
            {
                timer.AppName = cleanName;
                State.KeywordRulesByTimer.TryGetValue(timer.Id, out var kw);
                State.BackgroundConfigsByTimer.TryGetValue(timer.Id, out var bg);
                timer.DisplayName = _keywordMatcher.BuildTimerDisplayName(cleanName, kw, bg);
            }

            _stateRepository.SaveState(State);
        }

        AppendLog($"Application group '{cleanName}' saved ({cleanApps.Count} apps)", ActivityStatusKind.Settings);
        RaiseStateUpdated();
        return groupId;
    }

    public void DeleteGroup(string groupId)
    {
        string? name = null;
        lock (_stateLock)
        {
            if (State.Groups.TryGetValue(groupId, out var grp))
            {
                name = grp.Name;
            }
            if (RuleEngineService.RemoveGroupCleanly(State, groupId))
            {
                _stateRepository.SaveState(State);
            }
        }

        if (name is not null)
        {
            AppendLog($"Application group '{name}' deleted", ActivityStatusKind.Settings);
            RaiseStateUpdated();
        }
    }

    public string QuickAddSiteKeywordLimit(string browserApp, string site, int limitSeconds = 1800)
    {
        var normalizedApp = string.IsNullOrWhiteSpace(browserApp) ? "chrome.exe" : browserApp.Trim();
        var cleanSite = site.Trim().ToLowerInvariant();
        var baseName = cleanSite.Count(c => c == '.') == 1
            ? System.Text.RegularExpressions.Regex.Replace(cleanSite, @"\.[a-z]+$", string.Empty)
            : string.Empty;
        var keywords = new List<string> { cleanSite };
        if (baseName.Length >= 3 && !string.Equals(baseName, cleanSite, StringComparison.OrdinalIgnoreCase))
        {
            keywords.Add(baseName);
        }

        var kwConfig = new KeywordRuleConfig
        {
            Enabled = true,
            ReverseMatching = false,
            CaseSensitive = false,
            BlockMode = KeywordBlockMode.KeywordOnly,
            Keywords = keywords
        };

        return SaveActiveLimit(new ActiveLimitSaveRequest(
            ExistingTimerId: null,
            TargetType: TimerTargetType.App,
            AppName: normalizedApp,
            GroupId: null,
            LimitSeconds: Math.Max(60, limitSeconds),
            IncludePreviousUsage: false,
            ScheduleType: TimerScheduleType.EveryDay,
            ActiveDays: null,
            SpecificDate: null,
            KeywordRule: kwConfig,
            BackgroundEnabled: false));
    }

    public string SaveActiveLimit(ActiveLimitSaveRequest request)
    {
        var normalizedDays = request.ScheduleType == TimerScheduleType.DaysOfWeek
            ? (request.ActiveDays ?? Array.Empty<DayOfWeek>()).Distinct().OrderBy(d => d == DayOfWeek.Sunday ? 7 : (int)d).ToList()
            : new List<DayOfWeek>();
        var normalizedDate = request.ScheduleType == TimerScheduleType.SpecificDate ? request.SpecificDate : null;

        lock (_stateLock)
        {
            var isEdit = !string.IsNullOrWhiteSpace(request.ExistingTimerId) &&
                         State.Timers.ContainsKey(request.ExistingTimerId);

            string targetName = request.AppName.Trim();
            if (request.TargetType == TimerTargetType.Group &&
                !string.IsNullOrWhiteSpace(request.GroupId) &&
                State.Groups.TryGetValue(request.GroupId, out var grp))
            {
                targetName = grp.Name;
            }

            var effectiveKeywordRule = request.TargetType == TimerTargetType.Group
                ? new KeywordRuleConfig { Enabled = false }
                : request.KeywordRule;
            var requestingKeywordEnabled = effectiveKeywordRule?.Enabled == true;

            string timerId;
            var matchedExistingNonKw = false;
            if (isEdit)
            {
                timerId = request.ExistingTimerId!;
            }
            else if (!requestingKeywordEnabled)
            {
                var existingSameRule = State.Timers.Values.FirstOrDefault(t =>
                {
                    if (t.TargetType != request.TargetType) return false;
                    if (request.TargetType == TimerTargetType.Group)
                    {
                        return string.Equals(t.GroupId, request.GroupId, StringComparison.OrdinalIgnoreCase);
                    }
                    if (!string.Equals(t.AppName, targetName, StringComparison.OrdinalIgnoreCase)) return false;
                    State.KeywordRulesByTimer.TryGetValue(t.Id, out var existingKw);
                    return existingKw?.Enabled != true;
                });

                matchedExistingNonKw = existingSameRule is not null;
                timerId = existingSameRule?.Id ?? Guid.NewGuid().ToString();
            }
            else
            {
                timerId = Guid.NewGuid().ToString();
            }

            double preservedUsage;
            if ((isEdit || matchedExistingNonKw) && State.TimerUsage.TryGetValue(timerId, out var existingUsage))
            {
                preservedUsage = existingUsage.TotalSeconds;
            }
            else if (request.IncludePreviousUsage)
            {
                preservedUsage = _ruleEngine.CalculatePreviousUsageSeconds(
                    State,
                    DateOnly.FromDateTime(DateTime.Now),
                    request.TargetType,
                    targetName,
                    request.GroupId,
                    effectiveKeywordRule);
            }
            else
            {
                preservedUsage = 0;
            }

            if (effectiveKeywordRule is not null)
            {
                State.KeywordRulesByTimer[timerId] = effectiveKeywordRule;
            }
            if (!State.KeywordRulesByTimer.TryGetValue(timerId, out var kwCfg))
            {
                kwCfg = null;
            }

            var bgCfg = new BackgroundDetectionConfig { Enabled = request.BackgroundEnabled };
            State.BackgroundConfigsByTimer[timerId] = bgCfg;

            var timer = new AppTimer
            {
                Id = timerId,
                AppName = targetName,
                TargetType = request.TargetType,
                GroupId = request.TargetType == TimerTargetType.Group ? request.GroupId : null,
                LimitSeconds = Math.Max(1, request.LimitSeconds),
                UsageOffsetSeconds = 0,
                DisplayName = _keywordMatcher.BuildTimerDisplayName(targetName, kwCfg, bgCfg),
                ScheduleType = request.ScheduleType,
                ActiveDays = normalizedDays,
                SpecificDate = normalizedDate
            };

            State.Timers[timerId] = timer;
            State.TimerUsage[timerId] = new TimerUsageState
            {
                TotalSeconds = preservedUsage,
                LastUpdate = DateTimeOffset.UtcNow
            };

            var targetApps = RuleEngineService.ResolveTimerTargetApps(timer, State.Groups);
            if (preservedUsage < timer.LimitSeconds)
            {
                State.BlockedForToday.Remove(timerId);
                foreach (var app in targetApps)
                {
                    State.BlockedForToday.Remove(app);
                    _delayManager.ClearApp(app);
                }
            }
            else if (kwCfg?.BlockMode != KeywordBlockMode.KeywordOnly)
            {
                State.BlockedForToday[timerId] = DateTime.Now.ToString("O");
            }

            _notificationTracker.ResetForTimer(timerId);
            _stateRepository.SaveState(State);
            AppendLog(
                $"{targetName} limit saved ({KeywordMatcherService.FormatBudgetDuration(timer.LimitSeconds)})",
                ActivityStatusKind.Settings);
            RaiseStateUpdated();
            return timerId;
        }
    }

    public string AddOrUpdateTimer(
        string appName,
        int limitSeconds,
        bool includePreviousUsage,
        TimerScheduleType scheduleType = TimerScheduleType.EveryDay,
        IReadOnlyCollection<DayOfWeek>? activeDays = null,
        DateOnly? specificDate = null)
    {
        return SaveActiveLimit(new ActiveLimitSaveRequest(
            ExistingTimerId: null,
            TargetType: TimerTargetType.App,
            AppName: appName,
            GroupId: null,
            LimitSeconds: limitSeconds,
            IncludePreviousUsage: includePreviousUsage,
            ScheduleType: scheduleType,
            ActiveDays: activeDays,
            SpecificDate: specificDate,
            KeywordRule: null,
            BackgroundEnabled: false));
    }

    public void RemoveTimer(string timerId)
    {
        string? removedName = null;
        lock (_stateLock)
        {
            if (State.Timers.TryGetValue(timerId, out var timer))
            {
                removedName = timer.AppName;
                State.Timers.Remove(timerId);
                State.TimerUsage.Remove(timerId);
                State.KeywordRulesByTimer.Remove(timerId);
                State.BackgroundConfigsByTimer.Remove(timerId);
                State.BlockedForToday.Remove(timerId);
                if (!State.Timers.Values.Any(t => string.Equals(t.AppName, timer.AppName, StringComparison.OrdinalIgnoreCase)))
                {
                    State.BlockedForToday.Remove(timer.AppName);
                    _delayManager.ClearApp(timer.AppName);
                }
                _notificationTracker.ResetForTimer(timerId);
                _stateRepository.SaveState(State);
            }
        }

        if (removedName is not null)
        {
            AppendLog($"{removedName} time limit removed", ActivityStatusKind.Settings);
            RaiseStateUpdated();
        }
    }

    public int ClearExpiredTimers()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var removedCount = 0;

        lock (_stateLock)
        {
            var expiredTimers = State.Timers.Values
                .Where(t => _scheduleEvaluator.IsTimerExpired(t, today))
                .ToList();

            foreach (var timer in expiredTimers)
            {
                State.Timers.Remove(timer.Id);
                State.TimerUsage.Remove(timer.Id);
                State.KeywordRulesByTimer.Remove(timer.Id);
                State.BackgroundConfigsByTimer.Remove(timer.Id);
                State.BlockedForToday.Remove(timer.Id);
                if (!State.Timers.Values.Any(t => string.Equals(t.AppName, timer.AppName, StringComparison.OrdinalIgnoreCase)))
                {
                    State.BlockedForToday.Remove(timer.AppName);
                    _delayManager.ClearApp(timer.AppName);
                }
                _notificationTracker.ResetForTimer(timer.Id);
                removedCount++;
            }

            if (removedCount > 0)
            {
                _stateRepository.SaveState(State);
            }
        }

        if (removedCount > 0)
        {
            AppendLog($"Cleared {removedCount} expired time limit(s)", ActivityStatusKind.Settings);
            RaiseStateUpdated();
        }

        return removedCount;
    }

    public void SaveKeywordAndBackgroundRules(
        string timerId,
        KeywordRuleConfig keywordConfig,
        bool backgroundEnabled)
    {
        string? appName = null;
        lock (_stateLock)
        {
            State.KeywordRulesByTimer[timerId] = keywordConfig;
            State.BackgroundConfigsByTimer[timerId] = new BackgroundDetectionConfig { Enabled = backgroundEnabled };

            if (State.Timers.TryGetValue(timerId, out var timer))
            {
                appName = timer.AppName;
                timer.DisplayName = _keywordMatcher.BuildTimerDisplayName(
                    timer.AppName,
                    keywordConfig,
                    State.BackgroundConfigsByTimer[timerId]);
            }

            _stateRepository.SaveState(State);
        }

        if (appName is not null)
        {
            AppendLog($"Keyword rules updated for {appName}", ActivityStatusKind.Settings);
            RaiseStateUpdated();
        }
    }

    public void AddSchedules(IEnumerable<ScheduleBlock> blocks)
    {
        lock (_stateLock)
        {
            State.Schedules.AddRange(blocks);
            _stateRepository.SaveState(State);
        }

        AppendLog("New schedule rule created", ActivityStatusKind.Settings);
        RaiseStateUpdated();
    }

    public void UpdateSingleSchedule(ScheduleBlock updated)
    {
        lock (_stateLock)
        {
            var idx = State.Schedules.FindIndex(s => s.Id == updated.Id);
            if (idx >= 0)
            {
                State.Schedules[idx] = updated;
                foreach (var app in _scheduleEvaluator.ResolveScheduleTargets(updated, State.Groups))
                {
                    var key = BuildScheduleUsageKey(updated.Id, app);
                    _notificationTracker.ResetForTimer($"sched:{key}");
                }
                _stateRepository.SaveState(State);
            }
        }

        AppendLog("Schedule rule updated", ActivityStatusKind.Settings);
        RaiseStateUpdated();
    }

    public void DeleteSchedule(string id, bool deleteEntireRecurringSeries)
    {
        lock (_stateLock)
        {
            var target = State.Schedules.FirstOrDefault(s => s.Id == id);
            if (target is null) return;

            if (deleteEntireRecurringSeries && !string.IsNullOrWhiteSpace(target.RecurringGroupId))
            {
                var idsToRemove = State.Schedules
                    .Where(s => string.Equals(s.RecurringGroupId, target.RecurringGroupId, StringComparison.Ordinal))
                    .Select(s => s.Id)
                    .ToHashSet(StringComparer.Ordinal);
                State.Schedules.RemoveAll(s => idsToRemove.Contains(s.Id));
                foreach (var schedId in idsToRemove)
                {
                    CleanupScheduleUsage(schedId);
                }
            }
            else
            {
                State.Schedules.RemoveAll(s => s.Id == id);
                CleanupScheduleUsage(id);
            }

            _stateRepository.SaveState(State);
        }

        AppendLog("Schedule rule deleted", ActivityStatusKind.Settings);
        RaiseStateUpdated();
    }

    private void CleanupScheduleUsage(string scheduleId)
    {
        var prefix = $"{scheduleId}:";
        foreach (var k in State.ScheduleLimitUsage.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList())
        {
            State.ScheduleLimitUsage.Remove(k);
            _notificationTracker.ResetForTimer($"sched:{k}");
        }
    }

    public void ClearActivityLogs()
    {
        RunOnUi(() =>
        {
            ActivityLogs.Clear();
            LogsChanged?.Invoke(this, EventArgs.Empty);
        });
    }

    public IReadOnlyList<string> GetKnownTrackedAndRunningApps()
    {
        var cachedRunning = Volatile.Read(ref _cachedRunningAppNames);
        var runningSource = cachedRunning.Count > 0 ? cachedRunning : _processMonitor.GetRunningAppNames();
        var all = new HashSet<string>(runningSource, StringComparer.OrdinalIgnoreCase);
        lock (_stateLock)
        {
            foreach (var app in State.AppUsage.Keys) all.Add(app);
            foreach (var t in State.Timers.Values.Where(t => t.TargetType == TimerTargetType.App)) all.Add(t.AppName);
            foreach (var grp in State.Groups.Values)
            {
                foreach (var app in grp.AppNames) all.Add(app);
            }
        }

        return all
            .Where(a => !_keywordMatcher.IsProtectedSelfProgram(a))
            .OrderBy(a => a, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public void PrepareCleanShutdown()
    {
        AppDiagnosticLogService.RecordBreadcrumb("App", "PrepareCleanShutdown", persistMarker: false);
        AppDiagnosticLogService.LogInfo("App", "TimeFence shutting down cleanly");
        AppDiagnosticLogService.MarkSessionCleanExit();

        lock (_stateLock)
        {
            _stateRepository.SaveState(State);
            _cryptoSettings.SaveSettings(Settings);
        }

        _watchdogClient.StopCleanly();
    }

    private async Task MonitorLoopAsync(CancellationToken ct)
    {
        while (_monitorTimer is not null && await _monitorTimer.WaitForNextTickAsync(ct))
        {
            try
            {
                await TickAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                var errUtc = DateTimeOffset.UtcNow;
                if ((errUtc - _lastLoopErrorLogUtc).TotalSeconds >= 10)
                {
                    _lastLoopErrorLogUtc = errUtc;
                    AppDiagnosticLogService.LogError("MonitorLoop", "Unhandled exception in monitoring tick", ex);
                }
            }
        }
    }

    private async Task TickAsync(CancellationToken ct)
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        CheckDailyReset(now);

        var isAfk = false;
        if (Settings.AfkEnabled)
        {
            var idle = _processMonitor.GetUserIdleDuration();
            isAfk = idle.TotalSeconds >= Settings.AfkTimeoutSeconds;
        }
        IsAfkPaused = isAfk;

        var foreground = _processMonitor.GetForegroundWindowSnapshot();
        var allWindows = _processMonitor.EnumerateVisibleWindowsAndProcesses();

        var latestRunningNames = allWindows
            .Select(w => w.ProcessName)
            .Where(n => !string.IsNullOrWhiteSpace(n) && !_keywordMatcher.IsProtectedSelfProgram(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        Volatile.Write(ref _cachedRunningAppNames, latestRunningNames);

        if (foreground is not null && !string.Equals(LastForegroundApp, foreground.ProcessName, StringComparison.OrdinalIgnoreCase))
        {
            LastForegroundApp = foreground.ProcessName;
            AppendLog($"{foreground.ProcessName} focused", ActivityStatusKind.Monitoring);
        }

        var browsersWithBackgroundDetection = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var browsersNeedingNonForegroundUrl = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        lock (_stateLock)
        {
            foreach (var timer in State.Timers.Values)
            {
                if (!_scheduleEvaluator.IsTimerActiveOnDate(timer, today))
                {
                    continue;
                }

                State.KeywordRulesByTimer.TryGetValue(timer.Id, out var kwCfg);
                State.BackgroundConfigsByTimer.TryGetValue(timer.Id, out var bgCfg);
                var hasBg = bgCfg?.Enabled == true;

                State.TimerUsage.TryGetValue(timer.Id, out var timerUsage);
                var isExhausted = State.BlockedForToday.ContainsKey(timer.Id) ||
                                  (timerUsage?.TotalSeconds ?? 0) >= timer.LimitSeconds;

                foreach (var targetApp in RuleEngineService.ResolveTimerTargetApps(timer, State.Groups))
                {
                    if (!UsageStatisticsService.IsBrowserProcess(targetApp))
                    {
                        continue;
                    }

                    if (hasBg)
                    {
                        browsersWithBackgroundDetection.Add(targetApp);
                        browsersNeedingNonForegroundUrl.Add(targetApp);
                        continue;
                    }

                    if (isExhausted)
                    {
                        KeywordRuleConfig? effectiveKw = kwCfg;
                        if (timer.TargetType == TimerTargetType.Group &&
                            !string.IsNullOrWhiteSpace(timer.GroupId) &&
                            State.Groups.TryGetValue(timer.GroupId, out var grp) &&
                            grp.MemberKeywordRules.TryGetValue(targetApp, out var memberKw) &&
                            memberKw.Enabled)
                        {
                            effectiveKw = memberKw;
                        }

                        if (effectiveKw?.BlockMode == KeywordBlockMode.KeywordOnly)
                        {
                            browsersNeedingNonForegroundUrl.Add(targetApp);
                        }
                    }
                }
            }

            foreach (var sched in _scheduleEvaluator.GetActiveBlocksAt(State.Schedules, now))
            {
                foreach (var target in _scheduleEvaluator.ResolveScheduleTargetRules(sched, State.Groups))
                {
                    if (ScheduleEvaluatorService.HasActiveKeywords(target.KeywordRule) &&
                        UsageStatisticsService.IsBrowserProcess(target.AppName))
                    {
                        browsersNeedingNonForegroundUrl.Add(target.AppName);
                    }
                }
            }
        }

        var browserInspections = new Dictionary<nint, BrowserInspectionResult>();
        if (!isAfk && foreground is not null && foreground.Hwnd != nint.Zero &&
            UsageStatisticsService.IsBrowserProcess(foreground.ProcessName))
        {
            var includeTabs = browsersWithBackgroundDetection.Contains(foreground.ProcessName);
            browserInspections[foreground.Hwnd] = _browserInspector.InspectBrowserWindow(
                foreground.ProcessName,
                foreground.Hwnd,
                includeOpenTabs: includeTabs);
        }

        foreach (var win in allWindows)
        {
            if (win.Hwnd == nint.Zero || browserInspections.ContainsKey(win.Hwnd)) continue;
            if (!browsersNeedingNonForegroundUrl.Contains(win.ProcessName)) continue;

            var includeTabs = browsersWithBackgroundDetection.Contains(win.ProcessName);
            browserInspections[win.Hwnd] = _browserInspector.InspectBrowserWindow(
                win.ProcessName,
                win.Hwnd,
                includeOpenTabs: includeTabs);
        }

        _browserInspector.PruneStaleHandles(
            allWindows.Where(w => w.Hwnd != nint.Zero).Select(w => w.Hwnd));

        ActiveWindowSnapshotLite? fgLite = null;
        if (foreground is not null)
        {
            browserInspections.TryGetValue(foreground.Hwnd, out var fgInfo);
            fgLite = new ActiveWindowSnapshotLite(
                foreground.ProcessName,
                foreground.ProcessId,
                foreground.WindowTitle,
                foreground.Hwnd,
                fgInfo?.ActiveUrl,
                fgInfo?.OpenTabTitles,
                foreground.ProcessPath);
        }

        var allWindowsLite = allWindows.Select(w =>
        {
            browserInspections.TryGetValue(w.Hwnd, out var info);
            return new ActiveWindowSnapshotLite(
                w.ProcessName,
                w.ProcessId,
                w.WindowTitle,
                w.Hwnd,
                info?.ActiveUrl,
                info?.OpenTabTitles,
                w.ProcessPath);
        }).ToList();

        var warningsToRaise = new List<TimeLimitWarningArgs>();
        var enforceTargets = new List<(RunningWindowInfo Target, bool CloseWholeProcess)>();

        lock (_stateLock)
        {
            // Track raw per-app & per-website usage when foreground & not AFK
            if (!isAfk && foreground is not null && !_keywordMatcher.IsProtectedSelfProgram(foreground.ProcessName))
            {
                if (!State.AppUsage.TryGetValue(foreground.ProcessName, out var appRec))
                {
                    appRec = new AppUsageRecord();
                    State.AppUsage[foreground.ProcessName] = appRec;
                }

                appRec.TotalSeconds += 1;
                appRec.LastUsed = DateTimeOffset.UtcNow;

                browserInspections.TryGetValue(foreground.Hwnd, out var fgInspection);
                UsageStatisticsService.RecordUsageTick(
                    State,
                    foreground.ProcessName,
                    foreground.WindowTitle,
                    now,
                    1.0,
                    fgInspection?.ActiveUrl);
            }

            var scheduledFullBlockedApps = _scheduleEvaluator.GetAppsBlockedAt(State.Schedules, now, State.Groups);
            var triggeredScheduleWholeBlockedApps = new HashSet<string>(scheduledFullBlockedApps, StringComparer.OrdinalIgnoreCase);
            foreach (var sched in _scheduleEvaluator.GetActiveBlocksAt(State.Schedules, now))
            {
                if (sched.RuleMode != ScheduleRuleMode.FullBlock) continue;
                foreach (var target in _scheduleEvaluator.ResolveScheduleTargetRules(sched, State.Groups))
                {
                    if (_keywordMatcher.IsProtectedSelfProgram(target.AppName) ||
                        !ScheduleEvaluatorService.HasActiveKeywords(target.KeywordRule) ||
                        target.KeywordRule!.BlockMode == KeywordBlockMode.KeywordOnly)
                    {
                        continue;
                    }

                    if (allWindowsLite.Any(w =>
                            string.Equals(w.ProcessName, target.AppName, StringComparison.OrdinalIgnoreCase) &&
                            _keywordMatcher.ShouldTrackTimer(target.KeywordRule, w.WindowTitle, w.ActiveUrl, additionalTargets: null)))
                    {
                        triggeredScheduleWholeBlockedApps.Add(target.AppName);
                    }
                }
            }

            var activeTimeLimitBlocks = _scheduleEvaluator.GetActiveTimeLimitBlocksAt(State.Schedules, now);
            var scheduledLimitExceededApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var sched in activeTimeLimitBlocks)
            {
                var targetsByApp = _scheduleEvaluator.ResolveScheduleTargetRules(sched, State.Groups)
                    .GroupBy(t => t.AppName, StringComparer.OrdinalIgnoreCase);

                foreach (var appGroup in targetsByApp)
                {
                    var appName = appGroup.Key;
                    if (_keywordMatcher.IsProtectedSelfProgram(appName)) continue;

                    var running = allWindows
                        .Where(w => string.Equals(w.ProcessName, appName, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    if (running.Count == 0) continue;

                    var rulesForApp = appGroup.Select(t => t.KeywordRule).ToList();
                    var key = BuildScheduleUsageKey(sched.Id, appName);
                    if (!State.ScheduleLimitUsage.TryGetValue(key, out var schedUsage))
                    {
                        schedUsage = new TimerUsageState { TotalSeconds = 0 };
                        State.ScheduleLimitUsage[key] = schedUsage;
                    }

                    var isForegroundTarget = !isAfk && fgLite is not null &&
                        string.Equals(fgLite.ProcessName, appName, StringComparison.OrdinalIgnoreCase) &&
                        rulesForApp.Any(rule =>
                            !ScheduleEvaluatorService.HasActiveKeywords(rule) ||
                            _keywordMatcher.ShouldTrackTimer(rule, fgLite.WindowTitle, fgLite.ActiveUrl, additionalTargets: null));

                    if (isForegroundTarget && !triggeredScheduleWholeBlockedApps.Contains(appName) && schedUsage.TotalSeconds < sched.TimeLimitSeconds)
                    {
                        schedUsage.TotalSeconds += 1;
                        schedUsage.LastUpdate = DateTimeOffset.UtcNow;

                        var warn = _notificationTracker.CheckThreshold(
                            $"sched:{key}",
                            appName,
                            schedUsage.TotalSeconds,
                            sched.TimeLimitSeconds,
                            Settings.NotificationsEnabled,
                            Settings.NotificationTimesMinutes);

                        if (warn is not null)
                        {
                            warningsToRaise.Add(new TimeLimitWarningArgs(appName, warn.MinutesRemaining));
                            AppendLog(
                                $"{appName} reached scheduled warning threshold ({warn.MinutesRemaining} min left)",
                                ActivityStatusKind.WarningShown);
                        }

                        if (schedUsage.TotalSeconds >= sched.TimeLimitSeconds)
                        {
                            AppendLog($"{appName} blocked (scheduled time limit reached)", ActivityStatusKind.Blocked);
                        }
                    }

                    if (schedUsage.TotalSeconds >= sched.TimeLimitSeconds &&
                        rulesForApp.Any(rule =>
                            !ScheduleEvaluatorService.HasActiveKeywords(rule) ||
                            rule!.BlockMode != KeywordBlockMode.KeywordOnly))
                    {
                        scheduledLimitExceededApps.Add(appName);
                    }
                }
            }

            var explicitlyBlockedApps = new HashSet<string>(triggeredScheduleWholeBlockedApps, StringComparer.OrdinalIgnoreCase);
            foreach (var a in scheduledLimitExceededApps) explicitlyBlockedApps.Add(a);

            // Advance each active dashboard limit (single app or combined group) at most once per tick
            foreach (var timer in State.Timers.Values.ToList())
            {
                if (!_scheduleEvaluator.IsTimerActiveOnDate(timer, today))
                {
                    continue;
                }

                State.KeywordRulesByTimer.TryGetValue(timer.Id, out var kwRule);
                State.BackgroundConfigsByTimer.TryGetValue(timer.Id, out var bgRule);

                if (!State.TimerUsage.TryGetValue(timer.Id, out var usage))
                {
                    usage = new TimerUsageState();
                    State.TimerUsage[timer.Id] = usage;
                }

                var isAlreadyExceeded = State.BlockedForToday.ContainsKey(timer.Id) ||
                                        usage.TotalSeconds >= timer.LimitSeconds;

                if (isAlreadyExceeded)
                {
                    continue;
                }

                if (_ruleEngine.ShouldIncrementTimerOnTick(
                        timer,
                        State.Groups,
                        kwRule,
                        bgRule,
                        fgLite,
                        allWindowsLite,
                        isAfk,
                        explicitlyBlockedApps))
                {
                    usage.TotalSeconds += 1;
                    usage.LastUpdate = DateTimeOffset.UtcNow;

                    var label = RuleEngineService.GetTimerLabel(timer, State.Groups);
                    var warning = _notificationTracker.CheckThreshold(
                        timer.Id,
                        label,
                        usage.TotalSeconds,
                        timer.LimitSeconds,
                        Settings.NotificationsEnabled,
                        Settings.NotificationTimesMinutes);

                    if (warning is not null)
                    {
                        warningsToRaise.Add(new TimeLimitWarningArgs(label, warning.MinutesRemaining));
                        AppendLog(
                            $"{label} reached warning threshold ({warning.MinutesRemaining} min left)",
                            ActivityStatusKind.WarningShown);
                    }

                    if (usage.TotalSeconds >= timer.LimitSeconds)
                    {
                        State.BlockedForToday[timer.Id] = DateTime.Now.ToString("O");
                        AppendLog(
                            $"{label} blocked (time limit reached)",
                            ActivityStatusKind.Blocked);
                    }
                }
            }

            // Deterministic precedence enforcement decision
            var decision = _ruleEngine.EvaluateEnforcement(
                State,
                now,
                allWindowsLite,
                scheduledLimitExceededApps);

            var runningAppsSet = allWindows.Select(w => w.ProcessName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var app in decision.CloseWholeProcessApps)
            {
                if (!runningAppsSet.Contains(app))
                {
                    _delayManager.ClearApp(app);
                    continue;
                }

                if (_delayManager.TryAllowDuringGracePeriod(app, out _))
                {
                    continue;
                }

                foreach (var w in allWindows.Where(win => string.Equals(win.ProcessName, app, StringComparison.OrdinalIgnoreCase)))
                {
                    enforceTargets.Add((w, CloseWholeProcess: true));
                }

                var nowUtc = DateTimeOffset.UtcNow;
                if (!_lastScheduleLogUtc.TryGetValue(app, out var lastLogged) ||
                    (nowUtc - lastLogged).TotalSeconds >= 30)
                {
                    _lastScheduleLogUtc[app] = nowUtc;
                    AppendLog($"{app} closed by active rule", ActivityStatusKind.Blocked);
                }
            }

            foreach (var (app, hwnds) in decision.CloseSpecificWindowsByApp)
            {
                if (decision.CloseWholeProcessApps.Contains(app)) continue;
                if (_delayManager.TryAllowDuringGracePeriod(app, out _)) continue;

                foreach (var w in allWindows.Where(win =>
                             string.Equals(win.ProcessName, app, StringComparison.OrdinalIgnoreCase) &&
                             hwnds.Contains(win.Hwnd)))
                {
                    enforceTargets.Add((w, CloseWholeProcess: false));
                }
            }

            if ((DateTimeOffset.UtcNow - _lastPersistUtc).TotalSeconds >= 15)
            {
                _stateRepository.SaveState(State);
                _lastPersistUtc = DateTimeOffset.UtcNow;
            }
        }

        var killedPids = new HashSet<int>();
        foreach (var (target, closeWhole) in enforceTargets)
        {
            if (closeWhole)
            {
                if (killedPids.Add(target.ProcessId))
                {
                    await _processMonitor.CloseProcessGracefullyOrKillAsync(target.ProcessId, target.ProcessName, ct);
                }
            }
            else
            {
                _processMonitor.CloseSpecificWindow(target.Hwnd, target.ProcessName);
            }
        }

        foreach (var warning in warningsToRaise)
        {
            TriggerWarningFeedback(warning);
        }

        RaiseStateUpdated();
    }

    private static string BuildScheduleUsageKey(string scheduleId, string appName) =>
        $"{scheduleId}:{appName.Trim().ToLowerInvariant()}";

    private void CheckDailyReset(DateTime localNow)
    {
        bool didReset;
        lock (_stateLock)
        {
            didReset = ApplyDailyResetIfDueLocked(localNow, forceSaveOnBaselineInit: false);
        }

        if (didReset)
        {
            AppendLog("Daily usage counters reset", ActivityStatusKind.System);
        }
    }

    private bool ApplyDailyResetIfDueLocked(DateTime localNow, bool forceSaveOnBaselineInit)
    {
        var outcome = RuleEngineService.EvaluateAndApplyDailyReset(State, Settings, localNow);
        if (outcome == DailyResetEvaluationResult.ResetApplied)
        {
            _delayManager.ClearAll();
            _notificationTracker.ResetAll();
            _lastScheduleLogUtc.Clear();
            _stateRepository.SaveState(State);
            return true;
        }

        if (outcome == DailyResetEvaluationResult.BaselineInitialized && forceSaveOnBaselineInit)
        {
            _stateRepository.SaveState(State);
        }

        return false;
    }

    private void TriggerWarningFeedback(TimeLimitWarningArgs args)
    {
        if (Settings.SoundEnabled)
        {
            PlayWarningSound();
        }

        if (Settings.WarningWidgetEnabled)
        {
            RunOnUi(() => WarningTriggered?.Invoke(this, args));
        }
    }

    private void PlayWarningSound()
    {
        try
        {
            if (_isDisposed) return;

            var now = DateTimeOffset.UtcNow;
            lock (_audioLock)
            {
                if (_isDisposed || (now - _lastSoundPlayedUtc).TotalMilliseconds < 1500)
                {
                    return;
                }
                _lastSoundPlayedUtc = now;

                var path = Path.Combine(AppContext.BaseDirectory, "sounds", "notification_sound.mp3");
                if (!File.Exists(path)) return;

                _soundPlayer ??= new MediaPlayer();
                _soundPlayer.Source = MediaSource.CreateFromUri(new Uri(path));
                _soundPlayer.Play();
            }
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogWarning("MonitorAudio", "Failed playing warning sound", ex);
        }
    }

    public void AppendLog(string message, ActivityStatusKind status)
    {
        if (_isDisposed) return;

        var entry = new ActivityLogEntry
        {
            Timestamp = DateTimeOffset.Now,
            Message = message,
            Status = status
        };

        RunOnUi(() =>
        {
            ActivityLogs.Insert(0, entry);
            while (ActivityLogs.Count > 400)
            {
                ActivityLogs.RemoveAt(ActivityLogs.Count - 1);
            }

            LogsChanged?.Invoke(this, EventArgs.Empty);
        });
    }

    private void RaiseStateUpdated()
    {
        if (_isDisposed) return;
        Interlocked.Increment(ref _stateVersion);
        RunOnUi(() => StateUpdated?.Invoke(this, EventArgs.Empty));
    }

    private void RunOnUi(Action action)
    {
        if (_isDisposed) return;

        void InvokeSafely()
        {
            if (_isDisposed) return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                AppDiagnosticLogService.LogError("Coordinator.UI", "Unhandled exception in UI-dispatched callback", ex);
            }
        }

        if (_uiDispatcher is null || _uiDispatcher.HasThreadAccess)
        {
            InvokeSafely();
        }
        else
        {
            _uiDispatcher.TryEnqueue(InvokeSafely);
        }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        IsMonitoringActive = false;

        _cts?.Cancel();
        _monitorTimer?.Dispose();
        _cts?.Dispose();

        lock (_audioLock)
        {
            _soundPlayer?.Dispose();
            _soundPlayer = null;
        }

        _browserInspector.Dispose();
        _inputHook.Dispose();
        _watchdogClient.Dispose();
    }
}
