import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import toast from 'react-hot-toast';
import { CirclePlus, LoaderCircle, Pencil, Trash2, X } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { facilityApi } from '../../api/facilityApi';
import type { Sport } from '../../api/facilityModels';
import { firstError, hasErrors, maxLength, minLength, required } from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';

const inputClass = 'w-full rounded-xl border border-gray-200 bg-white px-3 py-2.5 focus:border-red-600 focus:outline-none focus:ring-4 focus:ring-red-600/10';
type SportForm = { sportCode: string; sportName: string; isActive: boolean };

export default function SportsPage() {
  const [sports, setSports] = useState<Sport[]>([]);
  const [form, setForm] = useState<SportForm>({ sportCode: '', sportName: '', isActive: true });
  const [editingId, setEditingId] = useState<number | null>(null);
  const [errors, setErrors] = useState<FieldErrors<'sportCode' | 'sportName'>>({});
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);

  const loadSports = useCallback(async () => {
    try {
      setSports(await facilityApi.getManagedSports());
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { void loadSports(); }, [loadSports]);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (saving) return;
    const request = {
      ...form,
      sportCode: form.sportCode.trim().toUpperCase().replace(/\s+/g, '_'),
      sportName: form.sportName.trim(),
    };
    const nextErrors = {
      sportCode: firstError(required(request.sportCode, 'mã bộ môn'), minLength(request.sportCode, 2, 'Mã bộ môn'), maxLength(request.sportCode, 30, 'Mã bộ môn'), /^[A-Z0-9_]+$/.test(request.sportCode) ? undefined : 'Mã bộ môn chỉ gồm chữ không dấu, số và dấu gạch dưới.'),
      sportName: firstError(required(request.sportName, 'tên bộ môn'), minLength(request.sportName, 2, 'Tên bộ môn'), maxLength(request.sportName, 80, 'Tên bộ môn')),
    };
    setErrors(nextErrors);
    if (hasErrors(nextErrors)) return;
    setSaving(true);
    try {
      if (editingId === null) {
        await facilityApi.createSport(request);
        toast.success('Đã thêm bộ môn.');
      } else {
        await facilityApi.updateSport(editingId, request);
        toast.success('Đã cập nhật bộ môn.');
      }
      reset();
      await loadSports();
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setSaving(false);
    }
  };

  const reset = () => {
    setEditingId(null);
    setForm({ sportCode: '', sportName: '', isActive: true });
    setErrors({});
  };

  const edit = (sport: Sport) => {
    setEditingId(sport.id);
    setErrors({});
    setForm({ sportCode: sport.sportCode, sportName: sport.sportName, isActive: sport.isActive });
  };

  const deactivate = async (sport: Sport) => {
    if (!window.confirm(`Ngừng hoạt động bộ môn "${sport.sportName}"?`)) return;
    try {
      await facilityApi.deleteSport(sport.id);
      toast.success('Đã ngừng hoạt động bộ môn.');
      if (editingId === sport.id) reset();
      await loadSports();
    } catch (error) {
      toast.error(getErrorMessage(error));
    }
  };

  return (
    <div className="space-y-6 animate-fade-in">
      <header>
        <p className="text-sm font-medium text-red-700">UC04 · Quản lý danh mục</p>
        <h2 className="mt-1 text-xl font-bold sm:text-2xl">Quản lý bộ môn</h2>
        <p className="mt-1 text-sm text-gray-500">Tạo và cập nhật các môn thể thao dùng để phân loại sân.</p>
      </header>
      <div className="grid gap-5 lg:grid-cols-[minmax(280px,0.8fr)_minmax(0,1.2fr)]">
        <form onSubmit={(event) => void submit(event)} noValidate className="h-fit space-y-4 rounded-2xl border border-gray-100 bg-white p-5 shadow-sm">
          <h3 className="font-semibold">{editingId === null ? 'Thêm bộ môn' : 'Cập nhật bộ môn'}</h3>
          <label className="block space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Mã bộ môn</span>
            <input required minLength={2} maxLength={30} value={form.sportCode} onChange={(event) => setForm({ ...form, sportCode: event.target.value })} placeholder="VD: BADMINTON" className={inputClass} />
            {errors.sportCode && <span role="alert" className="block text-sm text-red-600">{errors.sportCode}</span>}
          </label>
          <label className="block space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Tên bộ môn</span>
            <input required minLength={2} maxLength={80} value={form.sportName} onChange={(event) => setForm({ ...form, sportName: event.target.value })} placeholder="VD: Cầu lông" className={inputClass} />
            {errors.sportName && <span role="alert" className="block text-sm text-red-600">{errors.sportName}</span>}
          </label>
          {editingId !== null && <label className="flex items-center gap-2 text-sm text-gray-700"><input type="checkbox" checked={form.isActive} onChange={(event) => setForm({ ...form, isActive: event.target.checked })} className="accent-red-700" />Đang hoạt động</label>}
          <div className="flex gap-2">
            <button disabled={saving} className="flex min-h-10 flex-1 items-center justify-center gap-2 rounded-xl bg-gray-900 px-3 py-2.5 text-sm font-semibold text-white hover:bg-gray-700 disabled:opacity-60">
              {saving ? <LoaderCircle size={16} className="animate-spin" /> : <CirclePlus size={16} />}{editingId === null ? 'Thêm bộ môn' : 'Lưu bộ môn'}
            </button>
            {editingId !== null && <button type="button" onClick={reset} className="flex h-10 w-10 items-center justify-center rounded-xl border border-gray-200 text-gray-600 hover:bg-gray-50" aria-label="Hủy sửa bộ môn"><X size={17} /></button>}
          </div>
        </form>

        <section className="rounded-2xl border border-gray-100 bg-white p-5 shadow-sm">
          <div className="mb-3 flex items-center justify-between gap-2"><h3 className="font-semibold">Danh sách bộ môn</h3><span className="rounded-lg bg-gray-100 px-2.5 py-1 text-xs text-gray-600">{sports.length} bộ môn</span></div>
          {loading ? <p className="text-sm text-gray-500">Đang tải...</p> : sports.length === 0 ? <p className="text-sm text-gray-500">Chưa có bộ môn. Thêm bộ môn để có thể tạo sân.</p> : (
            <ul className="divide-y divide-gray-100">
              {sports.map((sport) => <li key={sport.id} className="flex items-center gap-2 py-3">
                <span className="min-w-0 flex-1"><span className="block truncate text-sm font-medium">{sport.sportName}</span><span className="text-xs text-gray-500">{sport.sportCode} · {sport.isActive ? 'Đang hoạt động' : 'Đã ngừng'}</span></span>
                <button type="button" onClick={() => edit(sport)} className="flex h-10 w-10 items-center justify-center rounded-lg text-gray-500 hover:bg-gray-100" aria-label={`Sửa ${sport.sportName}`}><Pencil size={15} /></button>
                {sport.isActive && <button type="button" onClick={() => void deactivate(sport)} className="flex h-10 w-10 items-center justify-center rounded-lg text-red-600 hover:bg-red-50" aria-label={`Ngừng ${sport.sportName}`}><Trash2 size={15} /></button>}
              </li>)}
            </ul>
          )}
        </section>
      </div>
    </div>
  );
}
