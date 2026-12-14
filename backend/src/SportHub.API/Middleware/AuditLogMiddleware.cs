using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Middleware;

public sealed class AuditLogMiddleware(
    RequestDelegate next,
    ILogger<AuditLogMiddleware> logger)
{
    /// <summary>Action đã tự ghi nhật ký chi tiết (OldData/NewData) thì đặt cờ này để không ghi trùng.</summary>
    public const string AlreadyLoggedKey = "SportHub.AuditLogged";

    public async Task InvokeAsync(HttpContext context)
    {
        await next(context);

        if (context.Items.ContainsKey(AlreadyLoggedKey) ||
            context.Response.StatusCode is < StatusCodes.Status200OK or >= StatusCodes.Status300MultipleChoices ||
            !context.Request.Path.StartsWithSegments("/api") ||
            !IsWriteMethod(context.Request.Method) ||
            !(context.User.IsInRole("ADMIN") || context.User.IsInRole("STAFF")))
            return;

        var userIdValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdValue, out var userId))
        {
            logger.LogWarning(
                "Skipped audit log for {Method} {Path}: authenticated staff user has no numeric identifier.",
                context.Request.Method,
                context.Request.Path);
            return;
        }

        var controller = context.Request.RouteValues["controller"]?.ToString()
            ?? context.Request.Path.Value?.Trim('/').Split('/').LastOrDefault()
            ?? "Unknown";
        var actionName = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>()?.ActionName
            ?? context.Request.RouteValues["action"]?.ToString()
            ?? string.Empty;
        var recordId = GetRecordId(context);

        try
        {
            var auditLogService = context.RequestServices.GetRequiredService<ISystemAuditLogService>();
            await auditLogService.RecordAsync(
                userId,
                GetActionCode(context.Request.Method, actionName),
                controller,
                recordId,
                context.Connection.RemoteIpAddress?.ToString(),
                context.RequestAborted);
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(
                exception,
                "Failed to write audit log for {Method} {Path} by user {UserId}.",
                context.Request.Method,
                context.Request.Path,
                userId);
        }
    }

    private static bool IsWriteMethod(string method)
        => HttpMethods.IsPost(method) ||
           HttpMethods.IsPut(method) ||
           HttpMethods.IsPatch(method) ||
           HttpMethods.IsDelete(method);

    private static string GetActionCode(string method, string actionName)
    {
        if (HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) ||
            actionName.StartsWith("Update", StringComparison.OrdinalIgnoreCase))
            return "UPDATE";
        if (HttpMethods.IsDelete(method) ||
            actionName.StartsWith("Delete", StringComparison.OrdinalIgnoreCase))
            return "DELETE";
        if (HttpMethods.IsPost(method) &&
            actionName.StartsWith("Create", StringComparison.OrdinalIgnoreCase))
            return "CREATE";
        return "EXECUTE";
    }

    private static int GetRecordId(HttpContext context)
    {
        foreach (var (key, value) in context.Request.RouteValues)
        {
            if ((string.Equals(key, "id", StringComparison.OrdinalIgnoreCase) ||
                 key.EndsWith("Id", StringComparison.OrdinalIgnoreCase)) &&
                int.TryParse(value?.ToString(), out var id))
                return id;
        }

        return 0;
    }
}
