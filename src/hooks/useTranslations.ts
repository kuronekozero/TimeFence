import { useState, useEffect, useCallback } from 'react';
import type { LanguageCode } from '../types';
import { cleanUiText } from '../utils/formatters';

const DEFAULT_EN_FALLBACK: Record<string, string> = {
  window_title: 'Activity Blocker',
  logo_title: 'Activity Blocker',
  logo_subtitle: 'Productivity Manager',
  nav_header: 'NAVIGATION',
  nav_workspace_header: 'WORKSPACE',
  nav_dashboard: 'Dashboard',
  nav_settings: 'Settings',
  nav_activities: 'Activities',
  nav_scheduler: 'Scheduler',
  nav_about: 'About',
  status_header: 'PROTECTION',
  status_monitoring: 'Monitoring active',
  status_afk_paused: 'AFK paused',
  footer_platform_label: 'Windows desktop',
  dashboard_title: 'Dashboard',
  dashboard_subtitle: 'Set a daily time budget for each application.',
  control_panel_title: 'ADD AN APPLICATION LIMIT',
  app_section_label: 'Application',
  dropdown_placeholder: 'Select an application...',
  dropdown_empty: 'No tracked apps yet',
  browse_button: 'Browse for .exe',
  time_limit_label: 'Daily limit',
  time_hours_upper: 'HOURS',
  time_minutes_upper: 'MINUTES',
  time_seconds_upper: 'SECONDS',
  set_limit_button: 'Set limit',
  keep_usage_checkbox: 'Include previous usage',
  active_limits_title: 'Active limits',
  empty_state_text: 'No application limits set yet. Choose an application and click Set limit above.',
  remove_button: 'Remove',
};

const translationCache: Partial<Record<LanguageCode, Record<string, string>>> = {};

export function useTranslations(language: LanguageCode) {
  const [dict, setDict] = useState<Record<string, string>>(
    () =>
      translationCache[language]
        ? { ...(translationCache['en'] || DEFAULT_EN_FALLBACK), ...translationCache[language] }
        : translationCache['en'] || DEFAULT_EN_FALLBACK
  );

  useEffect(() => {
    let cancelled = false;

    async function load() {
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

    void load();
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

  const tc = useCallback(
    (
      key: string,
      fallback?: string,
      params?: Record<string, string | number>
    ): string => {
      const raw = dict[key] ?? translationCache['en']?.[key] ?? DEFAULT_EN_FALLBACK[key];
      let text = raw !== undefined ? cleanUiText(raw) : cleanUiText(fallback ?? key);
      if (!text && fallback) {
        text = cleanUiText(fallback);
      }
      if (params) {
        for (const [k, v] of Object.entries(params)) {
          text = text.replace(new RegExp(`\\{${k}\\}`, 'g'), String(v));
        }
      }
      return text;
    },
    [dict]
  );

  return { t, tc };
}
