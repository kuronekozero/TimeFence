import React from 'react';
import type { AppView } from '../types';

interface SidebarProps {
  currentView: AppView;
  onNavigate: (view: AppView) => void;
  isAfk: boolean;
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

const NAV_ITEMS: { view: AppView; badge: string; label: string; key: string }[] = [
  { view: 'dashboard', badge: 'D', label: 'Dashboard', key: 'nav_dashboard' },
  { view: 'statistics', badge: 'stats', label: 'Statistics', key: 'nav_statistics' },
  { view: 'scheduler', badge: 'S', label: 'Scheduler', key: 'nav_scheduler' },
  { view: 'activities', badge: 'A', label: 'Activities', key: 'nav_activities' },
  { view: 'settings', badge: '⚙', label: 'Settings', key: 'nav_settings' },
  { view: 'faq', badge: '?', label: 'FAQ', key: 'nav_faq' },
  { view: 'about', badge: 'i', label: 'About', key: 'nav_about' },
];

export const Sidebar: React.FC<SidebarProps> = ({
  currentView,
  onNavigate,
  isAfk,
  tClean,
}) => {
  return (
    <aside className="w-[248px] shrink-0 bg-[#F8FAFC] dark:bg-[#111827] border-r border-[#E4E7EC] dark:border-[#1E293B] flex flex-col justify-between select-none transition-colors">
      <div>
        {/* App Lockup */}
        <div className="px-5 pt-5 pb-4">
          <div className="flex items-center gap-3">
            <img
              src="/logo/timefence_logo.png"
              alt="TimeFence"
              className="w-[38px] h-[38px] rounded-[9px] shrink-0 object-contain"
            />
            <div className="min-w-0 leading-tight">
              <div className="text-[19px] font-bold text-[#182230] dark:text-[#F1F5F9] tracking-tight truncate">
                TimeFence
              </div>
              <div className="text-[9px] font-bold uppercase tracking-[0.75px] leading-[1.25] text-[#2563EB] dark:text-[#60A5FA] mt-0.5">
                APP &amp; WEBSITE CONTROL
              </div>
            </div>
          </div>
        </div>

        {/* Workspace Header */}
        <div className="px-6 pt-2 pb-2.5 text-[11px] font-bold uppercase tracking-[1.4px] text-[#98A2B3] dark:text-[#64748B]">
          {tClean('shell_workspace') || 'WORKSPACE'}
        </div>

        {/* Nav Links */}
        <nav className="px-3 space-y-1">
          {NAV_ITEMS.map((item) => {
            const active = currentView === item.view;
            const resolvedLabel = tClean(item.key) || item.label;
            return (
              <button
                key={item.view}
                type="button"
                onClick={() => onNavigate(item.view)}
                className={`relative w-full h-10 px-3 rounded-[8px] flex items-center gap-3 text-[15px] transition-colors cursor-pointer ${
                  active
                    ? 'bg-[#EFF6FF] dark:bg-[#1E3A8A]/45 text-[#2563EB] dark:text-[#93C5FD] font-semibold'
                    : 'bg-transparent text-[#344054] dark:text-[#CBD5E1] font-medium hover:bg-[#EEF2F6] dark:hover:bg-[#1E293B]'
                }`}
              >
                {active && (
                  <span className="absolute left-0 top-[7px] bottom-[7px] w-[3px] rounded-full bg-[#2563EB] dark:bg-[#60A5FA]" />
                )}
                <span
                  aria-hidden="true"
                  className={`w-5 h-5 rounded-full flex items-center justify-center text-[11px] font-bold shrink-0 ${
                    active
                      ? 'bg-[#2563EB] text-white'
                      : 'bg-[#E9EEF5] dark:bg-[#1E293B] text-[#667085] dark:text-[#94A3B8]'
                  }`}
                >
                  {item.badge === 'stats' ? (
                    <svg viewBox="0 0 12 12" className="w-3 h-3 fill-current">
                      <rect x="1.5" y="6" width="2" height="4.5" rx="0.6" />
                      <rect x="5" y="2.5" width="2" height="8" rx="0.6" />
                      <rect x="8.5" y="4.5" width="2" height="6" rx="0.6" />
                    </svg>
                  ) : (
                    item.badge
                  )}
                </span>
                <span className="truncate">{resolvedLabel}</span>
              </button>
            );
          })}
        </nav>
      </div>

      {/* Bottom Protection Card */}
      <div className="px-4 pb-4 pt-6">
        <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] px-3.5 py-3 mb-2.5">
          <div className="flex items-center gap-2 mb-1">
            <span
              className={`w-2.5 h-2.5 rounded-full shrink-0 ${
                isAfk ? 'bg-[#B7791F]' : 'bg-[#16865C]'
              }`}
            />
            <span className="text-[11px] font-bold uppercase tracking-[0.8px] text-[#667085] dark:text-[#94A3B8]">
              {tClean('status_header') || 'PROTECTION'}
            </span>
          </div>
          <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
            {isAfk
              ? tClean('status_afk_paused') || 'AFK paused'
              : tClean('status_monitoring') || 'Monitoring active'}
          </div>
        </div>
        <div className="px-1 text-[11px] text-[#98A2B3] dark:text-[#64748B]">
          {tClean('shell_desktop_label') || 'Windows desktop'}
        </div>
      </div>
    </aside>
  );
};
