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
    private readonly KeywordMatcherService _keywordMatcher;
    private readonly ScheduleEvaluatorService _scheduleEvaluator;
    private readonly DelayManagerService _delayManager;
    private readonly NotificationTrackerService _notificationTracker;
    private readonly GlobalInputHookService _inputHook;
    private readonly StartupRegistryService _startupRegistry;
    private readonly WatchdogClientService _watchdogClient;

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
        KeywordMatcherService keywordMatcher,
        ScheduleEvaluatorService scheduleEvaluator,
        DelayManagerService delayManager,
        NotificationTrackerService notificationTracker,
        GlobalInputHookService inputHook,
        StartupRegistryService startupRegistry,
        WatchdogClientService watchdogClient)
    {
        _stateRepository = stateRepository;
        _cryptoSettings = cryptoSettings;
        _processMonitor = processMonitor;
        _keywordMatcher = keywordMatcher;
        _scheduleEvaluator = scheduleEvaluator;
        _delayManager = delayManager;
        _notificationTracker = notificationTracker;
        _inputHook = inputHook;
        _startupRegistry = startupRegistry;
        _watchdogClient = watchdogClient;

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

        AppendLog("ActivityBlocker started successfully", ActivityStatusKind.System);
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

    public string AddOrUpdateTimer(string appName, int limitSeconds, bool includePreviousUsage)
    {
        var normalizedApp = appName.Trim();
        lock (_stateLock)
        {
            var existingEntry = State.Timers.Values.FirstOrDefault(t =>
                string.Equals(t.AppName, normalizedApp, StringComparison.OrdinalIgnoreCase));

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
                DisplayName = _keywordMatcher.BuildTimerDisplayName(normalizedApp, kwCfg, bgCfg)
            };

            State.Timers[timerId] = timer;
            State.TimerUsage[timerId] = new TimerUsageState
            {
                TotalSeconds = previousSeconds,
                LastUpdate = DateTimeOffset.UtcNow
            };

            if (previousSeconds < limitSeconds)
            {
                State.BlockedForToday.Remove(normalizedApp);
                _delayManager.ClearApp(normalizedApp);
            }

            _notificationTracker.ResetForTimer(timerId);
            _stateRepository.SaveState(State);
            AppendLog(
                $"{normalizedApp} daily limit updated to {KeywordMatcherService.FormatBudgetDuration(limitSeconds)}",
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
                State.BlockedForToday.Remove(timer.AppName);
                _delayManager.ClearApp(timer.AppName);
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

        AppendLog("New blocking schedule created", ActivityStatusKind.Settings);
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
                _stateRepository.SaveState(State);
            }
        }

        AppendLog("Blocking schedule updated", ActivityStatusKind.Settings);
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
                State.Schedules.RemoveAll(s =>
                    string.Equals(s.RecurringGroupId, target.RecurringGroupId, StringComparison.Ordinal));
            }
            else
            {
                State.Schedules.RemoveAll(s => s.Id == id);
            }

            _stateRepository.SaveState(State);
        }

        AppendLog("Blocking schedule deleted", ActivityStatusKind.Settings);
        RaiseStateUpdated();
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

        var scheduledBlockedApps = _scheduleEvaluator.GetAppsBlockedAt(State.Schedules, now);
        var warningsToRaise = new List<TimeLimitWarningArgs>();
        var enforceTargets = new List<(RunningWindowInfo Target, bool CloseWholeProcess)>();

        lock (_stateLock)
        {
            // Track raw per-app usage if foreground & not AFK
            if (!isAfk && foreground is not null && !_keywordMatcher.IsProtectedSelfProgram(foreground.ProcessName))
            {
                if (!State.AppUsage.TryGetValue(foreground.ProcessName, out var appRec))
                {
                    appRec = new AppUsageRecord();
                    State.AppUsage[foreground.ProcessName] = appRec;
                }

                appRec.TotalSeconds += 1;
                appRec.LastUsed = DateTimeOffset.UtcNow;
            }

            // Evaluate each active timer
            foreach (var timer in State.Timers.Values.ToList())
            {
                State.KeywordRulesByTimer.TryGetValue(timer.Id, out var kwRule);
                State.BackgroundConfigsByTimer.TryGetValue(timer.Id, out var bgRule);

                var matchingWindows = allWindows
                    .Where(w => string.Equals(w.ProcessName, timer.AppName, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (matchingWindows.Count == 0)
                {
                    // Reset reopen delay once user closes app completely
                    _delayManager.ClearApp(timer.AppName);
                    continue;
                }

                var isScheduledBlock = scheduledBlockedApps.Contains(timer.AppName);
                var isLimitExceeded = State.BlockedForToday.ContainsKey(timer.AppName);

                if (!isAfk && !isLimitExceeded && !isScheduledBlock)
                {
                    var shouldCount = false;
                    if (bgRule?.Enabled == true)
                    {
                        shouldCount = matchingWindows.Any(w =>
                            _keywordMatcher.ShouldTrackTimer(kwRule, w.WindowTitle));
                    }
                    else if (foreground is not null &&
                             string.Equals(foreground.ProcessName, timer.AppName, StringComparison.OrdinalIgnoreCase))
                    {
                        shouldCount = _keywordMatcher.ShouldTrackTimer(kwRule, foreground.WindowTitle);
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
                            Settings.NotificationsEnabled && (Settings.WarningWidgetEnabled || Settings.SoundEnabled),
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
                            State.BlockedForToday[timer.AppName] = DateTime.Now.ToString("O");
                            isLimitExceeded = true;
                            AppendLog($"{timer.AppName} blocked (daily limit reached)", ActivityStatusKind.Blocked);
                        }
                    }
                }

                if (isLimitExceeded || isScheduledBlock)
                {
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
                        foreach (var w in matchingWindows.Where(win =>
                                     _keywordMatcher.ShouldBlockApplicationNow(kwRule, win.WindowTitle)))
                        {
                            enforceTargets.Add((w, CloseWholeProcess: false));
                        }
                    }
                }
            }

            // Enforce scheduled-only apps that do not have a timer row
            foreach (var appName in scheduledBlockedApps)
            {
                if (State.Timers.Values.Any(t => string.Equals(t.AppName, appName, StringComparison.OrdinalIgnoreCase)))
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

    public string ExportConfigurationJson()
    {
        lock (_stateLock)
        {
            return _stateRepository.ExportBackupJson(State, Settings);
        }
    }

    public bool TryImportConfigurationJson(string json, out string? error)
    {
        if (!_stateRepository.TryImportBackupJson(json, out var bundle, out error) || bundle is null)
        {
            return false;
        }

        var importedSettings = bundle.Settings;
        var watchdogAttempted = false;
        var watchdogConnected = false;

        lock (_stateLock)
        {
            var previousWatchdog = Settings.WatchdogEnabled;
            // Preserve current password hash if backup didn't include one when password was enabled
            if (importedSettings.PasswordEnabled && string.IsNullOrWhiteSpace(importedSettings.HashedPassword))
            {
                importedSettings.PasswordEnabled = false;
                importedSettings.HashedPassword = null;
            }

            Settings = importedSettings;
            _cryptoSettings.SaveSettings(Settings);
            _delayManager.Configure(Settings.DelayEnabled, Settings.DelayDurationSeconds);
            _startupRegistry.SetEnabled(Settings.StartWithWindows);

            State.Timers.Clear();
            State.TimerUsage.Clear();
            State.KeywordRulesByTimer.Clear();
            State.BackgroundConfigsByTimer.Clear();
            State.Schedules.Clear();
            State.BlockedForToday.Clear();

            foreach (var (id, timer) in bundle.Timers)
            {
                State.Timers[id] = timer;
                State.TimerUsage[id] = new TimerUsageState
                {
                    TotalSeconds = 0,
                    LastUpdate = DateTimeOffset.UtcNow
                };
            }

            foreach (var (id, kw) in bundle.KeywordRulesByTimer)
            {
                State.KeywordRulesByTimer[id] = kw;
            }

            foreach (var (id, bg) in bundle.BackgroundConfigsByTimer)
            {
                State.BackgroundConfigsByTimer[id] = bg;
            }

            State.Schedules.AddRange(bundle.Schedules);

            _delayManager.ClearAll();
            _notificationTracker.ResetAll();
            _stateRepository.SaveState(State);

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

        AppendLog("Configuration imported successfully", ActivityStatusKind.Settings);
        RaiseStateUpdated();
        return true;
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
