import { useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import toast from 'react-hot-toast';
import { BadgeDollarSign, LoaderCircle, Search } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { facilityApi } from '../../api/facilityApi';
import type { Facility, SlotAvailability, Sport } from '../../api/facilityModels';
import { hasErrors, validateNumber } from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';

const inputClass = 'w-full rounded-xl border border-gray-200 bg-white px-3 py-2.5 focus:border-red-600 focus:outline-none focus:ring-4 focus:ring-red-600/10';
const today = () => new Date().toLocaleDateString('sv-SE');
type EditableSlot = SlotAvailability & { hourlyRate: number; peak: boolean };
const DEFAULT_BASE_PRICE = 100000;
const DEFAULT_WEEKEND_SURCHARGE = 20;

export default function PricingPage() {
  const [facilities, setFacilities] = useState<Facility[]>([]);
  const [sports, setSports] = useState<Sport[]>([]);
  const [facilityId, setFacilityId] = useState('');
  const [sportId, setSportId] = useState('');
  const [effectiveFrom, setEffectiveFrom] = useState(today);
  const [basePrice, setBasePrice] = useState('100000');
  const [weekendSurcharge, setWeekendSurcharge] = useState('20');
  const [slots, setSlots] = useState<EditableSlot[]>([]);
  const [availabilityDate, setAvailabilityDate] = useState(today);
  const [loading, setLoading] = useState(true);
  const [loadingSlots, setLoadingSlots] = useState(false);
  const [saving, setSaving] = useState(false);
  const [loadedPolicyKey, setLoadedPolicyKey] = useState('');
  const [loadedExistingPolicy, setLoadedExistingPolicy] = useState(false);
  const [errors, setErrors] = useState<FieldErrors<'basePrice' | 'weekendSurcharge' | 'rates'>>({});
  const [loadError, setLoadError] = useState('');

  useEffect(() => {
    let active = true;
    void Promise.all([facilityApi.getFacilities(), facilityApi.getSports()]).then(([rows, sportRows]) => {
      if (!active) return;
      setFacilities(rows);
      setSports(sportRows);
      setFacilityId(rows[0] ? String(rows[0].id) : '');
      setSportId(sportRows[0] ? String(sportRows[0].id) : '');
    }).catch((error: unknown) => setLoadError(getErrorMessage(error)))
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);

  const totalPeak = useMemo(() => slots.filter((slot) => slot.peak).length, [slots]);
  const policyKey = `${facilityId}:${sportId}:${effectiveFrom}:${availabilityDate}`;

  const loadSlots = async () => {
    if (!facilityId || !sportId) {
      toast.error('Chọn cơ sở và bộ môn.');
      return;
    }
    setLoadingSlots(true);
    try {
      const [courts, policyLookup] = await Promise.all([
        facilityApi.getAvailability(Number(facilityId), Number(sportId), availabilityDate),
        facilityApi.getPricePolicy(Number(facilityId), Number(sportId), effectiveFrom),
      ]);
      if (policyLookup.hasPolicy && !policyLookup.policy) {
        throw new Error('Dữ liệu chính sách giá trả về không nhất quán.');
      }
      const policy = policyLookup.policy;
      const firstSlots = courts[0]?.slots ?? [];
      const rulesBySlot = new Map(policy?.rules.map((rule) => [rule.timeSlotId, rule]) ?? []);
      const policyBasePrice = policy?.basePrice ?? DEFAULT_BASE_PRICE;
      setBasePrice(String(policyBasePrice));
      setWeekendSurcharge(String(policy?.weekendSurchargePercent ?? DEFAULT_WEEKEND_SURCHARGE));
      setSlots(firstSlots.map((slot) => ({
        ...slot,
        hourlyRate: rulesBySlot.get(slot.timeSlotId)?.hourlyRate ?? policyBasePrice,
        peak: rulesBySlot.get(slot.timeSlotId)?.isPeakHour ?? slot.isPeakHour,
      })));
      setLoadedPolicyKey(policyKey);
      setLoadedExistingPolicy(policyLookup.hasPolicy);
      if (!firstSlots.length) toast('Không tìm thấy sân/khung giờ cho bộ môn và cơ sở này.');
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setLoadingSlots(false);
    }
  };

  const updateSlot = (timeSlotId: number, patch: Partial<EditableSlot>) =>
    setSlots((current) => current.map((slot) => slot.timeSlotId === timeSlotId ? { ...slot, ...patch } : slot));

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (saving) return;
    if (!facilityId || !sportId || slots.length === 0 || loadedPolicyKey !== policyKey) {
      toast.error('Hãy tải lại khung giờ và bảng giá cho các lựa chọn hiện tại trước khi lưu.');
      return;
    }
    const invalidSlot = slots.find((slot) => !Number.isFinite(slot.hourlyRate) || slot.hourlyRate <= 0);
    const nextErrors = {
      basePrice: validateNumber(basePrice, 'giá cơ bản', { min: 0, allowZero: false }),
      weekendSurcharge: validateNumber(weekendSurcharge, 'phụ thu cuối tuần', { min: 0, max: 100 }),
      rates: invalidSlot
        ? `Giá khung ${invalidSlot.startTime.slice(0, 5)}–${invalidSlot.endTime.slice(0, 5)} phải lớn hơn 0.`
        : undefined,
    };
    setErrors(nextErrors);
    if (hasErrors(nextErrors)) return;
    setSaving(true);
    try {
      await facilityApi.upsertPricePolicy({
        facilityId: Number(facilityId),
        sportId: Number(sportId),
        basePrice: Number(basePrice),
        weekendSurchargePercent: Number(weekendSurcharge),
        effectiveFrom,
        rules: slots.map((slot) => ({
          timeSlotId: slot.timeSlotId,
          hourlyRate: slot.hourlyRate,
          isPeakHour: slot.peak,
        })),
      });
      setLoadedExistingPolicy(true);
      toast.success('Đã lưu bảng giá.');
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="space-y-6 animate-fade-in">
      <header>
        <p className="text-sm font-medium text-red-700">UC05 · Cấu hình giá</p>
        <h2 className="mt-1 text-xl font-bold sm:text-2xl">Bảng giá động</h2>
        <p className="mt-1 text-sm text-gray-500">Thiết lập giá theo khung giờ và phụ thu cuối tuần cho từng cơ sở, bộ môn.</p>
      </header>

      {loadError && <p role="alert" className="rounded-xl border border-red-200 bg-red-50 p-3 text-sm text-red-700">Không tải được danh sách cơ sở / bộ môn: {loadError}</p>}

      <form onSubmit={submit} noValidate className="space-y-5 rounded-2xl border border-gray-100 bg-white p-4 shadow-sm sm:p-5 md:p-6">
        <section className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <label className="space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Cơ sở</span>
            <select required disabled={loading || facilities.length === 0} value={facilityId} onChange={(e) => { setFacilityId(e.target.value); setSlots([]); setLoadedPolicyKey(''); }} className={inputClass}>
              {facilities.map((facility) => <option key={facility.id} value={facility.id}>{facility.name}</option>)}
            </select>
          </label>
          <label className="space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Bộ môn</span>
            <select required disabled={sports.length === 0} value={sportId} onChange={(e) => { setSportId(e.target.value); setSlots([]); setLoadedPolicyKey(''); }} className={inputClass}>
              {sports.map((sport) => <option key={sport.id} value={sport.id}>{sport.sportName}</option>)}
            </select>
          </label>
          <label className="space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Ngày hiệu lực</span>
            <input required type="date" value={effectiveFrom} onChange={(e) => { setEffectiveFrom(e.target.value); setSlots([]); setLoadedPolicyKey(''); }} className={inputClass} />
          </label>
          <label className="space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Ngày xem khung giờ</span>
            <input required type="date" value={availabilityDate} onChange={(e) => { setAvailabilityDate(e.target.value); setSlots([]); setLoadedPolicyKey(''); }} className={inputClass} />
          </label>
        </section>

        <section className="grid gap-4 rounded-xl bg-gray-50 p-4 sm:grid-cols-2">
          <label className="space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Giá cơ bản (đồng/slot)</span>
            <input required type="number" inputMode="numeric" min={1} step={1000} value={basePrice} onChange={(e) => setBasePrice(e.target.value)} aria-invalid={errors.basePrice ? true : undefined} className={`${inputClass} ${errors.basePrice ? 'border-red-500' : ''}`} />
            {errors.basePrice && <p role="alert" className="text-sm text-red-600">{errors.basePrice}</p>}
          </label>
          <label className="space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Phụ thu cuối tuần (%)</span>
            <input required type="number" inputMode="decimal" min={0} max={100} step={1} value={weekendSurcharge} onChange={(e) => setWeekendSurcharge(e.target.value)} aria-invalid={errors.weekendSurcharge ? true : undefined} className={`${inputClass} ${errors.weekendSurcharge ? 'border-red-500' : ''}`} />
            {errors.weekendSurcharge && <p role="alert" className="text-sm text-red-600">{errors.weekendSurcharge}</p>}
          </label>
        </section>

        <div className="flex flex-wrap items-end justify-between gap-3">
          <div>
            <h3 className="font-semibold">Giá theo khung giờ</h3>
            <p className="text-xs text-gray-500">Tải khung giờ từ lịch sân hiện có, sau đó chỉnh giá và đánh dấu giờ cao điểm.</p>
          </div>
          <button type="button" onClick={() => void loadSlots()} disabled={loadingSlots || loading || facilities.length === 0} className="flex min-h-10 w-full items-center justify-center gap-2 rounded-xl border border-gray-200 px-4 py-2.5 text-sm font-semibold text-gray-700 hover:bg-gray-50 disabled:opacity-60 sm:w-auto">
            {loadingSlots ? <LoaderCircle size={16} className="animate-spin" /> : <Search size={16} />}Tải khung giờ
          </button>
        </div>

        {slots.length > 0 ? (
          <div className="scroll-x rounded-xl border border-gray-100">
            <table className="w-full min-w-[600px] text-left text-sm">
              <thead className="bg-gray-50 text-xs uppercase text-gray-500"><tr><th className="px-4 py-3">Khung giờ</th><th className="px-4 py-3">Giá (đồng)</th><th className="px-4 py-3">Giờ cao điểm</th><th className="px-4 py-3">Giá hiện tại</th></tr></thead>
              <tbody className="divide-y divide-gray-100">
                {slots.map((slot) => <tr key={slot.timeSlotId}>
                  <td className="whitespace-nowrap px-4 py-3 font-medium text-gray-800">{slot.startTime.slice(0, 5)}–{slot.endTime.slice(0, 5)} <span className="text-xs text-gray-400">#{slot.timeSlotId}</span></td>
                  <td className="px-4 py-3"><input aria-label={`Giá slot ${slot.timeSlotId}`} type="number" inputMode="numeric" min={1} step={1000} value={slot.hourlyRate} onChange={(e) => updateSlot(slot.timeSlotId, { hourlyRate: Number(e.target.value) })} className={`min-h-10 w-36 rounded-lg border px-3 py-2 focus:border-red-600 focus:outline-none ${!(slot.hourlyRate > 0) ? 'border-red-500' : 'border-gray-200'}`} /></td>
                  <td className="px-4 py-3"><label className="inline-flex min-h-10 items-center gap-2"><input type="checkbox" checked={slot.peak} onChange={(e) => updateSlot(slot.timeSlotId, { peak: e.target.checked })} className="accent-red-700" /><span>{slot.peak ? 'Cao điểm' : 'Giờ thường'}</span></label></td>
                  <td className="whitespace-nowrap px-4 py-3 text-gray-500">{slot.price.toLocaleString('vi-VN')} đ</td>
                </tr>)}
              </tbody>
            </table>
          </div>
        ) : <div className="rounded-xl border border-dashed border-gray-200 p-8 text-center text-sm text-gray-500">{loading ? 'Đang tải danh sách cơ sở...' : 'Chọn cơ sở, bộ môn rồi bấm “Tải khung giờ” để cấu hình.'}</div>}

        {!loading && facilities.length === 0 && <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-800">Cần tạo cơ sở trước khi cấu hình bảng giá.</p>}

        {errors.rates && <p role="alert" className="text-sm text-red-600">{errors.rates}</p>}

        <div className="flex flex-wrap items-center justify-between gap-3 border-t border-gray-100 pt-4">
          <p className="text-xs text-gray-500">{slots.length} khung giờ · {totalPeak} khung cao điểm</p>
          <button type="submit" disabled={saving || slots.length === 0} className="flex min-h-10 w-full items-center justify-center gap-2 rounded-xl bg-red-700 px-5 py-2.5 font-semibold text-white hover:bg-red-800 disabled:opacity-60 sm:w-auto">
            {saving ? <LoaderCircle size={17} className="animate-spin" /> : <BadgeDollarSign size={17} />}Lưu cấu hình giá
          </button>
        </div>
        <p className="text-xs text-muted">
          {loadedPolicyKey === policyKey && loadedExistingPolicy
            ? 'Đã tải bảng giá đang có đúng ngày hiệu lực; khi lưu, bảng giá này sẽ được cập nhật.'
            : 'Nếu chưa có bảng giá đúng ngày hiệu lực, lưu sẽ tạo bảng giá mới. Khi tính giá, hệ thống chọn bảng giá có ngày hiệu lực gần nhất nhưng không vượt ngày chơi.'}
        </p>
      </form>
    </div>
  );
}
