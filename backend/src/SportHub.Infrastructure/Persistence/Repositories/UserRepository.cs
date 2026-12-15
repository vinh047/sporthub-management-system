using Microsoft.EntityFrameworkCore;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.Auth;

namespace SportHub.Infrastructure.Persistence.Repositories;

public class UserRepository(SportHubDbContext context)
    : Repository<User>(context), IUserRepository
{
    public async Task<User?> GetByPhoneNumberAsync(string phoneNumber)
        => await _dbSet.FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber);

    public async Task<User?> GetWithProfileAsync(int userId)
        => await WithRoleAndProfiles().FirstOrDefaultAsync(u => u.Id == userId);

    public async Task<User?> GetForLoginAsync(string phoneNumber)
        => await WithRoleAndProfiles().FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber);

    public async Task<Role?> GetRoleByCodeAsync(string roleCode)
        => await _context.Roles.FirstOrDefaultAsync(r => r.RoleCode == roleCode);

    public async Task<List<User>> SearchByPhoneOrNameAsync(string keyword)
        => await _dbSet
            .AsNoTracking()
            .Include(u => u.PlayerProfile)
            .Where(u => u.IsActive && (u.PhoneNumber.Contains(keyword) || u.FullName.Contains(keyword)))
            .OrderBy(u => u.FullName)
            .Take(8)
            .ToListAsync();

    public async Task<List<User>> SearchActiveRecipientsAsync(
        string keyword,
        CancellationToken cancellationToken = default)
        => await _dbSet
            .AsNoTracking()
            .Include(user => user.UserRole)
            .ThenInclude(userRole => userRole!.Role)
            .Where(user => user.IsActive &&
                           (user.PhoneNumber.Contains(keyword) || user.FullName.Contains(keyword)))
            .OrderBy(user => user.FullName)
            .Take(10)
            .ToListAsync(cancellationToken);

    public Task<List<int>> GetActiveUserIdsAsync(CancellationToken cancellationToken = default)
        => _dbSet.AsNoTracking()
            .Where(user => user.IsActive)
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);

    public Task<List<User>> GetActiveUsersAsync(CancellationToken cancellationToken = default)
        => _dbSet.AsNoTracking()
            .Where(user => user.IsActive)
            .ToListAsync(cancellationToken);

    public Task<List<User>> GetActiveUsersByIdsAsync(
        IReadOnlyCollection<int> userIds,
        CancellationToken cancellationToken = default)
        => _dbSet.AsNoTracking()
            .Where(user => user.IsActive && userIds.Contains(user.Id))
            .ToListAsync(cancellationToken);

    private IQueryable<User> WithRoleAndProfiles() => _dbSet
        .Include(u => u.UserRole).ThenInclude(ur => ur!.Role)
        .Include(u => u.PlayerProfile)
        .Include(u => u.StaffProfile);
}
