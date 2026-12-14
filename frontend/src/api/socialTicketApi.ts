import { axiosInstance } from './axiosInstance';
import { requestData } from './apiResponse';
import type { ApiResponse } from './checkHealth';
export interface SocialTicket {
  id: number; sessionId: number; sessionTitle: string; status: string;
  paidAmount: number; fee: number; registeredAt: string;
  holdExpiresAtUtc: string | null; paymentTransactionId: number | null; paymentStatus: string | null;
  discountAmount?: number; promoCode?: string | null; amountDue?: number;
  paymentMethodCode?: string | null; paymentUrl?: string | null;
  /** Mã vé điện tử dùng để check-in, ví dụ SOC-000123 */
  ticketCode?: string | null;
  /** Mã voucher hoàn tiền khi hủy sớm */
  refundVoucherCode?: string | null;
}
export interface SocialPaymentMethod { id: number; methodCode: string; methodName: string }
export interface CancellationQuote { canCancel: boolean; refundAmount: number | null; message: string; reputationPenalty?: number; isLateCancellation?: boolean }
export interface SocialVnPayPaymentLink { ticketId: number; paymentUrl: string; expiresAt: string }
const root = '/social-tickets';
export const socialTicketApi = {
  mine: async (signal?: AbortSignal) => (await axiosInstance.get<SocialTicket[]>(`${root}/mine`, { signal })).data,
  methods: async (signal?: AbortSignal) => (await axiosInstance.get<SocialPaymentMethod[]>(`${root}/payment-methods`, { signal })).data,
  reserve: async (id: number, paymentMethodId: number | null, userVoucherId: number | null = null) =>
    (await axiosInstance.post<SocialTicket>(`${root}/reserve/${id}`, { paymentMethodId, userVoucherId })).data,
  quote: async (id: number) => (await axiosInstance.get<CancellationQuote>(`${root}/${id}/cancellation-quote`)).data,
  createVnPayPayment: (id: number) =>
    requestData(axiosInstance.post<ApiResponse<SocialVnPayPaymentLink>>(`/payment/social-tickets/${id}/vnpay`)),
  cancel: async (id: number) => (await axiosInstance.post<SocialTicket>(`${root}/${id}/cancel`)).data,
};
export const ticketStatus = (status: string) => ({PendingPayment:'Chờ thanh toán', Confirmed:'Đã thanh toán', Cancelled:'Đã hủy', CancelledLate:'Đã hủy sát giờ', Expired:'Hết hạn giữ chỗ', CheckedIn:'Đã check-in', NoShow:'Vắng mặt'}[status] ?? status);
