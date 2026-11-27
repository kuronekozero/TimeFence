using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityBlocker.WinUI.ViewModels;

public enum AppPageKey
{
    Dashboard,
    Statistics,
    Scheduler,
    Activities,
    Settings,
    About
}

public sealed partial class MainShellViewModel : ObservableObject
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly LocalizationService _localization;

    [ObservableProperty]
    private AppPageKey _currentPage = AppPageKey.Dashboard;

    [ObservableProperty]
    private string _protectionStatusText = "Monitoring active";

    [ObservableProperty]
    private bool _isProtectionHealthy = true;

    public string BrandNameLabel => "TimeFence";
    public string BrandSubtitleLabel => "APP & WEBSITE CONTROL";

    [ObservableProperty] private string _windowTitleText = "TimeFence";
    [ObservableProperty] private string _workspaceEyebrowLabel = "WORKSPACE";
    [ObservableProperty] private string _desktopFooterLabel = "Windows desktop";
    [ObservableProperty] private string _navDashboardLabel = "Dashboard";
    [ObservableProperty] private string _navStatisticsLabel = "Statistics";
    [ObservableProperty] private string _navSchedulerLabel = "Scheduler";
    [ObservableProperty] private string _navActivitiesLabel = "Activities";
    [ObservableProperty] private string _navSettingsLabel = "Settings";
    [ObservableProperty] private string _navAboutLabel = "About";
    [ObservableProperty] private string _protectionEyebrowLabel = "PROTECTION";

    public MainShellViewModel(
        MonitoringCoordinatorService coordinator,
        LocalizationService localization)
    {
        _coordinator = coordinator;
        _localization = localization;

        _coordinator.StateUpdated += (_, _) => RefreshProtectionStatus();
        _localization.LanguageChanged += (_, _) =>
        {
            RefreshLocalizedLabels();
            RefreshProtectionStatus();
        };

        RefreshLocalizedLabels();
        RefreshProtectionStatus();
    }

    private void RefreshLocalizedLabels()
    {
        WindowTitleText = _localization.GetClean("window_title", "TimeFence");
        WorkspaceEyebrowLabel = _localization.GetClean("shell_workspace", "WORKSPACE");
        DesktopFooterLabel = _localization.GetClean("shell_desktop_label", "Windows desktop");
        NavDashboardLabel = _localization.GetClean("nav_dashboard", "Dashboard");
        NavStatisticsLabel = _localization.GetClean("nav_statistics", "Statistics");
        NavSchedulerLabel = _localization.GetClean("nav_scheduler", "Scheduler");
        NavActivitiesLabel = _localization.GetClean("nav_activities", "Activities");
        NavSettingsLabel = _localization.GetClean("nav_settings", "Settings");
        NavAboutLabel = _localization.GetClean("nav_about", "About");
        ProtectionEyebrowLabel = _localization.GetClean("status_header", "PROTECTION");
    }

    private void RefreshProtectionStatus()
    {
        if (_coordinator.IsAfkPaused)
        {
            ProtectionStatusText = _localization.GetClean("status_afk_paused", "AFK paused");
            IsProtectionHealthy = false;
        }
        else if (_coordinator.IsMonitoringActive)
        {
            ProtectionStatusText = _localization.GetClean("status_monitoring", "Monitoring active");
            IsProtectionHealthy = true;
        }
        else
        {
            ProtectionStatusText = _localization.GetClean("status_starting", "Starting monitor...");
            IsProtectionHealthy = true;
        }
    }
}
