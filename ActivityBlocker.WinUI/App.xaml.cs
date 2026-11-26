using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Dialogs;
using ActivityBlocker.WinUI.Services;
using ActivityBlocker.WinUI.ViewModels;
using ActivityBlocker.WinUI.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace ActivityBlocker.WinUI;

public partial class App : Application
{
    private const string SingleInstanceMutexName = "Local\\ActivityBlocker_WinUI_SingleInstance";
    private const string BringToFrontEventName = "Local\\ActivityBlocker_WinUI_BringToFront";

    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _bringToFrontEvent;
    private ServiceProvider? _serviceProvider;

    public static MainWindow? MainAppWindow { get; private set; }

    public App()
    {
        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            // Signal the running instance (e.g. minimized in tray) to restore its window
            try
            {
                if (EventWaitHandle.TryOpenExisting(BringToFrontEventName, out var existingEvent))
                {
                    using (existingEvent)
                    {
                        existingEvent.Set();
                    }
                }
            }
            catch
            {
                // Ignore if cross-session signaling isn't available
            }

            Exit();
            return;
        }

        _bringToFrontEvent = new EventWaitHandle(
            initialState: false,
            EventResetMode.AutoReset,
            BringToFrontEventName);

        _serviceProvider = ConfigureServices();

        var localization = _serviceProvider.GetRequiredService<LocalizationService>();
        var coordinator = _serviceProvider.GetRequiredService<MonitoringCoordinatorService>();
        var themeService = _serviceProvider.GetRequiredService<ThemeService>();
        localization.SetLanguage(coordinator.Settings.Language);
        themeService.SetDarkMode(coordinator.Settings.DarkModeEnabled);

        MainAppWindow = _serviceProvider.GetRequiredService<MainWindow>();
        StartBringToFrontListener(MainAppWindow);

        var startInTray = Environment.GetCommandLineArgs()
            .Any(a => string.Equals(a, "--start-in-tray", StringComparison.OrdinalIgnoreCase));

        if (!startInTray)
        {
            MainAppWindow.Activate();
        }

        await MainAppWindow.StartUpAsync(startInTray);
    }

    private void StartBringToFrontListener(MainWindow window)
    {
        if (_bringToFrontEvent is null) return;

        ThreadPool.RegisterWaitForSingleObject(
            _bringToFrontEvent,
            static (state, _) =>
            {
                if (state is MainWindow win)
                {
                    win.DispatcherQueue.TryEnqueue(async () => await win.RestoreFromTrayAsync());
                }
            },
            window,
            Timeout.Infinite,
            executeOnlyOnce: false);
    }

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        // Core Domain Services
        services.AddSingleton<KeywordMatcherService>();
        services.AddSingleton<ScheduleEvaluatorService>();
        services.AddSingleton<DelayManagerService>();
        services.AddSingleton<NotificationTrackerService>();
        services.AddSingleton<CryptoSettingsService>();
        services.AddSingleton<LocalizationService>();
        services.AddSingleton<StateRepositoryService>();

        // Windows Native & Background Services
        services.AddSingleton<ThemeService>();
        services.AddSingleton<ProcessMonitorService>();
        services.AddSingleton<GlobalInputHookService>();
        services.AddSingleton<TrayIconService>();
        services.AddSingleton<StartupRegistryService>();
        services.AddSingleton<WatchdogClientService>();
        services.AddSingleton<MonitoringCoordinatorService>();

        // ViewModels
        services.AddSingleton<MainShellViewModel>();
        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<SchedulerViewModel>();
        services.AddSingleton<ActivitiesViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<AboutViewModel>();
        services.AddTransient<KeywordRulesViewModel>();
        services.AddTransient<ScheduleEditorViewModel>();

        // Views & Dialogs
        services.AddSingleton<MainWindow>();
        services.AddTransient<DashboardPage>();
        services.AddTransient<SchedulerPage>();
        services.AddTransient<ActivitiesPage>();
        services.AddTransient<SettingsPage>();
        services.AddTransient<AboutPage>();
        services.AddTransient<KeywordRulesDialog>();
        services.AddTransient<ScheduleEditorDialog>();

        return services.BuildServiceProvider();
    }
}
