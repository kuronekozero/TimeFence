using System.Runtime.InteropServices;
using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics;
using Windows.System;
using Windows.UI;
using WinRT.Interop;

namespace ActivityBlocker.WinUI.Dialogs;

public sealed partial class UninstallAuthWindow : Window
{
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hWnd);

    private readonly AppSettings _settings;
    private readonly LocalizationService _localization;
    private readonly TaskCompletionSource<bool> _outcomeTcs = new();
    private bool _outcomeCompleted;

    public UninstallAuthWindow(AppSettings settings, LocalizationService localization)
    {
        _settings = settings;
        _localization = localization;

        InitializeComponent();

        AuthRootBorder.RequestedTheme = settings.DarkModeEnabled ? ElementTheme.Dark : ElementTheme.Light;

        var localizedTitle = _localization.GetClean("uninstall_auth_title", "Uninstall TimeFence");
        Title = localizedTitle;
        TitleText.Text = localizedTitle;
        PromptDescriptionText.Text = _localization.GetClean(
            "uninstall_auth_prompt",
            "Enter your TimeFence password to allow uninstalling the application.");
        PasswordEyebrowText.Text = _localization.GetClean("unlock_password", "PASSWORD");
        PasswordInput.PlaceholderText = _localization.GetClean("unlock_placeholder", "Enter your password");
        CancelButton.Content = _localization.GetClean("uninstall_auth_cancel", "Cancel");
        ConfirmButton.Content = _localization.GetClean("uninstall_auth_confirm", "Verify & Uninstall");

        ConfigureCenteredDialogChrome(settings.DarkModeEnabled);

        Closed += (_, _) => CompleteOutcome(false);
        Activated += (_, _) =>
        {
            PasswordInput.Focus(FocusState.Programmatic);
        };
    }

    public Task<bool> WaitForOutcomeAsync() => _outcomeTcs.Task;

    public void BringToForeground()
    {
        Activate();
        var hwnd = WindowNative.GetWindowHandle(this);
        if (hwnd != nint.Zero)
        {
            _ = SetForegroundWindow(hwnd);
        }
    }

    private void ConfigureCenteredDialogChrome(bool isDark)
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        var dpi = GetDpiForWindow(hwnd);
        var scale = dpi > 0 ? dpi / 96.0 : 1.0;

        var width = (int)Math.Round(480 * scale);
        var height = (int)Math.Round(310 * scale);

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMinimizable = false;
            presenter.IsMaximizable = false;
            presenter.IsAlwaysOnTop = true;
        }

        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            var titleBar = AppWindow.TitleBar;
            titleBar.BackgroundColor = isDark
                ? Color.FromArgb(255, 17, 24, 39)
                : Color.FromArgb(255, 255, 255, 255);
            titleBar.ForegroundColor = isDark
                ? Color.FromArgb(255, 248, 250, 252)
                : Color.FromArgb(255, 16, 24, 40);
            titleBar.ButtonBackgroundColor = titleBar.BackgroundColor;
            titleBar.ButtonForegroundColor = titleBar.ForegroundColor;
            titleBar.InactiveBackgroundColor = titleBar.BackgroundColor;
            titleBar.InactiveForegroundColor = isDark
                ? Color.FromArgb(255, 148, 163, 184)
                : Color.FromArgb(255, 102, 112, 133);
        }

        var iconPath = Path.Combine(AppContext.BaseDirectory, "logo", "logo_icon.ico");
        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }

        var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        var workArea = displayArea.WorkArea;
        var x = workArea.X + Math.Max(0, (workArea.Width - width) / 2);
        var y = workArea.Y + Math.Max(0, (workArea.Height - height) / 2);
        AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
    }

    private void PasswordInput_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            VerifyAndComplete();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Escape)
        {
            CompleteOutcome(false);
            Close();
            e.Handled = true;
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        CompleteOutcome(false);
        Close();
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        VerifyAndComplete();
    }

    private void VerifyAndComplete()
    {
        if (CryptoSettingsService.VerifyPassword(PasswordInput.Password, _settings.HashedPassword))
        {
            CompleteOutcome(true);
            Close();
        }
        else
        {
            ErrorMessageText.Text = _localization.GetClean("unlock_wrong", "Incorrect password. Please try again.");
            ErrorMessageText.Visibility = Visibility.Visible;
            PasswordInput.SelectAll();
            PasswordInput.Focus(FocusState.Programmatic);
        }
    }

    private void CompleteOutcome(bool verified)
    {
        if (_outcomeCompleted)
        {
            return;
        }

        _outcomeCompleted = true;
        _outcomeTcs.TrySetResult(verified);
    }
}
