import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { AboutView } from './components/AboutView';
import { ActiveLimitModal, type ActiveLimitSavePayload } from './components/ActiveLimitModal';
import { ActivitiesView } from './components/ActivitiesView';
import { BackupTransferModal } from './components/BackupTransferModal';
import { CustomDialogModal } from './components/CustomDialogModal';
import { DashboardView } from './components/DashboardView';
import { FaqView } from './components/FaqView';
import { GroupEditorModal } from './components/GroupEditorModal';
import { LogsFolderModal, type DiagnosticLogFileInfo } from './components/LogsFolderModal';
import { PasswordModal } from './components/PasswordModal';
import { ScheduleEventModal } from './components/ScheduleEventModal';
import { SchedulerView } from './components/SchedulerView';
import { SettingsView } from './components/SettingsView';
import { Sidebar } from './components/Sidebar';
import { StatisticsView } from './components/StatisticsView';
import { createFallbackInitialState } from './data/initialState';
import { useTranslations } from './hooks/useTranslations';
import type {
  ActiveLimitEditorDraft,
  ActivityLogEntry,
  ActivityStatusKind,
  AppGroup,
  AppSettings,
  AppStatePayload,
  AppView,
  BackupImportMode,
  BackupInspectionSummary,
  BackupSectionSelection,
  BackgroundConfig,
  DailyUsageSnapshot,
  DialogRequest,
  KeywordConfig,
  ScheduleEvent,
  ScheduleRuleMode,
  SimulatedProcess,
  TimerScheduleType,
} from './types';
import {
  buildTimerDisplayName,
  classifyAppCategory,
  extractWebsiteFromTitle,
  formatIsoDate,
  formatTimeDisplay,
  getDisplayAppTitle,
  getTodayIsoDate,
  hashPasswordSha256,
  isProtectedSelfApp,
  isTimerActiveOnDate,
  matchesKeywords,
  pickScheduleColor,
  shouldTimerBlockAppNow,
} from './utils/formatters';
import {
  applySelectiveBackupImport,
  buildSelectiveBackupPackage,
  calculatePreviousUsageSeconds,
  computeDailyResetBaselineOnSettingsChange,
  doesScheduleFullBlockMatchProcess,
  evaluateDailyResetCheck,
  evaluateEnforcement,
  getTimerTargetLabel,
  hasActiveKeywordFilter,
  inspectConfigBackupPackage,
  normalizeAppKey,
  removeGroupCleanly,
  resolveScheduleTargetRules,
  shouldIncrementTimerOnTick,
  type DailyResetBaseline,
} from './utils/ruleEngine';

const STORAGE_KEY = 'timefence_state_v1';
const LAST_RESET_DATE_STORAGE_KEY = 'timefence_last_reset_v1';
const LAST_RESET_AT_STORAGE_KEY = 'timefence_last_reset_at_v1';

function loadDailyResetBaseline(): DailyResetBaseline {
  try {
    return {
      lastResetAtIso: localStorage.getItem(LAST_RESET_AT_STORAGE_KEY),
      lastResetDate: localStorage.getItem(LAST_RESET_DATE_STORAGE_KEY),
    };
  } catch {
    return { lastResetAtIso: null, lastResetDate: null };
  }
}

function saveDailyResetBaseline(baseline: DailyResetBaseline) {
  try {
    if (baseline.lastResetAtIso) {
      localStorage.setItem(LAST_RESET_AT_STORAGE_KEY, baseline.lastResetAtIso);
    }
    if (baseline.lastResetDate) {
      localStorage.setItem(LAST_RESET_DATE_STORAGE_KEY, baseline.lastResetDate);
    }
  } catch {
    // ignore storage quota errors
  }
}

function loadLocalState(): AppStatePayload | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as AppStatePayload;
    if (parsed && parsed.settings) {
      if (parsed.settings.dark_mode_enabled === undefined) {
        parsed.settings.dark_mode_enabled = false;
      }
      if (parsed.settings.warning_widget_enabled === undefined) {
        parsed.settings.warning_widget_enabled = true;
      }
    }
    if (parsed && !parsed.dailyHistory) {
      parsed.dailyHistory = createFallbackInitialState().dailyHistory;
    }
    if (parsed && !parsed.groups) {
      parsed.groups = createFallbackInitialState().groups || {};
    }
    if (parsed && parsed.reverse_blocking_paused === undefined) {
      parsed.reverse_blocking_paused = false;
    }
    return parsed;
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
  const lastDailyResetBaselineRef = useRef<DailyResetBaseline>(loadDailyResetBaseline());
  const notifiedThresholdsRef = useRef<Set<string>>(new Set());
  const delayGraceUntilRef = useRef<Record<string, number>>({});
  const lastSoundPlayedMsRef = useRef<number>(0);

  const [dialog, setDialog] = useState<DialogRequest | null>(null);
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
  const [activeLimitDraft, setActiveLimitDraft] =
    useState<ActiveLimitEditorDraft | null>(null);
  const [groupModalState, setGroupModalState] = useState<{
    isOpen: boolean;
    existingGroup: AppGroup | null;
  }>({ isOpen: false, existingGroup: null });
  const [backupModalState, setBackupModalState] = useState<{
    mode: 'export' | 'import' | null;
    inspection: BackupInspectionSummary | null;
  }>({ mode: null, inspection: null });
  const [logsModalState, setLogsModalState] = useState<{
    isOpen: boolean;
    directory: string;
    files: DiagnosticLogFileInfo[];
  }>({ isOpen: false, directory: '', files: [] });
  const [warningToasts, setWarningToasts] = useState<
    { id: string; appName: string; message: string; subtitle: string }[]
  >([]);

  const { tClean } = useTranslations(state.settings.language);

  // Apply Dark/Light theme synchronously to <html>
  useEffect(() => {
    const mode = state.settings.dark_mode_enabled ? 'dark' : 'light';
    document.documentElement.setAttribute('data-theme', mode);
  }, [state.settings.dark_mode_enabled]);

  // Keep window title localized
  useEffect(() => {
    document.title = tClean('window_title') || 'TimeFence';
  }, [tClean]);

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
      .catch(() => {});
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
    }, 300);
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
    const now = Date.now();
    if (now - lastSoundPlayedMsRef.current < 1500) return;
    lastSoundPlayedMsRef.current = now;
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
    (appName: string, message: string) => {
      if (
        state.settings.notifications_enabled &&
        state.settings.warning_widget_enabled
      ) {
        const id = `${Date.now()}-${Math.random()}`;
        const subtitle = tClean('warning_toast_subtitle');
        setWarningToasts((prev) => [...prev, { id, appName, message, subtitle }]);
        window.setTimeout(() => {
          setWarningToasts((prev) => prev.filter((item) => item.id !== id));
        }, 7500);
      }
      if (state.settings.notifications_enabled) {
        playNotificationSound();
      }
      appendActivityLog(`${getDisplayAppTitle(appName)} warning: ${message}`, 'warning');
    },
    [
      appendActivityLog,
      playNotificationSound,
      state.settings.notifications_enabled,
      state.settings.warning_widget_enabled,
      tClean,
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
      const resetCheck = evaluateDailyResetCheck({
        state,
        baseline: lastDailyResetBaselineRef.current,
        nowDate,
      });
      if (resetCheck.outcome === 'baseline_initialized') {
        lastDailyResetBaselineRef.current = resetCheck.nextBaseline;
        saveDailyResetBaseline(resetCheck.nextBaseline);
      } else if (resetCheck.outcome === 'reset_applied' && resetCheck.nextState) {
        lastDailyResetBaselineRef.current = resetCheck.nextBaseline;
        saveDailyResetBaseline(resetCheck.nextBaseline);
        notifiedThresholdsRef.current.clear();
        delayGraceUntilRef.current = {};
        const resetAtNow = resetCheck.nextState;
        setState((prev) => {
          const resetNow = evaluateDailyResetCheck({
            state: prev,
            baseline: {
              lastResetAtIso: null,
              lastResetDate: '1970-01-01',
            },
            nowDate,
          });
          return resetNow.nextState || resetAtNow;
        });
        appendActivityLog('Daily usage timers reset automatically.', 'system');
        return;
      }

      const runningApps = Object.keys(simulatedProcesses);
      if (runningApps.length === 0 || currentlyAfk) return;

      const enforcement = evaluateEnforcement({
        runningProcesses: simulatedProcesses,
        state,
        nowDate,
        todayIso,
        currentTimeStr,
      });

      const newlyBlocked: { timerId: string; app: string; limit: number; reverse: boolean }[] = [];
      const toCloseApps = new Set<string>(enforcement.blockedApps);
      const pendingScheduledBlocks: string[] = [];

      const activeFullSchedSet = new Set<string>();
      for (const sched of state.schedules) {
        if (
          !sched.reverse_mode &&
          (sched.rule_mode || 'full_block') === 'full_block' &&
          sched.date === todayIso &&
          sched.start_time <= currentTimeStr &&
          currentTimeStr < sched.end_time
        ) {
          for (const target of resolveScheduleTargetRules(sched, state.groups)) {
            if (isProtectedSelfApp(target.appName)) continue;
            const targetNorm = normalizeAppKey(target.appName);
            const runningKey = runningApps.find(
              (r) => normalizeAppKey(r) === targetNorm
            );
            if (!hasActiveKeywordFilter(target.keywordRule)) {
              activeFullSchedSet.add(runningKey || target.appName);
            } else if (
              runningKey &&
              doesScheduleFullBlockMatchProcess(
                target.keywordRule,
                simulatedProcesses[runningKey]
              )
            ) {
              activeFullSchedSet.add(runningKey);
            }
          }
        }
      }

      setState((prev) => {
        const nextTimerUsage = { ...prev.timerUsage };
        const nextAppUsage = { ...prev.appUsage };
        const nextBlocked = { ...prev.blockedForToday };
        const nextSchedLimitUsage = { ...(prev.scheduleLimitUsage || {}) };
        const nextDailyHistory: Record<string, DailyUsageSnapshot> = {
          ...(prev.dailyHistory || {}),
        };
        const existingSnap = nextDailyHistory[todayIso];
        const nextSnap: DailyUsageSnapshot = existingSnap
          ? {
              date: todayIso,
              total_seconds: existingSnap.total_seconds || 0,
              hourly_seconds: Array.isArray(existingSnap.hourly_seconds)
                ? [...existingSnap.hourly_seconds]
                : Array<number>(24).fill(0),
              apps: { ...(existingSnap.apps || {}) },
              websites: { ...(existingSnap.websites || {}) },
            }
          : {
              date: todayIso,
              total_seconds: 0,
              hourly_seconds: Array<number>(24).fill(0),
              apps: {},
              websites: {},
            };
        const currentHour = nowDate.getHours();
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

          const simProc = simulatedProcesses[appName];
          const prevAppStat = nextSnap.apps[appName];
          nextSnap.apps[appName] = {
            app: appName,
            category: prevAppStat?.category || classifyAppCategory(appName),
            seconds: (prevAppStat?.seconds || 0) + 1,
            last_title: simProc?.windowTitle || prevAppStat?.last_title,
          };
          nextSnap.total_seconds += 1;
          nextSnap.hourly_seconds[currentHour] =
            (nextSnap.hourly_seconds[currentHour] || 0) + 1;

          const extractedSite = extractWebsiteFromTitle(
            appName,
            simProc?.windowTitle
          );
          if (extractedSite) {
            const siteKey = extractedSite.toLowerCase();
            const prevSiteStat = nextSnap.websites[siteKey];
            nextSnap.websites[siteKey] = {
              site: extractedSite,
              browser: appName,
              seconds: (prevSiteStat?.seconds || 0) + 1,
              last_title: simProc?.windowTitle || prevSiteStat?.last_title,
            };
          }
        }
        nextDailyHistory[todayIso] = nextSnap;

        // Scheduled time-limit blocks (apps & groups; keyword-aware; non-reverse only)
        const explicitlyBlockedApps = new Set<string>(activeFullSchedSet);
        const fullBlockedNorms = new Set(
          Array.from(activeFullSchedSet).map(normalizeAppKey)
        );
        for (const sched of prev.schedules) {
          if (
            !sched.reverse_mode &&
            sched.rule_mode === 'time_limit' &&
            (sched.time_limit_seconds ?? 0) > 0 &&
            sched.date === todayIso &&
            sched.start_time <= currentTimeStr &&
            currentTimeStr < sched.end_time
          ) {
            const groupedTargets = new Map<
              string,
              { appName: string; rules: (KeywordConfig | undefined)[] }
            >();
            for (const target of resolveScheduleTargetRules(sched, prev.groups)) {
              const norm = normalizeAppKey(target.appName);
              const existingGroup = groupedTargets.get(norm);
              if (existingGroup) {
                existingGroup.rules.push(target.keywordRule);
              } else {
                groupedTargets.set(norm, {
                  appName: target.appName,
                  rules: [target.keywordRule],
                });
              }
            }

            for (const [normApp, entry] of groupedTargets.entries()) {
              const runningEntry = Object.entries(simulatedProcesses).find(
                ([procKey]) => normalizeAppKey(procKey) === normApp
              );
              if (!runningEntry) continue;
              const [runningAppKey, proc] = runningEntry;

              const usageKey = `${sched.id}:${normApp}`;
              const cur =
                nextSchedLimitUsage[usageKey]?.date === todayIso
                  ? nextSchedLimitUsage[usageKey].seconds_used
                  : 0;
              const matchesAnyRule = entry.rules.some(
                (r) =>
                  !hasActiveKeywordFilter(r) ||
                  matchesKeywords(r, proc.windowTitle)
              );
              const limitSec = sched.time_limit_seconds || 0;
              const updated =
                !fullBlockedNorms.has(normApp) &&
                matchesAnyRule &&
                cur < limitSec
                  ? cur + 1
                  : cur;

              nextSchedLimitUsage[usageKey] = {
                date: todayIso,
                seconds_used: updated,
              };

              if (
                updated >= limitSec &&
                entry.rules.some((r) =>
                  shouldTimerBlockAppNow(r, proc.windowTitle)
                )
              ) {
                explicitlyBlockedApps.add(runningAppKey);
                toCloseApps.add(runningAppKey);
                pendingScheduledBlocks.push(runningAppKey);
                if (cur < limitSec) {
                  newlyBlocked.push({
                    timerId: usageKey,
                    app: runningAppKey,
                    limit: limitSec,
                    reverse: false,
                  });
                }
              }
            }
          }
        }

        // Active Limits (single-app, combined group, & reverse)
        for (const timer of Object.values(prev.timers)) {
          if (!isTimerActiveOnDate(timer, nowDate)) continue;
          if (nextBlocked[timer.id] === todayIso) continue;

          const kwConfig = prev.keywordConfigs.timers[timer.id];
          const bgConfig = prev.backgroundConfigs.timers[timer.id];
          const shouldTick = shouldIncrementTimerOnTick(
            timer,
            simulatedProcesses,
            prev.groups,
            kwConfig,
            bgConfig,
            true,
            explicitlyBlockedApps
          );
          if (!shouldTick) continue;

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
          const targetLabel = getTimerTargetLabel(timer, prev.groups);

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
                const warnKey = timer.reverse_mode
                  ? 'warning_toast_reverse'
                  : 'warning_toast_will_block';
                pushWarningToast(
                  targetLabel,
                  tClean(warnKey, {
                    app: targetLabel,
                    count: minsLeft,
                    unit: tClean('settings_min_unit'),
                  })
                );
              }
            }
          }

          if (usageTowardsLimit >= timer.limit) {
            nextBlocked[timer.id] = todayIso;
            newlyBlocked.push({
              timerId: timer.id,
              app: targetLabel,
              limit: timer.limit,
              reverse: Boolean(timer.reverse_mode),
            });
          }
        }

        return {
          ...prev,
          timerUsage: nextTimerUsage,
          appUsage: nextAppUsage,
          blockedForToday: nextBlocked,
          scheduleLimitUsage: nextSchedLimitUsage,
          dailyHistory: nextDailyHistory,
        };
      });

      // Apply blocking delay grace period if enabled
      const readyToCloseApps = new Set<string>();
      for (const appName of toCloseApps) {
        if (state.settings.delay_enabled && state.settings.delay_duration > 0) {
          const norm = normalizeAppKey(appName);
          const graceUntil = delayGraceUntilRef.current[norm];
          if (!graceUntil) {
            const delaySec = Math.max(1, state.settings.delay_duration);
            delayGraceUntilRef.current[norm] = nowMs + delaySec * 1000;
            appendActivityLog(
              `Blocking delay started for ${appName} (${delaySec}s grace)`,
              'warning'
            );
            continue;
          }
          if (nowMs < graceUntil) {
            continue;
          }
          delete delayGraceUntilRef.current[norm];
        }
        readyToCloseApps.add(appName);
      }

      // Clear stale delay timers for apps no longer targeted
      for (const key of Object.keys(delayGraceUntilRef.current)) {
        const stillBlocked = Array.from(toCloseApps).some(
          (a) => normalizeAppKey(a) === key
        );
        if (!stillBlocked) {
          delete delayGraceUntilRef.current[key];
        }
      }

      if (readyToCloseApps.size > 0) {
        for (const appName of readyToCloseApps) {
          if (enforcement.reasonsByApp[appName]) {
            appendActivityLog(enforcement.reasonsByApp[appName], 'blocked');
          } else if (pendingScheduledBlocks.includes(appName)) {
            appendActivityLog(
              `Blocked ${appName} (scheduled time limit reached)`,
              'blocked'
            );
          }
        }
        setSimulatedProcesses((prev) => {
          const next = { ...prev };
          readyToCloseApps.forEach((appName) => {
            delete next[appName];
          });
          return next;
        });
      }

      if (newlyBlocked.length > 0) {
        const messages: string[] = [];
        for (const item of newlyBlocked) {
          const limitStr = formatTimeDisplay(item.limit);
          appendActivityLog(
            item.reverse
              ? `Reverse limit reached for ${item.app} (${limitStr}). Only allowed apps remain open.`
              : `Blocked ${item.app} after reaching limit of ${limitStr}.`,
            'blocked'
          );
          messages.push(
            tClean('app_blocked_message', {
              app_name: item.app,
              limit: limitStr,
            })
          );
        }
        playNotificationSound();
        showAlert(tClean('app_blocked_title'), messages.join('\n'), 'warning');
      }
    }, 1000);

    return () => window.clearInterval(interval);
  }, [
    isAuthenticated,
    simulatedProcesses,
    state,
    appendActivityLog,
    playNotificationSound,
    pushWarningToast,
    showAlert,
    tClean,
  ]);

  const handleGlobalAuthSubmit = async (password: string) => {
    const hash = await hashPasswordSha256(password);
    if (hash === state.settings.hashed_password) {
      setAuthError(null);
      setIsAuthenticated(true);
    } else {
      setAuthError(tClean('unlock_wrong'));
    }
  };

  const handleNavigate = (target: AppView) => {
    if (target === currentView) return;
    if (currentView === 'settings' && settingsDirty) {
      setDialog({
        type: 'confirm',
        title: tClean('unsaved_title'),
        message: tClean('unsaved_body'),
        cancelLabel: tClean('unsaved_keep'),
        secondaryLabel: tClean('unsaved_discard'),
        confirmLabel: tClean('unsaved_save'),
        onCancel: () => {},
        onSecondary: () => {
          setSettingsDirty(false);
          setCurrentView(target);
        },
        onConfirm: () => {
          void (async () => {
            const ok = saveSettingsActionRef.current
              ? await saveSettingsActionRef.current()
              : true;
            if (ok) {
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

  const handleSaveActiveLimit = (payload: ActiveLimitSavePayload): boolean => {
    if (payload.targetType === 'group') {
      if (!payload.groupId || !state.groups?.[payload.groupId]) {
        showAlert(tClean('error_title'), tClean('group_select_error'), 'error');
        return false;
      }
    } else {
      if (!payload.appName) {
        showAlert(tClean('error_title'), tClean('error_select_app'), 'error');
        return false;
      }
      if (isProtectedSelfApp(payload.appName)) {
        showAlert(
          tClean('error_title'),
          tClean('error_cannot_block_self', { app_name: payload.appName }),
          'error'
        );
        return false;
      }
    }

    if (
      !/^\d+$/.test(payload.hours) ||
      !/^\d+$/.test(payload.minutes) ||
      !/^\d+$/.test(payload.seconds)
    ) {
      showAlert(
        tClean('error_invalid_input_title'),
        tClean('error_time_limit_format'),
        'error'
      );
      return false;
    }

    const h = parseInt(payload.hours, 10);
    const m = parseInt(payload.minutes, 10);
    const s = parseInt(payload.seconds, 10);

    if (h < 0 || m < 0 || s < 0 || m >= 60 || s >= 60 || h + m + s === 0) {
      showAlert(
        tClean('error_invalid_input_title'),
        tClean('error_time_limit_format'),
        'error'
      );
      return false;
    }

    if (
      payload.scheduleType === 'days_of_week' &&
      payload.activeDays.length === 0
    ) {
      showAlert(tClean('error_title'), tClean('select_one_day_error'), 'error');
      return false;
    }

    const totalSeconds = h * 3600 + m * 60 + s;
    const nowSec = Date.now() / 1000;
    const todayIso = getTodayIsoDate();
    const effectiveKwConfig: KeywordConfig =
      payload.targetType === 'group'
        ? {
            enabled: false,
            keywords: [],
            exclude_keywords: [],
            case_sensitive: false,
            block_mode: 'full_app',
            reverse_keywords: false,
          }
        : payload.keywordConfig;

    let editingId = payload.editingTimerId || null;
    if (!editingId && !effectiveKwConfig.enabled) {
      const dedupMatch = Object.values(state.timers).find((tm) => {
        if ((tm.target_type || 'app') !== payload.targetType) return false;
        if (Boolean(tm.reverse_mode) !== Boolean(payload.reverseMode)) return false;
        if (state.keywordConfigs.timers[tm.id]?.enabled) return false;
        if (payload.targetType === 'group') {
          return (
            Boolean(payload.groupId) &&
            (tm.group_id || '').toLowerCase() === (payload.groupId || '').toLowerCase()
          );
        }
        return normalizeAppKey(tm.app) === normalizeAppKey(payload.appName);
      });
      if (dedupMatch) {
        editingId = dedupMatch.id;
      }
    }

    const targetDisplayName =
      payload.targetType === 'group' && payload.groupId
        ? state.groups?.[payload.groupId]?.name || 'Group'
        : getDisplayAppTitle(payload.appName);
    const trackerName = buildTimerDisplayName(
      targetDisplayName,
      effectiveKwConfig,
      payload.backgroundConfig,
      payload.reverseMode
    );

    if (editingId && state.timers[editingId]) {
      const existing = state.timers[editingId];
      const existingTotal = state.timerUsage[editingId]?.total_seconds ?? 0;
      const usedTowardsLimit = Math.max(
        0,
        existingTotal - (existing.usage_offset || 0)
      );

      setState((prev) => {
        const nextBlocked = { ...prev.blockedForToday };
        if (usedTowardsLimit < totalSeconds) {
          delete nextBlocked[editingId!];
        } else {
          nextBlocked[editingId!] = todayIso;
        }
        return {
          ...prev,
          timers: {
            ...prev.timers,
            [editingId!]: {
              ...existing,
              target_type: payload.targetType,
              app: payload.targetType === 'app' ? payload.appName : '',
              group_id: payload.targetType === 'group' ? payload.groupId : null,
              limit: totalSeconds,
              name: trackerName,
              schedule_type: payload.scheduleType,
              active_days:
                payload.scheduleType === 'days_of_week'
                  ? payload.activeDays
                  : [0, 1, 2, 3, 4, 5, 6],
              specific_date:
                payload.scheduleType === 'specific_date'
                  ? payload.specificDate
                  : null,
              reverse_mode: payload.reverseMode,
            },
          },
          blockedForToday: nextBlocked,
          keywordConfigs: {
            ...prev.keywordConfigs,
            timers: {
              ...prev.keywordConfigs.timers,
              [editingId!]: effectiveKwConfig,
            },
          },
          backgroundConfigs: {
            ...prev.backgroundConfigs,
            timers: {
              ...prev.backgroundConfigs.timers,
              [editingId!]: payload.backgroundConfig,
            },
          },
        };
      });
      appendActivityLog(
        `Updated active limit for ${targetDisplayName} to ${formatTimeDisplay(totalSeconds)}`,
        'settings'
      );
      return true;
    }

    const timerId = crypto.randomUUID ? crypto.randomUUID() : `t-${Date.now()}`;
    const prevUsage = payload.keepUsage
      ? calculatePreviousUsageSeconds({
          state,
          todayIso,
          targetType: payload.targetType,
          appName: payload.appName,
          groupId: payload.groupId,
          keywordConfig: effectiveKwConfig,
          reverseMode: payload.reverseMode,
        })
      : 0;

    setState((prev) => {
      const nextAppUsage = { ...prev.appUsage };
      if (payload.targetType === 'app' && payload.appName) {
        nextAppUsage[payload.appName] = nextAppUsage[payload.appName] || {
          total_seconds: 0,
          last_used: nowSec,
        };
      }
      const nextBlocked = { ...prev.blockedForToday };
      if (prevUsage >= totalSeconds) {
        nextBlocked[timerId] = todayIso;
      }
      return {
        ...prev,
        timers: {
          ...prev.timers,
          [timerId]: {
            id: timerId,
            target_type: payload.targetType,
            app: payload.targetType === 'app' ? payload.appName : '',
            group_id: payload.targetType === 'group' ? payload.groupId : null,
            limit: totalSeconds,
            usage_offset: 0,
            name: trackerName,
            schedule_type: payload.scheduleType,
            active_days:
              payload.scheduleType === 'days_of_week'
                ? payload.activeDays
                : [0, 1, 2, 3, 4, 5, 6],
            specific_date:
              payload.scheduleType === 'specific_date'
                ? payload.specificDate
                : null,
            reverse_mode: payload.reverseMode,
          },
        },
        timerUsage: {
          ...prev.timerUsage,
          [timerId]: { total_seconds: prevUsage, last_update: nowSec },
        },
        appUsage: nextAppUsage,
        blockedForToday: nextBlocked,
        keywordConfigs: {
          ...prev.keywordConfigs,
          timers: {
            ...prev.keywordConfigs.timers,
            [timerId]: effectiveKwConfig,
          },
        },
        backgroundConfigs: {
          ...prev.backgroundConfigs,
          timers: {
            ...prev.backgroundConfigs.timers,
            [timerId]: payload.backgroundConfig,
          },
        },
      };
    });

    appendActivityLog(
      `${targetDisplayName} limit set to ${formatTimeDisplay(totalSeconds)}`,
      'settings'
    );
    return true;
  };

  const handleSetLimit = (
    appName: string,
    hoursStr: string,
    minutesStr: string,
    secondsStr: string,
    keepUsage: boolean,
    scheduleType: TimerScheduleType,
    activeDays: number[],
    specificDate: string
  ): boolean =>
    handleSaveActiveLimit({
      targetType: 'app',
      appName,
      groupId: null,
      hours: hoursStr,
      minutes: minutesStr,
      seconds: secondsStr,
      keepUsage,
      scheduleType,
      activeDays,
      specificDate,
      reverseMode: false,
      keywordConfig: {
        keywords: [],
        exclude_keywords: [],
        case_sensitive: false,
        block_mode: 'full_app',
        enabled: false,
        reverse_keywords: false,
      },
      backgroundConfig: { enabled: false },
    });

  const handleRemoveTimer = (timerId: string) => {
    const timer = state.timers[timerId];
    if (!timer) return;
    const removeFn = () => {
      const targetName = getTimerTargetLabel(timer, state.groups);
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
      appendActivityLog(`Removed limit for ${targetName}`, 'settings');
    };
    if (state.settings.password_enabled && state.settings.hashed_password) {
      setPasswordActionModal({
        isOpen: true,
        title: tClean('password_required_title'),
        prompt: tClean('password_remove_limit_prompt'),
        error: null,
        onSuccess: removeFn,
      });
      return;
    }
    removeFn();
  };

  const handleOpenEditLimit = (timerId: string) => {
    const tm = state.timers[timerId];
    if (!tm) return;
    const openEditor = () => {
      const h = Math.floor(tm.limit / 3600);
      const m = Math.floor((tm.limit % 3600) / 60);
      const s = tm.limit % 60;
      setActiveLimitDraft({
        mode: 'edit',
        editingTimerId: tm.id,
        source: 'dashboard',
        initialTargetType: tm.target_type === 'group' ? 'group' : 'app',
        initialApp: tm.app,
        initialGroupId: tm.group_id || null,
        initialHours: String(h).padStart(2, '0'),
        initialMinutes: String(m).padStart(2, '0'),
        initialSeconds: String(s).padStart(2, '0'),
        initialReverseMode: Boolean(tm.reverse_mode),
        initialKeywordConfig: state.keywordConfigs.timers[tm.id],
        initialBackgroundConfig: state.backgroundConfigs.timers[tm.id],
        initialScheduleType: tm.schedule_type || 'every_day',
        initialActiveDays: tm.active_days || [0, 1, 2, 3, 4],
        initialSpecificDate: tm.specific_date || getTodayIsoDate(),
      });
    };
    if (state.settings.password_enabled && state.settings.hashed_password) {
      setPasswordActionModal({
        isOpen: true,
        title: tClean('password_required_title'),
        prompt: tClean('password_edit_limit_prompt'),
        error: null,
        onSuccess: openEditor,
      });
      return;
    }
    openEditor();
  };

  const handleSaveGroup = (payload: {
    id?: string;
    name: string;
    appNames: string[];
    memberRules?: Record<string, KeywordConfig>;
  }) => {
    const gid =
      payload.id || (crypto.randomUUID ? crypto.randomUUID() : `grp-${Date.now()}`);
    const nowSec = Date.now() / 1000;
    const cleanedMemberRules: Record<string, KeywordConfig> = {};
    if (payload.memberRules) {
      for (const appName of payload.appNames) {
        const norm = normalizeAppKey(appName);
        const match = Object.entries(payload.memberRules).find(
          ([k]) => normalizeAppKey(k) === norm
        )?.[1];
        if (
          match &&
          (match.enabled ||
            (match.keywords && match.keywords.length > 0) ||
            (match.exclude_keywords && match.exclude_keywords.length > 0))
        ) {
          cleanedMemberRules[appName] = {
            enabled: Boolean(match.enabled),
            keywords: (match.keywords || [])
              .map((k) => k.trim())
              .filter(Boolean),
            exclude_keywords: (match.exclude_keywords || [])
              .map((k) => k.trim())
              .filter(Boolean),
            case_sensitive: Boolean(match.case_sensitive),
            block_mode: match.block_mode || 'full_app',
            reverse_keywords: Boolean(match.reverse_keywords),
          };
        }
      }
    }

    setState((prev) => {
      const nextGroups = {
        ...(prev.groups || {}),
        [gid]: {
          id: gid,
          name: payload.name,
          app_names: payload.appNames,
          member_rules: cleanedMemberRules,
          color: prev.groups?.[gid]?.color || '#8B5CF6',
          created_at_utc:
            prev.groups?.[gid]?.created_at_utc || new Date().toISOString(),
        },
      };
      const nextTimers = { ...prev.timers };
      for (const [tid, tm] of Object.entries(nextTimers)) {
        if (tm.target_type === 'group' && tm.group_id === gid) {
          nextTimers[tid] = {
            ...tm,
            name: buildTimerDisplayName(
              payload.name,
              prev.keywordConfigs.timers[tid],
              prev.backgroundConfigs.timers[tid],
              Boolean(tm.reverse_mode)
            ),
          };
        }
      }
      const nextAppUsage = { ...prev.appUsage };
      for (const appName of payload.appNames) {
        if (!nextAppUsage[appName]) {
          nextAppUsage[appName] = { total_seconds: 0, last_used: nowSec };
        }
      }
      return {
        ...prev,
        groups: nextGroups,
        timers: nextTimers,
        appUsage: nextAppUsage,
      };
    });
    appendActivityLog(
      `${payload.id ? 'Updated' : 'Created'} application group "${payload.name}" (${payload.appNames.length} apps)`,
      'settings'
    );
  };

  const handleDeleteGroup = (groupId: string) => {
    const grp = state.groups?.[groupId];
    if (!grp) return;
    const performDelete = () => {
      setState((prev) => removeGroupCleanly(prev, groupId));
      appendActivityLog(`Deleted application group "${grp.name}"`, 'settings');
    };
    if (state.settings.password_enabled && state.settings.hashed_password) {
      setPasswordActionModal({
        isOpen: true,
        title: tClean('password_required_title'),
        prompt: tClean('password_remove_group_prompt'),
        error: null,
        onSuccess: performDelete,
      });
      return;
    }
    performDelete();
  };

  const handleToggleReverseBlockingPaused = () => {
    if (!state.reverse_blocking_paused && state.settings.password_enabled && state.settings.hashed_password) {
      setPasswordActionModal({
        isOpen: true,
        title: tClean('password_required_title'),
        prompt: tClean('reverse_pause_password_prompt'),
        error: null,
        onSuccess: () => {
          setState((prev) => ({ ...prev, reverse_blocking_paused: true }));
          appendActivityLog('Reverse blocking temporarily paused.', 'warning');
        },
      });
      return;
    }
    setState((prev) => {
      const nextPaused = !prev.reverse_blocking_paused;
      return { ...prev, reverse_blocking_paused: nextPaused };
    });
  };


  const handleSaveSchedule = (payload: {
    appNames: string[];
    groupIds: string[];
    appKeywordRules?: Record<string, KeywordConfig>;
    reverseMode: boolean;
    date: string;
    startTime: string;
    endTime: string;
    ruleMode: ScheduleRuleMode;
    timeLimitSeconds: number;
    isRecurring: boolean;
    repeatEveryday: boolean;
    repeatDays: number[];
    existingSchedule?: ScheduleEvent | null;
  }) => {
    const firstGroupName = payload.groupIds[0]
      ? state.groups?.[payload.groupIds[0]]?.name
      : undefined;
    const color = payload.reverseMode
      ? '#D97706'
      : pickScheduleColor(
          payload.appNames.length > 0
            ? payload.appNames
            : [firstGroupName || 'group']
        ).bg;

    const cleanKeywordRulesForApps = (): Record<string, KeywordConfig> | undefined => {
      if (!payload.appKeywordRules) return undefined;
      const result: Record<string, KeywordConfig> = {};
      for (const appName of payload.appNames) {
        const norm = normalizeAppKey(appName);
        const match = Object.entries(payload.appKeywordRules).find(
          ([k]) => normalizeAppKey(k) === norm
        )?.[1];
        if (
          match &&
          (match.enabled ||
            (match.keywords && match.keywords.length > 0) ||
            (match.exclude_keywords && match.exclude_keywords.length > 0))
        ) {
          result[appName] = {
            enabled: Boolean(match.enabled),
            keywords: Array.from(
              new Set((match.keywords || []).map((k) => k.trim()).filter(Boolean))
            ),
            exclude_keywords: Array.from(
              new Set((match.exclude_keywords || []).map((k) => k.trim()).filter(Boolean))
            ),
            case_sensitive: Boolean(match.case_sensitive),
            block_mode: match.block_mode || 'full_app',
            reverse_keywords: Boolean(match.reverse_keywords),
          };
        }
      }
      return Object.keys(result).length > 0 ? result : undefined;
    };

    const labelSummary = [
      ...payload.groupIds.map((gid) => state.groups?.[gid]?.name || gid),
      ...payload.appNames,
    ].join(', ');

    if (payload.existingSchedule) {
      const updated: ScheduleEvent = {
        ...payload.existingSchedule,
        app_names: payload.appNames,
        group_ids: payload.groupIds,
        app_keyword_rules: cleanKeywordRulesForApps(),
        reverse_mode: payload.reverseMode,
        date: payload.date,
        start_time: payload.startTime,
        end_time: payload.endTime,
        rule_mode: payload.ruleMode,
        time_limit_seconds: payload.timeLimitSeconds,
        color,
      };
      setState((prev) => ({
        ...prev,
        schedules: prev.schedules.map((s) =>
          s.id === updated.id ? updated : s
        ),
      }));
      appendActivityLog(
        `Updated schedule for ${labelSummary} (${payload.date} ${payload.startTime}-${payload.endTime})`,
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
            app_names: [...payload.appNames],
            group_ids: [...payload.groupIds],
            app_keyword_rules: cleanKeywordRulesForApps(),
            reverse_mode: payload.reverseMode,
            date: formatIsoDate(d),
            start_time: payload.startTime,
            end_time: payload.endTime,
            is_recurring: true,
            recurring_group_id: groupId,
            color,
            rule_mode: payload.ruleMode,
            time_limit_seconds: payload.timeLimitSeconds,
          });
        }
      }

      setState((prev) => ({
        ...prev,
        schedules: [...prev.schedules, ...generated],
      }));
      appendActivityLog(
        `Created recurring schedule for ${labelSummary} (${generated.length} blocks)`,
        'settings'
      );
    } else {
      const newEvent: ScheduleEvent = {
        id: crypto.randomUUID ? crypto.randomUUID() : `sched-${Date.now()}`,
        app_names: [...payload.appNames],
        group_ids: [...payload.groupIds],
        app_keyword_rules: cleanKeywordRulesForApps(),
        reverse_mode: payload.reverseMode,
        date: payload.date,
        start_time: payload.startTime,
        end_time: payload.endTime,
        is_recurring: false,
        color,
        rule_mode: payload.ruleMode,
        time_limit_seconds: payload.timeLimitSeconds,
      };
      setState((prev) => ({
        ...prev,
        schedules: [...prev.schedules, newEvent],
      }));
      appendActivityLog(
        `Created schedule for ${labelSummary} (${payload.startTime}-${payload.endTime})`,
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
    const wasRunning = Boolean(simulatedProcesses[appName]);
    const kw = !wasRunning
      ? Object.values(state.timers)
          .filter((tm) => tm.app === appName)
          .map((tm) => state.keywordConfigs.timers[tm.id]?.keywords?.[0])
          .find(Boolean)
      : undefined;
    const defaultTitle = windowTitle || (kw ? `${kw} - ${appName}` : appName);

    setSimulatedProcesses((prev) => {
      const next = { ...prev };
      if (next[appName]) {
        delete next[appName];
      } else {
        next[appName] = {
          app: appName,
          windowTitle: defaultTitle,
          isForeground: true,
        };
      }
      return next;
    });

    appendActivityLog(
      wasRunning
        ? `${getDisplayAppTitle(appName)} monitoring paused`
        : `${getDisplayAppTitle(appName)} monitoring started`,
      'monitoring'
    );
  };

  const handleClearActivities = () => {
    if (state.activityLog.length === 0) return;
    setDialog({
      type: 'confirm',
      title: tClean('clear_activities_title'),
      message: tClean('clear_activities_prompt', {
        activity_count: state.activityLog.length,
      }),
      confirmLabel: tClean('activities_clear_log'),
      cancelLabel: tClean('scheduler_cancel'),
      onConfirm: () => {
        setState((prev) => ({ ...prev, activityLog: [] }));
      },
    });
  };

  const handleQuickLimitApp = (appName: string) => {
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
    setActiveLimitDraft({
      mode: 'create',
      source: 'statistics',
      lockTarget: true,
      initialTargetType: 'app',
      initialApp: appName,
      initialHours: '00',
      initialMinutes: '30',
      initialSeconds: '00',
    });
  };

  const handleQuickLimitSite = (browserApp: string, site: string) => {
    const targetApp = browserApp || 'chrome.exe';
    if (isProtectedSelfApp(targetApp)) return;

    const cleanSite = site.trim().toLowerCase();
    const dotCount = (cleanSite.match(/\./g) || []).length;
    const baseName = dotCount === 1 ? cleanSite.replace(/\.[a-z]+$/i, '') : '';
    const keywords = Array.from(
      new Set(
        [cleanSite, baseName.length >= 3 ? baseName : ''].filter(Boolean)
      )
    );
    setActiveLimitDraft({
      mode: 'create',
      source: 'statistics',
      lockTarget: true,
      initialTargetType: 'app',
      initialApp: targetApp,
      initialHours: '00',
      initialMinutes: '30',
      initialSeconds: '00',
      initialKeywordConfig: {
        keywords,
        case_sensitive: false,
        block_mode: 'keyword_only',
        enabled: true,
        reverse_keywords: false,
      },
      initialBackgroundConfig: { enabled: false },
    });
  };

  const handleExportConfig = () => {
    setBackupModalState({ mode: 'export', inspection: null });
  };

  const handleConfirmSelectiveExport = (selection: BackupSectionSelection) => {
    const pkg = buildSelectiveBackupPackage(state, selection);
    const json = JSON.stringify(pkg, null, 2);
    const blob = new Blob([json], { type: 'application/json;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = `timefence_backup_${getTodayIsoDate()}.json`;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    URL.revokeObjectURL(url);
    showAlert(
      tClean('settings_backup_title'),
      tClean('settings_backup_exported'),
      'info'
    );
  };

  const handleImportConfig = (rawJson: string, preAuthenticated = false) => {
    const inspection = inspectConfigBackupPackage(rawJson);
    if (!inspection) {
      showAlert(
        tClean('error_title'),
        tClean('settings_backup_invalid'),
        'error'
      );
      return;
    }
    if (!preAuthenticated && state.settings.password_enabled && state.settings.hashed_password) {
      setPasswordActionModal({
        isOpen: true,
        title: tClean('password_required_title'),
        prompt: tClean('password_import_prompt'),
        error: null,
        onSuccess: () => setBackupModalState({ mode: 'import', inspection }),
      });
      return;
    }
    setBackupModalState({ mode: 'import', inspection });
  };

  const handleConfirmSelectiveImport = (
    selection: BackupSectionSelection,
    importMode: BackupImportMode
  ) => {
    if (!backupModalState.inspection) return;
    const pkgData = backupModalState.inspection.packageData;
    const nowDate = new Date();
    const importedState = applySelectiveBackupImport(
      state,
      pkgData,
      selection,
      importMode
    );
    const baselineAdjustment = computeDailyResetBaselineOnSettingsChange({
      baseline: lastDailyResetBaselineRef.current,
      previousSettings: state.settings,
      nextSettings: importedState.settings,
      nowDate,
    });
    const resetCheck = evaluateDailyResetCheck({
      state: importedState,
      baseline: baselineAdjustment.nextBaseline,
      nowDate,
    });
    lastDailyResetBaselineRef.current = resetCheck.nextBaseline;
    saveDailyResetBaseline(resetCheck.nextBaseline);
    if (resetCheck.outcome === 'reset_applied') {
      notifiedThresholdsRef.current.clear();
      delayGraceUntilRef.current = {};
    }
    setState(resetCheck.nextState || importedState);
    if (resetCheck.outcome === 'reset_applied') {
      appendActivityLog('Daily usage timers reset automatically.', 'system');
    }
    appendActivityLog(
      `Imported TimeFence configuration backup (${importMode}).`,
      'settings'
    );
    showAlert(
      tClean('settings_backup_title'),
      tClean('settings_backup_imported'),
      'info'
    );
  };

  const trackedAppNames = useMemo(
    () =>
      Object.entries(state.appUsage)
        .sort((a, b) => (b[1].last_used || 0) - (a[1].last_used || 0))
        .map(([name]) => name),
    [state.appUsage]
  );

  const isReverseEnforcingNow = useMemo(() => {
    if (state.reverse_blocking_paused) return false;
    const now = new Date();
    const todayIso = getTodayIsoDate();
    const hhmm = `${String(now.getHours()).padStart(2, '0')}:${String(now.getMinutes()).padStart(2, '0')}`;
    const hasRevSched = state.schedules.some(
      (s) =>
        s.reverse_mode &&
        s.date === todayIso &&
        s.start_time <= hhmm &&
        hhmm < s.end_time
    );
    const hasRevTimer = Object.values(state.timers).some(
      (tm) =>
        tm.reverse_mode &&
        isTimerActiveOnDate(tm, now) &&
        state.blockedForToday[tm.id] === todayIso
    );
    return hasRevSched || hasRevTimer;
  }, [
    state.reverse_blocking_paused,
    state.schedules,
    state.timers,
    state.blockedForToday,
  ]);

  return (
    <div className="h-screen w-screen overflow-hidden bg-white dark:bg-[#0F172A] text-[#182230] dark:text-[#F1F5F9] flex transition-colors">
      {/* Global Password Lock Screen */}
      {!isAuthenticated && (
        <PasswordModal
          isOpen={true}
          title={tClean('unlock_title')}
          prompt={tClean('unlock_body')}
          allowCancel={false}
          errorMessage={authError}
          onSubmit={handleGlobalAuthSubmit}
          tClean={tClean}
        />
      )}

      {/* Left Sidebar Navigation */}
      <Sidebar
        currentView={currentView}
        onNavigate={handleNavigate}
        isAfk={isAfk}
        tClean={tClean}
      />

      {/* Main Page Workspace */}
      <main className="flex-1 min-w-0 h-full bg-[#F8FAFC] dark:bg-[#0F172A] px-7 py-6 overflow-hidden flex flex-col transition-colors">
        {currentView === 'dashboard' && (
          <DashboardView
            timers={state.timers}
            groups={state.groups || {}}
            schedules={state.schedules}
            timerUsage={state.timerUsage}
            appUsage={state.appUsage}
            blockedForToday={state.blockedForToday}
            reverseBlockingPaused={Boolean(state.reverse_blocking_paused)}
            isReverseEnforcingNow={isReverseEnforcingNow}
            keywordConfigs={state.keywordConfigs.timers}
            backgroundConfigs={state.backgroundConfigs.timers}
            includePreviousUsage={state.settings.include_previous_usage}
            onToggleIncludePreviousUsage={(val) =>
              setState((prev) => ({
                ...prev,
                settings: { ...prev.settings, include_previous_usage: val },
              }))
            }
            onSetLimit={handleSetLimit}
            onOpenEditLimit={handleOpenEditLimit}
            onRemoveTimer={handleRemoveTimer}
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
            onOpenCreateGroup={() =>
              setGroupModalState({ isOpen: true, existingGroup: null })
            }
            onOpenEditGroup={(grp) => {
              if (state.settings.password_enabled && state.settings.hashed_password) {
                setPasswordActionModal({
                  isOpen: true,
                  title: tClean('password_required_title'),
                  prompt: tClean('password_edit_group_prompt'),
                  error: null,
                  onSuccess: () =>
                    setGroupModalState({ isOpen: true, existingGroup: grp }),
                });
                return;
              }
              setGroupModalState({ isOpen: true, existingGroup: grp });
            }}
            onDeleteGroup={handleDeleteGroup}
            onOpenGroupLimit={(grp, existingTimerId) => {
              if (existingTimerId) {
                handleOpenEditLimit(existingTimerId);
              } else {
                setActiveLimitDraft({
                  mode: 'create',
                  source: 'dashboard',
                  lockTarget: true,
                  initialTargetType: 'group',
                  initialGroupId: grp.id,
                  initialHours: '01',
                  initialMinutes: '00',
                  initialSeconds: '00',
                });
              }
            }}
            onToggleReverseBlockingPaused={handleToggleReverseBlockingPaused}
            tClean={tClean}
          />
        )}

        {currentView === 'statistics' && (
          <StatisticsView
            dailyHistory={state.dailyHistory}
            timers={state.timers}
            groups={state.groups || {}}
            schedules={state.schedules}
            keywordConfigs={state.keywordConfigs.timers}
            onQuickLimitApp={handleQuickLimitApp}
            onQuickLimitSite={handleQuickLimitSite}
            tClean={tClean}
          />
        )}

        {currentView === 'scheduler' && (
          <SchedulerView
            schedules={state.schedules}
            groups={state.groups || {}}
            onCreateSlotClick={(date, startTime, endTime) =>
              setScheduleModalState({
                isOpen: true,
                date,
                startTime,
                endTime,
                existingSchedule: null,
              })
            }
            onEditScheduleClick={(schedule) => {
              if (state.settings.password_enabled && state.settings.hashed_password) {
                setPasswordActionModal({
                  isOpen: true,
                  title: tClean('password_required_title'),
                  prompt: tClean('password_schedule_prompt'),
                  error: null,
                  onSuccess: () =>
                    setScheduleModalState({
                      isOpen: true,
                      existingSchedule: schedule,
                    }),
                });
                return;
              }
              setScheduleModalState({
                isOpen: true,
                existingSchedule: schedule,
              });
            }}
            tClean={tClean}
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
            onShowAlert={showAlert}
            tClean={tClean}
          />
        )}

        {currentView === 'settings' && (
          <SettingsView
            settings={state.settings}
            onSaveSettings={(newSettings: Partial<AppSettings>) => {
              const nowDate = new Date();
              const mergedSettings = { ...state.settings, ...newSettings };
              const baselineAdjustment = computeDailyResetBaselineOnSettingsChange({
                baseline: lastDailyResetBaselineRef.current,
                previousSettings: state.settings,
                nextSettings: mergedSettings,
                nowDate,
              });
              const resetCheck = evaluateDailyResetCheck({
                state: { ...state, settings: mergedSettings },
                baseline: baselineAdjustment.nextBaseline,
                nowDate,
              });
              lastDailyResetBaselineRef.current = resetCheck.nextBaseline;
              saveDailyResetBaseline(resetCheck.nextBaseline);

              if (resetCheck.outcome === 'reset_applied') {
                notifiedThresholdsRef.current.clear();
                delayGraceUntilRef.current = {};
              }

              setState((prev) => {
                const updatedPrev: AppStatePayload = {
                  ...prev,
                  settings: { ...prev.settings, ...newSettings },
                };
                if (resetCheck.outcome === 'reset_applied') {
                  const reevaluated = evaluateDailyResetCheck({
                    state: updatedPrev,
                    baseline: {
                      lastResetAtIso: null,
                      lastResetDate: '1970-01-01',
                    },
                    nowDate,
                  });
                  return reevaluated.nextState || updatedPrev;
                }
                return updatedPrev;
              });

              if (resetCheck.outcome === 'reset_applied') {
                appendActivityLog('Daily usage timers reset automatically.', 'system');
              }
              appendActivityLog('Application settings updated.', 'settings');
            }}
            onToggleDarkMode={(enabled) => {
              setState((prev) => ({
                ...prev,
                settings: { ...prev.settings, dark_mode_enabled: enabled },
              }));
            }}
            onExportConfig={handleExportConfig}
            onImportConfig={handleImportConfig}
            onOpenLogsFolder={async () => {
              try {
                const res = await fetch('/api/logs/open', { method: 'POST' });
                if (!res.ok) {
                  showAlert(
                    tClean('settings_logs_title'),
                    tClean('settings_logs_open_error'),
                    'error'
                  );
                  return;
                }
                const data = (await res.json()) as {
                  opened?: boolean;
                  directory?: string;
                  files?: DiagnosticLogFileInfo[];
                };
                if (data.opened) {
                  showAlert(
                    tClean('settings_logs_title'),
                    data.directory || '',
                    'info'
                  );
                } else {
                  setLogsModalState({
                    isOpen: true,
                    directory: data.directory || '',
                    files: Array.isArray(data.files) ? data.files : [],
                  });
                }
              } catch {
                showAlert(
                  tClean('settings_logs_title'),
                  tClean('settings_logs_open_error'),
                  'error'
                );
              }
            }}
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
            tClean={tClean}
          />
        )}

        {currentView === 'faq' && <FaqView tClean={tClean} />}

        {currentView === 'about' && <AboutView tClean={tClean} />}
      </main>

      {/* Compact Time-Limit Warning Toast */}
      {warningToasts.length > 0 && (
        <div className="fixed bottom-4 right-4 z-40 space-y-2.5 w-[352px] max-w-[calc(100vw-2rem)]">
          {warningToasts.map((toast) => (
            <button
              key={toast.id}
              type="button"
              title={tClean('warning_toast_dismiss')}
              onClick={() =>
                setWarningToasts((prev) =>
                  prev.filter((item) => item.id !== toast.id)
                )
              }
              className="w-full text-left bg-white dark:bg-[#161F30] border border-[#D6DEE8] dark:border-[#2D3B52] hover:bg-[#F8FAFC] dark:hover:bg-[#1C273C] hover:border-[#B6C2D2] dark:hover:border-[#3E5272] rounded-[10px] shadow-lg dark:shadow-[0_12px_28px_rgba(2,6,23,0.55)] px-3.5 py-3 flex items-start gap-2.5 cursor-pointer transition-colors"
            >
              <div className="w-7 h-7 rounded-[8px] bg-[#FEF3C7] dark:bg-[#F59E0B]/20 text-[#D97706] dark:text-[#FBBF24] text-[14px] font-bold flex items-center justify-center shrink-0 mt-0.5">
                !
              </div>
              <div className="min-w-0 flex-1">
                <div className="flex items-center justify-between gap-2">
                  <span className="text-[13.5px] font-semibold text-[#182230] dark:text-[#F8FAFC] truncate">
                    {tClean('warning_toast_title')}
                  </span>
                  <span className="flex items-center gap-1.5 shrink-0 text-[10.5px] font-medium text-[#94A3B8] dark:text-[#64748B]">
                    <span>{tClean('brand_name') || 'TimeFence'}</span>
                    <span aria-hidden="true" className="text-[#94A3B8] dark:text-[#94A3B8] font-semibold">
                      ✕
                    </span>
                  </span>
                </div>
                <div className="text-[12.5px] font-medium text-[#344054] dark:text-[#E2E8F0] leading-[1.35] mt-0.5">
                  {toast.message}
                </div>
                <div className="text-[11.5px] text-[#667085] dark:text-[#94A3B8] leading-[1.35] mt-0.5">
                  {toast.subtitle}
                </div>
              </div>
            </button>
          ))}
        </div>
      )}

      {/* Unified Create / Edit Active Limit Modal */}
      <ActiveLimitModal
        draft={activeLimitDraft}
        trackedApps={trackedAppNames}
        groups={state.groups || {}}
        includePreviousUsageDefault={state.settings.include_previous_usage}
        onClose={() => setActiveLimitDraft(null)}
        onSave={handleSaveActiveLimit}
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
        onShowAlert={showAlert}
        tClean={tClean}
      />

      {/* Application Group Editor Modal */}
      <GroupEditorModal
        isOpen={groupModalState.isOpen}
        existingGroup={groupModalState.existingGroup}
        trackedApps={trackedAppNames}
        onClose={() => setGroupModalState({ isOpen: false, existingGroup: null })}
        onSave={handleSaveGroup}
        onDelete={handleDeleteGroup}
        onShowAlert={showAlert}
        tClean={tClean}
      />

      {/* Schedule Event Modal */}
      <ScheduleEventModal
        isOpen={scheduleModalState.isOpen}
        trackedApps={trackedAppNames}
        groups={state.groups || {}}
        prefilledDate={scheduleModalState.date}
        prefilledStartTime={scheduleModalState.startTime}
        prefilledEndTime={scheduleModalState.endTime}
        existingSchedule={scheduleModalState.existingSchedule}
        onClose={() => setScheduleModalState({ isOpen: false })}
        onSave={handleSaveSchedule}
        onDelete={handleDeleteSchedule}
        onShowAlert={showAlert}
        tClean={tClean}
      />

      {/* Selective Backup Export / Import Modal */}
      <BackupTransferModal
        mode={backupModalState.mode}
        currentState={state}
        inspection={backupModalState.inspection}
        onClose={() => setBackupModalState({ mode: null, inspection: null })}
        onConfirmExport={handleConfirmSelectiveExport}
        onConfirmImport={handleConfirmSelectiveImport}
        onShowAlert={showAlert}
        tClean={tClean}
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
                prev ? { ...prev, error: tClean('unlock_wrong') } : null
              );
            }
          }}
          tClean={tClean}
        />
      )}

      {/* Diagnostics & Logs Folder Modal */}
      <LogsFolderModal
        isOpen={logsModalState.isOpen}
        directory={logsModalState.directory}
        files={logsModalState.files}
        onClose={() =>
          setLogsModalState({ isOpen: false, directory: '', files: [] })
        }
        tClean={tClean}
      />

      {/* Confirm / Info Dialog */}
      <CustomDialogModal dialog={dialog} onClose={() => setDialog(null)} />
    </div>
  );
}
