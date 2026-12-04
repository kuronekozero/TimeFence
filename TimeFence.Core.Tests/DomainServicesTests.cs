using TimeFence.Core.Models;
using TimeFence.Core.Services;
using Xunit;

namespace TimeFence.Core.Tests;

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
        Assert.True(matcher.IsProtectedSelfProgram("TimeFence.exe"));
        Assert.True(matcher.IsProtectedSelfProgram(@"C:\Program Files\TimeFence\TimeFence.WinUI.exe"));
        Assert.True(matcher.IsProtectedSelfProgram(@"C:\Program Files (x86)\Steam\steamapps\common\TimeFence\TimeFence.Watchdog.exe"));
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
            Assert.Equal("About", loc.GetClean("nav_about"));
            Assert.Equal("About", loc.GetClean("nav_about", "nav_about"));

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
    public void LocalizationService_SupportsChineseVariantsAndLocalizedLanguageDisplayNames()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ab_lang_variants_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, "en.json"), """{"language_option_japanese": "日本語 (Japanese)", "language_option_chinese": "简体中文 (Simplified Chinese)", "language_option_chinese_traditional": "繁體中文（台灣） (Traditional Chinese, Taiwan)", "language_option_chinese_hongkong": "繁體中文（香港） (Traditional Chinese, Hong Kong)", "about_contributors_heading": "CONTRIBUTORS"}""");
            File.WriteAllText(Path.Combine(tempDir, "jp.json"), """{"language_option_japanese": "日本語", "language_option_chinese": "简体中文（簡体中国語・中国大陸）", "language_option_chinese_traditional": "繁體中文（繁体中国語・台湾）", "language_option_chinese_hongkong": "繁體中文（繁体中国語・香港）", "about_contributors_heading": "協力者・翻訳者"}""");
            File.WriteAllText(Path.Combine(tempDir, "zh-CN.json"), """{"language_option_japanese": "日本語（日语）", "language_option_chinese": "简体中文（中国大陆）", "language_option_chinese_traditional": "繁體中文（繁体中文・台湾）", "language_option_chinese_hongkong": "繁體中文（繁体中文・香港）", "about_contributors_heading": "贡献者"}""");
            File.WriteAllText(Path.Combine(tempDir, "zh-TW.json"), """{"language_option_japanese": "日本語（日文）", "language_option_chinese": "简体中文（簡體中文・中國大陸）", "language_option_chinese_traditional": "繁體中文（台灣）", "language_option_chinese_hongkong": "繁體中文（香港）", "about_contributors_heading": "貢獻者"}""");
            File.WriteAllText(Path.Combine(tempDir, "zh-HK.json"), """{"language_option_japanese": "日本語（日文）", "language_option_chinese": "简体中文（簡體中文・中國大陸）", "language_option_chinese_traditional": "繁體中文（台灣）", "language_option_chinese_hongkong": "繁體中文（香港）", "about_contributors_heading": "貢獻者"}""");

            Assert.Equal(10, LocalizationService.AvailableLanguages.Count);
            Assert.Equal("zh-CN", LocalizationService.NormalizeLanguageCode("ch"));
            Assert.Equal("zh-CN", LocalizationService.NormalizeLanguageCode("zh_cn"));
            Assert.Equal("zh-TW", LocalizationService.NormalizeLanguageCode("zh-tw"));
            Assert.Equal("zh-HK", LocalizationService.NormalizeLanguageCode("ZH_HK"));
            Assert.Equal("en", LocalizationService.NormalizeLanguageCode("unknown"));

            var loc = new LocalizationService(tempDir);
            Assert.Equal("繁體中文（台灣） (Traditional Chinese, Taiwan)", loc.GetLocalizedLanguageDisplayNames()[8]);
            Assert.Equal("繁體中文（香港） (Traditional Chinese, Hong Kong)", loc.GetLocalizedLanguageDisplayNames()[9]);

            loc.SetLanguage("ch");
            Assert.Equal("zh-CN", loc.CurrentLanguage);
            Assert.Equal("贡献者", loc.GetClean("about_contributors_heading"));

            loc.SetLanguage("zh-tw");
            Assert.Equal("zh-TW", loc.CurrentLanguage);
            Assert.Equal("貢獻者", loc.GetClean("about_contributors_heading"));
            var twNames = loc.GetLocalizedLanguageDisplayNames();
            Assert.Equal("繁體中文（台灣）", twNames[8]);
            Assert.Equal("繁體中文（香港）", twNames[9]);

            loc.SetLanguage("zh-HK");
            Assert.Equal("zh-HK", loc.CurrentLanguage);
            Assert.Equal("繁體中文（香港）", loc.GetLocalizedLanguageDisplayNames()[9]);

            loc.SetLanguage("jp");
            Assert.Equal("jp", loc.CurrentLanguage);
            Assert.Equal("協力者・翻訳者", loc.GetClean("about_contributors_heading"));
            Assert.Equal("繁體中文（繁体中国語・台湾）", loc.GetLocalizedLanguageDisplayNames()[8]);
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
    public void AppDataPaths_ResolvesTimeFenceDirectories()
    {
        Assert.Equal("TimeFence", AppDataPaths.PrimaryFolderName);
        Assert.Equal("TimeFenceData", AppDataPaths.PortableFallbackFolderName);
        Assert.EndsWith("TimeFence", AppDataPaths.DefaultDataDirectory, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(Path.Combine("TimeFence", "logs"), AppDataPaths.LogsDirectory, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(Path.Combine("TimeFence", "bug_reports"), AppDataPaths.BugReportsDirectory, StringComparison.OrdinalIgnoreCase);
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
            new HashSet<string>());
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
            new HashSet<string>());

        Assert.Contains("Discord.exe", decision.CloseWholeProcessApps);
        Assert.DoesNotContain("msedge.exe", decision.CloseWholeProcessApps);
        Assert.True(decision.CloseSpecificWindowsByApp.TryGetValue("msedge.exe", out var blockedEdgeHwnds));
        Assert.Contains((nint)102, blockedEdgeHwnds);
        Assert.DoesNotContain((nint)101, blockedEdgeHwnds);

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
            new HashSet<string>());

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

    [Fact]
    public void BugReportService_PackagesLogsEvenWhenSharedLockedAndBuildsGitHubIssueUri()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"timefence-bugreport-test-{Guid.NewGuid():N}");
        var logsDir = Path.Combine(tempRoot, "logs");
        var outDir = Path.Combine(tempRoot, "reports");
        try
        {
            Directory.CreateDirectory(logsDir);
            var dailyLog = Path.Combine(logsDir, "timefence-2026-11-29.log");
            var crashLog = Path.Combine(logsDir, "crash-latest.log");
            File.WriteAllText(crashLog, "CRASH DETAILS: NullReferenceException at TestFrame");

            var svc = new BugReportService();

            // Hold dailyLog open for writing with FileShare.ReadWrite just like live app logging
            using (var writerLock = new FileStream(dailyLog, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
            using (var sw = new StreamWriter(writerLock))
            {
                sw.WriteLine("[INFO] Active session line");
                sw.Flush();

                var inventory = svc.InspectLogs(logsDir);
                Assert.Equal(2, inventory.FileCount);
                Assert.True(inventory.HasCrashReport);
                Assert.True(inventory.TotalBytes > 0);

                var withLogs = svc.CreateBugReportBundle(
                    new BugReportRequest(
                        "Clicked statistics tab and saw an issue.",
                        IncludeLogs: true,
                        AppVersion: "1.0.1",
                        Edition: "Windows Standalone",
                        LanguageCode: "en"),
                    customLogDirectory: logsDir,
                    customOutputDirectory: outDir);

                Assert.True(File.Exists(withLogs.ZipFilePath));
                Assert.Equal(2, withLogs.IncludedLogFiles);
                Assert.StartsWith("https://github.com/kuronekozero/TimeFence/issues/new?", withLogs.GitHubNewIssueUri, StringComparison.Ordinal);
                Assert.Contains("v1.0.1", withLogs.IssueTitle, StringComparison.Ordinal);
                Assert.Contains("Clicked statistics tab", withLogs.IssueBody, StringComparison.Ordinal);
                Assert.DoesNotContain("gmail", withLogs.IssueBody, StringComparison.OrdinalIgnoreCase);

                using var archive = System.IO.Compression.ZipFile.OpenRead(withLogs.ZipFilePath);
                var entryNames = archive.Entries.Select(e => e.FullName).ToList();
                Assert.Contains("report_summary.txt", entryNames);
                Assert.Contains("logs/crash-latest.log", entryNames);
                Assert.Contains("logs/timefence-2026-11-29.log", entryNames);

                using var summaryReader = new StreamReader(archive.GetEntry("report_summary.txt")!.Open());
                var summaryText = summaryReader.ReadToEnd();
                Assert.Contains("App Version:     v1.0.1", summaryText, StringComparison.Ordinal);
                Assert.Contains("Clicked statistics tab and saw an issue.", summaryText);
                Assert.Contains("Windows Standalone", summaryText);
            }

            // When IncludeLogs is false, no log entries should be packed
            var noLogs = svc.CreateBugReportBundle(
                new BugReportRequest("UI typo report", IncludeLogs: false, "1.0.1", "Windows Standalone", "en"),
                customLogDirectory: logsDir,
                customOutputDirectory: outDir);
            Assert.Equal(0, noLogs.IncludedLogFiles);
            using var archiveNoLogs = System.IO.Compression.ZipFile.OpenRead(noLogs.ZipFilePath);
            Assert.DoesNotContain(archiveNoLogs.Entries, e => e.FullName.StartsWith("logs/", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void RuleEngine_CalculatesKeywordSpecificPreviousUsageWithoutLeakingWholeBrowserOrYesterday()
    {
        var matcher = new KeywordMatcherService();
        var evaluator = new ScheduleEvaluatorService();
        var engine = new RuleEngineService(matcher, evaluator);

        var today = new DateOnly(2026, 11, 29);
        var yesterday = new DateTime(2026, 11, 28, 22, 0, 0);
        var state = new PersistedAppState
        {
            AppUsage =
            {
                ["msedge.exe"] = new AppUsageRecord { TotalSeconds = 9999, LastUsed = DateTimeOffset.Now },
                ["Steam.exe"] = new AppUsageRecord { TotalSeconds = 7200, LastUsed = new DateTimeOffset(yesterday) }
            }
        };

        // Today: 1 hour total on msedge.exe (10m YouTube Music, 50m GitHub) and 20m on Discord.exe
        UsageStatisticsService.RecordUsageTick(
            state,
            "msedge.exe",
            "YouTube Music - Microsoft Edge",
            new DateTime(2026, 11, 29, 9, 0, 0),
            600,
            "https://music.youtube.com/");
        UsageStatisticsService.RecordUsageTick(
            state,
            "msedge.exe",
            "GitHub - Microsoft Edge",
            new DateTime(2026, 11, 29, 9, 15, 0),
            3000,
            "https://github.com/");
        UsageStatisticsService.RecordUsageTick(
            state,
            "Discord.exe",
            "#general - Discord",
            new DateTime(2026, 11, 29, 10, 0, 0),
            1200);

        // Website keyword rule returns ONLY YouTube's 600s (not 3600s today or 9999s AppUsage, no double-counting)
        var ytKw = new KeywordRuleConfig
        {
            Enabled = true,
            Keywords = new List<string> { "youtube.com", "youtube" },
            BlockMode = KeywordBlockMode.KeywordOnly
        };
        Assert.Equal(
            600,
            engine.CalculatePreviousUsageSeconds(state, today, TimerTargetType.App, "msedge.exe", null, ytKw));

        // Reverse keyword rule counts today's browser time EXCEPT matching site
        var ytReverseKw = new KeywordRuleConfig
        {
            Enabled = true,
            ReverseMatching = true,
            Keywords = new List<string> { "youtube.com" }
        };
        Assert.Equal(
            3000,
            engine.CalculatePreviousUsageSeconds(state, today, TimerTargetType.App, "msedge.exe", null, ytReverseKw));

        // Whole-browser timer without keywords gets today's full 3600s (not stale 9999s AppUsage)
        Assert.Equal(
            3600,
            engine.CalculatePreviousUsageSeconds(state, today, TimerTargetType.App, "msedge.exe", null, null));

        // Yesterday-only AppUsage does not leak into today's timer
        Assert.Equal(
            0,
            engine.CalculatePreviousUsageSeconds(state, today, TimerTargetType.App, "Steam.exe", null, null));

        // Non-browser app with keyword rule avoids adding unrelated whole-app usage
        var discordKw = new KeywordRuleConfig { Enabled = true, Keywords = new List<string> { "#general" } };
        Assert.Equal(
            0,
            engine.CalculatePreviousUsageSeconds(state, today, TimerTargetType.App, "Discord.exe", null, discordKw));

        // Group timer respects MemberKeywordRules (600s YouTube on msedge.exe + 1200s unrestricted Discord.exe = 1800s)
        var grp = new AppGroup
        {
            Id = "grp-focus",
            Name = "Media & Chat",
            AppNames = new List<string> { "msedge.exe", "Discord.exe" },
            MemberKeywordRules = new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase)
            {
                ["msedge.exe"] = ytKw
            }
        };
        state.Groups[grp.Id] = grp;
        Assert.Equal(
            1800,
            engine.CalculatePreviousUsageSeconds(state, today, TimerTargetType.Group, grp.Name, grp.Id, null));
    }

    [Fact]
    public void RuleEngine_And_KeywordMatcher_IsolateMultipleWebsiteFiltersOnSameBrowser()
    {
        var matcher = new KeywordMatcherService();
        var evaluator = new ScheduleEvaluatorService();
        var engine = new RuleEngineService(matcher, evaluator);

        var ytTimer = new AppTimer { Id = "t-yt", AppName = "msedge.exe", LimitSeconds = 1800 };
        var tgTimer = new AppTimer { Id = "t-tg", AppName = "msedge.exe", LimitSeconds = 1800 };
        var ytKw = new KeywordRuleConfig { Enabled = true, BlockMode = KeywordBlockMode.KeywordOnly, Keywords = new List<string> { "https://www.youtube.com/" } };
        var tgKw = new KeywordRuleConfig { Enabled = true, BlockMode = KeywordBlockMode.KeywordOnly, Keywords = new List<string> { "telegram" } };

        var bgOff = new BackgroundDetectionConfig { Enabled = false };
        var bgOn = new BackgroundDetectionConfig { Enabled = true };
        var openTabs = new[] { "YouTube Music", "Telegram Web", "GitHub" };

        // Opening YouTube Music in Edge while Telegram is open in another background tab:
        // Only YouTube ticks; Telegram must stay false when BackgroundDetection is disabled.
        var fgYouTubeMusic = new ActiveWindowSnapshotLite(
            "msedge.exe", 101, "YouTube Music - Personal - Microsoft Edge", 500,
            "https://music.youtube.com/watch?v=1", openTabs);

        Assert.True(engine.ShouldIncrementTimerOnTick(
            ytTimer, null, ytKw, bgOff, fgYouTubeMusic, new[] { fgYouTubeMusic }, false, new HashSet<string>()));
        Assert.False(engine.ShouldIncrementTimerOnTick(
            tgTimer, null, tgKw, bgOff, fgYouTubeMusic, new[] { fgYouTubeMusic }, false, new HashSet<string>()));

        // Switching to GitHub stops both BG-off timers immediately even if YouTube & Telegram tabs remain open
        var fgGitHub = new ActiveWindowSnapshotLite(
            "msedge.exe", 101, "github.com/user/repo - Personal - Microsoft Edge", 500,
            "https://github.com/user/repo", openTabs);

        Assert.False(engine.ShouldIncrementTimerOnTick(
            ytTimer, null, ytKw, bgOff, fgGitHub, new[] { fgGitHub }, false, new HashSet<string>()));
        Assert.False(engine.ShouldIncrementTimerOnTick(
            tgTimer, null, tgKw, bgOff, fgGitHub, new[] { fgGitHub }, false, new HashSet<string>()));

        // Mixed mode on same browser: YouTube has BG=ON while Telegram has BG=OFF.
        // On GitHub, only YouTube (BG=ON) increments from OpenTabTitles; Telegram (BG=OFF) still ignores OpenTabTitles.
        Assert.True(engine.ShouldIncrementTimerOnTick(
            ytTimer, null, ytKw, bgOn, fgGitHub, new[] { fgGitHub }, false, new HashSet<string>()));
        Assert.False(engine.ShouldIncrementTimerOnTick(
            tgTimer, null, tgKw, bgOff, fgGitHub, new[] { fgGitHub }, false, new HashSet<string>()));

        // Subdomain keyword stays specific ("music.youtube.com" does not match regular "www.youtube.com")
        var musicOnlyKw = new KeywordRuleConfig { Enabled = true, Keywords = new List<string> { "https://music.youtube.com/" } };
        Assert.False(matcher.ShouldTrackTimer(musicOnlyKw, "Video - Microsoft Edge", "https://www.youtube.com/watch?v=1"));
        Assert.True(matcher.ShouldTrackTimer(musicOnlyKw, "Song - Microsoft Edge", "https://music.youtube.com/watch?v=1"));
    }

    [Fact]
    public void Schedule_RespectsGroupMemberKeywordRulesAndReverseMatching_WithoutBlockingUnrelatedSites()
    {
        var matcher = new KeywordMatcherService();
        var evaluator = new ScheduleEvaluatorService();
        var engine = new RuleEngineService(matcher, evaluator);

        var grp = new AppGroup
        {
            Id = "grp-study",
            Name = "Study Block",
            AppNames = new List<string> { "msedge.exe", "Steam.exe" },
            MemberKeywordRules = new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase)
            {
                ["msedge.exe"] = new KeywordRuleConfig
                {
                    Enabled = true,
                    ReverseMatching = false,
                    CaseSensitive = false,
                    BlockMode = KeywordBlockMode.FullApp,
                    Keywords = new List<string> { "youtube" }
                }
            }
        };

        var sched = new ScheduleBlock
        {
            Id = "sched-study",
            GroupIds = new List<string> { grp.Id },
            Date = new DateOnly(2026, 11, 29),
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(12, 0),
            RuleMode = ScheduleRuleMode.FullBlock
        };

        var state = new PersistedAppState
        {
            Groups = { [grp.Id] = grp },
            Schedules = { sched }
        };

        var activeAt = new DateTime(2026, 11, 29, 10, 0, 0);

        // Unrestricted Steam.exe is whole-blocked, but keyword-filtered msedge.exe is NOT unconditionally whole-blocked
        var unconditionalBlocked = evaluator.GetAppsBlockedAt(state.Schedules, activeAt, state.Groups);
        Assert.Contains("Steam.exe", unconditionalBlocked);
        Assert.DoesNotContain("msedge.exe", unconditionalBlocked);

        // Opening GitHub in msedge.exe is allowed; Steam.exe is blocked
        var edgeGitHub = new ActiveWindowSnapshotLite("msedge.exe", 10, "GitHub - Microsoft Edge", 101, "https://github.com");
        var steamWin = new ActiveWindowSnapshotLite("Steam.exe", 20, "Steam", 201);
        var dGitHub = engine.EvaluateEnforcement(state, activeAt, new[] { edgeGitHub, steamWin }, new HashSet<string>());
        Assert.DoesNotContain("msedge.exe", dGitHub.CloseWholeProcessApps);
        Assert.False(dGitHub.CloseSpecificWindowsByApp.ContainsKey("msedge.exe"));
        Assert.Contains("Steam.exe", dGitHub.CloseWholeProcessApps);

        // Opening YouTube Music in msedge.exe triggers enforcement
        var edgeYouTube = new ActiveWindowSnapshotLite("msedge.exe", 10, "YouTube Music - Microsoft Edge", 102, "https://music.youtube.com");
        var dYouTube = engine.EvaluateEnforcement(state, activeAt, new[] { edgeYouTube }, new HashSet<string>());
        Assert.Contains("msedge.exe", dYouTube.CloseWholeProcessApps);

        // ReverseMatching = true + KeywordOnly: allow ONLY YouTube, close only non-matching GitHub window (101)
        grp.MemberKeywordRules["msedge.exe"].ReverseMatching = true;
        grp.MemberKeywordRules["msedge.exe"].BlockMode = KeywordBlockMode.KeywordOnly;
        var dReverse = engine.EvaluateEnforcement(state, activeAt, new[] { edgeGitHub, edgeYouTube }, new HashSet<string>());
        Assert.DoesNotContain("msedge.exe", dReverse.CloseWholeProcessApps);
        Assert.True(dReverse.CloseSpecificWindowsByApp.TryGetValue("msedge.exe", out var reverseHwnds));
        Assert.Contains((nint)101, reverseHwnds);
        Assert.DoesNotContain((nint)102, reverseHwnds);
    }

    [Fact]
    public void Schedule_DirectAppKeywordRules_WorkAcrossFullBlockTimeLimitRecurringAndBackup()
    {
        var matcher = new KeywordMatcherService();
        var evaluator = new ScheduleEvaluatorService();
        var engine = new RuleEngineService(matcher, evaluator);

        var rules = new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase)
        {
            ["msedge.exe"] = new KeywordRuleConfig
            {
                Enabled = true,
                ReverseMatching = false,
                CaseSensitive = false,
                BlockMode = KeywordBlockMode.KeywordOnly,
                Keywords = new List<string> { "youtube.com", "youtube" }
            }
        };

        var recurring = evaluator.CreateRecurringBlocks(
            new[] { "msedge.exe", "Discord.exe" },
            new DateOnly(2026, 11, 29),
            new TimeOnly(14, 0),
            new TimeOnly(16, 0),
            repeatEveryDay: true,
            repeatDays: Array.Empty<DayOfWeek>(),
            horizonWeeks: 1,
            ruleMode: ScheduleRuleMode.FullBlock,
            appKeywordRules: rules);

        Assert.Equal(7, recurring.Count);
        Assert.True(recurring[0].AppKeywordRules.ContainsKey("msedge.exe"));
        Assert.False(recurring[0].AppKeywordRules.ContainsKey("Discord.exe"));

        var state = new PersistedAppState
        {
            Schedules = { recurring[0] }
        };

        var activeAt = new DateTime(2026, 11, 29, 15, 0, 0);
        var edgeGitHub = new ActiveWindowSnapshotLite("msedge.exe", 10, "GitHub - Microsoft Edge", 101, "https://github.com");
        var edgeYouTube = new ActiveWindowSnapshotLite("msedge.exe", 10, "YouTube - Microsoft Edge", 102, "https://www.youtube.com");
        var discordWin = new ActiveWindowSnapshotLite("Discord.exe", 30, "Discord", 301);

        // FullBlock: unrestricted Discord.exe is whole-closed; msedge.exe only closes YouTube HWND 102
        var dFull = engine.EvaluateEnforcement(state, activeAt, new[] { edgeGitHub, edgeYouTube, discordWin }, new HashSet<string>());
        Assert.Contains("Discord.exe", dFull.CloseWholeProcessApps);
        Assert.DoesNotContain("msedge.exe", dFull.CloseWholeProcessApps);
        Assert.True(dFull.CloseSpecificWindowsByApp.TryGetValue("msedge.exe", out var blockedEdge));
        Assert.Contains((nint)102, blockedEdge);
        Assert.DoesNotContain((nint)101, blockedEdge);

        // TimeLimit schedule respects KeywordOnly once ScheduleLimitUsage reaches TimeLimitSeconds
        var timedSched = new ScheduleBlock
        {
            Id = "sched-timed",
            AppNames = new List<string> { "msedge.exe" },
            Date = new DateOnly(2026, 11, 29),
            StartTime = new TimeOnly(16, 30),
            EndTime = new TimeOnly(18, 0),
            RuleMode = ScheduleRuleMode.TimeLimit,
            TimeLimitSeconds = 60,
            AppKeywordRules = ScheduleEvaluatorService.CloneRulesForApps(rules, new[] { "msedge.exe" })
        };
        state.Schedules.Add(timedSched);
        var usageKey = ScheduleEvaluatorService.BuildScheduleUsageKey(timedSched.Id, "msedge.exe");
        state.ScheduleLimitUsage[usageKey] = new TimerUsageState { TotalSeconds = 65 };

        var dTimed = engine.EvaluateEnforcement(
            state,
            new DateTime(2026, 11, 29, 17, 0, 0),
            new[] { edgeGitHub, edgeYouTube },
            new HashSet<string>());
        Assert.DoesNotContain("msedge.exe", dTimed.CloseWholeProcessApps);
        Assert.True(dTimed.CloseSpecificWindowsByApp.TryGetValue("msedge.exe", out var timedHwnds));
        Assert.Contains((nint)102, timedHwnds);
        Assert.DoesNotContain((nint)101, timedHwnds);

        // ConfigBackup v2 roundtrip & inspection counts AppKeywordRules cleanly
        var backup = new ConfigBackupService();
        var json = backup.ExportJson(new AppSettings(), state, BackupSelection.All);
        Assert.True(backup.TryInspectJson(json, out var inspection, out var err));
        Assert.Null(err);
        Assert.NotNull(inspection);
        Assert.True(inspection!.RulesCount >= 2);
        var (_, restored) = backup.ApplyImport(new AppSettings(), new PersistedAppState(), inspection.Package, BackupSelection.All, BackupImportMode.Replace);
        Assert.True(restored.Schedules[0].AppKeywordRules.TryGetValue("msedge.exe", out var restoredRule));
        Assert.True(restoredRule!.Enabled);
        Assert.Contains("youtube.com", restoredRule.Keywords);
    }

    [Fact]
    public void DailyReset_TriggersAtConfiguredSameDayBoundary_EvenAfterMidnightResetOrRestart()
    {
        // 1. Fresh install at 01:00 with reset set to 04:00 -> must NOT block 04:00 reset on same day
        var stateFresh = new PersistedAppState();
        var settings0400 = new AppSettings { DailyResetEnabled = true, DailyResetHour = 4, DailyResetMinute = 0 };

        Assert.Equal(
            DailyResetEvaluationResult.BaselineInitialized,
            RuleEngineService.EvaluateAndApplyDailyReset(stateFresh, settings0400, new DateTime(2026, 11, 30, 1, 0, 0)));

        stateFresh.Timers["t1"] = new AppTimer { Id = "t1", AppName = "Steam.exe", LimitSeconds = 1800, UsageOffsetSeconds = 120 };
        stateFresh.TimerUsage["t1"] = new TimerUsageState { TotalSeconds = 900, LastUpdate = new DateTimeOffset(new DateTime(2026, 11, 30, 2, 30, 0)) };
        stateFresh.AppUsage["Steam.exe"] = new AppUsageRecord { TotalSeconds = 900, LastUsed = new DateTimeOffset(new DateTime(2026, 11, 30, 2, 30, 0)) };
        stateFresh.ScheduleLimitUsage["s1:steam.exe"] = new TimerUsageState { TotalSeconds = 300, LastUpdate = new DateTimeOffset(new DateTime(2026, 11, 30, 2, 30, 0)) };
        stateFresh.BlockedForToday["t1"] = "2026-11-30";

        // At 03:59 -> still before 04:00 boundary -> keeps usage
        Assert.Equal(
            DailyResetEvaluationResult.NoAction,
            RuleEngineService.EvaluateAndApplyDailyReset(stateFresh, settings0400, new DateTime(2026, 11, 30, 3, 59, 59)));
        Assert.Equal(900, stateFresh.TimerUsage["t1"].TotalSeconds);

        // At 04:00:00 -> resets all counters including UsageOffsetSeconds, ScheduleLimitUsage, BlockedForToday
        Assert.Equal(
            DailyResetEvaluationResult.ResetApplied,
            RuleEngineService.EvaluateAndApplyDailyReset(stateFresh, settings0400, new DateTime(2026, 11, 30, 4, 0, 0)));
        Assert.Equal(0, stateFresh.TimerUsage["t1"].TotalSeconds);
        Assert.Equal(0, stateFresh.Timers["t1"].UsageOffsetSeconds);
        Assert.Equal(0, stateFresh.AppUsage["Steam.exe"].TotalSeconds);
        Assert.Empty(stateFresh.ScheduleLimitUsage);
        Assert.Empty(stateFresh.BlockedForToday);

        // 2. App already reset at 00:05; user tests changing reset time to 12:50 at 12:48 -> waits for 12:49, resets at 12:50 (and catches up on restart at 13:05)
        var settings0000 = new AppSettings { DailyResetEnabled = true, DailyResetHour = 0, DailyResetMinute = 0 };
        var settings1250 = new AppSettings { DailyResetEnabled = true, DailyResetHour = 12, DailyResetMinute = 50 };
        var stateMidday = new PersistedAppState
        {
            LastDailyResetDate = "2026-11-30",
            LastDailyResetAtUtc = new DateTimeOffset(new DateTime(2026, 11, 30, 0, 5, 0)).ToUniversalTime(),
            TimerUsage = { ["t1"] = new TimerUsageState { TotalSeconds = 600, LastUpdate = new DateTimeOffset(new DateTime(2026, 11, 30, 12, 40, 0)) } }
        };

        Assert.False(RuleEngineService.AdjustDailyResetBaselineOnSettingsChanged(
            stateMidday, settings0000, settings1250, new DateTime(2026, 11, 30, 12, 48, 0)));
        Assert.Equal(
            DailyResetEvaluationResult.NoAction,
            RuleEngineService.EvaluateAndApplyDailyReset(stateMidday, settings1250, new DateTime(2026, 11, 30, 12, 49, 0)));
        Assert.Equal(600, stateMidday.TimerUsage["t1"].TotalSeconds);

        // Simulate restart missed 12:50 and reopened at 13:05 -> still resets!
        Assert.Equal(
            DailyResetEvaluationResult.ResetApplied,
            RuleEngineService.EvaluateAndApplyDailyReset(stateMidday, settings1250, new DateTime(2026, 11, 30, 13, 5, 0)));
        Assert.Equal(0, stateMidday.TimerUsage["t1"].TotalSeconds);

        // 3. Legacy state migration: old version stamped LastDailyResetDate = today with null LastDailyResetAtUtc
        var legacyStuck = new PersistedAppState
        {
            LastDailyResetDate = "2026-11-30",
            LastDailyResetAtUtc = null,
            TimerUsage = { ["t1"] = new TimerUsageState { TotalSeconds = 420 } }
        };
        Assert.Equal(
            DailyResetEvaluationResult.ResetApplied,
            RuleEngineService.EvaluateAndApplyDailyReset(legacyStuck, settings0400, new DateTime(2026, 11, 30, 13, 5, 0)));
        Assert.Equal(0, legacyStuck.TimerUsage["t1"].TotalSeconds);
        Assert.NotNull(legacyStuck.LastDailyResetAtUtc);

        // 4. Changing 00:00 -> 04:00 in the evening (22:00) must NOT wipe tonight's timers immediately, then resets next morning at 04:00
        var stateEvening = new PersistedAppState
        {
            LastDailyResetDate = "2026-11-30",
            LastDailyResetAtUtc = new DateTimeOffset(new DateTime(2026, 11, 30, 0, 5, 0)).ToUniversalTime(),
            TimerUsage = { ["t1"] = new TimerUsageState { TotalSeconds = 1200 } }
        };
        Assert.True(RuleEngineService.AdjustDailyResetBaselineOnSettingsChanged(
            stateEvening, settings0000, settings0400, new DateTime(2026, 11, 30, 22, 0, 0)));
        Assert.Equal(
            DailyResetEvaluationResult.NoAction,
            RuleEngineService.EvaluateAndApplyDailyReset(stateEvening, settings0400, new DateTime(2026, 11, 30, 22, 0, 1)));
        Assert.Equal(1200, stateEvening.TimerUsage["t1"].TotalSeconds);

        Assert.Equal(
            DailyResetEvaluationResult.ResetApplied,
            RuleEngineService.EvaluateAndApplyDailyReset(stateEvening, settings0400, new DateTime(2026, 12, 1, 4, 0, 0)));
        Assert.Equal(0, stateEvening.TimerUsage["t1"].TotalSeconds);

        // 5. DailyResetEnabled = false never resets
        stateEvening.TimerUsage["t1"].TotalSeconds = 500;
        var disabledSettings = new AppSettings { DailyResetEnabled = false, DailyResetHour = 4, DailyResetMinute = 0 };
        Assert.Equal(
            DailyResetEvaluationResult.NoAction,
            RuleEngineService.EvaluateAndApplyDailyReset(stateEvening, disabledSettings, new DateTime(2026, 12, 2, 12, 0, 0)));
        Assert.Equal(500, stateEvening.TimerUsage["t1"].TotalSeconds);
    }

    [Fact]
    public void ExcludeKeywords_IgnoresAllowedUrlsWithoutTriggeringOnUnrelatedSites_AndPersistsAcrossRulesAndBackup()
    {
        var matcher = new KeywordMatcherService();
        var evaluator = new ScheduleEvaluatorService();
        var engine = new RuleEngineService(matcher, evaluator);
        var backup = new ConfigBackupService();

        // Exact user scenario: include "web.telegram.org", exclude specific chat URL "https://web.telegram.org/a/#612694173"
        var tgIncludeWithChatException = new KeywordRuleConfig
        {
            Enabled = true,
            ReverseMatching = false,
            CaseSensitive = false,
            BlockMode = KeywordBlockMode.KeywordOnly,
            Keywords = new List<string> { "web.telegram.org" },
            ExcludeKeywords = new List<string> { "https://web.telegram.org/a/#612694173" }
        };

        // 1. Allowed Telegram chat -> must NOT track and must NOT block
        const string allowedTitle = "Telegram - https://web.telegram.org/a/#612694173 - Microsoft Edge";
        Assert.False(matcher.ShouldTrackTimer(tgIncludeWithChatException, allowedTitle));
        Assert.False(matcher.ShouldBlockApplicationNow(tgIncludeWithChatException, allowedTitle));

        // 2. Other Telegram chat -> MUST track and block
        const string otherChatTitle = "Telegram - https://web.telegram.org/a/#999888777 - Microsoft Edge";
        Assert.True(matcher.ShouldTrackTimer(tgIncludeWithChatException, otherChatTitle));
        Assert.True(matcher.ShouldBlockApplicationNow(tgIncludeWithChatException, otherChatTitle));

        // 3. Unrelated website (GitHub, YouTube) -> must NOT track and must NOT block
        const string githubTitle = "GitHub - https://github.com/user/repo - Microsoft Edge";
        Assert.False(matcher.ShouldTrackTimer(tgIncludeWithChatException, githubTitle));
        Assert.False(matcher.ShouldBlockApplicationNow(tgIncludeWithChatException, githubTitle));

        // 4. Background tab isolation: allowed chat open + GitHub open -> false; allowed chat + other Telegram chat open -> true
        var timer = new AppTimer { Id = "t-tg-exc", AppName = "msedge.exe", LimitSeconds = 600 };
        var bgOn = new BackgroundDetectionConfig { Enabled = true };
        var fgGithubAllowedTabs = new ActiveWindowSnapshotLite(
            "msedge.exe",
            101,
            githubTitle,
            1001,
            "https://github.com/user/repo",
            new[] { "https://web.telegram.org/a/#612694173", "https://github.com/user/repo" });
        Assert.False(engine.ShouldIncrementTimerOnTick(
            timer, null, tgIncludeWithChatException, bgOn, fgGithubAllowedTabs, new[] { fgGithubAllowedTabs }, false, new HashSet<string>()));

        var fgGithubOtherTgTab = new ActiveWindowSnapshotLite(
            "msedge.exe",
            101,
            githubTitle,
            1001,
            "https://github.com/user/repo",
            new[] { "https://web.telegram.org/a/#612694173", "https://web.telegram.org/a/#999888777" });
        Assert.True(engine.ShouldIncrementTimerOnTick(
            timer, null, tgIncludeWithChatException, bgOn, fgGithubOtherTgTab, new[] { fgGithubOtherTgTab }, false, new HashSet<string>()));

        // 5. Exclude-only rule (empty Keywords, non-empty ExcludeKeywords) -> tracks/blocks everything except excluded keyword
        var excludeOnlyRule = new KeywordRuleConfig
        {
            Enabled = true,
            ReverseMatching = false,
            BlockMode = KeywordBlockMode.KeywordOnly,
            Keywords = new List<string>(),
            ExcludeKeywords = new List<string> { "https://web.telegram.org/a/#612694173" }
        };
        Assert.True(ScheduleEvaluatorService.HasActiveKeywords(excludeOnlyRule));
        Assert.False(matcher.ShouldTrackTimer(excludeOnlyRule, allowedTitle));
        Assert.True(matcher.ShouldTrackTimer(excludeOnlyRule, otherChatTitle));
        Assert.True(matcher.ShouldTrackTimer(excludeOnlyRule, githubTitle));

        // 6. Include previous usage skips excluded URLs and counts only non-excluded matching Telegram sites
        var today = new DateOnly(2026, 11, 30);
        var prevState = new PersistedAppState
        {
            DailyHistory =
            {
                ["2026-11-30"] = new DailyUsageSnapshot
                {
                    Date = "2026-11-30",
                    Apps =
                    {
                        ["msedge.exe"] = new DailyAppStat { App = "msedge.exe", Seconds = 2400 }
                    },
                    Websites =
                    {
                        ["msedge.exe|tg-allowed"] = new DailyWebsiteStat
                        {
                            Browser = "msedge.exe",
                            Site = "web.telegram.org",
                            LastTitle = allowedTitle,
                            Seconds = 900
                        },
                        ["msedge.exe|tg-other"] = new DailyWebsiteStat
                        {
                            Browser = "msedge.exe",
                            Site = "web.telegram.org",
                            LastTitle = otherChatTitle,
                            Seconds = 420
                        },
                        ["msedge.exe|github.com"] = new DailyWebsiteStat
                        {
                            Browser = "msedge.exe",
                            Site = "github.com",
                            LastTitle = githubTitle,
                            Seconds = 1080
                        }
                    }
                }
            }
        };
        Assert.Equal(
            420,
            engine.CalculatePreviousUsageSeconds(
                prevState,
                today,
                TimerTargetType.App,
                "msedge.exe",
                null,
                tgIncludeWithChatException));

        // 7. Schedule evaluation respects ExcludeKeywords on per-app schedule rules
        var sched = new ScheduleBlock
        {
            Id = "sched-exc",
            AppNames = new List<string> { "msedge.exe" },
            AppKeywordRules = new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase)
            {
                ["msedge.exe"] = tgIncludeWithChatException
            },
            Date = today,
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(18, 0),
            RuleMode = ScheduleRuleMode.FullBlock
        };
        var schedState = new PersistedAppState { Schedules = { sched } };
        var duringSched = new DateTime(2026, 11, 30, 12, 0, 0);

        var allowedWin = new ActiveWindowSnapshotLite("msedge.exe", 10, allowedTitle, 201);
        var dAllowed = engine.EvaluateEnforcement(schedState, duringSched, new[] { allowedWin }, new HashSet<string>());
        Assert.False(dAllowed.CloseSpecificWindowsByApp.ContainsKey("msedge.exe"));
        Assert.DoesNotContain("msedge.exe", dAllowed.CloseWholeProcessApps);

        var otherTgWin = new ActiveWindowSnapshotLite("msedge.exe", 10, otherChatTitle, 202);
        var dOtherTg = engine.EvaluateEnforcement(schedState, duringSched, new[] { otherTgWin }, new HashSet<string>());
        Assert.True(dOtherTg.CloseSpecificWindowsByApp.TryGetValue("msedge.exe", out var closedHandles));
        Assert.Contains((nint)202, closedHandles);

        // 8. Backup export/import preserves ExcludeKeywords in timers, groups, and schedules
        var exportState = new PersistedAppState
        {
            Timers = { [timer.Id] = timer },
            KeywordRulesByTimer = { [timer.Id] = tgIncludeWithChatException },
            Groups =
            {
                ["grp-1"] = new AppGroup
                {
                    Id = "grp-1",
                    Name = "Browsers",
                    AppNames = new List<string> { "msedge.exe" },
                    MemberKeywordRules = new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["msedge.exe"] = tgIncludeWithChatException
                    }
                }
            },
            Schedules = { sched }
        };
        var json = backup.ExportJson(new AppSettings(), exportState, BackupSelection.All);
        Assert.True(backup.TryInspectJson(json, out var inspection, out var err));
        Assert.Null(err);
        Assert.NotNull(inspection);
        var (_, restored) = backup.ApplyImport(new AppSettings(), new PersistedAppState(), inspection!.Package, BackupSelection.All, BackupImportMode.Replace);
        Assert.Contains("https://web.telegram.org/a/#612694173", restored.KeywordRulesByTimer[timer.Id].ExcludeKeywords);
        Assert.Contains("https://web.telegram.org/a/#612694173", restored.Groups["grp-1"].MemberKeywordRules["msedge.exe"].ExcludeKeywords);
        Assert.Contains("https://web.telegram.org/a/#612694173", restored.Schedules[0].AppKeywordRules["msedge.exe"].ExcludeKeywords);
    }
}


