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
        var cmdArgs = Environment.GetCommandLineArgs();
        if (cmdArgs.Any(a => string.Equals(a, "--uninstall-auth", StringComparison.OrdinalIgnoreCase)))
        {
            await RunUninstallAuthModeAsync();
            return;
        }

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
        var steamworks = _serviceProvider.GetRequiredService<SteamworksService>();
        steamworks.InitializeIfLaunchedFromSteam(cmdArgs);
        localization.SetLanguage(coordinator.Settings.Language);
        themeService.Initialize(coordinator.Settings.DarkModeEnabled);

        MainAppWindow = _serviceProvider.GetRequiredService<MainWindow>();
        StartBringToFrontListener(MainAppWindow);

        var startInTray = cmdArgs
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
        services.AddSingleton<RuleEngineService>();
        services.AddSingleton<DelayManagerService>();
        services.AddSingleton<NotificationTrackerService>();
        services.AddSingleton<CryptoSettingsService>();
        services.AddSingleton<LocalizationService>();
        services.AddSingleton<StateRepositoryService>();
        services.AddSingleton<ConfigBackupService>();
        services.AddSingleton<UsageStatisticsService>();

        // Windows Native & Background Services
        services.AddSingleton<ThemeService>();
        services.AddSingleton<SteamworksService>();
        services.AddSingleton<ProcessMonitorService>();
        services.AddSingleton<BrowserInspectorService>();
        services.AddSingleton<GlobalInputHookService>();
        services.AddSingleton<TrayIconService>();
        services.AddSingleton<StartupRegistryService>();
        services.AddSingleton<WatchdogClientService>();
        services.AddSingleton<MonitoringCoordinatorService>();

        // ViewModels
        services.AddSingleton<MainShellViewModel>();
        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<StatisticsViewModel>();
        services.AddSingleton<SchedulerViewModel>();
        services.AddSingleton<ActivitiesViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<AboutViewModel>();
        services.AddTransient<ScheduleEditorViewModel>();
        services.AddTransient<ActiveLimitEditorViewModel>();

        // Views & Dialogs
        services.AddSingleton<MainWindow>();
        services.AddTransient<DashboardPage>();
        services.AddTransient<StatisticsPage>();
        services.AddTransient<SchedulerPage>();
        services.AddTransient<ActivitiesPage>();
        services.AddTransient<SettingsPage>();
        services.AddTransient<AboutPage>();
        services.AddTransient<ScheduleEditorDialog>();
        services.AddTransient<ActiveLimitEditorDialog>();
        services.AddTransient<GroupEditorDialog>();
        services.AddTransient<BackupTransferDialog>();

        return services.BuildServiceProvider();
    }

    private static async Task RunUninstallAuthModeAsync()
    {
        try
        {
            var crypto = new CryptoSettingsService();
            var settings = crypto.LoadSettings();
            if (!settings.PasswordEnabled || string.IsNullOrWhiteSpace(settings.HashedPassword))
            {
                Environment.Exit(0);
                return;
            }

            var localization = new LocalizationService();
            localization.SetLanguage(settings.Language);

            var authWindow = new UninstallAuthWindow(settings, localization);
            authWindow.BringToForeground();

            var verified = await authWindow.WaitForOutcomeAsync();
            Environment.Exit(verified ? 0 : 2);
        }
        catch
        {
            Environment.Exit(2);
        }
    }
}
