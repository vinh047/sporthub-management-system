import type { ReactNode } from 'react';
import { Navigate } from 'react-router-dom';
import { useAuthStore } from '../store/authStore';

interface PermissionGuardProps {
    resource: string;
    action?: string;
    children: ReactNode;
    fallbackTo?: string;
}

export default function PermissionGuard({
    resource,
    children,
    fallbackTo = '/staff',
}: PermissionGuardProps) {
    const user = useAuthStore((state) => state.user);
    const permissionsLoaded = useAuthStore(
        (state) => state.permissionsLoaded,
    );
    const hasPermission = useAuthStore(
        (state) => state.hasPermission,
    );

    // Chờ tải quyền STAFF.
    if (user?.role === 'STAFF' && !permissionsLoaded) {
        return (
            <div className="flex min-h-[300px] items-center justify-center">
                <div className="text-sm text-gray-500">
                    Đang kiểm tra quyền truy cập...
                </div>
            </div>
        );
    }

    // Chỉ kiểm tra quyền ACCESS của module.
    if (!hasPermission(resource, 'ACCESS')) {
        return <Navigate to={fallbackTo} replace />;
    }

    return <>{children}</>;
}
