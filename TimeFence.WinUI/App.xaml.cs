using TimeFence.Core.Services;
using TimeFence.WinUI.Dialogs;
using TimeFence.WinUI.Services;
using TimeFence.WinUI.ViewModels;
using TimeFence.WinUI.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace TimeFence.WinUI;

public partial class App : Application
{
    private const string SingleInstanceMutexName = "Local\\TimeFence_SingleInstance";
    private const string BringToFrontEventName = "Local\\TimeFence_BringToFront";

    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _bringToFrontEvent;
    private RegisteredWaitHandle? _bringToFrontWaitHandle;
    private ServiceProvider? _serviceProvider;

    private static int _dialogOpenFlag;

    public static MainWindow? MainAppWindow { get; private set; }

    public static bool TryEnterDialog() => Interlocked.CompareExchange(ref _dialogOpenFlag, 1, 0) == 0;

    public static void ExitDialog() => Interlocked.Exchange(ref _dialogOpenFlag, 0);

    public App()
    {
        AppDiagnosticLogService.InstallCrashHandlers();
        AppDiagnosticLogService.LogInfo("App", "TimeFence starting up");

        UnhandledException += (_, e) =>
        {
            AppDiagnosticLogService.LogCrash("WinUI.UnhandledException", e.Exception, e.Message);
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            AppDiagnosticLogService.LogCrashObject("AppDomain.UnhandledException", e.ExceptionObject, e.IsTerminating);
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppDiagnosticLogService.LogCrash("TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        };

        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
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
                AppDiagnosticLogService.LogInfo("App", "Secondary instance detected; signaling existing instance to restore.");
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
                catch (Exception ex)
                {
                    AppDiagnosticLogService.LogWarning("App", "Failed to signal existing instance.", ex);
                }

                Exit();
                return;
            }

            var startInTray = cmdArgs
                .Any(a => string.Equals(a, "--start-in-tray", StringComparison.OrdinalIgnoreCase));

            AppDiagnosticLogService.BeginSession(startInTray);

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
            if (coordinator.Settings.StartWithWindows)
            {
                _serviceProvider.GetRequiredService<StartupRegistryService>().SetEnabled(true);
            }
            localization.SetLanguage(coordinator.Settings.Language);
            themeService.Initialize(coordinator.Settings.DarkModeEnabled);

            MainAppWindow = _serviceProvider.GetRequiredService<MainWindow>();
            StartBringToFrontListener(MainAppWindow);

            if (!startInTray)
            {
                MainAppWindow.Activate();
            }

            await MainAppWindow.StartUpAsync(startInTray);
            AppDiagnosticLogService.LogInfo("App", $"Startup complete (startInTray={startInTray}, pid={Environment.ProcessId})");
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogCrash("App.OnLaunched", ex, "Fatal error during application launch");
            throw;
        }
    }

    private void StartBringToFrontListener(MainWindow window)
    {
        if (_bringToFrontEvent is null) return;

        _bringToFrontWaitHandle = ThreadPool.RegisterWaitForSingleObject(
            _bringToFrontEvent,
            static (state, _) =>
            {
                if (state is MainWindow win)
                {
                    try
                    {
                        win.DispatcherQueue.TryEnqueue(async () =>
                        {
                            try
                            {
                                await win.RestoreFromTrayAsync();
                            }
                            catch (Exception ex)
                            {
                                AppDiagnosticLogService.LogError("App.BringToFront", "Failed restoring window from tray.", ex);
                            }
                        });
                    }
                    catch
                    {
                        // Dispatcher already shut down
                    }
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
        services.AddSingleton<BugReportService>();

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
        services.AddSingleton<FaqViewModel>();
        services.AddSingleton<AboutViewModel>();
        services.AddTransient<ScheduleEditorViewModel>();
        services.AddTransient<ActiveLimitEditorViewModel>();

        // Views & Dialogs (workspace pages are singletons to avoid repeated visual-tree/binding churn; dialogs stay transient)
        services.AddSingleton<MainWindow>();
        services.AddSingleton<DashboardPage>();
        services.AddSingleton<StatisticsPage>();
        services.AddSingleton<SchedulerPage>();
        services.AddSingleton<ActivitiesPage>();
        services.AddSingleton<SettingsPage>();
        services.AddSingleton<FaqPage>();
        services.AddSingleton<AboutPage>();
        services.AddTransient<ScheduleEditorDialog>();
        services.AddTransient<ActiveLimitEditorDialog>();
        services.AddTransient<GroupEditorDialog>();
        services.AddTransient<BackupTransferDialog>();
        services.AddTransient<BugReportDialog>();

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
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogCrash("App.RunUninstallAuth", ex);
            Environment.Exit(2);
        }
    }
}
