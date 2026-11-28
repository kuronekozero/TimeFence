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
        Assert.NotNull(imported!.Settings);
        Assert.Equal("ru", imported.Settings!.Language);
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

    [Fact]
    public void RuleEngine_TracksGroupOncePerTickAndRemovesGroupCleanly()
    {
        var matcher = new KeywordMatcherService();
        var evaluator = new ScheduleEvaluatorService();
        var engine = new RuleEngineService(matcher, evaluator);

        var grp = new AppGroup
        {
            Id = "grp-games",
            Name = "Games",
            AppNames = new List<string> { "Steam.exe", "Roblox.exe" }
        };

        var timer = new AppTimer
        {
            Id = "tm-games",
            AppName = "Games",
            TargetType = TimerTargetType.Group,
            GroupId = grp.Id,
            LimitSeconds = 1800
        };

        var state = new PersistedAppState
        {
            Groups = { [grp.Id] = grp },
            Timers = { [timer.Id] = timer },
            TimerUsage = { [timer.Id] = new TimerUsageState { TotalSeconds = 1805 } },
            BlockedForToday = { [timer.Id] = "2026-11-28" },
            Schedules =
            {
                new ScheduleBlock
                {
                    Id = "s-grp-only",
                    GroupIds = new List<string> { grp.Id },
                    Date = new DateOnly(2026, 11, 28),
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(17, 0)
                }
            }
        };

        // Combined group timer increments only once per tick even when both members are running in background
        var running = new List<ActiveWindowSnapshotLite>
        {
            new("Steam.exe", 101, "Steam", 10),
            new("Roblox.exe", 102, "Roblox", 20)
        };
        Assert.True(engine.ShouldIncrementTimerOnTick(
            timer,
            state.Groups,
            null,
            new BackgroundDetectionConfig { Enabled = true },
            foreground: running[0],
            allWindows: running,
            isAfk: false,
            explicitlyBlockedApps: new HashSet<string>()));

        // Exhausted group timer blocks both members simultaneously
        var decision = engine.EvaluateEnforcement(
            state,
            new DateTime(2026, 11, 28, 12, 0, 0),
            running,
            new HashSet<string>(),
            reverseBlockingPaused: false);
        Assert.Contains("Steam.exe", decision.CloseWholeProcessApps);
        Assert.Contains("Roblox.exe", decision.CloseWholeProcessApps);

        // Clean deletion removes group, timer, usage, blocked flag, and group-only schedule
        Assert.True(RuleEngineService.RemoveGroupCleanly(state, grp.Id));
        Assert.Empty(state.Groups);
        Assert.Empty(state.Timers);
        Assert.Empty(state.TimerUsage);
        Assert.Empty(state.BlockedForToday);
        Assert.Empty(state.Schedules);
    }

    [Fact]
    public void RuleEngine_EnforcesReverseModeWithNormalBlockPrecedenceAndOsProtection()
    {
        var matcher = new KeywordMatcherService();
        var evaluator = new ScheduleEvaluatorService();
        var engine = new RuleEngineService(matcher, evaluator);

        var reverseTimer = new AppTimer
        {
            Id = "rev-code",
            AppName = "Code.exe",
            LimitSeconds = 600,
            ReverseMode = true
        };

        var state = new PersistedAppState
        {
            Timers = { [reverseTimer.Id] = reverseTimer },
            TimerUsage = { [reverseTimer.Id] = new TimerUsageState { TotalSeconds = 605 } },
            BlockedForToday = { [reverseTimer.Id] = "2026-11-28" },
            Schedules =
            {
                // Explicit normal full-block schedule on Code.exe must override reverse allowlist
                new ScheduleBlock
                {
                    Id = "normal-block-code",
                    AppNames = new List<string> { "Code.exe" },
                    Date = new DateOnly(2026, 11, 28),
                    StartTime = new TimeOnly(14, 0),
                    EndTime = new TimeOnly(15, 0),
                    RuleMode = ScheduleRuleMode.FullBlock,
                    ReverseMode = false
                }
            }
        };

        // Outside app increments reverse timer toward its budget; target app & OS processes do not
        Assert.True(engine.ShouldIncrementTimerOnTick(
            reverseTimer, state.Groups, null, null,
            new ActiveWindowSnapshotLite("chrome.exe", 200, "News", 30),
            Array.Empty<ActiveWindowSnapshotLite>(),
            isAfk: false, explicitlyBlockedApps: new HashSet<string>()));
        Assert.False(engine.ShouldIncrementTimerOnTick(
            reverseTimer, state.Groups, null, null,
            new ActiveWindowSnapshotLite("Code.exe", 201, "App.tsx", 31),
            Array.Empty<ActiveWindowSnapshotLite>(),
            isAfk: false, explicitlyBlockedApps: new HashSet<string>()));
        Assert.False(engine.ShouldIncrementTimerOnTick(
            reverseTimer, state.Groups, null, null,
            new ActiveWindowSnapshotLite("explorer.exe", 202, "Explorer", 32),
            Array.Empty<ActiveWindowSnapshotLite>(),
            isAfk: false, explicitlyBlockedApps: new HashSet<string>()));

        var openWindows = new List<ActiveWindowSnapshotLite>
        {
            new("Code.exe", 1, "App.tsx", 11),
            new("chrome.exe", 2, "Reddit", 12),
            new("explorer.exe", 3, "Desktop", 13),
            new("steamwebhelper.exe", 4, "Steam Helper", 14),
            new("TimeFence.WinUI.exe", 5, "TimeFence", 15)
        };

        // At 12:00 normal block is inactive -> Code.exe, explorer.exe, steamwebhelper.exe, TimeFence stay open; chrome.exe is closed
        var midDay = engine.EvaluateEnforcement(
            state, new DateTime(2026, 11, 28, 12, 0, 0), openWindows, new HashSet<string>(), reverseBlockingPaused: false);
        Assert.True(midDay.ReverseModeActive);
        Assert.Contains("chrome.exe", midDay.CloseWholeProcessApps);
        Assert.DoesNotContain("Code.exe", midDay.CloseWholeProcessApps);
        Assert.DoesNotContain("explorer.exe", midDay.CloseWholeProcessApps);
        Assert.DoesNotContain("steamwebhelper.exe", midDay.CloseWholeProcessApps);
        Assert.DoesNotContain("TimeFence.WinUI.exe", midDay.CloseWholeProcessApps);

        // At 14:30 explicit normal block on Code.exe overrides reverse allowlist
        var overlap = engine.EvaluateEnforcement(
            state, new DateTime(2026, 11, 28, 14, 30, 0), openWindows, new HashSet<string>(), reverseBlockingPaused: false);
        Assert.Contains("Code.exe", overlap.CloseWholeProcessApps);
        Assert.Contains("chrome.exe", overlap.CloseWholeProcessApps);

        // Emergency pause disables reverse blocking immediately while normal block remains enforced
        var paused = engine.EvaluateEnforcement(
            state, new DateTime(2026, 11, 28, 14, 30, 0), openWindows, new HashSet<string>(), reverseBlockingPaused: true);
        Assert.False(paused.ReverseModeActive);
        Assert.Contains("Code.exe", paused.CloseWholeProcessApps);
        Assert.DoesNotContain("chrome.exe", paused.CloseWholeProcessApps);
    }

    [Fact]
    public void ConfigBackupV2_SelectiveExportImportMergeAndDependencyResolution()
    {
        var backup = new ConfigBackupService();
        var grp = new AppGroup { Id = "g1", Name = "Work", AppNames = new List<string> { "Code.exe" } };
        var timer = new AppTimer { Id = "t1", AppName = "Work", TargetType = TimerTargetType.Group, GroupId = "g1", LimitSeconds = 3600 };

        var sourceState = new PersistedAppState
        {
            Groups = { [grp.Id] = grp },
            Timers = { [timer.Id] = timer }
        };
        UsageStatisticsService.RecordUsageTick(sourceState, "Code.exe", "Main.cs", new DateTime(2026, 11, 27, 10, 0, 0), 500);
        UsageStatisticsService.RecordUsageTick(sourceState, "chrome.exe", "YouTube - Google Chrome", new DateTime(2026, 11, 28, 11, 0, 0), 300);

        var json = backup.ExportJson(new AppSettings { Language = "fr" }, sourceState, BackupSelection.All);
        Assert.True(backup.TryInspectJson(json, out var inspection, out var err));
        Assert.Null(err);
        Assert.NotNull(inspection);
        Assert.Equal(2, inspection!.HistoryDaysCount);
        Assert.Equal("2026-11-27 — 2026-11-28", inspection.HistoryDateRange);
        Assert.True(inspection.TimersOrSchedulesReferenceGroups);

        // Importing only timers (without checking Groups) still auto-imports referenced group dependency
        var destState = new PersistedAppState();
        UsageStatisticsService.RecordUsageTick(destState, "Code.exe", "Main.cs", new DateTime(2026, 11, 27, 10, 0, 0), 200);

        var partialSel = new BackupSelection
        {
            IncludeSettings = false,
            IncludeTimers = true,
            IncludeGroups = false,
            IncludeKeywordAndBackgroundRules = false,
            IncludeSchedules = false,
            IncludeDailyHistory = true
        };

        var (nextSettings, nextState) = backup.ApplyImport(
            new AppSettings { Language = "en" },
            destState,
            inspection.Package,
            partialSel,
            BackupImportMode.Merge);

        Assert.Equal("en", nextSettings.Language);
        Assert.True(nextState.Groups.ContainsKey("g1"));
        Assert.True(nextState.Timers.ContainsKey("t1"));
        Assert.Equal(2, nextState.DailyHistory.Count);
        Assert.Equal(500, nextState.DailyHistory["2026-11-27"].TotalSeconds);
    }

    [Fact]
    public void RuleEngine_And_BackupV2_SupportGroupMemberKeywordRules()
    {
        var matcher = new KeywordMatcherService();
        var evaluator = new ScheduleEvaluatorService();
        var engine = new RuleEngineService(matcher, evaluator);

        var grp = new AppGroup
        {
            Id = "grp-media",
            Name = "Media & Chat",
            AppNames = new List<string> { "msedge.exe", "Discord.exe" },
            MemberKeywordRules = new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase)
            {
                ["msedge.exe"] = new KeywordRuleConfig
                {
                    Enabled = true,
                    CaseSensitive = false,
                    ReverseMatching = false,
                    BlockMode = KeywordBlockMode.KeywordOnly,
                    Keywords = new List<string> { "youtube.com" }
                }
            }
        };

        var timer = new AppTimer
        {
            Id = "tm-media",
            AppName = "Media & Chat",
            TargetType = TimerTargetType.Group,
            GroupId = grp.Id,
            LimitSeconds = 1800
        };

        var state = new PersistedAppState
        {
            Groups = { [grp.Id] = grp },
            Timers = { [timer.Id] = timer }
        };

        // msedge.exe with non-matching URL/title does NOT tick; matching youtube.com or unrestricted Discord.exe DOES tick
        var nonMatchingEdge = new ActiveWindowSnapshotLite("msedge.exe", 10, "Wikipedia - Microsoft Edge", 101, "https://en.wikipedia.org");
        var matchingEdge = new ActiveWindowSnapshotLite("msedge.exe", 10, "Saved Tab - Microsoft Edge", 102, "https://www.youtube.com/watch?v=1");
        var discordWin = new ActiveWindowSnapshotLite("Discord.exe", 11, "#general - Discord", 103);

        Assert.False(engine.ShouldIncrementTimerOnTick(
            timer, state.Groups, null, new BackgroundDetectionConfig { Enabled = false },
            nonMatchingEdge, new[] { nonMatchingEdge }, isAfk: false, explicitlyBlockedApps: new HashSet<string>()));

        Assert.True(engine.ShouldIncrementTimerOnTick(
            timer, state.Groups, null, new BackgroundDetectionConfig { Enabled = false },
            matchingEdge, new[] { matchingEdge }, isAfk: false, explicitlyBlockedApps: new HashSet<string>()));

        Assert.True(engine.ShouldIncrementTimerOnTick(
            timer, state.Groups, null, new BackgroundDetectionConfig { Enabled = false },
            discordWin, new[] { discordWin }, isAfk: false, explicitlyBlockedApps: new HashSet<string>()));

        // Exhausted group timer blocks Discord.exe whole process and only matching msedge.exe window HWND 102
        state.TimerUsage[timer.Id] = new TimerUsageState { TotalSeconds = 1805 };
        state.BlockedForToday[timer.Id] = "2026-11-28";

        var decision = engine.EvaluateEnforcement(
            state,
            new DateTime(2026, 11, 28, 12, 0, 0),
            new[] { nonMatchingEdge, matchingEdge, discordWin },
            new HashSet<string>(),
            reverseBlockingPaused: false);

        Assert.Contains("Discord.exe", decision.CloseWholeProcessApps);
        Assert.DoesNotContain("msedge.exe", decision.CloseWholeProcessApps);
        Assert.True(decision.CloseSpecificWindowsByApp.TryGetValue("msedge.exe", out var blockedEdgeHwnds));
        Assert.Contains((nint)102, blockedEdgeHwnds);
        Assert.DoesNotContain((nint)101, blockedEdgeHwnds);

        // Reverse mode with group member rules: allows matchingEdge + discordWin, closes nonMatchingEdge HWND 101 & Steam.exe
        timer.ReverseMode = true;
        var steamWin = new ActiveWindowSnapshotLite("Steam.exe", 12, "Steam", 104);
        var revDecision = engine.EvaluateEnforcement(
            state,
            new DateTime(2026, 11, 28, 12, 0, 0),
            new[] { nonMatchingEdge, matchingEdge, discordWin, steamWin },
            new HashSet<string>(),
            reverseBlockingPaused: false);

        Assert.True(revDecision.ReverseModeActive);
        Assert.Contains("Steam.exe", revDecision.CloseWholeProcessApps);
        Assert.DoesNotContain("Discord.exe", revDecision.CloseWholeProcessApps);
        Assert.True(revDecision.CloseSpecificWindowsByApp.TryGetValue("msedge.exe", out var revBlockedHwnds));
        Assert.Contains((nint)101, revBlockedHwnds);
        Assert.DoesNotContain((nint)102, revBlockedHwnds);

        // ConfigBackup v2 roundtrip & merge preserves MemberKeywordRules
        var backup = new ConfigBackupService();
        var json = backup.ExportJson(new AppSettings(), state, BackupSelection.All);
        Assert.True(backup.TryInspectJson(json, out var inspection, out var err));
        Assert.Null(err);
        Assert.NotNull(inspection);
        Assert.True(inspection!.RulesCount >= 1);

        var destState = new PersistedAppState
        {
            Groups =
            {
                [grp.Id] = new AppGroup
                {
                    Id = grp.Id,
                    Name = "Media & Chat",
                    AppNames = new List<string> { "msedge.exe" }
                }
            }
        };

        var (_, mergedState) = backup.ApplyImport(
            new AppSettings(),
            destState,
            inspection.Package,
            BackupSelection.All,
            BackupImportMode.Merge);

        Assert.True(mergedState.Groups[grp.Id].MemberKeywordRules.TryGetValue("msedge.exe", out var restoredRule));
        Assert.True(restoredRule!.Enabled);
        Assert.Equal(KeywordBlockMode.KeywordOnly, restoredRule.BlockMode);
        Assert.Contains("youtube.com", restoredRule.Keywords);
    }

    [Fact]
    public void UsageStatisticsService_HandlesNullHistory_InDayMode()
    {
        var svc = new UsageStatisticsService();
        var dayNames = new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

        var result = svc.Aggregate(null, StatsRangeMode.Day, new DateOnly(2026, 11, 28), dayNames);

        Assert.Equal(24, result.Timeline.Count);
        Assert.Equal(0, result.TotalSeconds);
        Assert.Empty(result.Apps);
        Assert.Empty(result.Websites);
    }

    [Fact]
    public void KeywordMatcher_ProtectsVpnProxiesAndSystemPathsFromReverseMode()
    {
        var matcher = new KeywordMatcherService();

        Assert.True(matcher.IsProtectedFromReverseBlock("openvpn.exe"));
        Assert.True(matcher.IsProtectedFromReverseBlock("wireguard.exe"));
        Assert.True(matcher.IsProtectedFromReverseBlock("amneziavpn.exe"));
        Assert.True(matcher.IsProtectedFromReverseBlock("v2rayn.exe"));
        Assert.True(matcher.IsProtectedFromReverseBlock("clash-verge.exe"));
        Assert.True(matcher.IsProtectedFromReverseBlock("tailscale.exe"));
        Assert.True(matcher.IsProtectedFromReverseBlock("warp-svc.exe"));
        Assert.True(matcher.IsProtectedFromReverseBlock("mullvad-vpn.exe"));
        Assert.True(matcher.IsProtectedFromReverseBlock("nekobox.exe"));

        Assert.True(matcher.IsProtectedFromReverseBlock("ShellHost.exe"));
        Assert.True(matcher.IsProtectedFromReverseBlock("SystemSettingsBroker.exe"));
        Assert.True(matcher.IsProtectedFromReverseBlock("msiexec.exe"));
        Assert.True(matcher.IsProtectedFromReverseBlock("custom_helper.exe", true, @"C:\Windows\System32\custom_helper.exe"));
        Assert.False(matcher.IsProtectedFromReverseBlock("Discord.exe", true, @"C:\Users\Demo\AppData\Local\Discord\Discord.exe"));
    }

    [Fact]
    public void RuleEngine_IsolatesBlockedTimersOnSameAppAndSkipsExplicitlyBlockedApps()
    {
        var matcher = new KeywordMatcherService();
        var evaluator = new ScheduleEvaluatorService();
        var engine = new RuleEngineService(matcher, evaluator);

        var ytTimer = new AppTimer { Id = "chrome-yt", AppName = "chrome.exe", LimitSeconds = 600 };
        var redditTimer = new AppTimer { Id = "chrome-reddit", AppName = "chrome.exe", LimitSeconds = 600 };

        var state = new PersistedAppState
        {
            Timers =
            {
                [ytTimer.Id] = ytTimer,
                [redditTimer.Id] = redditTimer
            },
            KeywordRulesByTimer =
            {
                [ytTimer.Id] = new KeywordRuleConfig
                {
                    Enabled = true,
                    BlockMode = KeywordBlockMode.KeywordOnly,
                    Keywords = new List<string> { "youtube.com" }
                },
                [redditTimer.Id] = new KeywordRuleConfig
                {
                    Enabled = true,
                    BlockMode = KeywordBlockMode.KeywordOnly,
                    Keywords = new List<string> { "reddit.com" }
                }
            },
            TimerUsage =
            {
                [ytTimer.Id] = new TimerUsageState { TotalSeconds = 605 },
                [redditTimer.Id] = new TimerUsageState { TotalSeconds = 120 }
            },
            BlockedForToday =
            {
                [ytTimer.Id] = "2026-11-28"
            }
        };

        var redditWin = new ActiveWindowSnapshotLite("chrome.exe", 10, "reddit.com - Google Chrome", 201);
        var decision = engine.EvaluateEnforcement(
            state,
            new DateTime(2026, 11, 28, 12, 0, 0),
            new[] { redditWin },
            new HashSet<string>(),
            reverseBlockingPaused: false);

        Assert.DoesNotContain("chrome.exe", decision.CloseWholeProcessApps);
        Assert.False(decision.CloseSpecificWindowsByApp.ContainsKey("chrome.exe"));

        Assert.False(engine.ShouldIncrementTimerOnTick(
            redditTimer,
            state.Groups,
            state.KeywordRulesByTimer[redditTimer.Id],
            new BackgroundDetectionConfig { Enabled = false },
            redditWin,
            new[] { redditWin },
            isAfk: false,
            explicitlyBlockedApps: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "chrome.exe" }));
    }

    [Fact]
    public void AppDiagnosticLogService_WritesDailyLogAndCrashLatestReport()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"timefence-log-test-{Guid.NewGuid():N}");
        try
        {
            var ensured = AppDiagnosticLogService.EnsureLogDirectoryExists(tempDir);
            Assert.True(Directory.Exists(ensured));

            AppDiagnosticLogService.LogInfo("UnitTest", "Monitoring loop initialized", tempDir);
            var agg = new AggregateException(
                "Background task failure",
                new InvalidOperationException("Simulated collection race"),
                new TimeoutException("Pipe timed out"));
            AppDiagnosticLogService.LogCrash("WinUI.UnhandledException", agg, "Crash on dashboard refresh", tempDir);

            var dailyPath = AppDiagnosticLogService.GetDailyLogPath(tempDir);
            var crashPath = AppDiagnosticLogService.GetLatestCrashPath(tempDir);

            Assert.True(File.Exists(dailyPath));
            Assert.True(File.Exists(crashPath));

            var dailyText = File.ReadAllText(dailyPath);
            var crashText = File.ReadAllText(crashPath);

            Assert.Contains("Monitoring loop initialized", dailyText);
            Assert.Contains("Crash on dashboard refresh", dailyText);
            Assert.Contains("InvalidOperationException", crashText);
            Assert.Contains("Simulated collection race", crashText);
            Assert.Contains("Pipe timed out", crashText);

            var staleLog = Path.Combine(tempDir, "timefence-2020-01-01.log");
            File.WriteAllText(staleLog, "old log");
            File.SetLastWriteTimeUtc(staleLog, DateTime.UtcNow.AddDays(-30));

            AppDiagnosticLogService.PruneOldLogs(14, tempDir);

            Assert.False(File.Exists(staleLog));
            Assert.True(File.Exists(dailyPath));
            Assert.True(File.Exists(crashPath));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void AppDiagnosticLogService_CapturesBreadcrumbsFirstChanceAndStaleSessionCrashRecovery()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"timefence-recovery-test-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);

            // Simulate a stale marker left behind by a crashed previous PID
            const int crashedPid = 999999;
            var staleMarkerPath = AppDiagnosticLogService.GetSessionMarkerPath(crashedPid, tempDir);
            File.WriteAllText(
                staleMarkerPath,
                $$"""{"Pid":{{crashedPid}},"StartedUtc":"2026-11-28T10:00:00Z","StartInTray":true,"LastBreadcrumb":"[Nav] -> Settings","UpdatedUtc":"2026-11-28T10:01:25Z"}""");

            AppDiagnosticLogService.BeginSession(startInTray: true, customDirectory: tempDir, queryWindowsEventLog: false);

            // Stale marker should be cleaned up and logged as CrashRecovery
            Assert.False(File.Exists(staleMarkerPath));
            var liveMarkerPath = AppDiagnosticLogService.GetSessionMarkerPath(Environment.ProcessId, tempDir);
            Assert.True(File.Exists(liveMarkerPath));

            var crashTextAfterRecovery = File.ReadAllText(AppDiagnosticLogService.GetLatestCrashPath(tempDir));
            Assert.Contains($"PID={crashedPid}", crashTextAfterRecovery);
            Assert.Contains("[Nav] -> Settings", crashTextAfterRecovery);
            Assert.Contains("[CrashRecovery]", crashTextAfterRecovery);

            // Breadcrumbs + FirstChance exceptions (cancels skipped) appear inside subsequent LogCrash output
            AppDiagnosticLogService.RecordBreadcrumb("Nav", "-> Settings", customDirectory: tempDir, persistMarker: true);
            AppDiagnosticLogService.RecordFirstChanceException(new OperationCanceledException("Ignored cancellation"));
            AppDiagnosticLogService.RecordFirstChanceException(new InvalidDataException("Simulated first-chance error"));

            AppDiagnosticLogService.LogCrash("NativeTest", new AccessViolationException("Simulated fatal crash"), "Testing ring buffers", tempDir);
            var latestCrash = File.ReadAllText(AppDiagnosticLogService.GetLatestCrashPath(tempDir));
            Assert.Contains("RecentBreadcrumbs", latestCrash);
            Assert.Contains("[Nav] -> Settings", latestCrash);
            Assert.Contains("RecentFirstChanceExceptions", latestCrash);
            Assert.Contains("InvalidDataException", latestCrash);
            Assert.DoesNotContain("OperationCanceledException", latestCrash);

            // Clean exit removes live session marker
            AppDiagnosticLogService.MarkSessionCleanExit(tempDir);
            Assert.False(File.Exists(liveMarkerPath));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
