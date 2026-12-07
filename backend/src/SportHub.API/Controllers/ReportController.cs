
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.API.Filters;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Report;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/reports")]
[Authorize(Roles = "ADMIN,STAFF")]
public class ReportController(IReportService reportService) : ApiControllerBase
{
    /// <summary>
    /// Thống kê doanh thu theo cơ sở, môn thể thao,
    /// khung giờ vàng và ngày [UC26].
    /// </summary>
    [HttpGet("revenue")]
    [RequirePermission("REPORT")]
    public async Task<ActionResult<BaseResponse<RevenueReportResponse>>> Revenue(
        [FromQuery] int? facilityId = null,
        [FromQuery] int? sportId = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] bool onlyPeakHours = false)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var resolvedTo = to ?? today;
        var resolvedFrom = from ?? resolvedTo.AddDays(-6);

        facilityId = await reportService.ResolveFacilityScopeAsync(facilityId, RequiredUserId, CurrentUserRole == "ADMIN");

        var result = await reportService.GetRevenueReportAsync(
            facilityId,
            resolvedFrom,
            resolvedTo,
            sportId,
            onlyPeakHours);

        return Ok(BaseResponse<RevenueReportResponse>.Ok(result));
    }

    /// <summary>
    /// Thống kê tỷ lệ lấp đầy sân theo cơ sở,
    /// môn thể thao, giờ vàng và từng sân [UC26].
    /// </summary>
    [HttpGet("occupancy")]
    [RequirePermission("REPORT")]
    public async Task<ActionResult<BaseResponse<OccupancyReportResponse>>> Occupancy(
        [FromQuery] int? facilityId = null,
        [FromQuery] int? sportId = null,
        [FromQuery] DateOnly? date = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] bool onlyPeakHours = false)
    {
        var resolvedDate = date ?? to ?? DateOnly.FromDateTime(DateTime.Now);

        facilityId = await reportService.ResolveFacilityScopeAsync(facilityId, RequiredUserId, CurrentUserRole == "ADMIN");

        var result = await reportService.GetOccupancyReportAsync(
            facilityId,
            resolvedDate,
            from,
            to,
            sportId,
            onlyPeakHours);

        return Ok(BaseResponse<OccupancyReportResponse>.Ok(result));
    }

    /// <summary>
    /// Dashboard Analytics: doanh thu và tỷ lệ lấp đầy sân [UC26].
    /// </summary>
    [HttpGet("analytics")]
    [RequirePermission("REPORT")]
    public async Task<ActionResult<BaseResponse<DashboardAnalyticsResponse>>> Analytics(
        [FromQuery] int? facilityId = null,
        [FromQuery] int? sportId = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] bool onlyPeakHours = false)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var resolvedTo = to ?? today;
        var resolvedFrom = from ?? resolvedTo.AddDays(-6);

        facilityId = await reportService.ResolveFacilityScopeAsync(facilityId, RequiredUserId, CurrentUserRole == "ADMIN");

        var result = await reportService.GetDashboardAnalyticsAsync(
            facilityId,
            resolvedFrom,
            resolvedTo,
            sportId,
            onlyPeakHours);

        return Ok(BaseResponse<DashboardAnalyticsResponse>.Ok(result));
    }
}
