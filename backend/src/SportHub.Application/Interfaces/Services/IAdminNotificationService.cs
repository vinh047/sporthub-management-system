using SportHub.Application.DTOs.Notifications;

namespace SportHub.Application.Interfaces.Services;

public interface IAdminNotificationService
{
    Task<IReadOnlyList<NotificationRecipientResponse>> SearchRecipientsAsync(
        string keyword,
        CancellationToken cancellationToken = default);

    Task<AnnouncementSentResponse> SendAnnouncementAsync(
        SendAnnouncementRequest request,
        CancellationToken cancellationToken = default);
}
