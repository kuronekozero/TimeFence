import type { AppStatePayload } from '../types';
import { formatIsoDate, getMondayOfWeek } from '../utils/formatters';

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

  return {
    timers: {
      [timer1Id]: {
        id: timer1Id,
        app: 'Steam.exe',
        limit: 7200,
        usage_offset: 0,
        name: 'Steam tracker [kw:community+3]',
      },
      [timer2Id]: {
        id: timer2Id,
        app: 'Discord.exe',
        limit: 3600,
        usage_offset: 0,
        name: 'Discord tracker',
      },
      [timer3Id]: {
        id: timer3Id,
        app: 'chrome.exe',
        limit: 2700,
        usage_offset: 0,
        name: 'Chrome tracker [kw:reddit]',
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
      'Code.exe': { total_seconds: 0, last_used: nowSec - 500 },
      'Obsidian.exe': { total_seconds: 0, last_used: nowSec - 600 },
      'anki.exe': { total_seconds: 0, last_used: nowSec - 700 },
    },
    blockedForToday: {},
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
        date: formatIsoDate(monday),
        start_time: '17:00',
        end_time: '19:00',
        is_recurring: false,
        color: '#356FE3',
      },
      {
        id: 'sched-discord-tue',
        app_names: ['Discord.exe'],
        date: formatIsoDate(tuesday),
        start_time: '18:00',
        end_time: '19:00',
        is_recurring: true,
        recurring_group_id: recurringGroupId,
        color: '#8064D9',
      },
      {
        id: 'sched-games-wed',
        app_names: ['Games'],
        date: formatIsoDate(wednesday),
        start_time: '16:00',
        end_time: '18:00',
        is_recurring: false,
        color: '#16865C',
      },
      {
        id: 'sched-steam-fri',
        app_names: ['Steam.exe'],
        date: formatIsoDate(friday),
        start_time: '18:00',
        end_time: '20:00',
        is_recurring: false,
        color: '#356FE3',
      },
      {
        id: 'sched-browser-sat',
        app_names: ['chrome.exe'],
        date: formatIsoDate(saturday),
        start_time: '12:00',
        end_time: '14:00',
        is_recurring: false,
        color: '#64748B',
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
        message: 'ActivityBlocker started successfully',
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
