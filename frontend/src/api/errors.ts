import axios from 'axios';

/** Thông báo mặc định theo mã HTTP khi máy chủ không gửi kèm lời nhắn */
const STATUS_MESSAGES: Record<number, string> = {
  400: 'Dữ liệu gửi lên không hợp lệ.',
  401: 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.',
  403: 'Bạn không có quyền thực hiện thao tác này.',
  404: 'Không tìm thấy dữ liệu yêu cầu.',
  409: 'Dữ liệu đã bị thay đổi hoặc trùng lặp. Vui lòng tải lại và thử lại.',
  413: 'Tệp gửi lên quá lớn.',
  429: 'Bạn thao tác quá nhanh. Vui lòng thử lại sau ít phút.',
  500: 'Máy chủ gặp sự cố. Vui lòng thử lại sau.',
  502: 'Máy chủ tạm thời không phản hồi. Vui lòng thử lại sau.',
  503: 'Hệ thống đang bảo trì. Vui lòng thử lại sau.',
};

type ServerError = {
  message?: string;
  title?: string;
  detail?: string;
  /** BaseResponse trả mảng; ProblemDetails của ASP.NET trả object { field: [lỗi] } */
  errors?: string[] | Record<string, string[] | string>;
};

function collectErrors(errors: ServerError['errors']): string[] {
  if (!errors) return [];
  if (Array.isArray(errors)) return errors.filter(Boolean);
  return Object.values(errors).flatMap((v) => (Array.isArray(v) ? v : [v])).filter(Boolean);
}

/** Mã HTTP của lỗi Axios (nếu có) */
export function getErrorStatus(err: unknown): number | undefined {
  return axios.isAxiosError(err) ? err.response?.status : undefined;
}

/** Lỗi do thiếu quyền (403) */
export const isForbidden = (err: unknown) => getErrorStatus(err) === 403;

/** Lấy thông báo lỗi dễ đọc từ BaseResponse / ProblemDetails của backend */
export function getErrorMessage(err: unknown, fallback = 'Đã có lỗi xảy ra.'): string {
  if (axios.isCancel(err)) return (err as Error).message || 'Yêu cầu đã bị huỷ.';
  if (axios.isAxiosError(err)) {
    if (err.code === 'ECONNABORTED') return 'Máy chủ phản hồi quá lâu. Vui lòng thử lại.';
    if (!err.response) return 'Không kết nối được máy chủ. Kiểm tra mạng và thử lại.';

    const { status } = err.response;
    const data = err.response.data as ServerError | string | undefined;

    if (data && typeof data === 'object') {
      const list = collectErrors(data.errors);
      if (list.length) return list.join(' ');
      if (data.message) return data.message;
      if (data.detail) return data.detail;
      if (status !== 400 && data.title) return data.title;
    }

    return STATUS_MESSAGES[status] ?? (status >= 500 ? STATUS_MESSAGES[500] : fallback);
  }
  if (err instanceof Error && err.message) return err.message;
  return fallback;
}
