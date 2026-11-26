import type {
  ActivityStatusKind,
  AppSettings,
  AppStatePayload,
  BackgroundConfig,
  ConfigurationBackupBundle,
  KeywordConfig,
  LanguageCode,
} from '../types';

const VALID_LANGUAGES = new Set<LanguageCode>([
  'en',
  'ru',
  'es',
  'fr',
  'ge',
  'pt',
  'jp',
  'ch',
]);

export function cleanUiText(raw: string | null | undefined): string {
  if (!raw) return '';
  // Remove leading/inline emoji symbols, variation selectors (U+FE0E/U+FE0F), ZWJ, combining keycap, and U+2139 (ℹ)
  return raw
    .replace(/[\u2139\uFE0E\uFE0F\u200D\u20E3\p{Extended_Pictographic}\p{So}]/gu, '')
    .replace(/^\s+|\s+$/g, '')
    .replace(/\s{2,}/g, ' ');
}

export function buildConfigBackupBundle(
  state: AppStatePayload
): ConfigurationBackupBundle {
  return {
    format: 'ActivityBlockerConfig',
    schema_version: 1,
    exported_at: new Date().toISOString(),
    settings: {
      ...state.settings,
      notification_times: [...(state.settings.notification_times || [5])],
    },
    timers: structuredClone(state.timers || {}),
    keywordConfigs: structuredClone(
      state.keywordConfigs || { apps: {}, timers: {} }
    ),
    backgroundConfigs: structuredClone(
      state.backgroundConfigs || { apps: {}, timers: {} }
    ),
    schedules: structuredClone(state.schedules || []),
  };
}

export function parseConfigBackupBundle(
  rawJson: string,
  fallbackSettings: AppSettings
): {
  settings: AppSettings;
  timers: AppStatePayload['timers'];
  keywordConfigs: AppStatePayload['keywordConfigs'];
  backgroundConfigs: AppStatePayload['backgroundConfigs'];
  schedules: AppStatePayload['schedules'];
} {
  let parsed: unknown;
  try {
    parsed = JSON.parse(rawJson);
  } catch {
    throw new Error('Selected file is not valid JSON.');
  }

  if (!parsed || typeof parsed !== 'object') {
    throw new Error('Invalid configuration bundle structure.');
  }

  const obj = parsed as Record<string, unknown>;
  if (obj.format !== 'ActivityBlockerConfig') {
    throw new Error('Unsupported configuration file format.');
  }

  const rawSettings = (obj.settings || {}) as Partial<AppSettings>;
  const lang =
    typeof rawSettings.language === 'string' &&
    VALID_LANGUAGES.has(rawSettings.language as LanguageCode)
      ? (rawSettings.language as LanguageCode)
      : fallbackSettings.language;

  const times = Array.isArray(rawSettings.notification_times)
    ? rawSettings.notification_times
        .map((n) => Number(n))
        .filter((n) => Number.isInteger(n) && n >= 1 && n <= 1440)
    : fallbackSettings.notification_times;

  const settings: AppSettings = {
    afk_enabled:
      typeof rawSettings.afk_enabled === 'boolean'
        ? rawSettings.afk_enabled
        : fallbackSettings.afk_enabled,
    afk_timeout: clampInt(rawSettings.afk_timeout, 5, 86400, fallbackSettings.afk_timeout),
    daily_reset_enabled:
      typeof rawSettings.daily_reset_enabled === 'boolean'
        ? rawSettings.daily_reset_enabled
        : fallbackSettings.daily_reset_enabled,
    daily_reset_hour: clampInt(rawSettings.daily_reset_hour, 0, 23, fallbackSettings.daily_reset_hour),
    daily_reset_minute: clampInt(rawSettings.daily_reset_minute, 0, 59, fallbackSettings.daily_reset_minute),
    password_enabled:
      typeof rawSettings.password_enabled === 'boolean'
        ? rawSettings.password_enabled && Boolean(rawSettings.hashed_password)
        : fallbackSettings.password_enabled,
    hashed_password:
      typeof rawSettings.hashed_password === 'string' &&
      rawSettings.hashed_password.length > 0
        ? rawSettings.hashed_password
        : rawSettings.password_enabled
          ? fallbackSettings.hashed_password
          : null,
    notifications_enabled:
      typeof rawSettings.notifications_enabled === 'boolean'
        ? rawSettings.notifications_enabled
        : fallbackSettings.notifications_enabled,
    warning_widget_enabled:
      typeof rawSettings.warning_widget_enabled === 'boolean'
        ? rawSettings.warning_widget_enabled
        : fallbackSettings.warning_widget_enabled,
    notification_times: times.length > 0 ? times : [5],
    sound_enabled:
      typeof rawSettings.sound_enabled === 'boolean'
        ? rawSettings.sound_enabled
        : fallbackSettings.sound_enabled,
    dark_mode_enabled:
      typeof rawSettings.dark_mode_enabled === 'boolean'
        ? rawSettings.dark_mode_enabled
        : fallbackSettings.dark_mode_enabled,
    delay_enabled:
      typeof rawSettings.delay_enabled === 'boolean'
        ? rawSettings.delay_enabled
        : fallbackSettings.delay_enabled,
    delay_duration: clampInt(rawSettings.delay_duration, 1, 3600, fallbackSettings.delay_duration),
    language: lang,
    include_previous_usage:
      typeof rawSettings.include_previous_usage === 'boolean'
        ? rawSettings.include_previous_usage
        : fallbackSettings.include_previous_usage,
    autostart_enabled:
      typeof rawSettings.autostart_enabled === 'boolean'
        ? rawSettings.autostart_enabled
        : fallbackSettings.autostart_enabled,
    background_run_enabled:
      typeof rawSettings.background_run_enabled === 'boolean'
        ? rawSettings.background_run_enabled
        : fallbackSettings.background_run_enabled,
    watchdog_enabled:
      typeof rawSettings.watchdog_enabled === 'boolean'
        ? rawSettings.watchdog_enabled
        : fallbackSettings.watchdog_enabled,
  };

  const timers: AppStatePayload['timers'] = {};
  if (obj.timers && typeof obj.timers === 'object') {
    for (const [id, entry] of Object.entries(
      obj.timers as Record<string, unknown>
    )) {
      if (!entry || typeof entry !== 'object') continue;
      const item = entry as Record<string, unknown>;
      const app = typeof item.app === 'string' ? item.app.trim() : '';
      const limit = Number(item.limit);
      if (!app || isProtectedSelfApp(app) || !Number.isFinite(limit) || limit <= 0) {
        continue;
      }
      timers[id] = {
        id: typeof item.id === 'string' && item.id ? item.id : id,
        app,
        limit: Math.floor(limit),
        usage_offset: Math.max(0, Math.floor(Number(item.usage_offset) || 0)),
        name:
          typeof item.name === 'string' && item.name.trim()
            ? item.name
            : `${getDisplayAppTitle(app)} tracker`,
      };
    }
  }

  const rawKw = (obj.keywordConfigs || {}) as Partial<AppStatePayload['keywordConfigs']>;
  const keywordConfigs: AppStatePayload['keywordConfigs'] = {
    apps:
      rawKw.apps && typeof rawKw.apps === 'object' ? rawKw.apps : {},
    timers:
      rawKw.timers && typeof rawKw.timers === 'object' ? rawKw.timers : {},
  };

  const rawBg = (obj.backgroundConfigs || {}) as Partial<AppStatePayload['backgroundConfigs']>;
  const backgroundConfigs: AppStatePayload['backgroundConfigs'] = {
    apps:
      rawBg.apps && typeof rawBg.apps === 'object' ? rawBg.apps : {},
    timers:
      rawBg.timers && typeof rawBg.timers === 'object' ? rawBg.timers : {},
  };

  const schedules = Array.isArray(obj.schedules)
    ? obj.schedules.filter(
        (s): s is AppStatePayload['schedules'][number] =>
          Boolean(s) &&
          typeof s === 'object' &&
          Array.isArray((s as { app_names?: unknown }).app_names) &&
          typeof (s as { date?: unknown }).date === 'string' &&
          typeof (s as { start_time?: unknown }).start_time === 'string' &&
          typeof (s as { end_time?: unknown }).end_time === 'string'
      )
    : [];

  return {
    settings,
    timers,
    keywordConfigs,
    backgroundConfigs,
    schedules,
  };
}

function clampInt(
  value: unknown,
  min: number,
  max: number,
  fallback: number
): number {
  const n = Number(value);
  if (!Number.isFinite(n)) return fallback;
  return Math.min(max, Math.max(min, Math.round(n)));
}

export const BLOCKED_PROGRAM_NAMES = new Set([
  'ActivityBlocker.exe',
  'python.exe',
  'pythonw.exe',
  'python3.exe',
  'python3w.exe',
  'UI.py',
  'Activity Blocker.exe',
  'activity_blocker.exe',
  'activity-blocker.exe',
  'UI.exe',
  'main.exe',
]);

export function isProtectedSelfApp(appName: string): boolean {
  return BLOCKED_PROGRAM_NAMES.has(appName);
}

export function formatTimeDisplay(totalSeconds: number): string {
  const safe = Math.max(0, Math.floor(totalSeconds));
  const hours = Math.floor(safe / 3600);
  const minutes = Math.floor((safe % 3600) / 60);
  const seconds = safe % 60;
  return `${String(hours).padStart(2, '0')}:${String(minutes).padStart(2, '0')}:${String(seconds).padStart(2, '0')}`;
}

export function formatBudgetDuration(totalSeconds: number): string {
  const safe = Math.max(0, Math.floor(totalSeconds));
  const hours = Math.floor(safe / 3600);
  const minutes = Math.floor((safe % 3600) / 60);
  const seconds = safe % 60;

  if (hours > 0) {
    return `${hours} h ${String(minutes).padStart(2, '0')} m`;
  }
  if (minutes > 0) {
    if (seconds > 0 && minutes < 10) {
      return `${minutes} m ${String(seconds).padStart(2, '0')} s`;
    }
    return `${minutes} m`;
  }
  return `${seconds} s`;
}

export function normalizeTimeInput(timeStr: string): string {
  if (!timeStr || !timeStr.trim()) {
    throw new Error('Time cannot be empty');
  }
  const trimmed = timeStr.trim();
  const hhmmMatch = trimmed.match(/^(\d{1,2}):(\d{1,2})$/);
  const hhMatch = trimmed.match(/^(\d{1,2})$/);

  let hour: number;
  let minute: number;

  if (hhmmMatch) {
    hour = parseInt(hhmmMatch[1], 10);
    minute = parseInt(hhmmMatch[2], 10);
  } else if (hhMatch) {
    hour = parseInt(hhMatch[1], 10);
    minute = 0;
  } else {
    throw new Error(`Invalid time format: '${timeStr}'`);
  }

  if (hour < 0 || hour > 23) {
    throw new Error('Hour must be between 0 and 23');
  }
  if (minute < 0 || minute > 59) {
    throw new Error('Minute must be between 0 and 59');
  }

  return `${String(hour).padStart(2, '0')}:${String(minute).padStart(2, '0')}`;
}

export function matchesKeywords(
  config: KeywordConfig | undefined,
  windowTitle: string | null | undefined
): boolean {
  if (!config || !config.enabled || config.keywords.length === 0) {
    return true;
  }

  const title = windowTitle ?? '';
  const searchTitle = config.case_sensitive ? title : title.toLowerCase();
  const hasMatch = config.keywords.some((kw) => {
    const needle = config.case_sensitive ? kw : kw.toLowerCase();
    return needle.length > 0 && searchTitle.includes(needle);
  });

  return config.reverse_keywords ? !hasMatch : hasMatch;
}

export function shouldTimerBlockAppNow(
  config: KeywordConfig | undefined,
  windowTitle: string | null | undefined
): boolean {
  if (!config || !config.enabled || config.keywords.length === 0) {
    return true;
  }
  if (config.block_mode === 'full_app') {
    return true;
  }
  // keyword_only: only block when keywords currently match
  return matchesKeywords(config, windowTitle);
}

export function buildTimerDisplayName(
  app: string,
  kwConfig?: KeywordConfig,
  bgConfig?: BackgroundConfig
): string {
  const parts: string[] = [];
  if (bgConfig?.enabled) {
    parts.push('BG');
  }
  if (kwConfig?.enabled && kwConfig.keywords.length > 0) {
    const first = kwConfig.keywords[0].slice(0, 12);
    const extra = kwConfig.keywords.length - 1;
    parts.push(extra > 0 ? `kw:${first}+${extra}` : `kw:${first}`);
  }
  if (parts.length > 0) {
    return `${app} tracker [${parts.join(', ')}]`;
  }
  return `${app} tracker`;
}

export function getAppAvatarLetter(name: string): string {
  const clean = name.replace(/\.exe$/i, '').trim();
  return clean.charAt(0).toUpperCase() || 'A';
}

export function getDisplayAppTitle(name: string): string {
  const base = name.replace(/\.exe$/i, '').trim();
  if (!base) return name;
  return base.charAt(0).toUpperCase() + base.slice(1);
}

const SCHEDULE_PALETTE = [
  { bg: '#356FE3', hoverBg: '#2558C4' },
  { bg: '#8064D9', hoverBg: '#6B4EC4' },
  { bg: '#16865C', hoverBg: '#126E4B' },
  { bg: '#64748B', hoverBg: '#475569' },
];

export function pickScheduleColor(
  appNames: string[],
  explicitColor?: string
): { bg: string; hoverBg: string } {
  if (explicitColor) {
    const found = SCHEDULE_PALETTE.find(
      (c) => c.bg.toLowerCase() === explicitColor.toLowerCase()
    );
    return found || { bg: explicitColor, hoverBg: explicitColor };
  }
  const primary = (appNames[0] || '').toLowerCase();
  if (primary.includes('discord') || primary.includes('telegram')) {
    return SCHEDULE_PALETTE[1];
  }
  if (primary.includes('game') || primary.includes('anki')) {
    return SCHEDULE_PALETTE[2];
  }
  if (
    primary.includes('msedge') ||
    primary.includes('firefox') ||
    primary.includes('chrome') ||
    primary.includes('browser')
  ) {
    return SCHEDULE_PALETTE[3];
  }
  if (primary.includes('steam') || primary.includes('photoshop')) {
    return SCHEDULE_PALETTE[0];
  }
  let hash = 0;
  for (let i = 0; i < primary.length; i++) {
    hash = (hash * 31 + primary.charCodeAt(i)) >>> 0;
  }
  return SCHEDULE_PALETTE[hash % SCHEDULE_PALETTE.length];
}

export function inferActivityStatus(
  message: string,
  explicitStatus?: ActivityStatusKind
): { kind: ActivityStatusKind; label: string } {
  const statusMap: Record<ActivityStatusKind, string> = {
    warning: 'Warning shown',
    monitoring: 'Monitoring',
    settings: 'Settings',
    system: 'System',
    active: 'Active',
    blocked: 'Blocked',
  };

  if (explicitStatus && statusMap[explicitStatus]) {
    return { kind: explicitStatus, label: statusMap[explicitStatus] };
  }

  const lower = message.toLowerCase();
  if (lower.includes('blocked') || lower.includes('terminated')) {
    return { kind: 'blocked', label: 'Blocked' };
  }
  if (lower.includes('warning') || lower.includes('limit') && lower.includes('reached')) {
    return { kind: 'warning', label: 'Warning shown' };
  }
  if (
    lower.includes('setting') ||
    lower.includes('updated') ||
    lower.includes('set time limit') ||
    lower.includes('schedule')
  ) {
    return { kind: 'settings', label: 'Settings' };
  }
  if (lower.includes('monitoring') || lower.includes('detected')) {
    return { kind: 'monitoring', label: 'Monitoring' };
  }
  if (lower.includes('connected') || lower.includes('active')) {
    return { kind: 'active', label: 'Active' };
  }
  return { kind: 'system', label: 'System' };
}

export async function hashPasswordSha256(password: string): Promise<string> {
  const encoder = new TextEncoder();
  const data = encoder.encode(password);
  const hashBuffer = await crypto.subtle.digest('SHA-256', data);
  const hashArray = Array.from(new Uint8Array(hashBuffer));
  return hashArray.map((b) => b.toString(16).padStart(2, '0')).join('');
}

export function getTodayIsoDate(): string {
  const d = new Date();
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}

export function getMondayOfWeek(date: Date): Date {
  const d = new Date(date);
  d.setHours(0, 0, 0, 0);
  const day = d.getDay();
  const diff = day === 0 ? -6 : 1 - day;
  d.setDate(d.getDate() + diff);
  return d;
}

export function formatIsoDate(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}
