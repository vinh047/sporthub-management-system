
import { useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import { ArrowLeft, KeyRound, LoaderCircle, Lock, Phone } from 'lucide-react';

import { authApi } from '../../api/authApi';
import { getErrorMessage } from '../../api/errors';
import AuthShell from '../../components/AuthShell';
import FormField from '../../components/FormField';

export default function ForgotPasswordPage() {
    const navigate = useNavigate();

    const [phoneNumber, setPhoneNumber] = useState('');
    const [otp, setOtp] = useState('');
    const [newPassword, setNewPassword] = useState('');
    const [confirmNewPassword, setConfirmNewPassword] = useState('');

    const [step, setStep] = useState<'phone' | 'otp'>('phone');
    const [submitting, setSubmitting] = useState(false);

    const handleRequestOtp = async (e: FormEvent) => {
        e.preventDefault();

        const phone = phoneNumber.trim();

        if (!/^\d{9,15}$/.test(phone)) {
            toast.error('Số điện thoại không hợp lệ.');
            return;
        }

        setSubmitting(true);

        try {
            await authApi.forgotPassword({ phoneNumber: phone });

            // API trả thông báo chung để không tiết lộ tài khoản có tồn tại.
            toast.success(
                'Nếu tài khoản người chơi tồn tại, mã xác minh sẽ được gửi đến số điện thoại đã đăng ký.'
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

        if (!/^\d{6}$/.test(otp.trim())) {
            toast.error('Mã OTP phải gồm 6 chữ số.');
            return;
        }

        if (newPassword.length < 6) {
            toast.error('Mật khẩu mới phải có ít nhất 6 ký tự.');
            return;
        }

        if (newPassword !== confirmNewPassword) {
            toast.error('Mật khẩu xác nhận không khớp.');
            return;
        }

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
      title= "Quên mật khẩu"
    subtitle = {
        step === 'phone'
        ? 'Nhập số điện thoại đã đăng ký để nhận mã xác minh'
        : 'Nhập mã OTP và thiết lập mật khẩu mới'
}
    >
{ step === 'phone' ? (
    <form onSubmit= { handleRequestOtp } className = "space-y-5" >
        <FormField
            label="Số điện thoại"
icon = { Phone }
placeholder = "VD: 0912345678"
inputMode = "tel"
autoComplete = "tel"
value = { phoneNumber }
onChange = {(e) => setPhoneNumber(e.target.value)}
required
    />

    <button
            type="submit"
disabled = { submitting }
className = "w-full flex items-center justify-center gap-2 rounded-xl bg-gradient-to-r from-red-700 to-red-600 py-3.5 font-semibold text-white shadow-lg shadow-red-600/25 transition hover:from-red-800 hover:to-red-700 disabled:opacity-60"
    >
    {
        submitting?(
              <LoaderCircle size = { 18} className = "animate-spin" />
            ): (
                <KeyRound size = { 18 } />
            )}
{ submitting ? 'Đang xử lý...' : 'Gửi mã xác minh' }
</button>
    </form>
      ) : (
    <form onSubmit= { handleResetPassword } className = "space-y-5" >
        <div className="rounded-xl bg-gray-50 p-3 text-sm text-gray-600" >
            Số điện thoại: <strong>{ phoneNumber } </strong>
                < button
type = "button"
onClick = {() => setStep('phone')}
className = "ml-2 font-semibold text-red-700 hover:text-red-800"
    >
    Thay đổi
        </button>
        </div>

        < FormField
label = "Mã OTP"
icon = { KeyRound }
placeholder = "Nhập mã 6 chữ số"
inputMode = "numeric"
autoComplete = "one-time-code"
value = { otp }
onChange = {(e) => setOtp(e.target.value.replace(/\D/g, '').slice(0, 6))}
required
    />

    <FormField
            label="Mật khẩu mới"
icon = { Lock }
type = "password"
placeholder = "Ít nhất 6 ký tự"
autoComplete = "new-password"
value = { newPassword }
onChange = {(e) => setNewPassword(e.target.value)}
required
    />

    <FormField
            label="Xác nhận mật khẩu mới"
icon = { Lock }
type = "password"
placeholder = "Nhập lại mật khẩu mới"
autoComplete = "new-password"
value = { confirmNewPassword }
onChange = {(e) => setConfirmNewPassword(e.target.value)}
required
    />

    <button
            type="submit"
disabled = { submitting }
className = "w-full flex items-center justify-center gap-2 rounded-xl bg-gradient-to-r from-red-700 to-red-600 py-3.5 font-semibold text-white shadow-lg shadow-red-600/25 transition hover:from-red-800 hover:to-red-700 disabled:opacity-60"
    >
    {
        submitting?(
              <LoaderCircle size = { 18} className = "animate-spin" />
            ): (
                <Lock size = { 18 } />
            )}
{ submitting ? 'Đang đặt lại mật khẩu...' : 'Đặt lại mật khẩu' }
</button>
    </form>
      )}

<p className="pt-4 text-center text-sm text-gray-500" >
    <Link
          to="/login"
className = "inline-flex items-center gap-1 font-semibold text-red-700 hover:text-red-800"
    >
    <ArrowLeft size={ 15 } />
          Quay lại đăng nhập
    </Link>
    </p>
    </AuthShell>
  );
}
