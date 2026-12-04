
using SportHub.Domain.Entities.Auth;

namespace SportHub.Application.Interfaces.Repositories;

public interface IPermissionRepository : IRepository<Permission>
{
	Task<IEnumerable<Permission>> GetByRoleIdAsync(int roleId);
}
