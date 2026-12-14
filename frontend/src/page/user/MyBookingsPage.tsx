import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import toast from 'react-hot-toast';
import { CalendarDays, CreditCard, Eye, Search, SlidersHorizontal, Tag, X } from 'lucide-react';
import { bookingApi } from '../../api/bookingApi';
import type { Booking, BookingDetail, BookingDetailResponse, CancelBookingPreview } from '../../api/bookingApi';
import { getErrorMessage } from '../../api/errors';
import { EmptyState, ErrorState, LoadingState } from '../../components/shared';
import Dialog from '../../components/ui/Dialog';
import { utcMillis } from '../../utils/dateTime';

const statusLabels: Record<string, { label: string; className: string }> = {
  Held: { label: 'Chờ thanh toán', className: 'bg-yellow-100 text-yellow-900' },
  Confirmed: { label: 'Đã thanh toán', className: 'bg-green-100 text-green-900' },
  Cancelled: { label: 'Đã hủy', className: 'bg-gray-100 text-gray-700' },
  Completed: { label: 'Đã hoàn thành', className: 'bg-blue-100 text-blue-900' },
  NoShow: { label: 'Không đến', className: 'bg-red-100 text-red-900' },
};

const formatDate = (date: string) => {
  const [year, month, day] = date.split('-').map(Number);
  return new Intl.DateTimeFormat('vi-VN', { dateStyle: 'long' }).format(new Date(year, month - 1, day));
};

const paymentStatusLabels: Record<string, string> = {
  Pending: 'Đang chờ xử lý',
  Confirmed: 'Đã thanh toán',
  Failed: 'Thất bại',
  Refunded: 'Đã hoàn tiền',
};

function groupBookingDetails(details: BookingDetail[]) {
  const grouped = new Map<string, BookingDetail[]>();

  for (const detail of details) {
    const key = `${detail.courtId}|${detail.facilityName}|${detail.playDate}`;
    grouped.set(key, [...(grouped.get(key) ?? []), detail]);
  }

  return Array.from(grouped, ([key, slots]) => {
    const orderedSlots = [...slots].sort((a, b) => a.startTime.localeCompare(b.startTime));
    const firstSlot = orderedSlots[0];
    const ranges: Array<{ startTime: string; endTime: string; slotCount: number; totalPrice: number }> = [];

    for (const slot of orderedSlots) {
      const currentRange = ranges[ranges.length - 1];
      if (currentRange && currentRange.endTime === slot.startTime) {
        currentRange.endTime = slot.endTime;
        currentRange.slotCount += 1;
        currentRange.totalPrice += slot.slotPrice;
      } else {
        ranges.push({
          startTime: slot.startTime,
          endTime: slot.endTime,
          slotCount: 1,
          totalPrice: slot.slotPrice,
        });
      }
    }

    return {
      key,
      courtName: firstSlot.courtName,
      facilityName: firstSlot.facilityName,
      sportName: firstSlot.sportName,
      playDate: firstSlot.playDate,
      ranges,
    };
  });
}

export default function MyBookingsPage() {
  const [bookings, setBookings] = useState<Booking[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [bookingToCancel, setBookingToCancel] = useState<Booking | null>(null);
  const [cancelReason, setCancelReason] = useState('');
  const [cancelling, setCancelling] = useState(false);
  const [payingBookingId, setPayingBookingId] = useState<number | null>(null);
  const [cancelError, setCancelError] = useState<string | null>(null);
  const [cancelPreview, setCancelPreview] = useState<CancelBookingPreview | null>(null);
  const [cancelPreviewLoading, setCancelPreviewLoading] = useState(false);
  const [cancelPreviewError, setCancelPreviewError] = useState<string | null>(null);
  const [detailDialogOpen, setDetailDialogOpen] = useState(false);
  const [detailBookingId, setDetailBookingId] = useState<number | null>(null);
  const [bookingDetail, setBookingDetail] = useState<BookingDetailResponse | null>(null);
  const [detailLoading, setDetailLoading] = useState(false);
  const [detailError, setDetailError] = useState<string | null>(null);
  const [searchParams, setSearchParams] = useSearchParams();
  const [searchQuery, setSearchQuery] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [playDateFilter, setPlayDateFilter] = useState('');

  const loadBookings = useCallback(async () => {
    setLoading(true);
    setLoadError(null);
    try {
      setBookings(await bookingApi.getMyBookings());
    } catch (error) {
      setLoadError(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, []);

  const openBookingDetail = async (bookingId: number) => {
    setDetailBookingId(bookingId);
    setDetailDialogOpen(true);
    setBookingDetail(null);
    setDetailError(null);
    setDetailLoading(true);
    try {
      setBookingDetail(await bookingApi.getDetail(bookingId));
    } catch (error) {
      setDetailError(getErrorMessage(error));
    } finally {
      setDetailLoading(false);
    }
  };

  const filteredBookings = useMemo(() => {
    const query = searchQuery.trim().toLocaleLowerCase('vi');
    return bookings.filter((booking) => {
      if (statusFilter && booking.status !== statusFilter) return false;
      if (playDateFilter && !booking.details.some((detail) => detail.playDate === playDateFilter)) return false;
      if (!query) return true;

      const searchableText = [
        booking.bookingCode,
        ...booking.details.flatMap((detail) => [
          detail.courtName,
          detail.facilityName,
          detail.sportName,
          detail.playDate,
        ]),
      ].join(' ').toLocaleLowerCase('vi');
      return searchableText.includes(query);
    });
  }, [bookings, playDateFilter, searchQuery, statusFilter]);

  useEffect(() => {
    const timeoutId = window.setTimeout(() => void loadBookings(), 0);
    return () => window.clearTimeout(timeoutId);
  }, [loadBookings]);

  useEffect(() => {
    const paymentResult = searchParams.get('paymentResult');
    if (!paymentResult) return;

    if (paymentResult === 'processing') {
      toast('VNPay đã báo giao dịch thành công. Hệ thống đang chờ xác nhận thanh toán để cập nhật đơn.', { icon: '⏳' });
    } else if (paymentResult === 'failed') {
      toast.error('VNPay không xác nhận giao dịch thành công.');
    } else {
      toast.error('Không thể xác thực kết quả trả về từ VNPay.');
    }

    const nextSearchParams = new URLSearchParams(searchParams);
    nextSearchParams.delete('paymentResult');
    nextSearchParams.delete('bookingId');
    setSearchParams(nextSearchParams, { replace: true });
  }, [searchParams, setSearchParams]);

  const openCancelDialog = (booking: Booking) => {
    setBookingToCancel(booking);
    setCancelReason('');
    setCancelError(null);
    setCancelPreview(null);
    setCancelPreviewError(null);
    setCancelPreviewLoading(true);
    void bookingApi
      .getCancelPreview(booking.id)
      .then((preview) => setCancelPreview(preview))
      .catch((error: unknown) => setCancelPreviewError(getErrorMessage(error)))
      .finally(() => setCancelPreviewLoading(false));
  };

  const cancelBooking = async () => {
    if (!bookingToCancel || cancelling) return;
    if (cancelPreview && !cancelPreview.canCancel) {
      setCancelError(cancelPreview.cannotCancelReason ?? 'Đơn này không thể hủy.');
      return;
    }
    if (!cancelReason.trim()) {
      setCancelError('Vui lòng nhập lý do hủy đơn.');
      return;
    }
    if (cancelReason.trim().length < 3) {
      setCancelError('Lý do hủy cần ít nhất 3 ký tự.');
      return;
    }

    setCancelling(true);
    setCancelError(null);
    try {
      const result = await bookingApi.cancel(bookingToCancel.id, cancelReason.trim());
      setBookingToCancel(null);
      setCancelReason('');
      if (result.refundStatus === 'Failed' || result.refundStatus === 'ManualRequired') {
        toast.error(result.refundNote ?? 'Đơn đã hủy nhưng cần hỗ trợ xử lý khoản hoàn.');
      } else if (result.refundAmount > 0) {
        toast.success(
          `Đã hủy đơn. Số tiền được hoàn: ${result.refundAmount.toLocaleString('vi-VN')} đ. ${result.refundNote ?? ''}`.trim(),
        );
      } else {
        toast.success(result.refundNote ?? 'Đã hủy đơn đặt sân. Không phát sinh khoản hoàn tiền.');
      }
      setCancelPreview(null);
      await loadBookings();
    } catch (error) {
      setCancelError(getErrorMessage(error));
    } finally {
      setCancelling(false);
    }
  };

  const payBooking = async (booking: Booking) => {
    if (payingBookingId !== null) return;
    setPayingBookingId(booking.id);
    try {
      const payment = await bookingApi.createVnPayPayment(booking.id);
      window.location.assign(payment.paymentUrl);
    } catch (error) {
      toast.error(getErrorMessage(error));
      setPayingBookingId(null);
    }
  };

  return (
    <section className="space-y-6">
      <header className="flex flex-wrap items-end justify-between gap-3">
        <h1 className="text-2xl font-bold sm:text-3xl">Đơn đặt sân của tôi</h1>
        <p className="w-full text-sm text-gray-500">Theo dõi lịch chơi, trạng thái thanh toán và yêu cầu hủy đơn.</p>
      </header>
      {loading ? (
        <LoadingState label="Đang tải đơn đặt sân..." />
      ) : loadError ? (
        <ErrorState
          message={loadError}
          action={<button type="button" onClick={() => void loadBookings()} className="min-h-10 rounded-xl border border-red-300 bg-white px-4 text-sm font-semibold text-red-700">Thử lại</button>}
        />
      ) : bookings.length === 0 ? (
        <EmptyState
          icon={CalendarDays}
          title="Bạn chưa có đơn đặt sân nào"
          action={<Link to="/player/booking" className="inline-flex min-h-10 items-center rounded-xl bg-red-700 px-4 text-sm font-semibold text-white hover:bg-red-800 hover:text-white">Đặt sân ngay</Link>}
        />
      ) : (
        <>
          <section aria-label="Tìm kiếm và lọc đơn đặt sân" className="grid gap-3 rounded-2xl border border-gray-100 bg-white p-3 shadow-sm sm:grid-cols-2 sm:p-4 xl:grid-cols-[minmax(16rem,1fr)_13rem_13rem]">
            <label className="relative block">
              <span className="sr-only">Tìm mã đơn, sân hoặc cơ sở</span>
              <Search size={18} aria-hidden="true" className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-gray-400" />
              <input
                type="search"
                value={searchQuery}
                onChange={(event) => setSearchQuery(event.target.value)}
                placeholder="Tìm mã đơn, cơ sở, môn thể thao, sân..."
                className="min-h-11 w-full rounded-xl border border-gray-200 bg-white pl-10 pr-3 text-sm outline-none transition focus:border-red-400 focus:ring-2 focus:ring-red-100"
              />
            </label>
            <label className="relative block">
              <span className="sr-only">Lọc theo trạng thái</span>
              <SlidersHorizontal size={16} aria-hidden="true" className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-gray-400" />
              <select
                value={statusFilter}
                onChange={(event) => setStatusFilter(event.target.value)}
                className="min-h-11 w-full appearance-none rounded-xl border border-gray-200 bg-white pl-9 pr-3 text-sm outline-none focus:border-red-400 focus:ring-2 focus:ring-red-100"
              >
                <option value="">Tất cả trạng thái</option>
                {Object.entries(statusLabels).map(([status, info]) => (
                  <option key={status} value={status}>{info.label}</option>
                ))}
              </select>
            </label>
            <label className="relative block">
              <span className="sr-only">Lọc theo ngày chơi</span>
              <CalendarDays size={16} aria-hidden="true" className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-gray-400" />
              <input
                type="date"
                value={playDateFilter}
                onChange={(event) => setPlayDateFilter(event.target.value)}
                className="min-h-11 w-full rounded-xl border border-gray-200 bg-white pl-9 pr-3 text-sm outline-none focus:border-red-400 focus:ring-2 focus:ring-red-100"
              />
            </label>
          </section>

          <div className="text-sm text-gray-500">
            <p>
              Hiển thị <strong className="text-gray-900">{filteredBookings.length}</strong> / {bookings.length} đơn
            </p>
          </div>

          {filteredBookings.length === 0 ? (
            <div className="rounded-2xl border border-dashed border-gray-200 bg-white px-5 py-12 text-center">
              <Search size={30} aria-hidden="true" className="mx-auto text-gray-400" />
              <h2 className="mt-3 font-semibold">Không tìm thấy đơn phù hợp</h2>
              <p className="mt-1 text-sm text-gray-500">Thử đổi từ khóa hoặc bộ lọc.</p>
            </div>
          ) : (
            <div className="space-y-3">
              {filteredBookings.map((booking) => {
                const detailGroups = groupBookingDetails(booking.details);
                const holdExpiresAt = booking.holdExpiresAt ? utcMillis(booking.holdExpiresAt) : Number.NaN;
                const canResumePayment =
                  booking.status === 'Held' &&
                  booking.paymentStatus !== 'Confirmed' &&
                  holdExpiresAt > Date.now();
                const firstSlot = booking.details
                  .map((detail) => ({ playDate: detail.playDate, startTime: detail.startTime }))
                  .sort((a, b) => `${a.playDate} ${a.startTime}`.localeCompare(`${b.playDate} ${b.startTime}`))[0];
                const firstPlayAt = firstSlot
                  ? (() => {
                      const [year, month, day] = firstSlot.playDate.split('-').map(Number);
                      const [hour, minute] = firstSlot.startTime.slice(0, 5).split(':').map(Number);
                      return new Date(year, month - 1, day, hour, minute).getTime();
                    })()
                  : Number.NaN;
                const canCancelBooking =
                  (booking.status === 'Held' || booking.status === 'Confirmed') &&
                  (!Number.isFinite(firstPlayAt) || firstPlayAt > Date.now());
                const bookingLocations = Array.from(new Set(detailGroups.map(
                  (group) => `${group.facilityName} - ${group.sportName} - Sân ${group.courtName}`,
                )));
                return (
                  <article key={booking.id} className="rounded-xl border border-gray-200 bg-white p-3 shadow-sm transition hover:shadow-md sm:p-4">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div className="min-w-0">
                        <h2 className="break-words text-lg font-bold text-gray-900">{bookingLocations.join(' / ') || 'Đơn đặt sân'}</h2>
                        <p className="mt-0.5 break-all font-mono text-xs text-gray-500">Mã đơn: {booking.bookingCode}</p>
                      </div>
                      <span className={`shrink-0 rounded-full px-3 py-1 text-xs font-semibold ${statusLabels[booking.status]?.className ?? 'bg-gray-100 text-gray-700'}`}>
                        {statusLabels[booking.status]?.label ?? booking.status}
                      </span>
                    </div>

                    <div className="mt-2 space-y-1.5">
                      {detailGroups.map((group) => (
                        <div key={group.key} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1 rounded-lg bg-gray-50 px-3 py-2">
                          <div className="min-w-0 text-sm text-gray-600">
                            <p className="flex flex-wrap items-center gap-x-1.5">
                              <CalendarDays size={14} aria-hidden="true" />
                              {formatDate(group.playDate)}
                            </p>
                          </div>
                          <p className="text-sm text-gray-700">
                            {group.ranges.map((range) => (
                              <span key={`${range.startTime}-${range.endTime}`} className="block text-right">
                                {range.startTime.slice(0, 5)}–{range.endTime.slice(0, 5)}
                                {range.slotCount > 1 && <span className="ml-1 text-xs text-gray-500">· {range.slotCount} khung</span>}
                              </span>
                            ))}
                          </p>
                        </div>
                      ))}
                    </div>

                    <div className="mt-2.5 flex flex-wrap items-center justify-between gap-2 border-t border-gray-100 pt-2.5">
                      <div>
                        <p className="text-xs text-gray-500">Tổng thanh toán</p>
                        <p className="text-lg font-bold text-gray-900">{booking.totalAmount.toLocaleString('vi-VN')} đ</p>
                        {(booking.discountAmount ?? 0) > 0 && (
                          <p className="text-xs text-green-700">
                            Giảm {booking.discountAmount?.toLocaleString('vi-VN')} đ
                            {booking.promoCode && ` · ${booking.promoCode}`}
                          </p>
                        )}
                      </div>
                      <div className="flex flex-wrap gap-2">
                        {canResumePayment && (
                            <button
                              type="button"
                              disabled={payingBookingId !== null}
                              onClick={() => void payBooking(booking)}
                              className="inline-flex min-h-10 items-center gap-2 rounded-xl bg-red-700 px-3 py-2 text-sm font-semibold text-white hover:bg-red-800 disabled:opacity-60"
                            >
                              <CreditCard size={16} aria-hidden="true" />
                              {payingBookingId === booking.id
                                ? 'Đang chuyển đến VNPay...'
                                : booking.paymentStatus === 'Pending'
                                  ? 'Tiếp tục thanh toán'
                                  : 'Thanh toán qua VNPay'}
                            </button>
                          )}
                        <button
                          type="button"
                          onClick={() => void openBookingDetail(booking.id)}
                          className="inline-flex min-h-10 items-center gap-2 rounded-xl border border-gray-200 px-3 py-2 text-sm font-semibold text-gray-700 hover:bg-gray-50"
                        >
                          <Eye size={16} aria-hidden="true" />
                          Xem chi tiết
                        </button>
                        {canCancelBooking && (
                          <button
                            type="button"
                            onClick={() => openCancelDialog(booking)}
                            className="min-h-10 rounded-xl border border-red-200 px-4 py-2 text-sm font-semibold text-red-700 hover:bg-red-50"
                          >
                            Hủy đơn
                          </button>
                        )}
                      </div>
                    </div>

                    {booking.paymentStatus === 'Pending' && booking.status === 'Held' && (
                      <p className="mt-3 rounded-xl bg-yellow-50 px-3 py-2 text-sm text-yellow-900">
                        Đang chờ VNPay xác nhận. Nếu giao dịch thành công mà trạng thái chưa đổi, hãy tải lại sau ít phút.
                      </p>
                    )}
                    {booking.refundStatus && booking.refundStatus !== 'NotRequired' && (
                      <p className={`mt-3 rounded-xl px-3 py-2 text-sm ${
                        booking.refundStatus === 'Completed'
                          ? 'bg-green-50 text-green-800'
                          : booking.refundStatus === 'Processing'
                            ? 'bg-blue-50 text-blue-900'
                            : booking.refundStatus === 'Failed' || booking.refundStatus === 'ManualRequired'
                              ? 'bg-red-50 text-red-800'
                              : 'bg-yellow-50 text-yellow-900'
                      }`}>
                        {booking.refundStatus === 'Completed'
                          ? `Đã hoàn ${booking.refundAmount?.toLocaleString('vi-VN') ?? '0'} đ về phương thức thanh toán của bạn.`
                          : booking.refundStatus === 'Processing'
                            ? `Yêu cầu hoàn ${booking.refundAmount?.toLocaleString('vi-VN') ?? '0'} đ đang xử lý. Dự kiến nhận tiền sau 1–3 ngày làm việc.`
                            : booking.refundStatus === 'Pending'
                              ? 'Yêu cầu hoàn tiền đang chờ xử lý.'
                              : booking.refundStatus === 'Failed'
                                ? 'Yêu cầu hoàn tiền chưa thành công. Vui lòng liên hệ bộ phận hỗ trợ.'
                                : booking.refundStatus === 'ManualRequired'
                                  ? 'Khoản hoàn cần nhân viên xác nhận và xử lý thủ công.'
                                  : 'Khoản tiền đã được hoàn.'}
                      </p>
                    )}
                  </article>
                );
              })}
            </div>
          )}
        </>
      )}
      <Dialog
        open={detailDialogOpen}
        onOpenChange={setDetailDialogOpen}
        title={bookingDetail ? `Chi tiết đơn ${bookingDetail.bookingCode}` : 'Chi tiết đơn đặt sân'}
        description={bookingDetail ? statusLabels[bookingDetail.status]?.label ?? bookingDetail.status : undefined}
        size="lg"
      >
        {detailLoading ? (
          <LoadingState label="Đang tải chi tiết đơn..." />
        ) : detailError ? (
          <ErrorState
            message={detailError}
            action={
              <button
                type="button"
                disabled={detailBookingId === null}
                onClick={() => {
                  if (detailBookingId !== null) void openBookingDetail(detailBookingId);
                }}
                className="min-h-10 rounded-xl border border-red-300 bg-white px-4 text-sm font-semibold text-red-700"
              >
                Thử lại
              </button>
            }
          />
        ) : bookingDetail ? (
          <div className="space-y-5">
            <section aria-label="Các khung giờ đã đặt" className="space-y-3">
              <h3 className="font-semibold">Thông tin sân và lịch chơi</h3>
              {groupBookingDetails(bookingDetail.details).map((group) => (
                <article key={group.key} className="rounded-xl border border-gray-100 bg-gray-50 p-3 sm:p-4">
                  <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
                    <h4 className="font-semibold">{group.facilityName} - {group.sportName} - Sân {group.courtName}</h4>
                    <p className="text-sm text-gray-600">
                      {formatDate(group.playDate)}
                    </p>
                  </div>
                  <div className="mt-2 divide-y divide-gray-200">
                    {group.ranges.map((range) => (
                      <div key={`${range.startTime}-${range.endTime}`} className="flex flex-wrap justify-between gap-x-4 py-2 text-sm">
                        <span className="text-gray-700">
                          {range.startTime.slice(0, 5)}–{range.endTime.slice(0, 5)}
                          <span className="ml-1 text-gray-500">({range.slotCount} khung giờ)</span>
                        </span>
                        <span className="font-medium">{range.totalPrice.toLocaleString('vi-VN')} đ</span>
                      </div>
                    ))}
                  </div>
                </article>
              ))}
            </section>

            <section aria-label="Chi phí đơn đặt sân" className="space-y-2 border-t border-gray-100 pt-4">
              <h3 className="mb-3 font-semibold">Thanh toán</h3>
              {bookingDetail.originalAmount > bookingDetail.totalAmount && (
                <div className="flex justify-between gap-4 text-sm text-gray-600">
                  <span>Tạm tính</span>
                  <span>{bookingDetail.originalAmount.toLocaleString('vi-VN')} đ</span>
                </div>
              )}
              {bookingDetail.discountAmount > 0 && (
                <div className="flex flex-wrap items-center justify-between gap-2 text-sm text-green-700">
                  <span className="flex items-center gap-1.5">
                    <Tag size={14} aria-hidden="true" />
                    Giảm giá{bookingDetail.promoCode ? ` · ${bookingDetail.promoCode}` : ''}
                  </span>
                  <span>−{bookingDetail.discountAmount.toLocaleString('vi-VN')} đ</span>
                </div>
              )}
              <div className="flex justify-between gap-4 border-t border-gray-100 pt-2 font-bold">
                <span>Tổng cộng</span>
                <span>{bookingDetail.totalAmount.toLocaleString('vi-VN')} đ</span>
              </div>
              {bookingDetail.holdExpiresAt && bookingDetail.status === 'Held' && (
                <p className="text-sm text-yellow-800">
                  Hạn thanh toán: {new Date(utcMillis(bookingDetail.holdExpiresAt)).toLocaleString('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh' })}
                </p>
              )}
              <div className="space-y-2 pt-2">
                <h4 className="flex items-center gap-2 text-sm font-semibold">
                  <CreditCard size={16} aria-hidden="true" />
                  Lịch sử giao dịch
                </h4>
                {bookingDetail.payments.length === 0 ? (
                  <p className="text-sm text-gray-500">Chưa có giao dịch thanh toán.</p>
                ) : (
                  bookingDetail.payments.map((payment) => (
                    <div key={payment.id} className="flex flex-wrap justify-between gap-2 text-sm">
                      <span className="text-gray-600">
                        {payment.paymentMethod} · {paymentStatusLabels[payment.status] ?? payment.status}
                        {payment.processedAt && (
                          <span className="block text-xs text-gray-500">
                            {new Date(payment.processedAt).toLocaleString('vi-VN')}
                          </span>
                        )}
                      </span>
                      <span className="font-medium">{payment.amount.toLocaleString('vi-VN')} đ</span>
                    </div>
                  ))
                )}
              </div>
            </section>
          </div>
        ) : null}
      </Dialog>
      {bookingToCancel && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-3 sm:p-4">
          <section role="dialog" aria-modal="true" aria-labelledby="cancel-booking-title" className="dialog-fit w-full max-w-md space-y-4 overflow-y-auto overscroll-contain rounded-2xl bg-white p-4 shadow-xl sm:p-6">
            <div className="flex items-start justify-between gap-4">
              <div className="min-w-0">
                <h2 id="cancel-booking-title" className="text-xl font-bold">Hủy đơn đặt sân</h2>
                <p className="mt-1 break-all text-sm text-gray-500">{bookingToCancel.bookingCode}</p>
              </div>
              <button type="button" aria-label="Đóng" disabled={cancelling} onClick={() => setBookingToCancel(null)} className="-m-2 flex h-10 w-10 shrink-0 items-center justify-center rounded-xl text-gray-500 hover:bg-gray-100">
                <X size={20} />
              </button>
            </div>
            {cancelPreviewLoading && (
              <p className="rounded-xl bg-gray-50 px-3 py-2 text-sm text-gray-600">Đang tính mức hoàn tiền theo thời điểm hiện tại…</p>
            )}
            {cancelPreviewError && (
              <p role="alert" className="rounded-xl bg-red-50 px-3 py-2 text-sm text-red-700">
                Không xem trước được mức hoàn tiền: {cancelPreviewError}
              </p>
            )}
            {cancelPreview && !cancelPreview.canCancel && (
              <p role="alert" className="rounded-xl bg-red-50 px-3 py-2 text-sm text-red-700">
                {cancelPreview.cannotCancelReason ?? 'Đơn đặt sân này không thể hủy.'}
              </p>
            )}
            {cancelPreview && cancelPreview.canCancel && (() => {
              const hours = Math.floor(cancelPreview.hoursUntilPlay);
              const minutes = Math.round((cancelPreview.hoursUntilPlay - hours) * 60);
              const tiers = [
                {
                  label: `Hủy trước ≥ ${cancelPreview.fullRefundHours} giờ`,
                  percent: 100,
                },
                {
                  label: `Hủy trước ${cancelPreview.halfRefundHours}–${cancelPreview.fullRefundHours} giờ`,
                  percent: 50,
                },
                {
                  label: `Hủy sát giờ (< ${cancelPreview.halfRefundHours} giờ)`,
                  percent: 0,
                },
              ];
              return (
                <div className="space-y-3 rounded-xl border border-gray-200 bg-gray-50 p-3 text-sm">
                  <div>
                    <p className="font-semibold text-gray-900">Chính sách hoàn tiền khi hủy</p>
                    <p className="mt-1 text-xs text-gray-500">
                      Còn khoảng <strong className="text-gray-800">{hours} giờ {minutes} phút</strong> trước giờ chơi đầu tiên ({cancelPreview.fullRefundHours} giờ trước: hoàn 100%; {cancelPreview.halfRefundHours}–{cancelPreview.fullRefundHours} giờ: hoàn 50%; dưới {cancelPreview.halfRefundHours} giờ: không hoàn).
                    </p>
                  </div>
                  <ul className="space-y-1">
                    {tiers.map((tier) => {
                      const active = cancelPreview.isPaid && cancelPreview.refundPercent === tier.percent;
                      return (
                        <li
                          key={tier.percent}
                          className={`flex items-center justify-between gap-2 rounded-lg px-2.5 py-1.5 ${
                            active ? 'bg-red-50 font-semibold text-red-800 ring-1 ring-red-200' : 'text-gray-600'
                          }`}
                        >
                          <span>{tier.label}</span>
                          <span>
                            {cancelPreview.isPaid && cancelPreview.refundPercent === tier.percent ? '→ ' : ''}
                            hoàn {tier.percent}%
                          </span>
                        </li>
                      );
                    })}
                  </ul>
                  <div className="space-y-1 border-t border-gray-200 pt-2">
                    <div className="flex justify-between gap-2 text-gray-600">
                      <span>Tiền đơn sau giảm giá</span>
                      <span>{cancelPreview.finalAmount.toLocaleString('vi-VN')} đ</span>
                    </div>
                    {cancelPreview.discountAmount > 0 && (
                      <div className="flex justify-between gap-2 text-gray-500">
                        <span>Đã được giảm giá{cancelPreview.promoCode ? ` (${cancelPreview.promoCode})` : ''}</span>
                        <span>−{cancelPreview.discountAmount.toLocaleString('vi-VN')} đ</span>
                      </div>
                    )}
                    {cancelPreview.isPaid ? (
                      <>
                        <div className="flex justify-between gap-2 text-gray-600">
                          <span>Mức hoàn áp dụng</span>
                          <span>{cancelPreview.refundPercent}%</span>
                        </div>
                        <div className="flex justify-between gap-2 font-semibold text-green-700">
                          <span>Số tiền được hoàn</span>
                          <span>{cancelPreview.refundAmount.toLocaleString('vi-VN')} đ</span>
                        </div>
                        <div className="flex justify-between gap-2 text-gray-600">
                          <span>Không được hoàn (phạt)</span>
                          <span>{cancelPreview.penaltyAmount.toLocaleString('vi-VN')} đ</span>
                        </div>
                      </>
                    ) : (
                      <p className="pt-1 text-xs text-gray-600">
                        Đơn chưa thanh toán nên không phát sinh khoản hoàn tiền.
                      </p>
                    )}
                  </div>
                  {cancelPreview.voucherWillBeReleased && (
                    <p className="rounded-lg bg-green-50 px-2.5 py-1.5 text-xs text-green-800">
                      Voucher {cancelPreview.promoCode ? <strong>{cancelPreview.promoCode}</strong> : ''} sẽ được trả lại vào ví của bạn.
                    </p>
                  )}
                  {cancelPreview.isPaid && cancelPreview.promoCode && !cancelPreview.voucherWillBeReleased && (
                    <p className="rounded-lg bg-amber-50 px-2.5 py-1.5 text-xs text-amber-800">
                      Voucher <strong>{cancelPreview.promoCode}</strong> đã sử dụng sẽ không được hoàn lại; số tiền hoàn được tính trên số tiền thực trả sau giảm giá.
                    </p>
                  )}
                  {cancelPreview.isPaid && cancelPreview.refundAmount > 0 && (
                    <p className="text-xs text-gray-500">
                      Khoản hoàn sẽ được xử lý về phương thức thanh toán của bạn và có thông báo khi hoàn tất.
                    </p>
                  )}
                </div>
              );
            })()}
            <label className="block space-y-1.5">
              <span className="text-sm font-medium text-gray-700">Lý do hủy</span>
              <textarea
                autoFocus
                rows={3}
                maxLength={500}
                value={cancelReason}
                onChange={(event) => {
                  setCancelReason(event.target.value);
                  setCancelError(null);
                }}
                aria-invalid={cancelError ? true : undefined}
                className={`w-full resize-none rounded-xl border px-3 py-2.5 text-base ${cancelError ? 'border-red-500' : 'border-gray-200'}`}
                placeholder="Cho chúng tôi biết lý do bạn muốn hủy..."
              />
            </label>
            {cancelError && <p role="alert" className="text-sm text-red-700">{cancelError}</p>}
            <p className="text-xs text-gray-500">
              Mức hoàn tiền (nếu có) được tính theo thời điểm hủy. Với giao dịch VNPay, thời gian nhận tiền dự kiến là 1–3 ngày làm việc sau khi yêu cầu hoàn được chấp nhận.
            </p>
            <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end sm:gap-3">
              <button type="button" disabled={cancelling} onClick={() => setBookingToCancel(null)} className="min-h-10 rounded-xl border px-4 py-2 disabled:opacity-60">Quay lại</button>
              <button
                type="button"
                disabled={cancelling || cancelPreviewLoading || (cancelPreview !== null && !cancelPreview.canCancel)}
                onClick={() => void cancelBooking()}
                className="min-h-10 rounded-xl bg-red-700 px-4 py-2 font-semibold text-white disabled:cursor-not-allowed disabled:opacity-60"
              >
                {cancelling ? 'Đang hủy...' : 'Xác nhận hủy'}
              </button>
            </div>
          </section>
        </div>
      )}
    </section>
  );
}
