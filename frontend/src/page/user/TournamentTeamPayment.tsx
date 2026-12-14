import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Badge, Button } from '../../components/ui';
import { useTournamentPayment } from '../../hooks/useTournamentPayment';
import type { TournamentDetailDto, TournamentTeamDto } from '../../api/tournamentApi';
import { promotionApi } from '../../api/promotionApi';
import type { EligibleVoucher } from '../../api/promotionApi';
import { getErrorMessage } from '../../api/errors';
import { utcMillis } from '../../utils/dateTime';

interface Props {
  tournament: TournamentDetailDto;
  team: TournamentTeamDto;
  onTeamStatusChange?: (teamId: number, status: string) => void;
}

export default function TournamentTeamPayment({ tournament, team, onTeamStatusChange }: Props) {
  const { payment, loading, paying, error, loaded, pay, refresh } = useTournamentPayment(tournament.id, team.id);
  const [vouchers, setVouchers] = useState<EligibleVoucher[]>([]);
  const [vouchersLoaded, setVouchersLoaded] = useState(false);
  const [selectedVoucherId, setSelectedVoucherId] = useState<number | null>(team.userVoucherId ?? null);
  const [voucherError, setVoucherError] = useState<string | null>(null);
  useEffect(() => {
    if (payment?.teamStatus && payment.teamStatus !== team.status)
      onTeamStatusChange?.(team.id, payment.teamStatus);
  }, [payment?.teamStatus, team.id, team.status, onTeamStatusChange]);
  useEffect(() => {
    if (tournament.entryFee <= 0 || payment?.paymentStatus === 'Pending' || payment?.paymentStatus === 'Confirmed') return;
    let active = true;
    setVouchersLoaded(false);
    promotionApi.getEligibleForAmount(tournament.entryFee)
      .then((options) => {
        if (!active) return;
        setVouchers(options);
        setSelectedVoucherId(team.userVoucherId ?? options[0]?.userVoucherId ?? null);
        setVoucherError(null);
      })
      .catch((requestError) => {
        if (active) setVoucherError(getErrorMessage(requestError));
      })
      .finally(() => { if (active) setVouchersLoaded(true); });
    return () => { active = false; };
  }, [tournament.entryFee, team.userVoucherId, payment?.paymentStatus]);
  const status = payment?.paymentStatus;
  const confirmed = status === 'Confirmed';
  const pending = status === 'Pending';
  const free = (tournament.entryFee === 0 || payment?.paidByVoucher === true) && (!payment || payment.paidByVoucher);
  const eligible = ['OpenReg', 'DrawCompleted', 'InProgress'].includes(tournament.status)
    && team.status !== 'Disqualified' && team.status !== 'Withdrawn' && team.status !== 'Expired';
  const payable = !status || status === 'Pending' || status === 'Failed';
  // Voucher tốt nhất được chọn sẵn (giống Social); nếu người dùng bỏ chọn thì backend vẫn tự áp voucher tốt nhất.
  const selectedVoucher = vouchers.find((voucher) => voucher.userVoucherId === selectedVoucherId) ?? null;
  const previewDiscount = selectedVoucher?.discountAmount ?? (team.discountAmount ?? 0);
  const displayedAmount = payment?.amount ?? Math.max(0, tournament.entryFee - previewDiscount);

  return (
    <section aria-label={`Lệ phí đội ${team.teamName}`} className="mt-3 space-y-3 border-t border-border pt-3 text-sm text-foreground">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span className="font-semibold">Lệ phí cần thanh toán: {displayedAmount.toLocaleString('vi-VN')} đ</span>
        <span role="status" aria-live="polite">
          {loading ? 'Đang kiểm tra thanh toán…' : loaded && (
            <Badge variant={confirmed || free ? 'success' : status === 'Failed' ? 'error' : 'warning'}>
              {payment?.paidByVoucher ? 'Đã thanh toán bằng voucher' : confirmed ? 'Đã thanh toán' : free ? 'Miễn phí' : pending ? 'Chờ xác nhận' : status === 'Failed' ? 'Thanh toán thất bại' : status === 'Refunded' ? 'Đã hoàn tiền' : status ? 'Cần kiểm tra giao dịch' : 'Chưa thanh toán'}
            </Badge>
          )}
        </span>
      </div>
      {(team.discountAmount ?? 0) > 0 && !payment?.paidByVoucher && (
        <p className="text-green-700">
          Đã áp dụng voucher: giảm {(team.discountAmount ?? 0).toLocaleString('vi-VN')} đ
        </p>
      )}
      {eligible && payable && !pending && !team.userVoucherId && selectedVoucher && (
        <p className="text-green-700">
          Đã tự động áp dụng voucher <strong>{selectedVoucher.promoCode}</strong>: giảm {selectedVoucher.discountAmount.toLocaleString('vi-VN')} đ
          {' '}· còn thanh toán {(tournament.entryFee - selectedVoucher.discountAmount).toLocaleString('vi-VN')} đ
        </p>
      )}
      {eligible && team.status === 'Registered' && team.holdExpiresAt && (
        <p className="rounded-control bg-amber-50 p-2 text-xs text-amber-900">
          Suất đăng ký được giữ đến <strong>{new Date(utcMillis(team.holdExpiresAt)).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit', timeZone: 'Asia/Ho_Chi_Minh' })}</strong>.
          Quá hạn chưa thanh toán, hệ thống sẽ tự động hủy đăng ký và nhả suất cho đội khác.
        </p>
      )}
      {team.status === 'Expired' && (
        <p role="alert" className="rounded-control bg-red-50 p-2 text-xs text-red-700">
          Đăng ký đã hết hạn thanh toán và tự động hủy. Bạn có thể đăng ký lại nếu giải còn nhận đội.
        </p>
      )}
      {pending && <p className="text-muted">Hệ thống đang chờ xác nhận thanh toán. Nếu đã trả tiền, hãy kiểm tra trạng thái; nếu chưa, bạn có thể tiếp tục giao dịch còn hạn. Giao dịch hết hạn cần được đối soát.</p>}
      {error && <p role="alert" className="text-error">{error}</p>}
      {voucherError && <p role="alert" className="text-error">Không thể tải voucher: {voucherError}</p>}
      {eligible && payable && !pending && tournament.entryFee > 0 && vouchersLoaded && vouchers.length === 0 && !team.userVoucherId && (
        <p className="text-xs text-muted">
          Bạn chưa có voucher phù hợp cho lệ phí giải này.{' '}
          <Link to="/player/vouchers" className="font-semibold text-primary underline">Nhận voucher</Link>
        </p>
      )}
      {eligible && payable && !pending && tournament.entryFee > 0 && (vouchers.length > 0 || team.userVoucherId) && (
        <label className="block space-y-1">
          <span className="font-medium">Voucher lệ phí (tự động chọn mức giảm tốt nhất)</span>
          <select
            className="min-h-10 w-full rounded-control border border-border bg-surface px-3 py-2"
            value={selectedVoucherId ?? ''}
            onChange={(event) => setSelectedVoucherId(Number(event.target.value) || null)}
            disabled={paying}
          >
            <option value="">Tự động chọn voucher có lợi nhất</option>
            {team.userVoucherId && (
              <option value={team.userVoucherId}>Voucher đang áp dụng — giảm {(team.discountAmount ?? 0).toLocaleString('vi-VN')} đ</option>
            )}
            {vouchers.map((voucher) => (
              <option key={voucher.userVoucherId} value={voucher.userVoucherId}>
                {voucher.promoCode} — giảm {voucher.discountAmount.toLocaleString('vi-VN')} đ
              </option>
            ))}
          </select>
          <span className="block text-xs text-muted">
            Còn thanh toán sau voucher: {Math.max(0, tournament.entryFee - previewDiscount).toLocaleString('vi-VN')} đ
          </span>
        </label>
      )}
      {!eligible && !confirmed && !free && <p className="text-muted">Đã đóng thanh toán hoặc đội không còn đủ điều kiện. Vui lòng liên hệ ban tổ chức nếu cần hỗ trợ.</p>}
      <div className="flex flex-wrap gap-2">
        {eligible && !free && payable && (
          <Button type="button" size="sm" className="min-h-10" loading={paying} disabled={loading || !loaded} onClick={() => void pay(selectedVoucherId)}>
            {paying ? 'Đang chuyển đến VNPay…' : pending ? 'Tiếp tục với VNPay' : status === 'Failed' ? 'Thanh toán lại qua VNPay' : 'Thanh toán qua VNPay'}
          </Button>
        )}
        {!free && <Button type="button" size="sm" variant="outline" className="min-h-10" loading={loading} disabled={paying} onClick={refresh}>Kiểm tra trạng thái</Button>}
      </div>
    </section>
  );
}
