import axios from 'axios';
import { isTokenExpired, useAuthStore } from '../store/authStore';

const API_URL = import.meta.env.VITE_API_URL ?? 'http://localhost:5000';

export const axiosInstance = axios.create({
  baseURL: `${API_URL}/api`,
  timeout: 30000,
});

const AUTH_REQUEST = /\/auth\/(login|register)$/;

/** Các khu vực bắt buộc đăng nhập; trang công khai không bị chuyển hướng khi hết phiên */
const isProtectedPath = (path: string) => /^\/(player|staff|admin)(\/|$)/.test(path);

/** Đăng xuất sạch và đưa về trang đăng nhập phù hợp (giữ lại trang đang xem để quay lại) */
export function forceLogout() {
  useAuthStore.getState().logout();
  const { pathname, search } = window.location;
  if (!isProtectedPath(pathname)) return;
  const isStaffArea = pathname.startsWith('/staff') || pathname.startsWith('/admin');
  const loginPath = isStaffArea ? '/staff/login' : '/login';
  window.location.replace(`${loginPath}?expired=1&next=${encodeURIComponent(pathname + search)}`);
}

// Request interceptor — tự động đính kèm JWT token (trừ login/register)
axiosInstance.interceptors.request.use((config) => {
  if (AUTH_REQUEST.test(config.url ?? '')) return config;

  const { token } = useAuthStore.getState();
  if (token) {
    // Token đã hết hạn: không gửi đi nữa, đăng xuất luôn
    if (isTokenExpired(token)) {
      forceLogout();
      return Promise.reject(new axios.CanceledError('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.'));
    }
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

// Response interceptor — 401 (token hết hạn / bị thu hồi) thì đăng xuất.
// Bỏ qua API đăng nhập/đăng ký: 401 ở đó là sai mật khẩu, để trang tự hiện lỗi.
// 403/409/400: để trang hiện thông báo qua getErrorMessage().
axiosInstance.interceptors.response.use(
  (response) => response,
  (error) => {
    const isAuthRequest = AUTH_REQUEST.test(error.config?.url ?? '');
    if (error.response?.status === 401 && !isAuthRequest && useAuthStore.getState().token) {
      forceLogout();
    }
    return Promise.reject(error);
  },
);
