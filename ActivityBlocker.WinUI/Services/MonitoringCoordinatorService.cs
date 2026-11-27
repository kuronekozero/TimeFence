using System.Collections.ObjectModel;
using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using Microsoft.UI.Dispatching;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace ActivityBlocker.WinUI.Services;

public sealed record TimeLimitWarningArgs(string AppName, int MinutesRemaining);

public sealed class MonitoringCoordinatorService : IDisposable
{
    private readonly StateRepositoryService _stateRepository;
    private readonly CryptoSettingsService _cryptoSettings;
    private readonly ProcessMonitorService _processMonitor;
    private readonly BrowserInspectorService _browserInspector;
    private readonly KeywordMatcherService _keywordMatcher;
    private readonly ScheduleEvaluatorService _scheduleEvaluator;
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
    private DateOnly _lastDailyResetDate;
    private DateTimeOffset _lastPersistUtc = DateTimeOffset.UtcNow;
    private readonly Dictionary<string, DateTimeOffset> _lastScheduleLogUtc = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _stateLock = new();

    public PersistedAppState State { get; private set; }
    public AppSettings Settings { get; private set; }
    public ObservableCollection<ActivityLogEntry> ActivityLogs { get; } = new();
    public DateTimeOffset SessionStarted { get; } = DateTimeOffset.Now;
    public bool IsMonitoringActive { get; private set; }
    public bool IsAfkPaused { get; private set; }
    public string? LastForegroundApp { get; private set; }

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

        var today = DateOnly.FromDateTime(DateTime.Now);
        if (!string.IsNullOrWhiteSpace(State.LastDailyResetDate) &&
            DateOnly.TryParse(State.LastDailyResetDate, out var parsedResetDate))
        {
            _lastDailyResetDate = parsedResetDate;
        }
        else
        {
            _lastDailyResetDate = today;
            State.LastDailyResetDate = today.ToString("yyyy-MM-dd");
        }

        CheckDailyReset(DateTime.Now);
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
        IsMonitoringActive = true;

        _cts = new CancellationTokenSource();
        _monitorTimer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        _ = Task.Run(() => MonitorLoopAsync(_cts.Token));
    }

    public void UpdateSettings(AppSettings updated)
    {
        var watchdogAttempted = false;
        var watchdogConnected = false;

        lock (_stateLock)
        {
            var previousWatchdog = Settings.WatchdogEnabled;
            Settings = updated;
            _cryptoSettings.SaveSettings(Settings);
            _delayManager.Configure(Settings.DelayEnabled, Settings.DelayDurationSeconds);
            _startupRegistry.SetEnabled(Settings.StartWithWindows);
            _themeService.SetDarkMode(Settings.DarkModeEnabled);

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

    public string ExportConfigurationJson()
    {
        lock (_stateLock)
        {
            return _backupService.ExportJson(Settings, State);
        }
    }

    public bool TryImportConfigurationJson(string json, out string? error)
    {
        if (!_backupService.TryImportJson(json, out var package, out error) || package is null)
        {
            return false;
        }

        lock (_stateLock)
        {
            Settings = package.Settings;
            State = new PersistedAppState
            {
                Timers = package.Timers,
                KeywordRulesByTimer = package.KeywordRulesByTimer,
                BackgroundConfigsByTimer = package.BackgroundConfigsByTimer,
                Schedules = package.Schedules,
                AppUsage = State.AppUsage,
                DailyHistory = State.DailyHistory,
                LastDailyResetDate = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd")
            };

            _delayManager.ClearAll();
            _delayManager.Configure(Settings.DelayEnabled, Settings.DelayDurationSeconds);
            _notificationTracker.ResetAll();
            _startupRegistry.SetEnabled(Settings.StartWithWindows);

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
        AppendLog("Configuration imported from backup", ActivityStatusKind.Settings);
        RaiseStateUpdated();
        return true;
    }

    public Dictionary<string, DailyUsageSnapshot> GetDailyHistorySnapshot()
    {
        lock (_stateLock)
        {
            return new Dictionary<string, DailyUsageSnapshot>(State.DailyHistory, StringComparer.Ordinal);
        }
    }

    public string QuickAddSiteKeywordLimit(string browserApp, string site, int limitSeconds = 1800)
    {
        var normalizedApp = string.IsNullOrWhiteSpace(browserApp) ? "chrome.exe" : browserApp.Trim();
        var cleanSite = site.Trim().ToLowerInvariant();
        var baseName = System.Text.RegularExpressions.Regex.Replace(cleanSite, @"\.[a-z.]+$", string.Empty);
        var keywords = new List<string> { cleanSite };
        if (!string.IsNullOrWhiteSpace(baseName) && !string.Equals(baseName, cleanSite, StringComparison.OrdinalIgnoreCase))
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
        var bgConfig = new BackgroundDetectionConfig { Enabled = false };
        var timerId = Guid.NewGuid().ToString();

        lock (_stateLock)
        {
            var timer = new AppTimer
            {
                Id = timerId,
                AppName = normalizedApp,
                LimitSeconds = Math.Max(60, limitSeconds),
                UsageOffsetSeconds = 0,
                DisplayName = _keywordMatcher.BuildTimerDisplayName(normalizedApp, kwConfig, bgConfig),
                ScheduleType = TimerScheduleType.EveryDay,
                ActiveDays = new List<DayOfWeek>
                {
                    DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
                    DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
                }
            };

            State.Timers[timerId] = timer;
            State.TimerUsage[timerId] = new TimerUsageState
            {
                TotalSeconds = 0,
                LastUpdate = DateTimeOffset.UtcNow
            };
            State.KeywordRulesByTimer[timerId] = kwConfig;
            State.BackgroundConfigsByTimer[timerId] = bgConfig;
            _stateRepository.SaveState(State);
        }

        AppendLog($"Site limit set for {cleanSite} ({normalizedApp})", ActivityStatusKind.Settings);
        RaiseStateUpdated();
        return timerId;
    }

    public string AddOrUpdateTimer(
        string appName,
        int limitSeconds,
        bool includePreviousUsage,
        TimerScheduleType scheduleType = TimerScheduleType.EveryDay,
        IReadOnlyCollection<DayOfWeek>? activeDays = null,
        DateOnly? specificDate = null)
    {
        var normalizedApp = appName.Trim();
        var normalizedDays = scheduleType == TimerScheduleType.DaysOfWeek
            ? (activeDays ?? Array.Empty<DayOfWeek>()).Distinct().OrderBy(d => d == DayOfWeek.Sunday ? 7 : (int)d).ToList()
            : new List<DayOfWeek>();
        var normalizedDate = scheduleType == TimerScheduleType.SpecificDate ? specificDate : null;

        lock (_stateLock)
        {
            var existingEntry = State.Timers.Values.FirstOrDefault(t =>
                string.Equals(t.AppName, normalizedApp, StringComparison.OrdinalIgnoreCase) &&
                t.ScheduleType == scheduleType &&
                (scheduleType != TimerScheduleType.SpecificDate || t.SpecificDate == normalizedDate) &&
                (scheduleType != TimerScheduleType.DaysOfWeek ||
                    (t.ActiveDays ?? new List<DayOfWeek>()).OrderBy(x => x).SequenceEqual(normalizedDays.OrderBy(x => x))));

            var timerId = existingEntry?.Id ?? Guid.NewGuid().ToString();
            var previousSeconds = includePreviousUsage &&
                                  State.AppUsage.TryGetValue(normalizedApp, out var rec)
                ? rec.TotalSeconds
                : 0;

            State.KeywordRulesByTimer.TryGetValue(timerId, out var kwCfg);
            State.BackgroundConfigsByTimer.TryGetValue(timerId, out var bgCfg);

            var timer = new AppTimer
            {
                Id = timerId,
                AppName = normalizedApp,
                LimitSeconds = limitSeconds,
                UsageOffsetSeconds = 0,
                DisplayName = _keywordMatcher.BuildTimerDisplayName(normalizedApp, kwCfg, bgCfg),
                ScheduleType = scheduleType,
                ActiveDays = normalizedDays,
                SpecificDate = normalizedDate
            };

            State.Timers[timerId] = timer;
            State.TimerUsage[timerId] = new TimerUsageState
            {
                TotalSeconds = previousSeconds,
                LastUpdate = DateTimeOffset.UtcNow
            };

            if (previousSeconds < limitSeconds)
            {
                State.BlockedForToday.Remove(timerId);
                State.BlockedForToday.Remove(normalizedApp);
                _delayManager.ClearApp(normalizedApp);
            }

            _notificationTracker.ResetForTimer(timerId);
            _stateRepository.SaveState(State);
            AppendLog(
                $"{normalizedApp} limit updated to {KeywordMatcherService.FormatBudgetDuration(limitSeconds)}",
                ActivityStatusKind.Settings);
            RaiseStateUpdated();
            return timerId;
        }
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
                foreach (var app in updated.AppNames)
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
        var all = new HashSet<string>(_processMonitor.GetRunningAppNames(), StringComparer.OrdinalIgnoreCase);
        lock (_stateLock)
        {
            foreach (var app in State.AppUsage.Keys) all.Add(app);
            foreach (var t in State.Timers.Values) all.Add(t.AppName);
        }

        return all
            .Where(a => !_keywordMatcher.IsProtectedSelfProgram(a))
            .OrderBy(a => a, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public void PrepareCleanShutdown()
    {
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
            catch
            {
                // Keep monitoring loop resilient
            }
        }
    }

    private async Task TickAsync(CancellationToken ct)
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        CheckDailyReset(now);

        // 1. Check AFK
        var isAfk = false;
        if (Settings.AfkEnabled)
        {
            var idle = _processMonitor.GetUserIdleDuration();
            isAfk = idle.TotalSeconds >= Settings.AfkTimeoutSeconds;
        }
        IsAfkPaused = isAfk;

        // 2. Capture active foreground window & visible background processes
        var foreground = _processMonitor.GetForegroundWindowSnapshot();
        var allWindows = _processMonitor.EnumerateVisibleWindowsAndProcesses();

        if (foreground is not null && !string.Equals(LastForegroundApp, foreground.ProcessName, StringComparison.OrdinalIgnoreCase))
        {
            LastForegroundApp = foreground.ProcessName;
            AppendLog($"{foreground.ProcessName} focused", ActivityStatusKind.Monitoring);
        }

        // Snapshot which browser apps currently need deep UI Automation inspection (outside _stateLock)
        var browserInspectionTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var browsersWithBgOrKeywordRules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        lock (_stateLock)
        {
            foreach (var timer in State.Timers.Values)
            {
                if (!UsageStatisticsService.IsBrowserProcess(timer.AppName)) continue;
                State.KeywordRulesByTimer.TryGetValue(timer.Id, out var kwCfg);
                State.BackgroundConfigsByTimer.TryGetValue(timer.Id, out var bgCfg);
                if (bgCfg?.Enabled == true || kwCfg?.Enabled == true)
                {
                    browsersWithBgOrKeywordRules.Add(timer.AppName);
                }
                browserInspectionTargets.Add(timer.AppName);
            }
        }

        // Perform native UI Automation inspection outside _stateLock so busy browsers never block UI/state
        var browserInspections = new Dictionary<nint, BrowserInspectionResult>();
        if (!isAfk && foreground is not null && foreground.Hwnd != nint.Zero &&
            UsageStatisticsService.IsBrowserProcess(foreground.ProcessName))
        {
            var includeTabs = browsersWithBgOrKeywordRules.Contains(foreground.ProcessName);
            browserInspections[foreground.Hwnd] = _browserInspector.InspectBrowserWindow(
                foreground.ProcessName,
                foreground.Hwnd,
                includeOpenTabs: includeTabs);
        }

        foreach (var win in allWindows)
        {
            if (win.Hwnd == nint.Zero || browserInspections.ContainsKey(win.Hwnd)) continue;
            if (!browsersWithBgOrKeywordRules.Contains(win.ProcessName)) continue;

            browserInspections[win.Hwnd] = _browserInspector.InspectBrowserWindow(
                win.ProcessName,
                win.Hwnd,
                includeOpenTabs: true);
        }

        _browserInspector.PruneStaleHandles(
            allWindows.Where(w => w.Hwnd != nint.Zero).Select(w => w.Hwnd));

        var scheduledFullBlockedApps = _scheduleEvaluator.GetAppsBlockedAt(State.Schedules, now);
        var activeTimeLimitBlocks = _scheduleEvaluator.GetActiveTimeLimitBlocksAt(State.Schedules, now);
        var warningsToRaise = new List<TimeLimitWarningArgs>();
        var enforceTargets = new List<(RunningWindowInfo Target, bool CloseWholeProcess)>();
        var enforcedAppsByTimer = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        lock (_stateLock)
        {
            // Track raw per-app & per-website usage if foreground & not AFK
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

            // Evaluate scheduled time-limit windows first to determine which apps exceeded a window budget
            var scheduledLimitExceededApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var sched in activeTimeLimitBlocks)
            {
                foreach (var appName in sched.AppNames)
                {
                    if (_keywordMatcher.IsProtectedSelfProgram(appName)) continue;

                    var running = allWindows
                        .Where(w => string.Equals(w.ProcessName, appName, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    if (running.Count == 0) continue;

                    var key = BuildScheduleUsageKey(sched.Id, appName);
                    if (!State.ScheduleLimitUsage.TryGetValue(key, out var schedUsage))
                    {
                        schedUsage = new TimerUsageState { TotalSeconds = 0 };
                        State.ScheduleLimitUsage[key] = schedUsage;
                    }

                    var isForegroundTarget = !isAfk && foreground is not null &&
                        string.Equals(foreground.ProcessName, appName, StringComparison.OrdinalIgnoreCase);

                    if (isForegroundTarget && !scheduledFullBlockedApps.Contains(appName) && schedUsage.TotalSeconds < sched.TimeLimitSeconds)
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

                    if (schedUsage.TotalSeconds >= sched.TimeLimitSeconds)
                    {
                        scheduledLimitExceededApps.Add(appName);
                    }
                }
            }

            // Evaluate each active dashboard timer whose schedule applies today
            foreach (var timer in State.Timers.Values.ToList())
            {
                if (!_scheduleEvaluator.IsTimerActiveOnDate(timer, today))
                {
                    continue;
                }

                State.KeywordRulesByTimer.TryGetValue(timer.Id, out var kwRule);
                State.BackgroundConfigsByTimer.TryGetValue(timer.Id, out var bgRule);

                var matchingWindows = allWindows
                    .Where(w => string.Equals(w.ProcessName, timer.AppName, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (matchingWindows.Count == 0)
                {
                    _delayManager.ClearApp(timer.AppName);
                    continue;
                }

                var isScheduledBlock = scheduledFullBlockedApps.Contains(timer.AppName) ||
                                       scheduledLimitExceededApps.Contains(timer.AppName);
                var isLimitExceeded = State.BlockedForToday.ContainsKey(timer.Id) ||
                                      State.BlockedForToday.ContainsKey(timer.AppName);

                if (!isAfk && !isLimitExceeded && !isScheduledBlock)
                {
                    var shouldCount = false;
                    if (bgRule?.Enabled == true)
                    {
                        shouldCount = matchingWindows.Any(w =>
                        {
                            browserInspections.TryGetValue(w.Hwnd, out var info);
                            return _keywordMatcher.ShouldTrackTimer(
                                kwRule,
                                w.WindowTitle,
                                info?.ActiveUrl,
                                info?.OpenTabTitles);
                        });
                    }
                    else if (foreground is not null &&
                             string.Equals(foreground.ProcessName, timer.AppName, StringComparison.OrdinalIgnoreCase))
                    {
                        browserInspections.TryGetValue(foreground.Hwnd, out var fgInfo);
                        shouldCount = _keywordMatcher.ShouldTrackTimer(
                            kwRule,
                            foreground.WindowTitle,
                            fgInfo?.ActiveUrl,
                            fgInfo?.OpenTabTitles);
                    }

                    if (shouldCount)
                    {
                        if (!State.TimerUsage.TryGetValue(timer.Id, out var usage))
                        {
                            usage = new TimerUsageState();
                            State.TimerUsage[timer.Id] = usage;
                        }

                        usage.TotalSeconds += 1;
                        usage.LastUpdate = DateTimeOffset.UtcNow;

                        var warning = _notificationTracker.CheckThreshold(
                            timer.Id,
                            timer.AppName,
                            usage.TotalSeconds,
                            timer.LimitSeconds,
                            Settings.NotificationsEnabled,
                            Settings.NotificationTimesMinutes);

                        if (warning is not null)
                        {
                            warningsToRaise.Add(new TimeLimitWarningArgs(timer.AppName, warning.MinutesRemaining));
                            AppendLog(
                                $"{timer.AppName} reached warning threshold ({warning.MinutesRemaining} min left)",
                                ActivityStatusKind.WarningShown);
                        }

                        if (usage.TotalSeconds >= timer.LimitSeconds)
                        {
                            State.BlockedForToday[timer.Id] = DateTime.Now.ToString("O");
                            isLimitExceeded = true;
                            AppendLog($"{timer.AppName} blocked (time limit reached)", ActivityStatusKind.Blocked);
                        }
                    }
                }

                if (isLimitExceeded || isScheduledBlock)
                {
                    enforcedAppsByTimer.Add(timer.AppName);
                    if (_delayManager.TryAllowDuringGracePeriod(timer.AppName, out _))
                    {
                        continue;
                    }

                    if (isScheduledBlock || kwRule?.BlockMode != KeywordBlockMode.KeywordOnly)
                    {
                        foreach (var w in matchingWindows)
                        {
                            enforceTargets.Add((w, CloseWholeProcess: true));
                        }
                    }
                    else
                    {
                        var includeTabsForBlock = bgRule?.Enabled == true;
                        foreach (var w in matchingWindows.Where(win =>
                                 {
                                     browserInspections.TryGetValue(win.Hwnd, out var info);
                                     return _keywordMatcher.ShouldBlockApplicationNow(
                                         kwRule,
                                         win.WindowTitle,
                                         info?.ActiveUrl,
                                         includeTabsForBlock ? info?.OpenTabTitles : null);
                                 }))
                        {
                            enforceTargets.Add((w, CloseWholeProcess: false));
                        }
                    }
                }
            }

            // Enforce scheduled full-block or exceeded scheduled-time-limit apps not already enforced above
            var remainingScheduledApps = new HashSet<string>(scheduledFullBlockedApps, StringComparer.OrdinalIgnoreCase);
            foreach (var app in scheduledLimitExceededApps) remainingScheduledApps.Add(app);

            foreach (var appName in remainingScheduledApps)
            {
                if (enforcedAppsByTimer.Contains(appName))
                {
                    continue;
                }

                var running = allWindows
                    .Where(w => string.Equals(w.ProcessName, appName, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (running.Count == 0)
                {
                    _delayManager.ClearApp(appName);
                    continue;
                }

                if (_delayManager.TryAllowDuringGracePeriod(appName, out _))
                {
                    continue;
                }

                foreach (var w in running)
                {
                    enforceTargets.Add((w, CloseWholeProcess: true));
                }

                var nowUtc = DateTimeOffset.UtcNow;
                if (!_lastScheduleLogUtc.TryGetValue(appName, out var lastLogged) ||
                    (nowUtc - lastLogged).TotalSeconds >= 30)
                {
                    _lastScheduleLogUtc[appName] = nowUtc;
                    AppendLog($"{appName} blocked by schedule", ActivityStatusKind.Blocked);
                }
            }

            // Persist every 15 seconds cleanly
            if ((DateTimeOffset.UtcNow - _lastPersistUtc).TotalSeconds >= 15)
            {
                _stateRepository.SaveState(State);
                _lastPersistUtc = DateTimeOffset.UtcNow;
            }
        }

        // Perform Win32 process/window closures outside lock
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
        if (!Settings.DailyResetEnabled) return;

        var today = DateOnly.FromDateTime(localNow);
        if (today <= _lastDailyResetDate) return;

        var resetTimeToday = new TimeOnly(
            Math.Clamp(Settings.DailyResetHour, 0, 23),
            Math.Clamp(Settings.DailyResetMinute, 0, 59));

        var missedFullDay = _lastDailyResetDate < today.AddDays(-1);
        if (missedFullDay || TimeOnly.FromDateTime(localNow) >= resetTimeToday)
        {
            lock (_stateLock)
            {
                foreach (var key in State.TimerUsage.Keys.ToList())
                {
                    State.TimerUsage[key].TotalSeconds = 0;
                    State.TimerUsage[key].LastUpdate = DateTimeOffset.UtcNow;
                }

                State.ScheduleLimitUsage.Clear();
                State.BlockedForToday.Clear();
                _delayManager.ClearAll();
                _notificationTracker.ResetAll();
                _lastDailyResetDate = today;
                State.LastDailyResetDate = today.ToString("yyyy-MM-dd");
                _stateRepository.SaveState(State);
            }

            AppendLog("Daily usage counters reset", ActivityStatusKind.System);
        }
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
            var path = Path.Combine(AppContext.BaseDirectory, "sounds", "notification_sound.mp3");
            if (!File.Exists(path)) return;

            _soundPlayer ??= new MediaPlayer();
            _soundPlayer.Source = MediaSource.CreateFromUri(new Uri(path));
            _soundPlayer.Play();
        }
        catch
        {
            // Ignore audio device errors
        }
    }

    public void AppendLog(string message, ActivityStatusKind status)
    {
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
        RunOnUi(() => StateUpdated?.Invoke(this, EventArgs.Empty));
    }

    private void RunOnUi(Action action)
    {
        if (_uiDispatcher is null || _uiDispatcher.HasThreadAccess)
        {
            action();
        }
        else
        {
            _uiDispatcher.TryEnqueue(() => action());
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _monitorTimer?.Dispose();
        _cts?.Dispose();
        _soundPlayer?.Dispose();
        _inputHook.Dispose();
    }
}
