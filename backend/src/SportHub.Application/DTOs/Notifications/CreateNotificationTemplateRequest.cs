using System.ComponentModel.DataAnnotations;

namespace SportHub.Application.DTOs.Notifications;

/// <summary>Payload for creating a notification template.</summary>
public sealed record CreateNotificationTemplateRequest
{
    [Required, MaxLength(64), RegularExpression("^[A-Za-z0-9_-]+$")]
    public required string TemplateCode { get; init; }

    [Required, MaxLength(200)]
    public required string TitlePattern { get; init; }

    [Required, MaxLength(2000)]
    public required string BodyPattern { get; init; }
}
