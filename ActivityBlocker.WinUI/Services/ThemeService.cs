using ActivityBlocker.WinUI.Converters;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace ActivityBlocker.WinUI.Services;

public sealed class ThemeService
{
    private static readonly (string Key, string LightHex, string DarkHex)[] BrushTokens =
    {
        ("CanvasBgBrush", "#F2F4F7", "#0B1120"),
        ("SurfaceWhiteBrush", "#FFFFFF", "#111827"),
        ("SurfaceSubtleBrush", "#F8FAFC", "#162032"),
        ("SurfaceHoverBrush", "#FBFCFD", "#1E293B"),
        ("SidebarActiveFillBrush", "#EFF6FF", "#1E3A5F"),
        ("IconChipBrush", "#E9EEF5", "#1F2937"),
        ("AvatarChipBrush", "#EDF2F7", "#1F2937"),
        ("ProgressTrackBrush", "#EAECF0", "#2A3446"),
        ("BorderHairlineBrush", "#E4E7EC", "#263244"),
        ("BorderDialogBrush", "#D0D5DD", "#334155"),
        ("BorderWindowBrush", "#CDD4DE", "#334155"),
        ("BorderAccentSubtleBrush", "#BFD3FF", "#2563EB"),
        ("GridLineSubtleBrush", "#EEF1F5", "#1F2937"),
        ("TextPrimaryBrush", "#182230", "#F1F5F9"),
        ("TextSecondaryBrush", "#344054", "#E2E8F0"),
        ("TextMutedBrush", "#667085", "#94A3B8"),
        ("TextCaptionBrush", "#98A2B3", "#64748B"),
        ("SuccessBgBrush", "#ECFDF3", "#0D3326"),
        ("WarningBgBrush", "#FFFAEB", "#3B280B"),
        ("DangerBgBrush", "#FEF3F2", "#3B181A"),
        ("ToggleSwitchFillOff", "#D0D5DD", "#334155"),
        ("ToggleSwitchStrokeOff", "#D0D5DD", "#475569"),
        ("ToggleSwitchKnobFillOff", "#FFFFFF", "#E2E8F0")
    };

    public bool IsDarkMode { get; private set; }

    public event EventHandler<bool>? ThemeChanged;

    public ElementTheme CurrentElementTheme => IsDarkMode ? ElementTheme.Dark : ElementTheme.Light;

    public void SetDarkMode(bool isDark)
    {
        IsDarkMode = isDark;

        if (Application.Current?.Resources is ResourceDictionary resources)
        {
            foreach (var (key, lightHex, darkHex) in BrushTokens)
            {
                var targetHex = isDark ? darkHex : lightHex;
                if (!HexStringToBrushConverter.TryParseHex(targetHex, out var color))
                {
                    continue;
                }

                if (resources.TryGetValue(key, out var existing) && existing is SolidColorBrush brush)
                {
                    brush.Color = color;
                }
                else
                {
                    resources[key] = new SolidColorBrush(color);
                }
            }
        }

        ThemeChanged?.Invoke(this, isDark);
    }

    public string SuccessBgHex => IsDarkMode ? "#0D3326" : "#ECFDF3";
    public string SuccessFgHex => IsDarkMode ? "#34D399" : "#16865C";
    public string WarningBgHex => IsDarkMode ? "#3B280B" : "#FFFAEB";
    public string WarningFgHex => IsDarkMode ? "#FBBF24" : "#B7791F";
    public string DangerBgHex => IsDarkMode ? "#3B181A" : "#FEF3F2";
    public string DangerFgHex => IsDarkMode ? "#F87171" : "#D92D20";
    public string SettingsBgHex => IsDarkMode ? "#1E3A5F" : "#EFF6FF";
    public string SettingsFgHex => IsDarkMode ? "#60A5FA" : "#2563EB";
    public string NeutralBgHex => IsDarkMode ? "#1F2937" : "#F8FAFC";
    public string NeutralFgHex => IsDarkMode ? "#94A3B8" : "#667085";
}
