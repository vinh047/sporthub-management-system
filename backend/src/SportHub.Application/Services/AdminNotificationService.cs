using Microsoft.Extensions.Logging;
using SportHub.Application.DTOs.Notifications;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Notifications;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public sealed class AdminNotificationService(
    IUnitOfWork unitOfWork,
    INotificationPublisher publisher,
    ILogger<AdminNotificationService> logger) : IAdminNotificationService
{
    private const string AnnouncementTemplateCode = "ADMIN_ANNOUNCEMENT";
    private const int MaximumSelectedRecipients = 500;

    public async Task<IReadOnlyList<NotificationRecipientResponse>> SearchRecipientsAsync(
        string keyword,
        CancellationToken cancellationToken = default)
    {
        var normalizedKeyword = keyword.Trim();
        if (normalizedKeyword.Length is < 2 or > 50)
            throw new ValidationException(["Từ khóa tìm người nhận phải từ 2 đến 50 ký tự."]);

        var users = await unitOfWork.Users.SearchActiveRecipientsAsync(
            normalizedKeyword,
            cancellationToken);

        return users.Select(user => new NotificationRecipientResponse(
            user.Id,
            user.FullName,
            user.PhoneNumber,
            user.UserRole?.Role?.RoleCode ?? "UNKNOWN")).ToList();
    }

    public async Task<AnnouncementSentResponse> SendAnnouncementAsync(
        SendAnnouncementRequest request,
        CancellationToken cancellationToken = default)
    {
        var title = request.Title.Trim();
        var content = request.Content.Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 150)
            throw new ValidationException(["Tiêu đề thông báo không hợp lệ."]);
        if (string.IsNullOrWhiteSpace(content) || content.Length > 2000)
            throw new ValidationException(["Nội dung thông báo không hợp lệ."]);

        List<int> recipientIds;
        if (request.RecipientMode == "AllActiveUsers")
        {
            if (request.RecipientIds.Count > 0)
                throw new ValidationException(["Không gửi kèm danh sách người nhận khi chọn tất cả tài khoản."]);
            recipientIds = await unitOfWork.Users.GetActiveUserIdsAsync(cancellationToken);
        }
        else if (request.RecipientMode == "SelectedUsers")
        {
            var requestedIds = request.RecipientIds.Distinct().ToArray();
            if (requestedIds.Length is < 1 or > MaximumSelectedRecipients ||
                requestedIds.Any(id => id <= 0))
                throw new ValidationException([$"Chọn từ 1 đến {MaximumSelectedRecipients} người nhận đang hoạt động."]);

            var activeUsers = await unitOfWork.Users.GetActiveUsersByIdsAsync(
                requestedIds,
                cancellationToken);
            if (activeUsers.Count != requestedIds.Length)
                throw new ValidationException(["Một hoặc nhiều tài khoản không tồn tại hoặc đã bị vô hiệu hóa."]);

            recipientIds = activeUsers.Select(user => user.Id).ToList();
        }
        else
        {
            throw new ValidationException(["Cách chọn người nhận không hợp lệ."]);
        }

        if (recipientIds.Count == 0)
            throw new ConflictException("Không có tài khoản đang hoạt động để nhận thông báo.");

        var template = await unitOfWork.NotificationTemplates.GetByCodeAsync(
            AnnouncementTemplateCode,
            cancellationToken)
            ?? throw new InvalidOperationException(
                $"Notification template '{AnnouncementTemplateCode}' is missing. Run the database seed.");

        var sentAt = DateTime.UtcNow;
        var notifications = recipientIds.Select(userId => new UserNotification
        {
            UserId = userId,
            TemplateId = template.Id,
            Title = title,
            Content = content,
            IsRead = false,
            CreatedAt = sentAt
        }).ToList();

        await unitOfWork.UserNotifications.AddRangeAsync(notifications, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            await publisher.SendToUsersAsync(recipientIds, title, content);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Announcement was saved for {RecipientCount} users but SignalR delivery failed.",
                recipientIds.Count);
        }

        return new AnnouncementSentResponse(
            recipientIds.Count,
            new DateTimeOffset(DateTime.SpecifyKind(sentAt, DateTimeKind.Utc)));
    }
}
