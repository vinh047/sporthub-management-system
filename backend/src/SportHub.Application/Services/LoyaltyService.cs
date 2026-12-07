using System.Globalization;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Loyalty;

namespace SportHub.Application.Services;

/// <summary>
/// Tích điểm Loyalty khi đơn thanh toán thành công (UC23 bước g) và tự xét hạng.
/// Mặc định 10.000đ = 1 điểm (tham số LOYALTY_POINTS_PER_100K = 10). Không gọi SaveChanges.
/// </summary>
public class LoyaltyService(IUnitOfWork uow) : ILoyaltyService
{
    private const string PointsPer100KSettingKey = "LOYALTY_POINTS_PER_100K";
    private const int DefaultPointsPer100K = 10;

    public async Task<int> AwardPointsAsync(
        int userId,
        int bookingId,
        decimal paidAmount,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || bookingId <= 0 || paidAmount <= 0)
            return 0;

        // Mỗi đơn chỉ được tích điểm một lần (thanh toán online, tại quầy hay khi check-out).
        if (await uow.LoyaltyHistories.ExistsForBookingAsync(userId, bookingId, cancellationToken))
            return 0;

        var pointsPer100K = await GetPointsPer100KAsync();
        var points = (int)Math.Floor(paidAmount / 100_000m * pointsPer100K);
        if (points <= 0)
            return 0;

        var profile = await uow.PlayerProfiles.GetByUserIdAsync(userId);
        if (profile is null)
            return 0;

        profile.LoyaltyPoints += points;
        profile.CurrentTier = LoyaltyPolicy.ResolveTier(profile.LoyaltyPoints);

        await uow.LoyaltyHistories.AddAsync(new LoyaltyHistory
        {
            UserId = userId,
            PointsChanged = points,
            Reason = $"Tích điểm thanh toán đơn đặt sân #{bookingId}",
            RelatedBookingId = bookingId,
            CreatedAt = DateTime.UtcNow
        });

        return points;
    }

    private async Task<int> GetPointsPer100KAsync()
    {
        var setting = await uow.SystemSettings.GetByKeyAsync(PointsPer100KSettingKey);
        return setting is not null &&
               int.TryParse(setting.ParamValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) &&
               value >= 0
            ? value
            : DefaultPointsPer100K;
    }
}
