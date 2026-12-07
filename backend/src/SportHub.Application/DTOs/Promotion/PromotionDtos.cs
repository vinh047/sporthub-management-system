namespace SportHub.Application.DTOs.Promotion;

public record CreatePromotionRequest(
    string PromoCode,
    string Title,
    string DiscountType,
    decimal DiscountValue,
    decimal? MaxDiscountAmount,
    decimal MinOrderAmount,
    int? UsageLimitTotal,
    int UsageLimitPerUser,
    DateTime StartDate,
    DateTime EndDate,
    bool IsOffPeakOnly);

public record PromotionResponse(
    int Id,
    string PromoCode,
    string Title,
    string DiscountType,
    decimal DiscountValue,
    decimal? MaxDiscountAmount,
    decimal MinOrderAmount,
    int? UsageLimitTotal,
    int UsageLimitPerUser,
    DateTime StartDate,
    DateTime EndDate,
    bool IsOffPeakOnly,
    bool IsActive,
    int UsedCount = 0);

/// <summary>Xem trước mức giảm (chỉ tham khảo; số tiền thật luôn tính lại ở server khi áp vào đơn).</summary>
public record ValidatePromotionRequest(string PromoCode, decimal OrderAmount, bool IsOffPeak);

/// <param name="DiscountAmount">Số tiền giảm của voucher.</param>
/// <param name="FinalAmount">Số tiền cần thanh toán sau mọi ưu đãi.</param>
/// <param name="TierDiscountAmount">Chiết khấu hạng thành viên đã áp cho đơn.</param>
/// <param name="TotalAmount">Giá niêm yết của đơn trước ưu đãi.</param>
public record PromotionDiscountResponse(
    string PromoCode,
    decimal DiscountAmount,
    decimal FinalAmount,
    decimal TierDiscountAmount = 0,
    decimal TotalAmount = 0,
    int? UserVoucherId = null);

public record EligibleVoucherResponse(
    int UserVoucherId,
    string PromoCode,
    string Title,
    decimal DiscountAmount,
    decimal FinalAmount,
    DateTime ExpiresAt,
    bool IsApplied = false);

public record ApplyBestVoucherRequest(int BookingId);

public record EligibleAmountVouchersRequest(decimal OrderAmount, bool IsOffPeak = false);
