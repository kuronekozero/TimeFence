using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using Xunit;

namespace ActivityBlocker.Core.Tests;

public sealed class DomainServicesTests
{
    [Fact]
    public void KeywordMatcher_RespectsReverseAndBlockMode()
    {
        var matcher = new KeywordMatcherService();
        var rule = new KeywordRuleConfig
        {
            Enabled = true,
            ReverseMatching = true,
            CaseSensitive = false,
            BlockMode = KeywordBlockMode.KeywordOnly,
            Keywords = new List<string> { "docs", "learn" }
        };

        Assert.False(matcher.ShouldTrackTimer(rule, "Reading DOCS online"));
        Assert.True(matcher.ShouldTrackTimer(rule, "Watching Gaming Stream"));
        Assert.True(matcher.ShouldBlockApplicationNow(rule, "Watching Gaming Stream"));
        Assert.False(matcher.ShouldBlockApplicationNow(rule, "learn C# WinUI 3"));
    }

    [Fact]
    public void KeywordMatcher_ProtectsSelfExecutables()
    {
        var matcher = new KeywordMatcherService();
        Assert.True(matcher.IsProtectedSelfProgram("ActivityBlocker.WinUI.exe"));
        Assert.True(matcher.IsProtectedSelfProgram(@"C:\Program Files\ActivityBlocker\ActivityBlocker.Watchdog.exe"));
        Assert.False(matcher.IsProtectedSelfProgram("chrome.exe"));
    }

    [Fact]
    public void ScheduleEvaluator_NormalizesAndEvaluatesBlocks()
    {
        var evaluator = new ScheduleEvaluatorService();
        Assert.Equal(new TimeOnly(9, 0), evaluator.NormalizeTimeInput("9"));
        Assert.Equal(new TimeOnly(17, 30), evaluator.NormalizeTimeInput("17:30"));

        var start = new DateOnly(2026, 11, 26); // Thursday
        var blocks = evaluator.CreateRecurringBlocks(
            new[] { "steam.exe", "discord.exe" },
            start,
            new TimeOnly(9, 0),
            new TimeOnly(17, 0),
            repeatEveryDay: false,
            repeatDays: new[] { DayOfWeek.Thursday },
            horizonWeeks: 4);

        Assert.Equal(4, blocks.Count);
        var blocked = evaluator.GetAppsBlockedAt(blocks, new DateTime(2026, 11, 26, 12, 0, 0));
        Assert.Contains("steam.exe", blocked);
        Assert.Contains("discord.exe", blocked);
        Assert.Empty(evaluator.GetAppsBlockedAt(blocks, new DateTime(2026, 11, 26, 18, 0, 0)));
    }

    [Fact]
    public void DelayManager_EnforcesGracePeriodThenExpires()
    {
        var delay = new DelayManagerService();
        delay.Configure(enabled: true, durationSeconds: 20);

        Assert.True(delay.TryAllowDuringGracePeriod("chrome.exe", out var rem));
        Assert.True(rem > 0);
        Assert.False(delay.HasExpiredGracePeriod("chrome.exe"));

        delay.ClearApp("chrome.exe");
        Assert.False(delay.HasExpiredGracePeriod("chrome.exe"));
    }

    [Fact]
    public void NotificationTracker_TriggersTightestUnseenThreshold()
    {
        var tracker = new NotificationTrackerService();
        var thresholds = new[] { 15, 5, 1 };

        var trigger1 = tracker.CheckThreshold("t1", "steam.exe", usedSeconds: 3320, limitSeconds: 3600, true, thresholds);
        Assert.NotNull(trigger1);
        Assert.Equal(5, trigger1!.MinutesRemaining);

        // Same 5-min warning is not repeated
        var triggerRepeat = tracker.CheckThreshold("t1", "steam.exe", usedSeconds: 3330, limitSeconds: 3600, true, thresholds);
        Assert.Null(triggerRepeat);

        // 1-minute threshold triggers next
        var trigger2 = tracker.CheckThreshold("t1", "steam.exe", usedSeconds: 3545, limitSeconds: 3600, true, thresholds);
        Assert.NotNull(trigger2);
        Assert.Equal(1, trigger2!.MinutesRemaining);
    }

    [Fact]
    public void CryptoSettings_EncryptsSettingsAndVerifiesPasswords()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ab_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var svc = new CryptoSettingsService(tempDir);
            var settings = new AppSettings
            {
                AfkEnabled = false,
                AfkTimeoutSeconds = 120,
                PasswordEnabled = true,
                HashedPassword = CryptoSettingsService.HashPassword("StrongPass!99"),
                Language = "ru",
                NotificationTimesMinutes = new List<int> { 10, 5, 1 }
            };

            svc.SaveSettings(settings);
            var loaded = svc.LoadSettings();

            Assert.False(loaded.AfkEnabled);
            Assert.Equal(120, loaded.AfkTimeoutSeconds);
            Assert.Equal("ru", loaded.Language);
            Assert.Equal(new[] { 10, 5, 1 }, loaded.NotificationTimesMinutes);
            Assert.True(CryptoSettingsService.VerifyPassword("StrongPass!99", loaded.HashedPassword));
            Assert.False(CryptoSettingsService.VerifyPassword("wrong", loaded.HashedPassword));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void StateRepository_PersistsLastDailyResetDate()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ab_state_" + Guid.NewGuid().ToString("N"));
        try
        {
            var repo = new StateRepositoryService(tempDir, tempDir);
            var state = new PersistedAppState
            {
                LastDailyResetDate = "2026-11-26"
            };
            repo.SaveState(state);

            var reloaded = repo.LoadState();
            Assert.Equal("2026-11-26", reloaded.LastDailyResetDate);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void LocalizationService_CleansLeadingEmojiPrefixesForNonEnglishLocales()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ab_lang_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, "en.json"), """{"nav_dashboard": "🏠 Dashboard", "nav_about": "About"}""");
            File.WriteAllText(Path.Combine(tempDir, "ru.json"), """{"nav_dashboard": "🏠 Панель", "nav_about": "ℹ️ О программе"}""");

            var loc = new LocalizationService(tempDir);
            Assert.Equal("Dashboard", loc.GetClean("nav_dashboard", "Dashboard"));

            loc.SetLanguage("ru");
            Assert.Equal("Панель", loc.GetClean("nav_dashboard", "Dashboard"));
            Assert.Equal("О программе", loc.GetClean("nav_about", "About"));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ScheduleEvaluator_EvaluatesTimerScheduleTypesAndTimedBlocks()
    {
        var evaluator = new ScheduleEvaluatorService();
        var monday = new DateOnly(2026, 11, 23);
        var saturday = new DateOnly(2026, 11, 28);
        var sunday = new DateOnly(2026, 11, 29);

        var weekdayTimer = new AppTimer
        {
            AppName = "discord.exe",
            LimitSeconds = 1800,
            ScheduleType = TimerScheduleType.DaysOfWeek,
            ActiveDays = new List<DayOfWeek> { DayOfWeek.Monday, DayOfWeek.Wednesday }
        };

        Assert.True(evaluator.IsTimerActiveOnDate(weekdayTimer, monday));
        Assert.False(evaluator.IsTimerActiveOnDate(weekdayTimer, saturday));

        var singleDateTimer = new AppTimer
        {
            AppName = "steam.exe",
            LimitSeconds = 3600,
            ScheduleType = TimerScheduleType.SpecificDate,
            SpecificDate = saturday
        };

        Assert.False(evaluator.IsTimerActiveOnDate(singleDateTimer, monday));
        Assert.False(evaluator.IsTimerExpired(singleDateTimer, monday));
        Assert.True(evaluator.IsTimerActiveOnDate(singleDateTimer, saturday));
        Assert.True(evaluator.IsTimerExpired(singleDateTimer, sunday));

        var timedBlocks = evaluator.CreateRecurringBlocks(
            new[] { "youtube.exe" },
            monday,
            new TimeOnly(18, 0),
            new TimeOnly(22, 0),
            repeatEveryDay: true,
            repeatDays: Array.Empty<DayOfWeek>(),
            horizonWeeks: 1,
            ruleMode: ScheduleRuleMode.TimeLimit,
            timeLimitSeconds: 900);

        Assert.Empty(evaluator.GetAppsBlockedAt(timedBlocks, new DateTime(2026, 11, 23, 19, 0, 0)));
        var activeLimits = evaluator.GetActiveTimeLimitBlocksAt(timedBlocks, new DateTime(2026, 11, 23, 19, 0, 0));
        Assert.Single(activeLimits);
        Assert.Equal(900, activeLimits[0].TimeLimitSeconds);
    }

    [Fact]
    public void ConfigBackup_ExportsAndImportsFullConfigurationRoundTrip()
    {
        var backup = new ConfigBackupService();
        var settings = new AppSettings
        {
            Language = "ru",
            DarkModeEnabled = true,
            NotificationsEnabled = true,
            WarningWidgetEnabled = false,
            SoundEnabled = true,
            NotificationTimesMinutes = new List<int> { 10, 2 }
        };

        var timerId = Guid.NewGuid().ToString();
        var state = new PersistedAppState
        {
            Timers =
            {
                [timerId] = new AppTimer
                {
                    Id = timerId,
                    AppName = "chrome.exe",
                    LimitSeconds = 3600,
                    DisplayName = "chrome.exe",
                    ScheduleType = TimerScheduleType.DaysOfWeek,
                    ActiveDays = new List<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday }
                }
            },
            Schedules =
            {
                new ScheduleBlock
                {
                    Id = Guid.NewGuid().ToString(),
                    AppNames = new List<string> { "steam.exe" },
                    Date = new DateOnly(2026, 11, 28),
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(17, 0),
                    RuleMode = ScheduleRuleMode.TimeLimit,
                    TimeLimitSeconds = 1800
                }
            }
        };

        var json = backup.ExportJson(settings, state);
        Assert.True(backup.TryImportJson(json, out var imported, out var err));
        Assert.Null(err);
        Assert.NotNull(imported);
        Assert.Equal("ru", imported!.Settings.Language);
        Assert.True(imported.Settings.DarkModeEnabled);
        Assert.False(imported.Settings.WarningWidgetEnabled);
        Assert.True(imported.Settings.SoundEnabled);
        Assert.Equal(TimerScheduleType.DaysOfWeek, imported.Timers[timerId].ScheduleType);
        Assert.Equal(ScheduleRuleMode.TimeLimit, imported.Schedules[0].RuleMode);
        Assert.Equal(1800, imported.Schedules[0].TimeLimitSeconds);
        Assert.Equal("TimeFenceBackup", imported.Format);
    }

    [Fact]
    public void KeywordMatcher_ProtectsTimeFenceExecutables()
    {
        var matcher = new KeywordMatcherService();
        Assert.True(matcher.IsProtectedSelfProgram("TimeFence.exe"));
        Assert.True(matcher.IsProtectedSelfProgram(@"C:\Program Files\TimeFence\TimeFence.WinUI.exe"));
        Assert.True(matcher.IsProtectedSelfProgram("TimeFence.Watchdog.exe"));
    }

    [Fact]
    public void UsageStatistics_ExtractsWebsitesAndAggregatesPeriods()
    {
        Assert.True(UsageStatisticsService.IsBrowserProcess("chrome.exe"));
        Assert.False(UsageStatisticsService.IsBrowserProcess("Code.exe"));
        Assert.Equal("youtube.com", UsageStatisticsService.ExtractWebsiteFromTitle("chrome.exe", "Lo-Fi Radio - YouTube - Google Chrome"));
        Assert.Equal("github.com", UsageStatisticsService.ExtractWebsiteFromTitle("msedge.exe", "PR #12 - GitHub - Microsoft Edge"));
        Assert.Null(UsageStatisticsService.ExtractWebsiteFromTitle("Code.exe", "App.tsx - TimeFence"));

        var state = new PersistedAppState();
        UsageStatisticsService.RecordUsageTick(state, "Code.exe", "Program.cs - Code", new DateTime(2026, 11, 25, 10, 0, 0), 1200);
        UsageStatisticsService.RecordUsageTick(state, "chrome.exe", "YouTube - Google Chrome", new DateTime(2026, 11, 25, 10, 15, 0), 600);
        UsageStatisticsService.RecordUsageTick(state, "Steam.exe", "Steam", new DateTime(2026, 11, 26, 20, 0, 0), 900);

        var statsSvc = new UsageStatisticsService();
        var week = statsSvc.Aggregate(state.DailyHistory, StatsRangeMode.Week, new DateOnly(2026, 11, 26));
        Assert.Equal(2700, week.TotalSeconds);
        Assert.Equal(2, week.ActiveDaysCount);
        Assert.Equal("Code.exe", week.Apps[0].App);
        Assert.Equal("youtube.com", week.Websites[0].Site);

        var day26 = statsSvc.Aggregate(state.DailyHistory, StatsRangeMode.Day, new DateOnly(2026, 11, 26));
        Assert.Equal(900, day26.TotalSeconds);
        Assert.Equal(20, day26.PeakHourIndex);
        Assert.Single(day26.Apps);
    }

    [Fact]
    public void UsageStatistics_NormalizesBrowserUrlsPrioritizedOverAmbiguousTitles()
    {
        Assert.Equal("telegram.org", UsageStatisticsService.NormalizeDomainFromUrl("https://web.telegram.org/k/#@saved"));
        Assert.Equal("telegram.org", UsageStatisticsService.NormalizeDomainFromUrl("t.me/s/durov"));
        Assert.Equal("youtube.com", UsageStatisticsService.NormalizeDomainFromUrl("youtu.be/dQw4w9WgXcQ"));
        Assert.Equal("reddit.com", UsageStatisticsService.NormalizeDomainFromUrl("https://old.reddit.com/r/dotnet"));
        Assert.Equal("x.com", UsageStatisticsService.NormalizeDomainFromUrl("https://twitter.com/home"));
        Assert.Null(UsageStatisticsService.NormalizeDomainFromUrl("chrome://settings"));
        Assert.Null(UsageStatisticsService.NormalizeDomainFromUrl("about:blank"));

        // Even when tab title hides domain/site brand ("Saved Messages"), activeUrl detects telegram.org accurately
        Assert.Equal(
            "telegram.org",
            UsageStatisticsService.ExtractWebsiteFromTitle(
                "chrome.exe",
                "Saved Messages - Google Chrome",
                "https://web.telegram.org/k/#777000"));
    }

    [Fact]
    public void KeywordMatcher_MatchesActiveUrlAndBackgroundOpenTabs()
    {
        var matcher = new KeywordMatcherService();
        var rule = new KeywordRuleConfig
        {
            Enabled = true,
            ReverseMatching = false,
            CaseSensitive = false,
            BlockMode = KeywordBlockMode.KeywordOnly,
            Keywords = new List<string> { "telegram.org", "youtube" }
        };

        // Window title omits Telegram brand, but activeUrl matches telegram.org
        Assert.True(matcher.ShouldTrackTimer(rule, "Saved Messages - Google Chrome", "web.telegram.org/k/"));
        Assert.True(matcher.ShouldBlockApplicationNow(rule, "Saved Messages - Google Chrome", "web.telegram.org/k/"));

        // Foreground tab is neutral docs, but an open background tab title contains YouTube
        Assert.False(matcher.ShouldTrackTimer(rule, "API Docs - Google Chrome", "https://learn.microsoft.com"));
        Assert.True(matcher.ShouldTrackTimer(
            rule,
            "API Docs - Google Chrome",
            "https://learn.microsoft.com",
            new[] { "Lo-Fi Stream - YouTube", "API Docs" }));
    }
}
