import React, { useCallback, useEffect, useRef, useState } from 'react';
import type { AppSettings, LanguageCode } from '../types';
import { hashPasswordSha256 } from '../utils/formatters';

type TranslateFn = (
  key: string,
  fallback?: string,
  params?: Record<string, string | number>
) => string;

interface SettingsViewProps {
  settings: AppSettings;
  onSaveSettings: (newSettings: Partial<AppSettings>) => Promise<void> | void;
  onPreviewSettings: (partial: {
    language?: LanguageCode;
    dark_mode_enabled?: boolean;
  }) => void;
  onExportConfiguration: () => void;
  onImportConfiguration: (rawJson: string) => void;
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
  tc: TranslateFn;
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
      checked ? 'bg-[#2563EB]' : 'bg-[#CBD5E1]'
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
  onPreviewSettings,
  onExportConfiguration,
  onImportConfiguration,
  onDirtyChange,
  saveActionRef,
  onShowAlert,
  onRequestPassword,
  tc,
}) => {
  const [notificationsEnabled, setNotificationsEnabled] = useState(
    settings.notifications_enabled
  );
  const [warningWidgetEnabled, setWarningWidgetEnabled] = useState(
    settings.warning_widget_enabled ?? true
  );
  const [soundEnabled, setSoundEnabled] = useState(settings.sound_enabled);
  const [darkModeEnabled, setDarkModeEnabled] = useState(
    settings.dark_mode_enabled ?? false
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
  const importFileRef = useRef<HTMLInputElement | null>(null);

  useEffect(() => {
    setNotificationsEnabled(settings.notifications_enabled);
    setWarningWidgetEnabled(settings.warning_widget_enabled ?? true);
    setSoundEnabled(settings.sound_enabled);
    setDarkModeEnabled(settings.dark_mode_enabled ?? false);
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
          tc('error_invalid_input_title', 'Invalid input'),
          tc(
            'settings_err_min_one_warning',
            'At least one warning time must be specified.'
          ),
          'error'
        );
        return false;
      }

      const parsedTimes: number[] = [];
      for (const raw of notificationTimes) {
        if (!/^\d+$/.test(raw.trim())) {
          onShowAlert(
            tc('error_invalid_input_title', 'Invalid input'),
            tc(
              'settings_err_warning_range',
              'Warning time must be a whole number between 1 and 1440 minutes.'
            ),
            'error'
          );
          return false;
        }
        const n = parseInt(raw.trim(), 10);
        if (n < 1 || n > 1440) {
          onShowAlert(
            tc('error_invalid_input_title', 'Invalid input'),
            tc(
              'settings_err_warning_range',
              'Warning time must be a whole number between 1 and 1440 minutes.'
            ),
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
          tc('error_invalid_input_title', 'Invalid input'),
          tc(
            'error_numbers_only',
            'Timeout, hour, and minute must be whole numbers.'
          ),
          'error'
        );
        return false;
      }

      const resetH = parseInt(dailyResetHour.trim(), 10);
      const resetM = parseInt(dailyResetMinute.trim(), 10);
      if (resetH < 0 || resetH > 23 || resetM < 0 || resetM > 59) {
        onShowAlert(
          tc('error_invalid_time_title', 'Invalid time'),
          tc(
            'settings_err_reset_format',
            'Daily reset time must use 24-hour HH:MM format (e.g., 00:00).'
          ),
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
              tc('error_password_title', 'Password error'),
              tc(
                'settings_err_password_req',
                'Please enter and confirm a password to enable protection.'
              ),
              'error'
            );
            setShowPasswordDrawer(true);
            return false;
          }
          if (newPassword !== confirmPassword) {
            onShowAlert(
              tc('error_password_title', 'Password error'),
              tc(
                'settings_err_password_mismatch',
                'New password and confirmation do not match.'
              ),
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
          tc('configuration_saved', 'Settings saved'),
          tc('settings_saved_success', 'Settings saved successfully.'),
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
      tc,
      warningWidgetEnabled,
      watchdogEnabled,
    ]
  );

  useEffect(() => {
    if (saveActionRef) {
      saveActionRef.current = () => performSave(undefined, true);
    }
    return () => {
      if (saveActionRef) {
        saveActionRef.current = null;
      }
    };
  }, [performSave, saveActionRef]);

  const handleSaveClick = () => {
    if (settings.password_enabled && !passwordEnabled) {
      onRequestPassword(
        tc('unlock_title_default', 'Unlock ActivityBlocker'),
        tc(
          'unlock_prompt_disable_pw',
          'Enter your current password to disable protection.'
        ),
        () => {
          void performSave(null);
        }
      );
      return;
    }
    void performSave();
  };

  const handleConfirmAddTime = () => {
    const parsed = parseInt(newTimeInput.trim(), 10);
    if (!Number.isNaN(parsed) && parsed >= 1 && parsed <= 1440) {
      if (!notificationTimes.includes(String(parsed))) {
        setNotificationTimes((prev) => [...prev, String(parsed)]);
        markDirty();
      }
    }
    setAddingTime(false);
    setNewTimeInput('1');
  };

  const handleImportFileChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === 'string') {
        onImportConfiguration(reader.result);
      }
    };
    reader.readAsText(file);
    e.target.value = '';
  };

  const minShort = tc('min_short', 'min');
  const secShort = tc('sec_short', 'sec');
  const formattedResetTime = `${dailyResetHour.padStart(2, '0')}:${dailyResetMinute.padStart(2, '0')}`;

  return (
    <div className="flex flex-col h-full min-h-0">
      {/* Page Header */}
      <div className="mb-5 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] leading-tight">
          {tc('nav_settings', 'Settings')}
        </h1>
        <p className="text-[14px] text-[#667085] mt-1">
          {tc(
            'settings_subtitle',
            'Configure monitoring, warnings, protection and application behaviour.'
          )}
        </p>
      </div>

      {/* Scrollable 2-Column Card Grid */}
      <div className="flex-1 overflow-y-auto pr-1 space-y-4">
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-3.5">
          {/* 1. Notifications Master Switch */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                {tc('notifications_card_title', 'Notifications')}
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                {tc(
                  'notifications_card_subtitle_short',
                  'Master toggle for time-limit warnings before blocking'
                )}
              </div>
            </div>
            <FluentSwitch
              checked={notificationsEnabled}
              onChange={(next) => {
                setNotificationsEnabled(next);
                markDirty();
              }}
              ariaLabel={tc('notifications_card_title', 'Notifications')}
            />
          </div>

          {/* 2. AFK detection */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-3">
            <div className="min-w-0">
              <div className="text-[14px] font-semibold text-[#182230]">
                {tc('afk_card_title', 'AFK detection')}
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                {tc(
                  'afk_subtitle_fmt',
                  `Pause usage when the PC is idle · ${afkTimeout || '60'} sec`,
                  { sec: afkTimeout || '60' }
                )}
              </div>
            </div>
            <div className="flex items-center gap-2.5 shrink-0">
              <div className="flex items-center bg-[#F8FAFC] border border-[#E4E7EC] rounded-full px-2.5 h-6 text-[11px] font-semibold text-[#344054]">
                <input
                  aria-label={tc('afk_card_title', 'AFK timeout seconds')}
                  type="text"
                  inputMode="numeric"
                  value={afkTimeout}
                  onChange={(e) => {
                    setAfkTimeout(e.target.value);
                    markDirty();
                  }}
                  className="w-8 bg-transparent text-center focus:outline-none"
                />
                <span>{secShort}</span>
              </div>
              <FluentSwitch
                checked={afkEnabled}
                onChange={(next) => {
                  setAfkEnabled(next);
                  markDirty();
                }}
                ariaLabel={tc('afk_card_title', 'AFK detection')}
              />
            </div>
          </div>

          {/* 3. Notification warning widget (independent toggle) */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                {tc('warning_widget_card_title', 'Notification warning widget')}
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                {tc(
                  'warning_widget_card_subtitle',
                  'Show the floating warning card on screen before blocking'
                )}
              </div>
            </div>
            <FluentSwitch
              checked={warningWidgetEnabled}
              onChange={(next) => {
                setWarningWidgetEnabled(next);
                markDirty();
              }}
              ariaLabel={tc(
                'warning_widget_card_title',
                'Notification warning widget'
              )}
            />
          </div>

          {/* 4. Notification sound (independent toggle) */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                {tc('sound_card_title', 'Notification sound')}
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                {tc(
                  'sound_card_subtitle',
                  'Play a sound when a warning triggers'
                )}
              </div>
            </div>
            <FluentSwitch
              checked={soundEnabled}
              onChange={(next) => {
                setSoundEnabled(next);
                markDirty();
              }}
              ariaLabel={tc('sound_card_title', 'Notification sound')}
            />
          </div>

          {/* 5. Dark mode (instant conversion) */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                {tc('dark_mode_card_title', 'Dark mode')}
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                {tc(
                  'dark_mode_card_subtitle',
                  'Switch between light and dark interface themes'
                )}
              </div>
            </div>
            <FluentSwitch
              checked={darkModeEnabled}
              onChange={(next) => {
                setDarkModeEnabled(next);
                onPreviewSettings({ language, dark_mode_enabled: next });
                markDirty();
              }}
              ariaLabel={tc('dark_mode_card_title', 'Dark mode')}
            />
          </div>

          {/* 6. Language (instant conversion) */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                {tc('language_settings_title', 'Language')}
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                {tc(
                  'language_settings_subtitle_short',
                  'Choose the interface language'
                )}
              </div>
            </div>
            <div className="relative">
              <select
                aria-label={tc('language_settings_title', 'Language')}
                value={language}
                onChange={(e) => {
                  const nextLang = e.target.value as LanguageCode;
                  setLanguage(nextLang);
                  onPreviewSettings({
                    language: nextLang,
                    dark_mode_enabled: darkModeEnabled,
                  });
                  markDirty();
                }}
                className="h-8 pl-3 pr-7 rounded-[6px] bg-[#F8FAFC] border border-[#E4E7EC] text-[12px] font-medium text-[#344054] appearance-none cursor-pointer focus:outline-none focus:border-[#2563EB]"
              >
                {LANGUAGE_OPTIONS.map((opt) => (
                  <option key={opt.code} value={opt.code}>
                    {opt.label}
                  </option>
                ))}
              </select>
              <span className="pointer-events-none absolute right-2 top-1/2 -translate-y-1/2 text-[11px] text-[#667085]">
                ⌄
              </span>
            </div>
          </div>

          {/* 7. Daily reset */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-3">
            <div className="min-w-0">
              <div className="text-[14px] font-semibold text-[#182230]">
                {tc('daily_reset_card_title', 'Daily reset')}
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                {tc(
                  'daily_reset_subtitle_fmt',
                  `Reset usage counters every day · ${formattedResetTime}`,
                  { time: formattedResetTime }
                )}
              </div>
            </div>
            <div className="flex items-center gap-2.5 shrink-0">
              <div className="flex items-center bg-[#F8FAFC] border border-[#E4E7EC] rounded-full px-2.5 h-6 text-[11px] font-semibold text-[#344054]">
                <input
                  aria-label={tc('daily_reset_time_label', 'Daily reset hour')}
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
                  aria-label={tc('daily_reset_time_label', 'Daily reset minute')}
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
                ariaLabel={tc('daily_reset_card_title', 'Daily reset')}
              />
            </div>
          </div>

          {/* 8. Password protection */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5">
            <div className="flex items-center justify-between gap-3">
              <div>
                <div className="text-[14px] font-semibold text-[#182230]">
                  {tc('global_password_card_title', 'Password protection')}
                </div>
                <div className="text-[11px] text-[#667085] mt-0.5">
                  {tc(
                    'password_card_subtitle_short',
                    'Require a password to open the app'
                  )}
                  {passwordEnabled
                    ? ` · ${tc('watchdog_badge_enabled', 'Enabled')}`
                    : ''}
                </div>
              </div>
              <button
                type="button"
                onClick={() => setShowPasswordDrawer((v) => !v)}
                className="text-[12px] font-semibold text-[#2563EB] hover:underline cursor-pointer shrink-0"
              >
                {showPasswordDrawer
                  ? tc('hide_button', 'Hide')
                  : tc('manage_button', 'Manage')}
              </button>
            </div>

            {showPasswordDrawer && (
              <div className="mt-3 pt-3 border-t border-[#EEF1F5] space-y-2.5">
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
                  <span className="text-[12px] font-medium text-[#344054]">
                    {tc(
                      'enable_password_lock_short',
                      'Enable global password protection'
                    )}
                  </span>
                </label>

                {passwordEnabled && (
                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                    <div className="flex items-center bg-[#F8FAFC] border border-[#E4E7EC] rounded-[6px] px-2.5 h-8">
                      <input
                        type={showNewPw ? 'text' : 'password'}
                        value={newPassword}
                        onChange={(e) => {
                          setNewPassword(e.target.value);
                          markDirty();
                        }}
                        placeholder={tc(
                          'new_password_placeholder',
                          'Enter new password'
                        )}
                        className="w-full bg-transparent text-[12px] text-[#182230] focus:outline-none"
                      />
                      <button
                        type="button"
                        onClick={() => setShowNewPw((v) => !v)}
                        className="text-[11px] text-[#667085] ml-1 cursor-pointer"
                      >
                        {showNewPw
                          ? tc('hide_button', 'Hide')
                          : tc('show_button', 'Show')}
                      </button>
                    </div>
                    <input
                      type={showNewPw ? 'text' : 'password'}
                      value={confirmPassword}
                      onChange={(e) => {
                        setConfirmPassword(e.target.value);
                        markDirty();
                      }}
                      placeholder={tc(
                        'confirm_password_placeholder',
                        'Confirm new password'
                      )}
                      className="bg-[#F8FAFC] border border-[#E4E7EC] rounded-[6px] px-2.5 h-8 text-[12px] text-[#182230] focus:outline-none"
                    />
                  </div>
                )}
              </div>
            )}
          </div>

          {/* 9. Start with Windows */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                {tc('autostart_card_title', 'Start with Windows')}
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                {tc(
                  'autostart_subtitle_short',
                  'Launch ActivityBlocker at sign-in'
                )}
              </div>
            </div>
            <FluentSwitch
              checked={autostartEnabled}
              onChange={(next) => {
                setAutostartEnabled(next);
                markDirty();
              }}
              ariaLabel={tc('autostart_card_title', 'Start with Windows')}
            />
          </div>

          {/* 10. Run in background */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                {tc('background_run_card_title', 'Run in background')}
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                {tc(
                  'background_run_subtitle_short',
                  'Keep monitoring when the window is closed'
                )}
              </div>
            </div>
            <FluentSwitch
              checked={backgroundRunEnabled}
              onChange={(next) => {
                setBackgroundRunEnabled(next);
                markDirty();
              }}
              ariaLabel={tc('background_run_card_title', 'Run in background')}
            />
          </div>

          {/* 11. Watchdog protection */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                {tc('watchdog_card_title', 'Watchdog protection')}
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                {tc(
                  'watchdog_subtitle_short',
                  'Restart monitoring if it stops unexpectedly'
                )}
              </div>
            </div>
            <div className="flex items-center gap-2.5 shrink-0">
              <span
                className={`px-3 py-0.5 rounded-full text-[10px] font-semibold ${
                  watchdogEnabled
                    ? 'bg-[#ECFDF3] text-[#16865C]'
                    : 'bg-[#F8FAFC] text-[#667085] border border-[#E4E7EC]'
                }`}
              >
                {watchdogEnabled
                  ? tc('watchdog_badge_running', 'Running')
                  : tc('watchdog_badge_stopped', 'Stopped')}
              </span>
              <FluentSwitch
                checked={watchdogEnabled}
                onChange={(next) => {
                  setWatchdogEnabled(next);
                  markDirty();
                }}
                ariaLabel={tc('watchdog_card_title', 'Watchdog protection')}
              />
            </div>
          </div>

          {/* 12. Blocking delay */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-3">
            <div className="min-w-0">
              <div className="text-[14px] font-semibold text-[#182230]">
                {tc('delay_card_title', 'Blocking delay')}
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                {tc(
                  'delay_subtitle_fmt',
                  `Add a short pause before an app is blocked · ${delayDuration || '60'} sec`,
                  { sec: delayDuration || '60' }
                )}
              </div>
            </div>
            <div className="flex items-center gap-2.5 shrink-0">
              <div className="flex items-center bg-[#F8FAFC] border border-[#E4E7EC] rounded-full px-2.5 h-6 text-[11px] font-semibold text-[#344054]">
                <input
                  aria-label={tc('delay_card_title', 'Blocking delay seconds')}
                  type="text"
                  inputMode="numeric"
                  value={delayDuration}
                  onChange={(e) => {
                    setDelayDuration(e.target.value);
                    markDirty();
                  }}
                  className="w-8 bg-transparent text-center focus:outline-none"
                />
                <span>{secShort}</span>
              </div>
              <FluentSwitch
                checked={delayEnabled}
                onChange={(next) => {
                  setDelayEnabled(next);
                  markDirty();
                }}
                ariaLabel={tc('delay_card_title', 'Blocking delay')}
              />
            </div>
          </div>
        </div>

        {/* Full-Width Warning Times Strip */}
        <div
          className={`bg-[#F8FAFC] border border-[#E4E7EC] rounded-[8px] px-4 py-2.5 flex flex-wrap items-center justify-between gap-3 ${
            !notificationsEnabled ? 'opacity-50 pointer-events-none' : ''
          }`}
        >
          <div className="flex flex-wrap items-center gap-2.5">
            <span className="text-[12px] font-semibold text-[#344054] mr-1">
              {tc('warning_times_short', 'Warning times')}
            </span>

            {notificationTimes.map((val, idx) => (
              <span
                key={`${val}-${idx}`}
                className="inline-flex items-center gap-1.5 bg-white border border-[#E4E7EC] rounded-full px-3 h-[26px] text-[11px] font-semibold text-[#344054]"
              >
                <span>
                  {val} {minShort}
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
                    className="text-[#667085] hover:text-[#D92D20] cursor-pointer"
                    aria-label={`${tc('remove_button', 'Remove')} ${val} ${minShort}`}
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
                  className="w-12 h-7 px-2 rounded-[6px] bg-white border border-[#2563EB] text-center text-[12px] text-[#182230] focus:outline-none"
                />
                <button
                  type="button"
                  onClick={handleConfirmAddTime}
                  className="px-2.5 h-7 rounded-[6px] bg-[#2563EB] text-white text-[11px] font-semibold cursor-pointer"
                >
                  {tc('keyword_add_button', 'Add')}
                </button>
                <button
                  type="button"
                  onClick={() => setAddingTime(false)}
                  className="px-2 h-7 text-[11px] text-[#667085] cursor-pointer"
                >
                  {tc('cancel_button', 'Cancel')}
                </button>
              </div>
            ) : (
              <button
                type="button"
                onClick={() => setAddingTime(true)}
                className="px-3 h-7 rounded-[8px] bg-white border border-[#BFD3FF] text-[#2563EB] hover:bg-[#EFF6FF] font-semibold text-[11px] transition-colors cursor-pointer"
              >
                {tc('add_time_button', '+ Add time')}
              </button>
            )}
          </div>

          <span className="text-[11px] text-[#667085]">
            {tc('changes_saved_together', 'Changes are saved together.')}
          </span>
        </div>

        {/* Full-Width Export & Import Configuration Card */}
        <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex flex-wrap items-center justify-between gap-4">
          <div className="min-w-0 flex-1">
            <div className="text-[14px] font-semibold text-[#182230]">
              {tc('backup_card_title', 'Configuration backup & transfer')}
            </div>
            <div className="text-[11px] text-[#667085] mt-0.5">
              {tc(
                'backup_card_subtitle',
                'Export all settings, app limits, keyword rules, and schedules to a file, or import them on another PC.'
              )}
            </div>
          </div>

          <input
            ref={importFileRef}
            type="file"
            accept=".json,application/json"
            className="hidden"
            onChange={handleImportFileChange}
          />

          <div className="flex flex-wrap items-center gap-2.5 shrink-0">
            <button
              type="button"
              onClick={onExportConfiguration}
              className="px-4 h-9 rounded-[8px] bg-white border border-[#BFD3FF] text-[#2563EB] hover:bg-[#EFF6FF] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {tc('backup_export_button', 'Export configuration')}
            </button>
            <button
              type="button"
              onClick={() => importFileRef.current?.click()}
              className="px-4 h-9 rounded-[8px] bg-[#F8FAFC] border border-[#E4E7EC] hover:bg-[#EEF2F6] text-[#344054] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {tc('backup_import_button', 'Import configuration')}
            </button>
          </div>
        </div>

        {/* Footer Save Row */}
        <div className="flex flex-wrap items-center justify-between gap-3 pt-1 pb-2">
          <span className="text-[11px] text-[#98A2B3]">
            {tc('changes_saved_together', 'Changes are saved together.')}
          </span>
          <button
            type="button"
            onClick={handleSaveClick}
            className="px-8 h-[38px] rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[13px] transition-colors cursor-pointer"
          >
            {tc('save_settings_button', 'Save settings')}
          </button>
        </div>
      </div>
    </div>
  );
};
