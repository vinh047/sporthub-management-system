using SportHub.Application.DTOs.System;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.System;

namespace SportHub.Application.Services;

public sealed class SystemAuditLogService(IUnitOfWork unitOfWork) : ISystemAuditLogService
{
    public async Task RecordAsync(
        int userId,
        string actionCode,
        string targetTable,
        int recordId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await unitOfWork.SystemAuditLogs.AddAsync(new SystemAuditLog
        {
            UserId = userId,
            ActionCode = actionCode,
            TargetTable = targetTable,
            RecordId = recordId,
            IpAddress = ipAddress,
            Timestamp = DateTime.UtcNow
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SystemAuditLogResponse>> GetRecentAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        var logs = await unitOfWork.SystemAuditLogs.GetRecentAsync(limit, cancellationToken);
        return logs.Select(log => new SystemAuditLogResponse(
            log.Id,
            log.UserId,
            log.User.FullName,
            log.ActionCode,
            log.TargetTable,
            log.RecordId,
            log.IpAddress,
            new DateTimeOffset(DateTime.SpecifyKind(log.Timestamp, DateTimeKind.Utc)))).ToList();
    }
}
