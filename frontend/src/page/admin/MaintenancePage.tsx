import { useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import toast from 'react-hot-toast';
import { CalendarClock, LoaderCircle, LockOpen, ShieldAlert, Wrench } from 'lucide-react';
import { getErrorMessage, getErrorStatus } from '../../api/errors';
import { facilityApi } from '../../api/facilityApi';
import type { CourtMaintenance, Facility, FacilityDetail, LockCourtRequest } from '../../api/facilityModels';
import { Badge, Button, Dialog } from '../../components/ui';
import { ConfirmDialog, EmptyState, ErrorState, LoadingState } from '../../components/shared';
import { useAuthStore } from '../../store/authStore';
import { firstError, hasErrors, maxLength, minLength, required, validateNotPast, validateRange } from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';

const inputClass = 'w-full rounded-xl border border-gray-200 bg-white px-3 py-2.5 focus:border-red-600 focus:outline-none focus:ring-4 focus:ring-red-600/10';
const today = () => new Date().toLocaleDateString('sv-SE');
const hhmm = (value: string) => value.slice(0, 5);
const money = (value: number) => `${value.toLocaleString('vi-VN')} đ`;
const formatDate = (value: string) => {
  const [y, m, d] = value.split('-');
  return y && m && d ? `${d}/${m}/${y}` : value;
};
const bookingStatusLabels: Record<string, string> = {
  Held: 'Đang giữ chỗ',
  Confirmed: 'Đã thanh toán',
  CheckedIn: 'Đã check-in',
  Completed: 'Hoàn thành',
};

export default function MaintenancePage() {
  const assignedFacilityId = useAuthStore((state) => state.user?.facilityId ?? null);
  const [facilities, setFacilities] = useState<Facility[]>([]);
  const [facilityId, setFacilityId] = useState<number | null>(assignedFacilityId);
  const [facility, setFacility] = useState<FacilityDetail | null>(null);
  const [courtId, setCourtId] = useState('');
  const [maintenanceDate, setMaintenanceDate] = useState(today);
  const [startTime, setStartTime] = useState('10:00');
  const [endTime, setEndTime] = useState('12:00');
  const [reason, setReason] = useState('');
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [errors, setErrors] = useState<FieldErrors<'courtId' | 'maintenanceDate' | 'startTime' | 'endTime' | 'reason'>>({});
  const [loadError, setLoadError] = useState('');
  const [preview, setPreview] = useState<{ request: LockCourtRequest; result: CourtMaintenance } | null>(null);
  const [confirming, setConfirming] = useState(false);
  const [schedule, setSchedule] = useState<CourtMaintenance[]>([]);
  const [reloadTick, setReloadTick] = useState(0);
  const [loadedKey, setLoadedKey] = useState('');
  const [scheduleError, setScheduleError] = useState('');
  const [unlockTarget, setUnlockTarget] = useState<CourtMaintenance | null>(null);
  const [unlocking, setUnlocking] = useState(false);
  const activeFacilityId = facilities.some((item) => item.id === facilityId)
    ? facilityId : facilities[0]?.id ?? null;

  useEffect(() => {
    let active = true;
    void facilityApi.getFacilities().then((rows) => {
      if (!active) return;
      setFacilities(rows);
    }).catch((error: unknown) => { if (active) setLoadError(getErrorMessage(error)); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);

  useEffect(() => {
    if (activeFacilityId === null) return;
    let active = true;
    void facilityApi.getFacility(activeFacilityId).then((value) => {
      if (!active) return;
      setFacility(value);
      setCourtId((current) => value.courts.some((court) => String(court.id) === current)
        ? current : String(value.courts.find((court) => court.isActive)?.id ?? ''));
    }).catch((error: unknown) => toast.error(getErrorMessage(error)));
    return () => { active = false; };
  }, [activeFacilityId]);

  const activeCourts = useMemo(() => facility?.courts.filter((court) => court.isActive) ?? [], [facility]);

  const scheduleKey = `${courtId}:${reloadTick}`;
  const scheduleLoading = courtId !== '' && loadedKey !== scheduleKey;
  const reloadSchedule = () => setReloadTick((tick) => tick + 1);

  useEffect(() => {
    // Không có sân thì phần lịch hiện trạng thái "Chưa chọn sân".
    if (!courtId) return;
    let active = true;
    facilityApi.getMaintenances(Number(courtId), today())
      .then((rows) => {
        if (!active) return;
        setSchedule([...rows].sort((a, b) =>
          `${a.maintenanceDate}${a.startTime}`.localeCompare(`${b.maintenanceDate}${b.startTime}`)));
        setScheduleError('');
      })
      .catch((error: unknown) => {
        if (!active) return;
        setSchedule([]);
        setScheduleError(getErrorMessage(error));
      })
      .finally(() => { if (active) setLoadedKey(`${courtId}:${reloadTick}`); });
    return () => { active = false; };
  }, [courtId, reloadTick]);

  const lock = async (request: LockCourtRequest) => {
    setConfirming(true);
    try {
      const result = await facilityApi.lockCourt(request);
      const affected = result.affectedBookings?.length ?? 0;
      toast.success(affected > 0
        ? `Đã khóa sân. ${affected} đơn bị ảnh hưởng đã được tự động hủy, hoàn 100% tiền và gửi thông báo cho khách.`
        : 'Đã tạo lịch khóa sân bảo trì.');
      setPreview(null);
      setReason('');
      reloadSchedule();
    } catch (error) {
      if (getErrorStatus(error) === 409) {
        // Có đơn mới phát sinh sau khi xem trước: tải lại danh sách để người dùng xác nhận lại.
        try {
          const result = await facilityApi.previewMaintenance(request);
          setPreview({ request: { ...request, confirmAffectedBookings: false }, result });
          toast.error('Danh sách khách bị ảnh hưởng vừa thay đổi. Vui lòng xem lại và xác nhận.');
        } catch (previewError) {
          toast.error(getErrorMessage(previewError));
        }
      } else {
        toast.error(getErrorMessage(error));
      }
    } finally {
      setConfirming(false);
    }
  };

  const confirmLock = () => {
    if (!preview || confirming) return;
    void lock({ ...preview.request, confirmAffectedBookings: preview.result.affectedBookings.length > 0 });
  };

  const unlock = async () => {
    if (!unlockTarget || unlocking) return;
    setUnlocking(true);
    try {
      await facilityApi.unlockMaintenance(unlockTarget.id);
      toast.success('Đã mở khóa khung giờ bảo trì.');
      setUnlockTarget(null);
      reloadSchedule();
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setUnlocking(false);
    }
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (submitting) return;
    const isToday = maintenanceDate === today();
    const nextErrors = {
      courtId: courtId ? undefined : 'Vui lòng chọn sân cần bảo trì.',
      maintenanceDate: firstError(
        required(maintenanceDate, 'ngày bảo trì'),
        validateNotPast(maintenanceDate, 'Ngày bảo trì không được ở quá khứ.'),
      ),
      startTime: firstError(
        required(startTime, 'giờ bắt đầu'),
        isToday && startTime ? validateNotPast(`${maintenanceDate}T${startTime}`, 'Giờ bắt đầu đã qua.') : undefined,
      ),
      endTime: firstError(required(endTime, 'giờ kết thúc'), validateRange(startTime, endTime, 'Giờ kết thúc phải sau giờ bắt đầu.')),
      reason: firstError(required(reason, 'lý do bảo trì'), minLength(reason, 3, 'Lý do'), maxLength(reason, 500, 'Lý do')),
    };
    setErrors(nextErrors);
    if (hasErrors(nextErrors)) return;
    setSubmitting(true);
    const request: LockCourtRequest = {
      courtId: Number(courtId),
      maintenanceDate,
      startTime: `${startTime}:00`,
      endTime: `${endTime}:00`,
      reason: reason.trim(),
    };
    try {
      const result = await facilityApi.previewMaintenance(request);
      setPreview({ request, result });
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="max-w-4xl space-y-6 animate-fade-in">
      <header>
        <h2 className="text-xl font-bold sm:text-2xl">Khóa sân bảo trì</h2>
        <p className="mt-1 text-sm text-gray-500">Chỉ các khung giờ giao với khoảng bảo trì mới bị khóa, không cho đặt.</p>
      </header>

      {loadError && <p role="alert" className="rounded-xl border border-red-200 bg-red-50 p-3 text-sm text-red-700">Không tải được danh sách cơ sở: {loadError}</p>}

      <form onSubmit={submit} noValidate className="space-y-5 rounded-2xl border border-gray-100 bg-white p-4 shadow-sm sm:p-5 md:p-6">
        <div className="grid gap-4 sm:grid-cols-2">
          <label className="block min-w-0 space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Cơ sở</span>
            <select required disabled={loading || facilities.length === 0} value={activeFacilityId ?? ''} onChange={(e) => setFacilityId(Number(e.target.value) || null)} className={inputClass}>
              {facilities.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
            </select>
          </label>
          <label className="block min-w-0 space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Sân</span>
            <select required disabled={!activeCourts.length} value={courtId} onChange={(e) => setCourtId(e.target.value)} className={inputClass}>
              <option value="">Chọn sân</option>
              {activeCourts.map((court) => <option key={court.id} value={court.id}>{court.courtName} · {court.sportName}</option>)}
            </select>
            <FieldError message={errors.courtId} />
          </label>
        </div>

        <div className="grid gap-4 sm:grid-cols-3">
          <label className="block min-w-0 space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Ngày bảo trì</span>
            <span className="relative block"><CalendarClock size={17} className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-gray-400" />
              <input required type="date" min={today()} value={maintenanceDate} onChange={(e) => setMaintenanceDate(e.target.value)} className={`${inputClass} pl-10`} />
            </span>
            <FieldError message={errors.maintenanceDate} />
          </label>
          <label className="block min-w-0 space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Bắt đầu</span>
            <input required type="time" value={startTime} onChange={(e) => setStartTime(e.target.value)} className={inputClass} />
            <FieldError message={errors.startTime} />
          </label>
          <label className="block min-w-0 space-y-1.5">
            <span className="text-sm font-medium text-gray-700">Kết thúc</span>
            <input required type="time" min={startTime} value={endTime} onChange={(e) => setEndTime(e.target.value)} className={inputClass} />
            <FieldError message={errors.endTime} />
          </label>
        </div>

        <label className="block space-y-1.5">
          <span className="text-sm font-medium text-gray-700">Lý do bảo trì</span>
          <textarea required maxLength={500} rows={3} value={reason} onChange={(e) => setReason(e.target.value)} placeholder="Ví dụ: thay lưới, kiểm tra mặt sân..." className={`${inputClass} resize-y`} />
          <FieldError message={errors.reason} />
        </label>

        {!loading && facilities.length === 0 && <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-800">Chưa có cơ sở đang hoạt động. Hãy tạo cơ sở và sân trước.</p>}
        {facility && activeCourts.length === 0 && <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-800">Cơ sở này chưa có sân đang hoạt động.</p>}

        <div className="flex flex-wrap items-center justify-between gap-3 border-t border-gray-100 pt-4">
          <p className="text-xs text-gray-500">Bước tiếp theo sẽ hiện danh sách khách bị ảnh hưởng để bạn xác nhận. Lịch trùng giờ sẽ bị từ chối.</p>
          <button type="submit" disabled={submitting || loading || activeCourts.length === 0} className="flex min-h-10 w-full items-center justify-center gap-2 rounded-xl bg-red-700 px-5 py-2.5 font-semibold text-white hover:bg-red-800 disabled:opacity-60 sm:w-auto">
            {submitting ? <LoaderCircle size={17} className="animate-spin" /> : <Wrench size={17} />}Kiểm tra và khóa sân
          </button>
        </div>
      </form>

      <section aria-labelledby="maintenance-schedule-title" className="space-y-3 rounded-2xl border border-gray-100 bg-white p-4 shadow-sm sm:p-5 md:p-6">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="min-w-0">
            <h3 id="maintenance-schedule-title" className="text-lg font-semibold">Lịch bảo trì sắp tới</h3>
            <p className="text-sm text-gray-500">
              {activeCourts.find((court) => String(court.id) === courtId)?.courtName ?? 'Chọn sân'} · từ hôm nay trở đi
            </p>
          </div>
          {courtId && (
            <Button type="button" variant="outline" size="sm" disabled={scheduleLoading} onClick={reloadSchedule}>
              Tải lại
            </Button>
          )}
        </div>
        {!courtId ? (
          <EmptyState title="Chưa chọn sân" description="Chọn một sân ở phía trên để xem lịch bảo trì." />
        ) : scheduleLoading ? (
          <LoadingState label="Đang tải lịch bảo trì..." />
        ) : scheduleError ? (
          <ErrorState
            message={scheduleError}
            action={<Button type="button" variant="outline" onClick={reloadSchedule}>Thử lại</Button>}
          />
        ) : schedule.length === 0 ? (
          <EmptyState icon={Wrench} title="Không có lịch bảo trì" description="Sân này chưa có khung giờ bảo trì nào sắp tới." />
        ) : (
          <ul className="divide-y divide-gray-100">
            {schedule.map((item) => (
              <li key={item.id} className="flex flex-col gap-2 py-3 sm:flex-row sm:items-center sm:justify-between">
                <div className="min-w-0">
                  <p className="font-medium">
                    {formatDate(item.maintenanceDate)} · {hhmm(item.startTime)}–{hhmm(item.endTime)}
                  </p>
                  <p className="break-words text-sm text-gray-500">{item.reason}</p>
                </div>
                <Button type="button" variant="outline" size="sm" className="w-full sm:w-auto" onClick={() => setUnlockTarget(item)}>
                  <LockOpen size={16} aria-hidden="true" />Mở khóa
                </Button>
              </li>
            ))}
          </ul>
        )}
      </section>

      <Dialog
        open={preview !== null}
        size="lg"
        title="Xác nhận khóa sân bảo trì"
        description={preview
          ? `${preview.result.courtName} · ${formatDate(preview.result.maintenanceDate)} · ${hhmm(preview.result.startTime)}–${hhmm(preview.result.endTime)}`
          : undefined}
        onOpenChange={(open) => { if (!open && !confirming) setPreview(null); }}
      >
        {preview && (
          <div className="space-y-4">
            {preview.result.affectedBookings.length === 0 ? (
              <p className="rounded-xl bg-green-50 p-3 text-sm text-green-800">Không có đơn đặt sân nào trong khoảng thời gian này.</p>
            ) : (
              <>
                <p role="alert" className="flex gap-2 rounded-xl border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900">
                  <ShieldAlert size={18} className="mt-0.5 shrink-0" aria-hidden="true" />
                  <span>
                    Có <strong>{preview.result.affectedBookings.length}</strong> đơn bị ảnh hưởng. Khi xác nhận khóa, các đơn này sẽ được <strong>tự động hủy, hoàn 100% số tiền đã thanh toán</strong> và gửi thông báo cho khách.
                  </span>
                </p>
                <div className="scroll-x -mx-1 overflow-x-auto px-1">
                  <table className="w-full min-w-[560px] text-left text-sm">
                    <thead className="text-xs uppercase text-gray-500">
                      <tr>
                        <th scope="col" className="py-2 pr-3">Mã đơn</th>
                        <th scope="col" className="py-2 pr-3">Khách</th>
                        <th scope="col" className="py-2 pr-3">Giờ</th>
                        <th scope="col" className="py-2 pr-3">Trạng thái</th>
                        <th scope="col" className="py-2 text-right">Số tiền</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-gray-100">
                      {preview.result.affectedBookings.map((booking) => (
                        <tr key={booking.bookingId}>
                          <td className="py-2 pr-3 font-mono">{booking.bookingCode}</td>
                          <td className="py-2 pr-3">
                            <span className="block font-medium">{booking.customerName}</span>
                            {booking.customerPhone && (
                              <a href={`tel:${booking.customerPhone}`} className="text-red-700 underline-offset-2 hover:underline">{booking.customerPhone}</a>
                            )}
                          </td>
                          <td className="whitespace-nowrap py-2 pr-3">{hhmm(booking.startTime)}–{hhmm(booking.endTime)}</td>
                          <td className="py-2 pr-3"><Badge variant="warning">{bookingStatusLabels[booking.bookingStatus] ?? booking.bookingStatus}</Badge></td>
                          <td className="whitespace-nowrap py-2 text-right">{money(booking.finalAmount)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </>
            )}
            <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
              <Button type="button" variant="outline" disabled={confirming} onClick={() => setPreview(null)}>Quay lại</Button>
              <Button type="button" variant="danger" loading={confirming} onClick={confirmLock}>
                {preview.result.affectedBookings.length > 0 ? 'Xác nhận khóa sân' : 'Khóa sân'}
              </Button>
            </div>
          </div>
        )}
      </Dialog>

      <ConfirmDialog
        open={unlockTarget !== null}
        title="Mở khóa khung giờ bảo trì?"
        description={unlockTarget
          ? `${formatDate(unlockTarget.maintenanceDate)} · ${hhmm(unlockTarget.startTime)}–${hhmm(unlockTarget.endTime)} sẽ mở lại cho khách đặt.`
          : ''}
        confirmLabel="Mở khóa"
        loading={unlocking}
        onConfirm={() => void unlock()}
        onOpenChange={(open) => { if (!open && !unlocking) setUnlockTarget(null); }}
      />
    </div>
  );
}

function FieldError({ message }: { message?: string }) {
  return message ? <span role="alert" className="block text-sm text-red-600">{message}</span> : null;
}
