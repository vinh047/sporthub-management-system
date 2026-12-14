using SportHub.Application.DTOs.Booking;

namespace SportHub.Application.Interfaces.Services;

public interface IBookingService
{
    /// <summary>Giữ chỗ 10 phút với race condition protection</summary>
    Task<BookingResponse> HoldSlotAsync(HoldSlotRequest request, int? userId = null);
    Task CancelBookingAsync(int bookingId, int cancelledByUserId, string reason);
    Task<CancelBookingPreviewResponse> GetCancelPreviewAsync(int bookingId, int userId);
    Task<IEnumerable<BookingResponse>> GetUserBookingsAsync(int userId);
    Task<BookingDetailResponse> GetBookingDetailAsync(int bookingId, int userId);
}
