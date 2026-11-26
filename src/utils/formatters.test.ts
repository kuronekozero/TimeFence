import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import {
  buildConfigBackupBundle,
  buildTimerDisplayName,
  cleanUiText,
  formatBudgetDuration,
  formatTimeDisplay,
  getAppAvatarLetter,
  inferActivityStatus,
  isProtectedSelfApp,
  matchesKeywords,
  normalizeTimeInput,
  parseConfigBackupBundle,
  pickScheduleColor,
  shouldTimerBlockAppNow,
} from './formatters.ts';
import type { AppStatePayload } from '../types.ts';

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
    assert.equal(inferActivityStatus('ActivityBlocker started successfully').kind, 'system');
  });

  it('protects self executable names and computes avatar initials', () => {
    assert.equal(isProtectedSelfApp('ActivityBlocker.exe'), true);
    assert.equal(isProtectedSelfApp('Steam.exe'), false);
    assert.equal(getAppAvatarLetter('Steam.exe'), 'S');
    assert.equal(getAppAvatarLetter('msedge.exe'), 'M');
  });
});

describe('cleanUiText and configuration export/import', () => {
  it('strips emoji and info glyph prefixes including U+2139 without leaving duplicate i', () => {
    assert.equal(cleanUiText('ℹ️ О программе'), 'О программе');
    assert.equal(cleanUiText('ℹ️ About'), 'About');
    assert.equal(cleanUiText('⚙️ Настройки'), 'Настройки');
    assert.equal(cleanUiText('🏠 Панель'), 'Панель');
    assert.equal(cleanUiText('Normal label'), 'Normal label');
  });

  it('round-trips configuration backup bundles and rejects invalid payloads', () => {
    const sampleState: AppStatePayload = {
      timers: {
        t1: { id: 't1', app: 'Discord.exe', limit: 3600, usage_offset: 0, name: 'Discord tracker' },
        bad: { id: 'bad', app: 'ActivityBlocker.exe', limit: 60, usage_offset: 0, name: 'Self' },
      },
      timerUsage: {},
      appUsage: {},
      blockedForToday: {},
      keywordConfigs: {
        apps: {},
        timers: {
          t1: {
            keywords: ['voice'],
            case_sensitive: false,
            block_mode: 'full_app',
            enabled: true,
          },
        },
      },
      backgroundConfigs: { apps: {}, timers: { t1: { enabled: true } } },
      schedules: [
        {
          id: 's1',
          app_names: ['Steam.exe'],
          date: '2026-11-26',
          start_time: '18:00',
          end_time: '20:00',
          is_recurring: false,
        },
      ],
      settings: {
        afk_enabled: true,
        afk_timeout: 90,
        daily_reset_enabled: true,
        daily_reset_hour: 1,
        daily_reset_minute: 30,
        password_enabled: false,
        hashed_password: null,
        notifications_enabled: true,
        warning_widget_enabled: false,
        notification_times: [10, 5],
        sound_enabled: true,
        dark_mode_enabled: true,
        delay_enabled: true,
        delay_duration: 45,
        language: 'ru',
        include_previous_usage: false,
        autostart_enabled: true,
        background_run_enabled: true,
        watchdog_enabled: false,
      },
      activityLog: [],
    };

    const json = JSON.stringify(buildConfigBackupBundle(sampleState));
    const parsed = parseConfigBackupBundle(json, sampleState.settings);

    assert.equal(parsed.settings.language, 'ru');
    assert.equal(parsed.settings.dark_mode_enabled, true);
    assert.equal(parsed.settings.warning_widget_enabled, false);
    assert.equal(parsed.settings.sound_enabled, true);
    assert.deepEqual(parsed.settings.notification_times, [10, 5]);
    assert.ok(parsed.timers.t1);
    assert.equal(parsed.timers.bad, undefined);
    assert.equal(parsed.schedules.length, 1);

    assert.throws(() => parseConfigBackupBundle('not json', sampleState.settings));
    assert.throws(() =>
      parseConfigBackupBundle(JSON.stringify({ format: 'WrongFormat' }), sampleState.settings)
    );
  });
});
