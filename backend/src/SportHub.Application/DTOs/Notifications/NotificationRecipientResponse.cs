namespace SportHub.Application.DTOs.Notifications;

/// <summary>Active account that an administrator can target with an announcement.</summary>
public sealed record NotificationRecipientResponse(
    int Id,
    string FullName,
    string PhoneNumber,
    string RoleCode);
