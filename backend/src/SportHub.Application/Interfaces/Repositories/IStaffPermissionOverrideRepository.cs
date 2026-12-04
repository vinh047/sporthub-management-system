
using SportHub.Domain.Entities.Auth;

namespace SportHub.Application.Interfaces.Repositories;

public interface IStaffPermissionOverrideRepository
    : IRepository<StaffPermissionOverride>
{
    Task<IEnumerable<StaffPermissionOverride>> GetByStaffProfileIdAsync(
        int staffProfileId);

    Task<StaffPermissionOverride?> GetByStaffAndPermissionAsync(
        int staffProfileId,
        int permissionId);
}
