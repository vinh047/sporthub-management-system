using SportHub.Domain.Entities.System;

namespace SportHub.Application.Interfaces.Repositories;

public interface ISystemSettingRepository : IRepository<SystemSetting>
{
    Task<SystemSetting?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SystemSetting>> GetOrderedAsync(CancellationToken cancellationToken = default);
}
