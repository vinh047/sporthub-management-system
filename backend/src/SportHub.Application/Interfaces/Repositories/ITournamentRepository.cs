using SportHub.Domain.Entities.Tournament;

namespace SportHub.Application.Interfaces.Repositories;

public interface ITournamentRepository : IRepository<Tournament>
{
    Task<List<Tournament>> GetByParticipantAsync(int userId);
    Task<IEnumerable<Tournament>> GetByFacilityAsync(int facilityId);
    Task<List<Tournament>> GetFilteredAsync(int? facilityId, int? sportId, string? status);
    Task<Tournament?> GetWithMatchesAsync(int tournamentId);
    /// <summary>Các trận của giải mà AI Rating đã gắn cờ bất thường và chưa được Admin chấp nhận.</summary>
    Task<HashSet<int>> GetRatingFlaggedMatchIdsAsync(int tournamentId, string flaggedPrefix);
    Task<Tournament?> GetByIdWithDetailsAsync(int tournamentId, bool asNoTracking = false);
    Task AddTeamAsync(TournamentTeam team);
    /// <summary>Đội đang chờ thanh toán (Registered) có ngày đăng ký trước mốc cắt; kèm VĐV và voucher.</summary>
    Task<List<TournamentTeam>> GetExpiringHoldTeamsAsync(int? tournamentId, DateTime registeredBefore);
    /// <summary>Sân con đang hoạt động của cơ sở cho đúng môn, sắp theo Id.</summary>
    Task<List<SportHub.Domain.Entities.Facility.Court>> GetSchedulableCourtsAsync(int facilityId, int sportId);
    /// <summary>Sân đã có trận của giải khác bắt đầu trong khoảng [start - 60 phút, end) (giờ Việt Nam).</summary>
    Task<bool> HasOtherTournamentMatchAsync(int courtId, DateTime start, DateTime end, int excludeTournamentId);
}
