using Microsoft.EntityFrameworkCore;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.System;

namespace SportHub.Infrastructure.Persistence.Repositories;

public sealed class SystemAuditLogRepository(SportHubDbContext context)
    : Repository<SystemAuditLog>(context), ISystemAuditLogRepository
{
    public async Task<IReadOnlyList<SystemAuditLog>> GetRecentAsync(
        int limit,
        CancellationToken cancellationToken = default)
        => await _dbSet.AsNoTracking()
            .Include(log => log.User)
            .OrderByDescending(log => log.Timestamp)
            .Take(limit)
            .ToListAsync(cancellationToken);
}
