using System.Text.RegularExpressions;
using ActivityBlocker.Core.Models;

namespace ActivityBlocker.Core.Services;

public sealed class TimelineBucketResult
{
    public string Key { get; init; } = string.Empty;
    public DateOnly Date { get; init; }
    public string Label { get; init; } = string.Empty;
    public string SubLabel { get; init; } = string.Empty;
    public double TotalSeconds { get; init; }
    public Dictionary<AppCategory, double> ByCategory { get; init; } = new();
    public bool IsSelectedDay { get; init; }
}

public sealed class CategoryShareResult
{
    public AppCategory Category { get; init; }
    public double Seconds { get; init; }
    public double Percentage { get; init; }
}

public sealed class AggregatedAppResult
{
    public string App { get; init; } = string.Empty;
    public AppCategory Category { get; init; }
    public bool IsBrowser { get; init; }
    public double Seconds { get; set; }
    public double Percentage { get; set; }
    public string? LastTitle { get; set; }
}

public sealed class AggregatedWebsiteResult
{
    public string Site { get; init; } = string.Empty;
    public string Browser { get; set; } = string.Empty;
    public double Seconds { get; set; }
    public double Percentage { get; set; }
    public string? LastTitle { get; set; }
}

public sealed class AggregatedStatisticsResult
{
    public StatsRangeMode Range { get; init; }
    public DateOnly AnchorDate { get; init; }
    public DateOnly PeriodStart { get; init; }
    public DateOnly PeriodEnd { get; init; }
    public double TotalSeconds { get; init; }
    public int ActiveDaysCount { get; init; }
    public double AveragePerActiveDaySeconds { get; init; }
    public int? ComparisonDeltaPercent { get; init; }
    public int PeakHourIndex { get; init; }
    public List<TimelineBucketResult> Timeline { get; init; } = new();
    public List<CategoryShareResult> Categories { get; init; } = new();
    public List<AggregatedAppResult> Apps { get; init; } = new();
    public List<AggregatedWebsiteResult> Websites { get; init; } = new();
}

public sealed class UsageStatisticsService
{
    private static readonly HashSet<string> BrowserProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome.exe",
        "msedge.exe",
        "firefox.exe",
        "brave.exe",
        "opera.exe",
        "opera_gx.exe",
        "vivaldi.exe",
        "arc.exe",
        "waterfox.exe",
        "iexplore.exe"
    };

    private static readonly (Regex Pattern, string Domain)[] KnownWebsites =
    {
        (new Regex(@"\byoutube\b|youtube\.com|youtu\.be", RegexOptions.IgnoreCase | RegexOptions.Compiled), "youtube.com"),
        (new Regex(@"\btelegram\b|web\.telegram\.org|\bt\.me\b|telegram\.org", RegexOptions.IgnoreCase | RegexOptions.Compiled), "telegram.org"),
        (new Regex(@"\breddit\b|reddit\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "reddit.com"),
        (new Regex(@"\bgithub\b|github\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "github.com"),
        (new Regex(@"\bdiscord\b|discord\.com|discordapp\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "discord.com"),
        (new Regex(@"\btwitch\b|twitch\.tv", RegexOptions.IgnoreCase | RegexOptions.Compiled), "twitch.tv"),
        (new Regex(@"\bnetflix\b|netflix\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "netflix.com"),
        (new Regex(@"\bx\.com\b|\btwitter\b|twitter\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "x.com"),
        (new Regex(@"\binstagram\b|instagram\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "instagram.com"),
        (new Regex(@"\btiktok\b|tiktok\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "tiktok.com"),
        (new Regex(@"\bwhatsapp\b|web\.whatsapp\.com|whatsapp\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "whatsapp.com"),
        (new Regex(@"\bspotify\b|open\.spotify\.com|spotify\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "spotify.com"),
        (new Regex(@"\bfacebook\b|facebook\.com|fb\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "facebook.com"),
        (new Regex(@"\bvk\.com\b|\bvkontakte\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "vk.com"),
        (new Regex(@"\bstack overflow\b|stackoverflow\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "stackoverflow.com"),
        (new Regex(@"\bwikipedia\b|wikipedia\.org", RegexOptions.IgnoreCase | RegexOptions.Compiled), "wikipedia.org"),
        (new Regex(@"\bhacker news\b|news\.ycombinator\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "news.ycombinator.com"),
        (new Regex(@"\bgoogle docs\b|docs\.google\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "docs.google.com"),
        (new Regex(@"\bfigma\b|figma\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "figma.com"),
        (new Regex(@"\bnotion\b|notion\.so|notion\.site", RegexOptions.IgnoreCase | RegexOptions.Compiled), "notion.so"),
        (new Regex(@"\broblox\b|roblox\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "roblox.com"),
        (new Regex(@"\bpinterest\b|pinterest\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "pinterest.com"),
        (new Regex(@"\blinkedin\b|linkedin\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "linkedin.com"),
        (new Regex(@"\bgmail\b|mail\.google\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "mail.google.com"),
        (new Regex(@"\bchatgpt\b|chatgpt\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled), "chatgpt.com")
    };

    private static readonly Regex GenericDomainRegex = new(
        @"\b([a-z0-9-]+\.(?:com|org|net|io|dev|tv|ai|gg|ru|de|fr|jp|co\.uk|me|so|tv))\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex BrowserSuffixRegex = new(
        @"\s*[-–—|]\s*(Google Chrome|Microsoft Edge|Mozilla Firefox|Brave|Opera(?: GX)?|Vivaldi|Arc|Waterfox).*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool IsBrowserProcess(string? appName)
    {
        if (string.IsNullOrWhiteSpace(appName)) return false;
        return BrowserProcesses.Contains(Path.GetFileName(appName.Trim()));
    }

    public static AppCategory ClassifyAppCategory(string? appName)
    {
        var lower = Path.GetFileName((appName ?? string.Empty).Trim()).ToLowerInvariant();
        if (IsBrowserProcess(lower)) return AppCategory.Browser;

        if (lower.Contains("steam") || lower.Contains("epic") || lower.Contains("riot") ||
            lower.Contains("valorant") || lower.Contains("minecraft") || lower.Contains("roblox") ||
            lower.Contains("battle.net") || lower.Contains("game"))
        {
            return AppCategory.Games;
        }

        if (lower.Contains("discord") || lower.Contains("telegram") || lower.Contains("slack") ||
            lower.Contains("teams") || lower.Contains("whatsapp") || lower.Contains("zoom"))
        {
            return AppCategory.Social;
        }

        if (lower.Contains("code") || lower.Contains("cursor") || lower.Contains("obsidian") ||
            lower.Contains("notion") || lower.Contains("anki") || lower.Contains("winword") ||
            lower.Contains("excel") || lower.Contains("devenv") || lower.Contains("rider") ||
            lower.Contains("figma"))
        {
            return AppCategory.Work;
        }

        if (lower.Contains("spotify") || lower.Contains("vlc") || lower.Contains("netflix") ||
            lower.Contains("obs"))
        {
            return AppCategory.Media;
        }

        return AppCategory.Other;
    }

    public static string? NormalizeDomainFromUrl(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return null;
        }

        var trimmed = rawUrl.Trim();
        if (trimmed.Contains(' '))
        {
            return null;
        }

        var lower = trimmed.ToLowerInvariant();
        if (lower.StartsWith("about:", StringComparison.Ordinal) ||
            lower.StartsWith("chrome:", StringComparison.Ordinal) ||
            lower.StartsWith("edge:", StringComparison.Ordinal) ||
            lower.StartsWith("brave:", StringComparison.Ordinal) ||
            lower.StartsWith("opera:", StringComparison.Ordinal) ||
            lower.StartsWith("vivaldi:", StringComparison.Ordinal) ||
            lower.StartsWith("arc:", StringComparison.Ordinal) ||
            lower.StartsWith("moz-extension:", StringComparison.Ordinal) ||
            lower.StartsWith("chrome-extension:", StringComparison.Ordinal) ||
            lower.StartsWith("file:", StringComparison.Ordinal) ||
            lower.StartsWith("javascript:", StringComparison.Ordinal) ||
            lower.StartsWith("data:", StringComparison.Ordinal))
        {
            return null;
        }

        var candidate = trimmed.Contains("://", StringComparison.Ordinal)
            ? trimmed
            : $"https://{trimmed}";

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var host = uri.Host.ToLowerInvariant().TrimEnd('.');
        if (string.IsNullOrWhiteSpace(host) || (!host.Contains('.') && host != "localhost"))
        {
            return null;
        }

        if (host.StartsWith("www.", StringComparison.Ordinal))
        {
            host = host[4..];
        }

        return host switch
        {
            "web.telegram.org" or "t.me" or "telegram.me" => "telegram.org",
            "youtu.be" or "m.youtube.com" or "music.youtube.com" => "youtube.com",
            "old.reddit.com" or "new.reddit.com" or "np.reddit.com" or "m.reddit.com" => "reddit.com",
            "twitter.com" or "mobile.twitter.com" or "m.twitter.com" => "x.com",
            "web.whatsapp.com" => "whatsapp.com",
            "open.spotify.com" => "spotify.com",
            "ptb.discord.com" or "canary.discord.com" or "discordapp.com" => "discord.com",
            "fb.com" or "m.facebook.com" => "facebook.com",
            "m.vk.com" => "vk.com",
            "notion.site" => "notion.so",
            _ => host.StartsWith("m.", StringComparison.Ordinal) && host.Count(c => c == '.') >= 2
                ? host[2..]
                : host
        };
    }

    public static string? ExtractWebsiteFromTitle(
        string? appName,
        string? windowTitle,
        string? activeUrl = null)
    {
        if (!IsBrowserProcess(appName))
        {
            return null;
        }

        var urlDomain = NormalizeDomainFromUrl(activeUrl);
        if (!string.IsNullOrWhiteSpace(urlDomain))
        {
            return urlDomain;
        }

        if (string.IsNullOrWhiteSpace(windowTitle))
        {
            return null;
        }

        var raw = windowTitle.Trim();
        foreach (var (pattern, domain) in KnownWebsites)
        {
            if (pattern.IsMatch(raw))
            {
                return domain;
            }
        }

        var domainMatch = GenericDomainRegex.Match(raw);
        if (domainMatch.Success)
        {
            return domainMatch.Groups[1].Value.ToLowerInvariant();
        }

        var cleaned = BrowserSuffixRegex.Replace(raw, string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return null;
        }

        var segments = cleaned
            .Split(new[] { " - ", " – ", " — ", " | " }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (segments.Length == 0)
        {
            return null;
        }

        var tail = segments[^1];
        return tail.Length > 36 ? $"{tail[..35]}…" : tail;
    }

    public static void RecordUsageTick(
        PersistedAppState state,
        string appName,
        string? windowTitle,
        DateTime localNow,
        double secondsIncrement = 1.0,
        string? activeUrl = null)
    {
        if (string.IsNullOrWhiteSpace(appName)) return;
        state.DailyHistory ??= new Dictionary<string, DailyUsageSnapshot>(StringComparer.Ordinal);

        var dateKey = localNow.ToString("yyyy-MM-dd");
        if (!state.DailyHistory.TryGetValue(dateKey, out var snap))
        {
            snap = new DailyUsageSnapshot { Date = dateKey };
            state.DailyHistory[dateKey] = snap;
        }

        if (snap.HourlySeconds is null || snap.HourlySeconds.Length != 24)
        {
            var resized = new double[24];
            if (snap.HourlySeconds is not null)
            {
                Array.Copy(snap.HourlySeconds, resized, Math.Min(24, snap.HourlySeconds.Length));
            }
            snap.HourlySeconds = resized;
        }

        snap.Apps ??= new Dictionary<string, DailyAppStat>(StringComparer.OrdinalIgnoreCase);
        snap.Websites ??= new Dictionary<string, DailyWebsiteStat>(StringComparer.OrdinalIgnoreCase);

        var hour = Math.Clamp(localNow.Hour, 0, 23);
        snap.TotalSeconds += secondsIncrement;
        snap.HourlySeconds[hour] += secondsIncrement;

        if (!snap.Apps.TryGetValue(appName, out var appStat))
        {
            appStat = new DailyAppStat
            {
                App = appName,
                Category = ClassifyAppCategory(appName)
            };
            snap.Apps[appName] = appStat;
        }
        appStat.Seconds += secondsIncrement;
        if (!string.IsNullOrWhiteSpace(windowTitle))
        {
            appStat.LastTitle = windowTitle;
        }

        var site = ExtractWebsiteFromTitle(appName, windowTitle, activeUrl);
        if (!string.IsNullOrWhiteSpace(site))
        {
            if (!snap.Websites.TryGetValue(site, out var siteStat))
            {
                siteStat = new DailyWebsiteStat
                {
                    Site = site,
                    Browser = appName
                };
                snap.Websites[site] = siteStat;
            }
            siteStat.Browser = appName;
            siteStat.Seconds += secondsIncrement;
            if (!string.IsNullOrWhiteSpace(windowTitle))
            {
                siteStat.LastTitle = windowTitle;
            }
            else if (!string.IsNullOrWhiteSpace(activeUrl))
            {
                siteStat.LastTitle = activeUrl;
            }
        }
    }

    public static (DateOnly Start, DateOnly End, List<DateOnly> Dates) GetPeriodDateBounds(
        StatsRangeMode range,
        DateOnly anchorDate)
    {
        if (range == StatsRangeMode.Day)
        {
            return (anchorDate, anchorDate, new List<DateOnly> { anchorDate });
        }

        if (range == StatsRangeMode.Week)
        {
            var diff = anchorDate.DayOfWeek == DayOfWeek.Sunday ? -6 : 1 - (int)anchorDate.DayOfWeek;
            var monday = anchorDate.AddDays(diff);
            var dates = Enumerable.Range(0, 7).Select(i => monday.AddDays(i)).ToList();
            return (monday, dates[^1], dates);
        }

        var start = new DateOnly(anchorDate.Year, anchorDate.Month, 1);
        var daysInMonth = DateTime.DaysInMonth(anchorDate.Year, anchorDate.Month);
        var monthDates = Enumerable.Range(0, daysInMonth).Select(i => start.AddDays(i)).ToList();
        return (start, monthDates[^1], monthDates);
    }

    public static DateOnly ShiftAnchorDate(DateOnly anchorDate, StatsRangeMode range, int direction) =>
        range switch
        {
            StatsRangeMode.Day => anchorDate.AddDays(direction),
            StatsRangeMode.Week => anchorDate.AddDays(direction * 7),
            StatsRangeMode.Month => anchorDate.AddMonths(direction),
            _ => anchorDate.AddDays(direction)
        };

    public AggregatedStatisticsResult Aggregate(
        IReadOnlyDictionary<string, DailyUsageSnapshot>? dailyHistory,
        StatsRangeMode range,
        DateOnly anchorDate,
        IReadOnlyList<string>? dayNames = null)
    {
        var days = dayNames is { Count: 7 }
            ? dayNames
            : new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

        var (start, end, dates) = GetPeriodDateBounds(range, anchorDate);
        var catTotals = CreateEmptyCategoryMap();
        var appTotals = new Dictionary<string, AggregatedAppResult>(StringComparer.OrdinalIgnoreCase);
        var siteTotals = new Dictionary<string, AggregatedWebsiteResult>(StringComparer.OrdinalIgnoreCase);
        var hourlyTotals = new double[24];

        double totalSeconds = 0;
        var activeDays = 0;

        foreach (var d in dates)
        {
            var key = d.ToString("yyyy-MM-dd");
            if (dailyHistory is null || !dailyHistory.TryGetValue(key, out var snap) || snap.TotalSeconds <= 0)
            {
                continue;
            }

            activeDays++;
            totalSeconds += snap.TotalSeconds;

            if (snap.HourlySeconds is not null)
            {
                for (var h = 0; h < Math.Min(24, snap.HourlySeconds.Length); h++)
                {
                    hourlyTotals[h] += snap.HourlySeconds[h];
                }
            }

            foreach (var appEntry in (snap.Apps ?? new Dictionary<string, DailyAppStat>()).Values)
            {
                if (appEntry.Seconds <= 0) continue;
                var cat = appEntry.Category;
                catTotals[cat] = catTotals.GetValueOrDefault(cat) + appEntry.Seconds;

                if (!appTotals.TryGetValue(appEntry.App, out var aggApp))
                {
                    aggApp = new AggregatedAppResult
                    {
                        App = appEntry.App,
                        Category = cat,
                        IsBrowser = IsBrowserProcess(appEntry.App)
                    };
                    appTotals[appEntry.App] = aggApp;
                }
                aggApp.Seconds += appEntry.Seconds;
                if (!string.IsNullOrWhiteSpace(appEntry.LastTitle))
                {
                    aggApp.LastTitle = appEntry.LastTitle;
                }
            }

            foreach (var siteEntry in (snap.Websites ?? new Dictionary<string, DailyWebsiteStat>()).Values)
            {
                if (siteEntry.Seconds <= 0) continue;
                if (!siteTotals.TryGetValue(siteEntry.Site, out var aggSite))
                {
                    aggSite = new AggregatedWebsiteResult
                    {
                        Site = siteEntry.Site,
                        Browser = siteEntry.Browser
                    };
                    siteTotals[siteEntry.Site] = aggSite;
                }
                aggSite.Seconds += siteEntry.Seconds;
                if (!string.IsNullOrWhiteSpace(siteEntry.Browser)) aggSite.Browser = siteEntry.Browser;
                if (!string.IsNullOrWhiteSpace(siteEntry.LastTitle)) aggSite.LastTitle = siteEntry.LastTitle;
            }
        }

        var timeline = new List<TimelineBucketResult>();
        if (range == StatsRangeMode.Day)
        {
            var dayKey = anchorDate.ToString("yyyy-MM-dd");
            DailyUsageSnapshot? daySnap = null;
            dailyHistory?.TryGetValue(dayKey, out daySnap);
            var hours = daySnap?.HourlySeconds is { Length: 24 }
                ? daySnap.HourlySeconds
                : new double[24];

            for (var h = 0; h < 24; h++)
            {
                var sec = hours[h];
                var byCat = CreateEmptyCategoryMap();
                if (totalSeconds > 0 && sec > 0)
                {
                    foreach (var cat in Enum.GetValues<AppCategory>())
                    {
                        byCat[cat] = Math.Round(sec * catTotals[cat] / totalSeconds);
                    }
                }

                timeline.Add(new TimelineBucketResult
                {
                    Key = $"h-{h}",
                    Date = anchorDate,
                    Label = $"{h:D2}",
                    SubLabel = $"{h:D2}:00",
                    TotalSeconds = sec,
                    ByCategory = byCat,
                    IsSelectedDay = false
                });
            }
        }
        else
        {
            foreach (var d in dates)
            {
                var key = d.ToString("yyyy-MM-dd");
                DailyUsageSnapshot? snap = null;
                dailyHistory?.TryGetValue(key, out snap);
                var byCat = CreateEmptyCategoryMap();
                if (snap?.Apps is not null)
                {
                    foreach (var a in snap.Apps.Values)
                    {
                        byCat[a.Category] = byCat.GetValueOrDefault(a.Category) + a.Seconds;
                    }
                }

                var dayIdx = d.DayOfWeek == DayOfWeek.Sunday ? 6 : (int)d.DayOfWeek - 1;
                timeline.Add(new TimelineBucketResult
                {
                    Key = key,
                    Date = d,
                    Label = range == StatsRangeMode.Week ? days[dayIdx] : d.Day.ToString(),
                    SubLabel = key,
                    TotalSeconds = snap?.TotalSeconds ?? 0,
                    ByCategory = byCat,
                    IsSelectedDay = d == anchorDate
                });
            }
        }

        var prevAnchor = ShiftAnchorDate(anchorDate, range, -1);
        var (_, _, prevDates) = GetPeriodDateBounds(range, prevAnchor);
        double prevTotalSeconds = 0;
        if (dailyHistory is not null)
        {
            foreach (var pd in prevDates)
            {
                if (dailyHistory.TryGetValue(pd.ToString("yyyy-MM-dd"), out var pSnap))
                {
                    prevTotalSeconds += pSnap.TotalSeconds;
                }
            }
        }

        int? comparisonDelta = prevTotalSeconds > 0
            ? (int)Math.Round((totalSeconds - prevTotalSeconds) / prevTotalSeconds * 100.0)
            : null;

        var peakHour = 0;
        double peakVal = -1;
        for (var h = 0; h < 24; h++)
        {
            if (hourlyTotals[h] > peakVal)
            {
                peakVal = hourlyTotals[h];
                peakHour = h;
            }
        }

        var rankedApps = appTotals.Values
            .OrderByDescending(a => a.Seconds)
            .ToList();
        foreach (var a in rankedApps)
        {
            a.Percentage = totalSeconds > 0 ? Math.Round(a.Seconds / totalSeconds * 1000.0) / 10.0 : 0;
        }

        var totalSiteSeconds = siteTotals.Values.Sum(s => s.Seconds);
        var rankedSites = siteTotals.Values
            .OrderByDescending(s => s.Seconds)
            .ToList();
        foreach (var s in rankedSites)
        {
            s.Percentage = totalSiteSeconds > 0 ? Math.Round(s.Seconds / totalSiteSeconds * 1000.0) / 10.0 : 0;
        }

        var rankedCategories = Enum.GetValues<AppCategory>()
            .Select(cat => new CategoryShareResult
            {
                Category = cat,
                Seconds = catTotals[cat],
                Percentage = totalSeconds > 0 ? Math.Round(catTotals[cat] / totalSeconds * 1000.0) / 10.0 : 0
            })
            .Where(c => c.Seconds > 0)
            .OrderByDescending(c => c.Seconds)
            .ToList();

        return new AggregatedStatisticsResult
        {
            Range = range,
            AnchorDate = anchorDate,
            PeriodStart = start,
            PeriodEnd = end,
            TotalSeconds = totalSeconds,
            ActiveDaysCount = activeDays,
            AveragePerActiveDaySeconds = activeDays > 0 ? Math.Round(totalSeconds / activeDays) : 0,
            ComparisonDeltaPercent = comparisonDelta,
            PeakHourIndex = peakHour,
            Timeline = timeline,
            Categories = rankedCategories,
            Apps = rankedApps,
            Websites = rankedSites
        };
    }

    private static Dictionary<AppCategory, double> CreateEmptyCategoryMap()
    {
        var map = new Dictionary<AppCategory, double>();
        foreach (var cat in Enum.GetValues<AppCategory>())
        {
            map[cat] = 0;
        }
        return map;
    }
}
