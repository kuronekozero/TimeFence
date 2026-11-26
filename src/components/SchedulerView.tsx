import React, { useEffect, useRef, useState } from 'react';
import type { ScheduleEvent } from '../types';
import {
  formatIsoDate,
  getDisplayAppTitle,
  getMondayOfWeek,
  pickScheduleColor,
} from '../utils/formatters';

type TranslateFn = (
  key: string,
  fallback?: string,
  params?: Record<string, string | number>
) => string;

interface SchedulerViewProps {
  schedules: ScheduleEvent[];
  onCreateSlotClick: (date: string, startTime: string, endTime: string) => void;
  onEditScheduleClick: (schedule: ScheduleEvent) => void;
  tc: TranslateFn;
}

const HOUR_HEIGHT = 36;
const DAY_KEYS = [
  'day_mon_upper',
  'day_tue_upper',
  'day_wed_upper',
  'day_thu_upper',
  'day_fri_upper',
  'day_sat_upper',
  'day_sun_upper',
];
const DAY_FALLBACKS = ['MON', 'TUE', 'WED', 'THU', 'FRI', 'SAT', 'SUN'];
const MONTH_FULL_KEYS = [
  'month_jan_full',
  'month_feb_full',
  'month_mar_full',
  'month_apr_full',
  'month_may_full',
  'month_jun_full',
  'month_jul_full',
  'month_aug_full',
  'month_sep_full',
  'month_oct_full',
  'month_nov_full',
  'month_dec_full',
];
const MONTH_SHORT_KEYS = [
  'month_jan_short',
  'month_feb_short',
  'month_mar_short',
  'month_apr_short',
  'month_may_short',
  'month_jun_short',
  'month_jul_short',
  'month_aug_short',
  'month_sep_short',
  'month_oct_short',
  'month_nov_short',
  'month_dec_short',
];

function parseMinutes(hhmm: string): number {
  const [h, m] = hhmm.split(':').map((n) => parseInt(n, 10) || 0);
  return h * 60 + m;
}

export const SchedulerView: React.FC<SchedulerViewProps> = ({
  schedules,
  onCreateSlotClick,
  onEditScheduleClick,
  tc,
}) => {
  const [weekStart, setWeekStart] = useState<Date>(() =>
    getMondayOfWeek(new Date())
  );
  const [now, setNow] = useState<Date>(() => new Date());
  const gridScrollRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    const id = window.setInterval(() => setNow(new Date()), 15000);
    return () => window.clearInterval(id);
  }, []);

  useEffect(() => {
    if (gridScrollRef.current) {
      gridScrollRef.current.scrollTop = 7 * HOUR_HEIGHT;
    }
  }, []);

  const weekDays = Array.from({ length: 7 }, (_, i) => {
    const d = new Date(weekStart);
    d.setDate(weekStart.getDate() + i);
    return d;
  });

  const weekEnd = weekDays[6];
  const weekRangeText =
    weekStart.getMonth() === weekEnd.getMonth()
      ? `${weekStart.getDate()} – ${weekEnd.getDate()} ${tc(MONTH_FULL_KEYS[weekEnd.getMonth()], '')} ${weekEnd.getFullYear()}`
      : `${weekStart.getDate()} ${tc(MONTH_SHORT_KEYS[weekStart.getMonth()], '')} – ${weekEnd.getDate()} ${tc(MONTH_SHORT_KEYS[weekEnd.getMonth()], '')} ${weekEnd.getFullYear()}`;

  const todayIso = formatIsoDate(now);
  const currentMinutes = now.getHours() * 60 + now.getMinutes();
  const timeIndicatorTop = (currentMinutes / 60) * HOUR_HEIGHT;
  const todayColIndex = weekDays.findIndex((d) => formatIsoDate(d) === todayIso);

  return (
    <div className="flex flex-col h-full min-h-0">
      {/* Page Header */}
      <div className="mb-4 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] leading-tight">
          {tc('nav_scheduler', 'Scheduler')}
        </h1>
        <p className="text-[14px] text-[#667085] mt-1">
          {tc(
            'scheduler_instructions',
            'Click an empty time slot to create a block. Select a block to edit it.'
          )}
        </p>
      </div>

      {/* Week Navigation Bar */}
      <div className="bg-white border border-[#E4E7EC] rounded-[10px] px-4 py-3 mb-4 flex items-center justify-between shrink-0">
        <button
          type="button"
          onClick={() => {
            const prev = new Date(weekStart);
            prev.setDate(weekStart.getDate() - 7);
            setWeekStart(prev);
          }}
          className="px-4 h-9 rounded-[8px] bg-[#F8FAFC] border border-[#E4E7EC] hover:bg-[#EEF2F6] text-[#344054] font-semibold text-[13px] transition-colors cursor-pointer"
        >
          ‹ {tc('scheduler_prev_week', 'Previous')}
        </button>

        <div className="text-[16px] font-semibold text-[#182230]">
          {weekRangeText}
        </div>

        <button
          type="button"
          onClick={() => {
            const next = new Date(weekStart);
            next.setDate(weekStart.getDate() + 7);
            setWeekStart(next);
          }}
          className="px-4 h-9 rounded-[8px] bg-[#F8FAFC] border border-[#E4E7EC] hover:bg-[#EEF2F6] text-[#344054] font-semibold text-[13px] transition-colors cursor-pointer"
        >
          {tc('scheduler_next_week', 'Next')} ›
        </button>
      </div>

      {/* Calendar Grid Card */}
      <div className="flex-1 min-h-0 bg-white border border-[#E4E7EC] rounded-[10px] overflow-hidden flex flex-col">
        <div ref={gridScrollRef} className="flex-1 min-h-0 overflow-auto">
          <div className="min-w-[680px]">
            {/* Sticky Day Headers */}
            <div className="sticky top-0 z-20 grid grid-cols-[68px_repeat(7,1fr)] bg-[#F8FAFC] border-b border-[#E4E7EC] h-[50px]">
              <div className="border-r border-[#E4E7EC]" />
              {weekDays.map((dayDate, idx) => {
                const iso = formatIsoDate(dayDate);
                const isToday = iso === todayIso;
                return (
                  <div
                    key={iso}
                    className="flex flex-col items-center justify-center border-r border-[#E4E7EC] last:border-r-0"
                  >
                    <span className="text-[11px] font-bold tracking-[0.8px] text-[#667085] leading-tight">
                      {tc(DAY_KEYS[idx], DAY_FALLBACKS[idx])}
                    </span>
                    <span
                      className={`text-[14px] font-bold leading-tight mt-0.5 ${
                        isToday ? 'text-[#2563EB]' : 'text-[#182230]'
                      }`}
                    >
                      {dayDate.getDate()}
                    </span>
                  </div>
                );
              })}
            </div>

            {/* 24-Hour Grid Body */}
            <div
              className="relative grid grid-cols-[68px_repeat(7,1fr)]"
              style={{ height: `${24 * HOUR_HEIGHT}px` }}
            >
              {/* Hour Labels */}
              <div className="relative border-r border-[#E4E7EC] bg-white">
                {Array.from({ length: 24 }, (_, hour) => (
                  <div
                    key={hour}
                    style={{ height: `${HOUR_HEIGHT}px` }}
                    className="pr-2 flex items-start justify-end text-[10px] font-medium text-[#667085] pt-1 overflow-hidden leading-none"
                  >
                    {`${String(hour).padStart(2, '0')}:00`}
                  </div>
                ))}
              </div>

              {/* 7 Day Columns */}
              {weekDays.map((dayDate) => {
                const dateIso = formatIsoDate(dayDate);
                const daySchedules = schedules.filter((s) => s.date === dateIso);

                return (
                  <div
                    key={dateIso}
                    className="relative border-r border-[#E4E7EC] last:border-r-0 bg-white"
                  >
                    {/* Clickable Hour Slots */}
                    {Array.from({ length: 24 }, (_, hour) => {
                      const startStr = `${String(hour).padStart(2, '0')}:00`;
                      const endHour = Math.min(23, hour + 1);
                      const endStr =
                        hour === 23
                          ? '23:59'
                          : `${String(endHour).padStart(2, '0')}:00`;
                      return (
                        <button
                          key={hour}
                          type="button"
                          aria-label={`${dateIso} ${startStr}`}
                          style={{ height: `${HOUR_HEIGHT}px` }}
                          onClick={() =>
                            onCreateSlotClick(dateIso, startStr, endStr)
                          }
                          className="w-full block border-b border-[#EEF1F5] hover:bg-[#EFF6FF]/60 transition-colors cursor-pointer"
                        />
                      );
                    })}

                    {/* Schedule Blocks - preserve solid saturated background on hover */}
                    {daySchedules.map((sched) => {
                      const startMin = parseMinutes(sched.start_time);
                      const endMin = Math.max(
                        startMin + 30,
                        parseMinutes(sched.end_time)
                      );
                      const topPx = (startMin / 60) * HOUR_HEIGHT;
                      const heightPx = Math.max(
                        24,
                        ((endMin - startMin) / 60) * HOUR_HEIGHT
                      );
                      const firstApp = getDisplayAppTitle(
                        sched.app_names[0] || tc('blocked_fallback_label', 'Blocked')
                      );
                      const appText =
                        sched.app_names.length > 1
                          ? `${firstApp} (+${sched.app_names.length - 1})`
                          : firstApp;
                      const palette = pickScheduleColor(
                        sched.app_names,
                        sched.color
                      );

                      return (
                        <button
                          key={sched.id}
                          type="button"
                          onClick={(e) => {
                            e.stopPropagation();
                            onEditScheduleClick(sched);
                          }}
                          style={{
                            top: `${topPx + 2}px`,
                            height: `${heightPx - 4}px`,
                            backgroundColor: palette.bg,
                          }}
                          className="schedule-block-btn absolute left-1.5 right-1.5 z-10 rounded-[6px] text-white px-2.5 py-1 flex flex-col items-start justify-center text-left shadow-xs overflow-hidden cursor-pointer hover:brightness-90 active:brightness-85 focus:outline-none focus:ring-2 focus:ring-white/60 transition-[filter,transform]"
                        >
                          <span className="text-[11px] font-semibold truncate w-full leading-tight text-white">
                            {appText}
                          </span>
                          {heightPx >= 34 && (
                            <span className="text-[9.5px] text-white/95 leading-tight mt-0.5">
                              {sched.start_time} – {sched.end_time}
                            </span>
                          )}
                        </button>
                      );
                    })}
                  </div>
                );
              })}

              {/* Red Live Current-Time Line & Dot */}
              <div
                style={{ top: `${timeIndicatorTop}px` }}
                className="pointer-events-none absolute left-[68px] right-0 z-20 flex items-center"
              >
                <div className="h-[2px] w-full bg-[#D92D20]/70" />
                {todayColIndex >= 0 && (
                  <div
                    style={{
                      left: `calc((100% / 7) * ${todayColIndex})`,
                    }}
                    className="absolute w-2.5 h-2.5 -ml-1 rounded-full bg-[#D92D20]"
                  />
                )}
              </div>
            </div>
          </div>
        </div>
      </div>

      {/* Bottom Action Bar */}
      <div className="pt-3 flex flex-wrap items-center gap-3 shrink-0">
        <button
          type="button"
          onClick={() => onCreateSlotClick(todayIso, '18:00', '20:00')}
          className="px-4 h-8 rounded-full bg-[#EFF6FF] hover:bg-[#DBEAFE] text-[#2563EB] font-semibold text-[12px] transition-colors cursor-pointer"
        >
          {tc('scheduler_new_block', '+ New scheduled block')}
        </button>
        <span className="text-[12px] text-[#667085]">
          {tc(
            'scheduler_footer_hint',
            'Schedules apply to the selected applications and repeat days.'
          )}
        </span>
      </div>
    </div>
  );
};
