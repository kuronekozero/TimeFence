using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Dialogs;
using ActivityBlocker.WinUI.Services;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinRT.Interop;

namespace ActivityBlocker.WinUI.Views;

public sealed partial class StatisticsPage : Page
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly IServiceProvider _services;
    private readonly ThemeService _themeService;

    public StatisticsViewModel ViewModel { get; }

    public StatisticsPage(
        StatisticsViewModel viewModel,
        MonitoringCoordinatorService coordinator,
        IServiceProvider services,
        ThemeService themeService)
    {
        ViewModel = viewModel;
        _coordinator = coordinator;
        _services = services;
        _themeService = themeService;
        InitializeComponent();

        Loaded += (_, _) =>
        {
            if (!ViewModel.IsViewActive)
            {
                ViewModel.EnsureActiveRefresh();
            }
            Bindings.Update();
        };
        Unloaded += (_, _) => ViewModel.SetViewActive(false);
    }

    private void TimelineBar_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string dateKey && !string.IsNullOrWhiteSpace(dateKey))
        {
            ViewModel.InspectDayBucket(dateKey);
        }
    }

    private async void QuickLimitApp_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not Button btn || btn.Tag is not string appName || string.IsNullOrWhiteSpace(appName))
            {
                return;
            }

            await OpenLimitDialogAsync(preselectedApp: appName, preselectedSite: null);
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Statistics.QuickLimitApp", "Failed opening quick app limit dialog", ex);
        }
    }

    private async void QuickLimitSite_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not Button btn || btn.Tag is not StatWebsiteItemViewModel siteVm)
            {
                return;
            }

            await OpenLimitDialogAsync(preselectedApp: siteVm.Browser, preselectedSite: siteVm.Site);
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Statistics.QuickLimitSite", "Failed opening quick site limit dialog", ex);
        }
    }

    private async Task OpenLimitDialogAsync(string? preselectedApp, string? preselectedSite)
    {
        if (XamlRoot is null || !App.TryEnterDialog())
        {
            return;
        }

        try
        {
            var dialog = _services.GetRequiredService<ActiveLimitEditorDialog>();
            dialog.XamlRoot = XamlRoot;
            dialog.RequestedTheme = _themeService.CurrentTheme;
            if (App.MainAppWindow is not null)
            {
                dialog.AttachHostWindow(WindowNative.GetWindowHandle(App.MainAppWindow));
            }

            dialog.PrepareCreate(
                apps: _coordinator.GetKnownTrackedAndRunningApps(),
                groups: _coordinator.GetGroupsSnapshot(),
                preselectedApp: preselectedApp,
                preselectedGroupId: null,
                preselectedSite: preselectedSite,
                includePreviousUsageDefault: _coordinator.Settings.IncludePreviousUsage,
                lockTarget: true);

            await dialog.ShowAsync();
            if (dialog.Saved && dialog.ResultRequest is not null)
            {
                _coordinator.SaveActiveLimit(dialog.ResultRequest);
                ViewModel.NotifyLimitSaved(dialog.ResultRequest.AppName, preselectedSite);
            }
        }
        finally
        {
            App.ExitDialog();
        }
    }
}
