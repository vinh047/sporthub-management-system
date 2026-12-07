/**
 * Kiểm tra dữ liệu form phía giao diện (máy chủ vẫn kiểm lại).
 * Mỗi hàm trả về chuỗi lỗi tiếng Việt, hoặc undefined nếu hợp lệ.
 */

export type FieldErrors<T extends string = string> = Partial<Record<T, string>>;

/** SĐT di động Việt Nam: đầu số 03/05/07/08/09 + 8 chữ số (cho phép nhập +84). Khớp InputRules ở backend. */
export const VN_PHONE_REGEX = /^0(3|5|7|8|9)\d{8}$/;
/** Số liên hệ (hotline cơ sở): di động, máy bàn 02x hoặc tổng đài 1800/1900. */
export const CONTACT_PHONE_REGEX = /^(0(3|5|7|8|9)\d{8}|02\d{9}|1[89]00\d{4,6})$/;
export const EMAIL_REGEX = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/;
export const PASSWORD_MIN_LENGTH = 8;

/** Chuẩn hoá SĐT: bỏ khoảng trắng, dấu chấm/gạch; đổi +84 / 84 thành 0. */
export function normalizePhone(value: string): string {
  const digits = value.replace(/[\s.-]/g, '');
  if (digits.startsWith('+84')) return `0${digits.slice(3)}`;
  if (/^84\d{9}$/.test(digits)) return `0${digits.slice(2)}`;
  return digits;
}

export function required(value: string | null | undefined, label: string): string | undefined {
  return value == null || String(value).trim() === '' ? `Vui lòng nhập ${label}.` : undefined;
}

export function maxLength(value: string, max: number, label: string): string | undefined {
  return value.trim().length > max ? `${label} tối đa ${max} ký tự.` : undefined;
}

export function minLength(value: string, min: number, label: string): string | undefined {
  return value.trim().length < min ? `${label} phải có ít nhất ${min} ký tự.` : undefined;
}

export function validatePhone(value: string, { optional = false } = {}): string | undefined {
  const phone = normalizePhone(value);
  if (!phone) return optional ? undefined : 'Vui lòng nhập số điện thoại.';
  return VN_PHONE_REGEX.test(phone) ? undefined : 'Số di động gồm 10 chữ số, đầu số 03, 05, 07, 08 hoặc 09.';
}

export function validateContactPhone(value: string, { optional = false } = {}): string | undefined {
  const phone = normalizePhone(value);
  if (!phone) return optional ? undefined : 'Vui lòng nhập số điện thoại.';
  return CONTACT_PHONE_REGEX.test(phone) ? undefined : 'Số điện thoại không hợp lệ (di động, máy bàn 02x hoặc tổng đài 1800/1900).';
}

export function validateEmail(value: string, { optional = false } = {}): string | undefined {
  const email = value.trim();
  if (!email) return optional ? undefined : 'Vui lòng nhập email.';
  if (email.length > 254) return 'Email quá dài.';
  return EMAIL_REGEX.test(email) ? undefined : 'Email không đúng định dạng.';
}

export function validatePassword(value: string): string | undefined {
  if (!value) return 'Vui lòng nhập mật khẩu.';
  if (value.length < PASSWORD_MIN_LENGTH) return `Mật khẩu phải có ít nhất ${PASSWORD_MIN_LENGTH} ký tự.`;
  if (value.length > 100) return 'Mật khẩu tối đa 100 ký tự.';
  if (!/[a-z]/.test(value) || !/[A-Z]/.test(value) || !/\d/.test(value)) return 'Mật khẩu phải có chữ hoa, chữ thường và chữ số.';
  return undefined;
}

export function validateConfirmPassword(password: string, confirm: string): string | undefined {
  if (!confirm) return 'Vui lòng nhập lại mật khẩu.';
  return password === confirm ? undefined : 'Mật khẩu nhập lại không khớp.';
}

/** Số hợp lệ trong khoảng [min, max]; `allowZero=false` thì phải > min. */
export function validateNumber(
  value: string | number | null | undefined,
  label: string,
  { min = 0, max, allowZero = true, integer = false, optional = false }: {
    min?: number;
    max?: number;
    allowZero?: boolean;
    integer?: boolean;
    optional?: boolean;
  } = {},
): string | undefined {
  if (value === '' || value == null) return optional ? undefined : `Vui lòng nhập ${label}.`;
  const num = typeof value === 'number' ? value : Number(value);
  if (!Number.isFinite(num)) return `${capitalize(label)} phải là số.`;
  if (integer && !Number.isInteger(num)) return `${capitalize(label)} phải là số nguyên.`;
  if (allowZero ? num < min : num <= min) {
    return `${capitalize(label)} phải ${allowZero ? 'từ' : 'lớn hơn'} ${min.toLocaleString('vi-VN')}${allowZero ? ' trở lên' : ''}.`;
  }
  if (max != null && num > max) return `${capitalize(label)} không được vượt quá ${max.toLocaleString('vi-VN')}.`;
  return undefined;
}

export function validatePercent(value: string | number | null | undefined, label = 'phần trăm'): string | undefined {
  return validateNumber(value, label, { min: 0, max: 100, allowZero: false });
}

/** Khoảng thời gian: `to` phải sau `from` (chuỗi ngày/giờ so sánh được hoặc Date). */
export function validateRange(
  from: string | Date | null | undefined,
  to: string | Date | null | undefined,
  message = 'Thời điểm kết thúc phải sau thời điểm bắt đầu.',
): string | undefined {
  if (!from || !to) return undefined;
  const a = from instanceof Date ? from.getTime() : toTime(from);
  const b = to instanceof Date ? to.getTime() : toTime(to);
  if (Number.isNaN(a) || Number.isNaN(b)) return undefined;
  return b > a ? undefined : message;
}

/** Ngày (yyyy-MM-dd) hoặc ngày giờ không được ở quá khứ. */
export function validateNotPast(value: string | null | undefined, message = 'Không được chọn thời điểm trong quá khứ.'): string | undefined {
  if (!value) return undefined;
  if (/^\d{4}-\d{2}-\d{2}$/.test(value)) return value < todayIso() ? message : undefined;
  const t = toTime(value);
  return !Number.isNaN(t) && t < Date.now() ? message : undefined;
}

/** Ngày hôm nay theo giờ máy (yyyy-MM-dd), dùng cho thuộc tính `min` của input date. */
export function todayIso(): string {
  const d = new Date();
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

/** Lỗi đầu tiên trong danh sách kiểm tra. */
export function firstError(...results: (string | undefined)[]): string | undefined {
  return results.find(Boolean);
}

export function hasErrors(errors: FieldErrors): boolean {
  return Object.values(errors).some(Boolean);
}

/** Xoá khoảng trắng đầu/cuối mọi giá trị chuỗi của object (không đụng mật khẩu nếu truyền `skip`). */
export function trimStrings<T extends Record<string, unknown>>(data: T, skip: (keyof T)[] = []): T {
  const out = { ...data };
  for (const key of Object.keys(out) as (keyof T)[]) {
    const v = out[key];
    if (typeof v === 'string' && !skip.includes(key)) out[key] = v.trim() as T[keyof T];
  }
  return out;
}

function toTime(value: string): number {
  // "HH:mm" hoặc "HH:mm:ss" → so sánh theo phút trong ngày.
  if (/^\d{2}:\d{2}(:\d{2})?$/.test(value)) {
    const [h, m, s = '0'] = value.split(':');
    return (Number(h) * 3600 + Number(m) * 60 + Number(s)) * 1000;
  }
  return new Date(value).getTime();
}

function capitalize(s: string): string {
  return s.charAt(0).toUpperCase() + s.slice(1);
}
