import React from 'react';
import type { DialogRequest } from '../types';

interface CustomDialogModalProps {
  dialog: DialogRequest | null;
  onClose: () => void;
}

export const CustomDialogModal: React.FC<CustomDialogModalProps> = ({
  dialog,
  onClose,
}) => {
  if (!dialog) return null;

  const badgeStyles =
    dialog.type === 'error'
      ? 'bg-[#FEF3F2] dark:bg-[#450A0A] text-[#D92D20] dark:text-[#FCA5A5]'
      : dialog.type === 'warning' || dialog.type === 'confirm'
        ? 'bg-[#FFFAEB] dark:bg-[#451A03] text-[#B7791F] dark:text-[#FBBF24]'
        : 'bg-[#EFF6FF] dark:bg-[#1E3A8A]/60 text-[#2563EB] dark:text-[#93C5FD]';

  const badgeSymbol =
    dialog.type === 'error'
      ? '×'
      : dialog.type === 'warning' || dialog.type === 'confirm'
        ? '!'
        : 'i';

  const handleConfirm = () => {
    dialog.onConfirm?.();
    onClose();
  };

  const handleSecondary = () => {
    dialog.onSecondary?.();
    onClose();
  };

  const handleCancel = () => {
    dialog.onCancel?.();
    onClose();
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-[#172033]/50 backdrop-blur-[2px] p-4">
      <div className="w-full max-w-[500px] bg-white dark:bg-[#1E293B] border border-[#D0D5DD] dark:border-[#334155] rounded-[12px] shadow-2xl p-6">
        <div className="flex items-center gap-3 mb-4">
          <div
            className={`w-[34px] h-[34px] rounded-full flex items-center justify-center text-[17px] font-bold shrink-0 ${badgeStyles}`}
          >
            {badgeSymbol}
          </div>
          <h3 className="text-[18px] font-bold text-[#182230] dark:text-[#F1F5F9]">
            {dialog.title}
          </h3>
        </div>

        <p className="text-[13px] text-[#667085] dark:text-[#CBD5E1] whitespace-pre-line leading-relaxed mb-5">
          {dialog.message}
        </p>

        <div className="pt-4 border-t border-[#E4E7EC] dark:border-[#334155] flex flex-wrap items-center justify-end gap-2.5">
          {(dialog.type === 'confirm' || dialog.cancelLabel) && (
            <button
              type="button"
              onClick={handleCancel}
              className="px-4 h-9 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {dialog.cancelLabel || 'Cancel'}
            </button>
          )}

          {dialog.secondaryLabel && (
            <button
              type="button"
              onClick={handleSecondary}
              className="px-4 h-9 rounded-[8px] bg-white dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#FEF3F2] dark:hover:bg-[#450A0A] hover:text-[#D92D20] text-[#667085] dark:text-[#CBD5E1] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {dialog.secondaryLabel}
            </button>
          )}

          <button
            type="button"
            onClick={handleConfirm}
            className="px-6 h-9 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] transition-colors cursor-pointer"
          >
            {dialog.confirmLabel || 'OK'}
          </button>
        </div>
      </div>
    </div>
  );
};
