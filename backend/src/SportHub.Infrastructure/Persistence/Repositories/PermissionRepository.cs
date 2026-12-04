
using Microsoft.EntityFrameworkCore;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.Auth;

namespace SportHub.Infrastructure.Persistence.Repositories;

public class PermissionRepository(SportHubDbContext context)
    : Repository<Permission>(context), IPermissionRepository
{
    public async Task<IEnumerable<Permission>> GetByRoleIdAsync(int roleId)
    {
        return await _dbSet
            .Where(p => p.RolePermissions.Any(rp =>
                rp.RoleId == roleId && rp.IsGranted))
            .AsNoTracking()
            .ToListAsync();
    }
}
