export type AppView =
  | 'dashboard'
  | 'statistics'
  | 'scheduler'
  | 'activities'
  | 'settings'
  | 'faq'
  | 'about';

export type LanguageCode = 'en' | 'ru' | 'es' | 'fr' | 'ge' | 'pt' | 'jp' | 'ch';

export type AppCategory = 'work' | 'browser' | 'games' | 'social' | 'media' | 'other';

export type StatsRangeMode = 'day' | 'week' | 'month';

export type ActivityStatusKind =
  | 'warning'
  | 'monitoring'
  | 'settings'
  | 'system'
  | 'active'
  | 'blocked';

export type TimerScheduleType = 'every_day' | 'days_of_week' | 'specific_date';

export type TimerTargetType = 'app' | 'group';

export type ScheduleRuleMode = 'full_block' | 'time_limit';

export type BackupImportMode = 'merge' | 'replace';

export interface AppGroup {
  id: string;
  name: string;
  app_names: string[];
  member_rules?: Record<string, KeywordConfig>;
  color?: string;
  created_at_utc?: string;
}

export interface TimerData {
  id: string;
  app: string;
  target_type?: TimerTargetType;
  group_id?: string | null;
  limit: number; // seconds
  usage_offset: number;
  name: string;
  schedule_type?: TimerScheduleType;
  active_days?: number[]; // 0=Mon..6=Sun
  specific_date?: string | null; // YYYY-MM-DD
  reverse_mode?: boolean;
}

export interface TimerUsageEntry {
  total_seconds: number;
  last_update: number;
}

export interface AppUsageEntry {
  total_seconds: number;
  last_used: number;
}

export interface DailyAppStat {
  app: string;
  category: AppCategory;
  seconds: number;
  last_title?: string;
}

export interface DailyWebsiteStat {
  site: string;
  browser: string;
  seconds: number;
  last_title?: string;
}

export interface DailyUsageSnapshot {
  date: string; // YYYY-MM-DD
  total_seconds: number;
  hourly_seconds: number[]; // length 24
  apps: Record<string, DailyAppStat>;
  websites: Record<string, DailyWebsiteStat>;
}

export interface KeywordConfig {
  keywords: string[];
  exclude_keywords?: string[];
  case_sensitive: boolean;
  block_mode: 'full_app' | 'keyword_only';
  enabled: boolean;
  reverse_keywords?: boolean;
}

export interface BackgroundConfig {
  enabled: boolean;
}

export interface ScheduleEvent {
  id: string;
  app_names: string[];
  group_ids?: string[];
  app_keyword_rules?: Record<string, KeywordConfig>;
  date: string; // YYYY-MM-DD
  start_time: string; // HH:MM
  end_time: string; // HH:MM
  is_recurring: boolean;
  recurring_group_id?: string;
  color?: string;
  rule_mode?: ScheduleRuleMode;
  time_limit_seconds?: number;
  reverse_mode?: boolean;
}

export interface AppSettings {
  afk_enabled: boolean;
  afk_timeout: number;
  daily_reset_enabled: boolean;
  daily_reset_hour: number;
  daily_reset_minute: number;
  password_enabled: boolean;
  hashed_password: string | null;
  notifications_enabled: boolean;
  warning_widget_enabled: boolean;
  notification_times: number[];
  sound_enabled: boolean;
  dark_mode_enabled: boolean;
  delay_enabled: boolean;
  delay_duration: number;
  language: LanguageCode;
  include_previous_usage: boolean;
  autostart_enabled: boolean;
  background_run_enabled: boolean;
  watchdog_enabled: boolean;
}

export interface ActivityLogEntry {
  id: string;
  timestamp: string;
  message: string;
  status?: ActivityStatusKind;
}

export interface SimulatedProcess {
  app: string;
  windowTitle: string;
  isForeground: boolean;
}

export interface AppStatePayload {
  timers: Record<string, TimerData>;
  groups?: Record<string, AppGroup>;
  timerUsage: Record<string, TimerUsageEntry>;
  appUsage: Record<string, AppUsageEntry>;
  dailyHistory?: Record<string, DailyUsageSnapshot>;
  blockedForToday: Record<string, string>; // timerId or appName -> YYYY-MM-DD
  scheduleLimitUsage?: Record<string, { date: string; seconds_used: number }>;
  reverse_blocking_paused?: boolean;
  keywordConfigs: {
    apps: Record<string, KeywordConfig>;
    timers: Record<string, KeywordConfig>;
  };
  backgroundConfigs: {
    apps: Record<string, BackgroundConfig>;
    timers: Record<string, BackgroundConfig>;
  };
  schedules: ScheduleEvent[];
  settings: AppSettings;
  activityLog: ActivityLogEntry[];
}

export interface BackupSectionSelection {
  includeSettings: boolean;
  includeTimers: boolean;
  includeGroups: boolean;
  includeRules: boolean;
  includeSchedules: boolean;
  includeHistory: boolean;
}

export interface BackupInspectionSummary {
  packageData: ConfigBackupPackage;
  schemaVersion: number;
  exportedAtUtc: string;
  hasSettings: boolean;
  timerCount: number;
  groupCount: number;
  ruleCount: number;
  scheduleCount: number;
  historyDaysCount: number;
  historyEarliestDate: string | null;
  historyLatestDate: string | null;
  timersOrSchedulesReferenceGroups: boolean;
}

export interface ConfigBackupPackage {
  format: 'TimeFenceConfig' | 'TimeFenceBackup';
  schema_version: number;
  exported_at_utc: string;
  app_version: string;
  settings?: Partial<AppSettings>;
  timers?: Record<string, TimerData>;
  groups?: Record<string, AppGroup>;
  keywordConfigs?: {
    apps: Record<string, KeywordConfig>;
    timers: Record<string, KeywordConfig>;
  };
  backgroundConfigs?: {
    apps: Record<string, BackgroundConfig>;
    timers: Record<string, BackgroundConfig>;
  };
  schedules?: ScheduleEvent[];
  dailyHistory?: Record<string, DailyUsageSnapshot>;
}

export interface ActiveLimitEditorDraft {
  mode: 'create' | 'edit';
  editingTimerId?: string | null;
  source?: 'dashboard' | 'statistics';
  lockTarget?: boolean;
  initialTargetType?: TimerTargetType;
  initialApp?: string;
  initialGroupId?: string | null;
  initialHours?: string;
  initialMinutes?: string;
  initialSeconds?: string;
  initialReverseMode?: boolean;
  initialKeywordConfig?: KeywordConfig;
  initialBackgroundConfig?: BackgroundConfig;
  initialScheduleType?: TimerScheduleType;
  initialActiveDays?: number[];
  initialSpecificDate?: string;
}

export interface DialogRequest {
  type: 'info' | 'warning' | 'error' | 'confirm';
  title: string;
  message: string;
  confirmLabel?: string;
  secondaryLabel?: string;
  cancelLabel?: string;
  onConfirm?: () => void;
  onSecondary?: () => void;
  onCancel?: () => void;
}
