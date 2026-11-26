import React from 'react';

interface AboutViewProps {
  t: (key: string, params?: Record<string, string | number>) => string;
}

const FEATURE_ITEMS = [
  'Per-application daily time limits',
  'Weekly schedules with recurring days',
  'Keyword-aware blocking rules',
  'Background activity monitoring',
  'Time-limit warning notifications',
  'Idle-time detection and daily reset',
  'Optional password and watchdog protection',
];

export const AboutView: React.FC<AboutViewProps> = () => {
  return (
    <div className="flex flex-col h-full min-h-0 overflow-y-auto pr-1">
      {/* Page Header */}
      <div className="mb-5 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] leading-tight">
          About ActivityBlocker
        </h1>
        <p className="text-[14px] text-[#667085] mt-1">
          Application information, capabilities and technical details.
        </p>
      </div>

      {/* 2x2 Card Grid */}
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-5 mb-4">
        {/* Card 1: ABOUT THE APP */}
        <section className="bg-white border border-[#E4E7EC] rounded-[10px] p-5">
          <div className="text-[11px] font-bold uppercase tracking-[0.9px] text-[#667085] mb-3">
            ABOUT THE APP
          </div>
          <h2 className="text-[21px] font-bold text-[#182230] mb-3">
            Stay in control of your screen time.
          </h2>
          <p className="text-[13px] text-[#344054] leading-relaxed">
            ActivityBlocker helps you set limits for selected Windows applications,
            plan blocking schedules and reduce distractions with transparent monitoring
            and configurable protection.
          </p>
        </section>

        {/* Card 2: TECHNICAL INFORMATION */}
        <section className="bg-white border border-[#E4E7EC] rounded-[10px] p-5">
          <div className="text-[11px] font-bold uppercase tracking-[0.9px] text-[#667085] mb-4">
            TECHNICAL INFORMATION
          </div>
          <div className="space-y-3.5 text-[14px]">
            <div className="grid grid-cols-[130px_1fr] items-center">
              <span className="text-[13px] font-medium text-[#667085]">
                Version
              </span>
              <span className="font-semibold text-[#182230]">v1.0.0</span>
            </div>
            <div className="grid grid-cols-[130px_1fr] items-center">
              <span className="text-[13px] font-medium text-[#667085]">
                Platform
              </span>
              <span className="font-semibold text-[#182230]">
                Windows desktop & live web preview
              </span>
            </div>
            <div className="grid grid-cols-[130px_1fr] items-center">
              <span className="text-[13px] font-medium text-[#667085]">
                UI architecture
              </span>
              <span className="font-semibold text-[#182230]">
                Fluent UI Design System
              </span>
            </div>
          </div>
        </section>

        {/* Card 3: FEATURES */}
        <section className="bg-white border border-[#E4E7EC] rounded-[10px] p-5">
          <h2 className="text-[17px] font-bold text-[#182230] mb-4">
            FEATURES
          </h2>
          <div className="space-y-2.5">
            {FEATURE_ITEMS.map((item) => (
              <div key={item} className="flex items-center gap-3">
                <span className="w-4 h-4 rounded-full bg-[#ECFDF3] text-[#16865C] flex items-center justify-center text-[10px] font-bold shrink-0">
                  ✓
                </span>
                <span className="text-[13px] font-medium text-[#344054]">
                  {item}
                </span>
              </div>
            ))}
          </div>
        </section>

        {/* Card 4: DEVELOPER & SUPPORT */}
        <section className="bg-white border border-[#E4E7EC] rounded-[10px] p-5 flex flex-col justify-between">
          <div>
            <h2 className="text-[17px] font-bold text-[#182230] mb-4">
              DEVELOPER & SUPPORT
            </h2>
            <div className="text-[13px] font-medium text-[#667085] mb-1">
              Project information
            </div>
            <p className="text-[13px] font-medium text-[#344054] mb-4">
              ActivityBlocker is maintained as an independent Windows utility.
            </p>
            <div className="text-[12px] font-semibold text-[#667085] mb-1">
              Repository
            </div>
            <div className="text-[13px] font-semibold text-[#2563EB] break-all">
              github.com/kuronekozero/ActivityBlocker
            </div>
          </div>

          <div className="pt-4 mt-4 border-t border-[#E4E7EC]">
            <div className="text-[12px] font-medium text-[#667085] mb-1">
              Support and release details
            </div>
            <div className="text-[12px] text-[#344054]">
              Contact: prometheus.tim123@gmail.com · Keep version and licence information in one place.
            </div>
          </div>
        </section>
      </div>

      <div className="text-[11px] text-[#98A2B3] pb-2">
        About remains a page inside the main ActivityBlocker window.
      </div>
    </div>
  );
};
