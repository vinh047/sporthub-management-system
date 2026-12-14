import { useCallback, useEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import toast from 'react-hot-toast';
import { CalendarDays, LoaderCircle, MapPin, ReceiptText, Trophy } from 'lucide-react';
import { Link, useLocation } from 'react-router-dom';
import { bookingApi } from '../../api/bookingApi';
import type { Booking, CourtAvailability, SlotAvailability } from '../../api/bookingApi';
import { facilityApi } from '../../api/facilityApi';
import type { Facility, Sport } from '../../api/facilityModels';
import { promotionApi } from '../../api/promotionApi';
import type { EligibleVoucher } from '../../api/promotionApi';
import { getErrorMessage } from '../../api/errors';
import CourtBookingCart from '../../components/booking/CourtBookingCart';
import CourtTimeGrid from '../../components/CourtTimeGrid';
import HoldCountdownTimer from '../../components/HoldCountdownTimer';
import { useCourtStatus } from '../../hooks/useSignalR';
import { EmptyState } from '../../components/shared';

const getVietnamDateTime = (timestamp: number) => {
  const parts = new Map<string, string>(new Intl.DateTimeFormat('en-CA', {
    timeZone: 'Asia/Ho_Chi_Minh',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
    hourCycle: 'h23',
  }).formatToParts(timestamp).map(({ type, value }) => [type, value]));
  const part = (name: string) => {
    const value = parts.get(name);
    if (!value) throw new Error(`Missing ${name} in Vietnam date/time formatter.`);
    return value;
  };

  return {
    date: `${part('year')}-${part('month')}-${part('day')}`,
    time: `${part('hour')}:${part('minute')}:${part('second')}`,
  };
};

const today = () => getVietnamDateTime(Date.now()).date;
const tomorrow = () => {
  const date = new Date(`${today()}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + 1);
  return date.toISOString().slice(0, 10);
};
const slotHasStarted = (playDate: string, slot: SlotAvailability, current: { date: string; time: string }) =>
  playDate < current.date || (playDate === current.date && slot.startTime <= current.time);
const isValidDate = (value: string | null): value is string => {
  if (!value || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return false;
  const date = new Date(`${value}T00:00:00`);
  const formattedDate = `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
  return !Number.isNaN(date.getTime()) && formattedDate === value;
};

const isContiguous = (slots: SlotAvailability[]) =>
  slots.every((slot, index) => index === 0 || slots[index - 1].endTime === slot.startTime);

const memberTierLabels: Record<string, string> = {
  bronze: 'Đồng',
  silver: 'Bạc',
  gold: 'Vàng',
  platinum: 'Kim cương',
  diamond: 'Kim cương',
};

const formatMemberTier = (tier: string | null | undefined) =>
  tier ? memberTierLabels[tier.trim().toLowerCase()] ?? tier : 'thành viên';

export default function BookingPage() {
  const { search } = useLocation();
  const filters = new URLSearchParams(search);
  const [facilities, setFacilities] = useState<Facility[]>([]);
  const [sports, setSports] = useState<Sport[]>([]);
  const [catalogLoading, setCatalogLoading] = useState(true);
  const [facilityId, setFacilityId] = useState<number>(Number(filters.get('facilityId')) || 0);
  const [sportId, setSportId] = useState<number>(Number(filters.get('sportId')) || 0);
  const [playDate, setPlayDate] = useState(() => {
    const requestedDate = filters.get('date');
    return isValidDate(requestedDate) ? requestedDate : tomorrow();
  });
  const [courts, setCourts] = useState<CourtAvailability[]>([]);
  const [loading, setLoading] = useState(false);
  const [selectedCourtId, setSelectedCourtId] = useState<number | null>(null);
  const [selectedSlotIds, setSelectedSlotIds] = useState<Set<number>>(() => new Set());
  const [hold, setHold] = useState<Booking | null>(null);
  const [holding, setHolding] = useState(false);
  const [paying, setPaying] = useState(false);
  const [cancellingHold, setCancellingHold] = useState(false);
  const [availabilityError, setAvailabilityError] = useState<string | null>(null);
  const [eligibleVouchers, setEligibleVouchers] = useState<EligibleVoucher[]>([]);
  const [selectedVoucherId, setSelectedVoucherId] = useState<number | null>(null);
  const [redeemingVoucher, setRedeemingVoucher] = useState(false);
  const [promoCode, setPromoCode] = useState('');
  const [promoError, setPromoError] = useState<string | null>(null);
  const [applyingCode, setApplyingCode] = useState(false);
  const [currentTime, setCurrentTime] = useState(() => getVietnamDateTime(Date.now()));
  const requestId = useRef(0);
  const holdingRef = useRef(false);

  useEffect(() => {
    let active = true;
    void Promise.all([facilityApi.getFacilities(), facilityApi.getSports()])
      .then(([facilityRows, sportRows]) => {
        if (!active) return;
        setFacilities(facilityRows);
        setSports(sportRows);
        setFacilityId((current) => facilityRows.some((item) => item.id === current) ? current : facilityRows[0]?.id ?? 0);
        setSportId((current) => sportRows.some((item) => item.id === current) ? current : sportRows[0]?.id ?? 0);
      })
      .catch((error) => toast.error(getErrorMessage(error)))
      .finally(() => { if (active) setCatalogLoading(false); });
    return () => { active = false; };
  }, []);

  const isSlotInPast = useCallback((slot: SlotAvailability) => {
    return slotHasStarted(playDate, slot, currentTime);
  }, [currentTime, playDate]);

  // Ngày chơi nhập tay có thể sai / ở quá khứ: báo ngay dưới ô, không gọi API
  const dateError = !isValidDate(playDate)
    ? 'Vui lòng chọn ngày chơi hợp lệ.'
    : playDate < currentTime.date
      ? 'Không thể đặt sân cho ngày đã qua.'
      : undefined;

  const loadAvailability = useCallback(async () => {
    if (facilityId <= 0 || sportId <= 0 || !isValidDate(playDate) || playDate < today()) return;
    const currentRequestId = ++requestId.current;
    setLoading(true);
    setAvailabilityError(null);
    try {
      const result = await bookingApi.getAvailability(facilityId, sportId, playDate);
      if (currentRequestId === requestId.current) setCourts(result);
    } catch (error) {
      if (currentRequestId === requestId.current) {
        setCourts([]);
        setAvailabilityError(getErrorMessage(error));
      }
    } finally {
      if (currentRequestId === requestId.current) setLoading(false);
    }
  }, [facilityId, sportId, playDate]);

  useEffect(() => {
    const timeoutId = window.setTimeout(() => void loadAvailability(), 0);
    return () => {
      window.clearTimeout(timeoutId);
      requestId.current += 1;
    };
  }, [loadAvailability]);

  const handleSlotUpdate = useCallback((update: { courtId: number; timeSlotId: number; status: string }) => {
    setCourts((current) => current.map((court) => (
      court.courtId !== update.courtId
        ? court
        : {
            ...court,
            slots: court.slots.map((slot) => (
              slot.timeSlotId !== update.timeSlotId
                ? slot
                : { ...slot, status: update.status, isAvailable: update.status === 'Available' }
            )),
          }
    )));
    if (holdingRef.current) return;

    if (
      update.status !== 'Available'
      && update.courtId === selectedCourtId
      && selectedSlotIds.has(update.timeSlotId)
    ) {
      const next = new Set(selectedSlotIds);
      next.delete(update.timeSlotId);
      setSelectedSlotIds(next);
      if (next.size === 0) setSelectedCourtId(null);
      toast('Một khung giờ bạn chọn vừa được cập nhật và không còn trống; đã bỏ khỏi giỏ.', {
        id: 'selected-court-slot-unavailable',
      });
    }
  }, [selectedCourtId, selectedSlotIds]);

  useCourtStatus(facilityId, playDate, handleSlotUpdate);

  const selectedCourt = courts.find((court) => court.courtId === selectedCourtId) ?? null;
  const selectedSlots = selectedCourt
    ? selectedCourt.slots.filter((slot) => selectedSlotIds.has(slot.timeSlotId))
    : [];

  useEffect(() => {
    const intervalId = window.setInterval(() => {
      const current = getVietnamDateTime(Date.now());
      setCurrentTime(current);
      if (!selectedCourt) return;

      const expiredSlotIds = selectedCourt.slots
        .filter((slot) => selectedSlotIds.has(slot.timeSlotId) && slotHasStarted(playDate, slot, current))
        .map((slot) => slot.timeSlotId);
      if (expiredSlotIds.length === 0) return;

      const remainingSlotIds = new Set(selectedSlotIds);
      expiredSlotIds.forEach((timeSlotId) => remainingSlotIds.delete(timeSlotId));
      setSelectedSlotIds(remainingSlotIds);
      if (remainingSlotIds.size === 0) setSelectedCourtId(null);
      toast('Khung giờ đã bắt đầu và được bỏ khỏi giỏ.', { id: 'selected-slot-started' });
    }, 5_000);
    return () => window.clearInterval(intervalId);
  }, [playDate, selectedCourt, selectedSlotIds]);

  const selectedTotal = selectedSlots.reduce((total, slot) => total + slot.price, 0);
  const selectionIsContiguous = isContiguous(selectedSlots);
  const allSlotsAvailable = selectedSlots.length === selectedSlotIds.size
    && selectedSlots.every((slot) => slot.status === 'Available' && slot.isAvailable && !isSlotInPast(slot));

  const clearSelection = () => {
    setSelectedCourtId(null);
    setSelectedSlotIds(new Set());
  };

  const removeSelectedSlot = (timeSlotId: number) => {
    const next = new Set(selectedSlotIds);
    next.delete(timeSlotId);
    setSelectedSlotIds(next);
    if (next.size === 0) setSelectedCourtId(null);
  };

  const toggleSlot = (court: CourtAvailability, slot: SlotAvailability) => {
    if (slot.status !== 'Available' || !slot.isAvailable || slotHasStarted(playDate, slot, getVietnamDateTime(Date.now()))) return;

    if (selectedCourtId !== null && selectedCourtId !== court.courtId && selectedSlotIds.size > 0) {
      toast.error('Một lượt giữ chỗ chỉ áp dụng cho một sân. Xóa giờ đang chọn trước khi đổi sân.');
      return;
    }

    if (selectedSlotIds.has(slot.timeSlotId)) {
      const next = new Set(selectedSlotIds);
      next.delete(slot.timeSlotId);
      setSelectedSlotIds(next);
      if (next.size === 0) setSelectedCourtId(null);
      return;
    }

    const candidateIds = new Set(selectedSlotIds);
    candidateIds.add(slot.timeSlotId);
    const candidateSlots = court.slots.filter((item) => candidateIds.has(item.timeSlotId));
    if (!isContiguous(candidateSlots)) {
      toast.error('Hãy chọn các khung giờ liền nhau trên cùng một sân.');
      return;
    }

    setSelectedCourtId(court.courtId);
    setSelectedSlotIds(candidateIds);
  };

  const selectDragRange = (court: CourtAvailability, startSlotId: number, endSlotId: number) => {
    if (selectedCourtId !== null && selectedCourtId !== court.courtId && selectedSlotIds.size > 0) return;

    const startIndex = court.slots.findIndex((slot) => slot.timeSlotId === startSlotId);
    const endIndex = court.slots.findIndex((slot) => slot.timeSlotId === endSlotId);
    if (startIndex < 0 || endIndex < 0) return;

    const current = getVietnamDateTime(Date.now());
    const step = startIndex <= endIndex ? 1 : -1;
    const range: SlotAvailability[] = [];
    for (let index = startIndex; index !== endIndex + step; index += step) {
      const slot = court.slots[index];
      const previous = range.at(-1);
      const slotAvailable = slot.status === 'Available' && slot.isAvailable
        && !slotHasStarted(playDate, slot, current);
      const timeIsContinuous = !previous || (
        step > 0 ? previous.endTime === slot.startTime : slot.endTime === previous.startTime
      );
      if (!slotAvailable || !timeIsContinuous) break;
      range.push(slot);
    }

    if (range.length === 0) return;
    setSelectedCourtId(court.courtId);
    setSelectedSlotIds(new Set(range.map((slot) => slot.timeSlotId)));
  };

  const submitFilters = (event: FormEvent) => {
    event.preventDefault();
    if (dateError) return;
    clearSelection();
    void loadAvailability();
  };

  const holdSelectedSlot = async () => {
    if (!selectedCourt || selectedSlots.length === 0 || !selectionIsContiguous || !allSlotsAvailable || holdingRef.current) return;
    holdingRef.current = true;
    setHolding(true);
    try {
      const booking = await bookingApi.hold(
        selectedCourt.courtId,
        playDate,
        selectedSlots.map((slot) => slot.timeSlotId)
      );
      setHold(booking);
      setEligibleVouchers([]);
      setSelectedVoucherId(null);
      setPromoCode('');
      setPromoError(null);
      clearSelection();
      try {
        const applied = await promotionApi.autoApplyBest(booking.id);
        if (applied) {
          setHold((current) => current
            ? {
              ...current,
              discountAmount: applied.discountAmount,
              finalAmount: applied.finalAmount,
              promoCode: applied.promoCode,
              tierDiscountAmount: applied.tierDiscountAmount ?? current.tierDiscountAmount,
            }
            : current);
          setSelectedVoucherId(applied.userVoucherId ?? null);
          toast.success(`Đã tự động áp dụng voucher ${applied.promoCode}, giảm ${applied.discountAmount.toLocaleString('vi-VN')} đ.`);
        }
      } catch (error) {
        toast.error(`Không thể tự động áp dụng voucher: ${getErrorMessage(error)}`);
      }
      try {
        const availableVouchers = await promotionApi.getEligibleForBooking(booking.id);
        setEligibleVouchers(availableVouchers);
        setSelectedVoucherId((current) => current ??
          availableVouchers.find((voucher) => voucher.isApplied)?.userVoucherId ??
          availableVouchers[0]?.userVoucherId ?? null);
      } catch (error) {
        toast.error(`Không thể tải danh sách voucher cho đơn: ${getErrorMessage(error)}`);
      }
      await loadAvailability();
    } catch (error) {
      clearSelection();
      toast.error(getErrorMessage(error));
      await loadAvailability();
    } finally {
      holdingRef.current = false;
      setHolding(false);
    }
  };

  const redeemVoucher = async () => {
    if (!hold || !selectedVoucherId || redeemingVoucher) return;
    setRedeemingVoucher(true);
    try {
      const discount = await promotionApi.redeem({
        userVoucherId: selectedVoucherId,
        bookingId: hold.id,
      });
      setHold((current) => current
        ? { ...current, discountAmount: discount.discountAmount, finalAmount: discount.finalAmount, promoCode: discount.promoCode }
        : current);
      setSelectedVoucherId(discount.userVoucherId ?? selectedVoucherId);
      toast.success(`Đã giảm ${discount.discountAmount.toLocaleString('vi-VN')} đ.`);
      try {
        setEligibleVouchers(await promotionApi.getEligibleForBooking(hold.id));
      } catch (error) {
        toast.error(`Đã áp dụng voucher nhưng không thể tải lại danh sách: ${getErrorMessage(error)}`);
      }
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setRedeemingVoucher(false);
    }
  };

  // Nhập thẳng mã khuyến mãi; server tính lại số tiền (không tin số tiền phía trình duyệt)
  const applyPromoCode = async (event?: FormEvent) => {
    event?.preventDefault();
    if (!hold || applyingCode) return;
    const code = promoCode.trim().toUpperCase();
    if (!code) {
      setPromoError('Vui lòng nhập mã giảm giá.');
      return;
    }
    if (!/^[A-Z0-9_-]{3,30}$/.test(code)) {
      setPromoError('Mã chỉ gồm chữ, số, dấu gạch; dài 3–30 ký tự.');
      return;
    }
    setPromoError(null);
    setApplyingCode(true);
    try {
      const discount = await promotionApi.applyCode({ bookingId: hold.id, promoCode: code });
      setHold((current) => current
        ? { ...current, discountAmount: discount.discountAmount, finalAmount: discount.finalAmount, promoCode: discount.promoCode }
        : current);
      setSelectedVoucherId(discount.userVoucherId ?? null);
      toast.success(`Đã áp dụng mã ${discount.promoCode}.`);
      try {
        setEligibleVouchers(await promotionApi.getEligibleForBooking(hold.id));
      } catch (error) {
        toast.error(`Đã áp dụng mã giảm giá nhưng không thể tải lại danh sách: ${getErrorMessage(error)}`);
      }
    } catch (error) {
      setPromoError(getErrorMessage(error));
    } finally {
      setApplyingCode(false);
    }
  };

  const payWithVnPay = async () => {
    if (!hold || paying || !hold.holdExpiresAt) return;
    setPaying(true);
    try {
      const payment = await bookingApi.createVnPayPayment(hold.id);
      window.location.assign(payment.paymentUrl);
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setPaying(false);
    }
  };

  const cancelHold = async () => {
    if (!hold || cancellingHold) return;
    setCancellingHold(true);
    try {
      await bookingApi.cancel(hold.id, 'Khách hàng hủy giữ chỗ trước khi thanh toán');
      setHold(null);
      toast.success('Đã hủy giữ chỗ.');
      await loadAvailability();
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setCancellingHold(false);
    }
  };

  const expireHold = useCallback(() => {
    setHold(null);
    toast.error('Hết thời gian giữ chỗ. Vui lòng chọn lại khung giờ.');
    void loadAvailability();
  }, [loadAvailability]);

  return (
    <section className="space-y-6 pb-20 lg:pb-0">
      <header className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold sm:text-3xl">Đặt sân trực tuyến</h1>
          <p className="mt-1 text-sm text-gray-500">Mỗi cột ghi rõ giờ bắt đầu và kết thúc, ví dụ 06:00 đến 07:00. Chạm hoặc kéo qua các khung còn trống để chọn liên tiếp.</p>
        </div>
        <Link
          to="/player/my-bookings"
          className="inline-flex min-h-10 shrink-0 items-center justify-center gap-2 rounded-xl bg-red-700 px-4 py-2.5 font-semibold text-white transition hover:bg-red-800 hover:text-white"
        >
          <ReceiptText size={17} aria-hidden="true" />
          Đơn của tôi
        </Link>
      </header>

      <div className="grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_20rem]">
      <div className="min-w-0 space-y-6">
      <form onSubmit={submitFilters} noValidate className="grid gap-4 rounded-2xl border border-gray-100 bg-white p-4 shadow-sm sm:grid-cols-2 lg:grid-cols-4 sm:p-5">
        <label className="space-y-1.5">
          <span className="flex items-center gap-2 text-sm font-medium text-gray-700"><MapPin size={16} /> Cơ sở</span>
          <select value={facilityId} onChange={(event) => { clearSelection(); setFacilityId(Number(event.target.value)); }} disabled={catalogLoading} className="min-h-10 w-full rounded-xl border border-gray-200 bg-white px-3 py-2.5 text-base disabled:bg-gray-50">
            {facilities.map((facility) => (
              <option key={facility.id} value={facility.id}>{facility.name}</option>
            ))}
          </select>
        </label>
        <label className="space-y-1.5">
          <span className="flex items-center gap-2 text-sm font-medium text-gray-700"><Trophy size={16} /> Môn thể thao</span>
          <select value={sportId} onChange={(event) => { clearSelection(); setSportId(Number(event.target.value)); }} disabled={catalogLoading} className="min-h-10 w-full rounded-xl border border-gray-200 bg-white px-3 py-2.5 text-base disabled:bg-gray-50">
            {sports.map((sport) => (
              <option key={sport.id} value={sport.id}>{sport.sportName}</option>
            ))}
          </select>
        </label>
        <label className="space-y-1.5">
          <span className="flex items-center gap-2 text-sm font-medium text-gray-700"><CalendarDays size={16} /> Ngày chơi</span>
          <input type="date" min={today()} required value={playDate} onChange={(event) => { clearSelection(); setPlayDate(event.target.value); }} aria-invalid={dateError ? true : undefined} aria-describedby={dateError ? 'play-date-error' : undefined} className={`min-h-10 w-full rounded-xl border bg-white px-3 py-2.5 text-base ${dateError ? 'border-red-500' : 'border-gray-200'}`} />
          {dateError && <span id="play-date-error" role="alert" className="block text-sm text-red-600">{dateError}</span>}
        </label>
        <button type="submit" disabled={loading || catalogLoading || !facilityId || !sportId || Boolean(dateError)} className="min-h-10 self-end rounded-xl bg-red-700 px-4 py-2.5 font-semibold text-white hover:bg-red-800 disabled:opacity-60">
          {loading ? <LoaderCircle className="mx-auto animate-spin" size={20} /> : 'Xem lịch sân'}
        </button>
      </form>

      <div className="flex flex-wrap gap-x-5 gap-y-2 text-xs text-gray-600">
        {[
          ['bg-green-500', 'Trống'],
          ['bg-green-700', 'Đã chọn'],
          ['bg-yellow-400', 'Đang giữ chỗ'],
          ['bg-red-500', 'Đã đặt'],
          ['bg-purple-500', 'Sự kiện'],
          ['bg-gray-500', 'Bảo trì'],
          ['bg-amber-500', 'Giờ cao điểm'],
        ].map(([color, label]) => (
          <span key={label} className="flex items-center gap-2"><span className={`h-3 w-3 rounded ${color}`} />{label}</span>
        ))}
      </div>
      <p className="text-xs text-muted">
        Trên điện thoại, vuốt ngang bảng để xem thêm khung giờ (cột tên sân luôn hiển thị); chạm từng ô để chọn hoặc bỏ chọn các giờ liền nhau. Trên máy tính có thể kéo chuột qua nhiều ô.
      </p>

      {!catalogLoading && (facilities.length === 0 || sports.length === 0)
        ? <EmptyState icon={MapPin} title="Chưa có cơ sở hoặc môn thể thao" description="Hệ thống chưa mở sân để đặt trực tuyến. Vui lòng quay lại sau." />
        : dateError
        ? null
        : loading || catalogLoading
        ? <div role="status" className="flex items-center justify-center gap-2 py-16 text-sm text-gray-500"><LoaderCircle className="animate-spin text-red-700" aria-hidden="true" /> Đang tải lịch sân...</div>
        : availabilityError
          ? <div role="alert" className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-red-200 bg-red-50 p-6 text-sm text-red-800"><span>{availabilityError}</span><button type="button" onClick={() => void loadAvailability()} className="min-h-10 rounded-xl border border-red-300 bg-white px-4 font-semibold text-red-700 hover:bg-red-50">Thử lại</button></div>
          : <CourtTimeGrid
              courts={courts}
              selectedCourtId={selectedCourtId}
              selectedSlotIds={selectedSlotIds}
              isSlotInPast={isSlotInPast}
              onToggleSlot={toggleSlot}
              onDragSelect={selectDragRange}
            />}
      </div>
      <CourtBookingCart
        courtName={selectedCourt?.courtName ?? null}
        playDate={playDate}
        slots={selectedSlots}
        totalAmount={selectedTotal}
        selectionIsContiguous={selectionIsContiguous}
        allSlotsAvailable={allSlotsAvailable}
        holding={holding}
        onRemove={removeSelectedSlot}
        onHold={() => void holdSelectedSlot()}
      />
      </div>

      {hold && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-3 sm:p-4">
          <section role="dialog" aria-modal="true" aria-labelledby="payment-title" className="dialog-fit w-full max-w-md space-y-5 overflow-y-auto overscroll-contain rounded-2xl bg-white p-4 shadow-xl sm:p-6">
            <div className="flex items-start justify-between gap-3">
              <div className="min-w-0">
                <h2 id="payment-title" className="text-xl font-bold">Thanh toán giữ chỗ</h2>
                <p className="mt-1 break-all text-sm text-gray-500">Mã đơn: {hold.bookingCode}</p>
              </div>
              <span className="shrink-0 rounded-full bg-yellow-100 px-3 py-1 text-xs font-semibold text-yellow-900">Chờ thanh toán</span>
            </div>
            {hold.details.length > 0 && (
              <p className="text-sm text-gray-600">
                {hold.details[0].courtName} · {hold.details[0].facilityName} · {hold.details[0].playDate}
                {' · '}{hold.details[0].startTime.slice(0, 5)}–{hold.details.at(-1)?.endTime.slice(0, 5)}
                {' · '}{hold.details.length} giờ
              </p>
            )}
            <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl bg-yellow-50 p-4 text-yellow-900">
              <span className="text-sm font-medium">Thời gian còn lại</span>
              {hold.holdExpiresAt
                ? <HoldCountdownTimer key={hold.id} expiresAt={hold.holdExpiresAt} onExpire={expireHold} />
                : <span className="font-mono font-bold">Không có thời hạn giữ chỗ</span>}
            </div>
            {eligibleVouchers.length > 0 && (
              <div className="space-y-2 rounded-xl border border-red-100 bg-red-50/50 p-3">
                <label className="block text-sm font-medium text-gray-700" htmlFor="booking-voucher">
                  Voucher phù hợp với đơn
                </label>
                <p className="text-xs text-gray-500">Voucher có mức giảm cao nhất đã được tự động chọn. Bạn có thể đổi sang voucher khác.</p>
                <div className="flex flex-col gap-2 sm:flex-row">
                  <select id="booking-voucher" value={selectedVoucherId ?? ''} onChange={(event) => setSelectedVoucherId(Number(event.target.value) || null)} className="min-h-10 min-w-0 flex-1 rounded-lg border border-gray-200 bg-white px-3 py-2 text-base sm:text-sm">
                    {eligibleVouchers.map((voucher) => (
                      <option key={voucher.userVoucherId} value={voucher.userVoucherId}>
                        {voucher.promoCode} - {voucher.title} (giảm {voucher.discountAmount.toLocaleString('vi-VN')} đ)
                      </option>
                    ))}
                  </select>
                  <button
                    type="button"
                    onClick={() => void redeemVoucher()}
                    disabled={!selectedVoucherId || redeemingVoucher || eligibleVouchers.some((voucher) => voucher.userVoucherId === selectedVoucherId && voucher.isApplied)}
                    className="min-h-10 rounded-lg bg-red-700 px-3 py-2 text-sm font-semibold text-white disabled:opacity-50"
                  >
                    {redeemingVoucher ? 'Đang áp dụng...' : hold.promoCode ? 'Đổi voucher' : 'Áp dụng voucher'}
                  </button>
                </div>
              </div>
            )}
            <form onSubmit={(event) => void applyPromoCode(event)} noValidate className="space-y-2 rounded-xl border border-gray-200 p-3">
                <label className="block text-sm font-medium text-gray-700" htmlFor="booking-promo-code">Mã giảm giá</label>
                <div className="flex flex-col gap-2 sm:flex-row">
                  <input
                    id="booking-promo-code"
                    value={promoCode}
                    maxLength={30}
                    autoComplete="off"
                    onChange={(event) => { setPromoCode(event.target.value); setPromoError(null); }}
                    aria-invalid={promoError ? true : undefined}
                    aria-describedby={promoError ? 'booking-promo-error' : undefined}
                    placeholder="Ví dụ: GIAMGIA10"
                    className={`min-h-10 min-w-0 flex-1 rounded-lg border bg-white px-3 py-2 text-base uppercase sm:text-sm ${promoError ? 'border-red-500' : 'border-gray-200'}`}
                  />
                  <button type="submit" disabled={applyingCode} className="min-h-10 rounded-lg border border-red-200 px-3 py-2 text-sm font-semibold text-red-700 disabled:opacity-50">
                    {applyingCode ? 'Đang kiểm tra...' : 'Áp mã'}
                  </button>
                </div>
                {promoError && <p id="booking-promo-error" role="alert" className="text-sm text-red-600">{promoError}</p>}
            </form>
            {(hold.discountAmount ?? 0) > 0 && (
              <p className="text-right text-sm text-green-700">Đã giảm {(hold.discountAmount ?? 0).toLocaleString('vi-VN')} đ</p>
            )}
            {(hold.tierDiscountAmount ?? 0) > 0 && (hold.tierDiscountPercent ?? 0) > 0 && (
              <p className="text-right text-xs text-gray-500">
                Hạng {formatMemberTier(hold.memberTier)} giảm {hold.tierDiscountPercent}%
              </p>
            )}
            {(hold.originalAmount ?? 0) > (hold.finalAmount ?? hold.totalAmount) && (
              <p className="text-right text-sm text-gray-500">Giá niêm yết: <span className="line-through">{(hold.originalAmount ?? 0).toLocaleString('vi-VN')} đ</span> (đã gồm chiết khấu hạng thành viên)</p>
            )}
            <p className="text-center text-lg font-bold">{(hold.finalAmount ?? hold.totalAmount).toLocaleString('vi-VN')} đ</p>
            <div className="grid grid-cols-1 gap-2 sm:grid-cols-2 sm:gap-3">
              <button type="button" disabled={paying || cancellingHold} onClick={() => void cancelHold()} className="min-h-12 w-full rounded-xl border border-red-200 px-4 py-2 text-red-700 disabled:opacity-60">
                {cancellingHold ? 'Đang hủy...' : 'Hủy giữ chỗ'}
              </button>
              <button type="button" disabled={paying || cancellingHold || redeemingVoucher || applyingCode || !hold.holdExpiresAt} onClick={() => void payWithVnPay()} className="min-h-12 w-full rounded-xl bg-red-700 px-4 py-2 font-semibold text-white disabled:opacity-60">
                {paying ? 'Đang chuyển đến VNPay...' : 'Thanh toán qua VNPay sandbox'}
              </button>
            </div>
          </section>
        </div>
      )}
    </section>
  );
}
