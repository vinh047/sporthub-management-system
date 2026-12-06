using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Loyalty;
using System.Globalization;

namespace SportHub.Application.Services;

public class LoyaltyService(IUnitOfWork uow) : ILoyaltyService
{
    private static string GetTier(int points)
    {
        return points switch
        {
            >= 3000 => "Platinum",
            >= 1500 => "Gold",
            >= 500 => "Silver",
            _ => "Bronze"
        };
    }

    public async Task<int> AwardPointsAsync(
        int userId,
        int bookingId,
        decimal paidAmount,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || bookingId <= 0 || paidAmount <= 0)
            return 0;

        // Kiểm tra booking đã được tích điểm chưa
        var alreadyAwarded =
            await uow.LoyaltyHistories.ExistsForBookingAsync(
                userId,
                bookingId,
                cancellationToken);

        if (alreadyAwarded)
            return 0;

        var pointsPer100KSetting = await uow.SystemSettings.GetByKeyAsync("LOYALTY_POINTS_PER_100K");
        if (pointsPer100KSetting is null ||
            !int.TryParse(
                pointsPer100KSetting.ParamValue,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var pointsPer100K) ||
            pointsPer100K < 0)
            throw new InvalidOperationException("System setting 'LOYALTY_POINTS_PER_100K' is missing or invalid.");

        var points = (int)Math.Floor(paidAmount / 100_000m * pointsPer100K);

        if (points <= 0)
            return 0;

        var profile = await uow.PlayerProfiles.GetByUserIdAsync(userId);

        if (profile is null)
            return 0;

        // Cộng điểm
        profile.LoyaltyPoints += points;

        // Cập nhật hạng
        profile.CurrentTier = GetTier(profile.LoyaltyPoints);

        uow.PlayerProfiles.Update(profile);

        // Ghi lịch sử
        await uow.LoyaltyHistories.AddAsync(new LoyaltyHistory
        {
            UserId = userId,
            PointsChanged = points,
            Reason = $"Booking #{bookingId} payment reward",
            RelatedBookingId = bookingId,
            CreatedAt = DateTime.UtcNow
        });

        return points;
    }
}