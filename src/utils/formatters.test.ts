import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import type { KeywordConfig } from '../types.ts';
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

    assert.ok(restored?.settings);
    assert.ok(restored?.timers);
    assert.ok(restored?.schedules);
    assert.equal(restored.settings.dark_mode_enabled, true);
    assert.equal(restored.settings.warning_widget_enabled, false);
    assert.equal(Object.keys(restored.timers).length, Object.keys(initial.timers).length);
    assert.equal(restored.schedules.length, initial.schedules.length);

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

  it('protects TimeFence self executable names and computes avatar initials', () => {
    assert.equal(isProtectedSelfApp('TimeFence.exe'), true);
    assert.equal(isProtectedSelfApp('TimeFence.WinUI.exe'), true);
    assert.equal(isProtectedSelfApp('TimeFence.Watchdog.exe'), true);
    assert.equal(isProtectedSelfApp('Steam.exe'), false);
    assert.equal(getAppAvatarLetter('Steam.exe'), 'S');
    assert.equal(getAppAvatarLetter('msedge.exe'), 'M');
  });

  it('includes ALLOW ONLY tag when reverseMode is enabled', () => {
    assert.equal(
      buildTimerDisplayName('Work Apps', undefined, { enabled: true }, true),
      'Work Apps tracker [ALLOW ONLY, BG]'
    );
  });
});

describe('ruleEngine: groups, reverse mode, and selective v2 backup', async () => {
  const {
    applySelectiveBackupImport,
    buildSelectiveBackupPackage,
    evaluateEnforcement,
    inspectConfigBackupPackage,
    isProtectedFromReverseBlock,
    removeGroupCleanly,
    shouldIncrementTimerOnTick,
  } = await import('./ruleEngine.ts');

  it('tracks group timer at most once per tick and cleanly deletes group & orphans', () => {
    const state = createFallbackInitialState();
    const grpId = 'grp-games';
    const grpTimerId = 'timer-games-grp';

    state.timers[grpTimerId] = {
      id: grpTimerId,
      app: 'Games',
      target_type: 'group',
      group_id: grpId,
      limit: 1800,
      usage_offset: 0,
      name: 'Games',
      schedule_type: 'every_day',
      active_days: [],
      specific_date: null,
    };
    state.timerUsage[grpTimerId] = { total_seconds: 1800, last_update: 0 };
    state.blockedForToday[grpTimerId] = '2026-11-28';

    const running = {
      'Steam.exe': { app: 'Steam.exe', windowTitle: 'Steam', isForeground: true },
      'Roblox.exe': { app: 'Roblox.exe', windowTitle: 'Roblox', isForeground: false },
    };

    assert.equal(
      shouldIncrementTimerOnTick(
        state.timers[grpTimerId],
        running,
        state.groups,
        undefined,
        { enabled: true }
      ),
      true
    );

    const evalRes = evaluateEnforcement({
      runningProcesses: running,
      state,
      nowDate: new Date('2026-11-28T12:00:00'),
      todayIso: '2026-11-28',
      currentTimeStr: '12:00',
    });
    assert.equal(evalRes.blockedApps.has('Steam.exe'), true);
    assert.equal(evalRes.blockedApps.has('Roblox.exe'), true);

    const cleaned = removeGroupCleanly(state, grpId);
    assert.equal(cleaned.groups?.[grpId], undefined);
    assert.equal(cleaned.timers[grpTimerId], undefined);
    assert.equal(cleaned.schedules.some((s) => s.group_ids?.includes(grpId)), false);
  });

  it('enforces reverse mode with OS/self/Steam protection, normal-block precedence, and emergency pause', () => {
    const state = createFallbackInitialState();
    state.timers = {
      'rev-work': {
        id: 'rev-work',
        app: 'Code.exe',
        target_type: 'app',
        limit: 600,
        usage_offset: 0,
        name: 'ALLOW ONLY: Code.exe',
        schedule_type: 'every_day',
        active_days: [],
        specific_date: null,
        reverse_mode: true,
      },
    };
    state.timerUsage = { 'rev-work': { total_seconds: 600, last_update: 0 } };
    state.blockedForToday = { 'rev-work': '2026-11-28' };
    state.schedules = [
      {
        id: 'block-code-window',
        app_names: ['Code.exe'],
        date: '2026-11-28',
        start_time: '14:00',
        end_time: '15:00',
        is_recurring: false,
        color: '#356FE3',
        rule_mode: 'full_block',
        reverse_mode: false,
      },
    ];

    assert.equal(isProtectedFromReverseBlock('explorer.exe'), true);
    assert.equal(isProtectedFromReverseBlock('steamservice.exe'), true);
    assert.equal(isProtectedFromReverseBlock('TimeFence.exe'), true);
    assert.equal(isProtectedFromReverseBlock('chrome.exe'), false);

    const procs = {
      'Code.exe': { app: 'Code.exe', windowTitle: 'main.ts', isForeground: true },
      'chrome.exe': { app: 'chrome.exe', windowTitle: 'Reddit', isForeground: false },
      'explorer.exe': { app: 'explorer.exe', windowTitle: 'Desktop', isForeground: false },
    };

    const res12 = evaluateEnforcement({
      runningProcesses: procs,
      state,
      nowDate: new Date('2026-11-28T12:00:00'),
      todayIso: '2026-11-28',
      currentTimeStr: '12:00',
    });
    assert.equal(res12.isReverseActivelyEnforcing, true);
    assert.equal(res12.blockedApps.has('chrome.exe'), true);
    assert.equal(res12.blockedApps.has('Code.exe'), false);
    assert.equal(res12.blockedApps.has('explorer.exe'), false);

    // Explicit normal block overrides reverse allowlist at 14:30
    const res1430 = evaluateEnforcement({
      runningProcesses: procs,
      state,
      nowDate: new Date('2026-11-28T14:30:00'),
      todayIso: '2026-11-28',
      currentTimeStr: '14:30',
    });
    assert.equal(res1430.blockedApps.has('Code.exe'), true);
    assert.equal(res1430.blockedApps.has('chrome.exe'), true);

    // Emergency pause stops reverse blocking immediately
    state.reverse_blocking_paused = true;
    const pausedRes = evaluateEnforcement({
      runningProcesses: procs,
      state,
      nowDate: new Date('2026-11-28T14:30:00'),
      todayIso: '2026-11-28',
      currentTimeStr: '14:30',
    });
    assert.equal(pausedRes.isReverseActivelyEnforcing, false);
    assert.equal(pausedRes.blockedApps.has('Code.exe'), true);
    assert.equal(pausedRes.blockedApps.has('chrome.exe'), false);
  });

  it('builds, inspects, and selectively merges v2 backups including group dependencies and dailyHistory', () => {
    const source = createFallbackInitialState();
    source.settings.language = 'jp';
    source.timers['t-grp'] = {
      id: 't-grp',
      app: 'Games',
      target_type: 'group',
      group_id: 'grp-games',
      limit: 2400,
      usage_offset: 0,
      name: 'Games',
      schedule_type: 'every_day',
      active_days: [],
      specific_date: null,
    };

    const pkg = buildSelectiveBackupPackage(source, {
      includeSettings: true,
      includeTimers: true,
      includeGroups: true,
      includeRules: true,
      includeSchedules: true,
      includeHistory: true,
    });
    assert.equal(pkg.schema_version, 2);

    const inspection = inspectConfigBackupPackage(JSON.stringify(pkg));
    assert.ok(inspection);
    assert.equal(inspection.timersOrSchedulesReferenceGroups, true);
    assert.ok(inspection.historyDaysCount >= 1);

    const target = createFallbackInitialState();
    target.groups = {};
    target.timers = {};
    target.settings.language = 'en';

    const merged = applySelectiveBackupImport(
      target,
      inspection.packageData,
      {
        includeSettings: false,
        includeTimers: true,
        includeGroups: false, // should still auto-import grp-games because t-grp references it
        includeRules: false,
        includeSchedules: false,
        includeHistory: true,
      },
      'merge'
    );
    assert.equal(merged.settings.language, 'en');
    assert.ok(merged.groups?.['grp-games']);
    assert.ok(merged.timers['t-grp']);
  });

  it('enforces per-member keyword rules inside groups across tracking, blocking, reverse mode, and v2 backup merge', () => {
    const state = createFallbackInitialState();
    const grpId = 'grp-media';
    const grpTimerId = 'timer-media-grp';

    state.groups = {
      [grpId]: {
        id: grpId,
        name: 'Media & Chat',
        app_names: ['msedge.exe', 'Discord.exe'],
        member_rules: {
          'msedge.exe': {
            keywords: ['youtube.com'],
            case_sensitive: false,
            block_mode: 'keyword_only',
            enabled: true,
            reverse_keywords: false,
          },
        },
        color: '#2563EB',
        created_at_utc: '2026-11-28T00:00:00.000Z',
      },
    };
    state.timers[grpTimerId] = {
      id: grpTimerId,
      app: 'Media & Chat',
      target_type: 'group',
      group_id: grpId,
      limit: 1800,
      usage_offset: 0,
      name: 'Media & Chat',
      schedule_type: 'every_day',
      active_days: [],
      specific_date: null,
    };

    // Member with keyword rule does not tick on non-matching window
    assert.equal(
      shouldIncrementTimerOnTick(
        state.timers[grpTimerId],
        {
          'msedge.exe': { app: 'msedge.exe', windowTitle: 'Wikipedia — Microsoft Edge', isForeground: true },
        },
        state.groups,
        undefined,
        { enabled: true }
      ),
      false
    );

    // Member with keyword rule DOES tick when window matches keyword; unrestricted member also ticks
    assert.equal(
      shouldIncrementTimerOnTick(
        state.timers[grpTimerId],
        {
          'msedge.exe': { app: 'msedge.exe', windowTitle: 'Music - youtube.com - Microsoft Edge', isForeground: true },
        },
        state.groups,
        undefined,
        { enabled: true }
      ),
      true
    );
    assert.equal(
      shouldIncrementTimerOnTick(
        state.timers[grpTimerId],
        {
          'Discord.exe': { app: 'Discord.exe', windowTitle: '#general - Discord', isForeground: true },
        },
        state.groups,
        undefined,
        { enabled: true }
      ),
      true
    );

    // Exhausted group timer blocks Discord.exe (full_app) and matching msedge.exe, leaves non-matching msedge.exe alone
    state.timerUsage[grpTimerId] = { total_seconds: 1805, last_update: 0 };
    state.blockedForToday[grpTimerId] = '2026-11-28';
    const evalNonMatchEdge = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': { app: 'msedge.exe', windowTitle: 'Wikipedia — Microsoft Edge', isForeground: true },
        'Discord.exe': { app: 'Discord.exe', windowTitle: '#general - Discord', isForeground: false },
      },
      state,
      nowDate: new Date('2026-11-28T12:00:00'),
      todayIso: '2026-11-28',
      currentTimeStr: '12:00',
    });
    assert.equal(evalNonMatchEdge.blockedApps.has('Discord.exe'), true);
    assert.equal(evalNonMatchEdge.blockedApps.has('msedge.exe'), false);

    const evalMatchEdge = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': { app: 'msedge.exe', windowTitle: 'Music - youtube.com - Microsoft Edge', isForeground: true },
      },
      state,
      nowDate: new Date('2026-11-28T12:00:00'),
      todayIso: '2026-11-28',
      currentTimeStr: '12:00',
    });
    assert.equal(evalMatchEdge.blockedApps.has('msedge.exe'), true);

    // Reverse mode on group respects member_rules: allows matching msedge.exe + Discord.exe, blocks non-matching msedge.exe & Steam.exe
    state.timers[grpTimerId].reverse_mode = true;
    const evalRevMatch = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': { app: 'msedge.exe', windowTitle: 'Course - youtube.com', isForeground: true },
        'Discord.exe': { app: 'Discord.exe', windowTitle: 'Team Chat', isForeground: false },
        'Steam.exe': { app: 'Steam.exe', windowTitle: 'Steam', isForeground: false },
      },
      state,
      nowDate: new Date('2026-11-28T12:00:00'),
      todayIso: '2026-11-28',
      currentTimeStr: '12:00',
    });
    assert.equal(evalRevMatch.blockedApps.has('msedge.exe'), false);
    assert.equal(evalRevMatch.blockedApps.has('Discord.exe'), false);
    assert.equal(evalRevMatch.blockedApps.has('Steam.exe'), true);

    const evalRevMismatch = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': { app: 'msedge.exe', windowTitle: 'Reddit Home', isForeground: true },
      },
      state,
      nowDate: new Date('2026-11-28T12:00:00'),
      todayIso: '2026-11-28',
      currentTimeStr: '12:00',
    });
    assert.equal(evalRevMismatch.blockedApps.has('msedge.exe'), true);

    // v2 backup roundtrip & merge preserves member_rules
    const pkg = buildSelectiveBackupPackage(state, {
      includeSettings: false,
      includeTimers: true,
      includeGroups: true,
      includeRules: true,
      includeSchedules: false,
      includeHistory: false,
    });
    const inspected = inspectConfigBackupPackage(JSON.stringify(pkg));
    assert.ok(inspected);
    assert.ok(inspected.ruleCount >= 1);

    const target = createFallbackInitialState();
    target.groups = {
      [grpId]: {
        id: grpId,
        name: 'Media & Chat',
        app_names: ['msedge.exe'],
        color: '#2563EB',
        created_at_utc: '2026-11-28T00:00:00.000Z',
      },
    };
    const merged = applySelectiveBackupImport(
      target,
      inspected.packageData,
      {
        includeSettings: false,
        includeTimers: true,
        includeGroups: true,
        includeRules: true,
        includeSchedules: false,
        includeHistory: false,
      },
      'merge'
    );
    assert.deepEqual(merged.groups?.[grpId]?.member_rules?.['msedge.exe']?.keywords, ['youtube.com']);
    assert.equal(merged.groups?.[grpId]?.member_rules?.['msedge.exe']?.block_mode, 'keyword_only');
  });

  it('protects VPN/proxy clients, modern Windows system hosts, and system directory paths from Reverse Mode', async () => {
    const fs = await import('node:fs');
    const path = await import('node:path');
    const { isProtectedSystemPath } = await import('./ruleEngine.ts');

    const vpnExes = [
      'openvpn.exe',
      'wireguard.exe',
      'v2rayn.exe',
      'clash-verge.exe',
      'tailscale.exe',
      'warp-svc.exe',
      'mullvad-vpn.exe',
      'nekobox.exe',
      'amneziavpn.exe',
      'sing-box.exe',
    ];
    for (const vpn of vpnExes) {
      assert.equal(isProtectedFromReverseBlock(vpn), true, `Expected VPN/proxy ${vpn} to be protected`);
    }

    const systemExes = [
      'ShellHost.exe',
      'SystemSettingsBroker.exe',
      'msiexec.exe',
      'TrustedInstaller.exe',
      'CredentialUIBroker.exe',
      'taskhostw.exe',
    ];
    for (const sysExe of systemExes) {
      assert.equal(isProtectedFromReverseBlock(sysExe), true, `Expected OS process ${sysExe} to be protected`);
    }

    assert.equal(isProtectedSystemPath('C:\\Windows\\System32\\custom_helper.exe'), true);
    assert.equal(isProtectedSystemPath('C:\\Windows\\SysWOW64\\helper.exe'), true);
    assert.equal(isProtectedFromReverseBlock('custom_system_tool.exe', true, 'C:\\Windows\\System32\\custom_system_tool.exe'), true);
    assert.equal(isProtectedFromReverseBlock('Discord.exe', true, 'C:\\Users\\Demo\\AppData\\Local\\Discord\\Discord.exe'), false);

    // Check translation parity across all 8 language files and public mirror
    const enPath = path.resolve(process.cwd(), 'languages/en.json');
    const enJson = JSON.parse(fs.readFileSync(enPath, 'utf8'));
    const enKeys = Object.keys(enJson);
    const requiredNewKeys = [
      'warning_toast_reverse',
      'password_edit_limit_prompt',
      'password_edit_group_prompt',
      'password_schedule_prompt',
      'password_exit_prompt',
      'password_import_prompt',
      'password_protection_setting_prompt',
      'password_show',
      'password_hide',
      'activities_sim_launch',
      'activities_sim_stop',
      'backup_one_profile',
      'backup_days_count',
      'settings_logs_title',
      'settings_logs_desc',
      'settings_open_logs_folder',
      'settings_logs_open_error',
    ];
    for (const k of requiredNewKeys) {
      assert.ok(k in enJson, `Missing required key in en.json: ${k}`);
    }

    for (const lang of ['en', 'ru', 'es', 'fr', 'ge', 'pt', 'jp', 'ch']) {
      const langData = JSON.parse(fs.readFileSync(path.resolve(process.cwd(), `languages/${lang}.json`), 'utf8'));
      const pubData = JSON.parse(fs.readFileSync(path.resolve(process.cwd(), `public/languages/${lang}.json`), 'utf8'));
      for (const k of enKeys) {
        assert.ok(k in langData, `Missing key ${k} in languages/${lang}.json`);
        assert.equal(langData[k], pubData[k], `Mismatch between languages/${lang}.json and public/languages/${lang}.json for ${k}`);
      }
    }
  });

  it('isolates multiple keyword timers on the same browser and avoids double-counting explicitly blocked apps', () => {
    const state = createFallbackInitialState();
    state.schedules = [];
    state.timers = {
      'chrome-yt': {
        id: 'chrome-yt',
        app: 'chrome.exe',
        target_type: 'app',
        limit: 600,
        usage_offset: 0,
        name: 'Chrome YT',
        schedule_type: 'every_day',
        active_days: [],
        specific_date: null,
      },
      'chrome-reddit': {
        id: 'chrome-reddit',
        app: 'chrome.exe',
        target_type: 'app',
        limit: 600,
        usage_offset: 0,
        name: 'Chrome Reddit',
        schedule_type: 'every_day',
        active_days: [],
        specific_date: null,
      },
    };
    state.keywordConfigs = {
      apps: {},
      timers: {
        'chrome-yt': {
          enabled: true,
          keywords: ['youtube.com'],
          case_sensitive: false,
          block_mode: 'keyword_only',
          reverse_keywords: false,
        },
        'chrome-reddit': {
          enabled: true,
          keywords: ['reddit.com'],
          case_sensitive: false,
          block_mode: 'keyword_only',
          reverse_keywords: false,
        },
      },
    };
    state.timerUsage = {
      'chrome-yt': { total_seconds: 600, last_update: 0 },
      'chrome-reddit': { total_seconds: 120, last_update: 0 },
    };
    state.blockedForToday = {
      'chrome-yt': '2026-11-28',
    };

    // Watching reddit should NOT be blocked just because chrome-yt reached its limit
    const redditEval = evaluateEnforcement({
      runningProcesses: {
        'chrome.exe': { app: 'chrome.exe', windowTitle: 'reddit.com - Google Chrome', isForeground: true },
      },
      state,
      nowDate: new Date('2026-11-28T12:00:00'),
      todayIso: '2026-11-28',
      currentTimeStr: '12:00',
    });
    assert.equal(redditEval.blockedApps.has('chrome.exe'), false);

    // Explicitly blocked apps skip normal timer tick increments
    assert.equal(
      shouldIncrementTimerOnTick(
        state.timers['chrome-reddit'],
        { 'chrome.exe': { app: 'chrome.exe', windowTitle: 'reddit.com - Google Chrome', isForeground: true } },
        state.groups,
        state.keywordConfigs.timers['chrome-reddit'],
        { enabled: false },
        true,
        new Set(['chrome.exe'])
      ),
      false
    );
  });

  it('calculates website-scoped previous usage without leaking total browser or yesterday usage, and supports URL-style keywords', async () => {
    const { calculatePreviousUsageSeconds } = await import('./ruleEngine.ts');
    const state = createFallbackInitialState();
    const todayIso = '2026-11-29';
    const todayNoonSec = new Date(`${todayIso}T12:00:00`).getTime() / 1000;
    const yesterdaySec = new Date('2026-11-28T18:00:00').getTime() / 1000;

    state.appUsage = {
      'msedge.exe': { total_seconds: 9999, last_used: todayNoonSec },
      'Steam.exe': { total_seconds: 7200, last_used: yesterdaySec },
    };
    state.dailyHistory = {
      [todayIso]: {
        date: todayIso,
        total_seconds: 4800,
        hourly_seconds: Array(24).fill(0),
        apps: {
          'msedge.exe': { app: 'msedge.exe', category: 'browser', seconds: 3600 },
          'Discord.exe': { app: 'Discord.exe', category: 'social', seconds: 1200 },
        },
        websites: {
          'youtube.com': {
            site: 'youtube.com',
            browser: 'msedge.exe',
            seconds: 600,
            last_title: 'YouTube Music - Microsoft Edge',
          },
          'github.com': {
            site: 'github.com',
            browser: 'msedge.exe',
            seconds: 3000,
            last_title: 'GitHub - Microsoft Edge',
          },
        },
      },
    };
    state.groups = {
      'grp-focus': {
        id: 'grp-focus',
        name: 'Media & Chat',
        app_names: ['msedge.exe', 'Discord.exe'],
        member_rules: {
          'msedge.exe': {
            enabled: true,
            keywords: ['youtube.com', 'youtube'],
            case_sensitive: false,
            block_mode: 'keyword_only',
            reverse_keywords: false,
          },
        },
        color: '#2563EB',
        created_at_utc: '2026-11-29T00:00:00.000Z',
      },
    };

    assert.equal(
      calculatePreviousUsageSeconds({
        state,
        todayIso,
        targetType: 'app',
        appName: 'msedge.exe',
        keywordConfig: {
          enabled: true,
          keywords: ['https://www.youtube.com/', 'youtube'],
          case_sensitive: false,
          block_mode: 'keyword_only',
          reverse_keywords: false,
        },
      }),
      600
    );

    assert.equal(
      calculatePreviousUsageSeconds({
        state,
        todayIso,
        targetType: 'app',
        appName: 'msedge.exe',
        keywordConfig: {
          enabled: true,
          keywords: ['youtube.com'],
          case_sensitive: false,
          block_mode: 'full_app',
          reverse_keywords: true,
        },
      }),
      3000
    );

    assert.equal(
      calculatePreviousUsageSeconds({
        state,
        todayIso,
        targetType: 'app',
        appName: 'Steam.exe',
      }),
      0
    );

    assert.equal(
      calculatePreviousUsageSeconds({
        state,
        todayIso,
        targetType: 'group',
        groupId: 'grp-focus',
      }),
      1800
    );

    // URL-style keyword variants match activeUrl/normalizedDomain without over-matching unrelated URLs
    const urlKw = {
      enabled: true,
      keywords: ['https://www.youtube.com/'],
      case_sensitive: false,
      block_mode: 'keyword_only' as const,
      reverse_keywords: false,
    };
    assert.equal(matchesKeywords(urlKw, 'Saved Tab', 'https://music.youtube.com/watch?v=1'), true);
    assert.equal(matchesKeywords(urlKw, 'Repo', 'https://github.com/user/repo'), false);
  });

  it('enforces group-member and direct app keyword rules on FullBlock, TimeLimit, and Reverse schedules, and preserves them in backups', async () => {
    const {
      evaluateEnforcement,
      resolveScheduleTargetRules,
      doesScheduleFullBlockMatchProcess,
      buildSelectiveBackupPackage,
      inspectConfigBackupPackage,
      applySelectiveBackupImport,
    } = await import('./ruleEngine.ts');

    const state = createFallbackInitialState();
    state.timers = {};
    state.groups = {
      'grp-study': {
        id: 'grp-study',
        name: 'Study Group',
        app_names: ['msedge.exe', 'Steam.exe'],
        member_rules: {
          'msedge.exe': {
            enabled: true,
            keywords: ['youtube'],
            case_sensitive: false,
            block_mode: 'full_app',
            reverse_keywords: false,
          },
        },
        color: '#2563EB',
        created_at_utc: '2026-11-29T00:00:00.000Z',
      },
    };
    state.schedules = [
      {
        id: 'sched-group',
        app_names: [],
        group_ids: ['grp-study'],
        date: '2026-11-29',
        start_time: '09:00',
        end_time: '12:00',
        is_recurring: false,
        rule_mode: 'full_block',
      },
    ];

    // 1. Group member keyword rule in FullBlock schedule allows unrelated websites while blocking Steam.exe
    const evalGitHub = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': { app: 'msedge.exe', windowTitle: 'GitHub - Microsoft Edge', isForeground: true },
        'Steam.exe': { app: 'Steam.exe', windowTitle: 'Steam', isForeground: false },
      },
      state,
      nowDate: new Date('2026-11-29T10:00:00'),
      todayIso: '2026-11-29',
      currentTimeStr: '10:00',
    });
    assert.equal(evalGitHub.blockedApps.has('msedge.exe'), false);
    assert.equal(evalGitHub.blockedApps.has('Steam.exe'), true);

    // 2. Group member keyword rule triggers when matching keyword appears in msedge.exe
    const evalYouTube = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': { app: 'msedge.exe', windowTitle: 'YouTube Music - Microsoft Edge', isForeground: true },
      },
      state,
      nowDate: new Date('2026-11-29T10:00:00'),
      todayIso: '2026-11-29',
      currentTimeStr: '10:00',
    });
    assert.equal(evalYouTube.blockedApps.has('msedge.exe'), true);

    // 3. ReverseMatching on member rule (allow only YouTube, block everything else in msedge.exe)
    state.groups['grp-study'].member_rules!['msedge.exe'].reverse_keywords = true;
    const evalRevYouTube = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': { app: 'msedge.exe', windowTitle: 'YouTube Music - Microsoft Edge', isForeground: true },
      },
      state,
      nowDate: new Date('2026-11-29T10:00:00'),
      todayIso: '2026-11-29',
      currentTimeStr: '10:00',
    });
    assert.equal(evalRevYouTube.blockedApps.has('msedge.exe'), false);
    const evalRevGitHub = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': { app: 'msedge.exe', windowTitle: 'GitHub - Microsoft Edge', isForeground: true },
      },
      state,
      nowDate: new Date('2026-11-29T10:00:00'),
      todayIso: '2026-11-29',
      currentTimeStr: '10:00',
    });
    assert.equal(evalRevGitHub.blockedApps.has('msedge.exe'), true);

    // 4. Direct schedule app_keyword_rules (with mixed unrestricted Discord.exe)
    state.schedules = [
      {
        id: 'sched-direct',
        app_names: ['msedge.exe', 'Discord.exe'],
        group_ids: [],
        app_keyword_rules: {
          'msedge.exe': {
            enabled: true,
            keywords: ['youtube'],
            case_sensitive: false,
            block_mode: 'keyword_only',
            reverse_keywords: false,
          },
        },
        date: '2026-11-29',
        start_time: '13:00',
        end_time: '15:00',
        is_recurring: false,
        rule_mode: 'full_block',
      },
      {
        id: 'sched-timed',
        app_names: ['chrome.exe'],
        app_keyword_rules: {
          'chrome.exe': {
            enabled: true,
            keywords: ['reddit'],
            case_sensitive: false,
            block_mode: 'keyword_only',
            reverse_keywords: false,
          },
        },
        date: '2026-11-29',
        start_time: '15:30',
        end_time: '17:00',
        is_recurring: false,
        rule_mode: 'time_limit',
        time_limit_seconds: 60,
      },
      {
        id: 'sched-reverse',
        app_names: ['msedge.exe'],
        app_keyword_rules: {
          'msedge.exe': {
            enabled: true,
            keywords: ['wikipedia'],
            case_sensitive: false,
            block_mode: 'keyword_only',
            reverse_keywords: false,
          },
        },
        date: '2026-11-29',
        start_time: '18:00',
        end_time: '20:00',
        is_recurring: false,
        reverse_mode: true,
      },
    ];
    state.scheduleLimitUsage = {
      'sched-timed:chrome.exe': { date: '2026-11-29', seconds_used: 65 },
    };

    const resolvedDirect = resolveScheduleTargetRules(state.schedules[0], state.groups);
    assert.equal(resolvedDirect.length, 2);
    assert.equal(
      doesScheduleFullBlockMatchProcess(resolvedDirect[0].keywordRule, {
        app: 'msedge.exe',
        windowTitle: 'GitHub',
        isForeground: true,
      }),
      false
    );

    const evalDirect = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': { app: 'msedge.exe', windowTitle: 'GitHub - Microsoft Edge', isForeground: true },
        'Discord.exe': { app: 'Discord.exe', windowTitle: 'Discord', isForeground: false },
      },
      state,
      nowDate: new Date('2026-11-29T14:00:00'),
      todayIso: '2026-11-29',
      currentTimeStr: '14:00',
    });
    assert.equal(evalDirect.blockedApps.has('msedge.exe'), false);
    assert.equal(evalDirect.blockedApps.has('Discord.exe'), true);

    // TimeLimit schedule with KeywordOnly blocks reddit tab once exceeded, leaves wikipedia open
    const evalTimedSafe = evaluateEnforcement({
      runningProcesses: {
        'chrome.exe': { app: 'chrome.exe', windowTitle: 'Wikipedia - Google Chrome', isForeground: true },
      },
      state,
      nowDate: new Date('2026-11-29T16:00:00'),
      todayIso: '2026-11-29',
      currentTimeStr: '16:00',
    });
    assert.equal(evalTimedSafe.blockedApps.has('chrome.exe'), false);
    const evalTimedBlocked = evaluateEnforcement({
      runningProcesses: {
        'chrome.exe': { app: 'chrome.exe', windowTitle: 'reddit.com - Google Chrome', isForeground: true },
      },
      state,
      nowDate: new Date('2026-11-29T16:00:00'),
      todayIso: '2026-11-29',
      currentTimeStr: '16:00',
    });
    assert.equal(evalTimedBlocked.blockedApps.has('chrome.exe'), true);

    // Reverse schedule allows wikipedia on msedge.exe, blocks youtube on msedge.exe
    const evalRevSchedAllow = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': { app: 'msedge.exe', windowTitle: 'Wikipedia - Microsoft Edge', isForeground: true },
      },
      state,
      nowDate: new Date('2026-11-29T19:00:00'),
      todayIso: '2026-11-29',
      currentTimeStr: '19:00',
    });
    assert.equal(evalRevSchedAllow.blockedApps.has('msedge.exe'), false);
    const evalRevSchedDeny = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': { app: 'msedge.exe', windowTitle: 'YouTube - Microsoft Edge', isForeground: true },
      },
      state,
      nowDate: new Date('2026-11-29T19:00:00'),
      todayIso: '2026-11-29',
      currentTimeStr: '19:00',
    });
    assert.equal(evalRevSchedDeny.blockedApps.has('msedge.exe'), true);

    // Backup export / inspect / import preserves schedule app_keyword_rules
    const pkg = buildSelectiveBackupPackage(state, {
      includeSettings: true,
      includeTimers: true,
      includeGroups: true,
      includeRules: true,
      includeSchedules: true,
      includeHistory: true,
    });
    const inspection = inspectConfigBackupPackage(JSON.stringify(pkg));
    assert.ok(inspection);
    assert.ok(inspection.ruleCount >= 4);
    const imported = applySelectiveBackupImport(
      createFallbackInitialState(),
      inspection.packageData,
      {
        includeSettings: false,
        includeTimers: false,
        includeGroups: true,
        includeRules: true,
        includeSchedules: true,
        includeHistory: false,
      },
      'replace'
    );
    assert.deepEqual(imported.schedules[0].app_keyword_rules?.['msedge.exe']?.keywords, ['youtube']);
  });

  it('matches URL/domain keywords against open tab titles and URL-less browser titles while keeping subdomain filters specific', () => {
    const ytUrlKw: KeywordConfig = {
      enabled: true,
      keywords: ['https://www.youtube.com/'],
      case_sensitive: false,
      block_mode: 'keyword_only',
      reverse_keywords: false,
    };

    // Foreground tab is GitHub, background tab title is "YouTube Music"
    assert.equal(
      matchesKeywords(
        ytUrlKw,
        'github.com/user/repo - Personal - Microsoft Edge',
        'https://github.com/user/repo',
        ['YouTube Music', 'Telegram Web', 'GitHub']
      ),
      true
    );

    // URL-less window title containing known website
    assert.equal(
      matchesKeywords(ytUrlKw, 'YouTube Music - Microsoft Edge', null),
      true
    );

    // Subdomain specificity stays intact when activeUrl is known
    const musicOnlyKw: KeywordConfig = {
      enabled: true,
      keywords: ['https://music.youtube.com/'],
      case_sensitive: false,
      block_mode: 'keyword_only',
      reverse_keywords: false,
    };
    assert.equal(
      matchesKeywords(musicOnlyKw, 'Video - Microsoft Edge', 'https://www.youtube.com/watch?v=1'),
      false
    );
    assert.equal(
      matchesKeywords(musicOnlyKw, 'Song - Microsoft Edge', 'https://music.youtube.com/watch?v=1'),
      true
    );
  });

  it('triggers daily reset cleanly at same-day configured times, on restart catch-up, and after legacy date-only stamps', async () => {
    const {
      computeDailyResetBaselineOnSettingsChange,
      evaluateDailyResetCheck,
    } = await import('./ruleEngine.ts');

    // 1. Fresh run at 01:00 -> daily reset configured to 04:00 -> must NOT block 04:00 reset on same day
    const stateFresh = createFallbackInitialState();
    stateFresh.settings.daily_reset_enabled = true;
    stateFresh.settings.daily_reset_hour = 4;
    stateFresh.settings.daily_reset_minute = 0;

    let baseline = { lastResetAtIso: null as string | null, lastResetDate: null as string | null };
    const t0100 = new Date('2026-11-30T01:00:00');
    for (const u of Object.values(stateFresh.timerUsage)) {
      u.last_update = t0100.getTime() / 1000;
    }
    for (const a of Object.values(stateFresh.appUsage)) {
      a.last_used = t0100.getTime() / 1000;
    }
    const initEval = evaluateDailyResetCheck({
      state: stateFresh,
      baseline,
      nowDate: t0100,
    });
    assert.equal(initEval.outcome, 'baseline_initialized');
    baseline = initEval.nextBaseline;

    // Simulate active timer usage + offset + blockedForToday
    const firstTimerId = Object.keys(stateFresh.timers)[0];
    stateFresh.timers[firstTimerId].usage_offset = 120;
    stateFresh.timerUsage[firstTimerId] = { total_seconds: 900, last_update: new Date('2026-11-30T02:30:00').getTime() / 1000 };
    stateFresh.blockedForToday[firstTimerId] = '2026-11-30';
    stateFresh.scheduleLimitUsage = { 's1:steam.exe': { date: '2026-11-30', seconds_used: 300 } };

    // At 03:59 -> before 04:00 boundary -> no reset
    const check0359 = evaluateDailyResetCheck({
      state: stateFresh,
      baseline,
      nowDate: new Date('2026-11-30T03:59:59'),
    });
    assert.equal(check0359.outcome, 'no_action');

    // At 04:00 -> triggers full reset
    const check0400 = evaluateDailyResetCheck({
      state: stateFresh,
      baseline,
      nowDate: new Date('2026-11-30T04:00:00'),
    });
    assert.equal(check0400.outcome, 'reset_applied');
    assert.ok(check0400.nextState);
    assert.equal(check0400.nextState!.timerUsage[firstTimerId].total_seconds, 0);
    assert.equal(check0400.nextState!.timers[firstTimerId].usage_offset, 0);
    assert.deepEqual(check0400.nextState!.blockedForToday, {});
    assert.deepEqual(check0400.nextState!.scheduleLimitUsage, {});
    baseline = check0400.nextBaseline;

    // 2. App already reset at 00:05; user sets reset time to 12:50 at 12:48 -> waits at 12:49, resets at 12:50 & catches up on restart at 13:05
    const stateMidday = createFallbackInitialState();
    stateMidday.settings.daily_reset_enabled = true;
    stateMidday.settings.daily_reset_hour = 0;
    stateMidday.settings.daily_reset_minute = 0;
    let middayBaseline = {
      lastResetAtIso: new Date('2026-11-30T00:05:00').toISOString(),
      lastResetDate: '2026-11-30',
    };
    const next1250Settings = { ...stateMidday.settings, daily_reset_hour: 12, daily_reset_minute: 50 };
    const adj1248 = computeDailyResetBaselineOnSettingsChange({
      baseline: middayBaseline,
      previousSettings: stateMidday.settings,
      nextSettings: next1250Settings,
      nowDate: new Date('2026-11-30T12:48:00'),
    });
    assert.equal(adj1248.adjusted, false);
    stateMidday.settings = next1250Settings;

    assert.equal(
      evaluateDailyResetCheck({
        state: stateMidday,
        baseline: adj1248.nextBaseline,
        nowDate: new Date('2026-11-30T12:49:00'),
      }).outcome,
      'no_action'
    );

    const catchup1305 = evaluateDailyResetCheck({
      state: stateMidday,
      baseline: adj1248.nextBaseline,
      nowDate: new Date('2026-11-30T13:05:00'),
    });
    assert.equal(catchup1305.outcome, 'reset_applied');
    assert.equal(catchup1305.nextState!.timerUsage[firstTimerId].total_seconds, 0);

    // 3. Legacy date-only recovery ("2026-11-30" with null timestamp) catches up missed 04:00 reset
    const legacyCatchup = evaluateDailyResetCheck({
      state: stateFresh,
      baseline: { lastResetAtIso: null, lastResetDate: '2026-11-30' },
      nowDate: new Date('2026-11-30T13:05:00'),
    });
    assert.equal(legacyCatchup.outcome, 'reset_applied');

    // 4. Changing 00:00 -> 04:00 in the evening (22:00) anchors baseline so tonight's timers aren't wiped, then resets tomorrow at 04:00
    const eveningState = createFallbackInitialState();
    eveningState.settings.daily_reset_enabled = true;
    eveningState.settings.daily_reset_hour = 0;
    eveningState.settings.daily_reset_minute = 0;
    const eveningAdj = computeDailyResetBaselineOnSettingsChange({
      baseline: {
        lastResetAtIso: new Date('2026-11-30T00:05:00').toISOString(),
        lastResetDate: '2026-11-30',
      },
      previousSettings: eveningState.settings,
      nextSettings: { ...eveningState.settings, daily_reset_hour: 4, daily_reset_minute: 0 },
      nowDate: new Date('2026-11-30T22:00:00'),
    });
    assert.equal(eveningAdj.adjusted, true);
    eveningState.settings.daily_reset_hour = 4;
    eveningState.settings.daily_reset_minute = 0;

    assert.equal(
      evaluateDailyResetCheck({
        state: eveningState,
        baseline: eveningAdj.nextBaseline,
        nowDate: new Date('2026-11-30T22:00:01'),
      }).outcome,
      'no_action'
    );
    assert.equal(
      evaluateDailyResetCheck({
        state: eveningState,
        baseline: eveningAdj.nextBaseline,
        nowDate: new Date('2026-12-01T04:00:00'),
      }).outcome,
      'reset_applied'
    );
  });

  it('supports exclude_keywords for include-site + specific URL exceptions without blocking unrelated websites', async () => {
    const {
      applySelectiveBackupImport,
      buildSelectiveBackupPackage,
      calculatePreviousUsageSeconds,
      evaluateEnforcement,
      shouldIncrementTimerOnTick,
    } = await import('./ruleEngine.ts');

    const tgRule: KeywordConfig = {
      enabled: true,
      keywords: ['web.telegram.org'],
      exclude_keywords: ['https://web.telegram.org/a/#612694173'],
      case_sensitive: false,
      block_mode: 'keyword_only',
      reverse_keywords: false,
    };

    const allowedTitle = 'Telegram - https://web.telegram.org/a/#612694173 - Microsoft Edge';
    const otherTgTitle = 'Telegram - https://web.telegram.org/a/#999888777 - Microsoft Edge';
    const githubTitle = 'GitHub - https://github.com/user/repo - Microsoft Edge';

    // 1. Direct keyword & blocking checks
    assert.equal(matchesKeywords(tgRule, allowedTitle), false);
    assert.equal(shouldTimerBlockAppNow(tgRule, allowedTitle), false);
    assert.equal(matchesKeywords(tgRule, otherTgTitle), true);
    assert.equal(shouldTimerBlockAppNow(tgRule, otherTgTitle), true);
    assert.equal(matchesKeywords(tgRule, githubTitle), false);
    assert.equal(shouldTimerBlockAppNow(tgRule, githubTitle), false);

    // Display name includes exc count
    assert.ok(buildTimerDisplayName('Edge', tgRule, { enabled: false }, false).includes('exc:1'));

    // 2. Additional open tabs keep per-tab isolation
    assert.equal(
      matchesKeywords(tgRule, githubTitle, undefined, [
        'https://web.telegram.org/a/#612694173',
        'https://github.com/user/repo',
      ]),
      false
    );
    assert.equal(
      matchesKeywords(tgRule, githubTitle, undefined, [
        'https://web.telegram.org/a/#612694173',
        'https://web.telegram.org/a/#999888777',
      ]),
      true
    );

    // 3. Exclude-only rule (empty keywords, populated exclude_keywords) tracks/blocks everything except exception URL
    const excludeOnly: KeywordConfig = {
      enabled: true,
      keywords: [],
      exclude_keywords: ['https://web.telegram.org/a/#612694173'],
      case_sensitive: false,
      block_mode: 'keyword_only',
      reverse_keywords: false,
    };
    assert.equal(matchesKeywords(excludeOnly, allowedTitle), false);
    assert.equal(matchesKeywords(excludeOnly, otherTgTitle), true);
    assert.equal(matchesKeywords(excludeOnly, githubTitle), true);

    // 4. Reverse + exclude_keywords suppresses both
    const revWithExc: KeywordConfig = {
      enabled: true,
      keywords: ['docs.python.org'],
      exclude_keywords: ['https://web.telegram.org/a/#612694173'],
      case_sensitive: false,
      block_mode: 'keyword_only',
      reverse_keywords: true,
    };
    assert.equal(matchesKeywords(revWithExc, 'Python - https://docs.python.org'), false);
    assert.equal(matchesKeywords(revWithExc, allowedTitle), false);
    assert.equal(matchesKeywords(revWithExc, 'YouTube - https://youtube.com'), true);

    // 5. Tick simulation & schedule enforcement
    const state = createFallbackInitialState();
    const timerId = 'timer-tg-exc';
    state.timers = {
      [timerId]: {
        id: timerId,
        app: 'msedge.exe',
        limit: 600,
        usage_offset: 0,
        name: buildTimerDisplayName('Edge', tgRule, { enabled: false }, false),
        schedule_type: 'every_day',
        active_days: [0, 1, 2, 3, 4, 5, 6],
        target_type: 'app',
      },
    };
    state.keywordConfigs = { apps: {}, timers: { [timerId]: tgRule } };
    state.backgroundConfigs = { apps: {}, timers: { [timerId]: { enabled: false } } };

    assert.equal(
      shouldIncrementTimerOnTick(
        state.timers[timerId],
        {
          'msedge.exe': {
            app: 'msedge.exe',
            windowTitle: allowedTitle,
            isForeground: true,
          },
        },
        state.groups,
        tgRule,
        { enabled: false }
      ),
      false
    );
    assert.equal(
      shouldIncrementTimerOnTick(
        state.timers[timerId],
        {
          'msedge.exe': {
            app: 'msedge.exe',
            windowTitle: otherTgTitle,
            isForeground: true,
          },
        },
        state.groups,
        tgRule,
        { enabled: false }
      ),
      true
    );

    const todayIso = '2026-11-30';
    state.schedules = [
      {
        id: 'sched-tg-exc',
        app_names: ['msedge.exe'],
        app_keyword_rules: { 'msedge.exe': tgRule },
        date: todayIso,
        start_time: '09:00',
        end_time: '18:00',
        is_recurring: false,
        rule_mode: 'full_block',
      },
    ];
    const allowedEnforcement = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': {
          app: 'msedge.exe',
          windowTitle: allowedTitle,
          isForeground: true,
        },
      },
      state,
      nowDate: new Date('2026-11-30T12:00:00'),
      todayIso,
      currentTimeStr: '12:00',
    });
    assert.equal(allowedEnforcement.blockedApps.has('msedge.exe'), false);

    const otherEnforcement = evaluateEnforcement({
      runningProcesses: {
        'msedge.exe': {
          app: 'msedge.exe',
          windowTitle: otherTgTitle,
          isForeground: true,
        },
      },
      state,
      nowDate: new Date('2026-11-30T12:00:00'),
      todayIso,
      currentTimeStr: '12:00',
    });
    assert.equal(otherEnforcement.blockedApps.has('msedge.exe'), true);

    // 6. Include previous usage filters out allowed URL and unrelated websites
    state.dailyHistory = {
      [todayIso]: {
        date: todayIso,
        total_seconds: 2400,
        hourly_seconds: Array(24).fill(0),
        apps: {
          'msedge.exe': { app: 'msedge.exe', category: 'browser', seconds: 2400 },
        },
        websites: {
          'msedge.exe|tg-allowed': {
            browser: 'msedge.exe',
            site: 'web.telegram.org',
            last_title: allowedTitle,
            seconds: 900,
          },
          'msedge.exe|tg-other': {
            browser: 'msedge.exe',
            site: 'web.telegram.org',
            last_title: otherTgTitle,
            seconds: 420,
          },
          'msedge.exe|github.com': {
            browser: 'msedge.exe',
            site: 'github.com',
            last_title: githubTitle,
            seconds: 1080,
          },
        },
      },
    };
    assert.equal(
      calculatePreviousUsageSeconds({
        state,
        todayIso,
        targetType: 'app',
        appName: 'msedge.exe',
        keywordConfig: tgRule,
      }),
      420
    );

    // 7. Backup export/import preserves exclude_keywords cleanly
    state.groups = {
      grp1: {
        id: 'grp1',
        name: 'Browsers',
        color: '#2563EB',
        app_names: ['msedge.exe'],
        member_rules: { 'msedge.exe': tgRule },
      },
    };
    const pkg = buildSelectiveBackupPackage(state, {
      includeSettings: true,
      includeTimers: true,
      includeGroups: true,
      includeRules: true,
      includeSchedules: true,
      includeHistory: true,
    });
    const restored = applySelectiveBackupImport(
      createFallbackInitialState(),
      pkg,
      {
        includeSettings: true,
        includeTimers: true,
        includeGroups: true,
        includeRules: true,
        includeSchedules: true,
        includeHistory: true,
      },
      'replace'
    );
    assert.deepEqual(restored.keywordConfigs.timers[timerId].exclude_keywords, [
      'https://web.telegram.org/a/#612694173',
    ]);
    assert.deepEqual(restored.groups?.grp1.member_rules?.['msedge.exe'].exclude_keywords, [
      'https://web.telegram.org/a/#612694173',
    ]);
    assert.deepEqual(
      restored.schedules[0].app_keyword_rules?.['msedge.exe'].exclude_keywords,
      ['https://web.telegram.org/a/#612694173']
    );
  });

  it('filters FAQ entries cleanly by category and search text, linkifies extension URLs, and keeps all 8 language FAQ keys synced without reverse-mode mentions', async () => {
    const fs = await import('node:fs');
    const path = await import('node:path');
    const { FAQ_ENTRIES, filterFaqEntries, splitTextWithUrls } = await import('./faq.ts');

    const enJson = JSON.parse(
      fs.readFileSync(path.resolve(process.cwd(), 'languages/en.json'), 'utf8')
    ) as Record<string, string>;
    const resolveEn = (k: string) => enJson[k] ?? k;

    assert.equal(FAQ_ENTRIES.length, 14);
    assert.equal(filterFaqEntries(FAQ_ENTRIES, 'all', '', resolveEn).length, 14);
    assert.equal(filterFaqEntries(FAQ_ENTRIES, 'websites', '', resolveEn).length, 4);
    assert.equal(filterFaqEntries(FAQ_ENTRIES, 'rules', '', resolveEn).length, 4);
    assert.equal(filterFaqEntries(FAQ_ENTRIES, 'settings', '', resolveEn).length, 6);

    const urlMatches = filterFaqEntries(FAQ_ENTRIES, 'all', 'add-url-to-window-title', resolveEn);
    assert.equal(urlMatches.length, 1);
    assert.equal(urlMatches[0].id, '1');

    const urlSegments = splitTextWithUrls(enJson.faq_a_1);
    const extractedUrls = urlSegments.filter((s) => s.type === 'url').map((s) => s.value);
    assert.deepEqual(extractedUrls, [
      'https://addons.mozilla.org/en-US/firefox/addon/add-url-to-window-title/',
      'https://chromewebstore.google.com/detail/url-in-title/ignpacbgnbnkaiooknalneoeladjnfgb',
    ]);

    const excMatches = filterFaqEntries(FAQ_ENTRIES, 'websites', 'Exception keywords', resolveEn);
    assert.equal(excMatches.length, 1);
    assert.equal(excMatches[0].id, '2');

    const offlineMatches = filterFaqEntries(FAQ_ENTRIES, 'settings', 'offline', resolveEn);
    assert.equal(offlineMatches.length, 1);
    assert.equal(offlineMatches[0].id, '8');

    const watchdogMatches = filterFaqEntries(FAQ_ENTRIES, 'settings', 'Watchdog', resolveEn);
    assert.equal(watchdogMatches.length, 1);
    assert.equal(watchdogMatches[0].id, '10');

    assert.equal(filterFaqEntries(FAQ_ENTRIES, 'rules', 'Watchdog', resolveEn).length, 0);

    const uiKeys = [
      'nav_faq',
      'faq_page_title',
      'faq_page_subtitle',
      'faq_search_placeholder',
      'faq_clear_search',
      'faq_expand_all',
      'faq_collapse_all',
      'faq_cat_all',
      'faq_cat_websites',
      'faq_cat_rules',
      'faq_cat_settings',
      'faq_empty_title',
      'faq_empty_reset',
    ];
    for (const lang of ['en', 'ru', 'es', 'fr', 'ge', 'pt', 'jp', 'ch']) {
      const langData = JSON.parse(
        fs.readFileSync(path.resolve(process.cwd(), `languages/${lang}.json`), 'utf8')
      ) as Record<string, string>;
      const pubData = JSON.parse(
        fs.readFileSync(path.resolve(process.cwd(), `public/languages/${lang}.json`), 'utf8')
      ) as Record<string, string>;
      for (const k of uiKeys) {
        assert.ok(langData[k]?.trim().length > 0, `Missing ${k} in ${lang}.json`);
        assert.equal(langData[k], pubData[k]);
      }
      for (const entry of FAQ_ENTRIES) {
        assert.ok(langData[entry.questionKey]?.trim().length > 0, `Missing ${entry.questionKey} in ${lang}.json`);
        assert.ok(langData[entry.answerKey]?.trim().length > 0, `Missing ${entry.answerKey} in ${lang}.json`);
        assert.equal(langData[entry.questionKey], pubData[entry.questionKey]);
        assert.equal(langData[entry.answerKey], pubData[entry.answerKey]);
        assert.equal(
          /612694173|reverse mode|reverse matching|allow-only|emergency pause|for example|for instance|such as|chrome \/ edge/i.test(
            `${langData[entry.questionKey]} ${langData[entry.answerKey]}`
          ),
          false
        );
      }
    }
  });
});



