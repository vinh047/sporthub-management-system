using SportHub.Application.DTOs.Promotion;

namespace SportHub.Application.Interfaces.Services;

public interface IPromotionService
{
    Task<PromotionResponse> CreateAsync(CreatePromotionRequest request);
    Task<PromotionResponse> UpdateAsync(int id, UpdatePromotionRequest request);
    Task<PromotionResponse> SetActiveAsync(int id, bool isActive);
    Task<PromotionResponse> GetByIdAsync(int id);
    Task<IEnumerable<PromotionResponse>> GetAllAsync();
    Task<IEnumerable<PromotionResponse>> GetActiveAsync();
    Task<PromotionDiscountResponse> ValidateAsync(ValidatePromotionRequest request, int userId);
    Task<IEnumerable<UserVoucherResponse>> GetWalletAsync(int userId);
    Task<UserVoucherResponse> ClaimAsync(int promotionId, int userId);
    Task<IReadOnlyList<EligibleVoucherResponse>> GetEligibleBookingVouchersAsync(int bookingId, int userId);
    Task<PromotionDiscountResponse?> ApplyBestVoucherAsync(int bookingId, int userId);
    Task<IReadOnlyList<EligibleVoucherResponse>> GetEligibleVouchersForAmountAsync(
        decimal orderAmount, int userId, bool isOffPeak = false);
    Task<PromotionDiscountResponse?> ApplyBestVoucherToAmountAsync(
        decimal orderAmount, int userId, int? userVoucherId = null, bool isOffPeak = false);

    /// <summary>Áp voucher trong ví vào đơn đang giữ chỗ.</summary>
    Task<PromotionDiscountResponse> RedeemAsync(RedeemVoucherRequest request, int userId);

    /// <summary>Nhập thẳng mã giảm giá cho đơn đang giữ chỗ.</summary>
    Task<PromotionDiscountResponse> ApplyCodeAsync(ApplyPromoCodeRequest request, int userId);
}
