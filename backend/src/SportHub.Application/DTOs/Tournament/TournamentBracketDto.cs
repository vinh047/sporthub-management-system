namespace SportHub.Application.DTOs.Tournament;

public record TournamentBracketDto(int TournamentId, string Name, string TournamentType,
    string Status, long Version, int BestOf, int? ChampionTeamId, string? ChampionTeamName,
    List<BracketMatchDto> Matches, List<RoundRobinStandingDto>? Standings = null);

/// <summary>Một dòng bảng xếp hạng thể thức vòng tròn.</summary>
public record RoundRobinStandingDto(int Rank, int TeamId, string TeamName, int Played, int Wins, int Losses,
    int SetsWon, int SetsLost, int PointsFor, int PointsAgainst);
