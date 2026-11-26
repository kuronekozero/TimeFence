import React, { useEffect, useState } from 'react';
import type { BackgroundConfig, KeywordConfig } from '../types';
import { getDisplayAppTitle } from '../utils/formatters';

type TranslateFn = (
  key: string,
  fallback?: string,
  params?: Record<string, string | number>
) => string;

interface KeywordConfigModalProps {
  isOpen: boolean;
  appName: string;
  initialKeywordConfig: KeywordConfig;
  initialBackgroundConfig: BackgroundConfig;
  onClose: () => void;
  onSave: (kwConfig: KeywordConfig, bgConfig: BackgroundConfig) => void;
  onShowAlert: (
    title: string,
    message: string,
    type?: 'info' | 'warning' | 'error'
  ) => void;
  tc: TranslateFn;
}

export const KeywordConfigModal: React.FC<KeywordConfigModalProps> = ({
  isOpen,
  appName,
  initialKeywordConfig,
  initialBackgroundConfig,
  onClose,
  onSave,
  onShowAlert,
  tc,
}) => {
  const [enabled, setEnabled] = useState(false);
  const [reverseKeywords, setReverseKeywords] = useState(false);
  const [keywords, setKeywords] = useState<string[]>([]);
  const [newKeyword, setNewKeyword] = useState('');
  const [caseSensitive, setCaseSensitive] = useState(false);
  const [blockMode, setBlockMode] = useState<'full_app' | 'keyword_only'>(
    'full_app'
  );
  const [bgEnabled, setBgEnabled] = useState(false);

  useEffect(() => {
    if (isOpen) {
      setEnabled(initialKeywordConfig.enabled);
      setReverseKeywords(Boolean(initialKeywordConfig.reverse_keywords));
      setKeywords([...initialKeywordConfig.keywords]);
      setCaseSensitive(initialKeywordConfig.case_sensitive);
      setBlockMode(initialKeywordConfig.block_mode || 'full_app');
      setBgEnabled(initialBackgroundConfig.enabled);
      setNewKeyword('');
    }
  }, [isOpen, initialKeywordConfig, initialBackgroundConfig]);

  if (!isOpen) return null;

  const handleAddKeyword = (e?: React.FormEvent) => {
    e?.preventDefault();
    const trimmed = newKeyword.trim();
    if (!trimmed) return;
    const exists = keywords.some((k) =>
      caseSensitive ? k === trimmed : k.toLowerCase() === trimmed.toLowerCase()
    );
    if (exists) {
      onShowAlert(
        tc('keyword_dialog_duplicate_keyword_title', 'Duplicate Keyword'),
        tc(
          'keyword_duplicate_fmt',
          `'${trimmed}' is already in the keyword list.`,
          { keyword: trimmed }
        ),
        'warning'
      );
      return;
    }
    setKeywords((prev) => [...prev, trimmed]);
    setNewKeyword('');
  };

  const handleRemoveKeyword = (idx: number) => {
    setKeywords((prev) => prev.filter((_, i) => i !== idx));
  };

  const handleReset = () => {
    setEnabled(false);
    setReverseKeywords(false);
    setKeywords([]);
    setCaseSensitive(false);
    setBlockMode('full_app');
    setBgEnabled(false);
  };

  const handleSave = () => {
    onSave(
      {
        enabled,
        keywords,
        case_sensitive: caseSensitive,
        block_mode: blockMode,
        reverse_keywords: reverseKeywords,
      },
      { enabled: bgEnabled }
    );
  };

  const summaryText = !enabled
    ? tc(
        'keyword_preview_disabled_focus',
        'Filtering is disabled. Timer runs whenever this application is focused.'
      )
    : keywords.length === 0
      ? bgEnabled
        ? tc(
            'keyword_preview_no_kw_bg',
            'No keywords configured · Timer counts in background'
          )
        : tc(
            'keyword_preview_no_kw_focus',
            'No keywords configured · Timer always runs when focused'
          )
      : tc(
          'keyword_preview_summary_fmt',
          'Filtering is enabled · {count} keyword(s) configured ({dir}, {mode}){bg}',
          {
            count: keywords.length,
            dir: reverseKeywords
              ? tc('keyword_preview_reversed_tag', 'reversed matching')
              : tc('keyword_preview_standard_tag', 'keyword match'),
            mode:
              blockMode === 'full_app'
                ? tc('keyword_preview_blocks_entire_app', 'blocks entire app')
                : tc(
                    'keyword_preview_blocks_keywords_only',
                    'blocks matching windows only'
                  ),
            bg: bgEnabled ? tc('keyword_preview_bg_tag', ' · BG enabled') : '',
          }
        );

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-[#172033]/35 backdrop-blur-[2px] p-4">
      <div className="w-full max-w-[820px] max-h-[90vh] bg-white border border-[#D0D5DD] rounded-[14px] shadow-2xl flex flex-col overflow-hidden">
        {/* Header */}
        <div className="px-6 py-4 border-b border-[#E4E7EC] flex items-center justify-between shrink-0">
          <div className="flex items-center gap-3">
            <h2 className="text-[20px] font-bold text-[#182230]">
              {tc('keyword_rules_button', 'Keyword rules')}
            </h2>
            <span className="px-3 py-0.5 rounded-full bg-[#EFF6FF] text-[#2563EB] text-[11px] font-semibold uppercase tracking-wide">
              {getDisplayAppTitle(appName)}
            </span>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label={tc('keyword_dialog_cancel_button', 'Close')}
            className="text-[22px] leading-none text-[#667085] hover:text-[#182230] px-1 cursor-pointer"
          >
            ×
          </button>
        </div>

        {/* Body */}
        <div className="flex-1 overflow-y-auto px-6 py-5 space-y-4">
          {/* Enable & Reverse Checkboxes */}
          <div className="space-y-2.5">
            <label className="flex items-center gap-2.5 cursor-pointer">
              <input
                type="checkbox"
                checked={enabled}
                onChange={(e) => setEnabled(e.target.checked)}
                className="w-[18px] h-[18px] rounded accent-[#2563EB] cursor-pointer"
              />
              <span className="text-[14px] font-medium text-[#344054]">
                {tc('keyword_enable_short', 'Enable keyword filtering')}
              </span>
            </label>

            <label
              className={`flex items-center gap-2.5 cursor-pointer ${
                !enabled ? 'opacity-50 pointer-events-none' : ''
              }`}
            >
              <input
                type="checkbox"
                checked={reverseKeywords}
                onChange={(e) => setReverseKeywords(e.target.checked)}
                disabled={!enabled}
                className="w-[18px] h-[18px] rounded accent-[#2563EB] cursor-pointer"
              />
              <span className="text-[13px] text-[#344054]">
                {tc(
                  'keyword_reverse_short',
                  'Reverse matching (allow only listed keywords)'
                )}
              </span>
            </label>
          </div>

          {/* 2-Column Configuration Area */}
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            {/* Left Column: KEYWORDS + Background detection */}
            <div className="flex flex-col justify-between gap-4">
              <div
                className={`bg-[#F8FAFC] border border-[#E4E7EC] rounded-[9px] p-4 flex-1 transition-opacity ${
                  !enabled ? 'opacity-50 pointer-events-none' : ''
                }`}
              >
                <div className="text-[12px] font-bold uppercase tracking-[0.9px] text-[#667085] mb-3">
                  {tc('keyword_eyebrow', 'KEYWORDS')}
                </div>

                <form onSubmit={handleAddKeyword} className="flex gap-2 mb-3.5">
                  <input
                    type="text"
                    value={newKeyword}
                    onChange={(e) => setNewKeyword(e.target.value)}
                    disabled={!enabled}
                    placeholder={tc(
                      'keyword_input_placeholder_short',
                      'Add a keyword...'
                    )}
                    className="flex-1 h-9 px-3 rounded-[7px] bg-white border border-[#E4E7EC] text-[13px] text-[#182230] placeholder-[#98A2B3] focus:outline-none focus:border-[#2563EB]"
                  />
                  <button
                    type="submit"
                    disabled={!enabled}
                    className="px-4 h-9 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] cursor-pointer shrink-0"
                  >
                    {tc('keyword_add_short', 'Add keyword')}
                  </button>
                </form>

                {keywords.length === 0 ? (
                  <div className="py-5 text-center text-[12px] text-[#98A2B3]">
                    {tc('keyword_empty_state', 'No keywords configured yet.')}
                  </div>
                ) : (
                  <div className="flex flex-wrap gap-2 max-h-[120px] overflow-y-auto">
                    {keywords.map((kw, idx) => (
                      <span
                        key={`${kw}-${idx}`}
                        className="inline-flex items-center gap-2 px-3 h-7 rounded-full bg-white border border-[#E4E7EC] text-[12px] font-semibold text-[#344054]"
                      >
                        <span>{kw}</span>
                        <button
                          type="button"
                          onClick={() => handleRemoveKeyword(idx)}
                          className="text-[#667085] hover:text-[#D92D20] cursor-pointer"
                          title={kw}
                        >
                          ×
                        </button>
                      </span>
                    ))}
                  </div>
                )}
              </div>

              <label className="flex items-center gap-2.5 cursor-pointer px-1">
                <input
                  type="checkbox"
                  checked={bgEnabled}
                  onChange={(e) => setBgEnabled(e.target.checked)}
                  className="w-[18px] h-[18px] rounded accent-[#2563EB] cursor-pointer"
                />
                <span className="text-[13px] text-[#344054]">
                  {tc(
                    'keyword_background_short',
                    'Enable background activity detection'
                  )}
                </span>
              </label>
            </div>

            {/* Right Column: RULE OPTIONS + PREVIEW */}
            <div className="space-y-4">
              <div
                className={`bg-white border border-[#E4E7EC] rounded-[9px] p-4 space-y-3 transition-opacity ${
                  !enabled ? 'opacity-50 pointer-events-none' : ''
                }`}
              >
                <div className="text-[12px] font-bold uppercase tracking-[0.9px] text-[#667085]">
                  {tc('keyword_options_eyebrow', 'RULE OPTIONS')}
                </div>

                <label className="flex items-center gap-2.5 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={caseSensitive}
                    onChange={(e) => setCaseSensitive(e.target.checked)}
                    disabled={!enabled}
                    className="w-[18px] h-[18px] rounded accent-[#2563EB] cursor-pointer"
                  />
                  <span className="text-[13px] text-[#344054]">
                    {tc('keyword_case_sensitive_checkbox', 'Case-sensitive matching')}
                  </span>
                </label>

                <div className="pt-1">
                  <div className="text-[14px] font-semibold text-[#182230] mb-2">
                    {tc('keyword_block_mode_title', 'Blocking behaviour')}
                  </div>
                  <div className="space-y-2">
                    <label className="flex items-center gap-2.5 cursor-pointer">
                      <input
                        type="radio"
                        name="blockMode"
                        checked={blockMode === 'full_app'}
                        onChange={() => setBlockMode('full_app')}
                        disabled={!enabled}
                        className="w-4 h-4 accent-[#2563EB] cursor-pointer"
                      />
                      <span className="text-[13px] font-medium text-[#344054]">
                        {tc(
                          'keyword_block_mode_full_app',
                          'Block the entire application'
                        )}
                      </span>
                    </label>
                    <label className="flex items-center gap-2.5 cursor-pointer">
                      <input
                        type="radio"
                        name="blockMode"
                        checked={blockMode === 'keyword_only'}
                        onChange={() => setBlockMode('keyword_only')}
                        disabled={!enabled}
                        className="w-4 h-4 accent-[#2563EB] cursor-pointer"
                      />
                      <span className="text-[13px] font-medium text-[#344054]">
                        {tc(
                          'keyword_block_mode_keyword_only',
                          'Block only when a keyword matches'
                        )}
                      </span>
                    </label>
                  </div>
                </div>
              </div>

              <div className="bg-[#EFF6FF] border border-[#BFD3FF] rounded-[9px] p-4">
                <div className="text-[11px] font-bold uppercase tracking-[0.8px] text-[#2563EB] mb-1">
                  {tc('keyword_preview_eyebrow', 'PREVIEW')}
                </div>
                <div className="text-[13px] font-medium text-[#344054]">
                  {summaryText}
                </div>
              </div>
            </div>
          </div>
        </div>

        {/* Footer */}
        <div className="px-6 py-4 border-t border-[#E4E7EC] flex items-center justify-end gap-2.5 shrink-0">
          <button
            type="button"
            onClick={handleReset}
            className="px-5 h-9 rounded-[8px] bg-white border border-[#E4E7EC] hover:bg-[#F8FAFC] text-[#667085] font-semibold text-[12px] cursor-pointer"
          >
            {tc('keyword_dialog_reset_button', 'Reset')}
          </button>
          <button
            type="button"
            onClick={onClose}
            className="px-5 h-9 rounded-[8px] bg-[#F8FAFC] border border-[#E4E7EC] hover:bg-[#EEF2F6] text-[#344054] font-semibold text-[12px] cursor-pointer"
          >
            {tc('keyword_dialog_cancel_button', 'Cancel')}
          </button>
          <button
            type="button"
            onClick={handleSave}
            className="px-6 h-9 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] cursor-pointer"
          >
            {tc('keyword_save_rules_button', 'Save rules')}
          </button>
        </div>
      </div>
    </div>
  );
};
