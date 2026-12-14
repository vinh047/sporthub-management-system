import { useEffect, useRef, useState } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { socialError } from '../../api/socialApi';
import { socialTicketApi, ticketStatus } from '../../api/socialTicketApi';
import type { CancellationQuote, SocialTicket } from '../../api/socialTicketApi';
import { ErrorPanel, money, primaryClass, secondaryClass } from '../../components/social/SocialShared';
import { EmptyState, LoadingState } from '../../components/shared';
import { utcMillis } from '../../utils/dateTime';

function remaining(t: SocialTicket, now: number) {
  return t.holdExpiresAtUtc ? Math.max(0, Math.ceil((utcMillis(t.holdExpiresAtUtc)-now)/1000)) : 0;
}
const formatSeconds = (seconds: number) => `${Math.floor(seconds/60)}:${String(seconds%60).padStart(2,'0')}`;
function displayDate(value: string) { return new Date(utcMillis(value)).toLocaleString('vi-VN', {timeZone:'Asia/Ho_Chi_Minh'}); }
export default function SocialTicketsPage() {
  const location = useLocation();
  const [tickets,setTickets] = useState<SocialTicket[]>([]);
  const [loading,setLoading] = useState(true);
  const [error,setError] = useState('');
  const [notice,setNotice] = useState('');
  const [version,setVersion] = useState(0);
  const [now,setNow] = useState(Date.now());
  const [selected,setSelected] = useState<{id:number;quote:CancellationQuote}|null>(null);
  const [busy,setBusy] = useState(false);
  const lock = useRef(false);
  useEffect(() => {
    const result = new URLSearchParams(location.search).get('paymentResult');
    if (result === 'processing') setNotice('VNPay đã trả về kết quả. Giao dịch chỉ được xác nhận sau khi máy chủ nhận đối soát; hãy tải lại sau ít phút.');
    else if (result === 'failed') setNotice('Thanh toán VNPay chưa thành công. Slot sẽ hết hạn theo thời gian giữ chỗ nếu chưa thanh toán.');
    else if (result === 'invalid') setError('Không xác thực được kết quả trả về từ VNPay. Trạng thái vé chỉ được cập nhật bởi máy chủ.');
  }, [location.search]);
  useEffect(()=>{const interval=window.setInterval(()=>setNow(Date.now()),1000); return ()=>window.clearInterval(interval);},[]);
  useEffect(()=>{
    const ac=new AbortController();setLoading(true);setError('');
    socialTicketApi.mine(ac.signal).then(t=>{if(!ac.signal.aborted)setTickets(t);}).catch(e=>{if(!ac.signal.aborted)setError(socialError(e));}).finally(()=>{if(!ac.signal.aborted)setLoading(false);});
    return ()=>ac.abort();
  },[version]);
  async function quote(id:number){
    if(lock.current)return;lock.current=true;setBusy(true);setSelected(null);setError('');setNotice('');
    try{setSelected({id,quote:await socialTicketApi.quote(id)});}catch(e){setError(socialError(e));}finally{lock.current=false;setBusy(false);}
  }
  async function payWithVnPay(id:number){
    if(lock.current)return;lock.current=true;setBusy(true);setError('');setNotice('');
    try {const link=await socialTicketApi.createVnPayPayment(id);window.location.assign(link.paymentUrl);}
    catch(e){setError(socialError(e));lock.current=false;setBusy(false);}
  }
  async function cancel(){
    if(lock.current || !selected?.quote.canCancel)return;lock.current=true;setBusy(true);setError('');
    try {const t=await socialTicketApi.cancel(selected.id);setTickets(old=>old.map(x=>x.id===t.id?t:x));setSelected(null);setNotice('Đã hủy vé.'+(t.refundVoucherCode?` Đã hoàn ${selected.quote?.refundAmount!=null?money(selected.quote.refundAmount):'toàn bộ tiền vé'} bằng voucher ${t.refundVoucherCode} trong ví của bạn.`:selected.quote?.isLateCancellation?` Hủy sát giờ nên không được hoàn tiền và bị trừ ${selected.quote.reputationPenalty ?? 10} điểm uy tín.`:t.paymentStatus==='Refunded'?' Khoản thanh toán đã được ghi nhận hoàn tiền.':''));}
    catch(e){setError(socialError(e));setSelected(null);}finally{lock.current=false;setBusy(false);}
  }
  return <div className="space-y-5">
    <div className="flex flex-wrap items-center justify-between gap-3"><div><h1 className="text-2xl font-bold sm:text-3xl">Vé Social của tôi</h1><p className="mt-1 text-sm text-gray-500">Theo dõi vé và trạng thái thanh toán</p></div><div className="flex flex-wrap gap-2"><button type="button" disabled={busy || loading} className={secondaryClass} onClick={()=>{setSelected(null);setVersion(v=>v+1);}}>Tải lại</button><Link to="/player/social" className={primaryClass}>Tìm buổi chơi</Link></div></div>
    {error && <ErrorPanel message={error} />}{notice && <p role="status" className="rounded-xl bg-emerald-50 p-4 text-sm text-emerald-800">{notice}</p>}
    {selected && <section role="region" aria-label="Xác nhận hủy vé" className="space-y-3 rounded-xl border border-red-200 bg-red-50 p-4"><h2 className="font-semibold">Hủy vé #{selected.id}</h2><p className="break-words text-sm">{selected.quote.message}</p>{selected.quote.refundAmount!==null && <p className="text-sm">Mức hoàn dự kiến: {money(selected.quote.refundAmount)}</p>}{selected.quote.isLateCancellation && <p role="alert" className="rounded-lg bg-red-100 p-2 text-sm font-semibold text-red-800">Hủy sát giờ (dưới 6 tiếng): bạn mất toàn bộ tiền vé và bị trừ {selected.quote.reputationPenalty ?? 10} điểm uy tín.</p>}<div className="flex flex-wrap gap-2">{selected.quote.canCancel && <button type="button" disabled={busy} className={primaryClass} onClick={()=>void cancel()}>Xác nhận hủy</button>}<button type="button" disabled={busy} className={secondaryClass} onClick={()=>setSelected(null)}>Đóng</button></div></section>}
    {loading ? <LoadingState label="Đang tải vé..." /> : error && !tickets.length ? null : !tickets.length ? <EmptyState title="Chưa có vé Social nào" description="Tìm buổi chơi phù hợp và đăng ký để nhận vé." /> : <div className="grid gap-4 md:grid-cols-2">{tickets.map(t=>{
      const seconds=remaining(t,now); const expired=t.status==='PendingPayment' && t.holdExpiresAtUtc!==null && seconds===0; const status=expired?'Expired':t.status;
      return <article key={t.id} className="min-w-0 space-y-3 rounded-2xl border border-gray-200 bg-white p-4 shadow-sm sm:p-5"><div className="flex justify-between gap-2"><span className="min-w-0 break-all text-xs text-gray-500">{t.ticketCode ? <>Mã vé: <strong className="font-mono text-sm text-gray-900">{t.ticketCode}</strong></> : <>Vé #{t.id}</>}</span><span className="shrink-0 rounded-full bg-gray-100 px-3 py-1 text-xs font-semibold">{ticketStatus(status)}</span></div><h2 className="break-words text-lg font-bold">{t.sessionTitle}</h2><dl className="space-y-1 text-sm text-gray-600"><div>Đăng ký: {displayDate(t.registeredAt)}</div><div>Giá vé: {money(t.fee)}</div>{(t.discountAmount ?? 0) > 0 && <div className="text-green-700">Voucher {t.promoCode ? `(${t.promoCode}) ` : ''}đã giảm: {money(t.discountAmount ?? 0)}</div>}{t.paymentStatus === 'Pending' && <div>Cần thanh toán: {money(t.amountDue ?? 0)}</div>}<div>Đã thanh toán: {money(t.paidAmount)}</div>{t.paymentTransactionId!==null && <div>Mã giao dịch: #{t.paymentTransactionId} · {t.paymentStatus ?? 'Chưa xác định'}</div>}</dl>
      {status==='PendingPayment' && <div className="rounded-xl bg-amber-50 p-3 text-sm text-amber-900">Thời gian giữ chỗ: <strong>{formatSeconds(seconds)}</strong>{t.paymentMethodCode==='VNPAY' ? <><p className="mt-1 text-xs">Thanh toán qua VNPay sandbox. Vé chỉ được xác nhận sau khi máy chủ nhận IPN hợp lệ.</p><button type="button" disabled={busy || seconds===0} className={`${primaryClass} mt-2 w-full`} onClick={()=>void payWithVnPay(t.id)}>Thanh toán qua VNPay sandbox</button></> : <p className="mt-2 text-xs">Phương thức thanh toán cũ không còn hỗ trợ. Hãy hủy vé và đăng ký lại để thanh toán bằng VNPay.</p>}</div>}
      {expired && <p className="text-sm text-gray-500">Đã hết thời gian giữ chỗ. Tải lại để kiểm tra trạng thái từ máy chủ.</p>}
      <div className="flex flex-wrap gap-2"><Link to={`/player/social/${t.sessionId}`} className={secondaryClass}>Xem buổi chơi</Link>{['PendingPayment','Confirmed','Expired'].includes(status) && <button type="button" disabled={busy} className={secondaryClass} onClick={()=>void quote(t.id)}>Kiểm tra hủy vé</button>}</div></article>;
    })}</div>}
  </div>;
}
