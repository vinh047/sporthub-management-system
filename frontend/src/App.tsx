import { Toaster } from 'react-hot-toast';
import { BrowserRouter, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { useAuthStore } from './store/authStore';
import { ProtectedRoute } from './utils/authGuard';
import { homePathFor } from './utils/roleHome';

// Public pages
import LoginPage from './page/auth/LoginPage';
import RegisterPage from './page/auth/RegisterPage';
import HomePage from './page/user/HomePage';
import PublicFacilitiesPage from './page/user/PublicFacilitiesPage';
import SocialSessionDetailPage from './page/user/SocialSessionDetailPage';
import SocialSessionsPage from './page/user/SocialSessionsPage';
import TournamentHubPage, { LegacyMyTournamentsRedirect } from './page/user/TournamentHubPage';
import VouchersPage from './page/user/VouchersPage';
import ForgotPasswordPage from './page/auth/ForgotPasswordPage';

// Player layout and pages
import PlayerLayout from './layouts/PlayerLayout';
import PlayerProfileLayout from './layouts/PlayerProfileLayout';
import BookingPage from './page/user/BookingPage';
import ChangePasswordPage from './page/user/ChangePasswordPage';
import MyBookingsPage from './page/user/MyBookingsPage';
import PlayerHomePage from './page/user/PlayerHomePage';
import PlayerRatingPage from './page/user/PlayerRatingPage';
import PlayerSkillsPage from './page/user/PlayerSkillsPage';
import ProfilePage from './page/user/ProfilePage';
import SocialTicketsPage from './page/user/SocialTicketsPage';

// Admin and Staff layout
import AdminLayout from './layouts/AdminLayout';
import AdminHomePage from './page/admin/AdminHomePage';
import AuditLogsPage from './page/admin/AuditLogsPage';
import AdminTournamentsPage from './page/admin/AdminTournamentsPage';
import CourtsPage from './page/admin/CourtsPage';
import FacilitiesPage from './page/admin/FacilitiesPage';
import MaintenancePage from './page/admin/MaintenancePage';
import NotificationTemplatesPage from './page/admin/NotificationTemplatesPage';
import PlayerManagementPage from './page/admin/PlayerManagementPage';
import PosPage from './page/admin/PosPage';
import PricingPage from './page/admin/PricingPage';
import PromotionsPage from './page/admin/PromotionsPage';
import ReceptionPage from './page/admin/ReceptionPage';
import ReportsPage from './page/admin/ReportsPage';
import SocialManagePage from './page/admin/SocialManagePage';
import SportsPage from './page/admin/SportsPage';
import StaffHomePage from './page/admin/StaffHomePage';
import StaffManagementPage from './page/admin/StaffManagementPage';
import StaffSchedulePage from './page/admin/StaffSchedulePage';
import SystemSettingsPage from './page/admin/SystemSettingsPage';

// Components
import PermissionGuard from './components/PermissionGuard';
import PermissionLoader from './components/PermissionLoader';
import ReceptionOrderModal from './components/ReceptionOrderModal';
import SignalRListener from './components/SignalRListener';

function HomeRoute() {
  const { isAuthenticated, user } = useAuthStore();
  const location = useLocation();

  if (isAuthenticated && user) {
    return <Navigate to={`${homePathFor(user.role)}${location.search}${location.hash}`} replace />;
  }

  return <Navigate to={`/home${location.search}${location.hash}`} replace />;
}

function App() {
  return (
    <BrowserRouter>
      <Toaster
        position="top-center"
        toastOptions={{
          style: {
            background: 'var(--bg-secondary)',
            color: 'var(--text-primary)',
            border: '1px solid var(--border-light)',
          },
        }}
      />

      {/* SignalR và tải quyền nhân viên */}
      <SignalRListener />
      <PermissionLoader />

      <Routes>
        {/* ================= PUBLIC ROUTES ================= */}
        <Route path="/" element={<HomeRoute />} />
        <Route path="/home" element={<HomePage />} />
        <Route path="/facilities" element={<PublicFacilitiesPage />} />
        <Route path="/social" element={<SocialSessionsPage />} />
        <Route path="/social/:id" element={<SocialSessionDetailPage />} />
        <Route path="/tournaments" element={<TournamentHubPage />} />
        <Route path="/vouchers" element={<VouchersPage />} />
        <Route path="/login" element={<LoginPage audience="player" />} />
        <Route path="/forgot-password" element={<ForgotPasswordPage />} />
        <Route path="/staff/login" element={<LoginPage audience="staff" />} />
        <Route path="/admin/login" element={<LoginPage audience="staff" />} />
        <Route path="/register" element={<RegisterPage />} />

        {/* ================= PLAYER ROUTES ================= */}
        <Route
          path="/player"
          element={
            <ProtectedRoute allowedRoles={['PLAYER']}>
              <PlayerLayout />
            </ProtectedRoute>
          }
        >
          <Route index element={<PlayerHomePage />} />

          <Route path="booking" element={<BookingPage />} />
          <Route path="my-bookings" element={<MyBookingsPage />} />

          {/* Player Profile */}
          <Route path="profile" element={<PlayerProfileLayout />}>
            <Route index element={<ProfilePage />} />
            <Route path="skills" element={<PlayerSkillsPage />} />
            <Route path="security" element={<ChangePasswordPage />} />
          </Route>

          {/* Vouchers */}
          <Route path="vouchers" element={<VouchersPage />} />

          {/* Tournaments */}
          <Route path="tournaments" element={<TournamentHubPage />} />
          <Route path="my-tournaments" element={<LegacyMyTournamentsRedirect />} />

          {/* Social Sessions */}
          <Route path="social" element={<SocialSessionsPage />} />
          <Route path="social/:id" element={<SocialSessionDetailPage />} />
          <Route path="social-tickets" element={<SocialTicketsPage />} />

          {/* Player Rating */}
          <Route path="rating" element={<PlayerRatingPage />} />
        </Route>

        {/* ================= STAFF ROUTES ================= */}
        <Route
          path="/staff"
          element={
            <ProtectedRoute allowedRoles={['STAFF', 'ADMIN']}>
              <AdminLayout area="staff" />
            </ProtectedRoute>
          }
        >
          <Route index element={<StaffHomePage />} />

          <Route
            path="reception"
            element={
              <PermissionGuard resource="BOOKING">
                <ReceptionPage />
              </PermissionGuard>
            }
          />

          <Route
            path="reception/orders/:bookingId"
            element={
              <PermissionGuard resource="BOOKING">
                <ReceptionOrderModal standalone />
              </PermissionGuard>
            }
          />

          <Route
            path="pos"
            element={
              <PermissionGuard resource="POS">
                <PosPage />
              </PermissionGuard>
            }
          />

          <Route
            path="schedule"
            element={
              <PermissionGuard resource="COURT">
                <StaffSchedulePage />
              </PermissionGuard>
            }
          />

          <Route
            path="maintenance"
            element={
              <PermissionGuard resource="COURT">
                <MaintenancePage />
              </PermissionGuard>
            }
          />

          <Route
            path="social"
            element={
              <PermissionGuard resource="SOCIAL">
                <SocialManagePage />
              </PermissionGuard>
            }
          />

          <Route
            path="tournaments"
            element={
              <PermissionGuard resource="TOURNAMENT">
                <AdminTournamentsPage />
              </PermissionGuard>
            }
          />

          <Route
            path="reports"
            element={
              <PermissionGuard resource="REPORT">
                <ReportsPage />
              </PermissionGuard>
            }
          />

          <Route
            path="players"
            element={
              <PermissionGuard resource="PLAYER">
                <PlayerManagementPage />
              </PermissionGuard>
            }
          />
        </Route>

        {/* ================= ADMIN ROUTES ================= */}
        <Route
          path="/admin"
          element={
            <ProtectedRoute allowedRoles={['ADMIN']}>
              <AdminLayout area="admin" />
            </ProtectedRoute>
          }
        >
          <Route index element={<AdminHomePage />} />

          {/* Reception */}
          <Route path="reception" element={<ReceptionPage />} />

          <Route path="reception/orders/:bookingId" element={<ReceptionOrderModal standalone />} />

          {/* POS and Maintenance */}
          <Route path="pos" element={<PosPage />} />
          <Route path="maintenance" element={<MaintenancePage />} />

          {/* Facility Management */}
          <Route path="facilities" element={<FacilitiesPage />} />
          <Route path="courts" element={<CourtsPage />} />
          <Route path="sports" element={<SportsPage />} />
          <Route path="pricing" element={<PricingPage />} />
          <Route path="promotions" element={<PromotionsPage />} />
          <Route path="notifications" element={<NotificationTemplatesPage />} />
          <Route path="settings" element={<SystemSettingsPage />} />
          <Route path="audit-logs" element={<AuditLogsPage />} />

          {/* Staff and Player Management */}
          <Route path="staff" element={<StaffManagementPage />} />
          <Route path="players" element={<PlayerManagementPage />} />

          {/* Social Management */}
          <Route path="social" element={<SocialManagePage />} />

          {/* Tournaments */}
          <Route path="tournaments" element={<AdminTournamentsPage />} />

          {/* Reports */}
          <Route
            path="reports"
            element={
              <PermissionGuard resource="REPORT" action="READ">
                <ReportsPage />
              </PermissionGuard>
            }
          />
        </Route>

        {/* ================= 404 ================= */}
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </BrowserRouter>
  );
}

export default App;
