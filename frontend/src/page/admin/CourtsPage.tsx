import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import toast from 'react-hot-toast';
import { Building2, CirclePlus, LoaderCircle, Power, Swords } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { facilityApi } from '../../api/facilityApi';
import type { Facility, FacilityDetail, Sport } from '../../api/facilityModels';
import { hasErrors, maxLength, required, validateNumber } from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';
import { useAuthStore } from '../../store/authStore';

const inputClass = 'w-full rounded-xl border border-gray-200 bg-white px-3 py-2.5 focus:border-red-600 focus:outline-none focus:ring-4 focus:ring-red-600/10';

export default function CourtsPage() {
  const isAdmin = useAuthStore((state) => state.user?.role === 'ADMIN');
  const [facilities, setFacilities] = useState<Facility[]>([]);
  const [sports, setSports] = useState<Sport[]>([]);
  const [facilityId, setFacilityId] = useState('');
  const [detail, setDetail] = useState<FacilityDetail | null>(null);
  const [form, setForm] = useState({ sportId: '', namePrefix: '', count: '1' });
  const [errors, setErrors] = useState<FieldErrors<'sportId' | 'namePrefix' | 'count'>>({});
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [updatingId, setUpdatingId] = useState<number | null>(null);

  const loadData = useCallback(async () => {
    try {
      const [facilityRows, sportRows] = await Promise.all([facilityApi.getAllFacilities(), facilityApi.getSports()]);
      setFacilities(facilityRows);
      setSports(sportRows);
      setFacilityId((current) => current && facilityRows.some((row) => String(row.id) === current) ? current : facilityRows[0] ? String(facilityRows[0].id) : '');
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { void loadData(); }, [loadData]);

  const loadDetail = useCallback(async () => {
    if (!facilityId) {
      setDetail(null);
      return;
    }
    try {
      setDetail(await facilityApi.getFacility(Number(facilityId)));
    } catch (error) {
      toast.error(getErrorMessage(error));
    }
  }, [facilityId]);

  useEffect(() => { void loadDetail(); }, [loadDetail]);

  const createCourts = async (event: FormEvent) => {
    event.preventDefault();
    if (saving || !detail || !isAdmin) return;
    const nextErrors = {
      namePrefix: firstNameError(form.namePrefix),
      sportId: form.sportId ? undefined : 'Vui lòng chọn bộ môn.',
      count: validateNumber(form.count, 'số lượng', { min: 0, max: 100, allowZero: false, integer: true }),
    };
    setErrors(nextErrors);
    if (hasErrors(nextErrors)) return;
    setSaving(true);
    try {
      await facilityApi.createCourts({
        facilityId: detail.id,
        sportId: Number(form.sportId),
        namePrefix: form.namePrefix.trim(),
        count: Number(form.count),
      });
      toast.success(`Đã tạo ${form.count} sân tại ${detail.name}.`);
      setForm({ sportId: '', namePrefix: '', count: '1' });
      await loadDetail();
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setSaving(false);
    }
  };

  const toggleCourt = async (courtId: number, isActive: boolean) => {
    if (!detail || updatingId !== null || !isAdmin) return;
    setUpdatingId(courtId);
    try {
      await facilityApi.setCourtActive(courtId, isActive);
      await loadDetail();
      toast.success(isActive ? 'Đã kích hoạt sân.' : 'Đã tạm dừng sân.');
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setUpdatingId(null);
    }
  };

  return (
    <div className="space-y-6 animate-fade-in">
      <header>
        <p className="text-sm font-medium text-red-700">UC04 · Quản lý danh mục</p>
        <h2 className="mt-1 text-xl font-bold sm:text-2xl">Quản lý sân</h2>
        <p className="mt-1 text-sm text-gray-500">Chọn cơ sở để xem sân trực thuộc hoặc tạo thêm sân theo bộ môn.</p>
      </header>
      <section className="rounded-2xl border border-gray-100 bg-white p-5 shadow-sm">
        <label className="block max-w-xl space-y-1.5">
          <span className="flex items-center gap-2 text-sm font-medium text-gray-700"><Building2 size={16} />Cơ sở</span>
          <select value={facilityId} disabled={loading || facilities.length === 0} onChange={(event) => setFacilityId(event.target.value)} className={inputClass}>
            {facilities.map((facility) => <option key={facility.id} value={facility.id}>{facility.name}{facility.isActive ? '' : ' (đã ngừng)'}</option>)}
          </select>
        </label>
        {facilities.length === 0 && !loading && <p className="mt-3 text-sm text-amber-700">Tạo cơ sở trước khi quản lý sân.</p>}
      </section>

      {detail && <div className="space-y-5">
        <section className="rounded-2xl border border-gray-100 bg-white p-5 shadow-sm">
          <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
            <h3 className="flex items-center gap-2 font-semibold"><Swords size={18} className="text-red-700" />Sân thuộc {detail.name}</h3>
            <span className="rounded-lg bg-gray-100 px-2.5 py-1 text-xs font-medium text-gray-600">{detail.courts.length} sân</span>
          </div>
          {detail.courts.length === 0 ? <p className="mb-4 text-sm text-gray-500">Cơ sở chưa có sân.</p> : <div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-3">
            {detail.courts.map((court) => <div key={court.id} className="flex items-center gap-3 rounded-xl border border-gray-100 p-3">
              <Swords size={17} className="shrink-0 text-red-700" />
              <div className="min-w-0 flex-1"><p className="truncate text-sm font-medium">{court.courtName}</p><p className="text-xs text-gray-500">{court.sportName} · ID {court.id}</p></div>
              <span className={`shrink-0 rounded-full px-2 py-0.5 text-[11px] ${court.isActive ? 'bg-emerald-50 text-emerald-700' : 'bg-gray-100 text-gray-500'}`}>{court.isActive ? 'Hoạt động' : 'Tạm dừng'}</span>
              {isAdmin && <button type="button" disabled={updatingId !== null} onClick={() => void toggleCourt(court.id, !court.isActive)} className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-lg disabled:opacity-50 ${court.isActive ? 'text-amber-700 hover:bg-amber-50' : 'text-emerald-700 hover:bg-emerald-50'}`} aria-label={court.isActive ? `Tạm dừng ${court.courtName}` : `Kích hoạt ${court.courtName}`}><Power size={16} /></button>}
            </div>)}
          </div>}
        </section>
        {isAdmin && detail.isActive && <form onSubmit={(event) => void createCourts(event)} noValidate className="grid gap-3 rounded-2xl border border-gray-100 bg-white p-5 shadow-sm sm:grid-cols-2 lg:grid-cols-4 sm:items-end">
          <h3 className="font-semibold sm:col-span-2 lg:col-span-4">Tạo sân tại {detail.name}</h3>
          <Field label="Tiền tố tên sân" error={errors.namePrefix}><input required maxLength={42} value={form.namePrefix} onChange={(event) => setForm({ ...form, namePrefix: event.target.value })} placeholder="Sân cầu lông" className={inputClass} /></Field>
          <Field label="Bộ môn" error={errors.sportId}><select required value={form.sportId} onChange={(event) => setForm({ ...form, sportId: event.target.value })} className={inputClass}><option value="">Chọn bộ môn</option>{sports.map((sport) => <option key={sport.id} value={sport.id}>{sport.sportName}</option>)}</select></Field>
          <Field label="Số lượng" error={errors.count}><input required type="number" min={1} max={100} value={form.count} onChange={(event) => setForm({ ...form, count: event.target.value })} className={inputClass} /></Field>
          <button disabled={saving || sports.length === 0} className="flex min-h-[42px] items-center justify-center gap-2 rounded-xl bg-gray-900 px-4 text-sm font-semibold text-white hover:bg-gray-700 disabled:opacity-60">
            {saving ? <LoaderCircle size={16} className="animate-spin" /> : <CirclePlus size={16} />}Tạo sân
          </button>
          {sports.length === 0 && <p className="text-xs text-amber-700 sm:col-span-2 lg:col-span-4">Không có bộ môn đang hoạt động để tạo sân.</p>}
        </form>}
        {!detail.isActive && <p className="rounded-xl border border-amber-100 bg-amber-50 p-4 text-sm text-amber-800">Cơ sở đã ngừng hoạt động; có thể xem sân hoặc tạm dừng sân đang hoạt động.</p>}
        {!isAdmin && <p className="rounded-xl border border-gray-100 bg-white p-4 text-sm text-gray-500">Chỉ quản trị viên được tạo sân hoặc bật/tắt sân.</p>}
      </div>}
      {!detail && !loading && facilities.length > 0 && <p className="rounded-xl border border-dashed border-gray-200 p-8 text-center text-sm text-gray-500">Đang tải sân thuộc cơ sở...</p>}
    </div>
  );
}

function firstNameError(value: string) {
  return required(value, 'tiền tố tên sân') ?? maxLength(value, 42, 'Tiền tố tên sân');
}

function Field({ label, error, children }: { label: string; error?: string; children: React.ReactNode }) {
  return <label className="block min-w-0 space-y-1.5"><span className="text-sm font-medium text-gray-700">{label}</span>{children}{error && <span role="alert" className="block text-sm text-red-600">{error}</span>}</label>;
}
