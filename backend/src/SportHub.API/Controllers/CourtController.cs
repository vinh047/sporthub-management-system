using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.API.Filters;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Facility;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/[controller]")]
[Authorize]
public class CourtController(ICourtService courtService) : ApiControllerBase
{
    /// <summary>
    /// Ma trận lịch sân theo cơ sở + môn + ngày (UC07). Công khai để khách xem lịch.
    /// Status: Available, Held, Confirmed, InUse, Maintenance, Social, Tournament, Closed, Unavailable.
    /// </summary>
    [HttpGet("availability")]
    [AllowAnonymous]
    public async Task<ActionResult<BaseResponse<IEnumerable<CourtAvailabilityResponse>>>> GetAvailability(
        [FromQuery] int facilityId,
        [FromQuery] int sportId,
        [FromQuery] DateOnly date)
    {
        var result = await courtService.GetAvailableCourtSlotsAsync(
            facilityId, sportId, date);

        return Ok(BaseResponse<IEnumerable<CourtAvailabilityResponse>>.Ok(result));
    }

    /// <summary>Tạo một sân con (UC04 — Admin).</summary>
    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse<CourtResponse>>> Create(
        [FromBody] CreateCourtRequest request)
    {
        var result = await courtService.CreateCourtAsync(
            request,
            RequiredUserId);

        return StatusCode(
            201,
            BaseResponse<CourtResponse>.Ok(result, "Đã tạo sân."));
    }

    /// <summary>Sinh hàng loạt sân con "Tiền tố 01..N" (UC04 — Admin).</summary>
    [HttpPost("batch")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse<IEnumerable<CourtResponse>>>> CreateBatch(
        [FromBody] CreateCourtsRequest request)
    {
        var result = await courtService.CreateCourtsAsync(
            request,
            RequiredUserId);

        return StatusCode(
            201,
            BaseResponse<IEnumerable<CourtResponse>>.Ok(result, "Đã tạo các sân."));
    }

    /// <summary>Ngừng/kích hoạt sân (không xóa vật lý).</summary>
    [HttpPatch("{id:int}/active")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse>> SetActive(
        int id,
        [FromBody] SetCourtActiveRequest request)
    {
        await courtService.SetCourtActiveAsync(id, request.IsActive, RequiredUserId);
        return Ok(BaseResponse.Ok(request.IsActive
            ? "Đã kích hoạt sân."
            : "Đã tạm dừng sân."));
    }

    /// <summary>Xem trước danh sách khách bị ảnh hưởng trước khi khóa sân bảo trì (UC06).</summary>
    [HttpPost("maintenance/preview")]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("COURT")]
    public async Task<ActionResult<BaseResponse<CourtMaintenanceResponse>>> PreviewMaintenance(
        [FromBody] LockCourtRequest request)
        => Ok(BaseResponse<CourtMaintenanceResponse>.Ok(
            await courtService.PreviewMaintenanceAsync(request, RequiredUserId)));

    /// <summary>
    /// Khóa sân bảo trì. Nếu khung giờ có đơn bị ảnh hưởng mà chưa gửi confirmAffectedBookings = true thì trả 409.
    /// </summary>
    [HttpPost("maintenance")]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("COURT")]
    public async Task<ActionResult<BaseResponse<CourtMaintenanceResponse>>> LockForMaintenance(
        [FromBody] LockCourtRequest request)
        => Ok(BaseResponse<CourtMaintenanceResponse>.Ok(
            await courtService.LockCourtForMaintenanceAsync(request, RequiredUserId),
            "Sân đã được khóa bảo trì."));

    /// <summary>Lịch bảo trì của sân từ ngày fromDate (mặc định hôm nay).</summary>
    [HttpGet("{courtId:int}/maintenances")]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("COURT")]
    public async Task<ActionResult<BaseResponse<IReadOnlyList<CourtMaintenanceResponse>>>> GetMaintenances(
        int courtId,
        [FromQuery] DateOnly? fromDate = null)
        => Ok(BaseResponse<IReadOnlyList<CourtMaintenanceResponse>>.Ok(
            await courtService.GetMaintenancesAsync(courtId, fromDate, RequiredUserId)));

    /// <summary>Mở khóa (hủy) lịch bảo trì chưa kết thúc.</summary>
    [HttpDelete("maintenance/{maintenanceId:int}")]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("COURT")]
    public async Task<ActionResult<BaseResponse>> UnlockMaintenance(int maintenanceId)
    {
        await courtService.UnlockMaintenanceAsync(maintenanceId, RequiredUserId);
        return Ok(BaseResponse.Ok("Đã mở khóa bảo trì cho sân."));
    }
}
