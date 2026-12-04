using System.Collections.ObjectModel;
using TimeFence.Core.Models;
using TimeFence.Core.Services;
using TimeFence.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TimeFence.WinUI.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly LocalizationService _localization;
    private readonly WatchdogClientService _watchdogClient;
    private readonly ThemeService _themeService;
    private readonly Microsoft.UI.Dispatching.DispatcherQueue? _dispatcher;

    private string _savedSnapshotKey = string.Empty;
    private bool _isReloading;
    private bool _isRefreshingLanguageList;

    [ObservableProperty] private bool _notificationsEnabled;
    [ObservableProperty] private bool _warningWidgetEnabled = true;
    [ObservableProperty] private bool _soundEnabled;
    [ObservableProperty] private bool _darkModeEnabled;
    [ObservableProperty] private bool _afkEnabled;
    [ObservableProperty] private int _afkTimeoutSeconds;
    [ObservableProperty] private string _afkTimeoutInput = "60";
    [ObservableProperty] private bool _dailyResetEnabled;
    [ObservableProperty] private string _dailyResetTimeText = "00:00";
    [ObservableProperty] private bool _passwordEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ManagePasswordButtonText))]
    private bool _isPasswordEditorExpanded;

    [ObservableProperty] private string _newPassword = string.Empty;
    [ObservableProperty] private string _confirmPassword = string.Empty;
    [ObservableProperty] private string _selectedLanguageCode = "en";
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _runInBackground;
    [ObservableProperty] private bool _watchdogEnabled;
    [ObservableProperty] private bool _delayEnabled;
    [ObservableProperty] private int _delayDurationSeconds;
    [ObservableProperty] private string _delayDurationInput = "30";
    [ObservableProperty] private string _newWarningMinutesInput = "5";

    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private string? _statusBannerMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusBannerFgHex))]
    private bool _isStatusBannerError;

    [ObservableProperty] private string _pageTitleText = "Settings";
    [ObservableProperty] private string _pageSubtitleText = "Configure monitoring, warnings, appearance, backup and protection.";
    [ObservableProperty] private string _notificationsTitleText = "Notifications";
    [ObservableProperty] private string _notificationsDescText = "Enable warnings before a limit is reached";
    [ObservableProperty] private string _warningWidgetTitleText = "Warning popup widget";
    [ObservableProperty] private string _warningWidgetDescText = "Show the floating warning card before blocking";
    [ObservableProperty] private string _soundTitleText = "Notification sound";
    [ObservableProperty] private string _soundDescText = "Play an alert sound when a warning triggers";
    [ObservableProperty] private string _darkModeTitleText = "Dark mode";
    [ObservableProperty] private string _darkModeDescText = "Switch the entire interface between Light and Dark themes";
    [ObservableProperty] private string _afkTitleText = "AFK detection";
    [ObservableProperty] private string _dailyResetTitleText = "Daily reset";
    [ObservableProperty] private string _passwordTitleText = "Password protection";
    [ObservableProperty] private string _passwordDescText = "Require a password to open the app";
    [ObservableProperty] private string _passwordEnableCheckText = "Enable Global Password Protection";
    [ObservableProperty] private string _passwordNewPlaceholderText = "New password";
    [ObservableProperty] private string _passwordConfirmPlaceholderText = "Confirm password";
    [ObservableProperty] private string _languageTitleText = "Language";
    [ObservableProperty] private string _languageDescText = "Choose the interface language";
    [ObservableProperty] private string _autostartTitleText = "Start with Windows";
    [ObservableProperty] private string _autostartDescText = "Launch TimeFence automatically at sign-in";
    [ObservableProperty] private string _backgroundTitleText = "Run in background";
    [ObservableProperty] private string _backgroundDescText = "Keep monitoring in tray when the window is closed";
    [ObservableProperty] private string _watchdogTitleText = "Watchdog protection";
    [ObservableProperty] private string _watchdogDescText = "Restart monitoring if it stops unexpectedly";
    [ObservableProperty] private string _blockingDelayTitleText = "Blocking delay";
    [ObservableProperty] private string _warningTimesLabelText = "Warning times";
    [ObservableProperty] private string _minuteUnitLabelText = "min";
    [ObservableProperty] private string _addTimeButtonText = "+ Add time";
    [ObservableProperty] private string _changesSavedTogetherText = "Changes are saved together.";
    [ObservableProperty] private string _backupTitleText = "Backup & transfer";
    [ObservableProperty] private string _backupDescText = "Export all settings, schedules, and limits to a file, or import on another PC";
    [ObservableProperty] private string _exportConfigButtonText = "Export configuration";
    [ObservableProperty] private string _importConfigButtonText = "Import configuration";
    [ObservableProperty] private string _logsTitleText = "Diagnostics & logs";
    [ObservableProperty] private string _logsDescText = "Open the folder containing daily diagnostic logs and crash reports";
    [ObservableProperty] private string _openLogsButtonText = "Open logs folder";
    [ObservableProperty] private string _reportBugButtonText = "Report a bug";
    [ObservableProperty] private string _saveButtonText = "Save settings";

    [ObservableProperty] private string _passwordTooltipText = "Handy if you're setting TimeFence up for someone else, or if you want an extra lock so you can't turn off timers or protection on impulse.";
    [ObservableProperty] private string _languageTooltipText = "Switch the app language. Apologies in advance—several translations were done with AI, so a few phrases might sound a bit awkward here and there!";
    [ObservableProperty] private string _watchdogTooltipText = "Automatically restarts TimeFence if it gets closed unexpectedly (for example, from Task Manager), making it much harder to bypass your limits.";
    [ObservableProperty] private string _blockingDelayTooltipText = "Gives you a brief grace period before blocking kicks in again. Super helpful if a browser reopens your last blocked tab automatically and would otherwise get closed in an instant loop.";

    public string ManagePasswordButtonText => IsPasswordEditorExpanded
        ? _localization.GetClean("settings_hide", "Hide  ›")
        : _localization.GetClean("settings_manage", "Manage  ›");

    public string StatusBannerFgHex => IsStatusBannerError
        ? (_themeService.IsDarkMode ? "#F87171" : "#D92D20")
        : (_themeService.IsDarkMode ? "#34D399" : "#16865C");

    public ObservableCollection<int> WarningTimesMinutes { get; } = new();
    public IReadOnlyList<LanguageOption> LanguageOptions => LocalizationService.AvailableLanguages;
    private IReadOnlyList<string> _languageDisplayNames = Array.Empty<string>();
    public IReadOnlyList<string> LanguageDisplayNames
    {
        get => _languageDisplayNames;
        private set => SetProperty(ref _languageDisplayNames, value);
    }

    public int SelectedLanguageIndex
    {
        get
        {
            for (var i = 0; i < LocalizationService.AvailableLanguages.Count; i++)
            {
                if (string.Equals(LocalizationService.AvailableLanguages[i].Code, SelectedLanguageCode, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return 0;
        }
        set
        {
            if (_isRefreshingLanguageList || value < 0 || value >= LocalizationService.AvailableLanguages.Count)
            {
                return;
            }

            var code = LocalizationService.AvailableLanguages[value].Code;
            if (!string.Equals(SelectedLanguageCode, code, StringComparison.OrdinalIgnoreCase))
            {
                SelectedLanguageCode = code;
                OnPropertyChanged();
            }
        }
    }

    public string AfkSubtitleText =>
        $"{_localization.GetClean("settings_afk_desc", "Pause usage tracking when the PC is idle")} · {Math.Max(5, AfkTimeoutSeconds)} {_localization.GetClean("settings_sec_unit", "sec")}";

    public string DailyResetSubtitleText =>
        $"{_localization.GetClean("settings_daily_reset_desc", "Reset usage counters every day")} · {DailyResetTimeText}";

    public string BlockingDelaySubtitleText =>
        $"{_localization.GetClean("settings_delay_desc", "Add a short pause before an app is blocked")} · {Math.Max(1, DelayDurationSeconds)} {_localization.GetClean("settings_sec_unit", "sec")}";

    public string WatchdogBadgeText => WatchdogEnabled
        ? (_watchdogClient.IsRunning
            ? _localization.GetClean("settings_watchdog_running", "Running")
            : _localization.GetClean("settings_watchdog_enabled", "Enabled"))
        : _localization.GetClean("settings_watchdog_stopped", "Stopped");

    public string WatchdogBadgeBgHex => WatchdogEnabled
        ? (_themeService.IsDarkMode ? "#064E3B" : "#ECFDF3")
        : (_themeService.IsDarkMode ? "#1E293B" : "#F8FAFC");

    public string WatchdogBadgeFgHex => WatchdogEnabled
        ? (_themeService.IsDarkMode ? "#34D399" : "#16865C")
        : (_themeService.IsDarkMode ? "#94A3B8" : "#667085");

    public SettingsViewModel(
        MonitoringCoordinatorService coordinator,
        LocalizationService localization,
        WatchdogClientService watchdogClient,
        ThemeService themeService)
    {
        _coordinator = coordinator;
        _localization = localization;
        _watchdogClient = watchdogClient;
        _themeService = themeService;
        _dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

        _watchdogClient.StateChanged += (_, _) =>
        {
            void UpdateWatchdogUi()
            {
                OnPropertyChanged(nameof(WatchdogBadgeText));
                OnPropertyChanged(nameof(WatchdogBadgeBgHex));
                OnPropertyChanged(nameof(WatchdogBadgeFgHex));
            }

            if (_dispatcher is null || _dispatcher.HasThreadAccess)
            {
                UpdateWatchdogUi();
            }
            else
            {
                _dispatcher.TryEnqueue(UpdateWatchdogUi);
            }
        };

        _localization.LanguageChanged += (_, _) =>
        {
            RefreshLocalizedLabels();
            RefreshDerivedProperties();
        };

        _themeService.ThemeChanged += (_, _) =>
        {
            if (!_isReloading && DarkModeEnabled != _themeService.IsDarkMode)
            {
                _isReloading = true;
                DarkModeEnabled = _themeService.IsDarkMode;
                _isReloading = false;
            }
            RefreshDerivedProperties();
        };

        RefreshLocalizedLabels();
        ReloadFromCoordinator();
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("nav_settings", "Settings");
        PageSubtitleText = _localization.GetClean("settings_subtitle", "Configure monitoring, warnings, appearance, backup and protection.");
        NotificationsTitleText = _localization.GetClean("settings_notifications_title", "Notifications");
        NotificationsDescText = _localization.GetClean("settings_notifications_desc", "Enable warnings before a limit is reached");
        WarningWidgetTitleText = _localization.GetClean("settings_warning_widget_title", "Warning popup widget");
        WarningWidgetDescText = _localization.GetClean("settings_warning_widget_desc", "Show the floating warning card before blocking");
        SoundTitleText = _localization.GetClean("settings_sound_title", "Notification sound");
        SoundDescText = _localization.GetClean("settings_sound_desc", "Play an alert sound when a warning triggers");
        DarkModeTitleText = _localization.GetClean("settings_dark_mode_title", "Dark mode");
        DarkModeDescText = _localization.GetClean("settings_dark_mode_desc", "Switch the entire interface between Light and Dark themes");
        AfkTitleText = _localization.GetClean("settings_afk_title", "AFK detection");
        DailyResetTitleText = _localization.GetClean("settings_daily_reset_title", "Daily reset");
        PasswordTitleText = _localization.GetClean("settings_password_title", "Password protection");
        PasswordDescText = _localization.GetClean("settings_password_desc", "Require a password to open the app");
        PasswordEnableCheckText = _localization.GetClean("settings_password_enable_cb", "Enable Global Password Protection");
        PasswordNewPlaceholderText = _localization.GetClean("settings_password_new_ph", "New password");
        PasswordConfirmPlaceholderText = _localization.GetClean("settings_password_confirm_ph", "Confirm password");
        LanguageTitleText = _localization.GetClean("settings_language_title", "Language");
        LanguageDescText = _localization.GetClean("settings_language_desc", "Choose the interface language");
        AutostartTitleText = _localization.GetClean("settings_autostart_title", "Start with Windows");
        AutostartDescText = _localization.GetClean("settings_autostart_desc", "Launch TimeFence automatically at sign-in");
        BackgroundTitleText = _localization.GetClean("settings_background_title", "Run in background");
        BackgroundDescText = _localization.GetClean("settings_background_desc", "Keep monitoring in tray when the window is closed");
        WatchdogTitleText = _localization.GetClean("settings_watchdog_title", "Watchdog protection");
        WatchdogDescText = _localization.GetClean("settings_watchdog_desc", "Restart monitoring if it stops unexpectedly");
        BlockingDelayTitleText = _localization.GetClean("settings_delay_title", "Blocking delay");
        WarningTimesLabelText = _localization.GetClean("settings_warning_times", "Warning times");
        MinuteUnitLabelText = _localization.GetClean("settings_min_unit", "min");
        AddTimeButtonText = _localization.GetClean("settings_add_time", "+ Add time");
        ChangesSavedTogetherText = _localization.GetClean("settings_changes_saved_together", "Changes are saved together.");
        BackupTitleText = _localization.GetClean("settings_backup_title", "Backup & transfer");
        BackupDescText = _localization.GetClean("settings_backup_desc", "Export all settings, schedules, and limits to a file, or import on another PC");
        ExportConfigButtonText = _localization.GetClean("settings_export_config", "Export configuration");
        ImportConfigButtonText = _localization.GetClean("settings_import_config", "Import configuration");
        LogsTitleText = _localization.GetClean("settings_logs_title", "Diagnostics & logs");
        LogsDescText = _localization.GetClean("settings_logs_desc", "Open the folder containing daily diagnostic logs and crash reports");
        OpenLogsButtonText = _localization.GetClean("settings_open_logs_folder", "Open logs folder");
        ReportBugButtonText = _localization.GetClean("settings_report_bug_btn", "Report a bug");
        SaveButtonText = _localization.GetClean("save_settings_button", "Save settings");
        PasswordTooltipText = _localization.GetClean("tooltip_settings_password", "Handy if you're setting TimeFence up for someone else, or if you want an extra lock so you can't turn off timers or protection on impulse.");
        LanguageTooltipText = _localization.GetClean("tooltip_settings_language", "Switch the app language. Apologies in advance—several translations were done with AI, so a few phrases might sound a bit awkward here and there!");
        WatchdogTooltipText = _localization.GetClean("tooltip_settings_watchdog", "Automatically restarts TimeFence if it gets closed unexpectedly (for example, from Task Manager), making it much harder to bypass your limits.");
        BlockingDelayTooltipText = _localization.GetClean("tooltip_settings_delay", "Gives you a brief grace period before blocking kicks in again. Super helpful if a browser reopens your last blocked tab automatically and would otherwise get closed in an instant loop.");
        RefreshLocalizedLanguageOptions();
        OnPropertyChanged(nameof(ManagePasswordButtonText));
    }

    private void RefreshLocalizedLanguageOptions()
    {
        _isRefreshingLanguageList = true;
        try
        {
            LanguageDisplayNames = _localization.GetLocalizedLanguageDisplayNames();
        }
        finally
        {
            _isRefreshingLanguageList = false;
        }

        OnPropertyChanged(nameof(SelectedLanguageIndex));
    }

    public void ReloadFromCoordinator()
    {
        _isReloading = true;
        try
        {
            var s = _coordinator.Settings;
            NotificationsEnabled = s.NotificationsEnabled;
            WarningWidgetEnabled = s.WarningWidgetEnabled;
            SoundEnabled = s.SoundEnabled;
            DarkModeEnabled = s.DarkModeEnabled;
            AfkEnabled = s.AfkEnabled;
            AfkTimeoutSeconds = Math.Clamp(s.AfkTimeoutSeconds, 5, 3600);
            AfkTimeoutInput = AfkTimeoutSeconds.ToString();
            DailyResetEnabled = s.DailyResetEnabled;
            DailyResetTimeText = $"{s.DailyResetHour:D2}:{s.DailyResetMinute:D2}";
            PasswordEnabled = s.PasswordEnabled;
            NewPassword = string.Empty;
            ConfirmPassword = string.Empty;
            IsPasswordEditorExpanded = false;
            SelectedLanguageCode = LocalizationService.NormalizeLanguageCode(s.Language);
            StartWithWindows = s.StartWithWindows;
            RunInBackground = s.RunInBackground;
            WatchdogEnabled = s.WatchdogEnabled;
            DelayEnabled = s.DelayEnabled;
            DelayDurationSeconds = Math.Clamp(s.DelayDurationSeconds, 1, 600);
            DelayDurationInput = DelayDurationSeconds.ToString();

            WarningTimesMinutes.Clear();
            foreach (var min in s.NotificationTimesMinutes.Distinct().OrderBy(m => m))
            {
                WarningTimesMinutes.Add(min);
            }

            _savedSnapshotKey = ComputeSnapshotKey();
            IsDirty = false;
            StatusBannerMessage = null;
            RefreshDerivedProperties();
        }
        finally
        {
            _isReloading = false;
        }
    }

    public void RefreshOnEnter()
    {
        RefreshLocalizedLabels();
        RefreshDerivedProperties();
    }

    public void CommitNumericInputs()
    {
        var afk = int.TryParse(AfkTimeoutInput?.Trim(), out var parsedAfk)
            ? Math.Clamp(parsedAfk, 5, 3600)
            : Math.Clamp(AfkTimeoutSeconds, 5, 3600);
        AfkTimeoutSeconds = afk;
        var normalizedAfk = afk.ToString();
        if (!string.Equals(AfkTimeoutInput, normalizedAfk, StringComparison.Ordinal))
        {
            AfkTimeoutInput = normalizedAfk;
        }

        var delay = int.TryParse(DelayDurationInput?.Trim(), out var parsedDelay)
            ? Math.Clamp(parsedDelay, 1, 600)
            : Math.Clamp(DelayDurationSeconds, 1, 600);
        DelayDurationSeconds = delay;
        var normalizedDelay = delay.ToString();
        if (!string.Equals(DelayDurationInput, normalizedDelay, StringComparison.Ordinal))
        {
            DelayDurationInput = normalizedDelay;
        }
    }

    partial void OnNotificationsEnabledChanged(bool value) => MarkDirtyState();
    partial void OnWarningWidgetEnabledChanged(bool value) => MarkDirtyState();
    partial void OnSoundEnabledChanged(bool value) => MarkDirtyState();
    partial void OnDarkModeEnabledChanged(bool value)
    {
        if (!_isReloading)
        {
            _coordinator.SetDarkMode(value);
        }
    }
    partial void OnAfkEnabledChanged(bool value) => MarkDirtyState();
    partial void OnAfkTimeoutSecondsChanged(int value)
    {
        OnPropertyChanged(nameof(AfkSubtitleText));
        MarkDirtyState();
    }
    partial void OnAfkTimeoutInputChanged(string value)
    {
        if (!_isReloading && int.TryParse(value?.Trim(), out var parsed))
        {
            AfkTimeoutSeconds = Math.Clamp(parsed, 5, 3600);
        }
        MarkDirtyState();
    }
    partial void OnDailyResetEnabledChanged(bool value) => MarkDirtyState();
    partial void OnDailyResetTimeTextChanged(string value)
    {
        OnPropertyChanged(nameof(DailyResetSubtitleText));
        MarkDirtyState();
    }
    partial void OnPasswordEnabledChanged(bool value) => MarkDirtyState();
    partial void OnNewPasswordChanged(string value) => MarkDirtyState();
    partial void OnConfirmPasswordChanged(string value) => MarkDirtyState();
    partial void OnSelectedLanguageCodeChanged(string value)
    {
        OnPropertyChanged(nameof(SelectedLanguageIndex));
        MarkDirtyState();
    }
    partial void OnStartWithWindowsChanged(bool value) => MarkDirtyState();
    partial void OnRunInBackgroundChanged(bool value) => MarkDirtyState();
    partial void OnWatchdogEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(WatchdogBadgeText));
        OnPropertyChanged(nameof(WatchdogBadgeBgHex));
        OnPropertyChanged(nameof(WatchdogBadgeFgHex));
        MarkDirtyState();
    }
    partial void OnDelayEnabledChanged(bool value)
    {
        MarkDirtyState();
    }
    partial void OnDelayDurationSecondsChanged(int value)
    {
        OnPropertyChanged(nameof(BlockingDelaySubtitleText));
        MarkDirtyState();
    }
    partial void OnDelayDurationInputChanged(string value)
    {
        if (!_isReloading && int.TryParse(value?.Trim(), out var parsed))
        {
            DelayDurationSeconds = Math.Clamp(parsed, 1, 600);
        }
        MarkDirtyState();
    }

    [RelayCommand]
    public void TogglePasswordEditor()
    {
        IsPasswordEditorExpanded = !IsPasswordEditorExpanded;
    }

    [RelayCommand]
    public void AddWarningTime()
    {
        if (!int.TryParse(NewWarningMinutesInput?.Trim(), out var minutes) || minutes < 1 || minutes > 1440)
        {
            StatusBannerMessage = _localization.GetClean("error_notification_times_positive", "Warning time must be a whole number of at least 1 minute.");
            IsStatusBannerError = true;
            return;
        }

        if (!WarningTimesMinutes.Contains(minutes))
        {
            var sorted = WarningTimesMinutes.Append(minutes).OrderBy(x => x).ToList();
            WarningTimesMinutes.Clear();
            foreach (var m in sorted) WarningTimesMinutes.Add(m);
            MarkDirtyState();
        }

        StatusBannerMessage = null;
        IsStatusBannerError = false;
    }

    [RelayCommand]
    public void RemoveWarningTime(int minutes)
    {
        if (WarningTimesMinutes.Count <= 1)
        {
            StatusBannerMessage = _localization.GetClean("error_notification_time_required", "At least one warning time must be specified.");
            IsStatusBannerError = true;
            return;
        }

        WarningTimesMinutes.Remove(minutes);
        MarkDirtyState();
    }

    public void NotifyBackupExported()
    {
        StatusBannerMessage = _localization.GetClean("settings_backup_exported", "Configuration exported successfully.");
        IsStatusBannerError = false;
    }

    public void NotifyBackupImportResult(bool success)
    {
        if (success)
        {
            ReloadFromCoordinator();
            StatusBannerMessage = _localization.GetClean("settings_backup_imported", "Configuration imported and applied successfully.");
            IsStatusBannerError = false;
        }
        else
        {
            StatusBannerMessage = _localization.GetClean("settings_backup_invalid", "The selected file is not a valid TimeFence configuration backup.");
            IsStatusBannerError = true;
        }
    }

    public void NotifyOpenLogsFolderFailed()
    {
        StatusBannerMessage = _localization.GetClean("settings_logs_open_error", "Could not open the logs folder.");
        IsStatusBannerError = true;
    }

    public bool RequiresPasswordConfirmationToSave()
    {
        var cur = _coordinator.Settings;
        if (!cur.PasswordEnabled || string.IsNullOrWhiteSpace(cur.HashedPassword))
        {
            return false;
        }

        if (!PasswordEnabled || !string.IsNullOrEmpty(NewPassword))
        {
            return true;
        }

        return (cur.WatchdogEnabled && !WatchdogEnabled) ||
               (cur.RunInBackground && !RunInBackground) ||
               (cur.StartWithWindows && !StartWithWindows) ||
               (cur.AfkEnabled && !AfkEnabled);
    }

    public bool TrySaveSettings()
    {
        CommitNumericInputs();
        StatusBannerMessage = null;
        IsStatusBannerError = false;

        if (!TimeOnly.TryParseExact(
                DailyResetTimeText.Trim(),
                new[] { "HH:mm", "H:mm" },
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,
                out var resetTime))
        {
            StatusBannerMessage = _localization.GetClean("error_invalid_time_format", "Please enter a valid time (Hour: 0-23, Minute: 0-59).");
            IsStatusBannerError = true;
            return false;
        }

        DailyResetTimeText = $"{resetTime.Hour:D2}:{resetTime.Minute:D2}";

        if (NotificationsEnabled && WarningTimesMinutes.Count == 0)
        {
            StatusBannerMessage = _localization.GetClean("error_notification_time_required", "At least one warning time must be specified.");
            IsStatusBannerError = true;
            return false;
        }

        string? hashedPassword = _coordinator.Settings.HashedPassword;
        if (PasswordEnabled)
        {
            var hasExistingPassword = !string.IsNullOrWhiteSpace(hashedPassword);
            var enteredNew = !string.IsNullOrEmpty(NewPassword) || !string.IsNullOrEmpty(ConfirmPassword);
            if (!hasExistingPassword && string.IsNullOrWhiteSpace(NewPassword))
            {
                StatusBannerMessage = _localization.GetClean("error_password_empty", "New password and confirmation cannot be empty when enabling protection.");
                IsStatusBannerError = true;
                IsPasswordEditorExpanded = true;
                return false;
            }

            if (enteredNew)
            {
                if (NewPassword != ConfirmPassword)
                {
                    StatusBannerMessage = _localization.GetClean("error_password_mismatch", "New password and confirmation do not match.");
                    IsStatusBannerError = true;
                    return false;
                }

                hashedPassword = CryptoSettingsService.HashPassword(NewPassword);
            }
        }
        else
        {
            hashedPassword = null;
        }

        var updated = new AppSettings
        {
            NotificationsEnabled = NotificationsEnabled,
            WarningWidgetEnabled = WarningWidgetEnabled,
            SoundEnabled = SoundEnabled,
            DarkModeEnabled = DarkModeEnabled,
            NotificationTimesMinutes = WarningTimesMinutes.ToList(),
            AfkEnabled = AfkEnabled,
            AfkTimeoutSeconds = Math.Clamp(AfkTimeoutSeconds, 5, 3600),
            DailyResetEnabled = DailyResetEnabled,
            DailyResetHour = resetTime.Hour,
            DailyResetMinute = resetTime.Minute,
            PasswordEnabled = PasswordEnabled,
            HashedPassword = hashedPassword,
            Language = SelectedLanguageCode,
            StartWithWindows = StartWithWindows,
            RunInBackground = RunInBackground,
            WatchdogEnabled = WatchdogEnabled,
            DelayEnabled = DelayEnabled,
            DelayDurationSeconds = Math.Clamp(DelayDurationSeconds, 1, 600),
            IncludePreviousUsage = _coordinator.Settings.IncludePreviousUsage
        };

        _coordinator.UpdateSettings(updated);
        _localization.SetLanguage(SelectedLanguageCode);

        NewPassword = string.Empty;
        ConfirmPassword = string.Empty;
        IsPasswordEditorExpanded = false;
        _savedSnapshotKey = ComputeSnapshotKey();
        IsDirty = false;
        StatusBannerMessage = _localization.GetClean("settings_saved_success", "Settings saved successfully.");
        IsStatusBannerError = false;
        RefreshDerivedProperties();
        return true;
    }

    public void DiscardChanges()
    {
        ReloadFromCoordinator();
    }

    private void RefreshDerivedProperties()
    {
        OnPropertyChanged(nameof(SelectedLanguageIndex));
        OnPropertyChanged(nameof(AfkSubtitleText));
        OnPropertyChanged(nameof(DailyResetSubtitleText));
        OnPropertyChanged(nameof(BlockingDelaySubtitleText));
        OnPropertyChanged(nameof(WatchdogBadgeText));
        OnPropertyChanged(nameof(WatchdogBadgeBgHex));
        OnPropertyChanged(nameof(WatchdogBadgeFgHex));
        OnPropertyChanged(nameof(StatusBannerFgHex));
    }

    private void MarkDirtyState()
    {
        if (_isReloading) return;
        IsDirty = !string.Equals(ComputeSnapshotKey(), _savedSnapshotKey, StringComparison.Ordinal);
        if (IsDirty && !string.IsNullOrEmpty(StatusBannerMessage))
        {
            StatusBannerMessage = null;
            IsStatusBannerError = false;
        }
    }

    private string ComputeSnapshotKey()
    {
        var times = string.Join(",", WarningTimesMinutes.OrderBy(m => m));
        return string.Join("|",
            NotificationsEnabled,
            WarningWidgetEnabled,
            SoundEnabled,
            AfkEnabled,
            AfkTimeoutSeconds,
            AfkTimeoutInput?.Trim(),
            DailyResetEnabled,
            DailyResetTimeText,
            PasswordEnabled,
            NewPassword,
            ConfirmPassword,
            SelectedLanguageCode,
            StartWithWindows,
            RunInBackground,
            WatchdogEnabled,
            DelayEnabled,
            DelayDurationSeconds,
            DelayDurationInput?.Trim(),
            times);
    }
}
