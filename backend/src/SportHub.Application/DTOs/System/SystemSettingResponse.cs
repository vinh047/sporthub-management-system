namespace SportHub.Application.DTOs.System;

/// <summary>System setting shown in the administrator console.</summary>
public sealed record SystemSettingResponse(
    int Id,
    string ParamKey,
    string ParamValue,
    string? Description,
    bool IsRuntimeApplied);
