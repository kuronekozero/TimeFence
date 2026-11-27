using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Dialogs;
using ActivityBlocker.WinUI.Services;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace ActivityBlocker.WinUI.Views;

public sealed partial class SettingsPage : Page
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly ThemeService _themeService;
    private readonly LocalizationService _localization;

    public SettingsViewModel ViewModel { get; }

    public SettingsPage(
        SettingsViewModel viewModel,
        MonitoringCoordinatorService coordinator,
        ThemeService themeService,
        LocalizationService localization)
    {
        ViewModel = viewModel;
        _coordinator = coordinator;
        _themeService = themeService;
        _localization = localization;
        InitializeComponent();
    }

    private void RemoveWarningChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is int minutes)
        {
            ViewModel.RemoveWarningTime(minutes);
        }
    }

    private async void ExportConfigButton_Click(object sender, RoutedEventArgs e)
    {
        if (App.MainAppWindow is null) return;
        var picker = new FileSavePicker();
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainAppWindow));
        picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
        picker.FileTypeChoices.Add("TimeFence Backup", new List<string> { ".json" });
        picker.SuggestedFileName = $"TimeFence_Backup_{DateTime.Now:yyyyMMdd_HHmm}";

        var file = await picker.PickSaveFileAsync();
        if (file is not null)
        {
            var json = _coordinator.ExportConfigurationJson();
            await FileIO.WriteTextAsync(file, json);
            ViewModel.NotifyBackupExported();
        }
    }

    private async void ImportConfigButton_Click(object sender, RoutedEventArgs e)
    {
        if (App.MainAppWindow is null) return;
        var picker = new FileOpenPicker();
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainAppWindow));
        picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
        picker.FileTypeFilter.Add(".json");

        var file = await picker.PickSingleFileAsync();
        if (file is not null)
        {
            var json = await FileIO.ReadTextAsync(file);
            var ok = _coordinator.TryImportConfigurationJson(json, out _);
            ViewModel.NotifyBackupImportResult(ok);
        }
    }

    private async void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_coordinator.Settings.PasswordEnabled &&
            !ViewModel.PasswordEnabled &&
            !string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            var unlock = new UnlockPromptDialog(_localization)
            {
                XamlRoot = XamlRoot,
                RequestedTheme = _themeService.CurrentTheme
            };
            unlock.Configure(
                _localization.GetClean("password_required_title", "Password Required"),
                _localization.GetClean("disable_password_prompt", "Enter your current password to disable protection."),
                _coordinator.Settings.HashedPassword);
            await unlock.ShowAsync();
            if (!unlock.IsAuthenticated)
            {
                ViewModel.PasswordEnabled = true;
                return;
            }
        }

        ViewModel.TrySaveSettings();
    }
}
