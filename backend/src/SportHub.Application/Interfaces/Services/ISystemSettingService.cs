using SportHub.Application.DTOs.System;

namespace SportHub.Application.Interfaces.Services;

public interface ISystemSettingService
{
    Task<IReadOnlyList<SystemSettingResponse>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<SystemSettingResponse> UpdateAsync(
        string key,
        UpdateSystemSettingRequest request,
        CancellationToken cancellationToken = default);
}
