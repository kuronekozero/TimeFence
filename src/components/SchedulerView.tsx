import React, { useEffect, useRef, useState } from 'react';
import type { AppGroup, ScheduleEvent } from '../types';
import {
  formatBudgetDuration,
  formatIsoDate,
  getDisplayAppTitle,
  getMondayOfWeek,
  pickScheduleColor,
} from '../utils/formatters';
import { hasActiveKeywordFilter } from '../utils/ruleEngine';

interface SchedulerViewProps {
  schedules: ScheduleEvent[];
  groups?: Record<string, AppGroup>;
  onCreateSlotClick: (date: string, startTime: string, endTime: string) => void;
  onEditScheduleClick: (schedule: ScheduleEvent) => void;
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

const HOUR_HEIGHT = 36;
const DAY_COL_KEYS = [
  'scheduler_col_mon',
  'scheduler_col_tue',
  'scheduler_col_wed',
  'scheduler_col_thu',
  'scheduler_col_fri',
  'scheduler_col_sat',
  'scheduler_col_sun',
];
const MONTH_KEYS = [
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
  groups,
  onCreateSlotClick,
  onEditScheduleClick,
  tClean,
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
  const startMonthName = tClean(MONTH_KEYS[weekStart.getMonth()]);
  const endMonthName = tClean(MONTH_KEYS[weekEnd.getMonth()]);
  const weekRangeText =
    weekStart.getMonth() === weekEnd.getMonth()
      ? `${weekStart.getDate()} – ${weekEnd.getDate()} ${endMonthName} ${weekEnd.getFullYear()}`
      : `${weekStart.getDate()} ${startMonthName} – ${weekEnd.getDate()} ${endMonthName} ${weekEnd.getFullYear()}`;

  const todayIso = formatIsoDate(now);
  const currentMinutes = now.getHours() * 60 + now.getMinutes();
  const timeIndicatorTop = (currentMinutes / 60) * HOUR_HEIGHT;
  const todayColIndex = weekDays.findIndex((d) => formatIsoDate(d) === todayIso);

  return (
    <div className="flex flex-col h-full min-h-0">
      {/* Page Header */}
      <div className="mb-4 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] dark:text-[#F1F5F9] leading-tight">
          {tClean('scheduler_title')}
        </h1>
        <p className="text-[14px] text-[#667085] dark:text-[#94A3B8] mt-1">
          {tClean('scheduler_instructions')}
        </p>
      </div>

      {/* Week Navigation Bar */}
      <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] px-4 py-3 mb-4 flex items-center justify-between shrink-0">
        <button
          type="button"
          onClick={() => {
            const prev = new Date(weekStart);
            prev.setDate(weekStart.getDate() - 7);
            setWeekStart(prev);
          }}
          className="px-4 h-9 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[13px] transition-colors cursor-pointer"
        >
          {tClean('scheduler_prev')}
        </button>

        <div className="text-[16px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
          {weekRangeText}
        </div>

        <button
          type="button"
          onClick={() => {
            const next = new Date(weekStart);
            next.setDate(weekStart.getDate() + 7);
            setWeekStart(next);
          }}
          className="px-4 h-9 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[13px] transition-colors cursor-pointer"
        >
          {tClean('scheduler_next')}
        </button>
      </div>

      {/* Calendar Grid Card */}
      <div className="flex-1 min-h-0 bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] overflow-hidden flex flex-col">
        <div ref={gridScrollRef} className="flex-1 min-h-0 overflow-auto">
          <div className="min-w-[680px]">
            {/* Sticky Day Headers */}
            <div className="sticky top-0 z-20 grid grid-cols-[68px_repeat(7,1fr)] bg-[#F8FAFC] dark:bg-[#0F172A] border-b border-[#E4E7EC] dark:border-[#334155] h-[50px]">
              <div className="border-r border-[#E4E7EC] dark:border-[#334155]" />
              {weekDays.map((dayDate, idx) => {
                const iso = formatIsoDate(dayDate);
                const isToday = iso === todayIso;
                return (
                  <div
                    key={iso}
                    className="flex flex-col items-center justify-center border-r border-[#E4E7EC] dark:border-[#334155] last:border-r-0"
                  >
                    <span className="text-[11px] font-bold tracking-[0.8px] text-[#667085] dark:text-[#94A3B8] leading-tight">
                      {tClean(DAY_COL_KEYS[idx])}
                    </span>
                    <span
                      className={`text-[14px] font-bold leading-tight mt-0.5 ${
                        isToday
                          ? 'text-[#2563EB] dark:text-[#60A5FA]'
                          : 'text-[#182230] dark:text-[#F1F5F9]'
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
              <div className="relative border-r border-[#E4E7EC] dark:border-[#334155] bg-white dark:bg-[#1E293B]">
                {Array.from({ length: 24 }, (_, hour) => (
                  <div
                    key={hour}
                    style={{ height: `${HOUR_HEIGHT}px` }}
                    className="pr-2 flex items-start justify-end text-[10px] font-medium text-[#667085] dark:text-[#94A3B8] pt-1 overflow-hidden leading-none"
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
                    className="relative border-r border-[#E4E7EC] dark:border-[#334155] last:border-r-0 bg-white dark:bg-[#1E293B]"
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
                          aria-label={`Create block on ${dateIso} at ${startStr}`}
                          style={{ height: `${HOUR_HEIGHT}px` }}
                          onClick={() =>
                            onCreateSlotClick(dateIso, startStr, endStr)
                          }
                          className="block w-full border-b border-[#EEF1F5] dark:border-[#334155]/70 hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/30 transition-colors cursor-pointer"
                        />
                      );
                    })}

                    {/* Schedule Blocks */}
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
                      const labels = [
                        ...(sched.group_ids || []).map((gid) =>
                          groups?.[gid] ? `[${groups[gid].name}]` : `[Group]`
                        ),
                        ...sched.app_names.map((a) => getDisplayAppTitle(a)),
                      ];
                      const hasKeywordRules =
                        Object.values(sched.app_keyword_rules || {}).some((r) =>
                          hasActiveKeywordFilter(r)
                        ) ||
                        (sched.group_ids || []).some((gid) =>
                          Object.values(groups?.[gid]?.member_rules || {}).some((r) =>
                            hasActiveKeywordFilter(r)
                          )
                        );
                      const firstLabel = labels[0] || 'App';
                      const rawTitle =
                        labels.length > 1
                          ? `${firstLabel} (+${labels.length - 1})`
                          : firstLabel;
                      const titledWithKw = hasKeywordRules
                        ? `${rawTitle} · kw`
                        : rawTitle;
                      const appText = sched.reverse_mode
                        ? `${tClean('reverse_badge')}: ${titledWithKw}`
                        : titledWithKw;
                      const palette = sched.reverse_mode
                        ? { bg: '#D97706', hoverBg: '#B45309' }
                        : pickScheduleColor(sched.app_names, sched.color);
                      const isTimeLimit =
                        sched.rule_mode === 'time_limit' &&
                        (sched.time_limit_seconds ?? 0) > 0;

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
                          className="absolute left-1.5 right-1.5 z-10 rounded-[6px] text-white px-2.5 py-1 flex flex-col items-start justify-center text-left shadow-xs overflow-hidden cursor-pointer border border-white/20 hover:ring-2 hover:ring-white/85 hover:shadow-md transition-all"
                        >
                          <span className="text-[11px] font-semibold truncate w-full leading-tight">
                            {appText}
                          </span>
                          {heightPx >= 34 && (
                            <span className="text-[9.5px] text-white/95 truncate w-full leading-tight mt-0.5">
                              {sched.start_time}–{sched.end_time}
                              {isTimeLimit && heightPx < 50
                                ? ` · ${formatBudgetDuration(
                                    sched.time_limit_seconds || 0
                                  )}`
                                : ''}
                            </span>
                          )}
                          {isTimeLimit && heightPx >= 50 && (
                            <span className="text-[9.5px] font-medium text-white/95 truncate w-full leading-tight mt-0.5">
                              {tClean('scheduler_limit_badge')}:{' '}
                              {formatBudgetDuration(
                                sched.time_limit_seconds || 0
                              )}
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
                <div className="h-[2px] w-full bg-[#D92D20]/75" />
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
          className="px-4 h-8 rounded-full bg-[#EFF6FF] dark:bg-[#1E3A8A]/50 hover:bg-[#DBEAFE] dark:hover:bg-[#1E3A8A]/70 text-[#2563EB] dark:text-[#93C5FD] font-semibold text-[12px] transition-colors cursor-pointer"
        >
          {tClean('scheduler_new_block')}
        </button>
        <span className="text-[12px] text-[#667085] dark:text-[#94A3B8]">
          {tClean('scheduler_footer_hint')}
        </span>
      </div>
    </div>
  );
};
