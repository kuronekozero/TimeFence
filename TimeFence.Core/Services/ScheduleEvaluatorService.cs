using System.Text.RegularExpressions;
using TimeFence.Core.Models;

namespace TimeFence.Core.Services;

public sealed partial class ScheduleEvaluatorService
{
    private static readonly string[] PaletteColors =
    {
        "#356FE3", // Blue
        "#8064D9", // Purple
        "#16865C", // Emerald
        "#64748B"  // Slate
    };

    [GeneratedRegex(@"^(\d{1,2}):(\d{1,2})$")]
    private static partial Regex HourMinuteRegex();

    [GeneratedRegex(@"^(\d{1,2})$")]
    private static partial Regex HourOnlyRegex();

    public TimeOnly NormalizeTimeInput(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            throw new FormatException("Time cannot be empty.");

        var trimmed = input.Trim();
        var hm = HourMinuteRegex().Match(trimmed);
        if (hm.Success)
        {
            var h = int.Parse(hm.Groups[1].Value);
            var m = int.Parse(hm.Groups[2].Value);
            if (h is < 0 or > 23 || m is < 0 or > 59)
                throw new FormatException("Hour must be 0-23 and minute 0-59.");
            return new TimeOnly(h, m);
        }

        var hOnly = HourOnlyRegex().Match(trimmed);
        if (hOnly.Success)
        {
            var h = int.Parse(hOnly.Groups[1].Value);
            if (h is < 0 or > 23)
                throw new FormatException("Hour must be 0-23.");
            return new TimeOnly(h, 0);
        }

        throw new FormatException($"Invalid time format '{input}'. Expected HH:MM or H.");
    }

    public bool IsTimerActiveOnDate(AppTimer timer, DateOnly date) => timer.ScheduleType switch
    {
        TimerScheduleType.EveryDay => true,
        TimerScheduleType.DaysOfWeek => timer.ActiveDays is { Count: > 0 } && timer.ActiveDays.Contains(date.DayOfWeek),
        TimerScheduleType.SpecificDate => timer.SpecificDate.HasValue && timer.SpecificDate.Value == date,
        _ => true
    };

    public bool IsTimerExpired(AppTimer timer, DateOnly date) =>
        timer.ScheduleType == TimerScheduleType.SpecificDate &&
        timer.SpecificDate.HasValue &&
        timer.SpecificDate.Value < date;

    public sealed record ResolvedScheduleTarget(string AppName, KeywordRuleConfig? KeywordRule);

    public static string BuildScheduleUsageKey(string scheduleId, string appName) =>
        $"{scheduleId}:{appName.Trim().ToLowerInvariant()}";

    public static bool HasActiveKeywords(KeywordRuleConfig? rule) =>
        rule is { Enabled: true } &&
        ((rule.Keywords is not null && rule.Keywords.Any(k => !string.IsNullOrWhiteSpace(k))) ||
         (rule.ExcludeKeywords is not null && rule.ExcludeKeywords.Any(k => !string.IsNullOrWhiteSpace(k))));

    public IReadOnlyList<ScheduleBlock> CreateRecurringBlocks(
        IEnumerable<string> appNames,
        DateOnly startDate,
        TimeOnly startTime,
        TimeOnly endTime,
        bool repeatEveryDay,
        IReadOnlyCollection<DayOfWeek> repeatDays,
        int horizonWeeks = 8,
        ScheduleRuleMode ruleMode = ScheduleRuleMode.FullBlock,
        int timeLimitSeconds = 0,
        IEnumerable<string>? groupIds = null,
        IReadOnlyDictionary<string, KeywordRuleConfig>? appKeywordRules = null)
    {
        var apps = appNames.Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var groups = (groupIds ?? Array.Empty<string>()).Where(g => !string.IsNullOrWhiteSpace(g)).Select(g => g.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var recGroupId = Guid.NewGuid().ToString();
        var color = PickColorForApps(apps.Count > 0 ? apps : groups);
        var result = new List<ScheduleBlock>();

        var totalDays = horizonWeeks * 7;
        for (var i = 0; i < totalDays; i++)
        {
            var date = startDate.AddDays(i);
            if (repeatEveryDay || repeatDays.Contains(date.DayOfWeek))
            {
                result.Add(new ScheduleBlock
                {
                    Id = Guid.NewGuid().ToString(),
                    AppNames = new List<string>(apps),
                    GroupIds = new List<string>(groups),
                    Date = date,
                    StartTime = startTime,
                    EndTime = endTime,
                    IsRecurring = true,
                    RecurringGroupId = recGroupId,
                    ColorHex = color,
                    RuleMode = ruleMode,
                    TimeLimitSeconds = ruleMode == ScheduleRuleMode.TimeLimit ? Math.Max(1, timeLimitSeconds) : 0,
                    AppKeywordRules = CloneRulesForApps(appKeywordRules, apps)
                });
            }
        }

        return result;
    }

    public static Dictionary<string, KeywordRuleConfig> CloneRulesForApps(
        IReadOnlyDictionary<string, KeywordRuleConfig>? source,
        IEnumerable<string> validApps)
    {
        var cloned = new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase);
        if (source is null) return cloned;

        var validSet = validApps
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .Select(a => a.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var (appKey, rule) in source)
        {
            if (string.IsNullOrWhiteSpace(appKey) || rule is null) continue;
            var trimmedApp = appKey.Trim();
            if (!validSet.Contains(trimmedApp)) continue;
            cloned[trimmedApp] = new KeywordRuleConfig
            {
                Enabled = rule.Enabled,
                ReverseMatching = rule.ReverseMatching,
                CaseSensitive = rule.CaseSensitive,
                BlockMode = rule.BlockMode,
                Keywords = (rule.Keywords ?? new List<string>())
                    .Where(k => !string.IsNullOrWhiteSpace(k))
                    .Select(k => k.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                ExcludeKeywords = (rule.ExcludeKeywords ?? new List<string>())
                    .Where(k => !string.IsNullOrWhiteSpace(k))
                    .Select(k => k.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList()
            };
        }

        return cloned;
    }

    public IReadOnlyList<ScheduleBlock> GetActiveBlocksAt(IEnumerable<ScheduleBlock> schedules, DateTime localNow)
    {
        var today = DateOnly.FromDateTime(localNow);
        var time = TimeOnly.FromDateTime(localNow);
        return schedules
            .Where(s => s.Date == today && time >= s.StartTime && time < s.EndTime)
            .ToList();
    }

    public HashSet<string> ResolveScheduleTargets(
        ScheduleBlock block,
        IReadOnlyDictionary<string, AppGroup>? groups = null)
    {
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (block.AppNames is not null)
        {
            foreach (var app in block.AppNames)
            {
                if (!string.IsNullOrWhiteSpace(app))
                {
                    targets.Add(app.Trim());
                }
            }
        }

        if (groups is not null && block.GroupIds is not null)
        {
            foreach (var gid in block.GroupIds)
            {
                if (!string.IsNullOrWhiteSpace(gid) && groups.TryGetValue(gid, out var group))
                {
                    foreach (var member in group.AppNames)
                    {
                        if (!string.IsNullOrWhiteSpace(member))
                        {
                            targets.Add(member.Trim());
                        }
                    }
                }
            }
        }

        return targets;
    }

    public IReadOnlyList<ResolvedScheduleTarget> ResolveScheduleTargetRules(
        ScheduleBlock block,
        IReadOnlyDictionary<string, AppGroup>? groups = null)
    {
        var results = new List<ResolvedScheduleTarget>();

        if (block.AppNames is not null)
        {
            foreach (var app in block.AppNames
                         .Where(a => !string.IsNullOrWhiteSpace(a))
                         .Select(a => a.Trim())
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var rule = LookupActiveRule(block.AppKeywordRules, app);
                results.Add(new ResolvedScheduleTarget(app, rule));
            }
        }

        if (groups is not null && block.GroupIds is not null)
        {
            foreach (var gid in block.GroupIds
                         .Where(g => !string.IsNullOrWhiteSpace(g))
                         .Select(g => g.Trim())
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!groups.TryGetValue(gid, out var group)) continue;
                foreach (var member in group.AppNames
                             .Where(a => !string.IsNullOrWhiteSpace(a))
                             .Select(a => a.Trim())
                             .Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    var memberRule = LookupActiveRule(group.MemberKeywordRules, member);
                    results.Add(new ResolvedScheduleTarget(member, memberRule));
                }
            }
        }

        return results;
    }

    private static KeywordRuleConfig? LookupActiveRule(
        IReadOnlyDictionary<string, KeywordRuleConfig>? rules,
        string appName)
    {
        if (rules is null || rules.Count == 0) return null;
        var trimmed = appName.Trim();
        foreach (var (key, rule) in rules)
        {
            if (string.Equals(key.Trim(), trimmed, StringComparison.OrdinalIgnoreCase) &&
                HasActiveKeywords(rule))
            {
                return rule;
            }
        }
        return null;
    }

    public HashSet<string> GetAppsBlockedAt(
        IEnumerable<ScheduleBlock> schedules,
        DateTime localNow,
        IReadOnlyDictionary<string, AppGroup>? groups = null)
    {
        var blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var sched in GetActiveBlocksAt(schedules, localNow))
        {
            if (sched.RuleMode != ScheduleRuleMode.FullBlock)
            {
                continue;
            }

            foreach (var target in ResolveScheduleTargetRules(sched, groups))
            {
                if (!HasActiveKeywords(target.KeywordRule))
                {
                    blocked.Add(target.AppName);
                }
            }
        }

        return blocked;
    }

    public IReadOnlyList<ScheduleBlock> GetActiveTimeLimitBlocksAt(IEnumerable<ScheduleBlock> schedules, DateTime localNow)
    {
        return GetActiveBlocksAt(schedules, localNow)
            .Where(s => s.RuleMode == ScheduleRuleMode.TimeLimit && s.TimeLimitSeconds > 0)
            .ToList();
    }

    public static string PickColorForApps(IReadOnlyList<string> apps)
    {
        if (apps.Count == 0) return PaletteColors[0];
        var hash = Math.Abs(apps[0].ToLowerInvariant().GetHashCode());
        return PaletteColors[hash % PaletteColors.Length];
    }
}
