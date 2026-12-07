using SportHub.Application.DTOs.Booking;
using SportHub.Application.DTOs.Payment;

namespace SportHub.Application.Interfaces.Services;

public interface IVietQrPaymentService
{
    /// <summary>Sinh mã VietQR đúng số tiền cuối cùng của đơn đang giữ chỗ.</summary>
    Task<VietQrPaymentResponse> CreateBookingQrAsync(int bookingId, int userId, CancellationToken cancellationToken = default);

    /// <summary>UC28: "Xác nhận đã chuyển khoản" (giả lập webhook ngân hàng) cho đơn đang giữ chỗ.</summary>
    Task<BookingPaymentStatusResponse> ConfirmBookingTransferAsync(int bookingId, int userId, CancellationToken cancellationToken = default);
}
