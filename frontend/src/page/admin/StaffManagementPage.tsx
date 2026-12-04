
import { useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import {
    Plus,
    Search,
    Pencil,
    UserX,
    RefreshCw,
    Users,
    ShieldCheck,
    RotateCcw,
} from 'lucide-react';

import { staffApi } from '../../api/staffApi';
import type {
    StaffProfile,
    CreateStaffProfileRequest,
    UpdateStaffProfileRequest,
    StaffPermission,
} from '../../api/staffApi';

import { facilityApi } from '../../api/facilityApi';
import type { Facility } from '../../api/facilityModels';

interface StaffForm {
    fullName: string;
    phoneNumber: string;
    password: string;
    position: string;
    managedFacilityId: string;
    isActive: boolean;
}

const initialForm: StaffForm = {
    fullName: '',
    phoneNumber: '',
    password: '',
    position: '',
    managedFacilityId: '',
    isActive: true,
};

export default function StaffManagementPage() {
    const [staffList, setStaffList] = useState<StaffProfile[]>([]);
    const [facilities, setFacilities] = useState<Facility[]>([]);
    const [searchText, setSearchText] = useState('');
    const [loading, setLoading] = useState(true);
    const [saving, setSaving] = useState(false);

    const [showForm, setShowForm] = useState(false);
    const [editingStaff, setEditingStaff] = useState<StaffProfile | null>(null);
    const [form, setForm] = useState<StaffForm>(initialForm);

    // State phân quyền
    const [permissionStaff, setPermissionStaff] = useState<StaffProfile | null>(null);
    const [permissions, setPermissions] = useState<StaffPermission[]>([]);
    const [permissionsLoading, setPermissionsLoading] = useState(false);
    const [permissionSavingId, setPermissionSavingId] = useState<number | null>(null);

    useEffect(() => {
        loadData();
    }, []);

    // Tải danh sách nhân viên và cơ sở
    const loadData = async () => {
        try {
            setLoading(true);

            const [staff, facilityList] = await Promise.all([
                staffApi.getAll(),
                facilityApi.getFacilities(),
            ]);

            setStaffList(staff);
            setFacilities(facilityList);
        } catch (error) {
            toast.error(
                error instanceof Error
                    ? error.message
                    : 'Không thể tải dữ liệu.',
            );
        } finally {
            setLoading(false);
        }
    };

    // Mở form thêm mới
    const openCreateForm = () => {
        setEditingStaff(null);
        setForm(initialForm);
        setShowForm(true);
    };

    // Mở form chỉnh sửa
    const openEditForm = (staff: StaffProfile) => {
        setEditingStaff(staff);

        setForm({
            fullName: staff.fullName,
            phoneNumber: staff.phoneNumber,
            password: '',
            position: staff.position,
            managedFacilityId: staff.managedFacilityId?.toString() ?? '',
            isActive: staff.isActive,
        });

        setShowForm(true);
    };

    // Cập nhật giá trị form
    const handleChange = (
        event: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>,
    ) => {
        const { name, value } = event.target;

        if (name === 'isActive' && event.target instanceof HTMLInputElement) {
            const checked = event.target.checked;

            setForm((prev) => ({
                ...prev,
                isActive: checked,
            }));
            return;
        }

        setForm((prev) => ({
            ...prev,
            [name]: value,
        }));
    };

    // Thêm hoặc cập nhật nhân viên
    const handleSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
        event.preventDefault();

        if (
            !form.fullName.trim() ||
            !form.phoneNumber.trim() ||
            !form.position.trim()
        ) {
            toast.error('Vui lòng nhập đầy đủ thông tin.');
            return;
        }

        if (!editingStaff && !form.password.trim()) {
            toast.error('Vui lòng nhập mật khẩu cho nhân viên.');
            return;
        }

        const facilityId = form.managedFacilityId
            ? Number(form.managedFacilityId)
            : null;

        try {
            setSaving(true);

            if (editingStaff) {
                const data: UpdateStaffProfileRequest = {
                    fullName: form.fullName.trim(),
                    phoneNumber: form.phoneNumber.trim(),
                    position: form.position.trim(),
                    managedFacilityId: facilityId,
                    isActive: form.isActive,
                };

                await staffApi.update(editingStaff.userId, data);
                toast.success('Cập nhật nhân viên thành công!');
            } else {
                const data: CreateStaffProfileRequest = {
                    fullName: form.fullName.trim(),
                    phoneNumber: form.phoneNumber.trim(),
                    password: form.password,
                    position: form.position.trim(),
                    managedFacilityId: facilityId,
                };

                await staffApi.create(data);
                toast.success('Thêm nhân viên thành công!');
            }

            setShowForm(false);
            setForm(initialForm);
            setEditingStaff(null);

            await loadData();
        } catch (error) {
            toast.error(
                error instanceof Error
                    ? error.message
                    : 'Không thể lưu thông tin nhân viên.',
            );
        } finally {
            setSaving(false);
        }
    };

    // Vô hiệu hóa nhân viên
    const handleDeactivate = async (staff: StaffProfile) => {
        const confirmed = window.confirm(
            `Bạn có chắc muốn vô hiệu hóa nhân viên "${staff.fullName}" không?`,
        );

        if (!confirmed) return;

        try {
            await staffApi.delete(staff.userId);
            toast.success('Đã vô hiệu hóa nhân viên.');
            await loadData();
        } catch (error) {
            toast.error(
                error instanceof Error
                    ? error.message
                    : 'Không thể vô hiệu hóa nhân viên.',
            );
        }
    };

    // Mở cửa sổ phân quyền
    const openPermissionModal = async (staff: StaffProfile) => {
        setPermissionStaff(staff);
        setPermissions([]);
        setPermissionsLoading(true);

        try {
            const data = await staffApi.getPermissions(staff.userId);
            setPermissions(data);
        } catch (error) {
            toast.error(
                error instanceof Error
                    ? error.message
                    : 'Không thể tải danh sách quyền.',
            );
        } finally {
            setPermissionsLoading(false);
        }
    };

    // Tải lại quyền của nhân viên đang chọn
    const reloadPermissions = async (staffUserId: number) => {
        const data = await staffApi.getPermissions(staffUserId);
        setPermissions(data);
    };

    // Bật hoặc tắt quyền
    const handlePermissionToggle = async (permission: StaffPermission) => {
        if (!permissionStaff) return;

        const staffUserId = permissionStaff.userId;
        const desiredGranted = !permission.effectiveIsGranted;

        try {
            setPermissionSavingId(permission.permissionId);

            // Nếu trạng thái mới trùng với quyền mặc định thì xóa override.
            if (desiredGranted === permission.isDefaultGranted) {
                await staffApi.removePermission(
                    staffUserId,
                    permission.permissionId,
                );
            } else {
                await staffApi.updatePermission(staffUserId, {
                    permissionId: permission.permissionId,
                    isGranted: desiredGranted,
                });
            }

            await reloadPermissions(staffUserId);
            toast.success('Cập nhật quyền thành công!');
        } catch (error) {
            toast.error(
                error instanceof Error
                    ? error.message
                    : 'Không thể cập nhật quyền.',
            );
        } finally {
            setPermissionSavingId(null);
        }
    };

    // Khôi phục quyền mặc định
    const handleResetPermission = async (permission: StaffPermission) => {
        if (!permissionStaff) return;

        const staffUserId = permissionStaff.userId;

        try {
            setPermissionSavingId(permission.permissionId);

            await staffApi.removePermission(
                staffUserId,
                permission.permissionId,
            );

            await reloadPermissions(staffUserId);
            toast.success('Đã khôi phục quyền mặc định.');
        } catch (error) {
            toast.error(
                error instanceof Error
                    ? error.message
                    : 'Không thể khôi phục quyền.',
            );
        } finally {
            setPermissionSavingId(null);
        }
    };

    // Nhóm quyền theo tài nguyên
    const permissionGroups = permissions.reduce<
        Record<string, StaffPermission[]>
    >((groups, permission) => {
        if (!groups[permission.resource]) {
            groups[permission.resource] = [];
        }

        groups[permission.resource].push(permission);
        return groups;
    }, {});

    // Tìm kiếm
    const filteredStaff = staffList.filter((staff) => {
        const keyword = searchText.toLowerCase().trim();

        return (
            staff.fullName.toLowerCase().includes(keyword) ||
            staff.phoneNumber.toLowerCase().includes(keyword) ||
            staff.position.toLowerCase().includes(keyword)
        );
    });

    const activeCount = staffList.filter((staff) => staff.isActive).length;
    const inactiveCount = staffList.length - activeCount;

    const grantedCount = permissions.filter(
        (permission) => permission.effectiveIsGranted,
    ).length;

    return (
        <div className= "space-y-6" >
        {/* Tiêu đề */ }
        < div className = "flex flex-col justify-between gap-4 sm:flex-row sm:items-center" >
            <div>
            <p className="text-sm font-medium text-blue-600" >
                SPORT HUB / QUẢN TRỊ
                    </p>

                    < h1 className = "mt-2 text-3xl font-bold text-gray-900" >
                        Quản lý nhân viên
                            </h1>

                            < p className = "mt-2 text-gray-500" >
                                Quản lý tài khoản, thông tin và quyền nhân viên hệ thống.
                    </p>
                                    </div>

                                    < button
    onClick = { openCreateForm }
    className = "flex items-center justify-center gap-2 rounded-xl bg-blue-600 px-5 py-3 font-semibold text-white transition hover:bg-blue-700"
        >
        <Plus size={ 19 } />
                    Thêm nhân viên
        </button>
        </div>

    {/* Thống kê */ }
    <div className="grid grid-cols-1 gap-4 sm:grid-cols-3" >
        <StatCard
                    title="Tổng nhân viên"
    value = { staffList.length }
    icon = {< Users size = { 22} />}
                />

    < StatCard
title = "Đang hoạt động"
value = { activeCount }
icon = {< Users size = { 22} />}
                />

    < StatCard
title = "Đã vô hiệu hóa"
value = { inactiveCount }
icon = {< UserX size = { 22} />}
                />
    </div>

{/* Danh sách nhân viên */ }
<section className="overflow-hidden rounded-2xl border border-gray-200 bg-white shadow-sm" >
    <div className="flex flex-col justify-between gap-3 border-b border-gray-100 p-5 sm:flex-row sm:items-center" >
        <h2 className="text-lg font-bold text-gray-900" >
            Danh sách nhân viên
                </h2>

                < div className = "flex gap-2" >
                    <div className="relative" >
                        <Search
                                size={ 18 }
className = "absolute left-3 top-1/2 -translate-y-1/2 text-gray-400"
    />

    <input
                                value={ searchText }
onChange = {(event) =>
setSearchText(event.target.value)
                                }
placeholder = "Tìm tên, số điện thoại..."
className = "w-full rounded-xl border border-gray-200 py-2.5 pl-10 pr-3 text-sm outline-none focus:border-blue-500 sm:w-64"
    />
    </div>

    < button
onClick = { loadData }
disabled = { loading }
title = "Tải lại dữ liệu"
className = "rounded-xl border border-gray-200 px-3 text-gray-600 hover:bg-gray-50 disabled:opacity-50"
    >
    <RefreshCw size={ 18 } />
        </button>
        </div>
        </div>

{
    loading ? (
        <div className= "p-12 text-center text-gray-500" >
        Đang tải danh sách nhân viên...
    </div>
                ) : filteredStaff.length === 0 ? (
        <div className= "p-12 text-center text-gray-500" >
        Không tìm thấy nhân viên nào.
                    </div>
                ) : (
        <div className= "overflow-x-auto" >
        <table className="w-full min-w-[950px] text-left text-sm" >
            <thead className="bg-gray-50 text-gray-500" >
                <tr>
                <th className="px-5 py-4 font-semibold" >
                    Nhân viên
                        </th>
                        < th className = "px-5 py-4 font-semibold" >
                            Số điện thoại
                                </th>
                                < th className = "px-5 py-4 font-semibold" >
                                    Chức vụ
                                        </th>
                                        < th className = "px-5 py-4 font-semibold" >
                                            Cơ sở
                                                </th>
                                                < th className = "px-5 py-4 font-semibold" >
                                                    Trạng thái
                                                        </th>
                                                        < th className = "px-5 py-4 text-right font-semibold" >
                                                            Thao tác
                                                                </th>
                                                                </tr>
                                                                </thead>

                                                                < tbody className = "divide-y divide-gray-100" >
                                                                    {
                                                                        filteredStaff.map((staff) => (
                                                                            <tr
                                        key= { staff.userId }
                                        className = "hover:bg-gray-50"
                                                                            >
                                                                            <td className="px-5 py-4" >
                                                                        <div className="font-semibold text-gray-900" >
                                                                        { staff.fullName }
                                                                        </div>
                                                                        < div className = "mt-1 text-xs text-gray-400" >
                                                                        ID: { staff.userId }
                                                                        </div>
                                                                        </td>

                                                                        < td className = "px-5 py-4 text-gray-600" >
                                                                        { staff.phoneNumber }
                                                                        </td>

                                                                        < td className = "px-5 py-4 text-gray-600" >
                                                                        { staff.position }
                                                                        </td>

                                                                        < td className = "px-5 py-4 text-gray-600" >
                                                                        { staff.facilityName || 'Chưa phân công' }
                                                                        </td>

                                                                        < td className = "px-5 py-4" >
                                                                        {
                                                                            staff.isActive ? (
                                                                                <span className= "rounded-full bg-green-50 px-3 py-1 text-xs font-medium text-green-700" >
                                                                                Đang hoạt động
                                                                                </ span >
                                            ) : (
                                                                                    <span className="rounded-full bg-gray-100 px-3 py-1 text-xs font-medium text-gray-600" >
                                                                                Đã vô hiệu hóa
                                                                                </span>
                                                                                )
}
</td>

    < td className = "px-5 py-4" >
        <div className="flex justify-end gap-2" >
            <button
                                                    onClick={
    () =>
        openPermissionModal(staff)
}
title = "Phân quyền"
className = "rounded-lg border border-gray-200 p-2 text-purple-600 hover:bg-purple-50"
    >
    <ShieldCheck size={ 17 } />
        </button>

        < button
onClick = {() =>
openEditForm(staff)
                                                    }
title = "Chỉnh sửa"
className = "rounded-lg border border-gray-200 p-2 text-blue-600 hover:bg-blue-50"
    >
    <Pencil size={ 17 } />
        </button>

{
    staff.isActive && (
        <button
                                                        onClick={
        () =>
            handleDeactivate(staff)
    }
    title = "Vô hiệu hóa"
    className = "rounded-lg border border-gray-200 p-2 text-red-600 hover:bg-red-50"
        >
        <UserX size={ 17 } />
            </button>
                                                )
}
</div>
    </td>
    </tr>
                                ))}
</tbody>
    </table>
    </div>
                )}

<div className="border-t border-gray-100 px-5 py-4 text-sm text-gray-500" >
    Hiển thị { filteredStaff.length } / {staffList.length} nhân viên
        </div>
        </section>

{/* Form thêm / sửa nhân viên */ }
{
    showForm && (
        <div className="fixed inset-0 z-50 flex items-center justify-center overflow-y-auto bg-black/40 p-4" >
            <div className="my-auto w-full max-w-xl rounded-2xl bg-white p-6 shadow-xl" >
                <div className="mb-6 flex items-center justify-between" >
                    <h2 className="text-xl font-bold text-gray-900" >
                    {
                        editingStaff
                        ? 'Cập nhật nhân viên'
                            : 'Thêm nhân viên mới'
                    }
                        </h2>

                        < button
    onClick = {() => setShowForm(false)
}
className = "text-2xl text-gray-400 hover:text-gray-700"
    >
                                ×
</button>
    </div>

    < form
onSubmit = { handleSubmit }
className = "space-y-4"
    >
    <FormInput
                                label="Họ và tên"
name = "fullName"
value = { form.fullName }
onChange = { handleChange }
placeholder = "Nhập họ và tên"
    />

    <FormInput
                                label="Số điện thoại"
name = "phoneNumber"
value = { form.phoneNumber }
onChange = { handleChange }
placeholder = "Nhập số điện thoại"
    />

    {!editingStaff && (
        <FormInput
                                    label="Mật khẩu"
name = "password"
type = "password"
value = { form.password }
onChange = { handleChange }
placeholder = "Nhập mật khẩu ban đầu"
    />
                            )}

<FormInput
                                label="Chức vụ"
name = "position"
value = { form.position }
onChange = { handleChange }
placeholder = "Ví dụ: Lễ tân, Quản lý..."
    />

    <div>
    <label className="mb-2 block text-sm font-medium text-gray-700" >
        Cơ sở quản lý
            </label>

            < select
name = "managedFacilityId"
value = { form.managedFacilityId }
onChange = { handleChange }
className = "w-full rounded-xl border border-gray-300 bg-white px-4 py-3 outline-none focus:border-blue-500"
    >
    <option value="" >
        Chưa phân công cơ sở
            </option>

{
    facilities.map((facility) => (
        <option
                                            key= { facility.id }
                                            value = { facility.id }
        >
        { facility.name }
        </option>
    ))
}
</select>
    </div>

{
    editingStaff && (
        <label className="flex items-center gap-3 rounded-xl bg-gray-50 p-3" >
            <input
                                        type="checkbox"
    name = "isActive"
    checked = { form.isActive }
    onChange = { handleChange }
    className = "h-4 w-4 accent-blue-600"
        />
        <span className="text-sm font-medium text-gray-700" >
            Tài khoản đang hoạt động
                </span>
                </label>
                            )
}

<div className="flex justify-end gap-3 pt-4" >
    <button
                                    type="button"
onClick = {() => setShowForm(false)}
disabled = { saving }
className = "rounded-xl border border-gray-200 px-5 py-3 font-medium text-gray-600 hover:bg-gray-50"
    >
    Hủy
    </button>

    < button
type = "submit"
disabled = { saving }
className = "rounded-xl bg-blue-600 px-5 py-3 font-semibold text-white hover:bg-blue-700 disabled:opacity-50"
    >
{
    saving
    ? 'Đang lưu...'
        : editingStaff
            ? 'Lưu thay đổi'
            : 'Tạo nhân viên'
}
    </button>
    </div>
    </form>
    </div>
    </div>
            )}

{/* Modal phân quyền */ }
{
    permissionStaff && (
        <div className="fixed inset-0 z-[60] flex items-center justify-center overflow-y-auto bg-black/40 p-4" >
            <div className="my-auto max-h-[90vh] w-full max-w-3xl overflow-y-auto rounded-2xl bg-white p-6 shadow-xl" >
                <div className="mb-5 flex items-center justify-between" >
                    <div>
                    <h2 className="text-xl font-bold text-gray-900" >
                        Phân quyền nhân viên
                            </h2>
                            < p className = "mt-1 text-sm text-gray-500" >
                                { permissionStaff.fullName } - ID: { permissionStaff.userId }
    </p>
        </div>

        < button
    onClick = {() => setPermissionStaff(null)
}
disabled = { permissionSavingId !== null}
className = "text-2xl text-gray-400 hover:text-gray-700"
    >
                                ×
</button>
    </div>

{
    !permissionsLoading && permissions.length > 0 && (
        <div className="mb-5 rounded-xl bg-blue-50 p-4" >
            <p className="text-sm font-medium text-blue-900" >
                Quyền đang được cấp: { grantedCount } / {permissions.length}
                    </p>
                    < div className = "mt-2 h-2 overflow-hidden rounded-full bg-blue-100" >
                        <div
                                        className="h-full rounded-full bg-blue-600 transition-all"
    style = {{
        width: `${(grantedCount / permissions.length) * 100}%`,
                                        }
}
                                    />
    </div>
    </div>
                        )}

<div className="mb-5 flex flex-wrap gap-3 text-xs" >
    <span className="rounded-full bg-green-50 px-3 py-2 font-medium text-green-700" >
        Được phép
            </span>
            < span className = "rounded-full bg-red-50 px-3 py-2 font-medium text-red-700" >
                Bị từ chối
                    </span>
                    < span className = "rounded-full bg-purple-50 px-3 py-2 font-medium text-purple-700" >
                        Quyền tùy chỉnh
                            </span>
                            </div>

{
    permissionsLoading ? (
        <div className= "p-10 text-center text-gray-500" >
        Đang tải danh sách quyền...
    </div>
                        ) : permissions.length === 0 ? (
        <div className= "p-10 text-center text-gray-500" >
        Không có dữ liệu quyền.
                            </div>
                        ) : (
        <div className= "space-y-5" >
        {
            Object.entries(permissionGroups).map(
                ([resource, items]) => (
                    <div
                                            key= { resource }
                                            className = "overflow-hidden rounded-xl border border-gray-200"
                >
                <div className="bg-gray-50 px-4 py-3" >
            <h3 className="font-bold text-gray-800" >
            { resource }
            </h3>
            </div>

            < div className = "divide-y divide-gray-100" >
            {
                items.map((permission) => (
                    <div
                                                        key= { permission.permissionId }
                                                        className = "flex flex-col justify-between gap-3 p-4 sm:flex-row sm:items-center"
                    >
                    <div>
                    <p className="font-medium text-gray-800" >
                    { permission.description }
                    </p>

                < p className = "mt-1 text-xs text-gray-400" >
                { permission.resource }.{ permission.action }
                </p>

                < div className = "mt-2 flex flex-wrap gap-2" >
                <span
                                                                    className={`rounded-full px-2 py-1 text-xs ${permission.effectiveIsGranted
                        ? 'bg-green-50 text-green-700'
                        : 'bg-red-50 text-red-700'
                    }`}
            >
            {
                permission.effectiveIsGranted
                    ? 'Được phép'
                    : 'Bị từ chối'
            }
            </span>

                                                                {
                    permission.overrideIsGranted !== null ? (
                        <span className= "rounded-full bg-purple-50 px-2 py-1 text-xs text-purple-700" >
                        Tùy chỉnh
                        </ span >
                                                                ) : (
                            <span className="rounded-full bg-gray-100 px-2 py-1 text-xs text-gray-600" >
                        Mặc định
                        </span>
                        )
}
</div>
    </div>

    < div className = "flex items-center gap-3" >
    {
        permission.overrideIsGranted !== null && (
            <button
                                                                    onClick={
    () =>
        handleResetPermission(permission)
}
disabled = { permissionSavingId !== null}
title = "Khôi phục mặc định"
className = "rounded-lg border border-gray-200 p-2 text-gray-600 hover:bg-gray-50 disabled:opacity-50"
    >
    <RotateCcw size={ 16 } />
        </button>
                                                            )}

<label className="flex cursor-pointer items-center gap-2" >
    <span className="text-xs text-gray-500" >
    {
        permission.effectiveIsGranted
            ? 'Bật'
            : 'Tắt'
    }
        </span>

        < input
type = "checkbox"
checked = { permission.effectiveIsGranted }
disabled = { permissionSavingId !== null}
onChange = {() =>
handlePermissionToggle(permission)
                                                                    }
className = "h-5 w-5 accent-blue-600"
    />
    </label>
    </div>
    </div>
                                                ))}
</div>
    </div>
                                    ),
                                )}
</div>
                        )}

<div className="mt-6 flex justify-end" >
    <button
                                onClick={ () => setPermissionStaff(null) }
disabled = { permissionSavingId !== null}
className = "rounded-xl bg-gray-100 px-5 py-3 font-medium text-gray-700 hover:bg-gray-200"
    >
    Đóng
    </button>
    </div>
    </div>
    </div>
            )}
</div>
    );
}

function StatCard({
    title,
    value,
    icon,
}: {
    title: string;
    value: number;
    icon: React.ReactNode;
}) {
    return (
        <div className= "flex items-center gap-4 rounded-2xl border border-gray-200 bg-white p-5 shadow-sm" >
        <div className="rounded-xl bg-blue-50 p-3 text-blue-600" >
        { icon }
            </div>

            < div >
            <p className="text-sm text-gray-500" > { title } </p>
                < p className = "mt-1 text-2xl font-bold text-gray-900" >
                { value }
                    </p>
                    </div>
                    </div>
    );
}

function FormInput({
    label,
    name,
    value,
    onChange,
    placeholder,
    type = 'text',
}: {
    label: string;
    name: string;
    value: string;
    onChange: (
        event: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>,
    ) => void;
    placeholder: string;
    type?: string;
}) {
    return (
        <div>
        <label
                htmlFor= { name }
    className = "mb-2 block text-sm font-medium text-gray-700"
        >
    { label }
        </label>

        < input
    id = { name }
    name = { name }
    type = { type }
    value = { value }
    onChange = { onChange }
    placeholder = { placeholder }
    required
    className = "w-full rounded-xl border border-gray-300 px-4 py-3 outline-none focus:border-blue-500"
        />
        </div>
    );
}
