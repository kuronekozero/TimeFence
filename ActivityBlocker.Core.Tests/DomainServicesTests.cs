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
            File.WriteAllText(Path.Combine(tempDir, "en.json"), """{"nav_dashboard": "🏠 Dashboard", "nav_about": "ℹ️ About"}""");
            File.WriteAllText(Path.Combine(tempDir, "ru.json"), """{"nav_dashboard": "🏠 Панель", "nav_about": "ℹ️ О программе"}""");

            var loc = new LocalizationService(tempDir);
            Assert.Equal("Dashboard", loc.GetClean("nav_dashboard", "Dashboard"));
            Assert.Equal("About", loc.GetClean("nav_about", "About"));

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
    public void StateRepository_ExportsAndImportsConfigurationBackup()
    {
        var state = new PersistedAppState
        {
            Timers = new Dictionary<string, AppTimer>
            {
                ["t1"] = new AppTimer { Id = "t1", AppName = "Steam.exe", LimitSeconds = 3600, DisplayName = "Steam" }
            },
            KeywordRulesByTimer = new Dictionary<string, KeywordRuleConfig>
            {
                ["t1"] = new KeywordRuleConfig { Enabled = true, Keywords = new List<string> { "store" } }
            },
            Schedules = new List<ScheduleBlock>
            {
                new ScheduleBlock
                {
                    Id = "s1",
                    AppNames = new List<string> { "Steam.exe" },
                    Date = new DateOnly(2026, 11, 26),
                    StartTime = new TimeOnly(18, 0),
                    EndTime = new TimeOnly(20, 0)
                }
            }
        };

        var settings = new AppSettings
        {
            Language = "ru",
            DarkModeEnabled = true,
            NotificationsEnabled = true,
            WarningWidgetEnabled = false,
            SoundEnabled = true,
            NotificationTimesMinutes = new List<int> { 10, 5 }
        };

        var json = StateRepositoryService.ExportBackupJson(state, settings);
        var ok = StateRepositoryService.TryImportBackupJson(json, out var parsed, out var err);

        Assert.True(ok, err);
        Assert.NotNull(parsed);
        Assert.Equal("ru", parsed!.Settings.Language);
        Assert.True(parsed.Settings.DarkModeEnabled);
        Assert.False(parsed.Settings.WarningWidgetEnabled);
        Assert.True(parsed.Settings.SoundEnabled);
        Assert.Single(parsed.Timers);
        Assert.Single(parsed.Schedules);
        Assert.Single(parsed.KeywordRulesByTimer["t1"].Keywords);

        Assert.False(StateRepositoryService.TryImportBackupJson("{not-valid", out _, out var parseErr));
        Assert.False(string.IsNullOrWhiteSpace(parseErr));
    }
}
