namespace SportHub.Application.DTOs.Notifications;

/// <summary>Result of creating and delivering an announcement.</summary>
public sealed record AnnouncementSentResponse(
    int RecipientCount,
    DateTimeOffset SentAt);
