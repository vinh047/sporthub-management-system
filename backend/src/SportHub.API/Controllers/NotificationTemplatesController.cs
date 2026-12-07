using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Notifications;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/notification-templates")]
[Authorize(Roles = "ADMIN")]
public sealed class NotificationTemplatesController(
    INotificationTemplateService templateService) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<BaseResponse<IReadOnlyList<NotificationTemplateResponse>>>> GetAll(
        CancellationToken cancellationToken)
        => Ok(BaseResponse<IReadOnlyList<NotificationTemplateResponse>>.Ok(
            await templateService.GetAllAsync(cancellationToken)));

    [HttpGet("{code}")]
    public async Task<ActionResult<BaseResponse<NotificationTemplateResponse>>> GetByCode(
        string code,
        CancellationToken cancellationToken)
        => Ok(BaseResponse<NotificationTemplateResponse>.Ok(
            await templateService.GetByCodeAsync(code, cancellationToken)));

    [HttpPost]
    public async Task<ActionResult<BaseResponse<NotificationTemplateResponse>>> Create(
        [FromBody] CreateNotificationTemplateRequest request,
        CancellationToken cancellationToken)
    {
        var template = await templateService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(
            nameof(GetByCode),
            new { code = template.TemplateCode },
            BaseResponse<NotificationTemplateResponse>.Ok(template));
    }

    [HttpPut("{code}")]
    public async Task<ActionResult<BaseResponse<NotificationTemplateResponse>>> Update(
        string code,
        [FromBody] UpdateNotificationTemplateRequest request,
        CancellationToken cancellationToken)
        => Ok(BaseResponse<NotificationTemplateResponse>.Ok(
            await templateService.UpdateAsync(code, request, cancellationToken)));
}
