using System.Collections.ObjectModel;
using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class TimelineBarItemViewModel : ObservableObject
{
    public string DateKey { get; init; } = string.Empty;
    public string AxisLabel { get; init; } = string.Empty;
    public string TooltipText { get; init; } = string.Empty;
    public bool IsClickable { get; init; }
    public bool IsSelected { get; init; }
    public double BarWidth { get; init; }
    public double SpacerHeight { get; init; }
    public double WorkHeight { get; init; }
    public double BrowserHeight { get; init; }
    public double GamesHeight { get; init; }
    public double SocialHeight { get; init; }
    public double MediaHeight { get; init; }
    public double OtherHeight { get; init; }
    public string SelectionBorderHex { get; init; } = "#00000000";
    public string AxisForegroundHex { get; init; } = "#667085";
}

public sealed class CategoryShareItemViewModel
{
    public string Label { get; init; } = string.Empty;
    public string DurationText { get; init; } = string.Empty;
    public string ShareText { get; init; } = string.Empty;
    public double Percentage { get; init; }
    public string ColorHex { get; init; } = "#2563EB";
}

public sealed class StatAppItemViewModel
{
    public string AppName { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string InitialLetter { get; init; } = "A";
    public string CategoryLabel { get; init; } = string.Empty;
    public string CategoryBadgeBgHex { get; init; } = "#EFF6FF";
    public string CategoryBadgeFgHex { get; init; } = "#2563EB";
    public string SubtitleText { get; init; } = string.Empty;
    public string DurationText { get; init; } = string.Empty;
    public string ShareText { get; init; } = string.Empty;
    public double Percentage { get; init; }
    public bool IsControlled { get; init; }
    public bool IsLimited { get; init; }
    public bool HasActiveRule => IsLimited;
    public bool CanQuickLimit => !IsLimited;
    public string StatusLabel { get; init; } = string.Empty;
    public string ActionButtonLabel { get; init; } = string.Empty;
}

public sealed class StatWebsiteItemViewModel
{
    public string Site { get; init; } = string.Empty;
    public string Browser { get; init; } = string.Empty;
    public string BrowserDisplayName { get; init; } = string.Empty;
    public string SubtitleText { get; init; } = string.Empty;
    public string DurationText { get; init; } = string.Empty;
    public string ShareText { get; init; } = string.Empty;
    public double Percentage { get; init; }
    public bool IsControlled { get; init; }
    public bool CanQuickLimit => !IsControlled;
    public string StatusLabel { get; init; } = string.Empty;
    public string ActionButtonLabel { get; init; } = string.Empty;
}

public sealed partial class StatisticsViewModel : ObservableObject
{
    private const double ChartPlotHeight = 172.0;

    private readonly MonitoringCoordinatorService _coordinator;
    private readonly UsageStatisticsService _statsService;
    private readonly LocalizationService _localization;
    private readonly ThemeService _themeService;
    private bool _syncingDate;
    private DateTimeOffset _lastLiveRefreshUtc = DateTimeOffset.MinValue;

    public ObservableCollection<TimelineBarItemViewModel> TimelineBars { get; } = new();
    public ObservableCollection<CategoryShareItemViewModel> CategoryRows { get; } = new();
    public ObservableCollection<StatAppItemViewModel> AppRows { get; } = new();
    public ObservableCollection<StatWebsiteItemViewModel> WebsiteRows { get; } = new();

    [ObservableProperty] private StatsRangeMode _rangeMode = StatsRangeMode.Week;
    [ObservableProperty] private DateOnly _anchorDate = DateOnly.FromDateTime(DateTime.Now);
    [ObservableProperty] private DateTimeOffset? _selectedDateOffset = DateTimeOffset.Now;
    [ObservableProperty] private int _filterModeIndex;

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

    [ObservableProperty] private string _kpiCoverageTitleText = "Rules coverage";
    [ObservableProperty] private string _kpiCoverageValueText = "0 / 0";
    [ObservableProperty] private string _kpiCoverageSubtitleText = string.Empty;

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
    [ObservableProperty] private string _filterBrowsersText = "Browsers";
    [ObservableProperty] private string _filterWebsitesText = "Websites";
    [ObservableProperty] private string _liveTrackingText = "Live";
    [ObservableProperty] private string? _statusBannerMessage;

    public bool IsViewingLiveToday => AnchorDate == DateOnly.FromDateTime(DateTime.Now) ||
                                      (RangeMode != StatsRangeMode.Day && AnchorDate >= DateOnly.FromDateTime(DateTime.Now).AddDays(-6));

    public bool IsDayRange => RangeMode == StatsRangeMode.Day;
    public bool IsWeekRange => RangeMode == StatsRangeMode.Week;
    public bool IsMonthRange => RangeMode == StatsRangeMode.Month;

    private string InactiveSegBgHex => _themeService.IsDarkMode ? "#00000000" : "#00000000";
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
    public bool IsFilterBrowsers => FilterModeIndex == 2;
    public bool IsFilterWebsites => FilterModeIndex == 3;

    public string FilterAllBgHex => IsFilterAll ? ActiveSegBgHex : InactiveSegBgHex;
    public string FilterAllFgHex => IsFilterAll ? ActiveSegFgHex : InactiveSegFgHex;
    public string FilterProgramsBgHex => IsFilterPrograms ? ActiveSegBgHex : InactiveSegBgHex;
    public string FilterProgramsFgHex => IsFilterPrograms ? ActiveSegFgHex : InactiveSegFgHex;
    public string FilterBrowsersBgHex => IsFilterBrowsers ? ActiveSegBgHex : InactiveSegBgHex;
    public string FilterBrowsersFgHex => IsFilterBrowsers ? ActiveSegFgHex : InactiveSegFgHex;
    public string FilterWebsitesBgHex => IsFilterWebsites ? ActiveSegBgHex : InactiveSegBgHex;
    public string FilterWebsitesFgHex => IsFilterWebsites ? ActiveSegFgHex : InactiveSegFgHex;

    public bool ShowAppsSection => FilterModeIndex != 3;
    public bool ShowWebsitesSection => FilterModeIndex == 0 || FilterModeIndex == 3;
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
            var today = DateOnly.FromDateTime(DateTime.Now);
            if (AnchorDate > today) return;
            if ((DateTimeOffset.UtcNow - _lastLiveRefreshUtc).TotalSeconds >= 2.0)
            {
                _lastLiveRefreshUtc = DateTimeOffset.UtcNow;
                Refresh();
            }
        };
        _localization.LanguageChanged += (_, _) =>
        {
            RefreshLocalizedLabels();
            Refresh();
        };
        _themeService.ThemeChanged += (_, _) => Refresh();

        RefreshLocalizedLabels();
        Refresh();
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
    public void SelectFilterBrowsers() => SetFilter(2);

    [RelayCommand]
    public void SelectFilterWebsites() => SetFilter(3);

    public void InspectDayBucket(string dateKey)
    {
        if (!DateOnly.TryParse(dateKey, out var parsed)) return;
        SetAnchorDate(parsed);
        if (RangeMode != StatsRangeMode.Day)
        {
            SetRange(StatsRangeMode.Day);
        }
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
        OnPropertyChanged(nameof(IsFilterBrowsers));
        OnPropertyChanged(nameof(IsFilterWebsites));
        OnPropertyChanged(nameof(FilterAllBgHex));
        OnPropertyChanged(nameof(FilterAllFgHex));
        OnPropertyChanged(nameof(FilterProgramsBgHex));
        OnPropertyChanged(nameof(FilterProgramsFgHex));
        OnPropertyChanged(nameof(FilterBrowsersBgHex));
        OnPropertyChanged(nameof(FilterBrowsersFgHex));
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
        KpiCoverageTitleText = _localization.GetClean("stats_kpi_tracked_coverage", "Rules coverage");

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
        FilterBrowsersText = _localization.GetClean("stats_filter_browsers", "Browsers");
        FilterWebsitesText = _localization.GetClean("stats_filter_websites", "Websites");
        LiveTrackingText = _localization.GetClean("stats_live_badge", "Live");
    }

    public void Refresh()
    {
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

        var history = _coordinator.GetDailyHistorySnapshot();
        var agg = _statsService.Aggregate(history, RangeMode, AnchorDate, dayNames);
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

        var limitedApps = _coordinator.State.Timers.Values
            .SelectMany(t => RuleEngineService.ResolveTimerTargetApps(t, _coordinator.State.Groups))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var scheduledApps = _coordinator.State.Schedules
            .SelectMany(s =>
            {
                var set = new List<string>(s.AppNames);
                foreach (var gid in s.GroupIds)
                {
                    if (_coordinator.State.Groups.TryGetValue(gid, out var g))
                    {
                        set.AddRange(g.AppNames);
                    }
                }
                return set;
            })
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var controlledCount = agg.Apps.Count(a => limitedApps.Contains(a.App) || scheduledApps.Contains(a.App));
        KpiCoverageValueText = $"{controlledCount} / {agg.Apps.Count}";
        OnPropertyChanged(nameof(IsViewingLiveToday));
        KpiCoverageSubtitleText = _localization.FormatClean(
            "stats_kpi_peak_hour",
            "Peak at {hour}",
            ("hour", $"{agg.PeakHourIndex:D2}:00"));

        // Timeline bars
        var maxSec = agg.Timeline.Count > 0 ? agg.Timeline.Max(b => b.TotalSeconds) : 0;
        if (maxSec <= 0) maxSec = 3600;

        TimelineBars.Clear();
        var barWidth = RangeMode == StatsRangeMode.Week ? 44.0 : RangeMode == StatsRangeMode.Day ? 18.0 : 15.0;
        for (var i = 0; i < agg.Timeline.Count; i++)
        {
            var b = agg.Timeline[i];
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

            TimelineBars.Add(new TimelineBarItemViewModel
            {
                DateKey = b.Key,
                AxisLabel = showAxis ? b.Label : string.Empty,
                TooltipText = $"{b.SubLabel}: {KeywordMatcherService.FormatBudgetDuration(b.TotalSeconds)}",
                IsClickable = RangeMode != StatsRangeMode.Day && b.TotalSeconds > 0,
                IsSelected = b.IsSelectedDay,
                BarWidth = barWidth,
                SpacerHeight = Math.Max(0, ChartPlotHeight - totalBarHeight),
                WorkHeight = workH,
                BrowserHeight = browserH,
                GamesHeight = gamesH,
                SocialHeight = socialH,
                MediaHeight = mediaH,
                OtherHeight = otherH,
                SelectionBorderHex = b.IsSelectedDay ? "#2563EB" : "#00000000",
                AxisForegroundHex = b.IsSelectedDay
                    ? (isDark ? "#60A5FA" : "#2563EB")
                    : (isDark ? "#94A3B8" : "#667085")
            });
        }

        // Category rows
        CategoryRows.Clear();
        foreach (var c in agg.Categories)
        {
            CategoryRows.Add(new CategoryShareItemViewModel
            {
                Label = GetCategoryLabel(c.Category),
                DurationText = KeywordMatcherService.FormatBudgetDuration(c.Seconds),
                ShareText = $"{c.Percentage:0.#}%",
                Percentage = c.Percentage,
                ColorHex = GetCategoryColorHex(c.Category)
            });
        }

        // Filtered app rows
        var setLimitBtnText = _localization.GetClean("stats_action_set_limit", "+ Set limit");
        var ruleActiveTag = _localization.GetClean("stats_action_kw_configured", "Rule active");

        var appsFiltered = FilterModeIndex switch
        {
            1 => agg.Apps.Where(a => !a.IsBrowser),
            2 => agg.Apps.Where(a => a.IsBrowser),
            3 => Enumerable.Empty<AggregatedAppResult>(),
            _ => agg.Apps
        };

        AppRows.Clear();
        foreach (var app in appsFiltered)
        {
            var isLimited = limitedApps.Contains(app.App);
            var isScheduled = scheduledApps.Contains(app.App);
            var clean = CleanAppTitle(app.App);
            var initial = string.IsNullOrEmpty(clean) ? "A" : char.ToUpperInvariant(clean[0]).ToString();
            var catHex = GetCategoryColorHex(app.Category);

            AppRows.Add(new StatAppItemViewModel
            {
                AppName = app.App,
                DisplayName = clean,
                InitialLetter = initial,
                CategoryLabel = GetCategoryLabel(app.Category),
                CategoryBadgeBgHex = isDark ? "#1E293B" : "#F2F4F7",
                CategoryBadgeFgHex = catHex,
                SubtitleText = string.IsNullOrWhiteSpace(app.LastTitle) ? app.App : $"{app.App} · {app.LastTitle}",
                DurationText = KeywordMatcherService.FormatBudgetDuration(app.Seconds),
                ShareText = $"{app.Percentage:0.#}%",
                Percentage = app.Percentage,
                IsControlled = isLimited || isScheduled,
                IsLimited = isLimited,
                StatusLabel = isLimited ? ruleActiveTag : string.Empty,
                ActionButtonLabel = setLimitBtnText
            });
        }

        // Website rows
        var limitedKeywords = _coordinator.State.KeywordRulesByTimer.Values
            .Where(k => k.Enabled)
            .SelectMany(k => k.Keywords)
            .Concat(_coordinator.State.Groups.Values
                .SelectMany(g => g.MemberKeywordRules.Values)
                .Where(k => k.Enabled)
                .SelectMany(k => k.Keywords))
            .Select(w => w.Trim().ToLowerInvariant())
            .Where(w => !string.IsNullOrEmpty(w))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var limitSiteBtnText = _localization.GetClean("stats_action_limit_site", "+ Limit site");
        WebsiteRows.Clear();
        foreach (var site in agg.Websites)
        {
            var baseName = System.Text.RegularExpressions.Regex.Replace(site.Site, @"\.[a-z.]+$", string.Empty);
            var isSiteLimited = limitedKeywords.Contains(site.Site) || limitedKeywords.Contains(baseName);
            var browserClean = CleanAppTitle(site.Browser);
            var viaText = _localization.FormatClean("stats_via_browser", "via {browser}", ("browser", browserClean));

            WebsiteRows.Add(new StatWebsiteItemViewModel
            {
                Site = site.Site,
                Browser = site.Browser,
                BrowserDisplayName = browserClean,
                SubtitleText = string.IsNullOrWhiteSpace(site.LastTitle) ? viaText : $"{viaText} · {site.LastTitle}",
                DurationText = KeywordMatcherService.FormatBudgetDuration(site.Seconds),
                ShareText = $"{site.Percentage:0.#}%",
                Percentage = site.Percentage,
                IsControlled = isSiteLimited,
                StatusLabel = ruleActiveTag,
                ActionButtonLabel = limitSiteBtnText
            });
        }

        NotifySegmentStylingProperties();
        OnPropertyChanged(nameof(HasTimelineData));
        OnPropertyChanged(nameof(HasNoTimelineData));
        OnPropertyChanged(nameof(HasApps));
        OnPropertyChanged(nameof(HasNoApps));
        OnPropertyChanged(nameof(HasWebsites));
        OnPropertyChanged(nameof(HasNoWebsites));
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
