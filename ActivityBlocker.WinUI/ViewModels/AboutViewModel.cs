using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class AboutViewModel : ObservableObject
{
    public string VersionText => "2.0.0 (Installed release)";
    public string PlatformText => "Windows desktop (.NET 8)";
    public string UiFrameworkText => "WinUI 3 (Windows App SDK)";
    public string RepositoryText => "github.com/kuronekozero/ActivityBlocker";
    public string ContactEmail => "prometheus.tim123@gmail.com";

    public IReadOnlyList<string> Features { get; } = new[]
    {
        "Per-application daily time limits",
        "Weekly schedules with recurring days",
        "Keyword-aware blocking rules",
        "Background activity monitoring",
        "Time-limit warning notifications",
        "Idle-time detection and daily reset",
        "Optional password and watchdog protection"
    };
}
