import React, { useEffect, useState } from 'react';
import type { BackgroundConfig, KeywordConfig } from '../types';
import { getDisplayAppTitle } from '../utils/formatters';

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
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

export const KeywordConfigModal: React.FC<KeywordConfigModalProps> = ({
  isOpen,
  appName,
  initialKeywordConfig,
  initialBackgroundConfig,
  onClose,
  onSave,
  onShowAlert,
  tClean,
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
        tClean('keyword_dialog_duplicate_keyword_title'),
        tClean('keyword_dialog_duplicate_keyword_message', { keyword: trimmed }),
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
    ? tClean('keyword_preview_disabled')
    : keywords.length === 0
      ? tClean('keyword_preview_no_keywords')
      : tClean('keyword_preview_active', {
          keyword_count: keywords.length,
          case_text: caseSensitive
            ? tClean('keyword_preview_case_sensitive')
            : tClean('keyword_preview_case_insensitive'),
          block_text:
            blockMode === 'full_app'
              ? tClean('keyword_preview_blocks_entire_app')
              : tClean('keyword_preview_blocks_keywords_only'),
        }) + (bgEnabled ? ` · ${tClean('background_detection_preview_enabled')}` : '');

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-[#172033]/50 backdrop-blur-[2px] p-4">
      <div className="w-full max-w-[820px] max-h-[90vh] bg-white dark:bg-[#1E293B] border border-[#D0D5DD] dark:border-[#334155] rounded-[14px] shadow-2xl flex flex-col overflow-hidden">
        {/* Header */}
        <div className="px-6 py-4 border-b border-[#E4E7EC] dark:border-[#334155] flex items-center justify-between shrink-0">
          <div className="flex items-center gap-3">
            <h2 className="text-[20px] font-bold text-[#182230] dark:text-[#F1F5F9]">
              {tClean('keyword_modal_title')}
            </h2>
            <span className="px-3 py-0.5 rounded-full bg-[#EFF6FF] dark:bg-[#1E3A8A]/60 text-[#2563EB] dark:text-[#93C5FD] text-[11px] font-semibold uppercase tracking-wide">
              {getDisplayAppTitle(appName)}
            </span>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close keyword rules dialog"
            className="text-[22px] leading-none text-[#667085] dark:text-[#94A3B8] hover:text-[#182230] dark:hover:text-[#F1F5F9] px-1 cursor-pointer"
          >
            ×
          </button>
        </div>

        {/* Body */}
        <div className="flex-1 overflow-y-auto px-6 py-5 space-y-4">
          <div className="space-y-2.5">
            <label className="flex items-center gap-2.5 cursor-pointer">
              <input
                type="checkbox"
                checked={enabled}
                onChange={(e) => setEnabled(e.target.checked)}
                className="w-[18px] h-[18px] rounded accent-[#2563EB] cursor-pointer"
              />
              <span className="text-[14px] font-medium text-[#344054] dark:text-[#E2E8F0]">
                {tClean('keyword_modal_enable')}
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
              <span className="text-[13px] text-[#344054] dark:text-[#CBD5E1]">
                {tClean('keyword_modal_reverse')}
              </span>
            </label>
          </div>

          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            {/* Left Column: KEYWORDS + Background detection */}
            <div className="flex flex-col justify-between gap-4">
              <div
                className={`bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] p-4 flex-1 transition-opacity ${
                  !enabled ? 'opacity-50 pointer-events-none' : ''
                }`}
              >
                <div className="text-[12px] font-bold uppercase tracking-[0.9px] text-[#667085] dark:text-[#94A3B8] mb-3">
                  {tClean('keyword_modal_keywords')}
                </div>

                <form onSubmit={handleAddKeyword} className="flex gap-2 mb-3.5">
                  <input
                    type="text"
                    value={newKeyword}
                    onChange={(e) => setNewKeyword(e.target.value)}
                    disabled={!enabled}
                    placeholder={tClean('keyword_modal_placeholder')}
                    className="flex-1 h-9 px-3 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[13px] text-[#182230] dark:text-[#F1F5F9] placeholder-[#98A2B3] focus:outline-none focus:border-[#2563EB]"
                  />
                  <button
                    type="submit"
                    disabled={!enabled}
                    className="px-4 h-9 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] cursor-pointer shrink-0"
                  >
                    {tClean('keyword_modal_add')}
                  </button>
                </form>

                {keywords.length === 0 ? (
                  <div className="py-5 text-center text-[12px] text-[#98A2B3] dark:text-[#64748B]">
                    {tClean('keyword_empty_state')}
                  </div>
                ) : (
                  <div className="flex flex-wrap gap-2 max-h-[120px] overflow-y-auto">
                    {keywords.map((kw, idx) => (
                      <span
                        key={`${kw}-${idx}`}
                        className="inline-flex items-center gap-2 px-3 h-7 rounded-full bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[12px] font-semibold text-[#344054] dark:text-[#E2E8F0]"
                      >
                        <span>{kw}</span>
                        <button
                          type="button"
                          onClick={() => handleRemoveKeyword(idx)}
                          className="text-[#667085] dark:text-[#94A3B8] hover:text-[#D92D20] cursor-pointer"
                          title={`Remove ${kw}`}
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
                <span className="text-[13px] text-[#344054] dark:text-[#E2E8F0]">
                  {tClean('keyword_modal_bg_detect')}
                </span>
              </label>
            </div>

            {/* Right Column: RULE OPTIONS + PREVIEW */}
            <div className="space-y-4">
              <div
                className={`bg-white dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[9px] p-4 space-y-3 transition-opacity ${
                  !enabled ? 'opacity-50 pointer-events-none' : ''
                }`}
              >
                <div className="text-[12px] font-bold uppercase tracking-[0.9px] text-[#667085] dark:text-[#94A3B8]">
                  {tClean('keyword_modal_rule_options')}
                </div>

                <label className="flex items-center gap-2.5 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={caseSensitive}
                    onChange={(e) => setCaseSensitive(e.target.checked)}
                    disabled={!enabled}
                    className="w-[18px] h-[18px] rounded accent-[#2563EB] cursor-pointer"
                  />
                  <span className="text-[13px] text-[#344054] dark:text-[#E2E8F0]">
                    {tClean('keyword_modal_case_sensitive')}
                  </span>
                </label>

                <div className="pt-1">
                  <div className="text-[14px] font-semibold text-[#182230] dark:text-[#F1F5F9] mb-2">
                    {tClean('keyword_modal_behavior')}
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
                      <span className="text-[13px] font-medium text-[#344054] dark:text-[#CBD5E1]">
                        {tClean('keyword_modal_block_all')}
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
                      <span className="text-[13px] font-medium text-[#344054] dark:text-[#CBD5E1]">
                        {tClean('keyword_modal_block_kw')}
                      </span>
                    </label>
                  </div>
                </div>
              </div>

              <div className="bg-[#EFF6FF] dark:bg-[#1E3A8A]/40 border border-[#BFD3FF] dark:border-[#3B82F6]/40 rounded-[9px] p-4">
                <div className="text-[11px] font-bold uppercase tracking-[0.8px] text-[#2563EB] dark:text-[#93C5FD] mb-1">
                  {tClean('keyword_modal_preview')}
                </div>
                <div className="text-[13px] font-medium text-[#344054] dark:text-[#E2E8F0]">
                  {summaryText}
                </div>
              </div>
            </div>
          </div>
        </div>

        {/* Footer */}
        <div className="px-6 py-4 border-t border-[#E4E7EC] dark:border-[#334155] flex items-center justify-end gap-2.5 shrink-0">
          <button
            type="button"
            onClick={handleReset}
            className="px-5 h-9 rounded-[8px] bg-white dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#F8FAFC] dark:hover:bg-[#334155] text-[#667085] dark:text-[#CBD5E1] font-semibold text-[12px] cursor-pointer"
          >
            {tClean('keyword_modal_reset')}
          </button>
          <button
            type="button"
            onClick={onClose}
            className="px-5 h-9 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] cursor-pointer"
          >
            {tClean('keyword_modal_cancel')}
          </button>
          <button
            type="button"
            onClick={handleSave}
            className="px-6 h-9 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] cursor-pointer"
          >
            {tClean('keyword_modal_save')}
          </button>
        </div>
      </div>
    </div>
  );
};
