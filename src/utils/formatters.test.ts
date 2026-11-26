import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import {
  buildTimerDisplayName,
  formatBudgetDuration,
  formatTimeDisplay,
  getAppAvatarLetter,
  inferActivityStatus,
  isProtectedSelfApp,
  matchesKeywords,
  normalizeTimeInput,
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
