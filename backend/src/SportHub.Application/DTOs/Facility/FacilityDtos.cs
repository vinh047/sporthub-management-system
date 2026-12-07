namespace SportHub.Application.DTOs.Facility;

// --- Facility ---
public record CreateFacilityRequest(
    string Name,
    string Address,
    string Hotline,
    TimeOnly OpenTime,
    TimeOnly CloseTime
);

public record UpdateFacilityRequest(
    string? Name,
    string? Address,
    string? Hotline,
    TimeOnly? OpenTime,
    TimeOnly? CloseTime,
    bool? IsActive
);

public record FacilityResponse(
    int Id,
    string Name,
    string Address,
    string Hotline,
    TimeOnly OpenTime,
    TimeOnly CloseTime,
    bool IsActive
);

public record FacilityDetailResponse(
    int Id,
    string Name,
    string Address,
    string Hotline,
    TimeOnly OpenTime,
    TimeOnly CloseTime,
    bool IsActive,
    List<CourtSummary> Courts
);

// --- Court ---
public record CreateCourtRequest(
    int FacilityId,
    int SportId,
    string CourtName
);

public record CourtResponse(
    int Id,
    int FacilityId,
    int SportId,
    string SportName,
    string CourtName,
    bool IsActive
);

public record CourtSummary(int Id, string CourtName, string SportName, bool IsActive);

public record SetCourtActiveRequest(bool IsActive);

public record CourtAvailabilityResponse(
    int CourtId,
    string CourtName,
    List<SlotAvailability> Slots
);

public record SlotAvailability(
    int TimeSlotId,
    TimeOnly StartTime,
    TimeOnly EndTime,
    bool IsAvailable,
    bool IsPeakHour,
    decimal Price,
    string Status = "Available"
);

/// <param name="ConfirmAffectedBookings">
/// Phải là true nếu khung giờ có đơn bị ảnh hưởng (xem trước qua <c>POST /api/court/maintenance/preview</c>).
/// </param>
public record LockCourtRequest(
    int CourtId,
    DateOnly MaintenanceDate,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string Reason,
    bool ConfirmAffectedBookings = false
);

// --- Pricing ---
public record UpsertPricePolicyRequest(
    int FacilityId,
    int SportId,
    decimal BasePrice,
    decimal WeekendSurchargePercent,
    DateOnly EffectiveFrom,
    List<PriceRuleDetailDto> Rules
);

public record PriceRuleDetailDto(
    int TimeSlotId,
    decimal HourlyRate,
    bool IsPeakHour
);

public record TimeSlotResponse(
    int Id,
    TimeOnly StartTime,
    TimeOnly EndTime
);

/// <summary>Giá đã cấu hình cho một cơ sở, môn thể thao và ngày hiệu lực.</summary>
public sealed record PricePolicyResponse(
    int FacilityId,
    int SportId,
    decimal BasePrice,
    decimal WeekendSurchargePercent,
    DateOnly EffectiveFrom,
    IReadOnlyList<PriceRuleDetailDto> Rules);

/// <summary>Kết quả tra cứu policy theo ngày hiệu lực, kể cả khi chưa có cấu hình.</summary>
public sealed record PricePolicyLookupResponse(
    bool HasPolicy,
    PricePolicyResponse? Policy);

public record SlotPriceBreakdownResponse(
    int CourtId,
    int TimeSlotId,
    decimal BasePrice,
    decimal PeakMultiplier,
    decimal WeekendSurcharge,
    decimal FinalPrice,
    bool IsFallback
);
