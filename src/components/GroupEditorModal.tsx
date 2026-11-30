import React, { useEffect, useRef, useState } from 'react';
import type { AppGroup, KeywordConfig } from '../types';
import { getDisplayAppTitle, isProtectedSelfApp } from '../utils/formatters';
import { normalizeAppKey } from '../utils/ruleEngine';

interface GroupEditorModalProps {
  isOpen: boolean;
  existingGroup: AppGroup | null;
  trackedApps: string[];
  onClose: () => void;
  onSave: (payload: {
    id?: string;
    name: string;
    appNames: string[];
    memberRules?: Record<string, KeywordConfig>;
  }) => void;
  onDelete?: (groupId: string) => void;
  onShowAlert: (
    title: string,
    message: string,
    type?: 'info' | 'warning' | 'error'
  ) => void;
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

const DEFAULT_MEMBER_RULE: KeywordConfig = {
  enabled: false,
  keywords: [],
  exclude_keywords: [],
  case_sensitive: false,
  block_mode: 'full_app',
  reverse_keywords: false,
};

function findMemberRule(
  rules: Record<string, KeywordConfig>,
  memberApp: string
): KeywordConfig {
  const targetNorm = normalizeAppKey(memberApp);
  for (const [key, rule] of Object.entries(rules)) {
    if (normalizeAppKey(key) === targetNorm && rule) {
      return {
        enabled: Boolean(rule.enabled),
        keywords: [...(rule.keywords || [])],
        exclude_keywords: [...(rule.exclude_keywords || [])],
        case_sensitive: Boolean(rule.case_sensitive),
        block_mode: rule.block_mode || 'full_app',
        reverse_keywords: Boolean(rule.reverse_keywords),
      };
    }
  }
  return { ...DEFAULT_MEMBER_RULE, keywords: [], exclude_keywords: [] };
}

export const GroupEditorModal: React.FC<GroupEditorModalProps> = ({
  isOpen,
  existingGroup,
  trackedApps,
  onClose,
  onSave,
  onDelete,
  onShowAlert,
  tClean,
}) => {
  const [name, setName] = useState('');
  const [members, setMembers] = useState<string[]>([]);
  const [memberRules, setMemberRules] = useState<Record<string, KeywordConfig>>({});
  const [expandedMember, setExpandedMember] = useState<string | null>(null);
  const [keywordInputs, setKeywordInputs] = useState<Record<string, string>>({});
  const [excludeKeywordInputs, setExcludeKeywordInputs] = useState<Record<string, string>>({});
  const [selectedApp, setSelectedApp] = useState('');
  const [customExe, setCustomExe] = useState('');
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  useEffect(() => {
    if (!isOpen) return;
    if (existingGroup) {
      setName(existingGroup.name);
      setMembers([...existingGroup.app_names]);
      const initialRules: Record<string, KeywordConfig> = {};
      for (const member of existingGroup.app_names) {
        const rule = findMemberRule(existingGroup.member_rules || {}, member);
        if (
          rule.enabled ||
          rule.keywords.length > 0 ||
          (rule.exclude_keywords?.length || 0) > 0
        ) {
          initialRules[member] = rule;
        }
      }
      setMemberRules(initialRules);
    } else {
      setName('');
      setMembers([]);
      setMemberRules({});
    }
    setExpandedMember(null);
    setKeywordInputs({});
    setExcludeKeywordInputs({});
    setSelectedApp(trackedApps[0] || '');
    setCustomExe('');
  }, [isOpen, existingGroup, trackedApps]);

  if (!isOpen) return null;

  const updateMemberRule = (
    memberApp: string,
    updater: (prev: KeywordConfig) => KeywordConfig
  ) => {
    setMemberRules((prev) => {
      const current = findMemberRule(prev, memberApp);
      const nextMap: Record<string, KeywordConfig> = {};
      const targetNorm = normalizeAppKey(memberApp);
      for (const [k, v] of Object.entries(prev)) {
        if (normalizeAppKey(k) !== targetNorm) nextMap[k] = v;
      }
      nextMap[memberApp] = updater(current);
      return nextMap;
    });
  };

  const addMemberApp = (rawApp: string) => {
    const cleaned = rawApp.trim();
    if (!cleaned) return;
    if (isProtectedSelfApp(cleaned)) {
      onShowAlert(
        tClean('error_title'),
        tClean('error_cannot_block_self', { app_name: cleaned }),
        'error'
      );
      return;
    }
    if (!members.some((m) => normalizeAppKey(m) === normalizeAppKey(cleaned))) {
      setMembers((prev) => [...prev, cleaned]);
    }
  };

  const removeMemberApp = (memberApp: string) => {
    const targetNorm = normalizeAppKey(memberApp);
    setMembers((prev) => prev.filter((x) => normalizeAppKey(x) !== targetNorm));
    setMemberRules((prev) => {
      const next: Record<string, KeywordConfig> = {};
      for (const [k, v] of Object.entries(prev)) {
        if (normalizeAppKey(k) !== targetNorm) next[k] = v;
      }
      return next;
    });
    if (expandedMember && normalizeAppKey(expandedMember) === targetNorm) {
      setExpandedMember(null);
    }
  };

  const handleAddMemberKeyword = (memberApp: string) => {
    const raw = (keywordInputs[memberApp] || '').trim();
    if (!raw) return;
    const rule = findMemberRule(memberRules, memberApp);
    const duplicate = rule.keywords.some((k) =>
      rule.case_sensitive ? k === raw : k.toLowerCase() === raw.toLowerCase()
    );
    if (duplicate) {
      onShowAlert(
        tClean('keyword_dialog_duplicate_keyword_title'),
        tClean('keyword_dialog_duplicate_keyword_message', { keyword: raw }),
        'warning'
      );
      return;
    }
    updateMemberRule(memberApp, (cur) => ({
      ...cur,
      enabled: true,
      keywords: [...cur.keywords, raw],
    }));
    setKeywordInputs((prev) => ({ ...prev, [memberApp]: '' }));
  };

  const handleAddMemberExcludeKeyword = (memberApp: string) => {
    const raw = (excludeKeywordInputs[memberApp] || '').trim();
    if (!raw) return;
    const rule = findMemberRule(memberRules, memberApp);
    const currentExcludes = rule.exclude_keywords || [];
    const duplicate = currentExcludes.some((k) =>
      rule.case_sensitive ? k === raw : k.toLowerCase() === raw.toLowerCase()
    );
    if (duplicate) {
      onShowAlert(
        tClean('keyword_dialog_duplicate_keyword_title'),
        tClean('keyword_dialog_duplicate_keyword_message', { keyword: raw }),
        'warning'
      );
      return;
    }
    updateMemberRule(memberApp, (cur) => ({
      ...cur,
      enabled: true,
      exclude_keywords: [...(cur.exclude_keywords || []), raw],
    }));
    setExcludeKeywordInputs((prev) => ({ ...prev, [memberApp]: '' }));
  };

  const handleBrowse = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (file) {
      addMemberApp(file.name);
    }
    e.target.value = '';
  };

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const cleanedName = name.trim();
    if (!cleanedName) {
      onShowAlert(tClean('error_title'), tClean('group_error_name'), 'error');
      return;
    }
    if (members.length === 0) {
      onShowAlert(tClean('error_title'), tClean('group_error_members'), 'error');
      return;
    }

    const cleanedRules: Record<string, KeywordConfig> = {};
    for (const member of members) {
      const rule = findMemberRule(memberRules, member);
      if (
        rule.enabled ||
        rule.keywords.length > 0 ||
        (rule.exclude_keywords?.length || 0) > 0
      ) {
        cleanedRules[member] = rule;
      }
    }

    onSave({
      id: existingGroup?.id,
      name: cleanedName,
      appNames: members,
      memberRules: cleanedRules,
    });
    onClose();
  };

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-[#172033]/50 backdrop-blur-[2px] p-4"
      role="dialog"
      aria-modal="true"
      aria-labelledby="group-editor-title"
    >
      <div className="w-full max-w-[640px] max-h-[90vh] bg-white dark:bg-[#1E293B] border border-[#D0D5DD] dark:border-[#334155] rounded-[14px] shadow-2xl overflow-hidden flex flex-col">
        <div className="px-6 py-4 border-b border-[#E4E7EC] dark:border-[#334155] flex items-center justify-between shrink-0">
          <h2
            id="group-editor-title"
            className="text-[19px] font-bold text-[#182230] dark:text-[#F1F5F9]"
          >
            {existingGroup
              ? tClean('group_edit_title')
              : tClean('group_create_title')}
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close group editor"
            className="text-[22px] leading-none text-[#667085] dark:text-[#94A3B8] hover:text-[#182230] dark:hover:text-[#F1F5F9] px-1 cursor-pointer"
          >
            ×
          </button>
        </div>

        <form onSubmit={handleSubmit} className="flex flex-col flex-1 min-h-0">
          <div className="flex-1 overflow-y-auto px-6 py-5 space-y-4">
            <div>
              <label
                htmlFor="group-name-input"
                className="block text-[12px] font-semibold text-[#344054] dark:text-[#E2E8F0] mb-1.5"
              >
                {tClean('group_name_label')}
              </label>
              <input
                id="group-name-input"
                type="text"
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder={tClean('group_name_placeholder')}
                className="w-full h-10 px-3 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[14px] text-[#182230] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
              />
            </div>

            <div className="space-y-2.5">
              <div className="text-[12px] font-semibold text-[#344054] dark:text-[#E2E8F0]">
                {tClean('group_members_label')}
              </div>

              <div className="flex flex-wrap gap-2">
                <select
                  aria-label="Add tracked application to group"
                  value={selectedApp}
                  onChange={(e) => setSelectedApp(e.target.value)}
                  className="flex-1 min-w-[180px] h-9 px-3 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[13px] text-[#182230] dark:text-[#F1F5F9]"
                >
                  <option value="">{tClean('dropdown_placeholder')}</option>
                  {trackedApps.map((a) => (
                    <option key={a} value={a}>
                      {getDisplayAppTitle(a)} ({a})
                    </option>
                  ))}
                </select>
                <button
                  type="button"
                  onClick={() => addMemberApp(selectedApp)}
                  className="px-3.5 h-9 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] cursor-pointer"
                >
                  {tClean('scheduler_add_app')}
                </button>
                <input
                  ref={fileInputRef}
                  type="file"
                  accept=".exe,.app,.bin,.sh"
                  className="hidden"
                  onChange={handleBrowse}
                />
                <button
                  type="button"
                  onClick={() => fileInputRef.current?.click()}
                  className="px-3 h-9 rounded-[8px] bg-white dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] cursor-pointer"
                >
                  {tClean('scheduler_browse_exe')}
                </button>
              </div>

              <div className="flex gap-2">
                <input
                  type="text"
                  value={customExe}
                  onChange={(e) => setCustomExe(e.target.value)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter') {
                      e.preventDefault();
                      addMemberApp(customExe);
                      setCustomExe('');
                    }
                  }}
                  placeholder="e.g. msedge.exe"
                  className="flex-1 h-8 px-3 rounded-[7px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[12px] text-[#182230] dark:text-[#F1F5F9]"
                />
                <button
                  type="button"
                  onClick={() => {
                    addMemberApp(customExe);
                    setCustomExe('');
                  }}
                  className="px-3 h-8 rounded-[7px] bg-white dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] cursor-pointer"
                >
                  + .exe
                </button>
              </div>

              {members.length === 0 ? (
                <div className="py-4 px-3 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-dashed border-[#D0D5DD] dark:border-[#334155] text-center text-[12px] text-[#667085] dark:text-[#94A3B8]">
                  {tClean('group_error_members')}
                </div>
              ) : (
                <div className="space-y-2 pt-1">
                  {members.map((m) => {
                    const rule = findMemberRule(memberRules, m);
                    const isMemberExpanded =
                      expandedMember !== null &&
                      normalizeAppKey(expandedMember) === normalizeAppKey(m);
                    const activeKwCount =
                      rule.enabled && rule.keywords.length > 0
                        ? rule.keywords.length
                        : 0;
                    const activeExcCount =
                      rule.enabled && (rule.exclude_keywords?.length || 0) > 0
                        ? rule.exclude_keywords!.length
                        : 0;

                    return (
                      <div
                        key={m}
                        className="rounded-[9px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] px-3 py-2.5"
                      >
                        <div className="flex items-center justify-between gap-2">
                          <div className="flex items-center gap-2 min-w-0">
                            <span className="text-[13px] font-semibold text-[#182230] dark:text-[#F1F5F9] truncate">
                              {m}
                            </span>
                            {(activeKwCount > 0 || activeExcCount > 0) && (
                              <span className="px-2 py-0.5 rounded-full bg-[#ECFDF3] dark:bg-[#064E3B] text-[#16865C] dark:text-[#34D399] text-[11px] font-semibold shrink-0">
                                {[
                                  activeKwCount > 0
                                    ? tClean('group_member_rule_summary', {
                                        count: activeKwCount,
                                      })
                                    : '',
                                  activeExcCount > 0 ? `${activeExcCount} exc` : '',
                                ]
                                  .filter(Boolean)
                                  .join(' · ')}
                              </span>
                            )}
                          </div>

                          <div className="flex items-center gap-1.5 shrink-0">
                            <button
                              type="button"
                              aria-expanded={isMemberExpanded}
                              aria-label={`${tClean('group_member_keywords_btn')} ${m}`}
                              onClick={() =>
                                setExpandedMember(isMemberExpanded ? null : m)
                              }
                              className={`px-2.5 h-7 rounded-[6px] text-[11px] font-semibold border cursor-pointer transition-colors ${
                                isMemberExpanded || rule.enabled
                                  ? 'bg-[#EFF6FF] dark:bg-[#1E3A8A]/50 border-[#BFD3FF] dark:border-[#3B82F6]/50 text-[#2563EB] dark:text-[#93C5FD]'
                                  : 'bg-white dark:bg-[#1E293B] border-[#E4E7EC] dark:border-[#334155] text-[#344054] dark:text-[#CBD5E1]'
                              }`}
                            >
                              {tClean('group_member_keywords_btn')}
                            </button>
                            <button
                              type="button"
                              aria-label={`Remove ${m} from group`}
                              onClick={() => removeMemberApp(m)}
                              className="w-7 h-7 rounded-[6px] text-[#667085] hover:text-[#D92D20] hover:bg-[#FEF3F2] dark:hover:bg-[#450A0A] text-[15px] font-bold cursor-pointer"
                            >
                              ×
                            </button>
                          </div>
                        </div>

                        {isMemberExpanded && (
                          <div className="mt-3 pt-3 border-t border-[#E4E7EC] dark:border-[#334155] space-y-2.5">
                            <label className="inline-flex items-center gap-2 cursor-pointer">
                              <input
                                type="checkbox"
                                checked={rule.enabled}
                                onChange={(e) =>
                                  updateMemberRule(m, (cur) => ({
                                    ...cur,
                                    enabled: e.target.checked,
                                  }))
                                }
                                className="w-4 h-4 rounded accent-[#2563EB] cursor-pointer"
                              />
                              <span className="text-[12px] font-medium text-[#344054] dark:text-[#E2E8F0]">
                                {tClean('keyword_modal_enable')}
                              </span>
                            </label>

                            <div className="flex gap-2">
                              <input
                                type="text"
                                aria-label={`${m} keyword input`}
                                value={keywordInputs[m] || ''}
                                onChange={(e) =>
                                  setKeywordInputs((prev) => ({
                                    ...prev,
                                    [m]: e.target.value,
                                  }))
                                }
                                onKeyDown={(e) => {
                                  if (e.key === 'Enter') {
                                    e.preventDefault();
                                    handleAddMemberKeyword(m);
                                  }
                                }}
                                placeholder={tClean('keyword_modal_placeholder')}
                                className="flex-1 h-8 px-2.5 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[12px] text-[#182230] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                              />
                              <button
                                type="button"
                                aria-label={`Add keyword for ${m}`}
                                onClick={() => handleAddMemberKeyword(m)}
                                className="px-3 h-8 rounded-[7px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white text-[12px] font-semibold cursor-pointer"
                              >
                                {tClean('keyword_modal_add')}
                              </button>
                            </div>

                            {rule.keywords.length > 0 && (
                              <div className="flex flex-wrap gap-1.5">
                                {rule.keywords.map((kw, idx) => (
                                  <span
                                    key={`${kw}-${idx}`}
                                    className="inline-flex items-center gap-1.5 px-2.5 h-6 rounded-full bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[11px] font-medium text-[#344054] dark:text-[#E2E8F0]"
                                  >
                                    <span>{kw}</span>
                                    <button
                                      type="button"
                                      aria-label={`Remove ${kw} from ${m}`}
                                      onClick={() =>
                                        updateMemberRule(m, (cur) => ({
                                          ...cur,
                                          keywords: cur.keywords.filter((_, i) => i !== idx),
                                        }))
                                      }
                                      className="text-[#667085] hover:text-[#D92D20] cursor-pointer"
                                    >
                                      ×
                                    </button>
                                  </span>
                                ))}
                              </div>
                            )}

                            {/* Exception Keywords (Always Ignore) */}
                            <div className="space-y-1.5 pt-1 border-t border-[#E4E7EC] dark:border-[#334155]">
                              <div
                                className="text-[11px] font-semibold text-[#344054] dark:text-[#CBD5E1]"
                                title={tClean('tooltip_rule_exclude_keywords')}
                              >
                                {tClean('keyword_modal_exclude_label')}
                              </div>
                              <div className="flex gap-2">
                                <input
                                  type="text"
                                  aria-label={`${m} exception keyword input`}
                                  value={excludeKeywordInputs[m] || ''}
                                  onChange={(e) =>
                                    setExcludeKeywordInputs((prev) => ({
                                      ...prev,
                                      [m]: e.target.value,
                                    }))
                                  }
                                  onKeyDown={(e) => {
                                    if (e.key === 'Enter') {
                                      e.preventDefault();
                                      handleAddMemberExcludeKeyword(m);
                                    }
                                  }}
                                  placeholder={tClean('keyword_modal_exclude_placeholder')}
                                  className="flex-1 h-8 px-2.5 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] text-[12px] text-[#182230] dark:text-[#F1F5F9] focus:outline-none focus:border-[#2563EB]"
                                />
                                <button
                                  type="button"
                                  aria-label={`Add exception keyword for ${m}`}
                                  onClick={() => handleAddMemberExcludeKeyword(m)}
                                  className="px-3 h-8 rounded-[7px] bg-white dark:bg-[#1E293B] border border-[#BFD3FF] dark:border-[#3B82F6]/50 hover:bg-[#EFF6FF] dark:hover:bg-[#1E3A8A]/40 text-[#2563EB] dark:text-[#93C5FD] text-[12px] font-semibold shrink-0 cursor-pointer"
                                >
                                  {tClean('keyword_modal_exclude_add')}
                                </button>
                              </div>
                              {(rule.exclude_keywords?.length || 0) > 0 && (
                                <div className="flex flex-wrap gap-1.5">
                                  {(rule.exclude_keywords || []).map((kw, idx) => (
                                    <span
                                      key={`exc-${kw}-${idx}`}
                                      className="inline-flex items-center gap-1.5 px-2.5 h-6 rounded-full bg-[#FFFAEB] dark:bg-[#451A03]/70 border border-[#F59E0B]/60 dark:border-[#D97706] text-[11px] font-medium text-[#B45309] dark:text-[#FDE68A]"
                                    >
                                      <span>{kw}</span>
                                      <button
                                        type="button"
                                        aria-label={`Remove excluded keyword ${kw} from ${m}`}
                                        onClick={() =>
                                          updateMemberRule(m, (cur) => ({
                                            ...cur,
                                            exclude_keywords: (cur.exclude_keywords || []).filter(
                                              (_, i) => i !== idx
                                            ),
                                          }))
                                        }
                                        className="text-[#B45309] dark:text-[#FDE68A] hover:text-[#D92D20] cursor-pointer"
                                      >
                                        ×
                                      </button>
                                    </span>
                                  ))}
                                </div>
                              )}
                            </div>

                            <div className="flex flex-wrap items-center gap-4 text-[11px]">
                              <label className="inline-flex items-center gap-1.5 cursor-pointer">
                                <input
                                  type="checkbox"
                                  checked={Boolean(rule.reverse_keywords)}
                                  onChange={(e) =>
                                    updateMemberRule(m, (cur) => ({
                                      ...cur,
                                      reverse_keywords: e.target.checked,
                                    }))
                                  }
                                  className="w-3.5 h-3.5 rounded accent-[#2563EB]"
                                />
                                <span className="text-[#344054] dark:text-[#CBD5E1]">
                                  {tClean('keyword_modal_reverse')}
                                </span>
                              </label>
                              <label className="inline-flex items-center gap-1.5 cursor-pointer">
                                <input
                                  type="checkbox"
                                  checked={rule.case_sensitive}
                                  onChange={(e) =>
                                    updateMemberRule(m, (cur) => ({
                                      ...cur,
                                      case_sensitive: e.target.checked,
                                    }))
                                  }
                                  className="w-3.5 h-3.5 rounded accent-[#2563EB]"
                                />
                                <span className="text-[#344054] dark:text-[#CBD5E1]">
                                  {tClean('keyword_modal_case_sensitive')}
                                </span>
                              </label>
                            </div>

                            <div className="flex flex-wrap gap-4 text-[11px]">
                              <label className="inline-flex items-center gap-1.5 cursor-pointer">
                                <input
                                  type="radio"
                                  name={`memberBlockMode-${normalizeAppKey(m)}`}
                                  checked={rule.block_mode === 'full_app'}
                                  onChange={() =>
                                    updateMemberRule(m, (cur) => ({
                                      ...cur,
                                      block_mode: 'full_app',
                                    }))
                                  }
                                  className="w-3.5 h-3.5 accent-[#2563EB]"
                                />
                                <span className="text-[#344054] dark:text-[#CBD5E1]">
                                  {tClean('keyword_modal_block_all')}
                                </span>
                              </label>
                              <label className="inline-flex items-center gap-1.5 cursor-pointer">
                                <input
                                  type="radio"
                                  name={`memberBlockMode-${normalizeAppKey(m)}`}
                                  checked={rule.block_mode === 'keyword_only'}
                                  onChange={() =>
                                    updateMemberRule(m, (cur) => ({
                                      ...cur,
                                      block_mode: 'keyword_only',
                                    }))
                                  }
                                  className="w-3.5 h-3.5 accent-[#2563EB]"
                                />
                                <span className="text-[#344054] dark:text-[#CBD5E1]">
                                  {tClean('keyword_modal_block_kw')}
                                </span>
                              </label>
                            </div>
                          </div>
                        )}
                      </div>
                    );
                  })}
                </div>
              )}
            </div>
          </div>

          <div className="px-6 py-3.5 border-t border-[#E4E7EC] dark:border-[#334155] bg-white dark:bg-[#1E293B] flex items-center justify-between gap-2 shrink-0">
            <div>
              {existingGroup && onDelete && (
                <button
                  type="button"
                  onClick={() => {
                    onDelete(existingGroup.id);
                    onClose();
                  }}
                  className="px-4 h-9 rounded-[8px] bg-[#D92D20] hover:bg-[#B91C1C] text-white font-semibold text-[12px] cursor-pointer"
                >
                  {tClean('group_delete_btn')}
                </button>
              )}
            </div>
            <div className="flex items-center gap-2">
              <button
                type="button"
                onClick={onClose}
                className="px-5 h-9 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] cursor-pointer"
              >
                {tClean('scheduler_cancel')}
              </button>
              <button
                type="submit"
                className="px-6 h-9 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] cursor-pointer"
              >
                {tClean('group_save_btn')}
              </button>
            </div>
          </div>
        </form>
      </div>
    </div>
  );
};

