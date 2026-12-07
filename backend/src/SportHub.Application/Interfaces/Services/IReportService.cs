using SportHub.Application.DTOs.Report;

namespace SportHub.Application.Interfaces.Services;

public interface IReportService
{
    /// <summary>Trả về cơ sở được phép xem: Admin theo tham số, Staff luôn là cơ sở được phân công.</summary>
    Task<int?> ResolveFacilityScopeAsync(int? requestedFacilityId, int userId, bool isAdmin);

    Task<RevenueReportResponse> GetRevenueReportAsync(
        int? facilityId,
        DateOnly from,
        DateOnly to,
        int? sportId = null,
        bool onlyPeakHours = false);

    Task<OccupancyReportResponse> GetOccupancyReportAsync(
        int? facilityId,
        DateOnly date,
        DateOnly? from = null,
        DateOnly? to = null,
        int? sportId = null,
        bool onlyPeakHours = false);

    Task<DashboardAnalyticsResponse> GetDashboardAnalyticsAsync(
        int? facilityId,
        DateOnly from,
        DateOnly to,
        int? sportId = null,
        bool onlyPeakHours = false);
}
