using SportHub.Application.DTOs.Tournament;

namespace SportHub.Application.Interfaces.Services;

public interface ITournamentBracketService
{
    Task<TournamentBracketDto> GetAsync(int tournamentId);
    /// <param name="seedingMode">Registration (mặc định) | Random | SkillRating.</param>
    Task<TournamentBracketDto> GenerateAsync(int tournamentId, int userId, bool isAdmin, string? seedingMode = null);
    Task<TournamentBracketDto> RecordSetAsync(int tournamentId, int matchId, int setNumber,
        RecordTournamentSetRequest request, int userId, bool isAdmin);
    Task<TournamentBracketDto> ForfeitMatchAsync(int tournamentId, int matchId,
        ForfeitMatchRequest request, int userId, bool isAdmin);
    Task<TournamentBracketDto> DisqualifyTeamAsync(int tournamentId, int teamId,
        DisqualifyTeamRequest request, int userId, bool isAdmin);
}
