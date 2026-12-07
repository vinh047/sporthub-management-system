
import { useState } from 'react';
import type { ChangeEvent, FormEvent } from 'react';
import { Link, Navigate, useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import {
    KeyRound,
    LoaderCircle,
    Lock,
    Phone,
    UserPlus,
    UserRound,
    CalendarDays,
} from 'lucide-react';
import { authApi } from '../../api/authApi';
import { getErrorMessage } from '../../api/errors';
import AuthShell from '../../components/AuthShell';
import FormField from '../../components/FormField';
import { useAuthStore } from '../../store/authStore';
import { homePathFor } from '../../utils/roleHome';
import { saveSession } from '../../utils/session';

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

    if (isAuthenticated && user) {
        return <Navigate to={ homePathFor(user.role) } replace />;
    }

    const update = (field: keyof typeof form) =>
        (e: ChangeEvent<HTMLInputElement>) =>
            setForm((prev) => ({ ...prev, [field]: e.target.value }));

    const handleSubmit = async (e: FormEvent) => {
        e.preventDefault();

        if (form.password !== form.confirmPassword) {
            toast.error('Mật khẩu xác nhận không khớp.');
            return;
        }

        if (form.dateOfBirth && form.dateOfBirth > new Date().toLocaleDateString('en-CA')) {
            toast.error('Ngày sinh không được lớn hơn ngày hiện tại.');
            return;
        }

        setSubmitting(true);

        try {
            const res = await authApi.register({
                ...form,
                phoneNumber: form.phoneNumber.trim(),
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
        <AuthShell
      title= "Tạo tài khoản"
    subtitle = "Nhận ngay 100 điểm uy tín và hạng thành viên Đồng"
        >
        <form onSubmit={ handleSubmit } className = "space-y-4" >
            <FormField
          label="Họ và tên"
    icon = { UserRound }
    placeholder = "VD: Nguyễn Văn A"
    value = { form.fullName }
    onChange = { update('fullName') }
    required
        />

        <FormField
          label="Số điện thoại"
    icon = { Phone }
    placeholder = "VD: 0912345678"
    inputMode = "tel"
    value = { form.phoneNumber }
    onChange = { update('phoneNumber') }
    required
        />

        <div>
        <label
            htmlFor="dateOfBirth"
    className = "mb-1.5 block text-sm font-medium text-gray-700"
        >
        Ngày sinh
            </label>

            < div className = "relative" >
                <CalendarDays
              size={ 18 }
    className = "absolute left-3 top-1/2 -translate-y-1/2 text-gray-400 pointer-events-none"
        />

        <input
              id="dateOfBirth"
    type = "date"
    value = { form.dateOfBirth }
    onChange = { update('dateOfBirth') }
    max = { new Date().toLocaleDateString('en-CA') }
    className = "w-full rounded-xl border border-gray-200 bg-white py-3 pl-10 pr-3 text-sm text-gray-700 outline-none transition focus:border-red-500 focus:ring-2 focus:ring-red-500/20"
        />
        </div>

        < p className = "mt-1 text-xs text-gray-400" >
            Khai báo ngày sinh để nhận ưu đãi voucher sinh nhật từ SportHub.
          </p>
                </div>

                < FormField
    label = "Mật khẩu"
    icon = { Lock }
    type = "password"
    placeholder = "Ít nhất 6 ký tự"
    autoComplete = "new-password"
    value = { form.password }
    onChange = { update('password') }
    required
    minLength = { 6}
        />

        <FormField
          label="Nhập lại mật khẩu"
    icon = { KeyRound }
    type = "password"
    placeholder = "Nhập lại mật khẩu"
    autoComplete = "new-password"
    value = { form.confirmPassword }
    onChange = { update('confirmPassword') }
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
                    <UserPlus size = { 18 } />
          )
}
{ submitting ? 'Đang tạo tài khoản...' : 'Đăng ký' }
</button>

    < p className = "text-center text-sm text-gray-500" >
        Đã có tài khoản ? { ' '}
            < Link
            to = "/login"
className = "font-semibold text-red-700 hover:text-red-800"
    >
    Đăng nhập
        </Link>
        </p>
        </form>
        </AuthShell>
  );
}
