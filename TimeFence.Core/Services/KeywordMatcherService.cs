using TimeFence.Core.Models;

namespace TimeFence.Core.Services;

public sealed class KeywordMatcherService
{
    public static readonly HashSet<string> ProtectedSelfProgramNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "TimeFence.exe",
        "TimeFence.WinUI.exe",
        "TimeFence.Watchdog.exe"
    };

    public bool IsProtectedSelfProgram(string appName)
    {
        if (string.IsNullOrWhiteSpace(appName)) return false;
        return ProtectedSelfProgramNames.Contains(Path.GetFileName(appName.Trim()));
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
        var fallbackWindowSite = string.IsNullOrWhiteSpace(activeUrl) && !string.IsNullOrWhiteSpace(windowTitle)
            ? UsageStatisticsService.ExtractWebsiteFromTitle("msedge.exe", windowTitle)
            : null;

        List<string>? additionalList = null;
        List<string>? additionalSites = null;
        if (additionalTargets is not null)
        {
            foreach (var target in additionalTargets)
            {
                if (string.IsNullOrEmpty(target)) continue;
                additionalList ??= new List<string>();
                additionalList.Add(target);

                var site = UsageStatisticsService.ExtractWebsiteFromTitle("msedge.exe", target);
                if (!string.IsNullOrEmpty(site))
                {
                    additionalSites ??= new List<string>();
                    additionalSites.Add(site);
                }
            }
        }

        var hasMatch = config.Keywords.Any(rawKw =>
        {
            if (string.IsNullOrWhiteSpace(rawKw)) return false;

            foreach (var kw in GetKeywordMatchVariants(rawKw))
            {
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

                if (!string.IsNullOrEmpty(fallbackWindowSite) && fallbackWindowSite.Contains(kw, comparison))
                {
                    return true;
                }

                if (additionalList is not null)
                {
                    foreach (var target in additionalList)
                    {
                        if (target.Contains(kw, comparison))
                        {
                            return true;
                        }
                    }
                }

                if (additionalSites is not null)
                {
                    foreach (var site in additionalSites)
                    {
                        if (site.Contains(kw, comparison))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        });

        return config.ReverseMatching ? !hasMatch : hasMatch;
    }

    private static IEnumerable<string> GetKeywordMatchVariants(string rawKeyword)
    {
        var trimmed = rawKeyword.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            yield break;
        }

        yield return trimmed;

        if (!trimmed.Contains(' '))
        {
            var candidate = trimmed;
            var changed = false;

            if (candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                candidate = candidate[8..];
                changed = true;
            }
            else if (candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                candidate = candidate[7..];
                changed = true;
            }

            if (candidate.StartsWith("www.", StringComparison.OrdinalIgnoreCase) && candidate.Length > 4)
            {
                if (changed && !string.Equals(candidate, trimmed, StringComparison.Ordinal))
                {
                    var noTrailingBeforeWww = candidate.TrimEnd('/');
                    if (!string.IsNullOrEmpty(noTrailingBeforeWww) &&
                        !string.Equals(noTrailingBeforeWww, trimmed, StringComparison.Ordinal))
                    {
                        yield return noTrailingBeforeWww;
                    }
                }

                candidate = candidate[4..];
                changed = true;
            }

            var noTrailing = candidate.TrimEnd('/');
            if (noTrailing.Length != candidate.Length && !string.IsNullOrEmpty(noTrailing))
            {
                candidate = noTrailing;
                changed = true;
            }

            if (changed &&
                !string.IsNullOrEmpty(candidate) &&
                !string.Equals(candidate, trimmed, StringComparison.Ordinal))
            {
                yield return candidate;
            }
        }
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
        BackgroundDetectionConfig? backgroundConfig)
    {
        var tags = new List<string>();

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
