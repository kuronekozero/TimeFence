using System.Collections.ObjectModel;
using TimeFence.Core.Models;
using TimeFence.Core.Services;
using TimeFence.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TimeFence.WinUI.ViewModels;

public sealed class GroupChoiceItem
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int MemberCount { get; init; }
    public string DisplayLabel { get; init; } = string.Empty;

    public override string ToString() => DisplayLabel;
}

public sealed partial class ActiveLimitEditorViewModel : ObservableObject
{
    private readonly KeywordMatcherService _keywordMatcher;
    private readonly LocalizationService _localization;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowIncludePreviousUsage))]
    private bool _isEditMode;
    [ObservableProperty] private string? _existingTimerId;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowTargetSelector))]
    [NotifyPropertyChangedFor(nameof(ShowReadOnlyTargetBanner))]
    private bool _isTargetLocked;
    [ObservableProperty] private string _dialogTitleText = "Create active limit";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAppTarget))]
    [NotifyPropertyChangedFor(nameof(IsGroupTarget))]
    [NotifyPropertyChangedFor(nameof(ShowKeywordFilteringSection))]
    [NotifyPropertyChangedFor(nameof(KeywordsSectionHeaderText))]
    [NotifyPropertyChangedFor(nameof(ReadOnlyTargetTitle))]
    [NotifyPropertyChangedFor(nameof(ReadOnlyTargetSubtitle))]
    private int _targetTypeIndex;

    [ObservableProperty] private string? _selectedApp;
    [ObservableProperty] private GroupChoiceItem? _selectedGroup;

    [ObservableProperty] private int _hours = 1;
    [ObservableProperty] private int _minutes = 0;
    [ObservableProperty] private int _seconds = 0;

    [ObservableProperty] private bool _includePreviousUsage = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDaysOfWeekMode))]
    [NotifyPropertyChangedFor(nameof(IsSpecificDateMode))]
    private int _scheduleModeIndex;

    [ObservableProperty] private DateTimeOffset? _specificDateOffset = DateTimeOffset.Now;

    // Integrated keyword & background detection
    [ObservableProperty] private bool _enableKeywordFiltering;
    [ObservableProperty] private bool _reverseMatching;
    [ObservableProperty] private bool _caseSensitive;
    [ObservableProperty] private bool _blockEntireApp = true;
    [ObservableProperty] private bool _backgroundDetectionEnabled;
    [ObservableProperty] private string _keywordInput = string.Empty;
    [ObservableProperty] private string _excludeKeywordInput = string.Empty;
    [ObservableProperty] private string? _duplicateNotice;
    [ObservableProperty] private string? _validationError;

    // Localized UI labels
    [ObservableProperty] private string _targetSectionText = "TARGET";
    [ObservableProperty] private string _appTargetOptionText = "Application";
    [ObservableProperty] private string _groupTargetOptionText = "Application group";
    [ObservableProperty] private string _applicationLabelText = "Application";
    [ObservableProperty] private string _groupLabelText = "Group";
    [ObservableProperty] private string _noGroupsHintText = "No groups created yet. Create a group on Dashboard first.";
    [ObservableProperty] private string _browseButtonText = "Browse .exe";
    [ObservableProperty] private string _timeBudgetLabelText = "Time budget";
    [ObservableProperty] private string _hoursShortText = "HOURS";
    [ObservableProperty] private string _minutesShortText = "MINUTES";
    [ObservableProperty] private string _secondsShortText = "SECONDS";
    [ObservableProperty] private string _includePreviousUsageText = "Include previous usage";
    [ObservableProperty] private string _scheduleModeLabelText = "Active schedule";
    [ObservableProperty] private string _weekdaysPresetText = "Mon–Fri";
    [ObservableProperty] private string _weekendsPresetText = "Weekends";
    [ObservableProperty] private string _specificDateLabelText = "Active date";
    [ObservableProperty] private string _keywordsSectionText = "KEYWORD RULES & BACKGROUND DETECTION";
    [ObservableProperty] private string _groupKeywordsManagedNoteText = "Keyword rules for groups are configured per application inside Edit group.";
    [ObservableProperty] private string _enableFilteringText = "Enable keyword filtering";
    [ObservableProperty] private string _reverseMatchingText = "Reverse matching (allow only listed keywords)";
    [ObservableProperty] private string _keywordPlaceholderText = "Add keyword or domain…";
    [ObservableProperty] private string _addKeywordButtonText = "Add";
    [ObservableProperty] private string _excludeLabelText = "Exception keywords (always ignore)";
    [ObservableProperty] private string _excludePlaceholderText = "Add excluded keyword or URL…";
    [ObservableProperty] private string _addExcludeButtonText = "Add exception";
    [ObservableProperty] private string _excludeHintText = "Never count time or block when an exception matches (e.g., include \"web.telegram.org\" and exclude a specific chat URL).";
    [ObservableProperty] private string _excludeTooltipText = "Any window, tab, or URL matching an exception keyword is always ignored—it will never count toward the timer or be blocked, even if it also matches your main keywords.";
    [ObservableProperty] private string _backgroundDetectText = "Enable background activity detection";
    [ObservableProperty] private string _caseSensitiveText = "Case-sensitive matching";
    [ObservableProperty] private string _blockEntireAppText = "Block the entire application";
    [ObservableProperty] private string _blockKeywordsOnlyText = "Block only when a keyword matches";
    [ObservableProperty] private string _cancelButtonText = "Cancel";
    [ObservableProperty] private string _saveButtonText = "Save limit";

    [ObservableProperty] private string _includePreviousUsageTooltipText = "Checks how much time you've already spent in this app today and counts it toward the new timer right away, instead of starting from zero.";
    [ObservableProperty] private string _enableFilteringTooltipText = "Only counts time and applies limits when a window or browser tab title contains one of your keywords—great for blocking a specific website or Discord channel without limiting the whole app.";
    [ObservableProperty] private string _backgroundDetectTooltipText = "Counts time even when this app isn't your active window—useful if it keeps running in the background while you do other things.";
    [ObservableProperty] private string _reverseMatchingTooltipText = "Flips the rule around: the timer counts up as long as NONE of your listed keywords appear on screen. Great for allowing only study or work sites.";
    [ObservableProperty] private string _blockEntireAppTooltipText = "Once the timer runs out, the entire app will be closed and blocked from reopening until the limit resets.";
    [ObservableProperty] private string _blockKeywordsOnlyTooltipText = "Once the timer runs out, the app only gets blocked when one of your keywords shows up again—as long as you stay off those pages or tabs, you can keep using it normally.";

    public ObservableCollection<string> AvailableApps { get; } = new();
    public ObservableCollection<GroupChoiceItem> AvailableGroups { get; } = new();
    public ObservableCollection<string> Keywords { get; } = new();
    public ObservableCollection<string> ExcludeKeywords { get; } = new();
    public ObservableCollection<string> ScheduleModeOptions { get; } = new();
    public ObservableCollection<DayToggleViewModel> ActiveWeekDays { get; } = new()
    {
        new DayToggleViewModel { Day = DayOfWeek.Monday, ShortLetter = "Mon", IsSelected = true },
        new DayToggleViewModel { Day = DayOfWeek.Tuesday, ShortLetter = "Tue", IsSelected = true },
        new DayToggleViewModel { Day = DayOfWeek.Wednesday, ShortLetter = "Wed", IsSelected = true },
        new DayToggleViewModel { Day = DayOfWeek.Thursday, ShortLetter = "Thu", IsSelected = true },
        new DayToggleViewModel { Day = DayOfWeek.Friday, ShortLetter = "Fri", IsSelected = true },
        new DayToggleViewModel { Day = DayOfWeek.Saturday, ShortLetter = "Sat", IsSelected = false },
        new DayToggleViewModel { Day = DayOfWeek.Sunday, ShortLetter = "Sun", IsSelected = false }
    };

    public bool IsAppTarget => TargetTypeIndex == 0;
    public bool IsGroupTarget => TargetTypeIndex == 1;
    public bool ShowTargetSelector => !IsTargetLocked;
    public bool ShowReadOnlyTargetBanner => IsTargetLocked;
    public bool ShowKeywordFilteringSection => !IsGroupTarget;
    public string KeywordsSectionHeaderText => IsGroupTarget ? BackgroundDetectText : KeywordsSectionText;
    public bool HasAvailableGroups => AvailableGroups.Count > 0;
    public bool ShowNoGroupsHint => IsGroupTarget && AvailableGroups.Count == 0;
    public bool ShowIncludePreviousUsage => !IsEditMode;
    public bool IsDaysOfWeekMode => ScheduleModeIndex == 1;
    public bool IsSpecificDateMode => ScheduleModeIndex == 2;

    public string ReadOnlyTargetTitle
    {
        get
        {
            if (IsGroupTarget)
            {
                return SelectedGroup?.Name ?? GroupLabelText;
            }

            if (!string.IsNullOrWhiteSpace(SelectedApp))
            {
                return $"{CleanAppTitle(SelectedApp)} ({SelectedApp})";
            }

            return ApplicationLabelText;
        }
    }

    public string ReadOnlyTargetSubtitle
    {
        get
        {
            if (IsGroupTarget)
            {
                if (SelectedGroup is { MemberCount: var count })
                {
                    return count == 1
                        ? _localization.FormatClean("group_member_singular", "1 app", ("count", 1))
                        : _localization.FormatClean("group_member_plural", "{count} apps", ("count", count));
                }
                return GroupTargetOptionText;
            }

            return AppTargetOptionText;
        }
    }

    public string PreviewText
    {
        get
        {
            if (!EnableKeywordFiltering && !BackgroundDetectionEnabled)
            {
                return _localization.GetClean(
                    "keyword_preview_disabled",
                    "Filtering is disabled. Timer runs whenever this target is focused.");
            }

            if (EnableKeywordFiltering && Keywords.Count == 0 && ExcludeKeywords.Count == 0)
            {
                return BackgroundDetectionEnabled
                    ? _localization.GetClean("background_detection_preview_enabled", "No keywords configured · Timer counts in background")
                    : _localization.GetClean("keyword_preview_no_keywords", "No keywords configured · Timer always runs when focused");
            }

            if (EnableKeywordFiltering)
            {
                var caseText = CaseSensitive
                    ? _localization.GetClean("keyword_preview_case_sensitive", "case-sensitive")
                    : _localization.GetClean("keyword_preview_case_insensitive", "case-insensitive");
                var blockText = BlockEntireApp
                    ? _localization.GetClean("keyword_preview_blocks_entire_app", "blocks entire app")
                    : _localization.GetClean("keyword_preview_blocks_keywords_only", "blocks only matching windows");
                var basePreview = _localization.FormatClean(
                    "keyword_preview_active",
                    "Timer runs when {keyword_count} keyword(s) are detected ({case_text}). When timer expires, {block_text}.",
                    ("keyword_count", Keywords.Count),
                    ("case_text", caseText),
                    ("block_text", blockText));
                if (ExcludeKeywords.Count > 0)
                {
                    basePreview = $"{basePreview} ({ExcludeKeywords.Count} exception(s) always ignored)";
                }
                return basePreview;
            }

            return _localization.GetClean("background_detection_preview_enabled", "Background activity detection is enabled.");
        }
    }

    public ActiveLimitEditorViewModel(
        KeywordMatcherService keywordMatcher,
        LocalizationService localization)
    {
        _keywordMatcher = keywordMatcher;
        _localization = localization;
        RefreshLocalizedLabels();
    }

    partial void OnTargetTypeIndexChanged(int value)
    {
        OnPropertyChanged(nameof(ShowNoGroupsHint));
        OnPropertyChanged(nameof(ShowKeywordFilteringSection));
        OnPropertyChanged(nameof(KeywordsSectionHeaderText));
        OnPropertyChanged(nameof(ReadOnlyTargetTitle));
        OnPropertyChanged(nameof(ReadOnlyTargetSubtitle));
        ValidationError = null;
    }

    partial void OnSelectedAppChanged(string? value)
    {
        OnPropertyChanged(nameof(ReadOnlyTargetTitle));
        OnPropertyChanged(nameof(ReadOnlyTargetSubtitle));
    }

    partial void OnSelectedGroupChanged(GroupChoiceItem? value)
    {
        OnPropertyChanged(nameof(ReadOnlyTargetTitle));
        OnPropertyChanged(nameof(ReadOnlyTargetSubtitle));
    }

    partial void OnEnableKeywordFilteringChanged(bool value) => OnPropertyChanged(nameof(PreviewText));
    partial void OnReverseMatchingChanged(bool value) => OnPropertyChanged(nameof(PreviewText));
    partial void OnCaseSensitiveChanged(bool value) => OnPropertyChanged(nameof(PreviewText));
    partial void OnBlockEntireAppChanged(bool value) => OnPropertyChanged(nameof(PreviewText));
    partial void OnBackgroundDetectionEnabledChanged(bool value) => OnPropertyChanged(nameof(PreviewText));

    private void RefreshLocalizedLabels()
    {
        DialogTitleText = IsEditMode
            ? _localization.GetClean("limit_editor_edit_title", "Edit active limit")
            : _localization.GetClean("limit_editor_create_title", "Create active limit");
        TargetSectionText = _localization.GetClean("limit_editor_target", "TARGET");
        AppTargetOptionText = _localization.GetClean("dashboard_app_label", "Application");
        GroupTargetOptionText = _localization.GetClean("group_target_label", "Application group");
        ApplicationLabelText = _localization.GetClean("dashboard_app_label", "Application");
        GroupLabelText = _localization.GetClean("group_label", "Group");
        NoGroupsHintText = _localization.GetClean("group_none_hint", "No groups created yet. Create a group on Dashboard first.");
        BrowseButtonText = _localization.GetClean("browse_button", "Browse for .exe");
        TimeBudgetLabelText = _localization.GetClean("dashboard_daily_limit_label", "Time limit");
        HoursShortText = _localization.GetClean("dashboard_hours_short", "HOURS");
        MinutesShortText = _localization.GetClean("dashboard_minutes_short", "MINUTES");
        SecondsShortText = _localization.GetClean("dashboard_seconds_short", "SECONDS");
        IncludePreviousUsageText = _localization.GetClean("keep_usage_checkbox", "Include previous usage");
        ScheduleModeLabelText = _localization.GetClean("dashboard_schedule_mode_label", "Active schedule");
        WeekdaysPresetText = _localization.GetClean("dashboard_weekdays_preset", "Mon–Fri");
        WeekendsPresetText = _localization.GetClean("dashboard_weekends_preset", "Weekends");
        SpecificDateLabelText = _localization.GetClean("dashboard_specific_date_label", "Active date");
        KeywordsSectionText = _localization.GetClean("limit_editor_keywords_section", "KEYWORD RULES & BACKGROUND DETECTION");
        GroupKeywordsManagedNoteText = _localization.GetClean("group_keywords_managed_note", "Keyword rules for groups are configured per application inside Edit group.");
        EnableFilteringText = _localization.GetClean("keyword_modal_enable", "Enable keyword filtering");
        ReverseMatchingText = _localization.GetClean("keyword_modal_reverse", "Reverse matching (allow only listed keywords)");
        KeywordPlaceholderText = _localization.GetClean("keyword_modal_placeholder", "Add a keyword…");
        AddKeywordButtonText = _localization.GetClean("keyword_modal_add", "Add keyword");
        ExcludeLabelText = _localization.GetClean("keyword_modal_exclude_label", "Exception keywords (always ignore)");
        ExcludePlaceholderText = _localization.GetClean("keyword_modal_exclude_placeholder", "Add excluded keyword or URL…");
        AddExcludeButtonText = _localization.GetClean("keyword_modal_exclude_add", "Add exception");
        ExcludeHintText = _localization.GetClean("keyword_modal_exclude_hint", "Never count time or block when an exception matches (e.g., include \"web.telegram.org\" and exclude a specific chat URL).");
        ExcludeTooltipText = _localization.GetClean("tooltip_rule_exclude_keywords", "Any window, tab, or URL matching an exception keyword is always ignored—it will never count toward the timer or be blocked, even if it also matches your main keywords.");
        BackgroundDetectText = _localization.GetClean("keyword_modal_bg_detect", "Enable background activity detection");
        CaseSensitiveText = _localization.GetClean("keyword_modal_case_sensitive", "Case-sensitive matching");
        BlockEntireAppText = _localization.GetClean("keyword_modal_block_all", "Block the entire application");
        BlockKeywordsOnlyText = _localization.GetClean("keyword_modal_block_kw", "Block only when a keyword matches");
        CancelButtonText = _localization.GetClean("scheduler_cancel", "Cancel");
        SaveButtonText = _localization.GetClean("limit_editor_save", "Save limit");
        IncludePreviousUsageTooltipText = _localization.GetClean("tooltip_rule_include_previous", "Checks how much time you've already spent in this app today and counts it toward the new timer right away, instead of starting from zero.");
        EnableFilteringTooltipText = _localization.GetClean("tooltip_rule_keyword_filtering", "Only counts time and applies limits when a window or browser tab title contains one of your keywords—great for blocking a specific website or Discord channel without limiting the whole app.");
        BackgroundDetectTooltipText = _localization.GetClean("tooltip_rule_bg_detection", "Counts time even when this app isn't your active window—useful if it keeps running in the background while you do other things.");
        ReverseMatchingTooltipText = _localization.GetClean("tooltip_rule_reverse_matching", "Flips the rule around: the timer counts up as long as NONE of your listed keywords appear on screen. Great for allowing only study or work sites.");
        BlockEntireAppTooltipText = _localization.GetClean("tooltip_rule_block_entire_app", "Once the timer runs out, the entire app will be closed and blocked from reopening until the limit resets.");
        BlockKeywordsOnlyTooltipText = _localization.GetClean("tooltip_rule_block_keywords_only", "Once the timer runs out, the app only gets blocked when one of your keywords shows up again—as long as you stay off those pages or tabs, you can keep using it normally.");
        OnPropertyChanged(nameof(KeywordsSectionHeaderText));

        var savedModeIndex = ScheduleModeIndex;
        ScheduleModeOptions.Clear();
        ScheduleModeOptions.Add(_localization.GetClean("dashboard_schedule_everyday", "Every day (forever)"));
        ScheduleModeOptions.Add(_localization.GetClean("dashboard_schedule_days", "Specific days of week"));
        ScheduleModeOptions.Add(_localization.GetClean("dashboard_schedule_once", "One specific day"));
        ScheduleModeIndex = Math.Clamp(savedModeIndex, 0, 2);

        var dayKeys = new[]
        {
            ("day_mon", "Mon"),
            ("day_tue", "Tue"),
            ("day_wed", "Wed"),
            ("day_thu", "Thu"),
            ("day_fri", "Fri"),
            ("day_sat", "Sat"),
            ("day_sun", "Sun")
        };
        for (var i = 0; i < ActiveWeekDays.Count && i < dayKeys.Length; i++)
        {
            ActiveWeekDays[i].ShortLetter = _localization.GetClean(dayKeys[i].Item1, dayKeys[i].Item2);
        }
    }

    public void InitializeForCreate(
        IReadOnlyList<string> apps,
        IReadOnlyList<AppGroup> groups,
        string? preselectedApp = null,
        string? preselectedGroupId = null,
        string? preselectedSite = null,
        bool includePreviousUsageDefault = true,
        bool lockTarget = false)
    {
        IsEditMode = false;
        IsTargetLocked = lockTarget;
        ExistingTimerId = null;
        ValidationError = null;
        DuplicateNotice = null;
        KeywordInput = string.Empty;
        ExcludeKeywordInput = string.Empty;
        IncludePreviousUsage = includePreviousUsageDefault;

        LoadCollections(apps, groups, preselectedApp);

        if (!string.IsNullOrWhiteSpace(preselectedGroupId))
        {
            TargetTypeIndex = 1;
            SelectedGroup = AvailableGroups.FirstOrDefault(g =>
                string.Equals(g.Id, preselectedGroupId, StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            TargetTypeIndex = 0;
        }

        if (!string.IsNullOrWhiteSpace(preselectedSite))
        {
            var cleanSite = preselectedSite.Trim().ToLowerInvariant();
            var baseName = cleanSite.Count(c => c == '.') == 1
                ? System.Text.RegularExpressions.Regex.Replace(cleanSite, @"\.[a-z]+$", string.Empty)
                : string.Empty;
            Hours = 0;
            Minutes = 30;
            Seconds = 0;
            EnableKeywordFiltering = true;
            ReverseMatching = false;
            CaseSensitive = false;
            BlockEntireApp = false; // KeywordOnly so browser stays usable for other sites
            BackgroundDetectionEnabled = false;
            Keywords.Clear();
            ExcludeKeywords.Clear();
            Keywords.Add(cleanSite);
            if (baseName.Length >= 3 && !string.Equals(baseName, cleanSite, StringComparison.OrdinalIgnoreCase))
            {
                Keywords.Add(baseName);
            }
        }
        else
        {
            Hours = 1;
            Minutes = 0;
            Seconds = 0;
            EnableKeywordFiltering = false;
            ReverseMatching = false;
            CaseSensitive = false;
            BlockEntireApp = true;
            BackgroundDetectionEnabled = false;
            Keywords.Clear();
            ExcludeKeywords.Clear();
        }

        ScheduleModeIndex = 0;
        SpecificDateOffset = DateTimeOffset.Now;
        RefreshLocalizedLabels();
        OnPropertyChanged(nameof(HasAvailableGroups));
        OnPropertyChanged(nameof(ShowNoGroupsHint));
        OnPropertyChanged(nameof(ShowIncludePreviousUsage));
        OnPropertyChanged(nameof(ShowTargetSelector));
        OnPropertyChanged(nameof(ShowReadOnlyTargetBanner));
        OnPropertyChanged(nameof(ShowKeywordFilteringSection));
        OnPropertyChanged(nameof(KeywordsSectionHeaderText));
        OnPropertyChanged(nameof(ReadOnlyTargetTitle));
        OnPropertyChanged(nameof(ReadOnlyTargetSubtitle));
        OnPropertyChanged(nameof(PreviewText));
    }

    public void InitializeForEdit(
        AppTimer timer,
        IReadOnlyList<string> apps,
        IReadOnlyList<AppGroup> groups,
        KeywordRuleConfig? kwRule,
        BackgroundDetectionConfig? bgRule)
    {
        IsEditMode = true;
        IsTargetLocked = true;
        ExistingTimerId = timer.Id;
        ValidationError = null;
        DuplicateNotice = null;
        KeywordInput = string.Empty;
        ExcludeKeywordInput = string.Empty;
        IncludePreviousUsage = false;

        LoadCollections(apps, groups, timer.TargetType == TimerTargetType.App ? timer.AppName : null);

        if (timer.TargetType == TimerTargetType.Group)
        {
            TargetTypeIndex = 1;
            SelectedGroup = AvailableGroups.FirstOrDefault(g =>
                string.Equals(g.Id, timer.GroupId, StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            TargetTypeIndex = 0;
            if (!string.IsNullOrWhiteSpace(timer.AppName) &&
                !AvailableApps.Contains(timer.AppName, StringComparer.OrdinalIgnoreCase))
            {
                AvailableApps.Add(timer.AppName);
            }
            SelectedApp = AvailableApps.FirstOrDefault(a =>
                string.Equals(a, timer.AppName, StringComparison.OrdinalIgnoreCase)) ?? timer.AppName;
        }

        var sec = Math.Max(1, timer.LimitSeconds);
        Hours = sec / 3600;
        Minutes = (sec % 3600) / 60;
        Seconds = sec % 60;

        ScheduleModeIndex = timer.ScheduleType switch
        {
            TimerScheduleType.DaysOfWeek => 1,
            TimerScheduleType.SpecificDate => 2,
            _ => 0
        };

        var days = timer.ActiveDays ?? new List<DayOfWeek>();
        foreach (var d in ActiveWeekDays)
        {
            d.IsSelected = days.Count > 0 ? days.Contains(d.Day) : d.Day is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
        }

        SpecificDateOffset = timer.SpecificDate.HasValue
            ? new DateTimeOffset(timer.SpecificDate.Value.ToDateTime(TimeOnly.MinValue))
            : DateTimeOffset.Now;

        EnableKeywordFiltering = kwRule?.Enabled ?? false;
        ReverseMatching = kwRule?.ReverseMatching ?? false;
        CaseSensitive = kwRule?.CaseSensitive ?? false;
        BlockEntireApp = (kwRule?.BlockMode ?? KeywordBlockMode.FullApp) == KeywordBlockMode.FullApp;
        BackgroundDetectionEnabled = bgRule?.Enabled ?? false;

        Keywords.Clear();
        if (kwRule?.Keywords is not null)
        {
            foreach (var kw in kwRule.Keywords)
            {
                if (!string.IsNullOrWhiteSpace(kw)) Keywords.Add(kw);
            }
        }

        ExcludeKeywords.Clear();
        if (kwRule?.ExcludeKeywords is not null)
        {
            foreach (var kw in kwRule.ExcludeKeywords)
            {
                if (!string.IsNullOrWhiteSpace(kw)) ExcludeKeywords.Add(kw);
            }
        }

        RefreshLocalizedLabels();
        OnPropertyChanged(nameof(HasAvailableGroups));
        OnPropertyChanged(nameof(ShowNoGroupsHint));
        OnPropertyChanged(nameof(ShowIncludePreviousUsage));
        OnPropertyChanged(nameof(ShowTargetSelector));
        OnPropertyChanged(nameof(ShowReadOnlyTargetBanner));
        OnPropertyChanged(nameof(ShowKeywordFilteringSection));
        OnPropertyChanged(nameof(KeywordsSectionHeaderText));
        OnPropertyChanged(nameof(ReadOnlyTargetTitle));
        OnPropertyChanged(nameof(ReadOnlyTargetSubtitle));
        OnPropertyChanged(nameof(PreviewText));
    }

    private void LoadCollections(IReadOnlyList<string> apps, IReadOnlyList<AppGroup> groups, string? preferredApp)
    {
        AvailableApps.Clear();
        foreach (var a in apps) AvailableApps.Add(a);
        if (!string.IsNullOrWhiteSpace(preferredApp) &&
            !AvailableApps.Contains(preferredApp, StringComparer.OrdinalIgnoreCase))
        {
            AvailableApps.Add(preferredApp);
        }

        SelectedApp = !string.IsNullOrWhiteSpace(preferredApp)
            ? AvailableApps.FirstOrDefault(a => string.Equals(a, preferredApp, StringComparison.OrdinalIgnoreCase))
            : AvailableApps.FirstOrDefault();

        AvailableGroups.Clear();
        foreach (var g in groups)
        {
            AvailableGroups.Add(new GroupChoiceItem
            {
                Id = g.Id,
                Name = g.Name,
                MemberCount = g.AppNames.Count,
                DisplayLabel = $"{g.Name} ({g.AppNames.Count})"
            });
        }
        SelectedGroup = AvailableGroups.FirstOrDefault();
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
        TargetTypeIndex = 0;
        ValidationError = null;
    }

    [RelayCommand]
    public void AddKeyword()
    {
        DuplicateNotice = null;
        var trimmed = KeywordInput.Trim();
        if (string.IsNullOrEmpty(trimmed)) return;

        var comparison = CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (Keywords.Any(k => string.Equals(k, trimmed, comparison)))
        {
            DuplicateNotice = _localization.FormatClean(
                "keyword_dialog_duplicate_keyword_message",
                "The keyword '{keyword}' is already in the list.",
                ("keyword", trimmed));
            return;
        }

        Keywords.Add(trimmed);
        KeywordInput = string.Empty;
        EnableKeywordFiltering = true;
        OnPropertyChanged(nameof(PreviewText));
    }

    [RelayCommand]
    public void RemoveKeyword(string keyword)
    {
        Keywords.Remove(keyword);
        DuplicateNotice = null;
        OnPropertyChanged(nameof(PreviewText));
    }

    [RelayCommand]
    public void AddExcludeKeyword()
    {
        DuplicateNotice = null;
        var trimmed = ExcludeKeywordInput.Trim();
        if (string.IsNullOrEmpty(trimmed)) return;

        var comparison = CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (ExcludeKeywords.Any(k => string.Equals(k, trimmed, comparison)))
        {
            DuplicateNotice = _localization.FormatClean(
                "keyword_dialog_duplicate_keyword_message",
                "The keyword '{keyword}' is already in the list.",
                ("keyword", trimmed));
            return;
        }

        ExcludeKeywords.Add(trimmed);
        ExcludeKeywordInput = string.Empty;
        EnableKeywordFiltering = true;
        OnPropertyChanged(nameof(PreviewText));
    }

    [RelayCommand]
    public void RemoveExcludeKeyword(string keyword)
    {
        ExcludeKeywords.Remove(keyword);
        DuplicateNotice = null;
        OnPropertyChanged(nameof(PreviewText));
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

    public bool TryBuildRequest(out ActiveLimitSaveRequest? request)
    {
        request = null;
        ValidationError = null;

        var targetType = IsGroupTarget ? TimerTargetType.Group : TimerTargetType.App;
        string appName;
        string? groupId = null;

        if (targetType == TimerTargetType.Group)
        {
            if (SelectedGroup is null || string.IsNullOrWhiteSpace(SelectedGroup.Id))
            {
                ValidationError = _localization.GetClean("group_select_error", "Please select an application group.");
                return false;
            }
            appName = SelectedGroup.Name;
            groupId = SelectedGroup.Id;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(SelectedApp))
            {
                ValidationError = _localization.GetClean("error_select_app", "Please select an application first.");
                return false;
            }
            if (_keywordMatcher.IsProtectedSelfProgram(SelectedApp))
            {
                ValidationError = _localization.FormatClean(
                    "error_cannot_block_self",
                    "Cannot set time limits on TimeFence itself ({app_name}).",
                    ("app_name", SelectedApp));
                return false;
            }
            appName = SelectedApp.Trim();
        }

        if (Hours < 0 || Minutes is < 0 or > 59 || Seconds is < 0 or > 59)
        {
            ValidationError = _localization.GetClean(
                "error_time_limit_format",
                "Hours, minutes, and seconds must be numbers, with minutes and seconds under 60.");
            return false;
        }

        var totalSeconds = (Hours * 3600) + (Minutes * 60) + Seconds;
        if (totalSeconds <= 0)
        {
            ValidationError = _localization.GetClean(
                "error_time_limit_format",
                "Please enter a valid time limit greater than 0 seconds.");
            return false;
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
                return false;
            }
        }
        else if (scheduleType == TimerScheduleType.SpecificDate)
        {
            specificDate = DateOnly.FromDateTime((SpecificDateOffset ?? DateTimeOffset.Now).DateTime);
        }

        var kwCfg = targetType == TimerTargetType.Group
            ? new KeywordRuleConfig
            {
                Enabled = false,
                ReverseMatching = false,
                CaseSensitive = false,
                BlockMode = KeywordBlockMode.FullApp,
                Keywords = new List<string>(),
                ExcludeKeywords = new List<string>()
            }
            : new KeywordRuleConfig
            {
                Enabled = EnableKeywordFiltering,
                ReverseMatching = ReverseMatching,
                CaseSensitive = CaseSensitive,
                BlockMode = BlockEntireApp ? KeywordBlockMode.FullApp : KeywordBlockMode.KeywordOnly,
                Keywords = Keywords.ToList(),
                ExcludeKeywords = ExcludeKeywords.ToList()
            };

        request = new ActiveLimitSaveRequest(
            ExistingTimerId: IsEditMode ? ExistingTimerId : null,
            TargetType: targetType,
            AppName: appName,
            GroupId: groupId,
            LimitSeconds: totalSeconds,
            IncludePreviousUsage: ShowIncludePreviousUsage && IncludePreviousUsage,
            ScheduleType: scheduleType,
            ActiveDays: activeDays,
            SpecificDate: specificDate,
            KeywordRule: kwCfg,
            BackgroundEnabled: BackgroundDetectionEnabled);

        return true;
    }

    private static string CleanAppTitle(string appName)
    {
        var baseName = appName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? appName[..^4]
            : appName;
        if (string.IsNullOrWhiteSpace(baseName)) return appName;
        return char.ToUpperInvariant(baseName[0]) + baseName[1..];
    }
}
