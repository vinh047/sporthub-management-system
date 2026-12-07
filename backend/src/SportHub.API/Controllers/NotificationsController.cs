using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Notifications;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/[controller]")]
[Authorize]
public class NotificationsController(
    INotificationService notificationService) : ApiControllerBase
{
    // Người dùng lấy danh sách thông báo của chính mình (100 thông báo mới nhất)
    [HttpGet]
    public async Task<ActionResult<BaseResponse<IEnumerable<NotificationResponse>>>> GetMyNotifications()
    {
        var result = await notificationService.GetMyNotificationsAsync(RequiredUserId);

        return Ok(BaseResponse<IEnumerable<NotificationResponse>>.Ok(result));
    }

    // Người dùng đánh dấu một thông báo đã đọc (chỉ thông báo của chính mình — chống IDOR)
    [HttpPut("{id:int}/read")]
    public async Task<ActionResult<BaseResponse<bool>>> MarkAsRead(int id)
    {
        var result = await notificationService.MarkAsReadAsync(id, RequiredUserId);

        if (!result)
        {
            return NotFound(BaseResponse<bool>.Fail("Không tìm thấy thông báo."));
        }

        return Ok(BaseResponse<bool>.Ok(
            true,
            "Đánh dấu thông báo đã đọc thành công!"
        ));
    }

    // Đánh dấu tất cả thông báo của người dùng là đã đọc
    [HttpPut("read-all")]
    public async Task<ActionResult<BaseResponse<int>>> MarkAllAsRead()
    {
        var count = await notificationService.MarkAllAsReadAsync(RequiredUserId);

        return Ok(BaseResponse<int>.Ok(count, "Đã đánh dấu tất cả thông báo là đã đọc."));
    }
}
