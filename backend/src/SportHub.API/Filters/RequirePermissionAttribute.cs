
using Microsoft.AspNetCore.Mvc;

namespace SportHub.API.Filters;

[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Method,
    AllowMultiple = false,
    Inherited = true)]
public sealed class RequirePermissionAttribute : TypeFilterAttribute
{
    // Cú pháp mới: [RequirePermission("PLAYER")]
    public RequirePermissionAttribute(string resource)
        : base(typeof(RequirePermissionFilter))
    {
        Arguments = [resource];
    }

    // Tương thích cú pháp cũ: [RequirePermission("PLAYER", "READ")]
    // Tham số action được bỏ qua, hệ thống luôn kiểm tra ACCESS.
    public RequirePermissionAttribute(string resource, string action)
        : this(resource)
    {
    }
}
