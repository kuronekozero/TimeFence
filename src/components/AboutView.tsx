import React from 'react';

interface AboutViewProps {
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

const FEATURE_KEYS = [
  'about_feature_item_1',
  'about_feature_item_2',
  'about_feature_item_3',
  'about_feature_item_4',
  'about_feature_item_5',
  'about_feature_item_6',
  'about_feature_item_7',
];

export const AboutView: React.FC<AboutViewProps> = ({ tClean }) => {
  return (
    <div className="flex flex-col h-full min-h-0 overflow-y-auto pr-1">
      {/* Page Header */}
      <div className="mb-5 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] dark:text-[#F1F5F9] leading-tight">
          {tClean('about_page_title')}
        </h1>
        <p className="text-[14px] text-[#667085] dark:text-[#94A3B8] mt-1">
          {tClean('about_page_subtitle')}
        </p>
      </div>

      {/* Brand Identity Banner */}
      <section className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[12px] p-5 mb-5 flex flex-wrap items-center justify-between gap-4 shrink-0">
        <div className="flex items-center gap-4">
          <img
            src="/logo/timefence_logo.png"
            alt="TimeFence"
            className="w-[56px] h-[56px] rounded-[12px] shrink-0 object-contain"
          />
          <div>
            <div className="text-[22px] font-bold text-[#182230] dark:text-[#F1F5F9] leading-tight">
              TimeFence
            </div>
            <div className="text-[11px] font-bold uppercase tracking-[1.4px] text-[#2563EB] dark:text-[#60A5FA] mt-0.5">
              APP &amp; WEBSITE CONTROL
            </div>
            <div className="text-[13px] font-medium text-[#667085] dark:text-[#94A3B8] mt-1">
              Monitor. Schedule. Control.
            </div>
          </div>
        </div>
        <span className="px-3.5 py-1.5 rounded-[8px] bg-[#EFF6FF] dark:bg-[#1E3A8A]/45 text-[#2563EB] dark:text-[#93C5FD] text-[12px] font-semibold">
          {tClean('about_version_label')}: 1.0.0
        </span>
      </section>

      {/* 2x2 Card Grid */}
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-5 mb-4">
        {/* Card 1: ABOUT THE APP */}
        <section className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-5">
          <div className="text-[11px] font-bold uppercase tracking-[0.9px] text-[#667085] dark:text-[#94A3B8] mb-3">
            {tClean('about_card_eyebrow')}
          </div>
          <h2 className="text-[21px] font-bold text-[#182230] dark:text-[#F1F5F9] mb-3">
            {tClean('about_headline')}
          </h2>
          <p className="text-[13px] text-[#344054] dark:text-[#CBD5E1] leading-relaxed">
            {tClean('about_body')}
          </p>
        </section>

        {/* Card 2: TECHNICAL INFORMATION */}
        <section className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-5">
          <div className="text-[11px] font-bold uppercase tracking-[0.9px] text-[#667085] dark:text-[#94A3B8] mb-4">
            {tClean('about_tech_eyebrow')}
          </div>
          <div className="space-y-3.5 text-[14px]">
            <div className="grid grid-cols-[130px_1fr] items-center">
              <span className="text-[13px] font-medium text-[#667085] dark:text-[#94A3B8]">
                {tClean('about_version_label')}
              </span>
              <span className="font-semibold text-[#182230] dark:text-[#F1F5F9]">
                1.0.0
              </span>
            </div>
            <div className="grid grid-cols-[130px_1fr] items-center">
              <span className="text-[13px] font-medium text-[#667085] dark:text-[#94A3B8]">
                {tClean('about_platform_label')}
              </span>
              <span className="font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('about_platform_value')}
              </span>
            </div>
            <div className="grid grid-cols-[130px_1fr] items-center">
              <span className="text-[13px] font-medium text-[#667085] dark:text-[#94A3B8]">
                {tClean('about_ui_label')}
              </span>
              <span className="font-semibold text-[#182230] dark:text-[#F1F5F9]">
                {tClean('about_ui_value')}
              </span>
            </div>
          </div>
        </section>

        {/* Card 3: FEATURES */}
        <section className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-5">
          <h2 className="text-[17px] font-bold text-[#182230] dark:text-[#F1F5F9] mb-4">
            {tClean('about_features_heading')}
          </h2>
          <div className="space-y-2.5">
            {FEATURE_KEYS.map((key) => (
              <div key={key} className="flex items-center gap-3">
                <span className="w-4 h-4 rounded-full bg-[#ECFDF3] dark:bg-[#064E3B] text-[#16865C] dark:text-[#34D399] flex items-center justify-center text-[10px] font-bold shrink-0">
                  ✓
                </span>
                <span className="text-[13px] font-medium text-[#344054] dark:text-[#CBD5E1]">
                  {tClean(key)}
                </span>
              </div>
            ))}
          </div>
        </section>

        {/* Card 4: DEVELOPER & SUPPORT */}
        <section className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-5 flex flex-col justify-between">
          <div>
            <h2 className="text-[17px] font-bold text-[#182230] dark:text-[#F1F5F9] mb-4">
              {tClean('about_dev_heading')}
            </h2>
            <div className="text-[13px] font-medium text-[#667085] dark:text-[#94A3B8] mb-1">
              {tClean('about_dev_sublabel')}
            </div>
            <p className="text-[13px] font-medium text-[#344054] dark:text-[#CBD5E1] mb-4">
              {tClean('about_dev_body')}
            </p>
            <div className="text-[12px] font-semibold text-[#667085] dark:text-[#94A3B8] mb-1">
              {tClean('about_license_label')}
            </div>
            <div className="text-[13px] font-semibold text-[#182230] dark:text-[#F1F5F9]">
              {tClean('about_license_value')}
            </div>
          </div>

          <div className="pt-4 mt-4 border-t border-[#E4E7EC] dark:border-[#334155]">
            <div className="text-[12px] font-medium text-[#667085] dark:text-[#94A3B8] mb-1">
              {tClean('about_contact_label')}
            </div>
            <div className="text-[13px] font-semibold text-[#2563EB] dark:text-[#60A5FA]">
              prometheus.tim123@gmail.com
            </div>
          </div>
        </section>
      </div>

      <div className="text-[11px] text-[#98A2B3] dark:text-[#64748B] pb-2">
        {tClean('about_footer_note')}
      </div>
    </div>
  );
};
