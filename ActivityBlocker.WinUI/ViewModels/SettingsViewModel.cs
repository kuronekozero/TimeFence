using System.Collections.ObjectModel;
using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly LocalizationService _localization;
    private readonly WatchdogClientService _watchdogClient;
    private readonly ThemeService _themeService;

    private string _savedSnapshotKey = string.Empty;
    private bool _isReloading;

    [ObservableProperty] private bool _notificationsEnabled;
    [ObservableProperty] private bool _warningWidgetEnabled;
    [ObservableProperty] private bool _soundEnabled;
    [ObservableProperty] private bool _darkModeEnabled;
    [ObservableProperty] private bool _afkEnabled;
    [ObservableProperty] private int _afkTimeoutSeconds;
    [ObservableProperty] private bool _dailyResetEnabled;
    [ObservableProperty] private string _dailyResetTimeText = "00:00";
    [ObservableProperty] private bool _passwordEnabled;
    [ObservableProperty] private bool _isPasswordEditorExpanded;
    [ObservableProperty] private string _newPassword = string.Empty;
    [ObservableProperty] private string _confirmPassword = string.Empty;
    [ObservableProperty] private string _selectedLanguageCode = "en";
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _runInBackground;
    [ObservableProperty] private bool _watchdogEnabled;
    [ObservableProperty] private bool _delayEnabled;
    [ObservableProperty] private int _delayDurationSeconds;
    [ObservableProperty] private string _newWarningMinutesInput = "5";

    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private string? _statusBannerMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusBannerFgHex))]
    private bool _isStatusBannerError;

    // Localized Card & UI Labels
    [ObservableProperty] private string _pageTitleText = "Settings";
    [ObservableProperty] private string _pageSubtitleText = "Configure monitoring, warnings, protection and application behaviour.";
    [ObservableProperty] private string _notificationsTitleText = "Notifications";
    [ObservableProperty] private string _notificationsSubtitleText = "Master toggle for time-limit warnings before blocking";
    [ObservableProperty] private string _warningWidgetTitleText = "Notification warning widget";
    [ObservableProperty] private string _warningWidgetSubtitleText = "Show the floating warning card on screen before blocking";
    [ObservableProperty] private string _soundTitleText = "Notification sound";
    [ObservableProperty] private string _soundSubtitleText = "Play a sound when a warning triggers";
    [ObservableProperty] private string _darkModeTitleText = "Dark mode";
    [ObservableProperty] private string _darkModeSubtitleText = "Switch between light and dark interface themes";
    [ObservableProperty] private string _afkTitleText = "AFK detection";
    [ObservableProperty] private string _dailyResetTitleText = "Daily reset";
    [ObservableProperty] private string _passwordTitleText = "Password protection";
    [ObservableProperty] private string _passwordSubtitleText = "Require a password to open the app";
    [ObservableProperty] private string _enablePasswordCheckText = "Enable global password protection";
    [ObservableProperty] private string _newPasswordPlaceholderText = "New password";
    [ObservableProperty] private string _confirmPasswordPlaceholderText = "Confirm password";
    [ObservableProperty] private string _languageTitleText = "Language";
    [ObservableProperty] private string _languageSubtitleText = "Choose the interface language";
    [ObservableProperty] private string _autostartTitleText = "Start with Windows";
    [ObservableProperty] private string _autostartSubtitleText = "Launch ActivityBlocker at sign-in";
    [ObservableProperty] private string _backgroundRunTitleText = "Run in background";
    [ObservableProperty] private string _backgroundRunSubtitleText = "Keep monitoring when the window is closed";
    [ObservableProperty] private string _watchdogTitleText = "Watchdog protection";
    [ObservableProperty] private string _watchdogSubtitleText = "Restart monitoring if it stops unexpectedly";
    [ObservableProperty] private string _delayTitleText = "Blocking delay";
    [ObservableProperty] private string _warningTimesLabelText = "Warning times";
    [ObservableProperty] private string _minUnitShortText = "min";
    [ObservableProperty] private string _addTimeButtonText = "+ Add time";
    [ObservableProperty] private string _changesSavedTogetherText = "Changes are saved together.";
    [ObservableProperty] private string _backupCardTitleText = "Configuration backup & transfer";
    [ObservableProperty] private string _backupCardSubtitleText = "Export all settings, app limits, keyword rules, and schedules to a file, or import them on another PC.";
    [ObservableProperty] private string _backupExportButtonText = "Export configuration";
    [ObservableProperty] private string _backupImportButtonText = "Import configuration";
    [ObservableProperty] private string _saveButtonText = "Save settings";

    public string StatusBannerFgHex => IsStatusBannerError ? _themeService.DangerFgHex : _themeService.SuccessFgHex;

    public ObservableCollection<int> WarningTimesMinutes { get; } = new();
    public IReadOnlyList<LanguageOption> LanguageOptions => LocalizationService.AvailableLanguages;

    public double AfkTimeoutNumber
    {
        get => AfkTimeoutSeconds;
        set
        {
            var clamped = Math.Clamp(double.IsNaN(value) ? 60 : (int)Math.Round(value), 5, 3600);
            if (AfkTimeoutSeconds != clamped)
            {
                AfkTimeoutSeconds = clamped;
                OnPropertyChanged();
            }
        }
    }

    public double DelayDurationNumber
    {
        get => DelayDurationSeconds;
        set
        {
            var clamped = Math.Clamp(double.IsNaN(value) ? 30 : (int)Math.Round(value), 1, 600);
            if (DelayDurationSeconds != clamped)
            {
                DelayDurationSeconds = clamped;
                OnPropertyChanged();
            }
        }
    }

    public object SelectedLanguageValue
    {
        get => SelectedLanguageCode;
        set
        {
            var code = value as string ?? "en";
            if (!string.Equals(SelectedLanguageCode, code, StringComparison.Ordinal))
            {
                SelectedLanguageCode = code;
                OnPropertyChanged();
            }
        }
    }

    public string ManagePasswordButtonText => IsPasswordEditorExpanded
        ? _localization.GetClean("hide_button", "Hide ›")
        : _localization.GetClean("manage_button", "Manage ›");

    public string AfkSubtitleText => _localization.FormatClean(
        "afk_subtitle_fmt",
        "Pause usage when the PC is idle · {sec} sec",
        ("sec", Math.Max(5, AfkTimeoutSeconds)));

    public string DailyResetSubtitleText => _localization.FormatClean(
        "daily_reset_subtitle_fmt",
        "Reset usage counters every day · {time}",
        ("time", DailyResetTimeText));

    public string BlockingDelaySubtitleText => _localization.FormatClean(
        "delay_subtitle_fmt",
        "Add a short pause before an app is blocked · {sec} sec",
        ("sec", Math.Max(1, DelayDurationSeconds)));

    public string DelayBadgeText => DelayEnabled
        ? $"{Math.Max(1, DelayDurationSeconds)} {_localization.GetClean("sec_short", "sec")}"
        : _localization.GetClean("off_short", "Off");

    public string WatchdogBadgeText => WatchdogEnabled
        ? (_watchdogClient.IsRunning
            ? _localization.GetClean("watchdog_badge_running", "Running")
            : _localization.GetClean("watchdog_badge_enabled", "Enabled"))
        : _localization.GetClean("watchdog_badge_stopped", "Stopped");

    public string WatchdogBadgeBgHex => WatchdogEnabled ? _themeService.SuccessBgHex : _themeService.NeutralBgHex;
    public string WatchdogBadgeFgHex => WatchdogEnabled ? _themeService.SuccessFgHex : _themeService.NeutralFgHex;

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

        _watchdogClient.StateChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(WatchdogBadgeText));
            OnPropertyChanged(nameof(WatchdogBadgeBgHex));
            OnPropertyChanged(nameof(WatchdogBadgeFgHex));
        };

        _localization.LanguageChanged += (_, _) => RefreshLocalizedLabels();
        _themeService.ThemeChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(StatusBannerFgHex));
            OnPropertyChanged(nameof(WatchdogBadgeBgHex));
            OnPropertyChanged(nameof(WatchdogBadgeFgHex));
        };

        RefreshLocalizedLabels();
        ReloadFromCoordinator();
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("nav_settings", "Settings");
        PageSubtitleText = _localization.GetClean("settings_subtitle", "Configure monitoring, warnings, protection and application behaviour.");
        NotificationsTitleText = _localization.GetClean("notifications_card_title", "Notifications");
        NotificationsSubtitleText = _localization.GetClean("notifications_card_subtitle_short", "Master toggle for time-limit warnings before blocking");
        WarningWidgetTitleText = _localization.GetClean("warning_widget_card_title", "Notification warning widget");
        WarningWidgetSubtitleText = _localization.GetClean("warning_widget_card_subtitle", "Show the floating warning card on screen before blocking");
        SoundTitleText = _localization.GetClean("sound_card_title", "Notification sound");
        SoundSubtitleText = _localization.GetClean("sound_card_subtitle", "Play a sound when a warning triggers");
        DarkModeTitleText = _localization.GetClean("dark_mode_card_title", "Dark mode");
        DarkModeSubtitleText = _localization.GetClean("dark_mode_card_subtitle", "Switch between light and dark interface themes");
        AfkTitleText = _localization.GetClean("afk_card_title", "AFK detection");
        DailyResetTitleText = _localization.GetClean("daily_reset_card_title", "Daily reset");
        PasswordTitleText = _localization.GetClean("global_password_card_title", "Password protection");
        PasswordSubtitleText = _localization.GetClean("password_card_subtitle_short", "Require a password to open the app");
        EnablePasswordCheckText = _localization.GetClean("enable_password_lock_short", "Enable global password protection");
        NewPasswordPlaceholderText = _localization.GetClean("new_password_placeholder", "New password");
        ConfirmPasswordPlaceholderText = _localization.GetClean("confirm_password_placeholder", "Confirm password");
        LanguageTitleText = _localization.GetClean("language_settings_title", "Language");
        LanguageSubtitleText = _localization.GetClean("language_settings_subtitle_short", "Choose the interface language");
        AutostartTitleText = _localization.GetClean("autostart_card_title", "Start with Windows");
        AutostartSubtitleText = _localization.GetClean("autostart_subtitle_short", "Launch ActivityBlocker at sign-in");
        BackgroundRunTitleText = _localization.GetClean("background_run_card_title", "Run in background");
        BackgroundRunSubtitleText = _localization.GetClean("background_run_subtitle_short", "Keep monitoring when the window is closed");
        WatchdogTitleText = _localization.GetClean("watchdog_card_title", "Watchdog protection");
        WatchdogSubtitleText = _localization.GetClean("watchdog_subtitle_short", "Restart monitoring if it stops unexpectedly");
        DelayTitleText = _localization.GetClean("delay_card_title", "Blocking delay");
        WarningTimesLabelText = _localization.GetClean("warning_times_short", "Warning times");
        MinUnitShortText = _localization.GetClean("min_short", "min");
        AddTimeButtonText = _localization.GetClean("add_time_button", "+ Add time");
        ChangesSavedTogetherText = _localization.GetClean("changes_saved_together", "Changes are saved together.");
        BackupCardTitleText = _localization.GetClean("backup_card_title", "Configuration backup & transfer");
        BackupCardSubtitleText = _localization.GetClean("backup_card_subtitle", "Export all settings, app limits, keyword rules, and schedules to a file, or import them on another PC.");
        BackupExportButtonText = _localization.GetClean("backup_export_button", "Export configuration");
        BackupImportButtonText = _localization.GetClean("backup_import_button", "Import configuration");
        SaveButtonText = _localization.GetClean("save_settings_button", "Save settings");

        RefreshDerivedProperties();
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
            AfkTimeoutSeconds = s.AfkTimeoutSeconds;
            DailyResetEnabled = s.DailyResetEnabled;
            DailyResetTimeText = $"{s.DailyResetHour:D2}:{s.DailyResetMinute:D2}";
            PasswordEnabled = s.PasswordEnabled;
            NewPassword = string.Empty;
            ConfirmPassword = string.Empty;
            IsPasswordEditorExpanded = false;
            SelectedLanguageCode = string.IsNullOrWhiteSpace(s.Language) ? "en" : s.Language;
            StartWithWindows = s.StartWithWindows;
            RunInBackground = s.RunInBackground;
            WatchdogEnabled = s.WatchdogEnabled;
            DelayEnabled = s.DelayEnabled;
            DelayDurationSeconds = s.DelayDurationSeconds;

            WarningTimesMinutes.Clear();
            foreach (var min in s.NotificationTimesMinutes.Distinct().OrderBy(m => m))
            {
                WarningTimesMinutes.Add(min);
            }

            _localization.SetLanguage(SelectedLanguageCode);
            _themeService.SetDarkMode(DarkModeEnabled);

            _savedSnapshotKey = ComputeSnapshotKey();
            IsDirty = false;
            StatusBannerMessage = null;
            IsStatusBannerError = false;
            RefreshDerivedProperties();
        }
        finally
        {
            _isReloading = false;
        }
    }

    partial void OnNotificationsEnabledChanged(bool value) => MarkDirtyState();
    partial void OnWarningWidgetEnabledChanged(bool value) => MarkDirtyState();
    partial void OnSoundEnabledChanged(bool value) => MarkDirtyState();
    partial void OnDarkModeEnabledChanged(bool value)
    {
        if (!_isReloading)
        {
            _themeService.SetDarkMode(value);
        }
        MarkDirtyState();
    }
    partial void OnAfkEnabledChanged(bool value) => MarkDirtyState();
    partial void OnAfkTimeoutSecondsChanged(int value)
    {
        OnPropertyChanged(nameof(AfkSubtitleText));
        MarkDirtyState();
    }
    partial void OnDailyResetEnabledChanged(bool value) => MarkDirtyState();
    partial void OnDailyResetTimeTextChanged(string value)
    {
        OnPropertyChanged(nameof(DailyResetSubtitleText));
        MarkDirtyState();
    }
    partial void OnPasswordEnabledChanged(bool value) => MarkDirtyState();
    partial void OnIsPasswordEditorExpandedChanged(bool value) => OnPropertyChanged(nameof(ManagePasswordButtonText));
    partial void OnNewPasswordChanged(string value) => MarkDirtyState();
    partial void OnConfirmPasswordChanged(string value) => MarkDirtyState();
    partial void OnSelectedLanguageCodeChanged(string value)
    {
        if (!_isReloading)
        {
            _localization.SetLanguage(value);
        }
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
        OnPropertyChanged(nameof(DelayBadgeText));
        MarkDirtyState();
    }
    partial void OnDelayDurationSecondsChanged(int value)
    {
        OnPropertyChanged(nameof(BlockingDelaySubtitleText));
        OnPropertyChanged(nameof(DelayBadgeText));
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
            StatusBannerMessage = _localization.GetClean("settings_err_warning_range", "Warning time must be a whole number between 1 and 1440 minutes.");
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
            StatusBannerMessage = _localization.GetClean("settings_err_min_one_warning", "At least one warning time must be specified.");
            IsStatusBannerError = true;
            return;
        }

        WarningTimesMinutes.Remove(minutes);
        MarkDirtyState();
    }

    public string ExportConfigurationJson() => _coordinator.ExportConfigurationJson();

    public void NotifyBackupExported()
    {
        StatusBannerMessage = _localization.GetClean("backup_export_success", "Configuration exported successfully.");
        IsStatusBannerError = false;
    }

    public bool TryImportConfigurationJson(string json)
    {
        if (!_coordinator.TryImportConfigurationJson(json, out var error))
        {
            StatusBannerMessage = _localization.FormatClean(
                "backup_import_failed",
                "Could not import configuration: {error}",
                ("error", error ?? "Invalid file"));
            IsStatusBannerError = true;
            return false;
        }

        ReloadFromCoordinator();
        StatusBannerMessage = _localization.GetClean("backup_import_success", "Configuration imported and applied successfully.");
        IsStatusBannerError = false;
        return true;
    }

    public bool TrySaveSettings()
    {
        StatusBannerMessage = null;
        IsStatusBannerError = false;

        if (!TimeOnly.TryParseExact(
                DailyResetTimeText.Trim(),
                new[] { "HH:mm", "H:mm" },
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,
                out var resetTime))
        {
            StatusBannerMessage = _localization.GetClean("settings_err_reset_format", "Daily reset time must use 24-hour HH:MM format (e.g., 00:00).");
            IsStatusBannerError = true;
            return false;
        }

        DailyResetTimeText = $"{resetTime.Hour:D2}:{resetTime.Minute:D2}";

        if (NotificationsEnabled && WarningTimesMinutes.Count == 0)
        {
            StatusBannerMessage = _localization.GetClean("settings_err_warning_required", "At least one warning time is required when notifications are enabled.");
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
                StatusBannerMessage = _localization.GetClean("settings_err_password_req", "Please enter and confirm a password to enable protection.");
                IsStatusBannerError = true;
                IsPasswordEditorExpanded = true;
                return false;
            }

            if (enteredNew)
            {
                if (NewPassword != ConfirmPassword)
                {
                    StatusBannerMessage = _localization.GetClean("settings_err_password_mismatch", "New password and confirmation do not match.");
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
        _themeService.SetDarkMode(DarkModeEnabled);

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
        OnPropertyChanged(nameof(AfkTimeoutNumber));
        OnPropertyChanged(nameof(DelayDurationNumber));
        OnPropertyChanged(nameof(SelectedLanguageValue));
        OnPropertyChanged(nameof(ManagePasswordButtonText));
        OnPropertyChanged(nameof(AfkSubtitleText));
        OnPropertyChanged(nameof(DailyResetSubtitleText));
        OnPropertyChanged(nameof(BlockingDelaySubtitleText));
        OnPropertyChanged(nameof(DelayBadgeText));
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
            DarkModeEnabled,
            AfkEnabled,
            AfkTimeoutSeconds,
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
            times);
    }
}
