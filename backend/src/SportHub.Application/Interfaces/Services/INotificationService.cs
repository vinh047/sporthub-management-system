using SportHub.Application.DTOs.Notifications;

namespace SportHub.Application.Interfaces.Services;

public interface INotificationService
{
    Task SendToUserAsync(
        int userId,
        string templateCode,
        Dictionary<string, string> placeholders,
        CancellationToken cancellationToken = default);

    Task BroadcastCourtStatusAsync(int courtId, string status);

    Task<IEnumerable<NotificationResponse>> GetMyNotificationsAsync(int userId);

    Task<bool> MarkAsReadAsync(int notificationId, int userId);

    /// <summary>Đánh dấu tất cả thông báo của người dùng là đã đọc; trả về số thông báo đã cập nhật.</summary>
    Task<int> MarkAllAsReadAsync(int userId);
}