using ActivityBlocker.WinUI.Dialogs;
using ActivityBlocker.WinUI.Services;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ActivityBlocker.WinUI.Views;

public sealed partial class SettingsPage : Page
{
    private readonly MonitoringCoordinatorService _coordinator;

    public SettingsViewModel ViewModel { get; }

    public SettingsPage(
        SettingsViewModel viewModel,
        MonitoringCoordinatorService coordinator)
    {
        ViewModel = viewModel;
        _coordinator = coordinator;
        InitializeComponent();
    }

    private void RemoveWarningChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is int minutes)
        {
            ViewModel.RemoveWarningTime(minutes);
        }
    }

    private async void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        // If user is turning off password protection while it is currently active, verify current password first
        if (_coordinator.Settings.PasswordEnabled &&
            !ViewModel.PasswordEnabled &&
            !string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            var unlock = new UnlockPromptDialog { XamlRoot = XamlRoot };
            unlock.Configure(
                "Password Required",
                "Enter your current password to disable protection.",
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
