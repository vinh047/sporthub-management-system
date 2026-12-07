using SportHub.Application.DTOs.Player;

namespace SportHub.Application.Interfaces.Services;

public interface IPlayerRatingService
{
    Task<PlayerRatingDashboardDto> GetMyDashboardAsync(int userId, CancellationToken ct = default);
    /// <summary>
    /// Tính AI Skill Rating (+2 uy tín) cho trận giải đã hoàn tất. Tự chạy sau khi nhập set cuối;
    /// Admin gọi lại với acceptFlagged = true để chấp nhận trận đã bị gắn cờ bất thường sau khi kiểm tra thủ công.
    /// </summary>
    Task<MatchRatingResultDto> ApplyTournamentMatchAsync(int matchId, bool acceptFlagged = false, CancellationToken ct = default);
}
