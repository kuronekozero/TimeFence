using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityBlocker.WinUI.ViewModels;

public enum AppPageKey
{
    Dashboard,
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

    [ObservableProperty] private string _windowTitleText = "ActivityBlocker";
    [ObservableProperty] private string _workspaceEyebrowLabel = "WORKSPACE";
    [ObservableProperty] private string _navDashboardLabel = "Dashboard";
    [ObservableProperty] private string _navSchedulerLabel = "Scheduler";
    [ObservableProperty] private string _navActivitiesLabel = "Activities";
    [ObservableProperty] private string _navSettingsLabel = "Settings";
    [ObservableProperty] private string _navAboutLabel = "About";
    [ObservableProperty] private string _protectionEyebrowLabel = "PROTECTION";
    [ObservableProperty] private string _footerPlatformLabel = "Windows desktop";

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
        WindowTitleText = _localization.GetClean("window_title", "ActivityBlocker");
        WorkspaceEyebrowLabel = _localization.GetClean("nav_workspace_header", "WORKSPACE");
        NavDashboardLabel = _localization.GetClean("nav_dashboard", "Dashboard");
        NavSchedulerLabel = _localization.GetClean("nav_scheduler", "Scheduler");
        NavActivitiesLabel = _localization.GetClean("nav_activities", "Activities");
        NavSettingsLabel = _localization.GetClean("nav_settings", "Settings");
        NavAboutLabel = _localization.GetClean("nav_about", "About");
        ProtectionEyebrowLabel = _localization.GetClean("status_header", "PROTECTION");
        FooterPlatformLabel = _localization.GetClean("footer_platform_label", "Windows desktop");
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
