
using SportHub.Application.DTOs.Staff;

namespace SportHub.Application.Interfaces.Services;

public interface IStaffPermissionService
{
    Task<IEnumerable<StaffPermissionResponse>> GetByStaffAsync(
        int staffUserId);

    Task<StaffPermissionResponse> UpdateOverrideAsync(
        int staffUserId,
        UpdateStaffPermissionRequest request,
        int adminUserId);

    Task RemoveOverrideAsync(
        int staffUserId,
        int permissionId,
        int adminUserId);
}
