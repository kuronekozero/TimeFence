import { useState, useEffect, useCallback } from 'react';
import enJson from '../../languages/en.json';
import type { LanguageCode } from '../types';
import { cleanTranslationText } from '../utils/formatters';

const DEFAULT_EN_FALLBACK: Record<string, string> = enJson;

const translationCache: Partial<Record<LanguageCode, Record<string, string>>> = {
  en: DEFAULT_EN_FALLBACK,
};

export async function ensureLanguageLoaded(
  language: LanguageCode
): Promise<Record<string, string>> {
  if (translationCache[language]) {
    return { ...DEFAULT_EN_FALLBACK, ...translationCache[language] };
  }
  try {
    const res = await fetch(`/languages/${language}.json`);
    if (res.ok) {
      const data = (await res.json()) as Record<string, string>;
      translationCache[language] = data;
      return { ...DEFAULT_EN_FALLBACK, ...data };
    }
  } catch {
    // fallback to English
  }
  return DEFAULT_EN_FALLBACK;
}

export function useTranslations(language: LanguageCode) {
  const [dict, setDict] = useState<Record<string, string>>(
    translationCache[language]
      ? { ...DEFAULT_EN_FALLBACK, ...translationCache[language] }
      : DEFAULT_EN_FALLBACK
  );

  useEffect(() => {
    let cancelled = false;
    void ensureLanguageLoaded(language).then((loaded) => {
      if (!cancelled) {
        setDict(loaded);
      }
    });
    return () => {
      cancelled = true;
    };
  }, [language]);

  const t = useCallback(
    (key: string, params?: Record<string, string | number>): string => {
      let text = dict[key] ?? DEFAULT_EN_FALLBACK[key] ?? key;
      if (params) {
        for (const [k, v] of Object.entries(params)) {
          text = text.replace(new RegExp(`\\{${k}\\}`, 'g'), String(v));
        }
      }
      return text;
    },
    [dict]
  );

  const tClean = useCallback(
    (key: string, params?: Record<string, string | number>): string => {
      return cleanTranslationText(t(key, params));
    },
    [t]
  );

  return { t, tClean };
}
