using SportHub.Application.DTOs.Facility;

namespace SportHub.Application.Interfaces.Services;

public interface ICourtService
{
    Task<CourtResponse> CreateCourtAsync(
        CreateCourtRequest request,
        int createdByUserId);

    Task<IEnumerable<CourtResponse>> CreateCourtsAsync(
        CreateCourtsRequest request,
        int createdByUserId);

    Task<IEnumerable<CourtAvailabilityResponse>> GetAvailableCourtSlotsAsync(
        int facilityId,
        int sportId,
        DateOnly date);

    Task SetCourtActiveAsync(int courtId, bool isActive, int userId);

    /// <summary>Xem trước danh sách khách bị ảnh hưởng trước khi khóa sân bảo trì (UC06).</summary>
    Task<CourtMaintenanceResponse> PreviewMaintenanceAsync(
        LockCourtRequest request,
        int userId);

    Task<CourtMaintenanceResponse> LockCourtForMaintenanceAsync(
        LockCourtRequest request,
        int createdByUserId);

    Task<IReadOnlyList<CourtMaintenanceResponse>> GetMaintenancesAsync(
        int courtId,
        DateOnly? fromDate,
        int userId);

    Task UnlockMaintenanceAsync(int maintenanceId, int userId);
}
