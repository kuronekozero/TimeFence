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
    private bool _isViewActive;

    [ObservableProperty]
    private DateOnly _weekStartMonday;

    [ObservableProperty]
    private string _weekRangeHeader = string.Empty;

    [ObservableProperty] private string _pageTitleText = "Scheduler";
    [ObservableProperty] private string _pageSubtitleText = "Click an empty time slot to create a block or scheduled limit. Select a block to edit it.";
    [ObservableProperty] private string _previousButtonText = "‹  Previous";
    [ObservableProperty] private string _nextButtonText = "Next  ›";
    [ObservableProperty] private string _newBlockButtonText = "+ New scheduled rule";
    [ObservableProperty] private string _footerHintText = "Schedules support both full blocking and daily time limits on selected days.";
    [ObservableProperty] private string _limitBadgeLabel = "Limit";

    public IReadOnlyList<string> LocalizedDayHeaders { get; private set; } = new[] { "MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN" };
    public IReadOnlyList<ScheduleBlock> VisibleWeekSchedules { get; private set; } = Array.Empty<ScheduleBlock>();

    public event EventHandler? WeekScheduleUpdated;

    public SchedulerViewModel(
        MonitoringCoordinatorService coordinator,
        LocalizationService localization)
    {
        _coordinator = coordinator;
        _localization = localization;
        _weekStartMonday = GetMondayOfWeek(DateOnly.FromDateTime(DateTime.Now));
        _coordinator.StateUpdated += (_, _) =>
        {
            if (_isViewActive) RefreshWeek();
        };
        _localization.LanguageChanged += (_, _) =>
        {
            RefreshLocalizedLabels();
            if (_isViewActive) RefreshWeek();
        };

        RefreshLocalizedLabels();
        RefreshWeek();
    }

    public void SetViewActive(bool isActive)
    {
        _isViewActive = isActive;
        if (isActive)
        {
            RefreshWeek();
        }
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("nav_scheduler", "Scheduler");
        PageSubtitleText = _localization.GetClean("scheduler_instructions", "Click an empty time slot to create a block or scheduled limit. Select a block to edit it.");
        PreviousButtonText = _localization.GetClean("scheduler_prev", "‹  Previous");
        NextButtonText = _localization.GetClean("scheduler_next", "Next  ›");
        NewBlockButtonText = _localization.GetClean("scheduler_new_block", "+ New scheduled rule");
        FooterHintText = _localization.GetClean("scheduler_footer_hint", "Schedules support both full blocking and daily time limits on selected days.");
        LimitBadgeLabel = _localization.GetClean("scheduler_limit_badge", "Limit");
        LocalizedDayHeaders = new[]
        {
            _localization.GetClean("scheduler_col_mon", "MON"),
            _localization.GetClean("scheduler_col_tue", "TUE"),
            _localization.GetClean("scheduler_col_wed", "WED"),
            _localization.GetClean("scheduler_col_thu", "THU"),
            _localization.GetClean("scheduler_col_fri", "FRI"),
            _localization.GetClean("scheduler_col_sat", "SAT"),
            _localization.GetClean("scheduler_col_sun", "SUN")
        };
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
        var startMonth = GetLocalizedMonthShort(WeekStartMonday.Month);
        var endMonth = GetLocalizedMonthShort(weekEnd.Month);
        if (WeekStartMonday.Month == weekEnd.Month)
        {
            WeekRangeHeader = $"{WeekStartMonday.Day} – {weekEnd.Day} {endMonth} {weekEnd.Year}";
        }
        else
        {
            WeekRangeHeader = $"{WeekStartMonday.Day} {startMonth} – {weekEnd.Day} {endMonth} {weekEnd.Year}";
        }

        VisibleWeekSchedules = _coordinator.ReadState(state => state.Schedules
            .Where(s => s.Date >= WeekStartMonday && s.Date <= weekEnd)
            .OrderBy(s => s.Date)
            .ThenBy(s => s.StartTime)
            .ToList());

        WeekScheduleUpdated?.Invoke(this, EventArgs.Empty);
    }

    private string GetLocalizedMonthShort(int month) => month switch
    {
        1 => _localization.GetClean("month_jan_short", "Jan"),
        2 => _localization.GetClean("month_feb_short", "Feb"),
        3 => _localization.GetClean("month_mar_short", "Mar"),
        4 => _localization.GetClean("month_apr_short", "Apr"),
        5 => _localization.GetClean("month_may_short", "May"),
        6 => _localization.GetClean("month_jun_short", "Jun"),
        7 => _localization.GetClean("month_jul_short", "Jul"),
        8 => _localization.GetClean("month_aug_short", "Aug"),
        9 => _localization.GetClean("month_sep_short", "Sep"),
        10 => _localization.GetClean("month_oct_short", "Oct"),
        11 => _localization.GetClean("month_nov_short", "Nov"),
        12 => _localization.GetClean("month_dec_short", "Dec"),
        _ => DateTimeFormatInfo.InvariantInfo.GetAbbreviatedMonthName(month)
    };

    public static DateOnly GetMondayOfWeek(DateOnly date)
    {
        var diff = ((int)date.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        return date.AddDays(-diff);
    }
}
