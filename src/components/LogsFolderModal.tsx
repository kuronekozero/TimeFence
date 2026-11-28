import React, { useState } from 'react';
import { FolderOpen, FileText, AlertTriangle, Download, X } from 'lucide-react';

export interface DiagnosticLogFileInfo {
  name: string;
  size: number;
  updatedAt: string;
  isCrash: boolean;
  content: string;
}

interface LogsFolderModalProps {
  isOpen: boolean;
  directory: string;
  files: DiagnosticLogFileInfo[];
  onClose: () => void;
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

export const LogsFolderModal: React.FC<LogsFolderModalProps> = ({
  isOpen,
  directory,
  files,
  onClose,
  tClean,
}) => {
  const [selectedName, setSelectedName] = useState<string | null>(null);

  if (!isOpen) return null;

  const activeFile =
    files.find((f) => f.name === selectedName) ?? files[0] ?? null;

  const handleDownload = (file: DiagnosticLogFileInfo) => {
    const blob = new Blob([file.content], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = file.name;
    a.click();
    URL.revokeObjectURL(url);
  };

  return (
    <div
      className="fixed inset-0 z-50 bg-black/45 flex items-center justify-center p-4"
      role="dialog"
      aria-modal="true"
      aria-label={tClean('settings_logs_title')}
    >
      <div className="bg-white dark:bg-[#1E293B] border border-[#E4E7EC] dark:border-[#334155] rounded-[12px] w-full max-w-[740px] max-h-[85vh] flex flex-col shadow-xl overflow-hidden">
        <div className="px-5 py-4 border-b border-[#EEF1F5] dark:border-[#334155] flex items-center justify-between gap-3">
          <div className="flex items-center gap-2.5 min-w-0">
            <FolderOpen className="w-5 h-5 text-[#2563EB] dark:text-[#60A5FA] shrink-0" />
            <div className="min-w-0">
              <h2 className="text-[16px] font-bold text-[#182230] dark:text-[#F1F5F9] leading-tight">
                {tClean('settings_logs_title')}
              </h2>
              <p className="text-[11px] text-[#667085] dark:text-[#94A3B8] truncate mt-0.5">
                {directory}
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close"
            className="w-8 h-8 rounded-[8px] flex items-center justify-center text-[#667085] dark:text-[#94A3B8] hover:bg-[#F2F4F7] dark:hover:bg-[#334155] cursor-pointer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        <div className="flex-1 min-h-0 grid grid-cols-1 md:grid-cols-[240px_1fr] divide-y md:divide-y-0 md:divide-x divide-[#EEF1F5] dark:divide-[#334155]">
          <div className="p-3 overflow-y-auto space-y-1.5 bg-[#F8FAFC] dark:bg-[#0F172A]/50">
            {files.length === 0 ? (
              <div className="text-[12px] text-[#667085] dark:text-[#94A3B8] p-2">
                No diagnostic log files generated yet.
              </div>
            ) : (
              files.map((file) => {
                const isSelected = activeFile?.name === file.name;
                return (
                  <button
                    key={file.name}
                    type="button"
                    onClick={() => setSelectedName(file.name)}
                    className={`w-full text-left px-3 py-2 rounded-[8px] border transition-colors cursor-pointer flex items-start gap-2 ${
                      isSelected
                        ? 'bg-[#EFF6FF] dark:bg-[#172554] border-[#BFD3FF] dark:border-[#3B82F6]/50 text-[#1D4ED8] dark:text-[#93C5FD]'
                        : 'bg-white dark:bg-[#1E293B] border-[#E4E7EC] dark:border-[#334155] text-[#344054] dark:text-[#E2E8F0] hover:bg-[#F2F4F7] dark:hover:bg-[#334155]'
                    }`}
                  >
                    {file.isCrash ? (
                      <AlertTriangle className="w-4 h-4 text-[#D92D20] dark:text-[#F87171] shrink-0 mt-0.5" />
                    ) : (
                      <FileText className="w-4 h-4 text-[#667085] dark:text-[#94A3B8] shrink-0 mt-0.5" />
                    )}
                    <div className="min-w-0 flex-1">
                      <div className="text-[12px] font-semibold truncate">
                        {file.name}
                      </div>
                      <div className="text-[10px] text-[#667085] dark:text-[#94A3B8]">
                        {Math.max(1, Math.round(file.size / 1024))} KB
                      </div>
                    </div>
                  </button>
                );
              })
            )}
          </div>

          <div className="p-4 flex flex-col min-h-[260px] overflow-hidden">
            {activeFile ? (
              <>
                <div className="flex items-center justify-between gap-2 mb-2.5">
                  <span className="text-[12px] font-semibold text-[#182230] dark:text-[#F1F5F9] truncate">
                    {activeFile.name}
                  </span>
                  <button
                    type="button"
                    onClick={() => handleDownload(activeFile)}
                    className="inline-flex items-center gap-1.5 px-3 h-7 rounded-[6px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[11px] font-semibold text-[#344054] dark:text-[#E2E8F0] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] cursor-pointer"
                  >
                    <Download className="w-3.5 h-3.5" />
                    <span>Download</span>
                  </button>
                </div>
                <pre className="flex-1 overflow-auto p-3 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] text-[11px] leading-relaxed font-mono text-[#344054] dark:text-[#CBD5E1] whitespace-pre-wrap break-words">
                  {activeFile.content || '(empty)'}
                </pre>
              </>
            ) : (
              <div className="flex-1 flex items-center justify-center text-[12px] text-[#667085] dark:text-[#94A3B8]">
                Select a log file to inspect.
              </div>
            )}
          </div>
        </div>

        <div className="px-5 py-3 border-t border-[#EEF1F5] dark:border-[#334155] flex justify-end">
          <button
            type="button"
            onClick={onClose}
            className="px-5 h-8 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white text-[12px] font-semibold cursor-pointer"
          >
            OK
          </button>
        </div>
      </div>
    </div>
  );
};
