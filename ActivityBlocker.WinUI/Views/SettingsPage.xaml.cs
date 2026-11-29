using System.Diagnostics;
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

    private void NumericTextBox_BeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args)
    {
        args.Cancel = args.NewText.Any(c => !char.IsDigit(c));
    }

    private void NumericTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        ViewModel.CommitNumericInputs();
    }

    private async void ExportConfigButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (App.MainAppWindow is null || XamlRoot is null || !App.TryEnterDialog()) return;

            bool confirmed;
            BackupSelection selection;
            try
            {
                var dialog = _services.GetRequiredService<BackupTransferDialog>();
                dialog.XamlRoot = XamlRoot;
                dialog.RequestedTheme = _themeService.CurrentTheme;
                dialog.PrepareForExport();
                await dialog.ShowAsync();
                confirmed = dialog.Confirmed;
                selection = dialog.Selection;
            }
            finally
            {
                App.ExitDialog();
            }

            if (!confirmed) return;

            var picker = new FileSavePicker();
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainAppWindow));
            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            picker.FileTypeChoices.Add("TimeFence Backup", new List<string> { ".json" });
            picker.SuggestedFileName = $"TimeFence_Backup_{DateTime.Now:yyyyMMdd_HHmm}";

            var file = await picker.PickSaveFileAsync();
            if (file is not null)
            {
                var json = _coordinator.ExportConfigurationJson(selection);
                await FileIO.WriteTextAsync(file, json);
                ViewModel.NotifyBackupExported();
            }
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Settings.Export", "Failed exporting backup configuration", ex);
        }
    }

    private async Task<bool> ConfirmPasswordIfEnabledAsync(string promptMessage)
    {
        if (!_coordinator.Settings.PasswordEnabled || string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            return true;
        }

        if (XamlRoot is null || !App.TryEnterDialog())
        {
            return false;
        }

        try
        {
            var unlock = new UnlockPromptDialog(_localization)
            {
                XamlRoot = XamlRoot,
                RequestedTheme = _themeService.CurrentTheme
            };
            unlock.Configure(
                _localization.GetClean("password_required_title", "Password Required"),
                promptMessage,
                _coordinator.Settings.HashedPassword);
            await unlock.ShowAsync();
            return unlock.IsAuthenticated;
        }
        finally
        {
            App.ExitDialog();
        }
    }

    private async void ImportConfigButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (App.MainAppWindow is null) return;
            if (!await ConfirmPasswordIfEnabledAsync(
                    _localization.GetClean("password_import_prompt", "Enter your current password to import configuration settings.")))
            {
                return;
            }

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

            if (XamlRoot is null || !App.TryEnterDialog()) return;

            bool confirmed;
            BackupSelection selection;
            BackupImportMode importMode;
            try
            {
                var dialog = _services.GetRequiredService<BackupTransferDialog>();
                dialog.XamlRoot = XamlRoot;
                dialog.RequestedTheme = _themeService.CurrentTheme;
                dialog.PrepareForImport(inspection);
                await dialog.ShowAsync();
                confirmed = dialog.Confirmed;
                selection = dialog.Selection;
                importMode = dialog.ImportMode;
            }
            finally
            {
                App.ExitDialog();
            }

            if (!confirmed) return;

            var ok = _coordinator.TryImportConfigurationJson(json, selection, importMode, out _);
            ViewModel.NotifyBackupImportResult(ok);
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Settings.Import", "Failed importing backup configuration", ex);
            ViewModel.NotifyBackupImportResult(false);
        }
    }

    private async void ReportBugButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (XamlRoot is null || !App.TryEnterDialog()) return;

            try
            {
                var dialog = _services.GetRequiredService<BugReportDialog>();
                dialog.XamlRoot = XamlRoot;
                dialog.RequestedTheme = _themeService.CurrentTheme;
                dialog.Prepare();
                await dialog.ShowAsync();
            }
            finally
            {
                App.ExitDialog();
            }
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Settings.ReportBug", "Failed opening bug report dialog", ex);
        }
    }

    private void OpenLogsFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var logDir = AppDiagnosticLogService.EnsureLogDirectoryExists();
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = logDir,
                    UseShellExecute = true
                });
            }
            catch
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"\"{logDir}\"",
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Settings.OpenLogs", "Failed opening diagnostic logs folder", ex);
            ViewModel.NotifyOpenLogsFolderFailed();
        }
    }

    private async void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.RequiresPasswordConfirmationToSave())
            {
                var promptKey = ViewModel.PasswordEnabled
                    ? "password_protection_setting_prompt"
                    : "disable_password_prompt";
                var fallback = ViewModel.PasswordEnabled
                    ? "Enter your current password to modify security or protection settings."
                    : "Enter your current password to disable protection.";
                if (!await ConfirmPasswordIfEnabledAsync(_localization.GetClean(promptKey, fallback)))
                {
                    if (!ViewModel.PasswordEnabled)
                    {
                        ViewModel.PasswordEnabled = true;
                    }
                    return;
                }
            }

            ViewModel.TrySaveSettings();
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Settings.Save", "Failed saving settings", ex);
        }
    }
}
