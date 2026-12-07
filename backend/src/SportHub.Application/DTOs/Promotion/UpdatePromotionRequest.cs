namespace SportHub.Application.DTOs.Promotion;

public record UpdatePromotionRequest(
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
    bool IsActive = true);
