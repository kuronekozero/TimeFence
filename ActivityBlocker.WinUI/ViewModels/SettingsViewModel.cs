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

    private string _savedSnapshotKey = string.Empty;

    [ObservableProperty] private bool _notificationsEnabled;
    [ObservableProperty] private bool _soundEnabled;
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

    [ObservableProperty] private string _pageTitleText = "Settings";
    [ObservableProperty] private string _pageSubtitleText = "Configure monitoring, warnings, protection and application behaviour.";
    [ObservableProperty] private string _saveButtonText = "Save settings";

    public string StatusBannerFgHex => IsStatusBannerError ? "#D92D20" : "#16865C";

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

    public string AfkSubtitleText => $"Pause usage when the PC is idle · {Math.Max(5, AfkTimeoutSeconds)} sec";
    public string DailyResetSubtitleText => $"Reset usage counters every day · {DailyResetTimeText}";
    public string BlockingDelaySubtitleText => $"Add a short pause before an app is blocked · {Math.Max(1, DelayDurationSeconds)} sec";
    public string DelayBadgeText => DelayEnabled ? $"{Math.Max(1, DelayDurationSeconds)} sec" : "Off";
    public string WatchdogBadgeText => WatchdogEnabled
        ? (_watchdogClient.IsRunning ? "Running" : "Enabled")
        : "Stopped";
    public string WatchdogBadgeBgHex => WatchdogEnabled ? "#ECFDF3" : "#F8FAFC";
    public string WatchdogBadgeFgHex => WatchdogEnabled ? "#16865C" : "#667085";

    public SettingsViewModel(
        MonitoringCoordinatorService coordinator,
        LocalizationService localization,
        WatchdogClientService watchdogClient)
    {
        _coordinator = coordinator;
        _localization = localization;
        _watchdogClient = watchdogClient;

        _watchdogClient.StateChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(WatchdogBadgeText));
            OnPropertyChanged(nameof(WatchdogBadgeBgHex));
            OnPropertyChanged(nameof(WatchdogBadgeFgHex));
        };

        _localization.LanguageChanged += (_, _) => RefreshLocalizedLabels();

        RefreshLocalizedLabels();
        ReloadFromCoordinator();
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("nav_settings", "Settings");
        PageSubtitleText = _localization.GetClean("settings_subtitle", "Configure monitoring, warnings, protection and application behaviour.");
        SaveButtonText = _localization.GetClean("save_settings_button", "Save settings");
    }

    public void ReloadFromCoordinator()
    {
        var s = _coordinator.Settings;
        NotificationsEnabled = s.NotificationsEnabled;
        SoundEnabled = s.SoundEnabled;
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

        _savedSnapshotKey = ComputeSnapshotKey();
        IsDirty = false;
        StatusBannerMessage = null;
        RefreshDerivedProperties();
    }

    partial void OnNotificationsEnabledChanged(bool value) => MarkDirtyState();
    partial void OnSoundEnabledChanged(bool value) => MarkDirtyState();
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
    partial void OnNewPasswordChanged(string value) => MarkDirtyState();
    partial void OnConfirmPasswordChanged(string value) => MarkDirtyState();
    partial void OnSelectedLanguageCodeChanged(string value) => MarkDirtyState();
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
            StatusBannerMessage = "Warning time must be a whole number between 1 and 1440 minutes.";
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
            StatusBannerMessage = "At least one warning time must be specified.";
            IsStatusBannerError = true;
            return;
        }

        WarningTimesMinutes.Remove(minutes);
        MarkDirtyState();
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
            StatusBannerMessage = "Daily reset time must use 24-hour HH:MM format (e.g., 00:00).";
            IsStatusBannerError = true;
            return false;
        }

        DailyResetTimeText = $"{resetTime.Hour:D2}:{resetTime.Minute:D2}";

        if (NotificationsEnabled && WarningTimesMinutes.Count == 0)
        {
            StatusBannerMessage = "At least one warning time is required when notifications are enabled.";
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
                StatusBannerMessage = "Please enter and confirm a password to enable protection.";
                IsStatusBannerError = true;
                IsPasswordEditorExpanded = true;
                return false;
            }

            if (enteredNew)
            {
                if (NewPassword != ConfirmPassword)
                {
                    StatusBannerMessage = "New password and confirmation do not match.";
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
            SoundEnabled = SoundEnabled,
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
        StatusBannerMessage = "Settings saved successfully.";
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
        OnPropertyChanged(nameof(AfkSubtitleText));
        OnPropertyChanged(nameof(DailyResetSubtitleText));
        OnPropertyChanged(nameof(BlockingDelaySubtitleText));
        OnPropertyChanged(nameof(DelayBadgeText));
        OnPropertyChanged(nameof(WatchdogBadgeText));
        OnPropertyChanged(nameof(WatchdogBadgeBgHex));
        OnPropertyChanged(nameof(WatchdogBadgeFgHex));
    }

    private void MarkDirtyState()
    {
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
            SoundEnabled,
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
