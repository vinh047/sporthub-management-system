using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SportHub.Application.Common;
using SportHub.Application.DTOs.CheckIn;
using SportHub.Application.DTOs.Facility;
using SportHub.Application.DTOs.Payment;
using SportHub.Application.DTOs.Pos;
using SportHub.Application.DTOs.Promotion;
using SportHub.Application.Interfaces.Services;
using SportHub.Application.Services;
using SportHub.Domain.Entities.Auth;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Entities.Facility;
using SportHub.Domain.Entities.Loyalty;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Entities.Player;
using SportHub.Domain.Entities.System;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;
using SportHub.Infrastructure.Persistence;
using SportHub.Infrastructure.Persistence.Repositories;

namespace SportHub.Tests;

/// <summary>Quy tắc đặt sân – thanh toán – ưu đãi – No-Show – bảo trì (UC06, UC10, UC12, UC13, UC22, UC23).</summary>
public sealed class BookingPaymentRulesTests
{
    private const int PlayerId = 5;
    private const int AdminId = 1;
    private const int StaffId = 2;

    [Theory]
    [InlineData(0, "Bronze")]
    [InlineData(499, "Bronze")]
    [InlineData(500, "Silver")]
    [InlineData(1500, "Gold")]
    [InlineData(3000, "Platinum")]
    public void Loyalty_tier_thresholds_follow_spec(int points, string expectedTier)
        => Assert.Equal(expectedTier, LoyaltyPolicy.ResolveTier(points));

    [Theory]
    [InlineData("Bronze", 0)]
    [InlineData("Silver", 3_000)]
    [InlineData("Gold", 5_000)]
    [InlineData("Platinum", 10_000)]
    [InlineData("Diamond", 10_000)]
    public void Tier_discount_is_3_5_10_percent(string tier, int expectedDiscount)
        => Assert.Equal(expectedDiscount, LoyaltyPolicy.CalculateTierDiscount(tier, 100_000m));

    [Theory]
    [InlineData(30.0, 100)]
    [InlineData(24.0, 100)]
    [InlineData(23.9, 50)]
    [InlineData(6.0, 50)]
    [InlineData(5.9, 0)]
    public void Cancellation_refund_policy_uses_24h_and_6h_marks(double hoursBefore, int expectedPercent)
        => Assert.Equal(expectedPercent, CancellationRefundPolicy.RefundPercent(TimeSpan.FromHours(hoursBefore), 24, 6));

    [Theory]
    [InlineData("0912345678", true)]
    [InlineData("+84 912 345 678", true)]
    [InlineData("02838123456", true)]
    [InlineData("0123", false)]
    [InlineData("abc", false)]
    public void Contact_phone_accepts_vietnam_mobile_and_landline(string phone, bool expected)
        => Assert.Equal(expected, PhoneNumberRules.IsValidContactPhone(phone));

    [Fact]
    public async Task Apply_code_stacks_with_tier_discount_and_is_released_when_unpaid_booking_is_cancelled()
    {
        var options = await CreateDatabaseAsync(tier: "Silver");
        var bookingId = await AddHeldBookingAsync(options, total: 100_000m, tierDiscount: 3_000m);
        using var context = new SportHubDbContext(options);
        using var uow = new UnitOfWork(context);
        var service = new PromotionService(uow);

        var result = await service.ApplyCodeAsync(new ApplyPromoCodeRequest(bookingId, "flat20k"), PlayerId);

        Assert.Equal(20_000m, result.DiscountAmount);
        Assert.Equal(3_000m, result.TierDiscountAmount);
        Assert.Equal(77_000m, result.FinalAmount);
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.ApplyCodeAsync(new ApplyPromoCodeRequest(bookingId, "FLAT20K"), PlayerId));

        var bookingService = new BookingService(uow, new PricingService(uow), new NullNotifier());
        await bookingService.CancelBookingAsync(bookingId, PlayerId, "Đổi lịch");

        var booking = await context.Bookings.SingleAsync(item => item.Id == bookingId);
        Assert.Equal(BookingStatus.Cancelled, booking.BookingStatus);
        Assert.Null(booking.UserVoucherId);
        Assert.Empty(await context.UserVouchers.ToListAsync());
    }

    [Fact]
    public async Task Apply_code_rejects_off_peak_voucher_outside_8_to_16()
    {
        var options = await CreateDatabaseAsync();
        var bookingId = await AddHeldBookingAsync(options, total: 100_000m, tierDiscount: 0m, timeSlotId: 2);
        using var context = new SportHubDbContext(options);
        var service = new PromotionService(new UnitOfWork(context));

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.ApplyCodeAsync(new ApplyPromoCodeRequest(bookingId, "OFFPEAK"), PlayerId));
    }

    [Fact]
    public async Task Checkout_auto_applies_best_voucher_and_allows_switching_without_losing_tier_discount()
    {
        var options = await CreateDatabaseAsync(tier: "Silver");
        var bookingId = await AddHeldBookingAsync(options, total: 100_000m, tierDiscount: 3_000m);
        using var context = new SportHubDbContext(options);
        context.UserVouchers.AddRange(
            new UserVoucher { Id = 101, UserId = PlayerId, PromotionId = 1 },
            new UserVoucher { Id = 102, UserId = PlayerId, PromotionId = 2 });
        await context.SaveChangesAsync();

        var service = new PromotionService(new UnitOfWork(context));
        var best = await service.ApplyBestVoucherAsync(bookingId, PlayerId);

        Assert.NotNull(best);
        Assert.Equal("OFFPEAK", best.PromoCode);
        Assert.Equal(30_000m, best.DiscountAmount);
        Assert.Equal(67_000m, best.FinalAmount);
        Assert.Equal(102, best.UserVoucherId);

        var changed = await service.RedeemAsync(new RedeemVoucherRequest(101, bookingId), PlayerId);

        Assert.Equal("FLAT20K", changed.PromoCode);
        Assert.Equal(20_000m, changed.DiscountAmount);
        Assert.Equal(3_000m, changed.TierDiscountAmount);
        Assert.Equal(77_000m, changed.FinalAmount);
        Assert.Equal(101, changed.UserVoucherId);
        Assert.True((await context.UserVouchers.SingleAsync(voucher => voucher.Id == 101)).IsUsed);
        Assert.False((await context.UserVouchers.SingleAsync(voucher => voucher.Id == 102)).IsUsed);
    }

    [Fact]
    public async Task Amount_based_voucher_selection_returns_best_savings_and_honors_customer_choice()
    {
        var options = await CreateDatabaseAsync();
        using var context = new SportHubDbContext(options);
        context.UserVouchers.AddRange(
            new UserVoucher { Id = 201, UserId = PlayerId, PromotionId = 1 },
            new UserVoucher { Id = 202, UserId = PlayerId, PromotionId = 2 });
        await context.SaveChangesAsync();

        var service = new PromotionService(new UnitOfWork(context));
        var eligible = await service.GetEligibleVouchersForAmountAsync(100_000m, PlayerId, isOffPeak: true);

        Assert.Equal(202, eligible[0].UserVoucherId);
        Assert.Equal(30_000m, eligible[0].DiscountAmount);
        var selected = await service.ApplyBestVoucherToAmountAsync(
            100_000m, PlayerId, userVoucherId: 201, isOffPeak: true);

        Assert.NotNull(selected);
        Assert.Equal("FLAT20K", selected.PromoCode);
        Assert.Equal(20_000m, selected.DiscountAmount);
        Assert.Equal(80_000m, selected.FinalAmount);
        Assert.True((await context.UserVouchers.SingleAsync(voucher => voucher.Id == 201)).IsUsed);
        Assert.False((await context.UserVouchers.SingleAsync(voucher => voucher.Id == 202)).IsUsed);
    }

    [Fact]
    public async Task No_show_scan_penalises_5_points_without_unrelated_lockout()
    {
        var options = await CreateDatabaseAsync(reputation: 55);
        var bookingId = await AddConfirmedBookingStartingAsync(options, VietnamTime.Now.AddMinutes(-75));
        using var context = new SportHubDbContext(options);
        var service = new BookingNoShowService(new UnitOfWork(context), new NullNotifier());

        var processed = await service.ScanAsync();

        Assert.Equal(1, processed);
        var booking = await context.Bookings.SingleAsync(item => item.Id == bookingId);
        var profile = await context.PlayerProfiles.Include(p => p.User).SingleAsync(p => p.UserId == PlayerId);
        Assert.Equal(BookingStatus.NoShow, booking.BookingStatus);
        Assert.Equal(50, profile.ReputationScore);
        Assert.True(profile.User.IsActive);
        Assert.Contains(await context.ReputationHistories.ToListAsync(), h => h.ScoreDelta == -5);
    }

    [Fact]
    public async Task No_show_scan_ignores_booking_before_its_final_slot_ends()
    {
        var options = await CreateDatabaseAsync();
        var bookingId = await AddConfirmedBookingStartingAsync(options, VietnamTime.Now.AddMinutes(-10));
        using (var setup = new SportHubDbContext(options))
        {
            var booking = await setup.Bookings.Include(item => item.Details).SingleAsync(item => item.Id == bookingId);
            var finalSlot = new TimeSlot
            {
                Id = 1001,
                SlotIndex = 3,
                StartTime = new TimeOnly(8, 0),
                EndTime = new TimeOnly(9, 0)
            };
            setup.TimeSlots.Add(finalSlot);
            booking.Details.Add(new BookingDetail
            {
                CourtId = 1,
                PlayDate = VietnamTime.Today.AddDays(1),
                TimeSlotId = finalSlot.Id,
                SlotPrice = 100_000m
            });
            await setup.SaveChangesAsync();
        }

        using var context = new SportHubDbContext(options);
        var service = new BookingNoShowService(new UnitOfWork(context), new NullNotifier());

        Assert.Equal(0, await service.ScanAsync());
    }

    [Fact]
    public async Task Reception_cannot_mark_booking_no_show_before_its_final_slot_ends()
    {
        var options = await CreateDatabaseAsync();
        var bookingId = await AddConfirmedBookingStartingAsync(options, VietnamTime.Now.AddDays(1));
        using var context = new SportHubDbContext(options);
        var service = new CheckInService(new UnitOfWork(context));

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.MarkNoShowAsync(bookingId, new MarkNoShowRequest(), StaffId, isAdmin: false));
    }

    [Theory]
    [InlineData(9, 59, false)]
    [InlineData(10, 0, true)]
    [InlineData(10, 1, true)]
    public void No_show_waits_until_the_final_booked_slot_ends(int hour, int minute, bool expected)
    {
        var playDate = new DateOnly(2026, 12, 7);
        var booking = new Booking
        {
            BookingStatus = BookingStatus.Confirmed,
            Details =
            [
                new BookingDetail
                {
                    PlayDate = playDate,
                    TimeSlot = new TimeSlot { StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(9, 0) }
                },
                new BookingDetail
                {
                    PlayDate = playDate,
                    TimeSlot = new TimeSlot { StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 0) }
                }
            ]
        };

        Assert.Equal(
            expected,
            BookingNoShowService.IsNoShow(booking, playDate.ToDateTime(new TimeOnly(hour, minute))));
    }

    [Fact]
    public void No_show_is_suppressed_when_any_slot_has_been_checked_in()
    {
        var playDate = new DateOnly(2026, 12, 7);
        var booking = new Booking
        {
            BookingStatus = BookingStatus.Confirmed,
            Details =
            [
                new BookingDetail
                {
                    PlayDate = playDate,
                    TimeSlot = new TimeSlot { StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(9, 0) },
                    CheckInLogs = [new CheckInLog()]
                },
                new BookingDetail
                {
                    PlayDate = playDate,
                    TimeSlot = new TimeSlot { StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 0) }
                }
            ]
        };

        Assert.False(BookingNoShowService.IsNoShow(booking, playDate.ToDateTime(new TimeOnly(10, 0))));
    }

    [Fact]
    public async Task Maintenance_lock_requires_confirmation_when_bookings_are_affected()
    {
        var options = await CreateDatabaseAsync();
        var playDate = VietnamTime.Today.AddDays(3);
        await AddHeldBookingAsync(options, 100_000m, 0m, playDate: playDate);
        using var context = new SportHubDbContext(options);
        var service = new CourtService(new UnitOfWork(context));
        var request = new LockCourtRequest(1, playDate, new TimeOnly(8, 0), new TimeOnly(10, 0), "Thay lưới");

        var preview = await service.PreviewMaintenanceAsync(request, AdminId);
        Assert.Single(preview.AffectedBookings);
        await Assert.ThrowsAsync<ConflictException>(() => service.LockCourtForMaintenanceAsync(request, AdminId));

        var locked = await service.LockCourtForMaintenanceAsync(request with { ConfirmAffectedBookings = true }, AdminId);
        Assert.True(locked.Id > 0);
        Assert.Single(await context.CourtMaintenances.ToListAsync());

        // Đơn bị ảnh hưởng phải được tự động hủy kèm bản ghi hủy (không để treo Confirmed rồi thành No-Show).
        var cancelled = await context.Bookings.Include(b => b.Cancellation).SingleAsync(b => b.Id == preview.AffectedBookings[0].BookingId);
        Assert.Equal(BookingStatus.Cancelled, cancelled.BookingStatus);
        Assert.NotNull(cancelled.Cancellation);
        Assert.Equal(0m, cancelled.Cancellation!.PenaltyAmount);
    }

    [Fact]
    public async Task Pos_booking_for_member_applies_tier_discount_and_staff_of_other_facility_is_forbidden()
    {
        var options = await CreateDatabaseAsync(tier: "Gold");
        using var context = new SportHubDbContext(options);
        var uow = new UnitOfWork(context);
        var service = new PosService(uow, new PricingService(uow));
        var request = new PosBookingRequest(1, VietnamTime.Today.AddDays(1), [1], "Nguyễn Văn A", "0912345678", 1, PlayerId);

        await Assert.ThrowsAsync<ForbiddenException>(() => service.CreateBookingAsync(request, staffUserId: 3, isAdmin: false));
        var result = await service.CreateBookingAsync(request, StaffId, isAdmin: false);

        Assert.Equal(100_000m, result.TotalAmount);
        Assert.Equal(5_000m, result.DiscountAmount);
        Assert.Equal(95_000m, result.FinalAmount);
        var booking = await context.Bookings.SingleAsync(item => item.Id == result.BookingId);
        Assert.Equal(BookingStatus.Confirmed, booking.BookingStatus);
    }

    [Fact]
    public async Task Counter_cannot_check_in_cancelled_booking()
    {
        var options = await CreateDatabaseAsync();
        var bookingId = await AddConfirmedBookingStartingAsync(options, VietnamTime.Now.AddMinutes(5));
        using (var setup = new SportHubDbContext(options))
        {
            (await setup.Bookings.SingleAsync(item => item.Id == bookingId)).BookingStatus = BookingStatus.Cancelled;
            await setup.SaveChangesAsync();
        }

        using var context = new SportHubDbContext(options);
        var detailId = await context.BookingDetails.Where(d => d.BookingId == bookingId).Select(d => d.Id).SingleAsync();
        var service = new CheckInService(new UnitOfWork(context));

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CheckInAsync(new CheckInRequest(detailId, "BookingCode"), StaffId, isAdmin: false));
    }

    private static async Task<DbContextOptions<SportHubDbContext>> CreateDatabaseAsync(
        string tier = "Bronze",
        int reputation = 100)
    {
        var options = new DbContextOptionsBuilder<SportHubDbContext>()
            .UseInMemoryDatabase($"booking-rules-{Guid.NewGuid():N}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var db = new SportHubDbContext(options);
        db.Facilities.AddRange(
            new Facility { Id = 1, Name = "SportHub Q7", Address = "123 Nguyễn Thị Thập", Hotline = "0900111222" },
            new Facility { Id = 2, Name = "SportHub Q1", Address = "1 Lê Lợi, Q1", Hotline = "0900111333" });
        db.Sports.Add(new Sport { Id = 1, SportCode = "BADMINTON", SportName = "Cầu lông" });
        db.Courts.Add(new Court { Id = 1, FacilityId = 1, SportId = 1, CourtName = "CL-01" });
        db.TimeSlots.AddRange(
            new TimeSlot { Id = 1, SlotIndex = 1, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(9, 0) },
            new TimeSlot { Id = 2, SlotIndex = 2, StartTime = new TimeOnly(18, 0), EndTime = new TimeOnly(19, 0), IsDefaultPeak = true });
        db.PricePolicies.Add(new PricePolicy
        {
            Id = 1, FacilityId = 1, SportId = 1, BasePrice = 100_000m,
            EffectiveFrom = new DateOnly(2025, 1, 1), IsActive = true
        });
        db.PaymentMethods.AddRange(
            new PaymentMethod { Id = 1, MethodCode = "CASH", MethodName = "Tiền mặt" },
            new PaymentMethod { Id = 2, MethodCode = "QR_TRANSFER", MethodName = "Chuyển khoản VietQR" });
        db.SystemSettings.AddRange(
            new SystemSetting { ParamKey = "HOLD_DURATION_MINUTES", ParamValue = "10" },
            new SystemSetting { ParamKey = "CANCELLATION_FREE_HOURS", ParamValue = "24" },
            new SystemSetting { ParamKey = "CANCELLATION_PENALTY_50PCT", ParamValue = "6" },
            new SystemSetting { ParamKey = "LOYALTY_POINTS_PER_100K", ParamValue = "10" });
        db.Roles.Add(new Role { Id = 1, RoleCode = "ADMIN", RoleName = "Admin" });
        db.Users.AddRange(
            new User { Id = AdminId, FullName = "Admin", PhoneNumber = "0900000001", PasswordHash = "x", UserRole = new UserRole { UserId = AdminId, RoleId = 1 } },
            new User
            {
                Id = StaffId, FullName = "Staff Q7", PhoneNumber = "0900000002", PasswordHash = "x",
                StaffProfile = new StaffProfile { UserId = StaffId, ManagedFacilityId = 1, Position = "Lễ tân" }
            },
            new User
            {
                Id = 3, FullName = "Staff Q1", PhoneNumber = "0900000003", PasswordHash = "x",
                StaffProfile = new StaffProfile { UserId = 3, ManagedFacilityId = 2, Position = "Lễ tân" }
            },
            new User
            {
                Id = PlayerId, FullName = "Người chơi", PhoneNumber = "0912345678", PasswordHash = "x",
                PlayerProfile = new PlayerProfile { UserId = PlayerId, ReputationScore = reputation, CurrentTier = tier }
            });
        var now = DateTime.UtcNow;
        db.Promotions.AddRange(
            new Promotion
            {
                Id = 1, PromoCode = "FLAT20K", Title = "Giảm 20k", DiscountType = "FixedAmount", DiscountValue = 20_000m,
                StartDate = now.AddDays(-1), EndDate = now.AddDays(10), UsageLimitPerUser = 1
            },
            new Promotion
            {
                Id = 2, PromoCode = "OFFPEAK", Title = "Giờ vàng", DiscountType = "Percentage", DiscountValue = 30m,
                StartDate = now.AddDays(-1), EndDate = now.AddDays(10), UsageLimitPerUser = 1, IsOffPeakOnly = true
            });
        await db.SaveChangesAsync();
        return options;
    }

    private static async Task<int> AddHeldBookingAsync(
        DbContextOptions<SportHubDbContext> options,
        decimal total,
        decimal tierDiscount,
        int timeSlotId = 1,
        DateOnly? playDate = null,
        DateTime? holdExpiresAt = null)
    {
        using var db = new SportHubDbContext(options);
        var booking = new Booking
        {
            BookingCode = BookingCodes.NewOnlineCode(),
            UserId = PlayerId,
            TotalAmount = total,
            DiscountAmount = tierDiscount,
            FinalAmount = total - tierDiscount,
            BookingStatus = BookingStatus.Held,
            HoldExpiresAt = holdExpiresAt ?? DateTime.UtcNow.AddMinutes(10),
            Details =
            [
                new BookingDetail
                {
                    CourtId = 1,
                    PlayDate = playDate ?? VietnamTime.Today.AddDays(5),
                    TimeSlotId = timeSlotId,
                    SlotPrice = total
                }
            ]
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return booking.Id;
    }

    private static async Task<int> AddConfirmedBookingStartingAsync(
        DbContextOptions<SportHubDbContext> options,
        DateTime vietnamStart)
    {
        using var db = new SportHubDbContext(options);
        var slot = new TimeSlot
        {
            Id = 100 + Random.Shared.Next(1000),
            SlotIndex = 99,
            StartTime = TimeOnly.FromDateTime(vietnamStart),
            EndTime = TimeOnly.FromDateTime(vietnamStart).AddHours(1)
        };
        db.TimeSlots.Add(slot);
        var booking = new Booking
        {
            BookingCode = BookingCodes.NewOnlineCode(),
            UserId = PlayerId,
            TotalAmount = 100_000m,
            FinalAmount = 100_000m,
            BookingStatus = BookingStatus.Confirmed,
            Details =
            [
                new BookingDetail
                {
                    CourtId = 1,
                    PlayDate = DateOnly.FromDateTime(vietnamStart),
                    TimeSlotId = slot.Id,
                    SlotPrice = 100_000m
                }
            ]
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return booking.Id;
    }

    private sealed class NullNotifier : ICourtStatusNotifier
    {
        public Task NotifySlotUpdatedAsync(int facilityId, int courtId, DateOnly date, int timeSlotId, string status)
            => Task.CompletedTask;
    }

}
