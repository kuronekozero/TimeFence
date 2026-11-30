using System.Collections.ObjectModel;
using TimeFence.Core.Models;
using TimeFence.Core.Services;
using TimeFence.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TimeFence.WinUI.ViewModels;

public sealed partial class ActiveLimitRowViewModel : ObservableObject
{
    public string TimerId { get; init; } = string.Empty;
    public string AppName { get; init; } = string.Empty;
    public string CleanTitle { get; init; } = string.Empty;
    public string InitialLetter { get; init; } = "A";
    public bool IsGroupTarget { get; init; }

    [ObservableProperty] private string _targetBadgeText = string.Empty;
    [ObservableProperty] private string _subtitleText = "Daily usage";
    [ObservableProperty] private string _usageText = string.Empty;
    [ObservableProperty] private double _progressRatio;
    [ObservableProperty] private string _progressFillHex = "#3B82F6";
    [ObservableProperty] private string _statusBadgeText = "Active";
    [ObservableProperty] private string _statusBadgeBgHex = "#ECFDF3";
    [ObservableProperty] private string _statusBadgeFgHex = "#16865C";
    [ObservableProperty] private string _editButtonLabel = "Edit";
    [ObservableProperty] private string _removeButtonLabel = "Remove";
    [ObservableProperty] private bool _isBlocked;
    [ObservableProperty] private bool _hasStatusBadge;
    [ObservableProperty] private string _keywordsDisplayText = string.Empty;
    [ObservableProperty] private bool _hasKeywordsDisplay;
}

public sealed partial class AppGroupCardViewModel : ObservableObject
{
    public string GroupId { get; init; } = string.Empty;
    public ObservableCollection<string> MemberApps { get; } = new();

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _membersCountText = string.Empty;
    [ObservableProperty] private bool _isExpanded;
    [ObservableProperty] private string _chevronGlyph = "▸";
    [ObservableProperty] private bool _hasGroupLimit;
    [ObservableProperty] private string _combinedProgressText = string.Empty;
    [ObservableProperty] private double _combinedProgressRatio;
    [ObservableProperty] private string _progressFillHex = "#2563EB";
    [ObservableProperty] private string _groupLimitButtonLabel = "Set group limit";
    [ObservableProperty] private string _editButtonLabel = "Edit";
    [ObservableProperty] private string _deleteButtonLabel = "Delete";
}

public sealed partial class DashboardViewModel : ObservableObject
{
    private static readonly string[] ProgressColors = { "#3B82F6", "#8B5CF6", "#16865C" };

    private readonly MonitoringCoordinatorService _coordinator;
    private readonly KeywordMatcherService _keywordMatcher;
    private readonly ScheduleEvaluatorService _scheduleEvaluator;
    private readonly LocalizationService _localization;
    private readonly ThemeService _themeService;
    private readonly HashSet<string> _expandedGroupIds = new(StringComparer.OrdinalIgnoreCase);
    private bool _isViewActive = true;

    public ObservableCollection<string> AvailableApps { get; } = new();
    public ObservableCollection<ActiveLimitRowViewModel> ActiveLimits { get; } = new();
    public ObservableCollection<ActiveLimitRowViewModel> ExpiredLimits { get; } = new();
    public ObservableCollection<AppGroupCardViewModel> ApplicationGroups { get; } = new();
    public ObservableCollection<DayToggleViewModel> ActiveWeekDays { get; } = new();

    [ObservableProperty] private string? _selectedApp;
    [ObservableProperty] private int _hours = 2;
    [ObservableProperty] private int _minutes = 0;
    [ObservableProperty] private int _seconds = 0;
    [ObservableProperty] private bool _includePreviousUsage = true;
    [ObservableProperty] private string? _validationError;
    [ObservableProperty] private string _appsCountBadgeText = "0 apps";
    [ObservableProperty] private string _groupsCountBadgeText = "0 groups";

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
    [ObservableProperty] private string _includePreviousUsageTooltipText = "Checks how much time you've already spent in this app today and counts it toward the new timer right away, instead of starting from zero.";
    [ObservableProperty] private string _groupsHeadingText = "Application groups";
    [ObservableProperty] private string _newGroupButtonText = "+ New group";
    [ObservableProperty] private string _emptyGroupsText = "No application groups yet. Group apps together to track combined limits or schedule them as one.";
    [ObservableProperty] private string _activeLimitsHeadingText = "Active limits";
    [ObservableProperty] private string _expiredLimitsHeadingText = "Expired limits";
    [ObservableProperty] private string _expiredCountBadgeText = "0 expired";
    [ObservableProperty] private string _clearExpiredButtonText = "Clear all";
    [ObservableProperty] private string _keywordHintText = "Edit limits, keyword rules & schedules from each row";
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
    public bool HasExpiredLimits => ExpiredLimits.Count > 0;
    public bool HasNoGroups => ApplicationGroups.Count == 0;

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

        _coordinator.StateUpdated += (_, _) =>
        {
            if (_isViewActive) Refresh();
        };
        _localization.LanguageChanged += (_, _) =>
        {
            RefreshLocalizedLabels();
            if (_isViewActive) Refresh();
        };
        _themeService.ThemeChanged += (_, _) =>
        {
            if (_isViewActive) Refresh();
        };

        RefreshLocalizedLabels();
        Refresh();
    }

    public void SetViewActive(bool isActive)
    {
        _isViewActive = isActive;
        if (isActive)
        {
            Refresh();
        }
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
        IncludePreviousUsageTooltipText = _localization.GetClean("tooltip_rule_include_previous", "Checks how much time you've already spent in this app today and counts it toward the new timer right away, instead of starting from zero.");
        GroupsHeadingText = _localization.GetClean("groups_heading", "Application groups");
        NewGroupButtonText = _localization.GetClean("groups_new_btn", "+ New group");
        EmptyGroupsText = _localization.GetClean("groups_empty_text", "No application groups yet. Group apps together to track combined limits or schedule them as one.");
        ActiveLimitsHeadingText = _localization.GetClean("active_limits_title", "Active limits");
        ExpiredLimitsHeadingText = _localization.GetClean("dashboard_expired_limits_title", "Expired limits");
        ClearExpiredButtonText = _localization.GetClean("dashboard_clear_expired_btn", "Clear all");
        KeywordHintText = _localization.GetClean("dashboard_hint_edit_rules", "Edit limits, keyword rules & schedules from each row");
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

    public void ToggleExpandGroup(string groupId)
    {
        if (!_expandedGroupIds.Add(groupId))
        {
            _expandedGroupIds.Remove(groupId);
        }
        Refresh();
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

        var snapshot = _coordinator.ReadState(state => new
        {
            Groups = state.Groups.ToDictionary(
                kvp => kvp.Key,
                kvp => new AppGroup
                {
                    Id = kvp.Value.Id,
                    Name = kvp.Value.Name,
                    AppNames = new List<string>(kvp.Value.AppNames),
                    MemberKeywordRules = kvp.Value.MemberKeywordRules.ToDictionary(
                        mk => mk.Key,
                        mk => new KeywordRuleConfig
                        {
                            Enabled = mk.Value.Enabled,
                            ReverseMatching = mk.Value.ReverseMatching,
                            CaseSensitive = mk.Value.CaseSensitive,
                            BlockMode = mk.Value.BlockMode,
                            Keywords = new List<string>(mk.Value.Keywords ?? new List<string>())
                        },
                        StringComparer.OrdinalIgnoreCase),
                    ColorHex = kvp.Value.ColorHex,
                    CreatedAtUtc = kvp.Value.CreatedAtUtc
                },
                StringComparer.OrdinalIgnoreCase),
            Timers = state.Timers.Values.Select(t => new AppTimer
            {
                Id = t.Id,
                AppName = t.AppName,
                TargetType = t.TargetType,
                GroupId = t.GroupId,
                LimitSeconds = t.LimitSeconds,
                UsageOffsetSeconds = t.UsageOffsetSeconds,
                DisplayName = t.DisplayName,
                ScheduleType = t.ScheduleType,
                ActiveDays = new List<DayOfWeek>(t.ActiveDays),
                SpecificDate = t.SpecificDate
            }).ToList(),
            UsageSeconds = state.TimerUsage.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.TotalSeconds),
            BlockedIds = state.BlockedForToday.Keys.ToHashSet(StringComparer.Ordinal),
            KeywordRules = state.KeywordRulesByTimer.ToDictionary(
                kvp => kvp.Key,
                kvp => new KeywordRuleConfig
                {
                    Enabled = kvp.Value.Enabled,
                    ReverseMatching = kvp.Value.ReverseMatching,
                    CaseSensitive = kvp.Value.CaseSensitive,
                    BlockMode = kvp.Value.BlockMode,
                    Keywords = new List<string>(kvp.Value.Keywords ?? new List<string>()),
                    ExcludeKeywords = new List<string>(kvp.Value.ExcludeKeywords ?? new List<string>())
                }),
            BackgroundEnabled = state.BackgroundConfigsByTimer.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Enabled)
        });

        var isDark = _themeService.IsDarkMode;
        var today = DateOnly.FromDateTime(DateTime.Now);

        // Application Groups folder cards (update in-place when IDs match to avoid ItemsRepeater churn)
        var groupsOrdered = snapshot.Groups.Values
            .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var canReuseGroupCards = ApplicationGroups.Count == groupsOrdered.Count &&
            groupsOrdered.Select((g, i) => string.Equals(ApplicationGroups[i].GroupId, g.Id, StringComparison.OrdinalIgnoreCase)).All(x => x);

        if (!canReuseGroupCards)
        {
            ApplicationGroups.Clear();
        }

        for (var i = 0; i < groupsOrdered.Count; i++)
        {
            var grp = groupsOrdered[i];
            var expanded = _expandedGroupIds.Contains(grp.Id);
            var groupTimer = snapshot.Timers.FirstOrDefault(t =>
                t.TargetType == TimerTargetType.Group &&
                string.Equals(t.GroupId, grp.Id, StringComparison.OrdinalIgnoreCase));

            var used = 0.0;
            var limit = 1.0;
            var hasTimer = groupTimer is not null;
            if (groupTimer is not null)
            {
                snapshot.UsageSeconds.TryGetValue(groupTimer.Id, out used);
                limit = Math.Max(1, groupTimer.LimitSeconds);
            }

            var card = canReuseGroupCards
                ? ApplicationGroups[i]
                : new AppGroupCardViewModel { GroupId = grp.Id };

            card.Name = grp.Name;
            card.MembersCountText = grp.AppNames.Count == 1
                ? _localization.FormatClean("group_member_singular", "{count} app", ("count", grp.AppNames.Count))
                : _localization.FormatClean("group_member_plural", "{count} apps", ("count", grp.AppNames.Count));
            card.IsExpanded = expanded;
            card.ChevronGlyph = expanded ? "▾" : "▸";
            card.HasGroupLimit = hasTimer;
            card.CombinedProgressText = hasTimer
                ? $"{KeywordMatcherService.FormatBudgetDuration(used)} / {KeywordMatcherService.FormatBudgetDuration(limit)}"
                : _localization.GetClean("group_no_limit_yet", "No group timer set");
            card.CombinedProgressRatio = hasTimer ? Math.Clamp(used / limit, 0.0, 1.0) : 0.0;
            var isGroupBlocked = groupTimer is not null &&
                _scheduleEvaluator.IsTimerActiveOnDate(groupTimer, today) &&
                (snapshot.BlockedIds.Contains(groupTimer.Id) || used >= limit);
            card.ProgressFillHex = isGroupBlocked
                ? (isDark ? "#F87171" : "#D92D20")
                : (isDark ? "#3B82F6" : "#2563EB");
            card.GroupLimitButtonLabel = hasTimer
                ? _localization.GetClean("group_edit_limit_btn", "Edit limit")
                : _localization.GetClean("group_set_limit_btn", "Set group limit");
            card.EditButtonLabel = _localization.GetClean("dashboard_edit", "Edit");
            card.DeleteButtonLabel = _localization.GetClean("group_delete_short", "Delete");

            var memberLabels = new List<string>(grp.AppNames.Count);
            foreach (var app in grp.AppNames)
            {
                if (grp.MemberKeywordRules.TryGetValue(app, out var mRule) &&
                    mRule.Enabled &&
                    mRule.Keywords.Count > 0)
                {
                    memberLabels.Add($"{app} · {mRule.Keywords.Count} kw");
                }
                else
                {
                    memberLabels.Add(app);
                }
            }
            SyncCollectionInPlace(card.MemberApps, memberLabels);

            if (!canReuseGroupCards)
            {
                ApplicationGroups.Add(card);
            }
        }

        GroupsCountBadgeText = groupsOrdered.Count == 1
            ? _localization.FormatClean("group_count_singular", "{count} group", ("count", groupsOrdered.Count))
            : _localization.FormatClean("group_count_plural", "{count} groups", ("count", groupsOrdered.Count));
        OnPropertyChanged(nameof(HasNoGroups));

        // Active Limit rows vs Expired Limit rows (update in-place when IDs & titles match to avoid UI churn every 1s)
        var orderedTimers = snapshot.Timers
            .OrderBy(t => t.TargetType == TimerTargetType.Group ? 0 : 1)
            .ThenBy(t => RuleEngineService.GetTimerLabel(t, snapshot.Groups), StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.ScheduleType)
            .ToList();

        var activeTimers = new List<AppTimer>(orderedTimers.Count);
        var expiredTimers = new List<AppTimer>();
        foreach (var timer in orderedTimers)
        {
            if (_scheduleEvaluator.IsTimerExpired(timer, today))
            {
                expiredTimers.Add(timer);
            }
            else
            {
                activeTimers.Add(timer);
            }
        }

        SyncTimerRows(ActiveLimits, activeTimers, snapshot.Groups, snapshot.UsageSeconds, snapshot.KeywordRules, snapshot.BackgroundEnabled, snapshot.BlockedIds);
        SyncTimerRows(ExpiredLimits, expiredTimers, snapshot.Groups, snapshot.UsageSeconds, snapshot.KeywordRules, snapshot.BackgroundEnabled, snapshot.BlockedIds);

        AppsCountBadgeText = activeTimers.Count == 1
            ? _localization.FormatClean("dashboard_apps_count_singular", "{count} rule", ("count", activeTimers.Count))
            : _localization.FormatClean("dashboard_apps_count_plural", "{count} rules", ("count", activeTimers.Count));
        ExpiredCountBadgeText = expiredTimers.Count == 1
            ? _localization.FormatClean("dashboard_expired_count_singular", "{count} expired", ("count", expiredTimers.Count))
            : _localization.FormatClean("dashboard_expired_count_plural", "{count} expired", ("count", expiredTimers.Count));
        OnPropertyChanged(nameof(HasNoActiveLimits));
        OnPropertyChanged(nameof(HasExpiredLimits));
    }

    private void SyncTimerRows(
        ObservableCollection<ActiveLimitRowViewModel> targetCollection,
        IReadOnlyList<AppTimer> sourceTimers,
        IReadOnlyDictionary<string, AppGroup> groups,
        IReadOnlyDictionary<string, double> usageSeconds,
        IReadOnlyDictionary<string, KeywordRuleConfig> keywordRules,
        IReadOnlyDictionary<string, bool> backgroundEnabled,
        HashSet<string> blockedIds)
    {
        var resolvedMeta = sourceTimers.Select(timer =>
        {
            var resolvedTitle = RuleEngineService.GetTimerLabel(timer, groups);
            var cleanName = resolvedTitle.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? resolvedTitle[..^4]
                : resolvedTitle;
            var initial = string.IsNullOrEmpty(cleanName) ? "A" : char.ToUpperInvariant(cleanName[0]).ToString();
            return (timer, cleanName, initial);
        }).ToList();

        var canReuse = targetCollection.Count == resolvedMeta.Count &&
            resolvedMeta.Select((m, idx) =>
            {
                var existing = targetCollection[idx];
                return string.Equals(existing.TimerId, m.timer.Id, StringComparison.Ordinal) &&
                       string.Equals(existing.CleanTitle, m.cleanName, StringComparison.Ordinal) &&
                       existing.IsGroupTarget == (m.timer.TargetType == TimerTargetType.Group);
            }).All(x => x);

        if (!canReuse)
        {
            targetCollection.Clear();
        }

        for (var index = 0; index < resolvedMeta.Count; index++)
        {
            var (timer, cleanName, initial) = resolvedMeta[index];
            var row = canReuse
                ? targetCollection[index]
                : new ActiveLimitRowViewModel
                {
                    TimerId = timer.Id,
                    AppName = timer.AppName,
                    CleanTitle = cleanName,
                    InitialLetter = initial,
                    IsGroupTarget = timer.TargetType == TimerTargetType.Group
                };

            usageSeconds.TryGetValue(timer.Id, out var usedSec);
            keywordRules.TryGetValue(timer.Id, out var kwRule);
            backgroundEnabled.TryGetValue(timer.Id, out var bgEnabled);
            var isBlockedForToday = blockedIds.Contains(timer.Id);

            UpdateRowState(row, timer, index, usedSec, isBlockedForToday, kwRule, bgEnabled, groups);

            if (!canReuse)
            {
                targetCollection.Add(row);
            }
        }
    }

    private void UpdateRowState(
        ActiveLimitRowViewModel row,
        AppTimer timer,
        int index,
        double usedSec,
        bool isBlockedForToday,
        KeywordRuleConfig? kwRule,
        bool bgEnabled,
        IReadOnlyDictionary<string, AppGroup> groups)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var isDark = _themeService.IsDarkMode;
        var limitSec = Math.Max(1, timer.LimitSeconds);
        var ratio = Math.Clamp(usedSec / limitSec, 0.0, 1.0);

        var isActiveToday = _scheduleEvaluator.IsTimerActiveOnDate(timer, today);
        var isExpired = _scheduleEvaluator.IsTimerExpired(timer, today);
        var isBlocked = isActiveToday && (isBlockedForToday || usedSec >= limitSec);
        _ = bgEnabled;

        var scheduleSummary = FormatTimerScheduleSummary(timer);
        if (timer.TargetType == TimerTargetType.Group &&
            !string.IsNullOrWhiteSpace(timer.GroupId) &&
            groups.TryGetValue(timer.GroupId, out var grp))
        {
            var previewMembers = string.Join(", ", grp.AppNames.Take(4));
            if (grp.AppNames.Count > 4) previewMembers += $" +{grp.AppNames.Count - 4}";
            scheduleSummary = string.IsNullOrWhiteSpace(previewMembers)
                ? scheduleSummary
                : $"{scheduleSummary} · {previewMembers}";
        }

        var activeKeywords = kwRule?.Enabled == true
            ? kwRule.Keywords.Select(k => k.Trim()).Where(k => !string.IsNullOrEmpty(k)).ToList()
            : new List<string>();
        var hasKeywords = activeKeywords.Count > 0;

        row.HasKeywordsDisplay = hasKeywords;
        row.KeywordsDisplayText = hasKeywords ? string.Join(", ", activeKeywords) : string.Empty;
        row.SubtitleText = hasKeywords
            ? $"{scheduleSummary} · {activeKeywords.Count} kw"
            : scheduleSummary;

        row.TargetBadgeText = timer.TargetType == TimerTargetType.Group
            ? _localization.GetClean("group_badge", "GROUP")
            : string.Empty;

        row.UsageText = $"{KeywordMatcherService.FormatBudgetDuration(usedSec)}  /  {KeywordMatcherService.FormatBudgetDuration(limitSec)}";
        row.ProgressRatio = ratio;
        row.ProgressFillHex = isBlocked
            ? (isDark ? "#F87171" : "#D92D20")
            : ProgressColors[index % ProgressColors.Length];
        row.IsBlocked = isBlocked;

        if (isExpired)
        {
            row.HasStatusBadge = true;
            row.StatusBadgeText = _localization.GetClean("dashboard_status_expired", "Expired");
            row.StatusBadgeBgHex = isDark ? "#1E293B" : "#F2F4F7";
            row.StatusBadgeFgHex = isDark ? "#94A3B8" : "#667085";
        }
        else if (!isActiveToday)
        {
            row.HasStatusBadge = true;
            row.StatusBadgeText = _localization.GetClean("dashboard_status_inactive_today", "Inactive today");
            row.StatusBadgeBgHex = isDark ? "#1E293B" : "#F8FAFC";
            row.StatusBadgeFgHex = isDark ? "#94A3B8" : "#667085";
        }
        else if (isBlocked)
        {
            row.HasStatusBadge = true;
            row.StatusBadgeText = _localization.GetClean("dashboard_status_blocked", "Blocked");
            row.StatusBadgeBgHex = isDark ? "#450A0A" : "#FEF3F2";
            row.StatusBadgeFgHex = isDark ? "#F87171" : "#D92D20";
        }
        else
        {
            row.HasStatusBadge = false;
            row.StatusBadgeText = string.Empty;
        }

        row.EditButtonLabel = _localization.GetClean("dashboard_edit", "Edit");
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
