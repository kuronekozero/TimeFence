import React, { useMemo, useState } from 'react';
import type {
  AppCategory,
  AppGroup,
  DailyUsageSnapshot,
  KeywordConfig,
  ScheduleEvent,
  StatsRangeMode,
  TimerData,
} from '../types';
import {
  aggregateUsageStatistics,
  formatBudgetDuration,
  getAppAvatarLetter,
  getDisplayAppTitle,
  getTodayIsoDate,
  shiftAnchorDateIso,
} from '../utils/formatters';
import {
  normalizeAppKey,
  resolveScheduleTargetApps,
  resolveTimerTargetApps,
} from '../utils/ruleEngine';

interface StatisticsViewProps {
  dailyHistory?: Record<string, DailyUsageSnapshot>;
  timers: Record<string, TimerData>;
  groups?: Record<string, AppGroup>;
  schedules: ScheduleEvent[];
  keywordConfigs: Record<string, KeywordConfig>;
  onQuickLimitApp: (appName: string) => void;
  onQuickLimitSite: (browserApp: string, site: string) => void;
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

const CATEGORY_COLORS: Record<AppCategory, string> = {
  work: '#2563EB',
  browser: '#0EA5E9',
  games: '#8B5CF6',
  social: '#16865C',
  media: '#D97706',
  other: '#64748B',
};

const CATEGORY_KEYS: Record<AppCategory, string> = {
  work: 'stats_cat_work',
  browser: 'stats_cat_browser',
  games: 'stats_cat_games',
  social: 'stats_cat_social',
  media: 'stats_cat_media',
  other: 'stats_cat_other',
};

type BreakdownFilter = 'all' | 'programs' | 'browsers' | 'websites';

export const StatisticsView: React.FC<StatisticsViewProps> = ({
  dailyHistory,
  timers,
  groups,
  schedules,
  keywordConfigs,
  onQuickLimitApp,
  onQuickLimitSite,
  tClean,
}) => {
  const [range, setRange] = useState<StatsRangeMode>('week');
  const [anchorDateIso, setAnchorDateIso] = useState<string>(() => getTodayIsoDate());
  const [hoveredBucketKey, setHoveredBucketKey] = useState<string | null>(null);
  const [filterMode, setFilterMode] = useState<BreakdownFilter>('all');

  const dayNames = useMemo(
    () => [
      tClean('day_mon'),
      tClean('day_tue'),
      tClean('day_wed'),
      tClean('day_thu'),
      tClean('day_fri'),
      tClean('day_sat'),
      tClean('day_sun'),
    ],
    [tClean]
  );

  const stats = useMemo(
    () => aggregateUsageStatistics(dailyHistory, range, anchorDateIso, dayNames),
    [dailyHistory, range, anchorDateIso, dayNames]
  );

  const todayIso = getTodayIsoDate();
  const isViewingLivePeriod =
    todayIso >= stats.periodStartIso && todayIso <= stats.periodEndIso;

  const limitedAppsSet = useMemo(() => {
    const set = new Set<string>();
    for (const tm of Object.values(timers)) {
      for (const appName of resolveTimerTargetApps(tm, groups)) {
        set.add(normalizeAppKey(appName));
      }
    }
    return set;
  }, [timers, groups]);

  const scheduledAppsSet = useMemo(() => {
    const set = new Set<string>();
    for (const s of schedules) {
      for (const appName of resolveScheduleTargetApps(s, groups)) {
        set.add(normalizeAppKey(appName));
      }
    }
    return set;
  }, [schedules, groups]);

  const limitedSiteSet = useMemo(() => {
    const set = new Set<string>();
    for (const kw of Object.values(keywordConfigs)) {
      if (!kw.enabled) continue;
      for (const word of kw.keywords) {
        if (word.trim()) set.add(word.trim().toLowerCase());
      }
    }
    for (const grp of Object.values(groups || {})) {
      for (const rule of Object.values(grp.member_rules || {})) {
        if (!rule?.enabled) continue;
        for (const word of rule.keywords || []) {
          if (word.trim()) set.add(word.trim().toLowerCase());
        }
      }
    }
    return set;
  }, [keywordConfigs, groups]);

  const controlledAppsCount = useMemo(
    () =>
      stats.apps.filter(
        (a) =>
          limitedAppsSet.has(a.app.toLowerCase()) ||
          scheduledAppsSet.has(a.app.toLowerCase())
      ).length,
    [stats.apps, limitedAppsSet, scheduledAppsSet]
  );

  const filteredApps = useMemo(() => {
    if (filterMode === 'programs') return stats.apps.filter((a) => !a.isBrowser);
    if (filterMode === 'browsers') return stats.apps.filter((a) => a.isBrowser);
    if (filterMode === 'websites') return [];
    return stats.apps;
  }, [stats.apps, filterMode]);

  const showWebsitesPanel = filterMode === 'all' || filterMode === 'websites';
  const showAppsPanel = filterMode !== 'websites';

  const maxBucketSeconds = useMemo(() => {
    const maxVal = Math.max(0, ...stats.timeline.map((b) => b.totalSeconds));
    return maxVal > 0 ? maxVal : 3600;
  }, [stats.timeline]);

  const hoveredBucket = useMemo(
    () => stats.timeline.find((b) => b.key === hoveredBucketKey) || null,
    [stats.timeline, hoveredBucketKey]
  );

  // Donut chart geometry
  const donutSegments = useMemo(() => {
    const radius = 56;
    const circumference = 2 * Math.PI * radius;
    let offset = 0;
    return stats.categories.map((cat) => {
      const length = stats.totalSeconds > 0
        ? (cat.seconds / stats.totalSeconds) * circumference
        : 0;
      const seg = {
        ...cat,
        color: CATEGORY_COLORS[cat.category],
        strokeDasharray: `${Math.max(0, length - 1.5)} ${circumference}`,
        strokeDashoffset: -offset,
      };
      offset += length;
      return seg;
    });
  }, [stats.categories, stats.totalSeconds]);

  const periodHeading = useMemo(() => {
    if (range === 'day') return anchorDateIso;
    if (range === 'week') return `${stats.periodStartIso} — ${stats.periodEndIso}`;
    const d = new Date(`${anchorDateIso}T00:00:00`);
    const monthKeys = [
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
    return `${tClean(monthKeys[d.getMonth()] || 'month_nov_short')} ${d.getFullYear()}`;
  }, [range, anchorDateIso, stats.periodStartIso, stats.periodEndIso, tClean]);

  const timelineTitle =
    range === 'day'
      ? tClean('stats_chart_timeline_day')
      : range === 'week'
      ? tClean('stats_chart_timeline_week')
      : tClean('stats_chart_timeline_month');

  const topApp = stats.apps[0];
  const topSite = stats.websites[0];
  const peakHourLabel = `${String(stats.peakHourIndex).padStart(2, '0')}:00`;

  const handleInspectBucket = (dateIso: string) => {
    setAnchorDateIso(dateIso);
    if (range !== 'day') {
      setRange('day');
    }
  };

  return (
    <div className="flex flex-col h-full min-h-0 overflow-y-auto pr-1">
      {/* Header + Controls */}
      <div className="mb-5 flex flex-wrap items-end justify-between gap-4 shrink-0">
        <div>
          <div className="flex items-center gap-2.5">
            <h1 className="text-[28px] font-bold text-[#182230] dark:text-[#F1F5F9] leading-tight">
              {tClean('stats_title')}
            </h1>
            {isViewingLivePeriod && (
              <span className="inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full bg-[#ECFDF3] dark:bg-[#064E3B] border border-[#A7F3D0] dark:border-[#047857] text-[#16865C] dark:text-[#34D399] text-[11px] font-bold">
                <span className="w-1.5 h-1.5 rounded-full bg-[#16865C] dark:bg-[#34D399] animate-pulse" />
                {tClean('stats_live_badge')}
              </span>
            )}
          </div>
          <p className="text-[14px] text-[#667085] dark:text-[#94A3B8] mt-1">
            {tClean('stats_subtitle')}
          </p>
        </div>

        {/* Timeframe + Individual Day Picker */}
        <div className="flex flex-wrap items-center gap-2.5">
          <div className="inline-flex rounded-[8px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] p-1">
            {(
              [
                ['day', 'stats_range_day'],
                ['week', 'stats_range_week'],
                ['month', 'stats_range_month'],
              ] as const
            ).map(([mode, labelKey]) => (
              <button
                key={mode}
                type="button"
                onClick={() => setRange(mode)}
                className={`px-3.5 h-8 rounded-[6px] text-[12px] font-semibold transition-colors cursor-pointer ${
                  range === mode
                    ? 'bg-[#2563EB] text-white'
                    : 'text-[#667085] dark:text-[#94A3B8] hover:text-[#182230] dark:hover:text-[#F1F5F9]'
                }`}
              >
                {tClean(labelKey)}
              </button>
            ))}
          </div>

          <div className="inline-flex items-center gap-1.5 bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[8px] px-2 h-10">
            <button
              type="button"
              aria-label="Previous period"
              onClick={() => setAnchorDateIso((d) => shiftAnchorDateIso(d, range, -1))}
              className="w-7 h-7 rounded-[6px] text-[#667085] dark:text-[#94A3B8] hover:bg-[#F2F4F7] dark:hover:bg-[#334155] text-[15px] font-bold cursor-pointer"
            >
              ‹
            </button>
            <input
              aria-label={tClean('stats_pick_day_label')}
              type="date"
              value={anchorDateIso}
              onChange={(e) => {
                if (e.target.value) setAnchorDateIso(e.target.value);
              }}
              className="bg-transparent text-[12px] font-semibold text-[#182230] dark:text-[#F1F5F9] tabular-nums focus:outline-none cursor-pointer"
            />
            <button
              type="button"
              aria-label="Next period"
              onClick={() => setAnchorDateIso((d) => shiftAnchorDateIso(d, range, 1))}
              className="w-7 h-7 rounded-[6px] text-[#667085] dark:text-[#94A3B8] hover:bg-[#F2F4F7] dark:hover:bg-[#334155] text-[15px] font-bold cursor-pointer"
            >
              ›
            </button>
            <button
              type="button"
              onClick={() => setAnchorDateIso(getTodayIsoDate())}
              className="ml-1 px-2.5 h-7 rounded-[6px] bg-[#EFF6FF] dark:bg-[#1E3A8A]/50 text-[#2563EB] dark:text-[#93C5FD] text-[11px] font-semibold cursor-pointer hover:bg-[#DBEAFE] dark:hover:bg-[#1E3A8A]/70"
            >
              {tClean('stats_today_btn')}
            </button>
          </div>
        </div>
      </div>

      {/* 4 Summary Metrics Row */}
      <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4 mb-5 shrink-0">
        <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] px-4 py-3.5">
          <div className="text-[12px] font-medium text-[#667085] dark:text-[#94A3B8]">
            {tClean('stats_kpi_total_time')}
          </div>
          <div className="mt-1 flex items-baseline justify-between gap-2">
            <span className="text-[24px] font-bold text-[#182230] dark:text-[#F1F5F9] tabular-nums">
              {formatBudgetDuration(stats.totalSeconds)}
            </span>
            {stats.comparisonDeltaPercent !== null && (
              <span
                className={`text-[12px] font-semibold tabular-nums ${
                  stats.comparisonDeltaPercent > 0
                    ? 'text-[#D97706] dark:text-[#FBBF24]'
                    : 'text-[#16865C] dark:text-[#34D399]'
                }`}
              >
                {stats.comparisonDeltaPercent > 0 ? '+' : ''}
                {stats.comparisonDeltaPercent}%
              </span>
            )}
          </div>
          <div className="mt-1 text-[12px] text-[#667085] dark:text-[#94A3B8] tabular-nums">
            {periodHeading}
            {stats.activeDaysCount > 1 &&
              ` · ${tClean('stats_kpi_daily_avg', {
                avg: formatBudgetDuration(stats.averagePerActiveDay),
              })}`}
          </div>
        </div>

        <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] px-4 py-3.5">
          <div className="text-[12px] font-medium text-[#667085] dark:text-[#94A3B8]">
            {tClean('stats_kpi_top_app')}
          </div>
          <div className="mt-1 text-[22px] font-bold text-[#182230] dark:text-[#F1F5F9] truncate">
            {topApp ? getDisplayAppTitle(topApp.app) : '—'}
          </div>
          <div className="mt-1 text-[12px] text-[#667085] dark:text-[#94A3B8] tabular-nums">
            {topApp
              ? `${formatBudgetDuration(topApp.seconds)} · ${topApp.percentage}%`
              : tClean('stats_kpi_no_data')}
          </div>
        </div>

        <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] px-4 py-3.5">
          <div className="text-[12px] font-medium text-[#667085] dark:text-[#94A3B8]">
            {tClean('stats_kpi_top_site')}
          </div>
          <div className="mt-1 text-[22px] font-bold text-[#182230] dark:text-[#F1F5F9] truncate">
            {topSite ? topSite.site : '—'}
          </div>
          <div className="mt-1 text-[12px] text-[#667085] dark:text-[#94A3B8] tabular-nums truncate">
            {topSite
              ? `${formatBudgetDuration(topSite.seconds)} · ${tClean('stats_via_browser', {
                  browser: getDisplayAppTitle(topSite.browser),
                })}`
              : tClean('stats_kpi_no_data')}
          </div>
        </div>

        <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] px-4 py-3.5">
          <div className="text-[12px] font-medium text-[#667085] dark:text-[#94A3B8]">
            {tClean('stats_kpi_tracked_coverage')}
          </div>
          <div className="mt-1 text-[22px] font-bold text-[#2563EB] dark:text-[#60A5FA] tabular-nums">
            {controlledAppsCount} / {stats.apps.length}
          </div>
          <div className="mt-1 text-[12px] text-[#667085] dark:text-[#94A3B8] tabular-nums">
            {tClean('stats_apps_limited_ratio', {
              limited: controlledAppsCount,
              total: stats.apps.length,
            })}{' '}
            · {tClean('stats_kpi_peak_hour', { hour: peakHourLabel })}
          </div>
        </div>
      </div>

      {/* Charts Row: Timeline (left 8 cols) + Category Donut (right 4 cols) */}
      <div className="grid grid-cols-1 xl:grid-cols-12 gap-4 mb-5 shrink-0">
        {/* Timeline Stacked Bar Chart */}
        <section className="xl:col-span-8 bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-5 flex flex-col">
          <div className="flex flex-wrap items-center justify-between gap-2 mb-4">
            <div>
              <h2 className="text-[16px] font-bold text-[#182230] dark:text-[#F1F5F9]">
                {timelineTitle}
              </h2>
              <p className="text-[12px] text-[#667085] dark:text-[#94A3B8]">
                {range === 'day'
                  ? anchorDateIso
                  : tClean('stats_chart_timeline_hint')}
              </p>
            </div>
            <div className="text-[12px] font-semibold text-[#182230] dark:text-[#E2E8F0] tabular-nums min-h-[18px]">
              {hoveredBucket
                ? `${hoveredBucket.subLabel}: ${formatBudgetDuration(hoveredBucket.totalSeconds)}`
                : periodHeading}
            </div>
          </div>

          {stats.totalSeconds === 0 ? (
            <div className="h-[220px] flex items-center justify-center text-[13px] text-[#667085] dark:text-[#94A3B8]">
              {tClean('stats_empty_day')}
            </div>
          ) : (
            <div className="flex flex-col">
              <div className="h-[200px] flex items-end gap-1.5 border-b border-[#E4E7EC] dark:border-[#334155] pb-2">
                {stats.timeline.map((bucket) => {
                  const pctHeight = Math.max(
                    bucket.totalSeconds > 0 ? 4 : 0,
                    (bucket.totalSeconds / maxBucketSeconds) * 100
                  );
                  const categoriesOrder: AppCategory[] = [
                    'work',
                    'browser',
                    'games',
                    'social',
                    'media',
                    'other',
                  ];
                  const isClickable = range !== 'day' && bucket.totalSeconds > 0;
                  const highlight =
                    bucket.isSelectedDay || hoveredBucketKey === bucket.key;

                  return (
                    <button
                      key={bucket.key}
                      type="button"
                      disabled={!isClickable}
                      onMouseEnter={() => setHoveredBucketKey(bucket.key)}
                      onMouseLeave={() => setHoveredBucketKey(null)}
                      onClick={() => {
                        if (isClickable) handleInspectBucket(bucket.dateIso);
                      }}
                      title={`${bucket.subLabel}: ${formatBudgetDuration(bucket.totalSeconds)}`}
                      className={`flex-1 h-full flex flex-col justify-end items-center group ${
                        isClickable ? 'cursor-pointer' : 'cursor-default'
                      }`}
                    >
                      <div
                        style={{ height: `${pctHeight}%` }}
                        className={`w-full max-w-[36px] rounded-t-[5px] overflow-hidden flex flex-col-reverse transition-all ${
                          highlight
                            ? 'ring-2 ring-[#2563EB] dark:ring-[#60A5FA]'
                            : ''
                        }`}
                      >
                        {categoriesOrder.map((cat) => {
                          const catSec = bucket.byCategory[cat] || 0;
                          if (catSec <= 0 || bucket.totalSeconds <= 0) return null;
                          const segPct = (catSec / bucket.totalSeconds) * 100;
                          return (
                            <div
                              key={cat}
                              style={{
                                height: `${segPct}%`,
                                backgroundColor: CATEGORY_COLORS[cat],
                              }}
                            />
                          );
                        })}
                      </div>
                    </button>
                  );
                })}
              </div>

              {/* X-axis Labels */}
              <div className="flex items-center gap-1.5 pt-2">
                {stats.timeline.map((bucket, idx) => {
                  const showLabel =
                    range === 'week' ||
                    (range === 'day' && idx % 3 === 0) ||
                    (range === 'month' && (idx % 5 === 0 || idx === stats.timeline.length - 1));
                  return (
                    <div
                      key={bucket.key}
                      className={`flex-1 text-center text-[10px] tabular-nums truncate ${
                        bucket.isSelectedDay
                          ? 'font-bold text-[#2563EB] dark:text-[#60A5FA]'
                          : 'font-medium text-[#667085] dark:text-[#94A3B8]'
                      }`}
                    >
                      {showLabel ? bucket.label : ''}
                    </div>
                  );
                })}
              </div>
            </div>
          )}
        </section>

        {/* Category Share Donut Chart */}
        <section className="xl:col-span-4 bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-5 flex flex-col justify-between">
          <h2 className="text-[16px] font-bold text-[#182230] dark:text-[#F1F5F9] mb-3">
            {tClean('stats_chart_categories')}
          </h2>

          <div className="flex items-center justify-center my-2">
            <div className="relative w-[144px] h-[144px]">
              <svg viewBox="0 0 140 140" className="w-full h-full -rotate-90">
                <circle
                  cx="70"
                  cy="70"
                  r="56"
                  fill="none"
                  stroke="currentColor"
                  className="text-[#EAECF0] dark:text-[#334155]"
                  strokeWidth="16"
                />
                {donutSegments.map((seg) => (
                  <circle
                    key={seg.category}
                    cx="70"
                    cy="70"
                    r="56"
                    fill="none"
                    stroke={seg.color}
                    strokeWidth="16"
                    strokeDasharray={seg.strokeDasharray}
                    strokeDashoffset={seg.strokeDashoffset}
                  />
                ))}
              </svg>
              <div className="absolute inset-0 flex flex-col items-center justify-center text-center px-2">
                <span className="text-[15px] font-bold text-[#182230] dark:text-[#F1F5F9] tabular-nums">
                  {formatBudgetDuration(stats.totalSeconds)}
                </span>
                <span className="text-[10px] text-[#667085] dark:text-[#94A3B8]">
                  {stats.activeDaysCount}d
                </span>
              </div>
            </div>
          </div>

          <div className="space-y-2 mt-2">
            {stats.categories.map((cat) => (
              <div
                key={cat.category}
                className="flex items-center justify-between text-[12px]"
              >
                <div className="flex items-center gap-2 min-w-0">
                  <span
                    className="w-2.5 h-2.5 rounded-[3px] shrink-0"
                    style={{ backgroundColor: CATEGORY_COLORS[cat.category] }}
                  />
                  <span className="font-medium text-[#344054] dark:text-[#E2E8F0] truncate">
                    {tClean(CATEGORY_KEYS[cat.category])}
                  </span>
                </div>
                <div className="font-semibold text-[#182230] dark:text-[#F1F5F9] tabular-nums shrink-0 ml-2">
                  {formatBudgetDuration(cat.seconds)}{' '}
                  <span className="text-[#667085] dark:text-[#94A3B8] font-normal">
                    ({cat.percentage}%)
                  </span>
                </div>
              </div>
            ))}
          </div>
        </section>
      </div>

      {/* Category Filter Toolbar for Decision Tables */}
      <div className="flex flex-wrap items-center justify-between gap-3 mb-3 shrink-0">
        <div className="inline-flex rounded-[8px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] p-1">
          {(
            [
              ['all', 'stats_filter_all'],
              ['programs', 'stats_filter_programs'],
              ['browsers', 'stats_filter_browsers'],
              ['websites', 'stats_filter_websites'],
            ] as const
          ).map(([mode, labelKey]) => (
            <button
              key={mode}
              type="button"
              onClick={() => setFilterMode(mode)}
              className={`px-3 h-7 rounded-[6px] text-[12px] font-semibold transition-colors cursor-pointer ${
                filterMode === mode
                  ? 'bg-[#2563EB] text-white'
                  : 'text-[#667085] dark:text-[#94A3B8] hover:text-[#182230] dark:hover:text-[#F1F5F9]'
              }`}
            >
              {tClean(labelKey)}
            </button>
          ))}
        </div>
      </div>

      {/* Detailed Applications & Websites Decision Workbench */}
      <div
        className={`grid grid-cols-1 ${
          showAppsPanel && showWebsitesPanel ? 'xl:grid-cols-2' : ''
        } gap-4 pb-4`}
      >
        {/* Applications & Browsers Breakdown */}
        {showAppsPanel && (
          <section className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-5">
            <div className="mb-3.5">
              <h2 className="text-[16px] font-bold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('stats_apps_heading')}
              </h2>
              <p className="text-[12px] text-[#667085] dark:text-[#94A3B8]">
                {tClean('stats_apps_subtitle')}
              </p>
            </div>

            {filteredApps.length === 0 ? (
              <div className="py-8 text-center text-[13px] text-[#667085] dark:text-[#94A3B8]">
                {tClean('stats_empty_day')}
              </div>
            ) : (
              <div className="divide-y divide-[#EEF1F5] dark:divide-[#334155]">
                {filteredApps.map((item) => {
                  const hasLimit = limitedAppsSet.has(item.app.toLowerCase());
                  const hasSched = scheduledAppsSet.has(item.app.toLowerCase());
                  const statusText = hasLimit
                    ? tClean('stats_status_limited')
                    : hasSched
                    ? tClean('stats_status_scheduled')
                    : tClean('stats_status_unlimited');

                  return (
                    <div
                      key={item.app}
                      className="py-3 flex flex-wrap items-center justify-between gap-3"
                    >
                      <div className="flex items-center gap-3 min-w-0 flex-1">
                        <div className="w-9 h-9 rounded-[8px] bg-[#EDF2F7] dark:bg-[#334155] text-[#182230] dark:text-[#F1F5F9] text-[14px] font-bold flex items-center justify-center shrink-0">
                          {getAppAvatarLetter(item.app)}
                        </div>
                        <div className="min-w-0 flex-1">
                          <div className="flex items-center gap-2 text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9] truncate">
                            <span className="truncate">{getDisplayAppTitle(item.app)}</span>
                            <span className="text-[12px] font-normal text-[#667085] dark:text-[#94A3B8] truncate">
                              {tClean(CATEGORY_KEYS[item.category])} · {statusText}
                            </span>
                          </div>
                          <div className="mt-1.5 h-1.5 w-full rounded-full bg-[#EAECF0] dark:bg-[#0F172A] overflow-hidden">
                            <div
                              className="h-full rounded-full"
                              style={{
                                width: `${Math.min(100, Math.max(2, item.percentage))}%`,
                                backgroundColor: CATEGORY_COLORS[item.category],
                              }}
                            />
                          </div>
                        </div>
                      </div>

                      <div className="flex items-center gap-3 shrink-0">
                        <div className="text-right tabular-nums">
                          <div className="text-[13px] font-bold text-[#182230] dark:text-[#F1F5F9]">
                            {formatBudgetDuration(item.seconds)}
                          </div>
                          <div className="text-[11px] text-[#667085] dark:text-[#94A3B8]">
                            {item.percentage}%
                          </div>
                        </div>

                        {hasLimit ? (
                          <span className="px-3 h-8 inline-flex items-center text-[12px] font-semibold text-[#16865C] dark:text-[#34D399]">
                            {tClean('stats_action_kw_configured')}
                          </span>
                        ) : (
                          <button
                            type="button"
                            onClick={() => onQuickLimitApp(item.app)}
                            className="px-3 h-8 rounded-[8px] bg-white dark:bg-[#0F172A] border border-[#BFD3FF] dark:border-[#3B82F6]/50 hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 text-[#2563EB] dark:text-[#60A5FA] text-[12px] font-semibold transition-colors cursor-pointer"
                          >
                            {tClean('stats_action_set_limit')}
                          </button>
                        )}
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </section>
        )}

        {/* Websites & Domains Breakdown */}
        {showWebsitesPanel && (
          <section className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-5">
            <div className="mb-3.5">
              <h2 className="text-[16px] font-bold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('stats_sites_heading')}
              </h2>
              <p className="text-[12px] text-[#667085] dark:text-[#94A3B8]">
                {tClean('stats_sites_subtitle')}
              </p>
            </div>

            {stats.websites.length === 0 ? (
              <div className="py-8 text-center text-[13px] text-[#667085] dark:text-[#94A3B8]">
                {tClean('stats_empty_sites')}
              </div>
            ) : (
              <div className="divide-y divide-[#EEF1F5] dark:divide-[#334155]">
                {stats.websites.map((site) => {
                  const keywordMatch = site.site.replace(/\.[a-z.]+$/i, '').toLowerCase();
                  const isRuleActive =
                    limitedSiteSet.has(site.site.toLowerCase()) ||
                    limitedSiteSet.has(keywordMatch);

                  return (
                    <div
                      key={site.site}
                      className="py-3 flex flex-wrap items-center justify-between gap-3"
                    >
                      <div className="min-w-0 flex-1">
                        <div className="flex items-center gap-2 text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9] truncate">
                          <span className="truncate">{site.site}</span>
                          <span className="text-[12px] font-normal text-[#667085] dark:text-[#94A3B8] truncate">
                            {tClean('stats_via_browser', {
                              browser: getDisplayAppTitle(site.browser),
                            })}
                          </span>
                        </div>
                        <div className="mt-1.5 h-1.5 w-full rounded-full bg-[#EAECF0] dark:bg-[#0F172A] overflow-hidden">
                          <div
                            className="h-full rounded-full bg-[#0EA5E9]"
                            style={{
                              width: `${Math.min(100, Math.max(2, site.percentage))}%`,
                            }}
                          />
                        </div>
                      </div>

                      <div className="flex items-center gap-3 shrink-0">
                        <div className="text-right tabular-nums">
                          <div className="text-[13px] font-bold text-[#182230] dark:text-[#F1F5F9]">
                            {formatBudgetDuration(site.seconds)}
                          </div>
                          <div className="text-[11px] text-[#667085] dark:text-[#94A3B8]">
                            {site.percentage}%
                          </div>
                        </div>

                        {isRuleActive ? (
                          <span className="px-3 h-8 inline-flex items-center text-[12px] font-semibold text-[#16865C] dark:text-[#34D399]">
                            {tClean('stats_action_kw_configured')}
                          </span>
                        ) : (
                          <button
                            type="button"
                            onClick={() => onQuickLimitSite(site.browser, site.site)}
                            className="px-3 h-8 rounded-[8px] bg-white dark:bg-[#0F172A] border border-[#BFD3FF] dark:border-[#3B82F6]/50 hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 text-[#2563EB] dark:text-[#60A5FA] text-[12px] font-semibold transition-colors cursor-pointer"
                          >
                            {tClean('stats_action_limit_site')}
                          </button>
                        )}
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </section>
        )}
      </div>
    </div>
  );
};
