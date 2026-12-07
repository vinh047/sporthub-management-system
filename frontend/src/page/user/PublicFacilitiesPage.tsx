import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { Building2, CalendarDays, Clock3, MapPin, Phone } from 'lucide-react';
import toast from 'react-hot-toast';
import { getErrorMessage } from '../../api/errors';
import { facilityApi } from '../../api/facilityApi';
import type { CourtAvailability, Facility, FacilityDetail, SlotAvailability, Sport } from '../../api/facilityModels';
import { PublicSiteFooter, PublicSiteHeader } from '../../components/PublicSiteChrome';
import { EmptyState, ErrorState, LoadingState } from '../../components/shared';
import { todayIso as today } from '../../utils/validation';

export default function PublicFacilitiesPage() {
  const [facilities, setFacilities] = useState<Facility[]>([]);
  const [sports, setSports] = useState<Sport[]>([]);
  const [facilityId, setFacilityId] = useState('');
  const [sportId, setSportId] = useState('');
  const [playDate, setPlayDate] = useState(today);
  const [detail, setDetail] = useState<FacilityDetail | null>(null);
  const [availabilityResult, setAvailabilityResult] = useState<{
    key: string;
    courts: CourtAvailability[];
  } | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  useEffect(() => {
    let active = true;
    setLoading(true);
    setLoadError(null);
    void Promise.all([facilityApi.getFacilities(), facilityApi.getSports()])
      .then(([facilityRows, sportRows]) => {
        if (!active) return;
        setFacilities(facilityRows);
        setSports(sportRows);
        setFacilityId(facilityRows[0] ? String(facilityRows[0].id) : '');
        setSportId(sportRows[0] ? String(sportRows[0].id) : '');
      })
      .catch((error: unknown) => { if (active) setLoadError(getErrorMessage(error)); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [reloadKey]);

  useEffect(() => {
    if (!facilityId) return;

    let active = true;
    void facilityApi.getFacility(Number(facilityId))
      .then((value) => { if (active) setDetail(value); })
      .catch((error: unknown) => toast.error(getErrorMessage(error)));
    return () => { active = false; };
  }, [facilityId]);

  useEffect(() => {
    if (!facilityId || !sportId || !playDate || playDate < today()) return;

    let active = true;
    const key = `${facilityId}:${sportId}:${playDate}`;
    void facilityApi.getAvailability(Number(facilityId), Number(sportId), playDate)
      .then((rows) => { if (active) setAvailabilityResult({ key, courts: rows }); })
      .catch((error: unknown) => {
        if (active) {
          setAvailabilityResult({ key, courts: [] });
          toast.error(getErrorMessage(error));
        }
      });
    return () => { active = false; };
  }, [facilityId, playDate, sportId]);

  const dateError = !playDate ? 'Vui lòng chọn ngày chơi.' : playDate < today() ? 'Không thể xem giá cho ngày đã qua.' : undefined;
  const availabilityKey = `${facilityId}:${sportId}:${playDate}`;
  const courts = availabilityResult?.key === availabilityKey ? availabilityResult.courts : [];
  const loadingPrices = !dateError && Boolean(facilityId && sportId) && availabilityResult?.key !== availabilityKey;
  const facilityDetail = detail?.id === Number(facilityId) ? detail : null;
  const selectedFacility = facilities.find((facility) => String(facility.id) === facilityId);
  const selectedSport = sports.find((sport) => String(sport.id) === sportId);
  const prices: SlotAvailability[] = courts[0]?.slots ?? [];
  const courtsBySport = useMemo(() => {
    const activeCourts = facilityDetail?.courts.filter((court) => court.isActive) ?? [];
    return [...new Set(activeCourts.map((court) => court.sportName))].map((sportName) => ({
      sportName,
      names: activeCourts.filter((court) => court.sportName === sportName).map((court) => court.courtName),
    }));
  }, [facilityDetail]);

  return (
    <div className="min-h-screen bg-background text-text">
      <PublicSiteHeader />
      <main className="mx-auto max-w-6xl space-y-8 px-4 py-8 sm:py-10">
        <header>
          <p className="text-sm font-semibold text-primary">Thông tin công khai</p>
          <h1 className="mt-1 text-2xl font-bold sm:text-3xl">Cơ sở và bảng giá</h1>
          <p className="mt-2 text-muted">Xem thông tin cơ sở, các sân đang hoạt động và giá theo ngày chơi đã chọn.</p>
        </header>
        {facilityId && sportId && (
          <div className="-mt-4 flex justify-end">
            <Link
              to={`/player/booking?facilityId=${facilityId}&sportId=${sportId}&date=${playDate}`}
              className="inline-flex min-h-11 items-center rounded-xl bg-primary px-5 py-3 text-sm font-semibold text-white hover:bg-primary-hover hover:text-white"
            >
              Đặt sân ngay
            </Link>
          </div>
        )}

        {loading ? (
          <LoadingState label="Đang tải danh sách cơ sở..." />
        ) : loadError ? (
          <ErrorState
            message={loadError}
            action={<button type="button" onClick={() => setReloadKey((k) => k + 1)} className="min-h-10 rounded-xl border border-error/40 bg-white px-4 text-sm font-semibold">Thử lại</button>}
          />
        ) : facilities.length === 0 ? (
          <EmptyState icon={Building2} title="Chưa có cơ sở đang hoạt động" description="Vui lòng quay lại sau." />
        ) : (
          <>
            <section className="grid gap-6 lg:grid-cols-[minmax(0,0.8fr)_minmax(0,1.2fr)]">
              <div className="min-w-0 space-y-4 rounded-2xl border border-border bg-white p-4 shadow-sm sm:p-6">
                <label className="block space-y-1.5">
                  <span className="text-sm font-medium">Chọn cơ sở</span>
                  <select value={facilityId} onChange={(event) => setFacilityId(event.target.value)} className="min-h-11 w-full rounded-xl border border-border bg-white px-3 py-2.5 text-base">
                    {facilities.map((facility) => <option key={facility.id} value={facility.id}>{facility.name}</option>)}
                  </select>
                </label>
                {facilityDetail && (
                  <div className="space-y-3 border-t border-border pt-4">
                    <h2 className="flex items-start gap-2 break-words text-xl font-semibold"><Building2 size={19} className="mt-1 shrink-0 text-primary" /><span className="min-w-0">{facilityDetail.name}</span></h2>
                    <p className="flex items-start gap-2 break-words text-sm text-muted"><MapPin size={16} className="mt-0.5 shrink-0" /><span className="min-w-0">{facilityDetail.address}</span></p>
                    <p className="flex items-center gap-2 text-sm text-muted"><Phone size={16} className="shrink-0" /><a href={`tel:${facilityDetail.hotline}`} className="text-muted hover:text-primary">{facilityDetail.hotline}</a></p>
                    <p className="flex items-center gap-2 text-sm text-muted"><Clock3 size={16} className="shrink-0" />{facilityDetail.openTime.slice(0, 5)}–{facilityDetail.closeTime.slice(0, 5)} hằng ngày</p>
                    <div className="space-y-3 pt-2">
                      <h3 className="font-semibold">Sân đang hoạt động</h3>
                      {courtsBySport.length === 0 ? <p className="text-sm text-muted">Chưa có sân hoạt động.</p> : courtsBySport.map((group) => (
                        <div key={group.sportName} className="rounded-xl bg-gray-50 p-3">
                          <p className="text-sm font-semibold">{group.sportName}</p>
                          <p className="mt-1 break-words text-sm text-muted">{group.names.join(' · ')}</p>
                        </div>
                      ))}
                    </div>
                  </div>
                )}
              </div>

              <section className="min-w-0 rounded-2xl border border-border bg-white p-4 shadow-sm sm:p-6">
                <div className="mb-5">
                  <p className="text-sm font-semibold text-primary">Giá theo ngày và bộ môn</p>
                  <h2 className="mt-1 text-xl font-semibold">Bảng giá tham khảo</h2>
                </div>
                <div className="grid gap-3 sm:grid-cols-2">
                  <label className="block space-y-1.5">
                    <span className="text-sm font-medium">Bộ môn</span>
                    <select value={sportId} onChange={(event) => setSportId(event.target.value)} className="min-h-11 w-full rounded-xl border border-border bg-white px-3 py-2.5 text-base">
                      {sports.map((sport) => <option key={sport.id} value={sport.id}>{sport.sportName}</option>)}
                    </select>
                  </label>
                  <label className="block space-y-1.5">
                    <span className="text-sm font-medium">Ngày chơi</span>
                    <span className={`flex min-h-11 items-center gap-2 rounded-xl border px-3 ${dateError ? 'border-error' : 'border-border'}`}>
                      <CalendarDays size={16} className="shrink-0 text-muted" aria-hidden="true" />
                      <input type="date" min={today()} value={playDate} onChange={(event) => setPlayDate(event.target.value)} aria-invalid={dateError ? true : undefined} className="min-w-0 w-full bg-transparent py-2.5 text-base outline-none" />
                    </span>
                    {dateError && <span role="alert" className="block text-sm text-error">{dateError}</span>}
                  </label>
                </div>

                <p className="mt-4 break-words text-xs text-muted">
                  {selectedFacility?.name} · {selectedSport?.sportName} · {playDate}
                </p>
                {dateError ? null : loadingPrices ? <LoadingState label="Đang tải giá..." /> : prices.length === 0 ? (
                  <p className="py-8 text-center text-sm text-muted">Không có sân hoặc khung giờ cho lựa chọn này.</p>
                ) : (
                  <div className="scroll-x mt-3 rounded-xl border border-border">
                    <table className="w-full min-w-[320px] text-left text-sm">
                      <thead className="bg-gray-50 text-xs uppercase text-muted">
                        <tr><th className="px-4 py-3">Khung giờ</th><th className="px-4 py-3">Loại giờ</th><th className="px-4 py-3 text-right">Giá/khung giờ</th></tr>
                      </thead>
                      <tbody className="divide-y divide-border">
                        {prices.map((slot) => (
                          <tr key={slot.timeSlotId}>
                            <td className="px-4 py-3 font-medium">{slot.startTime.slice(0, 5)}–{slot.endTime.slice(0, 5)}</td>
                            <td className="px-4 py-3 text-muted">{slot.isPeakHour ? 'Cao điểm' : 'Giờ thường'}</td>
                            <td className="px-4 py-3 text-right font-semibold">{slot.price.toLocaleString('vi-VN')} đ</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
                <p className="mt-3 text-xs text-muted">Giá cuối tuần đã bao gồm phụ thu theo cấu hình. Giá được lấy từ sân đầu tiên của cơ sở/bộ môn, cùng chính sách giá áp dụng cho ngày đã chọn.</p>
              </section>
            </section>
          </>
        )}
      </main>
      <PublicSiteFooter />
    </div>
  );
}
