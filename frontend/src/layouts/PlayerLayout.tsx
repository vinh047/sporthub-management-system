import { useEffect, useRef, useState } from 'react';
import { NavLink, Outlet } from 'react-router-dom';
import type { LucideIcon } from 'lucide-react';
import {
  CalendarDays,
  Menu,
  House,
  TicketPercent,
  Trophy,
  Users,
  ChartNoAxesColumnIncreasing,
  X,
} from 'lucide-react';
import Brand from '../components/Brand';
import UserMenu from '../components/UserMenu';
import NotificationBell from '../components/NotificationBell';

// Mỗi mục menu người chơi phải trỏ tới một route đã được triển khai.
const MENU: { to: string; label: string; icon: LucideIcon }[] = [
  { to: '/player', label: 'Tổng quan', icon: House },
  { to: '/player/booking', label: 'Đặt sân', icon: CalendarDays },
  { to: '/player/social', label: 'Social', icon: Users },
  { to: '/player/social-tickets', label: 'Vé Social', icon: TicketPercent },
  { to: '/player/rating', label: 'Trình độ & uy tín', icon: ChartNoAxesColumnIncreasing },
  { to: '/player/tournaments', label: 'Giải đấu', icon: Trophy },
];

const itemClass =
  'flex min-h-10 shrink-0 items-center gap-2 px-3 py-2 rounded-xl text-sm font-medium whitespace-nowrap transition';

export default function PlayerLayout() {
  const [isMobileMenuOpen, setIsMobileMenuOpen] = useState(false);
  const mobileMenuRef = useRef<HTMLElement>(null);
  const mobileMenuTriggerRef = useRef<HTMLButtonElement>(null);
  const mobileMenuCloseRef = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (!isMobileMenuOpen) return;

    const menuTrigger = mobileMenuTriggerRef.current;
    const previousBodyOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    mobileMenuCloseRef.current?.focus();

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setIsMobileMenuOpen(false);
        return;
      }

      if (event.key !== 'Tab') return;

      const focusableElements = mobileMenuRef.current?.querySelectorAll<HTMLElement>(
        'a[href], button:not(:disabled)',
      );
      if (!focusableElements?.length) return;

      const firstElement = focusableElements[0];
      const lastElement = focusableElements[focusableElements.length - 1];
      if (event.shiftKey && document.activeElement === firstElement) {
        event.preventDefault();
        lastElement.focus();
      } else if (!event.shiftKey && document.activeElement === lastElement) {
        event.preventDefault();
        firstElement.focus();
      }
    };

    document.addEventListener('keydown', handleKeyDown);
    return () => {
      document.body.style.overflow = previousBodyOverflow;
      document.removeEventListener('keydown', handleKeyDown);
      menuTrigger?.focus();
    };
  }, [isMobileMenuOpen]);

  const closeMobileMenu = () => setIsMobileMenuOpen(false);

  return (
    <div className="min-h-screen flex flex-col bg-white text-gray-900">
      <header className="sticky top-0 z-30 border-b border-gray-100 bg-white/90 backdrop-blur">
        <div className="mx-auto flex h-16 max-w-7xl items-center justify-between gap-2 px-3 sm:gap-4 sm:px-4">
          <div className="flex min-w-0 items-center gap-2">
            <button
              ref={mobileMenuTriggerRef}
              type="button"
              onClick={() => setIsMobileMenuOpen(true)}
              className="grid h-10 w-10 shrink-0 place-items-center rounded-xl border border-gray-200 text-gray-700 transition hover:bg-gray-50 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-red-700 xl:hidden"
              aria-label="Mở menu điều hướng"
              aria-expanded={isMobileMenuOpen}
              aria-controls="player-mobile-nav"
            >
              <Menu size={20} aria-hidden="true" />
            </button>
            <NavLink to="/" className="shrink-0">
              <Brand />
            </NavLink>
          </div>

          <nav className="hidden min-w-0 items-center gap-1 xl:flex">
            {MENU.map((m) => (
              <MenuItem key={m.to} {...m} />
            ))}
          </nav>

          <div className="flex shrink-0 items-center gap-2 sm:gap-3">
            <NotificationBell />
            <UserMenu />
          </div>
        </div>

      </header>
      <div
        className={`fixed inset-0 z-40 xl:hidden ${isMobileMenuOpen ? 'pointer-events-auto' : 'pointer-events-none'}`}
        aria-hidden={!isMobileMenuOpen}
        inert={!isMobileMenuOpen}
      >
        <button
          type="button"
          className={`absolute inset-0 h-full w-full bg-gray-950/40 transition-opacity duration-300 motion-reduce:transition-none ${isMobileMenuOpen ? 'opacity-100' : 'opacity-0'}`}
          onClick={closeMobileMenu}
          aria-label="Đóng menu điều hướng"
          disabled={!isMobileMenuOpen}
          tabIndex={-1}
        />
        <aside
          ref={mobileMenuRef}
          id="player-mobile-nav"
          role="dialog"
          aria-modal="true"
          aria-label="Điều hướng người chơi"
          className={`absolute inset-y-0 left-0 flex w-80 max-w-[85vw] flex-col border-r border-gray-200 bg-white shadow-xl transition-transform duration-300 ease-out motion-reduce:transition-none ${isMobileMenuOpen ? 'translate-x-0' : '-translate-x-full'}`}
        >
          <div className="flex h-16 shrink-0 items-center justify-between border-b border-gray-100 px-4">
            <NavLink to="/" className="shrink-0" onClick={closeMobileMenu}>
              <Brand />
            </NavLink>
            <button
              ref={mobileMenuCloseRef}
              type="button"
              onClick={closeMobileMenu}
              className="grid h-10 w-10 place-items-center rounded-xl text-gray-600 transition hover:bg-gray-100 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-red-700"
              aria-label="Đóng menu điều hướng"
            >
              <X size={20} aria-hidden="true" />
            </button>
          </div>
          <nav aria-label="Điều hướng người chơi" className="flex-1 overflow-y-auto p-3">
            <div className="flex flex-col gap-1">
              {MENU.map((item) => (
                <MenuItem
                  key={item.to}
                  {...item}
                  onNavigate={closeMobileMenu}
                />
              ))}
            </div>
          </nav>
        </aside>
      </div>
      <main className="mx-auto w-full min-w-0 max-w-7xl flex-1 px-3 py-5 sm:px-4 sm:py-8">
        <Outlet />
      </main>
    </div>
  );
}

function MenuItem({
  to,
  label,
  icon: Icon,
  onNavigate,
}: (typeof MENU)[number] & { onNavigate?: () => void }) {
  return (
    <NavLink
      to={to}
      end
      onClick={onNavigate}
      className={({ isActive }) =>
        `${itemClass} ${onNavigate ? 'w-full' : ''} ${isActive ? 'bg-red-50 text-red-700' : 'text-gray-600 hover:bg-gray-100 hover:text-gray-900'}`
      }
    >
      <Icon size={18} aria-hidden="true" /> {label}
    </NavLink>
  );
}
