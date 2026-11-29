using System.Diagnostics;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace ActivityBlocker.WinUI.Views;

public sealed partial class AboutPage : Page
{
    public AboutViewModel ViewModel { get; }

    public AboutPage(AboutViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    private async void CopyEmailButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var package = new DataPackage();
            package.SetText(ViewModel.ContactEmail);
            Clipboard.SetContent(package);

            CopyEmailButton.Content = ViewModel.CopiedEmailButtonText;
            await Task.Delay(1800);
            CopyEmailButton.Content = ViewModel.CopyEmailButtonText;
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("About.CopyEmail", "Failed copying support email to clipboard", ex);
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
            AppDiagnosticLogService.LogError("About.OpenLogs", "Failed opening diagnostic logs folder", ex);
        }
    }
}
