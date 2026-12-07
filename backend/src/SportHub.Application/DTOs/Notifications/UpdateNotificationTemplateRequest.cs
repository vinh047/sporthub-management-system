using System.ComponentModel.DataAnnotations;

namespace SportHub.Application.DTOs.Notifications;

/// <summary>Payload for updating a notification template's displayed text.</summary>
public sealed record UpdateNotificationTemplateRequest
{
    [Required, MaxLength(200)]
    public required string TitlePattern { get; init; }

    [Required, MaxLength(2000)]
    public required string BodyPattern { get; init; }
}
