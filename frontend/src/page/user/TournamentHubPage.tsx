import { Link, Navigate, useLocation } from 'react-router-dom';
import { ArrowUpRight, LayoutGrid, Trophy } from 'lucide-react';
import { PublicSiteFooter, PublicSiteHeader } from '../../components/PublicSiteChrome';
import { EmptyState } from '../../components/shared';
import { useAuthStore } from '../../store/authStore';
import TournamentsPage from './TournamentsPage';
import MyTournamentsPage from './MyTournamentsPage';

export function LegacyMyTournamentsRedirect() {
  const location = useLocation();
  const params = new URLSearchParams(location.search);
  params.set('tab', 'mine');
  return <Navigate replace to={`/player/tournaments?${params}`} />;
}

export default function TournamentHubPage() {
  const location = useLocation();
  const authenticated = useAuthStore((state) => state.isAuthenticated);
  const insidePlayer = location.pathname.startsWith('/player');
  const params = new URLSearchParams(location.search);
  const mine = params.get('tab') === 'mine' || params.has('paymentResult');
  const basePath = insidePlayer ? '/player/tournaments' : '/tournaments';
  const content = (
    <div className="space-y-6">
      <section className="rounded-3xl bg-gradient-to-br from-red-700 via-red-800 to-[#3d0b0b] p-5 text-white shadow-lg sm:p-10">
        <p className="mb-2 flex items-center gap-2 text-sm font-semibold uppercase text-red-100">
          <Trophy size={16} aria-hidden="true" />
          SportHub · Giải đấu
        </p>
        <h1 className="text-2xl font-extrabold sm:text-4xl">Sẵn sàng cho trận đấu tiếp theo?</h1>
        <p className="mt-3 max-w-2xl text-red-100">
          Tìm giải đấu phù hợp, lập đội tranh tài và theo dõi hành trình thi đấu của bạn tại một nơi.
        </p>
      </section>
      <nav aria-label="Chuyên mục giải đấu" className="grid grid-cols-2 gap-2 rounded-card border border-border bg-surface p-2">
        {[
          { active: !mine, to: basePath, icon: LayoutGrid, label: 'Khám phá giải đấu', description: 'Tìm giải và đăng ký đội' },
          { active: mine, to: `${basePath}?tab=mine`, icon: Trophy, label: 'Giải đấu của tôi', description: 'Quản lý đội, lệ phí và lịch đấu' },
        ].map(({ active, to, icon: Icon, label, description }) => (
          <Link key={to} to={to} aria-current={active ? 'page' : undefined}
            className={`flex min-h-11 min-w-0 items-center gap-3 rounded-control border p-3 transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/25 sm:p-4 ${active ? 'border-primary/20 bg-surface-raised text-primary shadow-design-sm' : 'border-transparent text-muted hover:bg-surface-raised'}`}>
            <Icon size={20} className="hidden shrink-0 sm:block" aria-hidden="true" />
            <span className="min-w-0"><span className="block text-sm font-semibold sm:text-base">{label}</span><span className="mt-1 hidden text-xs text-muted sm:block">{description}</span></span>
            {active && <ArrowUpRight size={18} aria-hidden="true" className="ml-auto hidden shrink-0 sm:block" />}
          </Link>
        ))}
      </nav>
      {mine ? authenticated ? <MyTournamentsPage embedded /> : (
        <EmptyState icon={Trophy} title="Đăng nhập để xem giải đấu của bạn" description="Theo dõi đội đã đăng ký, thanh toán và lịch thi đấu."
          action={<Link className="inline-flex min-h-10 items-center font-semibold text-primary underline" to="/login" state={{ from: location }}>Đăng nhập</Link>} />
      ) : <TournamentsPage embedded />}
    </div>
  );
  return insidePlayer ? content : (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicSiteHeader />
      <main className="mx-auto w-full min-w-0 max-w-7xl flex-1 px-4 py-6 sm:py-8">{content}</main>
      <PublicSiteFooter />
    </div>
  );
}
