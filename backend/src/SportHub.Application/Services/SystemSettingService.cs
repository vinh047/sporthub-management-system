using System.Globalization;
using SportHub.Application.DTOs.System;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.System;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public sealed class SystemSettingService(IUnitOfWork unitOfWork) : ISystemSettingService
{
    private static readonly IReadOnlyDictionary<string, (int Min, int Max)> IntegerRanges =
        new Dictionary<string, (int Min, int Max)>(StringComparer.Ordinal)
        {
            ["HOLD_DURATION_MINUTES"] = (1, 60),
            ["MIN_REPUTATION_BOOKING"] = (0, 100),
            ["LOYALTY_POINTS_PER_100K"] = (0, 100),
            ["CANCELLATION_FREE_HOURS"] = (2, 168),
            ["CANCELLATION_PENALTY_50PCT"] = (1, 168),
            ["MAX_BOOKING_DAYS_AHEAD"] = (1, 365),
            ["MAX_SLOTS_PER_BOOKING"] = (1, 24),
            ["JWT_EXPIRY_MINUTES"] = (5, 1440),
            ["REFRESH_TOKEN_EXPIRY_DAYS"] = (1, 365)
        };

    private static readonly HashSet<string> RuntimeAppliedKeys =
    [
        "HOLD_DURATION_MINUTES",
        "LOYALTY_POINTS_PER_100K",
        "CANCELLATION_FREE_HOURS",
        "CANCELLATION_PENALTY_50PCT"
    ];

    public async Task<IReadOnlyList<SystemSettingResponse>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var settings = await unitOfWork.SystemSettings.GetOrderedAsync(cancellationToken);
        return settings.Select(Map).ToList();
    }

    public async Task<SystemSettingResponse> UpdateAsync(
        string key,
        UpdateSystemSettingRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = key.Trim().ToUpperInvariant();
        var setting = await unitOfWork.SystemSettings.GetByKeyAsync(normalizedKey, cancellationToken)
            ?? throw new NotFoundException("Cấu hình hệ thống", normalizedKey);
        var value = request.ParamValue.Trim();

        ValidateValue(normalizedKey, value);

        if (normalizedKey is "CANCELLATION_FREE_HOURS" or "CANCELLATION_PENALTY_50PCT")
        {
            var otherKey = normalizedKey == "CANCELLATION_FREE_HOURS"
                ? "CANCELLATION_PENALTY_50PCT"
                : "CANCELLATION_FREE_HOURS";
            var otherSetting = await unitOfWork.SystemSettings.GetByKeyAsync(otherKey, cancellationToken);
            if (otherSetting is not null)
            {
                if (!int.TryParse(otherSetting.ParamValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var otherValue))
                    throw new ValidationException([$"{otherKey} đang có giá trị không hợp lệ."]);
                var freeHours = normalizedKey == "CANCELLATION_FREE_HOURS"
                    ? int.Parse(value, CultureInfo.InvariantCulture)
                    : otherValue;
                var partialRefundHours = normalizedKey == "CANCELLATION_PENALTY_50PCT"
                    ? int.Parse(value, CultureInfo.InvariantCulture)
                    : otherValue;
                if (partialRefundHours >= freeHours)
                    throw new ValidationException(["Mốc hoàn 50% phải nhỏ hơn mốc hoàn 100%."]);
            }
        }

        if (normalizedKey is "PEAK_HOURS_START" or "PEAK_HOURS_END")
        {
            var otherKey = normalizedKey == "PEAK_HOURS_START" ? "PEAK_HOURS_END" : "PEAK_HOURS_START";
            var otherSetting = await unitOfWork.SystemSettings.GetByKeyAsync(otherKey, cancellationToken);
            if (otherSetting is not null)
            {
                var startText = normalizedKey == "PEAK_HOURS_START" ? value : otherSetting.ParamValue;
                var endText = normalizedKey == "PEAK_HOURS_END" ? value : otherSetting.ParamValue;
                if (!TimeOnly.TryParseExact(startText, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) ||
                    !TimeOnly.TryParseExact(endText, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end))
                    throw new ValidationException(["Khung giờ cao điểm hiện có giá trị không hợp lệ."]);
                if (start >= end)
                    throw new ValidationException(["Giờ bắt đầu cao điểm phải trước giờ kết thúc."]);
            }
        }

        setting.ParamValue = value;
        setting.UpdatedAt = DateTime.UtcNow;
        unitOfWork.SystemSettings.Update(setting);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(setting);
    }

    private static void ValidateValue(string key, string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 100)
            throw new ValidationException(["Giá trị cấu hình không được để trống và tối đa 100 ký tự."]);

        if (IntegerRanges.TryGetValue(key, out var range))
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ||
                parsed < range.Min || parsed > range.Max)
                throw new ValidationException([$"{key} phải là số nguyên từ {range.Min} đến {range.Max}."]);
            return;
        }

        if (key is "PEAK_HOURS_START" or "PEAK_HOURS_END" &&
            !TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ValidationException([$"{key} phải có định dạng HH:mm."]);
    }

    private static SystemSettingResponse Map(SystemSetting setting)
        => new(
            setting.Id,
            setting.ParamKey,
            setting.ParamValue,
            setting.Description,
            RuntimeAppliedKeys.Contains(setting.ParamKey));
}
