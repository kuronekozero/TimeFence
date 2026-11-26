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

    public ObservableCollection<ActivityRowViewModel> Rows { get; } = new();

    [ObservableProperty] private int _eventsDetectedCount;
    [ObservableProperty] private bool _autoScrollEnabled = true;
    [ObservableProperty] private string _sessionStartedTime = string.Empty;

    [ObservableProperty] private string _pageTitleText = "Activity log";
    [ObservableProperty] private string _pageSubtitleText = "A chronological record of detected activity and blocking events.";

    public string AutoScrollValueText => AutoScrollEnabled ? "On" : "Off";
    public string AutoScrollButtonText => AutoScrollEnabled ? "Pause auto-scroll" : "Resume auto-scroll";
    public string LiveBadgeText => AutoScrollEnabled ? "LIVE  ·  AUTO-SCROLL ON" : "LIVE  ·  AUTO-SCROLL PAUSED";

    public event EventHandler? ScrollToTopRequested;

    public ActivitiesViewModel(
        MonitoringCoordinatorService coordinator,
        LocalizationService localization)
    {
        _coordinator = coordinator;
        _localization = localization;
        _sessionStartedTime = _coordinator.SessionStarted.ToString("HH:mm");
        _coordinator.LogsChanged += (_, _) => SyncRows();
        _localization.LanguageChanged += (_, _) => RefreshLocalizedLabels();

        RefreshLocalizedLabels();
        SyncRows();
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("activities_title", "Activity log");
        PageSubtitleText = _localization.GetClean("activities_subtitle", "A chronological record of detected activity and blocking events.");
    }

    partial void OnAutoScrollEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(AutoScrollValueText));
        OnPropertyChanged(nameof(AutoScrollButtonText));
        OnPropertyChanged(nameof(LiveBadgeText));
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

    private void SyncRows()
    {
        var logs = _coordinator.ActivityLogs;
        EventsDetectedCount = logs.Count;

        if (logs.Count == 0)
        {
            Rows.Clear();
            return;
        }

        // Fast-path incremental insert when new top entries arrive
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

    private static ActivityRowViewModel CreateRow(ActivityLogEntry entry)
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

    private static string GetStatusLabel(ActivityStatusKind status) => status switch
    {
        ActivityStatusKind.WarningShown => "Warning shown",
        ActivityStatusKind.Monitoring => "Monitoring",
        ActivityStatusKind.Settings => "Settings",
        ActivityStatusKind.Active => "Active",
        ActivityStatusKind.Blocked => "Blocked",
        _ => "System"
    };

    private static (string Label, string Bg, string Fg) GetStatusAppearance(ActivityStatusKind status) => status switch
    {
        ActivityStatusKind.WarningShown => ("Warning shown", "#FFFAEB", "#B7791F"),
        ActivityStatusKind.Monitoring => ("Monitoring", "#ECFDF3", "#16865C"),
        ActivityStatusKind.Settings => ("Settings", "#EFF6FF", "#2563EB"),
        ActivityStatusKind.Active => ("Active", "#ECFDF3", "#16865C"),
        ActivityStatusKind.Blocked => ("Blocked", "#FEF3F2", "#D92D20"),
        _ => ("System", "#F8FAFC", "#667085")
    };
}
