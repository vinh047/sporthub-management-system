import { useState } from 'react';
import type { ChangeEvent, FormEvent } from 'react';
import { Link, Navigate, useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import { KeyRound, LoaderCircle, Lock, Phone, UserPlus, UserRound, CalendarDays } from 'lucide-react';
import { authApi } from '../../api/authApi';
import { getErrorMessage } from '../../api/errors';
import AuthShell from '../../components/AuthShell';
import FormField from '../../components/FormField';
import { useAuthStore } from '../../store/authStore';
import { homePathFor } from '../../utils/roleHome';
import { saveSession } from '../../utils/session';
import {
  firstError,
  hasErrors,
  normalizePhone,
  required,
  todayIso,
  validateConfirmPassword,
  validatePassword,
  validatePhone,
} from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';

type RegisterField = 'fullName' | 'phoneNumber' | 'password' | 'confirmPassword' | 'dateOfBirth';

function validateRegister(form: Record<RegisterField, string>): FieldErrors<RegisterField> {
  const fullName = form.fullName.trim();

  return {
    fullName: firstError(
      required(form.fullName, 'họ và tên'),
      fullName.length < 2 || fullName.length > 100 ? 'Họ tên phải từ 2 đến 100 ký tự.' : undefined,
      /\d/.test(fullName) ? 'Họ tên không được chứa chữ số.' : undefined,
    ),
    phoneNumber: validatePhone(form.phoneNumber),
    password: validatePassword(form.password),
    confirmPassword: validateConfirmPassword(form.password, form.confirmPassword),
    dateOfBirth:
      form.dateOfBirth && form.dateOfBirth > todayIso()
        ? 'Ngày sinh không được lớn hơn ngày hiện tại.'
        : form.dateOfBirth && form.dateOfBirth < '1900-01-01'
          ? 'Ngày sinh không hợp lệ.'
          : undefined,
  };
}

export default function RegisterPage() {
  const navigate = useNavigate();
  const { isAuthenticated, user } = useAuthStore();

  const [form, setForm] = useState({
    fullName: '',
    phoneNumber: '',
    password: '',
    confirmPassword: '',
    dateOfBirth: '',
  });

  const [submitting, setSubmitting] = useState(false);
  const [errors, setErrors] = useState<FieldErrors<RegisterField>>({});

  if (isAuthenticated && user) {
    return <Navigate to={homePathFor(user.role)} replace />;
  }

  const update = (field: RegisterField) => (e: ChangeEvent<HTMLInputElement>) => {
    const nextForm = { ...form, [field]: e.target.value };
    const nextErrors = validateRegister(nextForm);
    setForm(nextForm);
    setErrors((prev) => ({
      ...prev,
      [field]: nextErrors[field],
      ...(field === 'password' && nextForm.confirmPassword
        ? { confirmPassword: nextErrors.confirmPassword }
        : {}),
    }));
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();

    if (submitting) return;

    const nextErrors = validateRegister(form);
    setErrors(nextErrors);
    if (hasErrors(nextErrors)) return;

    setSubmitting(true);

    try {
      const res = await authApi.register({
        ...form,
        fullName: form.fullName.trim().replace(/\s+/g, ' '),
        phoneNumber: normalizePhone(form.phoneNumber),
        dateOfBirth: form.dateOfBirth || null,
      });

      if (!res.data) {
        throw new Error('Không nhận được dữ liệu đăng ký.');
      }

      toast.success('Đăng ký thành công!');
      navigate(saveSession(res.data), { replace: true });
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <AuthShell title="Tạo tài khoản" subtitle="Nhận ngay 100 điểm uy tín và hạng thành viên Đồng">
      <form onSubmit={handleSubmit} noValidate className="space-y-4">
        <FormField
          label="Họ và tên"
          icon={UserRound}
          placeholder="VD: Nguyễn Văn A"
          value={form.fullName}
          onChange={update('fullName')}
          error={errors.fullName}
          autoComplete="name"
          maxLength={100}
          required
        />

        <FormField
          label="Số điện thoại"
          icon={Phone}
          placeholder="VD: 0912345678"
          inputMode="tel"
          value={form.phoneNumber}
          onChange={update('phoneNumber')}
          error={errors.phoneNumber}
          autoComplete="tel"
          maxLength={15}
          required
        />

        <div>
          <label htmlFor="dateOfBirth" className="mb-1.5 block text-sm font-medium text-gray-700">
            Ngày sinh
          </label>

          <div className="relative">
            <CalendarDays
              size={18}
              className="absolute left-3 top-1/2 -translate-y-1/2 text-gray-400 pointer-events-none"
            />

            <input
              id="dateOfBirth"
              type="date"
              value={form.dateOfBirth}
              onChange={update('dateOfBirth')}
              min="1900-01-01"
              max={todayIso()}
              aria-invalid={errors.dateOfBirth ? true : undefined}
              aria-describedby="dateOfBirth-description"
              className={`w-full rounded-xl border bg-white py-3 pl-10 pr-3 text-base text-gray-700 ${errors.dateOfBirth ? 'border-red-500' : 'border-gray-200'} outline-none transition focus:border-red-500 focus:ring-2 focus:ring-red-500/20`}
            />
          </div>

          <p
            id="dateOfBirth-description"
            role={errors.dateOfBirth ? 'alert' : undefined}
            className={`mt-1 text-xs ${errors.dateOfBirth ? 'text-red-600' : 'text-gray-500'}`}
          >
            {errors.dateOfBirth ?? 'Không bắt buộc. Khai báo ngày sinh để nhận voucher sinh nhật từ SportHub.'}
          </p>
        </div>

        <FormField
          label="Mật khẩu"
          icon={Lock}
          type="password"
          placeholder="Ít nhất 8 ký tự, có hoa, thường, số"
          autoComplete="new-password"
          value={form.password}
          onChange={update('password')}
          error={errors.password}
          maxLength={100}
          required
        />

        <FormField
          label="Nhập lại mật khẩu"
          icon={KeyRound}
          type="password"
          placeholder="Nhập lại mật khẩu"
          autoComplete="new-password"
          value={form.confirmPassword}
          onChange={update('confirmPassword')}
          error={errors.confirmPassword}
          maxLength={100}
          required
        />

        <button
          type="submit"
          disabled={submitting}
          className="w-full flex items-center justify-center gap-2 rounded-xl bg-gradient-to-r from-red-700 to-red-600 py-3.5 font-semibold text-white shadow-lg shadow-red-600/25 transition hover:from-red-800 hover:to-red-700 disabled:opacity-60"
        >
          {submitting ? <LoaderCircle size={18} className="animate-spin" /> : <UserPlus size={18} />}
          {submitting ? 'Đang tạo tài khoản...' : 'Đăng ký'}
        </button>

        <p className="text-center text-sm text-gray-500">
          Đã có tài khoản?{' '}
          <Link to="/login" className="font-semibold text-red-700 hover:text-red-800">
            Đăng nhập
          </Link>
        </p>
      </form>
    </AuthShell>
  );
}
