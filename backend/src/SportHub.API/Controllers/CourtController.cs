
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
    /// Lấy danh sách slot trống theo cơ sở + môn + ngày.
    /// API này vẫn công khai để người chơi tìm sân.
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

    /// <summary>Tạo sân</summary>
    [HttpPost]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("COURT")]
    public async Task<ActionResult<BaseResponse<CourtResponse>>> Create(
        [FromBody] CreateCourtRequest request)
    {
        var result = await courtService.CreateCourtAsync(
            request,
            RequiredUserId);

        return StatusCode(
            201,
            BaseResponse<CourtResponse>.Ok(result));
    }

    /// <summary>Tạo nhiều sân</summary>
    [HttpPost("batch")]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("COURT")]
    public async Task<ActionResult<BaseResponse<IEnumerable<CourtResponse>>>> CreateBatch(
        [FromBody] CreateCourtsRequest request)
    {
        var result = await courtService.CreateCourtsAsync(
            request,
            RequiredUserId);

        return StatusCode(
            201,
            BaseResponse<IEnumerable<CourtResponse>>.Ok(result));
    }

    [HttpPatch("{id:int}/active")]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("COURT")]
    public async Task<ActionResult<BaseResponse>> SetActive(
        int id,
        [FromBody] SetCourtActiveRequest request)
    {
        await courtService.SetCourtActiveAsync(id, request.IsActive, RequiredUserId);
        return Ok(BaseResponse.Ok(request.IsActive
            ? "Đã kích hoạt sân."
            : "Đã tạm dừng sân."));
    }

    /// <summary>Khóa sân để bảo trì</summary>
    [HttpPost("maintenance")]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("COURT")]
    public async Task<ActionResult<BaseResponse>> LockForMaintenance(
        [FromBody] LockCourtRequest request)
    {
        await courtService.LockCourtForMaintenanceAsync(
            request, RequiredUserId);

        return Ok(BaseResponse.Ok("Sân đã được khóa bảo trì."));
    }
}
