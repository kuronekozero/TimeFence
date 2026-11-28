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
    private bool _isLoaded;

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
        Loaded += (_, _) =>
        {
            _isLoaded = true;
            RenderCurrentWeek();
        };
        Unloaded += (_, _) => _isLoaded = false;
    }

    private void RenderCurrentWeek()
    {
        if (!_isLoaded)
        {
            return;
        }

        var groupsSnapshot = _coordinator.GetGroupsSnapshot()
            .ToDictionary(g => g.Id, g => g, StringComparer.OrdinalIgnoreCase);

        ScheduleGrid.RenderWeek(
            ViewModel.WeekStartMonday,
            ViewModel.VisibleWeekSchedules,
            ViewModel.LocalizedDayHeaders,
            _themeService.IsDarkMode,
            ViewModel.LimitBadgeLabel,
            groupsSnapshot);
    }

    private async Task<bool> ConfirmPasswordIfEnabledAsync(string promptMessage)
    {
        if (!_coordinator.Settings.PasswordEnabled || string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            return true;
        }

        if (XamlRoot is null || !App.TryEnterDialog())
        {
            return false;
        }

        try
        {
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
        finally
        {
            App.ExitDialog();
        }
    }

    private async void ScheduleGrid_SlotClicked(object? sender, TimeSlotClickedArgs e)
    {
        try
        {
            await OpenCreateDialogAsync(e.Date, e.StartTime);
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Scheduler.SlotClick", "Failed opening schedule creation dialog", ex);
        }
    }

    private async void NewBlockButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var now = DateTime.Now;
            await OpenCreateDialogAsync(DateOnly.FromDateTime(now), new TimeOnly(now.Hour, 0));
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Scheduler.NewBlock", "Failed creating new schedule block", ex);
        }
    }

    private async Task OpenCreateDialogAsync(DateOnly date, TimeOnly startTime)
    {
        if (App.MainAppWindow is null || XamlRoot is null || !App.TryEnterDialog()) return;

        try
        {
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
        finally
        {
            App.ExitDialog();
        }
    }

    private async void ScheduleGrid_BlockClicked(object? sender, ScheduleBlock block)
    {
        try
        {
            if (App.MainAppWindow is null) return;
            if (!await ConfirmPasswordIfEnabledAsync(
                    _localization.GetClean("password_schedule_prompt", "Enter your password to modify or delete this schedule.")))
            {
                return;
            }

            if (XamlRoot is null || !App.TryEnterDialog()) return;

            ScheduleDialogOutcome outcome;
            ScheduleBlock? updatedBlock;
            try
            {
                var dialog = _services.GetRequiredService<ScheduleEditorDialog>();
                dialog.XamlRoot = XamlRoot;
                dialog.RequestedTheme = _themeService.CurrentTheme;
                dialog.AttachHostWindow(WindowNative.GetWindowHandle(App.MainAppWindow));
                dialog.PrepareEdit(block, _coordinator.GetKnownTrackedAndRunningApps(), _coordinator.GetGroupsSnapshot());
                await dialog.ShowAsync();

                outcome = dialog.Outcome;
                updatedBlock = dialog.UpdatedBlock;
            }
            finally
            {
                App.ExitDialog();
            }

            switch (outcome)
            {
                case ScheduleDialogOutcome.Saved when updatedBlock is not null:
                    _coordinator.UpdateSingleSchedule(updatedBlock);
                    break;
                case ScheduleDialogOutcome.DeletedSingle:
                    _coordinator.DeleteSchedule(block.Id, deleteEntireRecurringSeries: false);
                    break;
                case ScheduleDialogOutcome.DeletedSeries:
                    _coordinator.DeleteSchedule(block.Id, deleteEntireRecurringSeries: true);
                    break;
            }
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Scheduler.EditBlock", "Failed editing schedule block", ex);
        }
    }
}
