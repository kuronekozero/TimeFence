import React, { useEffect, useRef, useState } from 'react';
import type {
  ActiveLimitEditorDraft,
  AppGroup,
  BackgroundConfig,
  KeywordConfig,
  TimerScheduleType,
  TimerTargetType,
} from '../types';
import {
  getDisplayAppTitle,
  getTodayIsoDate,
  isProtectedSelfApp,
} from '../utils/formatters';

export interface ActiveLimitSavePayload {
  editingTimerId?: string | null;
  targetType: TimerTargetType;
  appName: string;
  groupId: string | null;
  hours: string;
  minutes: string;
  seconds: string;
  keepUsage: boolean;
  scheduleType: TimerScheduleType;
  activeDays: number[];
  specificDate: string;
  reverseMode: boolean;
  keywordConfig: KeywordConfig;
  backgroundConfig: BackgroundConfig;
}

interface ActiveLimitModalProps {
  draft: ActiveLimitEditorDraft | null;
  trackedApps: string[];
  groups: Record<string, AppGroup>;
  includePreviousUsageDefault: boolean;
  onClose: () => void;
  onSave: (payload: ActiveLimitSavePayload) => boolean;
  onAddCustomApp: (appName: string) => void;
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

export const ActiveLimitModal: React.FC<ActiveLimitModalProps> = ({
  draft,
  trackedApps,
  groups,
  includePreviousUsageDefault,
  onClose,
  onSave,
  onAddCustomApp,
  onShowAlert,
  tClean,
}) => {
  const [targetType, setTargetType] = useState<TimerTargetType>('app');
  const [selectedApp, setSelectedApp] = useState('');
  const [selectedGroupId, setSelectedGroupId] = useState('');
  const [customAppName, setCustomAppName] = useState('');
  const [hours, setHours] = useState('01');
  const [minutes, setMinutes] = useState('00');
  const [seconds, setSeconds] = useState('00');
  const [keepUsage, setKeepUsage] = useState(includePreviousUsageDefault);
  const [scheduleType, setScheduleType] = useState<TimerScheduleType>('every_day');
  const [activeDays, setActiveDays] = useState<boolean[]>([
    true,
    true,
    true,
    true,
    true,
    false,
    false,
  ]);
  const [specificDate, setSpecificDate] = useState(getTodayIsoDate());
  const [reverseMode, setReverseMode] = useState(false);

  // Keyword & background rules
  const [kwEnabled, setKwEnabled] = useState(false);
  const [kwReverse, setKwReverse] = useState(false);
  const [keywords, setKeywords] = useState<string[]>([]);
  const [newKeyword, setNewKeyword] = useState('');
  const [excludeKeywords, setExcludeKeywords] = useState<string[]>([]);
  const [newExcludeKeyword, setNewExcludeKeyword] = useState('');
  const [kwCaseSensitive, setKwCaseSensitive] = useState(false);
  const [kwBlockMode, setKwBlockMode] = useState<'full_app' | 'keyword_only'>('full_app');
  const [bgEnabled, setBgEnabled] = useState(false);

  const fileInputRef = useRef<HTMLInputElement | null>(null);
  const groupList = Object.values(groups).sort((a, b) => a.name.localeCompare(b.name));

  useEffect(() => {
    if (!draft) return;
    setTargetType(draft.initialTargetType || 'app');
    setSelectedApp(draft.initialApp || trackedApps[0] || '');
    setSelectedGroupId(draft.initialGroupId || groupList[0]?.id || '');
    setCustomAppName('');
    setHours(draft.initialHours ?? '00');
    setMinutes(draft.initialMinutes ?? '30');
    setSeconds(draft.initialSeconds ?? '00');
    setKeepUsage(includePreviousUsageDefault);
    setScheduleType(draft.initialScheduleType || 'every_day');

    const dayIndices = draft.initialActiveDays || [0, 1, 2, 3, 4];
    setActiveDays(
      Array.from({ length: 7 }, (_, i) =>
        draft.initialScheduleType === 'days_of_week' ? dayIndices.includes(i) : i < 5
      )
    );
    setSpecificDate(draft.initialSpecificDate || getTodayIsoDate());
    setReverseMode(Boolean(draft.initialReverseMode));

    const kw = draft.initialKeywordConfig;
    setKwEnabled(Boolean(kw?.enabled));
    setKwReverse(Boolean(kw?.reverse_keywords));
    setKeywords(kw?.keywords ? [...kw.keywords] : []);
    setNewKeyword('');
    setExcludeKeywords(kw?.exclude_keywords ? [...kw.exclude_keywords] : []);
    setNewExcludeKeyword('');
    setKwCaseSensitive(Boolean(kw?.case_sensitive));
    setKwBlockMode(kw?.block_mode || 'full_app');
    setBgEnabled(Boolean(draft.initialBackgroundConfig?.enabled));
  }, [draft, includePreviousUsageDefault]); // eslint-disable-line react-hooks/exhaustive-deps

  if (!draft) return null;

  const isEdit = draft.mode === 'edit';
  const hideTargetSelector = isEdit || Boolean(draft.lockTarget);
  const selectedGroupObj = selectedGroupId ? groups[selectedGroupId] : undefined;
  const allDropdownApps = Array.from(
    new Set([...trackedApps, selectedApp].filter(Boolean))
  );

  const handleBrowseExe = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (file) {
      if (isProtectedSelfApp(file.name)) {
        onShowAlert(
          tClean('error_title'),
          tClean('error_cannot_block_self', { app_name: file.name }),
          'error'
        );
      } else {
        onAddCustomApp(file.name);
        setSelectedApp(file.name);
      }
    }
    e.target.value = '';
  };

  const handleAddCustomExe = () => {
    const cleaned = customAppName.trim();
    if (!cleaned) return;
    if (isProtectedSelfApp(cleaned)) {
      onShowAlert(
        tClean('error_title'),
        tClean('error_cannot_block_self', { app_name: cleaned }),
        'error'
      );
      return;
    }
    onAddCustomApp(cleaned);
    setSelectedApp(cleaned);
    setCustomAppName('');
  };

  const handleAddKeyword = (e?: React.FormEvent) => {
    e?.preventDefault();
    const trimmed = newKeyword.trim();
    if (!trimmed) return;
    const exists = keywords.some((k) =>
      kwCaseSensitive ? k === trimmed : k.toLowerCase() === trimmed.toLowerCase()
    );
    if (exists) {
      onShowAlert(
        tClean('keyword_dialog_duplicate_keyword_title'),
        tClean('keyword_dialog_duplicate_keyword_message', { keyword: trimmed }),
        'warning'
      );
      return;
    }
    setKeywords((prev) => [...prev, trimmed]);
    setNewKeyword('');
  };

  const handleAddExcludeKeyword = (e?: React.FormEvent) => {
    e?.preventDefault();
    const trimmed = newExcludeKeyword.trim();
    if (!trimmed) return;
    const exists = excludeKeywords.some((k) =>
      kwCaseSensitive ? k === trimmed : k.toLowerCase() === trimmed.toLowerCase()
    );
    if (exists) {
      onShowAlert(
        tClean('keyword_dialog_duplicate_keyword_title'),
        tClean('keyword_dialog_duplicate_keyword_message', { keyword: trimmed }),
        'warning'
      );
      return;
    }
    setExcludeKeywords((prev) => [...prev, trimmed]);
    setNewExcludeKeyword('');
  };

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const selectedDayIndices = activeDays
      .map((checked, idx) => (checked ? idx : -1))
      .filter((idx) => idx >= 0);

    const emittedKwConfig: KeywordConfig =
      targetType === 'group'
        ? {
            enabled: false,
            keywords: [],
            exclude_keywords: [],
            case_sensitive: false,
            block_mode: 'full_app',
            reverse_keywords: false,
          }
        : {
            enabled: kwEnabled,
            keywords,
            exclude_keywords: excludeKeywords,
            case_sensitive: kwCaseSensitive,
            block_mode: kwBlockMode,
            reverse_keywords: kwReverse,
          };

    const ok = onSave({
      editingTimerId: draft.editingTimerId,
      targetType,
      appName: targetType === 'app' ? selectedApp : '',
      groupId: targetType === 'group' ? selectedGroupId || null : null,
      hours: hours.trim() || '0',
      minutes: minutes.trim() || '0',
      seconds: seconds.trim() || '0',
      keepUsage: isEdit ? true : keepUsage,
      scheduleType,
      activeDays: selectedDayIndices,
      specificDate,
      reverseMode,
      keywordConfig: emittedKwConfig,
      backgroundConfig: {
        enabled: bgEnabled,
      },
    });
    if (ok) {
      onClose();
    }
  };

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-[#172033]/50 backdrop-blur-[2px] p-4"
      role="dialog"
      aria-modal="true"
      aria-labelledby="active-limit-modal-title"
    >
      <div className="w-full max-w-[780px] max-h-[92vh] bg-white dark:bg-[#1E293B] border border-[#D0D5DD] dark:border-[#334155] rounded-[14px] shadow-2xl flex flex-col overflow-hidden">
        {/* Header */}
        <div className="px-6 py-4 border-b border-[#E4E7EC] dark:border-[#334155] flex items-center justify-between shrink-0">
          <h2
            id="active-limit-modal-title"
            className="text-[20px] font-bold text-[#182230] dark:text-[#F1F5F9]"
          >
            {isEdit
              ? tClean('limit_editor_edit_title')
              : tClean('limit_editor_create_title')}
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close active limit dialog"
            className="text-[22px] leading-none text-[#667085] dark:text-[#94A3B8] hover:text-[#182230] dark:hover:text-[#F1F5F9] px-1 cursor-pointer"
          >
            ×
          </button>
        </div>

        <form onSubmit={handleSubmit} className="flex flex-col flex-1 min-h-0">
          <div className="flex-1 overflow-y-auto px-6 py-5 space-y-4">
          {/* Target: Read-only compact card when locked/editing, full selector only for Group / Reverse limit */}
          {hideTargetSelector ? (
            <div className="bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] px-4 py-3 flex items-center justify-between gap-3">
              <div className="min-w-0">
                <div className="text-[11px] font-bold uppercase tracking-[0.8px] text-[#667085] dark:text-[#94A3B8]">
                  {tClean('limit_editor_target')}
                </div>
                <div className="text-[15px] font-semibold text-[#182230] dark:text-[#F1F5F9] truncate mt-0.5">
                  {targetType === 'group'
                    ? selectedGroupObj?.name || selectedGroupId || tClean('group_label')
                    : selectedApp
                      ? `${getDisplayAppTitle(selectedApp)} (${selectedApp})`
                      : tClean('dashboard_app_label')}
                </div>
              </div>
              <span className="px-2.5 py-0.5 rounded-full bg-[#EFF6FF] dark:bg-[#1E3A8A]/50 text-[#2563EB] dark:text-[#93C5FD] text-[11px] font-semibold shrink-0">
                {targetType === 'group'
                  ? (selectedGroupObj?.app_names.length || 0) === 1
                    ? tClean('group_member_singular', { count: 1 })
                    : tClean('group_member_plural', {
                        count: selectedGroupObj?.app_names.length || 0,
                      })
                  : tClean('dashboard_app_label')}
              </span>
            </div>
          ) : (
            <div className="bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-4 space-y-3">
              <div className="text-[11px] font-bold uppercase tracking-[0.8px] text-[#667085] dark:text-[#94A3B8]">
                {tClean('limit_editor_target')}
              </div>

              <div className="flex flex-wrap items-center gap-4">
                <label className="inline-flex items-center gap-2 cursor-pointer">
                  <input
                    type="radio"
                    name="limitTargetType"
                    checked={targetType === 'app'}
                    onChange={() => setTargetType('app')}
                    className="w-4 h-4 accent-[#2563EB] cursor-pointer"
                  />
                  <span className="text-[13px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                    {tClean('dashboard_app_label')}
                  </span>
                </label>

                <label className="inline-flex items-center gap-2 cursor-pointer">
                  <input
                    type="radio"
                    name="limitTargetType"
                    checked={targetType === 'group'}
                    onChange={() => {
                      setTargetType('group');
                      if (!selectedGroupId && groupList.length > 0) {
                        setSelectedGroupId(groupList[0].id);
                      }
                    }}
                    className="w-4 h-4 accent-[#2563EB] cursor-pointer"
                  />
                  <span className="text-[13px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                    {tClean('group_target_label')}
                  </span>
                </label>
              </div>

              {targetType === 'app' ? (
                <div className="space-y-2">
                  <div className="flex flex-wrap gap-2">
                    <select
                      aria-label={tClean('dashboard_app_label')}
                      value={selectedApp}
                      onChange={(e) => setSelectedApp(e.target.value)}
                      className="flex-1 min-w-[200px] h-9 px-3 rounded-[8px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[13px] font-medium text-[#182230] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                    >
                      <option value="">{tClean('dropdown_placeholder')}</option>
                      {allDropdownApps.map((app) => (
                        <option key={app} value={app}>
                          {getDisplayAppTitle(app)} ({app})
                        </option>
                      ))}
                    </select>
                    <input
                      ref={fileInputRef}
                      type="file"
                      accept=".exe,.app,.bin,.sh"
                      className="hidden"
                      onChange={handleBrowseExe}
                    />
                    <button
                      type="button"
                      onClick={() => fileInputRef.current?.click()}
                      className="px-3.5 h-9 rounded-[8px] bg-white dark:bg-[#1E293B] border border-[#BFD3FF] dark:border-[#3B82F6]/50 text-[#2563EB] dark:text-[#60A5FA] hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 font-semibold text-[12px] cursor-pointer"
                    >
                      {tClean('browse_button')}
                    </button>
                  </div>

                  <div className="flex gap-2">
                    <input
                      type="text"
                      value={customAppName}
                      onChange={(e) => setCustomAppName(e.target.value)}
                      placeholder="e.g. notepad.exe"
                      className="flex-1 h-8 px-3 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[12px] text-[#182230] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                    />
                    <button
                      type="button"
                      onClick={handleAddCustomExe}
                      className="px-3 h-8 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[#344054] dark:text-[#E2E8F0] hover:bg-[#EEF2F6] text-[12px] font-semibold cursor-pointer"
                    >
                      + .exe
                    </button>
                  </div>
                </div>
              ) : (
                <div>
                  {groupList.length === 0 ? (
                    <p className="text-[12px] text-[#B7791F] dark:text-[#FBBF24]">
                      {tClean('group_none_hint')}
                    </p>
                  ) : (
                    <select
                      aria-label={tClean('group_label')}
                      value={selectedGroupId}
                      onChange={(e) => setSelectedGroupId(e.target.value)}
                      className="w-full h-9 px-3 rounded-[8px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[13px] font-medium text-[#182230] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                    >
                      <option value="">{tClean('group_dropdown_placeholder')}</option>
                      {groupList.map((g) => (
                        <option key={g.id} value={g.id}>
                          {g.name} ({g.app_names.join(', ')})
                        </option>
                      ))}
                    </select>
                  )}
                </div>
              )}
            </div>
          )}

          {/* Time Budget + Schedule */}
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <div className="bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-4">
              <div className="text-[12px] font-semibold text-[#344054] dark:text-[#E2E8F0] mb-2">
                {tClean('dashboard_daily_limit_label')}
              </div>
              <div className="flex items-center justify-around bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[8px] px-3 py-2.5">
                <div className="flex flex-col items-center w-14">
                  <input
                    aria-label="Hours"
                    type="text"
                    inputMode="numeric"
                    value={hours}
                    onChange={(e) => setHours(e.target.value)}
                    className="w-full bg-transparent text-center text-[22px] font-bold text-[#182230] dark:text-[#F1F5F9] focus:outline-none"
                  />
                  <span className="text-[10px] font-bold text-[#667085] dark:text-[#94A3B8]">
                    {tClean('dashboard_hours_short')}
                  </span>
                </div>
                <span className="text-[18px] text-[#98A2B3] pb-3">:</span>
                <div className="flex flex-col items-center w-14">
                  <input
                    aria-label="Minutes"
                    type="text"
                    inputMode="numeric"
                    value={minutes}
                    onChange={(e) => setMinutes(e.target.value)}
                    className="w-full bg-transparent text-center text-[22px] font-bold text-[#182230] dark:text-[#F1F5F9] focus:outline-none"
                  />
                  <span className="text-[10px] font-bold text-[#667085] dark:text-[#94A3B8]">
                    {tClean('dashboard_minutes_short')}
                  </span>
                </div>
                <span className="text-[18px] text-[#98A2B3] pb-3">:</span>
                <div className="flex flex-col items-center w-14">
                  <input
                    aria-label="Seconds"
                    type="text"
                    inputMode="numeric"
                    value={seconds}
                    onChange={(e) => setSeconds(e.target.value)}
                    className="w-full bg-transparent text-center text-[22px] font-bold text-[#182230] dark:text-[#F1F5F9] focus:outline-none"
                  />
                  <span className="text-[10px] font-bold text-[#667085] dark:text-[#94A3B8]">
                    {tClean('dashboard_seconds_short')}
                  </span>
                </div>
              </div>

              {!isEdit && !reverseMode && (
                <label className="inline-flex items-center gap-2 mt-3 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={keepUsage}
                    onChange={(e) => setKeepUsage(e.target.checked)}
                    className="w-4 h-4 rounded accent-[#2563EB] cursor-pointer"
                  />
                  <span className="text-[12px] text-[#344054] dark:text-[#CBD5E1]">
                    {tClean('keep_usage_checkbox')}
                  </span>
                </label>
              )}
            </div>

            {/* Active Schedule Mode */}
            <div className="bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-4 space-y-2.5">
              <div className="text-[12px] font-semibold text-[#344054] dark:text-[#E2E8F0]">
                {tClean('dashboard_schedule_mode_label')}
              </div>

              <div className="flex flex-wrap gap-1.5">
                {(
                  [
                    ['every_day', 'dashboard_schedule_everyday'],
                    ['days_of_week', 'dashboard_schedule_days'],
                    ['specific_date', 'dashboard_schedule_once'],
                  ] as const
                ).map(([mode, labelKey]) => (
                  <button
                    key={mode}
                    type="button"
                    onClick={() => setScheduleType(mode)}
                    className={`px-2.5 h-7 rounded-[6px] text-[11px] font-semibold border cursor-pointer transition-colors ${
                      scheduleType === mode
                        ? 'bg-[#2563EB] border-[#2563EB] text-white'
                        : 'bg-white dark:bg-[#1E293B] border-[#E4E7EC] dark:border-[#334155] text-[#667085] dark:text-[#94A3B8]'
                    }`}
                  >
                    {tClean(labelKey)}
                  </button>
                ))}
              </div>

              {scheduleType === 'days_of_week' && (
                <div className="flex flex-wrap gap-1 pt-1">
                  {DAY_KEYS.map((key, idx) => (
                    <button
                      key={key}
                      type="button"
                      onClick={() => {
                        const next = [...activeDays];
                        next[idx] = !next[idx];
                        setActiveDays(next);
                      }}
                      className={`px-2 h-7 rounded-[6px] text-[11px] font-semibold border cursor-pointer ${
                        activeDays[idx]
                          ? 'bg-[#2563EB] border-[#2563EB] text-white'
                          : 'bg-white dark:bg-[#1E293B] border-[#E4E7EC] dark:border-[#334155] text-[#667085] dark:text-[#94A3B8]'
                      }`}
                    >
                      {tClean(key)}
                    </button>
                  ))}
                </div>
              )}

              {scheduleType === 'specific_date' && (
                <input
                  aria-label={tClean('dashboard_specific_date_label')}
                  type="date"
                  value={specificDate}
                  onChange={(e) => setSpecificDate(e.target.value)}
                  className="w-full h-8 px-2.5 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[12px] text-[#182230] dark:text-[#F1F5F9]"
                />
              )}
            </div>
          </div>

          {/* Reverse Mode Section */}
          <div
            className={`rounded-[10px] border p-4 transition-colors ${
              reverseMode
                ? 'bg-[#FFFBEB] dark:bg-[#451A03]/45 border-[#F59E0B] dark:border-[#D97706]'
                : 'bg-[#F8FAFC] dark:bg-[#0F172A] border-[#E4E7EC] dark:border-[#334155]'
            }`}
          >
            <label className="flex items-start gap-2.5 cursor-pointer">
              <input
                type="checkbox"
                checked={reverseMode}
                onChange={(e) => setReverseMode(e.target.checked)}
                className="w-4 h-4 mt-0.5 rounded accent-[#D97706] cursor-pointer"
              />
              <div>
                <div className="text-[13px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                  {tClean('reverse_mode_check')}
                </div>
                <p className="text-[11px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
                  {tClean('reverse_mode_hint')}
                </p>
              </div>
            </label>
          </div>

          {/* Keyword & Background Rules (Keyword controls hidden for group targets) */}
          <div className="bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-4 space-y-3">
            <div className="text-[11px] font-bold uppercase tracking-[0.8px] text-[#667085] dark:text-[#94A3B8]">
              {targetType === 'group'
                ? tClean('keyword_modal_bg_detect')
                : tClean('limit_editor_keywords_section')}
            </div>

            <div className="flex flex-wrap gap-5">
              {targetType !== 'group' && (
                <label className="inline-flex items-center gap-2 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={kwEnabled}
                    onChange={(e) => setKwEnabled(e.target.checked)}
                    className="w-4 h-4 rounded accent-[#2563EB] cursor-pointer"
                  />
                  <span className="text-[13px] font-medium text-[#344054] dark:text-[#E2E8F0]">
                    {tClean('keyword_modal_enable')}
                  </span>
                </label>
              )}

              <label className="inline-flex items-center gap-2 cursor-pointer">
                <input
                  type="checkbox"
                  checked={bgEnabled}
                  onChange={(e) => setBgEnabled(e.target.checked)}
                  className="w-4 h-4 rounded accent-[#2563EB] cursor-pointer"
                />
                <span className="text-[13px] font-medium text-[#344054] dark:text-[#E2E8F0]">
                  {tClean('keyword_modal_bg_detect')}
                </span>
              </label>
            </div>

            {targetType === 'group' && (
              <p className="text-[12px] text-[#667085] dark:text-[#94A3B8]">
                {tClean('group_keywords_managed_note')}
              </p>
            )}

            {targetType !== 'group' && kwEnabled && (
              <div className="space-y-3 pt-1">
                <div className="flex gap-2">
                  <input
                    type="text"
                    value={newKeyword}
                    onChange={(e) => setNewKeyword(e.target.value)}
                    onKeyDown={(e) => {
                      if (e.key === 'Enter') {
                        e.preventDefault();
                        handleAddKeyword();
                      }
                    }}
                    placeholder={tClean('keyword_modal_placeholder')}
                    className="flex-1 h-8 px-3 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[12px] text-[#182230] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                  />
                  <button
                    type="button"
                    onClick={() => handleAddKeyword()}
                    className="px-3.5 h-8 rounded-[7px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] cursor-pointer"
                  >
                    {tClean('keyword_modal_add')}
                  </button>
                </div>

                {keywords.length > 0 && (
                  <div className="flex flex-wrap gap-1.5">
                    {keywords.map((kw, idx) => (
                      <span
                        key={`${kw}-${idx}`}
                        className="inline-flex items-center gap-1.5 px-2.5 h-7 rounded-full bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[12px] font-medium text-[#344054] dark:text-[#E2E8F0]"
                      >
                        <span>{kw}</span>
                        <button
                          type="button"
                          aria-label={`Remove keyword ${kw}`}
                          onClick={() => setKeywords((p) => p.filter((_, i) => i !== idx))}
                          className="text-[#667085] hover:text-[#D92D20] cursor-pointer"
                        >
                          ×
                        </button>
                      </span>
                    ))}
                  </div>
                )}

                {/* Exception Keywords (Always Ignore) */}
                <div className="pt-1 space-y-2 border-t border-[#E4E7EC] dark:border-[#334155]">
                  <label
                    htmlFor="active-limit-exclude-input"
                    className="block text-[12px] font-semibold text-[#344054] dark:text-[#E2E8F0]"
                    title={tClean('tooltip_rule_exclude_keywords')}
                  >
                    {tClean('keyword_modal_exclude_label')}
                  </label>
                  <div className="flex gap-2">
                    <input
                      id="active-limit-exclude-input"
                      type="text"
                      value={newExcludeKeyword}
                      onChange={(e) => setNewExcludeKeyword(e.target.value)}
                      onKeyDown={(e) => {
                        if (e.key === 'Enter') {
                          e.preventDefault();
                          handleAddExcludeKeyword();
                        }
                      }}
                      placeholder={tClean('keyword_modal_exclude_placeholder')}
                      className="flex-1 h-8 px-3 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[12px] text-[#182230] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                    />
                    <button
                      type="button"
                      onClick={() => handleAddExcludeKeyword()}
                      className="px-3.5 h-8 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#BFD3FF] dark:border-[#3B82F6]/50 hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 text-[#2563EB] dark:text-[#93C5FD] font-semibold text-[12px] shrink-0 cursor-pointer"
                    >
                      {tClean('keyword_modal_exclude_add')}
                    </button>
                  </div>
                  <p className="text-[11px] text-[#667085] dark:text-[#94A3B8]">
                    {tClean('keyword_modal_exclude_hint')}
                  </p>
                  {excludeKeywords.length > 0 && (
                    <div className="flex flex-wrap gap-1.5">
                      {excludeKeywords.map((kw, idx) => (
                        <span
                          key={`exc-${kw}-${idx}`}
                          className="inline-flex items-center gap-1.5 px-2.5 h-7 rounded-full bg-[#FFFAEB] dark:bg-[#451A03]/70 border border-[#F59E0B]/60 dark:border-[#D97706] text-[12px] font-medium text-[#B45309] dark:text-[#FDE68A]"
                        >
                          <span>{kw}</span>
                          <button
                            type="button"
                            aria-label={`Remove excluded keyword ${kw}`}
                            onClick={() =>
                              setExcludeKeywords((p) => p.filter((_, i) => i !== idx))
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

                <div className="flex flex-wrap items-center gap-4 text-[12px]">
                  <label className="inline-flex items-center gap-1.5 cursor-pointer">
                    <input
                      type="checkbox"
                      checked={kwReverse}
                      onChange={(e) => setKwReverse(e.target.checked)}
                      className="w-3.5 h-3.5 rounded accent-[#2563EB]"
                    />
                    <span className="text-[#344054] dark:text-[#CBD5E1]">
                      {tClean('keyword_modal_reverse')}
                    </span>
                  </label>
                  <label className="inline-flex items-center gap-1.5 cursor-pointer">
                    <input
                      type="checkbox"
                      checked={kwCaseSensitive}
                      onChange={(e) => setKwCaseSensitive(e.target.checked)}
                      className="w-3.5 h-3.5 rounded accent-[#2563EB]"
                    />
                    <span className="text-[#344054] dark:text-[#CBD5E1]">
                      {tClean('keyword_modal_case_sensitive')}
                    </span>
                  </label>
                </div>

                <div className="flex flex-wrap gap-4 text-[12px]">
                  <label className="inline-flex items-center gap-1.5 cursor-pointer">
                    <input
                      type="radio"
                      name="activeLimitKwBlockMode"
                      checked={kwBlockMode === 'full_app'}
                      onChange={() => setKwBlockMode('full_app')}
                      className="w-3.5 h-3.5 accent-[#2563EB]"
                    />
                    <span className="text-[#344054] dark:text-[#CBD5E1]">
                      {tClean('keyword_modal_block_all')}
                    </span>
                  </label>
                  <label className="inline-flex items-center gap-1.5 cursor-pointer">
                    <input
                      type="radio"
                      name="activeLimitKwBlockMode"
                      checked={kwBlockMode === 'keyword_only'}
                      onChange={() => setKwBlockMode('keyword_only')}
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

          </div>

          {/* Pinned Footer */}
          <div className="px-6 py-3.5 border-t border-[#E4E7EC] dark:border-[#334155] bg-white dark:bg-[#1E293B] flex items-center justify-end gap-2.5 shrink-0">
            <button
              type="button"
              onClick={onClose}
              className="px-5 h-9 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[13px] cursor-pointer"
            >
              {tClean('scheduler_cancel')}
            </button>
            <button
              type="submit"
              className="px-6 h-9 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[13px] cursor-pointer"
            >
              {tClean('limit_editor_save')}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
};
