import { useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import { Plus, Search, Pencil, UserX, RefreshCw, Users, ShieldCheck, RotateCcw } from 'lucide-react';

import { staffApi } from '../../api/staffApi';
import type {
  StaffProfile,
  CreateStaffProfileRequest,
  UpdateStaffProfileRequest,
  StaffPermission,
} from '../../api/staffApi';

import { facilityApi } from '../../api/facilityApi';
import type { Facility } from '../../api/facilityModels';
import { getErrorMessage } from '../../api/errors';
import { ErrorState } from '../../components/shared';
import {
  firstError,
  hasErrors,
  maxLength,
  normalizePhone,
  required,
  minLength,
  validatePhone,
} from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';

type StaffField = 'fullName' | 'phoneNumber' | 'password' | 'position' | 'managedFacilityId';

/** SĐT di động Việt Nam 10 số (03, 05, 07, 08, 09) — khớp InputRules ở máy chủ. */
const VN_MOBILE_REGEX = /^0[35789]\d{8}$/;
function validateStaffPhone(value: string): string | undefined {
  const basic = validatePhone(value);
  if (basic) return basic;
  return VN_MOBILE_REGEX.test(normalizePhone(value))
    ? undefined
    : 'Số điện thoại di động phải bắt đầu bằng 03, 05, 07, 08 hoặc 09.';
}

/** Mật khẩu mạnh: 8–100 ký tự, có chữ hoa, chữ thường, chữ số, không khoảng trắng. */
function validateStrongPassword(value: string): string | undefined {
  if (!value) return 'Vui lòng nhập mật khẩu.';
  if (value.length < 8 || value.length > 100) return 'Mật khẩu phải từ 8 đến 100 ký tự.';
  if (/\s/.test(value)) return 'Mật khẩu không được chứa khoảng trắng.';
  if (!/[A-Z]/.test(value) || !/[a-z]/.test(value) || !/\d/.test(value)) {
    return 'Mật khẩu phải có ít nhất một chữ hoa, một chữ thường và một chữ số.';
  }
  return undefined;
}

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

const PERMISSION_COPY: Record<string, { title: string; description: string }> = {
  BOOKING: { title: 'Đặt sân', description: 'Tra cứu và quản lý đơn đặt sân.' },
  CHECKIN: { title: 'Check-in', description: 'Xác nhận khách nhận sân và hoàn tất ca chơi.' },
  COURT: { title: 'Sân', description: 'Xem và quản lý lịch, trạng thái sân.' },
  FACILITY: { title: 'Cơ sở', description: 'Xem thông tin cơ sở được phân công.' },
  PLAYER: { title: 'Người chơi', description: 'Tra cứu và quản lý hồ sơ người chơi.' },
  POS: { title: 'Bán hàng tại quầy', description: 'Tạo đơn và thu tiền tại quầy.' },
  REPORT: { title: 'Báo cáo', description: 'Xem báo cáo hoạt động và doanh thu.' },
  SOCIAL: { title: 'Buổi giao lưu', description: 'Quản lý các buổi chơi Social.' },
  TOURNAMENT: { title: 'Giải đấu', description: 'Quản lý giải đấu và kết quả thi đấu.' },
};

const ACTION_LABELS: Record<string, string> = {
  ACCESS: 'Truy cập',
  READ: 'Xem',
  CREATE: 'Tạo mới',
  UPDATE: 'Cập nhật',
  DELETE: 'Xóa',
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
  const [formErrors, setFormErrors] = useState<FieldErrors<StaffField>>({});
  const [loadError, setLoadError] = useState('');

  // State phân quyền
  const [permissionStaff, setPermissionStaff] = useState<StaffProfile | null>(null);
  const [permissions, setPermissions] = useState<StaffPermission[]>([]);
  const [permissionsLoading, setPermissionsLoading] = useState(false);
  const [permissionSavingId, setPermissionSavingId] = useState<number | null>(null);

  // Tải danh sách nhân viên và cơ sở
  const loadData = async () => {
    try {
      setLoading(true);

      const [staff, facilityList] = await Promise.all([staffApi.getAll(), facilityApi.getFacilities()]);

      setStaffList(staff);
      setFacilities(facilityList);
      setLoadError('');
    } catch (error) {
      setLoadError(getErrorMessage(error, 'Không thể tải dữ liệu.'));
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  // Mở form thêm mới
  const openCreateForm = () => {
    setEditingStaff(null);
    setForm(initialForm);
    setFormErrors({});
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

    setFormErrors({});
    setShowForm(true);
  };

  // Cập nhật giá trị form
  const handleChange = (event: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) => {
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
    if (formErrors[name as StaffField]) setFormErrors((prev) => ({ ...prev, [name]: undefined }));
  };

  // Thêm hoặc cập nhật nhân viên
  const handleSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();

    if (saving) return;

    const nextErrors: FieldErrors<StaffField> = {
      fullName: firstError(
        required(form.fullName, 'họ và tên'),
        minLength(form.fullName, 2, 'Họ và tên'),
        maxLength(form.fullName, 100, 'Họ và tên'),
        /\d/.test(form.fullName) ? 'Họ và tên không được chứa chữ số.' : undefined,
      ),
      // Máy chủ kiểm SĐT di động VN cả khi tạo lẫn khi sửa.
      phoneNumber: validateStaffPhone(form.phoneNumber),
      password: editingStaff ? undefined : validateStrongPassword(form.password),
      position: firstError(required(form.position, 'chức vụ'), maxLength(form.position, 100, 'Chức vụ')),
      managedFacilityId: form.managedFacilityId ? undefined : 'Vui lòng chọn cơ sở quản lý.',
    };
    setFormErrors(nextErrors);
    if (hasErrors(nextErrors)) return;

    const facilityId = Number(form.managedFacilityId);

    try {
      setSaving(true);

      if (editingStaff) {
        const data: UpdateStaffProfileRequest = {
          fullName: form.fullName.trim(),
          phoneNumber: normalizePhone(form.phoneNumber),
          position: form.position.trim(),
          managedFacilityId: facilityId,
          isActive: form.isActive,
        };

        await staffApi.update(editingStaff.userId, data);
        toast.success('Cập nhật nhân viên thành công!');
      } else {
        const data: CreateStaffProfileRequest = {
          fullName: form.fullName.trim(),
          phoneNumber: normalizePhone(form.phoneNumber),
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
      const message = getErrorMessage(error, 'Không thể lưu thông tin nhân viên.');
      const normalizedMessage = message.toLocaleLowerCase('vi');
      const field: StaffField | undefined =
        /điện thoại|số điện thoại|phone/.test(normalizedMessage) ? 'phoneNumber' :
        /mật khẩu|password/.test(normalizedMessage) ? 'password' :
        /cơ sở|facility/.test(normalizedMessage) ? 'managedFacilityId' :
        /họ tên|họ và tên|full name/.test(normalizedMessage) ? 'fullName' :
        /chức vụ|vị trí|position/.test(normalizedMessage) ? 'position' :
        undefined;
      if (field) {
        setFormErrors((current) => ({ ...current, [field]: message }));
      } else {
        toast.error(message);
      }
    } finally {
      setSaving(false);
    }
  };

  // Vô hiệu hóa nhân viên
  const handleDeactivate = async (staff: StaffProfile) => {
    const confirmed = window.confirm(`Bạn có chắc muốn vô hiệu hóa nhân viên "${staff.fullName}" không?`);

    if (!confirmed) return;

    try {
      await staffApi.delete(staff.userId);
      toast.success('Đã vô hiệu hóa nhân viên.');
      await loadData();
    } catch (error) {
      toast.error(getErrorMessage(error, 'Không thể vô hiệu hóa nhân viên.'));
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
      toast.error(getErrorMessage(error, 'Không thể tải danh sách quyền.'));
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
        await staffApi.removePermission(staffUserId, permission.permissionId);
      } else {
        await staffApi.updatePermission(staffUserId, {
          permissionId: permission.permissionId,
          isGranted: desiredGranted,
        });
      }

      await reloadPermissions(staffUserId);
      toast.success('Cập nhật quyền thành công!');
    } catch (error) {
      toast.error(getErrorMessage(error, 'Không thể cập nhật quyền.'));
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

      await staffApi.removePermission(staffUserId, permission.permissionId);

      await reloadPermissions(staffUserId);
      toast.success('Đã khôi phục quyền mặc định.');
    } catch (error) {
      toast.error(getErrorMessage(error, 'Không thể khôi phục quyền.'));
    } finally {
      setPermissionSavingId(null);
    }
  };

  // Nhóm quyền theo tài nguyên
  const permissionGroups = permissions.reduce<Record<string, StaffPermission[]>>((groups, permission) => {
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

  const grantedCount = permissions.filter((permission) => permission.effectiveIsGranted).length;

  return (
    <div className="space-y-6">
      {/* Tiêu đề */}
      <div className="flex flex-col justify-between gap-4 sm:flex-row sm:items-center">
        <div>
          <p className="text-sm font-medium text-blue-600">SPORTHUB / QUẢN TRỊ</p>

          <h1 className="mt-2 text-2xl font-bold text-gray-900 sm:text-3xl">Quản lý nhân viên</h1>

          <p className="mt-2 text-gray-500">Quản lý tài khoản, thông tin và quyền nhân viên hệ thống.</p>
        </div>

        <button
          type="button"
          onClick={openCreateForm}
          className="flex min-h-10 items-center justify-center gap-2 rounded-xl bg-blue-600 px-5 py-3 font-semibold text-white transition hover:bg-blue-700"
        >
          <Plus size={19} />
          Thêm nhân viên
        </button>
      </div>

      {/* Thống kê */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
        <StatCard title="Tổng nhân viên" value={staffList.length} icon={<Users size={22} />} />

        <StatCard title="Đang hoạt động" value={activeCount} icon={<Users size={22} />} />

        <StatCard title="Đã vô hiệu hóa" value={inactiveCount} icon={<UserX size={22} />} />
      </div>

      {/* Danh sách nhân viên */}
      <section className="overflow-hidden rounded-2xl border border-gray-200 bg-white shadow-sm">
        <div className="flex flex-col justify-between gap-3 border-b border-gray-100 p-4 sm:flex-row sm:items-center sm:p-5">
          <h2 className="text-lg font-bold text-gray-900">Danh sách nhân viên</h2>

          <div className="flex gap-2">
            <div className="relative min-w-0 flex-1 sm:flex-none">
              <Search size={18} className="absolute left-3 top-1/2 -translate-y-1/2 text-gray-400" />

              <input
                value={searchText}
                onChange={(event) => setSearchText(event.target.value)}
                placeholder="Tìm tên, số điện thoại..."
                aria-label="Tìm nhân viên"
                className="min-h-10 w-full rounded-xl border border-gray-200 py-2.5 pl-10 pr-3 text-sm outline-none focus:border-blue-500 sm:w-64"
              />
            </div>

            <button
              type="button"
              onClick={loadData}
              disabled={loading}
              title="Tải lại dữ liệu"
              aria-label="Tải lại dữ liệu"
              className="min-h-10 min-w-10 shrink-0 rounded-xl border border-gray-200 px-3 text-gray-600 hover:bg-gray-50 disabled:opacity-50"
            >
              <RefreshCw size={18} />
            </button>
          </div>
        </div>

        {loading ? (
          <div role="status" className="p-12 text-center text-gray-500">Đang tải danh sách nhân viên...</div>
        ) : loadError ? (
          <div className="p-4">
            <ErrorState message={loadError} />
          </div>
        ) : filteredStaff.length === 0 ? (
          <div className="p-12 text-center text-gray-500">Không tìm thấy nhân viên nào.</div>
        ) : (
          <div className="scroll-x">
            <table className="w-full min-w-[950px] text-left text-sm">
              <thead className="bg-gray-50 text-gray-500">
                <tr>
                  <th className="px-5 py-4 font-semibold">Nhân viên</th>
                  <th className="px-5 py-4 font-semibold">Số điện thoại</th>
                  <th className="px-5 py-4 font-semibold">Chức vụ</th>
                  <th className="px-5 py-4 font-semibold">Cơ sở</th>
                  <th className="px-5 py-4 font-semibold">Trạng thái</th>
                  <th className="px-5 py-4 text-right font-semibold">Thao tác</th>
                </tr>
              </thead>

              <tbody className="divide-y divide-gray-100">
                {filteredStaff.map((staff) => (
                  <tr key={staff.userId} className="hover:bg-gray-50">
                    <td className="px-5 py-4">
                      <div className="max-w-[240px] break-words font-semibold text-gray-900">{staff.fullName}</div>
                      <div className="mt-1 text-xs text-gray-400">ID: {staff.userId}</div>
                    </td>

                    <td className="whitespace-nowrap px-5 py-4 text-gray-600">{staff.phoneNumber}</td>

                    <td className="px-5 py-4 text-gray-600">{staff.position}</td>

                    <td className="px-5 py-4 text-gray-600">{staff.facilityName || 'Chưa phân công'}</td>

                    <td className="px-5 py-4">
                      {staff.isActive ? (
                        <span className="rounded-full bg-green-50 px-3 py-1 text-xs font-medium text-green-700">
                          Đang hoạt động
                        </span>
                      ) : (
                        <span className="rounded-full bg-gray-100 px-3 py-1 text-xs font-medium text-gray-600">
                          Đã vô hiệu hóa
                        </span>
                      )}
                    </td>

                    <td className="px-5 py-4">
                      <div className="flex justify-end gap-2">
                        <button
                          onClick={() => openPermissionModal(staff)}
                          type="button"
                          title="Phân quyền"
                          aria-label={`Phân quyền ${staff.fullName}`}
                          className="flex h-10 w-10 items-center justify-center rounded-lg border border-gray-200 text-purple-600 hover:bg-purple-50"
                        >
                          <ShieldCheck size={17} />
                        </button>

                        <button
                          onClick={() => openEditForm(staff)}
                          type="button"
                          title="Chỉnh sửa"
                          aria-label={`Chỉnh sửa ${staff.fullName}`}
                          className="flex h-10 w-10 items-center justify-center rounded-lg border border-gray-200 text-blue-600 hover:bg-blue-50"
                        >
                          <Pencil size={17} />
                        </button>

                        {staff.isActive && (
                          <button
                            onClick={() => handleDeactivate(staff)}
                            type="button"
                            title="Vô hiệu hóa"
                            aria-label={`Vô hiệu hóa ${staff.fullName}`}
                            className="flex h-10 w-10 items-center justify-center rounded-lg border border-gray-200 text-red-600 hover:bg-red-50"
                          >
                            <UserX size={17} />
                          </button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        <div className="border-t border-gray-100 px-5 py-4 text-sm text-gray-500">
          Hiển thị {filteredStaff.length} / {staffList.length} nhân viên
        </div>
      </section>

      {/* Form thêm / sửa nhân viên */}
      {showForm && (
        <div className="fixed inset-0 z-50 flex items-center justify-center overflow-y-auto bg-black/40 p-3 sm:p-4">
          <div
            role="dialog"
            aria-modal="true"
            aria-label={editingStaff ? 'Cập nhật nhân viên' : 'Thêm nhân viên mới'}
            className="dialog-fit my-auto w-full max-w-xl overflow-y-auto rounded-2xl bg-white p-4 shadow-xl sm:p-6"
          >
            <div className="mb-6 flex items-center justify-between gap-3">
              <h2 className="text-xl font-bold text-gray-900">
                {editingStaff ? 'Cập nhật nhân viên' : 'Thêm nhân viên mới'}
              </h2>

              <button
                type="button"
                onClick={() => setShowForm(false)}
                aria-label="Đóng"
                className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg text-2xl text-gray-400 hover:bg-gray-100 hover:text-gray-700"
              >
                ×
              </button>
            </div>

            <form onSubmit={handleSubmit} noValidate className="space-y-4">
              <FormInput
                label="Họ và tên"
                name="fullName"
                value={form.fullName}
                onChange={handleChange}
                placeholder="Nhập họ và tên"
                error={formErrors.fullName}
                maxLength={100}
                autoComplete="name"
              />

              <FormInput
                label="Số điện thoại"
                name="phoneNumber"
                value={form.phoneNumber}
                onChange={handleChange}
                placeholder="VD: 0912345678"
                type="tel"
                error={formErrors.phoneNumber}
                maxLength={15}
                autoComplete="tel"
              />

              {!editingStaff && (
                <FormInput
                  label="Mật khẩu"
                  name="password"
                  type="password"
                  value={form.password}
                  onChange={handleChange}
                  placeholder="Ít nhất 8 ký tự, có hoa, thường, số"
                  error={formErrors.password}
                  maxLength={100}
                  autoComplete="new-password"
                />
              )}

              <FormInput
                label="Chức vụ"
                name="position"
                value={form.position}
                onChange={handleChange}
                placeholder="Ví dụ: Lễ tân, Quản lý..."
                error={formErrors.position}
                maxLength={100}
              />

              <div>
                <label htmlFor="managedFacilityId" className="mb-2 block text-sm font-medium text-gray-700">
                  Cơ sở quản lý <span className="text-red-600" aria-hidden="true">*</span>
                </label>

                <select
                  id="managedFacilityId"
                  name="managedFacilityId"
                  value={form.managedFacilityId}
                  onChange={handleChange}
                  required
                  aria-invalid={formErrors.managedFacilityId ? true : undefined}
                  aria-describedby={formErrors.managedFacilityId ? 'managedFacilityId-error' : undefined}
                  className={`w-full rounded-xl border bg-white px-4 py-3 text-base outline-none focus:border-blue-500 ${formErrors.managedFacilityId ? 'border-red-500' : 'border-gray-300'}`}
                >
                  <option value="">Chọn cơ sở</option>

                  {facilities.map((facility) => (
                    <option key={facility.id} value={facility.id}>
                      {facility.name}
                    </option>
                  ))}
                </select>
                {formErrors.managedFacilityId && (
                  <p id="managedFacilityId-error" role="alert" className="mt-1.5 text-sm text-red-600">{formErrors.managedFacilityId}</p>
                )}
                {facilities.length === 0 && (
                  <p className="mt-1.5 text-sm text-amber-700">Chưa có cơ sở đang hoạt động. Hãy tạo cơ sở trước khi thêm nhân viên.</p>
                )}
              </div>

              {editingStaff && (
                <label className="flex items-center gap-3 rounded-xl bg-gray-50 p-3">
                  <input
                    type="checkbox"
                    name="isActive"
                    checked={form.isActive}
                    onChange={handleChange}
                    className="h-4 w-4 accent-blue-600"
                  />
                  <span className="text-sm font-medium text-gray-700">Tài khoản đang hoạt động</span>
                </label>
              )}

              <div className="flex flex-col-reverse gap-3 pt-4 sm:flex-row sm:justify-end">
                <button
                  type="button"
                  onClick={() => setShowForm(false)}
                  disabled={saving}
                  className="rounded-xl border border-gray-200 px-5 py-3 font-medium text-gray-600 hover:bg-gray-50"
                >
                  Hủy
                </button>

                <button
                  type="submit"
                  disabled={saving}
                  className="rounded-xl bg-blue-600 px-5 py-3 font-semibold text-white hover:bg-blue-700 disabled:opacity-50"
                >
                  {saving ? 'Đang lưu...' : editingStaff ? 'Lưu thay đổi' : 'Tạo nhân viên'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal phân quyền */}
      {permissionStaff && (
        <div className="fixed inset-0 z-[60] flex items-center justify-center overflow-y-auto bg-black/40 p-4">
          <div
            role="dialog"
            aria-modal="true"
            aria-label="Phân quyền nhân viên"
            className="dialog-fit my-auto w-full max-w-3xl overflow-y-auto rounded-2xl bg-white p-4 shadow-xl sm:p-6"
          >
            <div className="mb-5 flex items-start justify-between gap-3">
              <div className="min-w-0">
                <h2 className="text-xl font-bold text-gray-900">Phân quyền nhân viên</h2>
                <p className="mt-1 break-words text-sm text-gray-500">
                  {permissionStaff.fullName} - ID: {permissionStaff.userId}
                </p>
              </div>

              <button
                type="button"
                onClick={() => setPermissionStaff(null)}
                disabled={permissionSavingId !== null}
                aria-label="Đóng"
                className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg text-2xl text-gray-400 hover:bg-gray-100 hover:text-gray-700"
              >
                ×
              </button>
            </div>

            {!permissionsLoading && permissions.length > 0 && (
              <div className="mb-5 rounded-xl bg-blue-50 p-4">
                <p className="text-sm font-medium text-blue-900">
                  Quyền đang được cấp: {grantedCount} / {permissions.length}
                </p>
                <div className="mt-2 h-2 overflow-hidden rounded-full bg-blue-100">
                  <div
                    className="h-full rounded-full bg-blue-600 transition-all"
                    style={{
                      width: `${(grantedCount / permissions.length) * 100}%`,
                    }}
                  />
                </div>
              </div>
            )}

            <div className="mb-5 flex flex-wrap gap-3 text-xs">
              <span className="rounded-full bg-green-50 px-3 py-2 font-medium text-green-700">Được phép</span>
              <span className="rounded-full bg-red-50 px-3 py-2 font-medium text-red-700">Bị từ chối</span>
              <span className="rounded-full bg-purple-50 px-3 py-2 font-medium text-purple-700">
                Quyền tùy chỉnh
              </span>
            </div>

            {permissionsLoading ? (
              <div className="p-10 text-center text-gray-500">Đang tải danh sách quyền...</div>
            ) : permissions.length === 0 ? (
              <div className="p-10 text-center text-gray-500">Không có dữ liệu quyền.</div>
            ) : (
              <div className="space-y-5">
                {Object.entries(permissionGroups).map(([resource, items]) => (
                  <div key={resource} className="overflow-hidden rounded-xl border border-gray-200">
                    <div className="bg-gray-50 px-4 py-3">
                      <h3 className="font-bold text-gray-800">
                        {PERMISSION_COPY[resource]?.title ?? resource}
                      </h3>
                    </div>

                    <div className="divide-y divide-gray-100">
                      {items.map((permission) => (
                        <div
                          key={permission.permissionId}
                          className="flex flex-col justify-between gap-3 p-4 sm:flex-row sm:items-center"
                        >
                          <div className="min-w-0">
                            <p className="break-words font-medium text-gray-800">
                              {PERMISSION_COPY[permission.resource]?.description ?? permission.description}
                            </p>

                            <p className="mt-1 text-xs text-gray-400">
                              {PERMISSION_COPY[permission.resource]?.title ?? permission.resource}
                              {' · '}
                              {ACTION_LABELS[permission.action] ?? permission.action}
                            </p>

                            <div className="mt-2 flex flex-wrap gap-2">
                              <span
                                className={`rounded-full px-2 py-1 text-xs ${
                                  permission.effectiveIsGranted
                                    ? 'bg-green-50 text-green-700'
                                    : 'bg-red-50 text-red-700'
                                }`}
                              >
                                {permission.effectiveIsGranted ? 'Được phép' : 'Bị từ chối'}
                              </span>

                              {permission.overrideIsGranted !== null ? (
                                <span className="rounded-full bg-purple-50 px-2 py-1 text-xs text-purple-700">
                                  Tùy chỉnh
                                </span>
                              ) : (
                                <span className="rounded-full bg-gray-100 px-2 py-1 text-xs text-gray-600">
                                  Mặc định
                                </span>
                              )}
                            </div>
                          </div>

                          <div className="flex items-center gap-3">
                            {permission.overrideIsGranted !== null && (
                              <button
                                type="button"
                                onClick={() => handleResetPermission(permission)}
                                disabled={permissionSavingId !== null}
                                title="Khôi phục mặc định"
                                aria-label="Khôi phục mặc định"
                                className="flex h-10 w-10 items-center justify-center rounded-lg border border-gray-200 text-gray-600 hover:bg-gray-50 disabled:opacity-50"
                              >
                                <RotateCcw size={16} />
                              </button>
                            )}

                            <label className="flex min-h-10 cursor-pointer items-center gap-2">
                              <span className="text-xs text-gray-500">
                                {permission.effectiveIsGranted ? 'Bật' : 'Tắt'}
                              </span>

                              <input
                                type="checkbox"
                                checked={permission.effectiveIsGranted}
                                disabled={permissionSavingId !== null}
                                onChange={() => handlePermissionToggle(permission)}
                                className="h-5 w-5 accent-blue-600"
                              />
                            </label>
                          </div>
                        </div>
                      ))}
                    </div>
                  </div>
                ))}
              </div>
            )}

            <div className="mt-6 flex justify-end">
              <button
                type="button"
                onClick={() => setPermissionStaff(null)}
                disabled={permissionSavingId !== null}
                className="rounded-xl bg-gray-100 px-5 py-3 font-medium text-gray-700 hover:bg-gray-200"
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

function StatCard({ title, value, icon }: { title: string; value: number; icon: React.ReactNode }) {
  return (
    <div className="flex items-center gap-4 rounded-2xl border border-gray-200 bg-white p-4 shadow-sm sm:p-5">
      <div className="rounded-xl bg-blue-50 p-3 text-blue-600">{icon}</div>

      <div>
        <p className="text-sm text-gray-500">{title}</p>
        <p className="mt-1 text-2xl font-bold text-gray-900">{value}</p>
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
  error,
  maxLength,
  autoComplete,
}: {
  label: string;
  name: string;
  value: string;
  onChange: (event: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) => void;
  placeholder: string;
  type?: string;
  error?: string;
  maxLength?: number;
  autoComplete?: string;
}) {
  return (
    <div>
      <label htmlFor={name} className="mb-2 block text-sm font-medium text-gray-700">
        {label}
      </label>

      <input
        id={name}
        name={name}
        type={type}
        value={value}
        onChange={onChange}
        placeholder={placeholder}
        maxLength={maxLength}
        autoComplete={autoComplete}
        inputMode={type === 'tel' ? 'tel' : undefined}
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? `${name}-error` : undefined}
        required
        className={`w-full rounded-xl border px-4 py-3 outline-none focus:border-blue-500 ${error ? 'border-red-500' : 'border-gray-300'}`}
      />
      {error && (
        <p id={`${name}-error`} role="alert" className="mt-1 text-sm text-red-600">
          {error}
        </p>
      )}
    </div>
  );
}
