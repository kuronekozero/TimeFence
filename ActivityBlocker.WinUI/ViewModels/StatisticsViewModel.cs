using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class TimelineBarItemViewModel : ObservableObject
{
    [ObservableProperty] private string _dateKey = string.Empty;
    [ObservableProperty] private string _axisLabel = string.Empty;
    [ObservableProperty] private string _tooltipText = string.Empty;
    [ObservableProperty] private bool _isClickable;
    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private double _barWidth;
    [ObservableProperty] private double _spacerHeight;
    [ObservableProperty] private double _workHeight;
    [ObservableProperty] private double _browserHeight;
    [ObservableProperty] private double _gamesHeight;
    [ObservableProperty] private double _socialHeight;
    [ObservableProperty] private double _mediaHeight;
    [ObservableProperty] private double _otherHeight;
    [ObservableProperty] private string _selectionBorderHex = "#00000000";
    [ObservableProperty] private string _axisForegroundHex = "#667085";
}

public sealed partial class CategoryShareItemViewModel : ObservableObject
{
    public AppCategory Category { get; init; }

    [ObservableProperty] private string _label = string.Empty;
    [ObservableProperty] private string _durationText = string.Empty;
    [ObservableProperty] private string _shareText = string.Empty;
    [ObservableProperty] private double _percentage;
    [ObservableProperty] private string _colorHex = "#2563EB";
}

public sealed partial class StatAppItemViewModel : ObservableObject
{
    public string AppName { get; init; } = string.Empty;

    [ObservableProperty] private string _displayName = string.Empty;
    [ObservableProperty] private string _initialLetter = "A";
    [ObservableProperty] private string _categoryLabel = string.Empty;
    [ObservableProperty] private string _categoryBadgeBgHex = "#EFF6FF";
    [ObservableProperty] private string _categoryBadgeFgHex = "#2563EB";
    [ObservableProperty] private string _subtitleText = string.Empty;
    [ObservableProperty] private string _durationText = string.Empty;
    [ObservableProperty] private string _shareText = string.Empty;
    [ObservableProperty] private double _percentage;
    [ObservableProperty] private bool _isControlled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveRule))]
    [NotifyPropertyChangedFor(nameof(CanQuickLimit))]
    private bool _isLimited;

    public bool HasActiveRule => IsLimited;
    public bool CanQuickLimit => !IsLimited;

    [ObservableProperty] private string _statusLabel = string.Empty;
    [ObservableProperty] private string _actionButtonLabel = string.Empty;
}

public sealed partial class StatWebsiteItemViewModel : ObservableObject
{
    public string Site { get; init; } = string.Empty;

    [ObservableProperty] private string _browser = string.Empty;
    [ObservableProperty] private string _browserDisplayName = string.Empty;
    [ObservableProperty] private string _subtitleText = string.Empty;
    [ObservableProperty] private string _durationText = string.Empty;
    [ObservableProperty] private string _shareText = string.Empty;
    [ObservableProperty] private double _percentage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanQuickLimit))]
    private bool _isControlled;

    public bool CanQuickLimit => !IsControlled;

    [ObservableProperty] private string _statusLabel = string.Empty;
    [ObservableProperty] private string _actionButtonLabel = string.Empty;
}

public sealed partial class StatisticsViewModel : ObservableObject
{
    private const double ChartPlotHeight = 172.0;
    private const int InitialRowLimit = 12;

    private readonly MonitoringCoordinatorService _coordinator;
    private readonly UsageStatisticsService _statsService;
    private readonly LocalizationService _localization;
    private readonly ThemeService _themeService;
    private bool _syncingDate;
    private bool _isViewActive;
    private long _lastRenderedStateVersion = -1;
    private DateOnly _lastRenderedDate = DateOnly.MinValue;
    private DateTimeOffset _lastLiveRefreshUtc = DateTimeOffset.MinValue;
    private bool _lastIsViewingLiveToday;
    private bool _lastHasTimelineData;
    private bool _lastHasApps;
    private bool _lastHasWebsites;

    [GeneratedRegex(@"\.[a-z.]+$")]
    private static partial Regex SiteTldRegex();

    public ObservableCollection<TimelineBarItemViewModel> TimelineBars { get; } = new();
    public ObservableCollection<CategoryShareItemViewModel> CategoryRows { get; } = new();
    public ObservableCollection<StatAppItemViewModel> AppRows { get; } = new();
    public ObservableCollection<StatWebsiteItemViewModel> WebsiteRows { get; } = new();

    [ObservableProperty] private StatsRangeMode _rangeMode = StatsRangeMode.Week;
    [ObservableProperty] private DateOnly _anchorDate = DateOnly.FromDateTime(DateTime.Now);
    [ObservableProperty] private DateTimeOffset? _selectedDateOffset = DateTimeOffset.Now;
    [ObservableProperty] private int _filterModeIndex;
    [ObservableProperty] private bool _showAllApps;
    [ObservableProperty] private bool _showAllWebsites;
    [ObservableProperty] private bool _hasMoreApps;
    [ObservableProperty] private bool _hasMoreWebsites;
    [ObservableProperty] private string _appsToggleButtonText = string.Empty;
    [ObservableProperty] private string _websitesToggleButtonText = string.Empty;

    [ObservableProperty] private string _pageTitleText = "Statistics";
    [ObservableProperty] private string _pageSubtitleText = "Daily screen time breakdown across apps, browsers, and websites.";
    [ObservableProperty] private string _rangeDayText = "Day";
    [ObservableProperty] private string _rangeWeekText = "Week";
    [ObservableProperty] private string _rangeMonthText = "Month";
    [ObservableProperty] private string _todayButtonText = "Today";

    [ObservableProperty] private string _kpiTotalTitleText = "Total screen time";
    [ObservableProperty] private string _kpiTotalValueText = "0 s";
    [ObservableProperty] private string _kpiTotalSubtitleText = string.Empty;
    [ObservableProperty] private string _kpiDeltaText = string.Empty;
    [ObservableProperty] private bool _hasComparisonDelta;

    [ObservableProperty] private string _kpiTopAppTitleText = "Most used app";
    [ObservableProperty] private string _kpiTopAppValueText = "—";
    [ObservableProperty] private string _kpiTopAppSubtitleText = string.Empty;

    [ObservableProperty] private string _kpiTopSiteTitleText = "Top website";
    [ObservableProperty] private string _kpiTopSiteValueText = "—";
    [ObservableProperty] private string _kpiTopSiteSubtitleText = string.Empty;

    [ObservableProperty] private string _timelineTitleText = "Daily usage over week";
    [ObservableProperty] private string _timelineHintText = "Click any day bar to inspect that day's hourly activity";
    [ObservableProperty] private string _periodRangeLabel = string.Empty;
    [ObservableProperty] private string _categoriesHeadingText = "Category share";
    [ObservableProperty] private string _appsHeadingText = "Applications";
    [ObservableProperty] private string _websitesHeadingText = "Websites (from browser titles)";
    [ObservableProperty] private string _emptyDayText = "No tracked usage recorded for this date yet.";
    [ObservableProperty] private string _noSitesText = "No browser website titles captured in this period yet.";
    [ObservableProperty] private string _filterAllText = "All";
    [ObservableProperty] private string _filterProgramsText = "Programs";
    [ObservableProperty] private string _filterWebsitesText = "Websites";
    [ObservableProperty] private string _liveTrackingText = "Live";
    [ObservableProperty] private string? _statusBannerMessage;

    public bool IsViewActive => _isViewActive;

    public bool IsViewingLiveToday => IsTodayInViewedPeriod(DateOnly.FromDateTime(DateTime.Now));

    private bool IsTodayInViewedPeriod(DateOnly today)
    {
        var (start, end, _) = UsageStatisticsService.GetPeriodDateBounds(RangeMode, AnchorDate);
        return today >= start && today <= end;
    }

    public bool IsDayRange => RangeMode == StatsRangeMode.Day;
    public bool IsWeekRange => RangeMode == StatsRangeMode.Week;
    public bool IsMonthRange => RangeMode == StatsRangeMode.Month;

    private string InactiveSegBgHex => "#00000000";
    private string InactiveSegFgHex => _themeService.IsDarkMode ? "#CBD5E1" : "#344054";
    private string ActiveSegBgHex => _themeService.IsDarkMode ? "#3B82F6" : "#2563EB";
    private const string ActiveSegFgHex = "#FFFFFF";

    public string RangeDayBgHex => IsDayRange ? ActiveSegBgHex : InactiveSegBgHex;
    public string RangeDayFgHex => IsDayRange ? ActiveSegFgHex : InactiveSegFgHex;
    public string RangeWeekBgHex => IsWeekRange ? ActiveSegBgHex : InactiveSegBgHex;
    public string RangeWeekFgHex => IsWeekRange ? ActiveSegFgHex : InactiveSegFgHex;
    public string RangeMonthBgHex => IsMonthRange ? ActiveSegBgHex : InactiveSegBgHex;
    public string RangeMonthFgHex => IsMonthRange ? ActiveSegFgHex : InactiveSegFgHex;

    public bool IsFilterAll => FilterModeIndex == 0;
    public bool IsFilterPrograms => FilterModeIndex == 1;
    public bool IsFilterWebsites => FilterModeIndex == 2;

    public string FilterAllBgHex => IsFilterAll ? ActiveSegBgHex : InactiveSegBgHex;
    public string FilterAllFgHex => IsFilterAll ? ActiveSegFgHex : InactiveSegFgHex;
    public string FilterProgramsBgHex => IsFilterPrograms ? ActiveSegBgHex : InactiveSegBgHex;
    public string FilterProgramsFgHex => IsFilterPrograms ? ActiveSegFgHex : InactiveSegFgHex;
    public string FilterWebsitesBgHex => IsFilterWebsites ? ActiveSegBgHex : InactiveSegBgHex;
    public string FilterWebsitesFgHex => IsFilterWebsites ? ActiveSegFgHex : InactiveSegFgHex;

    public bool ShowAppsSection => FilterModeIndex != 2;
    public bool ShowWebsitesSection => FilterModeIndex == 0 || FilterModeIndex == 2;
    public bool HasTimelineData => TimelineBars.Any(b => (ChartPlotHeight - b.SpacerHeight) > 0.5);
    public bool HasNoTimelineData => !HasTimelineData;
    public bool HasApps => AppRows.Count > 0;
    public bool HasNoApps => AppRows.Count == 0;
    public bool HasWebsites => WebsiteRows.Count > 0;
    public bool HasNoWebsites => WebsiteRows.Count == 0;

    public StatisticsViewModel(
        MonitoringCoordinatorService coordinator,
        UsageStatisticsService statsService,
        LocalizationService localization,
        ThemeService themeService)
    {
        _coordinator = coordinator;
        _statsService = statsService;
        _localization = localization;
        _themeService = themeService;

        _coordinator.StateUpdated += (_, _) =>
        {
            if (!_isViewActive) return;
            var today = DateOnly.FromDateTime(DateTime.Now);
            if (!IsTodayInViewedPeriod(today)) return;
            if ((DateTimeOffset.UtcNow - _lastLiveRefreshUtc).TotalSeconds >= 2.0)
            {
                _lastLiveRefreshUtc = DateTimeOffset.UtcNow;
                Refresh();
            }
        };
        _localization.LanguageChanged += (_, _) =>
        {
            _lastRenderedStateVersion = -1;
            RefreshLocalizedLabels();
            if (_isViewActive) Refresh();
        };
        _themeService.ThemeChanged += (_, _) =>
        {
            _lastRenderedStateVersion = -1;
            NotifySegmentStylingProperties();
            if (_isViewActive) Refresh();
        };

        _lastIsViewingLiveToday = IsViewingLiveToday;
        RefreshLocalizedLabels();
    }

    public void SetViewActive(bool isActive)
    {
        _isViewActive = isActive;
        if (isActive)
        {
            _lastLiveRefreshUtc = DateTimeOffset.UtcNow;
            var today = DateOnly.FromDateTime(DateTime.Now);
            if (_lastRenderedStateVersion != _coordinator.StateVersion || _lastRenderedDate != today)
            {
                Refresh();
            }
        }
        else
        {
            _lastLiveRefreshUtc = DateTimeOffset.MinValue;
        }
    }

    public void EnsureActiveRefresh()
    {
        _isViewActive = true;
        _lastLiveRefreshUtc = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(DateTime.Now);
        if (_lastRenderedStateVersion != _coordinator.StateVersion || _lastRenderedDate != today)
        {
            Refresh();
        }
    }

    partial void OnSelectedDateOffsetChanged(DateTimeOffset? value)
    {
        if (_syncingDate || !value.HasValue) return;
        var next = DateOnly.FromDateTime(value.Value.DateTime);
        if (next != AnchorDate)
        {
            AnchorDate = next;
            Refresh();
        }
    }

    [RelayCommand]
    public void SetRangeDay() => SetRange(StatsRangeMode.Day);

    [RelayCommand]
    public void SetRangeWeek() => SetRange(StatsRangeMode.Week);

    [RelayCommand]
    public void SetRangeMonth() => SetRange(StatsRangeMode.Month);

    [RelayCommand]
    public void PreviousPeriod()
    {
        SetAnchorDate(UsageStatisticsService.ShiftAnchorDate(AnchorDate, RangeMode, -1));
    }

    [RelayCommand]
    public void NextPeriod()
    {
        SetAnchorDate(UsageStatisticsService.ShiftAnchorDate(AnchorDate, RangeMode, 1));
    }

    [RelayCommand]
    public void JumpToday()
    {
        SetAnchorDate(DateOnly.FromDateTime(DateTime.Now));
    }

    [RelayCommand]
    public void SelectFilterAll() => SetFilter(0);

    [RelayCommand]
    public void SelectFilterPrograms() => SetFilter(1);

    [RelayCommand]
    public void SelectFilterWebsites() => SetFilter(2);

    [RelayCommand]
    public void ToggleShowAllApps()
    {
        ShowAllApps = !ShowAllApps;
        Refresh();
    }

    [RelayCommand]
    public void ToggleShowAllWebsites()
    {
        ShowAllWebsites = !ShowAllWebsites;
        Refresh();
    }

    public void InspectDayBucket(string dateKey)
    {
        if (!DateOnly.TryParse(dateKey, out var parsed)) return;
        var rangeChanged = RangeMode != StatsRangeMode.Day;
        var dateChanged = AnchorDate != parsed;
        if (!rangeChanged && !dateChanged) return;

        _syncingDate = true;
        AnchorDate = parsed;
        SelectedDateOffset = new DateTimeOffset(parsed.ToDateTime(TimeOnly.MinValue));
        _syncingDate = false;

        if (rangeChanged)
        {
            RangeMode = StatsRangeMode.Day;
            NotifySegmentStylingProperties();
            RefreshLocalizedLabels();
        }

        Refresh();
    }

    public void NotifyLimitSaved(string targetLabel, string? site = null)
    {
        StatusBannerMessage = !string.IsNullOrWhiteSpace(site)
            ? _localization.FormatClean(
                "stats_site_limit_saved",
                "Active limit saved for {site} in {browser}.",
                ("site", site),
                ("browser", CleanAppTitle(targetLabel)))
            : _localization.FormatClean(
                "stats_app_limit_saved",
                "Active limit saved for {app}.",
                ("app", CleanAppTitle(targetLabel)));
        Refresh();
    }

    private void SetRange(StatsRangeMode mode)
    {
        if (RangeMode == mode) return;
        RangeMode = mode;
        NotifySegmentStylingProperties();
        RefreshLocalizedLabels();
        Refresh();
    }

    private void SetFilter(int index)
    {
        FilterModeIndex = index;
        NotifySegmentStylingProperties();
        OnPropertyChanged(nameof(ShowAppsSection));
        OnPropertyChanged(nameof(ShowWebsitesSection));
        Refresh();
    }

    private void NotifySegmentStylingProperties()
    {
        OnPropertyChanged(nameof(IsDayRange));
        OnPropertyChanged(nameof(IsWeekRange));
        OnPropertyChanged(nameof(IsMonthRange));
        OnPropertyChanged(nameof(RangeDayBgHex));
        OnPropertyChanged(nameof(RangeDayFgHex));
        OnPropertyChanged(nameof(RangeWeekBgHex));
        OnPropertyChanged(nameof(RangeWeekFgHex));
        OnPropertyChanged(nameof(RangeMonthBgHex));
        OnPropertyChanged(nameof(RangeMonthFgHex));
        OnPropertyChanged(nameof(IsFilterAll));
        OnPropertyChanged(nameof(IsFilterPrograms));
        OnPropertyChanged(nameof(IsFilterWebsites));
        OnPropertyChanged(nameof(FilterAllBgHex));
        OnPropertyChanged(nameof(FilterAllFgHex));
        OnPropertyChanged(nameof(FilterProgramsBgHex));
        OnPropertyChanged(nameof(FilterProgramsFgHex));
        OnPropertyChanged(nameof(FilterWebsitesBgHex));
        OnPropertyChanged(nameof(FilterWebsitesFgHex));
    }

    private void SetAnchorDate(DateOnly date)
    {
        _syncingDate = true;
        AnchorDate = date;
        SelectedDateOffset = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue));
        _syncingDate = false;
        Refresh();
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("stats_title", "Statistics");
        PageSubtitleText = _localization.GetClean("stats_subtitle", "Daily screen time breakdown across apps, browsers, and websites.");
        RangeDayText = _localization.GetClean("stats_range_day", "Day");
        RangeWeekText = _localization.GetClean("stats_range_week", "Week");
        RangeMonthText = _localization.GetClean("stats_range_month", "Month");
        TodayButtonText = _localization.GetClean("stats_today_btn", "Today");

        KpiTotalTitleText = _localization.GetClean("stats_kpi_total_time", "Total screen time");
        KpiTopAppTitleText = _localization.GetClean("stats_kpi_top_app", "Most used app");
        KpiTopSiteTitleText = _localization.GetClean("stats_kpi_top_site", "Top website");

        TimelineTitleText = RangeMode switch
        {
            StatsRangeMode.Day => _localization.GetClean("stats_chart_timeline_day", "Hourly breakdown"),
            StatsRangeMode.Week => _localization.GetClean("stats_chart_timeline_week", "Daily usage over week"),
            _ => _localization.GetClean("stats_chart_timeline_month", "Daily usage over month")
        };
        TimelineHintText = RangeMode == StatsRangeMode.Day
            ? AnchorDate.ToString("yyyy-MM-dd")
            : _localization.GetClean("stats_chart_timeline_hint", "Click any day bar to inspect that day's hourly activity");

        CategoriesHeadingText = _localization.GetClean("stats_chart_categories", "Category share");
        AppsHeadingText = _localization.GetClean("stats_apps_heading", "Applications");
        WebsitesHeadingText = _localization.GetClean("stats_websites_heading", "Websites (from browser titles)");
        EmptyDayText = _localization.GetClean("stats_empty_day", "No tracked usage recorded for this date yet.");
        NoSitesText = _localization.GetClean("stats_no_sites", "No browser website titles captured in this period yet.");

        FilterAllText = _localization.GetClean("stats_filter_all", "All");
        FilterProgramsText = _localization.GetClean("stats_filter_programs", "Programs");
        FilterWebsitesText = _localization.GetClean("stats_filter_websites", "Websites");
        LiveTrackingText = _localization.GetClean("stats_live_badge", "Live");
    }

    public void Refresh()
    {
        try
        {
            RefreshCore();
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Statistics.Refresh", "Failed refreshing statistics view", ex);
        }
    }

    private void RefreshCore()
    {
        var stateVersion = _coordinator.StateVersion;
        var renderedDate = DateOnly.FromDateTime(DateTime.Now);

        var dayNames = new[]
        {
            _localization.GetClean("day_mon", "Mon"),
            _localization.GetClean("day_tue", "Tue"),
            _localization.GetClean("day_wed", "Wed"),
            _localization.GetClean("day_thu", "Thu"),
            _localization.GetClean("day_fri", "Fri"),
            _localization.GetClean("day_sat", "Sat"),
            _localization.GetClean("day_sun", "Sun")
        };

        var stateSnapshot = _coordinator.ReadState(state =>
        {
            var history = new Dictionary<string, DailyUsageSnapshot>(state.DailyHistory, StringComparer.Ordinal);

            var limited = state.Timers.Values
                .SelectMany(t => RuleEngineService.ResolveTimerTargetApps(t, state.Groups))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var scheduled = state.Schedules
                .SelectMany(s =>
                {
                    var set = new List<string>(s.AppNames);
                    foreach (var gid in s.GroupIds)
                    {
                        if (state.Groups.TryGetValue(gid, out var g))
                        {
                            set.AddRange(g.AppNames);
                        }
                    }
                    return set;
                })
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var kwSet = state.KeywordRulesByTimer.Values
                .Where(k => k.Enabled)
                .SelectMany(k => k.Keywords)
                .Concat(state.Groups.Values
                    .SelectMany(g => g.MemberKeywordRules.Values)
                    .Where(k => k.Enabled)
                    .SelectMany(k => k.Keywords))
                .Select(w => w.Trim().ToLowerInvariant())
                .Where(w => !string.IsNullOrEmpty(w))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            return (history, limited, scheduled, kwSet);
        });

        var agg = _statsService.Aggregate(stateSnapshot.history, RangeMode, AnchorDate, dayNames);
        var isDark = _themeService.IsDarkMode;

        PeriodRangeLabel = RangeMode switch
        {
            StatsRangeMode.Day => AnchorDate.ToString("yyyy-MM-dd"),
            StatsRangeMode.Week => $"{agg.PeriodStart:yyyy-MM-dd} — {agg.PeriodEnd:yyyy-MM-dd}",
            _ => AnchorDate.ToString("yyyy-MM")
        };
        if (RangeMode == StatsRangeMode.Day)
        {
            TimelineHintText = PeriodRangeLabel;
        }

        KpiTotalValueText = KeywordMatcherService.FormatBudgetDuration(agg.TotalSeconds);
        KpiTotalSubtitleText = agg.ActiveDaysCount > 1
            ? $"{PeriodRangeLabel} · {_localization.FormatClean("stats_kpi_daily_avg", "{avg} / active day", ("avg", KeywordMatcherService.FormatBudgetDuration(agg.AveragePerActiveDaySeconds)))}"
            : PeriodRangeLabel;

        HasComparisonDelta = agg.ComparisonDeltaPercent.HasValue;
        KpiDeltaText = agg.ComparisonDeltaPercent.HasValue
            ? $"{(agg.ComparisonDeltaPercent.Value > 0 ? "+" : string.Empty)}{agg.ComparisonDeltaPercent.Value}%"
            : string.Empty;

        var topApp = agg.Apps.FirstOrDefault();
        KpiTopAppValueText = topApp is not null ? CleanAppTitle(topApp.App) : "—";
        KpiTopAppSubtitleText = topApp is not null
            ? $"{KeywordMatcherService.FormatBudgetDuration(topApp.Seconds)} · {topApp.Percentage:0.#}%"
            : _localization.GetClean("stats_kpi_no_data", "No activity yet");

        var topSite = agg.Websites.FirstOrDefault();
        KpiTopSiteValueText = topSite is not null ? topSite.Site : "—";
        KpiTopSiteSubtitleText = topSite is not null
            ? $"{KeywordMatcherService.FormatBudgetDuration(topSite.Seconds)} · {_localization.FormatClean("stats_via_browser", "via {browser}", ("browser", CleanAppTitle(topSite.Browser)))}"
            : _localization.GetClean("stats_kpi_no_data", "No activity yet");

        var limitedApps = stateSnapshot.limited;
        var scheduledApps = stateSnapshot.scheduled;
        var isLiveToday = IsViewingLiveToday;
        if (isLiveToday != _lastIsViewingLiveToday)
        {
            _lastIsViewingLiveToday = isLiveToday;
            OnPropertyChanged(nameof(IsViewingLiveToday));
        }

        // Timeline bars (reuse slot objects by index so switching Day/Week/Month never rebuilds containers)
        var maxSec = agg.Timeline.Count > 0 ? agg.Timeline.Max(b => b.TotalSeconds) : 0;
        if (maxSec <= 0) maxSec = 3600;
        var barWidth = RangeMode == StatsRangeMode.Week ? 44.0 : RangeMode == StatsRangeMode.Day ? 18.0 : 15.0;

        SyncTimelineSlots(
            TimelineBars,
            agg.Timeline,
            (vm, b, i) =>
            {
                var showAxis = RangeMode == StatsRangeMode.Week ||
                               (RangeMode == StatsRangeMode.Day && i % 3 == 0) ||
                               (RangeMode == StatsRangeMode.Month && (i % 5 == 0 || i == agg.Timeline.Count - 1));

                var totalBarHeight = b.TotalSeconds > 0
                    ? Math.Max(6.0, b.TotalSeconds / maxSec * ChartPlotHeight)
                    : 0.0;
                double Scale(AppCategory cat) =>
                    b.TotalSeconds > 0 && totalBarHeight > 0
                        ? b.ByCategory.GetValueOrDefault(cat) / b.TotalSeconds * totalBarHeight
                        : 0.0;

                var workH = Scale(AppCategory.Work);
                var browserH = Scale(AppCategory.Browser);
                var gamesH = Scale(AppCategory.Games);
                var socialH = Scale(AppCategory.Social);
                var mediaH = Scale(AppCategory.Media);
                var otherH = Math.Max(0, totalBarHeight - (workH + browserH + gamesH + socialH + mediaH));

                vm.DateKey = b.Key;
                vm.AxisLabel = showAxis ? b.Label : string.Empty;
                vm.TooltipText = $"{b.SubLabel}: {KeywordMatcherService.FormatBudgetDuration(b.TotalSeconds)}";
                vm.IsClickable = RangeMode != StatsRangeMode.Day && b.TotalSeconds > 0;
                vm.IsSelected = b.IsSelectedDay;
                vm.BarWidth = barWidth;
                vm.SpacerHeight = Math.Max(0, ChartPlotHeight - totalBarHeight);
                vm.WorkHeight = workH;
                vm.BrowserHeight = browserH;
                vm.GamesHeight = gamesH;
                vm.SocialHeight = socialH;
                vm.MediaHeight = mediaH;
                vm.OtherHeight = otherH;
                vm.SelectionBorderHex = b.IsSelectedDay ? "#2563EB" : "#00000000";
                vm.AxisForegroundHex = b.IsSelectedDay
                    ? (isDark ? "#60A5FA" : "#2563EB")
                    : (isDark ? "#94A3B8" : "#667085");
            });

        // Category rows (in-place sync)
        SyncCollectionByKey(
            CategoryRows,
            agg.Categories,
            item => item.Category.ToString(),
            src => src.Category.ToString(),
            src => new CategoryShareItemViewModel { Category = src.Category },
            (vm, c) =>
            {
                vm.Label = GetCategoryLabel(c.Category);
                vm.DurationText = KeywordMatcherService.FormatBudgetDuration(c.Seconds);
                vm.ShareText = $"{c.Percentage:0.#}%";
                vm.Percentage = c.Percentage;
                vm.ColorHex = GetCategoryColorHex(c.Category);
            });

        // Filtered app rows (capped initially for instant open & smooth scrolling, updated in place so hover never sticks)
        var setLimitBtnText = _localization.GetClean("stats_action_set_limit", "+ Set limit");
        var ruleActiveTag = _localization.GetClean("stats_action_kw_configured", "Rule active");

        var allFilteredApps = FilterModeIndex == 2
            ? new List<AggregatedAppResult>()
            : agg.Apps;

        HasMoreApps = allFilteredApps.Count > InitialRowLimit;
        AppsToggleButtonText = HasMoreApps
            ? (ShowAllApps
                ? _localization.GetClean("stats_show_top_apps", "Show top 12")
                : _localization.FormatClean("stats_show_all_apps", "Show all ({count})", ("count", allFilteredApps.Count)))
            : string.Empty;

        var visibleApps = (HasMoreApps && !ShowAllApps
            ? allFilteredApps.Take(InitialRowLimit)
            : allFilteredApps).ToList();

        SyncCollectionByKey(
            AppRows,
            visibleApps,
            item => item.AppName,
            src => src.App,
            src => new StatAppItemViewModel { AppName = src.App },
            (vm, app) =>
            {
                var isLimited = limitedApps.Contains(app.App);
                var isScheduled = scheduledApps.Contains(app.App);
                var clean = CleanAppTitle(app.App);
                var initial = string.IsNullOrEmpty(clean) ? "A" : char.ToUpperInvariant(clean[0]).ToString();
                var catHex = GetCategoryColorHex(app.Category);

                vm.DisplayName = clean;
                vm.InitialLetter = initial;
                vm.CategoryLabel = GetCategoryLabel(app.Category);
                vm.CategoryBadgeBgHex = isDark ? "#1E293B" : "#F2F4F7";
                vm.CategoryBadgeFgHex = catHex;
                vm.SubtitleText = string.IsNullOrWhiteSpace(app.LastTitle) ? app.App : $"{app.App} · {app.LastTitle}";
                vm.DurationText = KeywordMatcherService.FormatBudgetDuration(app.Seconds);
                vm.ShareText = $"{app.Percentage:0.#}%";
                vm.Percentage = app.Percentage;
                vm.IsControlled = isLimited || isScheduled;
                vm.IsLimited = isLimited;
                vm.StatusLabel = isLimited ? ruleActiveTag : string.Empty;
                vm.ActionButtonLabel = setLimitBtnText;
            });

        // Website rows (capped initially, updated in place so "+ Limit site" hover never sticks)
        var limitedKeywords = stateSnapshot.kwSet;
        var limitSiteBtnText = _localization.GetClean("stats_action_limit_site", "+ Limit site");
        var allWebsites = FilterModeIndex == 1
            ? new List<AggregatedWebsiteResult>()
            : agg.Websites;

        HasMoreWebsites = allWebsites.Count > InitialRowLimit;
        WebsitesToggleButtonText = HasMoreWebsites
            ? (ShowAllWebsites
                ? _localization.GetClean("stats_show_top_sites", "Show top 12")
                : _localization.FormatClean("stats_show_all_sites", "Show all ({count})", ("count", allWebsites.Count)))
            : string.Empty;

        var visibleWebsites = (HasMoreWebsites && !ShowAllWebsites
            ? allWebsites.Take(InitialRowLimit)
            : allWebsites).ToList();

        SyncCollectionByKey(
            WebsiteRows,
            visibleWebsites,
            item => item.Site,
            src => src.Site,
            src => new StatWebsiteItemViewModel { Site = src.Site },
            (vm, site) =>
            {
                var baseName = SiteTldRegex().Replace(site.Site, string.Empty);
                var isSiteLimited = limitedKeywords.Contains(site.Site) || limitedKeywords.Contains(baseName);
                var browserClean = CleanAppTitle(site.Browser);
                var viaText = _localization.FormatClean("stats_via_browser", "via {browser}", ("browser", browserClean));

                vm.Browser = site.Browser;
                vm.BrowserDisplayName = browserClean;
                vm.SubtitleText = string.IsNullOrWhiteSpace(site.LastTitle) ? viaText : $"{viaText} · {site.LastTitle}";
                vm.DurationText = KeywordMatcherService.FormatBudgetDuration(site.Seconds);
                vm.ShareText = $"{site.Percentage:0.#}%";
                vm.Percentage = site.Percentage;
                vm.IsControlled = isSiteLimited;
                vm.StatusLabel = ruleActiveTag;
                vm.ActionButtonLabel = limitSiteBtnText;
            });

        var hasTimeline = HasTimelineData;
        if (hasTimeline != _lastHasTimelineData)
        {
            _lastHasTimelineData = hasTimeline;
            OnPropertyChanged(nameof(HasTimelineData));
            OnPropertyChanged(nameof(HasNoTimelineData));
        }

        var hasApps = HasApps;
        if (hasApps != _lastHasApps)
        {
            _lastHasApps = hasApps;
            OnPropertyChanged(nameof(HasApps));
            OnPropertyChanged(nameof(HasNoApps));
        }

        var hasWebsites = HasWebsites;
        if (hasWebsites != _lastHasWebsites)
        {
            _lastHasWebsites = hasWebsites;
            OnPropertyChanged(nameof(HasWebsites));
            OnPropertyChanged(nameof(HasNoWebsites));
        }

        _lastRenderedStateVersion = stateVersion;
        _lastRenderedDate = renderedDate;
    }

    private static void SyncTimelineSlots(
        ObservableCollection<TimelineBarItemViewModel> target,
        IReadOnlyList<TimelineBucketResult> source,
        Action<TimelineBarItemViewModel, TimelineBucketResult, int> updateItem)
    {
        var sharedCount = Math.Min(target.Count, source.Count);
        for (var i = 0; i < sharedCount; i++)
        {
            updateItem(target[i], source[i], i);
        }

        while (target.Count > source.Count)
        {
            target.RemoveAt(target.Count - 1);
        }

        for (var i = target.Count; i < source.Count; i++)
        {
            var created = new TimelineBarItemViewModel();
            updateItem(created, source[i], i);
            target.Add(created);
        }
    }

    private static void SyncCollectionByKey<TItem, TSource>(
        ObservableCollection<TItem> target,
        IReadOnlyList<TSource> source,
        Func<TItem, string> getTargetKey,
        Func<TSource, string> getSourceKey,
        Func<TSource, TItem> createItem,
        Action<TItem, TSource> updateItem)
    {
        var desiredKeys = new HashSet<string>(source.Count, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < source.Count; i++)
        {
            desiredKeys.Add(getSourceKey(source[i]));
        }

        for (var i = target.Count - 1; i >= 0; i--)
        {
            if (!desiredKeys.Contains(getTargetKey(target[i])))
            {
                target.RemoveAt(i);
            }
        }

        for (var i = 0; i < source.Count; i++)
        {
            var src = source[i];
            var srcKey = getSourceKey(src);

            var existingIndex = -1;
            for (var j = i; j < target.Count; j++)
            {
                if (string.Equals(getTargetKey(target[j]), srcKey, StringComparison.OrdinalIgnoreCase))
                {
                    existingIndex = j;
                    break;
                }
            }

            if (existingIndex == i)
            {
                updateItem(target[i], src);
            }
            else if (existingIndex > i)
            {
                target.Move(existingIndex, i);
                updateItem(target[i], src);
            }
            else
            {
                var created = createItem(src);
                updateItem(created, src);
                target.Insert(i, created);
            }
        }
    }

    private string GetCategoryLabel(AppCategory cat) => cat switch
    {
        AppCategory.Work => _localization.GetClean("stats_cat_work", "Work & Dev"),
        AppCategory.Browser => _localization.GetClean("stats_cat_browser", "Browsers"),
        AppCategory.Games => _localization.GetClean("stats_cat_games", "Games"),
        AppCategory.Social => _localization.GetClean("stats_cat_social", "Social"),
        AppCategory.Media => _localization.GetClean("stats_cat_media", "Media"),
        _ => _localization.GetClean("stats_cat_other", "Other")
    };

    private static string GetCategoryColorHex(AppCategory cat) => cat switch
    {
        AppCategory.Work => "#2563EB",
        AppCategory.Browser => "#0EA5E9",
        AppCategory.Games => "#8B5CF6",
        AppCategory.Social => "#16865C",
        AppCategory.Media => "#D97706",
        _ => "#64748B"
    };

    private static string CleanAppTitle(string appName)
    {
        var baseName = appName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? appName[..^4]
            : appName;
        if (string.IsNullOrWhiteSpace(baseName)) return appName;
        return char.ToUpperInvariant(baseName[0]) + baseName[1..];
    }
}
