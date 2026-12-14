using SportHub.Domain.Entities.Tournament;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

/// <summary>
/// UC18/UC20 thể thức vòng tròn (Round Robin): mỗi cặp đội gặp nhau đúng một lần.
/// Dùng thuật toán xoay vòng (circle method): n đội (thêm 1 đội "nghỉ" nếu n lẻ) → n−1 lượt,
/// mỗi lượt n/2 trận; đội gặp đội "nghỉ" thì không tạo trận.
/// </summary>
public static class RoundRobinGenerator
{
    public const int MaxTeams = 32;

    public static List<TournamentMatch> Generate(int tournamentId, IReadOnlyList<int> teamIds)
    {
        if (teamIds.Count is < 2 or > MaxTeams || teamIds.Distinct().Count() != teamIds.Count)
            throw new ValidationException([$"Thể thức vòng tròn cần từ 2 đến {MaxTeams} đội khác nhau."]);

        var slots = teamIds.Select(id => (int?)id).ToList();
        if (slots.Count % 2 == 1) slots.Add(null);
        var n = slots.Count;
        var matches = new List<TournamentMatch>();

        for (var round = 1; round < n; round++)
        {
            var order = 0;
            for (var i = 0; i < n / 2; i++)
            {
                var home = slots[i];
                var away = slots[n - 1 - i];
                if (home is null || away is null) continue;
                // Đổi sân nhà / sân khách xen kẽ để đội cố định không luôn đứng Team1.
                var swap = i == 0 && round % 2 == 0;
                matches.Add(new TournamentMatch
                {
                    TournamentId = tournamentId,
                    RoundNumber = round,
                    MatchOrder = ++order,
                    Team1Id = swap ? away : home,
                    Team2Id = swap ? home : away,
                    Status = "Scheduled"
                });
            }
            // Giữ cố định phần tử đầu, xoay các phần tử còn lại một bước.
            var last = slots[n - 1];
            slots.RemoveAt(n - 1);
            slots.Insert(1, last);
        }
        return matches;
    }

    /// <summary>
    /// Bảng xếp hạng: thắng nhiều trận hơn → hiệu số set → hiệu số điểm → mã đội nhỏ hơn.
    /// </summary>
    public static IReadOnlyList<RoundRobinStanding> Standings(IEnumerable<TournamentTeam> teams, IEnumerable<TournamentMatch> matches)
    {
        var table = teams.ToDictionary(t => t.Id, t => new RoundRobinStanding(t.Id, t.TeamName));
        foreach (var match in matches.Where(m => m.Status is "Completed" or "Forfeit" && m.Team1Id.HasValue && m.Team2Id.HasValue))
        {
            if (!table.TryGetValue(match.Team1Id!.Value, out var first) || !table.TryGetValue(match.Team2Id!.Value, out var second))
                continue;
            first.Played++;
            second.Played++;
            foreach (var set in match.Sets)
            {
                first.PointsFor += set.Team1Points;
                first.PointsAgainst += set.Team2Points;
                second.PointsFor += set.Team2Points;
                second.PointsAgainst += set.Team1Points;
                if (set.Team1Points > set.Team2Points) { first.SetsWon++; second.SetsLost++; }
                else { second.SetsWon++; first.SetsLost++; }
            }
            if (match.WinnerTeamId == first.TeamId) { first.Wins++; second.Losses++; }
            else if (match.WinnerTeamId == second.TeamId) { second.Wins++; first.Losses++; }
        }
        return table.Values
            .OrderByDescending(s => s.Wins)
            .ThenByDescending(s => s.SetsWon - s.SetsLost)
            .ThenByDescending(s => s.PointsFor - s.PointsAgainst)
            .ThenBy(s => s.TeamId)
            .ToList();
    }
}

public sealed class RoundRobinStanding(int teamId, string teamName)
{
    public int TeamId { get; } = teamId;
    public string TeamName { get; } = teamName;
    public int Played { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int SetsWon { get; set; }
    public int SetsLost { get; set; }
    public int PointsFor { get; set; }
    public int PointsAgainst { get; set; }
}
