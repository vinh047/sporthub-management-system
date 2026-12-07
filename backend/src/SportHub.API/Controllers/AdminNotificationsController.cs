using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Notifications;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/admin-notifications")]
[Authorize(Roles = "ADMIN")]
public sealed class AdminNotificationsController(
    IAdminNotificationService notificationService) : ApiControllerBase
{
    [HttpGet("recipients")]
    public async Task<ActionResult<BaseResponse<IReadOnlyList<NotificationRecipientResponse>>>> SearchRecipients(
        [FromQuery] string q,
        CancellationToken cancellationToken)
        => Ok(BaseResponse<IReadOnlyList<NotificationRecipientResponse>>.Ok(
            await notificationService.SearchRecipientsAsync(q, cancellationToken)));

    [HttpPost("announcements")]
    public async Task<ActionResult<BaseResponse<AnnouncementSentResponse>>> SendAnnouncement(
        [FromBody] SendAnnouncementRequest request,
        CancellationToken cancellationToken)
        => Ok(BaseResponse<AnnouncementSentResponse>.Ok(
            await notificationService.SendAnnouncementAsync(request, cancellationToken)));
}
