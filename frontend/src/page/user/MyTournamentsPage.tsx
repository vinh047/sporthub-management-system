import TournamentBracketPanel from '../../components/tournament/TournamentBracketPanel';
import { useCallback, useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { CalendarDays, Crown, Trophy } from 'lucide-react';
import { tournamentApi } from '../../api/tournamentApi';
import type { TournamentDetailDto, TournamentTeamCancelQuote } from '../../api/tournamentApi';
import { getErrorMessage } from '../../api/errors';
import { Badge, Button, Dialog, Select } from '../../components/ui';
import { EmptyState, ErrorState, LoadingState, PageHeader } from '../../components/shared';
import { useAuthStore } from '../../store/authStore';
import { tournamentStatusLabels, tournamentTeamStatusLabels } from '../../utils/tournamentStatus';
import TournamentTeamPayment from './TournamentTeamPayment';

const formatDate = (date: string) => new Date(date).toLocaleDateString('vi-VN');

export default function MyTournamentsPage({ embedded = false }: { embedded?: boolean }) {
  const userId = useAuthStore((state) => state.user?.userId);
  const [tournaments, setTournaments] = useState<TournamentDetailDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [revision, setRevision] = useState(0);
  const [bracketId, setBracketId] = useState<number | null>(null);
  const [filter, setFilter] = useState('all');
  const [withdrawTarget, setWithdrawTarget] = useState<{ tournamentId: number; teamId: number; teamName: string } | null>(null);
  const [withdrawQuote, setWithdrawQuote] = useState<TournamentTeamCancelQuote | null>(null);
  const [withdrawLoading, setWithdrawLoading] = useState(false);
  const [withdrawError, setWithdrawError] = useState<string | null>(null);
  const [withdrawSubmitting, setWithdrawSubmitting] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [searchParams, setSearchParams] = useSearchParams();
  const paymentResult = searchParams.get('paymentResult');

  useEffect(() => {
    const controller = new AbortController();
    void tournamentApi.getMine(controller.signal).then((data) => {
      if (!controller.signal.aborted) setTournaments(data);
    }).catch((err) => {
      if (!controller.signal.aborted) setError(getErrorMessage(err));
    }).finally(() => {
      if (!controller.signal.aborted) setLoading(false);
    });
    return () => controller.abort();
  }, [revision, userId]);

  const refresh = () => {
    setError(null);
    setLoading(true);
    setRevision((value) => value + 1);
  };
  const updateTeamStatus = useCallback((teamId: number, status: string) => {
    setTournaments((previous) => previous.map((tournament) => ({
      ...tournament,
      teams: tournament.teams.map((team) => team.id === teamId ? { ...team, status } : team),
    })));
  }, []);
  const openWithdrawDialog = async (tournamentId: number, teamId: number, teamName: string) => {
    setWithdrawTarget({ tournamentId, teamId, teamName });
    setWithdrawQuote(null);
    setWithdrawError(null);
    setWithdrawLoading(true);
    try {
      const quote = await tournamentApi.getTeamCancelQuote(tournamentId, teamId);
      setWithdrawQuote(quote);
    } catch (err) {
      setWithdrawError(getErrorMessage(err));
    } finally {
      setWithdrawLoading(false);
    }
  };
  const confirmWithdraw = async () => {
    if (!withdrawTarget) return;
    setWithdrawSubmitting(true);
    setWithdrawError(null);
    try {
      const result = await tournamentApi.cancelTeam(withdrawTarget.tournamentId, withdrawTarget.teamId);
      const refundMessage = result.refundAmount > 0
        ? `Đã rút đội "${result.teamName}" và hoàn ${result.refundAmount.toLocaleString('vi-VN')} đ lệ phí (khấu trừ ${result.penaltyAmount.toLocaleString('vi-VN')} đ).`
        : `Đã rút đội "${result.teamName}". Lệ phí không được hoàn theo quy định.`;
      setNotice(refundMessage);
      setWithdrawTarget(null);
      setWithdrawQuote(null);
      refresh();
    } catch (err) {
      setWithdrawError(getErrorMessage(err));
    } finally {
      setWithdrawSubmitting(false);
    }
  };
  const visible = tournaments.filter((tournament) => filter === 'all'
    || (filter === 'Finished' ? tournament.status === 'Finished' : tournament.teams.some((team) => team.status === filter)));

  return (
    <div className="space-y-6">
      {embedded ? <div><h2 className="text-xl font-bold text-foreground">Giải đấu của tôi</h2><p className="mt-1 text-sm text-muted">Quản lý đội, hoàn tất lệ phí và theo dõi lịch thi đấu.</p></div> : <PageHeader title="Giải đấu của tôi" description="Theo dõi đội đã đăng ký, thanh toán lệ phí và lịch thi đấu của bạn."
        actions={<Link to="/player/tournaments" className="font-semibold text-primary underline underline-offset-4">Khám phá giải đấu</Link>} />}
      {paymentResult && (
        <div role="status" className="space-y-2 rounded-control border border-border bg-surface p-4 text-sm text-foreground">
          <p>{paymentResult === 'processing'
            ? 'Đã quay về từ VNPay. Hệ thống đang kiểm tra xác nhận thanh toán; đội được duyệt khi giao dịch thành công.'
            : paymentResult === 'failed'
              ? 'Giao dịch chưa thành công hoặc đã bị hủy. Kiểm tra trạng thái trước khi thanh toán lại.'
              : 'Không xác thực được kết quả trả về. Vui lòng kiểm tra trạng thái giao dịch của đội.'}</p>
          <Button variant="ghost" size="sm" onClick={() => {
            const next = new URLSearchParams(searchParams);
            ['paymentResult', 'tournamentId', 'teamId'].forEach((key) => next.delete(key));
            setSearchParams(next, { replace: true });
          }}>Đóng thông báo</Button>
        </div>
      )}
      {notice && (
        <div role="status" className="flex flex-wrap items-center justify-between gap-2 rounded-control border border-success/40 bg-success/10 p-4 text-sm text-foreground">
          <span>{notice}</span>
          <Button variant="ghost" size="sm" onClick={() => setNotice(null)}>Đóng</Button>
        </div>
      )}
      <div className="flex flex-wrap items-end justify-between gap-3">
        <Select label="Lọc giải đấu" value={filter} onChange={(event) => setFilter(event.target.value)}>
          <option value="all">Tất cả đã tham gia</option>
          <option value="Registered">Chờ thanh toán</option>
          <option value="Approved">Đã duyệt</option>
          <option value="Disqualified">Đã bị loại</option>
          <option value="Withdrawn">Đã rút khỏi giải</option>
          <option value="Expired">Hết hạn thanh toán</option>
          <option value="Finished">Đã kết thúc</option>
        </Select>
        <Button variant="outline" loading={loading} onClick={refresh}>Làm mới</Button>
      </div>
      {loading ? <LoadingState label="Đang tải giải đấu của bạn…" /> : error ? (
        <ErrorState message={error} action={<Button onClick={refresh}>Thử lại</Button>} />
      ) : visible.length === 0 ? (
        <EmptyState icon={Trophy} title={tournaments.length ? 'Không có giải đấu phù hợp bộ lọc' : 'Bạn chưa tham gia giải đấu nào'}
          description="Đăng ký đội hoặc tham gia cùng đội trưởng để theo dõi giải đấu tại đây." />
      ) : <div className="grid items-start gap-5 lg:grid-cols-2">{visible.map((tournament) => (
        <article key={tournament.id} className="space-y-4 rounded-card border border-border bg-surface-raised p-4 sm:p-6">
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div>
              <h2 className="break-words text-xl font-bold text-foreground">{tournament.name}</h2>
              <p className="mt-1 text-sm text-muted">{tournament.facilityName} · {tournament.sportName}</p>
              <p className="mt-2 flex items-center gap-2 text-sm text-muted"><CalendarDays size={16} aria-hidden="true" />
                {formatDate(tournament.startDate)} – {formatDate(tournament.endDate)}</p>
            </div>
            <Badge variant="info">{tournamentStatusLabels[tournament.status] ?? tournament.status}</Badge>
          </div>
          {tournament.teams.map((team) => {
            const captain = team.athletes.find((athlete) => athlete.isCaptain);
            const isCaptain = captain?.userId === userId;
            return (
              <section key={team.id} className="space-y-3 border-t border-border pt-4" aria-label={`Đội ${team.teamName}`}>
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <h3 className="min-w-0 break-words font-semibold text-foreground">{team.teamName}</h3>
                  <Badge variant={team.status === 'Approved' ? 'success' : team.status === 'Disqualified' ? 'error' : team.status === 'Withdrawn' || team.status === 'Expired' ? 'neutral' : 'warning'}>
                    {tournamentTeamStatusLabels[team.status] ?? team.status}
                  </Badge>
                </div>
                <p className="text-sm text-muted">Đăng ký ngày {formatDate(team.registrationDate)} · {isCaptain ? 'Bạn là đội trưởng' : 'Bạn là thành viên'}</p>
                <ul className="flex flex-wrap gap-x-6 gap-y-2 text-sm text-foreground">
                  {team.athletes.map((athlete) => <li key={athlete.id} className="flex items-center gap-2">
                    {athlete.isCaptain && <Crown size={16} aria-hidden="true" className="text-warning" />}
                    {athlete.fullName}{athlete.isCaptain ? ' · Đội trưởng' : ''}
                  </li>)}
                </ul>
                {isCaptain ? <TournamentTeamPayment tournament={tournament} team={team} onTeamStatusChange={updateTeamStatus} /> : (
                  <p className="text-sm text-muted">Lệ phí đội: {tournament.entryFee.toLocaleString('vi-VN')} đ. Đội trưởng {captain?.fullName ?? ''} phụ trách thanh toán.</p>
                )}
                {isCaptain && (team.status === 'Registered' || team.status === 'Approved')
                  && (tournament.status === 'OpenReg' || tournament.status === 'DrawCompleted')
                  && new Date(tournament.startDate).getTime() > Date.now() && (
                  <Button variant="ghost" size="sm" onClick={() => void openWithdrawDialog(tournament.id, team.id, team.teamName)}>
                    Rút đội khỏi giải
                  </Button>
                )}
              </section>
            );
          })}
          <Button variant="outline" onClick={() => setBracketId(tournament.id)}>Xem nhánh đấu trực tiếp</Button>
          <section className="space-y-2 border-t border-border pt-4" aria-label="Lịch thi đấu của đội">
            <h3 className="font-semibold text-foreground">Lịch thi đấu của đội</h3>
            {tournament.matches.length === 0 ? <p className="text-sm text-muted">Chưa có lịch thi đấu được công bố cho đội của bạn.</p> : (
              <ul className="space-y-3 text-sm text-foreground">
                {tournament.matches.map((match) => <li key={match.id}>
                  <p className="break-words font-medium">Vòng {match.roundNumber}: {match.team1Name ?? 'Chờ xác định'} – {match.team2Name ?? 'Chờ xác định'}</p>
                  <p className="text-muted">{match.scheduledStartTime ? new Date(match.scheduledStartTime).toLocaleString('vi-VN') : 'Chưa xếp giờ'} · {match.courtName ?? 'Chưa xếp sân'}</p>
                  {match.scoreSummary && <p>Kết quả: {match.scoreSummary}</p>}
                </li>)}
              </ul>
            )}
          </section>
        </article>
      ))}</div>}
      <Dialog open={bracketId !== null} title="Nhánh đấu trực tiếp" onOpenChange={(open) => { if (!open) setBracketId(null); }} size="xl">
        {bracketId !== null && <TournamentBracketPanel key={bracketId} tournamentId={bracketId} />}
      </Dialog>
      <Dialog
        open={withdrawTarget !== null}
        title={withdrawTarget ? `Rút đội "${withdrawTarget.teamName}" khỏi giải` : 'Rút đội khỏi giải'}
        onOpenChange={(open) => { if (!open && !withdrawSubmitting) { setWithdrawTarget(null); setWithdrawQuote(null); setWithdrawError(null); } }}
        size="lg"
      >
        {withdrawLoading ? <LoadingState label="Đang tính mức hoàn lệ phí…" /> : withdrawError ? (
          <div className="space-y-3">
            <p className="text-sm text-error">{withdrawError}</p>
            <Button variant="outline" size="sm" onClick={() => setWithdrawTarget(null)}>Đóng</Button>
          </div>
        ) : withdrawQuote ? (
          <div className="space-y-4 text-sm">
            <p className="text-muted">
              Còn {Math.max(withdrawQuote.daysUntilStart, 0)} ngày trước khi giải bắt đầu.
              Hoàn {withdrawQuote.refundPercent}% nếu rút trước ít nhất {withdrawQuote.fullRefundDays} ngày,
              hoàn 50% nếu rút trước ít nhất {withdrawQuote.halfRefundDays} ngày, sau mốc đó không hoàn.
            </p>
            <dl className="space-y-2 rounded-control border border-border bg-surface p-4">
              <div className="flex justify-between gap-4"><dt className="text-muted">Lệ phí giải đấu</dt><dd className="font-medium">{withdrawQuote.entryFee.toLocaleString('vi-VN')} đ</dd></div>
              {withdrawQuote.discountAmount > 0 && (
                <div className="flex justify-between gap-4"><dt className="text-muted">Giảm giá voucher{withdrawQuote.promoCode ? ` (${withdrawQuote.promoCode})` : ''}</dt><dd>-{withdrawQuote.discountAmount.toLocaleString('vi-VN')} đ</dd></div>
              )}
              <div className="flex justify-between gap-4"><dt className="text-muted">Đã thanh toán</dt><dd className="font-medium">{withdrawQuote.paidAmount.toLocaleString('vi-VN')} đ</dd></div>
              <div className="flex justify-between gap-4"><dt className="text-muted">Mức hoàn ({withdrawQuote.refundPercent}%)</dt><dd className="font-semibold text-success">{withdrawQuote.refundAmount.toLocaleString('vi-VN')} đ</dd></div>
              <div className="flex justify-between gap-4"><dt className="text-muted">Khấu trừ</dt><dd>{withdrawQuote.penaltyAmount.toLocaleString('vi-VN')} đ</dd></div>
            </dl>
            {withdrawQuote.voucherNotRefunded && (
              <p className="text-muted">Lệ phí đã được miễn phí hoàn toàn bằng voucher; voucher đã sử dụng sẽ không được hoàn lại.</p>
            )}
            {!withdrawQuote.canCancel ? (
              <p className="text-sm text-error">{withdrawQuote.cannotCancelReason}</p>
            ) : (
              <p className="text-muted">Sau khi rút, hệ thống sẽ thông báo số tiền hoàn (nếu có) vào hộp thư thông báo của bạn.</p>
            )}
            <div className="flex flex-wrap justify-end gap-2">
              <Button variant="outline" onClick={() => { setWithdrawTarget(null); setWithdrawQuote(null); }} disabled={withdrawSubmitting}>Hủy</Button>
              <Button variant="danger" loading={withdrawSubmitting} disabled={!withdrawQuote.canCancel} onClick={() => void confirmWithdraw()}>
                Xác nhận rút đội
              </Button>
            </div>
          </div>
        ) : null}
      </Dialog>
    </div>
  );
}
