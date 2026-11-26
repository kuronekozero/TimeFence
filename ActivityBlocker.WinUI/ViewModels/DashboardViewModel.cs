using System.Collections.ObjectModel;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class ActiveLimitRowViewModel : ObservableObject
{
    public string TimerId { get; init; } = string.Empty;
    public string AppName { get; init; } = string.Empty;
    public string CleanTitle { get; init; } = string.Empty;
    public string InitialLetter { get; init; } = "A";

    [ObservableProperty] private string _subtitleText = "Daily usage";
    [ObservableProperty] private string _usageText = string.Empty;
    [ObservableProperty] private double _progressRatio;
    [ObservableProperty] private string _progressFillHex = "#3B82F6";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusBadgeText))]
    [NotifyPropertyChangedFor(nameof(StatusBadgeBgHex))]
    [NotifyPropertyChangedFor(nameof(StatusBadgeFgHex))]
    private bool _isBlocked;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KeywordButtonLabel))]
    private bool _hasConfiguredRules;

    public string StatusBadgeText => IsBlocked ? "Blocked" : "Active";
    public string StatusBadgeBgHex => IsBlocked ? "#FEF3F2" : "#ECFDF3";
    public string StatusBadgeFgHex => IsBlocked ? "#D92D20" : "#16865C";
    public string KeywordButtonLabel => HasConfiguredRules ? "Keyword rules • On" : "Keyword rules";
}

public sealed partial class DashboardViewModel : ObservableObject
{
    private static readonly string[] ProgressColors = { "#3B82F6", "#8B5CF6", "#16865C" };

    private readonly MonitoringCoordinatorService _coordinator;
    private readonly KeywordMatcherService _keywordMatcher;
    private readonly LocalizationService _localization;

    public ObservableCollection<string> AvailableApps { get; } = new();
    public ObservableCollection<ActiveLimitRowViewModel> ActiveLimits { get; } = new();

    [ObservableProperty] private string? _selectedApp;
    [ObservableProperty] private int _hours = 2;
    [ObservableProperty] private int _minutes = 0;
    [ObservableProperty] private int _seconds = 0;
    [ObservableProperty] private bool _includePreviousUsage = true;
    [ObservableProperty] private string? _validationError;
    [ObservableProperty] private string _appsCountBadgeText = "0 apps";

    [ObservableProperty] private string _pageTitleText = "Dashboard";
    [ObservableProperty] private string _pageSubtitleText = "Set a daily time budget for each application.";
    [ObservableProperty] private string _browseButtonText = "Browse for .exe";
    [ObservableProperty] private string _setLimitButtonText = "Set limit";
    [ObservableProperty] private string _includePreviousUsageText = "Include previous usage";
    [ObservableProperty] private string _activeLimitsHeadingText = "Active limits";

    public bool HasNoActiveLimits => ActiveLimits.Count == 0;

    public DashboardViewModel(
        MonitoringCoordinatorService coordinator,
        KeywordMatcherService keywordMatcher,
        LocalizationService localization)
    {
        _coordinator = coordinator;
        _keywordMatcher = keywordMatcher;
        _localization = localization;
        _includePreviousUsage = coordinator.Settings.IncludePreviousUsage;

        _coordinator.StateUpdated += (_, _) => Refresh();
        _localization.LanguageChanged += (_, _) => RefreshLocalizedLabels();

        RefreshLocalizedLabels();
        Refresh();
    }

    partial void OnIncludePreviousUsageChanged(bool value)
    {
        _coordinator.SetIncludePreviousUsage(value);
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("nav_dashboard", "Dashboard");
        PageSubtitleText = _localization.GetClean("dashboard_subtitle", "Set a daily time budget for each application.");
        BrowseButtonText = _localization.GetClean("browse_button", "Browse for .exe");
        SetLimitButtonText = _localization.GetClean("set_limit_button", "Set limit");
        IncludePreviousUsageText = _localization.GetClean("keep_usage_checkbox", "Include previous usage");
        ActiveLimitsHeadingText = _localization.GetClean("active_limits_title", "Active limits");
    }

    public void Refresh()
    {
        var previousSelection = SelectedApp;
        var apps = _coordinator.GetKnownTrackedAndRunningApps();
        SyncCollectionInPlace(AvailableApps, apps);

        if (!string.IsNullOrWhiteSpace(previousSelection) &&
            AvailableApps.Contains(previousSelection, StringComparer.OrdinalIgnoreCase))
        {
            if (!string.Equals(SelectedApp, previousSelection, StringComparison.OrdinalIgnoreCase))
            {
                SelectedApp = AvailableApps.First(a => string.Equals(a, previousSelection, StringComparison.OrdinalIgnoreCase));
            }
        }
        else if (string.IsNullOrWhiteSpace(SelectedApp) && AvailableApps.Count > 0)
        {
            SelectedApp = AvailableApps[0];
        }

        var orderedTimers = _coordinator.State.Timers.Values
            .OrderBy(t => t.AppName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var existingOrderMatches = ActiveLimits.Count == orderedTimers.Count &&
            ActiveLimits.Select(r => r.TimerId).SequenceEqual(orderedTimers.Select(t => t.Id));

        if (!existingOrderMatches)
        {
            ActiveLimits.Clear();
            for (var index = 0; index < orderedTimers.Count; index++)
            {
                var timer = orderedTimers[index];
                var cleanName = timer.AppName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    ? timer.AppName[..^4]
                    : timer.AppName;
                var initial = string.IsNullOrEmpty(cleanName) ? "A" : char.ToUpperInvariant(cleanName[0]).ToString();

                var row = new ActiveLimitRowViewModel
                {
                    TimerId = timer.Id,
                    AppName = timer.AppName,
                    CleanTitle = cleanName,
                    InitialLetter = initial
                };
                UpdateRowState(row, timer, index);
                ActiveLimits.Add(row);
            }
        }
        else
        {
            for (var index = 0; index < orderedTimers.Count; index++)
            {
                UpdateRowState(ActiveLimits[index], orderedTimers[index], index);
            }
        }

        AppsCountBadgeText = orderedTimers.Count == 1 ? "1 app" : $"{orderedTimers.Count} apps";
        OnPropertyChanged(nameof(HasNoActiveLimits));
    }

    private void UpdateRowState(ActiveLimitRowViewModel row, ActivityBlocker.Core.Models.AppTimer timer, int index)
    {
        _coordinator.State.TimerUsage.TryGetValue(timer.Id, out var usage);
        var usedSec = usage?.TotalSeconds ?? 0;
        var limitSec = Math.Max(1, timer.LimitSeconds);
        var ratio = Math.Clamp(usedSec / limitSec, 0.0, 1.0);
        var isBlocked = _coordinator.State.BlockedForToday.ContainsKey(timer.AppName) || usedSec >= limitSec;

        _coordinator.State.KeywordRulesByTimer.TryGetValue(timer.Id, out var kwRule);
        _coordinator.State.BackgroundConfigsByTimer.TryGetValue(timer.Id, out var bgRule);
        var hasRules = (kwRule?.Enabled == true && kwRule.Keywords.Count > 0) || bgRule?.Enabled == true;

        row.SubtitleText = hasRules ? timer.DisplayName : "Daily usage";
        row.UsageText = $"{KeywordMatcherService.FormatBudgetDuration(usedSec)}  /  {KeywordMatcherService.FormatBudgetDuration(limitSec)}";
        row.ProgressRatio = ratio;
        row.ProgressFillHex = isBlocked ? "#D92D20" : ProgressColors[index % ProgressColors.Length];
        row.IsBlocked = isBlocked;
        row.HasConfiguredRules = hasRules;
    }

    public void SelectBrowsedExecutable(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;
        var exeName = Path.GetFileName(filePath);
        if (!AvailableApps.Contains(exeName, StringComparer.OrdinalIgnoreCase))
        {
            AvailableApps.Add(exeName);
        }

        SelectedApp = exeName;
        ValidationError = null;
    }

    [RelayCommand]
    public void SetLimit()
    {
        ValidationError = null;
        if (string.IsNullOrWhiteSpace(SelectedApp))
        {
            ValidationError = "Please select or browse for an application first.";
            return;
        }

        if (_keywordMatcher.IsProtectedSelfProgram(SelectedApp))
        {
            ValidationError = $"Cannot set time limits on Activity Blocker itself ({SelectedApp}).";
            return;
        }

        if (Hours < 0 || Minutes is < 0 or > 59 || Seconds is < 0 or > 59)
        {
            ValidationError = "Minutes and seconds must be between 0 and 59.";
            return;
        }

        var totalSeconds = (Hours * 3600) + (Minutes * 60) + Seconds;
        if (totalSeconds <= 0)
        {
            ValidationError = "Please set a daily limit of at least 1 second.";
            return;
        }

        _coordinator.AddOrUpdateTimer(SelectedApp, totalSeconds, IncludePreviousUsage);
    }

    private static void SyncCollectionInPlace(ObservableCollection<string> target, IReadOnlyList<string> source)
    {
        if (target.Count == source.Count && target.SequenceEqual(source, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        // Remove stale entries without clearing the whole ComboBox source
        for (var i = target.Count - 1; i >= 0; i--)
        {
            if (!source.Contains(target[i], StringComparer.OrdinalIgnoreCase))
            {
                target.RemoveAt(i);
            }
        }

        // Insert missing items in sorted order
        for (var i = 0; i < source.Count; i++)
        {
            if (i >= target.Count)
            {
                target.Add(source[i]);
            }
            else if (!string.Equals(target[i], source[i], StringComparison.OrdinalIgnoreCase))
            {
                target.Insert(i, source[i]);
            }
        }
    }
}
