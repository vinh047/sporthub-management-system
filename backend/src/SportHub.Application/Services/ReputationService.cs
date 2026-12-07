using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Player;

namespace SportHub.Application.Services;

/// <summary>
/// Cộng/trừ điểm uy tín và tự khóa tài khoản khi dưới 40.
/// Không gọi SaveChanges — nơi gọi lưu cùng các thay đổi khác.
/// </summary>
public class ReputationService(IUnitOfWork uow) : IReputationService
{
    public async Task AddDeltaAsync(int userId, int delta, string reason, int? relatedBookingId = null)
    {
        if (delta == 0)
            return;

        var profile = await uow.PlayerProfiles.GetByUserIdAsync(userId);
        if (profile is null)
            return;

        var score = ReputationRules.Apply(profile, delta);
        await uow.CheckIns.AddReputationHistoryAsync(new ReputationHistory
        {
            UserId = userId,
            ScoreDelta = delta,
            Reason = reason,
            RelatedBookingId = relatedBookingId
        });

        if (ReputationRules.ShouldLockAccount(score) && profile.User is not null)
            profile.User.IsActive = false;
    }

    public async Task<int> GetScoreAsync(int userId)
        => (await uow.PlayerProfiles.GetByUserIdAsync(userId))?.ReputationScore ?? ReputationRules.MaxScore;
}
