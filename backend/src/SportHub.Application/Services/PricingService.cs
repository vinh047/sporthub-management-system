using SportHub.Application.DTOs.Facility;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Facility;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class PricingService(IUnitOfWork uow) : IPricingService
{
    private const decimal MaxSlotPrice = 100_000_000m;

    public async Task<decimal> CalculateSlotPriceAsync(int courtId, DateOnly playDate, int timeSlotId)
    {
        var court = await uow.Courts.GetWithRelationsAsync(courtId)
            ?? throw new NotFoundException("Sân", courtId);
        _ = (await uow.Facilities.GetTimeSlotsAsync()).FirstOrDefault(s => s.Id == timeSlotId)
            ?? throw new NotFoundException("Khung giờ", timeSlotId);
        var policy = await uow.Facilities.GetPricePolicyAsync(court.FacilityId, court.SportId, playDate);
        return SlotPriceCalculator.Calculate(policy, timeSlotId, playDate);
    }

    public async Task<SlotPriceBreakdownResponse> GetSlotPriceBreakdownAsync(
        int courtId, DateOnly playDate, int timeSlotId)
    {
        var court = await uow.Courts.GetWithRelationsAsync(courtId)
            ?? throw new NotFoundException("Sân", courtId);
        var slot = (await uow.Facilities.GetTimeSlotsAsync()).FirstOrDefault(s => s.Id == timeSlotId)
            ?? throw new NotFoundException("Khung giờ", timeSlotId);
        var policy = await uow.Facilities.GetPricePolicyAsync(court.FacilityId, court.SportId, playDate);
        var rule = policy?.PriceRuleDetails.FirstOrDefault(r => r.TimeSlotId == timeSlotId);
        var basePrice = rule?.HourlyRate ?? policy?.BasePrice ?? SlotPriceCalculator.FallbackSlotPrice;
        var finalPrice = SlotPriceCalculator.Calculate(policy, timeSlotId, playDate);
        return new(courtId, timeSlotId, basePrice, 1m, finalPrice - basePrice, finalPrice,
            policy is null);
    }

    public async Task<IReadOnlyDictionary<int, decimal>> GetSlotPricesAsync(int courtId, DateOnly playDate)
    {
        if (courtId <= 0)
            throw new ValidationException(["Sân không hợp lệ."]);

        var prices = await uow.Pricing.GetSlotPricesAsync(courtId, playDate);
        if (prices.Count == 0)
            throw new ValidationException(["Không tìm thấy sân đang hoạt động hoặc chính sách giá cho ngày này."]);

        return prices;
    }

    public async Task<PricePolicyLookupResponse> GetPricePolicyAsync(
        int facilityId,
        int sportId,
        DateOnly effectiveFrom,
        CancellationToken cancellationToken = default)
    {
        if (facilityId <= 0 || sportId <= 0)
            throw new ValidationException(["Cơ sở hoặc bộ môn không hợp lệ."]);

        // Hiển thị đúng bảng giá đang có hiệu lực tại ngày được chọn (bản ghi có EffectiveFrom gần nhất không vượt quá ngày đó),
        // đồng bộ với cách hệ thống tính giá khi đặt sân.
        var policy = await uow.Facilities.GetPricePolicyAsync(facilityId, sportId, effectiveFrom);
        if (policy is null)
            return new PricePolicyLookupResponse(false, null);

        return new PricePolicyLookupResponse(true, new PricePolicyResponse(
                policy.FacilityId,
                policy.SportId,
                policy.BasePrice,
                policy.WeekendSurchargePercent,
                policy.EffectiveFrom,
                policy.PriceRuleDetails
                    .Select(rule => new PriceRuleDetailDto(
                        rule.TimeSlotId,
                        rule.HourlyRate,
                        rule.IsPeakHour))
                    .ToList()));
    }

    public async Task<IReadOnlyList<TimeSlotResponse>> GetTimeSlotsAsync()
        => (await uow.Facilities.GetTimeSlotsAsync())
            .OrderBy(slot => slot.StartTime)
            .Select(slot => new TimeSlotResponse(slot.Id, slot.StartTime, slot.EndTime))
            .ToList();

    public async Task UpsertPricePolicyAsync(UpsertPricePolicyRequest request)
    {
        if (request.FacilityId <= 0 || request.SportId <= 0)
            throw new ValidationException(["Vui lòng chọn cơ sở và môn thể thao."]);
        if (request.BasePrice > MaxSlotPrice || request.Rules?.Any(r => r.HourlyRate > MaxSlotPrice) == true)
            throw new ValidationException(["Giá mỗi khung giờ không được vượt quá 100.000.000đ."]);
        if (request.BasePrice <= 0 || request.WeekendSurchargePercent < 0 ||
            request.WeekendSurchargePercent > 1000)
            throw new ValidationException(["Giá cơ bản phải lớn hơn 0 và phụ thu cuối tuần không được vượt quá 1000%."]);
        if (request.Rules is null || request.Rules.Any(r => r.HourlyRate <= 0) ||
            request.Rules.Select(r => r.TimeSlotId).Distinct().Count() != request.Rules.Count)
            throw new ValidationException(["Giá từng khung giờ phải lớn hơn 0; danh sách không hợp lệ hoặc có khung giờ trùng."]);
        _ = await uow.Facilities.GetByIdAsync(request.FacilityId)
            ?? throw new NotFoundException("Cơ sở", request.FacilityId);
        _ = await uow.Facilities.GetSportByIdAsync(request.SportId)
            ?? throw new NotFoundException("Môn thể thao", request.SportId);
        var slots = await uow.Facilities.GetTimeSlotsAsync();
        var slotIds = slots.Select(s => s.Id).ToHashSet();
        if (request.Rules.Any(rule => !slotIds.Contains(rule.TimeSlotId)))
            throw new ValidationException(["Danh sách chứa khung giờ không tồn tại."]);

        var policy = await uow.Facilities.GetPricePolicyByEffectiveDateAsync(
            request.FacilityId, request.SportId, request.EffectiveFrom);
        if (policy is null)
        {
            policy = new PricePolicy
            {
                FacilityId = request.FacilityId,
                SportId = request.SportId,
                EffectiveFrom = request.EffectiveFrom
            };
            await uow.Facilities.AddPricePolicyAsync(policy);
        }
        else
        {
            policy.PriceRuleDetails.Clear();
        }

        policy.BasePrice = request.BasePrice;
        policy.WeekendSurchargePercent = request.WeekendSurchargePercent;
        policy.IsActive = true;
        foreach (var rule in request.Rules)
            policy.PriceRuleDetails.Add(new PriceRuleDetail
            {
                TimeSlotId = rule.TimeSlotId,
                HourlyRate = rule.HourlyRate,
                IsPeakHour = rule.IsPeakHour
            });
        await uow.SaveChangesAsync();
    }
}
