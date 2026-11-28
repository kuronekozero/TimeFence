using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Controls;
using ActivityBlocker.WinUI.Dialogs;
using ActivityBlocker.WinUI.Services;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinRT.Interop;

namespace ActivityBlocker.WinUI.Views;

public sealed partial class SchedulerPage : Page
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly IServiceProvider _services;
    private readonly ThemeService _themeService;
    private readonly LocalizationService _localization;

    public SchedulerViewModel ViewModel { get; }

    public SchedulerPage(
        SchedulerViewModel viewModel,
        MonitoringCoordinatorService coordinator,
        IServiceProvider services,
        ThemeService themeService,
        LocalizationService localization)
    {
        ViewModel = viewModel;
        _coordinator = coordinator;
        _services = services;
        _themeService = themeService;
        _localization = localization;
        InitializeComponent();

        ViewModel.WeekScheduleUpdated += (_, _) => RenderCurrentWeek();
        _themeService.ThemeChanged += (_, _) => RenderCurrentWeek();
        Loaded += (_, _) => RenderCurrentWeek();
    }

    private void RenderCurrentWeek()
    {
        ScheduleGrid.RenderWeek(
            ViewModel.WeekStartMonday,
            ViewModel.VisibleWeekSchedules,
            ViewModel.LocalizedDayHeaders,
            _themeService.IsDarkMode,
            ViewModel.LimitBadgeLabel,
            _coordinator.State.Groups);
    }

    private async Task<bool> ConfirmPasswordIfEnabledAsync(string promptMessage)
    {
        if (!_coordinator.Settings.PasswordEnabled || string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            return true;
        }

        var unlock = new UnlockPromptDialog(_localization)
        {
            XamlRoot = XamlRoot,
            RequestedTheme = _themeService.CurrentTheme
        };
        unlock.Configure(
            _localization.GetClean("password_required_title", "Password Required"),
            promptMessage,
            _coordinator.Settings.HashedPassword);
        await unlock.ShowAsync();
        return unlock.IsAuthenticated;
    }

    private async void ScheduleGrid_SlotClicked(object? sender, TimeSlotClickedArgs e)
    {
        await OpenCreateDialogAsync(e.Date, e.StartTime);
    }

    private async void NewBlockButton_Click(object sender, RoutedEventArgs e)
    {
        var now = DateTime.Now;
        await OpenCreateDialogAsync(DateOnly.FromDateTime(now), new TimeOnly(now.Hour, 0));
    }

    private async Task OpenCreateDialogAsync(DateOnly date, TimeOnly startTime)
    {
        if (App.MainAppWindow is null) return;
        var dialog = _services.GetRequiredService<ScheduleEditorDialog>();
        dialog.XamlRoot = XamlRoot;
        dialog.RequestedTheme = _themeService.CurrentTheme;
        dialog.AttachHostWindow(WindowNative.GetWindowHandle(App.MainAppWindow));
        dialog.PrepareCreate(date, startTime, _coordinator.GetKnownTrackedAndRunningApps(), _coordinator.GetGroupsSnapshot());
        await dialog.ShowAsync();

        if (dialog.Outcome == ScheduleDialogOutcome.Saved && dialog.CreatedBlocks.Count > 0)
        {
            _coordinator.AddSchedules(dialog.CreatedBlocks);
        }
    }

    private async void ScheduleGrid_BlockClicked(object? sender, ScheduleBlock block)
    {
        if (App.MainAppWindow is null) return;
        if (!await ConfirmPasswordIfEnabledAsync(
                _localization.GetClean("password_schedule_prompt", "Enter your password to modify or delete this schedule.")))
        {
            return;
        }

        var dialog = _services.GetRequiredService<ScheduleEditorDialog>();
        dialog.XamlRoot = XamlRoot;
        dialog.RequestedTheme = _themeService.CurrentTheme;
        dialog.AttachHostWindow(WindowNative.GetWindowHandle(App.MainAppWindow));
        dialog.PrepareEdit(block, _coordinator.GetKnownTrackedAndRunningApps(), _coordinator.GetGroupsSnapshot());
        await dialog.ShowAsync();

        switch (dialog.Outcome)
        {
            case ScheduleDialogOutcome.Saved when dialog.UpdatedBlock is not null:
                _coordinator.UpdateSingleSchedule(dialog.UpdatedBlock);
                break;
            case ScheduleDialogOutcome.DeletedSingle:
                _coordinator.DeleteSchedule(block.Id, deleteEntireRecurringSeries: false);
                break;
            case ScheduleDialogOutcome.DeletedSeries:
                _coordinator.DeleteSchedule(block.Id, deleteEntireRecurringSeries: true);
                break;
        }
    }
}
