using SportHub.Domain.Entities.System;

namespace SportHub.Application.Interfaces.Repositories;

public interface ISystemAuditLogRepository : IRepository<SystemAuditLog>
{
    Task<IReadOnlyList<SystemAuditLog>> GetRecentAsync(
        int limit,
        CancellationToken cancellationToken = default);
}
