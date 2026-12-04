
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Enums;
using SportHub.Infrastructure.Persistence;

namespace SportHub.Infrastructure.BackgroundJobs;

/// <summary>
/// Chạy mỗi ngày, cấp voucher giảm 20% cho người chơi
/// không có booking hợp lệ trong 30 ngày gần nhất.
/// </summary>
public class WinBackVoucherJob(
    IServiceProvider services,
    ILogger<WinBackVoucherJob> logger)
    : BackgroundService
{
    private const string PromoCode = "WINBACK20";
    private const string TemplateCode = "WINBACK_VOUCHER";
    private const string AssignedReason = "WinBack";
    private const int InactiveDays = 30;

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        logger.LogInformation("WinBackVoucherJob started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var delay = GetDelayUntilNextRun();

                logger.LogInformation(
                    "WinBackVoucherJob next run in {Delay}",
                    delay);

                await Task.Delay(delay, stoppingToken);

                if (stoppingToken.IsCancellationRequested)
                    break;

                await ProcessWinBackVouchersAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in WinBackVoucherJob");

                try
                {
                    await Task.Delay(
                        TimeSpan.FromMinutes(5),
                        stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Xử lý cấp voucher Win-back.
    /// </summary>
    public async Task ProcessWinBackVouchersAsync(
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SportHubDbContext>();

        var notificationService = scope.ServiceProvider
            .GetRequiredService<INotificationService>();

        var nowUtc = DateTime.UtcNow;
        var inactiveBefore = nowUtc.AddDays(-InactiveDays);

        var promotion = await db.Promotions
            .FirstOrDefaultAsync(
                p => p.PromoCode == PromoCode &&
                     p.IsActive &&
                     p.StartDate <= nowUtc &&
                     p.EndDate >= nowUtc,
                cancellationToken);

        if (promotion is null)
        {
            logger.LogWarning(
                "Win-back promotion {PromoCode} is missing, inactive or expired.",
                PromoCode);
            return;
        }

        // Lấy những người chơi có ít nhất một booking hợp lệ
        // và booking hợp lệ gần nhất đã cách đây ít nhất 30 ngày.
        var eligiblePlayers = await db.PlayerProfiles
            .Include(p => p.User)
            .Where(p =>
                p.User.IsActive &&
                db.Bookings.Any(b =>
                    b.UserId == p.UserId &&
                    (b.BookingStatus == BookingStatus.Confirmed ||
                     b.BookingStatus == BookingStatus.Completed)) &&
                !db.Bookings.Any(b =>
                    b.UserId == p.UserId &&
                    (b.BookingStatus == BookingStatus.Confirmed ||
                     b.BookingStatus == BookingStatus.Completed) &&
                    b.CreatedAt >= inactiveBefore))
            .ToListAsync(cancellationToken);

        if (eligiblePlayers.Count == 0)
        {
            logger.LogInformation(
                "No players are eligible for win-back vouchers.");
            return;
        }

        var playerIds = eligiblePlayers
            .Select(p => p.UserId)
            .ToList();

        // Lấy voucher WinBack mới nhất của mỗi người chơi.
        var latestWinBackVouchers = await db.UserVouchers
            .Where(v =>
                playerIds.Contains(v.UserId) &&
                v.PromotionId == promotion.Id)
            .GroupBy(v => v.UserId)
            .Select(group => new
            {
                UserId = group.Key,
                LatestCreatedAt = group.Max(v => v.CreatedAt)
            })
            .ToListAsync(cancellationToken);

        var latestVoucherMap = latestWinBackVouchers
            .ToDictionary(
                v => v.UserId,
                v => v.LatestCreatedAt);

        // Lấy thời gian booking hợp lệ gần nhất.
        var lastValidBookings = await db.Bookings
            .Where(b =>
                b.UserId.HasValue &&
                playerIds.Contains(b.UserId.Value) &&
                (b.BookingStatus == BookingStatus.Confirmed ||
                 b.BookingStatus == BookingStatus.Completed))
            .GroupBy(b => b.UserId!.Value)
            .Select(group => new
            {
                UserId = group.Key,
                LastBookingAt = group.Max(b => b.CreatedAt)
            })
            .ToListAsync(cancellationToken);

        var lastBookingMap = lastValidBookings
            .ToDictionary(
                b => b.UserId,
                b => b.LastBookingAt);

        var assignedCount = 0;

        foreach (var player in eligiblePlayers)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Nếu đã nhận voucher sau lần booking gần nhất,
            // người chơi chưa tạo chu kỳ Win-back mới.
            if (latestVoucherMap.ContainsKey(player.UserId))
            {
                continue;
            }

            var voucher = new Domain.Entities.Loyalty.UserVoucher
            {
                UserId = player.UserId,
                PromotionId = promotion.Id,
                AssignedReason = AssignedReason,
                IsUsed = false,
                CreatedAt = DateTime.UtcNow
            };

            db.UserVouchers.Add(voucher);
            await db.SaveChangesAsync(cancellationToken);

            assignedCount++;

            // Cập nhật ngay để tránh cấp lại trong cùng lần chạy.
            latestVoucherMap[player.UserId] = voucher.CreatedAt;

            try
            {
                await notificationService.SendToUserAsync(
                    player.UserId,
                    TemplateCode,
                    new Dictionary<string, string>
                    {
                        ["FullName"] = player.User.FullName,
                        ["Discount"] = "20",
                        ["PromoCode"] = PromoCode
                    });
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Could not send win-back notification to user {UserId}. Voucher was still assigned.",
                    player.UserId);
            }
        }

        logger.LogInformation(
            "WinBackVoucherJob completed. Assigned {Count} vouchers.",
            assignedCount);
    }

    private static TimeSpan GetDelayUntilNextRun()
    {
        var now = GetVietnamTime();
        var nextRun = now.Date.AddDays(1).AddMinutes(10);

        return nextRun - now;
    }

    private static DateTime GetVietnamTime()
    {
        TimeZoneInfo timeZone;

        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(
                "Asia/Ho_Chi_Minh");
        }
        catch (TimeZoneNotFoundException)
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(
                "SE Asia Standard Time");
        }

        return TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.UtcNow,
            timeZone);
    }
}
