import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { createFallbackInitialState } from '../data/initialState.ts';
import {
  aggregateUsageStatistics,
  buildConfigBackupPackage,
  buildTimerDisplayName,
  classifyAppCategory,
  cleanTranslationText,
  extractWebsiteFromTitle,
  formatBudgetDuration,
  formatTimeDisplay,
  getAppAvatarLetter,
  getTodayIsoDate,
  inferActivityStatus,
  isProtectedSelfApp,
  isTimerActiveOnDate,
  isTimerExpired,
  matchesKeywords,
  normalizeDomainFromUrl,
  normalizeTimeInput,
  parseConfigBackupPackage,
  pickScheduleColor,
  shouldTimerBlockAppNow,
} from './formatters.ts';

describe('formatTimeDisplay and formatBudgetDuration', () => {
  it('formats zero-padded HH:MM:SS correctly', () => {
    assert.equal(formatTimeDisplay(0), '00:00:00');
    assert.equal(formatTimeDisplay(125), '00:02:05');
    assert.equal(formatTimeDisplay(5040), '01:24:00');
  });

  it('formats SVG budget durations consistently', () => {
    assert.equal(formatBudgetDuration(7200), '2 h 00 m');
    assert.equal(formatBudgetDuration(5040), '1 h 24 m');
    assert.equal(formatBudgetDuration(1920), '32 m');
    assert.equal(formatBudgetDuration(600), '10 m');
    assert.equal(formatBudgetDuration(125), '2 m 05 s');
    assert.equal(formatBudgetDuration(45), '45 s');
  });
});

describe('cleanTranslationText', () => {
  it('strips leading emoji and BMP info glyph without leaving stray variation selectors', () => {
    assert.equal(cleanTranslationText('ℹ️ О программе'), 'О программе');
    assert.equal(cleanTranslationText('ℹ О программе'), 'О программе');
    assert.equal(cleanTranslationText('🏠 Панель'), 'Панель');
    assert.equal(cleanTranslationText('⚙️ Settings'), 'Settings');
    assert.equal(cleanTranslationText('О программе'), 'О программе');
  });
});

describe('normalizeTimeInput', () => {
  it('normalizes valid HH:MM and HH inputs', () => {
    assert.equal(normalizeTimeInput('9:5'), '09:05');
    assert.equal(normalizeTimeInput('18'), '18:00');
    assert.equal(normalizeTimeInput('00:00'), '00:00');
    assert.equal(normalizeTimeInput('23:59'), '23:59');
  });

  it('rejects out-of-range or malformed times', () => {
    assert.throws(() => normalizeTimeInput(''));
    assert.throws(() => normalizeTimeInput('24:00'));
    assert.throws(() => normalizeTimeInput('12:60'));
    assert.throws(() => normalizeTimeInput('abc'));
  });
});

describe('timer schedule evaluation', () => {
  it('evaluates every_day, days_of_week, and specific_date rules accurately', () => {
    const weekdayTimer = {
      id: 't1',
      app: 'Discord.exe',
      limit: 3600,
      usage_offset: 0,
      name: 'Discord',
      schedule_type: 'days_of_week' as const,
      active_days: [0, 1, 2, 3, 4], // Mon-Fri
      specific_date: null,
    };
    const monday = new Date('2026-11-23T12:00:00'); // Monday
    const saturday = new Date('2026-11-28T12:00:00'); // Saturday
    assert.equal(isTimerActiveOnDate(weekdayTimer, monday), true);
    assert.equal(isTimerActiveOnDate(weekdayTimer, saturday), false);

    const singleDateTimer = {
      id: 't2',
      app: 'Steam.exe',
      limit: 1800,
      usage_offset: 0,
      name: 'Steam',
      schedule_type: 'specific_date' as const,
      active_days: [],
      specific_date: '2026-11-25',
    };
    assert.equal(isTimerActiveOnDate(singleDateTimer, new Date('2026-11-24T12:00:00')), false);
    assert.equal(isTimerExpired(singleDateTimer, new Date('2026-11-24T12:00:00')), false);
    assert.equal(isTimerActiveOnDate(singleDateTimer, new Date('2026-11-25T12:00:00')), true);
    assert.equal(isTimerExpired(singleDateTimer, new Date('2026-11-26T12:00:00')), true);
  });
});

describe('keyword filtering and blocking mode', () => {
  it('matches case-insensitively by default and supports reverse mode', () => {
    const cfg = {
      keywords: ['reddit', 'news'],
      case_sensitive: false,
      block_mode: 'keyword_only' as const,
      enabled: true,
      reverse_keywords: false,
    };
    assert.equal(matchesKeywords(cfg, 'r/programming - Reddit'), true);
    assert.equal(matchesKeywords(cfg, 'MDN Web Docs'), false);
    assert.equal(shouldTimerBlockAppNow(cfg, 'MDN Web Docs'), false);
    assert.equal(shouldTimerBlockAppNow(cfg, 'Reddit Home'), true);

    const reversed = { ...cfg, reverse_keywords: true, block_mode: 'full_app' as const };
    assert.equal(matchesKeywords(reversed, 'Work Email'), true);
    assert.equal(matchesKeywords(reversed, 'Breaking News'), false);
    assert.equal(shouldTimerBlockAppNow(reversed, 'Breaking News'), true);

    const siteRule = {
      keywords: ['telegram.org', 'youtube'],
      case_sensitive: false,
      block_mode: 'keyword_only' as const,
      enabled: true,
      reverse_keywords: false,
    };
    assert.equal(
      matchesKeywords(siteRule, 'Saved Messages - Google Chrome', 'https://web.telegram.org/k/#777000'),
      true
    );
    assert.equal(
      matchesKeywords(siteRule, 'Docs - Google Chrome', 'https://learn.microsoft.com', ['Music Mix - YouTube']),
      true
    );
    assert.equal(
      matchesKeywords(siteRule, 'Docs - Google Chrome', 'https://learn.microsoft.com', ['Inbox']),
      false
    );
  });

  it('builds descriptive tracker names with BG and keyword tags', () => {
    assert.equal(buildTimerDisplayName('Steam.exe'), 'Steam.exe tracker');
    assert.equal(
      buildTimerDisplayName(
        'Steam.exe',
        {
          keywords: ['community', 'chat', 'store'],
          case_sensitive: false,
          block_mode: 'full_app',
          enabled: true,
        },
        { enabled: true }
      ),
      'Steam.exe tracker [BG, kw:community+2]'
    );
  });
});

describe('config backup roundtrip', () => {
  it('exports and restores settings, timers, and schedules reliably (including legacy format)', () => {
    const initial = createFallbackInitialState();
    initial.settings.dark_mode_enabled = true;
    initial.settings.warning_widget_enabled = false;
    initial.settings.sound_enabled = true;

    const pkg = buildConfigBackupPackage(initial);
    assert.equal(pkg.format, 'TimeFenceConfig');
    const json = JSON.stringify(pkg);
    const restored = parseConfigBackupPackage(json);

    assert.ok(restored);
    assert.equal(restored.settings.dark_mode_enabled, true);
    assert.equal(restored.settings.warning_widget_enabled, false);
    assert.equal(Object.keys(restored.timers).length, Object.keys(initial.timers).length);
    assert.equal(restored.schedules.length, initial.schedules.length);

    const legacyPkg = { ...pkg, format: 'ActivityBlockerConfig' };
    assert.ok(parseConfigBackupPackage(JSON.stringify(legacyPkg)));
    assert.equal(parseConfigBackupPackage('{"invalid":true}'), null);
  });
});

describe('usage statistics, categorization, and website extraction', () => {
  it('classifies apps and extracts browser websites from window titles', () => {
    assert.equal(classifyAppCategory('chrome.exe'), 'browser');
    assert.equal(classifyAppCategory('Steam.exe'), 'games');
    assert.equal(classifyAppCategory('Code.exe'), 'work');
    assert.equal(classifyAppCategory('Discord.exe'), 'social');

    assert.equal(
      extractWebsiteFromTitle('chrome.exe', 'TypeScript Tutorial - YouTube - Google Chrome'),
      'youtube.com'
    );
    assert.equal(
      extractWebsiteFromTitle('msedge.exe', 'r/windows11 - Reddit - Microsoft Edge'),
      'reddit.com'
    );
    assert.equal(
      extractWebsiteFromTitle('firefox.exe', 'example.org Documentation — Mozilla Firefox'),
      'example.org'
    );
    assert.equal(
      extractWebsiteFromTitle('chrome.exe', 'Saved Messages - Google Chrome', 'web.telegram.org/k/#@saved'),
      'telegram.org'
    );
    assert.equal(normalizeDomainFromUrl('youtu.be/abc123'), 'youtube.com');
    assert.equal(normalizeDomainFromUrl('old.reddit.com/r/rust'), 'reddit.com');
    assert.equal(normalizeDomainFromUrl('chrome://extensions'), null);
    assert.equal(extractWebsiteFromTitle('Steam.exe', 'Steam'), null);
  });

  it('aggregates day, week, and month statistics accurately', () => {
    const initial = createFallbackInitialState();
    const todayIso = getTodayIsoDate();

    const dayStats = aggregateUsageStatistics(initial.dailyHistory, 'day', todayIso);
    assert.equal(dayStats.timeline.length, 24);
    assert.ok(dayStats.totalSeconds > 0);
    assert.ok(dayStats.apps.length >= 6);
    assert.ok(dayStats.websites.length >= 5);

    const weekStats = aggregateUsageStatistics(initial.dailyHistory, 'week', todayIso);
    assert.equal(weekStats.timeline.length, 7);
    assert.ok(weekStats.totalSeconds >= dayStats.totalSeconds);

    const monthStats = aggregateUsageStatistics(initial.dailyHistory, 'month', todayIso);
    assert.ok(monthStats.timeline.length >= 28 && monthStats.timeline.length <= 31);
    assert.ok(monthStats.averagePerActiveDay > 0);
  });
});

describe('schedule colors, activity statuses, and protected self-apps', () => {
  it('returns deterministic SVG palette colors', () => {
    assert.equal(pickScheduleColor(['Steam.exe']).bg, '#356FE3');
    assert.equal(pickScheduleColor(['Discord.exe']).bg, '#8064D9');
    assert.equal(pickScheduleColor(['chrome.exe']).bg, '#64748B');
  });

  it('infers activity log status badges reliably', () => {
    assert.equal(inferActivityStatus('Blocked Steam.exe after limit').kind, 'blocked');
    assert.equal(inferActivityStatus('Steam warning shown').kind, 'warning');
    assert.equal(inferActivityStatus('Application settings updated').kind, 'settings');
    assert.equal(inferActivityStatus('TimeFence started successfully').kind, 'system');
  });

  it('protects TimeFence and legacy self executable names and computes avatar initials', () => {
    assert.equal(isProtectedSelfApp('TimeFence.exe'), true);
    assert.equal(isProtectedSelfApp('TimeFence.WinUI.exe'), true);
    assert.equal(isProtectedSelfApp('ActivityBlocker.exe'), true);
    assert.equal(isProtectedSelfApp('Steam.exe'), false);
    assert.equal(getAppAvatarLetter('Steam.exe'), 'S');
    assert.equal(getAppAvatarLetter('msedge.exe'), 'M');
  });
});
