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

    public SchedulerViewModel ViewModel { get; }

    public SchedulerPage(
        SchedulerViewModel viewModel,
        MonitoringCoordinatorService coordinator,
        IServiceProvider services,
        LocalizationService localization,
        ThemeService themeService)
    {
        ViewModel = viewModel;
        _coordinator = coordinator;
        _services = services;
        _themeService = themeService;
        InitializeComponent();

        ScheduleGrid.ConfigureServices(localization, _themeService);
        ViewModel.WeekScheduleUpdated += (_, _) => RenderCurrentWeek();
        Loaded += (_, _) => RenderCurrentWeek();
    }

    private void RenderCurrentWeek()
    {
        ScheduleGrid.RenderWeek(ViewModel.WeekStartMonday, ViewModel.VisibleWeekSchedules);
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
        dialog.RequestedTheme = _themeService.CurrentElementTheme;
        dialog.AttachHostWindow(WindowNative.GetWindowHandle(App.MainAppWindow));
        dialog.PrepareCreate(date, startTime, _coordinator.GetKnownTrackedAndRunningApps());
        await dialog.ShowAsync();

        if (dialog.Outcome == ScheduleDialogOutcome.Saved && dialog.CreatedBlocks.Count > 0)
        {
            _coordinator.AddSchedules(dialog.CreatedBlocks);
        }
    }

    private async void ScheduleGrid_BlockClicked(object? sender, ScheduleBlock block)
    {
        if (App.MainAppWindow is null) return;
        var dialog = _services.GetRequiredService<ScheduleEditorDialog>();
        dialog.XamlRoot = XamlRoot;
        dialog.RequestedTheme = _themeService.CurrentElementTheme;
        dialog.AttachHostWindow(WindowNative.GetWindowHandle(App.MainAppWindow));
        dialog.PrepareEdit(block, _coordinator.GetKnownTrackedAndRunningApps());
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
