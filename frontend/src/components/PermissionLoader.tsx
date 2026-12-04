
import { useEffect } from 'react';
import { useAuthStore } from '../store/authStore';

export default function PermissionLoader() {
    const user = useAuthStore((state) => state.user);
    const isAuthenticated = useAuthStore(
        (state) => state.isAuthenticated
    );
    const loadPermissions = useAuthStore(
        (state) => state.loadPermissions
    );
    const setPermissions = useAuthStore(
        (state) => state.setPermissions
    );

    useEffect(() => {
        if (!isAuthenticated || user?.role !== 'STAFF') {
            setPermissions([]);
            return;
        }

        loadPermissions().catch((error) => {
            console.error('Không thể tải quyền nhân viên:', error);
            setPermissions([]);
        });
    }, [
        isAuthenticated,
        user?.userId,
        user?.role,
        loadPermissions,
        setPermissions
    ]);

    return null;
}
