using System.Text.RegularExpressions;

namespace SportHub.Application.Common;

/// <summary>
/// Bổ sung cho <see cref="InputRules"/>: ngoài SĐT di động còn chấp nhận số cố định (02x)
/// cho khách đặt tại quầy và tổng đài 1800/1900 cho hotline cơ sở.
/// </summary>
public static partial class PhoneNumberRules
{
    /// <summary>SĐT khách tại quầy: di động hoặc cố định Việt Nam.</summary>
    public static bool IsValidContactPhone(string? value)
    {
        var normalized = InputRules.NormalizePhone(value);
        return InputRules.IsVietnamPhone(normalized) || LandlineRegex().IsMatch(normalized);
    }

    /// <summary>Hotline cơ sở: di động, cố định hoặc tổng đài 1800/1900.</summary>
    public static bool IsValidHotline(string? value)
        => IsValidContactPhone(value) || ServiceNumberRegex().IsMatch(InputRules.NormalizePhone(value));

    [GeneratedRegex(@"^02\d{9}$")]
    private static partial Regex LandlineRegex();

    [GeneratedRegex(@"^1[89]00\d{4,6}$")]
    private static partial Regex ServiceNumberRegex();
}
