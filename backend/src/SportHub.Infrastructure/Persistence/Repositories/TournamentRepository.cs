using Microsoft.EntityFrameworkCore;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.Facility;
using SportHub.Domain.Entities.Tournament;

namespace SportHub.Infrastructure.Persistence.Repositories;

public class TournamentRepository(SportHubDbContext context)
    : Repository<Tournament>(context), ITournamentRepository
{
    public async Task<List<Tournament>> GetByParticipantAsync(int userId)
        => await _dbSet.AsNoTracking()
            .Where(t => t.Teams.Any(team => team.Athletes.Any(a => a.UserId == userId)))
            .Include(t => t.Facility)
            .Include(t => t.Sport)
            .Include(t => t.Teams).ThenInclude(team => team.Athletes).ThenInclude(a => a.User).ThenInclude(u => u.PlayerProfile)
            .Include(t => t.Matches).ThenInclude(m => m.Court)
            .Include(t => t.Matches).ThenInclude(m => m.Team1)
            .Include(t => t.Matches).ThenInclude(m => m.Team2)
            .AsSplitQuery()
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();

    public async Task<IEnumerable<Tournament>> GetByFacilityAsync(int facilityId)
        => await _dbSet
            .AsNoTracking()
            .Where(t => t.FacilityId == facilityId)
            .Include(t => t.Facility)
            .Include(t => t.Sport)
            .Include(t => t.Teams)
            .OrderByDescending(t => t.StartDate)
            .ToListAsync();

    public async Task<List<Tournament>> GetFilteredAsync(int? facilityId, int? sportId, string? status)
    {
        var query = _dbSet
            .AsNoTracking()
            .Include(t => t.Facility)
            .Include(t => t.Sport)
            .Include(t => t.Teams)
            .AsQueryable();

        if (facilityId.HasValue)
            query = query.Where(t => t.FacilityId == facilityId.Value);

        if (sportId.HasValue)
            query = query.Where(t => t.SportId == sportId.Value);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(t => t.Status == status.Trim());

        return await query
            .OrderByDescending(t => t.StartDate)
            .ThenByDescending(t => t.Id)
            .ToListAsync();
    }

    public async Task<HashSet<int>> GetRatingFlaggedMatchIdsAsync(int tournamentId, string flaggedPrefix)
    {
        var rows = await _context.SkillRatingHistories.AsNoTracking()
            .Where(h => h.TournamentMatchId != null && h.TournamentMatch!.TournamentId == tournamentId)
            .Select(h => new { MatchId = h.TournamentMatchId!.Value, h.ChangeReason })
            .ToListAsync();
        // Trận bị gắn cờ: mọi bản ghi lịch sử của trận đều mang tiền tố cờ (chưa có lần tính điểm thật).
        return rows.GroupBy(r => r.MatchId)
            .Where(g => g.All(r => (r.ChangeReason ?? string.Empty).StartsWith(flaggedPrefix, StringComparison.Ordinal)))
            .Select(g => g.Key)
            .ToHashSet();
    }

    public async Task<Tournament?> GetWithMatchesAsync(int tournamentId)
        => await _dbSet
            .Include(t => t.Facility)
            .Include(t => t.Teams).ThenInclude(team => team.Athletes).ThenInclude(a => a.User).ThenInclude(u => u.PlayerProfile)
            .Include(t => t.Matches).ThenInclude(m => m.Sets)
            .Include(t => t.Matches).ThenInclude(m => m.Court)
            .AsSplitQuery()
            .FirstOrDefaultAsync(t => t.Id == tournamentId);

    public async Task<Tournament?> GetByIdWithDetailsAsync(int tournamentId, bool asNoTracking = false)
    {
        var query = _dbSet.AsQueryable();
        if (asNoTracking)
            query = query.AsNoTracking();

        return await query
            .Include(t => t.Facility)
            .Include(t => t.Sport)
            .Include(t => t.Teams).ThenInclude(team => team.Athletes).ThenInclude(a => a.User).ThenInclude(u => u.PlayerProfile)
            .Include(t => t.Teams).ThenInclude(team => team.UserVoucher).ThenInclude(voucher => voucher.Promotion)
            .Include(t => t.Matches).ThenInclude(m => m.Court)
            .Include(t => t.Matches).ThenInclude(m => m.Team1)
            .Include(t => t.Matches).ThenInclude(m => m.Team2)
            .FirstOrDefaultAsync(t => t.Id == tournamentId);
    }

    public async Task AddTeamAsync(TournamentTeam team)
        => await _context.TournamentTeams.AddAsync(team);

    public async Task<List<TournamentTeam>> GetExpiringHoldTeamsAsync(int? tournamentId, DateTime registeredBefore)
    {
        var query = _context.TournamentTeams
            .Include(team => team.Athletes).ThenInclude(a => a.User)
            .Include(team => team.UserVoucher)
            .Where(team => team.Status == "Registered" && team.RegistrationDate <= registeredBefore);
        if (tournamentId.HasValue)
            query = query.Where(team => team.TournamentId == tournamentId.Value);
        return await query.OrderBy(team => team.Id).Take(200).ToListAsync();
    }

    public async Task<List<Court>> GetSchedulableCourtsAsync(int facilityId, int sportId)
        => await _context.Courts.AsNoTracking()
            .Where(c => c.FacilityId == facilityId && c.SportId == sportId && c.IsActive)
            .OrderBy(c => c.Id)
            .ToListAsync();

    public Task<bool> HasOtherTournamentMatchAsync(int courtId, DateTime start, DateTime end, int excludeTournamentId)
        => _context.TournamentMatches.AnyAsync(m =>
            m.TournamentId != excludeTournamentId && m.CourtId == courtId &&
            m.ScheduledStartTime.HasValue &&
            m.ScheduledStartTime.Value > start.AddHours(-1) && m.ScheduledStartTime.Value < end);
}
