using Microsoft.EntityFrameworkCore;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Services;
using SportHub.Domain.Enums;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Entities.Social;

namespace SportHub.Infrastructure.Persistence.Repositories;

public class SocialTicketRepository(SportHubDbContext db) : ISocialTicketRepository
{
    public Task<SocialParticipant?> GetAsync(int id) => db.SocialParticipants
        .Include(x => x.Session)
        .Include(x => x.UserVoucher).ThenInclude(x => x!.Promotion)
        .FirstOrDefaultAsync(x => x.Id == id);
    public async Task<IReadOnlyList<SocialParticipant>> ListByUserAsync(int userId) => await db.SocialParticipants
        .AsNoTracking()
        .Include(x => x.Session)
        .Include(x => x.UserVoucher).ThenInclude(x => x!.Promotion)
        .Where(x => x.UserId == userId)
        .OrderByDescending(x => x.RegisteredAt).ToListAsync();
    public async Task<IReadOnlyList<PaymentMethod>> ListOnlineMethodsAsync() => await db.PaymentMethods.AsNoTracking()
        .Where(x => x.IsActive && x.MethodCode == "VNPAY")
        .OrderBy(x => x.MethodName).ToListAsync();
    public Task<PaymentMethod?> GetPaymentMethodAsync(int id) => db.PaymentMethods
        .FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
    public Task<PaymentTransaction?> GetPaymentAsync(int ticketId) => db.PaymentTransactions
        .Include(x => x.PaymentMethod).SingleOrDefaultAsync(x => x.SocialParticipantId == ticketId);
    public Task<PaymentTransaction?> GetPaymentByIdAsync(int id) => db.PaymentTransactions
        .Include(x => x.PaymentMethod).FirstOrDefaultAsync(x => x.Id == id && x.SocialParticipantId != null);
    public Task<PaymentTransaction?> GetPaymentByReferenceAsync(string referenceCode) => db.PaymentTransactions
        .Include(x => x.PaymentMethod)
        .Include(x => x.SocialParticipant).ThenInclude(x => x!.Session)
        .Include(x => x.SocialParticipant).ThenInclude(x => x!.UserVoucher).ThenInclude(x => x!.Promotion)
        .FirstOrDefaultAsync(x => x.ReferenceCode == referenceCode && x.SocialParticipantId != null);
    public async Task AddTicketAsync(SocialParticipant ticket) => await db.SocialParticipants.AddAsync(ticket);
    public async Task AddPaymentAsync(PaymentTransaction payment) => await db.PaymentTransactions.AddAsync(payment);

    public async Task<bool> HasScheduleConflictAsync(int userId, DateOnly date, TimeOnly start, TimeOnly end,
        int excludeSessionId, DateTime nowUtc)
    {
        var holdStartedAfter = nowUtc - SocialTicketPolicy.HoldDuration;
        var socialConflict = await db.SocialParticipants.AnyAsync(p =>
            p.UserId == userId && p.SessionId != excludeSessionId &&
            (p.Status == "Confirmed" || p.Status == "CheckedIn" ||
             (p.Status == "PendingPayment" && p.RegisteredAt > holdStartedAfter)) &&
            p.Session.Status != "Cancelled" && p.Session.PlayDate == date &&
            p.Session.StartTime < end && start < p.Session.EndTime);
        if (socialConflict) return true;

        return await db.BookingDetails.AnyAsync(d =>
            d.Booking.UserId == userId && d.PlayDate == date &&
            (d.Booking.BookingStatus == BookingStatus.Held || d.Booking.BookingStatus == BookingStatus.Confirmed) &&
            d.TimeSlot.StartTime < end && start < d.TimeSlot.EndTime);
    }
}
