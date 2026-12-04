
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SportHub.Application.Interfaces.Services;
using System.Security.Claims;

namespace SportHub.API.Filters;

public sealed class RequirePermissionFilter(
    string resource,
    IStaffPermissionService staffPermissionService
) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(
        AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;

        // Chưa đăng nhập
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new ChallengeResult();
            return;
        }

        // ADMIN được truy cập tất cả module
        if (user.IsInRole("ADMIN"))
            return;

        // Chỉ STAFF được kiểm tra quyền module
        if (!user.IsInRole("STAFF"))
        {
            context.Result = new ForbidResult();
            return;
        }

        // Lấy UserId từ JWT
        var userIdValue = user.FindFirst(
            ClaimTypes.NameIdentifier)?.Value;

        if (!int.TryParse(userIdValue, out var staffUserId))
        {
            context.Result = new ForbidResult();
            return;
        }

        // Lấy quyền module từ database
        var permissions =
            await staffPermissionService.GetByStaffAsync(staffUserId);

        // Chỉ kiểm tra ACCESS, không kiểm tra CRUD
        var permission = permissions.FirstOrDefault(p =>
            string.Equals(
                p.Resource,
                resource,
                StringComparison.OrdinalIgnoreCase)
            &&
            string.Equals(
                p.Action,
                "ACCESS",
                StringComparison.OrdinalIgnoreCase));

        if (permission?.EffectiveIsGranted != true)
        {
            context.Result = new ForbidResult();
        }
    }
}
