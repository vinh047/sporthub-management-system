namespace SportHub.Application.DTOs.Notifications;

/// <summary>Notification template used by user notifications and automated jobs.</summary>
public sealed record NotificationTemplateResponse(
    int Id,
    string TemplateCode,
    string TitlePattern,
    string BodyPattern);
