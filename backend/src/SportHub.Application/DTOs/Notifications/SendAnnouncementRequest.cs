using System.ComponentModel.DataAnnotations;

namespace SportHub.Application.DTOs.Notifications;

/// <summary>Payload for sending an announcement to selected accounts or all active accounts.</summary>
public sealed record SendAnnouncementRequest
{
    [MaxLength(64)]
    public string TemplateCode { get; init; } = "ADMIN_ANNOUNCEMENT";

    [MaxLength(150)]
    public string Title { get; init; } = string.Empty;

    [MaxLength(2000)]
    public string Content { get; init; } = string.Empty;

    [Required, RegularExpression("^(AllActiveUsers|SelectedUsers)$")]
    public required string RecipientMode { get; init; }

    public IReadOnlyList<int> RecipientIds { get; init; } = [];
}
