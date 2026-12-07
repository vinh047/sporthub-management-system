namespace SportHub.Application.DTOs.Pos;

/// <param name="TotalAmount">Giá niêm yết.</param>
/// <param name="DiscountAmount">Chiết khấu hạng thành viên (nếu gắn tài khoản).</param>
/// <param name="FinalAmount">Số tiền đã thu.</param>
public record PosBookingResponse(
    int BookingId,
    string BookingCode,
    decimal TotalAmount,
    decimal DiscountAmount = 0,
    decimal FinalAmount = 0
);
