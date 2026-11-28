using System.Runtime.InteropServices;
using ActivityBlocker.Core.Services;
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

    private static readonly List<TimeLimitWarningWindow> OpenToasts = new();
    private readonly DispatcherTimer _autoCloseTimer;
    private bool _closed;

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

        OpenToasts.Add(this);
        while (OpenToasts.Count > 4)
        {
            var oldest = OpenToasts[0];
            if (oldest != this)
            {
                oldest.Dismiss();
            }
            else
            {
                break;
            }
        }

        ConfigureBorderlessBottomRightWindow(Math.Max(0, OpenToasts.Count - 1));

        _autoCloseTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(8)
        };
        _autoCloseTimer.Tick += (_, _) => Dismiss();
        _autoCloseTimer.Start();

        Closed += (_, _) =>
        {
            _closed = true;
            _autoCloseTimer.Stop();
            OpenToasts.Remove(this);
        };
    }

    public void ShowWithoutStealingFocus()
    {
        if (_closed) return;

        try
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
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogWarning("WarningToast.Show", "Failed showing warning toast window", ex);
            Dismiss();
        }
    }

    private void ConfigureBorderlessBottomRightWindow(int stackIndex)
    {
        if (_closed) return;

        try
        {
            var hwnd = WindowNative.GetWindowHandle(this);
            if (hwnd == nint.Zero || AppWindow is null) return;

            var dpi = GetDpiForWindow(hwnd);
        var scale = dpi > 0 ? dpi / 96.0 : 1.0;

        var physicalWidth = (int)Math.Round(520 * scale);
        var physicalHeight = (int)Math.Round(184 * scale);
        var margin = (int)Math.Round(24 * scale);
        var stackGap = (int)Math.Round(12 * scale);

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
            var y = workArea.Y + workArea.Height - physicalHeight - margin - (stackIndex * (physicalHeight + stackGap));
            if (y < workArea.Y + margin)
            {
                y = workArea.Y + margin;
            }
            AppWindow.MoveAndResize(new RectInt32(x, y, physicalWidth, physicalHeight));
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogWarning("WarningToast.Layout", "Failed configuring warning toast bounds", ex);
        }
    }

    private void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        Dismiss();
    }

    private void Dismiss()
    {
        if (_closed) return;
        _closed = true;
        try
        {
            _autoCloseTimer.Stop();
            OpenToasts.Remove(this);
            for (var i = 0; i < OpenToasts.Count; i++)
            {
                OpenToasts[i].ConfigureBorderlessBottomRightWindow(i);
            }
            Close();
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogWarning("WarningToast.Dismiss", "Failed closing warning toast cleanly", ex);
        }
    }
}
