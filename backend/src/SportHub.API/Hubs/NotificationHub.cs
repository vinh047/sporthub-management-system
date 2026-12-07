using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace SportHub.API.Hubs;

/// <summary>
/// Hub gửi thông báo cá nhân (bắt buộc JWT). Máy chủ chỉ gửi qua Clients.User(userId) lấy từ claim
/// NameIdentifier của token; client không có phương thức tự tham gia nhóm nên không nghe lén được
/// thông báo của người khác.
/// Frontend: new HubConnectionBuilder().withUrl("/hubs/notifications", { accessTokenFactory }).build()
/// Sự kiện: "ReceiveNotification" { id, title, content, isRead, createdAt }.
/// </summary>
[Authorize]
public class NotificationHub : Hub
{
}
