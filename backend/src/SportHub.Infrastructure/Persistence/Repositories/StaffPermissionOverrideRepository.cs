
using Microsoft.EntityFrameworkCore;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.Auth;

namespace SportHub.Infrastructure.Persistence.Repositories;

public class StaffPermissionOverrideRepository(SportHubDbContext context)
    : Repository<StaffPermissionOverride>(context),
      IStaffPermissionOverrideRepository
{
    public async Task<IEnumerable<StaffPermissionOverride>>
        GetByStaffProfileIdAsync(int staffProfileId)
    {
        return await _dbSet
            .Include(x => x.Permission)
            .Where(x => x.StaffProfileId == staffProfileId)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<StaffPermissionOverride?>
        GetByStaffAndPermissionAsync(int staffProfileId, int permissionId)
    {
        return await _dbSet.FirstOrDefaultAsync(x =>
            x.StaffProfileId == staffProfileId &&
            x.PermissionId == permissionId);
    }
}
