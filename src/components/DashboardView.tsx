import React, { useRef, useState } from 'react';
import type {
  AppUsageEntry,
  BackgroundConfig,
  KeywordConfig,
  SimulatedProcess,
  TimerData,
  TimerUsageEntry,
} from '../types';
import {
  formatBudgetDuration,
  getAppAvatarLetter,
  getDisplayAppTitle,
  getTodayIsoDate,
  matchesKeywords,
} from '../utils/formatters';

type TranslateFn = (
  key: string,
  fallback?: string,
  params?: Record<string, string | number>
) => string;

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
    keepUsage: boolean
  ) => boolean;
  onRemoveTimer: (timerId: string) => void;
  onOpenKeywordConfig: (timerId: string) => void;
  onAddCustomApp: (appName: string) => void;
  tc: TranslateFn;
}

const PROGRESS_PALETTE = ['#3B82F6', '#8B5CF6', '#16865C'];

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
  tc,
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
    onSetLimit(targetApp, h, m, s, includePreviousUsage);
  };

  const timerEntries = Object.values(timers).sort(
    (a, b) => b.limit - a.limit || a.app.localeCompare(b.app)
  );
  const todayIso = getTodayIsoDate();
  const displaySelectApp = selectedApp || sortedTrackedApps[0] || '';

  return (
    <div className="flex flex-col h-full min-h-0">
      {/* Page Header */}
      <div className="mb-5 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] leading-tight">
          {tc('nav_dashboard', 'Dashboard')}
        </h1>
        <p className="text-[14px] text-[#667085] mt-1">
          {tc('dashboard_subtitle', 'Set a daily time budget for each application.')}
        </p>
      </div>

      {/* Add an Application Limit Card */}
      <div className="bg-white border border-[#E4E7EC] rounded-[12px] p-5 mb-6 shrink-0">
        <div className="text-[12px] font-bold uppercase tracking-[1.1px] text-[#667085] mb-3.5">
          {tc('control_panel_title', 'ADD AN APPLICATION LIMIT')}
        </div>

        <div className="grid grid-cols-1 lg:grid-cols-[1.15fr_1.35fr_0.9fr] gap-5 items-start">
          {/* Column 1: Application */}
          <div>
            <div className="text-[13px] font-semibold text-[#344054] mb-1.5">
              {tc('app_section_label', 'Application')}
            </div>

            <div className="relative mb-2">
              <div className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 w-5 h-5 rounded-full bg-[#1E293B] text-white text-[11px] font-bold flex items-center justify-center">
                {getAppAvatarLetter(displaySelectApp)}
              </div>
              <select
                aria-label={tc('app_section_label', 'Application')}
                value={displaySelectApp}
                onChange={(e) => handleSelectApp(e.target.value)}
                className="w-full h-[42px] bg-[#F8FAFC] text-[#182230] text-[14px] font-medium rounded-[8px] pl-10 pr-9 appearance-none border border-[#E4E7EC] focus:outline-none focus:border-[#2563EB] cursor-pointer"
              >
                {sortedTrackedApps.length === 0 && (
                  <option value="">{tc('dropdown_empty', 'No tracked apps yet')}</option>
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
              <span className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-[#667085] text-[13px]">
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
                className="flex-1 h-8 rounded-[8px] bg-white border border-[#BFD3FF] text-[#2563EB] hover:bg-[#EFF6FF] font-semibold text-[13px] transition-colors cursor-pointer"
              >
                {tc('browse_button', 'Browse for .exe')}
              </button>
              <button
                type="button"
                onClick={() => setShowCustomAppInput((v) => !v)}
                className="px-3 h-8 rounded-[8px] bg-[#F8FAFC] border border-[#E4E7EC] text-[#344054] hover:bg-[#EEF2F6] text-[12px] font-semibold transition-colors cursor-pointer"
                title={tc('browse_button', 'Browse for .exe')}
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
                  placeholder="notepad.exe"
                  className="flex-1 h-8 px-3 rounded-[8px] bg-[#F8FAFC] border border-[#E4E7EC] text-[#182230] text-[13px] focus:outline-none focus:border-[#2563EB]"
                />
                <button
                  type="submit"
                  className="px-3 h-8 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white text-[12px] font-semibold cursor-pointer"
                >
                  {tc('keyword_add_button', 'Add')}
                </button>
              </form>
            )}
          </div>

          {/* Column 2: Daily limit 02 : 00 : 00 */}
          <div>
            <div className="text-[13px] font-semibold text-[#344054] mb-1.5">
              {tc('time_limit_label', 'Daily limit')}
            </div>
            <div className="h-[82px] bg-[#F8FAFC] border border-[#E4E7EC] rounded-[8px] px-4 flex items-center justify-around">
              <div className="flex flex-col items-center w-16">
                <input
                  aria-label={tc('time_hours_label', 'Hours')}
                  type="text"
                  inputMode="numeric"
                  value={hours}
                  onChange={(e) => setHours(e.target.value)}
                  placeholder="00"
                  className="w-full bg-transparent text-center text-[26px] font-bold text-[#182230] leading-none focus:outline-none"
                />
                <span className="text-[10px] font-bold tracking-[0.7px] text-[#667085] mt-1.5">
                  {tc('time_hours_upper', 'HOURS')}
                </span>
              </div>

              <span className="text-[22px] text-[#98A2B3] pb-3">:</span>

              <div className="flex flex-col items-center w-16">
                <input
                  aria-label={tc('time_minutes_label', 'Minutes')}
                  type="text"
                  inputMode="numeric"
                  value={minutes}
                  onChange={(e) => setMinutes(e.target.value)}
                  placeholder="00"
                  className="w-full bg-transparent text-center text-[26px] font-bold text-[#182230] leading-none focus:outline-none"
                />
                <span className="text-[10px] font-bold tracking-[0.7px] text-[#667085] mt-1.5">
                  {tc('time_minutes_upper', 'MINUTES')}
                </span>
              </div>

              <span className="text-[22px] text-[#98A2B3] pb-3">:</span>

              <div className="flex flex-col items-center w-16">
                <input
                  aria-label={tc('time_seconds_label', 'Seconds')}
                  type="text"
                  inputMode="numeric"
                  value={seconds}
                  onChange={(e) => setSeconds(e.target.value)}
                  placeholder="00"
                  className="w-full bg-transparent text-center text-[26px] font-bold text-[#182230] leading-none focus:outline-none"
                />
                <span className="text-[10px] font-bold tracking-[0.7px] text-[#667085] mt-1.5">
                  {tc('time_seconds_upper', 'SECONDS')}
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
              {tc('set_limit_button', 'Set limit')}
            </button>
            <label className="inline-flex items-center gap-2.5 cursor-pointer select-none">
              <input
                type="checkbox"
                checked={includePreviousUsage}
                onChange={(e) => onToggleIncludePreviousUsage(e.target.checked)}
                className="w-[18px] h-[18px] rounded accent-[#2563EB] border-[#98A2B3] cursor-pointer"
              />
              <span className="text-[13px] text-[#344054]">
                {tc('keep_usage_checkbox', 'Include previous usage')}
              </span>
            </label>
          </div>
        </div>
      </div>

      {/* Active Limits Header */}
      <div className="flex items-center justify-between gap-4 mb-3 shrink-0">
        <div className="flex items-center gap-2.5">
          <h2 className="text-[20px] font-bold text-[#182230]">
            {tc('active_limits_title', 'Active limits')}
          </h2>
          <span className="px-3 py-0.5 rounded-full bg-white border border-[#E4E7EC] text-[12px] font-semibold text-[#667085]">
            {tc(
              timerEntries.length === 1
                ? 'apps_count_singular'
                : 'apps_count_plural',
              '{count} apps',
              { count: timerEntries.length }
            )}
          </span>
        </div>
        <span className="hidden sm:inline text-[12px] text-[#667085]">
          {tc('active_limits_hint', 'Manage keyword rules from each app row')}
        </span>
      </div>

      {/* Active Limits Rows */}
      <div className="flex-1 min-h-[180px] overflow-y-auto space-y-2.5 pr-1">
        {timerEntries.length === 0 ? (
          <div className="bg-white border border-[#E4E7EC] rounded-[10px] py-12 px-6 text-center">
            <p className="text-[14px] text-[#667085] whitespace-pre-line">
              {tc(
                'empty_state_text',
                'No application limits set yet. Choose an application and click Set limit above.'
              )}
            </p>
          </div>
        ) : (
          timerEntries.map((timer, idx) => {
            const totalSec = timerUsage[timer.id]?.total_seconds ?? 0;
            const usageSec = Math.max(0, totalSec - (timer.usage_offset || 0));
            const limitSec = timer.limit;
            const progress = limitSec > 0 ? Math.min(1, usageSec / limitSec) : 0;
            const isBlocked = blockedForToday[timer.id] === todayIso;
            const kwConfig = keywordConfigs[timer.id];
            const bgConfig = backgroundConfigs[timer.id];
            const kwCount = kwConfig?.enabled ? kwConfig.keywords.length : 0;
            const hasSpecialConfig = kwCount > 0 || Boolean(bgConfig?.enabled);

            const barColor =
              isBlocked || progress >= 1
                ? '#D92D20'
                : PROGRESS_PALETTE[idx % PROGRESS_PALETTE.length];

            const simProc = simulatedProcesses[timer.app];
            const isSimRunning = Boolean(simProc);
            const kwMatchingNow = isSimRunning
              ? matchesKeywords(kwConfig, simProc.windowTitle)
              : false;

            return (
              <div
                key={timer.id}
                className="bg-white border border-[#E4E7EC] rounded-[10px] px-5 py-3.5 transition-colors hover:border-[#D0D5DD]"
              >
                <div className="grid grid-cols-1 md:grid-cols-[240px_1fr_auto] items-center gap-4">
                  {/* App Avatar + Title */}
                  <div className="flex items-center gap-3 min-w-0">
                    <div className="w-[34px] h-[34px] rounded-full bg-[#EDF2F7] text-[#182230] text-[15px] font-bold flex items-center justify-center shrink-0">
                      {getAppAvatarLetter(timer.app)}
                    </div>
                    <div className="min-w-0">
                      <div className="text-[16px] font-semibold text-[#182230] truncate">
                        {getDisplayAppTitle(timer.app)}
                      </div>
                      <div className="text-[12px] text-[#667085] truncate">
                        {tc('daily_usage_label', 'Daily usage')}
                        {hasSpecialConfig && kwCount > 0
                          ? ` · ${kwCount} ${tc('keyword_eyebrow', 'KEYWORDS').toLowerCase()}`
                          : ''}
                        {bgConfig?.enabled
                          ? ` · ${tc('keyword_background_short', 'Background')}`
                          : ''}
                      </div>
                    </div>
                  </div>

                  {/* Usage & Progress Bar */}
                  <div className="min-w-0">
                    <div className="flex items-center justify-between text-[14px] font-semibold text-[#344054] mb-1.5">
                      <span>
                        {formatBudgetDuration(usageSec)}  /  {formatBudgetDuration(limitSec)}
                      </span>
                      <button
                        type="button"
                        onClick={() => onToggleSimulateProcess(timer.app)}
                        className={`text-[11px] font-semibold px-2 py-0.5 rounded border cursor-pointer transition-colors ${
                          isSimRunning
                            ? 'bg-[#EFF6FF] border-[#BFD3FF] text-[#2563EB]'
                            : 'bg-[#F8FAFC] border-[#E4E7EC] text-[#667085] hover:text-[#182230]'
                        }`}
                      >
                        {isSimRunning
                          ? tc('pause_sim_button', 'Pause sim')
                          : tc('simulate_run_button', 'Simulate run')}
                      </button>
                    </div>
                    <div className="w-full h-2 bg-[#EAECF0] rounded-full overflow-hidden">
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
                      className={`min-w-[84px] text-center px-3 py-1 rounded-full text-[12px] font-semibold ${
                        isBlocked
                          ? 'bg-[#FEF3F2] text-[#D92D20]'
                          : 'bg-[#ECFDF3] text-[#16865C]'
                      }`}
                    >
                      {isBlocked
                        ? tc('status_blocked_short', 'Blocked')
                        : tc('status_active_short', 'Active')}
                    </span>

                    <button
                      type="button"
                      onClick={() => onOpenKeywordConfig(timer.id)}
                      className="h-9 px-4 rounded-[8px] bg-white border border-[#BFD3FF] text-[#2563EB] hover:bg-[#EFF6FF] font-semibold text-[13px] transition-colors cursor-pointer"
                    >
                      {hasSpecialConfig
                        ? tc('keyword_rules_active_button', 'Keyword rules • On')
                        : tc('keyword_rules_button', 'Keyword rules')}
                    </button>

                    <button
                      type="button"
                      onClick={() => onRemoveTimer(timer.id)}
                      className="h-9 px-2.5 rounded-[8px] text-[#D92D20] hover:bg-[#FEF3F2] font-semibold text-[13px] transition-colors cursor-pointer"
                    >
                      {tc('remove_button', 'Remove')}
                    </button>
                  </div>
                </div>

                {/* Inline window-title editor when simulating */}
                {isSimRunning && (
                  <div className="mt-3 pt-2.5 border-t border-[#EEF1F5] flex flex-wrap items-center gap-2 text-[12px]">
                    <span className="text-[#667085] font-medium">
                      {tc('simulated_title_label', 'Simulated window title:')}
                    </span>
                    <input
                      type="text"
                      value={simProc.windowTitle}
                      onChange={(e) =>
                        onUpdateSimulatedTitle(timer.app, e.target.value)
                      }
                      className="h-7 px-2.5 rounded-[6px] bg-[#F8FAFC] border border-[#E4E7EC] text-[#182230] text-[12px] focus:outline-none focus:border-[#2563EB] w-60"
                    />
                    {kwConfig?.enabled && kwConfig.keywords.length > 0 && (
                      <span
                        className={`font-semibold ${
                          kwMatchingNow ? 'text-[#16865C]' : 'text-[#667085]'
                        }`}
                      >
                        {kwMatchingNow
                          ? tc('keyword_matched_label', 'Keyword matched')
                          : tc('keyword_waiting_label', 'Waiting for keyword match')}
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
