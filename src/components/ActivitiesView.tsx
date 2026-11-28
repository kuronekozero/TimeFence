import React, { useEffect, useRef, useState } from 'react';
import type {
  ActivityLogEntry,
  ActivityStatusKind,
  SimulatedProcess,
} from '../types';
import { inferActivityStatus } from '../utils/formatters';

interface ActivitiesViewProps {
  activityLog: ActivityLogEntry[];
  sessionStartTime: string;
  trackedApps: string[];
  simulatedProcesses: Record<string, SimulatedProcess>;
  onToggleSimulateProcess: (appName: string, windowTitle?: string) => void;
  onClearAll: () => void;
  onShowAlert: (
    title: string,
    message: string,
    type?: 'info' | 'warning' | 'error'
  ) => void;
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

const STATUS_PILL_STYLES: Record<ActivityStatusKind, string> = {
  warning: 'bg-[#FFFAEB] dark:bg-[#451A03] text-[#B7791F] dark:text-[#FBBF24]',
  monitoring: 'bg-[#ECFDF3] dark:bg-[#064E3B] text-[#16865C] dark:text-[#34D399]',
  settings: 'bg-[#EFF6FF] dark:bg-[#1E3A8A]/50 text-[#2563EB] dark:text-[#93C5FD]',
  system: 'bg-[#F8FAFC] dark:bg-[#0F172A] text-[#667085] dark:text-[#94A3B8]',
  active: 'bg-[#ECFDF3] dark:bg-[#064E3B] text-[#16865C] dark:text-[#34D399]',
  blocked: 'bg-[#FEF3F2] dark:bg-[#450A0A] text-[#D92D20] dark:text-[#FCA5A5]',
};

const STATUS_KEY_MAP: Record<ActivityStatusKind, string> = {
  warning: 'activities_status_warning',
  monitoring: 'activities_status_monitoring',
  settings: 'activities_status_settings',
  system: 'activities_status_system',
  active: 'activities_status_active',
  blocked: 'activities_status_blocked',
};

export const ActivitiesView: React.FC<ActivitiesViewProps> = ({
  activityLog,
  sessionStartTime,
  trackedApps,
  simulatedProcesses,
  onToggleSimulateProcess,
  onClearAll,
  onShowAlert,
  tClean,
}) => {
  const [autoScroll, setAutoScroll] = useState(true);
  const [simApp, setSimApp] = useState(trackedApps[0] || 'Steam.exe');
  const [simTitle, setSimTitle] = useState('reddit.com - home');
  const logContainerRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    if (autoScroll && logContainerRef.current) {
      logContainerRef.current.scrollTop = logContainerRef.current.scrollHeight;
    }
  }, [activityLog, autoScroll]);

  const handleExportLog = () => {
    if (activityLog.length === 0) {
      onShowAlert(
        tClean('export_title'),
        tClean('export_no_activities'),
        'info'
      );
      return;
    }
    const content = [
      'TimeFence Activity Log',
      `Session started: ${sessionStartTime}`,
      '',
      ...activityLog.map((e) => {
        const badge = inferActivityStatus(e.message, e.status);
        const localizedLabel = tClean(STATUS_KEY_MAP[badge.kind]) || badge.label;
        return `[${e.timestamp}] [${localizedLabel}] ${e.message}`;
      }),
    ].join('\n');

    const blob = new Blob([content], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    const filename = `activity_log_${new Date().toISOString().slice(0, 10)}.txt`;
    link.href = url;
    link.download = filename;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    URL.revokeObjectURL(url);

    onShowAlert(
      tClean('export_complete_title'),
      tClean('export_complete_message', { filename }),
      'info'
    );
  };

  return (
    <div className="flex flex-col h-full min-h-0">
      {/* Page Header */}
      <div className="mb-5 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] dark:text-[#F1F5F9] leading-tight">
          {tClean('activities_title')}
        </h1>
        <p className="text-[14px] text-[#667085] dark:text-[#94A3B8] mt-1">
          {tClean('activities_subtitle')}
        </p>
      </div>

      {/* 3 Stat Cards */}
      <div className="grid grid-cols-1 sm:grid-cols-3 gap-4 mb-5 shrink-0">
        <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] px-5 py-4">
          <div className="text-[11px] font-bold uppercase tracking-[0.7px] text-[#667085] dark:text-[#94A3B8] mb-1.5">
            {tClean('activities_events_detected')}
          </div>
          <div className="text-[24px] font-bold text-[#16865C] dark:text-[#34D399]">
            {activityLog.length}
          </div>
        </div>

        <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] px-5 py-4">
          <div className="text-[11px] font-bold uppercase tracking-[0.7px] text-[#667085] dark:text-[#94A3B8] mb-1.5">
            {tClean('activities_autoscroll')}
          </div>
          <div className="text-[24px] font-bold text-[#2563EB] dark:text-[#60A5FA]">
            {autoScroll ? tClean('activities_on') : tClean('activities_off')}
          </div>
        </div>

        <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] px-5 py-4">
          <div className="text-[11px] font-bold uppercase tracking-[0.7px] text-[#667085] dark:text-[#94A3B8] mb-1.5">
            {tClean('activities_session_started')}
          </div>
          <div className="text-[24px] font-bold text-[#7356C5] dark:text-[#C4B5FD]">
            {sessionStartTime}
          </div>
        </div>
      </div>

      {/* Recent Events Table Card */}
      <div className="flex-1 min-h-0 bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-5 flex flex-col">
        {/* Card Header + Status Pill */}
        <div className="flex flex-wrap items-center justify-between gap-3 mb-3 shrink-0">
          <h2 className="text-[17px] font-bold text-[#182230] dark:text-[#F1F5F9]">
            {tClean('activities_recent_events')}
          </h2>
          <span
            className={`px-3.5 py-1 rounded-full text-[11px] font-semibold tracking-wide ${
              autoScroll
                ? 'bg-[#ECFDF3] dark:bg-[#064E3B] text-[#16865C] dark:text-[#34D399]'
                : 'bg-[#F8FAFC] dark:bg-[#0F172A] text-[#667085] dark:text-[#94A3B8]'
            }`}
          >
            {autoScroll
              ? tClean('activities_live_on')
              : tClean('activities_live_paused')}
          </span>
        </div>

        {/* Action Toolbar & Compact Process Simulator */}
        <div className="flex flex-wrap items-center justify-between gap-3 pb-3.5 border-b border-[#E4E7EC] dark:border-[#334155] shrink-0">
          <div className="flex flex-wrap items-center gap-2.5">
            <button
              type="button"
              onClick={onClearAll}
              className="px-4 h-8 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {tClean('activities_clear_log')}
            </button>
            <button
              type="button"
              onClick={() => setAutoScroll((v) => !v)}
              className="px-4 h-8 rounded-[8px] bg-white dark:bg-[#0F172A] border border-[#BFD3FF] dark:border-[#3B82F6]/50 hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 text-[#2563EB] dark:text-[#60A5FA] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {autoScroll
                ? tClean('activities_pause_autoscroll')
                : tClean('activities_resume_autoscroll')}
            </button>
            <button
              type="button"
              onClick={handleExportLog}
              className="px-4 h-8 rounded-[8px] bg-white dark:bg-[#0F172A] border border-[#BFD3FF] dark:border-[#3B82F6]/50 hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 text-[#2563EB] dark:text-[#60A5FA] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {tClean('activities_export_log')}
            </button>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <select
              aria-label="Simulated process"
              value={simApp}
              onChange={(e) => setSimApp(e.target.value)}
              className="h-8 px-2.5 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[#182230] dark:text-[#F1F5F9] text-[12px] focus:outline-none focus:border-[#2563EB]"
            >
              {trackedApps.map((app) => (
                <option key={app} value={app}>
                  {app}
                </option>
              ))}
            </select>
            <input
              aria-label="Simulated window title"
              type="text"
              value={simTitle}
              onChange={(e) => setSimTitle(e.target.value)}
              placeholder="Window title..."
              className="w-40 h-8 px-2.5 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[#182230] dark:text-[#F1F5F9] text-[12px] focus:outline-none focus:border-[#2563EB]"
            />
            <button
              type="button"
              onClick={() => onToggleSimulateProcess(simApp, simTitle)}
              className={`px-3 h-8 rounded-[8px] font-semibold text-[12px] cursor-pointer transition-colors ${
                simulatedProcesses[simApp]
                  ? 'bg-[#D92D20] hover:bg-[#B91C1C] text-white'
                  : 'bg-[#2563EB] hover:bg-[#1D4ED8] text-white'
              }`}
            >
              {simulatedProcesses[simApp]
                ? tClean('activities_sim_stop')
                : tClean('activities_sim_launch')}
            </button>
          </div>
        </div>

        {/* Table Column Headers */}
        <div className="grid grid-cols-[96px_1fr_140px] gap-3 px-2 pt-3 pb-2 text-[10px] font-bold uppercase tracking-[0.8px] text-[#667085] dark:text-[#94A3B8] shrink-0">
          <div>{tClean('activities_col_time')}</div>
          <div>{tClean('activities_col_event')}</div>
          <div className="text-right pr-2">{tClean('activities_col_status')}</div>
        </div>

        {/* Scrollable Rows */}
        <div ref={logContainerRef} className="flex-1 overflow-y-auto space-y-0.5">
          {activityLog.length === 0 ? (
            <div className="py-12 text-center text-[13px] text-[#667085] dark:text-[#94A3B8]">
              {tClean('activities_empty')}
            </div>
          ) : (
            activityLog.map((entry, idx) => {
              const statusInfo = inferActivityStatus(entry.message, entry.status);
              const label =
                tClean(STATUS_KEY_MAP[statusInfo.kind]) || statusInfo.label;
              return (
                <div
                  key={entry.id}
                  className={`grid grid-cols-[96px_1fr_140px] gap-3 items-center px-2 py-2.5 rounded-[5px] ${
                    idx % 2 === 0
                      ? 'bg-[#FBFCFD] dark:bg-[#0F172A]/45'
                      : 'bg-white dark:bg-[#1E293B]'
                  }`}
                >
                  <div className="font-mono text-[12px] font-medium text-[#667085] dark:text-[#94A3B8]">
                    {entry.timestamp}
                  </div>
                  <div className="text-[13px] font-medium text-[#344054] dark:text-[#E2E8F0] truncate">
                    {entry.message}
                  </div>
                  <div className="flex justify-end">
                    <span
                      className={`px-3 py-1 rounded-full text-[11px] font-semibold ${STATUS_PILL_STYLES[statusInfo.kind]}`}
                    >
                      {label}
                    </span>
                  </div>
                </div>
              );
            })
          )}
        </div>
      </div>
    </div>
  );
};
