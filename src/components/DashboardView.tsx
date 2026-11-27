import React, { useEffect, useRef, useState } from 'react';
import type {
  AppUsageEntry,
  BackgroundConfig,
  KeywordConfig,
  SimulatedProcess,
  TimerData,
  TimerScheduleType,
  TimerUsageEntry,
} from '../types';
import {
  formatBudgetDuration,
  formatTimerScheduleSummary,
  getAppAvatarLetter,
  getDisplayAppTitle,
  getTodayIsoDate,
  isTimerActiveOnDate,
  isTimerExpired,
  matchesKeywords,
} from '../utils/formatters';

interface DashboardViewProps {
  timers: Record<string, TimerData>;
  timerUsage: Record<string, TimerUsageEntry>;
  appUsage: Record<string, AppUsageEntry>;
  blockedForToday: Record<string, string>;
  keywordConfigs: Record<string, KeywordConfig>;
  backgroundConfigs: Record<string, BackgroundConfig>;
  includePreviousUsage: boolean;
  simulatedProcesses: Record<string, SimulatedProcess>;
  onToggleSimulateProcess: (appName: string) => void;
  onUpdateSimulatedTitle: (appName: string, title: string) => void;
  onToggleIncludePreviousUsage: (val: boolean) => void;
  onSetLimit: (
    appName: string,
    hours: string,
    minutes: string,
    seconds: string,
    keepUsage: boolean,
    scheduleType: TimerScheduleType,
    activeDays: number[],
    specificDate: string
  ) => boolean;
  onRemoveTimer: (timerId: string) => void;
  onOpenKeywordConfig: (timerId: string) => void;
  onAddCustomApp: (appName: string) => void;
  quickSelectApp?: { app: string; nonce: number } | null;
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

const PROGRESS_PALETTE = ['#3B82F6', '#8B5CF6', '#16865C'];
const DAY_KEYS = [
  'day_mon',
  'day_tue',
  'day_wed',
  'day_thu',
  'day_fri',
  'day_sat',
  'day_sun',
];

export const DashboardView: React.FC<DashboardViewProps> = ({
  timers,
  timerUsage,
  appUsage,
  blockedForToday,
  keywordConfigs,
  backgroundConfigs,
  includePreviousUsage,
  simulatedProcesses,
  onToggleSimulateProcess,
  onUpdateSimulatedTitle,
  onToggleIncludePreviousUsage,
  onSetLimit,
  onRemoveTimer,
  onOpenKeywordConfig,
  onAddCustomApp,
  quickSelectApp,
  tClean,
}) => {
  const sortedTrackedApps = Object.entries(appUsage)
    .sort((a, b) => (b[1].last_used || 0) - (a[1].last_used || 0))
    .slice(0, 12)
    .map(([name]) => name);

  const [selectedApp, setSelectedApp] = useState<string>(
    () => sortedTrackedApps[0] || ''
  );
  const [hours, setHours] = useState<string>('02');
  const [minutes, setMinutes] = useState<string>('00');
  const [seconds, setSeconds] = useState<string>('00');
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
  const [specificDate, setSpecificDate] = useState<string>(() => getTodayIsoDate());
  const [showCustomAppInput, setShowCustomAppInput] = useState(false);
  const [customAppName, setCustomAppName] = useState('');
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  const handleSelectApp = (appName: string) => {
    setSelectedApp(appName);
    if (!appName) {
      setHours('00');
      setMinutes('30');
      setSeconds('00');
      return;
    }
    const existing = Object.values(timers).find((tm) => tm.app === appName);
    if (existing) {
      const h = Math.floor(existing.limit / 3600);
      const m = Math.floor((existing.limit % 3600) / 60);
      const s = existing.limit % 60;
      setHours(String(h).padStart(2, '0'));
      setMinutes(String(m).padStart(2, '0'));
      setSeconds(String(s).padStart(2, '0'));
    } else {
      setHours('01');
      setMinutes('00');
      setSeconds('00');
    }
  };

  useEffect(() => {
    if (quickSelectApp?.app) {
      handleSelectApp(quickSelectApp.app);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [quickSelectApp]);

  const handleFileChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (file) {
      onAddCustomApp(file.name);
      handleSelectApp(file.name);
    }
    e.target.value = '';
  };

  const handleCustomAppSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const cleaned = customAppName.trim();
    if (!cleaned) return;
    onAddCustomApp(cleaned);
    handleSelectApp(cleaned);
    setCustomAppName('');
    setShowCustomAppInput(false);
  };

  const handleSetLimitClick = () => {
    const targetApp = selectedApp || sortedTrackedApps[0] || '';
    const h = hours.trim() || '0';
    const m = minutes.trim() || '0';
    const s = seconds.trim() || '0';
    const selectedDayIndices = activeDays
      .map((checked, idx) => (checked ? idx : -1))
      .filter((idx) => idx >= 0);

    onSetLimit(
      targetApp,
      h,
      m,
      s,
      includePreviousUsage,
      scheduleType,
      selectedDayIndices,
      specificDate
    );
  };

  const timerEntries = Object.values(timers).sort(
    (a, b) => b.limit - a.limit || a.app.localeCompare(b.app)
  );
  const nowDate = new Date();
  const todayIso = getTodayIsoDate();
  const displaySelectApp = selectedApp || sortedTrackedApps[0] || '';
  const dayNames = DAY_KEYS.map((k) => tClean(k));

  return (
    <div className="flex flex-col h-full min-h-0">
      {/* Page Header */}
      <div className="mb-5 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] dark:text-[#F1F5F9] leading-tight">
          {tClean('dashboard_title')}
        </h1>
        <p className="text-[14px] text-[#667085] dark:text-[#94A3B8] mt-1">
          {tClean('dashboard_subtitle')}
        </p>
      </div>

      {/* Add an Application Limit Card */}
      <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[12px] p-5 mb-5 shrink-0">
        <div className="text-[12px] font-bold uppercase tracking-[1.1px] text-[#667085] dark:text-[#94A3B8] mb-3.5">
          {tClean('dashboard_add_card_title')}
        </div>

        <div className="grid grid-cols-1 lg:grid-cols-[1.15fr_1.35fr_0.9fr] gap-5 items-start">
          {/* Column 1: Application */}
          <div>
            <div className="text-[13px] font-semibold text-[#344054] dark:text-[#E2E8F0] mb-1.5">
              {tClean('dashboard_app_label')}
            </div>

            <div className="relative mb-2">
              <div className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 w-5 h-5 rounded-full bg-[#1E293B] dark:bg-[#2563EB] text-white text-[11px] font-bold flex items-center justify-center">
                {getAppAvatarLetter(displaySelectApp)}
              </div>
              <select
                aria-label={tClean('dashboard_app_label')}
                value={displaySelectApp}
                onChange={(e) => handleSelectApp(e.target.value)}
                className="w-full h-[42px] bg-[#F8FAFC] dark:bg-[#0F172A] text-[#182230] dark:text-[#F1F5F9] text-[14px] font-medium rounded-[8px] pl-10 pr-9 appearance-none border border-[#E4E7EC] dark:border-[#334155] focus:outline-none focus:border-[#2563EB] cursor-pointer"
              >
                {sortedTrackedApps.length === 0 && (
                  <option value="">{tClean('dropdown_empty')}</option>
                )}
                {sortedTrackedApps.map((app) => (
                  <option key={app} value={app}>
                    {getDisplayAppTitle(app)} ({app})
                  </option>
                ))}
                {displaySelectApp &&
                  !sortedTrackedApps.includes(displaySelectApp) && (
                    <option value={displaySelectApp}>
                      {displaySelectApp}
                    </option>
                  )}
              </select>
              <span className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-[#667085] dark:text-[#94A3B8] text-[13px]">
                ⌄
              </span>
            </div>

            <input
              ref={fileInputRef}
              type="file"
              accept=".exe,.app,.bin,.sh"
              className="hidden"
              onChange={handleFileChange}
            />

            <div className="flex gap-2">
              <button
                type="button"
                onClick={() => fileInputRef.current?.click()}
                className="flex-1 h-8 rounded-[8px] bg-white dark:bg-[#0F172A] border border-[#BFD3FF] dark:border-[#3B82F6]/50 text-[#2563EB] dark:text-[#60A5FA] hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 font-semibold text-[13px] transition-colors cursor-pointer"
              >
                {tClean('browse_button')}
              </button>
              <button
                type="button"
                onClick={() => setShowCustomAppInput((v) => !v)}
                className="px-3 h-8 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[#344054] dark:text-[#E2E8F0] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[12px] font-semibold transition-colors cursor-pointer"
                title="Enter process name manually"
              >
                + .exe
              </button>
            </div>

            {showCustomAppInput && (
              <form onSubmit={handleCustomAppSubmit} className="mt-2 flex gap-2">
                <input
                  type="text"
                  value={customAppName}
                  onChange={(e) => setCustomAppName(e.target.value)}
                  placeholder="e.g. notepad.exe"
                  className="flex-1 h-8 px-3 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[#182230] dark:text-[#F1F5F9] text-[13px] focus:outline-none focus:border-[#2563EB]"
                />
                <button
                  type="submit"
                  className="px-3 h-8 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white text-[12px] font-semibold cursor-pointer"
                >
                  {tClean('keyword_add_button')}
                </button>
              </form>
            )}
          </div>

          {/* Column 2: Time limit 02 : 00 : 00 */}
          <div>
            <div className="text-[13px] font-semibold text-[#344054] dark:text-[#E2E8F0] mb-1.5">
              {tClean('dashboard_daily_limit_label')}
            </div>
            <div className="h-[82px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[8px] px-4 flex items-center justify-around">
              <div className="flex flex-col items-center w-16">
                <input
                  aria-label="Hours"
                  type="text"
                  inputMode="numeric"
                  value={hours}
                  onChange={(e) => setHours(e.target.value)}
                  placeholder="00"
                  className="w-full bg-transparent text-center text-[26px] font-bold text-[#182230] dark:text-[#F1F5F9] leading-none focus:outline-none"
                />
                <span className="text-[10px] font-bold tracking-[0.7px] text-[#667085] dark:text-[#94A3B8] mt-1.5">
                  {tClean('dashboard_hours_short')}
                </span>
              </div>

              <span className="text-[22px] text-[#98A2B3] pb-3">:</span>

              <div className="flex flex-col items-center w-16">
                <input
                  aria-label="Minutes"
                  type="text"
                  inputMode="numeric"
                  value={minutes}
                  onChange={(e) => setMinutes(e.target.value)}
                  placeholder="00"
                  className="w-full bg-transparent text-center text-[26px] font-bold text-[#182230] dark:text-[#F1F5F9] leading-none focus:outline-none"
                />
                <span className="text-[10px] font-bold tracking-[0.7px] text-[#667085] dark:text-[#94A3B8] mt-1.5">
                  {tClean('dashboard_minutes_short')}
                </span>
              </div>

              <span className="text-[22px] text-[#98A2B3] pb-3">:</span>

              <div className="flex flex-col items-center w-16">
                <input
                  aria-label="Seconds"
                  type="text"
                  inputMode="numeric"
                  value={seconds}
                  onChange={(e) => setSeconds(e.target.value)}
                  placeholder="00"
                  className="w-full bg-transparent text-center text-[26px] font-bold text-[#182230] dark:text-[#F1F5F9] leading-none focus:outline-none"
                />
                <span className="text-[10px] font-bold tracking-[0.7px] text-[#667085] dark:text-[#94A3B8] mt-1.5">
                  {tClean('dashboard_seconds_short')}
                </span>
              </div>
            </div>
          </div>

          {/* Column 3: Set limit + Include previous usage */}
          <div className="lg:pt-6">
            <button
              type="button"
              onClick={handleSetLimitClick}
              className="w-full h-11 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[15px] transition-colors cursor-pointer mb-2.5"
            >
              {tClean('set_limit_button')}
            </button>
            <label className="inline-flex items-center gap-2.5 cursor-pointer select-none">
              <input
                type="checkbox"
                checked={includePreviousUsage}
                onChange={(e) => onToggleIncludePreviousUsage(e.target.checked)}
                className="w-[18px] h-[18px] rounded accent-[#2563EB] border-[#98A2B3] cursor-pointer"
              />
              <span className="text-[13px] text-[#344054] dark:text-[#CBD5E1]">
                {tClean('keep_usage_checkbox')}
              </span>
            </label>
          </div>
        </div>

        {/* Flexible Active Schedule Row */}
        <div className="mt-4 pt-4 border-t border-[#EEF1F5] dark:border-[#334155] flex flex-wrap items-center gap-3">
          <span className="text-[12px] font-semibold text-[#344054] dark:text-[#E2E8F0]">
            {tClean('dashboard_schedule_mode_label')}:
          </span>

          <div className="inline-flex rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] p-0.5">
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
                className={`px-3 h-7 rounded-[6px] text-[12px] font-semibold transition-colors cursor-pointer ${
                  scheduleType === mode
                    ? 'bg-[#2563EB] text-white'
                    : 'text-[#667085] dark:text-[#94A3B8] hover:text-[#182230] dark:hover:text-[#F1F5F9]'
                }`}
              >
                {tClean(labelKey)}
              </button>
            ))}
          </div>

          {scheduleType === 'days_of_week' && (
            <div className="flex flex-wrap items-center gap-1.5">
              {dayNames.map((dayLabel, idx) => (
                <button
                  key={DAY_KEYS[idx]}
                  type="button"
                  onClick={() => {
                    const next = [...activeDays];
                    next[idx] = !next[idx];
                    setActiveDays(next);
                  }}
                  className={`px-2.5 h-7 rounded-[6px] text-[11px] font-semibold border transition-colors cursor-pointer ${
                    activeDays[idx]
                      ? 'bg-[#2563EB] border-[#2563EB] text-white'
                      : 'bg-white dark:bg-[#0F172A] border-[#E4E7EC] dark:border-[#334155] text-[#667085] dark:text-[#94A3B8]'
                  }`}
                >
                  {dayLabel}
                </button>
              ))}
              <button
                type="button"
                onClick={() =>
                  setActiveDays([true, true, true, true, true, false, false])
                }
                className="px-2.5 h-7 rounded-[6px] bg-[#EFF6FF] dark:bg-[#1E3A8A]/50 text-[#2563EB] dark:text-[#93C5FD] text-[11px] font-semibold cursor-pointer"
              >
                {tClean('dashboard_weekdays_preset')}
              </button>
              <button
                type="button"
                onClick={() =>
                  setActiveDays([false, false, false, false, false, true, true])
                }
                className="px-2.5 h-7 rounded-[6px] bg-[#EFF6FF] dark:bg-[#1E3A8A]/50 text-[#2563EB] dark:text-[#93C5FD] text-[11px] font-semibold cursor-pointer"
              >
                {tClean('dashboard_weekends_preset')}
              </button>
            </div>
          )}

          {scheduleType === 'specific_date' && (
            <div className="flex items-center gap-2">
              <span className="text-[12px] text-[#667085] dark:text-[#94A3B8]">
                {tClean('dashboard_specific_date_label')}:
              </span>
              <input
                aria-label={tClean('dashboard_specific_date_label')}
                type="date"
                value={specificDate}
                onChange={(e) => setSpecificDate(e.target.value)}
                className="h-7 px-2.5 rounded-[6px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[#182230] dark:text-[#F1F5F9] text-[12px] focus:outline-none focus:border-[#2563EB]"
              />
            </div>
          )}
        </div>
      </div>

      {/* Active Limits Header */}
      <div className="flex items-center justify-between gap-4 mb-3 shrink-0">
        <div className="flex items-center gap-2.5">
          <h2 className="text-[20px] font-bold text-[#182230] dark:text-[#F1F5F9]">
            {tClean('active_limits_title')}
          </h2>
          <span className="px-3 py-0.5 rounded-full bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[12px] font-semibold text-[#667085] dark:text-[#94A3B8]">
            {timerEntries.length === 1
              ? tClean('dashboard_apps_count_singular', { count: 1 })
              : tClean('dashboard_apps_count_plural', {
                  count: timerEntries.length,
                })}
          </span>
        </div>
        <span className="hidden sm:inline text-[12px] text-[#667085] dark:text-[#94A3B8]">
          {tClean('dashboard_hint_keyword_rules')}
        </span>
      </div>

      {/* Active Limits Rows */}
      <div className="flex-1 min-h-[180px] overflow-y-auto space-y-2.5 pr-1">
        {timerEntries.length === 0 ? (
          <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] py-12 px-6 text-center">
            <p className="text-[14px] text-[#667085] dark:text-[#94A3B8]">
              {tClean('empty_state_text')}
            </p>
          </div>
        ) : (
          timerEntries.map((timer, idx) => {
            const totalSec = timerUsage[timer.id]?.total_seconds ?? 0;
            const usageSec = Math.max(0, totalSec - (timer.usage_offset || 0));
            const limitSec = timer.limit;
            const progress = limitSec > 0 ? Math.min(1, usageSec / limitSec) : 0;
            const isBlocked = blockedForToday[timer.id] === todayIso;
            const isActiveToday = isTimerActiveOnDate(timer, nowDate);
            const expired = isTimerExpired(timer, nowDate);
            const kwConfig = keywordConfigs[timer.id];
            const bgConfig = backgroundConfigs[timer.id];
            const kwCount = kwConfig?.enabled ? kwConfig.keywords.length : 0;

            const scheduleText = formatTimerScheduleSummary(
              timer,
              dayNames,
              tClean('dashboard_schedule_everyday')
            );

            const barColor =
              isBlocked || progress >= 1
                ? '#D92D20'
                : !isActiveToday
                  ? '#94A3B8'
                  : PROGRESS_PALETTE[idx % PROGRESS_PALETTE.length];

            const statusBadge = isBlocked
              ? {
                  label: tClean('dashboard_status_blocked'),
                  cls: 'bg-[#FEF3F2] dark:bg-[#450A0A] text-[#D92D20] dark:text-[#FCA5A5]',
                }
              : expired
                ? {
                    label: tClean('dashboard_status_expired'),
                    cls: 'bg-[#F8FAFC] dark:bg-[#0F172A] text-[#667085] dark:text-[#94A3B8]',
                  }
                : !isActiveToday
                  ? {
                      label: tClean('dashboard_status_inactive_today'),
                      cls: 'bg-[#FFFAEB] dark:bg-[#451A03] text-[#B7791F] dark:text-[#FBBF24]',
                    }
                  : {
                      label: tClean('dashboard_status_active'),
                      cls: 'bg-[#ECFDF3] dark:bg-[#064E3B] text-[#16865C] dark:text-[#34D399]',
                    };

            const simProc = simulatedProcesses[timer.app];
            const isSimRunning = Boolean(simProc);
            const kwMatchingNow = isSimRunning
              ? matchesKeywords(kwConfig, simProc.windowTitle)
              : false;

            return (
              <div
                key={timer.id}
                className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] px-5 py-3.5 transition-colors hover:border-[#D0D5DD] dark:hover:border-[#475569]"
              >
                <div className="grid grid-cols-1 md:grid-cols-[260px_1fr_auto] items-center gap-4">
                  {/* App Avatar + Title */}
                  <div className="flex items-center gap-3 min-w-0">
                    <div className="w-[34px] h-[34px] rounded-full bg-[#EDF2F7] dark:bg-[#0F172A] text-[#182230] dark:text-[#F1F5F9] text-[15px] font-bold flex items-center justify-center shrink-0">
                      {getAppAvatarLetter(timer.app)}
                    </div>
                    <div className="min-w-0">
                      <div className="text-[16px] font-semibold text-[#182230] dark:text-[#F1F5F9] truncate">
                        {getDisplayAppTitle(timer.app)}
                      </div>
                      <div className="text-[12px] text-[#667085] dark:text-[#94A3B8] truncate">
                        {scheduleText}
                        {kwCount > 0 ? ` · ${kwCount} kw` : ''}
                        {bgConfig?.enabled ? ' · BG' : ''}
                      </div>
                    </div>
                  </div>

                  {/* Usage & Progress Bar */}
                  <div className="min-w-0">
                    <div className="flex items-center justify-between text-[14px] font-semibold text-[#344054] dark:text-[#E2E8F0] mb-1.5">
                      <span>
                        {formatBudgetDuration(usageSec)} /{' '}
                        {formatBudgetDuration(limitSec)}
                      </span>
                      <button
                        type="button"
                        onClick={() => onToggleSimulateProcess(timer.app)}
                        className={`text-[11px] font-semibold px-2 py-0.5 rounded border cursor-pointer transition-colors ${
                          isSimRunning
                            ? 'bg-[#EFF6FF] dark:bg-[#1E3A8A]/50 border-[#BFD3FF] dark:border-[#3B82F6] text-[#2563EB] dark:text-[#93C5FD]'
                            : 'bg-[#F8FAFC] dark:bg-[#0F172A] border-[#E4E7EC] dark:border-[#334155] text-[#667085] dark:text-[#94A3B8] hover:text-[#182230] dark:hover:text-[#F1F5F9]'
                        }`}
                      >
                        {isSimRunning ? 'Pause sim' : 'Simulate run'}
                      </button>
                    </div>
                    <div className="w-full h-2 bg-[#EAECF0] dark:bg-[#0F172A] rounded-full overflow-hidden">
                      <div
                        className="h-full rounded-full transition-all duration-300"
                        style={{
                          width: `${Math.max(progress * 100, progress > 0 ? 2 : 0)}%`,
                          backgroundColor: barColor,
                        }}
                      />
                    </div>
                  </div>

                  {/* Status + Actions */}
                  <div className="flex items-center gap-3 shrink-0 justify-end">
                    <span
                      className={`min-w-[84px] text-center px-3 py-1 rounded-full text-[12px] font-semibold ${statusBadge.cls}`}
                    >
                      {statusBadge.label}
                    </span>

                    <button
                      type="button"
                      onClick={() => onOpenKeywordConfig(timer.id)}
                      className="h-9 px-4 rounded-[8px] bg-white dark:bg-[#0F172A] border border-[#BFD3FF] dark:border-[#3B82F6]/50 text-[#2563EB] dark:text-[#60A5FA] hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 font-semibold text-[13px] transition-colors cursor-pointer"
                    >
                      {kwCount > 0 || bgConfig?.enabled
                        ? tClean('dashboard_keyword_rules_on')
                        : tClean('dashboard_keyword_rules')}
                    </button>

                    <button
                      type="button"
                      onClick={() => onRemoveTimer(timer.id)}
                      className="h-9 px-2.5 rounded-[8px] text-[#D92D20] dark:text-[#FCA5A5] hover:bg-[#FEF3F2] dark:hover:bg-[#450A0A] font-semibold text-[13px] transition-colors cursor-pointer"
                    >
                      {tClean('dashboard_remove')}
                    </button>
                  </div>
                </div>

                {/* Inline window-title editor when simulating */}
                {isSimRunning && (
                  <div className="mt-3 pt-2.5 border-t border-[#EEF1F5] dark:border-[#334155] flex flex-wrap items-center gap-2 text-[12px]">
                    <span className="text-[#667085] dark:text-[#94A3B8] font-medium">
                      Window title:
                    </span>
                    <input
                      type="text"
                      value={simProc.windowTitle}
                      onChange={(e) =>
                        onUpdateSimulatedTitle(timer.app, e.target.value)
                      }
                      className="h-7 px-2.5 rounded-[6px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[#182230] dark:text-[#F1F5F9] text-[12px] focus:outline-none focus:border-[#2563EB] w-60"
                    />
                    {kwConfig?.enabled && kwConfig.keywords.length > 0 && (
                      <span
                        className={`font-semibold ${
                          kwMatchingNow
                            ? 'text-[#16865C] dark:text-[#34D399]'
                            : 'text-[#667085] dark:text-[#94A3B8]'
                        }`}
                      >
                        {kwMatchingNow
                          ? 'Keyword matched'
                          : 'Waiting for keyword match'}
                      </span>
                    )}
                  </div>
                )}
              </div>
            );
          })
        )}
      </div>
    </div>
  );
};
