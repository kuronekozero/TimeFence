using System.Runtime.InteropServices;
using TimeFence.Core.Services;
using TimeFence.WinUI.Controls;
using TimeFence.WinUI.Dialogs;
using TimeFence.WinUI.Services;
using TimeFence.WinUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.UI;
using WinRT.Interop;

namespace TimeFence.WinUI.Views;

public sealed partial class MainWindow : Window
{
    private const int SwRestore = 9;
    private const uint WmQueryEndSession = 0x0011;
    private const uint WmEndSession = 0x0016;
    private const nuint SessionSubclassId = 0x5446;

    private delegate nint SubclassProc(
        nint hWnd,
        uint uMsg,
        nuint wParam,
        nint lParam,
        nuint uIdSubclass,
        nuint dwRefData);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hWnd);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool SetWindowSubclass(
        nint hWnd,
        SubclassProc pfnSubclass,
        nuint uIdSubclass,
        nuint dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool RemoveWindowSubclass(
        nint hWnd,
        SubclassProc pfnSubclass,
        nuint uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(
        nint hWnd,
        uint uMsg,
        nuint wParam,
        nint lParam);

    private readonly IServiceProvider _services;
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly TrayIconService _trayIconService;
    private readonly GlobalInputHookService _inputHook;
    private readonly ThemeService _themeService;
    private readonly LocalizationService _localization;
    private readonly SteamworksService _steamworks;

    private SubclassProc? _windowSubclassDelegate;
    private nint _subclassedHwnd;
    private DispatcherQueueTimer? _steamCallbacksTimer;
    private bool _allowRealExit;
    private bool _isPromptingAuth;
    private bool _isWindowClosed;
    private bool _isShutdownExecuted;
    private bool _isWindowVisible = true;
    private bool _isNavigating;
    private readonly Dictionary<AppPageKey, Page> _attachedPages = new();

    private static readonly SolidColorBrush TransparentBrush = new(Colors.Transparent);
    private static readonly SolidColorBrush LightActiveFillBrush = new(Color.FromArgb(255, 239, 246, 255));
    private static readonly SolidColorBrush DarkActiveFillBrush = new(Color.FromArgb(255, 23, 37, 84));
    private static readonly SolidColorBrush LightBrandBlueBrush = new(Color.FromArgb(255, 37, 99, 235));
    private static readonly SolidColorBrush DarkBrandBlueBrush = new(Color.FromArgb(255, 59, 130, 246));
    private static readonly SolidColorBrush LightMutedBrush = new(Color.FromArgb(255, 102, 112, 133));
    private static readonly SolidColorBrush DarkMutedBrush = new(Color.FromArgb(255, 148, 163, 184));
    private static readonly SolidColorBrush LightSecondaryBrush = new(Color.FromArgb(255, 52, 64, 84));
    private static readonly SolidColorBrush DarkSecondaryBrush = new(Color.FromArgb(255, 226, 232, 240));
    private static readonly SolidColorBrush LightHealthyDotBrush = new(Color.FromArgb(255, 22, 134, 92));
    private static readonly SolidColorBrush DarkHealthyDotBrush = new(Color.FromArgb(255, 52, 211, 153));
    private static readonly SolidColorBrush LightWarnDotBrush = new(Color.FromArgb(255, 183, 121, 31));
    private static readonly SolidColorBrush DarkWarnDotBrush = new(Color.FromArgb(255, 251, 191, 36));

    public MainShellViewModel ViewModel { get; }

    public MainWindow(
        MainShellViewModel viewModel,
        IServiceProvider services,
        MonitoringCoordinatorService coordinator,
        TrayIconService trayIconService,
        GlobalInputHookService inputHook,
        ThemeService themeService,
        LocalizationService localization,
        SteamworksService steamworks)
    {
        ViewModel = viewModel;
        _services = services;
        _coordinator = coordinator;
        _trayIconService = trayIconService;
        _inputHook = inputHook;
        _themeService = themeService;
        _localization = localization;
        _steamworks = steamworks;

        InitializeComponent();
        FocusDismissHelper.Attach(ShellRootGrid, ShellFocusSink);

        Closed += (_, _) =>
        {
            _isWindowClosed = true;
            DetachWindowSessionSubclass();
            _steamCallbacksTimer?.Stop();
        };
        AttachWindowSessionSubclass();
        StartSteamCallbacksPumpIfNeeded();
        ConfigureWindowChrome();
        ApplyTheme(_themeService.IsDarkMode);
        _themeService.ThemeChanged += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            if (!_isWindowClosed)
            {
                ApplyTheme(_themeService.IsDarkMode);
            }
        });

        _trayIconService.Initialize(this);

        _trayIconService.ShowRequested += (_, _) => DispatcherQueue.TryEnqueue(async () =>
        {
            try
            {
                if (!_isWindowClosed) await RestoreFromTrayAsync();
            }
            catch (Exception ex)
            {
                AppDiagnosticLogService.LogError("MainWindow.TrayShow", "Failed restoring window from tray", ex);
            }
        });
        _trayIconService.SettingsRequested += (_, _) => DispatcherQueue.TryEnqueue(async () =>
        {
            try
            {
                if (!_isWindowClosed && await RestoreFromTrayAsync())
                {
                    await NavigateToAsync(AppPageKey.Settings);
                }
            }
            catch (Exception ex)
            {
                AppDiagnosticLogService.LogError("MainWindow.TraySettings", "Failed opening settings from tray", ex);
            }
        });
        _trayIconService.ExitRequested += (_, _) => DispatcherQueue.TryEnqueue(async () =>
        {
            try
            {
                if (!_isWindowClosed) await RequestAuthenticatedExitAsync();
            }
            catch (Exception ex)
            {
                AppDiagnosticLogService.LogError("MainWindow.TrayExit", "Failed processing tray exit request", ex);
            }
        });
        _inputHook.RestoreShortcutPressed += (_, _) => DispatcherQueue.TryEnqueue(async () =>
        {
            try
            {
                if (!_isWindowClosed) await RestoreFromTrayAsync();
            }
            catch (Exception ex)
            {
                AppDiagnosticLogService.LogError("MainWindow.Hotkey", "Failed handling restore shortcut", ex);
            }
        });

        _coordinator.WarningTriggered += (_, args) => ShowTimeLimitWarningToast(args);
        AppWindow.Closing += AppWindow_Closing;

        Title = ViewModel.WindowTitleText;
        ViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainShellViewModel.IsProtectionHealthy))
            {
                UpdateProtectionDotBrush();
            }
            else if (e.PropertyName == nameof(MainShellViewModel.WindowTitleText))
            {
                Title = ViewModel.WindowTitleText;
            }
        };

        if (_coordinator.Settings.PasswordEnabled && !string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            ShellBodyGrid.Visibility = Visibility.Collapsed;
        }

        _ = NavigateToAsync(AppPageKey.Dashboard);
    }

    public async Task StartUpAsync(bool startMinimizedInTray)
    {
        _coordinator.InitializeAndStart(DispatcherQueue);

        if (startMinimizedInTray)
        {
            SetWindowVisibilityState(false);
            AppWindow.Hide();
            AppDiagnosticLogService.RecordBreadcrumb("Window", "Started minimized in tray", persistMarker: true);
            return;
        }

        SetWindowVisibilityState(true);

        if (_coordinator.Settings.PasswordEnabled && !string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            ShellBodyGrid.Visibility = Visibility.Collapsed;
            await WaitForXamlRootAsync();
            var unlocked = await PromptPasswordAsync(_localization.GetClean("global_password_prompt", "Enter your password to access the application:"));
            if (!unlocked)
            {
                ExitApplicationCleanly();
                return;
            }
            ShellBodyGrid.Visibility = Visibility.Visible;
        }
    }

    private async Task WaitForXamlRootAsync()
    {
        if (Content is not FrameworkElement root)
        {
            return;
        }

        if (root.XamlRoot is not null)
        {
            return;
        }

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnLoaded(object? s, RoutedEventArgs e)
        {
            root.Loaded -= OnLoaded;
            tcs.TrySetResult();
        }

        root.Loaded += OnLoaded;
        if (root.IsLoaded && root.XamlRoot is not null)
        {
            root.Loaded -= OnLoaded;
            return;
        }

        await Task.WhenAny(tcs.Task, Task.Delay(1500));
    }

    private void ConfigureWindowChrome()
    {
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Resize(new SizeInt32(1380, 820));

        var iconPath = Path.Combine(AppContext.BaseDirectory, "logo", "logo_icon.ico");
        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }
    }

    private void ApplyTheme(bool isDark)
    {
        ShellRootGrid.RequestedTheme = isDark ? ElementTheme.Dark : ElementTheme.Light;
        ApplyTitleBarColors(isDark);
        UpdateSidebarVisualState(ViewModel.CurrentPage);
        UpdateProtectionDotBrush();
    }

    private void ApplyTitleBarColors(bool isDark)
    {
        if (!AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        var tb = AppWindow.TitleBar;
        if (isDark)
        {
            var fg = Color.FromArgb(255, 248, 250, 252);
            var inactiveFg = Color.FromArgb(255, 148, 163, 184);
            var hoverBg = Color.FromArgb(255, 51, 65, 85);
            var pressedBg = Color.FromArgb(255, 71, 85, 105);

            tb.ForegroundColor = fg;
            tb.BackgroundColor = Color.FromArgb(255, 17, 24, 39);
            tb.InactiveForegroundColor = inactiveFg;
            tb.InactiveBackgroundColor = Color.FromArgb(255, 17, 24, 39);

            tb.ButtonForegroundColor = fg;
            tb.ButtonBackgroundColor = Colors.Transparent;
            tb.ButtonInactiveForegroundColor = inactiveFg;
            tb.ButtonInactiveBackgroundColor = Colors.Transparent;
            tb.ButtonHoverForegroundColor = fg;
            tb.ButtonHoverBackgroundColor = hoverBg;
            tb.ButtonPressedForegroundColor = fg;
            tb.ButtonPressedBackgroundColor = pressedBg;
        }
        else
        {
            var fg = Color.FromArgb(255, 24, 34, 48);
            var inactiveFg = Color.FromArgb(255, 102, 112, 133);
            var hoverBg = Color.FromArgb(255, 226, 232, 240);
            var pressedBg = Color.FromArgb(255, 203, 213, 225);

            tb.ForegroundColor = fg;
            tb.BackgroundColor = Colors.White;
            tb.InactiveForegroundColor = inactiveFg;
            tb.InactiveBackgroundColor = Colors.White;

            tb.ButtonForegroundColor = fg;
            tb.ButtonBackgroundColor = Colors.Transparent;
            tb.ButtonInactiveForegroundColor = inactiveFg;
            tb.ButtonInactiveBackgroundColor = Colors.Transparent;
            tb.ButtonHoverForegroundColor = fg;
            tb.ButtonHoverBackgroundColor = hoverBg;
            tb.ButtonPressedForegroundColor = fg;
            tb.ButtonPressedBackgroundColor = pressedBg;
        }
    }

    private void UpdateProtectionDotBrush()
    {
        var isDark = _themeService.IsDarkMode;
        if (ViewModel.IsProtectionHealthy)
        {
            ProtectionStatusDot.Fill = isDark ? DarkHealthyDotBrush : LightHealthyDotBrush;
        }
        else
        {
            ProtectionStatusDot.Fill = isDark ? DarkWarnDotBrush : LightWarnDotBrush;
        }
    }

    private async void NavButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_isNavigating || _isWindowClosed) return;
            if (sender is not Button btn || btn.Tag is not string tagStr) return;
            if (!Enum.TryParse<AppPageKey>(tagStr, out var target)) return;

            await NavigateToAsync(target);
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("MainWindow.Nav", "Unhandled error during navigation", ex);
        }
    }

    public async Task NavigateToAsync(AppPageKey target)
    {
        if (_isWindowClosed || _isNavigating) return;
        if (ViewModel.CurrentPage == target && _attachedPages.ContainsKey(target))
        {
            UpdateActiveViewFlags(target, _isWindowVisible);
            return;
        }

        _isNavigating = true;
        try
        {
            if (ViewModel.CurrentPage == AppPageKey.Settings && target != AppPageKey.Settings)
            {
                var settingsVm = _services.GetRequiredService<SettingsViewModel>();
                if (settingsVm.IsDirty)
                {
                    if (Content?.XamlRoot is null || !App.TryEnterDialog())
                    {
                        return;
                    }

                    UnsavedChangesOutcome outcome;
                    try
                    {
                        var confirm = new UnsavedChangesDialog(_localization)
                        {
                            XamlRoot = Content.XamlRoot,
                            RequestedTheme = _themeService.CurrentTheme
                        };
                        await confirm.ShowAsync();
                        outcome = confirm.Outcome;
                    }
                    finally
                    {
                        App.ExitDialog();
                    }

                    switch (outcome)
                    {
                        case UnsavedChangesOutcome.KeepEditing:
                            return;
                        case UnsavedChangesOutcome.Discard:
                            settingsVm.DiscardChanges();
                            break;
                        case UnsavedChangesOutcome.SaveAndLeave:
                            if (settingsVm.RequiresPasswordConfirmationToSave())
                            {
                                var promptKey = settingsVm.PasswordEnabled
                                    ? "password_protection_setting_prompt"
                                    : "disable_password_prompt";
                                var fallbackPrompt = settingsVm.PasswordEnabled
                                    ? "Enter your current password to modify security or protection settings."
                                    : "Enter your current password to disable protection.";
                                var verified = await PromptPasswordAsync(_localization.GetClean(promptKey, fallbackPrompt));
                                if (!verified)
                                {
                                    return;
                                }
                            }
                            if (!settingsVm.TrySaveSettings())
                            {
                                return;
                            }
                            break;
                    }
                }
            }

            AppDiagnosticLogService.RecordBreadcrumb("Nav", $"-> {target}", persistMarker: true);

            // Attach target page once to the visual tree and toggle Visibility for instant zero-churn tab switching
            if (target == AppPageKey.Settings)
            {
                _services.GetRequiredService<SettingsViewModel>().RefreshOnEnter();
            }

            if (!_attachedPages.TryGetValue(target, out var page))
            {
                page = target switch
                {
                    AppPageKey.Dashboard => _services.GetRequiredService<DashboardPage>(),
                    AppPageKey.Statistics => _services.GetRequiredService<StatisticsPage>(),
                    AppPageKey.Scheduler => _services.GetRequiredService<SchedulerPage>(),
                    AppPageKey.Activities => _services.GetRequiredService<ActivitiesPage>(),
                    AppPageKey.Settings => _services.GetRequiredService<SettingsPage>(),
                    AppPageKey.Faq => _services.GetRequiredService<FaqPage>(),
                    AppPageKey.About => _services.GetRequiredService<AboutPage>(),
                    _ => _services.GetRequiredService<DashboardPage>()
                };
                _attachedPages[target] = page;
                PageContentHost.Children.Add(page);
            }

            foreach (var (key, cachedPage) in _attachedPages)
            {
                cachedPage.Visibility = key == target ? Visibility.Visible : Visibility.Collapsed;
            }

            ViewModel.CurrentPage = target;
            UpdateSidebarVisualState(target);
            UpdateActiveViewFlags(target, _isWindowVisible);
        }
        finally
        {
            _isNavigating = false;
        }
    }

    private void SetWindowVisibilityState(bool visible)
    {
        _isWindowVisible = visible;
        UpdateActiveViewFlags(ViewModel.CurrentPage, visible);
    }

    private void UpdateActiveViewFlags(AppPageKey activePage, bool windowVisible)
    {
        _services.GetRequiredService<DashboardViewModel>().SetViewActive(windowVisible && activePage == AppPageKey.Dashboard);
        _services.GetRequiredService<StatisticsViewModel>().SetViewActive(windowVisible && activePage == AppPageKey.Statistics);
        _services.GetRequiredService<SchedulerViewModel>().SetViewActive(windowVisible && activePage == AppPageKey.Scheduler);
        _services.GetRequiredService<ActivitiesViewModel>().SetViewActive(windowVisible && activePage == AppPageKey.Activities);
    }

    private void UpdateSidebarVisualState(AppPageKey active)
    {
        var isDark = _themeService.IsDarkMode;
        var activeFill = isDark ? DarkActiveFillBrush : LightActiveFillBrush;
        var brandBlue = isDark ? DarkBrandBlueBrush : LightBrandBlueBrush;
        var muted = isDark ? DarkMutedBrush : LightMutedBrush;
        var secondary = isDark ? DarkSecondaryBrush : LightSecondaryBrush;

        void Apply(AppPageKey key, Button btn, Border indicator, FontIcon icon, TextBlock label)
        {
            var isSelected = key == active;
            btn.Background = isSelected ? activeFill : TransparentBrush;
            indicator.Visibility = isSelected ? Visibility.Visible : Visibility.Collapsed;
            indicator.Background = brandBlue;
            icon.Foreground = isSelected ? brandBlue : muted;
            label.Foreground = isSelected ? brandBlue : secondary;
            label.FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Medium;
        }

        Apply(AppPageKey.Dashboard, NavDashboardButton, IndicatorDashboard, IconDashboard, LabelDashboard);
        Apply(AppPageKey.Statistics, NavStatisticsButton, IndicatorStatistics, IconStatistics, LabelStatistics);
        Apply(AppPageKey.Scheduler, NavSchedulerButton, IndicatorScheduler, IconScheduler, LabelScheduler);
        Apply(AppPageKey.Activities, NavActivitiesButton, IndicatorActivities, IconActivities, LabelActivities);
        Apply(AppPageKey.Settings, NavSettingsButton, IndicatorSettings, IconSettings, LabelSettings);
        Apply(AppPageKey.Faq, NavFaqButton, IndicatorFaq, IconFaq, LabelFaq);
        Apply(AppPageKey.About, NavAboutButton, IndicatorAbout, IconAbout, LabelAbout);
    }

    public async Task<bool> RestoreFromTrayAsync()
    {
        AppDiagnosticLogService.RecordBreadcrumb("Window", "RestoreFromTray", persistMarker: true);
        var requiresPassword = _coordinator.Settings.PasswordEnabled &&
                               !string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword);

        if (requiresPassword && (!AppWindow.IsVisible || ShellBodyGrid.Visibility != Visibility.Visible))
        {
            ShellBodyGrid.Visibility = Visibility.Collapsed;
            AppWindow.Show();
            var hiddenHwnd = WindowNative.GetWindowHandle(this);
            if (hiddenHwnd != nint.Zero)
            {
                _ = ShowWindow(hiddenHwnd, SwRestore);
                _ = SetForegroundWindow(hiddenHwnd);
            }
            Activate();

            await WaitForXamlRootAsync();
            var unlocked = await PromptPasswordAsync(_localization.GetClean("global_password_prompt", "Enter your password to restore TimeFence."));
            if (!unlocked)
            {
                SetWindowVisibilityState(false);
                AppWindow.Hide();
                return false;
            }

            ShellBodyGrid.Visibility = Visibility.Visible;
            SetWindowVisibilityState(true);
            return true;
        }

        ShellBodyGrid.Visibility = Visibility.Visible;
        AppWindow.Show();
        var hwnd = WindowNative.GetWindowHandle(this);
        if (hwnd != nint.Zero)
        {
            _ = ShowWindow(hwnd, SwRestore);
            _ = SetForegroundWindow(hwnd);
        }
        Activate();
        SetWindowVisibilityState(true);
        return true;
    }

    private async Task<bool> PromptPasswordAsync(string promptMessage)
    {
        if (_isPromptingAuth || _isWindowClosed || Content?.XamlRoot is null) return false;
        if (!App.TryEnterDialog()) return false;

        _isPromptingAuth = true;
        try
        {
            var unlock = new UnlockPromptDialog(_localization)
            {
                XamlRoot = Content.XamlRoot,
                RequestedTheme = _themeService.CurrentTheme
            };
            unlock.Configure(
                _localization.GetClean("unlock_title", "Unlock TimeFence"),
                promptMessage,
                _coordinator.Settings.HashedPassword);
            await unlock.ShowAsync();
            return unlock.IsAuthenticated;
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("MainWindow.PromptPassword", "Failed showing unlock prompt dialog", ex);
            return false;
        }
        finally
        {
            App.ExitDialog();
            _isPromptingAuth = false;
        }
    }

    private void ShowTimeLimitWarningToast(TimeLimitWarningArgs args)
    {
        if (_isWindowClosed) return;

        try
        {
            var cleanName = args.AppName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? args.AppName[..^4]
                : args.AppName;
            var unit = _localization.CurrentLanguage == "en"
                ? (args.MinutesRemaining == 1 ? "minute" : "minutes")
                : _localization.GetClean("settings_min_unit", "min");
            var headline = _localization.FormatClean(
                "warning_toast_will_block",
                "{app} will be blocked in {count} {unit}.",
                ("app", cleanName),
                ("count", args.MinutesRemaining),
                ("unit", unit));

            var toast = new TimeLimitWarningWindow(
                args.AppName,
                args.MinutesRemaining,
                _themeService.CurrentTheme,
                _localization.GetClean("warning_toast_title", "Time limit warning"),
                headline,
                _localization.GetClean("warning_toast_subtitle", "Save your session before the limit is reached."),
                _localization.GetClean("warning_toast_dismiss", "Click anywhere to dismiss"),
                _localization.GetClean("brand_name", "TimeFence"));
            toast.ShowWithoutStealingFocus();
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("MainWindow.Toast", "Failed displaying time limit warning toast", ex);
        }
    }

    private async Task RequestAuthenticatedExitAsync()
    {
        if (_coordinator.Settings.PasswordEnabled && !string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            var wasHidden = !AppWindow.IsVisible || ShellBodyGrid.Visibility != Visibility.Visible;
            if (wasHidden)
            {
                ShellBodyGrid.Visibility = Visibility.Collapsed;
            }
            AppWindow.Show();
            var hwnd = WindowNative.GetWindowHandle(this);
            if (hwnd != nint.Zero)
            {
                _ = ShowWindow(hwnd, SwRestore);
                _ = SetForegroundWindow(hwnd);
            }
            Activate();
            await WaitForXamlRootAsync();

            var unlocked = await PromptPasswordAsync(_localization.GetClean("password_exit_prompt", "Enter your password to exit TimeFence."));
            if (!unlocked)
            {
                if (wasHidden)
                {
                    AppWindow.Hide();
                }
                return;
            }
        }

        ExitApplicationCleanly();
    }

    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_allowRealExit && _coordinator.Settings.RunInBackground)
        {
            args.Cancel = true;
            SetWindowVisibilityState(false);
            AppWindow.Hide();
            AppDiagnosticLogService.RecordBreadcrumb("Window", "Minimized to tray on close", persistMarker: true);
            return;
        }

        if (!_allowRealExit &&
            _coordinator.Settings.PasswordEnabled &&
            !string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            args.Cancel = true;
            DispatcherQueue.TryEnqueue(async () =>
            {
                try
                {
                    if (!_isWindowClosed) await RequestAuthenticatedExitAsync();
                }
                catch (Exception ex)
                {
                    AppDiagnosticLogService.LogError("MainWindow.ClosingAuth", "Failed showing exit authentication dialog", ex);
                }
            });
            return;
        }

        _isWindowClosed = true;
        SetWindowVisibilityState(false);
        ShutdownServicesCleanly();
    }

    private void ExitApplicationCleanly()
    {
        _isWindowClosed = true;
        _allowRealExit = true;
        SetWindowVisibilityState(false);
        ShutdownServicesCleanly();
        Close();
        Application.Current.Exit();
    }

    private void ShutdownServicesCleanly()
    {
        if (_isShutdownExecuted)
        {
            return;
        }
        _isShutdownExecuted = true;

        _steamCallbacksTimer?.Stop();
        _coordinator.PrepareCleanShutdown();
        _coordinator.Dispose();
        _trayIconService.Dispose();
        _steamworks.Shutdown();
    }

    private void StartSteamCallbacksPumpIfNeeded()
    {
        if (!_steamworks.IsSteamInitialized)
        {
            return;
        }

        _steamCallbacksTimer = DispatcherQueue.CreateTimer();
        _steamCallbacksTimer.Interval = TimeSpan.FromSeconds(1);
        _steamCallbacksTimer.IsRepeating = true;
        _steamCallbacksTimer.Tick += (_, _) =>
        {
            if (!_isWindowClosed)
            {
                _steamworks.RunCallbacks();
            }
        };
        _steamCallbacksTimer.Start();
    }

    private void AttachWindowSessionSubclass()
    {
        try
        {
            var hwnd = WindowNative.GetWindowHandle(this);
            if (hwnd == nint.Zero)
            {
                return;
            }

            _windowSubclassDelegate = HandleWindowSubclassMessage;
            if (SetWindowSubclass(hwnd, _windowSubclassDelegate, SessionSubclassId, 0))
            {
                _subclassedHwnd = hwnd;
            }
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogWarning("MainWindow.Subclass", "Failed attaching Windows shutdown handler.", ex);
        }
    }

    private void DetachWindowSessionSubclass()
    {
        if (_subclassedHwnd != nint.Zero && _windowSubclassDelegate is not null)
        {
            try
            {
                _ = RemoveWindowSubclass(_subclassedHwnd, _windowSubclassDelegate, SessionSubclassId);
            }
            catch
            {
                // Ignore subclass cleanup errors during teardown
            }
            _subclassedHwnd = nint.Zero;
        }
    }

    private nint HandleWindowSubclassMessage(
        nint hWnd,
        uint uMsg,
        nuint wParam,
        nint lParam,
        nuint uIdSubclass,
        nuint dwRefData)
    {
        if (uMsg == WmQueryEndSession)
        {
            // Never block Windows shutdown, restart, or sign-out even when RunInBackground is enabled
            return new nint(1);
        }

        if (uMsg == WmEndSession && wParam != 0)
        {
            AppDiagnosticLogService.LogInfo("App", "Windows session ending (WM_ENDSESSION); shutting down cleanly.");
            _isWindowClosed = true;
            _allowRealExit = true;
            SetWindowVisibilityState(false);
            ShutdownServicesCleanly();
        }

        return DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }
}
