using SportHub.Application.DTOs.Notifications;

namespace SportHub.Application.Interfaces.Services;

public interface INotificationPublisher
{
    /// <summary>
    /// Đẩy thông báo đã lưu kèm Id/IsRead/CreatedAt để giao diện đánh dấu đã đọc ngay.
    /// Mặc định chỉ gửi tiêu đề + nội dung (tương thích các bản cài đặt cũ).
    /// </summary>
    Task SendNotificationAsync(int userId, NotificationResponse notification)
        => SendToUserAsync(userId, notification.Title, notification.Content);

    Task SendToUserAsync(int userId, string title, string content);
    Task SendToUsersAsync(IEnumerable<int> userIds, string title, string content);

    Task BroadcastCourtStatusAsync(int courtId, string status);
}