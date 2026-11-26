import React from 'react';
import type { AppView } from '../types';

type TranslateFn = (
  key: string,
  fallback?: string,
  params?: Record<string, string | number>
) => string;

interface SidebarProps {
  currentView: AppView;
  onNavigate: (view: AppView) => void;
  isAfk: boolean;
  tc: TranslateFn;
}

const NAV_ITEMS: { view: AppView; badge: string; fallback: string; key: string }[] = [
  { view: 'dashboard', badge: 'D', fallback: 'Dashboard', key: 'nav_dashboard' },
  { view: 'scheduler', badge: 'S', fallback: 'Scheduler', key: 'nav_scheduler' },
  { view: 'activities', badge: 'A', fallback: 'Activities', key: 'nav_activities' },
  { view: 'settings', badge: '⚙', fallback: 'Settings', key: 'nav_settings' },
  { view: 'about', badge: 'i', fallback: 'About', key: 'nav_about' },
];

export const Sidebar: React.FC<SidebarProps> = ({
  currentView,
  onNavigate,
  isAfk,
  tc,
}) => {
  return (
    <aside className="w-[248px] shrink-0 bg-[#F8FAFC] border-r border-[#E4E7EC] flex flex-col justify-between select-none">
      <div>
        {/* App Lockup */}
        <div className="flex items-center gap-3 px-5 pt-6 pb-5">
          <div className="w-[34px] h-[34px] rounded-[9px] bg-[#2563EB] flex items-center justify-center text-white text-[19px] font-bold shrink-0 shadow-xs">
            A
          </div>
          <div className="leading-tight">
            <div className="text-[18px] font-bold text-[#182230] tracking-tight">
              Activity
            </div>
            <div className="text-[18px] font-bold text-[#182230] tracking-tight -mt-1">
              Blocker
            </div>
          </div>
        </div>

        {/* Workspace Header */}
        <div className="px-6 pt-2 pb-2.5 text-[11px] font-bold uppercase tracking-[1.4px] text-[#98A2B3]">
          {tc('nav_workspace_header', 'WORKSPACE')}
        </div>

        {/* Nav Links */}
        <nav className="px-3 space-y-1">
          {NAV_ITEMS.map((item) => {
            const active = currentView === item.view;
            return (
              <button
                key={item.view}
                type="button"
                onClick={() => onNavigate(item.view)}
                className={`relative w-full h-10 px-3 rounded-[8px] flex items-center gap-3 text-[15px] transition-colors cursor-pointer ${
                  active
                    ? 'bg-[#EFF6FF] text-[#2563EB] font-semibold'
                    : 'bg-transparent text-[#344054] font-medium hover:bg-[#EEF2F6]'
                }`}
              >
                {active && (
                  <span className="absolute left-0 top-[7px] bottom-[7px] w-[3px] rounded-full bg-[#2563EB]" />
                )}
                <span
                  aria-hidden="true"
                  className={`w-5 h-5 rounded-full flex items-center justify-center text-[11px] font-bold shrink-0 ${
                    active
                      ? 'bg-[#2563EB] text-white'
                      : 'bg-[#E9EEF5] text-[#667085]'
                  }`}
                >
                  {item.badge}
                </span>
                <span className="truncate">{tc(item.key, item.fallback)}</span>
              </button>
            );
          })}
        </nav>
      </div>

      {/* Bottom Protection Card */}
      <div className="px-4 pb-4 pt-6">
        <div className="bg-white border border-[#E4E7EC] rounded-[10px] px-3.5 py-3 mb-2.5">
          <div className="flex items-center gap-2 mb-1">
            <span
              className={`w-2.5 h-2.5 rounded-full shrink-0 ${
                isAfk ? 'bg-[#B7791F]' : 'bg-[#16865C]'
              }`}
            />
            <span className="text-[11px] font-bold uppercase tracking-[0.8px] text-[#667085]">
              {tc('status_header', 'PROTECTION')}
            </span>
          </div>
          <div className="text-[14px] font-semibold text-[#182230]">
            {isAfk
              ? tc('status_afk_paused', 'AFK paused')
              : tc('status_monitoring', 'Monitoring active')}
          </div>
        </div>
        <div className="px-1 text-[11px] text-[#98A2B3]">
          {tc('footer_platform_label', 'Windows desktop')}
        </div>
      </div>
    </aside>
  );
};
