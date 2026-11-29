using System.Diagnostics;
using System.Reflection;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Controls;
using ActivityBlocker.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace ActivityBlocker.WinUI.Dialogs;

public sealed partial class BugReportDialog : ContentDialog
{
    private readonly BugReportService _bugReportService;
    private readonly LocalizationService _localization;
    private readonly SteamworksService _steamworks;

    private BugReportBundleResult? _cachedBundle;
    private string _cachedDescription = string.Empty;
    private bool _cachedIncludeLogs;

    public BugReportDialog(
        BugReportService bugReportService,
        LocalizationService localization,
        SteamworksService steamworks)
    {
        _bugReportService = bugReportService;
        _localization = localization;
        _steamworks = steamworks;
        InitializeComponent();
        FocusDismissHelper.Attach(this, DialogFocusSink);
    }

    public void Prepare()
    {
        _cachedBundle = null;
        DescriptionBox.Text = string.Empty;
        IncludeLogsCheck.IsChecked = true;
        StatusBannerBorder.Visibility = Visibility.Collapsed;
        ZipPathText.Visibility = Visibility.Collapsed;

        DialogTitleText.Text = _localization.GetClean("bug_report_title", "Report a bug");
        SubtitleText.Text = _localization.GetClean(
                "bug_report_subtitle",
                "Describe what went wrong and send it with your diagnostic logs to {email}.")
            .Replace("{email}", BugReportService.SupportEmail, StringComparison.Ordinal);

        DescriptionLabelText.Text = _localization.GetClean("bug_report_desc_label", "WHAT HAPPENED?");
        DescriptionBox.PlaceholderText = _localization.GetClean(
            "bug_report_desc_placeholder",
            "Tell me what you were doing, what happened, and any error or crash details you noticed...");

        var inventory = _bugReportService.InspectLogs();
        if (inventory.FileCount > 0)
        {
            var sizeText = BugReportService.FormatByteSize(inventory.TotalBytes);
            var template = _localization.GetClean(
                "bug_report_include_logs_count",
                "Include diagnostic logs & crash reports ({count} files, {size})");
            IncludeLogsCheck.Content = template
                .Replace("{count}", inventory.FileCount.ToString(), StringComparison.Ordinal)
                .Replace("{size}", sizeText, StringComparison.Ordinal);
        }
        else
        {
            IncludeLogsCheck.Content = _localization.GetClean(
                "bug_report_include_logs_empty",
                "Include diagnostic logs & crash reports (no log files yet — system info will still be packed)");
        }

        LogsPrivacyNoteText.Text = _localization.GetClean(
            "bug_report_privacy_note",
            "Packs app logs, crash details, and basic Windows system info into a .zip file. Your saved limits, passwords, and browsing history are not included.");

        SaveZipOnlyButton.Content = _localization.GetClean("bug_report_save_zip_btn", "Save .zip only");
        CloseButton.Content = _localization.GetClean("bug_report_close_btn", "Close");
        OpenGmailButton.Content = _localization.GetClean("bug_report_gmail_btn", "Open in Gmail");
        OpenMailAppButton.Content = _localization.GetClean("bug_report_mailapp_btn", "Open email app");
    }

    private void ReportInputs_Changed(object sender, RoutedEventArgs e)
    {
        var currentDesc = DescriptionBox.Text?.Trim() ?? string.Empty;
        var currentLogs = IncludeLogsCheck.IsChecked == true;
        if (_cachedBundle is not null &&
            (!string.Equals(_cachedDescription, currentDesc, StringComparison.Ordinal) ||
             _cachedIncludeLogs != currentLogs))
        {
            _cachedBundle = null;
        }
    }

    private void SaveZipOnlyButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryBuildBundleAndPrepareHelpers(out var bundle))
        {
            return;
        }

        var msg = _localization.GetClean(
                "bug_report_zip_ready_msg",
                "Created {file} and highlighted it in File Explorer. Summary copied to clipboard — just attach the .zip when emailing {email}.")
            .Replace("{file}", bundle.ZipFileName, StringComparison.Ordinal)
            .Replace("{email}", BugReportService.SupportEmail, StringComparison.Ordinal);

        ShowStatusBanner(msg, bundle.ZipFilePath, isError: false);
    }

    private void OpenMailAppButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryBuildBundleAndPrepareHelpers(out var bundle))
        {
            return;
        }

        var launched = TryLaunchShellUri(bundle.MailtoUri);
        if (launched)
        {
            var msg = _localization.GetClean(
                    "bug_report_email_opened_msg",
                    "Email draft opened! Attach the highlighted file ({file}) from File Explorer and hit send.")
                .Replace("{file}", bundle.ZipFileName, StringComparison.Ordinal);
            ShowStatusBanner(msg, bundle.ZipFilePath, isError: false);
        }
        else
        {
            var msg = _localization.GetClean(
                    "bug_report_mailapp_fallback_msg",
                    "No default desktop email app was detected, so {file} was highlighted in File Explorer and the text was copied to clipboard. Try 'Open in Gmail' or attach it in your webmail.")
                .Replace("{file}", bundle.ZipFileName, StringComparison.Ordinal);
            ShowStatusBanner(msg, bundle.ZipFilePath, isError: true);
        }
    }

    private void OpenGmailButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryBuildBundleAndPrepareHelpers(out var bundle))
        {
            return;
        }

        var launched = TryLaunchShellUri(bundle.GmailComposeUri);
        if (launched)
        {
            var msg = _localization.GetClean(
                    "bug_report_email_opened_msg",
                    "Email draft opened! Attach the highlighted file ({file}) from File Explorer and hit send.")
                .Replace("{file}", bundle.ZipFileName, StringComparison.Ordinal);
            ShowStatusBanner(msg, bundle.ZipFilePath, isError: false);
        }
        else
        {
            var msg = _localization.GetClean(
                    "bug_report_browser_error_msg",
                    "Could not open Gmail automatically. Attach {file} from File Explorer and email {email} (text copied to clipboard).")
                .Replace("{file}", bundle.ZipFileName, StringComparison.Ordinal)
                .Replace("{email}", BugReportService.SupportEmail, StringComparison.Ordinal);
            ShowStatusBanner(msg, bundle.ZipFilePath, isError: true);
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private bool TryBuildBundleAndPrepareHelpers(out BugReportBundleResult bundle)
    {
        try
        {
            var description = DescriptionBox.Text?.Trim() ?? string.Empty;
            var includeLogs = IncludeLogsCheck.IsChecked == true;

            if (_cachedBundle is not null &&
                string.Equals(_cachedDescription, description, StringComparison.Ordinal) &&
                _cachedIncludeLogs == includeLogs)
            {
                bundle = _cachedBundle;
            }
            else
            {
                var version = ResolveAppVersion();
                var edition = _steamworks.IsSteamEnvironmentDetected ? "Steam Software" : "Windows Standalone";
                var req = new BugReportRequest(
                    description,
                    includeLogs,
                    version,
                    edition,
                    _localization.CurrentLanguage);

                bundle = _bugReportService.CreateBugReportBundle(req);
                _cachedBundle = bundle;
                _cachedDescription = description;
                _cachedIncludeLogs = includeLogs;
            }

            TryCopyTextToClipboard(bundle.EmailBody);
            RevealFileInExplorer(bundle.ZipFilePath);
            return true;
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("BugReport.Dialog", "Failed building bug report bundle", ex);
            ShowStatusBanner(
                _localization.GetClean("bug_report_build_error", "Could not create the bug report package. Please check the logs folder manually."),
                zipPath: null,
                isError: true);
            bundle = null!;
            return false;
        }
    }

    private void ShowStatusBanner(string message, string? zipPath, bool isError)
    {
        var isDark = ActualTheme == ElementTheme.Dark;
        if (isError)
        {
            StatusBannerBorder.Background = new SolidColorBrush(isDark
                ? Windows.UI.Color.FromArgb(255, 69, 26, 3)      // #451A03 WarningBgColor
                : Windows.UI.Color.FromArgb(255, 255, 250, 235)); // #FFFAEB WarningBgColor
            StatusBannerText.Foreground = new SolidColorBrush(isDark
                ? Windows.UI.Color.FromArgb(255, 251, 191, 36)    // #FBBF24 WarningAmberColor
                : Windows.UI.Color.FromArgb(255, 183, 121, 31));  // #B7791F WarningAmberColor
        }
        else
        {
            StatusBannerBorder.Background = new SolidColorBrush(isDark
                ? Windows.UI.Color.FromArgb(255, 6, 78, 59)       // #064E3B SuccessBgColor
                : Windows.UI.Color.FromArgb(255, 236, 253, 243)); // #ECFDF3 SuccessBgColor
            StatusBannerText.Foreground = new SolidColorBrush(isDark
                ? Windows.UI.Color.FromArgb(255, 52, 211, 153)    // #34D399 SuccessGreenColor
                : Windows.UI.Color.FromArgb(255, 22, 134, 92));   // #16865C SuccessGreenColor
        }

        StatusBannerText.Text = message;
        if (!string.IsNullOrWhiteSpace(zipPath))
        {
            ZipPathText.Text = zipPath;
            ZipPathText.Visibility = Visibility.Visible;
        }
        else
        {
            ZipPathText.Visibility = Visibility.Collapsed;
        }

        StatusBannerBorder.Visibility = Visibility.Visible;
    }

    private static string ResolveAppVersion()
    {
        var asm = Assembly.GetExecutingAssembly();
        var infoVer = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(infoVer))
        {
            var plusIdx = infoVer.IndexOf('+');
            return plusIdx > 0 ? infoVer[..plusIdx] : infoVer;
        }

        var v = asm.GetName().Version;
        return v is not null ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}" : "1.0.0";
    }

    private static bool TryLaunchShellUri(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = uri,
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogWarning("BugReport.LaunchUri", $"Failed launching URI handler ({ex.Message})");
            return false;
        }
    }

    private static void RevealFileInExplorer(string filePath)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{filePath}\"",
                UseShellExecute = true
            });
        }
        catch
        {
            try
            {
                var folder = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrWhiteSpace(folder))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = folder,
                        UseShellExecute = true
                    });
                }
            }
            catch
            {
                // Ignore explorer launch errors
            }
        }
    }

    private static void TryCopyTextToClipboard(string text)
    {
        try
        {
            var package = new DataPackage();
            package.SetText(text);
            Clipboard.SetContent(package);
        }
        catch
        {
            // Ignore clipboard errors
        }
    }
}
