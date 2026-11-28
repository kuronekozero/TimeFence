import React, { useCallback, useEffect, useRef, useState } from 'react';
import { ensureLanguageLoaded } from '../hooks/useTranslations';
import type { AppSettings, LanguageCode } from '../types';
import { cleanTranslationText, hashPasswordSha256 } from '../utils/formatters';

interface SettingsViewProps {
  settings: AppSettings;
  onSaveSettings: (newSettings: Partial<AppSettings>) => Promise<void> | void;
  onToggleDarkMode: (enabled: boolean) => void;
  onExportConfig: () => void;
  onImportConfig: (rawJson: string, preAuthenticated?: boolean) => void;
  onOpenLogsFolder: () => void;
  onDirtyChange: (isDirty: boolean) => void;
  saveActionRef?: React.MutableRefObject<(() => Promise<boolean>) | null>;
  onShowAlert: (
    title: string,
    message: string,
    type?: 'info' | 'warning' | 'error'
  ) => void;
  onRequestPassword: (
    title: string,
    prompt: string,
    onSuccess: () => void
  ) => void;
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

const LANGUAGE_OPTIONS: { code: LanguageCode; label: string }[] = [
  { code: 'en', label: 'English' },
  { code: 'es', label: 'Español' },
  { code: 'fr', label: 'Français' },
  { code: 'ge', label: 'Deutsch' },
  { code: 'pt', label: 'Português' },
  { code: 'ru', label: 'Русский' },
  { code: 'jp', label: '日本語' },
  { code: 'ch', label: '中文' },
];

const FluentSwitch: React.FC<{
  checked: boolean;
  onChange: (next: boolean) => void;
  ariaLabel: string;
}> = ({ checked, onChange, ariaLabel }) => (
  <button
    type="button"
    role="switch"
    aria-checked={checked}
    aria-label={ariaLabel}
    onClick={() => onChange(!checked)}
    className={`relative w-[38px] h-[20px] rounded-full transition-colors shrink-0 cursor-pointer ${
      checked ? 'bg-[#2563EB]' : 'bg-[#D0D5DD] dark:bg-[#475569]'
    }`}
  >
    <span
      className={`absolute top-[2.5px] w-[15px] h-[15px] rounded-full bg-white shadow-xs transition-transform ${
        checked ? 'left-[20px]' : 'left-[3px]'
      }`}
    />
  </button>
);

export const SettingsView: React.FC<SettingsViewProps> = ({
  settings,
  onSaveSettings,
  onToggleDarkMode,
  onExportConfig,
  onImportConfig,
  onOpenLogsFolder,
  onDirtyChange,
  saveActionRef,
  onShowAlert,
  onRequestPassword,
  tClean,
}) => {
  const [notificationsEnabled, setNotificationsEnabled] = useState(
    settings.notifications_enabled
  );
  const [warningWidgetEnabled, setWarningWidgetEnabled] = useState(
    settings.warning_widget_enabled
  );
  const [soundEnabled, setSoundEnabled] = useState(settings.sound_enabled);
  const [darkModeEnabled, setDarkModeEnabled] = useState(
    settings.dark_mode_enabled
  );
  const [notificationTimes, setNotificationTimes] = useState<string[]>(
    settings.notification_times.map(String)
  );

  const [afkEnabled, setAfkEnabled] = useState(settings.afk_enabled);
  const [afkTimeout, setAfkTimeout] = useState(String(settings.afk_timeout));

  const [dailyResetEnabled, setDailyResetEnabled] = useState(
    settings.daily_reset_enabled
  );
  const [dailyResetHour, setDailyResetHour] = useState(
    String(settings.daily_reset_hour).padStart(2, '0')
  );
  const [dailyResetMinute, setDailyResetMinute] = useState(
    String(settings.daily_reset_minute).padStart(2, '0')
  );

  const [passwordEnabled, setPasswordEnabled] = useState(
    settings.password_enabled
  );
  const [showPasswordDrawer, setShowPasswordDrawer] = useState(false);
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [showNewPw, setShowNewPw] = useState(false);

  const [language, setLanguage] = useState<LanguageCode>(settings.language);
  const [autostartEnabled, setAutostartEnabled] = useState(
    settings.autostart_enabled
  );
  const [backgroundRunEnabled, setBackgroundRunEnabled] = useState(
    settings.background_run_enabled
  );
  const [watchdogEnabled, setWatchdogEnabled] = useState(
    settings.watchdog_enabled
  );
  const [delayEnabled, setDelayEnabled] = useState(settings.delay_enabled);
  const [delayDuration, setDelayDuration] = useState(
    String(settings.delay_duration)
  );

  const [addingTime, setAddingTime] = useState(false);
  const [newTimeInput, setNewTimeInput] = useState('1');
  const importInputRef = useRef<HTMLInputElement | null>(null);
  const prevSettingsRef = useRef<AppSettings | null>(null);

  useEffect(() => {
    const prev = prevSettingsRef.current;
    prevSettingsRef.current = settings;

    const onlyDarkModeChanged =
      prev !== null &&
      prev.dark_mode_enabled !== settings.dark_mode_enabled &&
      prev.language === settings.language &&
      prev.notifications_enabled === settings.notifications_enabled &&
      prev.warning_widget_enabled === settings.warning_widget_enabled &&
      prev.sound_enabled === settings.sound_enabled &&
      prev.afk_enabled === settings.afk_enabled &&
      prev.afk_timeout === settings.afk_timeout &&
      prev.daily_reset_enabled === settings.daily_reset_enabled &&
      prev.daily_reset_hour === settings.daily_reset_hour &&
      prev.daily_reset_minute === settings.daily_reset_minute &&
      prev.password_enabled === settings.password_enabled &&
      prev.hashed_password === settings.hashed_password &&
      prev.autostart_enabled === settings.autostart_enabled &&
      prev.background_run_enabled === settings.background_run_enabled &&
      prev.watchdog_enabled === settings.watchdog_enabled &&
      prev.delay_enabled === settings.delay_enabled &&
      prev.delay_duration === settings.delay_duration &&
      JSON.stringify(prev.notification_times) === JSON.stringify(settings.notification_times);

    if (onlyDarkModeChanged) {
      setDarkModeEnabled(settings.dark_mode_enabled);
      return;
    }

    setNotificationsEnabled(settings.notifications_enabled);
    setWarningWidgetEnabled(settings.warning_widget_enabled);
    setSoundEnabled(settings.sound_enabled);
    setDarkModeEnabled(settings.dark_mode_enabled);
    setNotificationTimes(
      (settings.notification_times.length > 0
        ? settings.notification_times
        : [5]
      ).map(String)
    );
    setAfkEnabled(settings.afk_enabled);
    setAfkTimeout(String(settings.afk_timeout));
    setDailyResetEnabled(settings.daily_reset_enabled);
    setDailyResetHour(String(settings.daily_reset_hour).padStart(2, '0'));
    setDailyResetMinute(String(settings.daily_reset_minute).padStart(2, '0'));
    setPasswordEnabled(settings.password_enabled);
    setNewPassword('');
    setConfirmPassword('');
    setLanguage(settings.language);
    setAutostartEnabled(settings.autostart_enabled);
    setBackgroundRunEnabled(settings.background_run_enabled);
    setWatchdogEnabled(settings.watchdog_enabled);
    setDelayEnabled(settings.delay_enabled);
    setDelayDuration(String(settings.delay_duration));
    onDirtyChange(false);
  }, [settings, onDirtyChange]);

  const markDirty = () => onDirtyChange(true);

  const performSave = useCallback(
    async (overrideHash?: string | null, silent = false): Promise<boolean> => {
      if (notificationTimes.length === 0) {
        onShowAlert(
          tClean('error_invalid_input_title'),
          tClean('error_notification_time_required'),
          'error'
        );
        return false;
      }

      const parsedTimes: number[] = [];
      for (const raw of notificationTimes) {
        if (!/^\d+$/.test(raw.trim())) {
          onShowAlert(
            tClean('error_invalid_input_title'),
            tClean('error_notification_times_numbers'),
            'error'
          );
          return false;
        }
        const n = parseInt(raw.trim(), 10);
        if (n < 1) {
          onShowAlert(
            tClean('error_invalid_input_title'),
            tClean('error_notification_times_positive'),
            'error'
          );
          return false;
        }
        parsedTimes.push(n);
      }

      if (
        !/^\d+$/.test(afkTimeout.trim()) ||
        !/^\d+$/.test(dailyResetHour.trim()) ||
        !/^\d+$/.test(dailyResetMinute.trim()) ||
        !/^\d+$/.test(delayDuration.trim())
      ) {
        onShowAlert(
          tClean('error_invalid_input_title'),
          tClean('error_numbers_only'),
          'error'
        );
        return false;
      }

      const resetH = parseInt(dailyResetHour.trim(), 10);
      const resetM = parseInt(dailyResetMinute.trim(), 10);
      if (resetH < 0 || resetH > 23 || resetM < 0 || resetM > 59) {
        onShowAlert(
          tClean('error_invalid_time_title'),
          tClean('error_invalid_time_format'),
          'error'
        );
        return false;
      }

      let finalHash =
        overrideHash !== undefined ? overrideHash : settings.hashed_password;

      if (passwordEnabled) {
        const wantsNewPassword =
          !settings.password_enabled ||
          newPassword.length > 0 ||
          confirmPassword.length > 0;
        if (wantsNewPassword) {
          if (!newPassword || !confirmPassword) {
            onShowAlert(
              tClean('error_password_title'),
              tClean('error_password_empty'),
              'error'
            );
            setShowPasswordDrawer(true);
            return false;
          }
          if (newPassword !== confirmPassword) {
            onShowAlert(
              tClean('error_password_title'),
              tClean('error_password_mismatch'),
              'error'
            );
            setShowPasswordDrawer(true);
            return false;
          }
          finalHash = await hashPasswordSha256(newPassword);
        }
      } else {
        finalHash = null;
      }

      const targetDict = await ensureLanguageLoaded(language);

      await onSaveSettings({
        notifications_enabled: notificationsEnabled,
        warning_widget_enabled: warningWidgetEnabled,
        sound_enabled: soundEnabled,
        dark_mode_enabled: darkModeEnabled,
        notification_times: parsedTimes,
        afk_enabled: afkEnabled,
        afk_timeout: Math.max(5, parseInt(afkTimeout.trim(), 10)),
        daily_reset_enabled: dailyResetEnabled,
        daily_reset_hour: resetH,
        daily_reset_minute: resetM,
        password_enabled: passwordEnabled,
        hashed_password: finalHash,
        language,
        autostart_enabled: autostartEnabled,
        background_run_enabled: backgroundRunEnabled,
        watchdog_enabled: watchdogEnabled,
        delay_enabled: delayEnabled,
        delay_duration: Math.max(1, parseInt(delayDuration.trim(), 10)),
      });

      onDirtyChange(false);
      if (!silent) {
        onShowAlert(
          cleanTranslationText(targetDict['nav_settings'] || tClean('nav_settings')),
          cleanTranslationText(
            targetDict['settings_saved_success'] || tClean('settings_saved_success')
          ),
          'info'
        );
      }
      return true;
    },
    [
      afkEnabled,
      afkTimeout,
      autostartEnabled,
      backgroundRunEnabled,
      confirmPassword,
      dailyResetEnabled,
      dailyResetHour,
      dailyResetMinute,
      darkModeEnabled,
      delayDuration,
      delayEnabled,
      language,
      newPassword,
      notificationTimes,
      notificationsEnabled,
      onDirtyChange,
      onSaveSettings,
      onShowAlert,
      passwordEnabled,
      settings.hashed_password,
      settings.password_enabled,
      soundEnabled,
      tClean,
      warningWidgetEnabled,
      watchdogEnabled,
    ]
  );

  const requiresProtectionAuth = useCallback(() => {
    if (!settings.password_enabled || !settings.hashed_password) {
      return false;
    }
    if (!passwordEnabled || newPassword.length > 0 || confirmPassword.length > 0) {
      return true;
    }
    return (
      (settings.watchdog_enabled && !watchdogEnabled) ||
      (settings.background_run_enabled && !backgroundRunEnabled) ||
      (settings.autostart_enabled && !autostartEnabled) ||
      (settings.afk_enabled && !afkEnabled)
    );
  }, [
    afkEnabled,
    autostartEnabled,
    backgroundRunEnabled,
    confirmPassword.length,
    newPassword.length,
    passwordEnabled,
    settings.afk_enabled,
    settings.autostart_enabled,
    settings.background_run_enabled,
    settings.hashed_password,
    settings.password_enabled,
    settings.watchdog_enabled,
    watchdogEnabled,
  ]);

  useEffect(() => {
    if (saveActionRef) {
      saveActionRef.current = () => {
        if (requiresProtectionAuth()) {
          return new Promise<boolean>((resolve) => {
            onRequestPassword(
              tClean('unlock_title'),
              !passwordEnabled
                ? tClean('disable_password_prompt')
                : tClean('password_protection_setting_prompt'),
              () => {
                void performSave(!passwordEnabled ? null : undefined, true).then(resolve);
              }
            );
          });
        }
        return performSave(undefined, true);
      };
    }
    return () => {
      if (saveActionRef) {
        saveActionRef.current = null;
      }
    };
  }, [
    onRequestPassword,
    passwordEnabled,
    performSave,
    requiresProtectionAuth,
    saveActionRef,
    tClean,
  ]);

  const handleSaveClick = () => {
    if (requiresProtectionAuth()) {
      onRequestPassword(
        tClean('unlock_title'),
        !passwordEnabled
          ? tClean('disable_password_prompt')
          : tClean('password_protection_setting_prompt'),
        () => {
          void performSave(!passwordEnabled ? null : undefined);
        }
      );
      return;
    }
    void performSave();
  };

  const handleConfirmAddTime = () => {
    const parsed = parseInt(newTimeInput.trim(), 10);
    if (!Number.isNaN(parsed) && parsed >= 1) {
      if (!notificationTimes.includes(String(parsed))) {
        setNotificationTimes((prev) => [...prev, String(parsed)]);
        markDirty();
      }
    }
    setAddingTime(false);
    setNewTimeInput('1');
  };

  const importVerifiedRef = useRef(false);

  const handleImportFile = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    const preAuth = importVerifiedRef.current;
    importVerifiedRef.current = false;
    if (file) {
      const text = await file.text();
      onImportConfig(text, preAuth);
    }
    e.target.value = '';
  };

  const secUnit = tClean('settings_sec_unit');
  const minUnit = tClean('settings_min_unit');

  return (
    <div className="flex flex-col h-full min-h-0">
      {/* Page Header */}
      <div className="mb-5 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] dark:text-[#F1F5F9] leading-tight">
          {tClean('settings_title')}
        </h1>
        <p className="text-[14px] text-[#667085] dark:text-[#94A3B8] mt-1">
          {tClean('settings_subtitle')}
        </p>
      </div>

      {/* Scrollable 2-Column Card Grid */}
      <div className="flex-1 overflow-y-auto pr-1 space-y-4">
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-3.5">
          {/* 1. Dark Mode (Instant toggle) */}
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('settings_dark_mode_title')}
              </div>
              <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                {tClean('settings_dark_mode_desc')}
              </div>
            </div>
            <FluentSwitch
              checked={darkModeEnabled}
              onChange={(next) => {
                setDarkModeEnabled(next);
                onToggleDarkMode(next);
              }}
              ariaLabel={tClean('settings_dark_mode_title')}
            />
          </div>

          {/* 2. Language */}
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('settings_language_title')}
              </div>
              <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                {tClean('settings_language_desc')}
              </div>
            </div>
            <div className="relative">
              <select
                aria-label={tClean('settings_language_title')}
                value={language}
                onChange={(e) => {
                  const nextLang = e.target.value as LanguageCode;
                  setLanguage(nextLang);
                  void ensureLanguageLoaded(nextLang);
                  markDirty();
                }}
                className="h-8 pl-3 pr-7 rounded-[6px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[12px] font-medium text-[#344054] dark:text-[#F1F5F9] appearance-none cursor-pointer focus:outline-none focus:border-[#2563EB]"
              >
                {LANGUAGE_OPTIONS.map((opt) => (
                  <option key={opt.code} value={opt.code}>
                    {opt.label}
                  </option>
                ))}
              </select>
              <span className="pointer-events-none absolute right-2 top-1/2 -translate-y-1/2 text-[11px] text-[#667085] dark:text-[#94A3B8]">
                ⌄
              </span>
            </div>
          </div>

          {/* 3. Notifications master */}
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('settings_notifications_title')}
              </div>
              <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                {tClean('settings_notifications_desc')}
              </div>
            </div>
            <FluentSwitch
              checked={notificationsEnabled}
              onChange={(next) => {
                setNotificationsEnabled(next);
                markDirty();
              }}
              ariaLabel={tClean('settings_notifications_title')}
            />
          </div>

          {/* 4. Warning popup widget (Independent) */}
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('settings_warning_widget_title')}
              </div>
              <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                {tClean('settings_warning_widget_desc')}
              </div>
            </div>
            <FluentSwitch
              checked={warningWidgetEnabled}
              onChange={(next) => {
                setWarningWidgetEnabled(next);
                markDirty();
              }}
              ariaLabel={tClean('settings_warning_widget_title')}
            />
          </div>

          {/* 5. Notification sound (Independent) */}
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('settings_sound_title')}
              </div>
              <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                {tClean('settings_sound_desc')}
              </div>
            </div>
            <FluentSwitch
              checked={soundEnabled}
              onChange={(next) => {
                setSoundEnabled(next);
                markDirty();
              }}
              ariaLabel={tClean('settings_sound_title')}
            />
          </div>

          {/* 6. AFK detection */}
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-3">
            <div className="min-w-0">
              <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('settings_afk_title')}
              </div>
              <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                {tClean('settings_afk_desc')} · {afkTimeout || '60'} {secUnit}
              </div>
            </div>
            <div className="flex items-center gap-2.5 shrink-0">
              <div className="flex items-center bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-full px-2.5 h-6 text-[11px] font-semibold text-[#344054] dark:text-[#E2E8F0]">
                <input
                  aria-label="AFK timeout seconds"
                  type="text"
                  inputMode="numeric"
                  value={afkTimeout}
                  onChange={(e) => {
                    setAfkTimeout(e.target.value);
                    markDirty();
                  }}
                  className="w-8 bg-transparent text-center focus:outline-none"
                />
                <span>{secUnit}</span>
              </div>
              <FluentSwitch
                checked={afkEnabled}
                onChange={(next) => {
                  setAfkEnabled(next);
                  markDirty();
                }}
                ariaLabel={tClean('settings_afk_title')}
              />
            </div>
          </div>

          {/* 7. Daily reset */}
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-3">
            <div className="min-w-0">
              <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('settings_daily_reset_title')}
              </div>
              <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                {tClean('settings_daily_reset_desc')} ·{' '}
                {dailyResetHour.padStart(2, '0')}:
                {dailyResetMinute.padStart(2, '0')}
              </div>
            </div>
            <div className="flex items-center gap-2.5 shrink-0">
              <div className="flex items-center bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-full px-2.5 h-6 text-[11px] font-semibold text-[#344054] dark:text-[#E2E8F0]">
                <input
                  aria-label="Daily reset hour"
                  type="text"
                  inputMode="numeric"
                  value={dailyResetHour}
                  onChange={(e) => {
                    setDailyResetHour(e.target.value);
                    markDirty();
                  }}
                  className="w-5 bg-transparent text-center focus:outline-none"
                />
                <span>:</span>
                <input
                  aria-label="Daily reset minute"
                  type="text"
                  inputMode="numeric"
                  value={dailyResetMinute}
                  onChange={(e) => {
                    setDailyResetMinute(e.target.value);
                    markDirty();
                  }}
                  className="w-5 bg-transparent text-center focus:outline-none"
                />
              </div>
              <FluentSwitch
                checked={dailyResetEnabled}
                onChange={(next) => {
                  setDailyResetEnabled(next);
                  markDirty();
                }}
                ariaLabel={tClean('settings_daily_reset_title')}
              />
            </div>
          </div>

          {/* 8. Password protection */}
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5">
            <div className="flex items-center justify-between gap-3">
              <div>
                <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                  {tClean('settings_password_title')}
                </div>
                <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                  {tClean('settings_password_desc')}
                  {passwordEnabled
                    ? ` · ${tClean('settings_watchdog_enabled')}`
                    : ''}
                </div>
              </div>
              <button
                type="button"
                onClick={() => setShowPasswordDrawer((v) => !v)}
                className="text-[12px] font-semibold text-[#2563EB] dark:text-[#60A5FA] hover:underline cursor-pointer shrink-0"
              >
                {showPasswordDrawer
                  ? tClean('settings_hide')
                  : tClean('settings_manage')}
              </button>
            </div>

            {showPasswordDrawer && (
              <div className="mt-3 pt-3 border-t border-[#EEF1F5] dark:border-[#334155] space-y-2.5">
                <label className="flex items-center gap-2 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={passwordEnabled}
                    onChange={(e) => {
                      setPasswordEnabled(e.target.checked);
                      markDirty();
                    }}
                    className="w-4 h-4 rounded accent-[#2563EB] cursor-pointer"
                  />
                  <span className="text-[12px] font-medium text-[#344054] dark:text-[#E2E8F0]">
                    {tClean('settings_password_enable_cb')}
                  </span>
                </label>

                {passwordEnabled && (
                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                    <div className="flex items-center bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[6px] px-2.5 h-8">
                      <input
                        type={showNewPw ? 'text' : 'password'}
                        value={newPassword}
                        onChange={(e) => {
                          setNewPassword(e.target.value);
                          markDirty();
                        }}
                        placeholder={tClean('settings_password_new_ph')}
                        className="w-full bg-transparent text-[12px] text-[#182230] dark:text-[#F1F5F9] focus:outline-none"
                      />
                      <button
                        type="button"
                        onClick={() => setShowNewPw((v) => !v)}
                        className="text-[11px] text-[#667085] dark:text-[#94A3B8] ml-1 cursor-pointer"
                      >
                        {showNewPw ? tClean('password_hide') : tClean('password_show')}
                      </button>
                    </div>
                    <input
                      type={showNewPw ? 'text' : 'password'}
                      value={confirmPassword}
                      onChange={(e) => {
                        setConfirmPassword(e.target.value);
                        markDirty();
                      }}
                      placeholder={tClean('settings_password_confirm_ph')}
                      className="bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[6px] px-2.5 h-8 text-[12px] text-[#182230] dark:text-[#F1F5F9] focus:outline-none"
                    />
                  </div>
                )}
              </div>
            )}
          </div>

          {/* 9. Start with Windows */}
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('settings_autostart_title')}
              </div>
              <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                {tClean('settings_autostart_desc')}
              </div>
            </div>
            <FluentSwitch
              checked={autostartEnabled}
              onChange={(next) => {
                setAutostartEnabled(next);
                markDirty();
              }}
              ariaLabel={tClean('settings_autostart_title')}
            />
          </div>

          {/* 10. Run in background */}
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('settings_background_title')}
              </div>
              <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                {tClean('settings_background_desc')}
              </div>
            </div>
            <FluentSwitch
              checked={backgroundRunEnabled}
              onChange={(next) => {
                setBackgroundRunEnabled(next);
                markDirty();
              }}
              ariaLabel={tClean('settings_background_title')}
            />
          </div>

          {/* 11. Watchdog protection */}
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('settings_watchdog_title')}
              </div>
              <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                {tClean('settings_watchdog_desc')}
              </div>
            </div>
            <div className="flex items-center gap-2.5 shrink-0">
              <span
                className={`px-3 py-0.5 rounded-full text-[10px] font-semibold ${
                  watchdogEnabled
                    ? 'bg-[#ECFDF3] dark:bg-[#064E3B] text-[#16865C] dark:text-[#34D399]'
                    : 'bg-[#F8FAFC] dark:bg-[#0F172A] text-[#667085] dark:text-[#94A3B8] border border-[#E4E7EC] dark:border-[#334155]'
                }`}
              >
                {watchdogEnabled
                  ? tClean('settings_watchdog_running')
                  : tClean('settings_watchdog_stopped')}
              </span>
              <FluentSwitch
                checked={watchdogEnabled}
                onChange={(next) => {
                  setWatchdogEnabled(next);
                  markDirty();
                }}
                ariaLabel={tClean('settings_watchdog_title')}
              />
            </div>
          </div>

          {/* 12. Blocking delay */}
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-3">
            <div className="min-w-0">
              <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('settings_delay_title')}
              </div>
              <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                {tClean('settings_delay_desc')} · {delayDuration || '60'}{' '}
                {secUnit}
              </div>
            </div>
            <div className="flex items-center gap-2.5 shrink-0">
              <div className="flex items-center bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-full px-2.5 h-6 text-[11px] font-semibold text-[#344054] dark:text-[#E2E8F0]">
                <input
                  aria-label="Blocking delay seconds"
                  type="text"
                  inputMode="numeric"
                  value={delayDuration}
                  onChange={(e) => {
                    setDelayDuration(e.target.value);
                    markDirty();
                  }}
                  className="w-8 bg-transparent text-center focus:outline-none"
                />
                <span>{secUnit}</span>
              </div>
              <FluentSwitch
                checked={delayEnabled}
                onChange={(next) => {
                  setDelayEnabled(next);
                  markDirty();
                }}
                ariaLabel={tClean('settings_delay_title')}
              />
            </div>
          </div>
        </div>

        {/* Full-Width Warning Times Strip */}
        <div
          className={`bg-[#F8FAFC] dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[8px] px-4 py-2.5 flex flex-wrap items-center justify-between gap-3 ${
            !notificationsEnabled ? 'opacity-50 pointer-events-none' : ''
          }`}
        >
          <div className="flex flex-wrap items-center gap-2.5">
            <span className="text-[12px] font-semibold text-[#344054] dark:text-[#E2E8F0] mr-1">
              {tClean('settings_warning_times')}
            </span>

            {notificationTimes.map((val, idx) => (
              <span
                key={`${val}-${idx}`}
                className="inline-flex items-center gap-1.5 bg-white dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-full px-3 h-[26px] text-[11px] font-semibold text-[#344054] dark:text-[#E2E8F0]"
              >
                <span>
                  {val} {minUnit}
                </span>
                {notificationTimes.length > 1 && (
                  <button
                    type="button"
                    onClick={() => {
                      setNotificationTimes((prev) =>
                        prev.filter((_, i) => i !== idx)
                      );
                      markDirty();
                    }}
                    className="text-[#667085] dark:text-[#94A3B8] hover:text-[#D92D20] cursor-pointer"
                  >
                    ×
                  </button>
                )}
              </span>
            ))}

            {addingTime ? (
              <div className="inline-flex items-center gap-1.5">
                <input
                  type="text"
                  inputMode="numeric"
                  value={newTimeInput}
                  onChange={(e) => setNewTimeInput(e.target.value)}
                  className="w-12 h-7 px-2 rounded-[6px] bg-white dark:bg-[#0F172A] border border-[#2563EB] text-center text-[12px] text-[#182230] dark:text-[#F1F5F9] focus:outline-none"
                />
                <button
                  type="button"
                  onClick={handleConfirmAddTime}
                  className="px-2.5 h-7 rounded-[6px] bg-[#2563EB] text-white text-[11px] font-semibold cursor-pointer"
                >
                  {tClean('keyword_add_button')}
                </button>
                <button
                  type="button"
                  onClick={() => setAddingTime(false)}
                  className="px-2 h-7 text-[11px] text-[#667085] dark:text-[#94A3B8] cursor-pointer"
                >
                  {tClean('scheduler_cancel')}
                </button>
              </div>
            ) : (
              <button
                type="button"
                onClick={() => setAddingTime(true)}
                className="px-3 h-7 rounded-[8px] bg-white dark:bg-[#0F172A] border border-[#BFD3FF] dark:border-[#3B82F6]/50 text-[#2563EB] dark:text-[#60A5FA] hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 font-semibold text-[11px] transition-colors cursor-pointer"
              >
                {tClean('settings_add_time')}
              </button>
            )}
          </div>

          <span className="text-[11px] text-[#667085] dark:text-[#94A3B8]">
            {tClean('settings_changes_saved_together')}
          </span>
        </div>

        {/* One-Click Configuration Export & Import Card */}
        <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex flex-wrap items-center justify-between gap-4">
          <div className="min-w-0">
            <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
              {tClean('settings_backup_title')}
            </div>
            <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
              {tClean('settings_backup_desc')}
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2.5 shrink-0">
            <input
              ref={importInputRef}
              type="file"
              accept=".json,application/json"
              className="hidden"
              onChange={handleImportFile}
            />
            <button
              type="button"
              onClick={onExportConfig}
              className="px-4 h-8 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {tClean('settings_export_config')}
            </button>
            <button
              type="button"
              onClick={() => {
                if (settings.password_enabled && settings.hashed_password) {
                  onRequestPassword(
                    tClean('password_required_title'),
                    tClean('password_import_prompt'),
                    () => {
                      importVerifiedRef.current = true;
                      importInputRef.current?.click();
                    }
                  );
                } else {
                  importInputRef.current?.click();
                }
              }}
              className="px-4 h-8 rounded-[8px] bg-white dark:bg-[#0F172A] border border-[#BFD3FF] dark:border-[#3B82F6]/50 hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 text-[#2563EB] dark:text-[#60A5FA] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {tClean('settings_import_config')}
            </button>
          </div>
        </div>

        {/* Diagnostics & Logs Folder Card */}
        <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] px-4 py-3.5 flex flex-wrap items-center justify-between gap-4">
          <div className="min-w-0">
            <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
              {tClean('settings_logs_title')}
            </div>
            <div className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
              {tClean('settings_logs_desc')}
            </div>
          </div>

          <button
            type="button"
            onClick={onOpenLogsFolder}
            className="px-4 h-8 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] transition-colors cursor-pointer shrink-0"
          >
            {tClean('settings_open_logs_folder')}
          </button>
        </div>

        {/* Footer Save Row */}
        <div className="flex flex-wrap items-center justify-between gap-3 pt-1 pb-2">
          <span className="text-[11px] text-[#98A2B3] dark:text-[#64748B]">
            {tClean('settings_changes_saved_together')}
          </span>
          <button
            type="button"
            onClick={handleSaveClick}
            className="px-8 h-[38px] rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[13px] transition-colors cursor-pointer"
          >
            {tClean('save_settings_button')}
          </button>
        </div>
      </div>
    </div>
  );
};
