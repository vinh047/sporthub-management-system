import { useCallback, useEffect, useState } from 'react';
import { RefreshCw } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { facilityApi } from '../../api/facilityApi';
import type { SlotAvailability } from '../../api/bookingApi';
import type { CourtAvailability, Facility, Sport } from '../../api/facilityModels';
import CourtTimeGrid from '../../components/CourtTimeGrid';
import { EmptyState, ErrorState, LoadingState, PageHeader } from '../../components/shared';
import { Button, Input, Select } from '../../components/ui';
import { useCourtStatus } from '../../hooks/useSignalR';
import { useAuthStore } from '../../store/authStore';
import { todayIso } from '../../utils/validation';

const NO_SELECTION: ReadonlySet<number> = new Set();
const noop = () => undefined;

/** Lịch sân theo ngày (chỉ xem) cho nhân viên; cập nhật tức thời qua SignalR */
export default function StaffSchedulePage() {
  const user = useAuthStore((state) => state.user);
  const [facilities, setFacilities] = useState<Facility[]>([]);
  const [sports, setSports] = useState<Sport[]>([]);
  const [facilityId, setFacilityId] = useState('');
  const [sportId, setSportId] = useState('');
  const [date, setDate] = useState(todayIso());
  const [courts, setCourts] = useState<CourtAvailability[]>([]);
  const [loadingCatalog, setLoadingCatalog] = useState(true);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [reloadKey, setReloadKey] = useState(0);

  // Nhân viên chỉ xem cơ sở được phân công (máy chủ vẫn kiểm quyền)
  const allowedFacilities =
    user?.role === 'STAFF' && user.facilityId ? facilities.filter((f) => f.id === user.facilityId) : facilities;

  useEffect(() => {
    let active = true;
    Promise.all([facilityApi.getFacilities(), facilityApi.getSports()])
      .then(([facilityRows, sportRows]) => {
        if (!active) return;
        const allowed = user?.role === 'STAFF' && user.facilityId ? facilityRows.filter((f) => f.id === user.facilityId) : facilityRows;
        setFacilities(facilityRows);
        setSports(sportRows);
        setFacilityId(allowed[0] ? String(allowed[0].id) : '');
        setSportId(sportRows[0] ? String(sportRows[0].id) : '');
      })
      .catch((err: unknown) => active && setError(getErrorMessage(err)))
      .finally(() => active && setLoadingCatalog(false));
    return () => {
      active = false;
    };
  }, [user?.facilityId, user?.role]);

  useEffect(() => {
    if (!facilityId || !sportId || !date) return;
    let active = true;
    setLoading(true);
    setError('');
    facilityApi
      .getAvailability(Number(facilityId), Number(sportId), date)
      .then((rows) => active && setCourts(rows))
      .catch((err: unknown) => {
        if (!active) return;
        setCourts([]);
        setError(getErrorMessage(err));
      })
      .finally(() => active && setLoading(false));
    return () => {
      active = false;
    };
  }, [facilityId, sportId, date, reloadKey]);

  const reload = useCallback(() => setReloadKey((k) => k + 1), []);
  useCourtStatus(facilityId ? Number(facilityId) : null, date || null, reload);

  const isSlotInPast = useCallback(
    (slot: SlotAvailability) => new Date(`${date}T${slot.endTime}`).getTime() <= Date.now(),
    [date],
  );

  return (
    <div className="space-y-5">
      <PageHeader
        title="Lịch sân theo ngày"
        description="Xem tình trạng từng sân theo khung giờ. Lịch tự cập nhật khi có người giữ chỗ, đặt hoặc huỷ."
        actions={
          <Button type="button" variant="outline" onClick={reload} loading={loading} disabled={!facilityId || !sportId}>
            <RefreshCw size={16} aria-hidden="true" /> Tải lại
          </Button>
        }
      />

      <div className="grid gap-3 sm:grid-cols-3">
        <Select label="Cơ sở" value={facilityId} onChange={(e) => setFacilityId(e.target.value)} disabled={loadingCatalog}>
          {allowedFacilities.length === 0 && <option value="">Chưa có cơ sở</option>}
          {allowedFacilities.map((f) => (
            <option key={f.id} value={f.id}>
              {f.name}
            </option>
          ))}
        </Select>
        <Select label="Bộ môn" value={sportId} onChange={(e) => setSportId(e.target.value)} disabled={loadingCatalog}>
          {sports.length === 0 && <option value="">Chưa có bộ môn</option>}
          {sports.map((s) => (
            <option key={s.id} value={s.id}>
              {s.sportName}
            </option>
          ))}
        </Select>
        <Input label="Ngày" type="date" value={date} onChange={(e) => setDate(e.target.value)} required />
      </div>

      {error ? (
        <ErrorState message={error} action={<Button type="button" variant="outline" size="sm" onClick={reload}>Thử lại</Button>} />
      ) : loadingCatalog || loading ? (
        <LoadingState label="Đang tải lịch sân..." />
      ) : !facilityId || !sportId ? (
        <EmptyState title="Chưa có cơ sở hoặc bộ môn" description="Liên hệ quản trị viên để được phân công cơ sở." />
      ) : courts.length === 0 ? (
        <EmptyState title="Không có sân" description="Cơ sở này chưa có sân cho bộ môn đã chọn." />
      ) : (
        <>
        <SlotStatusLegend />
        <CourtTimeGrid
          courts={courts}
          selectedCourtId={null}
          selectedSlotIds={NO_SELECTION}
          isSlotInPast={isSlotInPast}
          onToggleSlot={noop}
          onDragSelect={noop}
        />
        </>
      )}
    </div>
  );
}

/** Màu khớp CourtTimeGrid; luôn kèm chữ để không chỉ dựa vào màu. */
const SLOT_LEGEND: { status: string; label: string; className: string }[] = [
  { status: 'Available', label: 'Trống', className: 'bg-green-100' },
  { status: 'Held', label: 'Đang giữ chỗ', className: 'bg-yellow-300' },
  { status: 'Confirmed', label: 'Đã đặt', className: 'bg-red-400' },
  { status: 'InUse', label: 'Đang sử dụng', className: 'bg-red-500' },
  { status: 'Social', label: 'Sự kiện', className: 'bg-purple-300' },
  { status: 'Tournament', label: 'Giải đấu', className: 'bg-purple-400' },
  { status: 'Maintenance', label: 'Bảo trì', className: 'bg-gray-400' },
  { status: 'Closed', label: 'Ngoài giờ mở cửa', className: 'bg-gray-300' },
];

export function SlotStatusLegend() {
  return (
    <ul aria-label="Chú thích trạng thái khung giờ" className="flex flex-wrap gap-x-4 gap-y-2 text-xs text-muted">
      {SLOT_LEGEND.map((item) => (
        <li key={item.status} className="flex items-center gap-1.5">
          <span aria-hidden="true" className={`h-3.5 w-3.5 shrink-0 rounded border border-black/10 ${item.className}`} />
          {item.label}
        </li>
      ))}
    </ul>
  );
}
