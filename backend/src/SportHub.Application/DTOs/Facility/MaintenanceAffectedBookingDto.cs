namespace SportHub.Application.DTOs.Facility;

/// <summary>Khách bị ảnh hưởng khi khóa sân bảo trì (UC06) — để nhân viên dời sân hoặc hoàn tiền.</summary>
public record MaintenanceAffectedBookingDto(
    int BookingId,
    string BookingCode,
    string BookingStatus,
    string CustomerName,
    string? CustomerPhone,
    TimeOnly StartTime,
    TimeOnly EndTime,
    decimal FinalAmount);
