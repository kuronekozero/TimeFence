using System.Runtime.InteropServices;
using TimeFence.Core.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI;
using WinRT.Interop;

namespace TimeFence.WinUI.Dialogs;

public sealed partial class TimeLimitWarningWindow : Window
{
    private const int DwmWindowCornerPreference = 33;
    private const int DwmBorderColor = 34;
    private const int DwmCaptionColor = 35;
    private const int DwmRoundCorners = 2;
    private const int SwShowNoActivate = 4;

    private const double ToastDipWidth = 356.0;
    private const double ToastMinDipHeight = 84.0;
    private const double ToastMaxDipHeight = 148.0;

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
    private readonly bool _isDarkTheme;
    private bool _closed;
    private bool _dwmCustomBorderApplied;
    private int _stackIndex;

    public TimeLimitWarningWindow(
        string appName,
        int minutesRemaining,
        ElementTheme theme = ElementTheme.Light,
        string? localizedTitle = null,
        string? localizedHeadline = null,
        string? localizedSubtitle = null,
        string? localizedDismiss = null,
        string? localizedBrand = null)
    {
        InitializeComponent();

        _isDarkTheme = theme == ElementTheme.Dark;
        ToastRootBorder.RequestedTheme = theme;

        if (!string.IsNullOrWhiteSpace(localizedTitle))
        {
            WarningTitleText.Text = localizedTitle;
        }

        if (!string.IsNullOrWhiteSpace(localizedSubtitle))
        {
            WarningSubtitleText.Text = localizedSubtitle;
        }

        if (!string.IsNullOrWhiteSpace(localizedBrand))
        {
            BrandCaptionText.Text = localizedBrand;
        }

        if (!string.IsNullOrWhiteSpace(localizedDismiss))
        {
            ToolTipService.SetToolTip(ToastRootBorder, localizedDismiss);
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

        ApplyPalette(isHovered: false);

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

        _stackIndex = Math.Max(0, OpenToasts.Count - 1);
        ConfigureBorderlessBottomRightWindow(_stackIndex);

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

    private void ApplyPalette(bool isHovered)
    {
        if (_isDarkTheme)
        {
            ToastRootBorder.Background = new SolidColorBrush(
                isHovered ? Color.FromArgb(255, 28, 39, 60) : Color.FromArgb(255, 22, 31, 48));
            ToastRootBorder.BorderBrush = new SolidColorBrush(
                isHovered ? Color.FromArgb(255, 62, 82, 114) : Color.FromArgb(255, 45, 59, 82));

            IconBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(44, 245, 158, 11));
            IconGlyphText.Foreground = new SolidColorBrush(Color.FromArgb(255, 251, 191, 36));

            WarningTitleText.Foreground = new SolidColorBrush(Color.FromArgb(255, 248, 250, 252));
            WarningHeadlineText.Foreground = new SolidColorBrush(Color.FromArgb(255, 226, 232, 240));
            WarningSubtitleText.Foreground = new SolidColorBrush(Color.FromArgb(255, 148, 163, 184));
            BrandCaptionText.Foreground = new SolidColorBrush(Color.FromArgb(255, 100, 116, 139));
            DismissGlyphText.Foreground = new SolidColorBrush(
                isHovered ? Color.FromArgb(255, 226, 232, 240) : Color.FromArgb(255, 148, 163, 184));
        }
        else
        {
            ToastRootBorder.Background = new SolidColorBrush(
                isHovered ? Color.FromArgb(255, 248, 250, 252) : Color.FromArgb(255, 255, 255, 255));
            ToastRootBorder.BorderBrush = new SolidColorBrush(
                isHovered ? Color.FromArgb(255, 182, 194, 210) : Color.FromArgb(255, 214, 222, 232));

            IconBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(255, 254, 243, 199));
            IconGlyphText.Foreground = new SolidColorBrush(Color.FromArgb(255, 217, 119, 6));

            WarningTitleText.Foreground = new SolidColorBrush(Color.FromArgb(255, 24, 34, 48));
            WarningHeadlineText.Foreground = new SolidColorBrush(Color.FromArgb(255, 52, 64, 84));
            WarningSubtitleText.Foreground = new SolidColorBrush(Color.FromArgb(255, 102, 112, 133));
            BrandCaptionText.Foreground = new SolidColorBrush(Color.FromArgb(255, 148, 163, 184));
            DismissGlyphText.Foreground = new SolidColorBrush(
                isHovered ? Color.FromArgb(255, 52, 64, 84) : Color.FromArgb(255, 148, 163, 184));
        }
    }

    private static int ToColorRef(byte r, byte g, byte b) => r | (g << 8) | (b << 16);

    private void ApplyDwmWindowStyling(nint hwnd, bool isHovered)
    {
        try
        {
            var cornerPreference = DwmRoundCorners;
            _ = DwmSetWindowAttribute(hwnd, DwmWindowCornerPreference, ref cornerPreference, sizeof(int));

            var borderRef = _isDarkTheme
                ? (isHovered ? ToColorRef(62, 82, 114) : ToColorRef(45, 59, 82))
                : (isHovered ? ToColorRef(182, 194, 210) : ToColorRef(214, 222, 232));

            var captionRef = _isDarkTheme
                ? (isHovered ? ToColorRef(28, 39, 60) : ToColorRef(22, 31, 48))
                : (isHovered ? ToColorRef(248, 250, 252) : ToColorRef(255, 255, 255));

            var borderResult = DwmSetWindowAttribute(hwnd, DwmBorderColor, ref borderRef, sizeof(int));
            _ = DwmSetWindowAttribute(hwnd, DwmCaptionColor, ref captionRef, sizeof(int));

            _dwmCustomBorderApplied = borderResult == 0;
        }
        catch
        {
            _dwmCustomBorderApplied = false;
        }

        // On Windows 11, DWM paints the rounded 1px outer border via DWMWA_BORDER_COLOR (no white outline).
        // On older Windows 10 builds where DWMWA_BORDER_COLOR isn't supported, keep a 1px XAML border.
        if (_dwmCustomBorderApplied)
        {
            ToastRootBorder.BorderThickness = new Thickness(0);
            ToastRootBorder.CornerRadius = new CornerRadius(0);
        }
        else
        {
            ToastRootBorder.BorderThickness = new Thickness(1);
            ToastRootBorder.CornerRadius = new CornerRadius(10);
        }
    }

    private void ConfigureBorderlessBottomRightWindow(int stackIndex)
    {
        if (_closed) return;
        _stackIndex = stackIndex;

        try
        {
            var hwnd = WindowNative.GetWindowHandle(this);
            if (hwnd == nint.Zero || AppWindow is null) return;

            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
                presenter.IsAlwaysOnTop = true;
                presenter.IsResizable = false;
                presenter.IsMinimizable = false;
                presenter.IsMaximizable = false;
            }

            ApplyDwmWindowStyling(hwnd, isHovered: false);

            var dpi = GetDpiForWindow(hwnd);
            var scale = dpi > 0 ? dpi / 96.0 : 1.0;

            ToastRootBorder.Measure(new Size(ToastDipWidth, ToastMaxDipHeight));
            var measuredHeight = Math.Clamp(
                Math.Ceiling(ToastRootBorder.DesiredSize.Height),
                ToastMinDipHeight,
                ToastMaxDipHeight);

            var physicalWidth = (int)Math.Round(ToastDipWidth * scale);
            var physicalHeight = (int)Math.Round(measuredHeight * scale);
            var margin = (int)Math.Round(18 * scale);
            var stackGap = (int)Math.Round(10 * scale);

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

    private void ToastRootBorder_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (_closed) return;
        ApplyPalette(isHovered: true);
        var hwnd = WindowNative.GetWindowHandle(this);
        if (hwnd != nint.Zero)
        {
            ApplyDwmWindowStyling(hwnd, isHovered: true);
        }
    }

    private void ToastRootBorder_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (_closed) return;
        ApplyPalette(isHovered: false);
        var hwnd = WindowNative.GetWindowHandle(this);
        if (hwnd != nint.Zero)
        {
            ApplyDwmWindowStyling(hwnd, isHovered: false);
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
