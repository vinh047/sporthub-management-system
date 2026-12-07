using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Promotion;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/[controller]")]
public class PromotionController(IPromotionService promotionService) : ApiControllerBase
{
    /// <summary>Các chương trình đang chạy mà người chơi có thể nhận/nhập mã (công khai).</summary>
    [HttpGet("active")]
    [AllowAnonymous]
    public async Task<ActionResult<BaseResponse<IEnumerable<PromotionResponse>>>> GetActive()
        => Ok(BaseResponse<IEnumerable<PromotionResponse>>.Ok(
            await promotionService.GetActiveAsync()));

    /// <summary>Admin: toàn bộ chương trình (kể cả đã tắt/hết hạn) kèm số lượt đã dùng.</summary>
    [HttpGet]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse<IEnumerable<PromotionResponse>>>> GetAll()
        => Ok(BaseResponse<IEnumerable<PromotionResponse>>.Ok(
            await promotionService.GetAllAsync()));

    [HttpGet("{id:int}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse<PromotionResponse>>> GetById(int id)
        => Ok(BaseResponse<PromotionResponse>.Ok(
            await promotionService.GetByIdAsync(id)));

    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse<PromotionResponse>>> Create(
        [FromBody] CreatePromotionRequest request)
        => StatusCode(201, BaseResponse<PromotionResponse>.Ok(
            await promotionService.CreateAsync(request), "Đã tạo chương trình khuyến mãi."));

    [HttpPut("{id:int}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse<PromotionResponse>>> Update(
        int id,
        [FromBody] UpdatePromotionRequest request)
        => Ok(BaseResponse<PromotionResponse>.Ok(
            await promotionService.UpdateAsync(id, request), "Đã cập nhật chương trình khuyến mãi."));

    /// <summary>Bật/tắt chương trình (không xóa vật lý để giữ lịch sử voucher đã dùng).</summary>
    [HttpPatch("{id:int}/active")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse<PromotionResponse>>> SetActive(
        int id,
        [FromBody] SetPromotionActiveRequest request)
        => Ok(BaseResponse<PromotionResponse>.Ok(
            await promotionService.SetActiveAsync(id, request.IsActive),
            request.IsActive ? "Đã bật chương trình khuyến mãi." : "Đã tắt chương trình khuyến mãi."));

    [HttpPost("validate")]
    [Authorize(Roles = "PLAYER")]
    public async Task<ActionResult<BaseResponse<PromotionDiscountResponse>>> Validate(
        [FromBody] ValidatePromotionRequest request)
        => Ok(BaseResponse<PromotionDiscountResponse>.Ok(
            await promotionService.ValidateAsync(request, RequiredUserId)));

    [HttpGet("wallet")]
    [Authorize(Roles = "PLAYER")]
    public async Task<ActionResult<BaseResponse<IEnumerable<UserVoucherResponse>>>> GetWallet()
        => Ok(BaseResponse<IEnumerable<UserVoucherResponse>>.Ok(
            await promotionService.GetWalletAsync(RequiredUserId)));

    [HttpGet("eligible")]
    [Authorize(Roles = "PLAYER")]
    public async Task<ActionResult<BaseResponse<IReadOnlyList<EligibleVoucherResponse>>>> GetEligible(
        [FromQuery] int bookingId)
        => Ok(BaseResponse<IReadOnlyList<EligibleVoucherResponse>>.Ok(
            await promotionService.GetEligibleBookingVouchersAsync(bookingId, RequiredUserId)));

    [HttpPost("eligible-amount")]
    [Authorize(Roles = "PLAYER")]
    public async Task<ActionResult<BaseResponse<IReadOnlyList<EligibleVoucherResponse>>>> GetEligibleForAmount(
        [FromBody] EligibleAmountVouchersRequest request)
        => Ok(BaseResponse<IReadOnlyList<EligibleVoucherResponse>>.Ok(
            await promotionService.GetEligibleVouchersForAmountAsync(
                request.OrderAmount, RequiredUserId, request.IsOffPeak)));

    [HttpPost("auto-apply")]
    [Authorize(Roles = "PLAYER")]
    public async Task<ActionResult<BaseResponse<PromotionDiscountResponse?>>> ApplyBest(
        [FromBody] ApplyBestVoucherRequest request)
        => Ok(BaseResponse<PromotionDiscountResponse?>.Ok(
            await promotionService.ApplyBestVoucherAsync(request.BookingId, RequiredUserId),
            "Đã tự động áp dụng voucher có lợi nhất nếu đủ điều kiện."));

    [HttpPost("{id:int}/claim")]
    [Authorize(Roles = "PLAYER")]
    public async Task<ActionResult<BaseResponse<UserVoucherResponse>>> Claim(int id)
        => StatusCode(201, BaseResponse<UserVoucherResponse>.Ok(
            await promotionService.ClaimAsync(id, RequiredUserId)));

    /// <summary>Áp voucher trong ví vào đơn đang giữ chỗ.</summary>
    [HttpPost("redeem")]
    [Authorize(Roles = "PLAYER")]
    public async Task<ActionResult<BaseResponse<PromotionDiscountResponse>>> Redeem(
        [FromBody] RedeemVoucherRequest request)
        => Ok(BaseResponse<PromotionDiscountResponse>.Ok(
            await promotionService.RedeemAsync(request, RequiredUserId), "Đã áp dụng voucher."));

    /// <summary>Nhập thẳng mã giảm giá cho đơn đang giữ chỗ.</summary>
    [HttpPost("apply-code")]
    [Authorize(Roles = "PLAYER")]
    public async Task<ActionResult<BaseResponse<PromotionDiscountResponse>>> ApplyCode(
        [FromBody] ApplyPromoCodeRequest request)
        => Ok(BaseResponse<PromotionDiscountResponse>.Ok(
            await promotionService.ApplyCodeAsync(request, RequiredUserId), "Đã áp dụng mã giảm giá."));
}
