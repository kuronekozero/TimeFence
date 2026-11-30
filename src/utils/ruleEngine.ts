import type {
  AppGroup,
  AppStatePayload,
  BackupImportMode,
  BackupInspectionSummary,
  BackupSectionSelection,
  BackgroundConfig,
  ConfigBackupPackage,
  DailyUsageSnapshot,
  KeywordConfig,
  ScheduleEvent,
  SimulatedProcess,
  TimerData,
} from '../types';
import {
  buildTimerDisplayName,
  classifyAppCategory,
  formatIsoDate,
  getDisplayAppTitle,
  isBrowserProcess,
  isProtectedSelfApp,
  isTimerActiveOnDate,
  matchesKeywords,
  shouldTimerBlockAppNow,
} from './formatters';

export const CRITICAL_SYSTEM_PROCESSES = new Set([
  'system',
  'idle',
  'registry',
  'memory compression',
  'explorer.exe',
  'dwm.exe',
  'csrss.exe',
  'wininit.exe',
  'winlogon.exe',
  'services.exe',
  'lsass.exe',
  'smss.exe',
  'svchost.exe',
  'sihost.exe',
  'taskhostw.exe',
  'backgroundtaskhost.exe',
  'shellhost.exe',
  'shellexperiencehost.exe',
  'startmenuexperiencehost.exe',
  'searchhost.exe',
  'searchapp.exe',
  'searchui.exe',
  'searchindexer.exe',
  'textinputhost.exe',
  'ctfmon.exe',
  'fontdrvhost.exe',
  'runtimebroker.exe',
  'conhost.exe',
  'audiodg.exe',
  'spoolsv.exe',
  'applicationframehost.exe',
  'systemsettings.exe',
  'systemsettingsbroker.exe',
  'taskmgr.exe',
  'lockapp.exe',
  'logonui.exe',
  'dllhost.exe',
  'wmiprvse.exe',
  'wudfhost.exe',
  'dashost.exe',
  'aggregatorhost.exe',
  'credentialuibroker.exe',
  'useroobebroker.exe',
  'pickerhost.exe',
  'prevhost.exe',
  'rundll32.exe',
  'regsvr32.exe',
  'msiexec.exe',
  'tiworker.exe',
  'trustedinstaller.exe',
  'unins000.exe',
  'unins001.exe',
  'widgetservice.exe',
  'widgets.exe',
  'phoneexperiencehost.exe',
  'musnotification.exe',
  'musnotificationux.exe',
  'mousocoreworker.exe',
  'sppsvc.exe',
  'securityhealthsystray.exe',
  'securityhealthservice.exe',
  'securityhealthhost.exe',
  'msmpeng.exe',
  'nissrv.exe',
  'smartscreen.exe',
  'werfault.exe',
  'consentui.exe',
  'nvcontainer.exe',
  'rtkauduservice64.exe',
]);

export const VPN_AND_NETWORK_PROCESSES = new Set([
  'openvpn.exe',
  'openvpn-gui.exe',
  'openvpnserv.exe',
  'openvpnserv2.exe',
  'wireguard.exe',
  'wg.exe',
  'amneziavpn.exe',
  'amneziawg.exe',
  'amneziavpn-service.exe',
  'tailscale.exe',
  'tailscaled.exe',
  'tailscale-ipn.exe',
  'zerotier-one.exe',
  'zerotier-one_x64.exe',
  'zerotier_desktop_ui.exe',
  'cloudflare warp.exe',
  'warp-svc.exe',
  'warp-taskbar.exe',
  'mullvad-vpn.exe',
  'mullvad-gui.exe',
  'mullvad-daemon.exe',
  'protonvpn.exe',
  'protonvpn.client.exe',
  'protonvpnservice.exe',
  'protonvpn-wireguard.exe',
  'nordvpn.exe',
  'nordvpn-service.exe',
  'expressvpn.exe',
  'expressvpnd.exe',
  'surfshark.exe',
  'surfshark-service.exe',
  'pia-client.exe',
  'pia-service.exe',
  'windscribe.exe',
  'windscribeservice.exe',
  'cyberghost.exe',
  'hideme.exe',
  'adguardvpn.exe',
  'adguardvpn-svc.exe',
  'kasperskyvpn.exe',
  'v2ray.exe',
  'v2rayn.exe',
  'xray.exe',
  'clash.exe',
  'clash-win64.exe',
  'clash for windows.exe',
  'clash-verge.exe',
  'clash.meta.exe',
  'mihomo.exe',
  'mihomo-alpha.exe',
  'sing-box.exe',
  'nekoray.exe',
  'nekobox.exe',
  'nekobox_core.exe',
  'hiddify.exe',
  'hiddifycli.exe',
  'outline.exe',
  'outlineclient.exe',
  'tun2socks.exe',
  'proxifier.exe',
  'privoxy.exe',
  'shadowsocks.exe',
  'ss-local.exe',
  'tor.exe',
  'vpnui.exe',
  'vpnagent.exe',
  'csc_ui.exe',
  'forticlient.exe',
  'fortitray.exe',
  'fortisslvpndaemon.exe',
  'pangpa.exe',
  'pangps.exe',
  'anyconnect.exe',
  'strongswan.exe',
  'rasautou.exe',
  'rasdial.exe',
]);

export const STEAM_CORE_PROCESSES = new Set([
  'steamservice.exe',
  'steamwebhelper.exe',
  'steamerrorreporter.exe',
  'gameoverlayui.exe',
]);

export function normalizeAppKey(appName: string): string {
  return (appName || '').trim().toLowerCase();
}

export function isProtectedSystemPath(processPath?: string): boolean {
  if (!processPath) return false;
  const norm = processPath.trim().replace(/\//g, '\\').toLowerCase();
  const prefixes = [
    'c:\\windows\\system32\\',
    'c:\\windows\\syswow64\\',
    'c:\\windows\\systemapps\\',
    'c:\\windows\\immersivecontrolpanel\\',
    'c:\\windows\\winsxs\\',
    'c:\\windows\\servicing\\',
    'c:\\windows\\explorer.exe',
  ];
  return prefixes.some((p) => norm.startsWith(p) || norm === p.replace(/\\$/, ''));
}

export function isProtectedFromReverseBlock(
  appName: string,
  protectSteamCore = true,
  processPath?: string
): boolean {
  const norm = normalizeAppKey(appName);
  if (!norm) return true;
  if (isProtectedSelfApp(appName) || isProtectedSelfApp(norm)) return true;
  if (CRITICAL_SYSTEM_PROCESSES.has(norm)) return true;
  if (VPN_AND_NETWORK_PROCESSES.has(norm)) return true;
  if (isProtectedSystemPath(processPath)) return true;
  if (protectSteamCore && STEAM_CORE_PROCESSES.has(norm)) return true;
  return false;
}

export function resolveTimerTargetApps(
  timer: TimerData,
  groups: Record<string, AppGroup> | undefined
): string[] {
  if (timer.target_type === 'group' && timer.group_id) {
    const grp = groups?.[timer.group_id];
    if (!grp) return [];
    return Array.from(
      new Set(grp.app_names.map((a) => a.trim()).filter(Boolean))
    );
  }
  return timer.app ? [timer.app] : [];
}

export interface ResolvedScheduleTargetRule {
  appName: string;
  keywordRule?: KeywordConfig;
}

export function hasActiveKeywordFilter(rule?: KeywordConfig): boolean {
  return Boolean(
    rule?.enabled &&
      (rule.keywords?.some((k) => k.trim().length > 0) ||
        rule.exclude_keywords?.some((k) => k.trim().length > 0))
  );
}

function cloneKeywordConfig(rule: KeywordConfig): KeywordConfig {
  return {
    enabled: Boolean(rule.enabled),
    keywords: Array.from(
      new Set((rule.keywords || []).map((k) => k.trim()).filter(Boolean))
    ),
    exclude_keywords: Array.from(
      new Set((rule.exclude_keywords || []).map((k) => k.trim()).filter(Boolean))
    ),
    case_sensitive: Boolean(rule.case_sensitive),
    block_mode: rule.block_mode || 'full_app',
    reverse_keywords: Boolean(rule.reverse_keywords),
  };
}

function findKeywordRuleIgnoreCase(
  rules: Record<string, KeywordConfig> | undefined,
  appName: string
): KeywordConfig | undefined {
  if (!rules) return undefined;
  const targetNorm = normalizeAppKey(appName);
  for (const [key, rule] of Object.entries(rules)) {
    if (normalizeAppKey(key) === targetNorm && hasActiveKeywordFilter(rule)) {
      return rule;
    }
  }
  return undefined;
}

export function resolveScheduleTargetApps(
  schedule: ScheduleEvent,
  groups: Record<string, AppGroup> | undefined
): string[] {
  const list = [...(schedule.app_names || [])];
  for (const gid of schedule.group_ids || []) {
    const grp = groups?.[gid];
    if (grp) {
      list.push(...grp.app_names);
    }
  }
  return Array.from(new Set(list.map((a) => a.trim()).filter(Boolean)));
}

export function resolveScheduleTargetRules(
  schedule: ScheduleEvent,
  groups: Record<string, AppGroup> | undefined
): ResolvedScheduleTargetRule[] {
  const results: ResolvedScheduleTargetRule[] = [];

  const seenDirect = new Set<string>();
  for (const rawApp of schedule.app_names || []) {
    const appName = rawApp.trim();
    const norm = normalizeAppKey(appName);
    if (!appName || seenDirect.has(norm)) continue;
    seenDirect.add(norm);
    results.push({
      appName,
      keywordRule: findKeywordRuleIgnoreCase(schedule.app_keyword_rules, appName),
    });
  }

  const seenGroups = new Set<string>();
  for (const rawGid of schedule.group_ids || []) {
    const gid = rawGid.trim();
    const gidNorm = gid.toLowerCase();
    if (!gid || seenGroups.has(gidNorm)) continue;
    seenGroups.add(gidNorm);
    const grp = groups?.[gid];
    if (!grp) continue;

    const seenMembers = new Set<string>();
    for (const rawMember of grp.app_names || []) {
      const member = rawMember.trim();
      const memberNorm = normalizeAppKey(member);
      if (!member || seenMembers.has(memberNorm)) continue;
      seenMembers.add(memberNorm);
      results.push({
        appName: member,
        keywordRule: findKeywordRuleIgnoreCase(grp.member_rules, member),
      });
    }
  }

  return results;
}

export function doesScheduleFullBlockMatchProcess(
  keywordRule: KeywordConfig | undefined,
  proc: SimulatedProcess,
  activeUrl?: string | null
): boolean {
  if (!hasActiveKeywordFilter(keywordRule)) {
    return true;
  }
  // Check keyword matching (including reverse_keywords) before enforcing
  // even when block_mode is 'full_app' (matching C# RuleEngineService).
  return matchesKeywords(keywordRule, proc.windowTitle, activeUrl);
}

export function getTimerTargetLabel(
  timer: TimerData,
  groups: Record<string, AppGroup> | undefined
): string {
  if (timer.target_type === 'group' && timer.group_id) {
    const grp = groups?.[timer.group_id];
    return grp ? grp.name : timer.app || 'Group';
  }
  return getDisplayAppTitle(timer.app);
}

export function getEffectiveMemberKeywordConfig(
  timer: TimerData,
  groups: Record<string, AppGroup> | undefined,
  timerKwConfig: KeywordConfig | undefined,
  appName: string
): KeywordConfig | undefined {
  if (timer.target_type === 'group' && timer.group_id) {
    const grp = groups?.[timer.group_id];
    const memberRules = grp?.member_rules;
    if (memberRules) {
      const targetNorm = normalizeAppKey(appName);
      for (const [key, rule] of Object.entries(memberRules)) {
        if (normalizeAppKey(key) === targetNorm && rule?.enabled) {
          return rule;
        }
      }
    }
  }
  return timerKwConfig;
}

function calculatePreviousAppUsageSeconds(
  state: AppStatePayload,
  todayIso: string,
  todaySnap: DailyUsageSnapshot | undefined,
  appName: string,
  keywordConfig?: KeywordConfig
): number {
  const normApp = normalizeAppKey(appName);
  let todayAppSeconds = 0;

  if (todaySnap?.apps) {
    for (const appEntry of Object.values(todaySnap.apps)) {
      if (normalizeAppKey(appEntry.app) === normApp) {
        todayAppSeconds += Math.max(0, appEntry.seconds || 0);
      }
    }
  } else if (state.appUsage) {
    const matchedRec = Object.entries(state.appUsage).find(
      ([key]) => normalizeAppKey(key) === normApp
    )?.[1];
    if (matchedRec && matchedRec.last_used > 0) {
      const lastUsedIso = formatIsoDate(new Date(matchedRec.last_used * 1000));
      if (lastUsedIso === todayIso) {
        todayAppSeconds = Math.max(0, matchedRec.total_seconds || 0);
      }
    }
  }

  const hasActiveKeywords = hasActiveKeywordFilter(keywordConfig);
  if (!hasActiveKeywords) {
    return todayAppSeconds;
  }

  if (!isBrowserProcess(appName)) {
    return 0;
  }

  const positiveRule: KeywordConfig = {
    enabled: true,
    keywords: keywordConfig!.reverse_keywords
      ? [
          ...(keywordConfig!.keywords || []),
          ...(keywordConfig!.exclude_keywords || []),
        ]
      : keywordConfig!.keywords || [],
    exclude_keywords: keywordConfig!.reverse_keywords
      ? []
      : keywordConfig!.exclude_keywords || [],
    case_sensitive: Boolean(keywordConfig!.case_sensitive),
    block_mode: keywordConfig!.block_mode,
    reverse_keywords: false,
  };

  let matchingSiteSeconds = 0;
  if (todaySnap?.websites) {
    for (const siteEntry of Object.values(todaySnap.websites)) {
      if (!siteEntry || siteEntry.seconds <= 0) continue;
      if (siteEntry.browser && normalizeAppKey(siteEntry.browser) !== normApp) {
        continue;
      }

      const simulatedUrl =
        siteEntry.site.includes('.') && !siteEntry.site.includes(' ')
          ? `https://${siteEntry.site}`
          : siteEntry.site;

      if (
        matchesKeywords(
          positiveRule,
          siteEntry.last_title || siteEntry.site,
          simulatedUrl
        )
      ) {
        matchingSiteSeconds += siteEntry.seconds;
      }
    }
  }

  matchingSiteSeconds = Math.min(todayAppSeconds, matchingSiteSeconds);
  return keywordConfig!.reverse_keywords
    ? Math.max(0, todayAppSeconds - matchingSiteSeconds)
    : matchingSiteSeconds;
}

export function calculatePreviousUsageSeconds(params: {
  state: AppStatePayload;
  todayIso: string;
  targetType: 'app' | 'group';
  appName?: string;
  groupId?: string | null;
  keywordConfig?: KeywordConfig;
  reverseMode?: boolean;
}): number {
  const { state, todayIso, targetType, appName, groupId, keywordConfig, reverseMode } =
    params;
  if (reverseMode) return 0;

  const todaySnap = state.dailyHistory?.[todayIso];

  if (targetType === 'group') {
    const group = groupId ? state.groups?.[groupId] : undefined;
    if (!group) return 0;

    const uniqueMembers = Array.from(
      new Set((group.app_names || []).map((a) => a.trim()).filter(Boolean))
    );
    let totalGroupSeconds = 0;
    for (const memberApp of uniqueMembers) {
      const memberNorm = normalizeAppKey(memberApp);
      const memberKw = group.member_rules
        ? Object.entries(group.member_rules).find(
            ([k, rule]) => normalizeAppKey(k) === memberNorm && rule?.enabled
          )?.[1]
        : undefined;
      totalGroupSeconds += calculatePreviousAppUsageSeconds(
        state,
        todayIso,
        todaySnap,
        memberApp,
        memberKw
      );
    }
    return totalGroupSeconds;
  }

  if (!appName || !appName.trim()) return 0;
  return calculatePreviousAppUsageSeconds(
    state,
    todayIso,
    todaySnap,
    appName.trim(),
    keywordConfig
  );
}

export function shouldIncrementTimerOnTick(
  timer: TimerData,
  runningProcesses: Record<string, SimulatedProcess>,
  groups: Record<string, AppGroup> | undefined,
  kwConfig: KeywordConfig | undefined,
  bgConfig: BackgroundConfig | undefined,
  protectSteamCore = true,
  explicitlyBlockedApps?: Set<string>
): boolean {
  const targetApps = resolveTimerTargetApps(timer, groups);
  if (targetApps.length === 0) return false;

  const targetNormSet = new Set(targetApps.map(normalizeAppKey));
  const blockedNormSet = explicitlyBlockedApps
    ? new Set(Array.from(explicitlyBlockedApps).map(normalizeAppKey))
    : null;
  const runningList = Object.values(runningProcesses);
  if (runningList.length === 0) return false;

  if (timer.reverse_mode) {
    const hasAllowableOutside = runningList.some((proc) => {
      if (isProtectedFromReverseBlock(proc.app, protectSteamCore)) return false;
      const inTarget = targetNormSet.has(normalizeAppKey(proc.app));
      if (!inTarget) {
        return Boolean(bgConfig?.enabled) || proc.isForeground;
      }
      const effKw = getEffectiveMemberKeywordConfig(timer, groups, kwConfig, proc.app);
      if (hasActiveKeywordFilter(effKw)) {
        const kwOk = matchesKeywords(effKw, proc.windowTitle);
        if (!kwOk) {
          return Boolean(bgConfig?.enabled) || proc.isForeground;
        }
      }
      return false;
    });
    return hasAllowableOutside;
  }

  return runningList.some((proc) => {
    const norm = normalizeAppKey(proc.app);
    if (!targetNormSet.has(norm)) return false;
    if (blockedNormSet?.has(norm)) return false;
    const effKw = getEffectiveMemberKeywordConfig(timer, groups, kwConfig, proc.app);
    const kwOk = matchesKeywords(effKw, proc.windowTitle);
    const bgOk = Boolean(bgConfig?.enabled) || proc.isForeground;
    return kwOk && bgOk;
  });
}

export interface EnforcementResult {
  blockedApps: Set<string>;
  reverseEnforcedApps: Set<string>;
  isReverseActivelyEnforcing: boolean;
  reasonsByApp: Record<string, string>;
}

export function evaluateEnforcement(params: {
  runningProcesses: Record<string, SimulatedProcess>;
  state: AppStatePayload;
  nowDate: Date;
  todayIso: string;
  currentTimeStr: string;
  protectSteamCore?: boolean;
}): EnforcementResult {
  const {
    runningProcesses,
    state,
    nowDate,
    todayIso,
    currentTimeStr,
    protectSteamCore = true,
  } = params;

  const groups = state.groups || {};
  const blockedApps = new Set<string>();
  const reverseEnforcedApps = new Set<string>();
  const reasonsByApp: Record<string, string> = {};
  let isReverseActivelyEnforcing = false;

  const runningEntries = Object.entries(runningProcesses);
  if (runningEntries.length === 0) {
    return { blockedApps, reverseEnforcedApps, isReverseActivelyEnforcing, reasonsByApp };
  }

  const activeFullBlockSchedules: ScheduleEvent[] = [];
  const activeTimeLimitSchedules: ScheduleEvent[] = [];
  const activeReverseSchedules: ScheduleEvent[] = [];

  for (const sched of state.schedules) {
    const isWindowActive =
      sched.date === todayIso &&
      sched.start_time <= currentTimeStr &&
      currentTimeStr < sched.end_time;
    if (!isWindowActive) continue;

    if (sched.reverse_mode) {
      activeReverseSchedules.push(sched);
    } else if (sched.rule_mode === 'time_limit' && (sched.time_limit_seconds ?? 0) > 0) {
      activeTimeLimitSchedules.push(sched);
    } else {
      activeFullBlockSchedules.push(sched);
    }
  }

  for (const [appName, proc] of runningEntries) {
    if (isProtectedSelfApp(appName)) continue;
    const norm = normalizeAppKey(appName);

    let blockedByFullSched = false;
    for (const sched of activeFullBlockSchedules) {
      const targets = resolveScheduleTargetRules(sched, groups).filter(
        (t) => normalizeAppKey(t.appName) === norm
      );
      if (targets.some((t) => doesScheduleFullBlockMatchProcess(t.keywordRule, proc))) {
        blockedByFullSched = true;
        break;
      }
    }
    if (blockedByFullSched) {
      blockedApps.add(appName);
      reasonsByApp[appName] = `Blocked by active schedule`;
      continue;
    }

    let blockedBySchedLimit = false;
    for (const sched of activeTimeLimitSchedules) {
      const usageKey = `${sched.id}:${norm}`;
      const schedUsage = state.scheduleLimitUsage?.[usageKey];
      if (!schedUsage || schedUsage.date !== todayIso) continue;
      if (schedUsage.seconds_used < (sched.time_limit_seconds || 0)) continue;

      const targets = resolveScheduleTargetRules(sched, groups).filter(
        (t) => normalizeAppKey(t.appName) === norm
      );
      if (targets.some((t) => shouldTimerBlockAppNow(t.keywordRule, proc.windowTitle))) {
        blockedBySchedLimit = true;
        break;
      }
    }
    if (blockedBySchedLimit) {
      blockedApps.add(appName);
      reasonsByApp[appName] = `Blocked after reaching scheduled time limit`;
      continue;
    }

    // Normal exceeded active timers (app & group)
    for (const timer of Object.values(state.timers)) {
      if (timer.reverse_mode) continue;
      if (!isTimerActiveOnDate(timer, nowDate)) continue;
      if (state.blockedForToday[timer.id] !== todayIso) continue;
      const targetNorms = resolveTimerTargetApps(timer, groups).map(normalizeAppKey);
      if (!targetNorms.includes(norm)) continue;

      const kwConfig = getEffectiveMemberKeywordConfig(
        timer,
        groups,
        state.keywordConfigs.timers[timer.id],
        appName
      );
      if (shouldTimerBlockAppNow(kwConfig, proc.windowTitle)) {
        blockedApps.add(appName);
        reasonsByApp[appName] = `Blocked after reaching limit of ${getTimerTargetLabel(timer, groups)}`;
        break;
      }
    }
  }

  // Reverse active timers (exhausted today) & active reverse schedules
  if (!state.reverse_blocking_paused) {
    const exhaustedReverseTimers = Object.values(state.timers).filter(
      (tm) =>
        tm.reverse_mode &&
        isTimerActiveOnDate(tm, nowDate) &&
        state.blockedForToday[tm.id] === todayIso
    );

    if (exhaustedReverseTimers.length > 0 || activeReverseSchedules.length > 0) {
      isReverseActivelyEnforcing = true;

      for (const [appName, proc] of runningEntries) {
        if (blockedApps.has(appName)) continue;
        if (isProtectedFromReverseBlock(appName, protectSteamCore)) continue;

        const norm = normalizeAppKey(appName);
        let allowed = true;

        for (const revSched of activeReverseSchedules) {
          const targets = resolveScheduleTargetRules(revSched, groups).filter(
            (t) => normalizeAppKey(t.appName) === norm
          );
          const inAllowSet = targets.some(
            (t) =>
              !hasActiveKeywordFilter(t.keywordRule) ||
              matchesKeywords(t.keywordRule, proc.windowTitle)
          );
          if (!inAllowSet) {
            allowed = false;
            reasonsByApp[appName] = `Blocked by reverse schedule (${revSched.start_time}-${revSched.end_time})`;
            break;
          }
        }

        if (allowed) {
          for (const revTimer of exhaustedReverseTimers) {
            const allowedSet = new Set(
              resolveTimerTargetApps(revTimer, groups).map(normalizeAppKey)
            );
            const effKw = getEffectiveMemberKeywordConfig(
              revTimer,
              groups,
              state.keywordConfigs.timers[revTimer.id],
              appName
            );
            const inAllowSet =
              allowedSet.has(norm) &&
              (!hasActiveKeywordFilter(effKw) ||
                matchesKeywords(effKw, proc.windowTitle));

            if (!inAllowSet) {
              allowed = false;
              reasonsByApp[appName] = `Blocked by reverse limit (only ${getTimerTargetLabel(revTimer, groups)} allowed)`;
              break;
            }
          }
        }

        if (!allowed) {
          blockedApps.add(appName);
          reverseEnforcedApps.add(appName);
        }
      }
    }
  }

  return {
    blockedApps,
    reverseEnforcedApps,
    isReverseActivelyEnforcing,
    reasonsByApp,
  };
}

export function removeGroupCleanly(
  state: AppStatePayload,
  groupId: string
): AppStatePayload {
  const nextGroups = { ...(state.groups || {}) };
  delete nextGroups[groupId];

  const nextTimers = { ...state.timers };
  const nextTimerUsage = { ...state.timerUsage };
  const nextBlocked = { ...state.blockedForToday };
  const nextKwTimers = { ...state.keywordConfigs.timers };
  const nextBgTimers = { ...state.backgroundConfigs.timers };

  for (const [tid, tm] of Object.entries(nextTimers)) {
    if (tm.target_type === 'group' && tm.group_id === groupId) {
      delete nextTimers[tid];
      delete nextTimerUsage[tid];
      delete nextBlocked[tid];
      delete nextKwTimers[tid];
      delete nextBgTimers[tid];
    }
  }

  const nextSchedules = state.schedules
    .map((s) => {
      if (!s.group_ids || !s.group_ids.includes(groupId)) return s;
      return {
        ...s,
        group_ids: s.group_ids.filter((id) => id !== groupId),
      };
    })
    .filter((s) => s.app_names.length > 0 || (s.group_ids?.length || 0) > 0);

  return {
    ...state,
    groups: nextGroups,
    timers: nextTimers,
    timerUsage: nextTimerUsage,
    blockedForToday: nextBlocked,
    keywordConfigs: { ...state.keywordConfigs, timers: nextKwTimers },
    backgroundConfigs: { ...state.backgroundConfigs, timers: nextBgTimers },
    schedules: nextSchedules,
  };
}

export function buildSelectiveBackupPackage(
  state: AppStatePayload,
  selection: BackupSectionSelection
): ConfigBackupPackage {
  const pkg: ConfigBackupPackage = {
    format: 'TimeFenceConfig',
    schema_version: 2,
    exported_at_utc: new Date().toISOString(),
    app_version: '2.0.0',
  };

  if (selection.includeSettings) {
    pkg.settings = { ...state.settings };
  }
  if (selection.includeTimers) {
    pkg.timers = { ...state.timers };
  }
  if (selection.includeGroups) {
    const clonedGroups: Record<string, AppGroup> = {};
    for (const [gid, g] of Object.entries(state.groups || {})) {
      clonedGroups[gid] = {
        ...g,
        app_names: [...g.app_names],
        member_rules: g.member_rules
          ? Object.fromEntries(
              Object.entries(g.member_rules).map(([appKey, rule]) => [
                appKey,
                cloneKeywordConfig(rule),
              ])
            )
          : undefined,
      };
    }
    pkg.groups = clonedGroups;
  }
  if (selection.includeRules) {
    pkg.keywordConfigs = {
      apps: Object.fromEntries(
        Object.entries(state.keywordConfigs.apps || {}).map(([k, r]) => [k, cloneKeywordConfig(r)])
      ),
      timers: Object.fromEntries(
        Object.entries(state.keywordConfigs.timers || {}).map(([k, r]) => [k, cloneKeywordConfig(r)])
      ),
    };
    pkg.backgroundConfigs = {
      apps: { ...state.backgroundConfigs.apps },
      timers: { ...state.backgroundConfigs.timers },
    };
  }
  if (selection.includeSchedules) {
    pkg.schedules = state.schedules.map((s) => ({
      ...s,
      app_names: [...(s.app_names || [])],
      group_ids: s.group_ids ? [...s.group_ids] : undefined,
      app_keyword_rules: s.app_keyword_rules
        ? Object.fromEntries(
            Object.entries(s.app_keyword_rules).map(([appKey, rule]) => [
              appKey,
              cloneKeywordConfig(rule),
            ])
          )
        : undefined,
    }));
  }
  if (selection.includeHistory) {
    pkg.dailyHistory = { ...(state.dailyHistory || {}) };
  }

  return pkg;
}

export function inspectConfigBackupPackage(
  rawJson: string
): BackupInspectionSummary | null {
  try {
    const parsed = JSON.parse(rawJson) as Partial<ConfigBackupPackage>;
    const validFormat =
      parsed?.format === 'TimeFenceConfig' ||
      parsed?.format === 'TimeFenceBackup';

    if (!parsed || typeof parsed !== 'object' || !validFormat) {
      return null;
    }

    const timers = parsed.timers && typeof parsed.timers === 'object' ? parsed.timers : undefined;
    const groups = parsed.groups && typeof parsed.groups === 'object' ? parsed.groups : undefined;
    const schedules = Array.isArray(parsed.schedules) ? parsed.schedules : undefined;
    const kwTimers = parsed.keywordConfigs?.timers || {};
    const kwApps = parsed.keywordConfigs?.apps || {};
    const bgTimers = parsed.backgroundConfigs?.timers || {};
    const bgApps = parsed.backgroundConfigs?.apps || {};
    const dailyHistory =
      parsed.dailyHistory && typeof parsed.dailyHistory === 'object'
        ? parsed.dailyHistory
        : undefined;

    const historyDates = dailyHistory ? Object.keys(dailyHistory).sort() : [];
    const timerCount = timers ? Object.keys(timers).length : 0;
    const groupCount = groups ? Object.keys(groups).length : 0;
    const scheduleCount = schedules ? schedules.length : 0;
    const groupRuleCount = Object.values(groups || {}).reduce(
      (sum, grp) =>
        sum +
        Object.values(grp?.member_rules || {}).filter((r) => Boolean(r?.enabled)).length,
      0
    );
    const scheduleRuleCount = (schedules || []).reduce(
      (sum, sched) =>
        sum +
        Object.values(sched?.app_keyword_rules || {}).filter((r) => Boolean(r?.enabled)).length,
      0
    );
    const ruleCount =
      Object.keys(kwTimers).length +
      Object.keys(kwApps).length +
      Object.keys(bgTimers).length +
      Object.keys(bgApps).length +
      groupRuleCount +
      scheduleRuleCount;

    const timersOrSchedulesReferenceGroups = Boolean(
      groupCount > 0 &&
        ((timers && Object.values(timers).some((t) => Boolean(t.group_id))) ||
          (schedules && schedules.some((s) => (s.group_ids?.length || 0) > 0)))
    );

    return {
      packageData: {
        format: 'TimeFenceConfig',
        schema_version: Number(parsed.schema_version || 1),
        exported_at_utc: String(parsed.exported_at_utc || new Date().toISOString()),
        app_version: String(parsed.app_version || '1.0.0'),
        settings: parsed.settings,
        timers,
        groups,
        keywordConfigs: parsed.keywordConfigs,
        backgroundConfigs: parsed.backgroundConfigs,
        schedules,
        dailyHistory,
      },
      schemaVersion: Number(parsed.schema_version || 1),
      exportedAtUtc: String(parsed.exported_at_utc || new Date().toISOString()),
      hasSettings: Boolean(parsed.settings && typeof parsed.settings === 'object'),
      timerCount,
      groupCount,
      ruleCount,
      scheduleCount,
      historyDaysCount: historyDates.length,
      historyEarliestDate: historyDates[0] || null,
      historyLatestDate: historyDates[historyDates.length - 1] || null,
      timersOrSchedulesReferenceGroups,
    };
  } catch {
    return null;
  }
}

export function applySelectiveBackupImport(
  currentState: AppStatePayload,
  pkg: ConfigBackupPackage,
  selection: BackupSectionSelection,
  mode: BackupImportMode
): AppStatePayload {
  const nowSec = Date.now() / 1000;
  let next: AppStatePayload = {
    ...currentState,
    timers: { ...currentState.timers },
    groups: { ...(currentState.groups || {}) },
    timerUsage: { ...currentState.timerUsage },
    appUsage: { ...currentState.appUsage },
    blockedForToday: { ...currentState.blockedForToday },
    dailyHistory: { ...(currentState.dailyHistory || {}) },
    keywordConfigs: {
      apps: { ...currentState.keywordConfigs.apps },
      timers: { ...currentState.keywordConfigs.timers },
    },
    backgroundConfigs: {
      apps: { ...currentState.backgroundConfigs.apps },
      timers: { ...currentState.backgroundConfigs.timers },
    },
    schedules: [...currentState.schedules],
    settings: { ...currentState.settings },
  };

  if (selection.includeSettings && pkg.settings) {
    next.settings = { ...next.settings, ...pkg.settings };
  }

  const effectiveIncludeGroups =
    selection.includeGroups ||
    ((selection.includeTimers || selection.includeSchedules) &&
      Boolean(pkg.groups && Object.keys(pkg.groups).length > 0));

  if (effectiveIncludeGroups && pkg.groups) {
    const cloneGroup = (grp: AppGroup): AppGroup => ({
      ...grp,
      app_names: [...(grp.app_names || [])],
      member_rules: grp.member_rules
        ? Object.fromEntries(
            Object.entries(grp.member_rules).map(([k, r]) => [
              normalizeAppKey(k),
              cloneKeywordConfig(r),
            ])
          )
        : undefined,
    });

    if (mode === 'replace') {
      const replaced: Record<string, AppGroup> = {};
      for (const [gid, grp] of Object.entries(pkg.groups)) {
        replaced[gid] = cloneGroup(grp);
      }
      next.groups = replaced;
    } else {
      const mergedGroups: Record<string, AppGroup> = { ...(next.groups || {}) };
      for (const [gid, rawGrp] of Object.entries(pkg.groups)) {
        const incomingGrp = cloneGroup(rawGrp);
        const existingGrp = mergedGroups[gid];
        if (!existingGrp) {
          mergedGroups[gid] = incomingGrp;
        } else {
          const mergedAppNames = Array.from(
            new Set([...(existingGrp.app_names || []), ...(incomingGrp.app_names || [])])
          );
          const mergedMemberRules = {
            ...(existingGrp.member_rules || {}),
            ...(incomingGrp.member_rules || {}),
          };
          mergedGroups[gid] = {
            ...existingGrp,
            name: incomingGrp.name || existingGrp.name,
            color: incomingGrp.color || existingGrp.color,
            app_names: mergedAppNames,
            member_rules:
              Object.keys(mergedMemberRules).length > 0 ? mergedMemberRules : undefined,
          };
        }
      }
      next.groups = mergedGroups;
    }
  }

  if (selection.includeTimers && pkg.timers) {
    if (mode === 'replace') {
      next.timers = { ...pkg.timers };
    } else {
      next.timers = { ...next.timers, ...pkg.timers };
    }
    for (const [tid, tm] of Object.entries(pkg.timers)) {
      if (!next.timerUsage[tid]) {
        next.timerUsage[tid] = { total_seconds: 0, last_update: nowSec };
      }
      const display = buildTimerDisplayName(
        getTimerTargetLabel(tm, next.groups),
        pkg.keywordConfigs?.timers?.[tid] || next.keywordConfigs.timers[tid],
        pkg.backgroundConfigs?.timers?.[tid] || next.backgroundConfigs.timers[tid],
        Boolean(tm.reverse_mode)
      );
      next.timers[tid] = { ...tm, name: tm.name || display };
    }
  }

  if (selection.includeRules) {
    if (pkg.keywordConfigs) {
      const clonedIncomingApps = Object.fromEntries(
        Object.entries(pkg.keywordConfigs.apps || {}).map(([k, r]) => [k, cloneKeywordConfig(r)])
      );
      const clonedIncomingTimers = Object.fromEntries(
        Object.entries(pkg.keywordConfigs.timers || {}).map(([k, r]) => [k, cloneKeywordConfig(r)])
      );
      next.keywordConfigs =
        mode === 'replace'
          ? {
              apps: clonedIncomingApps,
              timers: clonedIncomingTimers,
            }
          : {
              apps: { ...next.keywordConfigs.apps, ...clonedIncomingApps },
              timers: { ...next.keywordConfigs.timers, ...clonedIncomingTimers },
            };
    }
    if (pkg.backgroundConfigs) {
      next.backgroundConfigs =
        mode === 'replace'
          ? {
              apps: { ...(pkg.backgroundConfigs.apps || {}) },
              timers: { ...(pkg.backgroundConfigs.timers || {}) },
            }
          : {
              apps: { ...next.backgroundConfigs.apps, ...(pkg.backgroundConfigs.apps || {}) },
              timers: { ...next.backgroundConfigs.timers, ...(pkg.backgroundConfigs.timers || {}) },
            };
    }
  }

  if (selection.includeSchedules && pkg.schedules) {
    const cloneSchedule = (sched: ScheduleEvent): ScheduleEvent => ({
      ...sched,
      app_names: [...(sched.app_names || [])],
      group_ids: sched.group_ids ? [...sched.group_ids] : undefined,
      app_keyword_rules: sched.app_keyword_rules
        ? Object.fromEntries(
            Object.entries(sched.app_keyword_rules)
              .filter(([k, r]) => Boolean(k.trim()) && Boolean(r))
              .map(([k, r]) => [k.trim(), cloneKeywordConfig(r)])
          )
        : undefined,
    });

    if (mode === 'replace') {
      next.schedules = pkg.schedules.map(cloneSchedule);
    } else {
      const byId = new Map(next.schedules.map((s) => [s.id, s]));
      for (const s of pkg.schedules) {
        byId.set(s.id, cloneSchedule(s));
      }
      next.schedules = Array.from(byId.values());
    }
  }

  if (selection.includeHistory && pkg.dailyHistory) {
    if (mode === 'replace') {
      next.dailyHistory = { ...pkg.dailyHistory };
    } else {
      const mergedHistory: Record<string, DailyUsageSnapshot> = {
        ...(next.dailyHistory || {}),
      };
      for (const [iso, incomingSnap] of Object.entries(pkg.dailyHistory)) {
        const existing = mergedHistory[iso];
        if (!existing) {
          mergedHistory[iso] = incomingSnap;
          continue;
        }
        const hourly = Array.from({ length: 24 }, (_, h) =>
          Math.max(existing.hourly_seconds?.[h] || 0, incomingSnap.hourly_seconds?.[h] || 0)
        );
        const apps = { ...(existing.apps || {}) };
        for (const [appKey, stat] of Object.entries(incomingSnap.apps || {})) {
          const prevApp = apps[appKey];
          if (!prevApp || stat.seconds > prevApp.seconds) {
            apps[appKey] = {
              ...stat,
              category: stat.category || classifyAppCategory(stat.app),
            };
          }
        }
        const websites = { ...(existing.websites || {}) };
        for (const [siteKey, siteStat] of Object.entries(incomingSnap.websites || {})) {
          const prevSite = websites[siteKey];
          if (!prevSite || siteStat.seconds > prevSite.seconds) {
            websites[siteKey] = siteStat;
          }
        }
        const total = Math.max(
          existing.total_seconds || 0,
          incomingSnap.total_seconds || 0,
          Object.values(apps).reduce((acc, a) => acc + a.seconds, 0)
        );
        mergedHistory[iso] = {
          date: iso,
          total_seconds: total,
          hourly_seconds: hourly,
          apps,
          websites,
        };
      }
      next.dailyHistory = mergedHistory;
    }
  }

  return next;
}

export interface DailyResetBaseline {
  lastResetAtIso: string | null;
  lastResetDate: string | null;
}

export type DailyResetEvaluationOutcome =
  | 'no_action'
  | 'baseline_initialized'
  | 'reset_applied';

export function getMostRecentDailyResetBoundary(
  localNow: Date,
  resetHour: number,
  resetMinute: number
): Date {
  const clampedH = Math.max(0, Math.min(23, Math.floor(Number.isFinite(resetHour) ? resetHour : 0)));
  const clampedM = Math.max(0, Math.min(59, Math.floor(Number.isFinite(resetMinute) ? resetMinute : 0)));
  const todayBoundary = new Date(localNow);
  todayBoundary.setHours(clampedH, clampedM, 0, 0);
  if (localNow.getTime() >= todayBoundary.getTime()) {
    return todayBoundary;
  }
  const yesterdayBoundary = new Date(todayBoundary);
  yesterdayBoundary.setDate(yesterdayBoundary.getDate() - 1);
  return yesterdayBoundary;
}

export function applyDailyResetToState(
  state: AppStatePayload,
  nowDate: Date
): AppStatePayload {
  const nowSec = nowDate.getTime() / 1000;
  const nextAppUsage = { ...state.appUsage };
  for (const k of Object.keys(nextAppUsage)) {
    nextAppUsage[k] = { ...nextAppUsage[k], total_seconds: 0 };
  }

  const nextTimerUsage: typeof state.timerUsage = {};
  for (const k of Object.keys(state.timerUsage)) {
    nextTimerUsage[k] = { total_seconds: 0, last_update: nowSec };
  }

  const nextTimers = { ...state.timers };
  for (const k of Object.keys(nextTimers)) {
    nextTimers[k] = { ...nextTimers[k], usage_offset: 0 };
  }

  return {
    ...state,
    appUsage: nextAppUsage,
    timerUsage: nextTimerUsage,
    timers: nextTimers,
    blockedForToday: {},
    scheduleLimitUsage: {},
  };
}

function hasUsageFromBeforeBoundary(
  state: AppStatePayload,
  todayIso: string,
  boundaryMs: number
): boolean {
  for (const usage of Object.values(state.timerUsage || {})) {
    if ((usage?.total_seconds || 0) > 0 && (usage.last_update || 0) * 1000 < boundaryMs) {
      return true;
    }
  }
  for (const appRec of Object.values(state.appUsage || {})) {
    if ((appRec?.total_seconds || 0) > 0 && (appRec.last_used || 0) * 1000 < boundaryMs) {
      return true;
    }
  }
  for (const schedUsage of Object.values(state.scheduleLimitUsage || {})) {
    if ((schedUsage?.seconds_used || 0) > 0 && schedUsage.date && schedUsage.date < todayIso) {
      return true;
    }
  }
  for (const blockDate of Object.values(state.blockedForToday || {})) {
    if (blockDate && blockDate < todayIso) {
      return true;
    }
  }
  return false;
}

export function computeDailyResetBaselineOnSettingsChange(params: {
  baseline: DailyResetBaseline;
  previousSettings: AppStatePayload['settings'];
  nextSettings: AppStatePayload['settings'];
  nowDate: Date;
}): { adjusted: boolean; nextBaseline: DailyResetBaseline } {
  const { baseline, previousSettings, nextSettings, nowDate } = params;
  if (!nextSettings.daily_reset_enabled) {
    return { adjusted: false, nextBaseline: baseline };
  }

  const scheduleChanged =
    !previousSettings.daily_reset_enabled ||
    previousSettings.daily_reset_hour !== nextSettings.daily_reset_hour ||
    previousSettings.daily_reset_minute !== nextSettings.daily_reset_minute;

  if (!scheduleChanged) {
    return { adjusted: false, nextBaseline: baseline };
  }

  const clampedH = Math.max(0, Math.min(23, Math.floor(nextSettings.daily_reset_hour || 0)));
  const clampedM = Math.max(0, Math.min(59, Math.floor(nextSettings.daily_reset_minute || 0)));
  const todayBoundaryPlusOneMin = new Date(nowDate);
  todayBoundaryPlusOneMin.setHours(clampedH, clampedM, 0, 0);
  todayBoundaryPlusOneMin.setMinutes(todayBoundaryPlusOneMin.getMinutes() + 1);

  if (nowDate.getTime() >= todayBoundaryPlusOneMin.getTime()) {
    return {
      adjusted: true,
      nextBaseline: {
        lastResetAtIso: nowDate.toISOString(),
        lastResetDate: formatIsoDate(nowDate),
      },
    };
  }

  return { adjusted: false, nextBaseline: baseline };
}

export function evaluateDailyResetCheck(params: {
  state: AppStatePayload;
  baseline: DailyResetBaseline;
  nowDate: Date;
}): {
  outcome: DailyResetEvaluationOutcome;
  nextBaseline: DailyResetBaseline;
  nextState?: AppStatePayload;
} {
  const { state, baseline, nowDate } = params;
  if (!state.settings.daily_reset_enabled) {
    return { outcome: 'no_action', nextBaseline: baseline };
  }

  const todayIso = formatIsoDate(nowDate);
  const mostRecentBoundary = getMostRecentDailyResetBoundary(
    nowDate,
    state.settings.daily_reset_hour,
    state.settings.daily_reset_minute
  );
  const boundaryMs = mostRecentBoundary.getTime();

  let effectiveLastResetMs: number | null = null;
  let migratedLegacy = false;

  if (baseline.lastResetAtIso) {
    const parsedMs = Date.parse(baseline.lastResetAtIso);
    if (!Number.isNaN(parsedMs)) {
      effectiveLastResetMs = parsedMs;
    }
  }

  if (
    effectiveLastResetMs === null &&
    baseline.lastResetDate &&
    /^\d{4}-\d{2}-\d{2}$/.test(baseline.lastResetDate.trim())
  ) {
    migratedLegacy = true;
    const [yStr, mStr, dStr] = baseline.lastResetDate.trim().split('-');
    const y = Number(yStr);
    const m = Number(mStr);
    const d = Number(dStr);

    if (baseline.lastResetDate.trim() >= todayIso) {
      effectiveLastResetMs = new Date(y, m - 1, d, 0, 0, 0, 0).getTime();
    } else {
      const clampedH = Math.max(0, Math.min(23, Math.floor(state.settings.daily_reset_hour || 0)));
      const clampedM = Math.max(0, Math.min(59, Math.floor(state.settings.daily_reset_minute || 0)));
      effectiveLastResetMs = new Date(y, m - 1, d, clampedH, clampedM, 0, 0).getTime();
    }
  }

  if (effectiveLastResetMs === null) {
    if (hasUsageFromBeforeBoundary(state, todayIso, boundaryMs)) {
      effectiveLastResetMs = 0;
    } else {
      return {
        outcome: 'baseline_initialized',
        nextBaseline: {
          lastResetAtIso: nowDate.toISOString(),
          lastResetDate: todayIso,
        },
      };
    }
  }

  if (effectiveLastResetMs < boundaryMs) {
    return {
      outcome: 'reset_applied',
      nextBaseline: {
        lastResetAtIso: nowDate.toISOString(),
        lastResetDate: todayIso,
      },
      nextState: applyDailyResetToState(state, nowDate),
    };
  }

  if (migratedLegacy && !baseline.lastResetAtIso) {
    return {
      outcome: 'baseline_initialized',
      nextBaseline: {
        lastResetAtIso: new Date(effectiveLastResetMs).toISOString(),
        lastResetDate: baseline.lastResetDate || todayIso,
      },
    };
  }

  return { outcome: 'no_action', nextBaseline: baseline };
}
