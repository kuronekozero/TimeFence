using ActivityBlocker.WinUI.Services;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ActivityBlocker.WinUI.Views;

public sealed partial class StatisticsPage : Page
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly DashboardViewModel _dashboardVm;

    public StatisticsViewModel ViewModel { get; }

    public StatisticsPage(
        StatisticsViewModel viewModel,
        MonitoringCoordinatorService coordinator,
        DashboardViewModel dashboardVm)
    {
        ViewModel = viewModel;
        _coordinator = coordinator;
        _dashboardVm = dashboardVm;
        InitializeComponent();
        ViewModel.Refresh();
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
        if (sender is not Button btn || btn.Tag is not string appName || string.IsNullOrWhiteSpace(appName))
        {
            return;
        }

        _dashboardVm.SelectBrowsedExecutable(appName);
        if (App.MainAppWindow is not null)
        {
            await App.MainAppWindow.NavigateToAsync(AppPageKey.Dashboard);
        }
    }

    private void QuickLimitSite_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is StatWebsiteItemViewModel siteVm)
        {
            _coordinator.QuickAddSiteKeywordLimit(siteVm.Browser, siteVm.Site);
            ViewModel.NotifySiteLimited(siteVm.Browser, siteVm.Site);
        }
    }
}
