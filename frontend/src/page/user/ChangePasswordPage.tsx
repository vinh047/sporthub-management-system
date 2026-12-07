import { useState, type FormEvent } from 'react';
import { KeyRound, Lock, LockKeyhole, Save } from 'lucide-react';
import toast from 'react-hot-toast';
import { authApi } from '../../api/authApi';
import { getErrorMessage } from '../../api/errors';
import FormField from '../../components/FormField';
import { hasErrors, validateConfirmPassword, validatePassword } from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';

type Field = 'currentPassword' | 'newPassword' | 'confirmNewPassword';

const EMPTY_FORM: Record<Field, string> = { currentPassword: '', newPassword: '', confirmNewPassword: '' };

function validate(form: Record<Field, string>): FieldErrors<Field> {
  return {
    currentPassword: form.currentPassword ? undefined : 'Vui lòng nhập mật khẩu hiện tại.',
    newPassword:
      validatePassword(form.newPassword) ??
      (form.newPassword === form.currentPassword ? 'Mật khẩu mới phải khác mật khẩu hiện tại.' : undefined),
    confirmNewPassword: validateConfirmPassword(form.newPassword, form.confirmNewPassword),
  };
}

export default function ChangePasswordPage() {
  const [form, setForm] = useState(EMPTY_FORM);
  const [errors, setErrors] = useState<FieldErrors<Field>>({});
  const [loading, setLoading] = useState(false);

  const update = (field: Field) => (value: string) => {
    setForm((prev) => ({ ...prev, [field]: value }));
    if (errors[field]) setErrors((prev) => ({ ...prev, [field]: undefined }));
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (loading) return;

    const nextErrors = validate(form);
    setErrors(nextErrors);
    if (hasErrors(nextErrors)) return;

    setLoading(true);
    try {
      const response = await authApi.changePassword(form);

      if (!response.success) {
        toast.error(response.message || 'Đổi mật khẩu thất bại.');
        return;
      }

      toast.success('Đổi mật khẩu thành công!');
      setForm(EMPTY_FORM);
    } catch (error) {
      toast.error(getErrorMessage(error, 'Không thể đổi mật khẩu.'));
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <div>
        <p className="text-sm font-medium uppercase text-red-600">Bảo mật tài khoản</p>
        <h1 className="mt-1 text-2xl font-bold text-gray-900">Đổi mật khẩu</h1>
        <p className="mt-2 text-sm text-gray-500">Thay đổi mật khẩu để bảo vệ tài khoản của bạn.</p>
      </div>

      <section className="rounded-2xl border border-gray-200 bg-white p-4 shadow-sm sm:p-6">
        <div className="flex items-center gap-4 border-b border-gray-100 pb-5">
          <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-2xl bg-red-50 text-red-600 sm:h-14 sm:w-14">
            <LockKeyhole size={26} aria-hidden="true" />
          </div>
          <div className="min-w-0">
            <h2 className="font-bold text-gray-900">Thay đổi mật khẩu</h2>
            <p className="text-sm text-gray-500">Nhập mật khẩu hiện tại và mật khẩu mới (ít nhất 8 ký tự, gồm chữ hoa, chữ thường và chữ số).</p>
          </div>
        </div>

        <form onSubmit={handleSubmit} noValidate className="mt-6 space-y-5">
          <FormField
            label="Mật khẩu hiện tại"
            icon={Lock}
            type="password"
            autoComplete="current-password"
            maxLength={100}
            value={form.currentPassword}
            onChange={(e) => update('currentPassword')(e.target.value)}
            error={errors.currentPassword}
          />
          <FormField
            label="Mật khẩu mới"
            icon={KeyRound}
            type="password"
            autoComplete="new-password"
            maxLength={100}
            value={form.newPassword}
            onChange={(e) => update('newPassword')(e.target.value)}
            error={errors.newPassword}
          />
          <FormField
            label="Xác nhận mật khẩu mới"
            icon={KeyRound}
            type="password"
            autoComplete="new-password"
            maxLength={100}
            value={form.confirmNewPassword}
            onChange={(e) => update('confirmNewPassword')(e.target.value)}
            error={errors.confirmNewPassword}
          />

          <div className="flex justify-end border-t border-gray-100 pt-5">
            <button
              type="submit"
              disabled={loading}
              className="flex min-h-10 w-full items-center justify-center gap-2 rounded-xl bg-red-600 px-5 py-3 text-sm font-semibold text-white transition hover:bg-red-700 disabled:cursor-not-allowed disabled:opacity-50 sm:w-auto"
            >
              <Save size={17} aria-hidden="true" />
              {loading ? 'Đang cập nhật...' : 'Đổi mật khẩu'}
            </button>
          </div>
        </form>
      </section>
    </div>
  );
}
