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
        "ShellHost.exe",
        "ShellExperienceHost.exe",
        "StartMenuExperienceHost.exe",
        "SearchHost.exe",
        "SearchApp.exe",
        "SearchUI.exe",
        "SearchIndexer.exe",
        "TextInputHost.exe",
        "ctfmon.exe",
        "conhost.exe",
        "audiodg.exe",
        "spoolsv.exe",
        "RuntimeBroker.exe",
        "ApplicationFrameHost.exe",
        "SystemSettings.exe",
        "SystemSettingsBroker.exe",
        "LockApp.exe",
        "LogonUI.exe",
        "dllhost.exe",
        "taskhostw.exe",
        "backgroundTaskHost.exe",
        "WmiPrvSE.exe",
        "WUDFHost.exe",
        "dasHost.exe",
        "AggregatorHost.exe",
        "CredentialUIBroker.exe",
        "UserOOBEBroker.exe",
        "PickerHost.exe",
        "prevhost.exe",
        "rundll32.exe",
        "regsvr32.exe",
        "msiexec.exe",
        "TiWorker.exe",
        "TrustedInstaller.exe",
        "unins000.exe",
        "unins001.exe",
        "WidgetService.exe",
        "Widgets.exe",
        "PhoneExperienceHost.exe",
        "MusNotification.exe",
        "MusNotificationUx.exe",
        "MoUsoCoreWorker.exe",
        "sppsvc.exe",
        "taskmgr.exe",
        "SecurityHealthSystray.exe",
        "SecurityHealthService.exe",
        "SecurityHealthHost.exe",
        "MsMpEng.exe",
        "NisSrv.exe",
        "smartscreen.exe",
        "WerFault.exe",
        "ConsentUI.exe",
        "nvcontainer.exe",
        "RtkAudUService64.exe"
    };

    public static readonly HashSet<string> VpnAndNetworkProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "openvpn.exe",
        "openvpn-gui.exe",
        "openvpnserv.exe",
        "openvpnserv2.exe",
        "wireguard.exe",
        "wg.exe",
        "amneziavpn.exe",
        "amneziawg.exe",
        "amneziavpn-service.exe",
        "tailscale.exe",
        "tailscaled.exe",
        "tailscale-ipn.exe",
        "zerotier-one.exe",
        "zerotier-one_x64.exe",
        "zerotier_desktop_ui.exe",
        "cloudflare warp.exe",
        "warp-svc.exe",
        "warp-taskbar.exe",
        "mullvad-vpn.exe",
        "mullvad-gui.exe",
        "mullvad-daemon.exe",
        "protonvpn.exe",
        "protonvpn.client.exe",
        "protonvpnservice.exe",
        "protonvpn-wireguard.exe",
        "nordvpn.exe",
        "nordvpn-service.exe",
        "expressvpn.exe",
        "expressvpnd.exe",
        "surfshark.exe",
        "surfshark-service.exe",
        "pia-client.exe",
        "pia-service.exe",
        "windscribe.exe",
        "windscribeservice.exe",
        "cyberghost.exe",
        "hideme.exe",
        "adguardvpn.exe",
        "adguardvpn-svc.exe",
        "kasperskyvpn.exe",
        "v2ray.exe",
        "v2rayn.exe",
        "xray.exe",
        "clash.exe",
        "clash-win64.exe",
        "clash for windows.exe",
        "clash-verge.exe",
        "clash.meta.exe",
        "mihomo.exe",
        "mihomo-alpha.exe",
        "sing-box.exe",
        "nekoray.exe",
        "nekobox.exe",
        "nekobox_core.exe",
        "hiddify.exe",
        "hiddifycli.exe",
        "outline.exe",
        "outlineclient.exe",
        "tun2socks.exe",
        "proxifier.exe",
        "privoxy.exe",
        "shadowsocks.exe",
        "ss-local.exe",
        "tor.exe",
        "vpnui.exe",
        "vpnagent.exe",
        "csc_ui.exe",
        "forticlient.exe",
        "fortitray.exe",
        "fortisslvpndaemon.exe",
        "pangpa.exe",
        "pangps.exe",
        "anyconnect.exe",
        "strongswan.exe",
        "rasautou.exe",
        "rasdial.exe"
    };

    public static readonly HashSet<string> SteamCoreProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "steamwebhelper.exe",
        "steamservice.exe",
        "GameOverlayUI.exe"
    };

    public bool IsProtectedSelfProgram(string appName)
    {
        if (string.IsNullOrWhiteSpace(appName)) return false;
        return ProtectedSelfProgramNames.Contains(Path.GetFileName(appName.Trim()));
    }

    public static bool IsProtectedSystemDirectoryPath(string? processPath)
    {
        if (string.IsNullOrWhiteSpace(processPath)) return false;
        var normalized = processPath.Trim().Replace('/', '\\');

        var appBase = AppContext.BaseDirectory.Trim().Replace('/', '\\').TrimEnd('\\');
        if (!string.IsNullOrEmpty(appBase) &&
            normalized.StartsWith(appBase + "\\", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows).Replace('/', '\\').TrimEnd('\\');
        var systemPrefixes = new List<string>
        {
            @"C:\Windows\System32\",
            @"C:\Windows\SysWOW64\",
            @"C:\Windows\SystemApps\",
            @"C:\Windows\ImmersiveControlPanel\",
            @"C:\Windows\WinSxS\",
            @"C:\Windows\servicing\",
            @"C:\Windows\explorer.exe"
        };

        if (!string.IsNullOrEmpty(winDir))
        {
            systemPrefixes.Add(winDir + @"\System32\");
            systemPrefixes.Add(winDir + @"\SysWOW64\");
            systemPrefixes.Add(winDir + @"\SystemApps\");
            systemPrefixes.Add(winDir + @"\ImmersiveControlPanel\");
            systemPrefixes.Add(winDir + @"\WinSxS\");
            systemPrefixes.Add(winDir + @"\servicing\");
            systemPrefixes.Add(winDir + @"\explorer.exe");
        }

        return systemPrefixes.Any(prefix =>
            normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(normalized, prefix.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
    }

    public bool IsProtectedFromReverseBlock(string appName, bool protectSteamCore = true) =>
        IsProtectedFromReverseBlock(appName, protectSteamCore, processPath: null);

    public bool IsProtectedFromReverseBlock(string appName, bool protectSteamCore, string? processPath)
    {
        if (string.IsNullOrWhiteSpace(appName)) return true;
        var file = Path.GetFileName(appName.Trim());
        if (ProtectedSelfProgramNames.Contains(file) ||
            CriticalSystemProcessNames.Contains(file) ||
            VpnAndNetworkProcessNames.Contains(file))
        {
            return true;
        }

        if (IsProtectedSystemDirectoryPath(processPath))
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
