import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import toast from 'react-hot-toast';
import { Building2, CirclePlus, LoaderCircle, Pencil, Power, Save } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { facilityApi } from '../../api/facilityApi';
import type { Facility, FacilityDetail } from '../../api/facilityModels';
import { hasErrors, required, maxLength, firstError, validateRange } from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';
import { useAuthStore } from '../../store/authStore';
import { Badge } from '../../components/ui';

const inputClass = 'w-full rounded-xl border border-gray-200 bg-white px-3 py-2.5 focus:border-red-600 focus:outline-none focus:ring-4 focus:ring-red-600/10';
const fields = ['name', 'address', 'hotline', 'openTime', 'closeTime'] as const;
type FacilityForm = { name: string; address: string; hotline: string; openTime: string; closeTime: string };
type Field = keyof FacilityForm;

function validateFacility(form: FacilityForm): FieldErrors<Field> {
  return {
    name: firstError(required(form.name, 'tên cơ sở'), maxLength(form.name, 150, 'Tên cơ sở')),
    address: firstError(required(form.address, 'địa chỉ'), maxLength(form.address, 255, 'Địa chỉ')),
    hotline: firstError(
      required(form.hotline, 'hotline'),
      /^(0\d{9,10}|1[89]00\d{4,6})$/.test(form.hotline.replace(/[\s.-]/g, ''))
        ? undefined
        : 'Hotline không hợp lệ.',
    ),
    openTime: required(form.openTime, 'giờ mở cửa'),
    closeTime: firstError(required(form.closeTime, 'giờ đóng cửa'), validateRange(form.openTime, form.closeTime, 'Giờ đóng cửa phải sau giờ mở cửa.')),
  };
}

export default function FacilitiesPage() {
  const isAdmin = useAuthStore((state) => state.user?.role === 'ADMIN');
  const [facilities, setFacilities] = useState<Facility[]>([]);
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [detail, setDetail] = useState<FacilityDetail | null>(null);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [creating, setCreating] = useState(false);
  const [createErrors, setCreateErrors] = useState<FieldErrors<Field>>({});
  const [editErrors, setEditErrors] = useState<FieldErrors<Field>>({});
  const [createForm, setCreateForm] = useState<FacilityForm>({
    name: '', address: '', hotline: '', openTime: '06:00', closeTime: '23:00',
  });
  const [editForm, setEditForm] = useState<FacilityForm>({
    name: '', address: '', hotline: '', openTime: '', closeTime: '',
  });
  const selectedFacilityId = selectedId ?? facilities[0]?.id ?? null;

  const loadFacilities = useCallback(async () => {
    try {
      const rows = isAdmin ? await facilityApi.getAllFacilities() : await facilityApi.getFacilities();
      setFacilities(rows);
      setSelectedId((current) => current && rows.some((row) => row.id === current) ? current : rows[0]?.id ?? null);
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, [isAdmin]);

  useEffect(() => { void loadFacilities(); }, [loadFacilities]);

  useEffect(() => {
    if (selectedFacilityId === null) {
      setDetail(null);
      return;
    }
    let active = true;
    void facilityApi.getFacility(selectedFacilityId).then((value) => {
      if (!active) return;
      setDetail(value);
      setEditForm({
        name: value.name, address: value.address, hotline: value.hotline,
        openTime: value.openTime.slice(0, 5), closeTime: value.closeTime.slice(0, 5),
      });
    }).catch((error: unknown) => toast.error(getErrorMessage(error)));
    return () => { active = false; };
  }, [selectedFacilityId]);

  const save = async (event: FormEvent, isCreate: boolean) => {
    event.preventDefault();
    if (saving) return;
    const form = isCreate ? createForm : editForm;
    const errors = validateFacility(form);
    if (isCreate) setCreateErrors(errors);
    else setEditErrors(errors);
    if (hasErrors(errors)) return;
    setSaving(true);
    try {
      const request = {
        ...form,
        name: form.name.trim(),
        address: form.address.trim(),
        hotline: form.hotline.trim(),
        openTime: `${form.openTime}:00`,
        closeTime: `${form.closeTime}:00`,
      };
      if (isCreate) {
        const created = await facilityApi.createFacility(request);
        toast.success('Đã tạo cơ sở.');
        setCreateForm({ name: '', address: '', hotline: '', openTime: '06:00', closeTime: '23:00' });
        setCreating(false);
        await loadFacilities();
        setSelectedId(created.id);
      } else if (detail) {
        await facilityApi.updateFacility(detail.id, request);
        toast.success('Đã cập nhật cơ sở.');
        await loadFacilities();
        setSelectedId(detail.id);
      }
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setSaving(false);
    }
  };

  const toggleFacility = async (facility: Facility) => {
    const next = !facility.isActive;
    if (!window.confirm(`${next ? 'Mở lại' : 'Ngừng hoạt động'} cơ sở "${facility.name}"?`)) return;
    try {
      await facilityApi.setFacilityActive(facility.id, next);
      setFacilities((rows) => rows.map((row) => row.id === facility.id ? { ...row, isActive: next } : row));
      setDetail((current) => current?.id === facility.id ? { ...current, isActive: next } : current);
      toast.success(next ? 'Đã mở lại cơ sở.' : 'Đã ngừng hoạt động cơ sở.');
    } catch (error) {
      toast.error(getErrorMessage(error));
    }
  };

  return (
    <div className="space-y-6 animate-fade-in">
      <header className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <p className="text-sm font-medium text-red-700">UC04 · Quản lý danh mục</p>
          <h2 className="mt-1 text-xl font-bold sm:text-2xl">Quản lý cơ sở</h2>
          <p className="mt-1 text-sm text-gray-500">Chọn cơ sở trong danh sách để xem thông tin và các sân trực thuộc.</p>
        </div>
        <button type="button" onClick={() => { setCreating((value) => !value); setCreateErrors({}); }} aria-expanded={creating} className="flex min-h-10 items-center gap-2 rounded-xl bg-red-700 px-4 py-2.5 text-sm font-semibold text-white hover:bg-red-800">
          {creating ? 'Đóng biểu mẫu' : <><CirclePlus size={17} />Thêm cơ sở</>}
        </button>
      </header>

      {creating && (
        <form onSubmit={(event) => void save(event, true)} noValidate className="rounded-2xl border border-red-100 bg-white p-5 shadow-sm">
          <h3 className="mb-4 flex items-center gap-2 font-semibold"><CirclePlus size={18} className="text-red-700" />Thông tin cơ sở mới</h3>
          <FacilityFormFields form={createForm} errors={createErrors} onChange={(patch) => setCreateForm((value) => ({ ...value, ...patch }))} />
          <button disabled={saving} className="mt-4 flex min-h-10 items-center gap-2 rounded-xl bg-red-700 px-4 py-2.5 font-semibold text-white hover:bg-red-800 disabled:opacity-60">
            {saving ? <LoaderCircle size={17} className="animate-spin" /> : <Save size={17} />}Tạo cơ sở
          </button>
        </form>
      )}

      <div className="grid gap-5 lg:grid-cols-[minmax(260px,0.8fr)_minmax(0,1.8fr)]">
        <section className="rounded-2xl border border-gray-100 bg-white p-4 shadow-sm sm:p-5">
          <h3 className="mb-3 font-semibold">{isAdmin ? 'Danh sách cơ sở' : 'Cơ sở đang hoạt động'}</h3>
          {loading ? <Loading /> : facilities.length === 0
            ? <p className="text-sm text-gray-500">Chưa có cơ sở nào.</p>
            : <ul className="space-y-2">
              {facilities.map((facility) => (
                <li key={facility.id} className="flex gap-2">
                  <button type="button" onClick={() => setSelectedId(facility.id)} aria-current={selectedFacilityId === facility.id || undefined} className={`min-w-0 flex-1 rounded-xl border p-3 text-left ${selectedFacilityId === facility.id ? 'border-red-200 bg-red-50' : 'border-gray-100 hover:bg-gray-50'} ${facility.isActive ? '' : 'opacity-75'}`}>
                    <span className="flex items-center justify-between gap-2 font-medium"><span className="truncate">{facility.name}</span>{facility.isActive ? <Building2 size={16} className="shrink-0 text-gray-400" /> : <Badge variant="neutral">Đã ngừng</Badge>}</span>
                    <span className="mt-1 block break-words text-xs text-gray-500">{facility.address}</span>
                  </button>
                  {isAdmin && <button type="button" onClick={() => void toggleFacility(facility)} className={`flex w-10 shrink-0 items-center justify-center rounded-xl border border-gray-100 ${facility.isActive ? 'text-amber-700 hover:bg-amber-50' : 'text-emerald-700 hover:bg-emerald-50'}`} aria-label={facility.isActive ? `Ngừng hoạt động ${facility.name}` : `Mở lại ${facility.name}`}><Power size={16} /></button>}
                </li>
              ))}
            </ul>}
        </section>

        <section className="min-w-0">
          {detail?.id === selectedFacilityId ? (
            <div className="space-y-5">
              <div className="rounded-2xl border border-gray-100 bg-white p-5 shadow-sm">
                <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
                  <h3 className="flex items-center gap-2 font-semibold"><Pencil size={17} className="text-red-700" />{detail.name}</h3>
                  <span className={`rounded-full px-2.5 py-1 text-xs font-medium ${detail.isActive ? 'bg-emerald-50 text-emerald-700' : 'bg-gray-100 text-gray-500'}`}>{detail.isActive ? 'Đang hoạt động' : 'Đã ngừng'}</span>
                </div>
                <form onSubmit={(event) => void save(event, false)} noValidate>
                  <FacilityFormFields form={editForm} errors={editErrors} onChange={(patch) => setEditForm((value) => ({ ...value, ...patch }))} />
                  <button disabled={saving} className="mt-4 flex min-h-10 items-center gap-2 rounded-xl border border-gray-200 px-4 py-2.5 font-semibold text-gray-700 hover:bg-gray-50 disabled:opacity-60">
                    {saving ? <LoaderCircle size={17} className="animate-spin" /> : <Save size={17} />}Lưu thay đổi
                  </button>
                </form>
              </div>
              <div className="rounded-2xl border border-gray-100 bg-white p-5 shadow-sm">
                <div className="mb-4 flex items-center justify-between gap-2"><h3 className="font-semibold">Sân thuộc {detail.name}</h3><span className="rounded-lg bg-gray-100 px-2.5 py-1 text-xs font-medium text-gray-600">{detail.courts.length} sân</span></div>
                {detail.courts.length === 0 ? <p className="text-sm text-gray-500">Cơ sở này chưa có sân. Quản lý sân tại trang “Sân”.</p> : (
                  <ul className="divide-y divide-gray-100">
                    {detail.courts.map((court) => <li key={court.id} className="flex items-center justify-between gap-3 py-3">
                      <span className="min-w-0"><span className="block truncate text-sm font-medium">{court.courtName}</span><span className="text-xs text-gray-500">{court.sportName} · ID {court.id}</span></span>
                      <span className={`shrink-0 rounded-full px-2 py-0.5 text-[11px] ${court.isActive ? 'bg-emerald-50 text-emerald-700' : 'bg-gray-100 text-gray-500'}`}>{court.isActive ? 'Hoạt động' : 'Tạm dừng'}</span>
                    </li>)}
                  </ul>
                )}
              </div>
            </div>
          ) : <div className="grid min-h-64 place-items-center rounded-2xl border border-dashed border-gray-200 bg-white p-8 text-center text-sm text-gray-500">{loading ? <Loading /> : 'Chọn một cơ sở trong danh sách để xem chi tiết.'}</div>}
        </section>
      </div>
    </div>
  );
}

function FacilityFormFields({ form, errors, onChange }: { form: FacilityForm; errors: FieldErrors<Field>; onChange: (patch: Partial<FacilityForm>) => void }) {
  return (
    <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
      {fields.slice(0, 3).map((field) => <label key={field} className="min-w-0 space-y-1.5">
        <span className="text-sm font-medium text-gray-700">{field === 'name' ? 'Tên cơ sở' : field === 'address' ? 'Địa chỉ' : 'Hotline'}</span>
        <input required value={form[field]} type={field === 'hotline' ? 'tel' : 'text'} onChange={(event) => onChange({ [field]: event.target.value })} className={inputClass} />
        {errors[field] && <span role="alert" className="block text-sm text-red-600">{errors[field]}</span>}
      </label>)}
      {fields.slice(3).map((field) => <label key={field} className="min-w-0 space-y-1.5">
        <span className="text-sm font-medium text-gray-700">{field === 'openTime' ? 'Mở cửa' : 'Đóng cửa'}</span>
        <input required type="time" value={form[field]} onChange={(event) => onChange({ [field]: event.target.value })} className={inputClass} />
        {errors[field] && <span role="alert" className="block text-sm text-red-600">{errors[field]}</span>}
      </label>)}
    </div>
  );
}

function Loading() {
  return <span className="inline-flex items-center gap-2 text-sm text-gray-500"><LoaderCircle size={16} className="animate-spin" />Đang tải...</span>;
}
