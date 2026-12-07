import { useCallback, useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import { ArrowUpRight, ChartColumn, Clock, RefreshCw } from 'lucide-react';
import { getErrorMessage } from '../../api/errors';
import { facilityApi } from '../../api/facilityApi';
import type { Facility, Sport } from '../../api/facilityModels';
import { reportApi } from '../../api/reportApi';
import type { DashboardAnalyticsResponse } from '../../api/reportApi';
import { Badge, Button, Input, Select } from '../../components/ui';
import { ErrorState, LoadingState } from '../../components/shared';
import { getErrorStatus } from '../../api/errors';
import { Bar, BarChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';

const todayIso = () => new Date().toLocaleDateString('sv-SE');
const firstDayOfMonthIso = () => {
  const now = new Date();
  return new Date(now.getFullYear(), now.getMonth(), 1).toLocaleDateString('sv-SE');
};
const formatVnd = (amount: number) => `${Math.round(amount).toLocaleString('vi-VN')} đ`;
/** Trục số gọn: 1,2 tr / 350 N. */
const compactVnd = (amount: number) =>
  amount >= 1_000_000 ? `${(amount / 1_000_000).toLocaleString('vi-VN', { maximumFractionDigits: 1 })} tr`
    : amount >= 1_000 ? `${Math.round(amount / 1_000).toLocaleString('vi-VN')} N` : String(amount);

export default function ReportsPage() {
  const [facilities, setFacilities] = useState<Facility[]>([]);
  const [sports, setSports] = useState<Sport[]>([]);
  const [facilityId, setFacilityId] = useState<string>('');
  const [sportId, setSportId] = useState<string>('');
  const [fromDate, setFromDate] = useState<string>(firstDayOfMonthIso);
  const [toDate, setToDate] = useState<string>(todayIso);
  const [onlyPeakHours, setOnlyPeakHours] = useState<boolean>(false);
  const [activeTab, setActiveTab] = useState<'revenue' | 'occupancy'>('revenue');

  const [analytics, setAnalytics] = useState<DashboardAnalyticsResponse | null>(null);
  const [loading, setLoading] = useState<boolean>(true);
  const [loadError, setLoadError] = useState<{ message: string; forbidden: boolean } | null>(null);
  const rangeError = fromDate && toDate && fromDate > toDate ? 'Ngày kết thúc phải từ ngày bắt đầu trở đi.' : undefined;

  useEffect(() => {
    void Promise.all([facilityApi.getFacilities(), facilityApi.getSports()])
      .then(([facs, sps]) => {
        setFacilities(facs);
        setSports(sps);
      })
      .catch((err) => toast.error(getErrorMessage(err)));
  }, []);

  const fetchAnalytics = useCallback(async () => {
    // Khoảng ngày sai: báo ngay dưới ô, không gọi API
    if (!fromDate || !toDate || fromDate > toDate) {
      setLoading(false);
      return;
    }
    setLoading(true);
    setLoadError(null);
    try {
      const data = await reportApi.getAnalytics({
        facilityId: facilityId ? Number(facilityId) : undefined,
        sportId: sportId ? Number(sportId) : undefined,
        from: fromDate,
        to: toDate,
        onlyPeakHours,
      });
      setAnalytics(data);
    } catch (err) {
      setLoadError({ message: getErrorMessage(err), forbidden: getErrorStatus(err) === 403 });
    } finally {
      setLoading(false);
    }
  }, [facilityId, sportId, fromDate, toDate, onlyPeakHours]);

  useEffect(() => {
    void fetchAnalytics();
  }, [fetchAnalytics]);

  const rev = analytics?.revenue;
  const occ = analytics?.occupancy;

  return (
    <div className="space-y-6">
      <header className="flex flex-wrap items-center justify-between gap-4 rounded-card border border-border bg-surface-raised p-4 sm:gap-6 sm:p-8">
        <div className="max-w-2xl">
          <p className="mb-3 flex items-center gap-2 text-xs font-semibold uppercase tracking-widest text-primary">
            <ChartColumn size={16} aria-hidden="true" /> Phân tích SportHub · UC26
          </p>
          <h1 className="text-xl font-bold tracking-tight text-foreground sm:text-3xl">
            Báo cáo doanh thu & tỷ lệ lấp đầy sân
          </h1>
          <p className="mt-2 text-sm leading-relaxed text-muted">
            Phân tích doanh thu và công suất khai thác sân theo cơ sở, môn thể thao và khung giờ vàng (cao điểm).
          </p>
        </div>
        <Button variant="outline" loading={loading} onClick={() => void fetchAnalytics()}>
          <RefreshCw size={15} /> Làm mới
        </Button>
      </header>

      <section className="grid items-start gap-3 rounded-card border border-border bg-surface-raised p-4 sm:grid-cols-2 lg:grid-cols-5">
        <Select label="Cơ sở" value={facilityId} onChange={(e) => setFacilityId(e.target.value)}>
          <option value="">Toàn hệ thống</option>
          {facilities.map((f) => (
            <option key={f.id} value={f.id}>{f.name}</option>
          ))}
        </Select>

        <Select label="Môn thể thao" value={sportId} onChange={(e) => setSportId(e.target.value)}>
          <option value="">Tất cả môn</option>
          {sports.map((s) => (
            <option key={s.id} value={s.id}>{s.sportName}</option>
          ))}
        </Select>

        <Input label="Từ ngày" type="date" max={toDate || undefined} value={fromDate} onChange={(e) => setFromDate(e.target.value)} error={!fromDate ? 'Vui lòng chọn ngày bắt đầu.' : undefined} />
        <Input label="Đến ngày" type="date" min={fromDate || undefined} value={toDate} onChange={(e) => setToDate(e.target.value)} error={!toDate ? 'Vui lòng chọn ngày kết thúc.' : rangeError} />

        <Button
          type="button"
          className="sm:col-span-2 lg:col-span-1 lg:mt-7"
          aria-pressed={onlyPeakHours}
          variant={onlyPeakHours ? 'primary' : 'outline'}
          onClick={() => setOnlyPeakHours((v) => !v)}
        >
          <Clock size={15} /> {onlyPeakHours ? 'Đang lọc: Giờ vàng' : 'Tất cả khung giờ'}
        </Button>
      </section>

      <nav className="grid grid-cols-2 gap-2 rounded-card border border-border bg-surface p-2">
        {[
          {
            active: activeTab === 'revenue',
            onClick: () => setActiveTab('revenue'),
            label: 'Thống kê doanh thu',
            description: rev ? `Tổng: ${formatVnd(rev.totalRevenue)}` : 'Theo cơ sở, môn và giờ vàng',
          },
          {
            active: activeTab === 'occupancy',
            onClick: () => setActiveTab('occupancy'),
            label: 'Tỷ lệ lấp đầy sân',
            description: occ ? `Trung bình: ${occ.occupancyRate}%` : 'Công suất khai thác từng sân & khung giờ',
          },
        ].map(({ active, onClick, label, description }) => (
          <button
            key={label}
            type="button"
            onClick={onClick}
            className={`flex items-center gap-3 rounded-control border p-3 text-left transition-colors sm:p-4 ${
              active
                ? 'border-primary/20 bg-surface-raised text-primary shadow-design-sm'
                : 'border-transparent text-muted hover:bg-surface-raised'
            }`}
          >
            <span className="min-w-0">
              <span className="block text-sm font-semibold sm:text-base">{label}</span>
              <span className="mt-1 hidden text-xs text-muted sm:block">{description}</span>
            </span>
            {active && <ArrowUpRight size={18} className="ml-auto hidden shrink-0 sm:block" />}
          </button>
        ))}
      </nav>

      {rangeError ? null : loadError ? (
        <ErrorState
          title={loadError.forbidden ? 'Không có quyền truy cập' : undefined}
          message={loadError.message}
          action={!loadError.forbidden && <Button variant="outline" onClick={() => void fetchAnalytics()}>Thử lại</Button>}
        />
      ) : loading || !rev || !occ ? (
        <LoadingState label="Đang tổng hợp dữ liệu báo cáo…" />
      ) : activeTab === 'revenue' ? (
        <div className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <div className="rounded-card border border-border bg-surface-raised p-5">
              <span className="text-xs font-medium text-muted">Tổng doanh thu</span>
              <p className="mt-1 break-words text-xl font-bold sm:text-2xl text-primary">{formatVnd(rev.totalRevenue)}</p>
              <p className="mt-1 text-xs text-muted">{rev.totalBookings} đơn đặt sân</p>
            </div>
            <div className="rounded-card border border-border bg-surface-raised p-5">
              <span className="text-xs font-medium text-muted">Doanh thu giờ vàng (cao điểm)</span>
              <p className="mt-1 break-words text-xl font-bold sm:text-2xl text-foreground">{formatVnd(rev.peakHourRevenue)}</p>
              <p className="mt-1 text-xs text-muted">{rev.peakBookedSlots} ca giờ vàng</p>
            </div>
            <div className="rounded-card border border-border bg-surface-raised p-5">
              <span className="text-xs font-medium text-muted">Doanh thu giờ thường</span>
              <p className="mt-1 break-words text-xl font-bold sm:text-2xl text-foreground">{formatVnd(rev.offPeakRevenue)}</p>
              <p className="mt-1 text-xs text-muted">{rev.totalBookedSlots - rev.peakBookedSlots} ca giờ thường</p>
            </div>
            <div className="rounded-card border border-border bg-surface-raised p-5">
              <span className="text-xs font-medium text-muted">Giải đấu & Social</span>
              <p className="mt-1 break-words text-xl font-bold sm:text-2xl text-foreground">
                {formatVnd(rev.tournamentRevenue + rev.socialRevenue)}
              </p>
              <p className="mt-1 text-xs text-muted">Lệ phí giải & vé giao lưu</p>
            </div>
          </div>

          <div className="grid gap-6 lg:grid-cols-2">
            <BreakdownSection
              title="Doanh thu theo nguồn"
              description="Đặt sân online, tại quầy (POS), vé Social và lệ phí giải."
              valueLabel="Doanh thu"
              countLabel="Số đơn"
              rows={(rev.sourceBreakdown ?? []).map((item) => ({ key: item.source, label: item.label || item.source, value: item.revenue, count: item.count }))}
            />
            <BreakdownSection
              title="Tiền thu theo phương thức thanh toán"
              description="Chỉ tính giao dịch đã xác nhận trong kỳ."
              valueLabel="Số tiền"
              countLabel="Giao dịch"
              rows={(rev.paymentMethodBreakdown ?? []).map((item) => ({ key: item.methodCode, label: item.methodName || item.methodCode, value: item.amount, count: item.transactionCount }))}
            />
          </div>

          <div className="grid gap-6 lg:grid-cols-2">
            <section className="min-w-0 space-y-3 rounded-card border border-border bg-surface-raised p-4 sm:p-5">
              <h2 className="font-bold text-foreground">Doanh thu theo cơ sở</h2>
              <div className="scroll-x rounded-control border border-border">
                <table className="w-full min-w-[480px] text-xs">
                  <thead className="bg-surface text-left uppercase text-muted">
                    <tr>
                      <th className="px-3.5 py-2.5">Cơ sở</th>
                      <th className="px-3.5 py-2.5 text-right">Giờ vàng</th>
                      <th className="px-3.5 py-2.5 text-right">Tổng thu</th>
                      <th className="px-3.5 py-2.5 text-right">Số ca</th>
                    </tr>
                  </thead>
                  <tbody>
                    {rev.facilityBreakdown.length === 0 && <EmptyRow colSpan={4} />}
                    {rev.facilityBreakdown.map((f) => (
                      <tr key={f.facilityId} className="border-t border-border">
                        <td className="px-3.5 py-2.5 font-semibold text-foreground">{f.facilityName}</td>
                        <td className="whitespace-nowrap px-3.5 py-2.5 text-right text-muted">{formatVnd(f.peakHourRevenue)}</td>
                        <td className="whitespace-nowrap px-3.5 py-2.5 text-right font-semibold text-primary">{formatVnd(f.totalRevenue)}</td>
                        <td className="whitespace-nowrap px-3.5 py-2.5 text-right">{f.bookedSlotsCount} ca</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>

            <section className="min-w-0 space-y-3 rounded-card border border-border bg-surface-raised p-4 sm:p-5">
              <h2 className="font-bold text-foreground">Doanh thu theo môn thể thao</h2>
              <div className="scroll-x rounded-control border border-border">
                <table className="w-full min-w-[480px] text-xs">
                  <thead className="bg-surface text-left uppercase text-muted">
                    <tr>
                      <th className="px-3.5 py-2.5">Môn thể thao</th>
                      <th className="px-3.5 py-2.5 text-right">Giờ vàng</th>
                      <th className="px-3.5 py-2.5 text-right">Tổng thu</th>
                      <th className="px-3.5 py-2.5 text-right">Số ca</th>
                    </tr>
                  </thead>
                  <tbody>
                    {rev.sportBreakdown.length === 0 && <EmptyRow colSpan={4} />}
                    {rev.sportBreakdown.map((s) => (
                      <tr key={s.sportId} className="border-t border-border">
                        <td className="px-3.5 py-2.5 font-semibold text-foreground">{s.sportName}</td>
                        <td className="whitespace-nowrap px-3.5 py-2.5 text-right text-muted">{formatVnd(s.peakHourRevenue)}</td>
                        <td className="whitespace-nowrap px-3.5 py-2.5 text-right font-semibold text-primary">{formatVnd(s.totalRevenue)}</td>
                        <td className="whitespace-nowrap px-3.5 py-2.5 text-right">{s.bookedSlotsCount} ca</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          </div>
        </div>
      ) : (
        <div className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-3">
            <div className="rounded-card border border-border bg-surface-raised p-5">
              <span className="text-xs font-medium text-muted">Tỷ lệ lấp đầy chung</span>
              <p className="mt-1 break-words text-xl font-bold sm:text-2xl text-primary">{occ.occupancyRate}%</p>
              <p className="mt-1 text-xs text-muted">
                {occ.occupiedSlots}/{occ.totalSlots} ca khả dụng
              </p>
            </div>
            <div className="rounded-card border border-border bg-surface-raised p-5">
              <span className="text-xs font-medium text-muted">Lấp đầy giờ vàng (cao điểm)</span>
              <p className="mt-1 break-words text-xl font-bold sm:text-2xl text-foreground">{occ.peakOccupancyRate}%</p>
              <p className="mt-1 text-xs text-muted">
                {occ.peakOccupiedSlots}/{occ.peakTotalSlots} ca giờ vàng
              </p>
            </div>
            <div className="rounded-card border border-border bg-surface-raised p-5">
              <span className="text-xs font-medium text-muted">Lấp đầy giờ thường</span>
              <p className="mt-1 break-words text-xl font-bold sm:text-2xl text-foreground">{occ.offPeakOccupancyRate}%</p>
              <p className="mt-1 text-xs text-muted">
                {occ.offPeakOccupiedSlots}/{occ.offPeakTotalSlots} ca giờ thường
              </p>
            </div>
          </div>

          <section className="min-w-0 space-y-3 rounded-card border border-border bg-surface-raised p-4 sm:p-5">
            <h2 className="font-bold text-foreground">Tỷ lệ lấp đầy theo từng sân con</h2>
            <div className="scroll-x rounded-control border border-border">
              <table className="w-full min-w-[480px] text-xs">
                <thead className="bg-surface text-left uppercase text-muted">
                  <tr>
                    <th className="px-3.5 py-2.5">Sân</th>
                    <th className="px-3.5 py-2.5">Cơ sở / môn</th>
                    <th className="px-3.5 py-2.5 text-right">Đã đặt / khả dụng</th>
                    <th className="px-3.5 py-2.5 text-right">Giờ vàng</th>
                    <th className="px-3.5 py-2.5 text-right">Tỷ lệ lấp đầy</th>
                  </tr>
                </thead>
                <tbody>
                  {occ.courtBreakdown.length === 0 && <EmptyRow colSpan={5} />}
                  {occ.courtBreakdown.map((c) => (
                    <tr key={c.courtId} className="border-t border-border">
                      <td className="px-3.5 py-2.5 font-semibold text-foreground">{c.courtName}</td>
                      <td className="px-3.5 py-2.5 text-muted">{c.facilityName} · {c.sportName}</td>
                      <td className="whitespace-nowrap px-3.5 py-2.5 text-right">{c.occupiedSlots}/{c.totalSlots} ca</td>
                      <td className="whitespace-nowrap px-3.5 py-2.5 text-right">{c.peakOccupancyRate}%</td>
                      <td className="whitespace-nowrap px-3.5 py-2.5 text-right">
                        <Badge variant={c.occupancyRate >= 50 ? 'primary' : 'neutral'}>
                          {c.occupancyRate}%
                        </Badge>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </div>
      )}
    </div>
  );
}

type BreakdownRow = { key: string; label: string; value: number; count: number };

/** Biểu đồ cột ngang một màu (so sánh độ lớn) kèm bảng số liệu bên dưới. */
function BreakdownSection({ title, description, valueLabel, countLabel, rows }: {
  title: string;
  description: string;
  valueLabel: string;
  countLabel: string;
  rows: BreakdownRow[];
}) {
  const data = [...rows].sort((a, b) => b.value - a.value);
  const total = data.reduce((sum, row) => sum + row.value, 0);
  const hasData = data.some((row) => row.value > 0);
  return (
    <section className="min-w-0 space-y-3 rounded-card border border-border bg-surface-raised p-4 sm:p-5">
      <div>
        <h2 className="font-bold text-foreground">{title}</h2>
        <p className="text-xs text-muted">{description}</p>
      </div>
      {hasData && (
        <div className="w-full" style={{ height: data.length * 44 + 40 }} role="img" aria-label={`${title}: ${data.map((row) => `${row.label} ${formatVnd(row.value)}`).join(', ')}`}>
          <ResponsiveContainer width="100%" height="100%">
            <BarChart data={data} layout="vertical" margin={{ top: 4, right: 16, bottom: 4, left: 0 }} barCategoryGap={10}>
              <CartesianGrid horizontal={false} stroke="rgb(var(--color-border))" />
              <XAxis type="number" tickFormatter={compactVnd} tick={{ fontSize: 12, fill: 'rgb(var(--color-muted))' }} axisLine={false} tickLine={false} />
              <YAxis type="category" dataKey="label" width={104} tick={{ fontSize: 12, fill: 'rgb(var(--color-muted))' }} axisLine={false} tickLine={false} />
              <Tooltip
                cursor={{ fill: 'rgb(var(--color-border) / 0.4)' }}
                formatter={(value) => [formatVnd(Number(value)), valueLabel]}
                contentStyle={{ borderRadius: 8, fontSize: 12 }}
              />
              <Bar dataKey="value" name={valueLabel} fill="rgb(var(--color-primary))" radius={[0, 4, 4, 0]} maxBarSize={24} />
            </BarChart>
          </ResponsiveContainer>
        </div>
      )}
      <div className="scroll-x rounded-control border border-border">
        <table className="w-full min-w-[360px] text-xs">
          <thead className="bg-surface text-left uppercase text-muted">
            <tr>
              <th className="px-3.5 py-2.5">Hạng mục</th>
              <th className="px-3.5 py-2.5 text-right">{valueLabel}</th>
              <th className="px-3.5 py-2.5 text-right">Tỷ trọng</th>
              <th className="px-3.5 py-2.5 text-right">{countLabel}</th>
            </tr>
          </thead>
          <tbody>
            {data.length === 0 && <EmptyRow colSpan={4} />}
            {data.map((row) => (
              <tr key={row.key} className="border-t border-border">
                <td className="px-3.5 py-2.5 font-semibold text-foreground">{row.label}</td>
                <td className="whitespace-nowrap px-3.5 py-2.5 text-right font-semibold text-primary">{formatVnd(row.value)}</td>
                <td className="whitespace-nowrap px-3.5 py-2.5 text-right text-muted">{total > 0 ? `${((row.value / total) * 100).toLocaleString('vi-VN', { maximumFractionDigits: 1 })}%` : '—'}</td>
                <td className="whitespace-nowrap px-3.5 py-2.5 text-right">{row.count.toLocaleString('vi-VN')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}

function EmptyRow({ colSpan }: { colSpan: number }) {
  return (
    <tr>
      <td colSpan={colSpan} className="px-3.5 py-6 text-center text-muted">
        Không có dữ liệu trong khoảng thời gian đã chọn.
      </td>
    </tr>
  );
}
