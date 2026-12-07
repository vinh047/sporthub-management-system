using SportHub.Application.DTOs.System;

namespace SportHub.Application.Interfaces.Services;

public interface ISystemAuditLogService
{
    Task RecordAsync(
        int userId,
        string actionCode,
        string targetTable,
        int recordId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SystemAuditLogResponse>> GetRecentAsync(
        int limit,
        CancellationToken cancellationToken = default);
}
