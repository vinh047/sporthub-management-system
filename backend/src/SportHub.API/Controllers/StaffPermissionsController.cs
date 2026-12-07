
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.API.Middleware;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Staff;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/staff/{staffUserId:int}/permissions")]
[ApiController]
public class StaffPermissionsController(
    IStaffPermissionService staffPermissionService) : ApiControllerBase
{
    // STAFF lấy quyền của chính mình.
    // GET: api/staff/me/permissions
    [HttpGet("/api/staff/me/permissions")]
    [Authorize(Roles = "STAFF")]
    public async Task<ActionResult<BaseResponse<IEnumerable<StaffPermissionResponse>>>>
        GetMyPermissions()
    {
        var result = await staffPermissionService.GetByStaffAsync(
            RequiredUserId);

        return Ok(
            BaseResponse<IEnumerable<StaffPermissionResponse>>.Ok(result));
    }

    // ADMIN xem quyền của một nhân viên.
    // GET: api/staff/5/permissions
    [HttpGet]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse<IEnumerable<StaffPermissionResponse>>>>
        GetByStaff(int staffUserId)
    {
        var result = await staffPermissionService.GetByStaffAsync(staffUserId);

        return Ok(BaseResponse<IEnumerable<StaffPermissionResponse>>.Ok(result));
    }

    // ADMIN cấp hoặc thay đổi quyền nhân viên.
    // PUT: api/staff/5/permissions
    [HttpPut]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse<StaffPermissionResponse>>>
        UpdateOverride(
            int staffUserId,
            [FromBody] UpdateStaffPermissionRequest request)
    {
        var result = await staffPermissionService.UpdateOverrideAsync(
            staffUserId,
            request,
            RequiredUserId);
        HttpContext.Items[AuditLogMiddleware.AlreadyLoggedKey] = true;

        return Ok(BaseResponse<StaffPermissionResponse>.Ok(
            result,
            "Cập nhật quyền nhân viên thành công!"));
    }

    // ADMIN xóa quyền tùy chỉnh.
    // DELETE: api/staff/5/permissions/3
    [HttpDelete("{permissionId:int}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse>> RemoveOverride(
        int staffUserId,
        int permissionId)
    {
        await staffPermissionService.RemoveOverrideAsync(
            staffUserId,
            permissionId,
            RequiredUserId);
        HttpContext.Items[AuditLogMiddleware.AlreadyLoggedKey] = true;

        return Ok(BaseResponse.Ok(
            "Đã xóa quyền tùy chỉnh. Nhân viên sẽ sử dụng quyền mặc định."));
    }
}
