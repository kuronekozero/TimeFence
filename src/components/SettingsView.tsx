import React, { useCallback, useEffect, useState } from 'react';
import type { AppSettings, LanguageCode } from '../types';
import { hashPasswordSha256 } from '../utils/formatters';

interface SettingsViewProps {
  settings: AppSettings;
  onSaveSettings: (newSettings: Partial<AppSettings>) => Promise<void> | void;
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
  t: (key: string, params?: Record<string, string | number>) => string;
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
      checked ? 'bg-[#2563EB]' : 'bg-[#D0D5DD]'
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
  onDirtyChange,
  saveActionRef,
  onShowAlert,
  onRequestPassword,
  t,
}) => {
  const [notificationsEnabled, setNotificationsEnabled] = useState(
    settings.notifications_enabled
  );
  const [soundEnabled, setSoundEnabled] = useState(settings.sound_enabled);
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

  useEffect(() => {
    setNotificationsEnabled(settings.notifications_enabled);
    setSoundEnabled(settings.sound_enabled);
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
          'Invalid input',
          t('error_notification_time_required') ||
            'At least one warning time is required.',
          'error'
        );
        return false;
      }

      const parsedTimes: number[] = [];
      for (const raw of notificationTimes) {
        if (!/^\d+$/.test(raw.trim())) {
          onShowAlert(
            'Invalid input',
            'Warning times must be whole positive numbers.',
            'error'
          );
          return false;
        }
        const n = parseInt(raw.trim(), 10);
        if (n < 1) {
          onShowAlert(
            'Invalid input',
            'Warning times must be at least 1 minute.',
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
        onShowAlert('Invalid input', 'Timeout and time fields must be numeric.', 'error');
        return false;
      }

      const resetH = parseInt(dailyResetHour.trim(), 10);
      const resetM = parseInt(dailyResetMinute.trim(), 10);
      if (resetH < 0 || resetH > 23 || resetM < 0 || resetM > 59) {
        onShowAlert('Invalid time', 'Daily reset must be between 00:00 and 23:59.', 'error');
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
              'Password required',
              'Please enter and confirm a password to enable protection.',
              'error'
            );
            setShowPasswordDrawer(true);
            return false;
          }
          if (newPassword !== confirmPassword) {
            onShowAlert(
              'Password mismatch',
              'Entered passwords do not match.',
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
        sound_enabled: soundEnabled,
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
        onShowAlert('Settings saved', 'Your configuration has been updated.', 'info');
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
      t,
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
        'Unlock ActivityBlocker',
        'Enter your current password to disable password protection.',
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
    if (!Number.isNaN(parsed) && parsed >= 1) {
      if (!notificationTimes.includes(String(parsed))) {
        setNotificationTimes((prev) => [...prev, String(parsed)]);
        markDirty();
      }
    }
    setAddingTime(false);
    setNewTimeInput('1');
  };

  return (
    <div className="flex flex-col h-full min-h-0">
      {/* Page Header */}
      <div className="mb-5 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] leading-tight">
          Settings
        </h1>
        <p className="text-[14px] text-[#667085] mt-1">
          Configure monitoring, warnings, protection and application behaviour.
        </p>
      </div>

      {/* Scrollable 2-Column Card Grid */}
      <div className="flex-1 overflow-y-auto pr-1 space-y-4">
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-3.5">
          {/* 1. Notifications */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                Notifications
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                Warnings before a limit is reached
              </div>
            </div>
            <FluentSwitch
              checked={notificationsEnabled}
              onChange={(next) => {
                setNotificationsEnabled(next);
                markDirty();
              }}
              ariaLabel="Notifications"
            />
          </div>

          {/* 2. AFK detection */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-3">
            <div className="min-w-0">
              <div className="text-[14px] font-semibold text-[#182230]">
                AFK detection
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                Pause usage when the PC is idle · {afkTimeout || '60'} sec
              </div>
            </div>
            <div className="flex items-center gap-2.5 shrink-0">
              <div className="flex items-center bg-[#F8FAFC] border border-[#E4E7EC] rounded-full px-2.5 h-6 text-[11px] font-semibold text-[#344054]">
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
                <span>sec</span>
              </div>
              <FluentSwitch
                checked={afkEnabled}
                onChange={(next) => {
                  setAfkEnabled(next);
                  markDirty();
                }}
                ariaLabel="AFK detection"
              />
            </div>
          </div>

          {/* 3. Daily reset */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-3">
            <div className="min-w-0">
              <div className="text-[14px] font-semibold text-[#182230]">
                Daily reset
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                Reset usage counters every day ·{' '}
                {dailyResetHour.padStart(2, '0')}:
                {dailyResetMinute.padStart(2, '0')}
              </div>
            </div>
            <div className="flex items-center gap-2.5 shrink-0">
              <div className="flex items-center bg-[#F8FAFC] border border-[#E4E7EC] rounded-full px-2.5 h-6 text-[11px] font-semibold text-[#344054]">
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
                ariaLabel="Daily reset"
              />
            </div>
          </div>

          {/* 4. Password protection */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5">
            <div className="flex items-center justify-between gap-3">
              <div>
                <div className="text-[14px] font-semibold text-[#182230]">
                  Password protection
                </div>
                <div className="text-[11px] text-[#667085] mt-0.5">
                  Require a password to open the app
                  {passwordEnabled ? ' · Enabled' : ''}
                </div>
              </div>
              <button
                type="button"
                onClick={() => setShowPasswordDrawer((v) => !v)}
                className="text-[12px] font-semibold text-[#2563EB] hover:underline cursor-pointer shrink-0"
              >
                {showPasswordDrawer ? 'Hide ›' : 'Manage ›'}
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
                    Enable password lock on launch & disable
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
                        placeholder={
                          settings.password_enabled
                            ? 'New password (optional)'
                            : 'New password'
                        }
                        className="w-full bg-transparent text-[12px] text-[#182230] focus:outline-none"
                      />
                      <button
                        type="button"
                        onClick={() => setShowNewPw((v) => !v)}
                        className="text-[11px] text-[#667085] ml-1 cursor-pointer"
                      >
                        {showNewPw ? 'Hide' : 'Show'}
                      </button>
                    </div>
                    <input
                      type={showNewPw ? 'text' : 'password'}
                      value={confirmPassword}
                      onChange={(e) => {
                        setConfirmPassword(e.target.value);
                        markDirty();
                      }}
                      placeholder="Confirm password"
                      className="bg-[#F8FAFC] border border-[#E4E7EC] rounded-[6px] px-2.5 h-8 text-[12px] text-[#182230] focus:outline-none"
                    />
                  </div>
                )}
              </div>
            )}
          </div>

          {/* 5. Language */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                Language
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                Choose the interface language
              </div>
            </div>
            <div className="relative">
              <select
                aria-label="Interface language"
                value={language}
                onChange={(e) => {
                  setLanguage(e.target.value as LanguageCode);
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

          {/* 6. Start with Windows */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                Start with Windows
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                Launch ActivityBlocker at sign-in
              </div>
            </div>
            <FluentSwitch
              checked={autostartEnabled}
              onChange={(next) => {
                setAutostartEnabled(next);
                markDirty();
              }}
              ariaLabel="Start with Windows"
            />
          </div>

          {/* 7. Run in background */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                Run in background
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                Keep monitoring when the window is closed
              </div>
            </div>
            <FluentSwitch
              checked={backgroundRunEnabled}
              onChange={(next) => {
                setBackgroundRunEnabled(next);
                markDirty();
              }}
              ariaLabel="Run in background"
            />
          </div>

          {/* 8. Watchdog protection */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                Watchdog protection
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                Restart monitoring if it stops unexpectedly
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
                {watchdogEnabled ? 'Running' : 'Stopped'}
              </span>
              <FluentSwitch
                checked={watchdogEnabled}
                onChange={(next) => {
                  setWatchdogEnabled(next);
                  markDirty();
                }}
                ariaLabel="Watchdog protection"
              />
            </div>
          </div>

          {/* 9. Blocking delay */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-3">
            <div className="min-w-0">
              <div className="text-[14px] font-semibold text-[#182230]">
                Blocking delay
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                Add a short pause before an app is blocked ·{' '}
                {delayDuration || '60'} sec
              </div>
            </div>
            <div className="flex items-center gap-2.5 shrink-0">
              <div className="flex items-center bg-[#F8FAFC] border border-[#E4E7EC] rounded-full px-2.5 h-6 text-[11px] font-semibold text-[#344054]">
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
                <span>sec</span>
              </div>
              <FluentSwitch
                checked={delayEnabled}
                onChange={(next) => {
                  setDelayEnabled(next);
                  markDirty();
                }}
                ariaLabel="Blocking delay"
              />
            </div>
          </div>

          {/* 10. Notification sound */}
          <div className="bg-white border border-[#E4E7EC] rounded-[9px] px-4 py-3.5 flex items-center justify-between gap-4">
            <div>
              <div className="text-[14px] font-semibold text-[#182230]">
                Notification sound
              </div>
              <div className="text-[11px] text-[#667085] mt-0.5">
                Play a sound with warning notifications
              </div>
            </div>
            <FluentSwitch
              checked={soundEnabled}
              onChange={(next) => {
                setSoundEnabled(next);
                markDirty();
              }}
              ariaLabel="Notification sound"
            />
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
              Warning times
            </span>

            {notificationTimes.map((val, idx) => (
              <span
                key={`${val}-${idx}`}
                className="inline-flex items-center gap-1.5 bg-white border border-[#E4E7EC] rounded-full px-3 h-[26px] text-[11px] font-semibold text-[#344054]"
              >
                <span>{val} min</span>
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
                    title="Remove warning time"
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
                  Add
                </button>
                <button
                  type="button"
                  onClick={() => setAddingTime(false)}
                  className="px-2 h-7 text-[11px] text-[#667085] cursor-pointer"
                >
                  Cancel
                </button>
              </div>
            ) : (
              <button
                type="button"
                onClick={() => setAddingTime(true)}
                className="px-3 h-7 rounded-[8px] bg-white border border-[#BFD3FF] text-[#2563EB] hover:bg-[#EFF6FF] font-semibold text-[11px] transition-colors cursor-pointer"
              >
                + Add time
              </button>
            )}
          </div>

          <span className="text-[11px] text-[#667085]">
            Changes are saved together.
          </span>
        </div>

        {/* Footer Save Row */}
        <div className="flex flex-wrap items-center justify-between gap-3 pt-1 pb-2">
          <span className="text-[11px] text-[#98A2B3]">
            Settings page scrolls vertically on smaller window sizes.
          </span>
          <button
            type="button"
            onClick={handleSaveClick}
            className="px-8 h-[38px] rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[13px] transition-colors cursor-pointer"
          >
            Save settings
          </button>
        </div>
      </div>
    </div>
  );
};
