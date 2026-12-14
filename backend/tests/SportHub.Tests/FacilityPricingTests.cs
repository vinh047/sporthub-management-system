using Microsoft.EntityFrameworkCore;
using SportHub.Application.DTOs.Facility;
using SportHub.Application.Services;
using SportHub.Domain.Entities.Facility;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;
using SportHub.Infrastructure.Persistence;
using SportHub.Infrastructure.Persistence.Repositories;

namespace SportHub.Tests;

public class FacilityPricingTests
{
    [Fact]
    public async Task CreateFacilityRejectsDuplicateNameIgnoringCase()
    {
        await using var context = CreateContext();
        context.Facilities.Add(new Facility
        {
            Name = "SportHub Center",
            Address = "Address",
            Hotline = "0900000000"
        });
        await context.SaveChangesAsync();

        var service = new FacilityService(new UnitOfWork(context));

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateFacilityAsync(
            new CreateFacilityRequest(
                "  sporthub center ",
                "Another address",
                "0900000001",
                new TimeOnly(6, 0),
                new TimeOnly(23, 0))));
    }

    [Fact]
    public async Task UpdateFacilityAllowsKeepingItsOwnName()
    {
        await using var context = CreateContext();
        var facility = new Facility
        {
            Name = "SportHub Center",
            Address = "Address",
            Hotline = "0900000000"
        };
        context.Facilities.Add(facility);
        await context.SaveChangesAsync();

        var service = new FacilityService(new UnitOfWork(context));

        var result = await service.UpdateFacilityAsync(
            facility.Id,
            new UpdateFacilityRequest(
                "sporthub center",
                null,
                null,
                null,
                null,
                null));

        Assert.Equal("sporthub center", result.Name);
    }

    [Theory]
    [InlineData(0, 100_000)]
    [InlineData(100_000, 0)]
    public async Task UpsertRejectsZeroBaseOrSlotPrice(int basePrice, int slotPrice)
    {
        await using var context = CreateContext();
        var service = new PricingService(new UnitOfWork(context));
        var request = new UpsertPricePolicyRequest(
            1,
            1,
            basePrice,
            0,
            new DateOnly(2026, 1, 1),
            [new PriceRuleDetailDto(1, slotPrice, false)]);

        await Assert.ThrowsAsync<ValidationException>(() => service.UpsertPricePolicyAsync(request));
    }

    [Fact]
    public async Task UpsertRejectsDuplicateTimeSlotRules()
    {
        await using var context = CreateContext();
        var service = new PricingService(new UnitOfWork(context));
        var request = new UpsertPricePolicyRequest(
            1,
            1,
            100_000m,
            0,
            new DateOnly(2026, 1, 1),
            [
                new PriceRuleDetailDto(1, 100_000m, false),
                new PriceRuleDetailDto(1, 120_000m, true)
            ]);

        await Assert.ThrowsAsync<ValidationException>(() => service.UpsertPricePolicyAsync(request));
    }

    [Fact]
    public void SlotPriceCalculatorUsesFallbackAndConfiguredWeekendRate()
    {
        var saturday = new DateOnly(2026, 12, 5);
        Assert.Equal(100_000m, SlotPriceCalculator.Calculate(null, 1, saturday));

        var policy = new PricePolicy
        {
            BasePrice = 100_000m,
            WeekendSurchargePercent = 20,
            PriceRuleDetails = [new PriceRuleDetail { TimeSlotId = 1, HourlyRate = 80_000m }]
        };

        Assert.Equal(96_000m, SlotPriceCalculator.Calculate(policy, 1, saturday));
        Assert.Equal(120_000m, SlotPriceCalculator.Calculate(
            policy,
            2,
            saturday));
    }

    [Fact]
    public async Task PricingRepositoryUsesLatestEffectivePolicyAndBasePriceForUnruledSlots()
    {
        await using var context = CreateContext();
        context.Facilities.Add(new Facility
        {
            Id = 1,
            Name = "SportHub",
            Address = "Address",
            Hotline = "0900000000"
        });
        context.Sports.Add(new Sport { Id = 1, SportCode = "TENNIS", SportName = "Tennis" });
        context.Courts.Add(new Court
        {
            Id = 1,
            FacilityId = 1,
            SportId = 1,
            CourtName = "Court 1",
        });
        context.TimeSlots.AddRange(
            new TimeSlot { Id = 1, SlotIndex = 1, StartTime = new TimeOnly(6, 0), EndTime = new TimeOnly(7, 0) },
            new TimeSlot { Id = 2, SlotIndex = 2, StartTime = new TimeOnly(7, 0), EndTime = new TimeOnly(8, 0) });
        context.PricePolicies.AddRange(
            new PricePolicy
            {
                Id = 1,
                FacilityId = 1,
                SportId = 1,
                EffectiveFrom = new DateOnly(2026, 1, 1),
                BasePrice = 100_000m,
                WeekendSurchargePercent = 10,
                PriceRuleDetails = [new PriceRuleDetail { Id = 1, PolicyId = 1, TimeSlotId = 1, HourlyRate = 80_000m }]
            },
            new PricePolicy
            {
                Id = 2,
                FacilityId = 1,
                SportId = 1,
                EffectiveFrom = new DateOnly(2026, 3, 1),
                BasePrice = 110_000m,
                WeekendSurchargePercent = 10,
                PriceRuleDetails = [new PriceRuleDetail { Id = 2, PolicyId = 2, TimeSlotId = 1, HourlyRate = 90_000m }]
            });
        await context.SaveChangesAsync();

        var prices = await new PricingRepository(context)
            .GetSlotPricesAsync(1, new DateOnly(2026, 4, 4));

        Assert.Equal(99_000m, prices[1]);
        Assert.Equal(121_000m, prices[2]);
    }

    [Fact]
    public async Task GetPricePolicyReturnsPolicyEffectiveOnRequestedDate()
    {
        await using var context = CreateContext();
        context.PricePolicies.Add(new PricePolicy
        {
            FacilityId = 4,
            SportId = 2,
            EffectiveFrom = new DateOnly(2026, 12, 1),
            BasePrice = 90_000m,
            WeekendSurchargePercent = 15,
            PriceRuleDetails = [new PriceRuleDetail { TimeSlotId = 3, HourlyRate = 110_000m, IsPeakHour = true }]
        });
        await context.SaveChangesAsync();
        var service = new PricingService(new UnitOfWork(context));

        var exact = await service.GetPricePolicyAsync(4, 2, new DateOnly(2026, 12, 1));
        var later = await service.GetPricePolicyAsync(4, 2, new DateOnly(2026, 12, 2));

        Assert.True(exact.HasPolicy);
        Assert.NotNull(exact.Policy);
        Assert.Equal(90_000m, exact.Policy.BasePrice);
        Assert.Equal(15m, exact.Policy.WeekendSurchargePercent);
        Assert.Equal(new PriceRuleDetailDto(3, 110_000m, true), Assert.Single(exact.Policy.Rules));
        Assert.True(later.HasPolicy);
        Assert.NotNull(later.Policy);
        Assert.Equal(90_000m, later.Policy.BasePrice);

        var beforeEffective = await service.GetPricePolicyAsync(4, 2, new DateOnly(2026, 11, 30));
        Assert.False(beforeEffective.HasPolicy);
        Assert.Null(beforeEffective.Policy);
    }

    private static SportHubDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SportHubDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new SportHubDbContext(options);
    }
}
