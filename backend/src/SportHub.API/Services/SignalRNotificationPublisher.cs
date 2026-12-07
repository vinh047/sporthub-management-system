using Microsoft.AspNetCore.SignalR;
using SportHub.API.Hubs;
using SportHub.Application.DTOs.Notifications;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Services;

public class SignalRNotificationPublisher(
    IHubContext<NotificationHub> notificationHub,
    IHubContext<CourtStatusHub> courtStatusHub
) : INotificationPublisher
{
    public async Task SendToUserAsync(int userId, string title, string content)
    {
        await notificationHub.Clients
            .User(userId.ToString())
            .SendAsync("ReceiveNotification", new
            {
                title,
                content
            });
    }

    public async Task SendNotificationAsync(int userId, NotificationResponse notification)
    {
        await notificationHub.Clients
            .User(userId.ToString())
            .SendAsync("ReceiveNotification", new
            {
                id = notification.Id,
                title = notification.Title,
                content = notification.Content,
                isRead = notification.IsRead,
                createdAt = notification.CreatedAt
            });
    }

    public async Task SendToUsersAsync(IEnumerable<int> userIds, string title, string content)
    {
        var connectionUserIds = userIds
            .Distinct()
            .Select(userId => userId.ToString())
            .ToArray();
        if (connectionUserIds.Length == 0)
            return;

        await notificationHub.Clients
            .Users(connectionUserIds)
            .SendAsync("ReceiveNotification", new
            {
                title,
                content
            });
    }

    public async Task BroadcastCourtStatusAsync(int courtId, string status)
    {
        await courtStatusHub.Clients.All
            .SendAsync("CourtSlotUpdated", new
            {
                courtId,
                slotInfo = status
            });
    }
}