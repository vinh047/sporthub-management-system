import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import toast from 'react-hot-toast';
import { LoaderCircle, Megaphone, Pencil, Percent, Plus, Power, Save, TicketPercent } from 'lucide-react';
import { getErrorMessage, isForbidden } from '../../api/errors';
import { promotionApi } from '../../api/promotionApi';
import type { CreatePromotionRequest, Promotion } from '../../api/promotionApi';
import { Badge, Button } from '../../components/ui';
import type { BadgeVariant } from '../../components/ui';
import { EmptyState, ErrorState } from '../../components/shared';
import { firstError, hasErrors, maxLength, minLength, required, validateNotPast, validateNumber, validatePercent, validateRange } from '../../utils/validation';
import type { FieldErrors } from '../../utils/validation';

type PromoField = 'promoCode' | 'title' | 'discountValue' | 'maxDiscountAmount' | 'minOrderAmount' | 'usageLimitTotal' | 'usageLimitPerUser' | 'startDate' | 'endDate';

const inputClass = 'w-full rounded-xl border border-gray-200 bg-white px-3 py-2.5 focus:border-red-600 focus:outline-none focus:ring-4 focus:ring-red-600/10';
const toLocalInput = (date: Date) => new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16);
const DEFAULT_START_DATE = toLocalInput(new Date());
const DEFAULT_END_DATE = toLocalInput(new Date(Date.now() + 30 * 24 * 60 * 60 * 1000));

type PromoForm = {
  promoCode: string; title: string; discountType: 'Percentage' | 'FixedAmount';
  discountValue: string; maxDiscountAmount: string; minOrderAmount: string;
  usageLimitTotal: string; usageLimitPerUser: string; startDate: string; endDate: string;
  isOffPeakOnly: boolean; isActive: boolean;
};

const emptyForm = (): PromoForm => ({
  promoCode: '', title: '', discountType: 'Percentage',
  discountValue: '10', maxDiscountAmount: '', minOrderAmount: '0',
  usageLimitTotal: '', usageLimitPerUser: '1',
  startDate: DEFAULT_START_DATE,
  endDate: DEFAULT_END_DATE,
  isOffPeakOnly: false,
  isActive: true,
});

const formFromPromotion = (promo: Promotion): PromoForm => ({
  promoCode: promo.promoCode,
  title: promo.title,
  discountType: promo.discountType === 'FixedAmount' ? 'FixedAmount' : 'Percentage',
  discountValue: String(promo.discountValue),
  maxDiscountAmount: promo.maxDiscountAmount == null ? '' : String(promo.maxDiscountAmount),
  minOrderAmount: String(promo.minOrderAmount),
  usageLimitTotal: promo.usageLimitTotal == null ? '' : String(promo.usageLimitTotal),
  usageLimitPerUser: String(promo.usageLimitPerUser),
  startDate: toLocalInput(new Date(promo.startDate)),
  endDate: toLocalInput(new Date(promo.endDate)),
  isOffPeakOnly: promo.isOffPeakOnly,
  isActive: promo.isActive,
});

function promoState(promo: Promotion): { label: string; variant: BadgeVariant } {
  const now = Date.now();
  if (!promo.isActive) return { label: 'Đã tắt', variant: 'neutral' };
  if (new Date(promo.endDate).getTime() < now) return { label: 'Hết hạn', variant: 'neutral' };
  if (new Date(promo.startDate).getTime() > now) return { label: 'Chưa bắt đầu', variant: 'info' };
  if (promo.usageLimitTotal != null && (promo.usedCount ?? 0) >= promo.usageLimitTotal) return { label: 'Hết lượt', variant: 'warning' };
  return { label: 'Đang chạy', variant: 'success' };
}

export default function PromotionsPage() {
  const [promotions, setPromotions] = useState<Promotion[]>([]);
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [errors, setErrors] = useState<FieldErrors<PromoField>>({});
  const [loadError, setLoadError] = useState('');
  const [forbidden, setForbidden] = useState(false);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [togglingId, setTogglingId] = useState<number | null>(null);
  const [form, setForm] = useState<PromoForm>(emptyForm);

  const loadPromotions = useCallback(async () => {
    try {
      const rows = await promotionApi.getAll();
      setPromotions([...rows].sort((a, b) => new Date(b.startDate).getTime() - new Date(a.startDate).getTime()));
      setLoadError('');
      setForbidden(false);
    } catch (error) {
      if (isForbidden(error)) setForbidden(true);
      setLoadError(getErrorMessage(error));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { void loadPromotions(); }, [loadPromotions]);

  const startEdit = (promo: Promotion) => {
    setEditingId(promo.id);
    setForm(formFromPromotion(promo));
    setErrors({});
    document.getElementById('promotion-form')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  };

  const cancelEdit = () => {
    setEditingId(null);
    setForm(emptyForm());
    setErrors({});
  };

  const toggleActive = async (promo: Promotion) => {
    if (togglingId !== null) return;
    setTogglingId(promo.id);
    try {
      const updated = await promotionApi.setActive(promo.id, !promo.isActive);
      setPromotions((rows) => rows.map((row) => (row.id === updated.id ? { ...row, ...updated } : row)));
      if (editingId === promo.id) setForm((current) => ({ ...current, isActive: updated.isActive }));
      toast.success(updated.isActive ? `Đã bật mã ${updated.promoCode}.` : `Đã tắt mã ${updated.promoCode}.`);
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setTogglingId(null);
    }
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (submitting) return;
    const code = form.promoCode.trim();
    // Ngày bắt đầu cho phép lùi tối đa 5 phút (thời gian điền form)
    const startPast = validateNotPast(
      form.startDate ? new Date(new Date(form.startDate).getTime() + 5 * 60_000).toISOString() : '',
      'Thời gian bắt đầu không được ở quá khứ.',
    );
    const nextErrors: FieldErrors<PromoField> = {
      promoCode: firstError(
        required(code, 'mã khuyến mãi'),
        minLength(code, 3, 'Mã khuyến mãi'),
        maxLength(code, 30, 'Mã khuyến mãi'),
        /^[A-Z0-9_-]+$/.test(code) ? undefined : 'Mã chỉ gồm chữ in hoa không dấu, số, "-" hoặc "_".',
      ),
      title: firstError(required(form.title, 'tên chương trình'), maxLength(form.title, 150, 'Tên chương trình')),
      discountValue: form.discountType === 'Percentage'
        ? validatePercent(form.discountValue, 'mức giảm')
        : validateNumber(form.discountValue, 'mức giảm', { min: 0, allowZero: false }),
      maxDiscountAmount: validateNumber(form.maxDiscountAmount, 'giảm tối đa', { min: 0, allowZero: false, optional: true }),
      minOrderAmount: validateNumber(form.minOrderAmount, 'đơn tối thiểu', { min: 0 }),
      usageLimitTotal: validateNumber(form.usageLimitTotal, 'tổng lượt dùng', { min: 0, allowZero: false, integer: true, optional: true }),
      usageLimitPerUser: firstError(
        validateNumber(form.usageLimitPerUser, 'lượt dùng mỗi người', { min: 0, allowZero: false, integer: true }),
        form.usageLimitTotal && Number(form.usageLimitPerUser) > Number(form.usageLimitTotal)
          ? 'Lượt dùng mỗi người không được lớn hơn tổng lượt dùng.'
          : undefined,
      ),
      // Khi sửa, mã có thể đã bắt đầu từ trước nên không chặn ngày quá khứ.
      startDate: firstError(required(form.startDate, 'thời gian bắt đầu'), editingId === null ? startPast : undefined),
      endDate: firstError(
        required(form.endDate, 'thời gian kết thúc'),
        validateRange(form.startDate, form.endDate, 'Thời gian kết thúc phải sau thời gian bắt đầu.'),
      ),
    };
    setErrors(nextErrors);
    if (hasErrors(nextErrors)) return;
    setSubmitting(true);
    try {
      const body: CreatePromotionRequest = {
        promoCode: form.promoCode.trim().toUpperCase(),
        title: form.title.trim(),
        discountType: form.discountType,
        discountValue: Number(form.discountValue),
        maxDiscountAmount: form.maxDiscountAmount ? Number(form.maxDiscountAmount) : null,
        minOrderAmount: Number(form.minOrderAmount),
        usageLimitTotal: form.usageLimitTotal ? Number(form.usageLimitTotal) : null,
        usageLimitPerUser: Number(form.usageLimitPerUser),
        startDate: new Date(form.startDate).toISOString(),
        endDate: new Date(form.endDate).toISOString(),
        isOffPeakOnly: form.isOffPeakOnly,
      };
      if (editingId !== null) {
        await promotionApi.update(editingId, { ...body, isActive: form.isActive });
        toast.success('Đã cập nhật chương trình khuyến mãi.');
        setEditingId(null);
        setForm(emptyForm());
      } else {
        await promotionApi.create(body);
        toast.success('Đã tạo chương trình khuyến mãi.');
        setForm((current) => ({ ...current, promoCode: '', title: '' }));
      }
      await loadPromotions();
    } catch (error) {
      toast.error(getErrorMessage(error));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="space-y-6 animate-fade-in">
      <header>
        <p className="text-sm font-medium text-red-700">UC22 · Chiến dịch & voucher</p>
        <h2 className="mt-1 text-xl font-bold sm:text-2xl">Khuyến mãi</h2>
        <p className="mt-1 text-sm text-gray-500">Tạo, sửa, bật/tắt mã giảm giá phần trăm/số tiền, giới hạn sử dụng và ưu đãi giờ thấp điểm.</p>
      </header>

      {forbidden ? (
        <ErrorState title="Không có quyền" message="Chỉ quản trị viên được quản lý khuyến mãi." />
      ) : (

      <div className="grid gap-6 xl:grid-cols-[minmax(0,1.15fr)_minmax(300px,0.85fr)]">
        <form id="promotion-form" onSubmit={submit} noValidate className="min-w-0 scroll-mt-4 space-y-5 rounded-2xl border border-gray-100 bg-white p-4 shadow-sm sm:p-5 md:p-6">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h3 className="flex items-center gap-2 font-semibold">
              {editingId !== null ? <Pencil size={18} className="text-red-700" /> : <Plus size={18} className="text-red-700" />}
              {editingId !== null ? `Sửa mã ${form.promoCode}` : 'Tạo chiến dịch'}
            </h3>
            {editingId !== null && <Button type="button" variant="ghost" size="sm" disabled={submitting} onClick={cancelEdit}>Huỷ sửa</Button>}
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <Field label="Mã khuyến mãi" error={errors.promoCode}><input required maxLength={30} value={form.promoCode} onChange={(e) => setForm({ ...form, promoCode: e.target.value.toUpperCase().replace(/\s/g, '') })} placeholder="VD: PICKLE20" className={inputClass} /></Field>
            <Field label="Tên chương trình" error={errors.title}><input required maxLength={150} value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} placeholder="Ưu đãi giờ thấp điểm" className={inputClass} /></Field>
            <Field label="Loại giảm"><select value={form.discountType} onChange={(e) => setForm({ ...form, discountType: e.target.value as 'Percentage' | 'FixedAmount' })} className={inputClass}><option value="Percentage">Phần trăm (%)</option><option value="FixedAmount">Số tiền cố định</option></select></Field>
            <Field label={form.discountType === 'Percentage' ? 'Mức giảm (%)' : 'Mức giảm (đồng)'} error={errors.discountValue}><input required type="number" min={0.01} max={form.discountType === 'Percentage' ? 100 : undefined} step={form.discountType === 'Percentage' ? 0.1 : 1000} value={form.discountValue} onChange={(e) => setForm({ ...form, discountValue: e.target.value })} className={inputClass} /></Field>
            <Field label="Giảm tối đa (đồng)" error={errors.maxDiscountAmount}><input type="number" min={0} step={1000} value={form.maxDiscountAmount} onChange={(e) => setForm({ ...form, maxDiscountAmount: e.target.value })} placeholder="Không giới hạn" className={inputClass} /></Field>
            <Field label="Đơn tối thiểu (đồng)" error={errors.minOrderAmount}><input required type="number" min={0} step={1000} value={form.minOrderAmount} onChange={(e) => setForm({ ...form, minOrderAmount: e.target.value })} className={inputClass} /></Field>
            <Field label="Tổng lượt dùng" error={errors.usageLimitTotal}><input type="number" min={1} value={form.usageLimitTotal} onChange={(e) => setForm({ ...form, usageLimitTotal: e.target.value })} placeholder="Không giới hạn" className={inputClass} /><span className="text-xs text-gray-500">Chỉ tính voucher đã áp dụng thành công vào đơn.</span></Field>
            <Field label="Lượt dùng mỗi người" error={errors.usageLimitPerUser}><input required type="number" min={1} value={form.usageLimitPerUser} onChange={(e) => setForm({ ...form, usageLimitPerUser: e.target.value })} className={inputClass} /></Field>
            <Field label="Bắt đầu" error={errors.startDate}><input required type="datetime-local" value={form.startDate} onChange={(e) => setForm({ ...form, startDate: e.target.value })} className={inputClass} /></Field>
            <Field label="Kết thúc" error={errors.endDate}><input required type="datetime-local" min={form.startDate} value={form.endDate} onChange={(e) => setForm({ ...form, endDate: e.target.value })} className={inputClass} /></Field>
          </div>
          <label className="flex items-start gap-3 rounded-xl border border-amber-100 bg-amber-50 p-4">
            <input type="checkbox" checked={form.isOffPeakOnly} onChange={(e) => setForm({ ...form, isOffPeakOnly: e.target.checked })} className="mt-1 accent-red-700" />
            <span><span className="block text-sm font-semibold text-amber-900">Chỉ áp dụng giờ thấp điểm</span><span className="mt-0.5 block text-xs text-amber-800">Khi áp dụng voucher vào đơn, máy chủ tự kiểm tra khung giờ đặt sân.</span></span>
          </label>
          {editingId !== null && (
            <label className="flex items-center gap-3 rounded-xl border border-gray-100 p-4">
              <input type="checkbox" checked={form.isActive} onChange={(e) => setForm({ ...form, isActive: e.target.checked })} className="h-4 w-4 accent-red-700" />
              <span className="text-sm font-semibold text-gray-800">Đang hoạt động</span>
            </label>
          )}
          <button type="submit" disabled={submitting} className="flex w-full items-center justify-center gap-2 rounded-xl bg-red-700 px-5 py-3 font-semibold text-white hover:bg-red-800 disabled:opacity-60">
            {submitting ? <LoaderCircle size={17} className="animate-spin" /> : editingId !== null ? <Save size={17} /> : <Megaphone size={17} />}
            {editingId !== null ? 'Lưu thay đổi' : 'Tạo khuyến mãi'}
          </button>
        </form>

        <section className="min-w-0 space-y-4 rounded-2xl border border-gray-100 bg-white p-4 shadow-sm sm:p-5 md:p-6">
          <div className="flex items-center justify-between gap-3">
            <div><h3 className="font-semibold">Tất cả mã khuyến mãi</h3><p className="text-xs text-gray-500">Gồm cả mã đã tắt, hết hạn. Lượt đã dùng tính theo đơn áp mã thành công.</p></div>
            <span className="grid h-10 w-10 place-items-center rounded-xl bg-red-50 text-red-700"><TicketPercent size={19} /></span>
          </div>
          {loading ? <Loading /> : loadError ? <ErrorState message={loadError} action={<button type="button" onClick={() => { setLoading(true); void loadPromotions(); }} className="min-h-10 rounded-xl border border-red-200 bg-white px-4 text-sm font-semibold text-red-700 hover:bg-red-50">Thử lại</button>} /> : promotions.length === 0
            ? <EmptyState icon={TicketPercent} title="Chưa có mã khuyến mãi" description="Tạo chiến dịch đầu tiên bằng biểu mẫu bên cạnh." />
            : <ul className="space-y-3">
              {promotions.map((promo) => { const state = promoState(promo); return <li key={promo.id} className={`rounded-xl border p-4 ${editingId === promo.id ? 'border-red-300 bg-red-50/40' : 'border-gray-100'}`}>
                <div className="flex items-start justify-between gap-3">
                  <div className="min-w-0"><p className="truncate font-semibold text-gray-900">{promo.title}</p><p className="mt-1 flex flex-wrap items-center gap-2 break-all text-xs text-gray-500">{promo.promoCode}<Badge variant={state.variant}>{state.label}</Badge></p></div>
                  <span className="shrink-0 rounded-lg bg-red-50 px-2.5 py-1 text-sm font-bold text-red-700">{promo.discountType === 'Percentage' ? `${promo.discountValue}%` : `${promo.discountValue.toLocaleString('vi-VN')} đ`}</span>
                </div>
                <div className="mt-3 flex flex-wrap gap-2 text-xs text-gray-500">
                  <span className="rounded-md bg-gray-50 px-2 py-1">Đơn từ {promo.minOrderAmount.toLocaleString('vi-VN')} đ</span>
                  {promo.maxDiscountAmount !== null && <span className="rounded-md bg-gray-50 px-2 py-1">Tối đa {promo.maxDiscountAmount.toLocaleString('vi-VN')} đ</span>}
                  {promo.isOffPeakOnly && <span className="rounded-md bg-amber-50 px-2 py-1 text-amber-800"><Percent size={12} className="mr-1 inline" />Giờ thấp điểm</span>}
                  {promo.usageLimitTotal !== null && <span className="rounded-md bg-gray-50 px-2 py-1">Tối đa {promo.usageLimitTotal} voucher</span>}
                  <span className="rounded-md bg-gray-50 px-2 py-1">Tối đa {promo.usageLimitPerUser}/người</span>
                  <span className="rounded-md bg-blue-50 px-2 py-1 font-medium text-blue-800">Đã dùng {promo.usedCount ?? 0}{promo.usageLimitTotal != null ? `/${promo.usageLimitTotal}` : ''} lượt</span>
                </div>
                <p className="mt-2 text-xs text-gray-500">{new Date(promo.startDate).toLocaleDateString('vi-VN')} – {new Date(promo.endDate).toLocaleDateString('vi-VN')}</p>
                <div className="mt-3 flex flex-wrap gap-2">
                  <Button type="button" variant="outline" size="sm" disabled={submitting} onClick={() => startEdit(promo)}><Pencil size={14} aria-hidden="true" />Sửa</Button>
                  <Button type="button" variant={promo.isActive ? 'ghost' : 'secondary'} size="sm" loading={togglingId === promo.id} disabled={togglingId !== null && togglingId !== promo.id} onClick={() => void toggleActive(promo)}>
                    {togglingId !== promo.id && <Power size={14} aria-hidden="true" />}{promo.isActive ? 'Tắt mã' : 'Bật mã'}
                  </Button>
                </div>
              </li>; })}
            </ul>}
        </section>
      </div>
      )}
    </div>
  );
}

function Field({ label, error, children }: { label: string; error?: string; children: React.ReactNode }) {
  return (
    <label className="block min-w-0 space-y-1.5">
      <span className="text-sm font-medium text-gray-700">{label}</span>
      {children}
      {error && <span role="alert" className="block text-sm text-red-600">{error}</span>}
    </label>
  );
}

function Loading() {
  return <div className="flex items-center gap-2 py-8 text-sm text-gray-500"><LoaderCircle size={16} className="animate-spin" />Đang tải...</div>;
}
