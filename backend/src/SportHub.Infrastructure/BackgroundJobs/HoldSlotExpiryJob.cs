using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Enums;
using SportHub.Infrastructure.Persistence;
using SportHub.Infrastructure.Persistence.Repositories;

namespace SportHub.Infrastructure.BackgroundJobs;

/// <summary>
/// Job chạy mỗi 1 phút (UC09) — hủy đơn Held quá hạn giữ chỗ (thêm 2 phút chờ IPN trễ),
/// trả voucher về ví và bắn SignalR nhả slot. Slot đã được coi là trống ngay khi HoldExpiresAt qua.
/// </summary>
public class HoldSlotExpiryJob(
    IServiceProvider services,
    ICourtStatusNotifier courtStatusNotifier,
    ILogger<HoldSlotExpiryJob> logger)
    : BackgroundService
{
    private static readonly TimeSpan GracePeriod = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("HoldSlotExpiryJob started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessExpiredBookingsAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in HoldSlotExpiryJob");
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }
    }

    public async Task ProcessExpiredBookingsAsync(CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportHubDbContext>();
        var promotions = new PromotionRepository(db);
        var expiredAt = DateTime.UtcNow - GracePeriod;
        var expiredIds = await db.Bookings
            .AsNoTracking()
            .Where(booking =>
                booking.BookingStatus == BookingStatus.Held &&
                booking.HoldExpiresAt != null &&
                booking.HoldExpiresAt < expiredAt)
            .Select(booking => booking.Id)
            .ToListAsync(cancellationToken);

        if (expiredIds.Count == 0) return;

        var released = new List<Booking>();
        foreach (var bookingId in expiredIds)
        {
            // Transaction riêng mỗi đơn: nếu IPN/xác nhận chuyển khoản vừa chuyển đơn sang Confirmed
            // thì đọc lại sẽ thấy và bỏ qua, không ghi đè thành Cancelled.
            await using var transaction = db.Database.IsRelational()
                ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                : null;

            var booking = await db.Bookings
                .Include(item => item.Details)
                    .ThenInclude(detail => detail.Court)
                .FirstOrDefaultAsync(item => item.Id == bookingId, cancellationToken);
            if (booking is null ||
                booking.BookingStatus != BookingStatus.Held ||
                booking.HoldExpiresAt is null ||
                booking.HoldExpiresAt >= expiredAt)
                continue;

            booking.BookingStatus = BookingStatus.Cancelled;
            await promotions.ReleaseVoucherForBookingAsync(booking);
            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);
            released.Add(booking);
        }

        logger.LogInformation("Expired {BookingCount} held bookings.", released.Count);

        var bookings = scope.ServiceProvider.GetRequiredService<IBookingRepository>();
        foreach (var detail in released.SelectMany(booking => booking.Details))
        {
            var status = await bookings.GetSlotStatusAsync(
                detail.CourtId,
                detail.PlayDate,
                detail.TimeSlotId);
            await courtStatusNotifier.NotifySlotUpdatedAsync(
                detail.Court.FacilityId,
                detail.CourtId,
                detail.PlayDate,
                detail.TimeSlotId,
                status);
        }
    }
}
