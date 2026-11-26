using System.Collections.ObjectModel;
using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class DayToggleViewModel : ObservableObject
{
    public DayOfWeek Day { get; init; }
    public string ShortLetter { get; init; } = string.Empty;

    [ObservableProperty]
    private bool _isSelected;
}

public sealed partial class ScheduleEditorViewModel : ObservableObject
{
    private readonly ScheduleEvaluatorService _evaluator;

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

    public ObservableCollection<string> SelectedApps { get; } = new();
    public ObservableCollection<string> CandidateApps { get; } = new();
    public ObservableCollection<DayToggleViewModel> WeekDays { get; } = new()
    {
        new DayToggleViewModel { Day = DayOfWeek.Monday, ShortLetter = "M" },
        new DayToggleViewModel { Day = DayOfWeek.Tuesday, ShortLetter = "T" },
        new DayToggleViewModel { Day = DayOfWeek.Wednesday, ShortLetter = "W" },
        new DayToggleViewModel { Day = DayOfWeek.Thursday, ShortLetter = "T" },
        new DayToggleViewModel { Day = DayOfWeek.Friday, ShortLetter = "F" },
        new DayToggleViewModel { Day = DayOfWeek.Saturday, ShortLetter = "S" },
        new DayToggleViewModel { Day = DayOfWeek.Sunday, ShortLetter = "S" }
    };

    public ScheduleEditorViewModel(ScheduleEvaluatorService evaluator)
    {
        _evaluator = evaluator;
    }

    public void InitializeForCreate(DateOnly date, TimeOnly startTime, IReadOnlyList<string> knownApps)
    {
        IsEditMode = false;
        EditingId = Guid.NewGuid().ToString();
        IsOriginalRecurring = false;
        RecurringGroupId = null;
        DialogTitle = "Create scheduled block";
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
    }

    public void InitializeForEdit(ScheduleBlock block, IReadOnlyList<string> knownApps)
    {
        IsEditMode = true;
        EditingId = block.Id;
        IsOriginalRecurring = block.IsRecurring;
        RecurringGroupId = block.RecurringGroupId;
        DialogTitle = "Edit scheduled block";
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
            ValidationError = "Please select at least one application to block.";
            return false;
        }

        if (!DateOnly.TryParse(DateText.Trim(), out var date))
        {
            ValidationError = "Please enter a valid date in YYYY-MM-DD format.";
            return false;
        }

        TimeOnly startTime;
        TimeOnly endTime;
        try
        {
            startTime = _evaluator.NormalizeTimeInput(StartTimeText);
            endTime = _evaluator.NormalizeTimeInput(EndTimeText);
        }
        catch (FormatException ex)
        {
            ValidationError = ex.Message;
            return false;
        }

        if (startTime >= endTime)
        {
            ValidationError = "Start time must be earlier than end time.";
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
                ValidationError = "Please select at least one day to repeat on, or check 'Every day'.";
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
