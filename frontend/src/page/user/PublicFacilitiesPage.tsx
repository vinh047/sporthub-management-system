import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { Building2, CalendarDays, Clock3, MapPin, Phone } from 'lucide-react';
import toast from 'react-hot-toast';
import { getErrorMessage } from '../../api/errors';
import { facilityApi } from '../../api/facilityApi';
import type { CourtAvailability, Facility, FacilityDetail, SlotAvailability, Sport } from '../../api/facilityModels';
import { PublicSiteFooter, PublicSiteHeader } from '../../components/PublicSiteChrome';

const today = () => new Date().toLocaleDateString('sv-SE');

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

  useEffect(() => {
    let active = true;
    void Promise.all([facilityApi.getFacilities(), facilityApi.getSports()])
      .then(([facilityRows, sportRows]) => {
        if (!active) return;
        setFacilities(facilityRows);
        setSports(sportRows);
        setFacilityId(facilityRows[0] ? String(facilityRows[0].id) : '');
        setSportId(sportRows[0] ? String(sportRows[0].id) : '');
      })
      .catch((error: unknown) => toast.error(getErrorMessage(error)))
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);

  useEffect(() => {
    if (!facilityId) return;

    let active = true;
    void facilityApi.getFacility(Number(facilityId))
      .then((value) => { if (active) setDetail(value); })
      .catch((error: unknown) => toast.error(getErrorMessage(error)));
    return () => { active = false; };
  }, [facilityId]);

  useEffect(() => {
    if (!facilityId || !sportId) return;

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

  const availabilityKey = `${facilityId}:${sportId}:${playDate}`;
  const courts = availabilityResult?.key === availabilityKey ? availabilityResult.courts : [];
  const loadingPrices = Boolean(facilityId && sportId) && availabilityResult?.key !== availabilityKey;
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
      <main className="mx-auto max-w-6xl space-y-8 px-4 py-10">
        <header>
          <p className="text-sm font-semibold text-primary">Thông tin công khai</p>
          <h1 className="mt-1 text-3xl font-bold">Cơ sở và bảng giá</h1>
          <p className="mt-2 text-muted">Xem thông tin cơ sở, các sân đang hoạt động và giá theo ngày chơi đã chọn.</p>
        </header>

        {loading ? (
          <p className="rounded-2xl border border-border bg-white p-6 text-sm text-muted">Đang tải danh sách cơ sở...</p>
        ) : facilities.length === 0 ? (
          <p className="rounded-2xl border border-border bg-white p-6 text-sm text-muted">Chưa có cơ sở đang hoạt động.</p>
        ) : (
          <>
            <section className="grid gap-6 lg:grid-cols-[minmax(0,0.8fr)_minmax(0,1.2fr)]">
              <div className="space-y-4 rounded-2xl border border-border bg-white p-6 shadow-sm">
                <label className="block space-y-1.5">
                  <span className="text-sm font-medium">Chọn cơ sở</span>
                  <select value={facilityId} onChange={(event) => setFacilityId(event.target.value)} className="w-full rounded-xl border border-border bg-white px-3 py-2.5">
                    {facilities.map((facility) => <option key={facility.id} value={facility.id}>{facility.name}</option>)}
                  </select>
                </label>
                {facilityDetail && (
                  <div className="space-y-3 border-t border-border pt-4">
                    <h2 className="flex items-center gap-2 text-xl font-semibold"><Building2 size={19} className="text-primary" />{facilityDetail.name}</h2>
                    <p className="flex items-start gap-2 text-sm text-muted"><MapPin size={16} className="mt-0.5 shrink-0" />{facilityDetail.address}</p>
                    <p className="flex items-center gap-2 text-sm text-muted"><Phone size={16} />{facilityDetail.hotline}</p>
                    <p className="flex items-center gap-2 text-sm text-muted"><Clock3 size={16} />{facilityDetail.openTime.slice(0, 5)}–{facilityDetail.closeTime.slice(0, 5)} hằng ngày</p>
                    <div className="space-y-3 pt-2">
                      <h3 className="font-semibold">Sân đang hoạt động</h3>
                      {courtsBySport.length === 0 ? <p className="text-sm text-muted">Chưa có sân hoạt động.</p> : courtsBySport.map((group) => (
                        <div key={group.sportName} className="rounded-xl bg-gray-50 p-3">
                          <p className="text-sm font-semibold">{group.sportName}</p>
                          <p className="mt-1 text-sm text-muted">{group.names.join(' · ')}</p>
                        </div>
                      ))}
                    </div>
                  </div>
                )}
              </div>

              <section className="rounded-2xl border border-border bg-white p-6 shadow-sm">
                <div className="mb-5">
                  <p className="text-sm font-semibold text-primary">Giá theo ngày và bộ môn</p>
                  <h2 className="mt-1 text-xl font-semibold">Bảng giá tham khảo</h2>
                </div>
                <div className="grid gap-3 sm:grid-cols-2">
                  <label className="block space-y-1.5">
                    <span className="text-sm font-medium">Bộ môn</span>
                    <select value={sportId} onChange={(event) => setSportId(event.target.value)} className="w-full rounded-xl border border-border bg-white px-3 py-2.5">
                      {sports.map((sport) => <option key={sport.id} value={sport.id}>{sport.sportName}</option>)}
                    </select>
                  </label>
                  <label className="block space-y-1.5">
                    <span className="text-sm font-medium">Ngày chơi</span>
                    <span className="flex items-center gap-2 rounded-xl border border-border px-3">
                      <CalendarDays size={16} className="text-muted" />
                      <input type="date" min={today()} value={playDate} onChange={(event) => setPlayDate(event.target.value)} className="w-full bg-transparent py-2.5 outline-none" />
                    </span>
                  </label>
                </div>

                <p className="mt-4 text-xs text-muted">
                  {selectedFacility?.name} · {selectedSport?.sportName} · {playDate}
                </p>
                {loadingPrices ? <p className="py-8 text-center text-sm text-muted">Đang tải giá...</p> : prices.length === 0 ? (
                  <p className="py-8 text-center text-sm text-muted">Không có sân hoặc khung giờ cho lựa chọn này.</p>
                ) : (
                  <div className="mt-3 overflow-x-auto rounded-xl border border-border">
                    <table className="w-full min-w-[420px] text-left text-sm">
                      <thead className="bg-gray-50 text-xs uppercase text-muted">
                        <tr><th className="px-4 py-3">Khung giờ</th><th className="px-4 py-3">Loại giờ</th><th className="px-4 py-3 text-right">Giá/slot</th></tr>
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
                <Link to="/player/booking" className="mt-5 inline-flex rounded-xl bg-primary px-4 py-2.5 text-sm font-semibold text-white">Đặt sân</Link>
              </section>
            </section>
          </>
        )}
      </main>
      <PublicSiteFooter />
    </div>
  );
}
