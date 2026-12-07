using Microsoft.EntityFrameworkCore;
using SportHub.Application.Common;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Enums;
using SportHub.Infrastructure.Persistence.Seed;

namespace SportHub.Infrastructure.Persistence.Repositories;

public class BookingRepository(SportHubDbContext context)
    : Repository<Booking>(context), IBookingRepository
{
    public async Task<Booking?> GetByCodeAsync(string code)
        => await _dbSet
            .Include(b => b.Details)
                .ThenInclude(d => d.Court)
                    .ThenInclude(c => c.Facility)
            .Include(b => b.Details)
                .ThenInclude(d => d.Court)
                    .ThenInclude(c => c.Sport)
            .Include(b => b.Details)
                .ThenInclude(d => d.TimeSlot)
            .Include(b => b.PaymentTransactions)
            .FirstOrDefaultAsync(b => b.BookingCode == code);

    public Task<Booking?> GetForVoucherAsync(int bookingId)
        => _dbSet
            .Include(b => b.Details)
                .ThenInclude(d => d.TimeSlot)
            .Include(b => b.UserVoucher)
                .ThenInclude(v => v!.Promotion)
            .FirstOrDefaultAsync(b => b.Id == bookingId);

    public async Task<Booking?> GetByIdWithDetailsAsync(int id)
        => await _dbSet
            .Include(b => b.User)
            .Include(b => b.Details)
                .ThenInclude(d => d.Court)
                    .ThenInclude(c => c.Facility)
            .Include(b => b.Details)
                .ThenInclude(d => d.Court)
                    .ThenInclude(c => c.Sport)
            .Include(b => b.Details)
                .ThenInclude(d => d.TimeSlot)
            .Include(b => b.Details)
                .ThenInclude(d => d.CheckInLogs)
            .Include(b => b.PaymentTransactions)
                .ThenInclude(p => p.PaymentMethod)
            .Include(b => b.Cancellation)
            .Include(b => b.UserVoucher)
                .ThenInclude(v => v!.Promotion)
            .FirstOrDefaultAsync(b => b.Id == id);

    public async Task<IEnumerable<Booking>> GetUserBookingsAsync(int userId)
        => await _dbSet
            .AsNoTracking()
            .Where(b => b.UserId == userId)
            .Include(b => b.Details)
                .ThenInclude(d => d.Court)
                    .ThenInclude(c => c.Facility)
            .Include(b => b.Details)
                .ThenInclude(d => d.Court)
                    .ThenInclude(c => c.Sport)
            .Include(b => b.Details)
                .ThenInclude(d => d.TimeSlot)
            .Include(b => b.PaymentTransactions)
                .ThenInclude(p => p.PaymentMethod)
            .Include(b => b.Cancellation)
            .Include(b => b.UserVoucher)
                .ThenInclude(v => v!.Promotion)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync();

    public async Task<IReadOnlyList<Domain.Entities.Facility.TimeSlot>> GetTimeSlotsAsync(
        IReadOnlyCollection<int> timeSlotIds)
    {
        await DataSeeder.EnsureSchemaUpToDateAsync(_context);

        return await _context.TimeSlots
            .AsNoTracking()
            .Where(slot =>
                timeSlotIds.Contains(slot.Id) ||
                timeSlotIds.Contains(slot.SlotIndex))
            .OrderBy(slot => slot.StartTime)
            .ToListAsync();
    }

    public async Task LockSlotAsync(int courtId, DateOnly playDate, int timeSlotId)
    {
        // Khóa phạm vi (court, ngày, slot) trong transaction Serializable để hai lượt giữ chỗ
        // cùng lúc phải xếp hàng. Bộ nhớ trong (test) không hỗ trợ SQL thô nên bỏ qua.
        if (!_context.Database.IsRelational())
            return;

        _ = await _context.Database
            .SqlQuery<int>(
                $"SELECT 1 AS [Value] FROM [BookingDetails] WITH (UPDLOCK, HOLDLOCK) WHERE [CourtId] = {courtId} AND [PlayDate] = {playDate} AND [TimeSlotId] = {timeSlotId}")
            .ToListAsync();
    }

    public async Task<bool> IsSlotAvailableAsync(
        int courtId,
        DateOnly playDate,
        int timeSlotId)
    {
        return await GetSlotStatusAsync(courtId, playDate, timeSlotId) == SlotStatuses.Available;
    }

    public async Task<string> GetSlotStatusAsync(
        int courtId,
        DateOnly playDate,
        int timeSlotId)
    {
        // 1. Sân và cơ sở phải đang hoạt động.
        var court = await _context.Courts
            .AsNoTracking()
            .Where(item => item.Id == courtId)
            .Select(item => new
            {
                item.IsActive,
                FacilityIsActive = item.Facility.IsActive,
                item.Facility.OpenTime,
                item.Facility.CloseTime
            })
            .FirstOrDefaultAsync();

        if (court is null || !court.IsActive || !court.FacilityIsActive)
            return SlotStatuses.Unavailable;

        // 2. Lấy thông tin khung giờ.
        var slot = await _context.TimeSlots
            .AsNoTracking()
            .FirstOrDefaultAsync(s =>
                s.Id == timeSlotId || s.SlotIndex == timeSlotId);

        if (slot is null)
            return SlotStatuses.Unavailable;

        var now = DateTime.UtcNow;

        // 3. Đơn đang giữ chỗ (còn hạn), đã xác nhận, đang sử dụng hoặc đã hoàn thành.
        var occupiedStatus = await _context.BookingDetails
            .Where(d =>
                d.CourtId == courtId &&
                d.PlayDate == playDate &&
                d.TimeSlotId == slot.Id &&
                (
                    (d.Booking.BookingStatus == BookingStatus.Held &&
                     (d.Booking.HoldExpiresAt == null ||
                      d.Booking.HoldExpiresAt > now)) ||
                    d.Booking.BookingStatus == BookingStatus.Confirmed ||
                    d.Booking.BookingStatus == BookingStatus.Completed
                ))
            .OrderByDescending(d =>
                d.Booking.BookingStatus != BookingStatus.Held)
            .Select(d =>
                d.Booking.BookingStatus == BookingStatus.Held
                    ? SlotStatuses.Held
                    : d.Booking.BookingStatus == BookingStatus.Confirmed && d.CheckInLogs.Any()
                        ? SlotStatuses.InUse
                        : SlotStatuses.Confirmed)
            .FirstOrDefaultAsync();

        if (occupiedStatus is not null)
            return occupiedStatus;

        // 4. Ngoài giờ mở cửa của cơ sở.
        if (slot.StartTime < court.OpenTime || slot.EndTime > court.CloseTime)
            return SlotStatuses.Closed;

        // 5. Lịch bảo trì giao với khung giờ.
        var maintenanceConflict = await _context.CourtMaintenances
            .AnyAsync(m =>
                m.CourtId == courtId &&
                m.MaintenanceDate == playDate &&
                m.StartTime < slot.EndTime &&
                m.EndTime > slot.StartTime);

        if (maintenanceConflict)
            return SlotStatuses.Maintenance;

        // 6. Buổi Social chiếm dụng sân.
        var socialConflict = await _context.SocialSessionCourts
            .AnyAsync(sc =>
                sc.CourtId == courtId &&
                sc.Session.PlayDate == playDate &&
                (sc.Session.Status == "Published" ||
                 sc.Session.Status == "InProgress") &&
                sc.Session.StartTime < slot.EndTime &&
                sc.Session.EndTime > slot.StartTime);

        if (socialConflict)
            return SlotStatuses.Social;

        // 7. Lịch thi đấu giải đấu.
        var slotStart = playDate.ToDateTime(slot.StartTime);
        var slotEnd = playDate.ToDateTime(slot.EndTime);

        var tournamentConflict = await _context.TournamentMatches
            .AnyAsync(match =>
                match.CourtId == courtId &&
                match.ScheduledStartTime.HasValue &&
                match.ScheduledStartTime.Value >= slotStart.AddHours(-1) &&
                match.ScheduledStartTime.Value < slotEnd);

        if (tournamentConflict)
            return SlotStatuses.Tournament;

        return SlotStatuses.Available;
    }

    public async Task<IReadOnlyList<BookingDetail>> GetActiveDetailsOverlappingAsync(
        int courtId,
        DateOnly playDate,
        TimeOnly startTime,
        TimeOnly endTime)
    {
        var now = DateTime.UtcNow;
        return await _context.BookingDetails
            .AsNoTracking()
            .Include(d => d.Booking).ThenInclude(b => b.User)
            .Include(d => d.TimeSlot)
            .Where(d =>
                d.CourtId == courtId &&
                d.PlayDate == playDate &&
                d.TimeSlot.StartTime < endTime &&
                d.TimeSlot.EndTime > startTime &&
                ((d.Booking.BookingStatus == BookingStatus.Held &&
                  (d.Booking.HoldExpiresAt == null || d.Booking.HoldExpiresAt > now)) ||
                 d.Booking.BookingStatus == BookingStatus.Confirmed))
            .OrderBy(d => d.TimeSlot.StartTime)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<int>> GetNoShowCandidateIdsAsync(DateOnly fromDate, DateOnly toDate)
        => await _dbSet
            .AsNoTracking()
            .Where(b =>
                b.BookingStatus == BookingStatus.Confirmed &&
                b.Details.Any(d => d.PlayDate >= fromDate && d.PlayDate <= toDate) &&
                !b.Details.Any(d => d.CheckInLogs.Any()))
            .Select(b => b.Id)
            .ToListAsync();
}
