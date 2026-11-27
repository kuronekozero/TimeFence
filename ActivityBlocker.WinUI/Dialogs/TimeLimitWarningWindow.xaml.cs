using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics;
using WinRT.Interop;

namespace ActivityBlocker.WinUI.Dialogs;

public sealed partial class TimeLimitWarningWindow : Window
{
    private const int DwmWindowCornerPreference = 33;
    private const int DwmRoundCorners = 2;
    private const int SwShowNoActivate = 4;

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        nint hwnd,
        int attribute,
        ref int pvAttribute,
        int cbAttribute);

    private readonly DispatcherTimer _autoCloseTimer;

    public TimeLimitWarningWindow(
        string appName,
        int minutesRemaining,
        ElementTheme theme = ElementTheme.Light,
        string? localizedTitle = null,
        string? localizedHeadline = null,
        string? localizedSubtitle = null,
        string? localizedDismiss = null)
    {
        InitializeComponent();

        ToastRootBorder.RequestedTheme = theme;

        if (!string.IsNullOrWhiteSpace(localizedTitle))
        {
            WarningTitleText.Text = localizedTitle;
        }

        if (!string.IsNullOrWhiteSpace(localizedSubtitle))
        {
            WarningSubtitleText.Text = localizedSubtitle;
        }

        if (!string.IsNullOrWhiteSpace(localizedDismiss))
        {
            DismissHintText.Text = localizedDismiss;
        }

        if (!string.IsNullOrWhiteSpace(localizedHeadline))
        {
            WarningHeadlineText.Text = localizedHeadline;
        }
        else
        {
            var cleanName = appName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? appName[..^4]
                : appName;
            var unit = minutesRemaining == 1 ? "minute" : "minutes";
            WarningHeadlineText.Text = $"{cleanName} will be blocked in {minutesRemaining} {unit}.";
        }

        ConfigureBorderlessBottomRightWindow();

        _autoCloseTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(8)
        };
        _autoCloseTimer.Tick += (_, _) => Dismiss();
        _autoCloseTimer.Start();
    }

    public void ShowWithoutStealingFocus()
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        if (hwnd != nint.Zero)
        {
            _ = ShowWindow(hwnd, SwShowNoActivate);
        }
        else
        {
            AppWindow?.Show();
        }
    }

    private void ConfigureBorderlessBottomRightWindow()
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        var dpi = GetDpiForWindow(hwnd);
        var scale = dpi > 0 ? dpi / 96.0 : 1.0;

        var physicalWidth = (int)Math.Round(520 * scale);
        var physicalHeight = (int)Math.Round(184 * scale);
        var margin = (int)Math.Round(24 * scale);

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMinimizable = false;
            presenter.IsMaximizable = false;
        }

        try
        {
            var cornerPreference = DwmRoundCorners;
            _ = DwmSetWindowAttribute(hwnd, DwmWindowCornerPreference, ref cornerPreference, sizeof(int));
        }
        catch
        {
            // Older Windows 10 builds ignore DWMWA_WINDOW_CORNER_PREFERENCE cleanly
        }

        var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        var workArea = displayArea.WorkArea;
        var x = workArea.X + workArea.Width - physicalWidth - margin;
        var y = workArea.Y + workArea.Height - physicalHeight - margin;
        AppWindow.MoveAndResize(new RectInt32(x, y, physicalWidth, physicalHeight));
    }

    private void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        Dismiss();
    }

    private void Dismiss()
    {
        _autoCloseTimer.Stop();
        Close();
    }
}
