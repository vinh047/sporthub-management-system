import { create } from 'zustand';
import { persist } from 'zustand/middleware';
import type { StaffPermission } from '../api/staffApi';

export type Role = 'ADMIN' | 'STAFF' | 'PLAYER';

export interface User {
    userId: number;
    fullName: string;
    phoneNumber: string;
    role: Role;
    facilityId: number | null;
    avatarUrl?: string | null;
}

interface AuthState {
    user: User | null;
    token: string | null;
    isAuthenticated: boolean;
    permissions: StaffPermission[];

    login: (user: User, token: string) => void;
    logout: () => void;
    updateUser: (updatedInfo: Partial<User>) => void;
    setPermissions: (permissions: StaffPermission[]) => void;
    hasPermission: (resource: string, action?: string) => boolean;
    loadPermissions: () => Promise<void>;
    permissionsLoaded: boolean;
}

/** Đọc thời điểm hết hạn (exp, giây) trong JWT; token hỏng coi như hết hạn */
export function isTokenExpired(token: string, skewSeconds = 10): boolean {
    try {
        const payload = token.split('.')[1];
        if (!payload) return true;
        const json = atob(payload.replace(/-/g, '+').replace(/_/g, '/'));
        const { exp } = JSON.parse(json) as { exp?: number };
        if (typeof exp !== 'number') return false;
        return exp * 1000 <= Date.now() + skewSeconds * 1000;
    } catch {
        return true;
    }
}

export const useAuthStore = create<AuthState>()(
    persist(
        (set, get) => ({
            user: null,
            token: null,
            isAuthenticated: false,
            permissions: [],
            permissionsLoaded: false,

            login: (user, token) =>
                set({
                    user,
                    token,
                    isAuthenticated: true,
                    permissions: [],
                    permissionsLoaded: user.role !== 'STAFF',
                }),

            logout: () =>
                set({
                    user: null,
                    token: null,
                    isAuthenticated: false,
                    permissions: [],
                    permissionsLoaded: false,
                }),

            updateUser: (updatedInfo) =>
                set((state) => ({
                    user: state.user
                        ? { ...state.user, ...updatedInfo }
                        : null,
                })),

            setPermissions: (permissions) =>
                set({
                    permissions,
                    permissionsLoaded: true,
                }),

            // Chỉ kiểm tra quyền truy cập module ACCESS.
            // Giữ action để tương thích code frontend cũ.
            hasPermission: (resource, _action) => {
                const { user, permissions } = get();

                if (user?.role === 'ADMIN') return true;
                if (user?.role !== 'STAFF') return false;

                return permissions.some(
                    (permission) =>
                        permission.resource.toUpperCase() === resource.toUpperCase() &&
                        permission.action.toUpperCase() === 'ACCESS' &&
                        permission.effectiveIsGranted
                );
            },

            loadPermissions: async () => {
                const { user, isAuthenticated } = get();

                if (!isAuthenticated || user?.role !== 'STAFF') {
                    set({
                        permissions: [],
                        permissionsLoaded: true,
                    });
                    return;
                }

                set({ permissionsLoaded: false });

                try {
                    const { staffApi } = await import('../api/staffApi');
                    const permissions = await staffApi.getMyPermissions();

                    set({
                        permissions,
                        permissionsLoaded: true,
                    });
                } catch (error) {
                    set({
                        permissions: [],
                        permissionsLoaded: false,
                    });

                    throw error;
                }
            },
        }),
        {
            name: 'sporthub-auth',
            // Chỉ lưu token + thông tin hiển thị tối thiểu; quyền luôn tải lại từ máy chủ
            partialize: (state) => ({
                user: state.user,
                token: state.token,
                isAuthenticated: state.isAuthenticated,
            }),
            // Mở lại trình duyệt mà token đã hết hạn thì xoá phiên cũ
            onRehydrateStorage: () => (state) => {
                if (state?.token && isTokenExpired(state.token)) state.logout();
            },
        }
    )
);