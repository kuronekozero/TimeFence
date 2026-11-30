export type FaqCategory = 'all' | 'websites' | 'rules' | 'settings';

export interface FaqEntryDefinition {
  id: string;
  category: Exclude<FaqCategory, 'all'>;
  questionKey: string;
  answerKey: string;
}

export interface TextLinkSegment {
  type: 'text' | 'url';
  value: string;
}

export const FAQ_ENTRIES: FaqEntryDefinition[] = [
  { id: '1', category: 'websites', questionKey: 'faq_q_1', answerKey: 'faq_a_1' },
  { id: '2', category: 'websites', questionKey: 'faq_q_2', answerKey: 'faq_a_2' },
  { id: '3', category: 'websites', questionKey: 'faq_q_3', answerKey: 'faq_a_3' },
  { id: '4', category: 'websites', questionKey: 'faq_q_4', answerKey: 'faq_a_4' },
  { id: '5', category: 'rules', questionKey: 'faq_q_5', answerKey: 'faq_a_5' },
  { id: '6', category: 'rules', questionKey: 'faq_q_6', answerKey: 'faq_a_6' },
  { id: '7', category: 'rules', questionKey: 'faq_q_7', answerKey: 'faq_a_7' },
  { id: '8', category: 'settings', questionKey: 'faq_q_8', answerKey: 'faq_a_8' },
  { id: '9', category: 'rules', questionKey: 'faq_q_9', answerKey: 'faq_a_9' },
  { id: '10', category: 'settings', questionKey: 'faq_q_10', answerKey: 'faq_a_10' },
  { id: '11', category: 'settings', questionKey: 'faq_q_11', answerKey: 'faq_a_11' },
  { id: '12', category: 'settings', questionKey: 'faq_q_12', answerKey: 'faq_a_12' },
  { id: '13', category: 'settings', questionKey: 'faq_q_13', answerKey: 'faq_a_13' },
  { id: '14', category: 'settings', questionKey: 'faq_q_14', answerKey: 'faq_a_14' },
];

export const FAQ_CATEGORY_LABEL_KEYS: Record<Exclude<FaqCategory, 'all'>, string> = {
  websites: 'faq_cat_websites',
  rules: 'faq_cat_rules',
  settings: 'faq_cat_settings',
};

const URL_REGEX = /https?:\/\/[^\s<>"')]+/g;

export function splitTextWithUrls(text: string): TextLinkSegment[] {
  if (!text) {
    return [];
  }

  const segments: TextLinkSegment[] = [];
  let lastIndex = 0;

  for (const match of text.matchAll(URL_REGEX)) {
    const start = match.index ?? 0;
    let url = match[0];

    while (url.length > 0 && /[.,;:!?]$/.test(url)) {
      url = url.slice(0, -1);
    }

    if (start > lastIndex) {
      segments.push({ type: 'text', value: text.slice(lastIndex, start) });
    }

    segments.push({ type: 'url', value: url });
    lastIndex = start + url.length;
  }

  if (lastIndex < text.length) {
    segments.push({ type: 'text', value: text.slice(lastIndex) });
  }

  return segments;
}

export function filterFaqEntries(
  entries: FaqEntryDefinition[],
  category: FaqCategory,
  searchQuery: string,
  resolveText: (key: string) => string
): FaqEntryDefinition[] {
  const normalizedQuery = searchQuery.trim().toLowerCase();
  return entries.filter((entry) => {
    if (category !== 'all' && entry.category !== category) {
      return false;
    }
    if (!normalizedQuery) {
      return true;
    }
    const q = resolveText(entry.questionKey).toLowerCase();
    const a = resolveText(entry.answerKey).toLowerCase();
    const catLabel = resolveText(FAQ_CATEGORY_LABEL_KEYS[entry.category]).toLowerCase();
    return q.includes(normalizedQuery) || a.includes(normalizedQuery) || catLabel.includes(normalizedQuery);
  });
}
