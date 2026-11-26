import type {
  ActivityStatusKind,
  BackgroundConfig,
  KeywordConfig,
} from '../types';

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
