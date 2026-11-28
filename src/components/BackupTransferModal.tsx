import React, { useEffect, useState } from 'react';
import type {
  AppStatePayload,
  BackupImportMode,
  BackupInspectionSummary,
  BackupSectionSelection,
} from '../types';

interface BackupTransferModalProps {
  mode: 'export' | 'import' | null;
  currentState: AppStatePayload;
  inspection: BackupInspectionSummary | null;
  onClose: () => void;
  onConfirmExport: (selection: BackupSectionSelection) => void;
  onConfirmImport: (
    selection: BackupSectionSelection,
    importMode: BackupImportMode
  ) => void;
  onShowAlert: (
    title: string,
    message: string,
    type?: 'info' | 'warning' | 'error'
  ) => void;
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

export const BackupTransferModal: React.FC<BackupTransferModalProps> = ({
  mode,
  currentState,
  inspection,
  onClose,
  onConfirmExport,
  onConfirmImport,
  onShowAlert,
  tClean,
}) => {
  const [selection, setSelection] = useState<BackupSectionSelection>({
    includeSettings: true,
    includeTimers: true,
    includeGroups: true,
    includeRules: true,
    includeSchedules: true,
    includeHistory: true,
  });
  const [importMode, setImportMode] = useState<BackupImportMode>('merge');

  useEffect(() => {
    if (!mode) return;
    if (mode === 'export') {
      setSelection({
        includeSettings: true,
        includeTimers: true,
        includeGroups: true,
        includeRules: true,
        includeSchedules: true,
        includeHistory: true,
      });
    } else if (inspection) {
      setSelection({
        includeSettings: inspection.hasSettings,
        includeTimers: inspection.timerCount > 0,
        includeGroups: inspection.groupCount > 0,
        includeRules: inspection.ruleCount > 0,
        includeSchedules: inspection.scheduleCount > 0,
        includeHistory: inspection.historyDaysCount > 0,
      });
      setImportMode('merge');
    }
  }, [mode, inspection]);

  if (!mode) return null;

  const isImport = mode === 'import';
  const curTimerCount = Object.keys(currentState.timers).length;
  const curGroupCount = Object.keys(currentState.groups || {}).length;
  const curRuleCount =
    Object.keys(currentState.keywordConfigs.timers).length +
    Object.keys(currentState.keywordConfigs.apps).length;
  const curSchedCount = currentState.schedules.length;
  const curHistoryDays = Object.keys(currentState.dailyHistory || {}).length;

  const rows: {
    key: keyof BackupSectionSelection;
    label: string;
    detail: string;
    available: boolean;
  }[] = [
    {
      key: 'includeSettings',
      label: tClean('backup_cat_settings'),
      detail: isImport
        ? inspection?.hasSettings
          ? tClean('backup_one_profile')
          : tClean('backup_empty_tag')
        : tClean('backup_one_profile'),
      available: !isImport || Boolean(inspection?.hasSettings),
    },
    {
      key: 'includeTimers',
      label: tClean('backup_cat_timers'),
      detail: `${isImport ? inspection?.timerCount ?? 0 : curTimerCount}`,
      available: !isImport || (inspection?.timerCount ?? 0) > 0,
    },
    {
      key: 'includeGroups',
      label: tClean('backup_cat_groups'),
      detail: `${isImport ? inspection?.groupCount ?? 0 : curGroupCount}`,
      available: !isImport || (inspection?.groupCount ?? 0) > 0,
    },
    {
      key: 'includeRules',
      label: tClean('backup_cat_rules'),
      detail: `${isImport ? inspection?.ruleCount ?? 0 : curRuleCount}`,
      available: !isImport || (inspection?.ruleCount ?? 0) > 0,
    },
    {
      key: 'includeSchedules',
      label: tClean('backup_cat_schedules'),
      detail: `${isImport ? inspection?.scheduleCount ?? 0 : curSchedCount}`,
      available: !isImport || (inspection?.scheduleCount ?? 0) > 0,
    },
    {
      key: 'includeHistory',
      label: tClean('backup_cat_history'),
      detail: isImport
        ? inspection && inspection.historyDaysCount > 0
          ? `${inspection.historyDaysCount}d (${inspection.historyEarliestDate} → ${inspection.historyLatestDate})`
          : tClean('backup_empty_tag')
        : tClean('backup_days_count', { count: curHistoryDays }),
      available: !isImport || (inspection?.historyDaysCount ?? 0) > 0,
    },
  ];

  const handleConfirm = () => {
    const anySelected = Object.values(selection).some(Boolean);
    if (!anySelected) {
      onShowAlert(
        tClean('error_title'),
        tClean('backup_select_one_error'),
        'warning'
      );
      return;
    }
    if (isImport) {
      onConfirmImport(selection, importMode);
    } else {
      onConfirmExport(selection);
    }
    onClose();
  };

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-[#172033]/50 backdrop-blur-[2px] p-4"
      role="dialog"
      aria-modal="true"
      aria-labelledby="backup-transfer-title"
    >
      <div className="w-full max-w-[540px] bg-white dark:bg-[#1E293B] border border-[#D0D5DD] dark:border-[#334155] rounded-[14px] shadow-2xl overflow-hidden flex flex-col">
        <div className="px-6 py-4 border-b border-[#E4E7EC] dark:border-[#334155] flex items-center justify-between">
          <div>
            <h2
              id="backup-transfer-title"
              className="text-[19px] font-bold text-[#182230] dark:text-[#F1F5F9]"
            >
              {isImport
                ? tClean('backup_import_title')
                : tClean('backup_export_title')}
            </h2>
            <p className="text-[12px] text-[#667085] dark:text-[#94A3B8] mt-0.5">
              {isImport
                ? tClean('backup_import_subtitle')
                : tClean('backup_export_subtitle')}
            </p>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close backup dialog"
            className="text-[22px] leading-none text-[#667085] dark:text-[#94A3B8] hover:text-[#182230] px-1 cursor-pointer"
          >
            ×
          </button>
        </div>

        <div className="p-6 space-y-4">
          <div className="space-y-2">
            {rows.map((row) => (
              <label
                key={row.key}
                className={`flex items-center justify-between gap-3 px-3.5 py-2.5 rounded-[9px] border ${
                  row.available
                    ? 'bg-[#F8FAFC] dark:bg-[#0F172A] border-[#E4E7EC] dark:border-[#334155] cursor-pointer'
                    : 'bg-[#F8FAFC]/50 dark:bg-[#0F172A]/40 border-[#E4E7EC]/60 dark:border-[#334155]/60 opacity-50 cursor-not-allowed'
                }`}
              >
                <div className="flex items-center gap-2.5">
                  <input
                    type="checkbox"
                    disabled={!row.available}
                    checked={row.available && selection[row.key]}
                    onChange={(e) =>
                      setSelection((prev) => ({
                        ...prev,
                        [row.key]: e.target.checked,
                      }))
                    }
                    className="w-4 h-4 rounded accent-[#2563EB] cursor-pointer"
                  />
                  <span className="text-[13px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
                    {row.label}
                  </span>
                </div>
                <span className="text-[12px] text-[#667085] dark:text-[#94A3B8] tabular-nums">
                  {row.detail}
                </span>
              </label>
            ))}
          </div>

          {isImport &&
            inspection?.timersOrSchedulesReferenceGroups &&
            !selection.includeGroups &&
            (selection.includeTimers || selection.includeSchedules) && (
              <div className="px-3.5 py-2.5 rounded-[8px] bg-[#FFFAEB] dark:bg-[#451A03] border border-[#FEC84B] dark:border-[#D97706] text-[12px] text-[#B7791F] dark:text-[#FBBF24]">
                {tClean('backup_group_dependency_note')}
              </div>
            )}

          {isImport && (
            <div className="bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] p-3.5 space-y-2">
              <div className="text-[12px] font-semibold text-[#344054] dark:text-[#E2E8F0]">
                {tClean('backup_import_mode_label')}
              </div>
              <div className="space-y-1.5">
                <label className="flex items-center gap-2 cursor-pointer text-[12px] text-[#344054] dark:text-[#CBD5E1]">
                  <input
                    type="radio"
                    name="backupImportMode"
                    checked={importMode === 'merge'}
                    onChange={() => setImportMode('merge')}
                    className="w-3.5 h-3.5 accent-[#2563EB]"
                  />
                  <span>{tClean('backup_mode_merge')}</span>
                </label>
                <label className="flex items-center gap-2 cursor-pointer text-[12px] text-[#344054] dark:text-[#CBD5E1]">
                  <input
                    type="radio"
                    name="backupImportMode"
                    checked={importMode === 'replace'}
                    onChange={() => setImportMode('replace')}
                    className="w-3.5 h-3.5 accent-[#2563EB]"
                  />
                  <span>{tClean('backup_mode_replace')}</span>
                </label>
              </div>
            </div>
          )}
        </div>

        <div className="px-6 py-4 border-t border-[#E4E7EC] dark:border-[#334155] flex items-center justify-end gap-2.5">
          <button
            type="button"
            onClick={onClose}
            className="px-5 h-9 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] cursor-pointer"
          >
            {tClean('scheduler_cancel')}
          </button>
          <button
            type="button"
            onClick={handleConfirm}
            className="px-6 h-9 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] cursor-pointer"
          >
            {isImport
              ? tClean('settings_import_config')
              : tClean('settings_export_config')}
          </button>
        </div>
      </div>
    </div>
  );
};
