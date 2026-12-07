import { useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import { ArrowLeft, KeyRound, LoaderCircle, Lock, Phone } from 'lucide-react';

import { authApi } from '../../api/authApi';
import { getErrorMessage } from '../../api/errors';
import AuthShell from '../../components/AuthShell';
import FormField from '../../components/FormField';
import { normalizePhone, validateConfirmPassword, validatePassword, validatePhone } from '../../utils/validation';

export default function ForgotPasswordPage() {
  const navigate = useNavigate();

  const [phoneNumber, setPhoneNumber] = useState('');
  const [otp, setOtp] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmNewPassword, setConfirmNewPassword] = useState('');

  const [step, setStep] = useState<'phone' | 'otp'>('phone');
  const [submitting, setSubmitting] = useState(false);
  const [errors, setErrors] = useState<{ phone?: string; otp?: string; password?: string; confirm?: string }>({});

  const handleRequestOtp = async (e: FormEvent) => {
    e.preventDefault();

    if (submitting) return;
    const phone = normalizePhone(phoneNumber);
    const phoneError = validatePhone(phone);
    setErrors({ phone: phoneError });
    if (phoneError) return;

    setSubmitting(true);

    try {
      await authApi.forgotPassword({ phoneNumber: phone });

      // API trả thông báo chung để không tiết lộ tài khoản có tồn tại.
      toast.success(
        'Nếu tài khoản người chơi tồn tại, mã xác minh sẽ được gửi đến số điện thoại đã đăng ký.',
      );

      setPhoneNumber(phone);
      setStep('otp');
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setSubmitting(false);
    }
  };

  const handleResetPassword = async (e: FormEvent) => {
    e.preventDefault();

    if (submitting) return;
    const nextErrors = {
      otp: /^\d{6}$/.test(otp.trim()) ? undefined : 'Mã OTP phải gồm 6 chữ số.',
      password: validatePassword(newPassword),
      confirm: validateConfirmPassword(newPassword, confirmNewPassword),
    };
    setErrors(nextErrors);
    if (nextErrors.otp || nextErrors.password || nextErrors.confirm) return;

    setSubmitting(true);

    try {
      await authApi.resetPassword({
        phoneNumber,
        otp: otp.trim(),
        newPassword,
        confirmNewPassword,
      });

      toast.success('Đặt lại mật khẩu thành công. Vui lòng đăng nhập lại.');
      navigate('/login', { replace: true });
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <AuthShell
      title="Quên mật khẩu"
      subtitle={
        step === 'phone'
          ? 'Nhập số điện thoại đã đăng ký để nhận mã xác minh'
          : 'Nhập mã OTP và thiết lập mật khẩu mới'
      }
    >
      {step === 'phone' ? (
        <form onSubmit={handleRequestOtp} noValidate className="space-y-5">
          <FormField
            label="Số điện thoại"
            icon={Phone}
            placeholder="VD: 0912345678"
            inputMode="tel"
            autoComplete="tel"
            value={phoneNumber}
            onChange={(e) => setPhoneNumber(e.target.value)}
            error={errors.phone}
            maxLength={15}
            required
          />

          <button
            type="submit"
            disabled={submitting}
            className="w-full flex items-center justify-center gap-2 rounded-xl bg-gradient-to-r from-red-700 to-red-600 py-3.5 font-semibold text-white shadow-lg shadow-red-600/25 transition hover:from-red-800 hover:to-red-700 disabled:opacity-60"
          >
            {submitting ? <LoaderCircle size={18} className="animate-spin" /> : <KeyRound size={18} />}
            {submitting ? 'Đang xử lý...' : 'Gửi mã xác minh'}
          </button>
        </form>
      ) : (
        <form onSubmit={handleResetPassword} noValidate className="space-y-5">
          <div className="flex flex-wrap items-center gap-x-2 rounded-xl bg-gray-50 p-3 text-sm text-gray-600">
            <span>
              Số điện thoại: <strong>{phoneNumber}</strong>
            </span>
            <button
              type="button"
              onClick={() => setStep('phone')}
              className="min-h-10 font-semibold text-red-700 hover:text-red-800"
            >
              Thay đổi
            </button>
          </div>

          <FormField
            label="Mã OTP"
            icon={KeyRound}
            placeholder="Nhập mã 6 chữ số"
            inputMode="numeric"
            autoComplete="one-time-code"
            value={otp}
            onChange={(e) => setOtp(e.target.value.replace(/\D/g, '').slice(0, 6))}
            error={errors.otp}
            required
          />

          <FormField
            label="Mật khẩu mới"
            icon={Lock}
            type="password"
            placeholder="Ít nhất 8 ký tự, có hoa, thường, số"
            autoComplete="new-password"
            value={newPassword}
            onChange={(e) => setNewPassword(e.target.value)}
            error={errors.password}
            maxLength={100}
            required
          />

          <FormField
            label="Xác nhận mật khẩu mới"
            icon={Lock}
            type="password"
            placeholder="Nhập lại mật khẩu mới"
            autoComplete="new-password"
            value={confirmNewPassword}
            onChange={(e) => setConfirmNewPassword(e.target.value)}
            error={errors.confirm}
            maxLength={100}
            required
          />

          <button
            type="submit"
            disabled={submitting}
            className="w-full flex items-center justify-center gap-2 rounded-xl bg-gradient-to-r from-red-700 to-red-600 py-3.5 font-semibold text-white shadow-lg shadow-red-600/25 transition hover:from-red-800 hover:to-red-700 disabled:opacity-60"
          >
            {submitting ? <LoaderCircle size={18} className="animate-spin" /> : <Lock size={18} />}
            {submitting ? 'Đang đặt lại mật khẩu...' : 'Đặt lại mật khẩu'}
          </button>
        </form>
      )}

      <p className="pt-4 text-center text-sm text-gray-500">
        <Link
          to="/login"
          className="inline-flex items-center gap-1 font-semibold text-red-700 hover:text-red-800"
        >
          <ArrowLeft size={15} />
          Quay lại đăng nhập
        </Link>
      </p>
    </AuthShell>
  );
}
