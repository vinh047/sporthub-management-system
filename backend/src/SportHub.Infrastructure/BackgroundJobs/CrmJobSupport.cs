using Microsoft.EntityFrameworkCore;
using SportHub.Application.Common;
using SportHub.Domain.Entities.Loyalty;
using SportHub.Infrastructure.Persistence;

namespace SportHub.Infrastructure.BackgroundJobs;

/// <summary>Phần dùng chung của các kịch bản CRM tự động (UC24).</summary>
internal static class CrmJobSupport
{
    /// <summary>Thời gian chờ đến 00:00 (giờ Việt Nam) kế tiếp.</summary>
    public static TimeSpan DelayUntilNextMidnight()
    {
        var now = VietnamTime.Now;
        return now.Date.AddDays(1) - now;
    }

    /// <summary>
    /// Lấy chương trình khuyến mãi CRM theo mã; chưa có thì tự tạo (giảm theo %, hiệu lực dài hạn)
    /// để job không âm thầm bỏ qua khi CSDL chưa seed mã.
    /// </summary>
    public static async Task<Promotion?> EnsurePromotionAsync(
        SportHubDbContext db,
        string promoCode,
        string title,
        decimal percent,
        CancellationToken cancellationToken)
    {
        var promotion = await db.Promotions.FirstOrDefaultAsync(p => p.PromoCode == promoCode, cancellationToken);
        var nowUtc = DateTime.UtcNow;
        if (promotion is null)
        {
            promotion = new Promotion
            {
                PromoCode = promoCode,
                Title = title,
                DiscountType = "Percentage",
                DiscountValue = percent,
                MinOrderAmount = 0,
                UsageLimitTotal = null,
                // Mỗi lần được tặng là một voucher trong ví; cho phép dùng qua nhiều năm/nhiều đợt.
                UsageLimitPerUser = 100,
                StartDate = nowUtc.Date,
                EndDate = nowUtc.Date.AddYears(10),
                IsActive = true
            };
            db.Promotions.Add(promotion);
            await db.SaveChangesAsync(cancellationToken);
            return promotion;
        }

        // Admin đã tắt hoặc hết hạn chương trình thì tôn trọng cấu hình, không phát voucher.
        return promotion.IsActive && promotion.StartDate <= nowUtc && promotion.EndDate >= nowUtc
            ? promotion
            : null;
    }
}
