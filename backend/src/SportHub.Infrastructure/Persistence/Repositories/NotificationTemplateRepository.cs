using Microsoft.EntityFrameworkCore;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.Notifications;

namespace SportHub.Infrastructure.Persistence.Repositories;

public class NotificationTemplateRepository(SportHubDbContext context)
    : Repository<NotificationTemplate>(context), INotificationTemplateRepository
{
    public Task<NotificationTemplate?> GetByCodeAsync(
        string templateCode,
        CancellationToken cancellationToken = default)
        => _dbSet.FirstOrDefaultAsync(
            template => template.TemplateCode == templateCode,
            cancellationToken);

    public async Task<IReadOnlyList<NotificationTemplate>> GetOrderedAsync(
        CancellationToken cancellationToken = default)
        => await _dbSet.AsNoTracking()
            .OrderBy(template => template.TemplateCode)
            .ToListAsync(cancellationToken);
}