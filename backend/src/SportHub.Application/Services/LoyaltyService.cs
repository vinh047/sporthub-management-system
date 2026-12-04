using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Loyalty;

namespace SportHub.Application.Services;

public class LoyaltyService(IUnitOfWork uow) : ILoyaltyService
{
    private const decimal AmountPerPoint = 10_000m;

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

        // 10.000 VNĐ = 1 điểm, làm tròn xuống
        var points = (int)Math.Floor(paidAmount / AmountPerPoint);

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