using System.ComponentModel.DataAnnotations;

namespace SportHub.Application.DTOs.Notifications;

/// <summary>Payload for sending an announcement to selected accounts or all active accounts.</summary>
public sealed record SendAnnouncementRequest
{
    [Required, MaxLength(150)]
    public required string Title { get; init; }

    [Required, MaxLength(2000)]
    public required string Content { get; init; }

    [Required, RegularExpression("^(AllActiveUsers|SelectedUsers)$")]
    public required string RecipientMode { get; init; }

    public IReadOnlyList<int> RecipientIds { get; init; } = [];
}
