import type { AppStatePayload, DailyUsageSnapshot } from '../types';
import {
  classifyAppCategory,
  formatIsoDate,
  getMondayOfWeek,
} from '../utils/formatters';

export function buildSeedDailyHistory(
  anchorDate: Date = new Date()
): Record<string, DailyUsageSnapshot> {
  const history: Record<string, DailyUsageSnapshot> = {};

  const appTemplates: { app: string; baseMin: number; weightPattern: number[] }[] = [
    { app: 'Code.exe', baseMin: 115, weightPattern: [1.2, 1.3, 1.1, 1.25, 1.0, 0.35, 0.25] },
    { app: 'chrome.exe', baseMin: 78, weightPattern: [1.0, 1.15, 0.95, 1.1, 1.05, 1.25, 1.15] },
    { app: 'Steam.exe', baseMin: 64, weightPattern: [0.65, 0.7, 0.8, 0.75, 1.2, 1.9, 1.75] },
    { app: 'Discord.exe', baseMin: 42, weightPattern: [0.8, 0.9, 0.85, 0.95, 1.15, 1.35, 1.25] },
    { app: 'msedge.exe', baseMin: 26, weightPattern: [1.1, 1.0, 1.2, 0.9, 0.85, 0.5, 0.4] },
    { app: 'Obsidian.exe', baseMin: 34, weightPattern: [1.15, 1.1, 1.0, 1.2, 0.9, 0.6, 0.7] },
    { app: 'firefox.exe', baseMin: 18, weightPattern: [0.9, 0.85, 1.1, 0.95, 1.0, 1.1, 1.0] },
    { app: 'Telegram.exe', baseMin: 16, weightPattern: [0.9, 1.0, 0.95, 1.1, 1.05, 1.2, 1.1] },
  ];

  const siteTemplates: {
    site: string;
    browser: string;
    baseMin: number;
    sampleTitle: string;
  }[] = [
    { site: 'youtube.com', browser: 'chrome.exe', baseMin: 32, sampleTitle: 'System Architecture Deep Dive - YouTube' },
    { site: 'github.com', browser: 'chrome.exe', baseMin: 24, sampleTitle: 'Pull Requests · Workspace - GitHub' },
    { site: 'reddit.com', browser: 'chrome.exe', baseMin: 19, sampleTitle: 'r/productivity - Reddit' },
    { site: 'stackoverflow.com', browser: 'msedge.exe', baseMin: 14, sampleTitle: 'TypeScript discriminated unions - Stack Overflow' },
    { site: 'twitch.tv', browser: 'firefox.exe', baseMin: 15, sampleTitle: 'Live Stream - Twitch' },
    { site: 'docs.google.com', browser: 'msedge.exe', baseMin: 12, sampleTitle: 'Q4 Roadmap - Google Docs' },
    { site: 'x.com', browser: 'chrome.exe', baseMin: 10, sampleTitle: 'Home / X' },
  ];

  const hourlyWeights = [
    0.01, 0.0, 0.0, 0.0, 0.0, 0.0,
    0.01, 0.03, 0.05, 0.08, 0.09, 0.09,
    0.06, 0.07, 0.08, 0.08, 0.07, 0.06,
    0.06, 0.06, 0.05, 0.03, 0.02, 0.01,
  ];

  const todayIso = formatIsoDate(anchorDate);

  for (let daysAgo = 34; daysAgo >= 0; daysAgo--) {
    const d = new Date(anchorDate);
    d.setHours(0, 0, 0, 0);
    d.setDate(d.getDate() - daysAgo);
    const iso = formatIsoDate(d);
    const jsDay = d.getDay();
    const pyWeekday = jsDay === 0 ? 6 : jsDay - 1;
    const wave = 0.86 + ((daysAgo * 17 + pyWeekday * 13) % 29) / 100;

    const apps: DailyUsageSnapshot['apps'] = {};
    let totalSec = 0;

    for (const tpl of appTemplates) {
      let sec = Math.round(tpl.baseMin * 60 * tpl.weightPattern[pyWeekday] * wave);
      if (iso === todayIso) {
        if (tpl.app === 'Steam.exe') sec = 5040;
        else if (tpl.app === 'Discord.exe') sec = 1920;
        else if (tpl.app === 'chrome.exe') sec = 1080;
        else if (tpl.app === 'msedge.exe') sec = 420;
        else if (tpl.app === 'firefox.exe') sec = 300;
        else if (tpl.app === 'Telegram.exe') sec = 180;
      }
      apps[tpl.app] = {
        app: tpl.app,
        category: classifyAppCategory(tpl.app),
        seconds: sec,
      };
      totalSec += sec;
    }

    const websites: DailyUsageSnapshot['websites'] = {};
    for (const st of siteTemplates) {
      const siteScale = iso === todayIso ? 0.55 : wave * (pyWeekday >= 5 ? 1.25 : 0.95);
      const sec = Math.max(120, Math.round(st.baseMin * 60 * siteScale));
      websites[st.site] = {
        site: st.site,
        browser: st.browser,
        seconds: sec,
        last_title: st.sampleTitle,
      };
    }

    const hourlySeconds = hourlyWeights.map((w, h) => {
      const jitter = 0.85 + ((h * 7 + daysAgo * 3) % 30) / 100;
      return Math.round(totalSec * w * jitter);
    });

    history[iso] = {
      date: iso,
      total_seconds: totalSec,
      hourly_seconds: hourlySeconds,
      apps,
      websites,
    };
  }

  return history;
}

export function createFallbackInitialState(): AppStatePayload {
  const nowSec = Date.now() / 1000;
  const monday = getMondayOfWeek(new Date());
  const tuesday = new Date(monday);
  tuesday.setDate(monday.getDate() + 1);
  const wednesday = new Date(monday);
  wednesday.setDate(monday.getDate() + 2);
  const friday = new Date(monday);
  friday.setDate(monday.getDate() + 4);
  const saturday = new Date(monday);
  saturday.setDate(monday.getDate() + 5);

  const recurringGroupId = 'rec-discord-morning';

  const timer1Id = '934f660a-9ab7-4ebb-9801-a68c1a0d7419';
  const timer2Id = '07f98cfd-7847-48f7-ae39-e26f8e42396a';
  const timer3Id = '8b72b04a-98bd-4cba-b10a-759704d515d0';

  const gamesGroupId = 'grp-games';
  const socialGroupId = 'grp-social';

  return {
    groups: {
      [gamesGroupId]: {
        id: gamesGroupId,
        name: 'Games',
        app_names: ['Steam.exe', 'Roblox.exe'],
        color: '#8B5CF6',
      },
      [socialGroupId]: {
        id: socialGroupId,
        name: 'Social Media',
        app_names: ['Discord.exe', 'Telegram.exe'],
        color: '#16865C',
      },
    },
    timers: {
      [timer1Id]: {
        id: timer1Id,
        app: 'Steam.exe',
        target_type: 'app',
        limit: 7200,
        usage_offset: 0,
        name: 'Steam tracker [kw:community+3]',
        schedule_type: 'every_day',
        active_days: [0, 1, 2, 3, 4, 5, 6],
        specific_date: null,
        reverse_mode: false,
      },
      [timer2Id]: {
        id: timer2Id,
        app: 'Discord.exe',
        target_type: 'app',
        limit: 3600,
        usage_offset: 0,
        name: 'Discord tracker',
        schedule_type: 'days_of_week',
        active_days: [0, 1, 2, 3, 4],
        specific_date: null,
        reverse_mode: false,
      },
      [timer3Id]: {
        id: timer3Id,
        app: 'chrome.exe',
        target_type: 'app',
        limit: 2700,
        usage_offset: 0,
        name: 'Chrome tracker [kw:reddit]',
        schedule_type: 'every_day',
        active_days: [0, 1, 2, 3, 4, 5, 6],
        specific_date: null,
        reverse_mode: false,
      },
    },
    timerUsage: {
      [timer1Id]: { total_seconds: 5040, last_update: nowSec },
      [timer2Id]: { total_seconds: 1920, last_update: nowSec },
      [timer3Id]: { total_seconds: 1080, last_update: nowSec },
    },
    appUsage: {
      'Steam.exe': { total_seconds: 5040, last_used: nowSec - 45 },
      'Discord.exe': { total_seconds: 1920, last_used: nowSec - 90 },
      'chrome.exe': { total_seconds: 1080, last_used: nowSec - 140 },
      'msedge.exe': { total_seconds: 420, last_used: nowSec - 240 },
      'firefox.exe': { total_seconds: 300, last_used: nowSec - 320 },
      'Telegram.exe': { total_seconds: 180, last_used: nowSec - 400 },
      'Code.exe': { total_seconds: 5400, last_used: nowSec - 500 },
      'Obsidian.exe': { total_seconds: 1800, last_used: nowSec - 600 },
      'anki.exe': { total_seconds: 600, last_used: nowSec - 700 },
      'Roblox.exe': { total_seconds: 0, last_used: nowSec - 800 },
    },
    dailyHistory: buildSeedDailyHistory(),
    blockedForToday: {},
    scheduleLimitUsage: {},
    reverse_blocking_paused: false,
    keywordConfigs: {
      apps: {},
      timers: {
        [timer1Id]: {
          keywords: ['community', 'chat', 'store', 'forum'],
          case_sensitive: false,
          block_mode: 'full_app',
          enabled: true,
          reverse_keywords: false,
        },
        [timer2Id]: {
          keywords: [],
          case_sensitive: false,
          block_mode: 'full_app',
          enabled: false,
          reverse_keywords: false,
        },
        [timer3Id]: {
          keywords: ['reddit'],
          case_sensitive: false,
          block_mode: 'keyword_only',
          enabled: true,
          reverse_keywords: false,
        },
      },
    },
    backgroundConfigs: {
      apps: {},
      timers: {
        [timer1Id]: { enabled: false },
        [timer2Id]: { enabled: false },
        [timer3Id]: { enabled: false },
      },
    },
    schedules: [
      {
        id: 'sched-steam-mon',
        app_names: ['Steam.exe'],
        group_ids: [],
        date: formatIsoDate(monday),
        start_time: '17:00',
        end_time: '19:00',
        is_recurring: false,
        color: '#356FE3',
        rule_mode: 'full_block',
        time_limit_seconds: 0,
        reverse_mode: false,
      },
      {
        id: 'sched-discord-tue',
        app_names: ['Discord.exe'],
        group_ids: [],
        date: formatIsoDate(tuesday),
        start_time: '18:00',
        end_time: '19:00',
        is_recurring: true,
        recurring_group_id: recurringGroupId,
        color: '#8064D9',
        rule_mode: 'full_block',
        time_limit_seconds: 0,
        reverse_mode: false,
      },
      {
        id: 'sched-games-wed',
        app_names: [],
        group_ids: [gamesGroupId],
        date: formatIsoDate(wednesday),
        start_time: '16:00',
        end_time: '18:00',
        is_recurring: false,
        color: '#16865C',
        rule_mode: 'time_limit',
        time_limit_seconds: 1800,
        reverse_mode: false,
      },
      {
        id: 'sched-steam-fri',
        app_names: ['Steam.exe'],
        group_ids: [],
        date: formatIsoDate(friday),
        start_time: '18:00',
        end_time: '20:00',
        is_recurring: false,
        color: '#356FE3',
        rule_mode: 'full_block',
        time_limit_seconds: 0,
        reverse_mode: false,
      },
      {
        id: 'sched-browser-sat',
        app_names: ['chrome.exe'],
        group_ids: [],
        date: formatIsoDate(saturday),
        start_time: '12:00',
        end_time: '14:00',
        is_recurring: false,
        color: '#64748B',
        rule_mode: 'full_block',
        time_limit_seconds: 0,
        reverse_mode: false,
      },
    ],
    settings: {
      afk_enabled: true,
      afk_timeout: 60,
      daily_reset_enabled: true,
      daily_reset_hour: 0,
      daily_reset_minute: 0,
      password_enabled: false,
      hashed_password: null,
      notifications_enabled: true,
      warning_widget_enabled: true,
      notification_times: [5],
      sound_enabled: true,
      dark_mode_enabled: false,
      delay_enabled: false,
      delay_duration: 60,
      language: 'en',
      include_previous_usage: true,
      autostart_enabled: false,
      background_run_enabled: true,
      watchdog_enabled: true,
    },
    activityLog: [
      {
        id: 'init-1',
        timestamp: '10:32:14',
        message: 'Steam reached 70% of its daily limit',
        status: 'warning',
      },
      {
        id: 'init-2',
        timestamp: '10:16:08',
        message: 'Discord monitoring started',
        status: 'monitoring',
      },
      {
        id: 'init-3',
        timestamp: '09:58:42',
        message: 'Chrome daily limit updated to 45 minutes',
        status: 'settings',
      },
      {
        id: 'init-4',
        timestamp: '09:42:01',
        message: 'TimeFence started successfully',
        status: 'system',
      },
      {
        id: 'init-5',
        timestamp: '09:41:55',
        message: 'Protection service connected',
        status: 'active',
      },
    ],
  };
}
