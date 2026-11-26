export type AppView = 'dashboard' | 'scheduler' | 'activities' | 'settings' | 'about';

export type LanguageCode = 'en' | 'ru' | 'es' | 'fr' | 'ge' | 'pt' | 'jp' | 'ch';

export type ActivityStatusKind =
  | 'warning'
  | 'monitoring'
  | 'settings'
  | 'system'
  | 'active'
  | 'blocked';

export interface TimerData {
  id: string;
  app: string;
  limit: number; // seconds
  usage_offset: number;
  name: string;
}

export interface TimerUsageEntry {
  total_seconds: number;
  last_update: number;
}

export interface AppUsageEntry {
  total_seconds: number;
  last_used: number;
}

export interface KeywordConfig {
  keywords: string[];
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
  date: string; // YYYY-MM-DD
  start_time: string; // HH:MM
  end_time: string; // HH:MM
  is_recurring: boolean;
  recurring_group_id?: string;
  color?: string;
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

export interface ConfigurationBackupBundle {
  format: 'ActivityBlockerConfig';
  schema_version: number;
  exported_at: string;
  settings: AppSettings;
  timers: Record<string, TimerData>;
  keywordConfigs: {
    apps: Record<string, KeywordConfig>;
    timers: Record<string, KeywordConfig>;
  };
  backgroundConfigs: {
    apps: Record<string, BackgroundConfig>;
    timers: Record<string, BackgroundConfig>;
  };
  schedules: ScheduleEvent[];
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
  timerUsage: Record<string, TimerUsageEntry>;
  appUsage: Record<string, AppUsageEntry>;
  blockedForToday: Record<string, string>; // timerId or appName -> YYYY-MM-DD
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
