import { useState } from "react";
import { Link, useLocation, useNavigate } from "react-router-dom";
import toast from "react-hot-toast";
import { Clock, Mail, MapPin, Menu, Phone, X } from "lucide-react";
import Brand from "./Brand";
import { useAuthStore } from "../store/authStore";
import { homePathFor } from "../utils/roleHome";

const CONTACT = {
  name: "Hệ thống đặt sân SportHub",
  hotline: "0900 000 000",
  email: "lienhe@sporthub.vn",
};

const CURRENT_YEAR = new Date().getFullYear();

type NavItem =
  | { label: string; href: string }
  | { label: string; to: string };

const NAV: NavItem[] = [
  { label: "Trang chủ", href: "#top" },
  { label: "Tìm sân", href: "#quick-search" },
  { label: "Cơ sở & bảng giá", to: "/facilities" },
  { label: "Lịch đặt sân", to: "/player/booking" },
  { label: "Social", to: "/social" },
  { label: "Giải đấu", to: "/tournaments" },
  { label: "Ưu đãi", to: "/vouchers" },
  { label: "Hướng dẫn", href: "#huong-dan" },
  { label: "Liên hệ", href: "#lien-he" },
];

export function PublicSiteHeader() {
  const { isAuthenticated, user } = useAuthStore();
  const location = useLocation();
  const navigate = useNavigate();
  const [open, setOpen] = useState(false);
  // Máy tính: chữ gọn để 9 mục vừa một hàng; điện thoại: mục cao ≥ 40px dễ chạm
  const desktopLinkClass =
    "px-2 py-2 rounded-md text-sm text-text hover:text-primary whitespace-nowrap";
  const mobileLinkClass =
    "flex min-h-11 items-center px-3 rounded-md text-[15px] text-text hover:bg-surface hover:text-primary";

  const hrefFor = (href: string) =>
    location.pathname === "/" || location.pathname === "/home" ? href : `/${href}`;
  const visibleNav = NAV.filter(
    (item) =>
      (!isAuthenticated || item.label !== "Trang chủ") &&
      (item.label !== "Lịch đặt sân" || (isAuthenticated && user?.role === "PLAYER")),
  );
  const renderLinks = (linkClass: string) =>
    visibleNav.map((item) =>
      "href" in item ? (
        <a
          key={item.label}
          href={hrefFor(item.href)}
          onClick={() => setOpen(false)}
          className={linkClass}
        >
          {item.label}
        </a>
      ) : (
        <Link
          key={item.label}
          to={item.to}
          onClick={() => setOpen(false)}
          className={linkClass}
        >
          {item.label}
        </Link>
      ),
    );
  const goToBooking = () => {
    if (isAuthenticated && user?.role !== "PLAYER") {
      toast.error("Chức năng đặt sân dành cho tài khoản người chơi.");
      return;
    }
    if (!isAuthenticated) {
      toast("Vui lòng đăng nhập để đặt sân.");
      navigate("/login", { state: { from: { pathname: "/player/booking" } } });
      return;
    }
    navigate("/player/booking");
  };

  return (
    <>
      <div className="bg-[#2a0707] text-red-50/90 text-sm">
        <div className="max-w-6xl mx-auto px-3 sm:px-4 h-10 flex items-center justify-between gap-4">
          <div className="flex items-center gap-5 min-w-0 overflow-hidden">
            <span className="flex min-w-0 items-center gap-1.5">
              <MapPin size={14} className="shrink-0" />
              <span className="truncate">{CONTACT.name}</span>
            </span>
            <span className="hidden md:flex items-center gap-1.5 whitespace-nowrap">
              <Phone size={14} />
              Hotline: {CONTACT.hotline}
            </span>
          </div>
          <div className="flex items-center gap-4 shrink-0">
            {isAuthenticated && user ? (
              <Link
                to={homePathFor(user.role)}
                className="text-red-50 hover:text-white"
              >
                Vào trang của tôi
              </Link>
            ) : (
                <Link to="/login" className="text-red-50 hover:text-white">
                  Đăng nhập
                </Link>
            )}
          </div>
        </div>
      </div>
      <header className="sticky top-0 z-30 bg-background/95 backdrop-blur border-b border-border">
        <div className="max-w-6xl mx-auto px-3 sm:px-4 h-16 flex items-center justify-between gap-2 sm:gap-4">
          <Link to="/home" className="shrink-0">
            <Brand />
          </Link>
          <nav aria-label="Điều hướng chính" className="hidden xl:flex items-center gap-0.5">
            {renderLinks(desktopLinkClass)}
          </nav>
          <div className="flex shrink-0 items-center gap-2">
            <button
              type="button"
              onClick={goToBooking}
              className="btn btn-primary min-h-10 whitespace-nowrap px-3 py-2.5 text-sm font-semibold shadow-md sm:px-5 sm:text-base"
            >
              Đặt sân ngay
            </button>
            <button
              type="button"
              className="xl:hidden btn h-10 w-10 shrink-0 border border-border p-0"
              onClick={() => setOpen((value) => !value)}
              aria-label={open ? "Đóng menu" : "Mở menu"}
              aria-expanded={open}
              aria-controls="public-mobile-nav"
            >
              {open ? <X size={20} /> : <Menu size={20} />}
            </button>
          </div>
        </div>
        {open && (
          <nav id="public-mobile-nav" aria-label="Điều hướng chính" className="xl:hidden max-h-[70vh] overflow-y-auto border-t border-border px-4 py-2 flex flex-col">
            {renderLinks(mobileLinkClass)}
          </nav>
        )}
      </header>
    </>
  );
}

export function PublicSiteFooter() {
  return (
    <footer id="lien-he" className="bg-[#2a0707] text-red-50/85 scroll-mt-24">
      <div className="max-w-6xl mx-auto px-4 py-12 grid gap-8 md:grid-cols-3">
        <div>
          <div className="mb-3">
            <Brand light />
          </div>
          <p className="text-sm">
            Hệ thống quản lý và đặt sân cho chuỗi cụm sân thể thao đa cơ sở.
          </p>
        </div>
        <div className="text-sm space-y-1">
          <p className="font-semibold text-white mb-2">Liên hệ</p>
          <p className="flex items-center gap-2">
            <Phone size={15} />
            Hotline: {CONTACT.hotline}
          </p>
          <p className="flex items-center gap-2 break-all">
            <Mail size={15} className="shrink-0" />
            Email: {CONTACT.email}
          </p>
          <p className="flex items-center gap-2">
            <Clock size={15} />
            Mở cửa: 06:00 – 23:00 hằng ngày
          </p>
        </div>
        <div className="text-sm space-y-1">
          <p className="font-semibold text-white mb-2">Tài khoản</p>
          <Link
            to="/register"
            className="block text-red-50/85 hover:text-white"
          >
            Đăng ký người chơi
          </Link>
          <Link to="/login" className="block text-red-50/85 hover:text-white">
            Đăng nhập
          </Link>
        </div>
      </div>
      <p className="text-center text-xs text-red-100/60 pb-6">
        © {CURRENT_YEAR} SportHub · Đồ án Nhóm 11
      </p>
    </footer>
  );
}
