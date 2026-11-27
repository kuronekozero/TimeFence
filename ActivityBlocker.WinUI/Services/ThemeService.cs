using Microsoft.UI.Xaml;

namespace ActivityBlocker.WinUI.Services;

public sealed class ThemeService
{
    public bool IsDarkMode { get; private set; }

    public ElementTheme CurrentTheme => IsDarkMode ? ElementTheme.Dark : ElementTheme.Light;

    public event EventHandler? ThemeChanged;

    public void SetDarkMode(bool enabled)
    {
        if (IsDarkMode == enabled)
        {
            return;
        }

        IsDarkMode = enabled;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Initialize(bool isDarkMode)
    {
        IsDarkMode = isDarkMode;
    }
}
