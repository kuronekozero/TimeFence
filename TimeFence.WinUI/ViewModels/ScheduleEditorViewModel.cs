using System.Collections.ObjectModel;
using TimeFence.Core.Models;
using TimeFence.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TimeFence.WinUI.ViewModels;

public sealed partial class DayToggleViewModel : ObservableObject
{
    public DayOfWeek Day { get; init; }

    [ObservableProperty]
    private string _shortLetter = string.Empty;

    [ObservableProperty]
    private bool _isSelected;
}

public sealed class ScheduleKeywordChipViewModel
{
    public string Keyword { get; }
    public ScheduleAppItemViewModel Owner { get; }

    public ScheduleKeywordChipViewModel(string keyword, ScheduleAppItemViewModel owner)
    {
        Keyword = keyword;
        Owner = owner;
    }
}

public sealed partial class ScheduleAppItemViewModel : ObservableObject
{
    private readonly LocalizationService _localization;

    public string AppName { get; }
    public string BlockModeGroupName { get; }
    public ObservableCollection<ScheduleKeywordChipViewModel> Keywords { get; } = new();
    public ObservableCollection<ScheduleKeywordChipViewModel> ExcludeKeywords { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveKeywordRule))]
    [NotifyPropertyChangedFor(nameof(SummaryCountText))]
    private bool _enableKeywordFiltering;

    [ObservableProperty] private bool _reverseMatching;
    [ObservableProperty] private bool _caseSensitive;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BlockKeywordsOnly))]
    private bool _blockEntireApp = true;

    [ObservableProperty] private bool _isExpanded;
    [ObservableProperty] private string _keywordInput = string.Empty;
    [ObservableProperty] private string _excludeKeywordInput = string.Empty;
    [ObservableProperty] private string? _duplicateNotice;

    public string KeywordsButtonText { get; }
    public string EnableFilteringText { get; }
    public string KeywordPlaceholderText { get; }
    public string AddKeywordButtonText { get; }
    public string ExcludeLabelText { get; }
    public string ExcludePlaceholderText { get; }
    public string AddExcludeButtonText { get; }
    public string ExcludeTooltipText { get; }
    public string ReverseMatchingText { get; }
    public string CaseSensitiveText { get; }
    public string BlockEntireAppText { get; }
    public string BlockKeywordsOnlyText { get; }
    public string EnableFilteringTooltipText { get; }
    public string ReverseMatchingTooltipText { get; }
    public string BlockEntireAppTooltipText { get; }
    public string BlockKeywordsOnlyTooltipText { get; }

    public bool BlockKeywordsOnly
    {
        get => !BlockEntireApp;
        set
        {
            if (BlockEntireApp == value)
            {
                BlockEntireApp = !value;
            }
        }
    }

    public bool HasActiveKeywordRule => EnableKeywordFiltering && (Keywords.Count > 0 || ExcludeKeywords.Count > 0);

    public string SummaryCountText
    {
        get
        {
            var kwPart = Keywords.Count > 0
                ? _localization.FormatClean("group_member_rule_summary", "{count} kw", ("count", Keywords.Count))
                : string.Empty;
            var excPart = ExcludeKeywords.Count > 0 ? $"{ExcludeKeywords.Count} exc" : string.Empty;
            if (!string.IsNullOrEmpty(kwPart) && !string.IsNullOrEmpty(excPart))
            {
                return $"{kwPart} · {excPart}";
            }
            return !string.IsNullOrEmpty(kwPart) ? kwPart : excPart;
        }
    }

    public ScheduleAppItemViewModel(
        string appName,
        KeywordRuleConfig? initialRule,
        LocalizationService localization)
    {
        AppName = appName;
        BlockModeGroupName = $"SchedAppMode_{Guid.NewGuid():N}";
        _localization = localization;

        KeywordsButtonText = localization.GetClean("group_member_keywords_btn", "Keywords");
        EnableFilteringText = localization.GetClean("keyword_modal_enable", "Enable keyword filtering");
        KeywordPlaceholderText = localization.GetClean("keyword_modal_placeholder", "Add keyword or website...");
        AddKeywordButtonText = localization.GetClean("keyword_modal_add", "Add");
        ExcludeLabelText = localization.GetClean("keyword_modal_exclude_label", "Exception keywords (always ignore)");
        ExcludePlaceholderText = localization.GetClean("keyword_modal_exclude_placeholder", "Add excluded keyword or URL…");
        AddExcludeButtonText = localization.GetClean("keyword_modal_exclude_add", "Add exception");
        ExcludeTooltipText = localization.GetClean("tooltip_rule_exclude_keywords", "Any window, tab, or URL matching an exception keyword is always ignored—it will never count toward the timer or be blocked, even if it also matches your main keywords.");
        ReverseMatchingText = localization.GetClean("keyword_modal_reverse", "Reverse matching (allow only listed keywords)");
        CaseSensitiveText = localization.GetClean("keyword_modal_case_sensitive", "Case-sensitive matching");
        BlockEntireAppText = localization.GetClean("keyword_modal_block_all", "Block the entire application");
        BlockKeywordsOnlyText = localization.GetClean("keyword_modal_block_kw", "Block only when a keyword matches");
        EnableFilteringTooltipText = localization.GetClean("tooltip_rule_keyword_filtering", "Only triggers this rule when a window or browser tab title contains one of your keywords—great for blocking a specific website or Discord channel without limiting the whole app.");
        ReverseMatchingTooltipText = localization.GetClean("tooltip_rule_reverse_matching", "Flips the rule around: allows listed keywords and blocks everything else inside this application.");
        BlockEntireAppTooltipText = localization.GetClean("tooltip_rule_block_entire_app", "When a matching keyword triggers during the schedule, the entire application will be closed.");
        BlockKeywordsOnlyTooltipText = localization.GetClean("tooltip_rule_block_keywords_only", "Closes only the window or tab matching your keywords, letting you keep using other windows of the app.");

        if (initialRule is not null)
        {
            _enableKeywordFiltering = initialRule.Enabled;
            _reverseMatching = initialRule.ReverseMatching;
            _caseSensitive = initialRule.CaseSensitive;
            _blockEntireApp = initialRule.BlockMode == KeywordBlockMode.FullApp;
            if (initialRule.Keywords is not null)
            {
                foreach (var kw in initialRule.Keywords)
                {
                    if (!string.IsNullOrWhiteSpace(kw))
                    {
                        Keywords.Add(new ScheduleKeywordChipViewModel(kw.Trim(), this));
                    }
                }
            }
            if (initialRule.ExcludeKeywords is not null)
            {
                foreach (var kw in initialRule.ExcludeKeywords)
                {
                    if (!string.IsNullOrWhiteSpace(kw))
                    {
                        ExcludeKeywords.Add(new ScheduleKeywordChipViewModel(kw.Trim(), this));
                    }
                }
            }
        }
    }

    public void AddKeyword(string raw)
    {
        DuplicateNotice = null;
        var trimmed = raw.Trim();
        if (string.IsNullOrEmpty(trimmed)) return;

        var comparison = CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (Keywords.Any(k => string.Equals(k.Keyword, trimmed, comparison)))
        {
            DuplicateNotice = _localization.FormatClean(
                "keyword_dialog_duplicate_keyword_message",
                "The keyword '{keyword}' is already in the list.",
                ("keyword", trimmed));
            return;
        }

        Keywords.Add(new ScheduleKeywordChipViewModel(trimmed, this));
        KeywordInput = string.Empty;
        EnableKeywordFiltering = true;
        RefreshSummary();
    }

    public void RemoveKeyword(ScheduleKeywordChipViewModel chip)
    {
        Keywords.Remove(chip);
        DuplicateNotice = null;
        RefreshSummary();
    }

    public void AddExcludeKeyword(string raw)
    {
        DuplicateNotice = null;
        var trimmed = raw.Trim();
        if (string.IsNullOrEmpty(trimmed)) return;

        var comparison = CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (ExcludeKeywords.Any(k => string.Equals(k.Keyword, trimmed, comparison)))
        {
            DuplicateNotice = _localization.FormatClean(
                "keyword_dialog_duplicate_keyword_message",
                "The keyword '{keyword}' is already in the list.",
                ("keyword", trimmed));
            return;
        }

        ExcludeKeywords.Add(new ScheduleKeywordChipViewModel(trimmed, this));
        ExcludeKeywordInput = string.Empty;
        EnableKeywordFiltering = true;
        RefreshSummary();
    }

    public void RemoveExcludeKeyword(ScheduleKeywordChipViewModel chip)
    {
        ExcludeKeywords.Remove(chip);
        DuplicateNotice = null;
        RefreshSummary();
    }

    public void RefreshSummary()
    {
        OnPropertyChanged(nameof(HasActiveKeywordRule));
        OnPropertyChanged(nameof(SummaryCountText));
    }

    public KeywordRuleConfig ToKeywordRuleConfig() => new()
    {
        Enabled = EnableKeywordFiltering,
        ReverseMatching = ReverseMatching,
        CaseSensitive = CaseSensitive,
        BlockMode = BlockEntireApp ? KeywordBlockMode.FullApp : KeywordBlockMode.KeywordOnly,
        Keywords = Keywords.Select(k => k.Keyword).ToList(),
        ExcludeKeywords = ExcludeKeywords.Select(k => k.Keyword).ToList()
    };
}

public sealed partial class ScheduleEditorViewModel : ObservableObject
{
    private readonly ScheduleEvaluatorService _evaluator;
    private readonly LocalizationService _localization;

    [ObservableProperty] private bool _isEditMode;
    [ObservableProperty] private string _editingId = string.Empty;
    [ObservableProperty] private bool _isOriginalRecurring;
    [ObservableProperty] private string? _recurringGroupId;
    [ObservableProperty] private string _dialogTitle = "Create scheduled rule";
    [ObservableProperty] private string _dateText = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd");
    [ObservableProperty] private string _startTimeText = "09:00";
    [ObservableProperty] private string _endTimeText = "17:00";
    [ObservableProperty] private bool _isRecurring;
    [ObservableProperty] private bool _repeatEveryDay;
    [ObservableProperty] private string? _selectedCandidateApp;
    [ObservableProperty] private string _customExeInput = string.Empty;
    [ObservableProperty] private GroupChoiceItem? _selectedCandidateGroup;
    [ObservableProperty] private string? _validationError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTimeLimitMode))]
    private bool _isFullBlockMode = true;

    [ObservableProperty] private int _limitHours = 1;
    [ObservableProperty] private int _limitMinutes = 0;
    [ObservableProperty] private int _limitSeconds = 0;

    public bool IsTimeLimitMode => !IsFullBlockMode;
    public bool HasCandidateGroups => CandidateGroups.Count > 0;

    [ObservableProperty] private string _appsEyebrowText = "APPLICATIONS & GROUPS";
    [ObservableProperty] private string _appPlaceholderText = "Select an application...";
    [ObservableProperty] private string _groupPlaceholderText = "Select a group...";
    [ObservableProperty] private string _addAppButtonText = "+ Add app";
    [ObservableProperty] private string _addGroupButtonText = "+ Add group";
    [ObservableProperty] private string _browseExeButtonText = "Browse .exe";
    [ObservableProperty] private string _dateTimeEyebrowText = "DATE & TIME";
    [ObservableProperty] private string _dateLabelText = "Date";
    [ObservableProperty] private string _startLabelText = "Start";
    [ObservableProperty] private string _endLabelText = "End";
    [ObservableProperty] private string _allDayButtonText = "All day";
    [ObservableProperty] private string _ruleModeEyebrowText = "RULE TYPE";
    [ObservableProperty] private string _fullBlockRadioText = "Block completely during window";
    [ObservableProperty] private string _timeLimitRadioText = "Set time limit during window";
    [ObservableProperty] private string _allowedTimeLimitLabelText = "Allowed time limit";
    [ObservableProperty] private string _hoursShortText = "HOURS";
    [ObservableProperty] private string _minutesShortText = "MINUTES";
    [ObservableProperty] private string _secondsShortText = "SECONDS";
    [ObservableProperty] private string _repeatBlockLabelText = "Repeat this rule";
    [ObservableProperty] private string _everyDayLabelText = "Every day";
    [ObservableProperty] private string _repeatOnLabelText = "Repeat on";
    [ObservableProperty] private string _deleteBlockButtonText = "Delete block";
    [ObservableProperty] private string _deleteSeriesButtonText = "Delete series";
    [ObservableProperty] private string _cancelButtonText = "Cancel";
    [ObservableProperty] private string _saveChangesButtonText = "Save changes";

    public ObservableCollection<ScheduleAppItemViewModel> SelectedApps { get; } = new();
    public ObservableCollection<string> CandidateApps { get; } = new();
    public ObservableCollection<GroupChoiceItem> CandidateGroups { get; } = new();
    public ObservableCollection<GroupChoiceItem> SelectedGroups { get; } = new();
    public ObservableCollection<DayToggleViewModel> WeekDays { get; } = new()
    {
        new DayToggleViewModel { Day = DayOfWeek.Monday, ShortLetter = "Mon" },
        new DayToggleViewModel { Day = DayOfWeek.Tuesday, ShortLetter = "Tue" },
        new DayToggleViewModel { Day = DayOfWeek.Wednesday, ShortLetter = "Wed" },
        new DayToggleViewModel { Day = DayOfWeek.Thursday, ShortLetter = "Thu" },
        new DayToggleViewModel { Day = DayOfWeek.Friday, ShortLetter = "Fri" },
        new DayToggleViewModel { Day = DayOfWeek.Saturday, ShortLetter = "Sat" },
        new DayToggleViewModel { Day = DayOfWeek.Sunday, ShortLetter = "Sun" }
    };

    public ScheduleEditorViewModel(
        ScheduleEvaluatorService evaluator,
        LocalizationService localization)
    {
        _evaluator = evaluator;
        _localization = localization;
        RefreshLocalizedLabels();
    }

    private void RefreshLocalizedLabels()
    {
        DialogTitle = IsEditMode
            ? _localization.GetClean("scheduler_dialog_edit", "Edit scheduled rule")
            : _localization.GetClean("scheduler_dialog_create", "Create scheduled rule");
        AppsEyebrowText = _localization.GetClean("scheduler_apps_and_groups", "APPLICATIONS & GROUPS");
        AppPlaceholderText = _localization.GetClean("dropdown_placeholder", "Select an application...");
        GroupPlaceholderText = _localization.GetClean("group_dropdown_placeholder", "Select a group...");
        AddAppButtonText = _localization.GetClean("scheduler_add_app", "+ Add app");
        AddGroupButtonText = _localization.GetClean("scheduler_add_group", "+ Add group");
        BrowseExeButtonText = _localization.GetClean("scheduler_browse_exe", "Browse .exe");
        DateTimeEyebrowText = _localization.GetClean("scheduler_date_time", "DATE & TIME");
        DateLabelText = _localization.GetClean("scheduler_date_label", "Date");
        StartLabelText = _localization.GetClean("scheduler_start_label", "Start");
        EndLabelText = _localization.GetClean("scheduler_end_label", "End");
        AllDayButtonText = _localization.GetClean("scheduler_all_day_btn", "All day");
        RuleModeEyebrowText = _localization.GetClean("scheduler_rule_mode_label", "RULE TYPE");
        FullBlockRadioText = _localization.GetClean("scheduler_mode_full_block", "Block completely during window");
        TimeLimitRadioText = _localization.GetClean("scheduler_mode_time_limit", "Set time limit during window");
        AllowedTimeLimitLabelText = _localization.GetClean("scheduler_time_limit_label", "Allowed time limit");
        HoursShortText = _localization.GetClean("dashboard_hours_short", "HOURS");
        MinutesShortText = _localization.GetClean("dashboard_minutes_short", "MINUTES");
        SecondsShortText = _localization.GetClean("dashboard_seconds_short", "SECONDS");
        RepeatBlockLabelText = _localization.GetClean("scheduler_repeat_block", "Repeat this rule");
        EveryDayLabelText = _localization.GetClean("scheduler_every_day", "Every day");
        RepeatOnLabelText = _localization.GetClean("scheduler_repeat_on", "Repeat on");
        DeleteBlockButtonText = _localization.GetClean("scheduler_delete_block", "Delete block");
        DeleteSeriesButtonText = _localization.GetClean("scheduler_delete_series", "Delete series");
        CancelButtonText = _localization.GetClean("scheduler_cancel", "Cancel");
        SaveChangesButtonText = _localization.GetClean("scheduler_save_changes", "Save changes");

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

        for (var i = 0; i < WeekDays.Count && i < dayKeys.Length; i++)
        {
            WeekDays[i].ShortLetter = _localization.GetClean(dayKeys[i].Item1, dayKeys[i].Item2);
        }
    }

    public void InitializeForCreate(
        DateOnly date,
        TimeOnly startTime,
        IReadOnlyList<string> knownApps,
        IReadOnlyList<AppGroup>? knownGroups = null)
    {
        IsEditMode = false;
        EditingId = Guid.NewGuid().ToString();
        IsOriginalRecurring = false;
        RecurringGroupId = null;
        DateText = date.ToString("yyyy-MM-dd");
        StartTimeText = startTime.ToString("HH:mm");
        EndTimeText = startTime.Hour >= 23 ? "23:59" : startTime.AddHours(1).ToString("HH:mm");
        IsRecurring = false;
        RepeatEveryDay = false;
        IsFullBlockMode = true;
        LimitHours = 1;
        LimitMinutes = 0;
        LimitSeconds = 0;
        CustomExeInput = string.Empty;
        ValidationError = null;

        SelectedApps.Clear();
        CandidateApps.Clear();
        foreach (var app in knownApps) CandidateApps.Add(app);
        SelectedCandidateApp = CandidateApps.FirstOrDefault();

        PopulateGroups(knownGroups, selectedGroupIds: null);

        foreach (var wd in WeekDays)
        {
            wd.IsSelected = wd.Day == date.DayOfWeek;
        }

        RefreshLocalizedLabels();
    }

    public void InitializeForEdit(
        ScheduleBlock block,
        IReadOnlyList<string> knownApps,
        IReadOnlyList<AppGroup>? knownGroups = null)
    {
        IsEditMode = true;
        EditingId = block.Id;
        IsOriginalRecurring = block.IsRecurring;
        RecurringGroupId = block.RecurringGroupId;
        DateText = block.Date.ToString("yyyy-MM-dd");
        StartTimeText = block.StartTime.ToString("HH:mm");
        EndTimeText = block.EndTime.ToString("HH:mm");
        IsRecurring = block.IsRecurring;
        RepeatEveryDay = false;
        IsFullBlockMode = block.RuleMode != ScheduleRuleMode.TimeLimit;
        CustomExeInput = string.Empty;

        var totalLimit = block.TimeLimitSeconds > 0 ? block.TimeLimitSeconds : 3600;
        LimitHours = totalLimit / 3600;
        LimitMinutes = (totalLimit % 3600) / 60;
        LimitSeconds = totalLimit % 60;
        ValidationError = null;

        SelectedApps.Clear();
        foreach (var app in block.AppNames)
        {
            KeywordRuleConfig? appRule = null;
            if (block.AppKeywordRules is not null)
            {
                if (!block.AppKeywordRules.TryGetValue(app, out appRule))
                {
                    foreach (var (key, rule) in block.AppKeywordRules)
                    {
                        if (string.Equals(key.Trim(), app.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            appRule = rule;
                            break;
                        }
                    }
                }
            }
            SelectedApps.Add(new ScheduleAppItemViewModel(app, appRule, _localization));
        }

        CandidateApps.Clear();
        foreach (var app in knownApps) CandidateApps.Add(app);
        foreach (var app in block.AppNames)
        {
            if (!CandidateApps.Contains(app, StringComparer.OrdinalIgnoreCase))
            {
                CandidateApps.Add(app);
            }
        }
        SelectedCandidateApp = CandidateApps.FirstOrDefault();

        PopulateGroups(knownGroups, block.GroupIds);

        foreach (var wd in WeekDays)
        {
            wd.IsSelected = wd.Day == block.Date.DayOfWeek;
        }

        RefreshLocalizedLabels();
    }

    private void PopulateGroups(IReadOnlyList<AppGroup>? knownGroups, IReadOnlyList<string>? selectedGroupIds)
    {
        CandidateGroups.Clear();
        SelectedGroups.Clear();

        if (knownGroups is not null)
        {
            foreach (var g in knownGroups)
            {
                var item = new GroupChoiceItem
                {
                    Id = g.Id,
                    Name = g.Name,
                    MemberCount = g.AppNames.Count,
                    DisplayLabel = $"{g.Name} ({g.AppNames.Count})"
                };
                CandidateGroups.Add(item);

                if (selectedGroupIds is not null &&
                    selectedGroupIds.Contains(g.Id, StringComparer.OrdinalIgnoreCase))
                {
                    SelectedGroups.Add(item);
                }
            }
        }

        SelectedCandidateGroup = CandidateGroups.FirstOrDefault();
        OnPropertyChanged(nameof(HasCandidateGroups));
    }

    [RelayCommand]
    public void SetAllDayWindow()
    {
        StartTimeText = "00:00";
        EndTimeText = "23:59";
    }

    [RelayCommand]
    public void AddSelectedApp()
    {
        if (string.IsNullOrWhiteSpace(SelectedCandidateApp)) return;
        AddAppInternal(SelectedCandidateApp);
    }

    [RelayCommand]
    public void AddCustomExe()
    {
        if (string.IsNullOrWhiteSpace(CustomExeInput)) return;
        AddAppInternal(CustomExeInput);
        CustomExeInput = string.Empty;
    }

    private void AddAppInternal(string rawAppName)
    {
        var clean = rawAppName.Trim();
        if (string.IsNullOrEmpty(clean)) return;

        if (KeywordMatcherService.ProtectedSelfProgramNames.Contains(Path.GetFileName(clean)))
        {
            ValidationError = _localization.FormatClean(
                "error_cannot_block_self",
                "Cannot include TimeFence itself ({app_name}).",
                ("app_name", clean));
            return;
        }

        if (!CandidateApps.Contains(clean, StringComparer.OrdinalIgnoreCase))
        {
            CandidateApps.Add(clean);
        }
        if (!SelectedApps.Any(a => string.Equals(a.AppName, clean, StringComparison.OrdinalIgnoreCase)))
        {
            SelectedApps.Add(new ScheduleAppItemViewModel(clean, null, _localization));
        }
        SelectedCandidateApp = clean;
        ValidationError = null;
    }

    [RelayCommand]
    public void AddSelectedGroup()
    {
        if (SelectedCandidateGroup is null) return;
        if (!SelectedGroups.Any(g => string.Equals(g.Id, SelectedCandidateGroup.Id, StringComparison.OrdinalIgnoreCase)))
        {
            SelectedGroups.Add(SelectedCandidateGroup);
        }
        ValidationError = null;
    }

    public void AddBrowsedExecutable(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;
        AddAppInternal(Path.GetFileName(filePath));
    }

    [RelayCommand]
    public void RemoveApp(ScheduleAppItemViewModel item)
    {
        SelectedApps.Remove(item);
    }

    [RelayCommand]
    public void RemoveGroup(string groupId)
    {
        var item = SelectedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.OrdinalIgnoreCase));
        if (item is not null)
        {
            SelectedGroups.Remove(item);
        }
    }

    public bool TryBuildBlocks(out IReadOnlyList<ScheduleBlock> createdBlocks, out ScheduleBlock? updatedSingleBlock)
    {
        createdBlocks = Array.Empty<ScheduleBlock>();
        updatedSingleBlock = null;
        ValidationError = null;

        if (SelectedApps.Count == 0 && SelectedGroups.Count == 0)
        {
            ValidationError = _localization.GetClean("select_one_app_error", "Please select at least one application or group.");
            return false;
        }

        if (!DateOnly.TryParse(DateText.Trim(), out var date))
        {
            ValidationError = _localization.GetClean("time_format_error", "Please enter a valid date in YYYY-MM-DD format.");
            return false;
        }

        TimeOnly startTime;
        TimeOnly endTime;
        try
        {
            startTime = _evaluator.NormalizeTimeInput(StartTimeText);
            endTime = _evaluator.NormalizeTimeInput(EndTimeText);
        }
        catch (FormatException)
        {
            ValidationError = _localization.GetClean("time_format_error", "Please enter time in HH:MM format (e.g., 09:00 or 17:30).");
            return false;
        }

        if (startTime >= endTime)
        {
            ValidationError = _localization.GetClean("start_before_end_error", "Start time must be before end time.");
            return false;
        }

        var ruleMode = IsFullBlockMode ? ScheduleRuleMode.FullBlock : ScheduleRuleMode.TimeLimit;

        var limitSec = 0;
        if (ruleMode == ScheduleRuleMode.TimeLimit)
        {
            limitSec = (LimitHours * 3600) + (LimitMinutes * 60) + LimitSeconds;
            if (limitSec <= 0)
            {
                ValidationError = _localization.GetClean("error_time_limit_format", "Please enter a valid time limit greater than 0 seconds.");
                return false;
            }
        }

        var apps = SelectedApps.Select(a => a.AppName).ToList();
        var appKeywordRules = new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase);
        foreach (var appItem in SelectedApps)
        {
            if (appItem.EnableKeywordFiltering || appItem.Keywords.Count > 0 || appItem.ExcludeKeywords.Count > 0)
            {
                appKeywordRules[appItem.AppName] = appItem.ToKeywordRuleConfig();
            }
        }
        var groupIds = SelectedGroups.Select(g => g.Id).ToList();
        var colorTargets = apps.Count > 0 ? apps : SelectedGroups.Select(g => g.Name).ToList();

        if (IsEditMode)
        {
            updatedSingleBlock = new ScheduleBlock
            {
                Id = EditingId,
                AppNames = apps,
                GroupIds = groupIds,
                Date = date,
                StartTime = startTime,
                EndTime = endTime,
                IsRecurring = IsOriginalRecurring,
                RecurringGroupId = RecurringGroupId,
                ColorHex = ScheduleEvaluatorService.PickColorForApps(colorTargets),
                RuleMode = ruleMode,
                TimeLimitSeconds = limitSec,
                AppKeywordRules = ScheduleEvaluatorService.CloneRulesForApps(appKeywordRules, apps)
            };
            return true;
        }

        if (IsRecurring)
        {
            var repeatDays = WeekDays.Where(d => d.IsSelected).Select(d => d.Day).ToList();
            if (!RepeatEveryDay && repeatDays.Count == 0)
            {
                ValidationError = _localization.GetClean("select_one_day_error", "Please select at least one day to repeat on, or check 'Every day'.");
                return false;
            }

            createdBlocks = _evaluator.CreateRecurringBlocks(
                apps,
                date,
                startTime,
                endTime,
                RepeatEveryDay,
                repeatDays,
                horizonWeeks: 8,
                ruleMode: ruleMode,
                timeLimitSeconds: limitSec,
                groupIds: groupIds,
                appKeywordRules: appKeywordRules);
            return true;
        }

        createdBlocks = new[]
        {
            new ScheduleBlock
            {
                Id = Guid.NewGuid().ToString(),
                AppNames = apps,
                GroupIds = groupIds,
                Date = date,
                StartTime = startTime,
                EndTime = endTime,
                IsRecurring = false,
                ColorHex = ScheduleEvaluatorService.PickColorForApps(colorTargets),
                RuleMode = ruleMode,
                TimeLimitSeconds = limitSec,
                AppKeywordRules = ScheduleEvaluatorService.CloneRulesForApps(appKeywordRules, apps)
            }
        };
        return true;
    }
}
