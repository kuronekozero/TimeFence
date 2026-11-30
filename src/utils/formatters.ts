import type {
  ActivityStatusKind,
  AppCategory,
  AppStatePayload,
  BackgroundConfig,
  ConfigBackupPackage,
  DailyUsageSnapshot,
  KeywordConfig,
  StatsRangeMode,
  TimerData,
} from '../types';

export const BLOCKED_PROGRAM_NAMES = new Set([
  'TimeFence.exe',
  'TimeFence.WinUI.exe',
  'TimeFence.Watchdog.exe',
  'python.exe',
  'pythonw.exe',
  'python3.exe',
  'python3w.exe',
  'UI.py',
  'UI.exe',
  'main.exe',
]);

export function isProtectedSelfApp(appName: string): boolean {
  return BLOCKED_PROGRAM_NAMES.has(appName);
}

/**
 * Strips leading emojis, variation selectors, and BMP info symbols (like U+2139 'ℹ' + U+FE0F)
 * so sidebar items like "ℹ️ О программе" render cleanly alongside the icon chip.
 */
export function cleanTranslationText(text: string): string {
  if (!text) return '';
  return text
    .replace(/^[\p{Extended_Pictographic}\p{So}\u2139\u2600-\u27BF\uFE0F\u200D\s]+/gu, '')
    .trim();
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

export function toPythonWeekday(date: Date): number {
  const jsDay = date.getDay();
  return jsDay === 0 ? 6 : jsDay - 1;
}

export function isTimerActiveOnDate(timer: TimerData, date: Date): boolean {
  const mode = timer.schedule_type || 'every_day';
  if (mode === 'every_day') {
    return true;
  }
  if (mode === 'days_of_week') {
    const days = timer.active_days || [];
    if (days.length === 0) return false;
    return days.includes(toPythonWeekday(date));
  }
  if (mode === 'specific_date') {
    return Boolean(timer.specific_date && timer.specific_date === formatIsoDate(date));
  }
  return true;
}

export function isTimerExpired(timer: TimerData, date: Date): boolean {
  if ((timer.schedule_type || 'every_day') !== 'specific_date') {
    return false;
  }
  if (!timer.specific_date) return false;
  return formatIsoDate(date) > timer.specific_date;
}

export function formatTimerScheduleSummary(
  timer: TimerData,
  dayNames: string[],
  everyDayLabel: string
): string {
  const mode = timer.schedule_type || 'every_day';
  if (mode === 'every_day') {
    return everyDayLabel;
  }
  if (mode === 'specific_date') {
    return timer.specific_date || everyDayLabel;
  }
  const days = (timer.active_days || []).slice().sort((a, b) => a - b);
  if (days.length === 0 || days.length === 7) return everyDayLabel;
  return days.map((d) => dayNames[d] || '').filter(Boolean).join(', ');
}

function getKeywordMatchVariants(rawKeyword: string): string[] {
  const trimmed = rawKeyword.trim();
  if (!trimmed) return [];
  const variants = new Set<string>([trimmed]);

  if (!trimmed.includes(' ')) {
    let candidate = trimmed;
    let changed = false;

    if (/^https:\/\//i.test(candidate)) {
      candidate = candidate.slice(8);
      changed = true;
    } else if (/^http:\/\//i.test(candidate)) {
      candidate = candidate.slice(7);
      changed = true;
    }

    if (/^www\./i.test(candidate) && candidate.length > 4) {
      if (changed) {
        const beforeWww = candidate.replace(/\/+$/, '');
        if (beforeWww) variants.add(beforeWww);
      }
      candidate = candidate.slice(4);
      changed = true;
    }

    const noTrailing = candidate.replace(/\/+$/, '');
    if (noTrailing !== candidate && noTrailing.length > 0) {
      candidate = noTrailing;
      changed = true;
    }

    if (changed && candidate.length > 0) {
      variants.add(candidate);
    }
  }

  return Array.from(variants);
}

function buildTargetCandidates(
  windowTitle: string | null | undefined,
  activeUrl: string | null | undefined,
  caseSensitive: boolean
): string[] {
  const normalizedDomain = normalizeDomainFromUrl(activeUrl);
  const candidates: string[] = [];
  if (windowTitle) {
    candidates.push(windowTitle);
    if (!activeUrl || !activeUrl.trim()) {
      const inferredWindowSite = extractWebsiteFromTitle('msedge.exe', windowTitle);
      if (inferredWindowSite) candidates.push(inferredWindowSite);
    }
  }
  if (activeUrl) candidates.push(activeUrl);
  if (normalizedDomain) candidates.push(normalizedDomain);

  return caseSensitive ? candidates : candidates.map((c) => c.toLowerCase());
}

function matchesAnyVariantInTarget(
  rawKeywords: readonly string[],
  windowTitle: string | null | undefined,
  activeUrl: string | null | undefined,
  caseSensitive: boolean
): boolean {
  if (rawKeywords.length === 0) return false;
  const normalizedCandidates = buildTargetCandidates(windowTitle, activeUrl, caseSensitive);
  if (normalizedCandidates.length === 0) return false;

  return rawKeywords.some((rawKw) =>
    getKeywordMatchVariants(rawKw).some((variant) => {
      const needle = caseSensitive ? variant : variant.toLowerCase();
      return (
        needle.length > 0 &&
        normalizedCandidates.some((haystack) => haystack.includes(needle))
      );
    })
  );
}

function singleTargetMatches(
  windowTitle: string | null | undefined,
  activeUrl: string | null | undefined,
  includeList: readonly string[],
  excludeList: readonly string[],
  caseSensitive: boolean,
  reverseKeywords: boolean
): boolean {
  const hasInclude = includeList.length > 0;
  const hasExclude = excludeList.length > 0;

  const includeMatched =
    !hasInclude ||
    matchesAnyVariantInTarget(includeList, windowTitle, activeUrl, caseSensitive);
  const baseMatch = reverseKeywords ? (hasInclude ? !includeMatched : true) : includeMatched;
  if (!baseMatch) return false;

  if (
    hasExclude &&
    matchesAnyVariantInTarget(excludeList, windowTitle, activeUrl, caseSensitive)
  ) {
    return false;
  }
  return true;
}

export function matchesKeywords(
  config: KeywordConfig | undefined,
  windowTitle: string | null | undefined,
  activeUrl?: string | null,
  additionalTargets?: readonly string[]
): boolean {
  const includeList = (config?.keywords || []).filter((k) => k.trim().length > 0);
  const excludeList = (config?.exclude_keywords || []).filter((k) => k.trim().length > 0);
  const hasInclude = includeList.length > 0;
  const hasExclude = excludeList.length > 0;

  if (!config || !config.enabled || (!hasInclude && !hasExclude)) {
    return true;
  }

  const caseSensitive = Boolean(config.case_sensitive);

  if (!config.reverse_keywords) {
    if (
      singleTargetMatches(
        windowTitle,
        activeUrl,
        includeList,
        excludeList,
        caseSensitive,
        false
      )
    ) {
      return true;
    }

    if (additionalTargets) {
      for (const target of additionalTargets) {
        if (
          target &&
          singleTargetMatches(
            target,
            undefined,
            includeList,
            excludeList,
            caseSensitive,
            false
          )
        ) {
          return true;
        }
      }
    }

    return false;
  }

  // Reverse matching: any matching include keyword OR exception keyword in foreground or open tabs suppresses tracking/blocking
  if (hasInclude) {
    if (matchesAnyVariantInTarget(includeList, windowTitle, activeUrl, caseSensitive)) {
      return false;
    }
    if (additionalTargets) {
      for (const target of additionalTargets) {
        if (target && matchesAnyVariantInTarget(includeList, target, undefined, caseSensitive)) {
          return false;
        }
      }
    }
  }

  if (hasExclude) {
    if (matchesAnyVariantInTarget(excludeList, windowTitle, activeUrl, caseSensitive)) {
      return false;
    }
    if (additionalTargets) {
      for (const target of additionalTargets) {
        if (target && matchesAnyVariantInTarget(excludeList, target, undefined, caseSensitive)) {
          return false;
        }
      }
    }
  }

  return true;
}

export function shouldTimerBlockAppNow(
  config: KeywordConfig | undefined,
  windowTitle: string | null | undefined,
  activeUrl?: string | null,
  additionalTargets?: readonly string[]
): boolean {
  const hasInclude = Boolean(config?.keywords?.some((k) => k.trim().length > 0));
  const hasExclude = Boolean(config?.exclude_keywords?.some((k) => k.trim().length > 0));
  if (!config || !config.enabled || (!hasInclude && !hasExclude)) {
    return true;
  }
  if (config.block_mode === 'full_app') {
    return true;
  }
  return matchesKeywords(config, windowTitle, activeUrl, additionalTargets);
}

export function buildTimerDisplayName(
  app: string,
  kwConfig?: KeywordConfig,
  bgConfig?: BackgroundConfig,
  reverseMode = false
): string {
  const parts: string[] = [];
  if (reverseMode) {
    parts.push('ALLOW ONLY');
  }
  if (bgConfig?.enabled) {
    parts.push('BG');
  }
  if (kwConfig?.enabled) {
    const cleanKeywords = (kwConfig.keywords || []).map((k) => k.trim()).filter(Boolean);
    const cleanExcludes = (kwConfig.exclude_keywords || []).map((k) => k.trim()).filter(Boolean);
    if (cleanKeywords.length > 0) {
      const first = cleanKeywords[0].slice(0, 12);
      const extra = cleanKeywords.length - 1;
      parts.push(extra > 0 ? `kw:${first}+${extra}` : `kw:${first}`);
    }
    if (cleanExcludes.length > 0) {
      parts.push(`exc:${cleanExcludes.length}`);
    }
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
  if (lower.includes('warning') || (lower.includes('limit') && lower.includes('reached'))) {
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

export function buildConfigBackupPackage(state: AppStatePayload): ConfigBackupPackage {
  return {
    format: 'TimeFenceConfig',
    schema_version: 1,
    exported_at_utc: new Date().toISOString(),
    app_version: '1.0.0',
    settings: { ...state.settings },
    timers: { ...state.timers },
    keywordConfigs: {
      apps: { ...state.keywordConfigs.apps },
      timers: { ...state.keywordConfigs.timers },
    },
    backgroundConfigs: {
      apps: { ...state.backgroundConfigs.apps },
      timers: { ...state.backgroundConfigs.timers },
    },
    schedules: [...state.schedules],
  };
}

export function parseConfigBackupPackage(
  rawJson: string
): ConfigBackupPackage | null {
  try {
    const parsed = JSON.parse(rawJson) as Partial<ConfigBackupPackage>;
    const validFormat = parsed?.format === 'TimeFenceConfig';
    if (
      !parsed ||
      typeof parsed !== 'object' ||
      !validFormat ||
      !parsed.settings ||
      typeof parsed.settings !== 'object' ||
      !parsed.timers ||
      !Array.isArray(parsed.schedules)
    ) {
      return null;
    }
    return {
      format: 'TimeFenceConfig',
      schema_version: Number(parsed.schema_version || 1),
      exported_at_utc: String(parsed.exported_at_utc || new Date().toISOString()),
      app_version: String(parsed.app_version || '1.0.0'),
      settings: parsed.settings,
      timers: parsed.timers,
      keywordConfigs: parsed.keywordConfigs || { apps: {}, timers: {} },
      backgroundConfigs: parsed.backgroundConfigs || { apps: {}, timers: {} },
      schedules: parsed.schedules,
    };
  } catch {
    return null;
  }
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

const BROWSER_EXE_SET = new Set([
  'chrome.exe',
  'msedge.exe',
  'firefox.exe',
  'brave.exe',
  'opera.exe',
  'opera_gx.exe',
  'vivaldi.exe',
  'arc.exe',
  'waterfox.exe',
  'iexplore.exe',
]);

export function isBrowserProcess(appName: string): boolean {
  return BROWSER_EXE_SET.has(appName.trim().toLowerCase());
}

export function classifyAppCategory(appName: string): AppCategory {
  const lower = appName.trim().toLowerCase();
  if (isBrowserProcess(lower)) return 'browser';
  if (
    lower.includes('steam') ||
    lower.includes('epic') ||
    lower.includes('riot') ||
    lower.includes('valorant') ||
    lower.includes('minecraft') ||
    lower.includes('roblox') ||
    lower.includes('battle.net') ||
    lower.includes('game')
  ) {
    return 'games';
  }
  if (
    lower.includes('discord') ||
    lower.includes('telegram') ||
    lower.includes('slack') ||
    lower.includes('teams') ||
    lower.includes('whatsapp') ||
    lower.includes('zoom')
  ) {
    return 'social';
  }
  if (
    lower.includes('code') ||
    lower.includes('cursor') ||
    lower.includes('obsidian') ||
    lower.includes('notion') ||
    lower.includes('anki') ||
    lower.includes('winword') ||
    lower.includes('excel') ||
    lower.includes('devenv') ||
    lower.includes('rider') ||
    lower.includes('figma')
  ) {
    return 'work';
  }
  if (
    lower.includes('spotify') ||
    lower.includes('vlc') ||
    lower.includes('youtube music') ||
    lower.includes('netflix') ||
    lower.includes('obs')
  ) {
    return 'media';
  }
  return 'other';
}

const KNOWN_WEBSITE_PATTERNS: [RegExp, string][] = [
  [/\byoutube\b|youtube\.com|youtu\.be/i, 'youtube.com'],
  [/\btelegram\b|web\.telegram\.org|\bt\.me\b|telegram\.org/i, 'telegram.org'],
  [/\breddit\b|reddit\.com/i, 'reddit.com'],
  [/\bgithub\b|github\.com/i, 'github.com'],
  [/\bdiscord\b|discord\.com|discordapp\.com/i, 'discord.com'],
  [/\btwitch\b|twitch\.tv/i, 'twitch.tv'],
  [/\bnetflix\b|netflix\.com/i, 'netflix.com'],
  [/\bx\.com\b|\btwitter\b|twitter\.com/i, 'x.com'],
  [/\binstagram\b|instagram\.com/i, 'instagram.com'],
  [/\btiktok\b|tiktok\.com/i, 'tiktok.com'],
  [/\bwhatsapp\b|web\.whatsapp\.com|whatsapp\.com/i, 'whatsapp.com'],
  [/\bspotify\b|open\.spotify\.com|spotify\.com/i, 'spotify.com'],
  [/\bfacebook\b|facebook\.com|fb\.com/i, 'facebook.com'],
  [/\bvk\.com\b|\bvkontakte\b/i, 'vk.com'],
  [/\bstack overflow\b|stackoverflow\.com/i, 'stackoverflow.com'],
  [/\bwikipedia\b|wikipedia\.org/i, 'wikipedia.org'],
  [/\bhacker news\b|news\.ycombinator\.com/i, 'news.ycombinator.com'],
  [/\bgoogle docs\b|docs\.google\.com/i, 'docs.google.com'],
  [/\bfigma\b|figma\.com/i, 'figma.com'],
  [/\bnotion\b|notion\.so|notion\.site/i, 'notion.so'],
  [/\broblox\b|roblox\.com/i, 'roblox.com'],
  [/\bpinterest\b|pinterest\.com/i, 'pinterest.com'],
  [/\blinkedin\b|linkedin\.com/i, 'linkedin.com'],
  [/\bgmail\b|mail\.google\.com/i, 'mail.google.com'],
  [/\bchatgpt\b|chatgpt\.com/i, 'chatgpt.com'],
];

const BROWSER_SUFFIX_REGEX =
  /\s*[-–—|]\s*(Google Chrome|Microsoft Edge|Mozilla Firefox|Brave|Opera(?: GX)?|Vivaldi|Arc|Waterfox).*$/i;

const CANONICAL_DOMAIN_ALIASES: Record<string, string> = {
  'web.telegram.org': 'telegram.org',
  't.me': 'telegram.org',
  'telegram.me': 'telegram.org',
  'youtu.be': 'youtube.com',
  'm.youtube.com': 'youtube.com',
  'music.youtube.com': 'youtube.com',
  'old.reddit.com': 'reddit.com',
  'new.reddit.com': 'reddit.com',
  'np.reddit.com': 'reddit.com',
  'm.reddit.com': 'reddit.com',
  'twitter.com': 'x.com',
  'mobile.twitter.com': 'x.com',
  'm.twitter.com': 'x.com',
  'web.whatsapp.com': 'whatsapp.com',
  'open.spotify.com': 'spotify.com',
  'ptb.discord.com': 'discord.com',
  'canary.discord.com': 'discord.com',
  'discordapp.com': 'discord.com',
  'fb.com': 'facebook.com',
  'm.facebook.com': 'facebook.com',
  'm.vk.com': 'vk.com',
  'notion.site': 'notion.so',
};

export function normalizeDomainFromUrl(rawUrl?: string | null): string | null {
  const trimmed = (rawUrl || '').trim();
  if (!trimmed || trimmed.includes(' ')) return null;

  const lower = trimmed.toLowerCase();
  if (
    lower.startsWith('about:') ||
    lower.startsWith('chrome:') ||
    lower.startsWith('edge:') ||
    lower.startsWith('brave:') ||
    lower.startsWith('opera:') ||
    lower.startsWith('vivaldi:') ||
    lower.startsWith('arc:') ||
    lower.startsWith('moz-extension:') ||
    lower.startsWith('chrome-extension:') ||
    lower.startsWith('file:') ||
    lower.startsWith('javascript:') ||
    lower.startsWith('data:')
  ) {
    return null;
  }

  const candidate = trimmed.includes('://') ? trimmed : `https://${trimmed}`;
  try {
    const parsed = new URL(candidate);
    let host = parsed.hostname.toLowerCase().replace(/\.$/, '');
    if (!host || (!host.includes('.') && host !== 'localhost')) {
      return null;
    }
    if (host.startsWith('www.')) {
      host = host.slice(4);
    }
    if (CANONICAL_DOMAIN_ALIASES[host]) {
      return CANONICAL_DOMAIN_ALIASES[host];
    }
    if (host.startsWith('m.') && host.split('.').length >= 3) {
      return host.slice(2);
    }
    return host;
  } catch {
    return null;
  }
}

export function extractWebsiteFromTitle(
  appName: string,
  windowTitle?: string | null,
  activeUrl?: string | null
): string | null {
  if (!isBrowserProcess(appName)) return null;

  const urlDomain = normalizeDomainFromUrl(activeUrl);
  if (urlDomain) return urlDomain;

  const raw = (windowTitle || '').trim();
  if (!raw) return null;

  for (const [pattern, domain] of KNOWN_WEBSITE_PATTERNS) {
    if (pattern.test(raw)) return domain;
  }

  const domainMatch = raw.match(/\b([a-z0-9-]+\.(?:com|org|net|io|dev|tv|ai|gg|ru|de|fr|jp|co\.uk|me|so))\b/i);
  if (domainMatch) {
    return domainMatch[1].toLowerCase();
  }

  const cleaned = raw.replace(BROWSER_SUFFIX_REGEX, '').trim();
  if (!cleaned) return null;
  const segments = cleaned
    .split(/\s+[-–—|]\s+/)
    .map((s) => s.trim())
    .filter(Boolean);
  if (segments.length === 0) return null;
  const tail = segments[segments.length - 1];
  return tail.length > 36 ? `${tail.slice(0, 35)}…` : tail;
}

export interface TimelineBucket {
  key: string;
  dateIso: string;
  label: string;
  subLabel: string;
  totalSeconds: number;
  byCategory: Record<AppCategory, number>;
  isSelectedDay: boolean;
}

export interface AggregatedAppStat {
  app: string;
  category: AppCategory;
  isBrowser: boolean;
  seconds: number;
  percentage: number;
  lastTitle?: string;
}

export interface AggregatedWebsiteStat {
  site: string;
  browser: string;
  seconds: number;
  percentage: number;
  lastTitle?: string;
}

export interface AggregatedStatisticsResult {
  range: StatsRangeMode;
  anchorDateIso: string;
  periodStartIso: string;
  periodEndIso: string;
  totalSeconds: number;
  activeDaysCount: number;
  averagePerActiveDay: number;
  comparisonDeltaPercent: number | null;
  peakHourIndex: number;
  timeline: TimelineBucket[];
  categories: { category: AppCategory; seconds: number; percentage: number }[];
  apps: AggregatedAppStat[];
  websites: AggregatedWebsiteStat[];
}

export function getPeriodDateBounds(
  range: StatsRangeMode,
  anchorDateIso: string
): { start: Date; end: Date; dates: Date[] } {
  const anchor = new Date(`${anchorDateIso}T00:00:00`);
  if (Number.isNaN(anchor.getTime())) {
    return getPeriodDateBounds(range, getTodayIsoDate());
  }

  if (range === 'day') {
    return { start: anchor, end: anchor, dates: [anchor] };
  }

  if (range === 'week') {
    const start = getMondayOfWeek(anchor);
    const dates: Date[] = [];
    for (let i = 0; i < 7; i++) {
      const d = new Date(start);
      d.setDate(start.getDate() + i);
      dates.push(d);
    }
    return { start, end: dates[6], dates };
  }

  const start = new Date(anchor.getFullYear(), anchor.getMonth(), 1);
  const end = new Date(anchor.getFullYear(), anchor.getMonth() + 1, 0);
  const dates: Date[] = [];
  for (let day = 1; day <= end.getDate(); day++) {
    dates.push(new Date(anchor.getFullYear(), anchor.getMonth(), day));
  }
  return { start, end, dates };
}

export function shiftAnchorDateIso(
  anchorDateIso: string,
  range: StatsRangeMode,
  direction: -1 | 1
): string {
  const anchor = new Date(`${anchorDateIso}T00:00:00`);
  if (range === 'day') {
    anchor.setDate(anchor.getDate() + direction);
  } else if (range === 'week') {
    anchor.setDate(anchor.getDate() + direction * 7);
  } else {
    anchor.setMonth(anchor.getMonth() + direction);
  }
  return formatIsoDate(anchor);
}

export function aggregateUsageStatistics(
  dailyHistory: Record<string, DailyUsageSnapshot> | undefined,
  range: StatsRangeMode,
  anchorDateIso: string,
  dayNames: string[] = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun']
): AggregatedStatisticsResult {
  const history = dailyHistory || {};
  const { start, end, dates } = getPeriodDateBounds(range, anchorDateIso);
  const periodStartIso = formatIsoDate(start);
  const periodEndIso = formatIsoDate(end);

  const emptyCatMap = (): Record<AppCategory, number> => ({
    work: 0,
    browser: 0,
    games: 0,
    social: 0,
    media: 0,
    other: 0,
  });

  const catTotals = emptyCatMap();
  const appTotals = new Map<string, AggregatedAppStat>();
  const siteTotals = new Map<string, AggregatedWebsiteStat>();
  const hourlyAggregate = Array<number>(24).fill(0);

  let totalSeconds = 0;
  let activeDaysCount = 0;

  for (const d of dates) {
    const iso = formatIsoDate(d);
    const snap = history[iso];
    if (!snap || snap.total_seconds <= 0) continue;

    activeDaysCount += 1;
    totalSeconds += snap.total_seconds;

    if (Array.isArray(snap.hourly_seconds)) {
      for (let h = 0; h < 24; h++) {
        hourlyAggregate[h] += snap.hourly_seconds[h] || 0;
      }
    }

    for (const appEntry of Object.values(snap.apps || {})) {
      if (!appEntry || appEntry.seconds <= 0) continue;
      const cat = appEntry.category || classifyAppCategory(appEntry.app);
      catTotals[cat] = (catTotals[cat] || 0) + appEntry.seconds;

      const existing = appTotals.get(appEntry.app);
      if (existing) {
        existing.seconds += appEntry.seconds;
        if (appEntry.last_title) existing.lastTitle = appEntry.last_title;
      } else {
        appTotals.set(appEntry.app, {
          app: appEntry.app,
          category: cat,
          isBrowser: isBrowserProcess(appEntry.app),
          seconds: appEntry.seconds,
          percentage: 0,
          lastTitle: appEntry.last_title,
        });
      }
    }

    for (const siteEntry of Object.values(snap.websites || {})) {
      if (!siteEntry || siteEntry.seconds <= 0) continue;
      const key = siteEntry.site.toLowerCase();
      const existing = siteTotals.get(key);
      if (existing) {
        existing.seconds += siteEntry.seconds;
        if (siteEntry.browser) existing.browser = siteEntry.browser;
        if (siteEntry.last_title) existing.lastTitle = siteEntry.last_title;
      } else {
        siteTotals.set(key, {
          site: siteEntry.site,
          browser: siteEntry.browser,
          seconds: siteEntry.seconds,
          percentage: 0,
          lastTitle: siteEntry.last_title,
        });
      }
    }
  }

  const timeline: TimelineBucket[] = [];
  if (range === 'day') {
    const daySnap = history[anchorDateIso];
    const hourDist =
      daySnap && Array.isArray(daySnap.hourly_seconds) && daySnap.hourly_seconds.length === 24
        ? daySnap.hourly_seconds
        : Array<number>(24).fill(0);

    for (let h = 0; h < 24; h++) {
      const sec = hourDist[h] || 0;
      const byCategory = emptyCatMap();
      if (totalSeconds > 0 && sec > 0) {
        for (const cat of Object.keys(catTotals) as AppCategory[]) {
          byCategory[cat] = Math.round((sec * catTotals[cat]) / totalSeconds);
        }
      }
      timeline.push({
        key: `h-${h}`,
        dateIso: anchorDateIso,
        label: String(h).padStart(2, '0'),
        subLabel: `${String(h).padStart(2, '0')}:00`,
        totalSeconds: sec,
        byCategory,
        isSelectedDay: false,
      });
    }
  } else {
    for (const d of dates) {
      const iso = formatIsoDate(d);
      const snap = history[iso];
      const byCategory = emptyCatMap();
      if (snap) {
        for (const appEntry of Object.values(snap.apps || {})) {
          const cat = appEntry.category || classifyAppCategory(appEntry.app);
          byCategory[cat] = (byCategory[cat] || 0) + appEntry.seconds;
        }
      }
      const pyIdx = toPythonWeekday(d);
      timeline.push({
        key: iso,
        dateIso: iso,
        label: range === 'week' ? dayNames[pyIdx] || iso.slice(8) : String(d.getDate()),
        subLabel: range === 'week' ? iso.slice(5) : iso,
        totalSeconds: snap?.total_seconds || 0,
        byCategory,
        isSelectedDay: iso === anchorDateIso,
      });
    }
  }

  // Previous period comparison
  const prevAnchor = shiftAnchorDateIso(anchorDateIso, range, -1);
  const prevBounds = getPeriodDateBounds(range, prevAnchor);
  let prevTotalSeconds = 0;
  for (const pd of prevBounds.dates) {
    prevTotalSeconds += history[formatIsoDate(pd)]?.total_seconds || 0;
  }
  const comparisonDeltaPercent =
    prevTotalSeconds > 0
      ? Math.round(((totalSeconds - prevTotalSeconds) / prevTotalSeconds) * 100)
      : null;

  let peakHourIndex = 0;
  let peakVal = -1;
  for (let h = 0; h < 24; h++) {
    if (hourlyAggregate[h] > peakVal) {
      peakVal = hourlyAggregate[h];
      peakHourIndex = h;
    }
  }

  const apps = Array.from(appTotals.values())
    .sort((a, b) => b.seconds - a.seconds)
    .map((item) => ({
      ...item,
      percentage: totalSeconds > 0 ? Math.round((item.seconds / totalSeconds) * 1000) / 10 : 0,
    }));

  const totalWebsiteSeconds = Array.from(siteTotals.values()).reduce(
    (sum, s) => sum + s.seconds,
    0
  );
  const websites = Array.from(siteTotals.values())
    .sort((a, b) => b.seconds - a.seconds)
    .map((item) => ({
      ...item,
      percentage:
        totalWebsiteSeconds > 0
          ? Math.round((item.seconds / totalWebsiteSeconds) * 1000) / 10
          : 0,
    }));

  const categories = (Object.keys(catTotals) as AppCategory[])
    .map((category) => ({
      category,
      seconds: catTotals[category],
      percentage:
        totalSeconds > 0 ? Math.round((catTotals[category] / totalSeconds) * 1000) / 10 : 0,
    }))
    .filter((c) => c.seconds > 0)
    .sort((a, b) => b.seconds - a.seconds);

  return {
    range,
    anchorDateIso,
    periodStartIso,
    periodEndIso,
    totalSeconds,
    activeDaysCount,
    averagePerActiveDay:
      activeDaysCount > 0 ? Math.round(totalSeconds / activeDaysCount) : 0,
    comparisonDeltaPercent,
    peakHourIndex,
    timeline,
    categories,
    apps,
    websites,
  };
}
