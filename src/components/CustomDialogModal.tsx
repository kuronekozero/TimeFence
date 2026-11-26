import React from 'react';
import type { DialogRequest } from '../types';

type TranslateFn = (
  key: string,
  fallback?: string,
  params?: Record<string, string | number>
) => string;

interface CustomDialogModalProps {
  dialog: DialogRequest | null;
  onClose: () => void;
  tc: TranslateFn;
}

export const CustomDialogModal: React.FC<CustomDialogModalProps> = ({
  dialog,
  onClose,
  tc,
}) => {
  if (!dialog) return null;

  const badgeStyles =
    dialog.type === 'error'
      ? 'bg-[#FEF3F2] text-[#D92D20]'
      : dialog.type === 'warning' || dialog.type === 'confirm'
        ? 'bg-[#FFFAEB] text-[#B7791F]'
        : 'bg-[#EFF6FF] text-[#2563EB]';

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
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-[#172033]/35 backdrop-blur-[2px] p-4">
      <div className="w-full max-w-[500px] bg-white border border-[#D0D5DD] rounded-[12px] shadow-2xl p-6">
        <div className="flex items-center gap-3 mb-4">
          <div
            className={`w-[34px] h-[34px] rounded-full flex items-center justify-center text-[17px] font-bold shrink-0 ${badgeStyles}`}
          >
            {badgeSymbol}
          </div>
          <h3 className="text-[18px] font-bold text-[#182230]">{dialog.title}</h3>
        </div>

        <p className="text-[13px] text-[#667085] whitespace-pre-line leading-relaxed mb-5">
          {dialog.message}
        </p>

        <div className="pt-4 border-t border-[#E4E7EC] flex flex-wrap items-center justify-end gap-2.5">
          {(dialog.type === 'confirm' || dialog.cancelLabel) && (
            <button
              type="button"
              onClick={handleCancel}
              className="px-4 h-9 rounded-[8px] bg-[#F8FAFC] border border-[#E4E7EC] hover:bg-[#EEF2F6] text-[#344054] font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {dialog.cancelLabel || tc('cancel_button', 'Cancel')}
            </button>
          )}

          {dialog.secondaryLabel && (
            <button
              type="button"
              onClick={handleSecondary}
              className="px-4 h-9 rounded-[8px] bg-white border border-[#E4E7EC] hover:bg-[#FEF3F2] hover:text-[#D92D20] text-[#667085] font-semibold text-[12px] transition-colors cursor-pointer"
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
