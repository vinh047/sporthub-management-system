using SportHub.Domain.Entities.Player;

namespace SportHub.Application.Services;

/// <summary>Thang điểm uy tín (mục 3.4).</summary>
public static class ReputationRules
{
    public const int MaxScore = 100;
    public const int CompletedMatchBonus = 2;
    public const int NoShowPenalty = -20;
    public const int AccountLockThreshold = 40;

    /// <summary>Cộng/trừ điểm, giữ trong khoảng 0–100. Trả về điểm mới.</summary>
    public static int Apply(PlayerProfile profile, int delta)
    {
        profile.ReputationScore = Math.Clamp(profile.ReputationScore + delta, 0, MaxScore);
        return profile.ReputationScore;
    }

    public static bool ShouldLockAccount(int score) => score < AccountLockThreshold;
}
