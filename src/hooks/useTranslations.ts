import { useState, useEffect, useCallback } from 'react';
import type { LanguageCode } from '../types';

const DEFAULT_EN_FALLBACK: Record<string, string> = {
  window_title: 'Activity Blocker',
  logo_title: 'Activity Blocker',
  logo_subtitle: 'Productivity Manager',
  nav_header: 'NAVIGATION',
  nav_dashboard: '🏠 Dashboard',
  nav_settings: '⚙️ Settings',
  nav_activities: '📋 Activities',
  nav_scheduler: '📅 Scheduler',
  nav_about: 'ℹ️ About',
  status_header: 'STATUS',
  status_monitoring: '🟢 Monitoring Active',
  dashboard_title: 'Application Monitoring',
  app_section_label: '📱 APPLICATION',
  dropdown_placeholder: 'Select an application...',
  dropdown_empty: 'No tracked apps yet',
  browse_button: '🔍 Browse for .exe',
  time_limit_label: '⏱️ TIME LIMIT',
  time_hours_label: 'Hours',
  time_minutes_label: 'Minutes',
  time_seconds_label: 'Seconds',
  time_hours_placeholder: '0',
  time_minutes_placeholder: '30',
  time_seconds_placeholder: '0',
  set_limit_button: '✅ Set Limit',
  selected_app_label: '💡 Selected: {app_name}',
  selected_app_none: '💡 Selected: None',
  keep_usage_checkbox: '🔄 Include previous usage time in new timer',
  active_limits_title: '📊 Active Limits',
  empty_state_text: "🎯 No application limits set yet.\nClick 'Set Limit' above to get started!",
  usage_label: '📊 {usage} / {limit}',
  remaining_label: '⏱️ {remaining} remaining',
  status_blocked: '🔒 BLOCKED',
  status_active: '✅ ACTIVE',
  remove_button: '🗑️ Remove',
  configure_button: '⚙️ Configure',
  configure_button_active: '🎯 Configured',
};

const translationCache: Partial<Record<LanguageCode, Record<string, string>>> = {};

export function useTranslations(language: LanguageCode) {
  const [dict, setDict] = useState<Record<string, string>>(
    translationCache[language] || translationCache['en'] || DEFAULT_EN_FALLBACK
  );

  useEffect(() => {
    let cancelled = false;

    async function load() {
      // Ensure English fallback is loaded first
      if (!translationCache['en']) {
        try {
          const enRes = await fetch('/languages/en.json');
          if (enRes.ok) {
            translationCache['en'] = await enRes.json();
          }
        } catch {
          // ignore
        }
      }

      if (translationCache[language]) {
        if (!cancelled) {
          setDict({
            ...(translationCache['en'] || DEFAULT_EN_FALLBACK),
            ...translationCache[language],
          });
        }
        return;
      }

      try {
        const res = await fetch(`/languages/${language}.json`);
        if (res.ok) {
          const data = await res.json();
          translationCache[language] = data;
          if (!cancelled) {
            setDict({
              ...(translationCache['en'] || DEFAULT_EN_FALLBACK),
              ...data,
            });
          }
        } else if (!cancelled && translationCache['en']) {
          setDict(translationCache['en']);
        }
      } catch {
        if (!cancelled && translationCache['en']) {
          setDict(translationCache['en']);
        }
      }
    }

    load();
    return () => {
      cancelled = true;
    };
  }, [language]);

  const t = useCallback(
    (key: string, params?: Record<string, string | number>): string => {
      let text = dict[key] ?? translationCache['en']?.[key] ?? DEFAULT_EN_FALLBACK[key] ?? key;
      if (params) {
        for (const [k, v] of Object.entries(params)) {
          text = text.replace(new RegExp(`\\{${k}\\}`, 'g'), String(v));
        }
      }
      return text;
    },
    [dict]
  );

  return { t };
}
