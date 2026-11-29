using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace ActivityBlocker.WinUI.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var flag = value switch
        {
            bool b => b,
            string s => !string.IsNullOrWhiteSpace(s),
            _ => value is not null
        };
        if (Invert) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        var vis = value is Visibility v && v == Visibility.Visible;
        return Invert ? !vis : vis;
    }
}

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is bool b ? !b : true;

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        value is bool b ? !b : false;
}

public sealed class HexStringToBrushConverter : IValueConverter
{
    [ThreadStatic]
    private static Dictionary<string, SolidColorBrush>? _brushCache;

    [ThreadStatic]
    private static SolidColorBrush? _fallbackBrush;

    public object Convert(object value, Type targetType, object parameter, string language)
    {
        _brushCache ??= new Dictionary<string, SolidColorBrush>(StringComparer.OrdinalIgnoreCase);

        if (value is string hex && !string.IsNullOrWhiteSpace(hex))
        {
            var trimmed = hex.Trim();
            if (_brushCache.TryGetValue(trimmed, out var cached))
            {
                return cached;
            }

            if (TryParseHex(trimmed, out var color))
            {
                if (_brushCache.Count > 256)
                {
                    _brushCache.Clear();
                }

                var brush = new SolidColorBrush(color);
                _brushCache[trimmed] = brush;
                return brush;
            }
        }

        return _fallbackBrush ??= new SolidColorBrush(Color.FromArgb(255, 53, 111, 227));
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();

    public static bool TryParseHex(string hex, out Color color)
    {
        color = default;
        var clean = hex.Trim().TrimStart('#');
        if (clean.Length == 6 &&
            byte.TryParse(clean[0..2], System.Globalization.NumberStyles.HexNumber, null, out var r) &&
            byte.TryParse(clean[2..4], System.Globalization.NumberStyles.HexNumber, null, out var g) &&
            byte.TryParse(clean[4..6], System.Globalization.NumberStyles.HexNumber, null, out var b))
        {
            color = Color.FromArgb(255, r, g, b);
            return true;
        }
        if (clean.Length == 8 &&
            byte.TryParse(clean[0..2], System.Globalization.NumberStyles.HexNumber, null, out var a8) &&
            byte.TryParse(clean[2..4], System.Globalization.NumberStyles.HexNumber, null, out var r8) &&
            byte.TryParse(clean[4..6], System.Globalization.NumberStyles.HexNumber, null, out var g8) &&
            byte.TryParse(clean[6..8], System.Globalization.NumberStyles.HexNumber, null, out var b8))
        {
            color = Color.FromArgb(a8, r8, g8, b8);
            return true;
        }
        return false;
    }
}
