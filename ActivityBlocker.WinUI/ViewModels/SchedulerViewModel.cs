using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class SchedulerViewModel : ObservableObject
{
    private static readonly string[] FullMonthKeys =
    {
        "month_jan_full", "month_feb_full", "month_mar_full", "month_apr_full",
        "month_may_full", "month_jun_full", "month_jul_full", "month_aug_full",
        "month_sep_full", "month_oct_full", "month_nov_full", "month_dec_full"
    };

    private static readonly string[] ShortMonthKeys =
    {
        "month_jan_short", "month_feb_short", "month_mar_short", "month_apr_short",
        "month_may_short", "month_jun_short", "month_jul_short", "month_aug_short",
        "month_sep_short", "month_oct_short", "month_nov_short", "month_dec_short"
    };

    private readonly MonitoringCoordinatorService _coordinator;
    private readonly LocalizationService _localization;

    [ObservableProperty]
    private DateOnly _weekStartMonday;

    [ObservableProperty]
    private string _weekRangeHeader = string.Empty;

    [ObservableProperty] private string _pageTitleText = "Scheduler";
    [ObservableProperty] private string _pageSubtitleText = "Click an empty time slot to create a block. Select a block to edit it.";
    [ObservableProperty] private string _previousButtonText = "‹  Previous";
    [ObservableProperty] private string _nextButtonText = "Next  ›";
    [ObservableProperty] private string _newBlockButtonText = "+ New scheduled block";
    [ObservableProperty] private string _footerHintText = "Schedules apply to the selected applications and repeat days.";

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
        _localization.LanguageChanged += (_, _) =>
        {
            RefreshLocalizedLabels();
            RefreshWeek();
        };

        RefreshLocalizedLabels();
        RefreshWeek();
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("nav_scheduler", "Scheduler");
        PageSubtitleText = _localization.GetClean("scheduler_instructions", "Click an empty time slot to create a block. Select a block to edit it.");
        PreviousButtonText = $"‹  {_localization.GetClean("scheduler_prev_week", "Previous")}";
        NextButtonText = $"{_localization.GetClean("scheduler_next_week", "Next")}  ›";
        NewBlockButtonText = _localization.GetClean("scheduler_new_block", "+ New scheduled block");
        FooterHintText = _localization.GetClean("scheduler_footer_hint", "Schedules apply to the selected applications and repeat days.");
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
            var monthName = _localization.GetClean(FullMonthKeys[weekEnd.Month - 1], weekEnd.ToString("MMMM"));
            WeekRangeHeader = $"{WeekStartMonday.Day} – {weekEnd.Day} {monthName} {weekEnd.Year}";
        }
        else
        {
            var startMonth = _localization.GetClean(ShortMonthKeys[WeekStartMonday.Month - 1], WeekStartMonday.ToString("MMM"));
            var endMonth = _localization.GetClean(ShortMonthKeys[weekEnd.Month - 1], weekEnd.ToString("MMM"));
            WeekRangeHeader = $"{WeekStartMonday.Day} {startMonth} – {weekEnd.Day} {endMonth} {weekEnd.Year}";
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
