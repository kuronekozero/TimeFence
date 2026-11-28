using ActivityBlocker.Core.Models;

namespace ActivityBlocker.Core.Services;

public sealed class KeywordMatcherService
{
    public static readonly HashSet<string> ProtectedSelfProgramNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "TimeFence.exe",
        "TimeFence.WinUI.exe",
        "TimeFence.Watchdog.exe",
        "ActivityBlocker.exe",
        "ActivityBlocker.WinUI.exe",
        "ActivityBlockerWatchdog.exe",
        "ActivityBlocker.Watchdog.exe"
    };

    public static readonly HashSet<string> CriticalSystemProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "System",
        "Idle",
        "Registry",
        "Memory Compression",
        "smss.exe",
        "csrss.exe",
        "wininit.exe",
        "winlogon.exe",
        "services.exe",
        "lsass.exe",
        "svchost.exe",
        "sihost.exe",
        "fontdrvhost.exe",
        "dwm.exe",
        "explorer.exe",
        "ShellExperienceHost.exe",
        "StartMenuExperienceHost.exe",
        "SearchHost.exe",
        "SearchApp.exe",
        "SearchUI.exe",
        "TextInputHost.exe",
        "ctfmon.exe",
        "conhost.exe",
        "audiodg.exe",
        "spoolsv.exe",
        "RuntimeBroker.exe",
        "ApplicationFrameHost.exe",
        "SystemSettings.exe",
        "LockApp.exe",
        "LogonUI.exe",
        "dllhost.exe",
        "WmiPrvSE.exe",
        "taskmgr.exe",
        "SecurityHealthSystray.exe",
        "SecurityHealthService.exe",
        "MsMpEng.exe",
        "smartscreen.exe",
        "WerFault.exe",
        "ConsentUI.exe"
    };

    public static readonly HashSet<string> SteamCoreProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "steam.exe",
        "steamwebhelper.exe",
        "steamservice.exe",
        "GameOverlayUI.exe"
    };

    public bool IsProtectedSelfProgram(string appName)
    {
        if (string.IsNullOrWhiteSpace(appName)) return false;
        return ProtectedSelfProgramNames.Contains(Path.GetFileName(appName.Trim()));
    }

    public bool IsProtectedFromReverseBlock(string appName, bool protectSteamCore = true)
    {
        if (string.IsNullOrWhiteSpace(appName)) return true;
        var file = Path.GetFileName(appName.Trim());
        if (ProtectedSelfProgramNames.Contains(file) || CriticalSystemProcessNames.Contains(file))
        {
            return true;
        }
        return protectSteamCore && SteamCoreProcessNames.Contains(file);
    }

    public bool ShouldTrackTimer(
        KeywordRuleConfig? config,
        string? windowTitle,
        string? activeUrl = null,
        IEnumerable<string>? additionalTargets = null)
    {
        if (config is null || !config.Enabled || config.Keywords.Count == 0)
        {
            return true;
        }

        var comparison = config.CaseSensitive
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;

        var normalizedDomain = UsageStatisticsService.NormalizeDomainFromUrl(activeUrl);

        var hasMatch = config.Keywords.Any(kw =>
        {
            if (string.IsNullOrWhiteSpace(kw)) return false;

            if (!string.IsNullOrEmpty(windowTitle) && windowTitle.Contains(kw, comparison))
            {
                return true;
            }

            if (!string.IsNullOrEmpty(activeUrl) && activeUrl.Contains(kw, comparison))
            {
                return true;
            }

            if (!string.IsNullOrEmpty(normalizedDomain) && normalizedDomain.Contains(kw, comparison))
            {
                return true;
            }

            if (additionalTargets is not null)
            {
                foreach (var target in additionalTargets)
                {
                    if (!string.IsNullOrEmpty(target) && target.Contains(kw, comparison))
                    {
                        return true;
                    }
                }
            }

            return false;
        });

        return config.ReverseMatching ? !hasMatch : hasMatch;
    }

    public bool ShouldBlockApplicationNow(
        KeywordRuleConfig? config,
        string? windowTitle,
        string? activeUrl = null,
        IEnumerable<string>? additionalTargets = null)
    {
        if (config is null || !config.Enabled || config.Keywords.Count == 0)
        {
            return true;
        }

        if (config.BlockMode == KeywordBlockMode.FullApp)
        {
            return true;
        }

        return ShouldTrackTimer(config, windowTitle, activeUrl, additionalTargets);
    }

    public string BuildTimerDisplayName(
        string appName,
        KeywordRuleConfig? keywordConfig,
        BackgroundDetectionConfig? backgroundConfig,
        bool reverseMode = false)
    {
        var tags = new List<string>();

        if (reverseMode)
        {
            tags.Add("REV");
        }

        if (backgroundConfig?.Enabled == true)
        {
            tags.Add("BG");
        }

        if (keywordConfig?.Enabled == true && keywordConfig.Keywords.Count > 0)
        {
            var first = keywordConfig.Keywords[0];
            if (first.Length > 12) first = first[..12];
            var extra = keywordConfig.Keywords.Count - 1;
            tags.Add(extra > 0 ? $"kw:{first}+{extra}" : $"kw:{first}");
        }

        return tags.Count > 0
            ? $"{appName} [{string.Join(", ", tags)}]"
            : appName;
    }

    public static string FormatBudgetDuration(double totalSeconds)
    {
        var safe = Math.Max(0, (int)Math.Floor(totalSeconds));
        var hours = safe / 3600;
        var minutes = (safe % 3600) / 60;
        var seconds = safe % 60;

        if (hours > 0)
        {
            return $"{hours} h {minutes:D2} m";
        }
        if (minutes > 0)
        {
            return $"{minutes} m";
        }
        return $"{seconds} s";
    }
}
