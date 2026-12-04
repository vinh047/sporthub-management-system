using SportHub.Domain.Entities.Loyalty;

namespace SportHub.Application.Interfaces.Repositories;

public interface ILoyaltyHistoryRepository : IRepository<LoyaltyHistory>
{
    Task<bool> ExistsForBookingAsync(
        int userId,
        int bookingId,
        CancellationToken cancellationToken = default);
}