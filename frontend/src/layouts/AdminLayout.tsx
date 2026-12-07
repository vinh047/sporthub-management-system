
import { NavLink, Outlet, useLocation } from 'react-router-dom';
import type { LucideIcon } from 'lucide-react';
import {
    BadgeDollarSign,
    Building,
    CalendarDays,
    ChartColumn,
    LayoutDashboard,
    Megaphone,
    Bell,
    ScrollText,
    ScanLine,
    Settings2,
    Store,
    Trophy,
    UserCog,
    Users,
    Wrench,
} from 'lucide-react';

import Brand from '../components/Brand';
import UserMenu from '../components/UserMenu';
import { notifyComingSoon, ownerOf } from '../utils/comingSoon';
import type { FeatureKey } from '../utils/comingSoon';
import { useAuthStore } from '../store/authStore';

type Area = 'staff' | 'admin';

type MenuItem = {
    to: string;
    label: string;
    icon: LucideIcon;
    feature?: FeatureKey;
    permissions?: string[];
};

type MenuGroup = {
    title: string;
    items: MenuItem[];
};

const staff: Record<Area, MenuGroup[]> = {
    staff: [
        {
            title: 'Ca làm',
            items: [
                {
                    to: '/staff',
                    label: 'Tổng quan ca làm',
                    icon: LayoutDashboard,
                },
                {
                    to: '/staff/reception',
                    label: 'Lễ tân / Check-in',
                    icon: ScanLine,
                    permissions: ['BOOKING'],
                },
                {
                    to: '/staff/pos',
                    label: 'Bán sân tại quầy',
                    icon: Store,
                    permissions: ['POS'],
                },
                {
                    to: '/staff/schedule',
                    label: 'Lịch sân hôm nay',
                    icon: CalendarDays,
                    feature: 'schedule',
                    permissions: ['COURT'],
                },
            ],
        },
        {
            title: 'Vận hành',
            items: [
                {
                    to: '/staff/maintenance',
                    label: 'Khóa sân bảo trì',
                    icon: Wrench,
                    permissions: ['COURT'],
                },
                {
                    to: '/staff/social',
                    label: 'Buổi chơi Social & điểm danh',
                    icon: Users,
                    permissions: ['SOCIAL'],
                },
                {
                    to: '/staff/tournaments',
                    label: 'Quản lý giải, nhánh & tỉ số',
                    icon: Trophy,
                    permissions: ['TOURNAMENT'],
                },
            ],
        },
        {
            title: 'Quản lý',
            items: [
                {
                    to: '/staff/players',
                    label: 'Người chơi',
                    icon: Users,
                    permissions: ['PLAYER'],
                },
                {
                    to: '/staff/reports',
                    label: 'Báo cáo',
                    icon: ChartColumn,
                    permissions: ['REPORT'],
                },
            ],
        },
    ],

    admin: [
        {
            title: 'Tổng quan',
            items: [
                {
                    to: '/admin',
                    label: 'Bảng điều khiển',
                    icon: LayoutDashboard,
                },
                {
                    to: '/admin/reports',
                    label: 'Báo cáo',
                    icon: ChartColumn,
                },
            ],
        },
        {
            title: 'Vận hành',
            items: [
                {
                    to: '/admin/reception',
                    label: 'Lễ tân / Check-in',
                    icon: ScanLine,
                },
                {
                    to: '/admin/pos',
                    label: 'Bán sân tại quầy',
                    icon: Store,
                },
                {
                    to: '/admin/maintenance',
                    label: 'Khóa sân bảo trì',
                    icon: Wrench,
                },
            ],
        },
        {
            title: 'Danh mục',
            items: [
                {
                    to: '/admin/facilities',
                    label: 'Cơ sở & sân',
                    icon: Building,
                },
                {
                    to: '/admin/pricing',
                    label: 'Bảng giá',
                    icon: BadgeDollarSign,
                },
                {
                    to: '/admin/promotions',
                    label: 'Khuyến mãi',
                    icon: Megaphone,
                },
            ],
        },
        {
            title: 'Hoạt động',
            items: [
                {
                    to: '/admin/social',
                    label: 'Buổi chơi Social',
                    icon: Users,
                },
                {
                    to: '/admin/tournaments',
                    label: 'Giải đấu',
                    icon: Trophy,
                },
            ],
        },
        {
            title: 'Tài khoản',
            items: [
                {
                    to: '/admin/staff',
                    label: 'Nhân viên & phân quyền',
                    icon: UserCog,
                },
                {
                    to: '/admin/players',
                    label: 'Người chơi',
                    icon: Users,
                },
            ],
        },
        {
            title: 'Hệ thống',
            items: [
                {
                    to: '/admin/notifications',
                    label: 'Thông báo & CRM',
                    icon: Bell,
                },
                {
                    to: '/admin/settings',
                    label: 'Cấu hình hệ thống',
                    icon: Settings2,
                },
                {
                    to: '/admin/audit-logs',
                    label: 'Nhật ký thao tác',
                    icon: ScrollText,
                },
            ],
        },
    ],
};

const SUBTITLE: Record<Area, string> = {
    staff: 'Khu vực nhân viên',
    admin: 'Khu vực quản trị',
};

export default function AdminLayout({ area }: { area: Area }) {
    const { pathname } = useLocation();

    const user = useAuthStore((state) => state.user);
    const hasPermission = useAuthStore(
        (state) => state.hasPermission,
    );
    const permissionsLoaded = useAuthStore(
        (state) => state.permissionsLoaded,
    );

    const visibleGroups =
        area === 'admin'
            ? staff.admin
            : staff.staff
                .map((group) => ({
                    ...group,
                    items: group.items.filter((item) => {
                        // Tổng quan ca làm không cần quyền module.
                        if (!item.permissions?.length) {
                            return true;
                        }

                        // Chờ tải quyền STAFF xong mới lọc menu.
                        if (
                            user?.role === 'STAFF' &&
                            !permissionsLoaded
                        ) {
                            return false;
                        }

                        // Menu chỉ hiển thị khi có đủ quyền ACCESS.
                        return item.permissions.every((resource) =>
                            hasPermission(resource, 'ACCESS'),
                        );
                    }),
                }))
                .filter((group) => group.items.length > 0);

    const allItems = visibleGroups.flatMap(
        (group) => group.items,
    );

    const current = allItems.find(
        (item) => !item.feature && item.to === pathname,
    );

    return (
        <div className= "min-h-screen flex bg-white text-gray-900" >
        {/* Sidebar desktop */ }
        < aside className = "sticky top-0 hidden h-screen w-72 shrink-0 flex-col border-r border-gray-100 bg-white md:flex" >
            <div className="flex h-16 items-center border-b border-gray-100 px-5" >
                <Brand size="sm" />
                    </div>

                    < p className = "px-5 pt-4 text-xs font-medium text-gray-400" >
                    { SUBTITLE[area]}
                        </p>

                        < nav className = "flex-1 overflow-y-auto px-3 pb-6" >
                        {
                            visibleGroups.map((group) => (
                                <div key= { group.title } className = "mt-4" >
                                <p className="mb-1 px-3 text-[11px] font-semibold uppercase tracking-wider text-gray-400" >
                                { group.title }
                                </p>

                            < div className = "space-y-0.5" >
                            {
                                group.items.map((item) => (
                                    <SideItem
                                        key= {`${item.to}-${item.label}`}
                                        item = { item }
                                        area = { area }
                                />
                                ))
                        }
                            </div>
                            </div>
                    ))
}
</nav>
    </aside>

{/* Nội dung chính */ }
<div className="flex min-w-0 flex-1 flex-col bg-white" >
    <header className="sticky top-0 z-20 flex h-16 items-center justify-between border-b border-gray-100 bg-white/90 px-4 backdrop-blur md:px-6" >
        <div className="flex min-w-0 items-center gap-3" >
            <span className="md:hidden" >
                <Brand size="sm" />
                    </span>

                    < h1 className = "hidden truncate text-lg font-semibold md:block" >
                    { current?.label ?? SUBTITLE[area]}
</h1>
    </div>

    < UserMenu />
    </header>

{/* Menu cuộn ngang trên mobile */ }
<nav className="flex gap-1 overflow-x-auto border-b border-gray-100 bg-white px-2 py-2 [scrollbar-width:none] md:hidden" >
{
    allItems.map((item) => (
        <SideItem
                            key= {`${item.to}-${item.label}`}
item = { item }
area = { area }
compact
    />
                    ))}
</nav>

    < main className = "flex-1 p-4 md:p-8" >
        <Outlet />
        </main>
        </div>
        </div>
    );
}

function SideItem({
    item,
    area,
    compact = false,
}: {
    item: MenuItem;
    area: Area;
    compact?: boolean;
}) {
    const {
        to,
        label,
        icon: Icon,
        feature,
    } = item;

    const base = [
        'flex items-center gap-3 rounded-xl text-sm font-medium transition',
        compact
            ? 'px-3 py-1.5 whitespace-nowrap'
            : 'w-full px-3 py-2.5',
    ].join(' ');

    // Mục chưa hoàn thành: hiện thông báo người phụ trách.
    if (feature) {
        return (
            <button
                type= "button"
        onClick = {() => notifyComingSoon(feature)
    }
    className = {`${base} text-left text-gray-500 hover:bg-gray-50 hover:text-gray-800`
}
title = "Chưa làm – bấm để xem ai phụ trách"
    >
    <Icon size={ 18 } className = "shrink-0" />

        <span className="flex-1" > { label } </span>

{
    !compact && (
        <span className="rounded-md bg-gray-100 px-1.5 py-0.5 text-[10px] font-semibold text-gray-500" >
        { ownerOf(feature) }
            </span>
                )
}
</button>
        );
    }

return (
    <NavLink
            to= { to }
end = { to === `/${area}`}
className = {({ isActive }) =>
`${base} ${isActive
        ? 'bg-red-50 text-red-700 shadow-[inset_3px_0_0_0] shadow-red-600'
        : 'text-gray-600 hover:bg-gray-50 hover:text-gray-900'
    }`
            }
        >
    <Icon size={ 18 } className = "shrink-0" />
        <span className="flex-1" > { label } </span>
            </NavLink>
    );
}
