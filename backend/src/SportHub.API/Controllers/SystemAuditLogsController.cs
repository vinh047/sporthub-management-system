using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.Application.Common;
using SportHub.Application.DTOs.System;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/system-audit-logs")]
[Authorize(Roles = "ADMIN")]
public sealed class SystemAuditLogsController(ISystemAuditLogService auditLogService) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<BaseResponse<IReadOnlyList<SystemAuditLogResponse>>>> GetRecent(
        [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 500)
            return BadRequest(BaseResponse<IReadOnlyList<SystemAuditLogResponse>>.Fail(
                "Giới hạn nhật ký phải nằm trong khoảng 1 đến 500."));

        return Ok(BaseResponse<IReadOnlyList<SystemAuditLogResponse>>.Ok(
            await auditLogService.GetRecentAsync(limit, cancellationToken)));
    }
}
