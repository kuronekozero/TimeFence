using System.Collections.ObjectModel;
using ActivityBlocker.Core.Models;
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
    [ObservableProperty] private string _statusBadgeText = "Active";
    [ObservableProperty] private string _statusBadgeBgHex = "#ECFDF3";
    [ObservableProperty] private string _statusBadgeFgHex = "#16865C";
    [ObservableProperty] private string _keywordButtonLabel = "Keyword rules";
    [ObservableProperty] private string _removeButtonLabel = "Remove";
    [ObservableProperty] private bool _isBlocked;
    [ObservableProperty] private bool _hasConfiguredRules;
}

public sealed partial class DashboardViewModel : ObservableObject
{
    private static readonly string[] ProgressColors = { "#3B82F6", "#8B5CF6", "#16865C" };

    private readonly MonitoringCoordinatorService _coordinator;
    private readonly KeywordMatcherService _keywordMatcher;
    private readonly ScheduleEvaluatorService _scheduleEvaluator;
    private readonly LocalizationService _localization;
    private readonly ThemeService _themeService;

    public ObservableCollection<string> AvailableApps { get; } = new();
    public ObservableCollection<ActiveLimitRowViewModel> ActiveLimits { get; } = new();
    public ObservableCollection<DayToggleViewModel> ActiveWeekDays { get; } = new();

    [ObservableProperty] private string? _selectedApp;
    [ObservableProperty] private int _hours = 2;
    [ObservableProperty] private int _minutes = 0;
    [ObservableProperty] private int _seconds = 0;
    [ObservableProperty] private bool _includePreviousUsage = true;
    [ObservableProperty] private string? _validationError;
    [ObservableProperty] private string _appsCountBadgeText = "0 apps";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDaysOfWeekMode))]
    [NotifyPropertyChangedFor(nameof(IsSpecificDateMode))]
    private int _scheduleModeIndex;

    [ObservableProperty] private DateTimeOffset? _specificDateOffset = DateTimeOffset.Now;

    public bool IsDaysOfWeekMode => ScheduleModeIndex == 1;
    public bool IsSpecificDateMode => ScheduleModeIndex == 2;

    [ObservableProperty] private string _pageTitleText = "Dashboard";
    [ObservableProperty] private string _pageSubtitleText = "Set a time budget and active schedule for each application.";
    [ObservableProperty] private string _addCardEyebrowText = "ADD AN APPLICATION LIMIT";
    [ObservableProperty] private string _applicationLabelText = "Application";
    [ObservableProperty] private string _appPlaceholderText = "Select an application...";
    [ObservableProperty] private string _browseButtonText = "Browse for .exe";
    [ObservableProperty] private string _dailyLimitLabelText = "Time limit";
    [ObservableProperty] private string _hoursShortText = "HOURS";
    [ObservableProperty] private string _minutesShortText = "MINUTES";
    [ObservableProperty] private string _secondsShortText = "SECONDS";
    [ObservableProperty] private string _setLimitButtonText = "Set limit";
    [ObservableProperty] private string _includePreviousUsageText = "Include previous usage";
    [ObservableProperty] private string _activeLimitsHeadingText = "Active limits";
    [ObservableProperty] private string _keywordHintText = "Manage keyword rules & schedules from each row";
    [ObservableProperty] private string _emptyStateText = "No application limits set yet. Choose an application above and click 'Set limit' to start monitoring.";
    [ObservableProperty] private string _scheduleModeLabelText = "Active schedule";
    [ObservableProperty] private string _scheduleEveryDayText = "Every day (forever)";
    [ObservableProperty] private string _scheduleDaysOfWeekText = "Specific days of week";
    [ObservableProperty] private string _scheduleSpecificDateText = "One specific day";
    [ObservableProperty] private string _weekdaysPresetText = "Mon–Fri";
    [ObservableProperty] private string _weekendsPresetText = "Weekends";
    [ObservableProperty] private string _specificDateLabelText = "Active date";

    public ObservableCollection<string> ScheduleModeOptions { get; } = new();

    public bool HasNoActiveLimits => ActiveLimits.Count == 0;

    public DashboardViewModel(
        MonitoringCoordinatorService coordinator,
        KeywordMatcherService keywordMatcher,
        ScheduleEvaluatorService scheduleEvaluator,
        LocalizationService localization,
        ThemeService themeService)
    {
        _coordinator = coordinator;
        _keywordMatcher = keywordMatcher;
        _scheduleEvaluator = scheduleEvaluator;
        _localization = localization;
        _themeService = themeService;
        _includePreviousUsage = coordinator.Settings.IncludePreviousUsage;

        InitWeekDays();

        _coordinator.StateUpdated += (_, _) => Refresh();
        _localization.LanguageChanged += (_, _) =>
        {
            RefreshLocalizedLabels();
            Refresh();
        };
        _themeService.ThemeChanged += (_, _) => Refresh();

        RefreshLocalizedLabels();
        Refresh();
    }

    private void InitWeekDays()
    {
        ActiveWeekDays.Clear();
        ActiveWeekDays.Add(new DayToggleViewModel { Day = DayOfWeek.Monday, ShortLetter = "Mon", IsSelected = true });
        ActiveWeekDays.Add(new DayToggleViewModel { Day = DayOfWeek.Tuesday, ShortLetter = "Tue", IsSelected = true });
        ActiveWeekDays.Add(new DayToggleViewModel { Day = DayOfWeek.Wednesday, ShortLetter = "Wed", IsSelected = true });
        ActiveWeekDays.Add(new DayToggleViewModel { Day = DayOfWeek.Thursday, ShortLetter = "Thu", IsSelected = true });
        ActiveWeekDays.Add(new DayToggleViewModel { Day = DayOfWeek.Friday, ShortLetter = "Fri", IsSelected = true });
        ActiveWeekDays.Add(new DayToggleViewModel { Day = DayOfWeek.Saturday, ShortLetter = "Sat", IsSelected = false });
        ActiveWeekDays.Add(new DayToggleViewModel { Day = DayOfWeek.Sunday, ShortLetter = "Sun", IsSelected = false });
    }

    partial void OnIncludePreviousUsageChanged(bool value)
    {
        _coordinator.SetIncludePreviousUsage(value);
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("nav_dashboard", "Dashboard");
        PageSubtitleText = _localization.GetClean("dashboard_subtitle", "Set a time budget and active schedule for each application.");
        AddCardEyebrowText = _localization.GetClean("dashboard_add_card_title", "ADD AN APPLICATION LIMIT");
        ApplicationLabelText = _localization.GetClean("dashboard_app_label", "Application");
        AppPlaceholderText = _localization.GetClean("dropdown_placeholder", "Select an application...");
        BrowseButtonText = _localization.GetClean("browse_button", "Browse for .exe");
        DailyLimitLabelText = _localization.GetClean("dashboard_daily_limit_label", "Time limit");
        HoursShortText = _localization.GetClean("dashboard_hours_short", "HOURS");
        MinutesShortText = _localization.GetClean("dashboard_minutes_short", "MINUTES");
        SecondsShortText = _localization.GetClean("dashboard_seconds_short", "SECONDS");
        SetLimitButtonText = _localization.GetClean("set_limit_button", "Set limit");
        IncludePreviousUsageText = _localization.GetClean("keep_usage_checkbox", "Include previous usage");
        ActiveLimitsHeadingText = _localization.GetClean("active_limits_title", "Active limits");
        KeywordHintText = _localization.GetClean("dashboard_hint_keyword_rules", "Manage keyword rules & schedules from each row");
        EmptyStateText = _localization.GetClean("empty_state_text", "No application limits set yet. Choose an application above and click 'Set limit' to start monitoring.");
        ScheduleModeLabelText = _localization.GetClean("dashboard_schedule_mode_label", "Active schedule");
        ScheduleEveryDayText = _localization.GetClean("dashboard_schedule_everyday", "Every day (forever)");
        ScheduleDaysOfWeekText = _localization.GetClean("dashboard_schedule_days", "Specific days of week");
        ScheduleSpecificDateText = _localization.GetClean("dashboard_schedule_once", "One specific day");
        WeekdaysPresetText = _localization.GetClean("dashboard_weekdays_preset", "Mon–Fri");
        WeekendsPresetText = _localization.GetClean("dashboard_weekends_preset", "Weekends");
        SpecificDateLabelText = _localization.GetClean("dashboard_specific_date_label", "Active date");

        var savedModeIndex = ScheduleModeIndex;
        ScheduleModeOptions.Clear();
        ScheduleModeOptions.Add(ScheduleEveryDayText);
        ScheduleModeOptions.Add(ScheduleDaysOfWeekText);
        ScheduleModeOptions.Add(ScheduleSpecificDateText);
        ScheduleModeIndex = Math.Clamp(savedModeIndex, 0, 2);

        var dayKeys = new[]
        {
            (DayOfWeek.Monday, "day_mon", "Mon"),
            (DayOfWeek.Tuesday, "day_tue", "Tue"),
            (DayOfWeek.Wednesday, "day_wed", "Wed"),
            (DayOfWeek.Thursday, "day_thu", "Thu"),
            (DayOfWeek.Friday, "day_fri", "Fri"),
            (DayOfWeek.Saturday, "day_sat", "Sat"),
            (DayOfWeek.Sunday, "day_sun", "Sun")
        };

        for (var i = 0; i < ActiveWeekDays.Count && i < dayKeys.Length; i++)
        {
            ActiveWeekDays[i].ShortLetter = _localization.GetClean(dayKeys[i].Item2, dayKeys[i].Item3);
        }
    }

    [RelayCommand]
    public void SelectWeekdays()
    {
        foreach (var d in ActiveWeekDays)
        {
            d.IsSelected = d.Day is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
        }
    }

    [RelayCommand]
    public void SelectWeekends()
    {
        foreach (var d in ActiveWeekDays)
        {
            d.IsSelected = d.Day is DayOfWeek.Saturday or DayOfWeek.Sunday;
        }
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
            .ThenBy(t => t.ScheduleType)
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

        AppsCountBadgeText = orderedTimers.Count == 1
            ? _localization.FormatClean("dashboard_apps_count_singular", "{count} app", ("count", orderedTimers.Count))
            : _localization.FormatClean("dashboard_apps_count_plural", "{count} apps", ("count", orderedTimers.Count));
        OnPropertyChanged(nameof(HasNoActiveLimits));
    }

    private void UpdateRowState(ActiveLimitRowViewModel row, AppTimer timer, int index)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var isDark = _themeService.IsDarkMode;
        _coordinator.State.TimerUsage.TryGetValue(timer.Id, out var usage);
        var usedSec = usage?.TotalSeconds ?? 0;
        var limitSec = Math.Max(1, timer.LimitSeconds);
        var ratio = Math.Clamp(usedSec / limitSec, 0.0, 1.0);

        var isActiveToday = _scheduleEvaluator.IsTimerActiveOnDate(timer, today);
        var isExpired = _scheduleEvaluator.IsTimerExpired(timer, today);
        var isBlocked = isActiveToday &&
                        (_coordinator.State.BlockedForToday.ContainsKey(timer.Id) ||
                         _coordinator.State.BlockedForToday.ContainsKey(timer.AppName) ||
                         usedSec >= limitSec);

        _coordinator.State.KeywordRulesByTimer.TryGetValue(timer.Id, out var kwRule);
        _coordinator.State.BackgroundConfigsByTimer.TryGetValue(timer.Id, out var bgRule);
        var hasRules = (kwRule?.Enabled == true && kwRule.Keywords.Count > 0) || bgRule?.Enabled == true;

        var scheduleSummary = FormatTimerScheduleSummary(timer);
        if (hasRules)
        {
            var tagPart = timer.DisplayName.StartsWith(timer.AppName, StringComparison.OrdinalIgnoreCase) &&
                          timer.DisplayName.Length > timer.AppName.Length
                ? timer.DisplayName[timer.AppName.Length..].Trim()
                : timer.DisplayName;
            row.SubtitleText = string.IsNullOrEmpty(tagPart) ? scheduleSummary : $"{scheduleSummary}  ·  {tagPart}";
        }
        else
        {
            row.SubtitleText = scheduleSummary;
        }

        row.UsageText = $"{KeywordMatcherService.FormatBudgetDuration(usedSec)}  /  {KeywordMatcherService.FormatBudgetDuration(limitSec)}";
        row.ProgressRatio = ratio;
        row.ProgressFillHex = isBlocked
            ? (isDark ? "#F87171" : "#D92D20")
            : ProgressColors[index % ProgressColors.Length];
        row.IsBlocked = isBlocked;
        row.HasConfiguredRules = hasRules;

        if (isExpired)
        {
            row.StatusBadgeText = _localization.GetClean("dashboard_status_expired", "Expired");
            row.StatusBadgeBgHex = isDark ? "#1E293B" : "#F2F4F7";
            row.StatusBadgeFgHex = isDark ? "#94A3B8" : "#667085";
        }
        else if (!isActiveToday)
        {
            row.StatusBadgeText = _localization.GetClean("dashboard_status_inactive_today", "Inactive today");
            row.StatusBadgeBgHex = isDark ? "#1E293B" : "#F8FAFC";
            row.StatusBadgeFgHex = isDark ? "#94A3B8" : "#667085";
        }
        else if (isBlocked)
        {
            row.StatusBadgeText = _localization.GetClean("dashboard_status_blocked", "Blocked");
            row.StatusBadgeBgHex = isDark ? "#450A0A" : "#FEF3F2";
            row.StatusBadgeFgHex = isDark ? "#F87171" : "#D92D20";
        }
        else
        {
            row.StatusBadgeText = _localization.GetClean("dashboard_status_active", "Active");
            row.StatusBadgeBgHex = isDark ? "#064E3B" : "#ECFDF3";
            row.StatusBadgeFgHex = isDark ? "#34D399" : "#16865C";
        }

        row.KeywordButtonLabel = hasRules
            ? _localization.GetClean("dashboard_keyword_rules_on", "Keyword rules • On")
            : _localization.GetClean("dashboard_keyword_rules", "Keyword rules");
        row.RemoveButtonLabel = _localization.GetClean("dashboard_remove", "Remove");
    }

    private string FormatTimerScheduleSummary(AppTimer timer)
    {
        switch (timer.ScheduleType)
        {
            case TimerScheduleType.DaysOfWeek:
                var labels = (timer.ActiveDays ?? new List<DayOfWeek>())
                    .Distinct()
                    .OrderBy(d => d == DayOfWeek.Sunday ? 7 : (int)d)
                    .Select(GetLocalizedShortDayName)
                    .ToList();
                return labels.Count == 7
                    ? _localization.GetClean("dashboard_schedule_everyday", "Every day (forever)")
                    : string.Join(", ", labels);
            case TimerScheduleType.SpecificDate:
                return timer.SpecificDate.HasValue
                    ? timer.SpecificDate.Value.ToString("yyyy-MM-dd")
                    : _localization.GetClean("dashboard_schedule_once", "One specific day");
            default:
                return _localization.GetClean("dashboard_daily_usage", "Daily usage");
        }
    }

    private string GetLocalizedShortDayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => _localization.GetClean("day_mon", "Mon"),
        DayOfWeek.Tuesday => _localization.GetClean("day_tue", "Tue"),
        DayOfWeek.Wednesday => _localization.GetClean("day_wed", "Wed"),
        DayOfWeek.Thursday => _localization.GetClean("day_thu", "Thu"),
        DayOfWeek.Friday => _localization.GetClean("day_fri", "Fri"),
        DayOfWeek.Saturday => _localization.GetClean("day_sat", "Sat"),
        DayOfWeek.Sunday => _localization.GetClean("day_sun", "Sun"),
        _ => string.Empty
    };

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
            ValidationError = _localization.GetClean("error_select_app", "Please select an application first.");
            return;
        }

        if (_keywordMatcher.IsProtectedSelfProgram(SelectedApp))
        {
            ValidationError = _localization.FormatClean(
                "error_cannot_block_self",
                "Cannot set time limits on TimeFence itself ({app_name}).",
                ("app_name", SelectedApp));
            return;
        }

        if (Hours < 0 || Minutes is < 0 or > 59 || Seconds is < 0 or > 59)
        {
            ValidationError = _localization.GetClean("error_time_limit_format", "Hours, minutes, and seconds must be numbers, with minutes and seconds under 60.");
            return;
        }

        var totalSeconds = (Hours * 3600) + (Minutes * 60) + Seconds;
        if (totalSeconds <= 0)
        {
            ValidationError = _localization.GetClean("error_time_limit_format", "Please enter a valid time limit greater than 0 seconds.");
            return;
        }

        var scheduleType = ScheduleModeIndex switch
        {
            1 => TimerScheduleType.DaysOfWeek,
            2 => TimerScheduleType.SpecificDate,
            _ => TimerScheduleType.EveryDay
        };

        List<DayOfWeek>? activeDays = null;
        DateOnly? specificDate = null;

        if (scheduleType == TimerScheduleType.DaysOfWeek)
        {
            activeDays = ActiveWeekDays.Where(d => d.IsSelected).Select(d => d.Day).ToList();
            if (activeDays.Count == 0)
            {
                ValidationError = _localization.GetClean("select_one_day_error", "Please select at least one day of the week.");
                return;
            }
        }
        else if (scheduleType == TimerScheduleType.SpecificDate)
        {
            specificDate = DateOnly.FromDateTime((SpecificDateOffset ?? DateTimeOffset.Now).DateTime);
        }

        _coordinator.AddOrUpdateTimer(
            SelectedApp,
            totalSeconds,
            IncludePreviousUsage,
            scheduleType,
            activeDays,
            specificDate);
    }

    private static void SyncCollectionInPlace(ObservableCollection<string> target, IReadOnlyList<string> source)
    {
        if (target.Count == source.Count && target.SequenceEqual(source, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        for (var i = target.Count - 1; i >= 0; i--)
        {
            if (!source.Contains(target[i], StringComparer.OrdinalIgnoreCase))
            {
                target.RemoveAt(i);
            }
        }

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
