using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.Application.Common;
using SportHub.Application.DTOs.System;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/system-settings")]
[Authorize(Roles = "ADMIN")]
public sealed class SystemSettingsController(ISystemSettingService settingService) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<BaseResponse<IReadOnlyList<SystemSettingResponse>>>> GetAll(
        CancellationToken cancellationToken)
        => Ok(BaseResponse<IReadOnlyList<SystemSettingResponse>>.Ok(
            await settingService.GetAllAsync(cancellationToken)));

    [HttpPut("{key}")]
    public async Task<ActionResult<BaseResponse<SystemSettingResponse>>> Update(
        string key,
        [FromBody] UpdateSystemSettingRequest request,
        CancellationToken cancellationToken)
        => Ok(BaseResponse<SystemSettingResponse>.Ok(
            await settingService.UpdateAsync(key, request, cancellationToken)));
}
