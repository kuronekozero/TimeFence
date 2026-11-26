import React, { useEffect, useRef, useState } from 'react';
import type { ScheduleEvent } from '../types';
import {
  getDisplayAppTitle,
  isProtectedSelfApp,
  normalizeTimeInput,
} from '../utils/formatters';

type TranslateFn = (
  key: string,
  fallback?: string,
  params?: Record<string, string | number>
) => string;

interface ScheduleEventModalProps {
  isOpen: boolean;
  trackedApps: string[];
  prefilledDate?: string;
  prefilledStartTime?: string;
  prefilledEndTime?: string;
  existingSchedule?: ScheduleEvent | null;
  onClose: () => void;
  onSave: (payload: {
    appNames: string[];
    date: string;
    startTime: string;
    endTime: string;
    isRecurring: boolean;
    repeatEveryday: boolean;
    repeatDays: number[]; // 0=Mon..6=Sun
    existingSchedule?: ScheduleEvent | null;
  }) => void;
  onDelete: (schedule: ScheduleEvent, scope: 'single' | 'all') => void;
  onShowAlert: (
    title: string,
    message: string,
    type?: 'info' | 'warning' | 'error'
  ) => void;
  tc: TranslateFn;
}

const DAY_LETTER_KEYS = [
  'day_letter_mon',
  'day_letter_tue',
  'day_letter_wed',
  'day_letter_thu',
  'day_letter_fri',
  'day_letter_sat',
  'day_letter_sun',
];
const DAY_LETTER_FALLBACKS = ['M', 'T', 'W', 'T', 'F', 'S', 'S'];

export const ScheduleEventModal: React.FC<ScheduleEventModalProps> = ({
  isOpen,
  trackedApps,
  prefilledDate,
  prefilledStartTime,
  prefilledEndTime,
  existingSchedule,
  onClose,
  onSave,
  onDelete,
  onShowAlert,
  tc,
}) => {
  const [selectedApps, setSelectedApps] = useState<string[]>(['']);
  const [date, setDate] = useState('');
  const [startTime, setStartTime] = useState('18:00');
  const [endTime, setEndTime] = useState('20:00');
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

  useEffect(() => {
    if (!isOpen) return;
    setShowDeleteConfirm(false);
    if (existingSchedule) {
      setSelectedApps(
        existingSchedule.app_names.length > 0
          ? [...existingSchedule.app_names]
          : [trackedApps[0] || '']
      );
      setDate(existingSchedule.date);
      setStartTime(existingSchedule.start_time);
      setEndTime(existingSchedule.end_time);
      setIsRecurring(Boolean(existingSchedule.is_recurring));
      setRepeatEveryday(false);
      setRepeatDays([true, true, true, true, true, false, false]);
    } else {
      setSelectedApps([trackedApps[0] || '']);
      setDate(prefilledDate || new Date().toISOString().slice(0, 10));
      setStartTime(prefilledStartTime || '18:00');
      setEndTime(prefilledEndTime || '20:00');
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
  ]);

  if (!isOpen) return null;

  const allDropdownApps = Array.from(
    new Set([...trackedApps, ...selectedApps.filter(Boolean)])
  );

  const handleBrowseFile = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (file) {
      if (isProtectedSelfApp(file.name)) {
        onShowAlert(
          tc('error_title', 'Error'),
          tc(
            'cannot_block_self_error',
            `Cannot block ${file.name}.`,
            { app_name: file.name }
          ),
          'error'
        );
      } else {
        setSelectedApps((prev) => {
          const emptyIdx = prev.findIndex((a) => !a);
          if (emptyIdx >= 0) {
            const next = [...prev];
            next[emptyIdx] = file.name;
            return next;
          }
          return [...prev, file.name];
        });
      }
    }
    e.target.value = '';
  };

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const validApps = Array.from(
      new Set(selectedApps.map((a) => a.trim()).filter(Boolean))
    );
    if (validApps.length === 0) {
      onShowAlert(
        tc('error_title', 'Error'),
        tc('select_one_app_error', 'Please select at least one application.'),
        'error'
      );
      return;
    }

    for (const app of validApps) {
      if (isProtectedSelfApp(app)) {
        onShowAlert(
          tc('error_title', 'Error'),
          tc('cannot_block_self_error', `Cannot block ${app}.`, { app_name: app }),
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
      onShowAlert(
        tc('error_invalid_time_title', 'Invalid time'),
        tc('time_format_error', 'Enter times in HH:MM 24-hour format.'),
        'error'
      );
      return;
    }

    if (normStart >= normEnd) {
      onShowAlert(
        tc('error_invalid_time_title', 'Invalid range'),
        tc('start_before_end_error', 'Start time must be before end time.'),
        'error'
      );
      return;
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
        tc('warning_title', 'Warning'),
        tc(
          'select_one_day_error',
          'Choose at least one day of the week.'
        ),
        'error'
      );
      return;
    }

    onSave({
      appNames: validApps,
      date,
      startTime: normStart,
      endTime: normEnd,
      isRecurring,
      repeatEveryday,
      repeatDays: activeDayIndices,
      existingSchedule,
    });
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-[#172033]/35 backdrop-blur-[2px] p-4">
      <div className="w-full max-w-[780px] max-h-[90vh] bg-white border border-[#D0D5DD] rounded-[12px] shadow-2xl flex flex-col overflow-hidden">
        {/* Header */}
        <div className="px-6 py-4 border-b border-[#E4E7EC] flex items-center justify-between shrink-0">
          <h2 className="text-[19px] font-bold text-[#182230]">
            {existingSchedule
              ? tc('schedule_dialog_edit_header', 'Edit scheduled block')
              : tc('schedule_dialog_create_header', 'Create scheduled block')}
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label={tc('cancel_button', 'Close')}
            className="text-[22px] leading-none text-[#667085] hover:text-[#182230] px-1 cursor-pointer"
          >
            ×
          </button>
        </div>

        {/* Form Body */}
        <form onSubmit={handleSubmit} className="flex-1 overflow-y-auto px-6 py-5 space-y-5">
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            {/* Left Box: APPLICATIONS TO BLOCK */}
            <div className="bg-[#F8FAFC] border border-[#E4E7EC] rounded-[9px] p-4 space-y-2.5">
              <div className="text-[11px] font-bold uppercase tracking-[0.6px] text-[#667085]">
                {tc('apps_to_block_eyebrow', 'APPLICATIONS TO BLOCK')}
              </div>

              <div className="space-y-2 max-h-[120px] overflow-y-auto">
                {selectedApps.map((appVal, idx) => (
                  <div key={idx} className="flex items-center gap-2">
                    <select
                      aria-label={`${tc('app_section_label', 'Application')} ${idx + 1}`}
                      value={appVal}
                      onChange={(e) => {
                        const next = [...selectedApps];
                        next[idx] = e.target.value;
                        setSelectedApps(next);
                      }}
                      className="flex-1 h-9 px-3 rounded-[6px] bg-white border border-[#E4E7EC] text-[13px] font-medium text-[#344054] focus:outline-none focus:border-[#2563EB]"
                    >
                      <option value="">
                        {tc('dropdown_placeholder', 'Select an application...')}
                      </option>
                      {allDropdownApps.map((a) => (
                        <option key={a} value={a}>
                          {getDisplayAppTitle(a)} ({a})
                        </option>
                      ))}
                    </select>
                    {selectedApps.length > 1 && (
                      <button
                        type="button"
                        onClick={() =>
                          setSelectedApps((prev) =>
                            prev.filter((_, i) => i !== idx)
                          )
                        }
                        className="w-8 h-9 rounded-[6px] bg-white border border-[#E4E7EC] text-[#667085] hover:text-[#D92D20] text-[13px] cursor-pointer"
                      >
                        ×
                      </button>
                    )}
                  </div>
                ))}
              </div>

              <input
                ref={fileInputRef}
                type="file"
                accept=".exe,.app,.bin,.sh"
                className="hidden"
                onChange={handleBrowseFile}
              />

              <div className="flex items-center gap-2 pt-1">
                <button
                  type="button"
                  onClick={() =>
                    setSelectedApps((prev) => [...prev, trackedApps[0] || ''])
                  }
                  className="px-3.5 h-8 rounded-[8px] bg-white border border-[#BFD3FF] hover:bg-[#EFF6FF] text-[#2563EB] font-semibold text-[12px] cursor-pointer"
                >
                  {tc('add_app_short', '+ Add app')}
                </button>
                <button
                  type="button"
                  onClick={() => fileInputRef.current?.click()}
                  className="px-3.5 h-8 rounded-[8px] bg-white border border-[#E4E7EC] hover:bg-[#EEF2F6] text-[#667085] font-semibold text-[12px] cursor-pointer"
                >
                  {tc('browse_exe_short', 'Browse .exe')}
                </button>
              </div>
            </div>

            {/* Right Box: DATE & TIME */}
            <div className="bg-[#F8FAFC] border border-[#E4E7EC] rounded-[9px] p-4 space-y-3">
              <div className="text-[11px] font-bold uppercase tracking-[0.6px] text-[#667085]">
                {tc('schedule_date_time_eyebrow', 'DATE & TIME')}
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-[1.65fr_0.7fr_0.7fr] gap-2.5">
                <div>
                  <label className="block text-[12px] font-semibold text-[#667085] mb-1">
                    {tc('schedule_date_label', 'Date')}
                  </label>
                  <input
                    aria-label={tc('schedule_date_label', 'Date')}
                    type="date"
                    value={date}
                    onChange={(e) => setDate(e.target.value)}
                    required
                    className="w-full h-9 px-2.5 rounded-[8px] bg-white border border-[#E4E7EC] text-[13px] font-medium text-[#344054] focus:outline-none focus:border-[#2563EB]"
                  />
                </div>
                <div>
                  <label className="block text-[12px] font-semibold text-[#667085] mb-1">
                    {tc('schedule_start_label', 'Start')}
                  </label>
                  <input
                    aria-label={tc('schedule_start_label', 'Start')}
                    type="text"
                    value={startTime}
                    onChange={(e) => setStartTime(e.target.value)}
                    placeholder="18:00"
                    className="w-full h-9 px-2.5 rounded-[8px] bg-white border border-[#E4E7EC] text-[13px] font-medium text-[#344054] focus:outline-none focus:border-[#2563EB]"
                  />
                </div>
                <div>
                  <label className="block text-[12px] font-semibold text-[#667085] mb-1">
                    {tc('schedule_end_label', 'End')}
                  </label>
                  <input
                    aria-label={tc('schedule_end_label', 'End')}
                    type="text"
                    value={endTime}
                    onChange={(e) => setEndTime(e.target.value)}
                    placeholder="20:00"
                    className="w-full h-9 px-2.5 rounded-[8px] bg-white border border-[#E4E7EC] text-[13px] font-medium text-[#344054] focus:outline-none focus:border-[#2563EB]"
                  />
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
                  <span className="text-[13px] text-[#344054]">
                    {tc('schedule_repeat_checkbox', 'Repeat this block')}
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
                    <span className="text-[12px] text-[#344054]">
                      {tc('repeat_every_day_short', 'Every day')}
                    </span>
                  </label>
                )}
              </div>

              {isRecurring && !repeatEveryday && (
                <div className="flex flex-wrap items-center gap-3">
                  <span className="text-[12px] font-semibold text-[#667085] w-20">
                    {tc('repeat_on_label', 'Repeat on')}
                  </span>
                  <div className="flex items-center gap-2">
                    {DAY_LETTER_KEYS.map((key, idx) => {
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
                          className={`w-8 h-[30px] rounded-[7px] text-[12px] font-semibold border transition-colors cursor-pointer ${
                            active
                              ? 'bg-[#2563EB] border-[#2563EB] text-white'
                              : 'bg-white border-[#E4E7EC] text-[#667085] hover:bg-[#F8FAFC]'
                          }`}
                        >
                          {tc(key, DAY_LETTER_FALLBACKS[idx])}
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
            <div className="bg-[#FEF3F2] border border-[#FECACA] rounded-[9px] p-4 flex flex-wrap items-center justify-between gap-3">
              <div className="text-[13px] font-medium text-[#182230]">
                {existingSchedule.is_recurring
                  ? tc(
                      'delete_recurring_prompt',
                      'This is a recurring event. What would you like to delete?'
                    )
                  : tc('confirm_delete_prompt', 'Delete this schedule?')}
              </div>
              <div className="flex items-center gap-2">
                {existingSchedule.is_recurring ? (
                  <>
                    <button
                      type="button"
                      onClick={() => onDelete(existingSchedule, 'single')}
                      className="px-3.5 h-8 rounded-[8px] bg-[#D92D20] hover:bg-[#B91C1C] text-white font-semibold text-[12px] cursor-pointer"
                    >
                      {tc('delete_this_only_button', 'This only')}
                    </button>
                    <button
                      type="button"
                      onClick={() => onDelete(existingSchedule, 'all')}
                      className="px-3.5 h-8 rounded-[8px] bg-[#B91C1C] hover:bg-[#991B1B] text-white font-semibold text-[12px] cursor-pointer"
                    >
                      {tc('delete_all_button', 'All recurring')}
                    </button>
                  </>
                ) : (
                  <button
                    type="button"
                    onClick={() => onDelete(existingSchedule, 'single')}
                    className="px-3.5 h-8 rounded-[8px] bg-[#D92D20] hover:bg-[#B91C1C] text-white font-semibold text-[12px] cursor-pointer"
                  >
                    {tc('confirm_delete_title', 'Confirm delete')}
                  </button>
                )}
                <button
                  type="button"
                  onClick={() => setShowDeleteConfirm(false)}
                  className="px-3 h-8 rounded-[8px] bg-white border border-[#E4E7EC] text-[#344054] font-semibold text-[12px] cursor-pointer"
                >
                  {tc('cancel_button', 'Cancel')}
                </button>
              </div>
            </div>
          )}

          {/* Footer Buttons */}
          <div className="pt-3 border-t border-[#E4E7EC] flex items-center justify-end gap-2.5">
            {existingSchedule && !showDeleteConfirm && (
              <button
                type="button"
                onClick={() => setShowDeleteConfirm(true)}
                className="px-5 h-8 rounded-[8px] bg-[#D92D20] hover:bg-[#B91C1C] text-white font-semibold text-[12px] cursor-pointer"
              >
                {tc('delete_block_button', 'Delete block')}
              </button>
            )}
            <button
              type="button"
              onClick={onClose}
              className="px-5 h-8 rounded-[8px] bg-[#F8FAFC] border border-[#E4E7EC] hover:bg-[#EEF2F6] text-[#344054] font-semibold text-[12px] cursor-pointer"
            >
              {tc('cancel_button', 'Cancel')}
            </button>
            <button
              type="submit"
              className="px-6 h-8 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] cursor-pointer"
            >
              {existingSchedule
                ? tc('save_changes_button', 'Save changes')
                : tc('create_block_button', 'Create block')}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
};
