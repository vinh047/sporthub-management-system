import { useCallback, useEffect, useMemo, useState } from 'react';
import {
  Bell,
  Building2,
  CalendarDays,
  CreditCard,
  Dumbbell,
  History,
  MapPin,
  RefreshCw,
  ScanLine,
  ScrollText,
  Search,
  Settings2,
  Shield,
  Store,
  Tag,
  Trophy,
  Users,
  Wrench,
} from 'lucide-react';
import type { LucideIcon } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { systemAdminApi } from '../../api/systemAdminApi';
import type { SystemAuditLog } from '../../api/systemAdminApi';
import { Badge, Button, Input, Select } from '../../components/ui';
import { EmptyState, ErrorState, LoadingState, PageHeader } from '../../components/shared';

type ActionStyle = { label: string; variant: 'success' | 'primary' | 'error' | 'warning' | 'neutral' };

const ACTION_STYLES: Record<string, ActionStyle> = {
  CREATE: { label: 'Tạo mới', variant: 'success' },
  UPDATE: { label: 'Cập nhật', variant: 'primary' },
  DELETE: { label: 'Xóa', variant: 'error' },
  EXECUTE: { label: 'Thao tác', variant: 'warning' },
};

type TargetInfo = { label: string; icon: LucideIcon };

const targetKey = (value: string) => value.trim().toLowerCase();

const TARGET_INFOS: Record<string, TargetInfo> = {
  court: { label: 'Sân', icon: MapPin },
  courts: { label: 'Sân', icon: MapPin },
  facility: { label: 'Cơ sở', icon: Building2 },
  facilities: { label: 'Cơ sở', icon: Building2 },
  sport: { label: 'Bộ môn', icon: Dumbbell },
  sports: { label: 'Bộ môn', icon: Dumbbell },
  pricing: { label: 'Bảng giá', icon: Tag },
  pricepolicies: { label: 'Bảng giá', icon: Tag },
  promotion: { label: 'Khuyến mãi & voucher', icon: Tag },
  promotions: { label: 'Khuyến mãi & voucher', icon: Tag },
  uservouchers: { label: 'Khuyến mãi & voucher', icon: Tag },
  playerprofiles: { label: 'Hồ sơ người chơi', icon: Users },
  player: { label: 'Hồ sơ người chơi', icon: Users },
  users: { label: 'Tài khoản', icon: Users },
  socialsessions: { label: 'Buổi giao lưu (Social)', icon: CalendarDays },
  social: { label: 'Buổi giao lưu (Social)', icon: CalendarDays },
  pos: { label: 'Bán sân tại quầy (POS)', icon: Store },
  tournament: { label: 'Giải đấu', icon: Trophy },
  tournamentbracket: { label: 'Nhánh đấu giải', icon: Trophy },
  adminnotifications: { label: 'Thông báo', icon: Bell },
  notifications: { label: 'Thông báo', icon: Bell },
  notificationtemplates: { label: 'Mẫu thông báo', icon: Bell },
  checkin: { label: 'Check-in lễ tân', icon: ScanLine },
  checkins: { label: 'Check-in lễ tân', icon: ScanLine },
  booking: { label: 'Đơn đặt sân', icon: CalendarDays },
  bookings: { label: 'Đơn đặt sân', icon: CalendarDays },
  payment: { label: 'Thanh toán', icon: CreditCard },
  payments: { label: 'Thanh toán', icon: CreditCard },
  staff: { label: 'Nhân viên & phân quyền', icon: Shield },
  staffpermissions: { label: 'Nhân viên & phân quyền', icon: Shield },
  systemsettings: { label: 'Cấu hình hệ thống', icon: Settings2 },
  settings: { label: 'Cấu hình hệ thống', icon: Settings2 },
  maintenance: { label: 'Bảo trì sân', icon: Wrench },
};

const targetInfo = (table: string): TargetInfo =>
  TARGET_INFOS[targetKey(table)] ?? { label: table || 'Không xác định', icon: History };

const actionStyle = (code: string): ActionStyle =>
  ACTION_STYLES[code?.toUpperCase()] ?? { label: code || 'Khác', variant: 'neutral' };

const isLocalIp = (ip: string | null) => !ip || ip === '::1' || ip === '127.0.0.1' || ip === 'localhost';

const relativeTime = (timestamp: string) => {
  const time = new Date(timestamp).getTime();
  if (Number.isNaN(time)) return '';
  const diffMinutes = Math.floor((Date.now() - time) / 60_000);
  if (diffMinutes < 1) return 'vừa xong';
  if (diffMinutes < 60) return `${diffMinutes} phút trước`;
  const diffHours = Math.floor(diffMinutes / 60);
  if (diffHours < 24) return `${diffHours} giờ trước`;
  const diffDays = Math.floor(diffHours / 24);
  if (diffDays === 1) return 'hôm qua';
  if (diffDays < 7) return `${diffDays} ngày trước`;
  return '';
};

const isSameDay = (a: Date, b: Date) =>
  a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();

export default function AuditLogsPage() {
  const [logs, setLogs] = useState<SystemAuditLog[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState('');
  const [keyword, setKeyword] = useState('');
  const [actionFilter, setActionFilter] = useState('all');
  const [targetFilter, setTargetFilter] = useState('all');

  const loadLogs = useCallback(async () => {
    setLoading(true);
    try {
      setLogs(await systemAdminApi.getAuditLogs());
      setLoadError('');
    } catch (error) {
      setLoadError(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { void loadLogs(); }, [loadLogs]);

  const targetOptions = useMemo(
    () => Array.from(new Set(logs.map((log) => log.targetTable))).sort(),
    [logs],
  );

  const stats = useMemo(() => {
    const today = new Date();
    return {
      today: logs.filter((log) => isSameDay(new Date(log.timestamp), today)).length,
      actors: new Set(logs.map((log) => log.userId)).size,
      latest: logs[0]?.timestamp ? relativeTime(logs[0].timestamp) : '',
    };
  }, [logs]);

  const filtered = useMemo(() => {
    const query = keyword.trim().toLowerCase();
    return logs.filter((log) => {
      if (actionFilter !== 'all' && log.actionCode !== actionFilter) return false;
      if (targetFilter !== 'all' && log.targetTable !== targetFilter) return false;
      if (!query) return true;
      const info = targetInfo(log.targetTable);
      return [
        log.userName,
        `#${log.userId}`,
        log.actionCode,
        actionStyle(log.actionCode).label,
        log.targetTable,
        info.label,
        log.recordId > 0 ? `#${log.recordId}` : '',
        log.ipAddress ?? '',
      ].some((value) => value.toLowerCase().includes(query));
    });
  }, [logs, keyword, actionFilter, targetFilter]);

  return (
    <div className="space-y-6">
      <PageHeader
        title="Nhật ký thao tác"
        description="Theo dõi 100 thao tác ghi dữ liệu thành công gần nhất của nhân viên và quản trị viên. Không lưu nội dung yêu cầu để tránh ghi lại dữ liệu cá nhân hoặc thông tin nhạy cảm."
        actions={(
          <Button variant="outline" onClick={() => void loadLogs()} loading={loading}>
            <RefreshCw size={15} aria-hidden="true" /> Tải lại
          </Button>
        )}
      />

      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <StatCard icon={ScrollText} label="Tổng thao tác" value={String(logs.length)} hint="trong 100 bản ghi gần nhất" />
        <StatCard icon={CalendarDays} label="Hôm nay" value={String(stats.today)} hint="thao tác phát sinh trong ngày" />
        <StatCard icon={Users} label="Người thao tác" value={String(stats.actors)} hint="nhân viên và quản trị viên" />
        <StatCard icon={History} label="Gần nhất" value={stats.latest || '—'} hint={logs[0] ? new Date(logs[0].timestamp).toLocaleString('vi-VN') : 'chưa có dữ liệu'} />
      </div>

      <form className="grid gap-3 rounded-card border border-border bg-surface-raised p-4 sm:grid-cols-12 sm:items-end" onSubmit={(event) => event.preventDefault()}>
        <div className="sm:col-span-6">
          <Input
            label="Tìm kiếm"
            value={keyword}
            onChange={(event) => setKeyword(event.target.value)}
            placeholder="Người thao tác, đối tượng, mã bản ghi, IP..."
          />
        </div>
        <div className="sm:col-span-3">
          <Select label="Hành động" value={actionFilter} onChange={(event) => setActionFilter(event.target.value)}>
            <option value="all">Tất cả hành động</option>
            {Object.entries(ACTION_STYLES).map(([code, style]) => (
              <option key={code} value={code}>{style.label}</option>
            ))}
          </Select>
        </div>
        <div className="sm:col-span-3">
          <Select label="Đối tượng" value={targetFilter} onChange={(event) => setTargetFilter(event.target.value)}>
            <option value="all">Tất cả đối tượng</option>
            {targetOptions.map((table) => (
              <option key={table} value={table}>{targetInfo(table).label}</option>
            ))}
          </Select>
        </div>
      </form>

      {loading ? (
        <LoadingState label="Đang tải nhật ký thao tác…" />
      ) : loadError ? (
        <ErrorState message={loadError} action={<Button variant="outline" onClick={() => void loadLogs()}>Thử lại</Button>} />
      ) : filtered.length === 0 ? (
        <EmptyState
          icon={Search}
          title={logs.length === 0 ? 'Chưa có thao tác nào được ghi nhận' : 'Không có thao tác phù hợp bộ lọc'}
          description={logs.length === 0
            ? 'Các thao tác ghi dữ liệu của nhân viên và quản trị viên sẽ xuất hiện tại đây.'
            : 'Thử xóa bộ lọc hoặc đổi từ khóa tìm kiếm.'}
        />
      ) : (
        <div className="scroll-x rounded-card border border-border bg-surface-raised">
          <table className="w-full min-w-[820px] text-left text-sm">
            <thead className="bg-surface text-xs uppercase text-muted">
              <tr>
                <th scope="col" className="px-4 py-3 font-semibold">Thời gian</th>
                <th scope="col" className="px-4 py-3 font-semibold">Người thao tác</th>
                <th scope="col" className="px-4 py-3 font-semibold">Hành động</th>
                <th scope="col" className="px-4 py-3 font-semibold">Đối tượng</th>
                <th scope="col" className="px-4 py-3 font-semibold">Bản ghi</th>
                <th scope="col" className="px-4 py-3 font-semibold">Nguồn (IP)</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {filtered.map((log) => {
                const action = actionStyle(log.actionCode);
                const target = targetInfo(log.targetTable);
                const TargetIcon = target.icon;
                const relative = relativeTime(log.timestamp);
                const local = isLocalIp(log.ipAddress);
                return (
                  <tr key={log.id} className="transition-colors hover:bg-surface">
                    <td className="whitespace-nowrap px-4 py-3">
                      <p className="font-medium text-foreground">{new Date(log.timestamp).toLocaleString('vi-VN')}</p>
                      {relative && <p className="text-xs text-muted">{relative}</p>}
                    </td>
                    <td className="px-4 py-3">
                      <div className="flex items-center gap-3">
                        <span className="grid h-8 w-8 shrink-0 place-items-center rounded-full bg-primary/10 text-xs font-bold text-primary">
                          {(log.userName?.trim()?.[0] ?? '?').toUpperCase()}
                        </span>
                        <span className="min-w-0">
                          <span className="block break-words font-medium text-foreground">{log.userName}</span>
                          <span className="block text-xs text-muted">Mã #{log.userId}</span>
                        </span>
                      </div>
                    </td>
                    <td className="px-4 py-3">
                      <Badge variant={action.variant}>{action.label}</Badge>
                    </td>
                    <td className="px-4 py-3">
                      <span className="flex items-center gap-2 font-medium text-foreground">
                        <TargetIcon size={15} aria-hidden="true" className="shrink-0 text-muted" />
                        {target.label}
                      </span>
                      {target.label !== log.targetTable && (
                        <span className="mt-0.5 block text-xs text-muted">{log.targetTable}</span>
                      )}
                    </td>
                    <td className="whitespace-nowrap px-4 py-3">
                      {log.recordId > 0 ? <span className="font-mono text-foreground">#{log.recordId}</span> : <span className="text-muted">—</span>}
                    </td>
                    <td className="whitespace-nowrap px-4 py-3">
                      {local ? <span className="text-muted">Nội bộ (mạng nội bộ)</span> : (
                        <span className="font-mono text-xs text-foreground">{log.ipAddress}</span>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

function StatCard({ icon: Icon, label, value, hint }: { icon: LucideIcon; label: string; value: string; hint: string }) {
  return (
    <div className="flex items-start gap-3 rounded-card border border-border bg-surface-raised p-4">
      <span className="grid h-10 w-10 shrink-0 place-items-center rounded-control bg-primary/10 text-primary">
        <Icon size={18} aria-hidden="true" />
      </span>
      <div className="min-w-0">
        <p className="text-xs font-medium uppercase tracking-wide text-muted">{label}</p>
        <p className="truncate text-xl font-bold text-foreground" title={value}>{value}</p>
        <p className="truncate text-xs text-muted" title={hint}>{hint}</p>
      </div>
    </div>
  );
}
