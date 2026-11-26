using System.Collections.ObjectModel;
using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class DayToggleViewModel : ObservableObject
{
    public DayOfWeek Day { get; init; }
    public string LocalizationKey { get; init; } = string.Empty;
    public string FallbackLetter { get; init; } = string.Empty;

    [ObservableProperty]
    private string _shortLetter = string.Empty;

    [ObservableProperty]
    private bool _isSelected;
}

public sealed partial class ScheduleEditorViewModel : ObservableObject
{
    private readonly ScheduleEvaluatorService _evaluator;
    private readonly LocalizationService _localization;

    [ObservableProperty] private bool _isEditMode;
    [ObservableProperty] private string _editingId = string.Empty;
    [ObservableProperty] private bool _isOriginalRecurring;
    [ObservableProperty] private string? _recurringGroupId;
    [ObservableProperty] private string _dialogTitle = "Create scheduled block";
    [ObservableProperty] private string _dateText = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd");
    [ObservableProperty] private string _startTimeText = "09:00";
    [ObservableProperty] private string _endTimeText = "17:00";
    [ObservableProperty] private bool _isRecurring;
    [ObservableProperty] private bool _repeatEveryDay;
    [ObservableProperty] private string? _selectedCandidateApp;
    [ObservableProperty] private string? _validationError;

    [ObservableProperty] private string _appsToBlockEyebrowText = "APPLICATIONS TO BLOCK";
    [ObservableProperty] private string _selectAppPlaceholderText = "Select an application...";
    [ObservableProperty] private string _addAppButtonText = "+ Add app";
    [ObservableProperty] private string _browseExeButtonText = "Browse .exe";
    [ObservableProperty] private string _dateTimeEyebrowText = "DATE & TIME";
    [ObservableProperty] private string _dateLabelText = "Date";
    [ObservableProperty] private string _startLabelText = "Start";
    [ObservableProperty] private string _endLabelText = "End";
    [ObservableProperty] private string _repeatBlockCheckText = "Repeat this block";
    [ObservableProperty] private string _everyDayCheckText = "Every day";
    [ObservableProperty] private string _repeatOnLabelText = "Repeat on";
    [ObservableProperty] private string _deleteBlockButtonText = "Delete block";
    [ObservableProperty] private string _deleteSeriesButtonText = "Delete series";
    [ObservableProperty] private string _cancelButtonText = "Cancel";
    [ObservableProperty] private string _saveButtonText = "Save changes";

    public ObservableCollection<string> SelectedApps { get; } = new();
    public ObservableCollection<string> CandidateApps { get; } = new();
    public ObservableCollection<DayToggleViewModel> WeekDays { get; } = new()
    {
        new DayToggleViewModel { Day = DayOfWeek.Monday, LocalizationKey = "day_letter_mon", FallbackLetter = "M", ShortLetter = "M" },
        new DayToggleViewModel { Day = DayOfWeek.Tuesday, LocalizationKey = "day_letter_tue", FallbackLetter = "T", ShortLetter = "T" },
        new DayToggleViewModel { Day = DayOfWeek.Wednesday, LocalizationKey = "day_letter_wed", FallbackLetter = "W", ShortLetter = "W" },
        new DayToggleViewModel { Day = DayOfWeek.Thursday, LocalizationKey = "day_letter_thu", FallbackLetter = "T", ShortLetter = "T" },
        new DayToggleViewModel { Day = DayOfWeek.Friday, LocalizationKey = "day_letter_fri", FallbackLetter = "F", ShortLetter = "F" },
        new DayToggleViewModel { Day = DayOfWeek.Saturday, LocalizationKey = "day_letter_sat", FallbackLetter = "S", ShortLetter = "S" },
        new DayToggleViewModel { Day = DayOfWeek.Sunday, LocalizationKey = "day_letter_sun", FallbackLetter = "S", ShortLetter = "S" }
    };

    public ScheduleEditorViewModel(
        ScheduleEvaluatorService evaluator,
        LocalizationService localization)
    {
        _evaluator = evaluator;
        _localization = localization;
        _localization.LanguageChanged += (_, _) => RefreshLocalizedLabels();
        RefreshLocalizedLabels();
    }

    public void RefreshLocalizedLabels()
    {
        DialogTitle = IsEditMode
            ? _localization.GetClean("schedule_dialog_edit_header", "Edit scheduled block")
            : _localization.GetClean("schedule_dialog_create_header", "Create scheduled block");
        AppsToBlockEyebrowText = _localization.GetClean("apps_to_block_eyebrow", "APPLICATIONS TO BLOCK");
        SelectAppPlaceholderText = _localization.GetClean("dropdown_placeholder", "Select an application...");
        AddAppButtonText = _localization.GetClean("add_app_short", "+ Add app");
        BrowseExeButtonText = _localization.GetClean("browse_exe_short", "Browse .exe");
        DateTimeEyebrowText = _localization.GetClean("schedule_date_time_eyebrow", "DATE & TIME");
        DateLabelText = _localization.GetClean("schedule_date_label", "Date");
        StartLabelText = _localization.GetClean("schedule_start_label", "Start");
        EndLabelText = _localization.GetClean("schedule_end_label", "End");
        RepeatBlockCheckText = _localization.GetClean("schedule_repeat_checkbox", "Repeat this block");
        EveryDayCheckText = _localization.GetClean("repeat_every_day_short", "Every day");
        RepeatOnLabelText = _localization.GetClean("repeat_on_label", "Repeat on");
        DeleteBlockButtonText = _localization.GetClean("delete_block_button", "Delete block");
        DeleteSeriesButtonText = _localization.GetClean("delete_series_button", "Delete series");
        CancelButtonText = _localization.GetClean("keyword_dialog_cancel_button", "Cancel");
        SaveButtonText = IsEditMode
            ? _localization.GetClean("save_changes_button", "Save changes")
            : _localization.GetClean("create_block_button", "Create block");

        foreach (var wd in WeekDays)
        {
            wd.ShortLetter = _localization.GetClean(wd.LocalizationKey, wd.FallbackLetter);
        }
    }

    public void InitializeForCreate(DateOnly date, TimeOnly startTime, IReadOnlyList<string> knownApps)
    {
        IsEditMode = false;
        EditingId = Guid.NewGuid().ToString();
        IsOriginalRecurring = false;
        RecurringGroupId = null;
        DateText = date.ToString("yyyy-MM-dd");
        StartTimeText = startTime.ToString("HH:mm");
        EndTimeText = startTime.AddHours(1).ToString("HH:mm");
        IsRecurring = false;
        RepeatEveryDay = false;
        ValidationError = null;

        SelectedApps.Clear();
        CandidateApps.Clear();
        foreach (var app in knownApps) CandidateApps.Add(app);
        SelectedCandidateApp = CandidateApps.FirstOrDefault();

        foreach (var wd in WeekDays)
        {
            wd.IsSelected = wd.Day == date.DayOfWeek;
        }

        RefreshLocalizedLabels();
    }

    public void InitializeForEdit(ScheduleBlock block, IReadOnlyList<string> knownApps)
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
        ValidationError = null;

        SelectedApps.Clear();
        foreach (var app in block.AppNames) SelectedApps.Add(app);

        CandidateApps.Clear();
        foreach (var app in knownApps) CandidateApps.Add(app);
        SelectedCandidateApp = CandidateApps.FirstOrDefault();

        foreach (var wd in WeekDays)
        {
            wd.IsSelected = wd.Day == block.Date.DayOfWeek;
        }

        RefreshLocalizedLabels();
    }

    [RelayCommand]
    public void AddSelectedApp()
    {
        if (string.IsNullOrWhiteSpace(SelectedCandidateApp)) return;
        if (!SelectedApps.Contains(SelectedCandidateApp, StringComparer.OrdinalIgnoreCase))
        {
            SelectedApps.Add(SelectedCandidateApp);
        }
        ValidationError = null;
    }

    public void AddBrowsedExecutable(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;
        var exeName = Path.GetFileName(filePath);
        if (!CandidateApps.Contains(exeName, StringComparer.OrdinalIgnoreCase))
        {
            CandidateApps.Add(exeName);
        }
        if (!SelectedApps.Contains(exeName, StringComparer.OrdinalIgnoreCase))
        {
            SelectedApps.Add(exeName);
        }
        SelectedCandidateApp = exeName;
        ValidationError = null;
    }

    [RelayCommand]
    public void RemoveApp(string appName)
    {
        SelectedApps.Remove(appName);
    }

    public bool TryBuildBlocks(out IReadOnlyList<ScheduleBlock> createdBlocks, out ScheduleBlock? updatedSingleBlock)
    {
        createdBlocks = Array.Empty<ScheduleBlock>();
        updatedSingleBlock = null;
        ValidationError = null;

        if (SelectedApps.Count == 0)
        {
            ValidationError = _localization.GetClean("select_one_app_error", "Please select at least one application.");
            return false;
        }

        if (!DateOnly.TryParse(DateText.Trim(), out var date))
        {
            ValidationError = _localization.GetClean("invalid_date_error", "Please enter a valid date in YYYY-MM-DD format.");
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

        if (IsEditMode)
        {
            var apps = SelectedApps.ToList();
            updatedSingleBlock = new ScheduleBlock
            {
                Id = EditingId,
                AppNames = apps,
                Date = date,
                StartTime = startTime,
                EndTime = endTime,
                IsRecurring = IsOriginalRecurring,
                RecurringGroupId = RecurringGroupId,
                ColorHex = ScheduleEvaluatorService.PickColorForApps(apps)
            };
            return true;
        }

        if (IsRecurring)
        {
            var repeatDays = WeekDays.Where(d => d.IsSelected).Select(d => d.Day).ToList();
            if (!RepeatEveryDay && repeatDays.Count == 0)
            {
                ValidationError = _localization.GetClean("select_one_day_error", "Please select at least one day to repeat on, or check Every day.");
                return false;
            }

            createdBlocks = _evaluator.CreateRecurringBlocks(
                SelectedApps,
                date,
                startTime,
                endTime,
                RepeatEveryDay,
                repeatDays);
            return true;
        }

        var singleApps = SelectedApps.ToList();
        createdBlocks = new[]
        {
            new ScheduleBlock
            {
                Id = Guid.NewGuid().ToString(),
                AppNames = singleApps,
                Date = date,
                StartTime = startTime,
                EndTime = endTime,
                IsRecurring = false,
                ColorHex = ScheduleEvaluatorService.PickColorForApps(singleApps)
            }
        };
        return true;
    }
}
