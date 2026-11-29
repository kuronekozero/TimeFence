using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace ActivityBlocker.WinUI.Controls;

public sealed class LiteProgressBar : Grid
{
    private readonly Border _indicator;

    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum),
        typeof(double),
        typeof(LiteProgressBar),
        new PropertyMetadata(0.0, OnValueOrRangeChanged));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum),
        typeof(double),
        typeof(LiteProgressBar),
        new PropertyMetadata(100.0, OnValueOrRangeChanged));

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value),
        typeof(double),
        typeof(LiteProgressBar),
        new PropertyMetadata(0.0, OnValueOrRangeChanged));

    public static readonly DependencyProperty IndicatorBrushProperty = DependencyProperty.Register(
        nameof(IndicatorBrush),
        typeof(Brush),
        typeof(LiteProgressBar),
        new PropertyMetadata(null, OnIndicatorBrushChanged));

    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush),
        typeof(Brush),
        typeof(LiteProgressBar),
        new PropertyMetadata(null, OnTrackBrushChanged));

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public Brush? IndicatorBrush
    {
        get => (Brush?)GetValue(IndicatorBrushProperty);
        set => SetValue(IndicatorBrushProperty, value);
    }

    public Brush? TrackBrush
    {
        get => (Brush?)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public LiteProgressBar()
    {
        _indicator = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Stretch,
            Width = 0
        };
        Children.Add(_indicator);

        SizeChanged += (_, _) => UpdateIndicatorWidth();
        RegisterPropertyChangedCallback(CornerRadiusProperty, (_, _) => _indicator.CornerRadius = CornerRadius);
    }

    private static void OnValueOrRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LiteProgressBar bar)
        {
            bar.UpdateIndicatorWidth();
        }
    }

    private static void OnIndicatorBrushChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LiteProgressBar bar)
        {
            bar._indicator.Background = e.NewValue as Brush;
        }
    }

    private static void OnTrackBrushChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LiteProgressBar bar)
        {
            bar.Background = e.NewValue as Brush;
        }
    }

    private void SetIndicatorWidthIfChanged(double nextWidth)
    {
        if (double.IsNaN(_indicator.Width) || Math.Abs(_indicator.Width - nextWidth) > 0.1)
        {
            _indicator.Width = nextWidth;
        }
    }

    private void UpdateIndicatorWidth()
    {
        var width = ActualWidth;
        if (width <= 0 || double.IsNaN(width) || double.IsInfinity(width))
        {
            SetIndicatorWidthIfChanged(0);
            return;
        }

        var span = Maximum - Minimum;
        if (span <= 0 || double.IsNaN(span) || double.IsInfinity(span))
        {
            SetIndicatorWidthIfChanged(0);
            return;
        }

        var ratio = Math.Clamp((Value - Minimum) / span, 0.0, 1.0);
        if (ratio <= 0)
        {
            SetIndicatorWidthIfChanged(0);
            return;
        }

        var targetWidth = width * ratio;
        if (targetWidth > 0 && targetWidth < 2 && width >= 2)
        {
            targetWidth = 2;
        }
        SetIndicatorWidthIfChanged(Math.Min(width, targetWidth));
    }
}
