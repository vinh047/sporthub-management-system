import { Award, LockKeyhole, UserRound } from 'lucide-react';
import { NavLink, Outlet, useLocation } from 'react-router-dom';
import type { LucideIcon } from 'lucide-react';
import { useState } from 'react';
import { useAuthStore } from '../store/authStore';

const API_BASE_URL = (import.meta.env.VITE_API_URL || 'http://localhost:5000').replace(/\/$/, '');

const PROFILE_SECTIONS: {
  to: string;
  label: string;
  title: string;
  description: string;
  icon: LucideIcon;
}[] = [
  {
    to: '/player/profile',
    label: 'Thông tin cá nhân',
    title: 'Hồ sơ cá nhân',
    description: 'Quản lý thông tin cá nhân và thông tin liên hệ của bạn.',
    icon: UserRound,
  },
  {
    to: '/player/profile/skills',
    label: 'Kỹ năng & thành tích',
    title: 'Kỹ năng & thành tích',
    description: 'Theo dõi trình độ, thành tích thi đấu và điểm thành viên của bạn.',
    icon: Award,
  },
  {
    to: '/player/profile/security',
    label: 'Đổi mật khẩu',
    title: 'Đổi mật khẩu',
    description: 'Thay đổi mật khẩu để bảo vệ tài khoản của bạn.',
    icon: LockKeyhole,
  },
];

export default function PlayerProfileLayout() {
  const { pathname } = useLocation();
  const { user } = useAuthStore();
  const [failedAvatarSrc, setFailedAvatarSrc] = useState<string | null>(null);
  const currentSection =
    PROFILE_SECTIONS.find((section) => section.to === pathname) ?? PROFILE_SECTIONS[0];
  const avatarSrc = user?.avatarUrl
    ? user.avatarUrl.startsWith('http://') || user.avatarUrl.startsWith('https://')
      ? user.avatarUrl
      : `${API_BASE_URL}/${user.avatarUrl.replace(/^\/+/, '')}`
    : '';

  return (
    <div className="mx-auto grid max-w-7xl grid-cols-1 items-start gap-4 sm:gap-6 lg:grid-cols-[18rem_minmax(0,1fr)]">
      <aside className="overflow-hidden rounded-xl border border-gray-200 bg-white shadow-sm">
        <div className="flex items-center gap-4 bg-red-700 p-4 text-white lg:flex-col lg:py-7 lg:text-center">
          <div className="grid h-16 w-16 shrink-0 place-items-center overflow-hidden rounded-full border-2 border-white bg-red-50 text-red-700 lg:h-24 lg:w-24">
            {avatarSrc && failedAvatarSrc !== avatarSrc ? (
              <img
                src={avatarSrc}
                alt=""
                className="h-full w-full object-cover"
                onError={() => setFailedAvatarSrc(avatarSrc)}
              />
            ) : (
              <UserRound size={36} aria-hidden="true" />
            )}
          </div>
          <div className="min-w-0 lg:w-full">
            <p className="truncate text-lg font-bold">{user?.fullName ?? 'Người chơi'}</p>
            <p className="mt-1 truncate text-sm text-red-50/90">
              {user?.phoneNumber ?? 'Tài khoản người chơi'}
            </p>
          </div>
        </div>

        <nav
          aria-label="Các mục tài khoản"
          className="grid grid-cols-2 gap-1 p-2 sm:grid-cols-3 lg:grid-cols-1"
        >
          {PROFILE_SECTIONS.map(({ to, label, icon: Icon }) => (
            <NavLink
              key={to}
              to={to}
              end
              className={({ isActive }) =>
                `flex min-h-11 min-w-0 items-center gap-2 rounded-md border-l-4 px-2 py-2 text-sm font-medium transition focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-red-700 sm:px-3 ${
                  isActive
                    ? 'border-red-700 bg-red-50 text-red-700'
                    : 'border-transparent text-gray-700 hover:bg-gray-50 hover:text-red-700'
                }`
              }
            >
              <Icon size={18} className="shrink-0" aria-hidden="true" />
              <span className="min-w-0">{label}</span>
            </NavLink>
          ))}
        </nav>
      </aside>

      <main className="min-w-0">
        <header className="mb-5">
          <p className="text-sm font-medium uppercase text-red-600">Tài khoản người chơi</p>
          <h1 className="mt-1 text-2xl font-bold text-gray-900">{currentSection.title}</h1>
          <p className="mt-2 text-sm text-gray-500">{currentSection.description}</p>
        </header>
        <Outlet />
      </main>
    </div>
  );
}
