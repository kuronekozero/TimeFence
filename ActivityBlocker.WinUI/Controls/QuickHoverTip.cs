using System.Numerics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace ActivityBlocker.WinUI.Controls;

/// <summary>
/// Fast, flicker-free hover tooltip replacement for WinUI's slow/inconsistent ToolTipService.
/// Tracks pointer coordinates in root space with handledEventsToo=true so hovering across child
/// controls inside composite cards (e.g., Settings Border cards) stays smooth and responsive.
/// </summary>
public static class QuickHoverTip
{
    private const int HoverDelayMs = 150;
    private const double MaxPopupWidth = 340;
    private const double ViewportMargin = 12;

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.RegisterAttached(
            "Text",
            typeof(string),
            typeof(QuickHoverTip),
            new PropertyMetadata(null, OnTextChanged));

    private static readonly DependencyProperty IsHookedProperty =
        DependencyProperty.RegisterAttached(
            "IsHooked",
            typeof(bool),
            typeof(QuickHoverTip),
            new PropertyMetadata(false));

    private static readonly PointerEventHandler ElementEnteredHandler = OnElementPointerEntered;
    private static readonly PointerEventHandler ElementMovedHandler = OnElementPointerMoved;
    private static readonly PointerEventHandler ElementExitedHandler = OnElementPointerExited;
    private static readonly PointerEventHandler ElementPressedHandler = OnElementPointerPressed;
    private static readonly PointerEventHandler ElementWheelHandler = OnElementPointerWheelChanged;
    private static readonly PointerEventHandler RootMovedHandler = OnRootPointerMoved;
    private static readonly PointerEventHandler RootExitedHandler = OnRootPointerExited;
    private static readonly PointerEventHandler RootPressedHandler = OnRootPointerPressed;

    private static Popup? _popup;
    private static Border? _bubble;
    private static TextBlock? _label;
    private static DispatcherQueueTimer? _timer;
    private static UIElement? _activeTarget;
    private static UIElement? _dismissedUntilExitTarget;
    private static UIElement? _hookedRoot;
    private static Point _lastRootPoint;
    private static bool _hasRootPoint;
    private static bool? _appliedDarkTheme;
    private static SolidColorBrush? _darkBgBrush;
    private static SolidColorBrush? _darkBorderBrush;
    private static SolidColorBrush? _darkFgBrush;
    private static SolidColorBrush? _lightBgBrush;
    private static SolidColorBrush? _lightBorderBrush;
    private static SolidColorBrush? _lightFgBrush;

    public static string? GetText(DependencyObject? obj) => obj is null ? null : (string?)obj.GetValue(TextProperty);

    public static void SetText(DependencyObject? obj, string? value) => obj?.SetValue(TextProperty, value);

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element)
        {
            return;
        }

        if (!(bool)element.GetValue(IsHookedProperty))
        {
            element.SetValue(IsHookedProperty, true);
            element.AddHandler(UIElement.PointerEnteredEvent, ElementEnteredHandler, true);
            element.AddHandler(UIElement.PointerMovedEvent, ElementMovedHandler, true);
            element.AddHandler(UIElement.PointerExitedEvent, ElementExitedHandler, true);
            element.AddHandler(UIElement.PointerPressedEvent, ElementPressedHandler, true);
            element.AddHandler(UIElement.PointerWheelChangedEvent, ElementWheelHandler, true);
            if (element is FrameworkElement fe)
            {
                fe.Unloaded += OnElementUnloaded;
            }
        }

        if (ReferenceEquals(_activeTarget, element))
        {
            var nextText = e.NewValue as string;
            if (string.IsNullOrWhiteSpace(nextText))
            {
                ResetTarget();
            }
            else if (_popup is { IsOpen: true } && _label is not null)
            {
                _label.Text = nextText;
                PositionPopup(element);
            }
        }
    }

    private static void OnElementUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is UIElement element)
        {
            if (ReferenceEquals(_dismissedUntilExitTarget, element))
            {
                _dismissedUntilExitTarget = null;
            }
            if (ReferenceEquals(_activeTarget, element))
            {
                ResetTarget();
            }
        }
    }

    private static void OnElementPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not UIElement element)
        {
            return;
        }

        var text = GetText(element);
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        UpdatePointerPosition(e);

        if (ReferenceEquals(_dismissedUntilExitTarget, element))
        {
            return;
        }
        _dismissedUntilExitTarget = null;

        if (!ReferenceEquals(_activeTarget, element))
        {
            ActivateTarget(element);
        }
        else if (_popup is not { IsOpen: true } && _timer is { IsRunning: false } timer)
        {
            timer.Start();
        }
    }

    private static void OnElementPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not UIElement element)
        {
            return;
        }

        UpdatePointerPosition(e);

        if (ReferenceEquals(_dismissedUntilExitTarget, element))
        {
            return;
        }

        if (!ReferenceEquals(_activeTarget, element) && !string.IsNullOrWhiteSpace(GetText(element)))
        {
            ActivateTarget(element);
        }
    }

    private static void OnElementPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not UIElement element)
        {
            return;
        }

        UpdatePointerPosition(e);
        if (_hasRootPoint && IsPointInsideElement(element, _lastRootPoint))
        {
            return;
        }

        if (ReferenceEquals(_dismissedUntilExitTarget, element))
        {
            _dismissedUntilExitTarget = null;
        }

        if (ReferenceEquals(_activeTarget, element))
        {
            ResetTarget();
        }
    }

    private static void OnElementPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (sender is UIElement element)
        {
            _dismissedUntilExitTarget = element;
        }
        HidePopupOnly();
        StopTimer();
    }

    private static void OnElementPointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        HidePopupOnly();
        StopTimer();
    }

    private static void OnRootPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        UpdatePointerPosition(e);

        if (_dismissedUntilExitTarget is { } dismissed && _hasRootPoint && !IsPointInsideElement(dismissed, _lastRootPoint))
        {
            _dismissedUntilExitTarget = null;
        }

        if (_activeTarget is not { } active)
        {
            return;
        }

        if (!IsElementLoaded(active) || (_hasRootPoint && !IsPointInsideElement(active, _lastRootPoint)))
        {
            ResetTarget();
        }
    }

    private static void OnRootPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _dismissedUntilExitTarget = null;
        ResetTarget();
    }

    private static void OnRootPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_activeTarget is not null)
        {
            _dismissedUntilExitTarget = _activeTarget;
        }
        HidePopupOnly();
        StopTimer();
    }

    private static void ActivateTarget(UIElement target)
    {
        HidePopupOnly();
        _activeTarget = target;
        EnsureRootHooked(target);
        EnsureTimer(target);
        if (_timer is { } timer)
        {
            timer.Stop();
            timer.Start();
        }
    }

    private static void ResetTarget()
    {
        StopTimer();
        HidePopupOnly();
        UnhookRoot();
        _activeTarget = null;
    }

    private static void EnsureTimer(UIElement target)
    {
        if (_timer is not null)
        {
            return;
        }

        var dq = target.DispatcherQueue ?? DispatcherQueue.GetForCurrentThread();
        if (dq is null)
        {
            return;
        }

        _timer = dq.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(HoverDelayMs);
        _timer.IsRepeating = false;
        _timer.Tick += OnTimerTick;
    }

    private static void StopTimer()
    {
        _timer?.Stop();
    }

    private static void OnTimerTick(DispatcherQueueTimer sender, object args)
    {
        if (_activeTarget is not { } target || !IsElementLoaded(target) || target.XamlRoot is null)
        {
            ResetTarget();
            return;
        }

        if (ReferenceEquals(_dismissedUntilExitTarget, target))
        {
            return;
        }

        if (_hasRootPoint && !IsPointInsideElement(target, _lastRootPoint))
        {
            ResetTarget();
            return;
        }

        var text = GetText(target);
        if (string.IsNullOrWhiteSpace(text))
        {
            ResetTarget();
            return;
        }

        ShowPopup(target, text);
    }

    private static void ShowPopup(UIElement target, string text)
    {
        if (target.XamlRoot is null)
        {
            return;
        }

        EnsurePopupCreated();

        var isDark = target is FrameworkElement fe && fe.ActualTheme == ElementTheme.Dark;
        ApplyThemeStyling(isDark);
        _label!.Text = text;

        if (!ReferenceEquals(_popup!.XamlRoot, target.XamlRoot))
        {
            _popup.IsOpen = false;
            _popup.XamlRoot = target.XamlRoot;
        }

        PositionPopup(target);
        _popup.IsOpen = true;
    }

    private static void EnsurePopupCreated()
    {
        if (_popup is not null)
        {
            return;
        }

        _label = new TextBlock
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 12,
            LineHeight = 18,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = MaxPopupWidth - 24
        };

        _bubble = new Border
        {
            MaxWidth = MaxPopupWidth,
            Padding = new Thickness(12, 9, 12, 9),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            IsHitTestVisible = false,
            Shadow = new ThemeShadow(),
            Translation = new Vector3(0, 0, 24),
            Child = _label
        };

        _popup = new Popup
        {
            Child = _bubble,
            IsLightDismissEnabled = false,
            ShouldConstrainToRootBounds = true
        };
    }

    private static void ApplyThemeStyling(bool isDark)
    {
        if (_bubble is null || _label is null || _appliedDarkTheme == isDark)
        {
            return;
        }

        _appliedDarkTheme = isDark;
        if (isDark)
        {
            _darkBgBrush ??= new SolidColorBrush(Windows.UI.Color.FromArgb(255, 30, 41, 59));      // #1E293B
            _darkBorderBrush ??= new SolidColorBrush(Windows.UI.Color.FromArgb(255, 71, 85, 105)); // #475569
            _darkFgBrush ??= new SolidColorBrush(Windows.UI.Color.FromArgb(255, 248, 250, 252));   // #F8FAFC
            _bubble.Background = _darkBgBrush;
            _bubble.BorderBrush = _darkBorderBrush;
            _label.Foreground = _darkFgBrush;
        }
        else
        {
            _lightBgBrush ??= new SolidColorBrush(Windows.UI.Color.FromArgb(255, 24, 34, 48));     // #182230
            _lightBorderBrush ??= new SolidColorBrush(Windows.UI.Color.FromArgb(255, 51, 65, 85)); // #334155
            _lightFgBrush ??= new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255));  // #FFFFFF
            _bubble.Background = _lightBgBrush;
            _bubble.BorderBrush = _lightBorderBrush;
            _label.Foreground = _lightFgBrush;
        }
    }

    private static void PositionPopup(UIElement target)
    {
        if (_popup is null || _bubble is null || target.XamlRoot is null)
        {
            return;
        }

        _bubble.Measure(new Size(MaxPopupWidth, 400));
        var desired = _bubble.DesiredSize;
        var rootSize = target.XamlRoot.Size;

        var anchorX = _hasRootPoint ? _lastRootPoint.X + 12 : ViewportMargin;
        var anchorY = _hasRootPoint ? _lastRootPoint.Y + 18 : ViewportMargin;

        if (!_hasRootPoint && TryGetElementBounds(target, out var bounds))
        {
            anchorX = bounds.Left + 8;
            anchorY = bounds.Bottom + 6;
        }

        var maxLeft = Math.Max(ViewportMargin, rootSize.Width - desired.Width - ViewportMargin);
        var left = Math.Clamp(anchorX, ViewportMargin, maxLeft);

        double top = anchorY;
        if (top + desired.Height > rootSize.Height - ViewportMargin)
        {
            var pointerY = _hasRootPoint ? _lastRootPoint.Y : anchorY;
            top = Math.Max(ViewportMargin, pointerY - desired.Height - 12);
        }

        _popup.HorizontalOffset = left;
        _popup.VerticalOffset = top;
    }

    private static void HidePopupOnly()
    {
        if (_popup is not null && _popup.IsOpen)
        {
            _popup.IsOpen = false;
        }
    }

    private static void EnsureRootHooked(UIElement target)
    {
        var root = target.XamlRoot?.Content;
        if (ReferenceEquals(_hookedRoot, root))
        {
            return;
        }

        UnhookRoot();
        if (root is null)
        {
            return;
        }

        _hookedRoot = root;
        root.AddHandler(UIElement.PointerMovedEvent, RootMovedHandler, true);
        root.AddHandler(UIElement.PointerExitedEvent, RootExitedHandler, true);
        root.AddHandler(UIElement.PointerPressedEvent, RootPressedHandler, true);
    }

    private static void UnhookRoot()
    {
        if (_hookedRoot is null)
        {
            return;
        }

        _hookedRoot.RemoveHandler(UIElement.PointerMovedEvent, RootMovedHandler);
        _hookedRoot.RemoveHandler(UIElement.PointerExitedEvent, RootExitedHandler);
        _hookedRoot.RemoveHandler(UIElement.PointerPressedEvent, RootPressedHandler);
        _hookedRoot = null;
    }

    private static void UpdatePointerPosition(PointerRoutedEventArgs e)
    {
        try
        {
            _lastRootPoint = e.GetCurrentPoint(null).Position;
            _hasRootPoint = true;
        }
        catch
        {
            _hasRootPoint = false;
        }
    }

    private static bool IsPointInsideElement(UIElement element, Point rootPoint)
    {
        if (!TryGetElementBounds(element, out var bounds))
        {
            return false;
        }

        return rootPoint.X >= bounds.Left &&
               rootPoint.X <= bounds.Right &&
               rootPoint.Y >= bounds.Top &&
               rootPoint.Y <= bounds.Bottom;
    }

    private static bool IsElementLoaded(UIElement element) =>
        element is FrameworkElement fe ? fe.IsLoaded : element.XamlRoot is not null;

    private static bool TryGetElementBounds(UIElement element, out Rect bounds)
    {
        bounds = Rect.Empty;
        try
        {
            if (!IsElementLoaded(element) || element.XamlRoot is null)
            {
                return false;
            }

            var width = element is FrameworkElement fe && fe.ActualWidth > 0
                ? fe.ActualWidth
                : element.ActualSize.X;
            var height = element is FrameworkElement fe2 && fe2.ActualHeight > 0
                ? fe2.ActualHeight
                : element.ActualSize.Y;

            if (width <= 0 || height <= 0)
            {
                return false;
            }

            var transform = element.TransformToVisual(null);
            bounds = transform.TransformBounds(new Rect(0, 0, width, height));
            return true;
        }
        catch
        {
            return false;
        }
    }
}
