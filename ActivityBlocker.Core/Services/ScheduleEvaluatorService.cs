using System.Text.RegularExpressions;
using ActivityBlocker.Core.Models;

namespace ActivityBlocker.Core.Services;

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
        bool reverseMode = false)
    {
        var apps = appNames.Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var groups = (groupIds ?? Array.Empty<string>()).Where(g => !string.IsNullOrWhiteSpace(g)).Select(g => g.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var recGroupId = Guid.NewGuid().ToString();
        var color = reverseMode ? "#D97706" : PickColorForApps(apps.Count > 0 ? apps : groups);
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
                    RuleMode = reverseMode ? ScheduleRuleMode.FullBlock : ruleMode,
                    TimeLimitSeconds = (!reverseMode && ruleMode == ScheduleRuleMode.TimeLimit) ? Math.Max(1, timeLimitSeconds) : 0,
                    ReverseMode = reverseMode
                });
            }
        }

        return result;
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

    public HashSet<string> GetAppsBlockedAt(
        IEnumerable<ScheduleBlock> schedules,
        DateTime localNow,
        IReadOnlyDictionary<string, AppGroup>? groups = null)
    {
        var blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var sched in GetActiveBlocksAt(schedules, localNow))
        {
            if (sched.ReverseMode || sched.RuleMode != ScheduleRuleMode.FullBlock)
            {
                continue;
            }

            foreach (var app in ResolveScheduleTargets(sched, groups))
            {
                blocked.Add(app);
            }
        }

        return blocked;
    }

    public IReadOnlyList<ScheduleBlock> GetActiveReverseSchedulesAt(IEnumerable<ScheduleBlock> schedules, DateTime localNow)
    {
        return GetActiveBlocksAt(schedules, localNow)
            .Where(s => s.ReverseMode)
            .ToList();
    }

    public IReadOnlyList<ScheduleBlock> GetActiveTimeLimitBlocksAt(IEnumerable<ScheduleBlock> schedules, DateTime localNow)
    {
        return GetActiveBlocksAt(schedules, localNow)
            .Where(s => !s.ReverseMode && s.RuleMode == ScheduleRuleMode.TimeLimit && s.TimeLimitSeconds > 0)
            .ToList();
    }

    public static string PickColorForApps(IReadOnlyList<string> apps, bool reverseMode = false)
    {
        if (reverseMode) return "#D97706";
        if (apps.Count == 0) return PaletteColors[0];
        var hash = Math.Abs(apps[0].ToLowerInvariant().GetHashCode());
        return PaletteColors[hash % PaletteColors.Length];
    }
}
