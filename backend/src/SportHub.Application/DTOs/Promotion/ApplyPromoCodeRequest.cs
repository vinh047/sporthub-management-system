namespace SportHub.Application.DTOs.Promotion;

/// <summary>Nhập thẳng mã giảm giá cho đơn đang giữ chỗ (UC23 bước c).</summary>
public record ApplyPromoCodeRequest(int BookingId, string PromoCode);
