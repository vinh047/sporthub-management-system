import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import { useAuthStore } from '../../store/authStore';
import { socialError } from '../../api/socialApi';
import type { SocialSession } from '../../api/socialApi';
import { socialTicketApi } from '../../api/socialTicketApi';
import { promotionApi } from '../../api/promotionApi';
import type { EligibleVoucher } from '../../api/promotionApi';
import { ErrorPanel, inputClass, money, primaryClass } from './SocialShared';

export default function SocialReservePanel({session, canReserve}: {session: SocialSession; canReserve: boolean}) {
  const user = useAuthStore(s => s.user);
  const authenticated = useAuthStore(s => s.isAuthenticated);
  const navigate = useNavigate();
  const location = useLocation();
  const [vouchers, setVouchers] = useState<EligibleVoucher[]>([]);
  const [vouchersLoaded, setVouchersLoaded] = useState(false);
  const [voucherId, setVoucherId] = useState<number | null>(null);
  const [paymentMethodId, setPaymentMethodId] = useState<number | null>(null);
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [version, setVersion] = useState(0);
  const lock = useRef(false);
  const player = authenticated && user?.role === 'PLAYER';
  const paid = session.feePerSlot > 0;
  const bestVoucher = vouchers.find(voucher => voucher.userVoucherId === voucherId) ?? vouchers[0];
  const requiresPayment = paid && (bestVoucher?.finalAmount ?? session.feePerSlot) > 0;
  useEffect(() => {
    if (!player || !requiresPayment || !canReserve) return;
    const ac = new AbortController();
    setLoading(true); setError(''); setPaymentMethodId(null);
    socialTicketApi.methods(ac.signal).then(methods => {
      if (!ac.signal.aborted)
        setPaymentMethodId(methods.find(method => method.methodCode === 'VNPAY')?.id ?? null);
    })
      .catch(e => {if (!ac.signal.aborted) setError(socialError(e));})
      .finally(() => {if (!ac.signal.aborted) setLoading(false);});
    return () => ac.abort();
  }, [player, requiresPayment, canReserve, version, session.id]);
  useEffect(() => {
    if (!player || !paid || !canReserve) return;
    let active = true;
    setVouchersLoaded(false);
    promotionApi.getEligibleForAmount(session.feePerSlot)
      .then(options => {
        if (!active) return;
        setVouchers(options);
        setVoucherId(options[0]?.userVoucherId ?? null);
      })
      .catch(error => {
        if (active) toast.error(`Không thể tải voucher: ${socialError(error)}`);
      })
      .finally(() => { if (active) setVouchersLoaded(true); });
    return () => { active = false; };
  }, [player, paid, canReserve, session.id, session.feePerSlot]);
  async function reserve() {
    if (lock.current || !player || !canReserve || (requiresPayment && paymentMethodId === null)) return;
    if (!window.confirm(requiresPayment
      ? `Giữ 1 slot với số tiền ${money(bestVoucher?.finalAmount ?? session.feePerSlot)} trong 10 phút?`
      : paid ? 'Áp dụng voucher và đăng ký 1 slot miễn phí?' : 'Xác nhận đăng ký 1 slot miễn phí?')) return;
    lock.current = true; setBusy(true); setError('');
    try { await socialTicketApi.reserve(session.id, requiresPayment ? paymentMethodId : null, voucherId); navigate('/player/social-tickets'); }
    catch(e) { setError(socialError(e)); }
    finally {lock.current = false; setBusy(false);}
  }
  if (!canReserve) return <p className="text-sm text-gray-500">Buổi chơi đã hết slot hoặc không còn mở đăng ký.</p>;
  if (!authenticated) return <button type="button" onClick={() => {
    toast.error('Vui lòng đăng nhập để đăng ký buổi Social.');
    navigate('/login', { state: { from: location } });
  }} className={`${primaryClass} w-full`}>Đăng nhập để đăng ký</button>;
  if (!player) return <p className="text-sm text-gray-500">Chỉ tài khoản người chơi được đăng ký vé.</p>;
  return <div className="space-y-3">
    <p className="text-xs text-gray-600">Cần từ 60 điểm uy tín để đăng ký. Hệ thống cũng kiểm tra số slot và lịch trùng. Điểm trình độ chỉ phục vụ giải đấu, không giới hạn người tham gia Social.</p>
    {error && <ErrorPanel message={error} retry={paid ? () => setVersion(v=>v+1) : undefined} />}
    {paid && vouchers.length > 0 && <label className="block text-sm font-medium">Voucher (tự chọn mức giảm tốt nhất)
      <select className={inputClass} value={voucherId ?? ''} onChange={e=>setVoucherId(Number(e.target.value) || null)} disabled={busy}>
        {vouchers.map(voucher=><option key={voucher.userVoucherId} value={voucher.userVoucherId}>{voucher.promoCode} — giảm {money(voucher.discountAmount)}</option>)}
      </select>
      <span className="mt-1 block text-xs text-gray-500">Còn thanh toán: {money(bestVoucher?.finalAmount ?? session.feePerSlot)}</span>
    </label>}
    {paid && vouchersLoaded && vouchers.length === 0 && (
      <p className="text-xs text-gray-500">
        Bạn chưa có voucher phù hợp cho vé này.{' '}
        <Link to="/player/vouchers" className="font-semibold text-red-700 underline">Nhận voucher</Link>
      </p>
    )}
    {requiresPayment && <div className="rounded-lg border border-gray-200 bg-gray-50 p-3 text-sm">
      <p className="font-semibold">Thanh toán qua VNPay sandbox</p>
      <p className="mt-1 text-xs text-gray-500">Slot được giữ tối đa 10 phút sau khi đăng ký.</p>
      {!loading && paymentMethodId === null && <p role="alert" className="mt-2 text-red-700">VNPay hiện chưa khả dụng.</p>}
    </div>}
    <button type="button" disabled={busy || (requiresPayment && (loading || paymentMethodId === null))} onClick={()=>void reserve()} className={`${primaryClass} w-full`}>{busy?'Đang xử lý...':requiresPayment?'Giữ slot':'Đăng ký miễn phí'}</button>
    <Link to="/player/social-tickets" className="flex min-h-10 items-center justify-center text-sm font-semibold text-red-700">Xem vé của tôi</Link>
  </div>;
}
