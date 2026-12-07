import { createElement } from 'react';
import toast from 'react-hot-toast';
import { Construction } from 'lucide-react';

const MEMBERS = {
  TV1: 'Nguyễn Đức Vinh',
  TV2: 'Trương Công Nhật Sang',
  TV3: 'Hoàng Vũ',
  TV4: 'Nguyễn Trung Trực',
  TV5: 'Nguyễn Việt Hoàng',
} as const;

type Member = keyof typeof MEMBERS;

/**
 * Danh sách chức năng chưa làm, dùng cho mọi nút "sắp có".
 * Ai làm xong chức năng nào thì đổi nút đó sang link thật và xóa dòng tương ứng ở đây.
 */
export const FEATURES = {
  schedule: { name: 'Lịch sân theo thời gian thực', owner: 'TV1', uc: 'UC07' },
  payment: { name: 'Thanh toán VietQR', owner: 'TV5', uc: 'UC28' },
  notifications: { name: 'Thông báo và CRM tự động', owner: 'TV2', uc: 'UC24' },
} as const satisfies Record<string, { name: string; owner: Member; uc: string }>;

export type FeatureKey = keyof typeof FEATURES;

/** Hiện thông báo: chức năng này chưa làm, ai đang phụ trách */
export function notifyComingSoon(key: FeatureKey) {
  const f = FEATURES[key];
  toast(`${f.name} đang được làm\nPhụ trách: ${f.owner} – ${MEMBERS[f.owner]} (${f.uc})`, {
    id: `soon-${key}`,
    icon: createElement(Construction, { size: 20, className: 'text-amber-500 shrink-0' }),
    duration: 4000,
    style: { whiteSpace: 'pre-line' },
  });
}

/** Chữ ngắn gọn để hiện cạnh nút, ví dụ "TV3" */
export const ownerOf = (key: FeatureKey) => FEATURES[key].owner;
