import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import type { LucideIcon } from 'lucide-react';
import {
  ArrowRight, BadgeDollarSign, Bell, Building, ChartColumn, Megaphone, ScanLine, ScrollText, Settings2, Store,
  Trophy, UserCog, Users, Wrench,
} from 'lucide-react';
import SystemStatus from '../../components/SystemStatus';
import TodayStats from '../../components/TodayStats';
import { facilityApi } from '../../api/facilityApi';
import type { Facility } from '../../api/facilityModels';

const TODAY_LABEL = new Date().toLocaleDateString('vi-VN', { weekday: 'long', day: '2-digit', month: '2-digit', year: 'numeric' });

const MODULES: { title: string; description: string; icon: LucideIcon; to: string }[] = [
  { title: 'Lễ tân / Check-in', description: 'Khách đặt sân hôm nay, check-in tại quầy', icon: ScanLine, to: '/admin/reception' },
  { title: 'Bán sân tại quầy', description: 'Đặt sân nhanh cho khách vãng lai', icon: Store, to: '/admin/pos' },
  { title: 'Cơ sở & sân', description: 'Thêm, sửa, ngừng hoạt động cơ sở và sân con', icon: Building, to: '/admin/facilities' },
  { title: 'Bảng giá', description: 'Giá giờ thường, cao điểm, phụ thu cuối tuần', icon: BadgeDollarSign, to: '/admin/pricing' },
  { title: 'Khóa sân bảo trì', description: 'Khóa sân theo khung giờ và ngày bảo trì', icon: Wrench, to: '/admin/maintenance' },
  { title: 'Khuyến mãi', description: 'Tạo mã giảm giá, cấu hình voucher giờ thấp điểm', icon: Megaphone, to: '/admin/promotions' },
  { title: 'Nhân viên & phân quyền', description: 'Gán chi nhánh, cấp hoặc tước quyền', icon: UserCog, to: '/admin/staff' },
  { title: 'Người chơi', description: 'Tìm kiếm, khóa hoặc mở khóa tài khoản', icon: Users, to: '/admin/players' },
  { title: 'Buổi chơi Social', description: 'Tạo và quản lý buổi chơi cộng đồng', icon: Users, to: '/admin/social' },
  { title: 'Giải đấu', description: 'Tạo giải, mở đăng ký đội, quản lý nhánh và tỉ số', icon: Trophy, to: '/admin/tournaments' },
  { title: 'Báo cáo', description: 'Doanh thu, tỷ lệ lấp đầy sân', icon: ChartColumn, to: '/admin/reports' },
  { title: 'Thông báo & CRM', description: 'Quản lý mẫu thông báo và nội dung chăm sóc khách hàng', icon: Bell, to: '/admin/notifications' },
  { title: 'Cấu hình hệ thống', description: 'Điều chỉnh các tham số vận hành', icon: Settings2, to: '/admin/settings' },
  { title: 'Nhật ký thao tác', description: 'Theo dõi thao tác ghi dữ liệu của nhân viên và quản trị viên', icon: ScrollText, to: '/admin/audit-logs' },
];

/** Màn hình tổng quan của quản trị viên */
export default function AdminHomePage() {
  const [facilityId, setFacilityId] = useState(1);
  const [facilities, setFacilities] = useState<Facility[]>([]);

  // Chọn cơ sở theo tên thay vì gõ mã số; lỗi tải danh sách thì vẫn dùng cơ sở mặc định
  useEffect(() => {
    let active = true;
    facilityApi
      .getFacilities()
      .then((rows) => {
        if (!active) return;
        setFacilities(rows);
        if (rows.length && !rows.some((f) => f.id === 1)) setFacilityId(rows[0].id);
      })
      .catch(() => undefined);
    return () => {
      active = false;
    };
  }, []);

  return (
    <div className="space-y-8 animate-fade-in">
      <section className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <p className="text-sm text-gray-500 capitalize">{TODAY_LABEL}</p>
          <h2 className="text-xl font-bold sm:text-2xl">Tổng quan hệ thống</h2>
        </div>
        <label className="flex w-full min-w-0 items-center gap-2 rounded-xl border border-gray-200 bg-white px-3 py-1.5 text-sm shadow-sm sm:w-auto">
          <Building size={16} className="shrink-0 text-gray-400" aria-hidden="true" />
          <span className="shrink-0">Cơ sở</span>
          {facilities.length > 0 ? (
            <select
              value={facilityId}
              onChange={(e) => setFacilityId(Number(e.target.value))}
              className="min-h-9 min-w-0 flex-1 rounded-md border border-gray-200 bg-white px-2 focus:border-red-600 focus:outline-none sm:max-w-[240px]"
            >
              {facilities.map((f) => (
                <option key={f.id} value={f.id}>
                  {f.name}
                </option>
              ))}
            </select>
          ) : (
            <input
              type="number"
              inputMode="numeric"
              min={1}
              value={facilityId}
              onChange={(e) => setFacilityId(Math.max(1, Math.floor(Number(e.target.value))) || 1)}
              className="min-h-9 w-16 rounded-md border border-gray-200 px-2 focus:border-red-600 focus:outline-none"
            />
          )}
        </label>
      </section>

      <TodayStats facilityId={facilityId} showUpcoming={false} />

      <section>
        <h3 className="mb-4 text-lg font-bold">Phân hệ quản trị</h3>
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          {MODULES.map((m) => <ModuleTile key={m.title} {...m} />)}
        </div>
      </section>

      <SystemStatus />
    </div>
  );
}

function ModuleTile({ title, description, icon: Icon, to }: (typeof MODULES)[number]) {
  const inner = (
    <>
      <div className="flex items-start justify-between">
        <span className="grid h-11 w-11 shrink-0 place-items-center rounded-xl bg-red-50 text-red-700">
          <Icon size={20} />
        </span>
        <ArrowRight size={18} aria-hidden="true" className="text-gray-300 transition group-hover:translate-x-0.5 group-hover:text-red-600" />
      </div>
      <h4 className="mt-4 font-semibold text-gray-900">{title}</h4>
      <p className="mt-1 text-sm text-gray-500">{description}</p>
    </>
  );
  const cls = 'group block rounded-2xl border border-gray-100 bg-white p-4 sm:p-5 text-left shadow-sm transition hover:-translate-y-0.5 hover:border-red-100 hover:shadow-md';
  return <Link to={to} className={cls}>{inner}</Link>;
}
