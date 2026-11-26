import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { AboutView } from './components/AboutView';
import { ActivitiesView } from './components/ActivitiesView';
import { CustomDialogModal } from './components/CustomDialogModal';
import { DashboardView } from './components/DashboardView';
import { KeywordConfigModal } from './components/KeywordConfigModal';
import { PasswordModal } from './components/PasswordModal';
import { ScheduleEventModal } from './components/ScheduleEventModal';
import { SchedulerView } from './components/SchedulerView';
import { SettingsView } from './components/SettingsView';
import { Sidebar } from './components/Sidebar';
import { createFallbackInitialState } from './data/initialState';
import { useTranslations } from './hooks/useTranslations';
import type {
  ActivityLogEntry,
  ActivityStatusKind,
  AppSettings,
  AppStatePayload,
  AppView,
  BackgroundConfig,
  DialogRequest,
  KeywordConfig,
  LanguageCode,
  ScheduleEvent,
  SimulatedProcess,
} from './types';
import {
  buildConfigBackupBundle,
  buildTimerDisplayName,
  formatIsoDate,
  formatTimeDisplay,
  getDisplayAppTitle,
  getTodayIsoDate,
  hashPasswordSha256,
  isProtectedSelfApp,
  matchesKeywords,
  parseConfigBackupBundle,
  pickScheduleColor,
  shouldTimerBlockAppNow,
} from './utils/formatters';

const STORAGE_KEY = 'activity_blocker_state_v2';

function loadLocalState(): AppStatePayload | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return null;
    return JSON.parse(raw) as AppStatePayload;
  } catch {
    return null;
  }
}

function saveLocalState(state: AppStatePayload) {
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
  } catch {
    // ignore quota errors
  }
}

export default function App() {
  const [state, setState] = useState<AppStatePayload>(
    () => loadLocalState() || createFallbackInitialState()
  );
  const [previewSettings, setPreviewSettings] = useState<{
    language?: LanguageCode;
    dark_mode_enabled?: boolean;
  } | null>(null);
  const [currentView, setCurrentView] = useState<AppView>('dashboard');
  const [isAuthenticated, setIsAuthenticated] = useState<boolean>(
    () => !state.settings.password_enabled || !state.settings.hashed_password
  );
  const [authError, setAuthError] = useState<string | null>(null);
  const [settingsDirty, setSettingsDirty] = useState(false);
  const saveSettingsActionRef = useRef<(() => Promise<boolean>) | null>(null);

  const [simulatedProcesses, setSimulatedProcesses] = useState<
    Record<string, SimulatedProcess>
  >({});
  const [isAfk, setIsAfk] = useState(false);
  const lastInteractionRef = useRef<number>(Date.now());
  const sessionStartRef = useRef<string>(
    new Date().toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })
  );
  const lastDailyResetDateRef = useRef<string>('');
  const notifiedThresholdsRef = useRef<Set<string>>(new Set());

  // Modals & Warning Notifications
  const [dialog, setDialog] = useState<DialogRequest | null>(null);
  const [keywordModalTimerId, setKeywordModalTimerId] = useState<string | null>(
    null
  );
  const [scheduleModalState, setScheduleModalState] = useState<{
    isOpen: boolean;
    date?: string;
    startTime?: string;
    endTime?: string;
    existingSchedule?: ScheduleEvent | null;
  }>({ isOpen: false });
  const [passwordActionModal, setPasswordActionModal] = useState<{
    isOpen: boolean;
    title: string;
    prompt: string;
    error: string | null;
    onSuccess: () => void;
  } | null>(null);
  const [warningToasts, setWarningToasts] = useState<
    { id: string; appName: string; minsLeft: number }[]
  >([]);

  const effectiveLanguage =
    previewSettings?.language ?? state.settings.language;
  const effectiveDarkMode =
    previewSettings?.dark_mode_enabled ??
    (state.settings.dark_mode_enabled ?? false);

  const { tc } = useTranslations(effectiveLanguage);

  // Sync dark mode CSS class onto documentElement immediately
  useEffect(() => {
    const root = document.documentElement;
    if (effectiveDarkMode) {
      root.classList.add('dark-theme');
    } else {
      root.classList.remove('dark-theme');
    }
  }, [effectiveDarkMode]);

  // Sync document title cleanly with active localization
  useEffect(() => {
    document.title = tc('window_title', 'Activity Blocker');
  }, [tc]);

  // Sync initial state with server on mount (only if no local override)
  useEffect(() => {
    let cancelled = false;
    fetch('/api/state')
      .then((res) => (res.ok ? res.json() : null))
      .then((serverState: AppStatePayload | null) => {
        if (cancelled || !serverState) return;
        const local = loadLocalState();
        if (!local) {
          setState(serverState);
          setIsAuthenticated(
            !serverState.settings.password_enabled ||
              !serverState.settings.hashed_password
          );
        }
      })
      .catch(() => {
        // fallback already loaded
      });
    return () => {
      cancelled = true;
    };
  }, []);

  // Persist to localStorage and server whenever state changes
  const syncTimerRef = useRef<number | null>(null);
  useEffect(() => {
    saveLocalState(state);
    if (syncTimerRef.current) {
      window.clearTimeout(syncTimerRef.current);
    }
    syncTimerRef.current = window.setTimeout(() => {
      fetch('/api/state', {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(state),
      }).catch(() => {});
    }, 400);
    return () => {
      if (syncTimerRef.current) window.clearTimeout(syncTimerRef.current);
    };
  }, [state]);

  const showAlert = useCallback(
    (
      title: string,
      message: string,
      type: 'info' | 'warning' | 'error' = 'info'
    ) => {
      setDialog({ type, title, message });
    },
    []
  );

  const playNotificationSound = useCallback(() => {
    if (!state.settings.sound_enabled) return;
    try {
      const audio = new Audio('/sounds/notification_sound.mp3');
      audio.volume = 0.6;
      void audio.play().catch(() => {});
    } catch {
      // ignore audio autoplay restrictions
    }
  }, [state.settings.sound_enabled]);

  const appendActivityLog = useCallback(
    (message: string, status?: ActivityStatusKind) => {
      const entry: ActivityLogEntry = {
        id: `${Date.now()}-${Math.random().toString(36).slice(2, 7)}`,
        timestamp: new Date().toLocaleTimeString('en-GB', { hour12: false }),
        message,
        status,
      };
      setState((prev) => ({
        ...prev,
        activityLog: [entry, ...prev.activityLog].slice(0, 200),
      }));
    },
    []
  );

  const pushWarningToast = useCallback(
    (appName: string, minsLeft: number) => {
      const showWidget = state.settings.warning_widget_enabled ?? true;
      if (showWidget) {
        const id = `${Date.now()}-${Math.random()}`;
        setWarningToasts((prev) => [...prev, { id, appName, minsLeft }]);
        window.setTimeout(() => {
          setWarningToasts((prev) => prev.filter((item) => item.id !== id));
        }, 7500);
      }
      playNotificationSound();
      appendActivityLog(
        `${getDisplayAppTitle(appName)} warning: ${minsLeft} min remaining`,
        'warning'
      );
    },
    [
      appendActivityLog,
      playNotificationSound,
      state.settings.warning_widget_enabled,
    ]
  );

  // Track browser user activity for AFK detection
  useEffect(() => {
    const markActive = () => {
      lastInteractionRef.current = Date.now();
      setIsAfk(false);
    };
    window.addEventListener('mousemove', markActive);
    window.addEventListener('keydown', markActive);
    window.addEventListener('mousedown', markActive);
    window.addEventListener('touchstart', markActive);
    return () => {
      window.removeEventListener('mousemove', markActive);
      window.removeEventListener('keydown', markActive);
      window.removeEventListener('mousedown', markActive);
      window.removeEventListener('touchstart', markActive);
    };
  }, []);

  // Main 1-second monitoring loop
  useEffect(() => {
    if (!isAuthenticated) return;

    const interval = window.setInterval(() => {
      const nowMs = Date.now();
      const nowDate = new Date(nowMs);
      const todayIso = getTodayIsoDate();
      const currentTimeStr = `${String(nowDate.getHours()).padStart(2, '0')}:${String(
        nowDate.getMinutes()
      ).padStart(2, '0')}`;

      // Check AFK
      let currentlyAfk = false;
      if (state.settings.afk_enabled) {
        const idleSeconds = (nowMs - lastInteractionRef.current) / 1000;
        currentlyAfk = idleSeconds >= state.settings.afk_timeout;
        setIsAfk(currentlyAfk);
      } else {
        setIsAfk(false);
      }

      // Check Daily Reset
      if (state.settings.daily_reset_enabled) {
        const resetTarget = new Date(nowDate);
        resetTarget.setHours(
          state.settings.daily_reset_hour,
          state.settings.daily_reset_minute,
          0,
          0
        );
        if (
          nowDate >= resetTarget &&
          lastDailyResetDateRef.current !== todayIso &&
          nowDate.getHours() === state.settings.daily_reset_hour &&
          nowDate.getMinutes() === state.settings.daily_reset_minute
        ) {
          lastDailyResetDateRef.current = todayIso;
          notifiedThresholdsRef.current.clear();
          setState((prev) => {
            const nextAppUsage = { ...prev.appUsage };
            for (const k of Object.keys(nextAppUsage)) {
              nextAppUsage[k] = { ...nextAppUsage[k], total_seconds: 0 };
            }
            const nextTimerUsage: typeof prev.timerUsage = {};
            const nowSec = nowMs / 1000;
            for (const k of Object.keys(prev.timerUsage)) {
              nextTimerUsage[k] = { total_seconds: 0, last_update: nowSec };
            }
            const nextTimers = { ...prev.timers };
            for (const k of Object.keys(nextTimers)) {
              nextTimers[k] = { ...nextTimers[k], usage_offset: 0 };
            }
            return {
              ...prev,
              appUsage: nextAppUsage,
              timerUsage: nextTimerUsage,
              timers: nextTimers,
              blockedForToday: {},
            };
          });
          appendActivityLog('Daily usage timers reset automatically.', 'system');
          return;
        }
      }

      const runningApps = Object.keys(simulatedProcesses);
      if (runningApps.length === 0 || currentlyAfk) return;

      // Check schedules
      for (const sched of state.schedules) {
        if (
          sched.date === todayIso &&
          sched.start_time <= currentTimeStr &&
          currentTimeStr < sched.end_time
        ) {
          for (const appName of sched.app_names) {
            if (simulatedProcesses[appName]) {
              setSimulatedProcesses((prev) => {
                const next = { ...prev };
                delete next[appName];
                return next;
              });
              appendActivityLog(
                `Blocked ${appName} via active schedule (${sched.start_time}-${sched.end_time}).`,
                'blocked'
              );
              showAlert(
                tc('app_blocked_title', 'Application blocked'),
                `${appName} (${sched.start_time} - ${sched.end_time})`,
                'warning'
              );
            }
          }
        }
      }

      const newlyBlocked: { timerId: string; app: string; limit: number }[] = [];
      const toCloseApps = new Set<string>();

      setState((prev) => {
        const nextTimerUsage = { ...prev.timerUsage };
        const nextAppUsage = { ...prev.appUsage };
        const nextBlocked = { ...prev.blockedForToday };
        const nowSec = nowMs / 1000;

        for (const appName of runningApps) {
          const prevApp = nextAppUsage[appName] || {
            total_seconds: 0,
            last_used: nowSec,
          };
          nextAppUsage[appName] = {
            total_seconds: prevApp.total_seconds + 1,
            last_used: nowSec,
          };
        }

        for (const timer of Object.values(prev.timers)) {
          const simProc = simulatedProcesses[timer.app];
          if (!simProc) continue;

          const kwConfig = prev.keywordConfigs.timers[timer.id];
          const bgConfig = prev.backgroundConfigs.timers[timer.id];

          if (nextBlocked[timer.id] === todayIso) {
            if (shouldTimerBlockAppNow(kwConfig, simProc.windowTitle)) {
              toCloseApps.add(timer.app);
            }
            continue;
          }

          const kwOk = matchesKeywords(kwConfig, simProc.windowTitle);
          const bgOk = Boolean(bgConfig?.enabled) || simProc.isForeground;
          if (!kwOk || !bgOk) continue;

          const curUsage = nextTimerUsage[timer.id]?.total_seconds ?? 0;
          const updatedTotal = curUsage + 1;
          nextTimerUsage[timer.id] = {
            total_seconds: updatedTotal,
            last_update: nowSec,
          };

          const usageTowardsLimit = Math.max(
            0,
            updatedTotal - (timer.usage_offset || 0)
          );
          const remainingSec = timer.limit - usageTowardsLimit;

          if (prev.settings.notifications_enabled && remainingSec > 0) {
            for (const warnMin of prev.settings.notification_times) {
              const warnSec = warnMin * 60;
              const notifyKey = `${timer.id}:${warnMin}:${todayIso}`;
              if (
                remainingSec <= warnSec &&
                !notifiedThresholdsRef.current.has(notifyKey)
              ) {
                notifiedThresholdsRef.current.add(notifyKey);
                const minsLeft = Math.max(1, Math.ceil(remainingSec / 60));
                pushWarningToast(timer.app, minsLeft);
              }
            }
          }

          if (usageTowardsLimit >= timer.limit) {
            nextBlocked[timer.id] = todayIso;
            newlyBlocked.push({
              timerId: timer.id,
              app: timer.app,
              limit: timer.limit,
            });
            if (shouldTimerBlockAppNow(kwConfig, simProc.windowTitle)) {
              toCloseApps.add(timer.app);
            }
          }
        }

        return {
          ...prev,
          timerUsage: nextTimerUsage,
          appUsage: nextAppUsage,
          blockedForToday: nextBlocked,
        };
      });

      if (toCloseApps.size > 0) {
        setSimulatedProcesses((prev) => {
          const next = { ...prev };
          toCloseApps.forEach((appName) => {
            delete next[appName];
          });
          return next;
        });
      }

      if (newlyBlocked.length > 0) {
        for (const item of newlyBlocked) {
          const limitStr = formatTimeDisplay(item.limit);
          appendActivityLog(
            `Blocked ${item.app} after reaching limit of ${limitStr}.`,
            'blocked'
          );
          playNotificationSound();
          showAlert(
            tc('app_blocked_title', 'Application blocked'),
            tc(
              'app_blocked_message',
              `${item.app} reached its daily limit of ${limitStr}.`,
              { app_name: item.app, limit: limitStr }
            ),
            'warning'
          );
        }
      }
    }, 1000);

    return () => window.clearInterval(interval);
  }, [
    isAuthenticated,
    simulatedProcesses,
    state.settings.afk_enabled,
    state.settings.afk_timeout,
    state.settings.daily_reset_enabled,
    state.settings.daily_reset_hour,
    state.settings.daily_reset_minute,
    state.schedules,
    appendActivityLog,
    playNotificationSound,
    pushWarningToast,
    showAlert,
    tc,
  ]);

  const handleGlobalAuthSubmit = async (password: string) => {
    const hash = await hashPasswordSha256(password);
    if (hash === state.settings.hashed_password) {
      setAuthError(null);
      setIsAuthenticated(true);
    } else {
      setAuthError(
        tc('unlock_incorrect_password', 'Incorrect password. Please try again.')
      );
    }
  };

  const handleNavigate = (target: AppView) => {
    if (target === currentView) return;
    if (currentView === 'settings' && settingsDirty) {
      setDialog({
        type: 'confirm',
        title: tc('unsaved_changes_header', 'Save your changes?'),
        message: tc(
          'unsaved_changes_body',
          'Settings have changed since the last save. Would you like to save them before leaving?'
        ),
        cancelLabel: tc('unsaved_keep_editing', 'Keep editing'),
        secondaryLabel: tc('unsaved_discard', 'Discard'),
        confirmLabel: tc('unsaved_save_leave', 'Save and leave'),
        onCancel: () => {
          // Stay on Settings
        },
        onSecondary: () => {
          setPreviewSettings(null);
          setSettingsDirty(false);
          setCurrentView(target);
        },
        onConfirm: () => {
          void (async () => {
            const ok = saveSettingsActionRef.current
              ? await saveSettingsActionRef.current()
              : true;
            if (ok) {
              setPreviewSettings(null);
              setSettingsDirty(false);
              setCurrentView(target);
            }
          })();
        },
      });
      return;
    }
    setCurrentView(target);
  };

  const handleSetLimit = (
    appName: string,
    hoursStr: string,
    minutesStr: string,
    secondsStr: string,
    keepUsage: boolean
  ): boolean => {
    if (!appName) {
      showAlert(
        tc('error_title', 'Error'),
        tc(
          'dashboard_err_select_app',
          'Please select or browse for an application first.'
        ),
        'error'
      );
      return false;
    }
    if (isProtectedSelfApp(appName)) {
      showAlert(
        tc('error_title', 'Error'),
        tc(
          'dashboard_err_self_app',
          `Cannot set time limits on Activity Blocker itself (${appName}).`,
          { app_name: appName }
        ),
        'error'
      );
      return false;
    }

    if (
      !/^\d+$/.test(hoursStr) ||
      !/^\d+$/.test(minutesStr) ||
      !/^\d+$/.test(secondsStr)
    ) {
      showAlert(
        tc('error_invalid_input_title', 'Invalid duration'),
        tc(
          'error_time_limit_format',
          'Hours, minutes, and seconds must be numbers.'
        ),
        'error'
      );
      return false;
    }

    const h = parseInt(hoursStr, 10);
    const m = parseInt(minutesStr, 10);
    const s = parseInt(secondsStr, 10);

    if (h < 0 || m < 0 || s < 0 || m >= 60 || s >= 60) {
      showAlert(
        tc('error_invalid_input_title', 'Invalid duration'),
        tc(
          'dashboard_err_min_sec',
          'Minutes and seconds must be between 0 and 59.'
        ),
        'error'
      );
      return false;
    }
    if (h + m + s === 0) {
      showAlert(
        tc('error_invalid_input_title', 'Invalid duration'),
        tc(
          'dashboard_err_positive',
          'Please set a daily limit of at least 1 second.'
        ),
        'error'
      );
      return false;
    }

    const totalSeconds = h * 3600 + m * 60 + s;
    const timerId = crypto.randomUUID ? crypto.randomUUID() : `t-${Date.now()}`;
    const prevUsage = keepUsage
      ? state.appUsage[appName]?.total_seconds || 0
      : 0;
    const nowSec = Date.now() / 1000;

    setState((prev) => ({
      ...prev,
      timers: {
        ...prev.timers,
        [timerId]: {
          id: timerId,
          app: appName,
          limit: totalSeconds,
          usage_offset: 0,
          name: `${getDisplayAppTitle(appName)} tracker`,
        },
      },
      timerUsage: {
        ...prev.timerUsage,
        [timerId]: { total_seconds: prevUsage, last_update: nowSec },
      },
      appUsage: {
        ...prev.appUsage,
        [appName]: prev.appUsage[appName] || {
          total_seconds: 0,
          last_used: nowSec,
        },
      },
    }));

    appendActivityLog(
      `${getDisplayAppTitle(appName)} daily limit set to ${formatTimeDisplay(totalSeconds)}`,
      'settings'
    );
    return true;
  };

  const handleRemoveTimer = (timerId: string) => {
    const timer = state.timers[timerId];
    if (!timer) return;
    setState((prev) => {
      const nextTimers = { ...prev.timers };
      delete nextTimers[timerId];
      const nextTimerUsage = { ...prev.timerUsage };
      delete nextTimerUsage[timerId];
      const nextBlocked = { ...prev.blockedForToday };
      delete nextBlocked[timerId];
      const nextKwTimers = { ...prev.keywordConfigs.timers };
      delete nextKwTimers[timerId];
      const nextBgTimers = { ...prev.backgroundConfigs.timers };
      delete nextBgTimers[timerId];
      return {
        ...prev,
        timers: nextTimers,
        timerUsage: nextTimerUsage,
        blockedForToday: nextBlocked,
        keywordConfigs: { ...prev.keywordConfigs, timers: nextKwTimers },
        backgroundConfigs: { ...prev.backgroundConfigs, timers: nextBgTimers },
      };
    });
    appendActivityLog(
      `Removed daily limit for ${getDisplayAppTitle(timer.app)}`,
      'settings'
    );
  };

  const handleSaveKeywordConfig = (
    timerId: string,
    kwConfig: KeywordConfig,
    bgConfig: BackgroundConfig
  ) => {
    const timer = state.timers[timerId];
    if (!timer) return;
    const updatedName = buildTimerDisplayName(timer.app, kwConfig, bgConfig);

    setState((prev) => ({
      ...prev,
      timers: {
        ...prev.timers,
        [timerId]: { ...prev.timers[timerId], name: updatedName },
      },
      keywordConfigs: {
        ...prev.keywordConfigs,
        timers: {
          ...prev.keywordConfigs.timers,
          [timerId]: kwConfig,
        },
      },
      backgroundConfigs: {
        ...prev.backgroundConfigs,
        timers: {
          ...prev.backgroundConfigs.timers,
          [timerId]: bgConfig,
        },
      },
    }));

    setKeywordModalTimerId(null);
    appendActivityLog(
      `Keyword rules updated for ${getDisplayAppTitle(timer.app)}`,
      'settings'
    );
  };

  const handleSaveSchedule = (payload: {
    appNames: string[];
    date: string;
    startTime: string;
    endTime: string;
    isRecurring: boolean;
    repeatEveryday: boolean;
    repeatDays: number[];
    existingSchedule?: ScheduleEvent | null;
  }) => {
    const color = pickScheduleColor(payload.appNames).bg;

    if (payload.existingSchedule) {
      const updated: ScheduleEvent = {
        ...payload.existingSchedule,
        app_names: payload.appNames,
        date: payload.date,
        start_time: payload.startTime,
        end_time: payload.endTime,
        color: payload.existingSchedule.color || color,
      };
      setState((prev) => ({
        ...prev,
        schedules: prev.schedules.map((s) =>
          s.id === updated.id ? updated : s
        ),
      }));
      appendActivityLog(
        `Updated schedule for ${payload.appNames.join(', ')} (${payload.date} ${payload.startTime}-${payload.endTime})`,
        'settings'
      );
    } else if (payload.isRecurring) {
      const groupId = crypto.randomUUID
        ? crypto.randomUUID()
        : `rec-${Date.now()}`;
      const baseDate = new Date(`${payload.date}T00:00:00`);
      const targetDays = payload.repeatEveryday
        ? [0, 1, 2, 3, 4, 5, 6]
        : payload.repeatDays;

      const generated: ScheduleEvent[] = [];
      for (let offset = 0; offset < 28; offset++) {
        const d = new Date(baseDate);
        d.setDate(baseDate.getDate() + offset);
        const jsDay = d.getDay();
        const pyWeekday = jsDay === 0 ? 6 : jsDay - 1;
        if (targetDays.includes(pyWeekday)) {
          generated.push({
            id: `${groupId}-${offset}`,
            app_names: payload.appNames,
            date: formatIsoDate(d),
            start_time: payload.startTime,
            end_time: payload.endTime,
            is_recurring: true,
            recurring_group_id: groupId,
            color,
          });
        }
      }

      setState((prev) => ({
        ...prev,
        schedules: [...prev.schedules, ...generated],
      }));
      appendActivityLog(
        `Created recurring schedule for ${payload.appNames.join(', ')} (${generated.length} blocks)`,
        'settings'
      );
    } else {
      const newEvent: ScheduleEvent = {
        id: crypto.randomUUID ? crypto.randomUUID() : `sched-${Date.now()}`,
        app_names: payload.appNames,
        date: payload.date,
        start_time: payload.startTime,
        end_time: payload.endTime,
        is_recurring: false,
        color,
      };
      setState((prev) => ({
        ...prev,
        schedules: [...prev.schedules, newEvent],
      }));
      appendActivityLog(
        `Created schedule for ${payload.appNames.join(', ')} (${payload.startTime}-${payload.endTime})`,
        'settings'
      );
    }
    setScheduleModalState({ isOpen: false });
  };

  const handleDeleteSchedule = (
    schedule: ScheduleEvent,
    scope: 'single' | 'all'
  ) => {
    setState((prev) => ({
      ...prev,
      schedules: prev.schedules.filter((s) => {
        if (scope === 'all' && schedule.recurring_group_id) {
          return s.recurring_group_id !== schedule.recurring_group_id;
        }
        return s.id !== schedule.id;
      }),
    }));
    setScheduleModalState({ isOpen: false });
    appendActivityLog(
      `Deleted schedule for ${schedule.app_names.join(', ')}`,
      'settings'
    );
  };

  const handleToggleSimulateProcess = (appName: string, windowTitle?: string) => {
    setSimulatedProcesses((prev) => {
      const next = { ...prev };
      if (next[appName]) {
        delete next[appName];
        appendActivityLog(
          `${getDisplayAppTitle(appName)} monitoring paused`,
          'monitoring'
        );
      } else {
        const kw = Object.values(state.timers)
          .filter((tm) => tm.app === appName)
          .map((tm) => state.keywordConfigs.timers[tm.id]?.keywords?.[0])
          .find(Boolean);
        const defaultTitle = windowTitle || (kw ? `${kw} - ${appName}` : appName);
        next[appName] = {
          app: appName,
          windowTitle: defaultTitle,
          isForeground: true,
        };
        appendActivityLog(
          `${getDisplayAppTitle(appName)} monitoring started`,
          'monitoring'
        );
      }
      return next;
    });
  };

  const handleUpdateSimulatedTitle = (appName: string, title: string) => {
    setSimulatedProcesses((prev) => {
      if (!prev[appName]) return prev;
      return {
        ...prev,
        [appName]: { ...prev[appName], windowTitle: title },
      };
    });
  };

  const handleClearActivities = () => {
    if (state.activityLog.length === 0) return;
    setDialog({
      type: 'confirm',
      title: tc('clear_activities_title', 'Clear activity log?'),
      message: tc(
        'clear_activities_prompt',
        `Are you sure you want to clear all ${state.activityLog.length} entries?`,
        { activity_count: state.activityLog.length }
      ),
      confirmLabel: tc('activities_clear_log', 'Clear log'),
      cancelLabel: tc('cancel_button', 'Cancel'),
      onConfirm: () => {
        setState((prev) => ({ ...prev, activityLog: [] }));
      },
    });
  };

  const handleExportConfiguration = () => {
    const bundle = buildConfigBackupBundle(state);
    const json = JSON.stringify(bundle, null, 2);
    const blob = new Blob([json], { type: 'application/json;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = `activityblocker_config_${new Date().toISOString().slice(0, 10)}.json`;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    URL.revokeObjectURL(url);

    appendActivityLog('Configuration exported to JSON backup.', 'settings');
    showAlert(
      tc('backup_card_title', 'Configuration backup & transfer'),
      tc('backup_export_success', 'Configuration exported successfully.'),
      'info'
    );
  };

  const handleImportConfiguration = (rawJson: string) => {
    try {
      const imported = parseConfigBackupBundle(rawJson, state.settings);
      notifiedThresholdsRef.current.clear();
      setPreviewSettings(null);
      setSettingsDirty(false);
      setState((prev) => {
        const nowSec = Date.now() / 1000;
        const nextAppUsage = { ...prev.appUsage };
        const nextTimerUsage: typeof prev.timerUsage = {};
        for (const [id, tm] of Object.entries(imported.timers)) {
          nextTimerUsage[id] = { total_seconds: 0, last_update: nowSec };
          if (!nextAppUsage[tm.app]) {
            nextAppUsage[tm.app] = { total_seconds: 0, last_used: nowSec };
          }
        }
        return {
          ...prev,
          settings: imported.settings,
          timers: imported.timers,
          keywordConfigs: imported.keywordConfigs,
          backgroundConfigs: imported.backgroundConfigs,
          schedules: imported.schedules,
          timerUsage: nextTimerUsage,
          appUsage: nextAppUsage,
          blockedForToday: {},
        };
      });
      appendActivityLog('Configuration imported and applied.', 'settings');
      showAlert(
        tc('backup_card_title', 'Configuration backup & transfer'),
        tc(
          'backup_import_success',
          'Configuration imported and applied successfully.'
        ),
        'info'
      );
    } catch (err) {
      const msg = err instanceof Error ? err.message : 'Invalid file';
      showAlert(
        tc('error_title', 'Error'),
        tc(
          'backup_import_failed',
          `Could not import configuration: ${msg}`,
          { error: msg }
        ),
        'error'
      );
    }
  };

  const trackedAppNames = useMemo(
    () =>
      Object.entries(state.appUsage)
        .sort((a, b) => (b[1].last_used || 0) - (a[1].last_used || 0))
        .map(([name]) => name),
    [state.appUsage]
  );

  const activeKeywordTimer = keywordModalTimerId
    ? state.timers[keywordModalTimerId]
    : null;

  return (
    <div className="h-screen w-screen overflow-hidden bg-white text-[#182230] flex">
      {/* Global Password Lock Screen */}
      {!isAuthenticated && (
        <PasswordModal
          isOpen={true}
          title={tc('unlock_title_default', 'Unlock ActivityBlocker')}
          prompt={tc(
            'unlock_prompt_launch',
            'Enter your password to access ActivityBlocker.'
          )}
          allowCancel={false}
          errorMessage={authError}
          onSubmit={handleGlobalAuthSubmit}
          tc={tc}
        />
      )}

      {/* Left Sidebar Navigation */}
      <Sidebar
        currentView={currentView}
        onNavigate={handleNavigate}
        isAfk={isAfk}
        tc={tc}
      />

      {/* Main Page Workspace */}
      <main className="flex-1 min-w-0 h-full bg-white px-7 py-6 overflow-hidden flex flex-col">
        {currentView === 'dashboard' && (
          <DashboardView
            timers={state.timers}
            timerUsage={state.timerUsage}
            appUsage={state.appUsage}
            blockedForToday={state.blockedForToday}
            keywordConfigs={state.keywordConfigs.timers}
            backgroundConfigs={state.backgroundConfigs.timers}
            includePreviousUsage={state.settings.include_previous_usage}
            simulatedProcesses={simulatedProcesses}
            onToggleSimulateProcess={(app) => handleToggleSimulateProcess(app)}
            onUpdateSimulatedTitle={handleUpdateSimulatedTitle}
            onToggleIncludePreviousUsage={(val) =>
              setState((prev) => ({
                ...prev,
                settings: { ...prev.settings, include_previous_usage: val },
              }))
            }
            onSetLimit={handleSetLimit}
            onRemoveTimer={handleRemoveTimer}
            onOpenKeywordConfig={(timerId) => setKeywordModalTimerId(timerId)}
            onAddCustomApp={(appName) => {
              const nowSec = Date.now() / 1000;
              setState((prev) => ({
                ...prev,
                appUsage: {
                  ...prev.appUsage,
                  [appName]: prev.appUsage[appName] || {
                    total_seconds: 0,
                    last_used: nowSec,
                  },
                },
              }));
            }}
            tc={tc}
          />
        )}

        {currentView === 'scheduler' && (
          <SchedulerView
            schedules={state.schedules}
            onCreateSlotClick={(date, startTime, endTime) =>
              setScheduleModalState({
                isOpen: true,
                date,
                startTime,
                endTime,
                existingSchedule: null,
              })
            }
            onEditScheduleClick={(schedule) =>
              setScheduleModalState({
                isOpen: true,
                existingSchedule: schedule,
              })
            }
            tc={tc}
          />
        )}

        {currentView === 'activities' && (
          <ActivitiesView
            activityLog={state.activityLog}
            sessionStartTime={sessionStartRef.current}
            trackedApps={trackedAppNames}
            simulatedProcesses={simulatedProcesses}
            onToggleSimulateProcess={handleToggleSimulateProcess}
            onClearAll={handleClearActivities}
            onRefresh={() =>
              appendActivityLog('Activity monitor refreshed.', 'monitoring')
            }
            onShowAlert={showAlert}
            tc={tc}
          />
        )}

        {currentView === 'settings' && (
          <SettingsView
            settings={state.settings}
            onSaveSettings={(newSettings: Partial<AppSettings>) => {
              setPreviewSettings(null);
              setState((prev) => ({
                ...prev,
                settings: { ...prev.settings, ...newSettings },
              }));
              appendActivityLog('Application settings updated.', 'settings');
            }}
            onPreviewSettings={(partial) => setPreviewSettings(partial)}
            onExportConfiguration={handleExportConfiguration}
            onImportConfiguration={handleImportConfiguration}
            onDirtyChange={setSettingsDirty}
            saveActionRef={saveSettingsActionRef}
            onShowAlert={showAlert}
            onRequestPassword={(title, prompt, onSuccess) =>
              setPasswordActionModal({
                isOpen: true,
                title,
                prompt,
                error: null,
                onSuccess,
              })
            }
            tc={tc}
          />
        )}

        {currentView === 'about' && <AboutView tc={tc} />}
      </main>

      {/* Time-Limit Warning Toast (Click anywhere on toast to dismiss) */}
      {warningToasts.length > 0 && (
        <div className="fixed bottom-5 right-5 z-40 space-y-3 w-[380px] max-w-[calc(100vw-2.5rem)]">
          {warningToasts.map((toast) => {
            const unit =
              toast.minsLeft === 1
                ? tc('minute_singular', 'minute')
                : tc('minute_plural', 'minutes');
            const headline = tc(
              'warning_window_headline_fmt',
              `${getDisplayAppTitle(toast.appName)} will be blocked in ${toast.minsLeft} ${unit}.`,
              {
                app_name: getDisplayAppTitle(toast.appName),
                minutes: toast.minsLeft,
                unit,
              }
            );
            return (
              <button
                key={toast.id}
                type="button"
                onClick={() =>
                  setWarningToasts((prev) =>
                    prev.filter((item) => item.id !== toast.id)
                  )
                }
                className="relative w-full text-left bg-white border border-[#D0D5DD] rounded-[12px] shadow-2xl overflow-hidden cursor-pointer hover:border-[#98A2B3] transition-colors"
              >
                <span className="absolute left-0 top-0 bottom-0 w-[7px] bg-[#B7791F]" />
                <div className="pl-6 pr-5 pt-4 pb-3 flex items-start gap-3.5">
                  <div className="w-[34px] h-[34px] rounded-full bg-[#FFFAEB] text-[#B7791F] text-[18px] font-bold flex items-center justify-center shrink-0 mt-0.5">
                    !
                  </div>
                  <div className="min-w-0">
                    <div className="text-[17px] font-bold text-[#182230]">
                      {tc('warning_window_title', 'Time limit warning')}
                    </div>
                    <div className="text-[14px] font-medium text-[#344054] mt-1">
                      {headline}
                    </div>
                    <div className="text-[12px] text-[#667085] mt-1">
                      {tc(
                        'warning_window_subtitle',
                        'Save your session before the limit is reached.'
                      )}
                    </div>
                  </div>
                </div>
                <div className="ml-6 mr-5 py-2.5 border-t border-[#E4E7EC] flex items-center justify-between text-[11px]">
                  <span className="font-medium text-[#98A2B3]">
                    ActivityBlocker
                  </span>
                  <span className="font-medium text-[#667085]">
                    {tc('warning_window_dismiss', 'Click anywhere to dismiss')}
                  </span>
                </div>
              </button>
            );
          })}
        </div>
      )}

      {/* Keyword Configuration Modal */}
      {activeKeywordTimer && (
        <KeywordConfigModal
          isOpen={Boolean(keywordModalTimerId)}
          appName={activeKeywordTimer.app}
          initialKeywordConfig={
            state.keywordConfigs.timers[activeKeywordTimer.id] || {
              keywords: [],
              case_sensitive: false,
              block_mode: 'full_app',
              enabled: false,
              reverse_keywords: false,
            }
          }
          initialBackgroundConfig={
            state.backgroundConfigs.timers[activeKeywordTimer.id] || {
              enabled: false,
            }
          }
          onClose={() => setKeywordModalTimerId(null)}
          onSave={(kw, bg) =>
            handleSaveKeywordConfig(activeKeywordTimer.id, kw, bg)
          }
          onShowAlert={showAlert}
          tc={tc}
        />
      )}

      {/* Schedule Event Modal */}
      <ScheduleEventModal
        isOpen={scheduleModalState.isOpen}
        trackedApps={trackedAppNames}
        prefilledDate={scheduleModalState.date}
        prefilledStartTime={scheduleModalState.startTime}
        prefilledEndTime={scheduleModalState.endTime}
        existingSchedule={scheduleModalState.existingSchedule}
        onClose={() => setScheduleModalState({ isOpen: false })}
        onSave={handleSaveSchedule}
        onDelete={handleDeleteSchedule}
        onShowAlert={showAlert}
        tc={tc}
      />

      {/* Action Password Verification Modal */}
      {passwordActionModal && (
        <PasswordModal
          isOpen={passwordActionModal.isOpen}
          title={passwordActionModal.title}
          prompt={passwordActionModal.prompt}
          errorMessage={passwordActionModal.error}
          onCancel={() => setPasswordActionModal(null)}
          onSubmit={async (pw) => {
            const hash = await hashPasswordSha256(pw);
            if (hash === state.settings.hashed_password) {
              const cb = passwordActionModal.onSuccess;
              setPasswordActionModal(null);
              cb();
            } else {
              setPasswordActionModal((prev) =>
                prev
                  ? {
                      ...prev,
                      error: tc(
                        'unlock_incorrect_password',
                        'Incorrect password. Please try again.'
                      ),
                    }
                  : null
              );
            }
          }}
          tc={tc}
        />
      )}

      {/* Alert / Confirm Dialog */}
      <CustomDialogModal
        dialog={dialog}
        onClose={() => setDialog(null)}
        tc={tc}
      />
    </div>
  );
}
