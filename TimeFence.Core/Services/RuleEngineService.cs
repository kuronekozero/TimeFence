using System.Globalization;
using TimeFence.Core.Models;

namespace TimeFence.Core.Services;

public sealed record ActiveWindowSnapshotLite(
    string ProcessName,
    int ProcessId,
    string WindowTitle,
    nint Hwnd,
    string? ActiveUrl = null,
    IReadOnlyList<string>? OpenTabTitles = null,
    string? ProcessPath = null);

public sealed record EnforcementDecision(
    HashSet<string> CloseWholeProcessApps,
    Dictionary<string, HashSet<nint>> CloseSpecificWindowsByApp);

public enum DailyResetEvaluationResult
{
    NoAction,
    BaselineInitialized,
    ResetApplied
}

public sealed class RuleEngineService
{
    private readonly KeywordMatcherService _keywordMatcher;
    private readonly ScheduleEvaluatorService _scheduleEvaluator;

    public RuleEngineService(
        KeywordMatcherService keywordMatcher,
        ScheduleEvaluatorService scheduleEvaluator)
    {
        _keywordMatcher = keywordMatcher;
        _scheduleEvaluator = scheduleEvaluator;
    }

    public static HashSet<string> ResolveTimerTargetApps(
        AppTimer timer,
        IReadOnlyDictionary<string, AppGroup>? groups)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (timer.TargetType == TimerTargetType.Group &&
            !string.IsNullOrWhiteSpace(timer.GroupId) &&
            groups is not null &&
            groups.TryGetValue(timer.GroupId, out var group))
        {
            foreach (var app in group.AppNames)
            {
                if (!string.IsNullOrWhiteSpace(app))
                {
                    result.Add(app.Trim());
                }
            }
            return result;
        }

        if (!string.IsNullOrWhiteSpace(timer.AppName))
        {
            result.Add(timer.AppName.Trim());
        }
        return result;
    }

    public static string GetTimerLabel(
        AppTimer timer,
        IReadOnlyDictionary<string, AppGroup>? groups)
    {
        if (timer.TargetType == TimerTargetType.Group &&
            !string.IsNullOrWhiteSpace(timer.GroupId) &&
            groups is not null &&
            groups.TryGetValue(timer.GroupId, out var group) &&
            !string.IsNullOrWhiteSpace(group.Name))
        {
            return group.Name;
        }
        return timer.AppName;
    }

    private static KeywordRuleConfig? GetEffectiveMemberKeywordRule(
        AppTimer timer,
        IReadOnlyDictionary<string, AppGroup>? groups,
        KeywordRuleConfig? timerKwRule,
        string? processName)
    {
        if (timer.TargetType == TimerTargetType.Group &&
            !string.IsNullOrWhiteSpace(timer.GroupId) &&
            !string.IsNullOrWhiteSpace(processName) &&
            groups is not null &&
            groups.TryGetValue(timer.GroupId, out var group) &&
            group.MemberKeywordRules is { Count: > 0 })
        {
            var trimmed = processName.Trim();
            foreach (var (appKey, rule) in group.MemberKeywordRules)
            {
                if (string.Equals(appKey.Trim(), trimmed, StringComparison.OrdinalIgnoreCase) &&
                    rule is { Enabled: true })
                {
                    return rule;
                }
            }
        }
        return timerKwRule;
    }

    public bool ShouldIncrementTimerOnTick(
        AppTimer timer,
        IReadOnlyDictionary<string, AppGroup>? groups,
        KeywordRuleConfig? kwRule,
        BackgroundDetectionConfig? bgRule,
        ActiveWindowSnapshotLite? foreground,
        IReadOnlyList<ActiveWindowSnapshotLite> allWindows,
        bool isAfk,
        ISet<string> explicitlyBlockedApps)
    {
        if (isAfk)
        {
            return false;
        }

        var targetApps = ResolveTimerTargetApps(timer, groups);
        if (targetApps.Count == 0)
        {
            return false;
        }

        // Standard app or group timer:
        // Group timers increment at most ONCE per tick even if several member apps or windows run concurrently.
        if (bgRule?.Enabled == true)
        {
            return allWindows.Any(w =>
                targetApps.Contains(w.ProcessName) &&
                !explicitlyBlockedApps.Contains(w.ProcessName) &&
                _keywordMatcher.ShouldTrackTimer(
                    GetEffectiveMemberKeywordRule(timer, groups, kwRule, w.ProcessName),
                    w.WindowTitle,
                    w.ActiveUrl,
                    w.OpenTabTitles));
        }

        if (foreground is null || !targetApps.Contains(foreground.ProcessName))
        {
            return false;
        }

        if (explicitlyBlockedApps.Contains(foreground.ProcessName))
        {
            return false;
        }

        var effFgKw = GetEffectiveMemberKeywordRule(timer, groups, kwRule, foreground.ProcessName);
        return _keywordMatcher.ShouldTrackTimer(
            effFgKw,
            foreground.WindowTitle,
            foreground.ActiveUrl,
            additionalTargets: null);
    }

    public double CalculatePreviousUsageSeconds(
        PersistedAppState state,
        DateOnly today,
        TimerTargetType targetType,
        string? appName,
        string? groupId,
        KeywordRuleConfig? keywordRule)
    {
        var todayKey = today.ToString("yyyy-MM-dd");
        DailyUsageSnapshot? todaySnap = null;
        state.DailyHistory?.TryGetValue(todayKey, out todaySnap);

        if (targetType == TimerTargetType.Group)
        {
            if (string.IsNullOrWhiteSpace(groupId) ||
                state.Groups is null ||
                !state.Groups.TryGetValue(groupId, out var group))
            {
                return 0;
            }

            double totalGroupSeconds = 0;
            foreach (var memberApp in group.AppNames
                         .Where(a => !string.IsNullOrWhiteSpace(a))
                         .Select(a => a.Trim())
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                KeywordRuleConfig? memberKw = null;
                if (group.MemberKeywordRules is { Count: > 0 })
                {
                    foreach (var (key, rule) in group.MemberKeywordRules)
                    {
                        if (string.Equals(key.Trim(), memberApp, StringComparison.OrdinalIgnoreCase) &&
                            rule is { Enabled: true })
                        {
                            memberKw = rule;
                            break;
                        }
                    }
                }

                totalGroupSeconds += CalculatePreviousAppUsageSeconds(
                    state,
                    today,
                    todaySnap,
                    memberApp,
                    memberKw);
            }

            return totalGroupSeconds;
        }

        if (string.IsNullOrWhiteSpace(appName))
        {
            return 0;
        }

        return CalculatePreviousAppUsageSeconds(
            state,
            today,
            todaySnap,
            appName.Trim(),
            keywordRule);
    }

    private double CalculatePreviousAppUsageSeconds(
        PersistedAppState state,
        DateOnly today,
        DailyUsageSnapshot? todaySnap,
        string appName,
        KeywordRuleConfig? keywordRule)
    {
        double todayAppSeconds = 0;
        if (todaySnap?.Apps is not null)
        {
            foreach (var appEntry in todaySnap.Apps.Values)
            {
                if (string.Equals(appEntry.App, appName, StringComparison.OrdinalIgnoreCase))
                {
                    todayAppSeconds += Math.Max(0, appEntry.Seconds);
                }
            }
        }
        else if (state.AppUsage is not null &&
                 state.AppUsage.TryGetValue(appName, out var appRec) &&
                 DateOnly.FromDateTime(appRec.LastUsed.LocalDateTime) == today)
        {
            todayAppSeconds = Math.Max(0, appRec.TotalSeconds);
        }

        var hasActiveKeywords = ScheduleEvaluatorService.HasActiveKeywords(keywordRule);
        if (!hasActiveKeywords)
        {
            return todayAppSeconds;
        }

        if (!UsageStatisticsService.IsBrowserProcess(appName))
        {
            // Non-browser apps do not store per-window-title usage history, so avoid counting unrelated whole-app time.
            return 0;
        }

        var positiveRule = new KeywordRuleConfig
        {
            Enabled = true,
            ReverseMatching = false,
            CaseSensitive = keywordRule!.CaseSensitive,
            BlockMode = keywordRule.BlockMode,
            Keywords = keywordRule.ReverseMatching
                ? (keywordRule.Keywords ?? new List<string>())
                    .Concat(keywordRule.ExcludeKeywords ?? new List<string>())
                    .ToList()
                : (keywordRule.Keywords ?? new List<string>()),
            ExcludeKeywords = keywordRule.ReverseMatching
                ? new List<string>()
                : (keywordRule.ExcludeKeywords ?? new List<string>())
        };

        double matchingSiteSeconds = 0;
        if (todaySnap?.Websites is not null)
        {
            foreach (var siteEntry in todaySnap.Websites.Values)
            {
                if (siteEntry.Seconds <= 0)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(siteEntry.Browser) &&
                    !string.Equals(siteEntry.Browser, appName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var simulatedUrl = !string.IsNullOrWhiteSpace(siteEntry.Site) &&
                                   siteEntry.Site.Contains('.', StringComparison.Ordinal) &&
                                   !siteEntry.Site.Contains(' ')
                    ? $"https://{siteEntry.Site}"
                    : siteEntry.Site;

                if (_keywordMatcher.ShouldTrackTimer(
                        positiveRule,
                        siteEntry.LastTitle ?? siteEntry.Site,
                        simulatedUrl))
                {
                    matchingSiteSeconds += siteEntry.Seconds;
                }
            }
        }

        matchingSiteSeconds = Math.Min(todayAppSeconds, matchingSiteSeconds);
        return keywordRule.ReverseMatching
            ? Math.Max(0, todayAppSeconds - matchingSiteSeconds)
            : matchingSiteSeconds;
    }

    public EnforcementDecision EvaluateEnforcement(
        PersistedAppState state,
        DateTime localNow,
        IReadOnlyList<ActiveWindowSnapshotLite> allWindows,
        ISet<string> scheduledLimitExceededApps)
    {
        var today = DateOnly.FromDateTime(localNow);
        var closeWholeApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var closeSpecificWindows = new Dictionary<string, HashSet<nint>>(StringComparer.OrdinalIgnoreCase);

        // 1. Scheduled full-block windows (supporting both whole-app targets and per-app / group-member keyword rules)
        foreach (var sched in _scheduleEvaluator.GetActiveBlocksAt(state.Schedules, localNow))
        {
            if (sched.RuleMode != ScheduleRuleMode.FullBlock)
            {
                continue;
            }

            foreach (var target in _scheduleEvaluator.ResolveScheduleTargetRules(sched, state.Groups))
            {
                if (_keywordMatcher.IsProtectedSelfProgram(target.AppName)) continue;

                if (!ScheduleEvaluatorService.HasActiveKeywords(target.KeywordRule))
                {
                    closeWholeApps.Add(target.AppName);
                    continue;
                }

                var kwRule = target.KeywordRule!;
                foreach (var w in allWindows.Where(win => string.Equals(win.ProcessName, target.AppName, StringComparison.OrdinalIgnoreCase)))
                {
                    // On an immediate FullBlock schedule window, keyword matching ALWAYS gates enforcement first
                    // (both normal matching and ReverseMatching), then BlockMode determines whether a match closes the whole app or just that window.
                    if (_keywordMatcher.ShouldTrackTimer(kwRule, w.WindowTitle, w.ActiveUrl, additionalTargets: null))
                    {
                        if (kwRule.BlockMode == KeywordBlockMode.KeywordOnly)
                        {
                            AddSpecificWindow(closeSpecificWindows, w.ProcessName, w.Hwnd);
                        }
                        else
                        {
                            closeWholeApps.Add(target.AppName);
                        }
                    }
                }
            }
        }

        // 2. Exceeded time-limit schedules (keyword-aware from persisted ScheduleLimitUsage plus direct overrides)
        foreach (var sched in _scheduleEvaluator.GetActiveTimeLimitBlocksAt(state.Schedules, localNow))
        {
            foreach (var target in _scheduleEvaluator.ResolveScheduleTargetRules(sched, state.Groups))
            {
                if (_keywordMatcher.IsProtectedSelfProgram(target.AppName)) continue;

                var key = ScheduleEvaluatorService.BuildScheduleUsageKey(sched.Id, target.AppName);
                if (!state.ScheduleLimitUsage.TryGetValue(key, out var schedUsage) ||
                    schedUsage.TotalSeconds < sched.TimeLimitSeconds)
                {
                    continue;
                }

                if (!ScheduleEvaluatorService.HasActiveKeywords(target.KeywordRule) ||
                    target.KeywordRule!.BlockMode != KeywordBlockMode.KeywordOnly)
                {
                    closeWholeApps.Add(target.AppName);
                }
                else
                {
                    foreach (var w in allWindows.Where(win => string.Equals(win.ProcessName, target.AppName, StringComparison.OrdinalIgnoreCase)))
                    {
                        if (_keywordMatcher.ShouldBlockApplicationNow(target.KeywordRule, w.WindowTitle, w.ActiveUrl, additionalTargets: null))
                        {
                            AddSpecificWindow(closeSpecificWindows, w.ProcessName, w.Hwnd);
                        }
                    }
                }
            }
        }

        foreach (var app in scheduledLimitExceededApps)
        {
            if (!_keywordMatcher.IsProtectedSelfProgram(app))
            {
                closeWholeApps.Add(app);
            }
        }

        // 3. Exhausted active limits (App or Group)
        foreach (var timer in state.Timers.Values)
        {
            if (!_scheduleEvaluator.IsTimerActiveOnDate(timer, today))
            {
                continue;
            }

            state.TimerUsage.TryGetValue(timer.Id, out var usage);
            var used = usage?.TotalSeconds ?? 0;
            var isExhausted = state.BlockedForToday.ContainsKey(timer.Id) ||
                              used >= timer.LimitSeconds;

            if (!isExhausted)
            {
                continue;
            }

            var targetApps = ResolveTimerTargetApps(timer, state.Groups);
            state.KeywordRulesByTimer.TryGetValue(timer.Id, out var kwRule);
            state.BackgroundConfigsByTimer.TryGetValue(timer.Id, out var bgRule);

            foreach (var app in targetApps)
            {
                if (_keywordMatcher.IsProtectedSelfProgram(app)) continue;

                var effKw = GetEffectiveMemberKeywordRule(timer, state.Groups, kwRule, app);
                if (effKw?.BlockMode != KeywordBlockMode.KeywordOnly)
                {
                    closeWholeApps.Add(app);
                }
                else
                {
                    var includeTabs = bgRule?.Enabled == true;
                    foreach (var w in allWindows.Where(win => string.Equals(win.ProcessName, app, StringComparison.OrdinalIgnoreCase)))
                    {
                        var shouldBlockWin = _keywordMatcher.ShouldBlockApplicationNow(
                            effKw,
                            w.WindowTitle,
                            w.ActiveUrl,
                            includeTabs ? w.OpenTabTitles : null);

                        if (shouldBlockWin)
                        {
                            AddSpecificWindow(closeSpecificWindows, w.ProcessName, w.Hwnd);
                        }
                    }
                }
            }
        }

        return new EnforcementDecision(closeWholeApps, closeSpecificWindows);
    }

    private static void AddSpecificWindow(
        Dictionary<string, HashSet<nint>> map,
        string processName,
        nint hwnd)
    {
        if (!map.TryGetValue(processName, out var hwnds))
        {
            hwnds = new HashSet<nint>();
            map[processName] = hwnds;
        }
        hwnds.Add(hwnd);
    }

    public static bool RemoveGroupCleanly(PersistedAppState state, string groupId)
    {
        if (!state.Groups.Remove(groupId))
        {
            return false;
        }

        var groupTimerIds = state.Timers.Values
            .Where(t => t.TargetType == TimerTargetType.Group && string.Equals(t.GroupId, groupId, StringComparison.OrdinalIgnoreCase))
            .Select(t => t.Id)
            .ToList();

        foreach (var tid in groupTimerIds)
        {
            state.Timers.Remove(tid);
            state.TimerUsage.Remove(tid);
            state.KeywordRulesByTimer.Remove(tid);
            state.BackgroundConfigsByTimer.Remove(tid);
            state.BlockedForToday.Remove(tid);
        }

        for (var i = state.Schedules.Count - 1; i >= 0; i--)
        {
            var sched = state.Schedules[i];
            if (sched.GroupIds.RemoveAll(g => string.Equals(g, groupId, StringComparison.OrdinalIgnoreCase)) > 0)
            {
                if (sched.AppNames.Count == 0 && sched.GroupIds.Count == 0)
                {
                    state.Schedules.RemoveAt(i);
                }
            }
        }

        return true;
    }

    public static DateTime GetMostRecentScheduledResetBoundary(
        DateTime localNow,
        int resetHour,
        int resetMinute)
    {
        var resetTime = new TimeOnly(
            Math.Clamp(resetHour, 0, 23),
            Math.Clamp(resetMinute, 0, 59));
        var todayBoundary = DateOnly.FromDateTime(localNow).ToDateTime(resetTime);
        return localNow >= todayBoundary
            ? todayBoundary
            : DateOnly.FromDateTime(localNow).AddDays(-1).ToDateTime(resetTime);
    }

    public static bool AdjustDailyResetBaselineOnSettingsChanged(
        PersistedAppState state,
        AppSettings previous,
        AppSettings updated,
        DateTime localNow)
    {
        if (!updated.DailyResetEnabled)
        {
            return false;
        }

        var scheduleChanged =
            !previous.DailyResetEnabled ||
            previous.DailyResetHour != updated.DailyResetHour ||
            previous.DailyResetMinute != updated.DailyResetMinute;

        if (!scheduleChanged)
        {
            return false;
        }

        var today = DateOnly.FromDateTime(localNow);
        var resetTime = new TimeOnly(
            Math.Clamp(updated.DailyResetHour, 0, 23),
            Math.Clamp(updated.DailyResetMinute, 0, 59));
        var todayBoundary = today.ToDateTime(resetTime);

        if (localNow >= todayBoundary.AddMinutes(1))
        {
            state.LastDailyResetAtUtc = ToLocalDateTimeOffset(localNow).ToUniversalTime();
            state.LastDailyResetDate = today.ToString("yyyy-MM-dd");
            return true;
        }

        return false;
    }

    public static DailyResetEvaluationResult EvaluateAndApplyDailyReset(
        PersistedAppState state,
        AppSettings settings,
        DateTime localNow)
    {
        if (!settings.DailyResetEnabled)
        {
            return DailyResetEvaluationResult.NoAction;
        }

        var today = DateOnly.FromDateTime(localNow);
        var todayStr = today.ToString("yyyy-MM-dd");
        var localNowOffset = ToLocalDateTimeOffset(localNow);
        var localNowUtc = localNowOffset.ToUniversalTime();
        var mostRecentBoundaryLocal = GetMostRecentScheduledResetBoundary(
            localNow,
            settings.DailyResetHour,
            settings.DailyResetMinute);
        var mostRecentBoundaryUtc = ToLocalDateTimeOffset(mostRecentBoundaryLocal).ToUniversalTime();

        DateTimeOffset effectiveLastResetUtc;
        var migratedLegacy = false;

        if (state.LastDailyResetAtUtc is { } storedAtUtc)
        {
            effectiveLastResetUtc = storedAtUtc.ToUniversalTime();
        }
        else if (!string.IsNullOrWhiteSpace(state.LastDailyResetDate) &&
                 DateOnly.TryParseExact(
                     state.LastDailyResetDate.Trim(),
                     "yyyy-MM-dd",
                     CultureInfo.InvariantCulture,
                     DateTimeStyles.None,
                     out var legacyDate))
        {
            migratedLegacy = true;
            if (legacyDate >= today)
            {
                // Older builds stored only LastDailyResetDate = today on startup/midnight,
                // which blocked same-day reset times like 04:00 or 12:50. Anchor legacy
                // same-day stamps to 00:00 local time so missed/upcoming reset times trigger.
                effectiveLastResetUtc = ToLocalDateTimeOffset(today.ToDateTime(TimeOnly.MinValue)).ToUniversalTime();
            }
            else
            {
                var resetTime = new TimeOnly(
                    Math.Clamp(settings.DailyResetHour, 0, 23),
                    Math.Clamp(settings.DailyResetMinute, 0, 59));
                effectiveLastResetUtc = ToLocalDateTimeOffset(legacyDate.ToDateTime(resetTime)).ToUniversalTime();
            }
        }
        else
        {
            if (HasUsageFromBeforeBoundary(state, today, mostRecentBoundaryUtc))
            {
                effectiveLastResetUtc = DateTimeOffset.MinValue;
            }
            else
            {
                state.LastDailyResetAtUtc = localNowUtc;
                state.LastDailyResetDate = todayStr;
                return DailyResetEvaluationResult.BaselineInitialized;
            }
        }

        if (effectiveLastResetUtc < mostRecentBoundaryUtc)
        {
            foreach (var usage in state.TimerUsage.Values)
            {
                usage.TotalSeconds = 0;
                usage.LastUpdate = localNowUtc;
            }

            foreach (var timer in state.Timers.Values)
            {
                timer.UsageOffsetSeconds = 0;
            }

            foreach (var appRec in state.AppUsage.Values)
            {
                appRec.TotalSeconds = 0;
            }

            state.ScheduleLimitUsage.Clear();
            state.BlockedForToday.Clear();
            state.LastDailyResetAtUtc = localNowUtc;
            state.LastDailyResetDate = todayStr;
            return DailyResetEvaluationResult.ResetApplied;
        }

        if (migratedLegacy && state.LastDailyResetAtUtc is null)
        {
            state.LastDailyResetAtUtc = effectiveLastResetUtc;
        }

        return DailyResetEvaluationResult.NoAction;
    }

    private static bool HasUsageFromBeforeBoundary(
        PersistedAppState state,
        DateOnly today,
        DateTimeOffset boundaryUtc)
    {
        if (state.TimerUsage.Values.Any(u => u.TotalSeconds > 0 && u.LastUpdate.ToUniversalTime() < boundaryUtc))
        {
            return true;
        }

        if (state.ScheduleLimitUsage.Values.Any(u => u.TotalSeconds > 0 && u.LastUpdate.ToUniversalTime() < boundaryUtc))
        {
            return true;
        }

        if (state.AppUsage.Values.Any(u => u.TotalSeconds > 0 && u.LastUsed.ToUniversalTime() < boundaryUtc))
        {
            return true;
        }

        foreach (var blockValue in state.BlockedForToday.Values)
        {
            if (string.IsNullOrWhiteSpace(blockValue)) continue;

            if (DateOnly.TryParseExact(
                    blockValue.Trim(),
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var blockDate))
            {
                if (blockDate < today)
                {
                    return true;
                }
                continue;
            }

            if (DateTimeOffset.TryParse(
                    blockValue.Trim(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeLocal,
                    out var blockDto) &&
                blockDto.ToUniversalTime() < boundaryUtc)
            {
                return true;
            }
        }

        return false;
    }

    private static DateTimeOffset ToLocalDateTimeOffset(DateTime localTime)
    {
        if (localTime.Kind == DateTimeKind.Utc)
        {
            return new DateTimeOffset(localTime, TimeSpan.Zero).ToLocalTime();
        }

        var unspecified = DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified);
        return new DateTimeOffset(unspecified, TimeZoneInfo.Local.GetUtcOffset(unspecified));
    }
}
