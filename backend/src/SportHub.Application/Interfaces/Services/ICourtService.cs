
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

    Task LockCourtForMaintenanceAsync(
        LockCourtRequest request,
        int createdByUserId);
}
