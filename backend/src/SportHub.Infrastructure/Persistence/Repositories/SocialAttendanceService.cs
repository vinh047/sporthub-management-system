    using System.Data;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.Logging;
    using SportHub.Application.DTOs.Social;
    using SportHub.Application.Interfaces.Services;
    using SportHub.Application.Services;
    using SportHub.Domain.Entities.Social;
    using SportHub.Domain.Entities.Player;
    using SportHub.Domain.Exceptions;

    namespace SportHub.Infrastructure.Persistence.Repositories;

    // Attendance-specific persistence: one serializable transaction protects each state change.
    public class SocialAttendanceService(SportHubDbContext db, ILogger<SocialAttendanceService> logger) : ISocialAttendanceService
    {
        private async Task<SocialSession> AuthorizedSessionAsync(int sessionId, int managerId, CancellationToken ct)
        {
            var manager = await db.Users.Include(u => u.UserRole).ThenInclude(r => r!.Role)
                .Include(u => u.StaffProfile).FirstOrDefaultAsync(u => u.Id == managerId, ct);
            if (manager is null || !manager.IsActive || manager.UserRole?.Role.RoleCode is not ("ADMIN" or "STAFF"))
                throw new ForbiddenException("Chỉ Admin hoặc Staff được check-in Social.");
            var session = await db.SocialSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct)
                ?? throw new NotFoundException("Buổi Social", sessionId);
            if (manager.UserRole.Role.RoleCode != "ADMIN" && manager.StaffProfile?.ManagedFacilityId != session.FacilityId)
                throw new ForbiddenException("Bạn không có quyền quản lý cơ sở này.");
            return session;
        }

        private static SocialAttendeeDto Map(SocialParticipant p, SocialSession s, DateTime now) =>
            new(p.Id, p.UserId, p.User.FullName, p.Status, p.PaidAmount,
                SocialAttendancePolicy.CanCheckIn(s, p.Status, now),
                SocialTicketPolicy.TicketCode(p.Id), p.User.PhoneNumber);

        public async Task<SocialAttendanceDto> ListAsync(int sessionId, int managerId, CancellationToken ct = default)
        {
            var session = await AuthorizedSessionAsync(sessionId, managerId, ct);
            var people = await db.SocialParticipants.AsNoTracking().Include(p => p.User)
                .Where(p => p.SessionId == sessionId).OrderBy(p => p.User.FullName).ThenBy(p => p.Id).ToListAsync(ct);
            var now = DateTime.UtcNow;
            return new(session.Id, session.Title, SocialAttendancePolicy.OpensUtc(session),
                SocialAttendancePolicy.ClosesUtc(session), people.Select(p => Map(p, session, now)).ToList());
        }

        public async Task<SocialAttendeeDto> CheckInAsync(int sessionId, int ticketId, int managerId, CancellationToken ct = default)
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var session = await AuthorizedSessionAsync(sessionId, managerId, ct);
            var ticket = await db.SocialParticipants.Include(p => p.User)
                .FirstOrDefaultAsync(p => p.Id == ticketId && p.SessionId == sessionId, ct)
                ?? throw new NotFoundException("Vé Social", ticketId);
            var result = await CheckInTicketAsync(session, ticket, ct);
            await tx.CommitAsync(ct);
            return result;
        }

        /// <summary>UC16: Staff điểm danh bằng mã vé điện tử (SOC-000123) hoặc số điện thoại người chơi.</summary>
        public async Task<SocialAttendeeDto> CheckInByKeywordAsync(int sessionId, string keyword, int managerId, CancellationToken ct = default)
        {
            var value = keyword?.Trim() ?? string.Empty;
            if (value.Length is < 3 or > 30)
                throw new ValidationException(["Vui lòng nhập mã vé (SOC-xxxxxx) hoặc số điện thoại người chơi."]);

            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var session = await AuthorizedSessionAsync(sessionId, managerId, ct);
            SocialParticipant? ticket;
            if (value.StartsWith(SocialTicketPolicy.TicketCodePrefix, StringComparison.OrdinalIgnoreCase))
            {
                var ticketId = SocialTicketPolicy.ParseTicketCode(value)
                    ?? throw new ValidationException(["Mã vé không hợp lệ."]);
                ticket = await db.SocialParticipants.Include(p => p.User)
                    .FirstOrDefaultAsync(p => p.Id == ticketId && p.SessionId == sessionId, ct);
            }
            else
            {
                var phone = SportHub.Application.Common.InputRules.NormalizePhone(value);
                // Ưu tiên vé còn hiệu lực nếu người chơi từng hủy rồi mua lại.
                ticket = await db.SocialParticipants.Include(p => p.User)
                    .Where(p => p.SessionId == sessionId && p.User.PhoneNumber == phone)
                    .OrderBy(p => p.Status == "Confirmed" ? 0 : p.Status == "CheckedIn" ? 1 : 2)
                    .ThenByDescending(p => p.Id)
                    .FirstOrDefaultAsync(ct);
            }
            if (ticket is null)
                throw new NotFoundException("Không tìm thấy vé của buổi Social này theo mã vé / số điện thoại đã nhập.");
            var result = await CheckInTicketAsync(session, ticket, ct);
            await tx.CommitAsync(ct);
            return result;
        }

        private async Task<SocialAttendeeDto> CheckInTicketAsync(SocialSession session, SocialParticipant ticket, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            // Replay of a successful request must not change anything.
            if (ticket.Status != "CheckedIn")
            {
                if (!SocialAttendancePolicy.CanCheckIn(session, ticket.Status, now))
                    throw new ConflictException("Chỉ vé đã xác nhận trong khung giờ check-in mới được điểm danh.");
                ticket.Status = "CheckedIn";

                // Mục 3.4: hoàn thành buổi chơi hợp lệ (check-in đầy đủ) được +2 điểm uy tín.
                var profile = await db.PlayerProfiles.FirstOrDefaultAsync(p => p.UserId == ticket.UserId, ct);
                if (profile is not null)
                {
                    var old = profile.ReputationScore;
                    ReputationRules.Apply(profile, ReputationRules.CompletedMatchBonus);
                    if (profile.ReputationScore != old)
                        profile.ReputationHistories.Add(new ReputationHistory
                        {
                            UserId = ticket.UserId,
                            ScoreDelta = profile.ReputationScore - old,
                            Reason = $"Hoàn thành buổi Social #{ticket.SessionId} (check-in vé {SocialTicketPolicy.TicketCode(ticket.Id)})",
                            RelatedBookingId = null
                        });
                }
                await db.SaveChangesAsync(ct);
            }
            return Map(ticket, session, now);
        }

        public async Task<int> ScanNoShowsAsync(CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var local = now.AddHours(7);
            var date = DateOnly.FromDateTime(local);
            var time = TimeOnly.FromDateTime(local);
            // SQL-side cutoff + bounded batch. No unrelated Booking records are touched.
            var ids = await db.SocialParticipants.AsNoTracking()
                .Where(p => p.Status == "Confirmed" &&
                    (p.Session.Status == "Published" || p.Session.Status == "InProgress" || p.Session.Status == "Completed") &&
                    (p.Session.PlayDate < date || (p.Session.PlayDate == date && p.Session.EndTime <= time)) &&
                    db.PlayerProfiles.Any(profile => profile.UserId == p.UserId))
                .OrderBy(p => p.Id).Select(p => p.Id).Take(100).ToListAsync(ct);
            var count = 0;
            foreach (var id in ids)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                    var ticket = await db.SocialParticipants.Include(p => p.Session).FirstOrDefaultAsync(p => p.Id == id, ct);
                    if (ticket is null || !SocialAttendancePolicy.IsNoShow(ticket.Session, ticket.Status, DateTime.UtcNow))
                        continue;
                    var profile = await db.PlayerProfiles.FirstOrDefaultAsync(p => p.UserId == ticket.UserId, ct);
                    if (profile is null) continue;
                    var old = profile.ReputationScore;
                    profile.ReputationScore = SocialAttendancePolicy.PenalizedScore(old);
                    profile.TotalNoShows++;
                    ticket.Status = "NoShow";
                    // Existing history schema only has RelatedBookingId, so retain the Social reference in Reason.
                    // Add via navigation to populate existing shadow PlayerProfileUserId FK.
                    profile.ReputationHistories.Add(new ReputationHistory
                    {
                        UserId = ticket.UserId, ScoreDelta = profile.ReputationScore - old,
                        Reason = $"Social NoShow: buổi #{ticket.SessionId}, vé #{ticket.Id} (mức phạt 20 điểm)",
                        RelatedBookingId = null
                    });
                    await db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                    count++;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    // Transaction disposed without commit rolls back; next scan may retry.
                    logger.LogError(ex, "Social NoShow failed for ticket {TicketId}", id);
                }
                finally { db.ChangeTracker.Clear(); }
            }
            return count;
        }
    }
