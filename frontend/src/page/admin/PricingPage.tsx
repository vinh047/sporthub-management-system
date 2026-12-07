import { useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import toast from 'react-hot-toast';
import { BadgeDollarSign, CirclePlus, LoaderCircle, Trash2 } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { facilityApi } from '../../api/facilityApi';
import type { ConfiguredTimeSlot, Facility, PricePolicyLookup, Sport } from '../../api/facilityModels';
import { hasErrors, validateNumber } from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';

const inputClass = 'w-full rounded-xl border border-gray-200 bg-white px-3 py-2.5 focus:border-red-600 focus:outline-none focus:ring-4 focus:ring-red-600/10';
const DEFAULT_BASE_PRICE = 100000;
const DEFAULT_WEEKEND_SURCHARGE = 20;

type PeakRange = { id: number; startTime: string; endTime: string; hourlyRate: string };
type PriceRule = { timeSlotId: number; hourlyRate: number; isPeakHour: boolean };
type TimeSlot = ConfiguredTimeSlot;

export default function PricingPage() {
  const [facilities, setFacilities] = useState<Facility[]>([]);
  const [sports, setSports] = useState<Sport[]>([]);
  const [timeSlots, setTimeSlots] = useState<TimeSlot[]>([]);
  const [facilityId, setFacilityId] = useState('');
  const [sportId, setSportId] = useState('');
  const [effectiveFrom, setEffectiveFrom] = useState(new Date().toLocaleDateString('sv-SE'));
  const [basePrice, setBasePrice] = useState(String(DEFAULT_BASE_PRICE));
  const [weekendSurcharge, setWeekendSurcharge] = useState(String(DEFAULT_WEEKEND_SURCHARGE));
  const [peakRanges, setPeakRanges] = useState<PeakRange[]>([]);
  const [existingRules, setExistingRules] = useState<PriceRule[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadingPolicy, setLoadingPolicy] = useState(false);
  const [saving, setSaving] = useState(false);
  const [loadedPolicyKey, setLoadedPolicyKey] = useState('');
  const [loadedExistingPolicy, setLoadedExistingPolicy] = useState(false);
  const [errors, setErrors] = useState<FieldErrors<'basePrice' | 'weekendSurcharge' | 'ranges'>>({});
  const [loadError, setLoadError] = useState('');
  const policyKey = `${facilityId}:${sportId}:${effectiveFrom}`;

  useEffect(() => {
    let active = true;
    void Promise.all([
      facilityApi.getFacilities(),
      facilityApi.getSports(),
      facilityApi.getConfiguredTimeSlots(),
    ]).then(([facilityRows, sportRows, slots]) => {
      if (!active) return;
      setFacilities(facilityRows);
      setSports(sportRows);
      setTimeSlots([...slots].sort((a, b) => a.startTime.localeCompare(b.startTime)));
      setFacilityId(facilityRows[0] ? String(facilityRows[0].id) : '');
      setSportId(sportRows[0] ? String(sportRows[0].id) : '');
    }).catch((error: unknown) => setLoadError(getErrorMessage(error)))
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);

  useEffect(() => {
    if (!facilityId || !sportId || !effectiveFrom || timeSlots.length === 0) {
      setLoadedPolicyKey('');
      return;
    }
    let active = true;
    setLoadingPolicy(true);
    setLoadedPolicyKey('');
    void facilityApi.getPricePolicy(Number(facilityId), Number(sportId), effectiveFrom)
      .then((lookup: PricePolicyLookup) => {
        if (!active) return;
        if (lookup.hasPolicy && !lookup.policy) throw new Error('Dữ liệu chính sách giá trả về không nhất quán.');
        const policy = lookup.policy;
        setBasePrice(String(policy?.basePrice ?? DEFAULT_BASE_PRICE));
        setWeekendSurcharge(String(policy?.weekendSurchargePercent ?? DEFAULT_WEEKEND_SURCHARGE));
        const rules = policy?.rules ?? [];
        setExistingRules(rules.map((rule) => ({ ...rule })));
        setPeakRanges(groupPeakRules(timeSlots, rules));
        setLoadedExistingPolicy(lookup.hasPolicy);
        setLoadedPolicyKey(policyKey);
      })
      .catch((error: unknown) => {
        if (active) toast.error(getErrorMessage(error));
      })
      .finally(() => { if (active) setLoadingPolicy(false); });
    return () => { active = false; };
  }, [facilityId, sportId, effectiveFrom, timeSlots, policyKey]);

  const boundaries = useMemo(() => Array.from(new Set(timeSlots.flatMap((slot) => [
    slot.startTime.slice(0, 5), slot.endTime.slice(0, 5),
  ]))).sort(), [timeSlots]);
  const mappedRules = useMemo(
    () => createPriceRules(timeSlots, peakRanges, Number(basePrice), existingRules),
    [timeSlots, peakRanges, basePrice, existingRules],
  );
  const totalPeak = mappedRules.filter((rule) => rule.isPeakHour).length;

  const addRange = () => {
    const defaultStart = boundaries.includes('17:00') ? '17:00' : boundaries[0] ?? '';
    const defaultEnd = boundaries.includes('22:00') ? '22:00' : boundaries[boundaries.length - 1] ?? '';
    setPeakRanges((ranges) => [...ranges, {
      id: Date.now() + Math.random(),
      startTime: defaultStart,
      endTime: defaultEnd,
      hourlyRate: String(Math.round((Number(basePrice) || DEFAULT_BASE_PRICE) * 1.2)),
    }]);
  };

  const updateRange = (id: number, patch: Partial<PeakRange>) =>
    setPeakRanges((ranges) => ranges.map((range) => range.id === id ? { ...range, ...patch } : range));

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (saving) return;
    if (!facilityId || !sportId || !timeSlots.length || loadedPolicyKey !== policyKey || loadingPolicy) {
      toast.error('Chọn cơ sở, bộ môn và chờ tải xong chính sách giá trước khi lưu.');
      return;
    }
    const rangeError = validatePeakRanges(timeSlots, peakRanges);
    const nextErrors = {
      basePrice: validateNumber(basePrice, 'giá cơ bản', { min: 0, max: 100000000, allowZero: false }),
      weekendSurcharge: validateNumber(weekendSurcharge, 'phụ thu cuối tuần', { min: 0, max: 1000 }),
      ranges: rangeError,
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
        rules: createPriceRules(timeSlots, peakRanges, Number(basePrice), existingRules),
      });
      setLoadedExistingPolicy(true);
      setExistingRules(createPriceRules(timeSlots, peakRanges, Number(basePrice), existingRules));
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
        <p className="mt-1 text-sm text-gray-500">Thiết lập nhiều khoảng giờ cao điểm, đơn giá theo slot và phụ thu cuối tuần.</p>
      </header>
      {loadError && <p role="alert" className="rounded-xl border border-red-200 bg-red-50 p-3 text-sm text-red-700">Không tải được dữ liệu cấu hình: {loadError}</p>}

      <form onSubmit={(event) => void submit(event)} noValidate className="space-y-5 rounded-2xl border border-gray-100 bg-white p-4 shadow-sm sm:p-5 md:p-6">
        <section className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          <label className="space-y-1.5"><span className="text-sm font-medium text-gray-700">Cơ sở</span>
            <select required disabled={loading || facilities.length === 0} value={facilityId} onChange={(event) => { setFacilityId(event.target.value); setLoadedPolicyKey(''); }} className={inputClass}>
              {facilities.map((facility) => <option key={facility.id} value={facility.id}>{facility.name}</option>)}
            </select>
          </label>
          <label className="space-y-1.5"><span className="text-sm font-medium text-gray-700">Bộ môn</span>
            <select required disabled={loading || sports.length === 0} value={sportId} onChange={(event) => { setSportId(event.target.value); setLoadedPolicyKey(''); }} className={inputClass}>
              {sports.map((sport) => <option key={sport.id} value={sport.id}>{sport.sportName}</option>)}
            </select>
          </label>
          <label className="space-y-1.5"><span className="text-sm font-medium text-gray-700">Ngày hiệu lực</span>
            <input required type="date" value={effectiveFrom} onChange={(event) => { setEffectiveFrom(event.target.value); setLoadedPolicyKey(''); }} className={inputClass} />
          </label>
        </section>

        <section className="grid gap-4 rounded-xl bg-gray-50 p-4 sm:grid-cols-2">
          <PriceField label="Giá cơ bản (đồng/slot)" value={basePrice} error={errors.basePrice} onChange={setBasePrice} max="100000000" />
          <PriceField label="Phụ thu cuối tuần (%)" value={weekendSurcharge} error={errors.weekendSurcharge} onChange={setWeekendSurcharge} max="1000" />
        </section>

        <section className="space-y-3">
          <div className="flex flex-wrap items-end justify-between gap-3">
            <div>
              <h3 className="font-semibold">Khoảng giờ cao điểm</h3>
              <p className="mt-1 text-xs text-gray-500">Chỉ dùng ranh giới của các slot đã cấu hình; khoảng trùng hoặc cắt ngang một slot sẽ bị từ chối.</p>
            </div>
            <button type="button" onClick={addRange} disabled={timeSlots.length === 0} className="flex min-h-10 items-center gap-2 rounded-xl border border-gray-200 px-4 py-2 text-sm font-semibold text-gray-700 hover:bg-gray-50 disabled:opacity-50"><CirclePlus size={16} />Thêm khung cao điểm</button>
          </div>
          {peakRanges.length === 0 && <p className="rounded-xl border border-dashed border-gray-200 p-4 text-sm text-gray-500">Chưa có khoảng cao điểm. Các slot sẽ áp dụng giá cơ bản hoặc giá thường đã lưu.</p>}
          <div className="space-y-2">
            {peakRanges.map((range, index) => <div key={range.id} className="grid gap-3 rounded-xl border border-gray-100 p-3 sm:grid-cols-[1fr_1fr_1.2fr_auto] sm:items-end">
              <label className="space-y-1"><span className="text-xs font-medium text-gray-600">Bắt đầu</span><select required value={range.startTime} onChange={(event) => updateRange(range.id, { startTime: event.target.value })} className={inputClass}>{boundaries.map((time) => <option key={time} value={time}>{time}</option>)}</select></label>
              <label className="space-y-1"><span className="text-xs font-medium text-gray-600">Kết thúc</span><select required value={range.endTime} onChange={(event) => updateRange(range.id, { endTime: event.target.value })} className={inputClass}>{boundaries.map((time) => <option key={time} value={time}>{time}</option>)}</select></label>
              <label className="space-y-1"><span className="text-xs font-medium text-gray-600">Giá cao điểm (đồng/slot)</span><input aria-label={`Giá khung cao điểm ${index + 1}`} type="number" min={1} max={100000000} step={1000} value={range.hourlyRate} onChange={(event) => updateRange(range.id, { hourlyRate: event.target.value })} className={inputClass} /></label>
              <button type="button" onClick={() => setPeakRanges((ranges) => ranges.filter((item) => item.id !== range.id))} className="flex h-10 w-10 items-center justify-center rounded-lg text-red-600 hover:bg-red-50" aria-label={`Xóa khoảng cao điểm ${index + 1}`}><Trash2 size={16} /></button>
            </div>)}
          </div>
          {errors.ranges && <p role="alert" className="text-sm text-red-600">{errors.ranges}</p>}
        </section>

        <section className="space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div><h3 className="font-semibold">Quy tắc theo slot cấu hình</h3><p className="text-xs text-gray-500">Khoảng cao điểm được ánh xạ sang ID TimeSlot thực tế; không cần lịch sân hoặc dữ liệu đặt chỗ.</p></div>
            {loadingPolicy && <span className="inline-flex items-center gap-2 text-xs text-gray-500"><LoaderCircle size={14} className="animate-spin" />Đang tải bảng giá...</span>}
          </div>
          <div className="scroll-x rounded-xl border border-gray-100">
            <table className="w-full min-w-[560px] text-left text-sm">
              <thead className="bg-gray-50 text-xs uppercase text-gray-500"><tr><th className="px-4 py-3">Khung giờ</th><th className="px-4 py-3">TimeSlot ID</th><th className="px-4 py-3">Giá đồng/slot</th><th className="px-4 py-3">Loại giờ</th></tr></thead>
              <tbody className="divide-y divide-gray-100">
                {timeSlots.map((slot) => {
                  const rule = mappedRules.find((candidate) => candidate.timeSlotId === slot.id);
                  return <tr key={slot.id}><td className="whitespace-nowrap px-4 py-3 font-medium text-gray-800">{slot.startTime.slice(0, 5)}–{slot.endTime.slice(0, 5)}</td><td className="px-4 py-3 text-gray-500">#{slot.id}</td><td className="whitespace-nowrap px-4 py-3">{(rule?.hourlyRate ?? Number(basePrice)).toLocaleString('vi-VN')} đ</td><td className="px-4 py-3">{rule?.isPeakHour ? <span className="rounded-full bg-amber-50 px-2 py-1 text-xs font-medium text-amber-800">Cao điểm</span> : <span className="text-gray-500">Giờ thường</span>}</td></tr>;
                })}
              </tbody>
            </table>
          </div>
        </section>

        {!loading && facilities.length === 0 && <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-800">Cần tạo cơ sở trước khi cấu hình bảng giá.</p>}
        <div className="flex flex-wrap items-center justify-between gap-3 border-t border-gray-100 pt-4">
          <p className="text-xs text-gray-500">{timeSlots.length} khung giờ · {totalPeak} khung cao điểm</p>
          <button type="submit" disabled={saving || loadingPolicy || timeSlots.length === 0} className="flex min-h-10 w-full items-center justify-center gap-2 rounded-xl bg-red-700 px-5 py-2.5 font-semibold text-white hover:bg-red-800 disabled:opacity-60 sm:w-auto">
            {saving ? <LoaderCircle size={17} className="animate-spin" /> : <BadgeDollarSign size={17} />}Lưu cấu hình giá
          </button>
        </div>
        <p className="text-xs text-muted">
          {loadedPolicyKey === policyKey && loadedExistingPolicy
            ? 'Đã tải bảng giá đang có đúng ngày hiệu lực; khi lưu, bảng giá này sẽ được cập nhật.'
            : 'Nếu chưa có bảng giá đúng ngày hiệu lực, lưu sẽ tạo bảng giá mới. Khi tính giá, hệ thống chọn ngày hiệu lực gần nhất không vượt ngày chơi.'}
        </p>
      </form>
    </div>
  );
}

function PriceField({ label, value, error, max, onChange }: { label: string; value: string; error?: string; max: string; onChange: (value: string) => void }) {
  return <label className="space-y-1.5"><span className="text-sm font-medium text-gray-700">{label}</span><input required type="number" inputMode="numeric" min={label.includes('%') ? 0 : 1} max={max} step={label.includes('%') ? 1 : 1000} value={value} onChange={(event) => onChange(event.target.value)} aria-invalid={error ? true : undefined} className={`${inputClass} ${error ? 'border-red-500' : ''}`} />{error && <span role="alert" className="block text-sm text-red-600">{error}</span>}</label>;
}

function groupPeakRules(slots: TimeSlot[], rules: PriceRule[]): PeakRange[] {
  const ruleBySlot = new Map(rules.map((rule) => [rule.timeSlotId, rule]));
  const sorted = [...slots].sort((a, b) => a.startTime.localeCompare(b.startTime));
  const ranges: PeakRange[] = [];
  let group: { startTime: string; endTime: string; hourlyRate: number } | null = null;
  const flush = () => {
    if (group) ranges.push({
      id: ranges.length + 1,
      startTime: group.startTime.slice(0, 5),
      endTime: group.endTime.slice(0, 5),
      hourlyRate: String(group.hourlyRate),
    });
    group = null;
  };
  for (const slot of sorted) {
    const rule = ruleBySlot.get(slot.id);
    if (!rule?.isPeakHour) {
      flush();
      continue;
    }
    if (!group || group.endTime !== slot.startTime || group.hourlyRate !== rule.hourlyRate) {
      flush();
      group = { startTime: slot.startTime, endTime: slot.endTime, hourlyRate: rule.hourlyRate };
    } else {
      group.endTime = slot.endTime;
    }
  }
  flush();
  return ranges;
}

function validatePeakRanges(slots: TimeSlot[], ranges: PeakRange[]): string | undefined {
  const ordered = [...ranges].sort((a, b) => a.startTime.localeCompare(b.startTime));
  for (let index = 0; index < ordered.length; index += 1) {
    const range = ordered[index];
    if (!range.startTime || !range.endTime || range.startTime >= range.endTime) {
      return 'Mỗi khoảng cao điểm phải có giờ bắt đầu trước giờ kết thúc.';
    }
    if (!Number.isFinite(Number(range.hourlyRate)) || Number(range.hourlyRate) <= 0 || Number(range.hourlyRate) > 100000000) {
      return `Giá cao điểm ${index + 1} phải từ 1 đến 100.000.000 đồng.`;
    }
    if (index > 0 && range.startTime < ordered[index - 1].endTime) {
      return 'Các khoảng giờ cao điểm không được chồng lấn.';
    }
    const intersected = slots.filter((slot) => slot.startTime.slice(0, 5) < range.endTime && slot.endTime.slice(0, 5) > range.startTime);
    if (intersected.length === 0 || intersected.some((slot) => slot.startTime.slice(0, 5) < range.startTime || slot.endTime.slice(0, 5) > range.endTime)) {
      return `Khoảng ${range.startTime}–${range.endTime} không khớp ranh giới khung giờ đã cấu hình.`;
    }
  }
  return undefined;
}

function createPriceRules(slots: TimeSlot[], ranges: PeakRange[], basePrice: number, existingRules: PriceRule[]): PriceRule[] {
  const previous = new Map(existingRules.map((rule) => [rule.timeSlotId, rule]));
  return slots.map((slot) => {
    const start = slot.startTime.slice(0, 5);
    const end = slot.endTime.slice(0, 5);
    const range = ranges.find((item) => start >= item.startTime && end <= item.endTime);
    const oldRule = previous.get(slot.id);
    return {
      timeSlotId: slot.id,
      hourlyRate: range ? Number(range.hourlyRate) : oldRule && !oldRule.isPeakHour ? oldRule.hourlyRate : basePrice,
      isPeakHour: Boolean(range),
    };
  });
}
