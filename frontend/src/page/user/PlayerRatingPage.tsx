import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { playerRatingApi, type PlayerRatingDashboard } from '../../api/playerRatingApi';
import { getErrorMessage } from '../../api/errors';
import { ErrorState, LoadingState } from '../../components/shared';

const dateText = (value: string) => new Date(value).toLocaleString('vi-VN');
export default function PlayerRatingPage() {
  const [data, setData] = useState<PlayerRatingDashboard | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [retry, setRetry] = useState(0);
  useEffect(() => {
    const controller = new AbortController();
    setLoading(true); setError('');
    playerRatingApi.mine(controller.signal)
      .then(setData)
      .catch((err: unknown) => {
        if (!controller.signal.aborted) setError(getErrorMessage(err, 'Không thể tải lịch sử điểm.'));
      })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [retry]);
  return (
    <section className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div><h1 className="text-2xl font-bold text-gray-900">Trình độ & uy tín</h1>
          <p className="text-sm text-gray-600">Điểm trình độ, điểm uy tín và lịch sử thay đổi của bạn.</p></div>
        <Link to="/player/social" className="inline-flex min-h-10 items-center text-red-700 hover:underline">Xem buổi Social</Link>
      </div>
      {loading && <LoadingState label="Đang tải hồ sơ..." />}
      {error && !loading && <ErrorState message={error}
        action={<button type="button" onClick={() => setRetry(n => n + 1)} className="min-h-10 font-semibold underline">Thử lại</button>} />}
      {!loading && !error && data && <>
        <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
          {[
            ['Điểm trình độ', data.numericSkillRating.toFixed(2) + ' / 5.00'],
            ['Cấp độ', data.skillLevel],
            ['Điểm uy tín', String(data.reputationScore) + ' / 100'],
            ['Trận / Vắng mặt', `${data.totalMatchesPlayed} / ${data.totalNoShows}`],
          ].map(([label, value]) => <div key={label} className="rounded-xl border border-gray-200 bg-white p-4 shadow-sm">
            <p className="text-sm text-gray-500">{label}</p><p className="mt-2 break-words text-lg font-bold text-red-700 sm:text-xl">{value}</p></div>)}
        </div>
        <div className="grid gap-6 lg:grid-cols-2">
          <section className="min-w-0 rounded-xl border border-gray-200 bg-white p-4 sm:p-5">
            <h2 className="mb-4 text-lg font-semibold">Lịch sử trình độ</h2>
            {data.skillHistory.length === 0 ? <p className="text-gray-500">Chưa có trận đấu nào được tính điểm.</p> :
              <ul className="divide-y divide-gray-100">{data.skillHistory.map(row => <li key={row.id} className="py-3 text-sm">
                <div className="flex justify-between gap-2"><span className="font-medium">{row.oldRating.toFixed(2)} → {row.newRating.toFixed(2)}</span>
                  <span className={row.delta >= 0 ? 'text-green-700' : 'text-red-700'}>{row.delta > 0 ? '+' : ''}{row.delta.toFixed(2)}</span></div>
                <p className="break-words text-gray-600">{row.changeReason}</p><p className="text-xs text-gray-500">{dateText(row.createdAt)}</p>
              </li>)}</ul>}
          </section>
          <section className="min-w-0 rounded-xl border border-gray-200 bg-white p-4 sm:p-5">
            <h2 className="mb-4 text-lg font-semibold">Lịch sử uy tín</h2>
            {data.reputationHistory.length === 0 ? <p className="text-gray-500">Chưa có thay đổi điểm uy tín.</p> :
              <ul className="divide-y divide-gray-100">{data.reputationHistory.map(row => <li key={row.id} className="py-3 text-sm">
                <div className="flex justify-between gap-2"><span className="min-w-0 break-words text-gray-700">{row.reason}</span>
                  <span className={row.scoreDelta >= 0 ? 'text-green-700' : 'text-red-700'}>{row.scoreDelta > 0 ? '+' : ''}{row.scoreDelta}</span></div>
                <p className="text-xs text-gray-500">{dateText(row.createdAt)}</p>
              </li>)}</ul>}
          </section>
        </div>
      </>}
    </section>
  );
}
