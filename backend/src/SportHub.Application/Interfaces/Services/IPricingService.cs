using SportHub.Application.DTOs.Facility;

namespace SportHub.Application.Interfaces.Services;

public interface IPricingService
{
    Task<decimal> CalculateSlotPriceAsync(int courtId, DateOnly playDate, int timeSlotId);
    Task<SlotPriceBreakdownResponse> GetSlotPriceBreakdownAsync(int courtId, DateOnly playDate, int timeSlotId);
    Task<IReadOnlyDictionary<int, decimal>> GetSlotPricesAsync(int courtId, DateOnly playDate);
    Task<PricePolicyLookupResponse> GetPricePolicyAsync(
        int facilityId,
        int sportId,
        DateOnly effectiveFrom,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TimeSlotResponse>> GetTimeSlotsAsync();
    Task UpsertPricePolicyAsync(UpsertPricePolicyRequest request);
}
