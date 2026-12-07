
using Microsoft.EntityFrameworkCore;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.Auth;

namespace SportHub.Infrastructure.Persistence.Repositories;

public class PasswordResetOtpRepository(SportHubDbContext context)
    : Repository<PasswordResetOtp>(context), IPasswordResetOtpRepository
{
    public Task<PasswordResetOtp?> GetLatestActiveAsync(int userId)
        => _dbSet
            .Where(x => x.UserId == userId &&
                        x.UsedAt == null &&
                        x.RevokedAt == null &&
                        x.ExpiresAt > DateTime.UtcNow &&
                        x.FailedAttempts < 5)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync();

    public Task<List<PasswordResetOtp>> GetActiveByUserIdAsync(int userId)
        => _dbSet
            .Where(x => x.UserId == userId &&
                        x.UsedAt == null &&
                        x.RevokedAt == null)
            .ToListAsync();
}
