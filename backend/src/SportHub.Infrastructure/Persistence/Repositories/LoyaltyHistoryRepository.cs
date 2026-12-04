using Microsoft.EntityFrameworkCore;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.Loyalty;

namespace SportHub.Infrastructure.Persistence.Repositories;

public class LoyaltyHistoryRepository(SportHubDbContext context)
	: Repository<LoyaltyHistory>(context), ILoyaltyHistoryRepository
{
	public Task<bool> ExistsForBookingAsync(
		int userId,
		int bookingId,
		CancellationToken cancellationToken = default)
	{
		return _dbSet.AnyAsync(
			h => h.UserId == userId &&
				 h.RelatedBookingId == bookingId &&
				 h.PointsChanged > 0,
			cancellationToken);
	}
}