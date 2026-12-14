namespace SportHub.Application.DTOs.Booking;

// --- Requests ---

/// <summary>
/// Giữ chỗ online (Player đã đăng nhập). GuestName/GuestPhone chỉ còn để tương thích ngược và bị bỏ qua
/// khi có tài khoản; khách vãng lai đặt qua POS (<c>POST /api/pos/bookings</c>).
/// </summary>
public record HoldSlotRequest(
    int CourtId,
    DateOnly PlayDate,
    int TimeSlotId,
    string? GuestName,
    string? GuestPhone
)
{
    public List<int>? TimeSlotIds { get; init; }
}

public record CancelBookingRequest(string Reason);

// --- Responses ---

public record BookingResponse(
    int Id,
    string BookingCode,
    string Status,
    decimal TotalAmount,
    DateTime? HoldExpiresAt,
    List<BookingDetailDto> Details,
    string? PaymentStatus = null,
    string? RefundStatus = null,
    decimal? RefundAmount = null,
    decimal OriginalAmount = 0,
    decimal DiscountAmount = 0,
    string? PromoCode = null,
    string? MemberTier = null,
    decimal TierDiscountPercent = 0,
    decimal TierDiscountAmount = 0
);

public record BookingPaymentStatusResponse(
    int BookingId,
    string BookingCode,
    string BookingStatus,
    string? PaymentStatus,
    string? RefundStatus,
    decimal RefundAmount,
    string? RefundNote
);

/// <summary>Thông tin xem trước số tiền hoàn khi khách hủy đơn (chưa thay đổi dữ liệu).</summary>
public record CancelBookingPreviewResponse(
    int BookingId,
    string BookingCode,
    string Status,
    bool CanCancel,
    string? CannotCancelReason,
    decimal FinalAmount,
    decimal RefundPercent,
    decimal RefundAmount,
    decimal PenaltyAmount,
    double HoursUntilPlay,
    int FullRefundHours,
    int HalfRefundHours,
    bool IsPaid,
    string? PromoCode,
    decimal DiscountAmount,
    bool VoucherWillBeReleased
);

public record BookingDetailDto(
    int Id,
    int CourtId,
    string CourtName,
    string FacilityName,
    DateOnly PlayDate,
    TimeOnly StartTime,
    TimeOnly EndTime,
    decimal SlotPrice,
    string SportName
);

public record BookingDetailResponse(
    int Id,
    string BookingCode,
    string Status,
    decimal TotalAmount,
    string? UserName,
    string? GuestName,
    string? GuestPhone,
    List<BookingDetailDto> Details,
    List<PaymentSummary> Payments,
    decimal OriginalAmount = 0,
    decimal DiscountAmount = 0,
    string? PromoCode = null,
    DateTime? HoldExpiresAt = null
);

public record PaymentSummary(
    int Id,
    string PaymentMethod,
    decimal Amount,
    string Status,
    DateTime? ProcessedAt
);
