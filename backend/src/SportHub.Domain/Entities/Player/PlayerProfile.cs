using SportHub.Domain.Entities.Auth;

namespace SportHub.Domain.Entities.Player;

public class PlayerProfile
{
    public int UserId { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public int ReputationScore { get; set; } = 100;

    public decimal NumericSkillRating { get; set; } = 2.00m;

    public string SkillLevel { get; set; } = "Beginner";

    public int TotalMatchesPlayed { get; set; } = 0;
    public int TotalNoShows { get; set; } = 0;

    public int LoyaltyPoints { get; set; } = 0;

    public string CurrentTier { get; set; } = "Bronze";

    public User User { get; set; } = null!;
    public ICollection<SkillRatingHistory> SkillRatingHistories { get; set; } = [];
    public ICollection<ReputationHistory> ReputationHistories { get; set; } = [];
}
