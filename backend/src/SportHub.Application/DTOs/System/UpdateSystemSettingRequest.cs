using System.ComponentModel.DataAnnotations;

namespace SportHub.Application.DTOs.System;

/// <summary>Value submitted when updating a system setting.</summary>
public sealed record UpdateSystemSettingRequest
{
    [Required, MaxLength(100)]
    public required string ParamValue { get; init; }
}
