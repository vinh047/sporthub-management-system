using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Booking;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/[controller]")]
public class BookingController(IBookingService bookingService, IPaymentService paymentService) : ApiControllerBase
{
    /// <summary>
    /// Giữ chỗ 10 phút cho người chơi đã đăng nhập (UC08). Khách vãng lai đặt qua POS tại quầy.
    /// </summary>
    [HttpPost("hold")]
    [Authorize(Roles = "PLAYER")]
    public async Task<ActionResult<BaseResponse<BookingResponse>>> Hold([FromBody] HoldSlotRequest request)
    {
        var result = await bookingService.HoldSlotAsync(request, RequiredUserId);
        return StatusCode(201, BaseResponse<BookingResponse>.Ok(result, "Giữ chỗ thành công. Thanh toán trong 10 phút."));
    }

    /// <summary>Xem trước mức hoàn tiền nếu hủy đơn tại thời điểm hiện tại.</summary>
    [HttpGet("{id:int}/cancel-preview")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<CancelBookingPreviewResponse>>> CancelPreview(int id)
        => Ok(BaseResponse<CancelBookingPreviewResponse>.Ok(
            await bookingService.GetCancelPreviewAsync(id, RequiredUserId)));

    /// <summary>Hủy đơn đặt sân</summary>
    [HttpPost("{id:int}/cancel")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<BookingPaymentStatusResponse>>> Cancel(
        int id,
        [FromBody] CancelBookingRequest request,
        CancellationToken cancellationToken)
    {
        await bookingService.CancelBookingAsync(id, RequiredUserId, request.Reason);
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        var result = await paymentService.ProcessCancellationRefundAsync(
            id,
            RequiredUserId,
            clientIp,
            cancellationToken);
        return Ok(BaseResponse<BookingPaymentStatusResponse>.Ok(
            result,
            result.RefundStatus == "Processing"
                ? "Đã hủy đơn. Yêu cầu hoàn tiền đang được xử lý; dự kiến nhận tiền sau 1–3 ngày làm việc."
                : "Đã hủy đơn."));
    }

    /// <summary>Lịch sử đặt sân của user hiện tại</summary>
    [HttpGet("my-bookings")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<IEnumerable<BookingResponse>>>> GetMyBookings()
    {
        var result = await bookingService.GetUserBookingsAsync(RequiredUserId);
        return Ok(BaseResponse<IEnumerable<BookingResponse>>.Ok(result));
    }

    /// <summary>Chi tiết đơn đặt sân</summary>
    [HttpGet("{id:int}")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<BookingDetailResponse>>> GetDetail(int id)
    {
        var result = await bookingService.GetBookingDetailAsync(id, RequiredUserId);
        return Ok(BaseResponse<BookingDetailResponse>.Ok(result));
    }
}
