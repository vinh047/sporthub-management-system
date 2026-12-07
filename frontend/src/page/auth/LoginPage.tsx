import { useState } from 'react';
import type { FormEvent } from 'react';
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import { LoaderCircle, Lock, LogIn, Phone } from 'lucide-react';
import { authApi } from '../../api/authApi';
import { getErrorMessage } from '../../api/errors';
import AuthShell from '../../components/AuthShell';
import FormField from '../../components/FormField';
import { useAuthStore } from '../../store/authStore';
import type { Role } from '../../store/authStore';
import { homePathFor } from '../../utils/roleHome';
import { saveSession } from '../../utils/session';

type LoginAudience = 'player' | 'staff';

export default function LoginPage({ audience }: { audience: LoginAudience }) {
  const navigate = useNavigate();
  const location = useLocation();
  const { isAuthenticated, user } = useAuthStore();
  const isPlayerPortal = audience === 'player';
  const allowedRoles: Role[] = isPlayerPortal ? ['PLAYER'] : ['STAFF', 'ADMIN'];
  const requestedPath = (
    location.state as {
      from?: { pathname?: string; search?: string; hash?: string };
    } | null
  )?.from;
  // Hết phiên ở trang nào thì axios gửi ?next=<trang đó> (chỉ nhận đường dẫn nội bộ)
  const searchParams = new URLSearchParams(location.search);
  const nextParam = searchParams.get('next');
  const sessionExpired = searchParams.get('expired') === '1';
  const nextUrl = nextParam && nextParam.startsWith('/') && !nextParam.startsWith('//') ? new URL(nextParam, window.location.origin) : null;
  const requestedPathname = requestedPath?.pathname ?? nextUrl?.pathname ?? '';
  const requestedReturnPath =
    requestedPathname &&
    (isPlayerPortal
      ? requestedPathname === '/player' ||
        requestedPathname.startsWith('/player/') ||
        requestedPathname === '/vouchers' ||
        requestedPathname === '/social' ||
        requestedPathname.startsWith('/social/') ||
        requestedPathname === '/tournaments' ||
        requestedPathname.startsWith('/tournaments/') ||
        requestedPathname === '/facilities' ||
        requestedPathname === '/home'
      : requestedPathname === '/staff' ||
        requestedPathname.startsWith('/staff/') ||
        requestedPathname === '/admin' ||
        requestedPathname.startsWith('/admin/'))
      ? requestedPath
        ? `${requestedPathname}${requestedPath.search ?? ''}${requestedPath.hash ?? ''}`
        : `${requestedPathname}${nextUrl?.search ?? ''}`
      : null;
  const [phoneNumber, setPhoneNumber] = useState('');
  const [password, setPassword] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [errors, setErrors] = useState<{ phone?: string; password?: string }>({});

  const validatePhoneField = (value: string) =>
    value.trim() ? undefined : 'Vui lòng nhập số điện thoại.';
  const validatePasswordField = (value: string) =>
    value ? undefined : 'Vui lòng nhập mật khẩu.';

  const isAllowedRole = (role: Role) => allowedRoles.includes(role);

  if (isAuthenticated && user) {
    return <Navigate to={homePathFor(user.role)} replace />;
  }

  const performLogin = async (rawPhone: string, rawPassword: string) => {
    const cleanPhone = rawPhone.trim();
    setSubmitting(true);
    try {
      const res = await authApi.login({ phoneNumber: cleanPhone, password: rawPassword });
      if (!res?.data) throw new Error('Không nhận được dữ liệu đăng nhập.');
      if (!isAllowedRole(res.data.role)) {
        toast.error(
          isPlayerPortal
            ? 'Tài khoản này không thuộc nhóm người chơi. Hãy dùng cổng nhân viên / quản trị.'
            : 'Tài khoản này không thuộc nhóm nhân viên / quản trị. Hãy dùng cổng người chơi.',
        );
        return;
      }
      toast.success(`Xin chào ${res.data.fullName}!`);
      const defaultPath = saveSession(res.data);
      navigate(requestedReturnPath ?? defaultPath, { replace: true });
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setSubmitting(false);
    }
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (submitting) return;
    // Đăng nhập chỉ kiểm bắt buộc nhập; không ép định dạng để tài khoản cũ vẫn vào được
    const nextErrors = {
      phone: validatePhoneField(phoneNumber),
      password: validatePasswordField(password),
    };
    setErrors(nextErrors);
    if (nextErrors.phone || nextErrors.password) return;
    await performLogin(phoneNumber, password);
  };

  return (
    <AuthShell
      title={isPlayerPortal ? 'Đăng nhập người chơi' : 'Đăng nhập nhân viên / quản trị'}
      subtitle={
        isPlayerPortal
          ? 'Đăng nhập để đặt sân và quản lý tài khoản của bạn'
          : 'Dành cho nhân viên và quản trị viên SportHub'
      }
    >
      <form onSubmit={handleSubmit} noValidate className="space-y-5">
        {sessionExpired && (
          <p role="status" className="rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-800">
            Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.
          </p>
        )}
        <FormField
          label="Số điện thoại"
          icon={Phone}
          placeholder="VD: 0912345678"
          inputMode="tel"
          autoComplete="username"
          value={phoneNumber}
          onChange={(e) => {
            const value = e.target.value;
            setPhoneNumber(value);
            setErrors((prev) => ({ ...prev, phone: validatePhoneField(value) }));
          }}
          error={errors.phone}
          maxLength={15}
          required
        />
        <FormField
          label="Mật khẩu"
          icon={Lock}
          type="password"
          placeholder="Nhập mật khẩu"
          autoComplete="current-password"
          value={password}
          onChange={(e) => {
            const value = e.target.value;
            setPassword(value);
            setErrors((prev) => ({ ...prev, password: validatePasswordField(value) }));
          }}
          error={errors.password}
          maxLength={100}
          required
        />

        <button
          type="submit"
          disabled={submitting}
          className="w-full flex items-center justify-center gap-2 rounded-xl bg-gradient-to-r from-red-700 to-red-600 py-3.5 font-semibold text-white shadow-lg shadow-red-600/25 transition hover:from-red-800 hover:to-red-700 disabled:opacity-60"
        >
          {submitting ? <LoaderCircle size={18} className="animate-spin" /> : <LogIn size={18} />}
          {submitting ? 'Đang đăng nhập...' : 'Đăng nhập'}
        </button>

        {isPlayerPortal ? (
          <div className="space-y-3 text-center">
            <p className="text-sm text-gray-500">
              Chưa có tài khoản?{' '}
              <Link to="/register" className="font-semibold text-red-700 hover:text-red-800">
                Đăng ký ngay
              </Link>
            </p>

            <Link
              to="/forgot-password"
              className="inline-block py-2 text-sm font-semibold text-red-700 hover:text-red-800"
            >
              Quên mật khẩu?
            </Link>
          </div>
        ) : (
          <p className="text-center text-sm text-gray-500">
            Bạn là người chơi?{' '}
            <Link to="/login" className="font-semibold text-red-700 hover:text-red-800">
              Đăng nhập người chơi
            </Link>
          </p>
        )}
      </form>
    </AuthShell>
  );
}
