import React, { useEffect, useRef, useState } from 'react';
import type {
  AppGroup,
  KeywordConfig,
  ScheduleEvent,
  ScheduleRuleMode,
} from '../types';
import {
  getDisplayAppTitle,
  isProtectedSelfApp,
  normalizeTimeInput,
} from '../utils/formatters';
import { normalizeAppKey } from '../utils/ruleEngine';

interface ScheduleEventModalProps {
  isOpen: boolean;
  trackedApps: string[];
  groups: Record<string, AppGroup>;
  prefilledDate?: string;
  prefilledStartTime?: string;
  prefilledEndTime?: string;
  existingSchedule?: ScheduleEvent | null;
  onClose: () => void;
  onSave: (payload: {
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
  }) => void;
  onDelete: (schedule: ScheduleEvent, scope: 'single' | 'all') => void;
  onShowAlert: (
    title: string,
    message: string,
    type?: 'info' | 'warning' | 'error'
  ) => void;
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

const DAY_KEYS = [
  'day_mon',
  'day_tue',
  'day_wed',
  'day_thu',
  'day_fri',
  'day_sat',
  'day_sun',
];

const DEFAULT_APP_RULE: KeywordConfig = {
  enabled: false,
  keywords: [],
  exclude_keywords: [],
  case_sensitive: false,
  block_mode: 'full_app',
  reverse_keywords: false,
};

function findAppRule(
  rules: Record<string, KeywordConfig>,
  appName: string
): KeywordConfig {
  const targetNorm = normalizeAppKey(appName);
  for (const [key, rule] of Object.entries(rules)) {
    if (normalizeAppKey(key) === targetNorm && rule) {
      return {
        enabled: Boolean(rule.enabled),
        keywords: [...(rule.keywords || [])],
        exclude_keywords: [...(rule.exclude_keywords || [])],
        case_sensitive: Boolean(rule.case_sensitive),
        block_mode: rule.block_mode || 'full_app',
        reverse_keywords: Boolean(rule.reverse_keywords),
      };
    }
  }
  return { ...DEFAULT_APP_RULE, keywords: [], exclude_keywords: [] };
}

export const ScheduleEventModal: React.FC<ScheduleEventModalProps> = ({
  isOpen,
  trackedApps,
  groups,
  prefilledDate,
  prefilledStartTime,
  prefilledEndTime,
  existingSchedule,
  onClose,
  onSave,
  onDelete,
  onShowAlert,
  tClean,
}) => {
  const [selectedApps, setSelectedApps] = useState<string[]>([]);
  const [appKeywordRules, setAppKeywordRules] = useState<
    Record<string, KeywordConfig>
  >({});
  const [expandedApp, setExpandedApp] = useState<string | null>(null);
  const [keywordInputs, setKeywordInputs] = useState<Record<string, string>>({});
  const [excludeKeywordInputs, setExcludeKeywordInputs] = useState<
    Record<string, string>
  >({});
  const [duplicateNotices, setDuplicateNotices] = useState<Record<string, string>>(
    {}
  );
  const [appToAdd, setAppToAdd] = useState<string>('');
  const [customExe, setCustomExe] = useState<string>('');
  const [selectedGroupIds, setSelectedGroupIds] = useState<string[]>([]);
  const [groupToAdd, setGroupToAdd] = useState<string>('');
  const [reverseMode, setReverseMode] = useState(false);
  const [date, setDate] = useState('');
  const [startTime, setStartTime] = useState('18:00');
  const [endTime, setEndTime] = useState('20:00');
  const [ruleMode, setRuleMode] = useState<ScheduleRuleMode>('full_block');
  const [limitHours, setLimitHours] = useState('00');
  const [limitMinutes, setLimitMinutes] = useState('30');
  const [limitSeconds, setLimitSeconds] = useState('00');
  const [isRecurring, setIsRecurring] = useState(false);
  const [repeatEveryday, setRepeatEveryday] = useState(false);
  const [repeatDays, setRepeatDays] = useState<boolean[]>([
    true,
    true,
    true,
    true,
    true,
    false,
    false,
  ]);
  const [showDeleteConfirm, setShowDeleteConfirm] = useState(false);
  const fileInputRef = useRef<HTMLInputElement | null>(null);
  const groupList = Object.values(groups).sort((a, b) =>
    a.name.localeCompare(b.name)
  );

  useEffect(() => {
    if (!isOpen) return;
    setShowDeleteConfirm(false);
    setGroupToAdd(groupList[0]?.id || '');
    setAppToAdd(trackedApps[0] || '');
    setCustomExe('');
    setExpandedApp(null);
    setKeywordInputs({});
    setExcludeKeywordInputs({});
    setDuplicateNotices({});

    if (existingSchedule) {
      const initialApps = Array.from(
        new Set(existingSchedule.app_names.map((a) => a.trim()).filter(Boolean))
      );
      setSelectedApps(initialApps);

      const initialRules: Record<string, KeywordConfig> = {};
      for (const app of initialApps) {
        const rule = findAppRule(existingSchedule.app_keyword_rules || {}, app);
        if (
          rule.enabled ||
          rule.keywords.length > 0 ||
          (rule.exclude_keywords?.length || 0) > 0
        ) {
          initialRules[app] = rule;
        }
      }
      setAppKeywordRules(initialRules);

      setSelectedGroupIds([...(existingSchedule.group_ids || [])]);
      setReverseMode(Boolean(existingSchedule.reverse_mode));
      setDate(existingSchedule.date);
      setStartTime(existingSchedule.start_time);
      setEndTime(existingSchedule.end_time);
      setRuleMode(
        existingSchedule.reverse_mode
          ? 'full_block'
          : existingSchedule.rule_mode || 'full_block'
      );
      const total = existingSchedule.time_limit_seconds || 1800;
      setLimitHours(String(Math.floor(total / 3600)).padStart(2, '0'));
      setLimitMinutes(String(Math.floor((total % 3600) / 60)).padStart(2, '0'));
      setLimitSeconds(String(total % 60).padStart(2, '0'));
      setIsRecurring(Boolean(existingSchedule.is_recurring));
      setRepeatEveryday(false);
      setRepeatDays([true, true, true, true, true, false, false]);
    } else {
      setSelectedApps(trackedApps[0] ? [trackedApps[0]] : []);
      setAppKeywordRules({});
      setSelectedGroupIds([]);
      setReverseMode(false);
      setDate(prefilledDate || new Date().toISOString().slice(0, 10));
      setStartTime(prefilledStartTime || '18:00');
      setEndTime(prefilledEndTime || '20:00');
      setRuleMode('full_block');
      setLimitHours('00');
      setLimitMinutes('30');
      setLimitSeconds('00');
      setIsRecurring(false);
      setRepeatEveryday(false);
      setRepeatDays([true, true, true, true, true, false, false]);
    }
  }, [
    isOpen,
    existingSchedule,
    prefilledDate,
    prefilledStartTime,
    prefilledEndTime,
    trackedApps,
  ]); // eslint-disable-line react-hooks/exhaustive-deps

  if (!isOpen) return null;

  const candidateApps = Array.from(
    new Set([...trackedApps, ...selectedApps].filter(Boolean))
  );

  const updateAppRule = (
    appName: string,
    updater: (prev: KeywordConfig) => KeywordConfig
  ) => {
    setAppKeywordRules((prev) => {
      const current = findAppRule(prev, appName);
      const nextMap: Record<string, KeywordConfig> = {};
      const targetNorm = normalizeAppKey(appName);
      for (const [k, v] of Object.entries(prev)) {
        if (normalizeAppKey(k) !== targetNorm) nextMap[k] = v;
      }
      nextMap[appName] = updater(current);
      return nextMap;
    });
  };

  const addAppTarget = (rawApp: string) => {
    const cleaned = rawApp.trim();
    if (!cleaned) return;
    if (isProtectedSelfApp(cleaned)) {
      onShowAlert(
        tClean('error_title'),
        tClean('error_cannot_block_self', { app_name: cleaned }),
        'error'
      );
      return;
    }
    if (!selectedApps.some((a) => normalizeAppKey(a) === normalizeAppKey(cleaned))) {
      setSelectedApps((prev) => [...prev, cleaned]);
    }
  };

  const removeAppTarget = (appName: string) => {
    const targetNorm = normalizeAppKey(appName);
    setSelectedApps((prev) =>
      prev.filter((a) => normalizeAppKey(a) !== targetNorm)
    );
    setAppKeywordRules((prev) => {
      const next: Record<string, KeywordConfig> = {};
      for (const [k, v] of Object.entries(prev)) {
        if (normalizeAppKey(k) !== targetNorm) next[k] = v;
      }
      return next;
    });
    if (expandedApp && normalizeAppKey(expandedApp) === targetNorm) {
      setExpandedApp(null);
    }
  };

  const handleAddAppKeyword = (appName: string) => {
    const raw = (keywordInputs[appName] || '').trim();
    setDuplicateNotices((prev) => {
      const next = { ...prev };
      delete next[appName];
      return next;
    });
    if (!raw) return;

    const rule = findAppRule(appKeywordRules, appName);
    const duplicate = rule.keywords.some((k) =>
      rule.case_sensitive ? k === raw : k.toLowerCase() === raw.toLowerCase()
    );
    if (duplicate) {
      setDuplicateNotices((prev) => ({
        ...prev,
        [appName]: tClean('keyword_dialog_duplicate_keyword_message', {
          keyword: raw,
        }),
      }));
      return;
    }

    updateAppRule(appName, (cur) => ({
      ...cur,
      enabled: true,
      keywords: [...cur.keywords, raw],
    }));
    setKeywordInputs((prev) => ({ ...prev, [appName]: '' }));
  };

  const handleAddAppExcludeKeyword = (appName: string) => {
    const raw = (excludeKeywordInputs[appName] || '').trim();
    setDuplicateNotices((prev) => {
      const next = { ...prev };
      delete next[appName];
      return next;
    });
    if (!raw) return;

    const rule = findAppRule(appKeywordRules, appName);
    const existingExcludes = rule.exclude_keywords || [];
    const duplicate = existingExcludes.some((k) =>
      rule.case_sensitive ? k === raw : k.toLowerCase() === raw.toLowerCase()
    );
    if (duplicate) {
      setDuplicateNotices((prev) => ({
        ...prev,
        [appName]: tClean('keyword_dialog_duplicate_keyword_message', {
          keyword: raw,
        }),
      }));
      return;
    }

    updateAppRule(appName, (cur) => ({
      ...cur,
      enabled: true,
      exclude_keywords: [...(cur.exclude_keywords || []), raw],
    }));
    setExcludeKeywordInputs((prev) => ({ ...prev, [appName]: '' }));
  };

  const handleBrowseFile = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (file) {
      addAppTarget(file.name);
    }
    e.target.value = '';
  };

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const validApps = Array.from(
      new Set(selectedApps.map((a) => a.trim()).filter(Boolean))
    );
    const validGroupIds = Array.from(
      new Set(selectedGroupIds.filter((gid) => Boolean(groups[gid])))
    );
    if (validApps.length === 0 && validGroupIds.length === 0) {
      onShowAlert(
        tClean('error_title'),
        tClean('select_one_app_error'),
        'error'
      );
      return;
    }

    for (const app of validApps) {
      if (isProtectedSelfApp(app)) {
        onShowAlert(
          tClean('error_title'),
          tClean('error_cannot_block_self', { app_name: app }),
          'error'
        );
        return;
      }
    }

    let normStart: string;
    let normEnd: string;
    try {
      normStart = normalizeTimeInput(startTime);
      normEnd = normalizeTimeInput(endTime);
    } catch {
      onShowAlert(tClean('error_title'), tClean('time_format_error'), 'error');
      return;
    }

    if (normStart >= normEnd) {
      onShowAlert(
        tClean('error_title'),
        tClean('start_before_end_error'),
        'error'
      );
      return;
    }

    const effectiveRuleMode: ScheduleRuleMode = reverseMode
      ? 'full_block'
      : ruleMode;
    let limitTotalSeconds = 0;
    if (effectiveRuleMode === 'time_limit') {
      if (
        !/^\d+$/.test(limitHours.trim()) ||
        !/^\d+$/.test(limitMinutes.trim()) ||
        !/^\d+$/.test(limitSeconds.trim())
      ) {
        onShowAlert(
          tClean('error_invalid_input_title'),
          tClean('error_time_limit_format'),
          'error'
        );
        return;
      }
      const h = parseInt(limitHours.trim(), 10);
      const m = parseInt(limitMinutes.trim(), 10);
      const s = parseInt(limitSeconds.trim(), 10);
      if (m >= 60 || s >= 60 || h + m + s === 0) {
        onShowAlert(
          tClean('error_invalid_input_title'),
          tClean('error_time_limit_format'),
          'error'
        );
        return;
      }
      limitTotalSeconds = h * 3600 + m * 60 + s;
    }

    const activeDayIndices = repeatDays
      .map((checked, idx) => (checked ? idx : -1))
      .filter((idx) => idx >= 0);

    if (
      isRecurring &&
      !existingSchedule &&
      !repeatEveryday &&
      activeDayIndices.length === 0
    ) {
      onShowAlert(
        tClean('error_title'),
        tClean('select_one_day_error'),
        'error'
      );
      return;
    }

    const cleanedRules: Record<string, KeywordConfig> = {};
    for (const app of validApps) {
      const rule = findAppRule(appKeywordRules, app);
      if (
        rule.enabled ||
        rule.keywords.length > 0 ||
        (rule.exclude_keywords?.length || 0) > 0
      ) {
        cleanedRules[app] = rule;
      }
    }

    onSave({
      appNames: validApps,
      groupIds: validGroupIds,
      appKeywordRules:
        Object.keys(cleanedRules).length > 0 ? cleanedRules : undefined,
      reverseMode,
      date,
      startTime: normStart,
      endTime: normEnd,
      ruleMode: effectiveRuleMode,
      timeLimitSeconds: limitTotalSeconds,
      isRecurring,
      repeatEveryday,
      repeatDays: activeDayIndices,
      existingSchedule,
    });
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-[#172033]/50 backdrop-blur-[2px] p-4">
      <div className="w-full max-w-[900px] max-h-[90vh] bg-white dark:bg-[#1E293B] border border-[#D0D5DD] dark:border-[#334155] rounded-[12px] shadow-2xl flex flex-col overflow-hidden">
        {/* Header */}
        <div className="px-6 py-4 border-b border-[#E4E7EC] dark:border-[#334155] flex items-center justify-between shrink-0">
          <h2 className="text-[19px] font-bold text-[#182230] dark:text-[#F1F5F9]">
            {existingSchedule
              ? tClean('scheduler_dialog_edit')
              : tClean('scheduler_dialog_create')}
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close schedule editor"
            className="text-[22px] leading-none text-[#667085] dark:text-[#94A3B8] hover:text-[#182230] dark:hover:text-[#F1F5F9] px-1 cursor-pointer"
          >
            ×
          </button>
        </div>

        {/* Form Body */}
        <form
          onSubmit={handleSubmit}
          className="flex flex-col flex-1 min-h-0"
        >
          <div className="flex-1 overflow-y-auto px-6 py-5 space-y-4">
            <div className="grid grid-cols-1 md:grid-cols-[1.2fr_1fr] gap-4 items-start">
              {/* Left Box: APPLICATIONS & GROUPS */}
              <div className="bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] p-4 space-y-2.5">
                <div className="text-[11px] font-bold uppercase tracking-[0.6px] text-[#667085] dark:text-[#94A3B8]">
                  {tClean('scheduler_apps_and_groups')}
                </div>

                {/* App selector & Browse */}
                <div className="flex flex-wrap items-center gap-2">
                  <select
                    aria-label="Select application to add"
                    value={appToAdd}
                    onChange={(e) => setAppToAdd(e.target.value)}
                    className="flex-1 min-w-[160px] h-9 px-3 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[13px] font-medium text-[#344054] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                  >
                    <option value="">{tClean('dropdown_placeholder')}</option>
                    {candidateApps.map((a) => (
                      <option key={a} value={a}>
                        {getDisplayAppTitle(a)} ({a})
                      </option>
                    ))}
                  </select>
                  <button
                    type="button"
                    onClick={() => addAppTarget(appToAdd)}
                    className="px-3 h-9 rounded-[8px] bg-white dark:bg-[#1E293B] border border-[#BFD3FF] dark:border-[#3B82F6]/50 hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 text-[#2563EB] dark:text-[#60A5FA] font-semibold text-[12px] cursor-pointer"
                  >
                    {tClean('scheduler_add_app')}
                  </button>
                  <button
                    type="button"
                    onClick={() => fileInputRef.current?.click()}
                    className="px-3 h-9 rounded-[8px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[#667085] dark:text-[#CBD5E1] font-semibold text-[12px] cursor-pointer"
                  >
                    {tClean('scheduler_browse_exe')}
                  </button>
                </div>

                {/* Custom executable input */}
                <div className="flex gap-2">
                  <input
                    type="text"
                    aria-label="Custom executable name"
                    value={customExe}
                    onChange={(e) => setCustomExe(e.target.value)}
                    onKeyDown={(e) => {
                      if (e.key === 'Enter') {
                        e.preventDefault();
                        addAppTarget(customExe);
                        setCustomExe('');
                      }
                    }}
                    placeholder="e.g. msedge.exe"
                    className="flex-1 h-8 px-3 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[12px] text-[#182230] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                  />
                  <button
                    type="button"
                    onClick={() => {
                      addAppTarget(customExe);
                      setCustomExe('');
                    }}
                    className="px-3 h-8 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] cursor-pointer"
                  >
                    + .exe
                  </button>
                </div>

                {/* Group selector */}
                {groupList.length > 0 && (
                  <div className="flex items-center gap-2">
                    <select
                      aria-label={tClean('group_label')}
                      value={groupToAdd}
                      onChange={(e) => setGroupToAdd(e.target.value)}
                      className="flex-1 h-8 px-2.5 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[12px] text-[#344054] dark:text-[#F1F5F9]"
                    >
                      {groupList.map((g) => (
                        <option key={g.id} value={g.id}>
                          {g.name} ({g.app_names.length})
                        </option>
                      ))}
                    </select>
                    <button
                      type="button"
                      onClick={() => {
                        if (groupToAdd && !selectedGroupIds.includes(groupToAdd)) {
                          setSelectedGroupIds((prev) => [...prev, groupToAdd]);
                        }
                      }}
                      className="px-3 h-8 rounded-[7px] bg-[#F3E8FF] dark:bg-[#4C1D95]/60 text-[#7C3AED] dark:text-[#DDD6FE] font-semibold text-[12px] cursor-pointer"
                    >
                      {tClean('scheduler_add_group')}
                    </button>
                  </div>
                )}

                {/* Selected Apps with Expandable Keyword Filtering */}
                {selectedApps.length > 0 && (
                  <div className="space-y-2 max-h-[420px] overflow-y-auto pr-0.5 pt-0.5">
                    {selectedApps.map((appName) => {
                      const rule = findAppRule(appKeywordRules, appName);
                      const isExpanded =
                        expandedApp !== null &&
                        normalizeAppKey(expandedApp) === normalizeAppKey(appName);
                      const activeKwCount =
                        rule.enabled && rule.keywords.length > 0
                          ? rule.keywords.length
                          : 0;
                      const activeExcCount =
                        rule.enabled && (rule.exclude_keywords?.length || 0) > 0
                          ? rule.exclude_keywords!.length
                          : 0;
                      const dupNotice = duplicateNotices[appName];

                      return (
                        <div
                          key={appName}
                          className="rounded-[9px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] px-3 py-2.5"
                        >
                          <div className="flex items-center justify-between gap-2">
                            <div className="flex items-center gap-2 min-w-0">
                              <span className="text-[13px] font-semibold text-[#182230] dark:text-[#F1F5F9] truncate">
                                {appName}
                              </span>
                              {(activeKwCount > 0 || activeExcCount > 0) && (
                                <span className="px-2 py-0.5 rounded-full bg-[#ECFDF3] dark:bg-[#064E3B] text-[#16865C] dark:text-[#34D399] text-[11px] font-semibold shrink-0">
                                  {[
                                    activeKwCount > 0
                                      ? tClean('group_member_rule_summary', {
                                          count: activeKwCount,
                                        })
                                      : '',
                                    activeExcCount > 0 ? `${activeExcCount} exc` : '',
                                  ]
                                    .filter(Boolean)
                                    .join(' · ')}
                                </span>
                              )}
                            </div>

                            <div className="flex items-center gap-1.5 shrink-0">
                              <button
                                type="button"
                                aria-expanded={isExpanded}
                                aria-label={`${tClean('group_member_keywords_btn')} ${appName}`}
                                onClick={() =>
                                  setExpandedApp(isExpanded ? null : appName)
                                }
                                className={`px-2.5 h-7 rounded-[6px] text-[11px] font-semibold border cursor-pointer transition-colors ${
                                  isExpanded || rule.enabled
                                    ? 'bg-[#EFF6FF] dark:bg-[#1E3A8A]/50 border-[#BFD3FF] dark:border-[#3B82F6]/50 text-[#2563EB] dark:text-[#93C5FD]'
                                    : 'bg-[#F8FAFC] dark:bg-[#0F172A] border-[#E4E7EC] dark:border-[#334155] text-[#344054] dark:text-[#CBD5E1]'
                                }`}
                              >
                                {tClean('group_member_keywords_btn')}
                              </button>
                              <button
                                type="button"
                                aria-label={`Remove ${appName} from schedule`}
                                onClick={() => removeAppTarget(appName)}
                                className="w-7 h-7 rounded-[6px] text-[#667085] hover:text-[#D92D20] hover:bg-[#FEF3F2] dark:hover:bg-[#450A0A] text-[15px] font-bold cursor-pointer"
                              >
                                ×
                              </button>
                            </div>
                          </div>

                          {isExpanded && (
                            <div className="mt-2.5 pt-2.5 border-t border-[#E4E7EC] dark:border-[#334155] space-y-2.5">
                              <label className="inline-flex items-center gap-2 cursor-pointer">
                                <input
                                  type="checkbox"
                                  checked={rule.enabled}
                                  onChange={(e) =>
                                    updateAppRule(appName, (cur) => ({
                                      ...cur,
                                      enabled: e.target.checked,
                                    }))
                                  }
                                  className="w-4 h-4 rounded accent-[#2563EB] cursor-pointer"
                                />
                                <span className="text-[12px] font-medium text-[#344054] dark:text-[#E2E8F0]">
                                  {tClean('keyword_modal_enable')}
                                </span>
                              </label>

                              <div className="flex gap-2">
                                <input
                                  type="text"
                                  aria-label={`${appName} keyword input`}
                                  value={keywordInputs[appName] || ''}
                                  onChange={(e) => {
                                    const val = e.target.value;
                                    setKeywordInputs((prev) => ({
                                      ...prev,
                                      [appName]: val,
                                    }));
                                  }}
                                  onKeyDown={(e) => {
                                    if (e.key === 'Enter') {
                                      e.preventDefault();
                                      handleAddAppKeyword(appName);
                                    }
                                  }}
                                  placeholder={tClean('keyword_modal_placeholder')}
                                  className="flex-1 h-8 px-2.5 rounded-[7px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[12px] text-[#182230] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                                />
                                <button
                                  type="button"
                                  aria-label={`Add keyword for ${appName}`}
                                  onClick={() => handleAddAppKeyword(appName)}
                                  className="px-3 h-8 rounded-[7px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white text-[12px] font-semibold shrink-0 cursor-pointer"
                                >
                                  {tClean('keyword_modal_add')}
                                </button>
                              </div>

                              {dupNotice && (
                                <div className="text-[11px] font-medium text-[#D92D20]">
                                  {dupNotice}
                                </div>
                              )}

                              {rule.keywords.length > 0 && (
                                <div className="flex flex-wrap gap-1.5">
                                  {rule.keywords.map((kw, idx) => (
                                    <span
                                      key={`${kw}-${idx}`}
                                      className="inline-flex items-center gap-1.5 px-2.5 h-6 rounded-full bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[11px] font-medium text-[#344054] dark:text-[#E2E8F0]"
                                    >
                                      <span>{kw}</span>
                                      <button
                                        type="button"
                                        aria-label={`Remove ${kw} from ${appName}`}
                                        onClick={() =>
                                          updateAppRule(appName, (cur) => ({
                                            ...cur,
                                            keywords: cur.keywords.filter(
                                              (_, i) => i !== idx
                                            ),
                                          }))
                                        }
                                        className="text-[#667085] hover:text-[#D92D20] cursor-pointer"
                                      >
                                        ×
                                      </button>
                                    </span>
                                  ))}
                                </div>
                              )}

                              {/* Exception Keywords (Always Ignore) */}
                              <div className="space-y-1.5 pt-1 border-t border-[#E4E7EC] dark:border-[#334155]">
                                <div
                                  className="text-[11px] font-semibold text-[#344054] dark:text-[#CBD5E1]"
                                  title={tClean('tooltip_rule_exclude_keywords')}
                                >
                                  {tClean('keyword_modal_exclude_label')}
                                </div>
                                <div className="flex gap-2">
                                  <input
                                    type="text"
                                    aria-label={`${appName} exception keyword input`}
                                    value={excludeKeywordInputs[appName] || ''}
                                    onChange={(e) => {
                                      const val = e.target.value;
                                      setExcludeKeywordInputs((prev) => ({
                                        ...prev,
                                        [appName]: val,
                                      }));
                                    }}
                                    onKeyDown={(e) => {
                                      if (e.key === 'Enter') {
                                        e.preventDefault();
                                        handleAddAppExcludeKeyword(appName);
                                      }
                                    }}
                                    placeholder={tClean('keyword_modal_exclude_placeholder')}
                                    className="flex-1 h-8 px-2.5 rounded-[7px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[12px] text-[#182230] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                                  />
                                  <button
                                    type="button"
                                    aria-label={`Add exception keyword for ${appName}`}
                                    onClick={() => handleAddAppExcludeKeyword(appName)}
                                    className="px-3 h-8 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#BFD3FF] dark:border-[#3B82F6]/50 hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 text-[#2563EB] dark:text-[#93C5FD] text-[12px] font-semibold shrink-0 cursor-pointer"
                                  >
                                    {tClean('keyword_modal_exclude_add')}
                                  </button>
                                </div>
                                {(rule.exclude_keywords?.length || 0) > 0 && (
                                  <div className="flex flex-wrap gap-1.5">
                                    {(rule.exclude_keywords || []).map((kw, idx) => (
                                      <span
                                        key={`exc-${kw}-${idx}`}
                                        className="inline-flex items-center gap-1.5 px-2.5 h-6 rounded-full bg-[#FFFAEB] dark:bg-[#451A03]/70 border border-[#F59E0B]/60 dark:border-[#D97706] text-[11px] font-medium text-[#B45309] dark:text-[#FDE68A]"
                                      >
                                        <span>{kw}</span>
                                        <button
                                          type="button"
                                          aria-label={`Remove excluded keyword ${kw} from ${appName}`}
                                          onClick={() =>
                                            updateAppRule(appName, (cur) => ({
                                              ...cur,
                                              exclude_keywords: (
                                                cur.exclude_keywords || []
                                              ).filter((_, i) => i !== idx),
                                            }))
                                          }
                                          className="text-[#B45309] dark:text-[#FDE68A] hover:text-[#D92D20] cursor-pointer"
                                        >
                                          ×
                                        </button>
                                      </span>
                                    ))}
                                  </div>
                                )}
                              </div>

                              <div className="flex flex-wrap items-center gap-4 text-[11px]">
                                <label className="inline-flex items-center gap-1.5 cursor-pointer">
                                  <input
                                    type="checkbox"
                                    checked={Boolean(rule.reverse_keywords)}
                                    onChange={(e) =>
                                      updateAppRule(appName, (cur) => ({
                                        ...cur,
                                        reverse_keywords: e.target.checked,
                                      }))
                                    }
                                    className="w-3.5 h-3.5 rounded accent-[#2563EB]"
                                  />
                                  <span className="text-[#344054] dark:text-[#CBD5E1]">
                                    {tClean('keyword_modal_reverse')}
                                  </span>
                                </label>
                                <label className="inline-flex items-center gap-1.5 cursor-pointer">
                                  <input
                                    type="checkbox"
                                    checked={rule.case_sensitive}
                                    onChange={(e) =>
                                      updateAppRule(appName, (cur) => ({
                                        ...cur,
                                        case_sensitive: e.target.checked,
                                      }))
                                    }
                                    className="w-3.5 h-3.5 rounded accent-[#2563EB]"
                                  />
                                  <span className="text-[#344054] dark:text-[#CBD5E1]">
                                    {tClean('keyword_modal_case_sensitive')}
                                  </span>
                                </label>
                              </div>

                              <div className="flex flex-wrap gap-4 text-[11px]">
                                <label className="inline-flex items-center gap-1.5 cursor-pointer">
                                  <input
                                    type="radio"
                                    name={`schedAppBlockMode-${normalizeAppKey(appName)}`}
                                    checked={rule.block_mode === 'full_app'}
                                    onChange={() =>
                                      updateAppRule(appName, (cur) => ({
                                        ...cur,
                                        block_mode: 'full_app',
                                      }))
                                    }
                                    className="w-3.5 h-3.5 accent-[#2563EB]"
                                  />
                                  <span className="text-[#344054] dark:text-[#CBD5E1]">
                                    {tClean('keyword_modal_block_all')}
                                  </span>
                                </label>
                                <label className="inline-flex items-center gap-1.5 cursor-pointer">
                                  <input
                                    type="radio"
                                    name={`schedAppBlockMode-${normalizeAppKey(appName)}`}
                                    checked={rule.block_mode === 'keyword_only'}
                                    onChange={() =>
                                      updateAppRule(appName, (cur) => ({
                                        ...cur,
                                        block_mode: 'keyword_only',
                                      }))
                                    }
                                    className="w-3.5 h-3.5 accent-[#2563EB]"
                                  />
                                  <span className="text-[#344054] dark:text-[#CBD5E1]">
                                    {tClean('keyword_modal_block_kw')}
                                  </span>
                                </label>
                              </div>
                            </div>
                          )}
                        </div>
                      );
                    })}
                  </div>
                )}

                {selectedGroupIds.length > 0 && (
                  <div className="flex flex-wrap gap-1.5 pt-1">
                    {selectedGroupIds.map((gid) => {
                      const grp = groups[gid];
                      if (!grp) return null;
                      return (
                        <span
                          key={gid}
                          className="inline-flex items-center gap-1.5 px-2.5 h-6 rounded-full bg-[#F3E8FF] dark:bg-[#4C1D95]/60 text-[#7C3AED] dark:text-[#DDD6FE] text-[11px] font-semibold"
                        >
                          <span>
                            [{tClean('group_badge')}] {grp.name}
                          </span>
                          <button
                            type="button"
                            onClick={() =>
                              setSelectedGroupIds((prev) =>
                                prev.filter((id) => id !== gid)
                              )
                            }
                            className="hover:text-[#D92D20] cursor-pointer"
                          >
                            ×
                          </button>
                        </span>
                      );
                    })}
                  </div>
                )}

                {selectedApps.length === 0 && selectedGroupIds.length === 0 && (
                  <div className="py-3 px-3 rounded-[8px] bg-white dark:bg-[#1E293B] border border-dashed border-[#D0D5DD] dark:border-[#334155] text-center text-[12px] text-[#667085] dark:text-[#94A3B8]">
                    {tClean('select_one_app_error')}
                  </div>
                )}

                <input
                  ref={fileInputRef}
                  type="file"
                  accept=".exe,.app,.bin,.sh"
                  className="hidden"
                  onChange={handleBrowseFile}
                />
              </div>

              {/* Right Column: DATE & TIME + RULE TYPE */}
              <div className="space-y-4">
              {/* DATE & TIME */}
              <div className="bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] p-4 space-y-3">
                <div className="flex items-center justify-between">
                  <div className="text-[11px] font-bold uppercase tracking-[0.6px] text-[#667085] dark:text-[#94A3B8]">
                    {tClean('scheduler_date_time')}
                  </div>
                  <button
                    type="button"
                    onClick={() => {
                      setStartTime('00:00');
                      setEndTime('23:59');
                    }}
                    className="px-2.5 h-6 rounded-full bg-[#EFF6FF] dark:bg-[#1E3A8A]/60 text-[#2563EB] dark:text-[#93C5FD] text-[11px] font-semibold cursor-pointer"
                  >
                    {tClean('scheduler_all_day_btn')}
                  </button>
                </div>

                <div className="grid grid-cols-1 sm:grid-cols-[1.65fr_0.7fr_0.7fr] gap-2.5">
                  <div>
                    <label className="block text-[12px] font-semibold text-[#667085] dark:text-[#94A3B8] mb-1">
                      {tClean('scheduler_date_label')}
                    </label>
                    <input
                      aria-label={tClean('scheduler_date_label')}
                      type="date"
                      value={date}
                      onChange={(e) => setDate(e.target.value)}
                      required
                      className="w-full h-9 px-2.5 rounded-[8px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[13px] font-medium text-[#344054] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                    />
                  </div>
                  <div>
                    <label className="block text-[12px] font-semibold text-[#667085] dark:text-[#94A3B8] mb-1">
                      {tClean('scheduler_start_label')}
                    </label>
                    <input
                      aria-label={tClean('scheduler_start_label')}
                      type="text"
                      value={startTime}
                      onChange={(e) => setStartTime(e.target.value)}
                      placeholder="18:00"
                      className="w-full h-9 px-2.5 rounded-[8px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[13px] font-medium text-[#344054] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                    />
                  </div>
                  <div>
                    <label className="block text-[12px] font-semibold text-[#667085] dark:text-[#94A3B8] mb-1">
                      {tClean('scheduler_end_label')}
                    </label>
                    <input
                      aria-label={tClean('scheduler_end_label')}
                      type="text"
                      value={endTime}
                      onChange={(e) => setEndTime(e.target.value)}
                      placeholder="20:00"
                      className="w-full h-9 px-2.5 rounded-[8px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[13px] font-medium text-[#344054] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                    />
                  </div>
                </div>
              </div>

            {/* Rule Type: Full block vs Time limit */}
            <div className="bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] p-4 space-y-3">
              {!reverseMode && (
                <>
                  <div className="text-[11px] font-bold uppercase tracking-[0.6px] text-[#667085] dark:text-[#94A3B8]">
                    {tClean('scheduler_rule_mode_label')}
                  </div>

                  <div className="flex flex-wrap gap-3">
                    <label className="flex items-center gap-2 cursor-pointer">
                      <input
                        type="radio"
                        name="scheduleRuleMode"
                        checked={ruleMode === 'full_block'}
                        onChange={() => setRuleMode('full_block')}
                        className="w-4 h-4 accent-[#2563EB] cursor-pointer"
                      />
                      <span className="text-[13px] font-medium text-[#344054] dark:text-[#E2E8F0]">
                        {tClean('scheduler_mode_full_block')}
                      </span>
                    </label>

                    <label className="flex items-center gap-2 cursor-pointer">
                      <input
                        type="radio"
                        name="scheduleRuleMode"
                        checked={ruleMode === 'time_limit'}
                        onChange={() => setRuleMode('time_limit')}
                        className="w-4 h-4 accent-[#2563EB] cursor-pointer"
                      />
                      <span className="text-[13px] font-medium text-[#344054] dark:text-[#E2E8F0]">
                        {tClean('scheduler_mode_time_limit')}
                      </span>
                    </label>
                  </div>

                  {ruleMode === 'time_limit' && (
                    <div className="flex flex-wrap items-center gap-3 pt-1">
                      <span className="text-[12px] font-semibold text-[#667085] dark:text-[#94A3B8]">
                        {tClean('scheduler_time_limit_label')}:
                      </span>
                      <div className="flex items-center gap-1.5 bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[8px] px-3 h-9">
                        <input
                          aria-label="Scheduled limit hours"
                          type="text"
                          inputMode="numeric"
                          value={limitHours}
                          onChange={(e) => setLimitHours(e.target.value)}
                          className="w-8 bg-transparent text-center text-[14px] font-bold text-[#182230] dark:text-[#F1F5F9] focus:outline-none"
                        />
                        <span className="text-[#98A2B3]">:</span>
                        <input
                          aria-label="Scheduled limit minutes"
                          type="text"
                          inputMode="numeric"
                          value={limitMinutes}
                          onChange={(e) => setLimitMinutes(e.target.value)}
                          className="w-8 bg-transparent text-center text-[14px] font-bold text-[#182230] dark:text-[#F1F5F9] focus:outline-none"
                        />
                        <span className="text-[#98A2B3]">:</span>
                        <input
                          aria-label="Scheduled limit seconds"
                          type="text"
                          inputMode="numeric"
                          value={limitSeconds}
                          onChange={(e) => setLimitSeconds(e.target.value)}
                          className="w-8 bg-transparent text-center text-[14px] font-bold text-[#182230] dark:text-[#F1F5F9] focus:outline-none"
                        />
                      </div>
                    </div>
                  )}
                </>
              )}

              <div
                className={`${!reverseMode ? 'pt-2.5 mt-2 border-t border-[#E4E7EC] dark:border-[#334155]' : ''} ${
                  reverseMode ? 'bg-[#FFFBEB] dark:bg-[#451A03]/45 p-2.5 rounded-[7px]' : ''
                }`}
              >
                <label className="flex items-start gap-2 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={reverseMode}
                    onChange={(e) => {
                      const checked = e.target.checked;
                      setReverseMode(checked);
                      if (checked) {
                        setRuleMode('full_block');
                      }
                    }}
                    className="w-4 h-4 mt-0.5 rounded accent-[#D97706] cursor-pointer"
                  />
                  <div>
                    <div className="text-[12.5px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                      {tClean('scheduler_reverse_check')}
                    </div>
                    <div className="text-[11px] text-[#667085] dark:text-[#94A3B8]">
                      {tClean('scheduler_reverse_hint')}
                    </div>
                  </div>
                </label>
              </div>
            </div>
              </div>
            </div>

            {/* Repeat Controls */}
            {!existingSchedule && (
              <div className="space-y-3 pt-1">
                <div className="flex flex-wrap items-center gap-6">
                  <label className="flex items-center gap-2.5 cursor-pointer">
                    <input
                      type="checkbox"
                      checked={isRecurring}
                      onChange={(e) => setIsRecurring(e.target.checked)}
                      className="w-[18px] h-[18px] rounded accent-[#2563EB] cursor-pointer"
                    />
                    <span className="text-[13px] text-[#344054] dark:text-[#E2E8F0]">
                      {tClean('scheduler_repeat_block')}
                    </span>
                  </label>

                  {isRecurring && (
                    <label className="flex items-center gap-2.5 cursor-pointer">
                      <input
                        type="checkbox"
                        checked={repeatEveryday}
                        onChange={(e) => setRepeatEveryday(e.target.checked)}
                        className="w-[18px] h-[18px] rounded accent-[#2563EB] cursor-pointer"
                      />
                      <span className="text-[12px] text-[#344054] dark:text-[#CBD5E1]">
                        {tClean('scheduler_every_day')}
                      </span>
                    </label>
                  )}
                </div>

                {isRecurring && !repeatEveryday && (
                  <div className="flex flex-wrap items-center gap-3">
                    <span className="text-[12px] font-semibold text-[#667085] dark:text-[#94A3B8]">
                      {tClean('scheduler_repeat_on')}
                    </span>
                    <div className="flex items-center gap-1.5">
                      {DAY_KEYS.map((key, idx) => {
                        const active = repeatDays[idx];
                        return (
                          <button
                            key={key}
                            type="button"
                            onClick={() => {
                              const next = [...repeatDays];
                              next[idx] = !next[idx];
                              setRepeatDays(next);
                            }}
                            className={`px-2.5 h-[30px] rounded-[7px] text-[12px] font-semibold border transition-colors cursor-pointer ${
                              active
                                ? 'bg-[#2563EB] border-[#2563EB] text-white'
                                : 'bg-white dark:bg-[#0F172A] border-[#E4E7EC] dark:border-[#334155] text-[#667085] dark:text-[#94A3B8] hover:bg-[#F8FAFC] dark:hover:bg-[#334155]'
                            }`}
                          >
                            {tClean(key)}
                          </button>
                        );
                      })}
                    </div>
                  </div>
                )}
              </div>
            )}

            {/* Delete Confirmation Banner */}
            {existingSchedule && showDeleteConfirm && (
              <div className="bg-[#FEF3F2] dark:bg-[#450A0A] border border-[#FECACA] dark:border-[#7F1D1D] rounded-[9px] p-4 flex flex-wrap items-center justify-between gap-3">
                <div className="text-[13px] font-medium text-[#182230] dark:text-[#FECACA]">
                  {existingSchedule.is_recurring
                    ? tClean('delete_recurring_prompt')
                    : tClean('confirm_delete_prompt')}
                </div>
                <div className="flex items-center gap-2">
                  {existingSchedule.is_recurring ? (
                    <>
                      <button
                        type="button"
                        onClick={() => onDelete(existingSchedule, 'single')}
                        className="px-3.5 h-8 rounded-[8px] bg-[#D92D20] hover:bg-[#B91C1C] text-white font-semibold text-[12px] cursor-pointer"
                      >
                        {tClean('delete_this_only_button')}
                      </button>
                      <button
                        type="button"
                        onClick={() => onDelete(existingSchedule, 'all')}
                        className="px-3.5 h-8 rounded-[8px] bg-[#B91C1C] hover:bg-[#991B1B] text-white font-semibold text-[12px] cursor-pointer"
                      >
                        {tClean('scheduler_delete_series')}
                      </button>
                    </>
                  ) : (
                    <button
                      type="button"
                      onClick={() => onDelete(existingSchedule, 'single')}
                      className="px-3.5 h-8 rounded-[8px] bg-[#D92D20] hover:bg-[#B91C1C] text-white font-semibold text-[12px] cursor-pointer"
                    >
                      {tClean('scheduler_delete_block')}
                    </button>
                  )}
                  <button
                    type="button"
                    onClick={() => setShowDeleteConfirm(false)}
                    className="px-3 h-8 rounded-[8px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] cursor-pointer"
                  >
                    {tClean('scheduler_cancel')}
                  </button>
                </div>
              </div>
            )}
          </div>

          {/* Footer Buttons */}
          <div className="px-6 py-3.5 border-t border-[#E4E7EC] dark:border-[#334155] bg-white dark:bg-[#1E293B] flex items-center justify-end gap-2.5 shrink-0">
            {existingSchedule && !showDeleteConfirm && (
              <button
                type="button"
                onClick={() => setShowDeleteConfirm(true)}
                className="px-5 h-8 rounded-[8px] bg-[#D92D20] hover:bg-[#B91C1C] text-white font-semibold text-[12px] cursor-pointer"
              >
                {tClean('scheduler_delete_block')}
              </button>
            )}
            <button
              type="button"
              onClick={onClose}
              className="px-5 h-8 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] cursor-pointer"
            >
              {tClean('scheduler_cancel')}
            </button>
            <button
              type="submit"
              className="px-6 h-8 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] cursor-pointer"
            >
              {existingSchedule
                ? tClean('scheduler_save_changes')
                : tClean('create_button')}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
};
