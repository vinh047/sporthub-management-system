using Microsoft.EntityFrameworkCore;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.System;

namespace SportHub.Infrastructure.Persistence.Repositories;

public sealed class SystemSettingRepository(SportHubDbContext context)
    : Repository<SystemSetting>(context), ISystemSettingRepository
{
    public Task<SystemSetting?> GetByKeyAsync(
        string key,
        CancellationToken cancellationToken = default)
        => _dbSet.FirstOrDefaultAsync(setting => setting.ParamKey == key, cancellationToken);

    public async Task<IReadOnlyList<SystemSetting>> GetOrderedAsync(
        CancellationToken cancellationToken = default)
        => await _dbSet.AsNoTracking()
            .OrderBy(setting => setting.ParamKey)
            .ToListAsync(cancellationToken);
}
