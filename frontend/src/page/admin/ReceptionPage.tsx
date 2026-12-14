import { useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import toast from 'react-hot-toast';
import {
  CheckCircle2,
  Clock,
  ExternalLink,
  History,
  ListRestart,
  LogIn,
  ScanLine,
  Search,
} from 'lucide-react';
import { channelForKeyword, checkInApi } from '../../api/checkInApi';
import type { CheckInChannel, CheckInHistoryItem, CheckInItem } from '../../api/checkInApi';
import { getErrorMessage, isForbidden } from '../../api/errors';
import { facilityApi } from '../../api/facilityApi';
import type { Facility } from '../../api/facilityModels';
import ReceptionOrderModal from '../../components/ReceptionOrderModal';
import { Badge, Button, Input, Select } from '../../components/ui';
import { EmptyState, ErrorState, LoadingState } from '../../components/shared';
import { useAuthStore } from '../../store/authStore';
import { formatHHmm, getCheckInWindow } from '../../utils/checkInWindow';

const hhmm = (time: string) => time.slice(0, 5);
const toLocalTime = (iso: string) =>
  new Date(iso.endsWith('Z') ? iso : `${iso}Z`).toLocaleTimeString('vi-VN', {
    hour: '2-digit',
    minute: '2-digit',
  });

const STATUS_TEXT: Record<string, string> = {
  Held: 'Chờ thu tiền',
  Confirmed: 'Đã thanh toán',
  Completed: 'Đã Check-out',
  NoShow: 'Vắng mặt',
  Cancelled: 'Đã hủy',
};

export default function ReceptionPage() {
  const user = useAuthStore((state) => state.user);
  const staffFacilityId = user?.role === 'STAFF' ? user.facilityId ?? null : null;
  const [facilities, setFacilities] = useState<Facility[]>([]);
  const [facilityId, setFacilityId] = useState<number>(() => user?.facilityId ?? 0);
  const [rows, setRows] = useState<CheckInItem[]>([]);
  const [historyRows, setHistoryRows] = useState<CheckInHistoryItem[]>([]);
  const [activeTab, setActiveTab] = useState<'today' | 'history'>('today');
  const [statusFilter, setStatusFilter] = useState<'all' | 'waiting' | 'checkedIn' | 'completed'>('all');
  const [channel, setChannel] = useState<CheckInChannel>('Manual');
  const [keyword, setKeyword] = useState('');
  const [loading, setLoading] = useState(true);
  const [reloadKey, setReloadKey] = useState(0);
  const [selectedBookingId, setSelectedBookingId] = useState<number | null>(null);
  const [loadError, setLoadError] = useState<{ message: string; forbidden: boolean } | null>(null);
  const [checkingInBookingId, setCheckingInBookingId] = useState<number | null>(null);
  const [now, setNow] = useState(() => new Date());

  useEffect(() => {
    const timer = window.setInterval(() => setNow(new Date()), 15_000);
    return () => window.clearInterval(timer);
  }, []);

  useEffect(() => {
    let active = true;
    void facilityApi
      .getFacilities()
      .then((data) => {
        if (!active) return;
        const allowed = staffFacilityId
          ? data.filter((facility) => facility.id === staffFacilityId)
          : data;
        setFacilities(allowed);
        setFacilityId((current) =>
          allowed.some((facility) => facility.id === current) ? current : allowed[0]?.id ?? 0,
        );
      })
      .catch((err) => active && toast.error(getErrorMessage(err)));
    return () => {
      active = false;
    };
  }, [staffFacilityId]);

  useEffect(() => {
    if (facilityId <= 0) return;
    let active = true;
    setLoading(true);
    Promise.all([checkInApi.today(facilityId), checkInApi.history(facilityId)])
      .then(([todayData, historyData]) => {
        if (!active) return;
        setRows(todayData);
        setHistoryRows(historyData);
        setLoadError(null);
      })
      .catch((err) => active && setLoadError({ message: getErrorMessage(err), forbidden: isForbidden(err) }))
      .finally(() => active && setLoading(false));
    return () => {
      active = false;
    };
  }, [facilityId, reloadKey]);

  const reload = () => {
    setLoading(true);
    setKeyword('');
    setReloadKey((k) => k + 1);
  };

  const bookingCount = useMemo(() => new Set(rows.map((row) => row.bookingId)).size, [rows]);

  const changeFacility = (nextId: number) => {
    if (nextId === facilityId) return;
    setLoading(true);
    setSelectedBookingId(null);
    setKeyword('');
    setStatusFilter('all');
    setFacilityId(nextId);
  };

  const handleSearch = async (e: FormEvent) => {
    e.preventDefault();
    if (!keyword.trim()) return reload();
    setLoading(true);
    try {
      setRows(await checkInApi.lookup(keyword.trim()));
      setActiveTab('today');
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setLoading(false);
    }
  };

  const handleCheckIn = async (row: CheckInItem) => {
    if (checkingInBookingId !== null) return;
    setCheckingInBookingId(row.bookingId);
    try {
      await checkInApi.checkInAllSlots(row.bookingId, channelForKeyword(keyword, channel));
      toast.success(`Đã check-in toàn đơn ${row.bookingCode} – ${row.customerName}`);
      reload();
    } catch (err) {
      toast.error(getErrorMessage(err));
    } finally {
      setCheckingInBookingId(null);
    }
  };

  const filteredRows = useMemo(() => {
    if (statusFilter === 'waiting')
      return rows.filter((r) => !r.checkedIn && r.bookingStatus !== 'Completed' && r.bookingStatus !== 'NoShow');
    if (statusFilter === 'checkedIn')
      return rows.filter((r) => r.checkedIn && r.bookingStatus !== 'Completed');
    if (statusFilter === 'completed')
      return rows.filter((r) => r.bookingStatus === 'Completed');
    return rows;
  }, [rows, statusFilter]);

  const bookingGroups = useMemo(() => {
    const groups = new Map<number, CheckInItem[]>();
    filteredRows.forEach((row) => {
      const group = groups.get(row.bookingId) ?? [];
      group.push(row);
      groups.set(row.bookingId, group);
    });

    return Array.from(groups, ([bookingId, bookingRows]) => ({
      bookingId,
      rows: bookingRows,
      slots: rows.filter((row) => row.bookingId === bookingId),
    }));
  }, [filteredRows, rows]);

  return (
    <div className="space-y-4">
      <header className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="flex items-center gap-2 text-xl font-bold tracking-tight text-foreground sm:text-2xl">
            <ScanLine size={22} aria-hidden="true" className="text-primary" /> Lễ tân Check-in
          </h1>
          <p className="mt-1 text-sm text-muted">Danh sách khách đặt sân hôm nay và lịch sử nhận sân tại quầy.</p>
        </div>
        {facilities.length > 0 && (
          <div className="w-64">
            <Select
              label="Cơ sở"
              value={facilityId}
              disabled={staffFacilityId !== null}
              onChange={(e) => changeFacility(Number(e.target.value))}
            >
              {facilities.map((facility) => (
                <option key={facility.id} value={facility.id}>{facility.name}</option>
              ))}
            </Select>
          </div>
        )}
      </header>

      <div className="inline-flex rounded-control border border-border bg-surface p-1" role="tablist" aria-label="Chuyên mục lễ tân">
        {[
          { key: 'today' as const, icon: ScanLine, label: `Khách đặt sân hôm nay (${bookingCount})` },
          { key: 'history' as const, icon: History, label: `Lịch sử Check-in (${historyRows.length})` },
        ].map(({ key, icon: Icon, label }) => (
          <button
            key={key}
            type="button"
            role="tab"
            aria-selected={activeTab === key}
            onClick={() => setActiveTab(key)}
            className={`inline-flex items-center gap-2 rounded-[8px] px-3 py-1.5 text-sm font-semibold transition-colors ${
              activeTab === key ? 'bg-primary text-white' : 'text-muted hover:text-foreground'
            }`}
          >
            <Icon size={15} aria-hidden="true" /> {label}
          </button>
        ))}
      </div>

      {activeTab === 'today' && (
        <form onSubmit={handleSearch} className="grid gap-3 rounded-card border border-border bg-surface-raised p-3 sm:grid-cols-12 sm:items-end">
          <div className="sm:col-span-5">
            <Input
              label="Tìm khách / mã đơn"
              value={keyword}
              onChange={(e) => setKeyword(e.target.value)}
              placeholder="Mã đơn (BK/POS), tên hoặc SĐT khách..."
            />
          </div>
          <div className="sm:col-span-2">
            <Select
              label="Trạng thái"
              value={statusFilter}
              onChange={(e) => setStatusFilter(e.target.value as typeof statusFilter)}
            >
              <option value="all">Tất cả ({bookingCount})</option>
              <option value="waiting">Chờ Check-in</option>
              <option value="checkedIn">Chờ Check-out</option>
              <option value="completed">Đã Check-out</option>
            </Select>
          </div>
          <div className="sm:col-span-2">
            <Select
              label="Kênh Check-in"
              value={channel}
              onChange={(e) => setChannel(e.target.value as CheckInChannel)}
            >
              <option value="Manual">Trực tiếp</option>
              <option value="Phone">Số điện thoại</option>
              <option value="BookingCode">Mã đơn</option>
              <option value="QRCode">Mã QR</option>
            </Select>
          </div>
          <div className="flex gap-2 sm:col-span-3">
            <Button type="submit" className="flex-1">
              <Search size={15} /> Tìm
            </Button>
            <Button type="button" variant="outline" onClick={reload} title="Tải lại danh sách">
              <ListRestart size={15} />
            </Button>
          </div>
        </form>
      )}

      {loading ? (
        <LoadingState label="Đang tải danh sách nhận sân…" />
      ) : loadError ? (
        <ErrorState
          title={loadError.forbidden ? 'Không có quyền truy cập' : undefined}
          message={loadError.message}
          action={!loadError.forbidden && <Button variant="outline" onClick={reload}>Thử lại</Button>}
        />
      ) : activeTab === 'today' ? (
        filteredRows.length === 0 ? (
          <EmptyState
            icon={ScanLine}
            title="Không có đơn đặt sân nào"
            description="Chưa có ca đặt sân nào khớp với bộ lọc hiện tại."
          />
        ) : (
          <div className="space-y-3">
            {bookingGroups.map(({ bookingId, rows: groupRows, slots }) => {
              const sortedSlots = [...slots].sort((a, b) => a.startTime.localeCompare(b.startTime));
              const checkedInCount = sortedSlots.filter((slot) => slot.checkedIn).length;
              const firstRow = groupRows[0];
              const canCheckInAll =
                statusFilter !== 'checkedIn' &&
                firstRow.bookingStatus === 'Confirmed' &&
                checkedInCount < sortedSlots.length;
              const earliestPending = sortedSlots.find((slot) => !slot.checkedIn);
              const checkInWindow = earliestPending
                ? getCheckInWindow(earliestPending.playDate, earliestPending.startTime, earliestPending.endTime, now)
                : null;
              const checkInOpen = !checkInWindow || checkInWindow.state === 'open';

              return (
                <article
                  key={bookingId}
                  onClick={() => setSelectedBookingId(bookingId)}
                  className="cursor-pointer rounded-card border border-border bg-surface-raised p-4 transition-colors hover:border-primary/40"
                >
                  <div className="flex flex-wrap items-start justify-between gap-4">
                    <div className="min-w-0 space-y-1">
                      <p className="font-semibold text-foreground">{firstRow.customerName}</p>
                      <p className="text-sm text-muted">
                        {firstRow.phone ?? '—'}
                        <span className="mx-2">·</span>
                        <span className="font-mono text-foreground">{firstRow.bookingCode}</span>
                      </p>
                    </div>
                    <Badge variant={firstRow.bookingStatus === 'Completed' ? 'primary' : firstRow.bookingStatus === 'Held' ? 'warning' : 'success'}>
                      {STATUS_TEXT[firstRow.bookingStatus] ?? firstRow.bookingStatus}
                    </Badge>
                  </div>

                  <div className="mt-3 flex flex-wrap gap-2">
                    {sortedSlots.map((slot) => (
                      <span
                        key={slot.bookingDetailId}
                        className={`inline-flex items-center gap-1.5 rounded-control border px-2.5 py-1 text-xs font-medium ${
                          slot.checkedIn
                            ? 'border-success/40 bg-success/10 text-foreground'
                            : 'border-border bg-surface text-muted'
                        }`}
                      >
                        {slot.checkedIn
                          ? <CheckCircle2 size={13} className="text-success" aria-hidden="true" />
                          : <Clock size={13} aria-hidden="true" />}
                        <span className="font-semibold text-foreground">{hhmm(slot.startTime)}–{hhmm(slot.endTime)}</span>
                        <span>{slot.courtName}</span>
                        {slot.checkedIn && <span className="text-success">Đã vào</span>}
                      </span>
                    ))}
                  </div>

                  <div className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-border pt-3" onClick={(e) => e.stopPropagation()}>
                    <div className="flex flex-wrap items-center gap-2">
                      {canCheckInAll ? (
                        <>
                          <Button
                            size="sm"
                            loading={checkingInBookingId === bookingId}
                            disabled={checkingInBookingId !== null || !checkInOpen}
                            title={
                              checkInWindow?.state === 'too-early'
                                ? `Chỉ mở Check-in từ ${formatHHmm(checkInWindow.opensAt)} (trước giờ chơi 30 phút)`
                                : checkInWindow?.state === 'past'
                                  ? 'Đã quá giờ chơi của khung giờ này'
                                  : undefined
                            }
                            onClick={() => void handleCheckIn(firstRow)}
                          >
                            <LogIn size={13} /> Check-in cả đơn
                          </Button>
                          {checkInWindow?.state === 'too-early' && (
                            <span className="text-xs text-muted">Mở Check-in lúc {formatHHmm(checkInWindow.opensAt)}</span>
                          )}
                          {checkInWindow?.state === 'past' && (
                            <span className="text-xs text-muted">Đã quá giờ chơi</span>
                          )}
                        </>
                      ) : (
                        <span className="text-xs text-muted">
                          {checkedInCount > 0 ? `Đã vào ${checkedInCount}/${sortedSlots.length} khung giờ` : 'Chưa thể Check-in'}
                        </span>
                      )}
                    </div>
                    <div className="flex items-center gap-3">
                      {checkedInCount > 0 && canCheckInAll && (
                        <span className="text-xs font-semibold text-foreground">Đã vào {checkedInCount}/{sortedSlots.length} khung giờ</span>
                      )}
                      <Button
                        variant="outline"
                        size="sm"
                        onClick={() => setSelectedBookingId(bookingId)}
                      >
                        <ExternalLink size={13} /> Chi tiết / Check-out
                      </Button>
                    </div>
                  </div>
                </article>
              );
            })}
          </div>
        )
      ) : historyRows.length === 0 ? (
        <EmptyState
          icon={History}
          title="Chưa có lịch sử Check-in"
          description="Các lượt nhận sân tại quầy lễ tân sẽ hiển thị tại đây."
        />
      ) : (
        <div className="scroll-x rounded-card border border-border bg-surface-raised">
          <table className="w-full min-w-[860px] text-sm">
            <thead className="bg-surface text-left text-xs uppercase text-muted">
              <tr>
                <th className="px-4 py-3 font-semibold">Thời gian Check-in</th>
                <th className="px-4 py-3 font-semibold">Mã đơn</th>
                <th className="px-4 py-3 font-semibold">Khách hàng</th>
                <th className="px-4 py-3 font-semibold">SĐT</th>
                <th className="px-4 py-3 font-semibold">Sân & Khung giờ</th>
                <th className="px-4 py-3 font-semibold">Kênh / NV</th>
                <th className="px-4 py-3 font-semibold text-right">Quản lý đơn</th>
              </tr>
            </thead>
            <tbody>
              {historyRows.map((log) => (
                <tr
                  key={log.checkInLogId}
                  onClick={() => setSelectedBookingId(log.bookingId)}
                  className="cursor-pointer border-t border-border transition-colors hover:bg-surface"
                >
                  <td className="px-4 py-3 whitespace-nowrap font-semibold text-foreground">
                    {log.playDate} · {toLocalTime(log.checkInAt)}
                  </td>
                  <td className="px-4 py-3 font-mono font-semibold text-primary underline decoration-dotted">
                    {log.bookingCode}
                  </td>
                  <td className="px-4 py-3 font-medium text-foreground">{log.customerName}</td>
                  <td className="whitespace-nowrap px-4 py-3 text-muted">{log.phone ?? '—'}</td>
                  <td className="px-4 py-3 whitespace-nowrap">
                    <span className="font-medium text-foreground">{log.courtName}</span>{' '}
                    <span className="text-xs text-muted">({hhmm(log.startTime)}–{hhmm(log.endTime)})</span>
                  </td>
                  <td className="px-4 py-3 text-xs text-muted">
                    {log.channel} · {log.staffName}
                  </td>
                  <td className="px-4 py-3 text-right whitespace-nowrap" onClick={(e) => e.stopPropagation()}>
                    <Button
                      variant="outline"
                      size="sm"
                      onClick={() => setSelectedBookingId(log.bookingId)}
                    >
                      <ExternalLink size={13} /> Quản lý / Check-out
                    </Button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <ReceptionOrderModal
        bookingId={selectedBookingId}
        defaultChannel={channel}
        onClose={() => setSelectedBookingId(null)}
        onUpdated={() => setReloadKey((k) => k + 1)}
      />
    </div>
  );
}
