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
  onRefresh: () => void;
  onShowAlert: (
    title: string,
    message: string,
    type?: 'info' | 'warning' | 'error'
  ) => void;
  t: (key: string, params?: Record<string, string | number>) => string;
}

const STATUS_PILL_STYLES: Record<ActivityStatusKind, string> = {
  warning: 'bg-[#FFFAEB] text-[#B7791F]',
  monitoring: 'bg-[#ECFDF3] text-[#16865C]',
  settings: 'bg-[#EFF6FF] text-[#2563EB]',
  system: 'bg-[#F8FAFC] text-[#667085]',
  active: 'bg-[#ECFDF3] text-[#16865C]',
  blocked: 'bg-[#FEF3F2] text-[#D92D20]',
};

export const ActivitiesView: React.FC<ActivitiesViewProps> = ({
  activityLog,
  sessionStartTime,
  trackedApps,
  simulatedProcesses,
  onToggleSimulateProcess,
  onClearAll,
  onShowAlert,
  t,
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
      onShowAlert('Export log', 'No activities to export.', 'info');
      return;
    }
    const content = [
      'ActivityBlocker Activity Log',
      `Session started: ${sessionStartTime}`,
      '',
      ...activityLog.map((e) => {
        const badge = inferActivityStatus(e.message, e.status);
        return `[${e.timestamp}] [${badge.label}] ${e.message}`;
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
      'Export complete',
      t('export_complete_message', { filename }) ||
        `Exported ${activityLog.length} events to ${filename}.`,
      'info'
    );
  };

  return (
    <div className="flex flex-col h-full min-h-0">
      {/* Page Header */}
      <div className="mb-5 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] leading-tight">
          Activity log
        </h1>
        <p className="text-[14px] text-[#667085] mt-1">
          A chronological record of detected activity and blocking events.
        </p>
      </div>

      {/* 3 Stat Cards */}
      <div className="grid grid-cols-1 sm:grid-cols-3 gap-4 mb-5 shrink-0">
        <div className="bg-white border border-[#E4E7EC] rounded-[10px] px-5 py-4">
          <div className="text-[11px] font-bold uppercase tracking-[0.7px] text-[#667085] mb-1.5">
            EVENTS DETECTED
          </div>
          <div className="text-[24px] font-bold text-[#16865C]">
            {activityLog.length}
          </div>
        </div>

        <div className="bg-white border border-[#E4E7EC] rounded-[10px] px-5 py-4">
          <div className="text-[11px] font-bold uppercase tracking-[0.7px] text-[#667085] mb-1.5">
            AUTO-SCROLL
          </div>
          <div className="text-[24px] font-bold text-[#2563EB]">
            {autoScroll ? 'On' : 'Off'}
          </div>
        </div>

        <div className="bg-white border border-[#E4E7EC] rounded-[10px] px-5 py-4">
          <div className="text-[11px] font-bold uppercase tracking-[0.7px] text-[#667085] mb-1.5">
            SESSION STARTED
          </div>
          <div className="text-[24px] font-bold text-[#7356C5]">
            {sessionStartTime}
          </div>
        </div>
      </div>

      {/* Recent Events Table Card */}
      <div className="flex-1 min-h-0 bg-white border border-[#E4E7EC] rounded-[10px] p-5 flex flex-col">
        {/* Card Header + Status Pill */}
        <div className="flex flex-wrap items-center justify-between gap-3 mb-3 shrink-0">
          <h2 className="text-[17px] font-bold text-[#182230]">
            Recent events
          </h2>
          <span
            className={`px-3.5 py-1 rounded-full text-[11px] font-semibold tracking-wide ${
              autoScroll
                ? 'bg-[#ECFDF3] text-[#16865C]'
                : 'bg-[#F8FAFC] text-[#667085]'
            }`}
          >
            {autoScroll ? 'LIVE · AUTO-SCROLL ON' : 'PAUSED · AUTO-SCROLL OFF'}
          </span>
        </div>

        {/* Action Toolbar & Compact Process Simulator */}
        <div className="flex flex-wrap items-center justify-between gap-3 pb-3.5 border-b border-[#E4E7EC] shrink-0">
          <div className="flex flex-wrap items-center gap-2.5">
            <button
              type="button"
              onClick={onClearAll}
              className="px-4 h-8 rounded-[8px] bg-[#F8FAFC] border border-[#E4E7EC] hover:bg-[#EEF2F6] text-[#344054] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              Clear log
            </button>
            <button
              type="button"
              onClick={() => setAutoScroll((v) => !v)}
              className="px-4 h-8 rounded-[8px] bg-white border border-[#BFD3FF] hover:bg-[#EFF6FF] text-[#2563EB] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {autoScroll ? 'Pause auto-scroll' : 'Resume auto-scroll'}
            </button>
            <button
              type="button"
              onClick={handleExportLog}
              className="px-4 h-8 rounded-[8px] bg-white border border-[#BFD3FF] hover:bg-[#EFF6FF] text-[#2563EB] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              Export log
            </button>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <select
              aria-label="Simulated process"
              value={simApp}
              onChange={(e) => setSimApp(e.target.value)}
              className="h-8 px-2.5 rounded-[8px] bg-[#F8FAFC] border border-[#E4E7EC] text-[#182230] text-[12px] focus:outline-none focus:border-[#2563EB]"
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
              className="w-40 h-8 px-2.5 rounded-[8px] bg-[#F8FAFC] border border-[#E4E7EC] text-[#182230] text-[12px] focus:outline-none focus:border-[#2563EB]"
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
              {simulatedProcesses[simApp] ? 'Stop app' : 'Launch app'}
            </button>
          </div>
        </div>

        {/* Table Column Headers */}
        <div className="grid grid-cols-[96px_1fr_132px] gap-3 px-2 pt-3 pb-2 text-[10px] font-bold uppercase tracking-[0.8px] text-[#667085] shrink-0">
          <div>TIME</div>
          <div>EVENT</div>
          <div className="text-right pr-2">STATUS</div>
        </div>

        {/* Scrollable Rows */}
        <div ref={logContainerRef} className="flex-1 overflow-y-auto space-y-0.5">
          {activityLog.length === 0 ? (
            <div className="py-12 text-center text-[13px] text-[#667085]">
              No activity events recorded yet.
            </div>
          ) : (
            activityLog.map((entry, idx) => {
              const statusInfo = inferActivityStatus(entry.message, entry.status);
              return (
                <div
                  key={entry.id}
                  className={`grid grid-cols-[96px_1fr_132px] gap-3 items-center px-2 py-2.5 rounded-[5px] ${
                    idx % 2 === 0 ? 'bg-[#FBFCFD]' : 'bg-white'
                  }`}
                >
                  <div className="font-mono text-[12px] font-medium text-[#667085]">
                    {entry.timestamp}
                  </div>
                  <div className="text-[13px] font-medium text-[#344054] truncate">
                    {entry.message}
                  </div>
                  <div className="flex justify-end">
                    <span
                      className={`px-3 py-1 rounded-full text-[11px] font-semibold ${STATUS_PILL_STYLES[statusInfo.kind]}`}
                    >
                      {statusInfo.label}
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
