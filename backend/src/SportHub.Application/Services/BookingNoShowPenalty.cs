using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Entities.Player;
using SportHub.Domain.Enums;

namespace SportHub.Application.Services;

/// <summary>
/// Đánh vắng một đơn (UC12): chuyển NoShow, trừ 5 điểm uy tín, ghi ReputationHistories,
/// khóa tài khoản khi uy tín dưới 40. Không gọi SaveChanges — nơi gọi tự lưu.
/// </summary>
public static class BookingNoShowPenalty
{
    public const int ReputationPenalty = -5;

    public static async Task ApplyAsync(IUnitOfWork uow, Booking booking, string reason)
    {
        booking.BookingStatus = BookingStatus.NoShow;
        booking.HoldExpiresAt = null;

        if (booking.UserId is not int userId)
            return;

        var profile = await uow.PlayerProfiles.GetByUserIdAsync(userId);
        if (profile is null)
            return;

        profile.TotalNoShows += 1;
        var score = ReputationRules.Apply(profile, ReputationPenalty);
        await uow.CheckIns.AddReputationHistoryAsync(new ReputationHistory
        {
            UserId = userId,
            ScoreDelta = ReputationPenalty,
            Reason = reason.Length <= 500 ? reason : reason[..500],
            RelatedBookingId = booking.Id
        });

        if (ReputationRules.ShouldLockAccount(score) && profile.User is not null)
            profile.User.IsActive = false;
    }
}
