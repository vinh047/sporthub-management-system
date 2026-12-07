using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SportHub.Application.Common;
using SportHub.Application.Interfaces.Services;
using SportHub.Infrastructure.Persistence;

namespace SportHub.Infrastructure.BackgroundJobs;

/// <summary>
/// UC24 - Kịch bản sinh nhật: chạy 00:00 hằng ngày (và một lần khi khởi động để bù lần lỡ),
/// tặng voucher giảm 50% cho người chơi có sinh nhật trong tuần hiện tại (Thứ 2 – Chủ nhật)
/// và gửi thông báo chúc mừng. Mỗi người chỉ nhận một voucher sinh nhật mỗi năm (không tặng trùng).
/// </summary>
public class BirthdayVoucherJob(
    IServiceProvider services,
    ILogger<BirthdayVoucherJob> logger)
    : BackgroundService
{
    private const string PromoCode = "BIRTHDAY50";
    private const string TemplateCode = "BIRTHDAY_VOUCHER";
    private const string AssignedReason = "BirthdayGift";
    /// <summary>Khoảng chống tặng trùng: một voucher sinh nhật trong vòng 300 ngày (an toàn qua giao thừa).</summary>
    private static readonly TimeSpan DuplicateWindow = TimeSpan.FromDays(300);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("BirthdayVoucherJob started");
        var delay = TimeSpan.FromSeconds(30); // lần đầu: chạy bù ngay sau khi khởi động

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(delay, stoppingToken);
                await ProcessBirthdayVouchersAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in BirthdayVoucherJob");
            }

            delay = CrmJobSupport.DelayUntilNextMidnight();
            logger.LogInformation("BirthdayVoucherJob next run in {Delay}", delay);
        }
    }

    /// <summary>Ngày sinh nhật của người chơi rơi vào năm của <paramref name="reference"/> (29/02 → 28/02 năm không nhuận).</summary>
    public static DateOnly BirthdayInYear(DateOnly dateOfBirth, int year)
    {
        var day = Math.Min(dateOfBirth.Day, DateTime.DaysInMonth(year, dateOfBirth.Month));
        return new DateOnly(year, dateOfBirth.Month, day);
    }

    /// <summary>Sinh nhật có rơi vào tuần (Thứ 2 – Chủ nhật) chứa ngày <paramref name="today"/> không.</summary>
    public static bool IsBirthdayInWeek(DateOnly dateOfBirth, DateOnly today)
    {
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var weekEnd = weekStart.AddDays(6);
        // Tuần có thể vắt qua năm mới: xét sinh nhật trong cả hai năm.
        foreach (var year in new[] { weekStart.Year, weekEnd.Year }.Distinct())
        {
            var birthday = BirthdayInYear(dateOfBirth, year);
            if (birthday >= weekStart && birthday <= weekEnd)
                return true;
        }
        return false;
    }

    /// <summary>Có thể gọi trực tiếp để kiểm thử việc cấp voucher.</summary>
    public async Task ProcessBirthdayVouchersAsync(
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<SportHubDbContext>();
        var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();

        var promotion = await CrmJobSupport.EnsurePromotionAsync(
            db, PromoCode, "Quà sinh nhật - giảm 50%", 50m, cancellationToken);
        if (promotion is null)
        {
            logger.LogWarning("Birthday promotion {PromoCode} is inactive or expired.", PromoCode);
            return;
        }

        var today = VietnamTime.Today;
        var candidates = await db.PlayerProfiles
            .Include(p => p.User)
            .Where(p => p.DateOfBirth.HasValue && p.User.IsActive)
            .ToListAsync(cancellationToken);
        var birthdayPlayers = candidates
            .Where(p => IsBirthdayInWeek(p.DateOfBirth!.Value, today))
            .ToList();

        if (birthdayPlayers.Count == 0)
        {
            logger.LogInformation("No players have birthday this week.");
            return;
        }

        var playerIds = birthdayPlayers.Select(p => p.UserId).ToList();
        var recentSince = DateTime.UtcNow - DuplicateWindow;
        var alreadyReceived = (await db.UserVouchers
            .Where(v => playerIds.Contains(v.UserId) &&
                        v.PromotionId == promotion.Id &&
                        v.CreatedAt >= recentSince)
            .Select(v => v.UserId)
            .Distinct()
            .ToListAsync(cancellationToken)).ToHashSet();

        var assignedCount = 0;
        foreach (var player in birthdayPlayers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!alreadyReceived.Add(player.UserId))
                continue;

            db.UserVouchers.Add(new Domain.Entities.Loyalty.UserVoucher
            {
                UserId = player.UserId,
                PromotionId = promotion.Id,
                AssignedReason = AssignedReason,
                IsUsed = false,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
            assignedCount++;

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
                    },
                    cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Could not send birthday notification to user {UserId}. Voucher was still assigned.",
                    player.UserId);
            }
        }

        logger.LogInformation("BirthdayVoucherJob completed. Assigned {Count} vouchers.", assignedCount);
    }
}
