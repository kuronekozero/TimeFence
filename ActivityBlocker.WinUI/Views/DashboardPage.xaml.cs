using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Dialogs;
using ActivityBlocker.WinUI.Services;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace ActivityBlocker.WinUI.Views;

public sealed partial class DashboardPage : Page
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly IServiceProvider _services;
    private readonly ThemeService _themeService;
    private readonly LocalizationService _localization;

    public DashboardViewModel ViewModel { get; }

    public DashboardPage(
        DashboardViewModel viewModel,
        MonitoringCoordinatorService coordinator,
        IServiceProvider services,
        ThemeService themeService,
        LocalizationService localization)
    {
        ViewModel = viewModel;
        _coordinator = coordinator;
        _services = services;
        _themeService = themeService;
        _localization = localization;
        InitializeComponent();
    }

    private async void BrowseExeButton_Click(object sender, RoutedEventArgs e)
    {
        if (App.MainAppWindow is null) return;
        var hwnd = WindowNative.GetWindowHandle(App.MainAppWindow);
        var picker = new FileOpenPicker();
        InitializeWithWindow.Initialize(picker, hwnd);
        picker.FileTypeFilter.Add(".exe");
        picker.FileTypeFilter.Add("*");

        var file = await picker.PickSingleFileAsync();
        if (file is not null)
        {
            ViewModel.SelectBrowsedExecutable(file.Path);
        }
    }

    private async void KeywordRulesButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string timerId) return;
        if (!_coordinator.State.Timers.TryGetValue(timerId, out var timer)) return;

        _coordinator.State.KeywordRulesByTimer.TryGetValue(timerId, out var kwCfg);
        _coordinator.State.BackgroundConfigsByTimer.TryGetValue(timerId, out var bgCfg);

        var dialog = _services.GetRequiredService<KeywordRulesDialog>();
        dialog.XamlRoot = XamlRoot;
        dialog.RequestedTheme = _themeService.CurrentTheme;
        dialog.Prepare(timer.AppName, kwCfg, bgCfg);
        await dialog.ShowAsync();

        if (dialog.Saved)
        {
            var (newKw, newBg) = dialog.ViewModel.BuildResult();
            _coordinator.SaveKeywordAndBackgroundRules(timerId, newKw, newBg);
        }
    }

    private async void RemoveTimerButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string timerId) return;

        if (_coordinator.Settings.PasswordEnabled && !string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            var unlock = new UnlockPromptDialog(_localization)
            {
                XamlRoot = XamlRoot,
                RequestedTheme = _themeService.CurrentTheme
            };
            unlock.Configure(
                _localization.GetClean("password_required_title", "Password Required"),
                _localization.GetClean("password_remove_limit_prompt", "Enter your password to remove this application limit."),
                _coordinator.Settings.HashedPassword);
            await unlock.ShowAsync();
            if (!unlock.IsAuthenticated)
            {
                return;
            }
        }

        _coordinator.RemoveTimer(timerId);
    }
}
