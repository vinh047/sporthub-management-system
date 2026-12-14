import { useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import toast from 'react-hot-toast';
import { BadgeDollarSign, CirclePlus, Clock, LayoutGrid, LoaderCircle, Plus, RefreshCw, Trash2 } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { facilityApi } from '../../api/facilityApi';
import type { ConfiguredTimeSlot, Facility, PricePolicyLookup, Sport } from '../../api/facilityModels';
import { LoadingState } from '../../components/shared';
import { hasErrors, validateNumber } from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';

const inputClass = 'w-full rounded-xl border border-gray-200 bg-white px-3 py-2.5 focus:border-red-600 focus:outline-none focus:ring-4 focus:ring-red-600/10';
const DEFAULT_BASE_PRICE = 100000;
const DEFAULT_WEEKEND_SURCHARGE = 20;

type PeakRange = { id: number; startTime: string; endTime: string; hourlyRate: string; isNew?: boolean };
type PriceRule = { timeSlotId: number; hourlyRate: number; isPeakHour: boolean };
type TimeSlot = ConfiguredTimeSlot;
type OverviewEntry =
  | { status: 'loading' }
  | { status: 'ready'; lookup: PricePolicyLookup }
  | { status: 'error'; message: string };

const formatVnd = (value: number) => `${Math.round(value).toLocaleString('vi-VN')} đ`;
const serializeForm = (base: string, weekend: string, ranges: PeakRange[]) =>
  JSON.stringify({
    base,
    weekend,
    ranges: ranges.map((range) => [range.startTime, range.endTime, range.hourlyRate]),
  });
const formatDate = (value: string) => {
  if (!value) return '—';
  const [year, month, day] = value.split('-');
  return year && month && day ? `${day}/${month}/${year}` : value;
};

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
  const [loadedPolicyEffectiveFrom, setLoadedPolicyEffectiveFrom] = useState('');
  const [savedSnapshot, setSavedSnapshot] = useState('');
  const [errors, setErrors] = useState<FieldErrors<'basePrice' | 'weekendSurcharge' | 'ranges'>>({});
  const [loadError, setLoadError] = useState('');
  const [overview, setOverview] = useState<Record<string, OverviewEntry>>({});
  const [overviewReloadKey, setOverviewReloadKey] = useState(0);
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

  // Tổng quan tất cả cặp cơ sở × bộ môn cho ngày hiệu lực đang chọn.
  useEffect(() => {
    if (facilities.length === 0 || sports.length === 0 || !effectiveFrom || timeSlots.length === 0) {
      setOverview({});
      return;
    }
    let active = true;
    const combos = facilities.flatMap((facility) =>
      sports.map((sport) => ({
        key: `${facility.id}:${sport.id}`,
        facilityId: facility.id,
        sportId: sport.id,
      })),
    );
    setOverview((previous) => {
      const next = { ...previous };
      combos.forEach((combo) => { next[combo.key] = { status: 'loading' }; });
      return next;
    });
    void Promise.all(combos.map(async (combo) => {
      try {
        const lookup = await facilityApi.getPricePolicy(combo.facilityId, combo.sportId, effectiveFrom);
        return { key: combo.key, entry: { status: 'ready', lookup } as OverviewEntry };
      } catch (error) {
        return { key: combo.key, entry: { status: 'error', message: getErrorMessage(error) } as OverviewEntry };
      }
    })).then((results) => {
      if (!active) return;
      setOverview((previous) => {
        const next = { ...previous };
        results.forEach(({ key, entry }) => { next[key] = entry; });
        return next;
      });
    });
    return () => { active = false; };
  }, [facilities, sports, effectiveFrom, timeSlots, overviewReloadKey]);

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
        const nextBase = String(policy?.basePrice ?? DEFAULT_BASE_PRICE);
        const nextWeekend = String(policy?.weekendSurchargePercent ?? DEFAULT_WEEKEND_SURCHARGE);
        const rules = policy?.rules ?? [];
        const nextRanges = groupPeakRules(timeSlots, rules);
        setBasePrice(nextBase);
        setWeekendSurcharge(nextWeekend);
        setExistingRules(rules.map((rule) => ({ ...rule })));
        setPeakRanges(nextRanges);
        setSavedSnapshot(serializeForm(nextBase, nextWeekend, nextRanges));
        setLoadedExistingPolicy(lookup.hasPolicy);
        setLoadedPolicyEffectiveFrom(policy?.effectiveFrom ?? '');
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
  const isPolicyReady = loadedPolicyKey === policyKey;
  const isDirty = isPolicyReady && serializeForm(basePrice, weekendSurcharge, peakRanges) !== savedSnapshot;
  const selectedFacility = facilities.find((facility) => String(facility.id) === facilityId);
  const selectedSport = sports.find((sport) => String(sport.id) === sportId);
  const totalCombos = facilities.length * sports.length;
  const configuredCombos = Object.values(overview).filter(
    (entry) => entry.status === 'ready' && entry.lookup.policy !== null,
  ).length;

  const selectCell = (nextFacilityId: number, nextSportId: number) => {
    if (facilityId === String(nextFacilityId) && sportId === String(nextSportId)) return;
    setErrors({});
    setLoadedPolicyKey('');
    setFacilityId(String(nextFacilityId));
    setSportId(String(nextSportId));
  };

  const addRange = () => {
    const defaultStart = boundaries.includes('17:00') ? '17:00' : boundaries[0] ?? '';
    const defaultEnd = boundaries.includes('22:00') ? '22:00' : boundaries[boundaries.length - 1] ?? '';
    setPeakRanges((ranges) => [...ranges, {
      id: Date.now() + Math.random(),
      startTime: defaultStart,
      endTime: defaultEnd,
      hourlyRate: String(Math.round((Number(basePrice) || DEFAULT_BASE_PRICE) * 1.2)),
      isNew: true,
    }]);
  };

  const updateRange = (id: number, patch: Partial<PeakRange>) =>
    setPeakRanges((ranges) => ranges.map((range) => range.id === id ? { ...range, ...patch } : range));

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (saving || !isDirty) return;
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
      const rules = createPriceRules(timeSlots, peakRanges, Number(basePrice), existingRules);
      await facilityApi.upsertPricePolicy({
        facilityId: Number(facilityId),
        sportId: Number(sportId),
        basePrice: Number(basePrice),
        weekendSurchargePercent: Number(weekendSurcharge),
        effectiveFrom,
        rules,
      });
      setLoadedExistingPolicy(true);
      setLoadedPolicyEffectiveFrom(effectiveFrom);
      setSavedSnapshot(serializeForm(basePrice, weekendSurcharge, peakRanges));
      setPeakRanges((ranges) => ranges.map((range) => ({ ...range, isNew: false })));
      setExistingRules(rules);
      setOverview((previous) => ({
        ...previous,
        [`${facilityId}:${sportId}`]: {
          status: 'ready',
          lookup: {
            hasPolicy: true,
            policy: {
              facilityId: Number(facilityId),
              sportId: Number(sportId),
              basePrice: Number(basePrice),
              weekendSurchargePercent: Number(weekendSurcharge),
              effectiveFrom,
              rules,
            },
          },
        },
      }));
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
        <h2 className="text-xl font-bold sm:text-2xl">Bảng giá động</h2>
        <p className="mt-1 text-sm text-gray-500">
          Xem tương quan bảng giá giữa tất cả cơ sở và bộ môn; chọn ô bất kỳ để xem hoặc thiết lập chi tiết.
        </p>
      </header>
      {loadError && <p role="alert" className="rounded-xl border border-red-200 bg-red-50 p-3 text-sm text-red-700">Không tải được dữ liệu cấu hình: {loadError}</p>}

      <section className="overflow-hidden rounded-2xl border border-gray-200 bg-white shadow-sm">
        <div className="flex flex-wrap items-end justify-between gap-3 border-b border-gray-100 bg-gradient-to-r from-red-50/80 via-red-50/30 to-white px-4 py-4 sm:px-5">
          <div className="flex items-start gap-3">
            <div>
              <h3 className="flex items-center gap-2 font-semibold text-gray-900">
                <LayoutGrid size={18} className="text-red-700" /> Tổng quan cơ sở × bộ môn
              </h3>
              <p className="mt-1 text-xs text-gray-500">
                Giá áp dụng cho ngày <strong className="font-semibold text-gray-700">{formatDate(effectiveFrom)}</strong>.
                Nhấp vào <strong className="font-semibold text-gray-700">tiêu đề cột/hàng</strong> hoặc một ô để chọn và chuyển xuống khối chi tiết bên dưới.
              </p>
            </div>
          </div>
          <div className="flex flex-wrap items-end gap-2">
            <label className="space-y-1.5">
              <span className="text-sm font-medium text-gray-700">Ngày xem bảng giá</span>
              <input
                type="date"
                value={effectiveFrom}
                onChange={(event) => { setEffectiveFrom(event.target.value); setLoadedPolicyKey(''); }}
                className={inputClass}
              />
            </label>
            <button
              type="button"
              onClick={() => setOverviewReloadKey((key) => key + 1)}
              className="flex min-h-10 items-center gap-2 rounded-xl border border-gray-200 bg-white px-4 py-2 text-sm font-semibold text-gray-700 hover:bg-gray-50"
              title="Tải lại tổng quan bảng giá"
            >
              <RefreshCw size={15} /> Tải lại
            </button>
          </div>
        </div>

        <div className="space-y-4 p-4 sm:p-5">
          {!loading && facilities.length > 0 && sports.length > 0 && (
            <div className="flex flex-wrap items-center gap-2 text-xs">
              <span className="rounded-full bg-gray-100 px-3 py-1 font-medium text-gray-700">
                Đã cấu hình {configuredCombos}/{totalCombos} cặp cơ sở – bộ môn
              </span>
              <span className="flex items-center gap-1.5 text-gray-500">
                <span className="h-2.5 w-2.5 rounded-sm border border-red-500 bg-red-50" /> Đang chọn
              </span>
              <span className="flex items-center gap-1.5 text-gray-500">
                <span className="h-2.5 w-2.5 rounded-sm border border-gray-200 bg-white" /> Đã cấu hình
              </span>
              <span className="flex items-center gap-1.5 text-gray-500">
                <span className="h-2.5 w-2.5 rounded-sm border border-dashed border-gray-300 bg-gray-50" /> Chưa cấu hình
              </span>
            </div>
          )}

          {loading ? (
            <LoadingState label="Đang tải dữ liệu bảng giá…" />
          ) : facilities.length === 0 || sports.length === 0 ? (
            <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-800">
              Cần tạo ít nhất một cơ sở và một bộ môn trước khi cấu hình bảng giá.
            </p>
          ) : (
            <div className="scroll-x rounded-xl border border-gray-200">
              <table
                className="w-full border-separate border-spacing-0 text-left text-sm"
                style={{ tableLayout: 'fixed', minWidth: Math.max(640, 190 + sports.length * 140) }}
              >
                <thead>
                  <tr>
                    <th
                      className="sticky left-0 z-10 border-b border-gray-200 bg-gray-100 px-4 py-3 text-xs font-semibold uppercase text-gray-600"
                      style={{ width: 190 }}
                    >
                      Cơ sở \ Bộ môn
                    </th>
                    {sports.map((sport) => {
                      const isSelectedColumn = sportId === String(sport.id);
                      return (
                        <th key={sport.id} className="border-b border-gray-200 bg-gray-100 p-0">
                          <button
                            type="button"
                            onClick={() =>
                              selectCell(Number(facilityId) || facilities[0].id, sport.id)
                            }
                            title={`Chọn bộ môn ${sport.sportName}`}
                            className={`flex h-full w-full flex-col items-center justify-center gap-0.5 px-2 py-3 text-center text-xs font-semibold uppercase transition ${
                              isSelectedColumn
                                ? 'bg-red-700 text-white'
                                : 'text-gray-600 hover:bg-gray-200 hover:text-gray-900'
                            }`}
                          >
                            <span>{sport.sportName}</span>
                            {!sport.isActive && (
                              <span className={`text-[10px] font-normal ${isSelectedColumn ? 'text-red-100' : 'text-gray-400'}`}>
                                (tạm dừng)
                              </span>
                            )}
                          </button>
                        </th>
                      );
                    })}
                  </tr>
                </thead>
                <tbody>
                  {facilities.map((facility) => {
                    const isSelectedRow = facilityId === String(facility.id);
                    return (
                      <tr key={facility.id}>
                        <th
                          scope="row"
                          className={`sticky left-0 z-10 border-b border-gray-200 p-0 align-middle ${
                            isSelectedRow ? 'bg-red-50' : 'bg-white'
                          }`}
                        >
                          <button
                            type="button"
                            onClick={() =>
                              selectCell(facility.id, Number(sportId) || sports[0].id)
                            }
                            title={`Chọn cơ sở ${facility.name}`}
                            className={`flex h-full w-full flex-col justify-center px-4 py-3 text-left transition ${
                              isSelectedRow ? 'hover:bg-red-100' : 'hover:bg-gray-50'
                            }`}
                          >
                            <span className="block break-words font-semibold leading-snug text-gray-900">
                              {facility.name}
                            </span>
                            <span className="mt-1 flex flex-wrap items-center gap-1.5">
                              <span className={`text-xs ${facility.isActive ? 'text-gray-500' : 'text-red-600'}`}>
                                {facility.isActive ? 'Đang hoạt động' : 'Đã ngưng hoạt động'}
                              </span>
                              {isSelectedRow && (
                                <span className="whitespace-nowrap rounded-full bg-red-700 px-2 py-0.5 text-[10px] font-semibold text-white">
                                  Đang chọn
                                </span>
                              )}
                            </span>
                          </button>
                        </th>
                        {sports.map((sport) => {
                          const key = `${facility.id}:${sport.id}`;
                          const entry = overview[key];
                          const selected = isSelectedRow && sportId === String(sport.id);
                          return (
                            <td key={key} className="border-b border-gray-200 p-1.5 align-top">
                              <PolicyCell
                                entry={entry}
                                selected={selected}
                                timeSlots={timeSlots}
                                onClick={() => selectCell(facility.id, sport.id)}
                              />
                            </td>
                          );
                        })}
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </section>

      <form onSubmit={(event) => void submit(event)} noValidate className="overflow-hidden rounded-2xl border-2 border-red-100 bg-white shadow-sm">
        <div className="flex flex-wrap items-start justify-between gap-3 border-b border-red-100 bg-red-50/50 px-4 py-4 sm:px-5">
          <div className="flex items-start gap-3">
            <div>
              <h3 className="font-semibold text-gray-900">
                Chi tiết bảng giá: {selectedFacility?.name ?? '—'} · {selectedSport?.sportName ?? '—'}
              </h3>
              <p className="mt-1 text-xs text-gray-500">
                Thiết lập nhiều khoảng giờ cao điểm, đơn giá theo slot và phụ thu cuối tuần cho cặp cơ sở – bộ môn đang chọn.
              </p>
            </div>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <span className="rounded-full bg-white px-2.5 py-1 text-xs font-medium text-gray-600 ring-1 ring-gray-200">
              Ngày hiệu lực: {formatDate(effectiveFrom)}
            </span>
            {loadedPolicyKey === policyKey && (
              <span className={`rounded-full px-2.5 py-1 text-xs font-medium ${loadedExistingPolicy ? 'bg-emerald-50 text-emerald-700' : 'bg-white text-gray-600 ring-1 ring-gray-200'}`}>
                {loadedExistingPolicy
                  ? loadedPolicyEffectiveFrom === effectiveFrom
                    ? `Bảng giá hiệu lực từ ${formatDate(loadedPolicyEffectiveFrom)}`
                    : `Đang áp dụng bảng giá hiệu lực từ ${formatDate(loadedPolicyEffectiveFrom)}`
                  : 'Chưa có cấu hình – lưu để tạo mới'}
              </span>
            )}
          </div>
        </div>

        <div className="space-y-5 p-4 sm:p-5 md:p-6">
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
            {/* Khung cao điểm mới thêm nhưng chưa lưu được tô nền vàng để phân biệt với khung đã lưu */}
            {peakRanges.map((range, index) => <div
              key={range.id}
              className={`grid gap-3 rounded-xl border p-3 sm:grid-cols-[1fr_1fr_1.2fr_auto] sm:items-end ${
                range.isNew
                  ? 'border-dashed border-amber-400 bg-amber-50/60 ring-1 ring-amber-300/40'
                  : 'border-gray-100 bg-white'
              }`}
            >
              <div className="flex flex-wrap items-center justify-between gap-2 sm:col-span-4">
                <span className={`text-xs font-semibold ${range.isNew ? 'text-amber-800' : 'text-gray-500'}`}>
                  Khoảng cao điểm {index + 1}
                </span>
                {range.isNew ? (
                  <span className="rounded-full bg-amber-100 px-2 py-0.5 text-[11px] font-semibold text-amber-800">
                    Mới · chưa lưu
                  </span>
                ) : (
                  <span className="rounded-full bg-gray-100 px-2 py-0.5 text-[11px] font-medium text-gray-500">
                    Đã lưu
                  </span>
                )}
              </div>
              <label className="space-y-1"><span className="text-xs font-medium text-gray-600">Bắt đầu</span><select required value={range.startTime} onChange={(event) => updateRange(range.id, { startTime: event.target.value })} className={inputClass}>{boundaries.map((time) => <option key={time} value={time}>{time}</option>)}</select></label>
              <label className="space-y-1"><span className="text-xs font-medium text-gray-600">Kết thúc</span><select required value={range.endTime} onChange={(event) => updateRange(range.id, { endTime: event.target.value })} className={inputClass}>{boundaries.map((time) => <option key={time} value={time}>{time}</option>)}</select></label>
              <label className="space-y-1"><span className="text-xs font-medium text-gray-600">Giá cao điểm (đồng/slot)</span><input aria-label={`Giá khung cao điểm ${index + 1}`} type="number" min={1} max={100000000} step={1000} value={range.hourlyRate} onChange={(event) => updateRange(range.id, { hourlyRate: event.target.value })} className={inputClass} /></label>
              <button type="button" onClick={() => setPeakRanges((ranges) => ranges.filter((item) => item.id !== range.id))} className="flex h-10 w-10 items-center justify-center rounded-lg text-red-600 hover:bg-red-50" aria-label={`Xóa khoảng cao điểm ${index + 1}`}><Trash2 size={16} /></button>
            </div>)}
          </div>
          {errors.ranges && <p role="alert" className="text-sm text-red-600">{errors.ranges}</p>}
        </section>

        <section className="space-y-3">
          <div className="flex flex-wrap items-end justify-between gap-3">
            <div>
              <h3 className="font-semibold">Giá từng khung giờ</h3>
              <p className="text-xs text-gray-500">Bảng giá dự kiến áp dụng theo cấu hình bên trên; các khung cao điểm được đánh dấu màu vàng.</p>
            </div>
            <div className="flex flex-wrap items-center gap-2">
              {loadingPolicy && <span className="inline-flex items-center gap-2 text-xs text-gray-500"><LoaderCircle size={14} className="animate-spin" />Đang tải bảng giá...</span>}
              <button
                type="submit"
                disabled={saving || loadingPolicy || timeSlots.length === 0 || !isDirty}
                title={!isDirty ? 'Chưa có thay đổi nào để lưu' : undefined}
                className="flex min-h-10 items-center justify-center gap-2 rounded-xl bg-red-700 px-5 py-2.5 text-sm font-semibold text-white hover:bg-red-800 disabled:cursor-not-allowed disabled:opacity-50"
              >
                {saving ? <LoaderCircle size={17} className="animate-spin" /> : <BadgeDollarSign size={17} />}Lưu cấu hình giá
              </button>
            </div>
          </div>
          <div className="scroll-x rounded-xl border border-gray-100">
            <table className="w-full text-left text-sm" style={{ minWidth: 520 }}>
              <thead className="bg-gray-50 text-xs uppercase text-gray-500"><tr><th className="px-4 py-3">Khung giờ</th><th className="px-4 py-3">Giá / slot</th><th className="px-4 py-3">Loại giờ</th><th className="px-4 py-3 text-right">Mã khung</th></tr></thead>
              <tbody className="divide-y divide-gray-100">
                {timeSlots.map((slot) => {
                  const rule = mappedRules.find((candidate) => candidate.timeSlotId === slot.id);
                  return (
                    <tr key={slot.id} className={rule?.isPeakHour ? 'bg-amber-50' : ''}>
                      <td className="whitespace-nowrap px-4 py-3 font-medium text-gray-800">{slot.startTime.slice(0, 5)}–{slot.endTime.slice(0, 5)}</td>
                      <td className="whitespace-nowrap px-4 py-3 font-semibold text-gray-900">{(rule?.hourlyRate ?? Number(basePrice)).toLocaleString('vi-VN')} đ</td>
                      <td className="px-4 py-3">{rule?.isPeakHour ? <span className="rounded-full bg-amber-50 px-2 py-1 text-xs font-medium text-amber-800">Cao điểm</span> : <span className="text-gray-500">Giờ thường</span>}</td>
                      <td className="whitespace-nowrap px-4 py-3 text-right text-xs text-gray-400">#{slot.id}</td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </section>

        <div className="flex flex-wrap items-center justify-between gap-3 border-t border-gray-100 pt-4">
          <p className="text-xs text-gray-500">
            {timeSlots.length} khung giờ · {totalPeak} khung cao điểm
            {isPolicyReady && !isDirty ? ' · Chưa có thay đổi để lưu' : isDirty ? ' · Có thay đổi chưa lưu' : ''}
          </p>
        </div>
        <p className="text-xs text-gray-500">
          {loadedPolicyKey === policyKey && loadedExistingPolicy
            ? loadedPolicyEffectiveFrom === effectiveFrom
              ? 'Đã tải bảng giá đúng ngày hiệu lực; khi lưu, bảng giá này sẽ được cập nhật.'
              : `Đang hiển thị bảng giá có hiệu lực từ ${formatDate(loadedPolicyEffectiveFrom)}. Khi lưu, hệ thống tạo bảng giá mới hiệu lực từ ${formatDate(effectiveFrom)} và giữ lại lịch sử bảng giá cũ.`
            : 'Nếu chưa có bảng giá đúng ngày hiệu lực, lưu sẽ tạo bảng giá mới. Khi tính giá, hệ thống chọn ngày hiệu lực gần nhất không vượt ngày chơi.'}
        </p>
        </div>
      </form>
    </div>
  );
}

function PolicyCell({
  entry,
  selected,
  timeSlots,
  onClick,
}: {
  entry: OverviewEntry | undefined;
  selected: boolean;
  timeSlots: TimeSlot[];
  onClick: () => void;
}) {
  const lookup = entry?.status === 'ready' ? entry.lookup : null;
  const policy = lookup?.policy ?? null;
  const ranges = policy ? groupPeakRules(timeSlots, policy.rules) : [];
  const baseClass = selected
    ? 'border-red-500 bg-red-50 shadow-sm'
    : policy
      ? 'border-gray-200 bg-white hover:border-red-300 hover:bg-red-50'
      : 'border-dashed border-gray-300 bg-gray-50 hover:border-gray-400 hover:bg-white';

  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={selected}
      className={`flex h-full w-full flex-col rounded-lg border p-3 text-left transition ${baseClass}`}
      style={{ minHeight: policy ? 104 : 92 }}
    >
      {!entry || entry.status === 'loading' ? (
        <span className="flex h-full w-full items-center justify-center gap-1.5 text-xs text-gray-400">
          <LoaderCircle size={13} className="animate-spin" /> Đang tải…
        </span>
      ) : entry.status === 'error' ? (
        <span className="flex h-full w-full flex-col items-center justify-center gap-1 text-center">
          <span className="text-xs font-medium text-red-600">Không tải được</span>
          <span className="text-xs text-gray-400">Thử lại sau</span>
        </span>
      ) : policy ? (
        <span className="flex w-full flex-col gap-1.5">
          <span className="flex flex-wrap items-baseline justify-between gap-1">
            <span className="text-base font-bold text-gray-900">{formatVnd(policy.basePrice)}</span>
            <span className="rounded bg-emerald-50 px-1.5 py-0.5 text-[11px] font-semibold text-emerald-700">Đã cấu hình</span>
          </span>
          <span className="text-xs text-gray-500">Cuối tuần +{policy.weekendSurchargePercent}%</span>
          {ranges.length > 0 ? (
            <span className="flex flex-wrap items-center gap-1 text-xs font-medium text-amber-800">
              <Clock size={12} />
              {ranges.map((range) => `${range.startTime}–${range.endTime}`).join(', ')}
            </span>
          ) : (
            <span className="text-xs text-gray-400">Không có giờ cao điểm</span>
          )}
        </span>
      ) : (
        <span className="flex h-full w-full flex-col items-center justify-center gap-1 text-center text-gray-400">
          <Plus size={18} />
          <span className="text-xs font-medium text-gray-500">Chưa thiết lập</span>
          <span className="text-[11px]">Nhấn để cấu hình</span>
        </span>
      )}
    </button>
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
