using System.Runtime.InteropServices;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Dialogs;
using ActivityBlocker.WinUI.Services;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.UI;
using WinRT.Interop;

namespace ActivityBlocker.WinUI.Views;

public sealed partial class MainWindow : Window
{
    private const int SwRestore = 9;

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hWnd);

    private readonly IServiceProvider _services;
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly TrayIconService _trayIconService;
    private readonly GlobalInputHookService _inputHook;
    private readonly ThemeService _themeService;
    private readonly LocalizationService _localization;
    private readonly SteamworksService _steamworks;

    private bool _allowRealExit;
    private bool _isPromptingAuth;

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

        ConfigureWindowChrome();
        ApplyTheme(_themeService.IsDarkMode);
        _themeService.ThemeChanged += (_, _) => DispatcherQueue.TryEnqueue(() => ApplyTheme(_themeService.IsDarkMode));

        _trayIconService.Initialize(this);
        _trayIconService.SetReversePausedState(_coordinator.State.ReverseBlockingPaused);

        _trayIconService.ShowRequested += (_, _) => DispatcherQueue.TryEnqueue(async () => await RestoreFromTrayAsync());
        _trayIconService.SettingsRequested += (_, _) => DispatcherQueue.TryEnqueue(async () =>
        {
            if (await RestoreFromTrayAsync())
            {
                await NavigateToAsync(AppPageKey.Settings);
            }
        });
        _trayIconService.ToggleReversePauseRequested += (_, _) => DispatcherQueue.TryEnqueue(async () => await ToggleReversePauseFromTrayAsync());
        _trayIconService.ExitRequested += (_, _) => DispatcherQueue.TryEnqueue(async () => await RequestAuthenticatedExitAsync());
        _inputHook.RestoreShortcutPressed += (_, _) => DispatcherQueue.TryEnqueue(async () => await RestoreFromTrayAsync());

        _coordinator.StateUpdated += (_, _) =>
            _trayIconService.SetReversePausedState(_coordinator.State.ReverseBlockingPaused);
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
            AppWindow.Hide();
            return;
        }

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
            ProtectionStatusDot.Fill = new SolidColorBrush(
                isDark ? Color.FromArgb(255, 52, 211, 153) : Color.FromArgb(255, 22, 134, 92));
        }
        else
        {
            ProtectionStatusDot.Fill = new SolidColorBrush(
                isDark ? Color.FromArgb(255, 251, 191, 36) : Color.FromArgb(255, 183, 121, 31));
        }
    }

    private async void NavButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tagStr) return;
        if (!Enum.TryParse<AppPageKey>(tagStr, out var target)) return;

        await NavigateToAsync(target);
    }

    public async Task NavigateToAsync(AppPageKey target)
    {
        if (ViewModel.CurrentPage == AppPageKey.Settings && target != AppPageKey.Settings)
        {
            var settingsVm = _services.GetRequiredService<SettingsViewModel>();
            if (settingsVm.IsDirty)
            {
                var confirm = new UnsavedChangesDialog(_localization)
                {
                    XamlRoot = Content.XamlRoot,
                    RequestedTheme = _themeService.CurrentTheme
                };
                await confirm.ShowAsync();

                switch (confirm.Outcome)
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

        Page page = target switch
        {
            AppPageKey.Dashboard => _services.GetRequiredService<DashboardPage>(),
            AppPageKey.Statistics => _services.GetRequiredService<StatisticsPage>(),
            AppPageKey.Scheduler => _services.GetRequiredService<SchedulerPage>(),
            AppPageKey.Activities => _services.GetRequiredService<ActivitiesPage>(),
            AppPageKey.Settings => _services.GetRequiredService<SettingsPage>(),
            AppPageKey.About => _services.GetRequiredService<AboutPage>(),
            _ => _services.GetRequiredService<DashboardPage>()
        };

        ViewModel.CurrentPage = target;
        PageContentHost.Content = page;
        UpdateSidebarVisualState(target);
    }

    private void UpdateSidebarVisualState(AppPageKey active)
    {
        var isDark = _themeService.IsDarkMode;
        var activeFill = new SolidColorBrush(isDark ? Color.FromArgb(255, 23, 37, 84) : Color.FromArgb(255, 239, 246, 255));
        var transparent = new SolidColorBrush(Colors.Transparent);
        var brandBlue = new SolidColorBrush(isDark ? Color.FromArgb(255, 59, 130, 246) : Color.FromArgb(255, 37, 99, 235));
        var chipInactive = new SolidColorBrush(isDark ? Color.FromArgb(255, 38, 51, 73) : Color.FromArgb(255, 233, 238, 245));
        var white = new SolidColorBrush(Colors.White);
        var muted = new SolidColorBrush(isDark ? Color.FromArgb(255, 148, 163, 184) : Color.FromArgb(255, 102, 112, 133));
        var secondary = new SolidColorBrush(isDark ? Color.FromArgb(255, 226, 232, 240) : Color.FromArgb(255, 52, 64, 84));

        void Apply(AppPageKey key, Button btn, Border indicator, Border chip, TextBlock chipText, TextBlock label)
        {
            var isSelected = key == active;
            btn.Background = isSelected ? activeFill : transparent;
            indicator.Visibility = isSelected ? Visibility.Visible : Visibility.Collapsed;
            indicator.Background = brandBlue;
            chip.Background = isSelected ? brandBlue : chipInactive;
            chipText.Foreground = isSelected ? white : muted;
            label.Foreground = isSelected ? brandBlue : secondary;
            label.FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Medium;
        }

        Apply(AppPageKey.Dashboard, NavDashboardButton, IndicatorDashboard, ChipDashboard, ChipTextDashboard, LabelDashboard);
        Apply(AppPageKey.Statistics, NavStatisticsButton, IndicatorStatistics, ChipStatistics, ChipTextStatistics, LabelStatistics);
        Apply(AppPageKey.Scheduler, NavSchedulerButton, IndicatorScheduler, ChipScheduler, ChipTextScheduler, LabelScheduler);
        Apply(AppPageKey.Activities, NavActivitiesButton, IndicatorActivities, ChipActivities, ChipTextActivities, LabelActivities);
        Apply(AppPageKey.Settings, NavSettingsButton, IndicatorSettings, ChipSettings, ChipTextSettings, LabelSettings);
        Apply(AppPageKey.About, NavAboutButton, IndicatorAbout, ChipAbout, ChipTextAbout, LabelAbout);
    }

    public async Task<bool> RestoreFromTrayAsync()
    {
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
                AppWindow.Hide();
                return false;
            }

            ShellBodyGrid.Visibility = Visibility.Visible;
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
        return true;
    }

    private async Task<bool> PromptPasswordAsync(string promptMessage)
    {
        if (_isPromptingAuth || Content.XamlRoot is null) return false;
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
        finally
        {
            _isPromptingAuth = false;
        }
    }

    private void ShowTimeLimitWarningToast(TimeLimitWarningArgs args)
    {
        var cleanName = args.AppName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? args.AppName[..^4]
            : args.AppName;
        var unit = _localization.CurrentLanguage == "en"
            ? (args.MinutesRemaining == 1 ? "minute" : "minutes")
            : _localization.GetClean("settings_min_unit", "min");
        var headline = args.IsReverse
            ? _localization.FormatClean(
                "warning_toast_reverse",
                "Reverse mode activates in {count} {unit} (only {app} allowed).",
                ("app", cleanName),
                ("count", args.MinutesRemaining),
                ("unit", unit))
            : _localization.FormatClean(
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
            _localization.GetClean("warning_toast_dismiss", "Click anywhere to dismiss"));
        toast.ShowWithoutStealingFocus();
    }

    private async Task ToggleReversePauseFromTrayAsync()
    {
        var nextPaused = !_coordinator.State.ReverseBlockingPaused;
        if (nextPaused && _coordinator.Settings.PasswordEnabled && !string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            var wasHidden = !AppWindow.IsVisible || ShellBodyGrid.Visibility != Visibility.Visible;
            if (wasHidden)
            {
                ShellBodyGrid.Visibility = Visibility.Collapsed;
            }
            AppWindow.Show();
            Activate();
            await WaitForXamlRootAsync();
            var unlocked = await PromptPasswordAsync(_localization.GetClean("reverse_pause_password_prompt", "Enter your password to pause reverse blocking."));
            if (!unlocked)
            {
                if (wasHidden)
                {
                    AppWindow.Hide();
                }
                return;
            }
            ShellBodyGrid.Visibility = Visibility.Visible;
        }

        _coordinator.SetReverseBlockingPaused(nextPaused);
        _trayIconService.SetReversePausedState(nextPaused);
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
            AppWindow.Hide();
            return;
        }

        if (!_allowRealExit &&
            _coordinator.Settings.PasswordEnabled &&
            !string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            args.Cancel = true;
            DispatcherQueue.TryEnqueue(async () => await RequestAuthenticatedExitAsync());
            return;
        }

        _coordinator.PrepareCleanShutdown();
        _coordinator.Dispose();
        _trayIconService.Dispose();
        _steamworks.Shutdown();
    }

    private void ExitApplicationCleanly()
    {
        _allowRealExit = true;
        _coordinator.PrepareCleanShutdown();
        _coordinator.Dispose();
        _trayIconService.Dispose();
        _steamworks.Shutdown();
        Close();
        Application.Current.Exit();
    }
}
