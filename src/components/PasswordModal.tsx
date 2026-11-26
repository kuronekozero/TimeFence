import React, { useState } from 'react';

type TranslateFn = (
  key: string,
  fallback?: string,
  params?: Record<string, string | number>
) => string;

interface PasswordModalProps {
  isOpen: boolean;
  title: string;
  prompt: string;
  allowCancel?: boolean;
  errorMessage?: string | null;
  onSubmit: (password: string) => void;
  onCancel?: () => void;
  tc: TranslateFn;
}

export const PasswordModal: React.FC<PasswordModalProps> = ({
  isOpen,
  title,
  prompt,
  allowCancel = true,
  errorMessage,
  onSubmit,
  onCancel,
  tc,
}) => {
  const [password, setPassword] = useState('');
  const [visible, setVisible] = useState(false);

  if (!isOpen) return null;

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    onSubmit(password);
    setPassword('');
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-[#172033]/40 backdrop-blur-[2px] p-4">
      <div className="w-full max-w-[460px] bg-white border border-[#D0D5DD] rounded-[12px] shadow-2xl p-6">
        <div className="flex items-center gap-3 mb-4">
          <div className="w-[34px] h-[34px] rounded-[9px] bg-[#EFF6FF] text-[#2563EB] text-[17px] font-bold flex items-center justify-center shrink-0">
            A
          </div>
          <h2 className="text-[18px] font-bold text-[#182230]">
            {title || tc('unlock_title_default', 'Unlock ActivityBlocker')}
          </h2>
        </div>

        <p className="text-[13px] text-[#667085] mb-5">
          {prompt || tc('unlock_prompt_launch', 'Enter your password to continue.')}
        </p>

        <form onSubmit={handleSubmit}>
          <label className="block text-[10px] font-bold uppercase tracking-[0.8px] text-[#667085] mb-1.5">
            {tc('unlock_password_eyebrow', 'PASSWORD')}
          </label>
          <div className="bg-[#F8FAFC] border border-[#E4E7EC] rounded-[8px] px-3.5 h-[42px] mb-4 flex items-center gap-2 focus-within:border-[#2563EB]">
            <input
              type={visible ? 'text' : 'password'}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="••••••••••••"
              autoFocus
              className="flex-1 bg-transparent text-[#182230] placeholder-[#98A2B3] text-[14px] focus:outline-none"
            />
            <button
              type="button"
              onClick={() => setVisible((v) => !v)}
              className="text-[#667085] hover:text-[#182230] text-[13px] font-semibold cursor-pointer"
            >
              {visible
                ? tc('hide_button', 'Hide')
                : tc('show_button', 'Show')}
            </button>
          </div>

          {errorMessage && (
            <div className="mb-4 text-[12px] text-[#D92D20] font-medium">
              {errorMessage}
            </div>
          )}

          <div className="flex items-center justify-end gap-2.5 pt-1">
            {allowCancel && (
              <button
                type="button"
                onClick={() => {
                  setPassword('');
                  onCancel?.();
                }}
                className="px-6 h-9 rounded-[8px] bg-[#F8FAFC] border border-[#E4E7EC] hover:bg-[#EEF2F6] text-[#344054] font-semibold text-[12px] transition-colors cursor-pointer"
              >
                {tc('cancel_button', 'Cancel')}
              </button>
            )}
            <button
              type="submit"
              className="px-7 h-9 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {tc('unlock_continue_button', 'Continue')}
            </button>
          </div>
        </form>

        <div className="mt-5 text-[11px] text-[#98A2B3]">
          {tc('unlock_footer_note', 'Used for app unlock and password verification.')}
        </div>
      </div>
    </div>
  );
};
