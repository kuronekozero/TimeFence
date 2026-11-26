using System.Collections.ObjectModel;
using System.Text;
using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class ActivityRowViewModel : ObservableObject
{
    public string EntryId { get; init; } = string.Empty;
    public string TimestampText { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string BadgeText { get; init; } = string.Empty;
    public string BadgeBgHex { get; init; } = "#F8FAFC";
    public string BadgeFgHex { get; init; } = "#667085";
}

public sealed partial class ActivitiesViewModel : ObservableObject
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly LocalizationService _localization;
    private readonly ThemeService _themeService;

    public ObservableCollection<ActivityRowViewModel> Rows { get; } = new();

    [ObservableProperty] private int _eventsDetectedCount;
    [ObservableProperty] private bool _autoScrollEnabled = true;
    [ObservableProperty] private string _sessionStartedTime = string.Empty;

    [ObservableProperty] private string _pageTitleText = "Activity log";
    [ObservableProperty] private string _pageSubtitleText = "A chronological record of detected activity and blocking events.";
    [ObservableProperty] private string _eventsDetectedEyebrowText = "EVENTS DETECTED";
    [ObservableProperty] private string _autoScrollEyebrowText = "AUTO-SCROLL";
    [ObservableProperty] private string _sessionStartedEyebrowText = "SESSION STARTED";
    [ObservableProperty] private string _recentEventsHeadingText = "Recent events";
    [ObservableProperty] private string _clearLogButtonText = "Clear log";
    [ObservableProperty] private string _exportLogButtonText = "Export log";
    [ObservableProperty] private string _timeColumnHeaderText = "TIME";
    [ObservableProperty] private string _eventColumnHeaderText = "EVENT";
    [ObservableProperty] private string _statusColumnHeaderText = "STATUS";

    public string AutoScrollValueText => AutoScrollEnabled
        ? _localization.GetClean("on_short", "On")
        : _localization.GetClean("off_short", "Off");

    public string AutoScrollButtonText => AutoScrollEnabled
        ? _localization.GetClean("activities_pause_autoscroll", "Pause auto-scroll")
        : _localization.GetClean("activities_resume_autoscroll", "Resume auto-scroll");

    public string LiveBadgeText => AutoScrollEnabled
        ? _localization.GetClean("activities_live_on", "LIVE · AUTO-SCROLL ON")
        : _localization.GetClean("activities_live_off", "LIVE · AUTO-SCROLL PAUSED");

    public string LiveBadgeBgHex => AutoScrollEnabled ? _themeService.SuccessBgHex : _themeService.WarningBgHex;
    public string LiveBadgeFgHex => AutoScrollEnabled ? _themeService.SuccessFgHex : _themeService.WarningFgHex;

    public event EventHandler? ScrollToTopRequested;

    public ActivitiesViewModel(
        MonitoringCoordinatorService coordinator,
        LocalizationService localization,
        ThemeService themeService)
    {
        _coordinator = coordinator;
        _localization = localization;
        _themeService = themeService;
        _sessionStartedTime = _coordinator.SessionStarted.ToString("HH:mm");

        _coordinator.LogsChanged += (_, _) => SyncRows();
        _localization.LanguageChanged += (_, _) =>
        {
            RefreshLocalizedLabels();
            RebuildAllRows();
        };
        _themeService.ThemeChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(LiveBadgeBgHex));
            OnPropertyChanged(nameof(LiveBadgeFgHex));
            RebuildAllRows();
        };

        RefreshLocalizedLabels();
        SyncRows();
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("activities_title", "Activity log");
        PageSubtitleText = _localization.GetClean("activities_subtitle", "A chronological record of detected activity and blocking events.");
        EventsDetectedEyebrowText = _localization.GetClean("activities_detected_stat", "EVENTS DETECTED");
        AutoScrollEyebrowText = _localization.GetClean("autoscroll_stat", "AUTO-SCROLL");
        SessionStartedEyebrowText = _localization.GetClean("session_started_stat", "SESSION STARTED");
        RecentEventsHeadingText = _localization.GetClean("activities_recent_events", "Recent events");
        ClearLogButtonText = _localization.GetClean("activities_clear_log", "Clear log");
        ExportLogButtonText = _localization.GetClean("export_log_button", "Export log");
        TimeColumnHeaderText = _localization.GetClean("activities_col_time", "TIME");
        EventColumnHeaderText = _localization.GetClean("activities_col_event", "EVENT");
        StatusColumnHeaderText = _localization.GetClean("activities_col_status", "STATUS");

        OnPropertyChanged(nameof(AutoScrollValueText));
        OnPropertyChanged(nameof(AutoScrollButtonText));
        OnPropertyChanged(nameof(LiveBadgeText));
    }

    partial void OnAutoScrollEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(AutoScrollValueText));
        OnPropertyChanged(nameof(AutoScrollButtonText));
        OnPropertyChanged(nameof(LiveBadgeText));
        OnPropertyChanged(nameof(LiveBadgeBgHex));
        OnPropertyChanged(nameof(LiveBadgeFgHex));
    }

    [RelayCommand]
    public void ToggleAutoScroll()
    {
        AutoScrollEnabled = !AutoScrollEnabled;
    }

    [RelayCommand]
    public void ClearLog()
    {
        _coordinator.ClearActivityLogs();
    }

    public string BuildExportText()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"ActivityBlocker Activity Log — Exported {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine(new string('-', 64));
        foreach (var entry in _coordinator.ActivityLogs)
        {
            sb.AppendLine($"[{entry.Timestamp:HH:mm:ss}] [{GetStatusLabel(entry.Status)}] {entry.Message}");
        }
        return sb.ToString();
    }

    private void RebuildAllRows()
    {
        var logs = _coordinator.ActivityLogs;
        Rows.Clear();
        for (var i = 0; i < logs.Count; i++)
        {
            Rows.Add(CreateRow(logs[i]));
        }
    }

    private void SyncRows()
    {
        var logs = _coordinator.ActivityLogs;
        EventsDetectedCount = logs.Count;

        if (logs.Count == 0)
        {
            Rows.Clear();
            return;
        }

        if (Rows.Count > 0 && logs.Count > 0 && string.Equals(Rows[0].EntryId, logs[0].Id, StringComparison.Ordinal))
        {
            return;
        }

        if (Rows.Count > 0)
        {
            var topExistingId = Rows[0].EntryId;
            var prepended = new List<ActivityRowViewModel>();
            for (var i = 0; i < logs.Count; i++)
            {
                if (string.Equals(logs[i].Id, topExistingId, StringComparison.Ordinal))
                {
                    for (var j = prepended.Count - 1; j >= 0; j--)
                    {
                        Rows.Insert(0, prepended[j]);
                    }
                    while (Rows.Count > 400)
                    {
                        Rows.RemoveAt(Rows.Count - 1);
                    }
                    if (AutoScrollEnabled)
                    {
                        ScrollToTopRequested?.Invoke(this, EventArgs.Empty);
                    }
                    return;
                }
                prepended.Add(CreateRow(logs[i]));
            }
        }

        RebuildAllRows();

        if (AutoScrollEnabled)
        {
            ScrollToTopRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private ActivityRowViewModel CreateRow(ActivityLogEntry entry)
    {
        var (label, bg, fg) = GetStatusAppearance(entry.Status);
        return new ActivityRowViewModel
        {
            EntryId = entry.Id,
            TimestampText = entry.Timestamp.ToString("HH:mm:ss"),
            Message = entry.Message,
            BadgeText = label,
            BadgeBgHex = bg,
            BadgeFgHex = fg
        };
    }

    private string GetStatusLabel(ActivityStatusKind status) => status switch
    {
        ActivityStatusKind.WarningShown => _localization.GetClean("status_badge_warning", "Warning shown"),
        ActivityStatusKind.Monitoring => _localization.GetClean("status_badge_monitoring", "Monitoring"),
        ActivityStatusKind.Settings => _localization.GetClean("status_badge_settings", "Settings"),
        ActivityStatusKind.Active => _localization.GetClean("status_badge_active", "Active"),
        ActivityStatusKind.Blocked => _localization.GetClean("status_badge_blocked", "Blocked"),
        _ => _localization.GetClean("status_badge_system", "System")
    };

    private (string Label, string Bg, string Fg) GetStatusAppearance(ActivityStatusKind status) => status switch
    {
        ActivityStatusKind.WarningShown => (GetStatusLabel(status), _themeService.WarningBgHex, _themeService.WarningFgHex),
        ActivityStatusKind.Monitoring => (GetStatusLabel(status), _themeService.SuccessBgHex, _themeService.SuccessFgHex),
        ActivityStatusKind.Settings => (GetStatusLabel(status), _themeService.SettingsBgHex, _themeService.SettingsFgHex),
        ActivityStatusKind.Active => (GetStatusLabel(status), _themeService.SuccessBgHex, _themeService.SuccessFgHex),
        ActivityStatusKind.Blocked => (GetStatusLabel(status), _themeService.DangerBgHex, _themeService.DangerFgHex),
        _ => (GetStatusLabel(status), _themeService.NeutralBgHex, _themeService.NeutralFgHex)
    };
}
