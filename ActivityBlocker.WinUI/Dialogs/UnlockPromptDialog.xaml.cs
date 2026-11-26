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
        ApplyLocalization();
    }

    private void ApplyLocalization()
    {
        if (_localization is null) return;
        PasswordEyebrowText.Text = _localization.GetClean("unlock_password_eyebrow", "PASSWORD");
        PasswordInput.PlaceholderText = _localization.GetClean("password_dialog_placeholder", "Enter your password");
        CancelButton.Content = _localization.GetClean("keyword_dialog_cancel_button", "Cancel");
        ContinueButton.Content = _localization.GetClean("unlock_continue_button", "Continue");
        FooterNoteText.Text = _localization.GetClean("unlock_footer_note", "Used for app unlock and password verification.");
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
            ErrorMessageText.Text = _localization?.GetClean(
                "unlock_incorrect_password",
                "Incorrect password. Please try again.") ?? "Incorrect password. Please try again.";
            ErrorMessageText.Visibility = Visibility.Visible;
            PasswordInput.SelectAll();
        }
    }
}
