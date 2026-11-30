import React, { useMemo, useState } from 'react';
import {
  FAQ_CATEGORY_LABEL_KEYS,
  FAQ_ENTRIES,
  filterFaqEntries,
  splitTextWithUrls,
  type FaqCategory,
} from '../utils/faq';

interface FaqViewProps {
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

const CATEGORIES: { id: FaqCategory; labelKey: string }[] = [
  { id: 'all', labelKey: 'faq_cat_all' },
  { id: 'websites', labelKey: 'faq_cat_websites' },
  { id: 'rules', labelKey: 'faq_cat_rules' },
  { id: 'settings', labelKey: 'faq_cat_settings' },
];

export const FaqView: React.FC<FaqViewProps> = ({ tClean }) => {
  const [selectedCategory, setSelectedCategory] = useState<FaqCategory>('all');
  const [searchQuery, setSearchQuery] = useState('');
  const [expandedIds, setExpandedIds] = useState<Set<string>>(() => new Set(['1', '2']));

  const filteredEntries = useMemo(
    () => filterFaqEntries(FAQ_ENTRIES, selectedCategory, searchQuery, (k) => tClean(k)),
    [selectedCategory, searchQuery, tClean]
  );

  const toggleItem = (id: string) => {
    setExpandedIds((prev) => {
      const next = new Set(prev);
      if (next.has(id)) {
        next.delete(id);
      } else {
        next.add(id);
      }
      return next;
    });
  };

  const expandAllVisible = () => {
    setExpandedIds((prev) => {
      const next = new Set(prev);
      for (const entry of filteredEntries) {
        next.add(entry.id);
      }
      return next;
    });
  };

  const collapseAllVisible = () => {
    setExpandedIds((prev) => {
      const next = new Set(prev);
      for (const entry of filteredEntries) {
        next.delete(entry.id);
      }
      return next;
    });
  };

  return (
    <div className="flex flex-col h-full min-h-0 overflow-y-auto pr-1">
      {/* Page Header */}
      <div className="mb-5 shrink-0">
        <h1 className="text-[28px] font-bold text-[#182230] dark:text-[#F1F5F9] leading-tight">
          {tClean('faq_page_title')}
        </h1>
        <p className="text-[14px] text-[#667085] dark:text-[#94A3B8] mt-1">
          {tClean('faq_page_subtitle')}
        </p>
      </div>

      {/* Search & Controls Toolbar */}
      <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-4 mb-4 shrink-0 space-y-3">
        <div className="flex flex-wrap items-center gap-2.5">
          <div className="relative flex-1 min-w-[240px]">
            <svg
              aria-hidden="true"
              viewBox="0 0 20 20"
              fill="none"
              className="w-4 h-4 text-[#98A2B3] dark:text-[#64748B] absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none"
            >
              <circle cx="9" cy="9" r="5.75" stroke="currentColor" strokeWidth="1.6" />
              <path d="M13.5 13.5L17 17" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" />
            </svg>
            <input
              type="text"
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              placeholder={tClean('faq_search_placeholder')}
              aria-label={tClean('faq_search_placeholder')}
              className="w-full h-9 pl-9 pr-3 rounded-[8px] border border-[#D0D5DD] dark:border-[#334155] bg-[#F8FAFC] dark:bg-[#0F172A] text-[13.5px] text-[#182230] dark:text-[#F1F5F9] placeholder-[#98A2B3] dark:placeholder-[#64748B] focus:outline-none focus:border-[#2563EB] dark:focus:border-[#60A5FA]"
            />
          </div>

          {searchQuery.trim().length > 0 && (
            <button
              type="button"
              onClick={() => setSearchQuery('')}
              className="h-9 px-3 rounded-[8px] border border-[#D0D5DD] dark:border-[#334155] bg-white dark:bg-[#0F172A] text-[13px] font-medium text-[#344054] dark:text-[#CBD5E1] hover:bg-[#F8FAFC] dark:hover:bg-[#1E293B] whitespace-nowrap shrink-0 cursor-pointer transition-colors"
            >
              {tClean('faq_clear_search')}
            </button>
          )}

          <div className="flex items-center gap-2 shrink-0">
            <button
              type="button"
              onClick={expandAllVisible}
              className="h-9 px-3 rounded-[8px] border border-[#D0D5DD] dark:border-[#334155] bg-white dark:bg-[#0F172A] text-[13px] font-medium text-[#344054] dark:text-[#CBD5E1] hover:bg-[#F8FAFC] dark:hover:bg-[#1E293B] whitespace-nowrap shrink-0 cursor-pointer transition-colors"
            >
              {tClean('faq_expand_all')}
            </button>
            <button
              type="button"
              onClick={collapseAllVisible}
              className="h-9 px-3 rounded-[8px] border border-[#D0D5DD] dark:border-[#334155] bg-white dark:bg-[#0F172A] text-[13px] font-medium text-[#344054] dark:text-[#CBD5E1] hover:bg-[#F8FAFC] dark:hover:bg-[#1E293B] whitespace-nowrap shrink-0 cursor-pointer transition-colors"
            >
              {tClean('faq_collapse_all')}
            </button>
          </div>
        </div>

        {/* Category Filter Bar */}
        <div className="flex flex-wrap items-center gap-1.5 pt-0.5">
          {CATEGORIES.map((cat) => {
            const active = selectedCategory === cat.id;
            return (
              <button
                key={cat.id}
                type="button"
                onClick={() => setSelectedCategory(cat.id)}
                className={`h-8 px-3 rounded-[8px] text-[13px] font-medium whitespace-nowrap shrink-0 transition-colors cursor-pointer ${
                  active
                    ? 'bg-[#2563EB] text-white'
                    : 'bg-[#F2F4F7] dark:bg-[#0F172A] text-[#344054] dark:text-[#CBD5E1] hover:bg-[#E4E7EC] dark:hover:bg-[#263349]'
                }`}
              >
                {tClean(cat.labelKey)}
              </button>
            );
          })}
        </div>
      </div>

      {/* FAQ Accordion List */}
      {filteredEntries.length === 0 ? (
        <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] p-8 text-center">
          <div className="text-[14px] font-medium text-[#344054] dark:text-[#CBD5E1] mb-3">
            {tClean('faq_empty_title')}
          </div>
          <button
            type="button"
            onClick={() => {
              setSelectedCategory('all');
              setSearchQuery('');
            }}
            className="h-9 px-4 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white text-[13px] font-semibold whitespace-nowrap cursor-pointer transition-colors"
          >
            {tClean('faq_empty_reset')}
          </button>
        </div>
      ) : (
        <div className="space-y-2.5 pb-4">
          {filteredEntries.map((entry) => {
            const isExpanded = expandedIds.has(entry.id);
            const categoryText = tClean(FAQ_CATEGORY_LABEL_KEYS[entry.category]);
            return (
              <section
                key={entry.id}
                className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[10px] overflow-hidden transition-colors"
              >
                <button
                  type="button"
                  aria-expanded={isExpanded}
                  onClick={() => toggleItem(entry.id)}
                  className="w-full px-5 py-3.5 text-left flex items-center justify-between gap-4 hover:bg-[#F8FAFC] dark:hover:bg-[#263349]/60 transition-colors cursor-pointer"
                >
                  <div className="min-w-0">
                    <div className="text-[11px] font-semibold uppercase tracking-[0.7px] text-[#2563EB] dark:text-[#60A5FA] mb-1">
                      {categoryText}
                    </div>
                    <h2 className="text-[15px] font-semibold text-[#182230] dark:text-[#F1F5F9] leading-snug">
                      {tClean(entry.questionKey)}
                    </h2>
                  </div>

                  <svg
                    aria-hidden="true"
                    viewBox="0 0 20 20"
                    fill="none"
                    className={`w-4 h-4 shrink-0 text-[#667085] dark:text-[#94A3B8] transition-transform duration-150 ${
                      isExpanded ? 'rotate-180' : ''
                    }`}
                  >
                    <path
                      d="M5 7.5L10 12.5L15 7.5"
                      stroke="currentColor"
                      strokeWidth="1.75"
                      strokeLinecap="round"
                      strokeLinejoin="round"
                    />
                  </svg>
                </button>

                {isExpanded && (
                  <div className="px-5 pb-4 pt-2 border-t border-[#EAECF0] dark:border-[#283548] text-[13.5px] leading-[1.6] text-[#344054] dark:text-[#CBD5E1] space-y-2.5">
                    {tClean(entry.answerKey)
                      .split('\n\n')
                      .filter(Boolean)
                      .map((paragraph, idx) => (
                        <p key={idx} className="whitespace-pre-line">
                          {splitTextWithUrls(paragraph).map((part, segIdx) =>
                            part.type === 'url' ? (
                              <a
                                key={segIdx}
                                href={part.value}
                                target="_blank"
                                rel="noopener noreferrer"
                                className="text-[#2563EB] dark:text-[#60A5FA] underline decoration-[#2563EB]/45 dark:decoration-[#60A5FA]/45 hover:text-[#1D4ED8] dark:hover:text-[#93C5FD] break-all font-medium"
                              >
                                {part.value}
                              </a>
                            ) : (
                              <React.Fragment key={segIdx}>{part.value}</React.Fragment>
                            )
                          )}
                        </p>
                      ))}
                  </div>
                )}
              </section>
            );
          })}
        </div>
      )}
    </div>
  );
};
