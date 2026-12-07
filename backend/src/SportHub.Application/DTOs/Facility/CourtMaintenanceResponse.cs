namespace SportHub.Application.DTOs.Facility;

/// <param name="Id">Mã bản ghi bảo trì (0 khi chỉ xem trước).</param>
public record CourtMaintenanceResponse(
    int Id,
    int CourtId,
    string CourtName,
    DateOnly MaintenanceDate,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string Reason,
    IReadOnlyList<MaintenanceAffectedBookingDto> AffectedBookings);
