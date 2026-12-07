using SportHub.Domain.Entities.Facility;

namespace SportHub.Application.Services;

public static class SlotPriceCalculator
{
    public const decimal FallbackSlotPrice = 100_000m;

    public static decimal Calculate(PricePolicy? policy, int timeSlotId, DateOnly playDate)
    {
        var rule = policy?.PriceRuleDetails.FirstOrDefault(item => item.TimeSlotId == timeSlotId);
        var basePrice = rule?.HourlyRate ?? policy?.BasePrice ?? FallbackSlotPrice;
        var weekendSurcharge = policy is not null &&
            playDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
            ? basePrice * policy.WeekendSurchargePercent / 100
            : 0m;

        return decimal.Round(basePrice + weekendSurcharge, 2, MidpointRounding.AwayFromZero);
    }
}
