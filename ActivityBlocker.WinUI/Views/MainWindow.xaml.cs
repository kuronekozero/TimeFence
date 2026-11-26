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
    private readonly LocalizationService _localization;
    private readonly ThemeService _themeService;

    private bool _allowRealExit;
    private bool _isPromptingAuth;

    public MainShellViewModel ViewModel { get; }

    public MainWindow(
        MainShellViewModel viewModel,
        IServiceProvider services,
        MonitoringCoordinatorService coordinator,
        TrayIconService trayIconService,
        GlobalInputHookService inputHook,
        LocalizationService localization,
        ThemeService themeService)
    {
        ViewModel = viewModel;
        _services = services;
        _coordinator = coordinator;
        _trayIconService = trayIconService;
        _inputHook = inputHook;
        _localization = localization;
        _themeService = themeService;

        InitializeComponent();

        ConfigureWindowChrome();
        ApplyTheme(_themeService.IsDarkMode);
        _themeService.ThemeChanged += (_, isDark) => DispatcherQueue.TryEnqueue(() => ApplyTheme(isDark));
        _localization.LanguageChanged += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            Title = _localization.GetClean("window_title", "ActivityBlocker");
        });

        _trayIconService.Initialize(this);

        _trayIconService.ShowRequested += (_, _) => DispatcherQueue.TryEnqueue(async () => await RestoreFromTrayAsync());
        _trayIconService.SettingsRequested += (_, _) => DispatcherQueue.TryEnqueue(async () =>
        {
            await RestoreFromTrayAsync();
            await NavigateToAsync(AppPageKey.Settings);
        });
        _trayIconService.ExitRequested += (_, _) => DispatcherQueue.TryEnqueue(ExitApplicationCleanly);
        _inputHook.RestoreShortcutPressed += (_, _) => DispatcherQueue.TryEnqueue(async () => await RestoreFromTrayAsync());

        _coordinator.WarningTriggered += (_, args) => ShowTimeLimitWarningToast(args);
        AppWindow.Closing += AppWindow_Closing;

        ViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainShellViewModel.IsProtectionHealthy))
            {
                ProtectionStatusDot.Fill = ViewModel.IsProtectionHealthy
                    ? (Brush)Application.Current.Resources["SuccessGreenBrush"]
                    : (Brush)Application.Current.Resources["WarningAmberBrush"];
            }
        };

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
            await WaitForXamlRootAsync();
            var unlocked = await PromptPasswordAsync(
                _localization.GetClean("unlock_prompt_launch", "Enter your password to access ActivityBlocker."));
            if (!unlocked)
            {
                ExitApplicationCleanly();
            }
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
        RootShellGrid.RequestedTheme = isDark ? ElementTheme.Dark : ElementTheme.Light;
        ApplyTitleBarColors(isDark);
        UpdateSidebarVisualState(ViewModel.CurrentPage);
    }

    private void ApplyTitleBarColors(bool isDark)
    {
        if (!AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        var tb = AppWindow.TitleBar;
        tb.ButtonBackgroundColor = Colors.Transparent;
        tb.ButtonInactiveBackgroundColor = Colors.Transparent;

        if (isDark)
        {
            tb.ButtonForegroundColor = Color.FromArgb(255, 241, 245, 249);
            tb.ButtonInactiveForegroundColor = Color.FromArgb(255, 148, 163, 184);
            tb.ButtonHoverForegroundColor = Colors.White;
            tb.ButtonHoverBackgroundColor = Color.FromArgb(255, 30, 41, 59);
            tb.ButtonPressedForegroundColor = Colors.White;
            tb.ButtonPressedBackgroundColor = Color.FromArgb(255, 51, 65, 85);
        }
        else
        {
            tb.ButtonForegroundColor = Color.FromArgb(255, 24, 34, 48);
            tb.ButtonInactiveForegroundColor = Color.FromArgb(255, 102, 112, 133);
            tb.ButtonHoverForegroundColor = Color.FromArgb(255, 24, 34, 48);
            tb.ButtonHoverBackgroundColor = Color.FromArgb(255, 226, 232, 240);
            tb.ButtonPressedForegroundColor = Color.FromArgb(255, 24, 34, 48);
            tb.ButtonPressedBackgroundColor = Color.FromArgb(255, 203, 213, 225);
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
                    RequestedTheme = _themeService.CurrentElementTheme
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
        var activeFill = (Brush)Application.Current.Resources["SidebarActiveFillBrush"];
        var transparent = new SolidColorBrush(Colors.Transparent);
        var brandBlue = (Brush)Application.Current.Resources["BrandPrimaryBrush"];
        var chipInactive = (Brush)Application.Current.Resources["IconChipBrush"];
        var white = new SolidColorBrush(Colors.White);
        var muted = (Brush)Application.Current.Resources["TextMutedBrush"];
        var secondary = (Brush)Application.Current.Resources["TextSecondaryBrush"];

        void Apply(AppPageKey key, Button btn, Border indicator, Border chip, TextBlock chipText, TextBlock label)
        {
            var isSelected = key == active;
            btn.Background = isSelected ? activeFill : transparent;
            indicator.Visibility = isSelected ? Visibility.Visible : Visibility.Collapsed;
            chip.Background = isSelected ? brandBlue : chipInactive;
            chipText.Foreground = isSelected ? white : muted;
            label.Foreground = isSelected ? brandBlue : secondary;
            label.FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Medium;
        }

        Apply(AppPageKey.Dashboard, NavDashboardButton, IndicatorDashboard, ChipDashboard, ChipTextDashboard, LabelDashboard);
        Apply(AppPageKey.Scheduler, NavSchedulerButton, IndicatorScheduler, ChipScheduler, ChipTextScheduler, LabelScheduler);
        Apply(AppPageKey.Activities, NavActivitiesButton, IndicatorActivities, ChipActivities, ChipTextActivities, LabelActivities);
        Apply(AppPageKey.Settings, NavSettingsButton, IndicatorSettings, ChipSettings, ChipTextSettings, LabelSettings);
        Apply(AppPageKey.About, NavAboutButton, IndicatorAbout, ChipAbout, ChipTextAbout, LabelAbout);
    }

    public async Task RestoreFromTrayAsync()
    {
        AppWindow.Show();
        var hwnd = WindowNative.GetWindowHandle(this);
        if (hwnd != nint.Zero)
        {
            _ = ShowWindow(hwnd, SwRestore);
            _ = SetForegroundWindow(hwnd);
        }
        Activate();
        ApplyTitleBarColors(_themeService.IsDarkMode);

        if (_coordinator.Settings.PasswordEnabled && !string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            await WaitForXamlRootAsync();
            var unlocked = await PromptPasswordAsync(
                _localization.GetClean("unlock_prompt_restore", "Enter your password to restore ActivityBlocker."));
            if (!unlocked)
            {
                AppWindow.Hide();
            }
        }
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
                RequestedTheme = _themeService.CurrentElementTheme
            };
            unlock.Configure(
                _localization.GetClean("unlock_title_default", "Unlock ActivityBlocker"),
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
        var toast = new TimeLimitWarningWindow(
            args.AppName,
            args.MinutesRemaining,
            _localization,
            _themeService.IsDarkMode);
        toast.ShowWithoutStealingFocus();
    }

    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_allowRealExit && _coordinator.Settings.RunInBackground)
        {
            args.Cancel = true;
            AppWindow.Hide();
            return;
        }

        _coordinator.PrepareCleanShutdown();
        _coordinator.Dispose();
        _trayIconService.Dispose();
    }

    private void ExitApplicationCleanly()
    {
        _allowRealExit = true;
        _coordinator.PrepareCleanShutdown();
        _coordinator.Dispose();
        _trayIconService.Dispose();
        Close();
        Application.Current.Exit();
    }
}
