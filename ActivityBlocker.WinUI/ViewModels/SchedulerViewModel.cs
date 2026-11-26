using System.Globalization;
using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class SchedulerViewModel : ObservableObject
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly LocalizationService _localization;

    [ObservableProperty]
    private DateOnly _weekStartMonday;

    [ObservableProperty]
    private string _weekRangeHeader = string.Empty;

    [ObservableProperty] private string _pageTitleText = "Scheduler";
    [ObservableProperty] private string _pageSubtitleText = "Click an empty time slot to create a block. Select a block to edit it.";

    public IReadOnlyList<ScheduleBlock> VisibleWeekSchedules { get; private set; } = Array.Empty<ScheduleBlock>();

    public event EventHandler? WeekScheduleUpdated;

    public SchedulerViewModel(
        MonitoringCoordinatorService coordinator,
        LocalizationService localization)
    {
        _coordinator = coordinator;
        _localization = localization;
        _weekStartMonday = GetMondayOfWeek(DateOnly.FromDateTime(DateTime.Now));
        _coordinator.StateUpdated += (_, _) => RefreshWeek();
        _localization.LanguageChanged += (_, _) => RefreshLocalizedLabels();

        RefreshLocalizedLabels();
        RefreshWeek();
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("nav_scheduler", "Scheduler");
        PageSubtitleText = _localization.GetClean("scheduler_instructions", "Click an empty time slot to create a block. Select a block to edit it.");
    }

    [RelayCommand]
    public void PreviousWeek()
    {
        WeekStartMonday = WeekStartMonday.AddDays(-7);
        RefreshWeek();
    }

    [RelayCommand]
    public void NextWeek()
    {
        WeekStartMonday = WeekStartMonday.AddDays(7);
        RefreshWeek();
    }

    [RelayCommand]
    public void GoToCurrentWeek()
    {
        WeekStartMonday = GetMondayOfWeek(DateOnly.FromDateTime(DateTime.Now));
        RefreshWeek();
    }

    public void RefreshWeek()
    {
        var weekEnd = WeekStartMonday.AddDays(6);
        if (WeekStartMonday.Month == weekEnd.Month)
        {
            WeekRangeHeader = $"{WeekStartMonday.Day} – {weekEnd.Day} {weekEnd.ToString("MMMM yyyy", CultureInfo.InvariantCulture)}";
        }
        else
        {
            WeekRangeHeader = $"{WeekStartMonday.Day} {WeekStartMonday.ToString("MMM", CultureInfo.InvariantCulture)} – {weekEnd.Day} {weekEnd.ToString("MMM yyyy", CultureInfo.InvariantCulture)}";
        }

        VisibleWeekSchedules = _coordinator.State.Schedules
            .Where(s => s.Date >= WeekStartMonday && s.Date <= weekEnd)
            .OrderBy(s => s.Date)
            .ThenBy(s => s.StartTime)
            .ToList();

        WeekScheduleUpdated?.Invoke(this, EventArgs.Empty);
    }

    public static DateOnly GetMondayOfWeek(DateOnly date)
    {
        var diff = ((int)date.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        return date.AddDays(-diff);
    }
}
