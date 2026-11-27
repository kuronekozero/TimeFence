using ActivityBlocker.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace ActivityBlocker.WinUI.Dialogs;

public sealed partial class UnlockPromptDialog : ContentDialog
{
    private readonly LocalizationService? _localization;
    private string? _expectedHash;

    public bool IsAuthenticated { get; private set; }

    public UnlockPromptDialog(LocalizationService? localization = null)
    {
        _localization = localization;
        InitializeComponent();

        if (_localization is not null)
        {
            PasswordEyebrowText.Text = _localization.GetClean("unlock_password", "PASSWORD");
            PasswordInput.PlaceholderText = _localization.GetClean("unlock_placeholder", "Enter your password");
            CancelButton.Content = _localization.GetClean("unlock_cancel", "Cancel");
            ContinueButton.Content = _localization.GetClean("unlock_continue", "Continue");
        }
    }

    public void Configure(string title, string description, string? expectedHash)
    {
        TitleText.Text = title;
        PromptDescriptionText.Text = description;
        _expectedHash = expectedHash;
        PasswordInput.Password = string.Empty;
        ErrorMessageText.Visibility = Visibility.Collapsed;
        IsAuthenticated = false;
    }

    private void PasswordInput_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            VerifyAndProceed();
            e.Handled = true;
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        IsAuthenticated = false;
        Hide();
    }

    private void ContinueButton_Click(object sender, RoutedEventArgs e)
    {
        VerifyAndProceed();
    }

    private void VerifyAndProceed()
    {
        if (CryptoSettingsService.VerifyPassword(PasswordInput.Password, _expectedHash))
        {
            IsAuthenticated = true;
            Hide();
        }
        else
        {
            ErrorMessageText.Text = _localization?.GetClean("unlock_wrong", "Incorrect password. Please try again.")
                ?? "Incorrect password. Please try again.";
            ErrorMessageText.Visibility = Visibility.Visible;
            PasswordInput.SelectAll();
        }
    }
}
