import { useId, useState } from 'react';
import type { InputHTMLAttributes } from 'react';
import type { LucideIcon } from 'lucide-react';
import { Eye, EyeOff } from 'lucide-react';

type Props = InputHTMLAttributes<HTMLInputElement> & {
  label: string;
  icon: LucideIcon;
  /** Lỗi kiểm tra dữ liệu, hiện ngay dưới ô */
  error?: string;
  hint?: string;
};

/** Ô nhập có nhãn và icon; ô mật khẩu có nút hiện/ẩn */
export default function FormField({ label, icon: Icon, type = 'text', error, hint, id, ...rest }: Props) {
  const [show, setShow] = useState(false);
  const generatedId = useId();
  const inputId = id ?? generatedId;
  const descriptionId = `${inputId}-description`;
  const description = error ?? hint;
  const isPassword = type === 'password';

  return (
    <div>
      <label htmlFor={inputId} className="mb-1.5 block text-sm font-medium text-gray-700">
        {label}
      </label>
      <span className="relative block">
        <Icon
          size={18}
          aria-hidden="true"
          className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-gray-400"
        />
        <input
          {...rest}
          id={inputId}
          type={isPassword && show ? 'text' : type}
          aria-invalid={error ? true : undefined}
          aria-describedby={description ? descriptionId : undefined}
          className={`w-full rounded-xl border bg-white py-3 pl-11 pr-11 text-base text-gray-900 transition placeholder:text-gray-400 focus:outline-none focus:ring-4 ${
            error
              ? 'border-red-500 focus:border-red-600 focus:ring-red-600/10'
              : 'border-gray-200 focus:border-red-600 focus:ring-red-600/10'
          }`}
        />
        {isPassword && (
          <button
            type="button"
            onClick={() => setShow((v) => !v)}
            className="absolute right-1 top-1/2 flex h-10 w-10 -translate-y-1/2 items-center justify-center rounded-lg text-gray-400 hover:text-gray-600"
            aria-label={show ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
          >
            {show ? <EyeOff size={18} /> : <Eye size={18} />}
          </button>
        )}
      </span>
      {description && (
        <p
          id={descriptionId}
          role={error ? 'alert' : undefined}
          className={`mt-1.5 text-sm ${error ? 'text-red-600' : 'text-gray-500'}`}
        >
          {description}
        </p>
      )}
    </div>
  );
}
