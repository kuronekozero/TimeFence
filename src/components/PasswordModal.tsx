import React, { useEffect, useState } from 'react';

interface PasswordModalProps {
  isOpen: boolean;
  title: string;
  prompt: string;
  allowCancel?: boolean;
  errorMessage?: string | null;
  onSubmit: (password: string) => void;
  onCancel?: () => void;
  tClean: (key: string, params?: Record<string, string | number>) => string;
}

export const PasswordModal: React.FC<PasswordModalProps> = ({
  isOpen,
  title,
  prompt,
  allowCancel = true,
  errorMessage,
  onSubmit,
  onCancel,
  tClean,
}) => {
  const [password, setPassword] = useState('');
  const [visible, setVisible] = useState(false);

  useEffect(() => {
    if (!isOpen) {
      setPassword('');
      setVisible(false);
    }
  }, [isOpen]);

  if (!isOpen) return null;

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    onSubmit(password);
    setPassword('');
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-[#172033]/50 backdrop-blur-[2px] p-4">
      <div className="w-full max-w-[460px] bg-white dark:bg-[#1E293B] border border-[#D0D5DD] dark:border-[#334155] rounded-[12px] shadow-2xl p-6">
        <div className="flex items-center gap-3 mb-4">
          <img
            src="/logo/timefence_logo.png"
            alt="TimeFence"
            className="w-[36px] h-[36px] rounded-[9px] shrink-0 object-contain"
          />
          <h2 className="text-[18px] font-bold text-[#182230] dark:text-[#F1F5F9]">
            {title || tClean('unlock_title')}
          </h2>
        </div>

        <p className="text-[13px] text-[#667085] dark:text-[#94A3B8] mb-5">
          {prompt || tClean('unlock_body')}
        </p>

        <form onSubmit={handleSubmit}>
          <label className="block text-[10px] font-bold uppercase tracking-[0.8px] text-[#667085] dark:text-[#94A3B8] mb-1.5">
            {tClean('unlock_password')}
          </label>
          <div className="bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] rounded-[8px] px-3.5 h-[42px] mb-4 flex items-center gap-2 focus-within:border-[#2563EB]">
            <input
              type={visible ? 'text' : 'password'}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder={tClean('unlock_placeholder')}
              autoFocus
              className="flex-1 bg-transparent text-[#182230] dark:text-[#F1F5F9] placeholder-[#98A2B3] dark:placeholder-[#64748B] text-[14px] focus:outline-none"
            />
            <button
              type="button"
              onClick={() => setVisible((v) => !v)}
              className="text-[#667085] dark:text-[#94A3B8] hover:text-[#182230] dark:hover:text-[#F1F5F9] text-[13px] font-semibold cursor-pointer"
            >
              {visible ? tClean('password_hide') : tClean('password_show')}
            </button>
          </div>

          {errorMessage && (
            <div className="mb-4 text-[12px] text-[#D92D20] dark:text-[#FCA5A5] font-medium">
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
                className="px-6 h-9 rounded-[8px] bg-[#F8FAFC] dark:bg-[#0F172A] border border-[#E4E7EC] dark:border-[#334155] hover:bg-[#EEF2F6] dark:hover:bg-[#334155] text-[#344054] dark:text-[#E2E8F0] font-semibold text-[12px] transition-colors cursor-pointer"
              >
                {tClean('unlock_cancel')}
              </button>
            )}
            <button
              type="submit"
              className="px-7 h-9 rounded-[8px] bg-[#2563EB] hover:bg-[#1D4ED8] text-white font-semibold text-[12px] transition-colors cursor-pointer"
            >
              {tClean('unlock_continue')}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
};
