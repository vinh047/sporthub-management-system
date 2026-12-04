
using SportHub.Application.DTOs.Staff;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Auth;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class StaffPermissionService(IUnitOfWork uow)
    : IStaffPermissionService
{
    // Các module được phép phân quyền cho STAFF.
    // POS sử dụng kết hợp PLAYER + BOOKING.
    // FACILITY chỉ dành cho ADMIN.
    private static readonly HashSet<string> StaffModules =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "BOOKING",
            "POS",
            "COURT",
            "SOCIAL",
            "TOURNAMENT",
            "PLAYER",
            "REPORT"
        };

    // 1. Lấy danh sách quyền truy cập module của nhân viên
    public async Task<IEnumerable<StaffPermissionResponse>> GetByStaffAsync(
        int staffUserId)
    {
        var (staff, roleId) = await GetStaffContextAsync(staffUserId);

        var permissions = (await uow.Permissions.GetAllAsync())
            .Where(x =>
                x.Action.Equals("ACCESS", StringComparison.OrdinalIgnoreCase) &&
                StaffModules.Contains(x.Resource))
            .OrderBy(x => x.Resource)
            .ToList();

        var defaultPermissions =
            await uow.Permissions.GetByRoleIdAsync(roleId);

        var overrides = await uow.StaffPermissionOverrides
            .GetByStaffProfileIdAsync(staff.UserId);

        var defaultIds = defaultPermissions
            .Where(x =>
                x.Action.Equals("ACCESS", StringComparison.OrdinalIgnoreCase) &&
                StaffModules.Contains(x.Resource))
            .Select(x => x.Id)
            .ToHashSet();

        var overrideMap = overrides
            .Where(x =>
                x.Permission.Action.Equals(
                    "ACCESS",
                    StringComparison.OrdinalIgnoreCase) &&
                StaffModules.Contains(x.Permission.Resource))
            .ToDictionary(
                x => x.PermissionId,
                x => x.IsGranted);

        return permissions.Select(permission =>
        {
            bool isDefaultGranted =
                defaultIds.Contains(permission.Id);

            bool? overrideGranted =
                overrideMap.TryGetValue(permission.Id, out var value)
                    ? value
                    : null;

            bool effectiveGranted =
                overrideGranted ?? isDefaultGranted;

            return MapToResponse(
                permission,
                isDefaultGranted,
                overrideGranted,
                effectiveGranted);
        }).ToList();
    }

    // 2. Cấp hoặc cập nhật quyền truy cập một module
    public async Task<StaffPermissionResponse> UpdateOverrideAsync(
        int staffUserId,
        UpdateStaffPermissionRequest request,
        int adminUserId)
    {
        var (staff, roleId) = await GetStaffContextAsync(staffUserId);

        var permission = await uow.Permissions
            .GetByIdAsync(request.PermissionId)
            ?? throw new NotFoundException(
                "Quyền", request.PermissionId);

        if (!IsAllowedStaffPermission(permission))
        {
            throw new InvalidOperationException(
                "Module này không được phép phân quyền cho STAFF.");
        }

        var existingOverride = await uow.StaffPermissionOverrides
            .GetByStaffAndPermissionAsync(
                staff.UserId,
                request.PermissionId);

        if (existingOverride == null)
        {
            var permissionOverride = new StaffPermissionOverride
            {
                StaffProfileId = staff.UserId,
                PermissionId = request.PermissionId,
                IsGranted = request.IsGranted,
                AssignedByAdminId = adminUserId
            };

            await uow.StaffPermissionOverrides.AddAsync(
                permissionOverride);
        }
        else
        {
            existingOverride.IsGranted = request.IsGranted;
            existingOverride.AssignedByAdminId = adminUserId;

            uow.StaffPermissionOverrides.Update(existingOverride);
        }

        await uow.SaveChangesAsync();

        var defaultPermissions =
            await uow.Permissions.GetByRoleIdAsync(roleId);

        bool isDefaultGranted = defaultPermissions
            .Any(x => x.Id == permission.Id);

        return MapToResponse(
            permission,
            isDefaultGranted,
            request.IsGranted,
            request.IsGranted);
    }

    // 3. Xóa override, quay về quyền mặc định
    public async Task RemoveOverrideAsync(
        int staffUserId,
        int permissionId)
    {
        var (staff, _) = await GetStaffContextAsync(staffUserId);

        var permission = await uow.Permissions.GetByIdAsync(permissionId)
            ?? throw new NotFoundException("Quyền", permissionId);

        if (!IsAllowedStaffPermission(permission))
        {
            throw new InvalidOperationException(
                "Module này không được phép phân quyền cho STAFF.");
        }

        var existingOverride = await uow.StaffPermissionOverrides
            .GetByStaffAndPermissionAsync(
                staff.UserId,
                permissionId)
            ?? throw new NotFoundException(
                "Quyền tùy chỉnh", permissionId);

        uow.StaffPermissionOverrides.Remove(existingOverride);

        await uow.SaveChangesAsync();
    }

    // Kiểm tra quyền có được phép phân cho STAFF hay không
    private static bool IsAllowedStaffPermission(Permission permission)
    {
        return permission.Action.Equals(
                   "ACCESS",
                   StringComparison.OrdinalIgnoreCase)
               && StaffModules.Contains(permission.Resource);
    }

    // Kiểm tra nhân viên và lấy Role
    private async Task<(StaffProfile Staff, int RoleId)>
        GetStaffContextAsync(int staffUserId)
    {
        var user = await uow.Users.GetWithProfileAsync(staffUserId);

        if (user?.StaffProfile == null)
            throw new NotFoundException(
                "Hồ sơ nhân viên", staffUserId);

        if (user.UserRole?.Role == null ||
            user.UserRole.Role.RoleCode != "STAFF")
        {
            throw new InvalidOperationException(
                "Tài khoản không có Role STAFF.");
        }

        return (user.StaffProfile, user.UserRole.Role.Id);
    }

    // Mapping Entity sang DTO
    private static StaffPermissionResponse MapToResponse(
        Permission permission,
        bool isDefaultGranted,
        bool? overrideGranted,
        bool effectiveGranted)
    {
        return new StaffPermissionResponse(
            permission.Id,
            permission.Resource,
            permission.Action,
            permission.Description,
            isDefaultGranted,
            overrideGranted,
            effectiveGranted);
    }
}
