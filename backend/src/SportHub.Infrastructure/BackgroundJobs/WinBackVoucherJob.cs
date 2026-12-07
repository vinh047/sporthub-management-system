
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
        var delay = TimeSpan.FromSeconds(45); // lần đầu: chạy bù ngay sau khi khởi động

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(delay, stoppingToken);
                await ProcessWinBackVouchersAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in WinBackVoucherJob");
            }

            delay = CrmJobSupport.DelayUntilNextMidnight();
            logger.LogInformation("WinBackVoucherJob next run in {Delay}", delay);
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

        var promotion = await CrmJobSupport.EnsurePromotionAsync(
            db, PromoCode, "Nhớ bạn quá, quay lại sân chơi nhé! - giảm 20%", 20m, cancellationToken);

        if (promotion is null)
        {
            logger.LogWarning(
                "Win-back promotion {PromoCode} is inactive or expired.",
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

            // Không tặng trùng: đã nhận voucher Win-back sau lần đặt sân gần nhất thì
            // phải phát sinh đơn mới rồi vắng tiếp 30 ngày mới được tặng lại.
            if (latestVoucherMap.TryGetValue(player.UserId, out var latestVoucherAt) &&
                lastBookingMap.TryGetValue(player.UserId, out var lastBookingAt) &&
                latestVoucherAt >= lastBookingAt)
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
                    },
                    cancellationToken);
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
}
