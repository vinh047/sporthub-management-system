using SportHub.Application.DTOs.Notifications;

namespace SportHub.Application.Interfaces.Services;

public interface INotificationTemplateService
{
    Task<IReadOnlyList<NotificationTemplateResponse>> GetAllAsync(
        CancellationToken cancellationToken = default);
    Task<NotificationTemplateResponse> GetByCodeAsync(
        string code,
        CancellationToken cancellationToken = default);
    Task<NotificationTemplateResponse> CreateAsync(
        CreateNotificationTemplateRequest request,
        CancellationToken cancellationToken = default);
    Task<NotificationTemplateResponse> UpdateAsync(
        string code,
        UpdateNotificationTemplateRequest request,
        CancellationToken cancellationToken = default);
}
