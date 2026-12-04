namespace SportHub.Application.Interfaces.Services;

public interface ILoyaltyService
{
	Task<int> AwardPointsAsync(
		int userId,
		int bookingId,
		decimal paidAmount,
		CancellationToken cancellationToken = default);
}