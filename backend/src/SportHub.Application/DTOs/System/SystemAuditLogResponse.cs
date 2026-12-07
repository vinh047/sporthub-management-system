namespace SportHub.Application.DTOs.System;

/// <summary>Metadata for a successful staff or administrator write operation.</summary>
public sealed record SystemAuditLogResponse(
    int Id,
    int UserId,
    string UserName,
    string ActionCode,
    string TargetTable,
    int RecordId,
    string? IpAddress,
    DateTimeOffset Timestamp);
