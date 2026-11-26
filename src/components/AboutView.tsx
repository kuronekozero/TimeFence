import React from 'react';

type TranslateFn = (
  key: string,
  fallback?: string,
  params?: Record<string, string | number>
) => string;

interface AboutViewProps {
  tc: TranslateFn;
}

const FEATURE_KEYS = [
  'about_feature_1',
  'about_feature_2',
  'about_feature_3',
  'about_feature_4',
  'about_feature_5',
  'about_feature_6',
  'about_feature_7',
];

export const AboutView: React.FC<AboutViewProps> = ({ tc }) => {
  return (
    <div className="flex flex-col h-full min-h-0 overflow-y-auto pr-1">
      {/* Page Header */}
      <div className="mb-5 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] leading-tight">
          {tc('about_title', 'About ActivityBlocker')}
        </h1>
        <p className="text-[14px] text-[#667085] mt-1">
          {tc(
            'about_subtitle_short',
            'Application information, capabilities and technical details.'
          )}
        </p>
      </div>

      {/* 2x2 Card Grid */}
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-5 mb-4">
        {/* Card 1: ABOUT THE APP */}
        <section className="bg-white border border-[#E4E7EC] rounded-[10px] p-5">
          <div className="text-[11px] font-bold uppercase tracking-[0.9px] text-[#667085] mb-3">
            {tc('about_app_eyebrow', 'ABOUT THE APP')}
          </div>
          <h2 className="text-[21px] font-bold text-[#182230] mb-3">
            {tc('about_headline', 'Stay in control of your screen time.')}
          </h2>
          <p className="text-[13px] text-[#344054] leading-relaxed">
            {tc(
              'about_app_description',
              'ActivityBlocker helps you set limits for selected Windows applications, plan blocking schedules and reduce distractions with transparent monitoring and configurable protection.'
            )}
          </p>
        </section>

        {/* Card 2: TECHNICAL INFORMATION */}
        <section className="bg-white border border-[#E4E7EC] rounded-[10px] p-5">
          <div className="text-[11px] font-bold uppercase tracking-[0.9px] text-[#667085] mb-4">
            {tc('about_technical_eyebrow', 'TECHNICAL INFORMATION')}
          </div>
          <div className="space-y-3.5 text-[14px]">
            <div className="grid grid-cols-[130px_1fr] items-center">
              <span className="text-[13px] font-medium text-[#667085]">
                {tc('about_version_label', 'Version')}
              </span>
              <span className="font-semibold text-[#182230]">1.0.0</span>
            </div>
            <div className="grid grid-cols-[130px_1fr] items-center">
              <span className="text-[13px] font-medium text-[#667085]">
                {tc('about_platform_label', 'Platform')}
              </span>
              <span className="font-semibold text-[#182230]">
                {tc('about_platform_value', 'Windows desktop (.NET 8)')}
              </span>
            </div>
            <div className="grid grid-cols-[130px_1fr] items-center">
              <span className="text-[13px] font-medium text-[#667085]">
                {tc('about_framework_label', 'UI framework')}
              </span>
              <span className="font-semibold text-[#182230]">
                {tc('about_framework_value', 'WinUI 3 (Windows App SDK)')}
              </span>
            </div>
          </div>
        </section>

        {/* Card 3: FEATURES */}
        <section className="bg-white border border-[#E4E7EC] rounded-[10px] p-5">
          <h2 className="text-[17px] font-bold text-[#182230] mb-4">
            {tc('about_features_eyebrow', 'FEATURES')}
          </h2>
          <div className="space-y-2.5">
            {FEATURE_KEYS.map((key) => (
              <div key={key} className="flex items-center gap-3">
                <span className="w-4 h-4 rounded-full bg-[#ECFDF3] text-[#16865C] flex items-center justify-center text-[10px] font-bold shrink-0">
                  ✓
                </span>
                <span className="text-[13px] font-medium text-[#344054]">
                  {tc(key)}
                </span>
              </div>
            ))}
          </div>
        </section>

        {/* Card 4: DEVELOPER & SUPPORT */}
        <section className="bg-white border border-[#E4E7EC] rounded-[10px] p-5 flex flex-col justify-between">
          <div>
            <h2 className="text-[17px] font-bold text-[#182230] mb-4">
              {tc('about_developer_header', 'DEVELOPER & SUPPORT')}
            </h2>
            <div className="text-[13px] font-medium text-[#667085] mb-1">
              {tc('about_project_info_label', 'Project information')}
            </div>
            <p className="text-[13px] font-medium text-[#344054] mb-4">
              {tc(
                'about_developer_description',
                'ActivityBlocker is a private Windows desktop utility designed to help you manage digital habits and stay productive.'
              )}
            </p>
            <div className="text-[12px] font-semibold text-[#667085] mb-1">
              {tc('about_license_label', 'Release')}
            </div>
            <div className="text-[13px] font-semibold text-[#182230]">
              {tc('about_license_value', 'Standard Windows desktop edition')}
            </div>
          </div>

          <div className="pt-4 mt-4 border-t border-[#E4E7EC]">
            <div className="text-[12px] font-medium text-[#667085] mb-1">
              {tc('about_support_label', 'Contact & feedback')}
            </div>
            <div className="text-[13px] font-semibold text-[#2563EB] break-all">
              {tc('about_contact_info', 'prometheus.tim123@gmail.com')}
            </div>
          </div>
        </section>
      </div>
    </div>
  );
};
