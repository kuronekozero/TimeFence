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
    public ActivityStatusKind Status { get; init; }
    public string TimestampText { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;

    [ObservableProperty] private string _badgeText = string.Empty;
    [ObservableProperty] private string _badgeBgHex = "#F8FAFC";
    [ObservableProperty] private string _badgeFgHex = "#667085";
}

public sealed partial class ActivitiesViewModel : ObservableObject
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly LocalizationService _localization;
    private readonly ThemeService _themeService;
    private bool _isViewActive;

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
    [ObservableProperty] private string _timeColHeaderText = "TIME";
    [ObservableProperty] private string _eventColHeaderText = "EVENT";
    [ObservableProperty] private string _statusColHeaderText = "STATUS";
    [ObservableProperty] private string _autoScrollValueText = "On";
    [ObservableProperty] private string _autoScrollButtonText = "Pause auto-scroll";
    [ObservableProperty] private string _liveBadgeText = "LIVE  ·  AUTO-SCROLL ON";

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

        _coordinator.LogsChanged += (_, _) =>
        {
            if (_isViewActive) SyncRows();
        };
        _localization.LanguageChanged += (_, _) =>
        {
            RefreshLocalizedLabels();
            if (_isViewActive) RefreshExistingRowAppearances();
        };
        _themeService.ThemeChanged += (_, _) =>
        {
            if (_isViewActive) RefreshExistingRowAppearances();
        };

        RefreshLocalizedLabels();
        SyncRows();
    }

    public void SetViewActive(bool isActive)
    {
        _isViewActive = isActive;
        if (isActive)
        {
            SyncRows();
            RefreshExistingRowAppearances();
        }
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("activities_title", "Activity log");
        PageSubtitleText = _localization.GetClean("activities_subtitle", "A chronological record of detected activity and blocking events.");
        EventsDetectedEyebrowText = _localization.GetClean("activities_events_detected", "EVENTS DETECTED");
        AutoScrollEyebrowText = _localization.GetClean("activities_autoscroll", "AUTO-SCROLL");
        SessionStartedEyebrowText = _localization.GetClean("activities_session_started", "SESSION STARTED");
        RecentEventsHeadingText = _localization.GetClean("activities_recent_events", "Recent events");
        ClearLogButtonText = _localization.GetClean("activities_clear_log", "Clear log");
        ExportLogButtonText = _localization.GetClean("activities_export_log", "Export log");
        TimeColHeaderText = _localization.GetClean("activities_col_time", "TIME");
        EventColHeaderText = _localization.GetClean("activities_col_event", "EVENT");
        StatusColHeaderText = _localization.GetClean("activities_col_status", "STATUS");
        UpdateAutoScrollTexts();
    }

    private void UpdateAutoScrollTexts()
    {
        AutoScrollValueText = AutoScrollEnabled
            ? _localization.GetClean("activities_on", "On")
            : _localization.GetClean("activities_off", "Off");
        AutoScrollButtonText = AutoScrollEnabled
            ? _localization.GetClean("activities_pause_autoscroll", "Pause auto-scroll")
            : _localization.GetClean("activities_resume_autoscroll", "Resume auto-scroll");
        LiveBadgeText = AutoScrollEnabled
            ? _localization.GetClean("activities_live_on", "LIVE  ·  AUTO-SCROLL ON")
            : _localization.GetClean("activities_live_paused", "LIVE  ·  AUTO-SCROLL PAUSED");
    }

    partial void OnAutoScrollEnabledChanged(bool value)
    {
        UpdateAutoScrollTexts();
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
        sb.AppendLine($"TimeFence Activity Log — Exported {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine(new string('-', 64));
        foreach (var entry in _coordinator.ActivityLogs)
        {
            sb.AppendLine($"[{entry.Timestamp:HH:mm:ss}] [{GetStatusLabel(entry.Status)}] {entry.Message}");
        }
        return sb.ToString();
    }

    private void RefreshExistingRowAppearances()
    {
        foreach (var row in Rows)
        {
            var (label, bg, fg) = GetStatusAppearance(row.Status);
            row.BadgeText = label;
            row.BadgeBgHex = bg;
            row.BadgeFgHex = fg;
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

        if (Rows.Count > 0 && string.Equals(Rows[0].EntryId, logs[0].Id, StringComparison.Ordinal))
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

        Rows.Clear();
        for (var i = 0; i < logs.Count; i++)
        {
            Rows.Add(CreateRow(logs[i]));
        }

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
            Status = entry.Status,
            TimestampText = entry.Timestamp.ToString("HH:mm:ss"),
            Message = entry.Message,
            BadgeText = label,
            BadgeBgHex = bg,
            BadgeFgHex = fg
        };
    }

    private string GetStatusLabel(ActivityStatusKind status) => status switch
    {
        ActivityStatusKind.WarningShown => _localization.GetClean("activities_status_warning", "Warning shown"),
        ActivityStatusKind.Monitoring => _localization.GetClean("activities_status_monitoring", "Monitoring"),
        ActivityStatusKind.Settings => _localization.GetClean("activities_status_settings", "Settings"),
        ActivityStatusKind.Active => _localization.GetClean("activities_status_active", "Active"),
        ActivityStatusKind.Blocked => _localization.GetClean("activities_status_blocked", "Blocked"),
        _ => _localization.GetClean("activities_status_system", "System")
    };

    private (string Label, string Bg, string Fg) GetStatusAppearance(ActivityStatusKind status)
    {
        var label = GetStatusLabel(status);
        var isDark = _themeService.IsDarkMode;
        return status switch
        {
            ActivityStatusKind.WarningShown => (label, isDark ? "#451A03" : "#FFFAEB", isDark ? "#FBBF24" : "#B7791F"),
            ActivityStatusKind.Monitoring => (label, isDark ? "#064E3B" : "#ECFDF3", isDark ? "#34D399" : "#16865C"),
            ActivityStatusKind.Settings => (label, isDark ? "#172554" : "#EFF6FF", isDark ? "#60A5FA" : "#2563EB"),
            ActivityStatusKind.Active => (label, isDark ? "#064E3B" : "#ECFDF3", isDark ? "#34D399" : "#16865C"),
            ActivityStatusKind.Blocked => (label, isDark ? "#450A0A" : "#FEF3F2", isDark ? "#F87171" : "#D92D20"),
            _ => (label, isDark ? "#1E293B" : "#F8FAFC", isDark ? "#94A3B8" : "#667085")
        };
    }
}
