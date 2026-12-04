
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SportHub.Application.Interfaces.Services;
using SportHub.Infrastructure.Persistence;

namespace SportHub.Infrastructure.BackgroundJobs;

/// <summary>
/// Chạy mỗi ngày, cấp voucher sinh nhật 50% cho người chơi.
/// Mỗi người chỉ nhận một voucher sinh nhật trong một năm.
/// </summary>
public class BirthdayVoucherJob(
    IServiceProvider services,
    ILogger<BirthdayVoucherJob> logger)
    : BackgroundService
{
    private const string PromoCode = "BIRTHDAY50";
    private const string TemplateCode = "BIRTHDAY_VOUCHER";
    private const string AssignedReason = "BirthdayGift";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("BirthdayVoucherJob started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var delay = GetDelayUntilNextRun();
                logger.LogInformation(
                    "BirthdayVoucherJob next run in {Delay}",
                    delay);

                await Task.Delay(delay, stoppingToken);

                if (stoppingToken.IsCancellationRequested)
                    break;

                await ProcessBirthdayVouchersAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in BirthdayVoucherJob");

                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Có thể gọi trực tiếp để kiểm thử việc cấp voucher.
    /// </summary>
    public async Task ProcessBirthdayVouchersAsync(
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SportHubDbContext>();

        var notificationService = scope.ServiceProvider
            .GetRequiredService<INotificationService>();

        var vietnamTime = GetVietnamTime();
        var today = DateOnly.FromDateTime(vietnamTime);
        var yearStartUtc = new DateTime(
            vietnamTime.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextYearStartUtc = yearStartUtc.AddYears(1);

        var nowUtc = DateTime.UtcNow;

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
                "Birthday promotion {PromoCode} is missing, inactive or expired.",
                PromoCode);
            return;
        }

        var birthdayPlayers = await db.PlayerProfiles
            .Include(p => p.User)
            .Where(p =>
                p.DateOfBirth.HasValue &&
                p.DateOfBirth.Value.Month == today.Month &&
                p.DateOfBirth.Value.Day == today.Day &&
                p.User.IsActive)
            .ToListAsync(cancellationToken);

        if (birthdayPlayers.Count == 0)
        {
            logger.LogInformation("No players have birthday today.");
            return;
        }

        var playerIds = birthdayPlayers
            .Select(p => p.UserId)
            .ToList();

        var alreadyReceived = await db.UserVouchers
            .Where(v =>
                playerIds.Contains(v.UserId) &&
                v.PromotionId == promotion.Id &&
                v.CreatedAt >= yearStartUtc &&
                v.CreatedAt < nextYearStartUtc)
            .Select(v => v.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var alreadyReceivedSet = alreadyReceived.ToHashSet();

        var assignedCount = 0;

        foreach (var player in birthdayPlayers)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (alreadyReceivedSet.Contains(player.UserId))
                continue;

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
            alreadyReceivedSet.Add(player.UserId);

            try
            {
                await notificationService.SendToUserAsync(
                    player.UserId,
                    TemplateCode,
                    new Dictionary<string, string>
                    {
                        ["FullName"] = player.User.FullName,
                        ["Discount"] = "50",
                        ["PromoCode"] = PromoCode
                    });
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Could not send birthday notification to user {UserId}. Voucher was still assigned.",
                    player.UserId);
            }
        }

        logger.LogInformation(
            "BirthdayVoucherJob completed. Assigned {Count} vouchers.",
            assignedCount);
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

    private static TimeSpan GetDelayUntilNextRun()
    {
        var now = GetVietnamTime();

        var nextRun = now.Date.AddDays(1).AddMinutes(5);

        return nextRun - now;
    }
}
