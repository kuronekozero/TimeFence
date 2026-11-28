using ActivityBlocker.Core.Models;

namespace ActivityBlocker.Core.Services;

public sealed record ActiveWindowSnapshotLite(
    string ProcessName,
    int ProcessId,
    string WindowTitle,
    nint Hwnd,
    string? ActiveUrl = null,
    IReadOnlyList<string>? OpenTabTitles = null);

public sealed record EnforcementDecision(
    HashSet<string> CloseWholeProcessApps,
    Dictionary<string, HashSet<nint>> CloseSpecificWindowsByApp,
    bool ReverseModeActive,
    HashSet<string> ReverseAllowedApps);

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

        if (timer.ReverseMode)
        {
            // Reverse active limit counts UP whenever the user spends active foreground time
            // in ANY non-protected application outside the allowed app / group.
            if (foreground is null || string.IsNullOrWhiteSpace(foreground.ProcessName))
            {
                return false;
            }

            if (_keywordMatcher.IsProtectedFromReverseBlock(foreground.ProcessName))
            {
                return false;
            }

            if (!targetApps.Contains(foreground.ProcessName))
            {
                return true;
            }

            // If user explicitly configured a keyword rule on the allowed app or member itself,
            // non-matching titles/URLs outside the allow-rule also count as outside budget.
            var effRevKw = GetEffectiveMemberKeywordRule(timer, groups, kwRule, foreground.ProcessName);
            if (effRevKw is { Enabled: true, Keywords.Count: > 0 })
            {
                var matchesAllowedRule = _keywordMatcher.ShouldTrackTimer(
                    effRevKw,
                    foreground.WindowTitle,
                    foreground.ActiveUrl,
                    foreground.OpenTabTitles);
                return !matchesAllowedRule;
            }

            return false;
        }

        // Standard (normal) app or group timer:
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
            foreground.OpenTabTitles);
    }

    public EnforcementDecision EvaluateEnforcement(
        PersistedAppState state,
        DateTime localNow,
        IReadOnlyList<ActiveWindowSnapshotLite> allWindows,
        ISet<string> scheduledLimitExceededApps,
        bool reverseBlockingPaused)
    {
        var today = DateOnly.FromDateTime(localNow);
        var closeWholeApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var closeSpecificWindows = new Dictionary<string, HashSet<nint>>(StringComparer.OrdinalIgnoreCase);

        // 1. Normal full-block schedules (always win over any reverse allowlist)
        var normalScheduledBlocked = _scheduleEvaluator.GetAppsBlockedAt(state.Schedules, localNow, state.Groups);
        foreach (var app in normalScheduledBlocked)
        {
            if (!_keywordMatcher.IsProtectedSelfProgram(app))
            {
                closeWholeApps.Add(app);
            }
        }

        // 2. Exceeded time-limit schedules (always win over reverse allowlist)
        foreach (var app in scheduledLimitExceededApps)
        {
            if (!_keywordMatcher.IsProtectedSelfProgram(app))
            {
                closeWholeApps.Add(app);
            }
        }

        // 3. Exhausted standard (non-reverse) active limits (App or Group)
        var exhaustedReverseTimers = new List<AppTimer>();
        foreach (var timer in state.Timers.Values)
        {
            if (!_scheduleEvaluator.IsTimerActiveOnDate(timer, today))
            {
                continue;
            }

            state.TimerUsage.TryGetValue(timer.Id, out var usage);
            var used = usage?.TotalSeconds ?? 0;
            var isExhausted = state.BlockedForToday.ContainsKey(timer.Id) ||
                              (timer.TargetType == TimerTargetType.App && state.BlockedForToday.ContainsKey(timer.AppName)) ||
                              used >= timer.LimitSeconds;

            if (!isExhausted)
            {
                continue;
            }

            if (timer.ReverseMode)
            {
                exhaustedReverseTimers.Add(timer);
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
                            if (!closeSpecificWindows.TryGetValue(w.ProcessName, out var hwnds))
                            {
                                hwnds = new HashSet<nint>();
                                closeSpecificWindows[w.ProcessName] = hwnds;
                            }
                            hwnds.Add(w.Hwnd);
                        }
                    }
                }
            }
        }

        // 4. Reverse rules (active Reverse Schedules OR exhausted Reverse Active Limits)
        var activeReverseSchedules = _scheduleEvaluator.GetActiveReverseSchedulesAt(state.Schedules, localNow);
        var reverseAllowedApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var reverseModeActive = false;

        if (!reverseBlockingPaused && (activeReverseSchedules.Count > 0 || exhaustedReverseTimers.Count > 0))
        {
            reverseModeActive = true;
            foreach (var sched in activeReverseSchedules)
            {
                foreach (var app in _scheduleEvaluator.ResolveScheduleTargets(sched, state.Groups))
                {
                    reverseAllowedApps.Add(app);
                }
            }

            foreach (var revTimer in exhaustedReverseTimers)
            {
                foreach (var app in ResolveTimerTargetApps(revTimer, state.Groups))
                {
                    reverseAllowedApps.Add(app);
                }
            }

            // Explicit normal blocks ALWAYS override reverse allowlists
            foreach (var explicitlyBlocked in closeWholeApps)
            {
                reverseAllowedApps.Remove(explicitlyBlocked);
            }

            // Block any running visible user application window not permitted by active reverse rules
            foreach (var win in allWindows)
            {
                if (win.Hwnd == nint.Zero)
                {
                    // Never kill headless background OS/service helpers unless explicitly targeted by a normal block rule.
                    continue;
                }

                if (_keywordMatcher.IsProtectedFromReverseBlock(win.ProcessName, protectSteamCore: true))
                {
                    continue;
                }

                if (closeWholeApps.Contains(win.ProcessName))
                {
                    continue;
                }

                if (!reverseAllowedApps.Contains(win.ProcessName))
                {
                    closeWholeApps.Add(win.ProcessName);
                    continue;
                }

                // When allowed by an exhausted reverse timer (or group), check if per-app/member keywords restrict this window
                var allowedByRevSched = activeReverseSchedules.Any(s =>
                    _scheduleEvaluator.ResolveScheduleTargets(s, state.Groups).Contains(win.ProcessName));
                if (allowedByRevSched)
                {
                    continue;
                }

                KeywordRuleConfig? restrictingKeywordRule = null;
                var allowedByAnyRevTimerWindow = false;
                foreach (var revTimer in exhaustedReverseTimers)
                {
                    if (!ResolveTimerTargetApps(revTimer, state.Groups).Contains(win.ProcessName)) continue;
                    state.KeywordRulesByTimer.TryGetValue(revTimer.Id, out var timerKw);
                    state.BackgroundConfigsByTimer.TryGetValue(revTimer.Id, out var timerBg);
                    var effKw = GetEffectiveMemberKeywordRule(revTimer, state.Groups, timerKw, win.ProcessName);
                    if (effKw is null || !effKw.Enabled || effKw.Keywords.Count == 0 ||
                        _keywordMatcher.ShouldTrackTimer(
                            effKw,
                            win.WindowTitle,
                            win.ActiveUrl,
                            timerBg?.Enabled == true ? win.OpenTabTitles : null))
                    {
                        allowedByAnyRevTimerWindow = true;
                        break;
                    }
                    restrictingKeywordRule ??= effKw;
                }

                if (!allowedByAnyRevTimerWindow && restrictingKeywordRule is not null)
                {
                    if (restrictingKeywordRule.BlockMode == KeywordBlockMode.KeywordOnly)
                    {
                        if (!closeSpecificWindows.TryGetValue(win.ProcessName, out var hwnds))
                        {
                            hwnds = new HashSet<nint>();
                            closeSpecificWindows[win.ProcessName] = hwnds;
                        }
                        hwnds.Add(win.Hwnd);
                    }
                    else
                    {
                        closeWholeApps.Add(win.ProcessName);
                    }
                }
            }
        }

        return new EnforcementDecision(closeWholeApps, closeSpecificWindows, reverseModeActive, reverseAllowedApps);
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
}
