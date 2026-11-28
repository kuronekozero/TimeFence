using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Dialogs;
using ActivityBlocker.WinUI.Services;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace ActivityBlocker.WinUI.Views;

public sealed partial class SettingsPage : Page
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly IServiceProvider _services;
    private readonly ThemeService _themeService;
    private readonly LocalizationService _localization;

    public SettingsViewModel ViewModel { get; }

    public SettingsPage(
        SettingsViewModel viewModel,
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

        var dialog = _services.GetRequiredService<BackupTransferDialog>();
        dialog.XamlRoot = XamlRoot;
        dialog.RequestedTheme = _themeService.CurrentTheme;
        dialog.PrepareForExport();
        await dialog.ShowAsync();
        if (!dialog.Confirmed) return;

        var picker = new FileSavePicker();
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainAppWindow));
        picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
        picker.FileTypeChoices.Add("TimeFence Backup", new List<string> { ".json" });
        picker.SuggestedFileName = $"TimeFence_Backup_{DateTime.Now:yyyyMMdd_HHmm}";

        var file = await picker.PickSaveFileAsync();
        if (file is not null)
        {
            var json = _coordinator.ExportConfigurationJson(dialog.Selection);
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
        if (file is null) return;

        var json = await FileIO.ReadTextAsync(file);
        if (!_coordinator.TryInspectBackupJson(json, out var inspection, out _) || inspection is null)
        {
            ViewModel.NotifyBackupImportResult(false);
            return;
        }

        var dialog = _services.GetRequiredService<BackupTransferDialog>();
        dialog.XamlRoot = XamlRoot;
        dialog.RequestedTheme = _themeService.CurrentTheme;
        dialog.PrepareForImport(inspection);
        await dialog.ShowAsync();
        if (!dialog.Confirmed) return;

        var ok = _coordinator.TryImportConfigurationJson(json, dialog.Selection, dialog.ImportMode, out _);
        ViewModel.NotifyBackupImportResult(ok);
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
